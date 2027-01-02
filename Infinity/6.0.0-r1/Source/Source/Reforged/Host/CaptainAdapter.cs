using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Game;
using Game.UI;
using OEIFormats.FlowCharts.Conversations;
using UnityEngine;

namespace InfinityToolkit
{
    public static partial class Hub
    {
        const BindingFlags PrivateField = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        static readonly FieldInfo currentGlobals = typeof(Game.GlobalVariables).GetField("m_data", PrivateField);
        static readonly FieldInfo historyRecords = typeof(LegacyGameHistoryManager).GetField("LegacyGameHistories", PrivateField);
        static readonly FieldInfo imports = typeof(LegacySaveGameImporter).GetField("ExtractedVariables", PrivateField);

        static bool MenuVisible()
        {
            var options = UIOptionsManager.Instance;
            return options != null && options.IsVisible && (InputBlocked == null || !InputBlocked());
        }
        static void ChooseSource()
        {
            if (GameState.IsLoading) { ClearSelection(); Info("Wait for loading to finish."); return; }
            var game = Game.GlobalVariables.Instance;
            if (GameState.IsInGameSession && game != null && Click("Inspect current Deadfire state"))
            {
                // Use the stored dictionary directly. GetVariable returns -1 for missing data.
                var snapshot = currentGlobals.GetValue(game) as Dictionary<string, int>;
                var manager = UILegacyHistoryManager.Instance;
                string marker = manager == null ? "unavailable" : manager.ImportedLegacyHistory() ? "true" : "false";
                var mapped = new Dictionary<string,int>(StringComparer.Ordinal);
                foreach (var p in snapshot)
                    if (Game.GlobalVariables.IsPillars1Variable(p.Key)) mapped.Add(p.Key, p.Value);
                foreach (var k in Game.GameData.SaveGameImportDataGameData.Instance.AbilitiesOrTalentsToSearchFor)
                {
                    int v;
                    if (snapshot.TryGetValue(k.CurrentGameVariableName, out v)) mapped[k.CurrentGameVariableName] = v;
                }
                ReadRecord("Deadfire", mapped, null, "Live legacy globals. Current UI import marker   " + marker +
                    ". This temporary marker cannot certify a past import.");
            }
            if (NativeImportScreen() && Click("Inspect the pending native save import"))
            {
                var snapshot = new Dictionary<string, int>(StringComparer.Ordinal);
                pendingRows.Clear(); pendingValues.Clear(); pendingList=imports.GetValue(null);
                foreach (object row in (IEnumerable)pendingList)
                {
                    pendingRows.Add(row);
                    var t = row.GetType();
                    string k = (string)t.GetField("LegacyVarName", PrivateField).GetValue(row);
                    int v = (int)t.GetField("Value", PrivateField).GetValue(row);
                    snapshot.Add(k, v); pendingValues.Add(k,v);
                }
                if (!PendingUnchanged()) { DropPending(); return; }
                ReadRecord("NativeSelection", snapshot, null, "Pending native extraction. Missing talent checks remain unknown. No import was applied by Infinity.");
            }
            Info("Select a completed save in the game’s import screen to inspect its pending values. Open the native histories list to load presets and custom histories.");
            var list = historyRecords.GetValue(null) as IList;
            if (list == null || list.Count == 0) return;
            for (int i = 0; i < Math.Min(128, list.Count); ++i)
            {
                var h = list[i] as LegacyGameHistory;
                if (h == null) continue;
                string kind = h.CanEdit ? "Editor" : "Preset";
                if (Click(kind + "   /   " + h.Name))
                    ReadRecord(kind, h.LegacyValues, null, h.Name + "   /   Stored history only. Native initialization and ability checks are separate.");
            }
        }
        static void ObserveDialogue()
        {
            var ui = UIConversationManager.Instance;
            if (ui == null || !ui.IsVisible || GameState.IsLoading || !ui.SpeakerBox ||
                !ui.SpeakerBox.gameObject.activeInHierarchy) { EndDialogue(); return; }
            var flow = ui.GetFlowChartPlayer();
            var chart = flow == null ? null : flow.CurrentFlowChart as Conversation;
            var talk = chart == null ? null : flow.CurrentNode as TalkNode;
            if (talk == null) { EndDialogue(); return; }
            var box = ui.SpeakerBox;
            if (manualReply && chart.IsVOPlaying(flow)) { Interrupt(); manualReply=false; }
            Observe(flow, flow.CurrentNodeID, talk, talk.HasVO || !String.IsNullOrEmpty(talk.ExternalVO) || chart.IsVOPlaying(flow),
                () => box.Text, () => box.SpeakerName);
        }
    }
}
