using System;
using System.Collections;
using System.Collections.Generic;
using Game;
using Game.AI;
using Game.GameData;
using Game.UI;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class DeadfireLocalTravel
    {
        private const float PlacementTolerance = 0.25f;
        private const float StablePositionTolerance = 0.02f;
        private const string CheckpointLabel = "Reforged checkpoint before local travel";

        internal static bool IsBusy { get; private set; }

        internal sealed class Preview
        {
            internal readonly Player Player;
            internal readonly PartyManager Party;
            internal readonly Scene Scene;
            internal readonly Guid MapId, SessionId;
            internal readonly int SceneLoads;
            internal readonly Placement[] Placements;
            internal readonly Vector3? Point;
            internal string MapName { get; }
            internal int PartyCount => Placements.Length;

            internal Preview(Player player, PartyManager party, MapGameData map, Scene scene, Placement[] placements, Vector3? point = null)
            {
                Player = player;
                Party = party;
                Scene = scene;
                MapId = map.ID;
                SessionId = player.SessionID;
                SceneLoads = GameState.NumSceneLoads;
                Placements = placements;
                Point = point;
                MapName = map.GetDisplayName();
            }

            internal bool SameScope(Preview other) => other != null && ReferenceEquals(Player, other.Player) &&
                ReferenceEquals(Party, other.Party) && Scene == other.Scene && MapId == other.MapId &&
                SessionId == other.SessionId && SceneLoads == other.SceneLoads;
        }

        internal sealed class Placement
        {
            internal readonly PartyMember Member;
            internal readonly Mover Mover;
            internal readonly MoveParams Order;
            internal readonly Scene ActorScene;
            internal readonly Vector3 Origin, Goal, Destination;

            internal Placement(PartyMember member, Mover mover, MoveParams order, Vector3 origin, Vector3 goal, Vector3 destination)
            {
                Member = member;
                Mover = mover;
                Order = order;
                ActorScene = member.gameObject.scene;
                Origin = origin;
                Goal = goal;
                Destination = destination;
            }

            internal bool Matches(Placement current, bool checkOrigin) => ReferenceEquals(Member, current.Member) &&
                ReferenceEquals(Mover, current.Mover) && ReferenceEquals(Order, current.Order) && ActorScene == current.ActorScene &&
                Goal.Equals(current.Goal) &&
                Near(Destination, current.Destination, StablePositionTolerance) &&
                (!checkOrigin || Near(Origin, current.Origin, StablePositionTolerance));
        }

        internal static string ActorName(PartyMember member)
        {
            if (member == null) return "Unavailable party member";
            var stats = member.GetComponent<CharacterStats>();
            return stats == null ? member.name : stats.GetName(Game.GameData.Gender.Neuter);
        }

        internal static bool TryPreview(out Preview preview, out string error)
        {
            preview = null;
            if (!TryReadScope(out Player player, out PartyManager party, out MapGameData map, out Scene scene))
                return Refuse("Local travel needs a settled exploration area outside combat and conversations.", out error);

            List<PartyMember> roster = party.GetActivePartyMembers();
            List<PartyMember> selected = party.GetSelectedPartyMembers();
            if (roster.Count == 0 || selected.Count != roster.Count || !roster.Contains(player.GetComponent<PartyMember>()))
                return Refuse("Select the entire active party and issue a ground movement order.", out error);

            var placements = new List<Placement>(roster.Count);
            foreach (PartyMember member in roster)
            {
                if (member == null || !selected.Contains(member) || !TryPlacement(member, out Placement placement))
                    return Refuse(ActorName(member) + (member == null || member.Mover == null ||
                        member.Mover.CannotMove || member.Mover.NavigationBlocked || member.Mover.GoalUnreachable ?
                        " · movement blocked or unavailable." : " · missing, changed or occupied ground destination."), out error);
                foreach (Placement other in placements)
                    if (HorizontallyOverlaps(placement, other))
                        return Refuse("The party destinations overlap. Issue a new formation movement order.", out error);
                placements.Add(placement);
            }

            preview = new Preview(player, party, map, scene, placements.ToArray());
            error = null;
            return true;
        }

        internal static IEnumerator Apply(Preview preview, Action<DeadfireTravelCheckpoint, string> completed)
        {
            if (IsBusy || DeadfireTravel.IsBusy || !Matches(preview, false, out Preview ready))
            {
                completed?.Invoke(null, UI.OverlayLocalization.Text("mark.changed", "The movement order or party changed. Open a fresh preview."));
                yield break;
            }

            IsBusy = true;
            TimeController timer = TimeController.Instance;
            bool takePause = timer != null && !timer.IsPaused && !timer.IsUiPaused;
            DeadfireTravelCheckpoint checkpoint = null;
            string error = null;
            try
            {
                if (takePause)
                    timer.IsUiPaused = true;
                if (timer == null || !timer.IsPaused || !Matches(ready, true, out _))
                    error = UI.OverlayLocalization.Text("mark.pause", "Deadfire could not hold the party and its movement order safely.");
                else
                {
                    yield return DeadfireTravel.CreateCheckpoint(CheckpointLabel, (saved, failure) =>
                    {
                        checkpoint = saved;
                        error = failure;
                    });
                    if (checkpoint == null)
                        error = error ?? UI.OverlayLocalization.Text("mark.noSave", "Deadfire did not confirm the pre-travel checkpoint.");
                    else if (timer == null || !timer.IsPaused || !Matches(ready, true, out Preview confirmed))
                        error = UI.OverlayLocalization.Text("mark.stale", "The party or movement order changed during the checkpoint. The party stayed in place.");
                    else if (!TryCommit(confirmed))
                        error = UI.OverlayLocalization.Text("mark.failed", "Local travel did not finish. Restore the pre-travel checkpoint to return to the saved state.");
                }
            }
            finally
            {
                if (takePause && timer != null && ReferenceEquals(timer, TimeController.Instance) && timer.IsUiPaused)
                    timer.IsUiPaused = false;
                IsBusy = false;
            }
            completed?.Invoke(checkpoint, error);
        }

        private static bool TryReadScope(out Player player, out PartyManager party, out MapGameData map, out Scene scene)
        {
            player = GameState.PlayerCharacter;
            party = PartyManager.Instance;
            map = GameState.Instance?.CurrentMap;
            scene = SceneManager.GetActiveScene();
            FadeManager fade = FadeManager.Instance;
            return GameState.IsMainThread && DeadfireParty.ReadState() == DeadfirePartyState.Ready && !GameState.InCombat &&
                !GameState.HasPendingMap && !GameState.IsCutsceneOrConversationRunning() &&
                GameState.Option?.TrialOfIron == false && ScriptedInteraction.ActiveInteraction == null &&
                !WorldMapGlobal.IsWorldMapActive && map != null && map.ID != Guid.Empty && !map.IsWorldMap() && !map.IsSeaMap &&
                scene.isLoaded && string.Equals(scene.name, map.SceneName, StringComparison.OrdinalIgnoreCase) &&
                player != null && player.SessionID != Guid.Empty && party != null &&
                fade != null && !fade.IsFadeActive() && fade.FadeValue <= 0.01f;
        }

        private static bool TryPlacement(PartyMember member, out Placement placement)
        {
            placement = null;
            if (!member.IsControllable || !member.gameObject.activeInHierarchy || !member.gameObject.scene.IsValid())
                return false;

            Mover mover = member.Mover;
            var stack = member.AIController?.BehaviorStack;
            // Native movement keeps one permanent default behavior below the active order.
            if (mover == null || mover.CannotMove || mover.GoalUnreachable || mover.NavigationBlocked ||
                !(stack?.CurrentBehavior?.AIParams is MoveParams order) || stack.BehaviorCount != 2 ||
                order.TargetObject != null || order.ScriptCallback || order.ForcedPath?.Length > 0 ||
                (order.MovementType != MovementType.Run && order.MovementType != MovementType.Walk))
                return false;

            Vector3 origin = member.transform.position;
            Vector3 goal = order.GetPosition();
            if (!Finite(origin) || !Finite(goal) || Near(origin, goal, PlacementTolerance) ||
                (mover.HasGoal && !Near(mover.Goal, goal, PlacementTolerance)) ||
                !NavMeshUtility.SamplePosition(goal, out NavMeshHit target, PlacementTolerance, mover) ||
                !Near(goal, target.position, PlacementTolerance) || mover.PositionOverlapsWith(target.position, mover) != null)
                return false;

            var path = new NavMeshPath();
            if (!mover.NavMeshCalculatePath(origin, target.position, path) || path.status != NavMeshPathStatus.PathComplete)
                return false;

            placement = new Placement(member, mover, order, origin, goal, target.position);
            return true;
        }

        private static bool Matches(Preview expected, bool checkOrigins, out Preview live)
        {
            live = null;
            if (expected == null || !(expected.Point.HasValue ? TryPoint(expected.Point.Value, out live, out _) :
                TryPreview(out live, out _)) || !expected.SameScope(live) ||
                expected.Placements.Length != live.Placements.Length)
                return false;
            for (int index = 0; index < expected.Placements.Length; index++)
                if (!expected.Placements[index].Matches(live.Placements[index], checkOrigins))
                    return false;
            return true;
        }

        internal static bool CrossesExit(SceneTransition[] walkTransitions, Vector3 from, Vector3 to, float radius)
        {
            foreach (SceneTransition transition in walkTransitions)
            {
                if (transition == null || !transition.gameObject.activeInHierarchy) continue;
                var collider = transition.GetComponent<Collider>();
                var box = collider != null ? collider.bounds :
                    new Bounds(transition.transform.position, new Vector3(2f, 3f, 2f));
                box.Expand(Mathf.Max(0.35f, radius * 2));
                if (box.Contains(to)) return true;
                Vector3 path = to - from;
                if (path.sqrMagnitude > 0.00001f && !box.Contains(from) &&
                    box.IntersectRay(new Ray(from, path.normalized), out float distance) && distance <= path.magnitude)
                    return true;
            }
            return false;
        }

        private static bool TryCommit(Preview preview)
        {
            var anchor = new GameObject("Reforged local travel target") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                foreach (Placement placement in preview.Placements)
                {
                    anchor.transform.SetPositionAndRotation(placement.Destination, placement.Member.transform.rotation);
                    preview.Party.TeleportPartyToLocation(anchor.transform, PartyWaypoint.TeleportStyle.FromProvidedList,
                        new List<PartyMember> { placement.Member });
                    placement.Mover.Stop();
                    if (GameState.InCombat || GameState.HasPendingMap || GameState.IsInSceneTransition ||
                        !Near(placement.Member.transform.position, placement.Destination, StablePositionTolerance))
                        return false;
                }
                CameraControl.Instance?.FocusOnPoint(preview.Player.transform.position);
                return true;
            }
            catch (Exception error)
            {
                Debug.LogWarning("Reforged local travel stopped: " + error.GetType().Name);
                return false;
            }
            finally { UnityEngine.Object.Destroy(anchor); }
        }

        private static bool HorizontallyOverlaps(Placement first, Placement second)
        {
            Vector3 offset = first.Destination - second.Destination;
            offset.y = 0f;
            float radius = first.Mover.Radius + second.Mover.Radius;
            return offset.sqrMagnitude <= radius * radius;
        }

        private static bool Near(Vector3 first, Vector3 second, float tolerance) =>
            (first - second).sqrMagnitude <= tolerance * tolerance;

        private static bool Finite(Vector3 point) => !float.IsNaN(point.sqrMagnitude) && !float.IsInfinity(point.sqrMagnitude);

        private static bool Refuse(string reason, out string error)
        {
            error = reason;
            return false;
        }
    }
}
