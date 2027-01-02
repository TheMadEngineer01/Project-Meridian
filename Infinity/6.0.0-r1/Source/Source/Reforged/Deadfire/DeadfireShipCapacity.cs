using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Game;
using Game.GameData;
using Game.UI;
using HarmonyLib;
using UnityEngine;

namespace UnityConsole.Reforged.Deadfire
{
    internal sealed class DeadfireShipCapacityPreview
    {
        internal DeadfireShipCapacityPreview(DeadfireShipCapacity.Snapshot before, int proposedMaximum)
        {
            Before = before;
            ProposedMaximum = proposedMaximum;
        }

        internal DeadfireShipCapacity.Snapshot Before { get; }
        internal int CurrentMaximum => Before.Maximum;
        internal int CurrentCount => Before.Count;
        internal int ProposedMaximum { get; }
    }

    internal static class DeadfireShipCapacity
    {
        // The harbor shop sums unchecked Int32 price products. Stock resource data values are 10.
        internal const int MinimumCapacity = 0;
        internal const int MaximumCapacity = 10000;
        private const string FormatHeader = "Reforged ship capacities\t1";
        private const string ProfileFileName = "unityconsole.reforged.ship-capacities.tsv";

        private static readonly MethodInfo NativeMaximum = Required(typeof(ShipGameData),
            nameof(ShipGameData.GetMaxSupply), typeof(ShipSupplyType));
        private static readonly MethodInfo EnemyInitialization = Required(typeof(ShipState),
            nameof(ShipState.Initialize), typeof(ShipConfiguration));
        private static readonly ShipSupplyType[] SupplyTypes =
            { ShipSupplyType.Ammunition, ShipSupplyType.Medicine, ShipSupplyType.Repair };

        private static Dictionary<string, int> capacities = new Dictionary<string, int>(StringComparer.Ordinal);
        private static readonly List<MethodInfo> ownedPatches = new List<MethodInfo>();
        private static Harmony patcher;
        private static string profilePath, mutexName;
        private static long revision;
        private static Edit lastEdit;
        private static bool committing;
        [ThreadStatic] private static int ignorePlayerCapacity;

        internal sealed class Snapshot
        {
            internal ShipManager Manager;
            internal ShipConfiguration Ship;
            internal ShipSupplyType Type;
            internal string Key;
            internal int Count, Maximum, SceneLoads;
            internal int? StoredMaximum;
            internal long Revision;
        }

        private sealed class Edit
        {
            internal Snapshot Applied;
            internal int PriorMaximum;
        }

        internal static void Initialize(Harmony harmony, string configurationPath)
        {
            if (harmony == null)
                throw new ArgumentNullException(nameof(harmony));
            if (string.IsNullOrWhiteSpace(configurationPath))
                throw new ArgumentException("A ship capacity configuration path is required.", nameof(configurationPath));
            if (patcher != null)
                throw new InvalidOperationException("Reforged ship capacity is already installed.");

            string directory = Path.GetDirectoryName(Path.GetFullPath(configurationPath));
            profilePath = Path.Combine(directory, ProfileFileName);
            mutexName = SharedProfileMutex(profilePath);
            capacities = ReadProfile(profilePath);
            patcher = harmony;

            try
            {
                Patch(NativeMaximum, postfix: PatchMethod(nameof(ApplyNativeMaximum)));

                // This small native getter can be inlined by Mono in existing callers.
                // Route each pinned gameplay/UI call as well, and preserve the enemy setup call.
                HarmonyMethod route = PatchMethod(nameof(RouteNativeCalls));
                foreach (MethodInfo reader in new[]
                {
                    Required(typeof(ShipManager), nameof(ShipManager.GetCurrentSupplyCountForShip),
                        typeof(ShipGameData), typeof(ShipSupplyType)),
                    Required(typeof(ShipManager), nameof(ShipManager.AdjustSupplyCount), typeof(ShipSupplyType), typeof(Onyx.OnyxInt)),
                    Required(typeof(ShipManager), nameof(ShipManager.SetSupplyCount), typeof(ShipSupplyType), typeof(Onyx.OnyxInt)),
                    Required(typeof(ShipManager), nameof(ShipManager.RebalanceSupplies)),
                    Required(typeof(StashInventory), nameof(StashInventory.CanAddItem), typeof(Item), typeof(bool)),
                    Required(typeof(CommandLine), "RefillShipSupplies"),
                    Required(typeof(UIShipSupplyGetter), nameof(UIShipSupplyGetter.GetMaxSupply),
                        typeof(AbstractedShipSupplyType), typeof(ShipSupplyType)),
                    Required(typeof(UIResourceSlider), nameof(UIResourceSlider.GetMaxSupply), typeof(ShipSupplyType)),
                    EnemyInitialization,
                })
                    Patch(reader, transpiler: route);
            }
            catch
            {
                Shutdown();
                throw;
            }
        }

        internal static void Shutdown()
        {
            Harmony harmony = patcher;
            patcher = null;
            lastEdit = null;
            foreach (MethodInfo method in ownedPatches)
            {
                try { harmony?.Unpatch(method, HarmonyPatchType.All, harmony.Id); }
                catch (Exception error) { Debug.LogWarning("Reforged ship capacity could not release a native hook: " + error.GetType().Name); }
            }
            ownedPatches.Clear();
            capacities.Clear();
            profilePath = null;
            mutexName = null;
            revision++;
        }

        internal static bool TryRead(ShipSupplyType type, out int count, out int maximum, out string error)
        {
            count = 0;
            maximum = 0;
            if (!TrySnapshot(type, false, out Snapshot state, out error))
                return false;
            count = state.Count;
            maximum = state.Maximum;
            return true;
        }

        internal static bool TryPreview(ShipSupplyType type, int proposedMaximum, out DeadfireShipCapacityPreview preview, out string error)
        {
            preview = null;
            if (!TrySnapshot(type, true, out Snapshot before, out error) ||
                !ValidateCapacity(proposedMaximum, before.Count, out error))
                return false;
            if (proposedMaximum == before.Maximum)
                return Refuse("Enter a capacity different from the current maximum.", out error);
            preview = new DeadfireShipCapacityPreview(before, proposedMaximum);
            return true;
        }

        internal static bool TryApply(DeadfireShipCapacityPreview preview, out string error)
        {
            if (preview == null)
                return Refuse("Preview the ship capacity change first.", out error);
            if (!TrySnapshot(preview.Before.Type, true, out Snapshot current, out error))
                return false;
            if (!SameShip(preview.Before, current) || preview.Before.StoredMaximum != current.StoredMaximum ||
                preview.Before.Revision != current.Revision || preview.CurrentMaximum != current.Maximum ||
                preview.CurrentCount != current.Count)
                return Refuse("The active ship or its supplies changed. Preview the capacity again.", out error);
            if (!ValidateCapacity(preview.ProposedMaximum, current.Count, out error))
                return false;
            int priorMaximum = current.StoredMaximum ?? CatalogMaximum(current.Ship.ShipData, current.Type);
            return TryCommit(current, preview.ProposedMaximum, priorMaximum, out error);
        }

        internal static bool TryUndo(out string error)
        {
            if (lastEdit == null)
                return Refuse("There is no ship capacity change to undo.", out error);
            if (!TrySnapshot(lastEdit.Applied.Type, true, out Snapshot current, out error))
                return false;
            if (!SameShip(lastEdit.Applied, current) || lastEdit.Applied.Revision != current.Revision ||
                lastEdit.Applied.StoredMaximum != current.StoredMaximum)
            {
                lastEdit = null;
                return Refuse("The active ship or its capacity changed. The previous change cannot be undone.", out error);
            }
            if (!ValidateCapacity(lastEdit.PriorMaximum, current.Count, out error))
                return false;
            // Retain the old configured cap even when it was the original catalog value.
            // An older slot from before undo can still carry more than that cap.
            return TryCommit(current, lastEdit.PriorMaximum, null, out error);
        }

        private static bool TrySnapshot(ShipSupplyType type, bool editing, out Snapshot state, out string error)
        {
            state = null;
            if (patcher == null)
                return Refuse("The native ship capacity controls are unavailable for this game session.", out error);
            if (!IsSupported(type))
                return Refuse("Choose ammunition, medicine, or repair supplies.", out error);
            if (!GameState.IsMainThread || DeadfireParty.ReadState() != DeadfirePartyState.Ready)
                return Refuse("Load a game with an active player ship.", out error);
            if (editing && (committing || GameState.InCombat || ShipDuelManager.IsInCombatEncounter()))
                return Refuse("Ship capacity can be edited after combat or the current change ends.", out error);
            if (editing)
            {
                UIStoreManager store = UIStoreManager.Instance;
                if (store != null && store.IsVisible && UnityEngine.Object.FindObjectOfType<UIResourceSlider>() != null)
                    return Refuse("Close the native supply shop before changing capacity.", out error);
            }

            Player player = GameState.PlayerCharacter;
            ShipManager manager = ShipManager.Instance;
            ShipGameData data = manager == null ? null : manager.ActiveShipType;
            ShipConfiguration ship = data == null || data.ID == Guid.Empty ? null : manager.GetActivePlayerShip();
            if (player == null || player.SessionID == Guid.Empty || ship == null || !ship.IsPlayerShip ||
                !ReferenceEquals(ship.ShipData, data) || CatalogMaximum(data, type) < 0)
                return Refuse("The current game does not have a valid active player ship.", out error);

            int count = manager.GetCurrentSupplyCount(type);
            int max = ReadNativeMaximum(data, type);
            if (count < 0 || max < 0)
                return Refuse("The active ship returned an invalid native supply count or maximum.", out error);
            string key = ProfileKey(player.SessionID, data.ID, type);
            state = new Snapshot
            {
                Manager = manager, Ship = ship, Type = type, Key = key, Count = count, Maximum = max,
                SceneLoads = GameState.NumSceneLoads, Revision = revision, StoredMaximum = StoredCapacity(capacities, key),
            };
            error = null;
            return true;
        }

        private static bool TryCommit(Snapshot before, int proposedMaximum, int? undoMaximum, out string error)
        {
            committing = true;
            Dictionary<string, int> previous = capacities;
            try
            {
                using (var profileMutex = new Mutex(false, mutexName))
                {
                    bool acquired;
                    try { acquired = profileMutex.WaitOne(0); }
                    catch (AbandonedMutexException) { acquired = true; }
                    if (!acquired)
                        return Refuse("The ship capacity profile is busy. Try again.", out error);

                    try
                    {
                        Dictionary<string, int> pending = ReadProfile(profilePath);
                        if (StoredCapacity(pending, before.Key) != before.StoredMaximum)
                            return Refuse("Another game process changed this ship's capacity. Restart the game before editing it.", out error);
                        pending[before.Key] = proposedMaximum;
                        int[] stock = SupplyTypes.Select(before.Manager.GetCurrentSupplyCount).ToArray();
                        capacities = pending;
                        if (ReadNativeMaximum(before.Ship.ShipData, before.Type) != proposedMaximum ||
                            !stock.SequenceEqual(SupplyTypes.Select(before.Manager.GetCurrentSupplyCount)))
                        {
                            capacities = previous;
                            return Refuse("Deadfire did not confirm the capacity change. The old capacity was restored.", out error);
                        }

                        WriteProfile(profilePath, pending);
                    }
                    finally
                    {
                        profileMutex.ReleaseMutex();
                    }
                }
            }
            catch (Exception failure)
            {
                capacities = previous;
                Debug.LogWarning("Reforged could not save the ship capacity profile: " + failure.GetBaseException().GetType().Name);
                return Refuse("The ship capacity profile could not be saved. The old capacity was restored.", out error);
            }
            finally
            {
                committing = false;
            }

            revision++;
            before.Revision = revision;
            before.StoredMaximum = proposedMaximum;
            lastEdit = undoMaximum.HasValue ? new Edit { Applied = before, PriorMaximum = undoMaximum.Value } : null;
            try { ShipManager.OnShipSupplyChanged.Trigger(before.Type); }
            catch (Exception failure) { Debug.LogWarning("Reforged could not refresh a native supply label: " + failure.GetType().Name); }
            error = null;
            return true;
        }

        private static bool SameShip(Snapshot before, Snapshot now) =>
            ReferenceEquals(before.Manager, now.Manager) && ReferenceEquals(before.Ship, now.Ship) &&
            before.SceneLoads == now.SceneLoads && before.Key == now.Key;

        private static bool ValidateCapacity(int maximum, int carried, out string error)
        {
            if (maximum < MinimumCapacity || maximum > MaximumCapacity)
                return Refuse("Enter a capacity from 0 to 10,000.", out error);
            if (maximum < carried)
                return Refuse("Reduce the supplies carried before lowering capacity below " +
                    carried.ToString(CultureInfo.InvariantCulture) + ".", out error);
            error = null;
            return true;
        }

        private static bool IsSupported(ShipSupplyType type) =>
            type == ShipSupplyType.Ammunition || type == ShipSupplyType.Medicine || type == ShipSupplyType.Repair;

        private static bool Refuse(string reason, out string error)
        {
            error = reason;
            return false;
        }

        private static void ApplyNativeMaximum(ShipGameData __instance, ShipSupplyType __0, ref int __result) =>
            __result = ResolveMaximum(__instance, __0, __result);

        private static int ResolveMaximum(ShipGameData ship, ShipSupplyType type, int original)
        {
            if (patcher == null || ignorePlayerCapacity != 0 || !GameState.IsMainThread ||
                !IsSupported(type) || ship == null || ship.ID == Guid.Empty)
                return original;
            Player player = GameState.PlayerCharacter;
            if (player == null || player.SessionID == Guid.Empty ||
                !capacities.TryGetValue(ProfileKey(player.SessionID, ship.ID, type), out int configured))
                return original;
            ShipManager manager = ShipManager.Instance;
            ShipConfiguration owned = manager == null ? null : manager.GetPlayerShip(ship);
            if (owned == null || !owned.IsPlayerShip || !ReferenceEquals(owned.ShipData, ship))
                return original;

            // Older save slots/ship changes may carry more than this local setting.
            // Never feed a lower value to native rebalance or supply clamping while
            // existing carried units still need the space.
            return ReferenceEquals(manager.ActiveShipType, ship)
                ? Math.Max(configured, manager.GetCurrentSupplyCount(type))
                : configured;
        }

        private static int PlayerMaximum(ShipGameData ship, ShipSupplyType type) =>
            ResolveMaximum(ship, type, ship.GetMaxSupply(type));

        private static int EnemyMaximum(ShipGameData ship, ShipSupplyType type)
        {
            ignorePlayerCapacity++;
            try { return ship.GetMaxSupply(type); }
            finally { ignorePlayerCapacity--; }
        }

        private static int CatalogMaximum(ShipGameData ship, ShipSupplyType type)
        {
            ShipSupplyCount[] limits = ship.SupplyLimits;
            int index = (int)type;
            return limits != null && index < limits.Length && limits[index] != null && limits[index].Type == type
                ? limits[index].Count : -1;
        }

        private static int ReadNativeMaximum(ShipGameData ship, ShipSupplyType type) =>
            (int)NativeMaximum.Invoke(ship, new object[] { type });

        private static IEnumerable<CodeInstruction> RouteNativeCalls(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
        {
            bool enemy = __originalMethod == EnemyInitialization;
            MethodInfo replacement = LocalMethod(enemy ? nameof(EnemyMaximum) : nameof(PlayerMaximum));
            int expected = __originalMethod.DeclaringType == typeof(UIShipSupplyGetter) ? 2 : 1;
            int found = 0;
            List<CodeInstruction> body = instructions.ToList();
            foreach (CodeInstruction instruction in body)
            {
                if (instruction.opcode != OpCodes.Call && instruction.opcode != OpCodes.Callvirt)
                    continue;
                if (!Equals(instruction.operand, NativeMaximum))
                    continue;
                instruction.opcode = OpCodes.Call;
                instruction.operand = replacement;
                found++;
            }
            if (found != expected)
                throw new InvalidOperationException("Deadfire's native supply calls differ in " + __originalMethod.Name + ".");
            return body;
        }

        private static MethodInfo Required(Type type, string name, params Type[] parameters) =>
            AccessTools.DeclaredMethod(type, name, parameters) ??
            throw new MissingMethodException(type.FullName, name);

        private static MethodInfo LocalMethod(string name) =>
            typeof(DeadfireShipCapacity).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic) ??
            throw new MissingMethodException(typeof(DeadfireShipCapacity).FullName, name);

        private static HarmonyMethod PatchMethod(string name) => new HarmonyMethod(LocalMethod(name));

        private static void Patch(MethodInfo original, HarmonyMethod postfix = null, HarmonyMethod transpiler = null)
        {
            ownedPatches.Add(original);
            patcher.Patch(original, postfix: postfix, transpiler: transpiler);
        }

        private static string ProfileKey(Guid campaign, Guid ship, ShipSupplyType type) =>
            campaign.ToString("N") + "\t" + ship.ToString("N") + "\t" + ((int)type).ToString(CultureInfo.InvariantCulture);

        private static int? StoredCapacity(Dictionary<string, int> source, string key) =>
            source.TryGetValue(key, out int maximum) ? maximum : (int?)null;

        private static Dictionary<string, int> ReadProfile(string path)
        {
            var rows = new Dictionary<string, int>(StringComparer.Ordinal);
            if (!File.Exists(path))
                return rows;
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
            using (var reader = new StreamReader(stream, Encoding.UTF8))
            {
                if (reader.ReadLine() != FormatHeader)
                    throw new InvalidDataException("The Reforged ship capacity profile format is unrecognized.");
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    string[] columns = line.Split('\t');
                    if (columns.Length != 4 || !Guid.TryParseExact(columns[0], "N", out Guid campaign) ||
                        !Guid.TryParseExact(columns[1], "N", out Guid ship) || campaign == Guid.Empty || ship == Guid.Empty ||
                        !int.TryParse(columns[2], NumberStyles.None, CultureInfo.InvariantCulture, out int type) ||
                        !IsSupported((ShipSupplyType)type) ||
                        !int.TryParse(columns[3], NumberStyles.None, CultureInfo.InvariantCulture, out int maximum) ||
                        maximum < MinimumCapacity || maximum > MaximumCapacity)
                        throw new InvalidDataException("The Reforged ship capacity profile contains an invalid row.");
                    rows.Add(ProfileKey(campaign, ship, (ShipSupplyType)type), maximum);
                }
            }
            return rows;
        }

        private static void WriteProfile(string path, Dictionary<string, int> rows)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
                {
                    writer.WriteLine(FormatHeader);
                    foreach (var row in rows.OrderBy(value => value.Key, StringComparer.Ordinal))
                        writer.WriteLine(row.Key + "\t" + row.Value.ToString(CultureInfo.InvariantCulture));
                    writer.Flush();
                    stream.Flush(true);
                }
                if (File.Exists(path))
                    File.Replace(temporary, path, null);
                else
                    File.Move(temporary, path);
            }
            finally
            {
                if (File.Exists(temporary))
                {
                    try { File.Delete(temporary); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
        }

        private static string SharedProfileMutex(string path)
        {
            using (SHA256 sha = SHA256.Create())
                return @"Local\UnityConsoleReforgedShipCapacity-" +
                    BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(path.ToUpperInvariant()))).Replace("-", string.Empty);
        }
    }
}
