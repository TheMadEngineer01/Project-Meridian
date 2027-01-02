using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Game;
using Game.UI;
using UnityEngine;
using OEIFormats.FlowCharts.Conversations;

namespace InfinityToolkit
{
    public static partial class Hub
    {
        static string branch="", priorName="", priorText="", priorId="";
        static bool loadingSave, manualReply;
        static Guid captainId;
        static string loadedName;
        static int lastLoadCount;
        static string SnapshotName { get { return Project+"."+branch+".dialogue.tsv"; } }

        static void CaptainSession()
        {
            bool loading=GameState.IsLoading || GameState.HasPendingMap;
            if (loading) { EndDialogue(); ClearSelection(); }
            bool load=GameState.LoadedGame;
            var player=GameState.PlayerCharacter;
            if (loading || player==null || !GameState.IsInGameSession)
            {
                if (load && !loadingSave) ResetCaptainLines();
                if (!loading && !GameState.IsInGameSession && branch.Length>0) ResetCaptainLines();
                loadingSave=load;
                return;
            }
            if (player.SessionID!=captainId || loadedName!=GameState.LoadedFileName ||
                (load && !loadingSave) || GameState.NumSceneLoads<lastLoadCount)
            {
                ResetCaptainLines();
                captainId=player.SessionID; loadedName=GameState.LoadedFileName;
                branch=CaptainReadPolicy.Branch(captainId,loadedName);
            }
            lastLoadCount=GameState.NumSceneLoads;
            loadingSave=load;
        }
        static void ResetCaptainLines()
        {
            branch=""; captainId=Guid.Empty; loadedName=null;
            EndDialogue();
            ClearSelection();
            ClearAccessFocus();
            lines.Clear();
            speaker="";
            edited=Narration.For("").Copy();
            Interrupt();
        }
        static void BeforeDialogue()
        {
            CaptainSession();
            if (!optedIn && (report!=null || comparison.Count!=0 || exchange.Length>0)) ClearSelection();
            if (comparison.ContainsKey("NativeSelection") && !PendingUnchanged()) DropPending();
        }
        static void EndDialogue()
        {
            if (manualReply || (previousConversation!=null && (voiced || reported))) Interrupt();
            manualReply=false;
            previousConversation=null;
            priorName=priorText=priorId="";
            reported=voiced=false;
        }
        static void Observe(object conversation,int node,TalkNode talk,bool native,Func<string> text,Func<string> speakerName)
        {
            if (conversation==null || talk==null) { EndDialogue(); return; }
            if (talk.IsQuestionNode && !manualReply) { EndDialogue(); return; }
            string name=talk.HideSpeaker ? "" : speakerName() ?? "";
            string id=talk.HideSpeaker || talk.SpeakerGuid==Guid.Empty ? "" : talk.SpeakerGuid.ToString("D");
            string line=text() ?? "";
            if (!ReferenceEquals(previousConversation,conversation) || previousNode!=node ||
                priorId!=id || priorName!=name || priorText!=line)
            {
                if (previousConversation!=null) EndDialogue();
                previousConversation=conversation;
                previousNode=node;
                priorId=id; priorName=name; priorText=line;
                earliest=Time.realtimeSinceStartup+.35f;
            }
            if (native && !voiced)
            {
                Interrupt();
                voiced=true;
                if (reported && remember && lines.Count>0 && lines[lines.Count-1].Text==line)
                    lines[lines.Count-1].Native=true;
            }
            if (talk.IsQuestionNode || reported || line.Length==0 || Time.realtimeSinceStartup<earliest) return;
            Line(id,name,line,voiced);
            reported=true;
        }
        static string CaptainReply()
        {
            try
            {
                var ui=UIConversationManager.Instance;
                if (GameState.IsLoading || GameState.HasPendingMap || ui==null || !ui.IsVisible ||
                    !ui.ResponseBox || !ui.ResponseBox.gameObject.activeInHierarchy || VisibleReader.Typing()) return "";
                var flow=ui.GetFlowChartPlayer();
                var chart=flow==null ? null : flow.CurrentFlowChart as Conversation;
                if (chart==null || chart.IsVOPlaying(flow)) return "";
                var talk=flow.CurrentNode as TalkNode;
                string name=readName && talk!=null && !talk.HideSpeaker && ui.SpeakerBox &&
                    ui.SpeakerBox.gameObject.activeInHierarchy ? ui.SpeakerBox.SpeakerName : "";
                string result=VisibleReader.Highlight(ui.ResponseBox);
                if (String.IsNullOrEmpty(result))
                {
                    // Preserve the visible line reader when the conversation offers no answers.
                    if (talk==null || talk.HasVO || !String.IsNullOrEmpty(talk.ExternalVO) ||
                        !ui.SpeakerBox || !ui.SpeakerBox.gameObject.activeInHierarchy) return "";
                    result=ui.SpeakerBox.Text;
                    if (String.IsNullOrEmpty(result)) return "";
                }
                if (previousConversation==null)
                {
                    previousConversation=flow; previousNode=flow.CurrentNodeID;
                    priorId=talk==null || talk.HideSpeaker || talk.SpeakerGuid==Guid.Empty ? "" : talk.SpeakerGuid.ToString("D");
                    priorName=talk!=null && !talk.HideSpeaker && ui.SpeakerBox ? ui.SpeakerBox.SpeakerName ?? "" : "";
                    priorText=ui.SpeakerBox ? ui.SpeakerBox.Text ?? "" : "";
                    voiced=true;
                    reported=true;
                }
                manualReply=true;
                return String.IsNullOrEmpty(name) ? result : name+". "+result;
            }
            catch (Exception) { return ""; }
        }

        static readonly Dictionary<string,LegacyReport> comparison=new Dictionary<string,LegacyReport>();
        static readonly string[] sources={"Deadfire","NativeSelection","Preset","Editor","Watcher"};
        static readonly string[] captions={"Current campaign","Pending import","Preset","Custom history","Watcher report"};
        static readonly List<object> pendingRows=new List<object>();
        static readonly Dictionary<string,int> pendingValues=new Dictionary<string,int>(StringComparer.Ordinal);
        static object pendingList;
        static void ForgetSources()
        {
            comparison.Clear(); pendingRows.Clear(); pendingValues.Clear(); pendingList=null;
        }
        static bool NativeImportScreen()
        {
            var picker=UISaveLoadManager.Instance;
            var manager=UILegacyHistoryManager.Instance;
            return !GameState.IsLoading && manager!=null && manager.IsVisible &&
                (picker==null || !picker.IsVisible) && LegacySaveGameImporter.LegacyValuesValid;
        }
        static bool PendingUnchanged()
        {
            try
            {
                if (!NativeImportScreen() || pendingList==null || !ReferenceEquals(imports.GetValue(null),pendingList)) return false;
                var list=(IList)pendingList;
                if (pendingRows.Count!=list.Count || list.Count==0) return false;
                for (int i=0;i<list.Count;i++)
                {
                    object row=list[i];
                    if (!ReferenceEquals(row,pendingRows[i])) return false;
                    var t=row.GetType();
                    string k=(string)t.GetField("LegacyVarName",PrivateField).GetValue(row);
                    if (!pendingValues.TryGetValue(k,out var expected) ||
                        (int)t.GetField("Value",PrivateField).GetValue(row)!=expected) return false;
                }
                return true;
            }
            catch (Exception) { return false; }
        }
        static void DropPending()
        {
            comparison.Remove("NativeSelection");
            pendingList=null; pendingRows.Clear(); pendingValues.Clear();
            if (report!=null && report.Source=="NativeSelection") { report=null; values.Clear(); }
            compare=query=exchange="";
            detail="Pending import expired. Inspect a fresh selection in the native history window.";
            ClearAccessFocus(); Interrupt();
        }
        static void CompareSources()
        {
            Info("Abydon only. Each column is a snapshot. No talent, journal or other outcomes are inferred.");
            Info("Paste a Watcher report to add it to the comparison.");
            string pasted=GUILayout.TextArea(exchange,512,GUILayout.MinHeight(48));
            if (pasted!=exchange) { exchange=pasted; comparison.Remove("Watcher"); compare=""; }
            if (Click("Validate and compare report"))
            {
                var incoming=LegacyReport.Import(exchange,Version);
                if (incoming!=null && incoming.Source=="Watcher") comparison["Watcher"]=incoming;
                else comparison.Remove("Watcher");
                compare=incoming==null ? "Refused. Check the build, format and journal dependencies." :
                    report==null || report.Error()!=null ?
                        (incoming.Source=="Watcher" ? "Select a Deadfire source to compare." : "Select a valid reference first.") :
                        report.Compare(incoming);
            }
            if (compare.Length>0) Info(compare);
            if (comparison.Count==0) return;
            LegacyReport first=null;
            bool conflict=false;
            GUILayout.BeginHorizontal();
            try
            {
                for(int i=0;i<sources.Length;i++)
                {
                    comparison.TryGetValue(sources[i],out var item);
                    bool known=item!=null && item.Error()==null && item.Value.HasValue;
                    string value=known ? CaptainReadPolicy.Route(item.Value.Value) : "Unknown";
                    if (known && first==null) first=item;
                    if (known && item.Value!=first.Value) conflict=true;
                    GUILayout.Label(captions[i]+"\n"+value,label,GUILayout.ExpandWidth(true));
                }
            }
            finally { GUILayout.EndHorizontal(); }
            if (conflict) Info("These sources disagree. Check the native history before starting a game. Nothing has been applied.");
            if (Click("Clear comparison and selections")) ClearSelection();
        }
    }
}
