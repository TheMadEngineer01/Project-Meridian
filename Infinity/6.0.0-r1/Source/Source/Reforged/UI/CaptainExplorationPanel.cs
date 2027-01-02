using System;
using Game;
using UnityConsole.Reforged.Deadfire;
using UnityEngine;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private static string FieldRisk => L("field.risk", "Stealth required. Witnesses can move. Inspect only. Taking items can trigger theft.");
        private static string EaseName(int index)
        {
            return index == 0 ? L("desk.default", "Native") : EaseMs[index] + " ms";
        }

        private void ExtraExploration()
        {
            if (!CaptainRules.Here)
            {
                DeskLine(L("explore.load", "Load a saved game before using exploration tools."));
                return;
            }
            if (!ExplorationSession)
            {
                ResetExploration();
                explorationSession = GameState.PlayerCharacter.SessionID;
                explorationScene = GameState.NumSceneLoads;
            }
            string on = L("tool.on", "On"), off = L("tool.off", "Off");
            bool ready = CanOrder && pendingField == null;
            if (!string.IsNullOrEmpty(walkNotice) && Time.unscaledTime < nextWalkNotice) DeskLine(walkNotice);
            DeskLine(L("field.guide", "Select one idle character. Use the mouse outside combat in an unpaused local area. Each order targets one detected object within 4 m. No Trial of Iron."));
            FieldTargets(ready);
            string disarm = L("field.disarm", "Disarm nearest eligible trap");
            string unlock = L("field.lock", "Pick nearest unowned lock · 0 picks");
            string inspect = L("field.inspect", "Inspect unwatched private container");
            Row(disarm, () => PreviewField(FieldAction.Disarm, disarm), null, ready);
            Row(unlock, () => PreviewField(FieldAction.Unlock, unlock), null, ready);
            Row(inspect, () => PreviewField(FieldAction.Inspect, inspect), FieldRisk, ready && guardMode != 2);
            if (fieldSave != null)
            {
                var saved = fieldSave;
                Row(L("character.restore.name", "Restore checkpoint"), () =>
                    AskDesk(saved.Label + "\n" + L("character.restore.warning",
                        "Return to {0}. Restoring discards later progress.", saved.MapName), () =>
                    {
                        if (pendingField != null || saved != fieldSave || !CanOrder) { notice = FieldCancelled; return; }
                        StartCoroutine(DeadfireTravel.Restore(saved, error => { if (error != null) notice = error; }));
                    }), saved.Label, ready);
            }
            Row(L("field.route", "Route around known traps") + " · " + (avoidKnown ? on : off), () =>
            {
                avoidKnown = !avoidKnown;
                nextRoutingCheck = 0;
                if (!avoidKnown) UpdateRouting(true);
            }, L("field.routeHelp", "Prefer safer routes for party members. Detection and pathfinding still apply."), LocalField || avoidKnown);
            string guard = guardMode == 0 ? off : guardMode == 1 ?
                L("field.witness", "Witness risk") : L("field.owned", "All owned");
            Row(L("field.guard", "Block container clicks") + " · " + guard, () => guardMode = (guardMode + 1) % 3,
                FieldRisk, witnessReady && (LocalField || guardMode != 0));
            Row(L("desk.discovery", "Discovery and locks"), () => ShowDesk(Desk.Discovery));
            DeskLine("Manual camera smoothing");
            string easeHelp = L("field.ease", "Manual camera only. Higher values soften motion. Select Native to reset.");
            Row(L("field.pan", "Pan smoothing") + " · " + EaseName(panEase),
                () => panEase = (panEase + 1) % EaseMs.Length, easeHelp, panReady);
            Row(L("field.zoom", "Zoom smoothing") + " · " + EaseName(zoomEase),
                () => { zoomEase = (zoomEase + 1) % EaseMs.Length; manualZoom = null; }, easeHelp, zoomReady);
            Row(L("desk.explore", "Exploration and camera"), () => ShowDesk(Desk.Explore));
            DeskLine("Conversation timing and duplicate scrolling");
            Row(L("field.time", "Measure dialogue delay") + " · " + (samplingDialogue ? on : off), () =>
            {
                if (choiceAt != 0) { abandoned++; DropChoice(); }
                samplingDialogue = !samplingDialogue;
            }, L("field.delayHelp", "Choice to the first active text panel on a later frame. Last 64 samples per voice state. No text recorded."), responseReady);
            Row(L("field.scroll", "Skip slow duplicate focus scrolls") + " · " + (filterScroll ? on : off),
                () => { filterScroll = !filterScroll; previousScrollFrame = -1; },
                L("field.scrollHelp", "Only repeated focus on the same answer within one frame. Choices and voice timing stay native."),
                responseReady && scrollReady);
            if (samplingDialogue || choiceCount > 0 || repeatedScrolls > 0)
            {
                DeskLine(L("field.choices", "Choices {0} · incomplete {1} · scrolls skipped {2}", choiceCount, abandoned, repeatedScrolls));
                DisplaySeries(L("field.voice", "Voice active"), voicedChoices);
                DisplaySeries(L("field.silent", "No voice"), quietChoices);
                Row(L("field.clear", "Clear dialogue measurements"), ResetSignals);
            }
        }

        private void DisplaySeries(string label, LatencySeries values)
        {
            if (values.Count == 0) return;
            DeskLine(label + "  ·  n=" + values.Count + "  ·  p95 " + values.P95.ToString("0.0") +
                " ms  ·  max " + values.Peak.ToString("0.0") + " ms  ·  >50 ms " + values.Stalls);
        }
    }
}
