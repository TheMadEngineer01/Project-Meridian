using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Game;
using Game.GameData;
using HarmonyLib;
using UnityEngine;
using static UnityConsole.Reforged.UI.OverlayLocalization;

namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class DeadfireInventory
    {
        internal sealed class LootProfile
        {
            internal bool Preview = true, Confirm = true, CombatEnd = true, Cinematic, Exit;
            internal bool AllowUnique, IncludeMoney = true, CurrencyOnly, ToWatcher;
            internal int Range = 12, Delay, MinValue, NoticeSeconds = 5;
            internal DeadfireInventoryCategory Category;
            internal bool Boarding;
            private string Prefix => "UnityConsole.Reforged.Loot.1." + (Boarding ? "Sea." : "Land.");
            internal void Settings(bool save)
            {
                bool Flag(string key, bool value)
                {
                    if (save) PlayerPrefs.SetInt(Prefix + key, value ? 1 : 0);
                    return PlayerPrefs.GetInt(Prefix + key, value ? 1 : 0) == 1;
                }
                int Number(string key, int value, int max)
                {
                    if (save) PlayerPrefs.SetInt(Prefix + key, value);
                    return Math.Min(max, Math.Max(0, PlayerPrefs.GetInt(Prefix + key, value)));
                }
                Preview = Flag("Preview", Preview);
                Confirm = Flag("Confirm", Confirm);
                CombatEnd = Flag("CombatEnd", CombatEnd);
                Cinematic = Flag("Cinematic", Cinematic);
                Exit = Flag("Exit", Exit);
                IncludeMoney = Flag("Money", IncludeMoney);
                CurrencyOnly = Flag("Only", CurrencyOnly);
                AllowUnique = Flag("Unique", AllowUnique);
                ToWatcher = Flag("Watcher", ToWatcher);
                Range = Number("Range", Range, 60);
                Delay = Number("Delay", Delay, 10);
                NoticeSeconds = Number("NoticeSeconds", NoticeSeconds, 8);
                MinValue = Number("MinValue", MinValue, 5000);
                Category = (DeadfireInventoryCategory)Number("Category", (int)Category, (int)DeadfireInventoryCategory.Other);
                if (save) PlayerPrefs.Save();
            }
        }

        private enum ClaimEvent { Combat, Cinematic, Exit, Manual }
        internal sealed class Drop
        {
            internal Container Container;
            internal Inventory Source;
            internal Item Item;
            internal Guid Id, Template, Team;
            internal string Name;
            internal int Units;
            internal bool Boarding, Pending;
            internal string Fingerprint;
            internal LootProfile Options => LootSettings(Boarding);
        }

        private static readonly Dictionary<Guid, Drop> Drops = new Dictionary<Guid, Drop>();
        private static readonly HashSet<Guid> Seen = new HashSet<Guid>();
        private static readonly List<MethodInfo> DropTargets = new List<MethodInfo>();
        private static readonly FieldInfo StoreFlag = AccessTools.Field(typeof(Container), "isStoreContainer");
        private static readonly Queue<string> LootLog = new Queue<string>();
        private static readonly LootProfile Land = new LootProfile(), Sea = new LootProfile { Boarding = true };
        private static Harmony catcher;
        private static Player dropPlayer;
        private static Guid dropSession;
        private static int dropScene;
        private static bool lootLoaded, movingLoot, lootFailed, wasFighting;
        private static float deferCombat = -1f;
        private const string LootSwitch = "UnityConsole.Reforged.Loot.1.Enabled";
        internal static bool LootEnabled => catcher != null && !lootFailed;
        internal static int LootPending => Drops.Values.Count(d => d.Pending);
        internal static long LootAwaitingUnits => Drops.Values.Where(d => d.Pending).Sum(d => (long)d.Units);
        internal static long LootTrackedUnits => Drops.Values.Where(d => !d.Pending).Sum(d => (long)d.Units);
        internal static int LootCollected { get; private set; }
        internal static int LootSkipped { get; private set; }
        internal static IEnumerable<string> LootHistory => LootLog.Reverse();
        internal static IEnumerable<Drop> AwaitingLoot => Drops.Values.Where(d => d.Pending);
        internal static LootProfile LootSettings(bool boarding) => boarding ? Sea : Land;

        // Announcements hold no item references. Merge repeated callbacks into one summary.
        // Timing advances only on visible, interactive frames. No notification can claim a drop.
        internal sealed class LootNotice
        {
            private LootProfile profile;
            private Guid session;
            private float remaining;
            internal bool Pending => remaining > 0f && profile != null && profile.NoticeSeconds > 0;
            internal void Clear() { profile = null; remaining = 0f; }
            internal void Queue(LootProfile options, Guid owner)
            {
                if (options.NoticeSeconds <= 0 || owner == Guid.Empty) return;
                profile = options;
                remaining = options.NoticeSeconds;
                session = owner;
            }
            internal bool Show(Guid owner, bool interactive, float frame)
            {
                if (session != owner || !Pending) { Clear(); return false; }
                if (!interactive) return false;
                remaining -= Math.Max(0f, Math.Min(frame, 0.25f));
                return true;
            }
            internal void UpdateDuration(LootProfile options)
            {
                if (profile != options) return;
                if (options.NoticeSeconds <= 0) Clear();
                else if (remaining > 0f) remaining = options.NoticeSeconds;
            }
        }

        internal static readonly LootNotice Notification = new LootNotice();
        private static Guid summarySession;

        private static void ReportLoot(string reason)
        {
            if (LootLog.Count == 24) LootLog.Dequeue();
            LootLog.Enqueue(reason);
        }

        private static void ExpireDrops()
        {
            if (Drops.Count > 0)
            {
                foreach (Drop d in Drops.Values) Notification.Queue(d.Options, dropSession);
                LootSkipped += Drops.Values.Sum(d => d.Units);
                ReportLoot(Text("loot.expire", "Unclaimed drops expired on exit, reload, or disable. No replacements were created."));
            }
            Drops.Clear();
            Seen.Clear();
            dropPlayer = null;
            wasFighting = false;
            deferCombat = -1f;
        }

        private static void AttachDropHook(Type host, string method, string hook, bool prefix)
        {
            var target = AccessTools.Method(host, method);
            if (target == null) throw new MissingMethodException(method);
            var patch = new HarmonyMethod(typeof(DeadfireInventory), hook);
            DropTargets.Add(target);
            if (hook == nameof(CaptureDrop))
                catcher.Patch(target, new HarmonyMethod(typeof(DeadfireInventory), nameof(BeforeDrop)), patch);
            else catcher.Patch(target, prefix ? patch : null, prefix ? null : patch);
        }

        internal static void EnableLoot(bool on)
        {
            StopDrops();
            lootFailed = false;
            if (on)
            {
                try
                {
                    catcher = new Harmony("unityconsole.reforged.loot");
                    AttachDropHook(typeof(Loot), "CopyLootObjectsToInventory", nameof(CaptureDrop), false);
                    AttachDropHook(typeof(ItemManager), "OnGameStateCombatEnd", nameof(BattleEnded), true);
                    AttachDropHook(typeof(Cutscene), "StartCutscene", nameof(CinematicStarting), true);
                    // Collect before Deadfire sets IsLoading and saves the outgoing scene.
                    AttachDropHook(typeof(GameState), "HandleLevelSwitch", nameof(LeavingArea), true);
                }
                catch (Exception failure)
                {
                    Debug.LogWarning("Reforged loot unavailable " + failure.GetType().Name);
                    StopDrops();
                    ReportLoot(Text("loot.failed", "Native drop tracking unavailable. Automatic collection is off."));
                }
            }
            PlayerPrefs.SetInt(LootSwitch, LootEnabled ? 1 : 0);
            PlayerPrefs.Save();
        }

        static partial void StopDrops()
        {
            var owner = catcher;
            catcher = null;
            if (owner != null)
                foreach (var method in DropTargets)
                    try { owner.Unpatch(method, HarmonyPatchType.All, owner.Id); }
                    catch (Exception ex) { Debug.LogWarning("Reforged loot teardown " + ex.GetType().Name); }
            DropTargets.Clear();
            ExpireDrops();
            Notification.Clear();
            lootLoaded = false;
        }

        private static bool ValidScene()
        {
            var player = GameState.PlayerCharacter;
            if (dropPlayer != null && ReferenceEquals(player, dropPlayer) && dropScene == GameState.NumSceneLoads &&
                dropSession != Guid.Empty && dropSession == player.SessionID) return true;
            if (Drops.Count != 0 || dropPlayer != null) ExpireDrops();
            if (player == null || player.SessionID == Guid.Empty) return false;
            if (summarySession != player.SessionID)
            {
                Notification.Clear();
                LootCollected = LootSkipped = 0;
                LootLog.Clear();
                summarySession = player.SessionID;
            }
            dropPlayer = player;
            dropScene = GameState.NumSceneLoads;
            dropSession = player.SessionID;
            return true;
        }

        static partial void UpdateDrops()
        {
            if (!GameState.IsMainThread) return;
            try
            {
                if (!lootLoaded)
                {
                    Land.Settings(false);
                    Sea.Settings(false);
                    if (PlayerPrefs.GetInt(LootSwitch, 0) == 1 && !LootEnabled) EnableLoot(true);
                    lootLoaded = true;
                }
                if (!LootEnabled) return;
                if (!GameState.IsInGameSession || GameState.IsLoading)
                {
                    if (Drops.Count != 0 || dropPlayer != null) ExpireDrops();
                    return;
                }
                if (!ValidScene()) return;
                if (wasFighting && !GameState.InCombat && deferCombat < 0) SignalLoot(ClaimEvent.Combat);
                wasFighting = GameState.InCombat;
                if (deferCombat >= 0 && !wasFighting && Time.unscaledTime >= deferCombat &&
                    !GameState.IsCutsceneOrConversationRunning())
                {
                    deferCombat = -1f;
                    ProcessDrops(ClaimEvent.Combat);
                }
            }
            catch (Exception error) { HaltLoot(error); }
        }

        private static void HaltLoot(Exception error)
        {
            lootFailed = true;
            Debug.LogWarning("Reforged stopped loot transfer " + error.GetType().Name);
            ReportLoot(Text("loot.failure", "Collection stopped. Inspect the source and destination before resuming or restore your prior save."));
        }

        // A reused recipient can contain unrelated items before native loot generation runs.
        // Do not adopt a pre-existing object or any stack the game merged into it.
        private static void BeforeDrop(GameObject __0, GameObject __1, out HashSet<Guid> __state)
        {
            __state = null;
            if (!LootEnabled || movingLoot || !GameState.IsMainThread || !__0 || !__1 || GameState.IsLoading) return;
            try
            {
                var source = __1.GetComponent<Inventory>();
                if (!source || source.IsStore || source.IsPartyMember || source.IsPlayer) return;
                var prior = new HashSet<Guid>();
                if (__0 != __1)
                    foreach (var item in source)
                        if (item != null) prior.Add(item.GetUniqueID());
                __state = prior;
            }
            catch (Exception error) { HaltLoot(error); }
        }

        // The first native object is the defeated actor. The second owns the resulting inventory.
        // Never enumerate unrelated chests or pre-existing loot in the scene.
        private static void CaptureDrop(GameObject __0, GameObject __1, HashSet<Guid> __state)
        {
            if (!LootEnabled || movingLoot || !GameState.IsMainThread) return;
            try
            {
                if (__state == null || !__0 || !__1 || !GameState.IsInGameSession || GameState.IsLoading || !ValidScene() ||
                    (!GameState.InCombat && !wasFighting) || __0.GetComponent<PartyMember>() ||
                    __0.GetComponent<Faction>()?.IsHostileToPlayer() != true) return;
                var source = __1.GetComponent<Inventory>();
                var container = __1.GetComponent<Container>();
                var hostile = __0.GetComponent<Faction>().CurrentTeam;
                if (!source || !container || source.IsPartyMember || source.IsPlayer || source.IsStore ||
                    hostile == null || hostile.ID == Guid.Empty) return;
                bool atSea = GameState.Instance?.CurrentMap?.IsSeaMap == true;
                bool board = atSea && ShipDuelManager.IsInDeckToDeckCombat();
                if (atSea && !board) return;
                foreach (Item item in source)
                {
                    if (!StoredIn(source, item) || __state.Contains(item.GetUniqueID()) || !Seen.Add(item.GetUniqueID())) continue;
                    if (Seen.Count > 8192) throw new InvalidOperationException();
                    var drop = new Drop { Container = container, Source = source, Item = item, Id = item.GetUniqueID(),
                        Template = item.ItemData.ID, Name = item.ItemData.GetDisplayName(), Units = item.StackSize.Value,
                        Fingerprint = Stamp(item), Boarding = board, Team = hostile.ID };
                    Drops.Add(drop.Id, drop);
                }
            }
            catch (Exception error) { HaltLoot(error); }
        }

        private static void BattleEnded() => SignalLoot(ClaimEvent.Combat);
        private static void CinematicStarting() => SignalLoot(ClaimEvent.Cinematic);
        private static void LeavingArea() => SignalLoot(ClaimEvent.Exit);

        private static void SignalLoot(ClaimEvent reason)
        {
            if (!LootEnabled || !GameState.IsMainThread || movingLoot || Drops.Count == 0) return;
            try
            {
                if (reason == ClaimEvent.Combat)
                {
                    if (deferCombat < 0)
                        deferCombat = Time.unscaledTime + Drops.Values.Where(d => d.Options.CombatEnd)
                            .Select(d => d.Options.Delay).DefaultIfEmpty(0).Max();
                    return;
                }
                ProcessDrops(reason);
            }
            catch (Exception failure) { HaltLoot(failure); }
        }

        private static bool Trigger(Drop drop, ClaimEvent signal) => signal == ClaimEvent.Manual ||
            signal == ClaimEvent.Combat && drop.Options.CombatEnd ||
            signal == ClaimEvent.Cinematic && drop.Options.Cinematic ||
            signal == ClaimEvent.Exit && drop.Options.Exit;

        private static bool LiveDrop(Drop d) => d.Source && d.Container && d.Container.gameObject.activeInHierarchy &&
            ReferenceEquals(d.Container.GetComponent<Inventory>(), d.Source) && d.Source.Contains(d.Item) &&
            StoredIn(d.Source, d.Item) && d.Item.GetUniqueID() == d.Id && d.Item.ItemData.ID == d.Template &&
            d.Item.StackSize == d.Units && Stamp(d.Item) == d.Fingerprint;

        private static bool EligibleDrop(Drop d)
        {
            var box = d.Container;
            var cfg = d.Options;
            var data = d.Item.ItemData;
            if (!(StoreFlag?.GetValue(box) is bool store) || store || d.Source.IsStore || d.Source.IsPartyMember || d.Source.IsPlayer ||
                // Both native enemy bag constructors assign the dead actor's team. Reject unrelated owners.
                !box.AreaLootable || box.IsForbidden || box.IsOwned && box.OwnerTeam?.ID != d.Team ||
                box.Sealed || box.CurrentState == OCLState.Locked ||
                box.GetComponent<Trap>()?.Disarmed == false || box.PlayerHasBeenCaughtStealingFrom ||
                box.CanBeCaughtStealing(dropPlayer.gameObject) || d.Item.LootedPreviously ||
                data.IsQuestItem || data.FilterType == ItemFilter.Quest || data.FilterType == ItemFilter.Artifact ||
                data.IsPlaceholder || data.NeverDropAsLoot ||
                data.GetComponent<DataScriptEventComponent>() != null || data.GetComponent<ShipSupplyItemComponent>() != null ||
                data.GetComponent<ShipItemComponent>() != null || data.GetComponent<WorldMapPassiveItemComponent>() != null ||
                data.FilterType.ToString().StartsWith("Ship", StringComparison.Ordinal) ||
                data.FilterType == ItemFilter.FoodOrDrink || data.GetComponent<SoulbindComponent>() != null ||
                data.GetComponent<EquippableComponent>()?.EquipmentSlot == PermittedEquipmentSlot.Pet ||
                d.Item is Equippable e && (e.IsSummoned || e.NeverDropAsLoot || e.EquippedOwner != null)) return false;
            if (cfg.Range != 0 && (box.transform.position - dropPlayer.transform.position).sqrMagnitude > cfg.Range * cfg.Range)
                return false;
            if (data.IsCurrency) return cfg.IncludeMoney || cfg.CurrencyOnly;
            if (cfg.CurrencyOnly || !cfg.AllowUnique && data.IsUnique || data.GetValue() < cfg.MinValue) return false;
            return cfg.Category == DeadfireInventoryCategory.All ||
                cfg.Category == Classify(data, (data as EquippableGameData)?.EquippableComponent);
        }

        private static void Skip(Drop drop, string reason)
        {
            if (!Drops.Remove(drop.Id)) return;
            LootSkipped += drop.Units;
            Notification.Queue(drop.Options, dropSession);
            ReportLoot(drop.Name + " × " + drop.Units + " · " + reason);
        }

        internal static void ManualLoot()
        {
            try { ProcessDrops(ClaimEvent.Manual); }
            catch (Exception failure) { HaltLoot(failure); }
        }

        internal static void DecideLoot(Guid[] seen, bool approve)
        {
            if (!LootEnabled || movingLoot || !GameState.IsMainThread || seen == null) return;
            try
            {
                if (!approve)
                {
                    foreach (Guid id in seen)
                        if (Drops.TryGetValue(id, out Drop drop) && drop.Pending)
                            Skip(drop, Text("loot.no", "Declined. Left at source."));
                    return;
                }
                ProcessDrops(ClaimEvent.Manual, new HashSet<Guid>(seen));
            }
            catch (Exception failure) { HaltLoot(failure); }
        }

        private static void ProcessDrops(ClaimEvent signal, HashSet<Guid> approved = null)
        {
            if (!LootEnabled || movingLoot || changing || !GameState.IsMainThread || !GameState.IsInGameSession ||
                GameState.IsLoading || GameState.IsInSceneTransition || !ValidScene()) return;
            bool forced = signal == ClaimEvent.Exit || signal == ClaimEvent.Cinematic;
            if (!forced && (GameState.InCombat || GameState.IsCutsceneOrConversationRunning() || GameState.HasPendingMap))
                return;
            movingLoot = true;
            try
            {
                foreach (Drop d in Drops.Values.ToArray())
                {
                    if (!LootEnabled || !ReferenceEquals(GameState.PlayerCharacter, dropPlayer) || dropScene != GameState.NumSceneLoads)
                        break;
                    if (!Trigger(d, signal) || approved != null && (!d.Pending || !approved.Contains(d.Id))) continue;
                    if (!LiveDrop(d)) { Skip(d, Text("loot.stale", "The original drop changed or expired.")); continue; }
                    if (!EligibleDrop(d)) { Skip(d, Text("loot.skipped", "Outside filters or protected.")); continue; }
                    if (d.Pending && approved == null || d.Options.Confirm && approved == null)
                    {
                        if (!d.Pending) Notification.Queue(d.Options, dropSession);
                        d.Pending = true;
                        continue;
                    }
                    if (d.Options.Preview) ReportLoot(Text("loot.preview", "Selected {0} × {1}", d.Name, d.Units));
                    TransferLoot(d);
                }
            }
            finally { movingLoot = false; }
        }

        private static void TransferLoot(Drop d)
        {
            var player = dropPlayer.Inventory;
            var stash = player?.StashInventory;
            if (stash == null || !stash.IsPlayer || stash.OverrideRedirectToPlayer || !CanInsertEquipment(stash))
            {
                Skip(d, Text("loot.unavailable", "Stash unavailable."));
                return;
            }
            bool money = d.Item.ItemData.IsCurrency;
            BaseInventory destination = d.Options.ToWatcher && !money && DestinationAccepts(player, d.Item.ItemData) ?
                (BaseInventory)player : stash;
            int amount = CapacityFor(destination, d.Item, d.Units);
            int sourceBefore = TotalStored(d.Source, d.Template);
            int before = money ? player.Money.Value : TotalStored(destination, d.Template);
            int increment = money ? d.Item.GetValue().Value : amount;
            if (sourceBefore < d.Units || before < 0 || increment <= 0 || before > int.MaxValue - increment ||
                amount < 1 || money && (amount != d.Units || player.Money.IsAnyInfinity) || !LiveDrop(d))
            {
                Skip(d, Text("loot.full", "No safe space. Left at source."));
                return;
            }
            Item moved = d.Source.RemoveItem(d.Item, amount);
            bool confirmed = false;
            try
            {
                if (moved == null || moved.StoredInventory != null && !ReferenceEquals(moved.StoredInventory, d.Source) ||
                    d.Source.Contains(moved) || moved.StackSize != amount ||
                    amount == d.Units && !ReferenceEquals(moved, d.Item) ||
                    TotalStored(d.Source, d.Template) != sourceBefore - amount)
                    throw new InvalidOperationException();
                var unaccepted = destination.AddItem(moved, StackBehavior.AllowStacking);
                if (unaccepted != null || (money ? player.Money.Value : TotalStored(destination, d.Template)) != before + increment ||
                    TotalStored(d.Source, d.Template) != sourceBefore - amount)
                    throw new InvalidOperationException();
                confirmed = true;
                Drops.Remove(d.Id);
                LootCollected += amount;
                LootSkipped += d.Units - amount;
                Notification.Queue(d.Options, dropSession);
                string route = money ? Text("loot.purse", "copper") : destination == stash ?
                    Text("loot.toStash", "party stash") : Text("loot.toWatcher", "Watcher");
                ReportLoot(Text("loot.receipt", "{0} × {1} → {2} · remaining {3}", d.Name, amount, route, d.Units - amount));
            }
            finally
            {
                // Return only the still detached native remainder. Never fabricate a replacement or repeat a transfer.
                if (!confirmed && moved != null && !moved.Destroyed &&
                    (moved.StoredInventory == null || ReferenceEquals(moved.StoredInventory, d.Source)) &&
                    moved.StackSize > 0 && d.Source && !d.Source.Contains(moved))
                    if (d.Source.AddItem(moved) != null) throw new InvalidOperationException();
            }
        }
    }
}
