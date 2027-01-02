using System;
using System.Collections.Generic;
using Game;
using UnityConsole.Reforged.Deadfire;
using UnityEngine;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private enum TravelControl
        {
            Locations, TimeTab, Destination, PreviousEntrance, NextEntrance, ChooseRoute,
            ChooseLocal, Restore, Slow, Normal, Fast, UndoTime, Confirm, Cancel,
            MapTab, MapPrevious, MapNext, MapValue, PreviewMapValue, UndoMapValue, RevealMap, MapActorAction, PreviewMapActors,
            Slower, Faster, Pause, GameplayShortcuts, Spoilers, Waypoints, Transit
        }

        private sealed class TravelDestination
        {
            internal readonly List<DeadfireTravelRoute> Routes = new List<DeadfireTravelRoute>();
            internal DeadfireTravelRoute First => Routes[0];
            internal string Label => First.DestinationDebugName + "  \"" + First.DestinationName + "\"";
        }

        private static readonly HelpTopic[] TravelTopics =
        {
            new HelpTopic("travel.locations", "Locations", "Browse the installed travel destinations and exact entrances."),
            new HelpTopic("travel.time", "Time", "Change the game's speed through native controls while respecting its existing pause."),
            new HelpTopic("travel.destination", "Destination", "Choose a map by its developer ID and localized name."),
            new HelpTopic("travel.entrance.previous", "Previous arrival point", "Select the previous verified entrance on this map."),
            new HelpTopic("travel.entrance.next", "Next arrival point", "Select the next verified entrance on this map."),
            new HelpTopic("travel.route", "Preview this entrance", "Check the exact destination and native arrival point before travel."),
            new HelpTopic("travel.local", "Preview Move Destination", "Select the party and issue a ground movement order. Reforged checks the party's destinations and saves before moving them."),
            new HelpTopic("travel.restore", "Restore checkpoint", "Preview returning to the pre-travel save created by Reforged."),
            new HelpTopic("travel.time.slow", "Slow", "Preview half-speed play."),
            new HelpTopic("travel.time.normal", "Normal", "Preview normal-speed play."),
            new HelpTopic("travel.time.fast", "Fast", "Preview double-speed play."),
            new HelpTopic("travel.time.undo", "Undo time preset", "Restore the prior local and combat speed settings."),
            new HelpTopic("travel.confirm", "Confirm change", "Confirm the destination, restore, or time preset shown in the preview."),
            new HelpTopic("travel.cancel", "Cancel", "Discard the preview."),
            new HelpTopic("travel.map", "Map", "Adjust native world-map movement and radii, reveal fog, or manage authored world-map actors."),
            new HelpTopic("travel.map.previous", "Previous traversal setting", "Choose the previous native map value."),
            new HelpTopic("travel.map.next", "Next traversal setting", "Choose the next native map value."),
            new HelpTopic("travel.map.value", "Map value", "Enter the proposed world-map parameter."),
            new HelpTopic("travel.map.preview", "Preview map value", "Review the current and proposed parameter before applying."),
            new HelpTopic("travel.map.undo", "Undo map value", "Restore the prior world-map parameter."),
            new HelpTopic("travel.map.reveal", "Reveal map", "Preview revealing fog for the current map with a recovery save."),
            new HelpTopic("travel.map.actors", "World-map actor action", "Cycle through native respawn and validity checks for world-map actors."),
            new HelpTopic("travel.map.actors.preview", "Preview actor action", "Review how many world-map actors will be affected and create a recovery save."),
            new HelpTopic("travel.time.slower", "Decrease speed", "Preview slowing time by one quarter, within the supported range."),
            new HelpTopic("travel.time.faster", "Increase speed", "Preview speeding time up by one quarter, within the supported range."),
            new HelpTopic("travel.time.pause", "Pause or resume", "Preview changing the native player pause while Deadfire allows it."),
            new HelpTopic("travel.shortcuts", "Gameplay shortcuts", "Ctrl+Alt+1/2/3 previews slow/normal/fast. 4/5 changes speed, 6 previews pause, 7 movement, 8 party recovery, and 9 ability resources."),
            new HelpTopic("travel.unseen", "Show unvisited locations", "Spoilers. Include installed entrances outside locations observed in this session."),
            new HelpTopic("travel.waypoints", "Waypoints", "Open local waypoint management."),
            new HelpTopic("travel.transit", "Travel speeds", "Open map speed and turn-based stride controls.")
        };

        private readonly List<TravelDestination> travelDestinations = new List<TravelDestination>();
        private readonly List<int> travelFiltered = new List<int>();
        private const string TravelSearchField = "Reforged.Travel.Search";
        private TravelControl? travelFocused, travelHovered;
        private DeadfireTravelPreview travelPreview;
        private DeadfireLocalTravel.Preview localTravelPreview;
        private DeadfireTravelCheckpoint travelCheckpoint;
        private readonly OverlayEdits timeEdits = new OverlayEdits();
        private bool travelRestorePreview, travelTimeTab, travelPickerOpen, travelSearchFocused;
        private int travelPlaceIndex, travelEntranceIndex, travelPendingPlace;
        private Vector2 travelPickerScroll;
        private string travelStatus, travelSearch = string.Empty;

        private bool InTravelPreview => travelPreview != null || localTravelPreview != null || travelRestorePreview || timeEdits.HasPreview ||
            mapActionPreview != null || mapEdits.HasPreview;
        private bool IsTravelReady => snapshot != null && snapshot.State == DeadfirePartyState.Ready;
        private TravelDestination SelectedDestination =>
            travelDestinations.Count == 0 ? null : travelDestinations[travelPlaceIndex];
        private DeadfireTravelRoute SelectedRoute => SelectedDestination?.Routes[travelEntranceIndex];

        private HelpTopic TravelHelp
        {
            get
            {
                TravelControl? control = pointerHelp ? travelHovered : travelFocused;
                if (travelPickerOpen)
                    return TravelTopics[(int)TravelControl.Destination];
                return control.HasValue ? TravelTopics[(int)control.Value] : null;
            }
        }

        private void RefreshTravel()
        {
            timeEdits.ClearStaleUndo();
            mapEdits.ClearStaleUndo();
            ObserveCaptainMap();
            Guid previousMap = SelectedDestination?.First.DestinationMapId ?? Guid.Empty;
            string previousEntrance = SelectedRoute?.Key;
            travelDestinations.Clear();
            travelPlaceIndex = 0;
            travelEntranceIndex = 0;
            if (!IsTravelReady)
                return;
            var byMap = new Dictionary<Guid, TravelDestination>();
            foreach (DeadfireTravelRoute route in DeadfireTravel.ReadRoutes())
            {
                if (!CaptainRouteVisible(route)) continue;
                if (!byMap.TryGetValue(route.DestinationMapId, out TravelDestination destination))
                {
                    destination = new TravelDestination();
                    byMap.Add(route.DestinationMapId, destination);
                    if (route.DestinationMapId == previousMap)
                        travelPlaceIndex = travelDestinations.Count;
                    travelDestinations.Add(destination);
                }
                if (string.Equals(route.Key, previousEntrance, StringComparison.Ordinal))
                    travelEntranceIndex = destination.Routes.Count;
                destination.Routes.Add(route);
            }
        }

        private void ExitTravelControls()
        {
            travelPreview = null;
            localTravelPreview = null;
            travelRestorePreview = false;
            timeEdits.Cancel();
            mapEdits.Cancel();
            mapActionPreview = null;
            mapValueNeedsCheckpoint = false;
            pendingMapRadius = null;
            mapValueEditing = false;
            focusMapValue = false;
            travelPickerOpen = false;
            travelSearchFocused = false;
            travelFocused = null;
            travelHovered = null;
        }

        private bool NavigateTravel(OverlayNavigation direction)
        {
            if (!IsTravelReady)
                return false;
            if (travelPickerOpen)
            {
                switch (direction)
                {
                    case OverlayNavigation.Left when travelSearchFocused:
                    case OverlayNavigation.Right when travelSearchFocused:
                        break;
                    case OverlayNavigation.Up:
                    case OverlayNavigation.Down:
                        int step = direction == OverlayNavigation.Up ? -1 : 1;
                        if (travelFiltered.Count > 0)
                            travelPendingPlace = (travelPendingPlace + step + travelFiltered.Count) % travelFiltered.Count;
                        break;
                    case OverlayNavigation.Accept:
                        if (travelFiltered.Count > 0)
                            ChooseCaptainEntrance(travelPendingPlace);
                        break;
                    case OverlayNavigation.Back:
                    case OverlayNavigation.Left:
                        travelPickerOpen = false;
                        travelSearchFocused = false;
                        break;
                }
                return true;
            }
            if (!travelFocused.HasValue)
            {
                if (direction != OverlayNavigation.Right || !TravelEnabled(TravelControl.Locations))
                    return false;
                travelFocused = travelMapTab ? TravelControl.MapTab : travelTimeTab ? TravelControl.TimeTab : TravelControl.Locations;
                return true;
            }
            if (mapValueEditing)
            {
                if (direction == OverlayNavigation.Accept || direction == OverlayNavigation.Back)
                {
                    mapValueEditing = false;
                    clearMapFocus = true;
                }
                return true;
            }
            switch (direction)
            {
                case OverlayNavigation.Up:
                case OverlayNavigation.Down:
                case OverlayNavigation.Right:
                    int start = (int)travelFocused.Value;
                    int step = direction == OverlayNavigation.Up ? -1 : 1;
                    for (int offset = 1; offset <= TravelTopics.Length; offset++)
                    {
                        var next = (TravelControl)((start + step * offset + TravelTopics.Length) % TravelTopics.Length);
                        if (!TravelEnabled(next))
                            continue;
                        travelFocused = next;
                        break;
                    }
                    return true;
                case OverlayNavigation.Accept:
                    ActivateTravel(travelFocused.Value);
                    return true;
                case OverlayNavigation.Back:
                case OverlayNavigation.Left:
                    if (InTravelPreview)
                        ActivateTravel(TravelControl.Cancel);
                    else
                        travelFocused = null;
                    return true;
                default:
                    return false;
            }
        }

        private bool TravelUsesTextNavigation(KeyCode key) => section == Control.Travel &&
            ((travelPickerOpen && travelSearchFocused) || mapValueEditing) && (key == KeyCode.LeftArrow || key == KeyCode.RightArrow);

        private bool TravelEnabled(TravelControl control)
        {
            if (DeadfireTravel.IsBusy || DeadfireLocalTravel.IsBusy || DeadfireMapActions.IsBusy || mapTraversalBusy)
                return false;
            if (InTravelPreview)
                return control == TravelControl.Confirm || control == TravelControl.Cancel;
            switch (control)
            {
                case TravelControl.Locations:
                case TravelControl.MapTab:
                case TravelControl.TimeTab: return true;
                case TravelControl.Transit: return travelTimeTab;
                case TravelControl.Spoilers:
                case TravelControl.Waypoints: return !travelTimeTab && !travelMapTab;
                case TravelControl.Destination: return !travelTimeTab && !travelMapTab && SelectedDestination != null;
                case TravelControl.PreviousEntrance:
                case TravelControl.NextEntrance: return !travelTimeTab && !travelMapTab && SelectedDestination?.Routes.Count > 1;
                case TravelControl.ChooseRoute: return !travelTimeTab && !travelMapTab && SelectedRoute != null;
                case TravelControl.ChooseLocal: return !travelTimeTab && !travelMapTab && IsTravelReady;
                case TravelControl.Restore: return !travelTimeTab && travelCheckpoint != null;
                case TravelControl.Slow:
                case TravelControl.Normal:
                case TravelControl.Slower:
                case TravelControl.Faster:
                case TravelControl.Pause:
                case TravelControl.GameplayShortcuts:
                case TravelControl.Fast: return travelTimeTab;
                case TravelControl.MapPrevious:
                case TravelControl.MapNext:
                case TravelControl.MapValue:
                case TravelControl.PreviewMapValue:
                case TravelControl.RevealMap:
                case TravelControl.MapActorAction:
                case TravelControl.PreviewMapActors: return travelMapTab;
                case TravelControl.UndoMapValue: return travelMapTab && mapEdits.HasUndo;
                case TravelControl.UndoTime: return travelTimeTab && timeEdits.HasUndo;
                default: return false;
            }
        }

        private void ActivateTravel(TravelControl control)
        {
            if (!TravelEnabled(control))
                return;
            travelFocused = control;
            travelStatus = null;
            switch (control)
            {
                case TravelControl.Locations:
                case TravelControl.TimeTab:
                case TravelControl.MapTab:
                    travelTimeTab = control == TravelControl.TimeTab;
                    travelMapTab = control == TravelControl.MapTab;
                    if (travelMapTab)
                        RefreshMapValue();
                    travelPickerOpen = false;
                    travelSearchFocused = false;
                    break;
                case TravelControl.Transit: OpenFavorite("desk.Explore"); return;
                case TravelControl.Waypoints: OpenFavorite("desk.Waypoints"); return;
                case TravelControl.Spoilers:
                    travelSpoilers = !travelSpoilers;
                    RefreshTravel();
                    break;
                case TravelControl.Destination:
                    travelPickerOpen = true;
                    travelSearch = string.Empty;
                    FilterDestinations();
                    travelPendingPlace = travelFiltered.FindIndex(i => i == travelPlaceIndex);
                    if (travelPendingPlace < 0) travelPendingPlace = 0;
                    else travelPendingPlace += travelEntranceIndex;
                    travelPickerScroll = Vector2.zero;
                    break;
                case TravelControl.PreviousEntrance:
                case TravelControl.NextEntrance:
                    int step = control == TravelControl.NextEntrance ? 1 : -1;
                    int count = SelectedDestination.Routes.Count;
                    travelEntranceIndex = (travelEntranceIndex + step + count) % count;
                    break;
                case TravelControl.ChooseRoute:
                    if (DeadfireTravel.TryPreview(SelectedRoute.Key, out travelPreview, out travelStatus))
                        travelFocused = TravelControl.Confirm;
                    break;
                case TravelControl.ChooseLocal:
                    if (DeadfireLocalTravel.TryPreview(out localTravelPreview, out travelStatus))
                        travelFocused = TravelControl.Confirm;
                    break;
                case TravelControl.Restore:
                    travelRestorePreview = true;
                    travelFocused = TravelControl.Confirm;
                    break;
                case TravelControl.Cancel:
                    ExitTravelControls();
                    break;
                case TravelControl.Slow: PreviewTime(0.5f); break;
                case TravelControl.Normal: PreviewTime(1f); break;
                case TravelControl.Fast: PreviewTime(2f); break;
                case TravelControl.Slower: PreviewTimeStep(-0.25f); break;
                case TravelControl.Faster: PreviewTimeStep(0.25f); break;
                case TravelControl.Pause: PreviewTravelPause(); break;
                case TravelControl.GameplayShortcuts: ToggleGameplayShortcuts(); break;
                case TravelControl.MapPrevious:
                case TravelControl.MapNext:
                case TravelControl.MapValue:
                case TravelControl.PreviewMapValue:
                case TravelControl.UndoMapValue:
                case TravelControl.RevealMap:
                case TravelControl.MapActorAction:
                case TravelControl.PreviewMapActors:
                    ActivateMapControl(control);
                    break;
                case TravelControl.UndoTime:
                    timeEdits.Undo(out travelStatus);
                    break;
                case TravelControl.Confirm:
                    if (timeEdits.HasPreview)
                    {
                        timeEdits.Apply(out travelStatus);
                        travelFocused = timeEdits.HasUndo ? TravelControl.UndoTime : TravelControl.TimeTab;
                    }
                    else if (!StartMapChange())
                        StartTravelChange();
                    break;
            }
        }

        private void SelectDestination(int index)
        {
            if (index != travelPlaceIndex)
                travelEntranceIndex = 0;
            travelPlaceIndex = index;
            travelPickerOpen = false;
            travelSearchFocused = false;
            travelFocused = TravelControl.Destination;
        }

        private void FilterDestinations()
        {
            string query = travelSearch.Trim();
            travelFiltered.Clear();
            matchingEntrances.Clear();
            for (int index = 0; index < travelDestinations.Count; index++)
            {
                var routes = travelDestinations[index].Routes;
                for (int entrance = 0; entrance < routes.Count; entrance++)
                {
                    if (!RouteMatch(routes[entrance], query)) continue;
                    travelFiltered.Add(index);
                    matchingEntrances.Add(entrance);
                }
            }
            travelPendingPlace = 0;
            travelPickerScroll = Vector2.zero;
        }

        private void PreviewTime(float speed)
        {
            if (!DeadfireTime.TryPreview(speed, out DeadfireTime.Preview preview, out travelStatus))
                return;
            timeEdits.Stage($"Exploration speed {preview.LocalSpeed:0.##}× → {speed:0.##}×\nCombat speed {preview.CombatSpeed:0.##}× → {speed:0.##}×\nNative pause {preview.IsPaused} · player pause {preview.PlayerPaused}. Speed changes preserve pause.",
                (out UndoOverlayEdit restore, out string message) =>
                {
                    restore = null;
                    if (!DeadfireTime.TryApply(preview, out message))
                        return false;
                    message = $"Set time preset to {speed:0.##}×.";
                    restore = (out string undoMessage) =>
                    {
                        if (!DeadfireTime.TryUndo(preview, out undoMessage))
                            return false;
                        undoMessage = "Restored the prior exploration and combat speeds.";
                        return true;
                    };
                    return true;
                });
            travelFocused = TravelControl.Confirm;
        }

        private void PreviewTimeStep(float step) => PreviewTime(Mathf.Clamp(TimeController.TimeScale + step, 0.25f, 4f));

        private void PreviewTravelPause()
        {
            if (!DeadfireTime.TryPreviewPause(out DeadfireTime.Preview preview, out travelStatus))
                return;
            timeEdits.Stage(preview.PlayerPaused ? "Resume the native player pause." : "Pause the game with Deadfire's player pause.",
                (out UndoOverlayEdit undo, out string message) =>
                {
                    undo = null;
                    if (!DeadfireTime.TryApply(preview, out message))
                        return false;
                    message = preview.PlayerPaused ? "Resumed play." : "Paused play.";
                    undo = (out string error) => DeadfireTime.TryUndo(preview, out error);
                    return true;
                });
            travelFocused = TravelControl.Confirm;
        }

        private void StartTravelChange()
        {
            if (travelRestorePreview)
            {
                DeadfireTravelCheckpoint checkpoint = travelCheckpoint;
                bool restoreRadius = ReferenceEquals(checkpoint, mapRadiusCheckpoint) && checkpointMapRadius != null;
                if (restoreRadius && !DeadfireMapTraversal.TryRestoreBeforeCheckpoint(checkpointMapRadius, out travelStatus))
                {
                    travelRestorePreview = false;
                    travelFocused = TravelControl.Restore;
                    return;
                }
                ExitTravelControls();
                travelStatus = "Restoring your pre-travel save…";
                StartCoroutine(DeadfireTravel.Restore(checkpoint, error =>
                {
                    travelStatus = error ?? $"Returned to {checkpoint.MapName}.";
                    if (error == null)
                    {
                        travelCheckpoint = null;
                        if (restoreRadius)
                        {
                            mapRadiusCheckpoint = null;
                            checkpointMapRadius = null;
                        }
                    }
                }));
                return;
            }

            if (localTravelPreview != null)
            {
                DeadfireLocalTravel.Preview local = localTravelPreview;
                ExitTravelControls();
                travelStatus = "Creating the pre-travel save checkpoint…";
                StartCoroutine(DeadfireLocalTravel.Apply(local, (checkpoint, error) =>
                {
                    if (checkpoint != null)
                        travelCheckpoint = checkpoint;
                    travelStatus = error ?? "Moved the party to its movement destination.";
                }));
                return;
            }

            DeadfireTravelPreview preview = travelPreview;
            ExitTravelControls();
            travelStatus = "Creating the pre-travel save checkpoint…";
            StartCoroutine(DeadfireTravel.Travel(preview, (checkpoint, error) =>
            {
                if (checkpoint != null)
                    travelCheckpoint = checkpoint;
                travelStatus = error ?? $"Arrived at {preview.Route.EntranceName}.";
            }, stage => travelProgress = stage));
        }

        private void DrawTravel(Rect area)
        {
            travelHovered = null;
            const float pad = 13f;
            float x = area.x + pad;
            float y = area.y;
            float width = area.width - 2f * pad;
            if (!IsTravelReady)
            {
                GUI.Label(new Rect(x, y + 12f, width, 54f), L("travel.load", "Load a game to use Travel."), helpStyle);
                return;
            }
            if (InTravelPreview)
            {
                string title = timeEdits.HasPreview ? L("travel.preview.time", "Preview time control") :
                    mapEdits.HasPreview || mapActionPreview != null ? L("travel.preview.map", "Preview map change") :
                    travelRestorePreview ? L("checkpoint.preview", "Preview checkpoint restore") : L("travel.preview", "Preview travel");
                GUI.Label(new Rect(x, y + 8f, width, 29f), title, headingStyle);
                string description = timeEdits.HasPreview ? timeEdits.Description : mapEdits.HasPreview ? mapEdits.Description :
                    mapActionPreview != null ? mapActionPreview.Text : travelRestorePreview
                    ? travelCheckpoint.Label + "\n" + L("character.restore.warning", "Return to {0}. Restoring discards later progress.", travelCheckpoint.MapName) +
                        (ReferenceEquals(travelCheckpoint, mapRadiusCheckpoint) ? "\n" +
                            L("travel.radius.restore", "The session's map radius returns to its prior value.") : string.Empty)
                    : localTravelPreview != null
                    ? $"{localTravelPreview.MapName} · {localTravelPreview.PartyCount} party {(localTravelPreview.PartyCount == 1 ? "member" : "members")}\nMove the party to its current ground destinations.\nReforged will create a separate save before moving the party."
                    : $"{travelPreview.SourceName} → {travelPreview.Route.DestinationName}\n{travelPreview.Route.EntranceName} · {travelPreview.Route.EntryObjectName}\n" +
                        L("travel.checkpoint.first", "Reforged will create a separate save before moving the party.");
                if (localTravelPreview != null) description += "\n" + MovementReview(localTravelPreview);
                if (travelPreview != null) description += "\nAccess conditions unknown. A script may redirect arrival.";
                if (mapActionPreview != null || mapEdits.HasPreview) description = CaptainArea() + "\n" + description;
                float reviewY = Mathf.Max(132f, Mathf.Min(320f, area.height - 40f));
                DrawWorldReview(new Rect(x, y + 43f, width, reviewY - 48f), description);
                DrawTravelButton(new Rect(x, y + reviewY, 100f, 29f), TravelControl.Confirm,
                    timeEdits.HasPreview || mapEdits.HasPreview || mapActionPreview != null ? "Apply" :
                    travelRestorePreview ? "Restore" : localTravelPreview != null ? "Move" : "Travel");
                DrawTravelButton(new Rect(x + 108f, y + reviewY, 91f, 29f), TravelControl.Cancel, "Cancel");
                return;
            }

            float tabWidth = Mathf.Min(115f, (width - 16f) / 3f);
            DrawTravelButton(new Rect(x, y + 8f, tabWidth, 28f), TravelControl.Locations,
                L("travel.locations.name", "Locations"), !travelTimeTab && !travelMapTab);
            DrawTravelButton(new Rect(x + tabWidth + 8f, y + 8f, tabWidth, 28f), TravelControl.TimeTab,
                L("travel.time.name", "Time"), travelTimeTab);
            DrawTravelButton(new Rect(x + 2f * (tabWidth + 8f), y + 8f, tabWidth, 28f), TravelControl.MapTab,
                L("travel.map.name", "Map"), travelMapTab);
            if (travelMapTab)
            {
                DrawTravelMap(x, y, width);
                return;
            }
            if (travelTimeTab)
            {
                DrawTimePresets(x, y, width);
                return;
            }
            if (travelPickerOpen)
            {
                GUI.Label(new Rect(x, y + 47f, 140f, 25f), L("travel.search", "Search maps"), bodyStyle);
                GUI.SetNextControlName(TravelSearchField);
                string query = GUI.TextField(new Rect(x + 142f, y + 47f, width - 142f, 25f), travelSearch, 80, entryStyle);
                travelSearchFocused = GUI.GetNameOfFocusedControl() == TravelSearchField;
                if (!string.Equals(query, travelSearch, StringComparison.Ordinal))
                {
                    travelSearch = query;
                    FilterDestinations();
                }
                DrawDestinationPicker(new Rect(x, y + 81f, width, Mathf.Max(40f, area.height - 92f)));
                return;
            }

            TravelDestination destination = SelectedDestination;
            float travelButtonWidth = (width - 8f) / 2f;
            if (destination != null)
            {
                DrawTravelButton(new Rect(x, y + 49f, width, 28f), TravelControl.Destination, destination.Label + "  ▾");
                GUI.Label(new Rect(x, y + 92f, width, 23f), L("travel.arrival", "Arrival point"), headingStyle);
                DrawTravelButton(new Rect(x, y + 119f, 32f, 27f), TravelControl.PreviousEntrance, "‹");
                DrawTravelButton(new Rect(x + 39f, y + 119f, 32f, 27f), TravelControl.NextEntrance, "›");
                GUI.Label(new Rect(x + 82f, y + 119f, width - 82f, 27f), SelectedRoute.EntranceName, bodyStyle);
                DrawTravelButton(new Rect(x, y + 157f, travelButtonWidth, 29f), TravelControl.ChooseRoute,
                    L("travel.preview", "Preview travel"));
            }
            DrawTravelButton(new Rect(destination == null ? x : x + travelButtonWidth + 8f, y + 157f,
                travelButtonWidth, 29f), TravelControl.ChooseLocal, L("travel.preview.move", "Preview movement"));
            if (travelCheckpoint != null)
                DrawTravelButton(new Rect(x, y + 195f, (width - 16f) / 3f, 29f), TravelControl.Restore,
                    L("character.restore.name", "Restore checkpoint"));
            float links = (width - 16f) / 3f;
            DrawTravelButton(new Rect(x + links + 8, y + 195, links, 29), TravelControl.Spoilers,
                travelSpoilers ? "Hide spoilers" : "Show unvisited (spoilers)");
            DrawTravelButton(new Rect(x + links * 2 + 16, y + 195, links, 29), TravelControl.Waypoints, "Waypoints");
            string itinerary = (travelProgress == null ? "" : travelProgress + "\n") +
                (travelStatus == null ? "" : travelStatus + "\n") + CaptainArea() +
                (destination == null ? " · No matching entrances." : " → " + destination.First.DestinationName +
                " · " + SelectedRoute.EntranceName) +
                "\nInstalled maps only. Missing expansion maps are omitted. Story access unknown." +
                (travelSpoilers ? "" : " Only maps observed this session are listed.");
            DrawWorldReview(new Rect(x, y + 232, width, Mathf.Max(34, area.height - 237)), itinerary);
        }

        private void DrawDestinationPicker(Rect area)
        {
            if (travelFiltered.Count == 0)
            {
                GUI.Label(new Rect(area.x, area.y, area.width, 32f), L("travel.maps.none", "No matching maps."), helpStyle);
                return;
            }
            const float rowHeight = 31f;
            float contentHeight = travelFiltered.Count * rowHeight;
            float contentWidth = area.width - (contentHeight > area.height ? 16f : 0f);
            float focusRow = travelPendingPlace * rowHeight;
            if (!pointerHelp)
                travelPickerScroll.y = Mathf.Clamp(travelPickerScroll.y,
                    Mathf.Max(0f, focusRow + rowHeight - area.height), focusRow);
            travelPickerScroll = GUI.BeginScrollView(area, travelPickerScroll, new Rect(0f, 0f, contentWidth, contentHeight));
            try
            {
                for (int index = 0; index < travelFiltered.Count; index++)
                {
                    var row = new Rect(0f, index * rowHeight, contentWidth, 28f);
                    bool over = row.Contains(Event.current.mousePosition);
                    Fill(row, over || (!pointerHelp && index == travelPendingPlace) ? Selection : Panel);
                    var destination = travelDestinations[travelFiltered[index]];
                    string label = destination.Label + " · " + destination.Routes[matchingEntrances[index]].EntranceName;
                    if (!GUI.Button(row, new GUIContent(label, label), buttonStyle))
                        continue;
                    ChooseCaptainEntrance(index);
                    break;
                }
            }
            finally { GUI.EndScrollView(); }
        }

        private void DrawTimePresets(float x, float y, float width)
        {
            GUI.Label(new Rect(x, y + 51f, width, 25f), L("caption.timePresets", "Time presets"), headingStyle);
            if (TimeController.Instance != null && GameState.Option != null)
            {
                string speed = TimeController.Instance.IsPaused ? "Paused" : $"{UnityEngine.Time.timeScale:0.##}× effective";
                GUI.Label(new Rect(x, y + 83f, width, 23f),
                    $"{speed} · {TimeController.TimeScale:0.##}× exploration · {GameState.Option.CombatSpeed:0.##}× combat", helpStyle);
            }
            float choiceWidth = Mathf.Min(105f, (width - 16f) / 3f);
            DrawTravelButton(new Rect(x, y + 119f, choiceWidth, 28f), TravelControl.Slow, "0.5× Slow");
            DrawTravelButton(new Rect(x + choiceWidth + 8f, y + 119f, choiceWidth, 28f), TravelControl.Normal, "1× Normal");
            DrawTravelButton(new Rect(x + 2f * (choiceWidth + 8f), y + 119f, choiceWidth, 28f), TravelControl.Fast, "2× Fast");
            DrawTravelButton(new Rect(x, y + 158f, choiceWidth, 27f), TravelControl.Slower, "−0.25×");
            DrawTravelButton(new Rect(x + choiceWidth + 8f, y + 158f, choiceWidth, 27f), TravelControl.Faster, "+0.25×");
            DrawTravelButton(new Rect(x + 2f * (choiceWidth + 8f), y + 158f, choiceWidth, 27f), TravelControl.Pause,
                TimeController.Instance?.IsPlayerPaused == true ? "Resume" : "Pause");
            if (timeEdits.HasUndo)
                DrawTravelButton(new Rect(x, y + 193f, 85f, 27f), TravelControl.UndoTime, "Undo");
            DrawTravelButton(new Rect(x + 95f, y + 193f, Mathf.Min(width - 95f, 185f), 27f),
                TravelControl.GameplayShortcuts, GameplayShortcutsEnabled ? "Gameplay shortcuts · On" : "Gameplay shortcuts · Off");
            DrawTravelButton(new Rect(x, y + 228f, width, 27f), TravelControl.Transit,
                "World speed " + worldPercent + "%  ·  Turn-based stride " + stridePercent + "%");
            GUI.Label(new Rect(x, y + 260f, width, 72f), travelStatus ??
                "Undo restores the last matching clock change. Existing pause sources remain independent.", helpStyle);
        }

        private void DrawTravelButton(Rect rect, TravelControl control, string label, bool selected = false)
        {
            bool over = rect.Contains(Event.current.mousePosition);
            if (over)
                travelHovered = control;
            bool active = TravelEnabled(control);
            Fill(rect, active && (selected || over || (!pointerHelp && travelFocused == control)) ? Selection : Panel);
            bool previous = GUI.enabled;
            bool clicked;
            try
            {
                GUI.enabled = previous && active;
                clicked = GUI.Button(rect, new GUIContent(LocalAction(label, rect, buttonStyle), TravelTopics[(int)control].Description), buttonStyle);
            }
            finally { GUI.enabled = previous; }
            if (clicked)
                ActivateTravel(control);
        }
    }
}
