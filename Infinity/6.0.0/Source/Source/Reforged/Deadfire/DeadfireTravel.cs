using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using Game;
using Game.GameData;
using GripDigital.Poe2.SaveGame;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UnityConsole.Reforged.Deadfire
{
    internal sealed class DeadfireTravelRoute
    {
        internal DeadfireTravelRoute(string key, MapGameData origin, MapGameData destination,
            string originName, string destinationName, string entranceName, StartPoint.PointLocation entryPoint,
            string entryObjectName, string entryOverride, bool isAtOrigin)
        {
            Key = key;
            OriginMapId = origin.ID;
            DestinationMapId = destination.ID;
            OriginName = originName;
            DestinationName = destinationName;
            DestinationDebugName = destination.SceneName;
            EntranceName = entranceName;
            EntryPoint = entryPoint;
            EntryObjectName = entryObjectName;
            EntryOverride = entryOverride;
            IsAtOrigin = isAtOrigin;
        }

        internal string Key { get; }
        internal Guid OriginMapId { get; }
        internal Guid DestinationMapId { get; }
        internal string OriginName { get; }
        internal string DestinationName { get; }
        internal string DestinationDebugName { get; }
        internal string EntranceName { get; }
        internal StartPoint.PointLocation EntryPoint { get; }
        internal string EntryObjectName { get; }
        internal string EntryOverride { get; }
        internal bool IsAtOrigin { get; }
    }

    internal sealed class DeadfireTravelPreview
    {
        internal DeadfireTravelPreview(DeadfireTravelRoute route, DeadfireTravel.Location source)
        {
            Route = route;
            Source = source;
        }

        internal DeadfireTravelRoute Route { get; }
        internal string SourceName => Source.Map.GetDisplayName();
        internal DeadfireTravel.Location Source { get; }
    }

    internal sealed class DeadfireTravelCheckpoint
    {
        internal DeadfireTravelCheckpoint(string label, string fileName, string path, string digest, Guid saveGameId,
            DeadfireTravel.Location source)
        {
            Label = label;
            FileName = fileName;
            Path = path;
            Digest = digest;
            SaveGameId = saveGameId;
            Source = source;
        }

        internal string Label { get; }
        internal string FileName { get; }
        internal Guid SaveGameId { get; }
        internal string MapName => Source.Map.GetDisplayName();
        internal string Path { get; }
        internal string Digest { get; }
        internal DeadfireTravel.Location Source { get; }
    }

    internal static partial class DeadfireTravel
    {
        private const SaveLoadManager.SaveGameType CheckpointKind = SaveLoadManager.SaveGameType.UserSave;
        private const string CheckpointPatchOwner = "unityconsole.reforged.travel-checkpoint";
        private const string SaveExtension = ".savegame";
        private const float CheckpointTimeout = 45f;
        private const float TransitionTimeout = 90f;
        private const float ArrivalRadius = 12f;
        private static readonly Guid SacredStairId = new Guid("7cb374b5-42a9-4e2d-9851-5a67dbb0c408");
        private static readonly Guid HangingSepulchersId = new Guid("8b33271a-1cbe-46bc-a564-1fd9942181be");
        private static readonly Guid HyleaTempleId = new Guid("5b4df54f-98c8-4ee5-a454-102e4a9df1e3");
        private static readonly Guid VailianDistrictId = new Guid("6575cd6e-d79b-4f09-b024-e1f3039f7c7a");
        private static readonly IReadOnlyList<DeadfireTravelRoute> Empty = Array.Empty<DeadfireTravelRoute>();
        private static readonly FieldInfo ChosenStartPoint = AccessTools.DeclaredField(typeof(StartPoint), "s_ChosenStartPoint");
        private static readonly Type[] SaveKindParameter = { typeof(SaveLoadManager.SaveGameType) };
        private static readonly MethodInfo NativeSaveName = AccessTools.DeclaredMethod(typeof(SaveLoadUtils),
            nameof(SaveLoadUtils.GetSaveGameNameFromType), SaveKindParameter);
        private static readonly MethodInfo NativeSave = AccessTools.DeclaredMethod(typeof(SaveLoadManager),
            nameof(SaveLoadManager.SaveGame), new[] { typeof(SaveLoadManager.SaveGameType), typeof(string) });

        [ThreadStatic] private static CheckpointSlot pendingSlot;
        internal static bool IsBusy { get; private set; }

        internal static IReadOnlyList<DeadfireTravelRoute> ReadRoutes()
        {
            return RouteSteps().Where(r=>r!=null).ToArray();
        }
        internal static IEnumerable<DeadfireTravelRoute> RouteSteps()
        {
            if (!GameState.IsMainThread || DeadfireParty.ReadState() != DeadfirePartyState.Ready)
                yield break;

            MapGameData origin = WorldMap.GetMapData(MapType.AR_0701_Temple_District_Ext);
            var routes = new List<DeadfireTravelRoute>();
            if (MatchesMap(origin, SacredStairId, "AR_0701_Temple_District_Ext"))
            {
                MapGameData sepulchers = WorldMap.GetMapData(MapType.AR_0709_Temple_Sepulchers);
                if (MatchesMap(sepulchers, HangingSepulchersId, "AR_0709_Temple_Sepulchers"))
                {
                    // The Sacred Stair doors use Interior01; the authored cliffside interaction uses Interior03.
                    AddRoute(routes, "HangingSepulchersFront", origin, sepulchers, "Front entrance",
                        StartPoint.PointLocation.Interior01);
                    AddRoute(routes, "HangingSepulchersCliffside", origin, sepulchers, "Cliffside entrance",
                        StartPoint.PointLocation.Interior03);
                }

                MapGameData hylea = WorldMap.GetMapData(MapType.AR_0705_Temple_Hylea);
                if (MatchesMap(hylea, HyleaTempleId, "AR_0705_Temple_Hylea"))
                {
                    // SceneTransition_05_Hylea_Top and SceneTransition_06_Hylea_Bottom on Sacred Stair.
                    AddRoute(routes, "HyleaUpperEntrance", origin, hylea, "Upper entrance",
                        StartPoint.PointLocation.Interior01);
                    AddRoute(routes, "HyleaLowerEntrance", origin, hylea, "Lower entrance",
                        StartPoint.PointLocation.Interior02);
                }
            }
            foreach(var route in routes)yield return route;
            var loadedMaps = new Dictionary<string, MapGameData>(StringComparer.Ordinal);
            var existingMarkers = new HashSet<string>(routes.Select(route =>
                EntranceKey(route.DestinationMapId, route.EntryObjectName)), StringComparer.Ordinal);
            foreach (DeadfireAuthoredRoute entry in DeadfireAuthoredRoutes.All)
            {
                yield return null;
                // The native transition selects this marker, but the live arrival displaced the player.
                if (entry.DestinationMapId == VailianDistrictId &&
                    string.Equals(entry.StartPointOverride, "SP_VTC_Upper", StringComparison.Ordinal))
                    continue;
                string key = EntranceKey(entry.DestinationMapId, entry.ArrivalObjectName);
                if (existingMarkers.Contains(key))
                    continue;
                MapGameData source = GetAuthoredMap(loadedMaps, entry.SourceSceneName);
                MapGameData destination = GetAuthoredMap(loadedMaps, entry.DestinationSceneName);
                if (!MatchesMap(source, entry.SourceMapId, entry.SourceSceneName) ||
                    !MatchesMap(destination, entry.DestinationMapId, entry.DestinationSceneName) ||
                    destination.IsSeaMap || destination.IsRandomEncounterMap || destination.IsWorldMap())
                    continue;

                int count = routes.Count;
                string entrance = "From " + source.GetDisplayName() + " · " + entry.ArrivalObjectName;
                AddRoute(routes, key, source, destination, entrance, entry.Point, entry.ArrivalObjectName,
                    entry.StartPointOverride);
                if (routes.Count != count)
                {
                    existingMarkers.Add(key);
                    yield return routes[count];
                }
            }
        }

        private static MapGameData GetAuthoredMap(Dictionary<string, MapGameData> loadedMaps, string sceneName)
        {
            if (!loadedMaps.TryGetValue(sceneName, out MapGameData map))
            {
                map = Enum.TryParse(sceneName, out MapType area) ? WorldMap.GetMapData(area) : null;
                loadedMaps.Add(sceneName, map);
            }
            return map;
        }

        private static string EntranceKey(Guid destinationId, string marker) => destinationId.ToString("N") + "|" + marker;

        private static void AddRoute(List<DeadfireTravelRoute> routes, string key,
            MapGameData origin, MapGameData destination, string entrance, StartPoint.PointLocation point,
            string objectName = null, string entryOverride = "")
        {
            string originName = origin.GetDisplayName();
            string destinationName = destination.GetDisplayName();
            if (string.IsNullOrWhiteSpace(originName) || string.IsNullOrWhiteSpace(destinationName))
                return;
            bool isAtOrigin = SceneLoadManager.Instance != null &&
                SceneLoadManager.Instance.GetActiveSceneType() == origin.MapType;
            routes.Add(new DeadfireTravelRoute(key, origin, destination, originName, destinationName, entrance, point,
                objectName ?? $"StartPoint{{{point}}}", entryOverride, isAtOrigin));
        }

        private static bool MatchesMap(MapGameData map, Guid id, string scene) =>
            map != null && map.ID == id && string.Equals(map.SceneName, scene, StringComparison.Ordinal);

        internal static bool TryPreview(string key, out DeadfireTravelPreview preview, out string error)
        {
            preview = null;
            if (!TryReadSafeLocation(out Location source, out error))
                return false;
            DeadfireTravelRoute route = ReadRoutes().FirstOrDefault(candidate => string.Equals(candidate.Key, key, StringComparison.Ordinal));
            if (route == null || ChosenStartPoint?.FieldType != typeof(StartPoint))
                return Refuse("Deadfire could not verify this destination and entrance.", out error);
            if (source.Map.ID == route.DestinationMapId)
                return Refuse("You are already at this destination.", out error);
            if (source.Map.IsWorldMap() || source.Map.IsSeaMap || source.Map.IsRandomEncounterMap)
                return Refuse("Travel is available from ordinary local maps.", out error);
            preview = new DeadfireTravelPreview(route, source);
            return true;
        }

        internal static IEnumerator Travel(DeadfireTravelPreview preview, Action<DeadfireTravelCheckpoint, string> completed, Action<string> progress = null)
        {
            if (IsBusy || preview == null)
            {
                completed?.Invoke(null, "Finish the current operation and preview travel again.");
                yield break;
            }

            IsBusy = true;
            DeadfireTravelCheckpoint checkpoint = null;
            string error = null;
            try
            {
                yield return null;
                if (TryValidatePreview(preview, out error))
                {
                    progress?.Invoke("Saving checkpoint…");
                    yield return WriteCheckpoint(preview.Source, "Reforged checkpoint before travel", (saved, failure) =>
                    {
                        checkpoint = saved;
                        error = failure;
                    });
                }
                if (checkpoint == null && error == null) error = "The checkpoint was not confirmed.";
                if (error == null && TryValidatePreview(preview, out error) && TryBeginTravel(preview.Route, out error))
                {
                    float deadline = Time.realtimeSinceStartup + TransitionTimeout;
                    progress?.Invoke("Checkpoint saved · loading " + preview.Route.DestinationName);
                    bool script = false, confirmed = false;
                    string actual = null;
                    while (Time.realtimeSinceStartup < deadline)
                    {
                        if (!GameState.IsLoading && GameState.IsCutsceneOrConversationRunning())
                        {
                            if (!script) progress?.Invoke("Checkpoint saved · scripted introduction running");
                            script = true;
                        }
                        else if (TryReadLocation(out Location current) && current.SceneLoads != preview.Source.SceneLoads)
                        {
                            actual = current.Map.GetDisplayName();
                            if (Arrived(preview)) { confirmed = true; break; }
                        }
                        yield return null;
                    }
                    string outcome = UI.WorldReviewPolicy.Arrival(confirmed, script, actual, preview.Route.EntranceName);
                    progress?.Invoke("Checkpoint saved · " + (confirmed ? outcome : "check arrival"));
                    if (!confirmed) error = outcome;
                }
                else progress?.Invoke(checkpoint == null ? "No checkpoint confirmed" : "Checkpoint saved · transfer stopped");
            }
            finally
            {
                IsBusy = false;
            }
            completed?.Invoke(checkpoint, error);
        }

        internal static IEnumerator CreateCheckpoint(string label, Action<DeadfireTravelCheckpoint, string> completed)
        {
            if (IsBusy || string.IsNullOrWhiteSpace(label))
            {
                completed?.Invoke(null, "Finish the current operation and provide a checkpoint name.");
                yield break;
            }

            IsBusy = true;
            DeadfireTravelCheckpoint checkpoint = null;
            string error;
            try
            {
                yield return null;
                if (TryReadSafeLocation(out Location source, out error))
                {
                    string savedError = null;
                    yield return WriteCheckpoint(source, label, (saved, failure) =>
                    {
                        checkpoint = saved;
                        savedError = failure;
                    });
                    error = savedError;
                }
            }
            finally
            {
                IsBusy = false;
            }
            completed?.Invoke(checkpoint, error);
        }

        internal static IEnumerator Restore(DeadfireTravelCheckpoint checkpoint, Action<string> completed)
        {
            if (IsBusy || checkpoint == null)
            {
                completed?.Invoke("Finish the current operation and select a verified checkpoint.");
                yield break;
            }

            IsBusy = true;
            string error;
            try
            {
                yield return null;
                if (TryReadSafeLocation(out Location current, out error) && TryBeginRestore(checkpoint, current, out error))
                {
                    float deadline = Time.realtimeSinceStartup + TransitionTimeout;
                    while (Time.realtimeSinceStartup < deadline && !Restored(checkpoint))
                        yield return null;
                    if (!Restored(checkpoint))
                        error = UI.OverlayLocalization.Text("recover.menu", "Deadfire did not confirm the checkpoint reload. The checkpoint remains in the Load Game menu.");
                }
            }
            finally
            {
                IsBusy = false;
            }
            completed?.Invoke(error);
        }

        private static IEnumerator WriteCheckpoint(Location source, string label,
            Action<DeadfireTravelCheckpoint, string> completed)
        {
            if (!TryBeginCheckpoint(label, out CheckpointSlot slot, out string error))
            {
                completed(null, error);
                yield break;
            }

            float deadline = Time.realtimeSinceStartup + CheckpointTimeout;
            string digest = null;
            while (Time.realtimeSinceStartup < deadline)
            {
                // A readable file can precede the native metadata. Wait only for
                // missing data. A recognized, mismatched slot must fail closed.
                if (digest == null)
                    digest = TryGetDigest(slot.Path);
                if (digest != null)
                {
                    var metadata = ReadCheckpointMetadata(slot.FileName);
                    if (metadata != null)
                    {
                        if (!MatchesMetadata(metadata, slot.FileName, label, source) || TryGetDigest(slot.Path) != digest)
                        {
                            completed(null, DeadfireCharacter.PartyText("save.mismatch", "Deadfire recognized the checkpoint but its identity, content or game package did not match. Operation canceled."));
                            yield break;
                        }
                        var receipt = new DeadfireTravelCheckpoint(label, slot.FileName, slot.Path, digest, metadata.SaveGameID, source);
                        RememberCaptainCheckpoint(receipt);
                        completed(receipt, null);
                        yield break;
                    }
                }
                yield return new WaitForSecondsRealtime(0.2f);
            }
            completed(null, digest != null ? DeadfireCharacter.PartyText("save.metadata", "Checkpoint file created but Deadfire could not recognize it. Operation canceled.") :
                DeadfireCharacter.PartyText("save.incomplete", "Deadfire did not finish the checkpoint save. Operation canceled."));
        }

        private static bool TryBeginCheckpoint(string label, out CheckpointSlot slot, out string error)
        {
            slot = null;
            if (NativeSave == null || NativeSaveName == null || pendingSlot != null ||
                (Harmony.GetPatchInfo(NativeSave)?.Owners.Any() ?? false))
                return Refuse("The native checkpoint save path is unavailable.", out error);

            try
            {
                string native = SaveLoadUtils.GetSaveGameNameFromType(CheckpointKind);
                if (!IsSaveFileName(native))
                    return Refuse("Deadfire did not supply a native save filename.", out error);

                string root = Path.GetFullPath(SaveLoadUtils.GetSaveGamePath(CheckpointKind));
                string nonce = Guid.NewGuid().ToString("N").Substring(0, 12);
                string nextName = Path.GetFileNameWithoutExtension(native) + " R" + nonce + SaveExtension;
                string nextPath = Path.Combine(root, nextName);
                if (nextPath.Length >= 260)
                {
                    // The native Load Game menu groups saves by their embedded SessionID.
                    nextName = "Reforged-Checkpoint-" + nonce + SaveExtension;
                    nextPath = Path.Combine(root, nextName);
                }
                if (nextPath.Length >= 260 || File.Exists(nextPath) || Directory.Exists(nextPath))
                    return Refuse("Deadfire could not create a separate checkpoint slot in this save folder.", out error);

                var candidate = new CheckpointSlot(nextName, nextPath);
                var harmony = new Harmony(CheckpointPatchOwner);
                try
                {
                    // Target the name assignment inside SaveGame. OnPreSave callbacks and other callers keep their normal names.
                    harmony.Patch(NativeSave, new HarmonyMethod(typeof(DeadfireTravel), nameof(EnterNativeSave)),
                        transpiler: new HarmonyMethod(typeof(DeadfireTravel), nameof(SelectSaveNameCall)),
                        finalizer: new HarmonyMethod(typeof(DeadfireTravel), nameof(ExitNativeSave)));
                    pendingSlot = candidate;
                    string actual = SaveLoadManager.SaveGame(CheckpointKind, label);
                    if (!candidate.Selected || !string.Equals(actual, candidate.FileName, StringComparison.Ordinal))
                        return Refuse("Deadfire did not accept the separate checkpoint slot.", out error);
                }
                finally
                {
                    pendingSlot = null;
                    harmony.Unpatch(NativeSave, HarmonyPatchType.All, CheckpointPatchOwner);
                }
                slot = candidate;
                error = null;
                return true;
            }
            catch (Exception failure)
            {
                Debug.LogWarning("Reforged native checkpoint creation failed with " + failure.GetBaseException().GetType().Name + ".");
                return Refuse("Deadfire could not start the checkpoint save.", out error);
            }
        }

        private static IEnumerable<CodeInstruction> SelectSaveNameCall(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo select = AccessTools.DeclaredMethod(typeof(DeadfireTravel), nameof(CheckpointSaveName));
            int replacements = 0;
            foreach (CodeInstruction instruction in instructions)
            {
                if (instruction.Calls(NativeSaveName))
                {
                    instruction.operand = select;
                    replacements++;
                }
                yield return instruction;
            }
            if (replacements != 1)
                throw new InvalidOperationException("Deadfire's native checkpoint save call could not be isolated.");
        }

        private static void EnterNativeSave()
        {
            if (pendingSlot != null)
                pendingSlot.Depth++;
        }

        private static Exception ExitNativeSave(Exception __exception)
        {
            if (pendingSlot != null)
                pendingSlot.Depth--;
            return __exception;
        }

        private static string CheckpointSaveName(SaveLoadManager.SaveGameType kind)
        {
            CheckpointSlot slot = pendingSlot;
            if (slot == null || slot.Depth != 1 || kind != CheckpointKind)
                return SaveLoadUtils.GetSaveGameNameFromType(kind);
            slot.Selected = true;
            return slot.FileName;
        }

        private static bool TryReadSafeLocation(out Location location, out string error)
        {
            location = null;
            if (!GameState.IsMainThread || !TryReadLocation(out location) || GameState.Option == null ||
                GameState.Option.TrialOfIron || GameState.InCombat || GameState.IsCutsceneOrConversationRunning() ||
                GameState.HasPendingMap || (SaveIndicator.Instance != null && SaveIndicator.Instance.IsActive()))
                return Refuse("Wait for a safe moment outside combat, conversations, loading, and Trial of Iron.", out error);

            error = null;
            return true;
        }

        private static bool TryReadLocation(out Location location)
        {
            location = null;
            if (DeadfireParty.ReadState() != DeadfirePartyState.Ready)
                return false;
            SceneLoadManager loader = SceneLoadManager.Instance;
            Player player = GameState.PlayerCharacter;
            FadeManager fade = FadeManager.Instance;
            MapGameData map = GameState.Instance == null ? null : GameState.Instance.CurrentMap;
            if (loader == null || player == null || player.SessionID == Guid.Empty || fade == null ||
                fade.FadeValue > 0.01f || fade.IsFadeActive() || map == null || map.ID == Guid.Empty ||
                map.MapType != loader.GetActiveSceneType() || DeadfireParty.Read().LivePartyCount == 0)
                return false;
            string scene = loader.GetActiveSceneName();
            if (!string.Equals(map.SceneName, scene, StringComparison.OrdinalIgnoreCase))
                return false;
            location = new Location(map, scene, player, GameState.NumSceneLoads);
            return true;
        }

        private static bool TryValidatePreview(DeadfireTravelPreview preview, out string error)
        {
            if (!TryPreview(preview.Route.Key, out DeadfireTravelPreview now, out error))
                return false;
            if (preview.Source.SceneLoads != now.Source.SceneLoads || preview.Source.Map.ID != now.Source.Map.ID ||
                !ReferenceEquals(preview.Source.Player, now.Source.Player) || preview.Source.SessionId != now.Source.SessionId)
                return Refuse("The current scene or party changed. Preview travel again.", out error);
            return true;
        }

        private static bool TryBeginTravel(DeadfireTravelRoute route, out string error)
        {
            try
            {
                Scripts.AreaTransition(route.DestinationMapId, route.EntryPoint, route.EntryOverride);
                if (GameState.HasPendingMap || GameState.IsInSceneTransition)
                {
                    error = null;
                    return true;
                }
            }
            catch (Exception)
            {
                return Refuse("Deadfire could not start the transition. The checkpoint is available to restore.", out error);
            }
            return Refuse("Deadfire did not start the transition. The checkpoint is available to restore.", out error);
        }

        private static bool Arrived(DeadfireTravelPreview preview)
        {
            if (!TryReadLocation(out Location current) || current.Map.ID != preview.Route.DestinationMapId ||
                current.SceneLoads == preview.Source.SceneLoads || current.SessionId != preview.Source.SessionId)
                return false;
            var chosen = ChosenStartPoint.GetValue(null) as StartPoint;
            if (chosen == null || (preview.Route.EntryPoint != StartPoint.PointLocation.ReferenceByName &&
                chosen.Location != preview.Route.EntryPoint) ||
                chosen.gameObject.scene != SceneManager.GetActiveScene() ||
                !string.Equals(chosen.gameObject.name, preview.Route.EntryObjectName, StringComparison.Ordinal))
                return false;

            PartyMember member = current.Player.GetComponent<PartyMember>();
            PartyWaypoint waypoint = chosen.GetComponent<PartyWaypoint>();
            Vector3 entrance = waypoint != null && member != null
                ? waypoint.GetMarkerPosition(member, false)
                : chosen.transform.position;
            return Vector3.Distance(current.Player.transform.position, entrance) <= ArrivalRadius;
        }

        private static bool TryBeginRestore(DeadfireTravelCheckpoint checkpoint, Location current, out string error)
        {
            if (current.SessionId != checkpoint.Source.SessionId)
                return Refuse(UI.OverlayLocalization.Text("recover.session", "Open the playthrough this checkpoint belongs to before restoring it."), out error);

            try
            {
                string path = Path.GetFullPath(Path.Combine(SaveLoadUtils.GetSaveGamePath(CheckpointKind), checkpoint.FileName));
                if (!string.Equals(path, checkpoint.Path, StringComparison.OrdinalIgnoreCase) ||
                    TryGetDigest(path) != checkpoint.Digest)
                    return Refuse(UI.OverlayLocalization.Text("recover.moved", "The checkpoint has moved or changed since it was created."), out error);
                Game.SaveGameMetadata metadata = ReadCheckpointMetadata(checkpoint.FileName);
                if (!MatchesMetadata(metadata, checkpoint.FileName, checkpoint.Label, checkpoint.Source) ||
                    metadata.SaveGameID != checkpoint.SaveGameId || TryGetDigest(path) != checkpoint.Digest)
                    return Refuse(UI.OverlayLocalization.Text("recover.verify", "Deadfire could not reverify the checkpoint."), out error);
                if (GameResources.LoadGame(checkpoint.FileName) && GameState.LoadedGame && GameState.IsLoading)
                {
                    error = null;
                    return true;
                }
            }
            catch (Exception)
            {
                return Refuse(UI.OverlayLocalization.Text("recover.load", "Deadfire could not load the checkpoint."), out error);
            }
            return Refuse(UI.OverlayLocalization.Text("recover.start", "Deadfire did not start loading the checkpoint."), out error);
        }

        // Berath can reinitialize the live player SessionID while loading the exact archived playthrough.
        private static bool Restored(DeadfireTravelCheckpoint checkpoint) =>
            !GameState.LoadedGame && TryReadLocation(out Location current) &&
            current.Map.ID == checkpoint.Source.Map.ID &&
            string.Equals(Path.GetFileName(GameState.LoadedFileName), checkpoint.FileName, StringComparison.OrdinalIgnoreCase);

        private static bool MatchesMetadata(Game.SaveGameMetadata metadata, string fileName, string label, Location source) =>
            metadata != null && metadata.IsSaveValidForCurrentPackage() &&
            metadata.SaveGameID != Guid.Empty && metadata.SessionID == source.SessionId &&
            string.Equals(metadata.FileName, fileName, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(metadata.UserSaveGameName, label, StringComparison.Ordinal) &&
            string.Equals(metadata.MapName, source.Scene, StringComparison.OrdinalIgnoreCase);

        private static Game.SaveGameMetadata ReadCheckpointMetadata(string name)
        {
            try
            {
                return SaveLoadManager.LoadSaveGameMetadata(name, Game.SaveGameMetadata.SizeStyle.DataOnly);
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static string TryGetDigest(string path)
        {
            try
            {
                if (!File.Exists(path) || (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                    return null;
                using (var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (SHA256 sha = SHA256.Create())
                    return input.Length == 0 ? null : Convert.ToBase64String(sha.ComputeHash(input));
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        private static bool IsSaveFileName(string fileName) =>
            !string.IsNullOrEmpty(fileName) && string.Equals(Path.GetFileName(fileName), fileName, StringComparison.Ordinal) &&
            string.Equals(Path.GetExtension(fileName), SaveExtension, StringComparison.OrdinalIgnoreCase);

        private static bool Refuse(string message, out string error)
        {
            error = message;
            return false;
        }

        internal sealed class Location
        {
            internal Location(MapGameData map, string scene, Player player, int sceneLoads)
            {
                Map = map;
                Scene = scene;
                Player = player;
                SessionId = player.SessionID;
                SceneLoads = sceneLoads;
            }

            internal MapGameData Map { get; }
            internal string Scene { get; }
            internal Player Player { get; }
            internal Guid SessionId { get; }
            internal int SceneLoads { get; }
        }

        private sealed class CheckpointSlot
        {
            internal CheckpointSlot(string fileName, string path)
            {
                FileName = fileName;
                Path = path;
            }

            internal string FileName { get; }
            internal string Path { get; }
            internal int Depth { get; set; }
            internal bool Selected { get; set; }
        }
    }
}
