using System;
using System.Collections.Generic;
using UnityEngine;
using OEIFormats.FlowCharts.Conversations;

namespace InfinityToolkit
{
    public static partial class Hub
    {
        static LegacyReport report;
        static string exchange = "", compare = "", detail = "", query = "";
        static readonly SortedDictionary<string, int> values = new SortedDictionary<string, int>(StringComparer.Ordinal);
        static object previousConversation;
        static int previousNode;
        static int previousScene = -1;
        static float earliest;
        static bool reported, voiced;

        internal static void ResetPillars()
        {
            ResetCaptainLines();
            reported = voiced = false;
            previousScene = -1;
            ClearSelection();
            Stop();
        }
        static void ClearSelection()
        {
            ForgetSources(); report = null;
            detail = query = compare = exchange = "";
            values.Clear();
        }
        static void ReadRecord(string source, IDictionary<string, int> input, int? journal, string note)
        {
            report=null; values.Clear(); detail=query=compare="";
            comparison.Remove(source);
            if (input == null || input.Count > 8192) { detail = "Source unavailable."; return; }
            foreach (var p in input) values.Add(p.Key, p.Value);
            int n;
            report = new LegacyReport(source, Version, values.TryGetValue(LegacyReport.Decision, out n) ? n : (int?)null, journal);
            comparison[source]=report;
            detail = note;
        }
        internal static void LegacyHistory()
        {
            Info("Read-only comparison. The Toolkit never applies a history, changes a save or marks an import successful.");
            if (!optedIn) { Info("Enable story spoilers in Overview to inspect these records."); return; }
            try { ChooseSource(); CompareSources(); }
            catch (ExitGUIException) { throw; }
            catch (Exception) { ClearSelection(); detail = "This source is unavailable. Wait for the game to finish loading."; }
            if (!String.IsNullOrEmpty(detail)) Info(detail);
            if (report == null) return;
            string reason=report.Error();
            if (reason!=null) { Info(reason+" Outcome unknown."); return; }
            Info("Snapshot   /   "+report.Summary());
            if (Click("Export minimal JSON to comparison field")) { exchange=report.Export(); compare=""; comparison.Remove("Watcher"); }
            Info("Search the " + values.Count + " observed keys. Showing the first 20 matches.");
            query = GUILayout.TextField(query, 100);
            int count = 0;
            foreach (var p in values)
            {
                if (p.Key.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0) continue;
                Info(p.Key + "   " + p.Value);
                if (++count == 20) break;
            }
            if (count == 0) Info("No matching key. Missing values remain unknown.");
        }

        internal static void DrawPillars()
        {
            if (InspectReward==null) InspectReward=PillarsReward.Inspect;
            if (RewardAction==null) RewardAction=PillarsReward.Review;
            if (Event.current != null && Event.current.type == EventType.Layout)
            {
                int scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
                if (previousScene != scene)
                {
                    EndDialogue();
                    ClearSelection();
                    PillarsReward.Reset();
                    previousScene = scene;
                }
                try { BeforeDialogue();
                    if (Game.GameState.IsLoading || Game.GameState.HasPendingMap ||
                        (!automatic && !remember && !manualReply)) EndDialogue();
                    else ObserveDialogue(); }
                     catch (Exception) { EndDialogue(); }
            }
            Draw();
        }
    }
}
