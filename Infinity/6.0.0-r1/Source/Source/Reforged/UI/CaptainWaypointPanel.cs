using System;
using System.Collections.Generic;
using Game;
using UnityEngine;
using UnityConsole.Reforged.Deadfire;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private readonly List<Vector3> marks = new List<Vector3>();
        private Guid markOwner, markMap;
        private int markLoad;
        private float cursorDeadline;

        private void ClearWaypoints()
        {
            marks.Clear();
            markOwner = markMap = Guid.Empty;
            cursorDeadline = 0;
        }

        private void TickWaypoints()
        {
            if (marks.Count == 0 && cursorDeadline == 0) return;
            if (GameState.PlayerCharacter == null || GameState.PlayerCharacter.SessionID != markOwner ||
                GameState.NumSceneLoads != markLoad || GameState.Instance?.CurrentMap?.ID != markMap)
            {
                ClearWaypoints();
                return;
            }
            if (cursorDeadline == 0) return;
            if (!IsOpen || desk != Desk.Waypoints || pending != null || !Application.isFocused) { cursorDeadline = 0; return; }
            if (Time.unscaledTime < cursorDeadline) return;
            cursorDeadline = 0;
            Vector3 mouse = Input.mousePosition;
            Camera camera = CameraControl.MainCamera;
            if (camera == null || !camera.pixelRect.Contains(mouse) || bounds.Contains(new Vector2(mouse.x, Screen.height - mouse.y)) ||
                !Physics.Raycast(camera.ScreenPointToRay(mouse), out RaycastHit hit, camera.farClipPlane, LayerMask.GetMask("Walkable")))
            {
                notice = L("mark.miss","Point at open ground outside the window and try again.");
                return;
            }
            PreviewPoint(hit.point);
        }

        private void SetMark(bool cursor)
        {
            if (!DeadfireLocalTravel.CanMark()) { notice = L("mark.area","Wait for safe exploration on a local map."); return; }
            markMap = GameState.Instance.CurrentMap.ID;
            markOwner = GameState.PlayerCharacter.SessionID;
            markLoad = GameState.NumSceneLoads;
            notice = "";
            if (cursor) { cursorDeadline = Time.unscaledTime + 4f; return; }
            Vector3 here = GameState.PlayerCharacter.transform.position;
            if (marks.Count < 8 && !marks.Exists(p => (p-here).sqrMagnitude < 0.0625f)) marks.Add(here);
        }

        private void PreviewPoint(Vector3 point)
        {
            if (!DeadfireLocalTravel.CanMark()) { notice = L("mark.area","Wait for safe exploration on a local map."); return; }
            if (!DeadfireLocalTravel.TryPoint(point, out var plan, out notice)) return;
            AskDesk(L("mark.confirm","Move {0} party members to {1} on {2}? A checkpoint will be saved first. This may trigger events.",
                plan.PartyCount,point.ToString("F1"),plan.MapName), () => {
                    notice = L("rule.saving","Creating the pre-change save…");
                    StartCoroutine(DeadfireLocalTravel.Apply(plan, (saved, error) => {
                        if (saved != null) travelCheckpoint = saved;
                        notice = error ?? L("mark.done","Party moved. Use Travel to restore the checkpoint.");
                    }));
                });
        }

        private void DrawWaypoints()
        {
            DeskLine(L("mark.info","Keep up to eight points until the area reloads. Use Travel to restore the last checkpoint."));
            if (cursorDeadline > 0)
            {
                DeskLine(L("mark.move","Hover over open ground outside the window. Preview in {0} s.",Mathf.CeilToInt(cursorDeadline-Time.unscaledTime)));
                Row(L("desk.cancel","Cancel"), () => cursorDeadline = 0);
                return;
            }
            ControllerPoints();
            Row(L("mark.add","Mark the Watcher’s position"), () => SetMark(false),null,marks.Count < 8);
            Row(L("mark.cursor","Preview cursor destination in 4 seconds"), () => SetMark(true));
            foreach (Vector3 point in marks)
            {
                string value = point.ToString("F1");
                Row(L("action.preview","Preview")+"   "+value, () => PreviewPoint(point));
                string remove = L("mark.forget","Forget waypoint {0}?",value);
                Row(remove, () => AskDesk(remove, () => marks.Remove(point)));
            }
        }
    }
}
