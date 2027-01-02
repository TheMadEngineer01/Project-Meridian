using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace InfinityToolkit
{
    public static partial class Hub
    {
        sealed class Entry { internal string Id, Name, Text; internal bool Native; }
        static readonly List<Entry> lines = new List<Entry>();
        static readonly List<Award> awards = new List<Award>();
        static string error, filter = "", page = "Overview", feedback = "", test = "Welcome to the Toolkit.";
        static string term = "", pronunciation = "", speaker = "";
        static string[][] catalog;
        static bool automatic, remember, readName = true, optedIn, initialized, damaged;
        static Voice edited = new Voice();
        static Rect frame = new Rect(45,45,770,505);
        static bool resetWindow;
        static float requestedWidth, requestedHeight;
        static Vector2 scroll, navigationScroll;
        static int font = 15, offset;
        static KeyCode shortcut = KeyCode.F7;
        static GUIStyle label, button, heading;
        static string Profile { get { return Path.Combine(Path.Combine(Application.persistentDataPath,"InfinityToolkit"),Project); } }
        static string VoiceFile { get { return Path.Combine(Profile,"voices.tsv"); } }
        static void Init()
        {
            if (initialized) return;
            initialized = true;
            try
            {
                Narration.Read(VoiceFile);
                edited = Narration.For("").Copy();
            }
            catch (Exception) { damaged=true; feedback="Invalid voices.tsv. Preserving it and using local defaults."; }
        }
        static partial void SpeakLine(string id, string name, string text, bool nativeVoiced)
        {
            if (nativeVoiced || automatic || remember) Narration.Stop();
            if (!automatic && !remember) return;
            Init();
            Entry e = new Entry { Id = id ?? "", Name = name ?? "", Text = text.Length > 4096 ? text.Substring(0,4096) : text, Native=nativeVoiced };
            if (remember)
            {
                lines.Add(e);
                if (lines.Count > 128) lines.RemoveAt(0);
            }
            if (automatic && !nativeVoiced) Say(e);
        }
        static void Say(Entry e)
        {
            Narration.Play(Root, e.Id, readName && e.Name.Length > 0 ? e.Name + ". " + e.Text : e.Text);
        }
        static partial void Halt() { Narration.Stop(); }
        static partial void InspectionHeader(ref bool drawn);
        static partial void InspectionArt(float width);
        static partial void Shutdown()
        {
            captainPositions.Clear();
            CaptainIntegration = null;
            error=null;
            AchievementSummary=null;
            CampaignProgress=null;
            Narration.Stop();
            Platform.Clear();
            awards.Clear(); lines.Clear(); Narration.Voices.Clear(); Narration.Aliases.Clear();
            automatic = remember = optedIn = initialized = damaged = false;
            readName = true;
            catalog = null; ForgetCatalog();
            ResetRewards(true);
            feedback = filter = speaker = term = pronunciation = "";
            page = "Overview"; edited = new Voice(); shortcut = KeyCode.F7; font = 15;
            EndAccess();
            FeatureActive=featureLayout=featureCollapsed=featureFocus=revealFeature=false;
            lastRailSelection=-1; lastRailHeight=lastRailWidth=0;
            featureScroll=Vector2.zero;
            ReleasePresentation();
            test = "Welcome to the Toolkit.";
        }
        static void Close()
        {
            RememberCaptainPage();
            bool embedded=FeatureActive;
            FeatureActive=featureLayout=false;
            if (embedded) ResetPad();
            lastPage=page; savedFilter=null;
            ClearAccessFocus();
            if (focusSpeech) Interrupt();
            ResetRewards(false);
            Visible = false;
            AchievementSummary=null;
            Platform.Clear();
            awards.Clear();
            page = "Overview";
            filter = ""; offset=0;
            if (!embedded) GUI.FocusControl(null);
        }
        static void Refresh()
        {
            InvalidateAwards();
            if (Project=="Tsunami" && Store!="Steam")
            {
                Platform.Clear();
                error="No platform provider for this build.";
                return;
            }
            try
            {
                error = Store=="Local" ? "No platform provider for this build. Local tools remain available." :
                    Provider != null ? Provider(awards) : Platform.Read(awards);
                if (error == null && awards.Count == 0) error = "No reliable platform response.";
            }
            catch (Exception) { error = "Platform progress is unavailable. Check the active client and account."; }
            if (error != null) { awards.Clear(); Platform.Clear(); }
            else refreshed=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss zzz",CultureInfo.InvariantCulture);
        }
        static bool HasAwards()
        {
            if (Project=="Tsunami") return Store=="Steam" && Provider!=null;
            return Project!="Imperium" || Provider!=null;
        }
        static partial void ShowAwards()
        {
            if (!HasAwards() || (!FeatureActive && OriginalOpen())) return;
            RememberCaptainPage();
            ClearAccessFocus();
            handoff=null;
            requestedUntil=0;
            ResetRewards(false);
            Init();
            Visible = !FeatureActive; page = "Achievements"; filter = ""; scroll = Vector2.zero;
            ResumeCaptainPage();
            Refresh();
        }
        static void Select(string next)
        {
            savedFilter=null;
            if (next=="Achievements" && !HasAwards()) return;
            RememberCaptainPage();
            ClearAccessFocus();
            if (FeatureActive) { featureFocus=revealFeature=true; featureLayout=false; }
            else GUI.FocusControl(null);
            ResetRewards(false);
            scroll = Vector2.zero;
            filter = ""; offset=0;
            if (next == "Achievements") { OpenAwards(); return; }
            Platform.Clear(); awards.Clear(); AchievementSummary=null;
            page = next;
            ResumeCaptainPage();
        }
        static void Reset()
        {
            ClearAccessFocus();
            frame = new Rect(45,45,770,505);
            font = 15;
            shortcut = KeyCode.F7;
            navigationScroll=Vector2.zero;
        }
        static void ValidateAccount()
        {
            if (page!="Achievements" || awards.Count==0 || Event.current.type!=EventType.Layout) return;
            bool valid;
            try { valid = AccountCurrent != null ? AccountCurrent() : Platform.Current(); }
            catch (Exception) { valid = false; }
            if (!valid) { InvalidateAwards(); error="The account changed or disconnected. Refresh to continue."; }
        }
        static partial void Render()
        {
            Event e = Event.current;
            if (e == null) return;
            AccessInput(e);
            if (!Visible) return;
            Init();
            if (page=="Achievements" && !HasAwards()) Select("Overview");
            ValidateAccount();
            frame.width = Mathf.Clamp(frame.width,Math.Min(540,Screen.width),Screen.width);
            frame.height = Mathf.Clamp(frame.height,Math.Min(355,Screen.height),Screen.height);
            frame.x = Mathf.Clamp(frame.x,0,Screen.width-frame.width);
            frame.y = Mathf.Clamp(frame.y,0,Screen.height-frame.height);
            var background = GUI.backgroundColor;
            int depth = GUI.depth;
            try
            {
                GUI.depth = -10030;
                GUI.backgroundColor=Color.white;
                PreparePresentation();
                // GUILayout returns the dragged rectangle after calling Window.
                // Apply control requests afterward so its return cannot overwrite them.
                resetWindow = false;
                requestedWidth = frame.width;
                requestedHeight = frame.height;
                BeginAccessFrame();
                frame = GUILayout.Window(600017,frame,Window,"",windowStyle);
                EndAccessFrame();
                if (resetWindow) Reset();
                else { frame.width = requestedWidth; frame.height = requestedHeight; }
            }
            finally { GUI.backgroundColor = background; GUI.depth = depth; }
        }
        static string[] Tabs()
        {
            List<string> menu = new List<string> { "Overview", "Narration", "History", "Catalog" };
            if (HasAwards()) menu.Add("Achievements");
            if (History != null) menu.Add("Legacy History");
            menu.Add("Digital Rewards");
            if (GameOptions!=null) menu.Add("Game options");
            return menu.ToArray();
        }
        static bool Click(string text)
        {
            return StyledClick(text,button);
        }
        static bool StyledClick(string text,GUIStyle style)
        {
            bool clicked=GUILayout.Button(Prefix(text),style);
            return Track(text,true) || clicked;
        }
        static void Info(string text) { GUILayout.Label(Prefix(text),label); Track(text,false); }
        static void Window(int id)
        {
            bool decorated=false;
            InspectionHeader(ref decorated);
            if (!decorated)
                GUI.Label(new Rect(6,3,Math.Max(1,frame.width-12),27),edition.Name+"    /    Infinity features",titleStyle);
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical(GUILayout.Width(Math.Min(frame.width*.32f,210)));
            navigationScroll=GUILayout.BeginScrollView(navigationScroll);
            inSidebar=true;
            GUILayout.Label("INFINITY   /   6.0.0",captionStyle);
            int index = 0;
            foreach (string tab in Tabs())
            {
                ++index;
                if (StyledClick((page == tab ? "> " : "")+index+"   "+tab,page==tab ? selectedStyle : tabStyle)) Select(tab);
            }
            if (decorated) InspectionArt(Math.Min(frame.width*.32f,210));
            GUILayout.FlexibleSpace();
            if (CanUseTools() && StyledClick("Back to "+edition.Name,returnStyle))
            { Close(); handoff=OpenTools; }
            if (Click("Reset window")) resetWindow = true;
            if (Click("Close")) Close();
            GUILayout.EndScrollView();
            GUILayout.EndVertical();
            GUILayout.BeginVertical();
            inSidebar=false;
            GUILayout.Label(Store+"    /    "+Version,captionStyle);
            GUILayout.Label(CaptainPageName(page),heading);
            try { PageContent(); }
            finally { GUILayout.EndVertical(); GUILayout.EndHorizontal(); }
            GUI.DragWindow(new Rect(0,0,frame.width,31));
        }
        static void PageContent()
        {
            scroll = GUILayout.BeginScrollView(scroll);
            try
            {
                if (page == "Overview") Overview();
                else if (page == "Narration") Narrator();
                else if (page == "History") Replay();
                else if (page == "Catalog") Catalog();
                else if (page == "Digital Rewards") DigitalRewards();
                else if (page == "Achievements") Awards();
                else if (page == "Legacy History" && History != null) History();
                else if (page=="Game options" && GameOptions!=null) GameOptions();
            }
            finally { GUILayout.EndScrollView(); }
        }
        static void Overview()
        {
            if (CaptainIntegration != null) Info(CaptainIntegration());
            Info("Ctrl + Shift + Home resets Infinity features. "+
                (FeatureActive?"Escape returns to the game tools.":"Escape closes."));
            Info("Arrow keys change pages and select rows. Enter activates or reads a row. "+
                (FeatureActive ? "Use D-pad up or down to scroll, A to select, left or B to return and bumpers to change pages." :
                "Use the D-pad to change pages and select rows, A to activate and B to close."));
            focusSpeech=Option(focusSpeech,"Speak focused Toolkit rows");
            if (Click("Read this page")) ReadPage();
            if (FeatureActive) { if (Click("Handheld text")) font=19; }
            else if (Click("Handheld layout")) { requestedWidth=Screen.width; requestedHeight=Screen.height; frame.x=frame.y=0; font=19; }
            if (Click("Larger text")) font=Math.Min(30,font+1);
            if (Click("Smaller text")) font=Math.Max(12,font-1);
            Info(OpenTools==null ? "Inspection only. Gameplay controls require a gameplay host." :
                "Digital Rewards offers inspection, recovery and optional one-click additions.");
            if (Project == "Imperium" && Provider!=null) Info("Open Achievements here to read progress independently of the Paradox menu.");
            if (Project == "Meridian") Info("Platform achievements are separate from local challenges and Berath’s Blessings.");
            if (Project == "Tsunami") Info("The Five Tides are Blue, Gold, Indigo, Red and Silver.");
            if (Project == "Aeternum") Info("The Watcher’s Toolkit keeps Caed Nua and party controls in their original pages.");
            optedIn = Option(optedIn,"Show catalog, Digital Rewards and potential story spoilers");
            if (optedIn && CheckAddition!=null && AddRewards!=null)
            {
                Info("One-click additions change your local inventory and can create a checkpoint save. Keep a separate manual save. Native reward flags and account rights stay unchanged.");
                EnableAdditions(Option(addEnabled,"I have a backup. Enable one-click additions for this session"));
            }
            else EnableAdditions(false);
            Info("Text size   "+font);
            font = (int)GUILayout.HorizontalSlider(font,12,30);
            if (!FeatureActive)
            {
                Info("Window width and height");
                requestedWidth = GUILayout.HorizontalSlider(frame.width,Math.Min(540,Screen.width),Screen.width);
                requestedHeight = GUILayout.HorizontalSlider(frame.height,Math.Min(355,Screen.height),Screen.height);
            }
            if (Click("Change session shortcut   /   "+ShortcutText()))
                shortcut = shortcut==KeyCode.F7 ? KeyCode.I : shortcut==KeyCode.I ? KeyCode.U : shortcut==KeyCode.U ? KeyCode.Y : KeyCode.F7;
        }
        static void Narrator()
        {
            automatic = Option(automatic,"Read newly reported unvoiced lines");
            readName = Option(readName,"Read speaker names");
            focusSpeech=Option(focusSpeech,"Speak focused Toolkit rows");
            Info("Ctrl + Shift + Space repeats the focused row. The page reader omits text fields.");
            Info(Project=="Tsunami" ? "Outside Infinity, Ctrl + Shift + R reads replies and Ctrl + Shift + L reads the selected menu control." :
                "Outside Infinity, Ctrl + Shift + Space reads a hovered or selected label. Ctrl + Shift + R reads one highlighted reply and its visible requirements.");
            if (Click("Read this page")) ReadPage();
            Info("Ctrl + Shift + Backspace stops speech. Native dialogue takes priority. Use Dialogue history to select a speaker.");
            GUILayout.BeginHorizontal();
            if (Click("Default voice")) { speaker=""; edited=Narration.For("").Copy(); }
            if (Click("Stop")) Interrupt();
            GUILayout.EndHorizontal();
            Info((speaker.Length == 0 ? "Default" : speaker)+"   /   Enter an installed voice or leave blank");
            edited.Name=GUILayout.TextField(edited.Name,128);
            Info("Language override, for example en-US");
            edited.Locale=GUILayout.TextField(edited.Locale,32);
            Info("Rate   "+edited.Rate); edited.Rate=(int)GUILayout.HorizontalSlider(edited.Rate,-10,10);
            Info("Pitch   "+edited.Pitch+"%"); edited.Pitch=(int)GUILayout.HorizontalSlider(edited.Pitch,-40,40);
            Info("Volume   "+edited.Volume); edited.Volume=(int)GUILayout.HorizontalSlider(edited.Volume,0,100);
            Info("Pronunciation   /   word and spoken form");
            term=GUILayout.TextField(term,128); pronunciation=GUILayout.TextField(pronunciation,128);
            if (Click("Apply voice and pronunciation"))
            {
                if (Narration.Valid(edited))
                {
                    Narration.Voices[speaker]=edited.Copy();
                    if (term.Length != 0)
                    {
                        if (pronunciation.Length == 0) Narration.Aliases.Remove(term);
                        else Narration.Aliases[term]=pronunciation;
                    }
                    feedback="Applied for this session.";
                }
                else feedback="Invalid voice or language.";
            }
            if (!damaged && Click("Save voice settings locally"))
            {
                try { Narration.Save(VoiceFile); feedback="Saved applied settings in the game profile."; }
                catch (Exception) { feedback="Settings could not be saved. Existing file preserved."; }
            }
            Info(feedback);
            test=GUILayout.TextField(test,512);
            if (Click("Play sample with applied voice")) Narration.Play(Root,speaker,test);
            Info(Narration.Status);
        }
        static void Replay()
        {
            remember=Option(remember,"Keep the last 128 reported lines in memory");
            Info("Legacy History compares your Watcher’s decisions. Dialogue history contains spoken and unvoiced lines.");
            if (Click("Compare Watcher decisions in Legacy History")) { Select("Legacy History"); return; }
            HistoryControls();
            if (!remember) { lines.Clear(); return; }
            Info("Loading a save starts a clean list. Restore a matching local snapshot explicitly.");
            if (Click("Clear session history")) { lines.Clear(); Interrupt(); }
            for (int i=lines.Count-1;i>=0;--i)
            {
                Entry line=lines[i];
                Info(line.Name+(line.Native ? "   /   Game voice" : "")+"\n"+line.Text);
                GUILayout.BeginHorizontal();
                if (Click("Read again")) Say(line);
                if (line.Id.Length>0 && Click("Set speaker voice"))
                { speaker=line.Id; edited=Narration.For(speaker).Copy(); Select("Narration"); }
                GUILayout.EndHorizontal();
            }
        }
        static void Search()
        {
            GUI.SetNextControlName("InfinitySearch");
            string next=GUILayout.TextField(filter,128);
            if (next!=filter) { filter=next; offset=0; }
        }
        static bool Match(string text)
        {
            return CaptainReadPolicy.Fold(text).Contains(CaptainReadPolicy.Fold(filter));
        }
        public static string AchievementSummary;
        public static Func<string> CampaignProgress;
        static void Awards()
        {
            if (CampaignProgress!=null)
            {
                try { Info(CampaignProgress()); }
                catch (Exception) { Info("Campaign tracking unavailable."); }
            }
            if (Store=="Local") { Info("No platform provider for this build. Local tools remain available."); return; }
            Info(Store+"   /   Read-only platform progress");
            Info("Story reporting is a separate setting. Local challenges and Berath’s Blessings are tracked separately.");
            if (refreshed.Length>0) Info("Last successful refresh · "+refreshed);
            if (Click("Refresh from current account")) Refresh();
            if (error!=null) { Info(error); return; }
            int earned=0;
            foreach (Award a in awards) if (a.Earned) earned++;
            Info(!String.IsNullOrEmpty(AchievementSummary) ? AchievementSummary :
                Platform.Partial ? "Galaxy returned "+awards.Count+" results for game IDs. Platform total unknown." :
                earned+" earned of "+awards.Count+"   /   Filter by name or description");
            if (!String.IsNullOrEmpty(AchievementSummary)) Info("Filter by name or description");
            Search();
            foreach (Award a in awards)
            {
                if (!Match(a.Name+" "+a.Description)) continue;
                if (a.Icon!=null) GUILayout.Label(a.Icon,GUILayout.Width(48),GUILayout.Height(48));
                Info((a.Earned ? "Earned   " : "Locked   ")+a.Name+"   "+a.Date+"\n"+a.Description);
            }
        }
        static void Catalog()
        {
            if (!optedIn) { Info("Enable spoilers in Overview to browse the catalog."); return; }
            if (catalog==null)
            {
                try
                {
                    string path = Path.Combine(Path.Combine(Root,"InfinityToolkit"),Project+".tsv");
                    if (new FileInfo(path).Length>4194304) throw new InvalidDataException();
                    var data = new List<string[]>();
                    foreach (string row in File.ReadAllLines(path,System.Text.Encoding.UTF8))
                    {
                        var fields=row.Split('\t');
                        if (fields.Length!=5 || fields[0]!=Project || data.Count>=4096) throw new InvalidDataException();
                        data.Add(fields);
                    }
                    catalog=data.ToArray();
                }
                catch (Exception) { Info("Catalog unavailable. Check the selected game package."); return; }
            }
            CaptainCatalog();
        }
    }
}
