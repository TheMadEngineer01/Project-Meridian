using System;
using System.Collections;
using System.Globalization;
using UnityConsole.Reforged.Deadfire;
using UnityEngine;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private const string MapValueField = "Reforged.Travel.MapValue";
        private static readonly DeadfireMapTraversal.Setting[] MapSettings =
            (DeadfireMapTraversal.Setting[])Enum.GetValues(typeof(DeadfireMapTraversal.Setting));
        private readonly OverlayEdits mapEdits = new OverlayEdits();
        private DeadfireMapActions.Preview mapActionPreview;
        private DeadfireMapTraversal.Adjustment pendingMapRadius, checkpointMapRadius;
        private DeadfireTravelCheckpoint mapRadiusCheckpoint;
        private DeadfireMapActions.ActionKind mapActorChoice = DeadfireMapActions.ActionKind.RespawnHostile;
        private bool travelMapTab, mapValueEditing, focusMapValue, clearMapFocus, mapValueNeedsCheckpoint, mapTraversalBusy;
        private int mapSettingIndex;
        private string mapValue = string.Empty;

        private DeadfireMapTraversal.Setting SelectedMapSetting => MapSettings[mapSettingIndex];

        private static string MapSettingName(DeadfireMapTraversal.Setting setting)
        {
            switch (setting)
            {
                case DeadfireMapTraversal.Setting.Walking: return "Walking speed";
                case DeadfireMapTraversal.Setting.Sailing: return "Sailing speed";
                case DeadfireMapTraversal.Setting.ShallowWater: return "Shallow-water multiplier";
                case DeadfireMapTraversal.Setting.WalkingFog: return "Walking fog radius";
                case DeadfireMapTraversal.Setting.SailingFog: return "Sailing fog radius";
                case DeadfireMapTraversal.Setting.WalkingDiscovery: return "Walking discovery radius";
                case DeadfireMapTraversal.Setting.SailingDiscovery: return "Sailing discovery radius";
                case DeadfireMapTraversal.Setting.WalkingIdentify: return "Walking identification radius";
                default: return "Sailing identification radius";
            }
        }

        private void RefreshMapValue()
        {
            mapValue = DeadfireMapTraversal.TryRead(SelectedMapSetting, out float current, out _)
                ? current.ToString("0.##", CultureInfo.InvariantCulture) : string.Empty;
        }

        private void ActivateMapControl(TravelControl control)
        {
            switch (control)
            {
                case TravelControl.MapPrevious:
                case TravelControl.MapNext:
                    int step = control == TravelControl.MapNext ? 1 : -1;
                    mapSettingIndex = (mapSettingIndex + step + MapSettings.Length) % MapSettings.Length;
                    RefreshMapValue();
                    break;
                case TravelControl.MapValue: focusMapValue = true; break;
                case TravelControl.PreviewMapValue: PreviewTraversal(); break;
                case TravelControl.UndoMapValue:
                    mapEdits.Undo(out travelStatus);
                    RefreshMapValue();
                    break;
                case TravelControl.RevealMap: PreviewMapAction(DeadfireMapActions.ActionKind.Reveal); break;
                case TravelControl.MapActorAction:
                    mapActorChoice = mapActorChoice == DeadfireMapActions.ActionKind.RefreshValidity
                        ? DeadfireMapActions.ActionKind.RespawnHostile : mapActorChoice + 1;
                    break;
                case TravelControl.PreviewMapActors: PreviewMapAction(mapActorChoice); break;
            }
        }

        private void PreviewTraversal()
        {
            if (!float.TryParse(mapValue, NumberStyles.Float, CultureInfo.InvariantCulture, out float proposed))
            {
                travelStatus = "Enter a numeric map value.";
                return;
            }
            if (!DeadfireMapTraversal.TryPreview(SelectedMapSetting, proposed, out var preview, out travelStatus))
                return;
            mapValueNeedsCheckpoint = (int)preview.Target >= (int)DeadfireMapTraversal.Setting.WalkingFog && preview.After > preview.Before;
            pendingMapRadius = mapValueNeedsCheckpoint ? preview : null;
            string scope = mapValueNeedsCheckpoint ?
                "New discoveries can persist. Reforged will create a separate save before increasing the radius." :
                "This world-map setting applies to the current playthrough session.";
            mapEdits.Stage($"{MapSettingName(preview.Target)} · {preview.Before:0.##} → {preview.After:0.##}\n{scope}",
                (out UndoOverlayEdit undo, out string message) =>
                {
                    undo = null;
                    if (!DeadfireMapTraversal.TryApply(preview, out message))
                        return false;
                    message = "Updated the world-map value.";
                    undo = (out string error) => DeadfireMapTraversal.TryUndo(preview, out error);
                    return true;
                });
            travelFocused = TravelControl.Confirm;
        }

        private void PreviewMapAction(DeadfireMapActions.ActionKind kind)
        {
            if (DeadfireMapActions.TryPreview(kind, out mapActionPreview, out travelStatus))
                travelFocused = TravelControl.Confirm;
        }

        private bool StartMapChange()
        {
            if (mapEdits.HasPreview)
            {
                if (mapValueNeedsCheckpoint)
                    StartCoroutine(CheckpointMapTraversal());
                else
                    ApplyMapTraversal();
                return true;
            }
            if (mapActionPreview == null)
                return false;
            var preview = mapActionPreview;
            ExitTravelControls();
            travelStatus = "Creating the pre-change save…";
            StartCoroutine(DeadfireMapActions.Apply(preview, (checkpoint, error) =>
            {
                if (checkpoint != null)
                    travelCheckpoint = checkpoint;
                travelStatus = error ?? "Deadfire applied the map update.";
                travelFocused = checkpoint == null ? TravelControl.MapTab : TravelControl.Restore;
            }));
            return true;
        }

        private IEnumerator CheckpointMapTraversal()
        {
            mapTraversalBusy = true;
            travelStatus = "Creating the pre-change save…";
            try
            {
                DeadfireTravelCheckpoint checkpoint = null;
                string saveError = null;
                yield return DeadfireTravel.CreateCheckpoint("Before expanding the map radius", (saved, error) =>
                {
                    checkpoint = saved;
                    saveError = error;
                });
                if (checkpoint == null || saveError != null)
                {
                    mapEdits.Cancel();
                    mapValueNeedsCheckpoint = false;
                    pendingMapRadius = null;
                    travelStatus = saveError ?? "Deadfire did not verify the pre-change save.";
                    yield break;
                }
                travelCheckpoint = checkpoint;
                var radius = pendingMapRadius;
                if (ApplyMapTraversal())
                {
                    mapRadiusCheckpoint = checkpoint;
                    checkpointMapRadius = radius;
                }
            }
            finally { mapTraversalBusy = false; }
        }

        private bool ApplyMapTraversal()
        {
            bool changed = mapEdits.Apply(out travelStatus);
            mapValueNeedsCheckpoint = false;
            pendingMapRadius = null;
            travelFocused = mapEdits.HasUndo ? TravelControl.UndoMapValue : TravelControl.MapTab;
            RefreshMapValue();
            return changed;
        }

        private void DrawTravelMap(float x, float y, float width)
        {
            bool editable = DeadfireMapTraversal.TryRead(SelectedMapSetting, out float current, out _);
            DrawTravelButton(new Rect(x, y + 51f, 30f, 26f), TravelControl.MapPrevious, "‹");
            DrawTravelButton(new Rect(x + 37f, y + 51f, 30f, 26f), TravelControl.MapNext, "›");
            GUI.Label(new Rect(x + 79f, y + 52f, width - 79f, 24f),
                editable ? $"{MapSettingName(SelectedMapSetting)} · {current:0.##}" : "World-map settings are available on the world map.", bodyStyle);
            if (editable)
            {
                Rect field = new Rect(x, y + 83f, 86f, 26f);
                if (field.Contains(Event.current.mousePosition))
                    travelHovered = TravelControl.MapValue;
                GUI.SetNextControlName(MapValueField);
                mapValue = GUI.TextField(field, mapValue, 12, entryStyle);
                if (focusMapValue)
                    GUI.FocusControl(MapValueField);
                else if (clearMapFocus && GUI.GetNameOfFocusedControl() == MapValueField)
                    GUIUtility.keyboardControl = 0;
                focusMapValue = clearMapFocus = false;
                mapValueEditing = GUI.GetNameOfFocusedControl() == MapValueField;
                DrawTravelButton(new Rect(x + 94f, y + 83f, 122f, 26f), TravelControl.PreviewMapValue, "Preview value");
                if (mapEdits.HasUndo)
                    DrawTravelButton(new Rect(x + 224f, y + 83f, 95f, 26f), TravelControl.UndoMapValue, "Undo value");
            }
            DrawTravelButton(new Rect(x, y + 126f, 149f, 26f), TravelControl.RevealMap, "Preview map reveal");
            DrawTravelButton(new Rect(x, y + 162f, 210f, 26f), TravelControl.MapActorAction, DeadfireMapActions.Name(mapActorChoice));
            DrawTravelButton(new Rect(x + 218f, y + 162f, 115f, 26f), TravelControl.PreviewMapActors, "Preview actors");
            if (travelCheckpoint != null)
                DrawTravelButton(new Rect(x, y + 199f, 174f, 26f), TravelControl.Restore, "Restore checkpoint");
            GUI.Label(new Rect(x, y + 234f, width, 68f), travelStatus ??
                CaptainArea() + " · Inspect values above. Reveal and actor changes require a separate checkpoint.", helpStyle);
        }
    }
}
