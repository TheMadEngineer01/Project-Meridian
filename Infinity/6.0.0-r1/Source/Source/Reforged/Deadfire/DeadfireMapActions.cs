using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using Game;
using Game.GameData;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UnityConsole.Reforged.Deadfire
{
    internal static class DeadfireMapActions
    {
        internal enum ActionKind { Reveal, RespawnHostile, RespawnConditional, RespawnAll, RefreshValidity }

        private static readonly FieldInfo Encounter = typeof(WorldMapNPC).GetField("m_encounter", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly MethodInfo Refresh = typeof(WorldMapNPC).GetMethod("CheckActivationConditionals", BindingFlags.Instance | BindingFlags.NonPublic);

        internal sealed class Preview
        {
            internal DeadfireStoryContext Context;
            internal ActionKind Kind;
            internal WorldMapFogOfWar WorldFog;
            internal FogOfWar LocalFog;
            internal WorldMapNPC[] Actors;
            internal bool World;
            internal string Text;
        }

        internal static bool IsBusy { get; private set; }

        internal static string Name(ActionKind kind)
        {
            switch (kind)
            {
                case ActionKind.RespawnHostile: return "Respawn hostile actors";
                case ActionKind.RespawnConditional: return "Respawn conditional encounters";
                case ActionKind.RespawnAll: return "Respawn all authored actors";
                case ActionKind.RefreshValidity: return "Recheck active actors";
                default: return "Reveal current map";
            }
        }

        internal static bool TryPreview(ActionKind kind, out Preview preview, out string error)
        {
            preview = null;
            if (IsBusy || DeadfireTravel.IsBusy)
                return Refuse("Wait for the current map action or checkpoint.", out error);
            return Read(kind, out preview, out error);
        }

        private static bool Read(ActionKind kind, out Preview preview, out string error)
        {
            preview = null;
            if (!DeadfireStoryContext.TryRead(out DeadfireStoryContext context, out error))
                return false;
            bool world = WorldMapGlobal.IsWorldMapActive;
            var candidate = new Preview { Context = context, Kind = kind, World = world };
            if (kind == ActionKind.Reveal)
            {
                if (world)
                    candidate.WorldFog = WorldMapFogOfWar.Instance;
                else
                    candidate.LocalFog = FogOfWar.Instance;
                if (candidate.WorldFog == null && (candidate.LocalFog == null || candidate.LocalFog.FogAlphas?.Length < 1 ||
                    candidate.LocalFog.FogAlphas == null))
                    return Refuse("Deadfire has no initialized fog map in this scene.", out error);
                candidate.Text = $"Reveal the {(world ? "world" : "current area")} map.\nExploration data can persist in later saves. Reforged will create a separate save before revealing it.";
            }
            else
            {
                if (!world || ShipDuelManager.IsInCombatEncounter() || WorldMapPlayer.Instance == null)
                    return Refuse("Open the world map outside a ship encounter first.", out error);
                if ((kind == ActionKind.RespawnConditional && Encounter == null) || (kind == ActionKind.RefreshValidity && Refresh == null))
                    return Refuse("These authored world map actors are unavailable in this build.", out error);
                Scene scene = SceneManager.GetActiveScene();
                if (!scene.isLoaded || !string.Equals(scene.name, GameState.Instance.CurrentMap?.SceneName, StringComparison.OrdinalIgnoreCase))
                    return Refuse("Deadfire has not finished activating the current world-map scene.", out error);

                // The native registry removes disabled actors. Inspect authored components in
                // the loaded scene for respawn, and use the active registry to refresh live actors.
                if (kind == ActionKind.RefreshValidity && WorldMapNPC.AllWorldMapNPCs == null)
                    return Refuse("The world-map actor registry is unavailable. The count is unknown.", out error);
                var sceneActors = kind == ActionKind.RefreshValidity
                    ? WorldMapNPC.AllWorldMapNPCs?.AsEnumerable() ?? Enumerable.Empty<WorldMapNPC>()
                    : scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<WorldMapNPC>(true));
                candidate.Actors = sceneActors.Where(actor => actor != null && actor.gameObject.scene == scene && IsCandidate(actor, kind))
                    .OrderBy(actor => actor.GetInstanceID()).ToArray();
                if (candidate.Actors.Length == 0)
                    return Refuse("0 world-map actors match this action.", out error);
                string names = string.Join(", ", candidate.Actors.Take(3).Select(actor => actor.name));
                candidate.Text = $"{Name(kind)} · {candidate.Actors.Length} affected\n{names}{(candidate.Actors.Length > 3 ? ", …" : "")}\nReforged will create a separate save before the native actor update.";
            }
            preview = candidate;
            return true;
        }

        private static bool IsCandidate(WorldMapNPC actor, ActionKind kind)
        {
            if (actor == null || actor.gameObject.activeInHierarchy != (kind == ActionKind.RefreshValidity))
                return false;
            if (kind != ActionKind.RefreshValidity)
            {
                // Activating the component's GameObject cannot wake an inactive ancestor.
                var parent = actor.transform.parent;
                if (actor.gameObject.activeSelf || (parent != null && !parent.gameObject.activeInHierarchy))
                    return false;
            }
            switch (kind)
            {
                case ActionKind.RespawnHostile: return actor.IsHostileTowardsPlayer();
                case ActionKind.RespawnConditional:
                    var encounter = Encounter.GetValue(actor) as WorldMapEncounterGameDataReference;
                    return (encounter?.Data?.ValidityConditions?.Components?.Count ?? 0) > 0;
                default: return true;
            }
        }

        internal static IEnumerator Apply(Preview preview, Action<DeadfireTravelCheckpoint, string> complete)
        {
            if (preview == null || IsBusy || DeadfireTravel.IsBusy)
            {
                complete(null, "Preview the map action again after the current checkpoint.");
                yield break;
            }
            IsBusy = true;
            DeadfireTravelCheckpoint checkpoint = null;
            string error;
            try
            {
                if (Validate(preview, out error))
                {
                    string saveError = null;
                    yield return DeadfireTravel.CreateCheckpoint("Before map change", (saved, failure) =>
                    {
                        checkpoint = saved;
                        saveError = failure;
                    });
                    error = saveError;
                    if (error == null && !preview.Context.Matches(checkpoint))
                        error = "Deadfire did not verify the original map checkpoint.";
                    if (error == null && Validate(preview, out error))
                    {
                        error = Write(preview);
                        if (error == null && preview.LocalFog != null)
                        {
                            float deadline = Time.realtimeSinceStartup + 6f;
                            while (preview.LocalFog != null && !preview.LocalFog.CompletelyExplored && Time.realtimeSinceStartup < deadline)
                                yield return null;
                            if (preview.LocalFog == null || !preview.LocalFog.CompletelyExplored)
                                error = "Deadfire did not confirm the area reveal. The checkpoint is available.";
                        }
                    }
                }
            }
            finally { IsBusy = false; }
            complete(checkpoint, error);
        }

        private static bool Validate(Preview preview, out string error)
        {
            if (!Read(preview.Kind, out Preview live, out error))
                return false;
            if (!preview.Context.Matches(live.Context) || preview.World != live.World ||
                !ReferenceEquals(preview.LocalFog, live.LocalFog) || !ReferenceEquals(preview.WorldFog, live.WorldFog) ||
                (preview.Actors != null && !preview.Actors.SequenceEqual(live.Actors)))
                return Refuse("The map or actor set changed. Preview the current scene again.", out error);
            return true;
        }

        private static string Write(Preview preview)
        {
            try
            {
                if (preview.Kind == ActionKind.Reveal)
                {
                    if (preview.World)
                        preview.WorldFog.RevealAllFog();
                    else
                        preview.LocalFog.QueueRevealAll();
                    return null;
                }
                foreach (WorldMapNPC actor in preview.Actors)
                {
                    if (preview.Kind == ActionKind.RefreshValidity)
                        Refresh.Invoke(actor, null);
                    else
                    {
                        actor.gameObject.SetActive(true);
                        actor.Spawn();
                        actor.TeleportNPCBack();
                        if (!actor.gameObject.activeInHierarchy)
                            return "Deadfire did not activate every selected actor. The checkpoint is available.";
                    }
                }
                return null;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Reforged could not verify a map action. " + exception.GetType().Name);
                return "Deadfire could not verify the map update. The checkpoint is available.";
            }
        }

        private static bool Refuse(string message, out string error)
        {
            error = message;
            return false;
        }
    }
}
