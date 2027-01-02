using Game;
using Game.GameData;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class DeadfireLocalTravel
    {
        internal static bool CanMark() => !IsBusy && !DeadfireTravel.IsBusy &&
            TryReadScope(out _, out _, out _, out _) && !GameState.IsInSceneTransition;

        // Resolve every destination again after the native save. Never move a subset on a planning failure.
        internal static bool TryPoint(Vector3 point, out Preview preview, out string error)
        {
            preview = null;
            error = null;
            if (!Finite(point) || GameState.IsInSceneTransition || FogOfWar.Instance == null ||
                !TryReadScope(out Player player, out PartyManager party, out MapGameData map, out Scene scene))
                return Refuse(UI.OverlayLocalization.Text("mark.area", "Wait for safe exploration on a local map."), out error);
            var roster = party.GetActivePartyMembers();
            if (roster.Count == 0 || !roster.Contains(player.GetComponent<PartyMember>()))
                return Refuse(UI.OverlayLocalization.Text("mark.area", "Wait for safe exploration on a local map."), out error);
            var exits = UnityEngine.Object.FindObjectsOfType<SceneTransition>();
            var placements = new List<Placement>(roster.Count);
            Vector3 shift = point - player.transform.position;
            foreach (PartyMember member in roster)
            {
                // Deadfire keeps the Watcher and active companions under a persistent Unity root.
                // Keep the actual actor scene pinned in Placement.Matches across the save as well.
                if (member == null || !member.gameObject.scene.IsValid() ||
                    (member.gameObject.scene != scene &&
                        (member.gameObject.scene != player.gameObject.scene || member.gameObject.scene.name != "DontDestroyOnLoad")) ||
                    !member.gameObject.activeInHierarchy ||
                    !member.IsControllable || member.IsBusyInScriptedInteraction || member.AIController == null ||
                    member.AIController.InCutscene || member.AIController.BehaviorStack == null ||
                    member.AIController.BehaviorStack.BehaviorCount > 1 || member.Mover == null || member.Mover.HasGoal ||
                    member.Mover.CannotMove || member.Mover.Frozen || member.Mover.NavigationBlocked)
                    return Refuse(UI.OverlayLocalization.Text("mark.idle", "Wait for the entire active party to stop."), out error);
                Mover mover = member.Mover;
                Vector3 start = member.transform.position;
                Vector3 goal = start + shift;
                if (!Finite(goal) || Near(start, goal, PlacementTolerance) ||
                    !NavMeshUtility.SamplePosition(goal, out NavMeshHit target, 0.55f, mover) ||
                    !Near(goal, target.position, 0.55f) || !FogOfWar.IsFullyOrPartiallyVisible(target.position) ||
                    mover.PositionOverlapsWith(target.position, mover) != null ||
                    !SafePath(mover, start, target.position, exits))
                    return PointBlocked(out error);
                var placement = new Placement(member, mover, null, start, goal, target.position);
                foreach (Placement other in placements)
                    if (HorizontallyOverlaps(placement, other)) return PointBlocked(out error);
                placements.Add(placement);
            }
            preview = new Preview(player, party, map, scene, placements.ToArray(), point);
            return true;
        }

        private static bool PointBlocked(out string error) => Refuse(UI.OverlayLocalization.Text("mark.blocked",
            "Choose visible, clear ground reachable by the whole formation without crossing an exit."), out error);

        private static bool SafePath(Mover mover, Vector3 start, Vector3 end, SceneTransition[] exits)
        {
            var path = new NavMeshPath();
            if (!mover.NavMeshCalculatePath(start, end, path) || path.status != NavMeshPathStatus.PathComplete) return false;
            var points = path.corners;
            if (points.Length == 0) return false;
            foreach (Vector3 corner in points)
            {
                if (!Finite(corner) || CrossesExit(exits, start, corner, mover.Radius)) return false;
                start = corner;
            }
            return Near(start, end, PlacementTolerance) && !CrossesExit(exits, start, end, mover.Radius);
        }
    }
}
