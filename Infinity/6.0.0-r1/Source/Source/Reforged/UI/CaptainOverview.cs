using Game;
using Game.GameData;
using UnityConsole.Reforged.Deadfire;
using UnityEngine;
using Hub = InfinityToolkit.Hub;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private bool captainWriteFailed, appearanceWriteFailed, positionWriteFailed, opacityWriteFailed;

        private string CaptainSession()
        {
            if (GameState.IsLoading || GameState.IsInSceneTransition || GameState.HasPendingMap ||
                snapshot?.State == DeadfirePartyState.Loading)
                return L("captain.loading", "Loading area. Wait for the party to arrive.");
            if (snapshot?.State == DeadfirePartyState.Title)
                return L("overview.menu", "Main menu");
            if (snapshot?.State != DeadfirePartyState.Ready)
                return L("captain.no-party", "Party information unavailable.");

            var map = GameState.Instance?.CurrentMap;
            string location = map?.GetDisplayName();
            if (string.IsNullOrEmpty(location)) location = map?.SceneName;
            if (string.IsNullOrEmpty(location)) location = L("captain.no-map", "Map unavailable");
            string mode = snapshot.Mode == DeadfireCombatMode.TurnBased ? L("overview.turn-based", "Turn-based") :
                snapshot.Mode == DeadfireCombatMode.RealTimeWithPause ? L("overview.real-time", "Real-time with pause") :
                    L("overview.mode-unavailable", "Combat mode unavailable");
            int primary = DeadfireExpandedParty.ActiveCount;
            string session = L("captain.party-now", "{0}  ·  Primary members {1}", location, primary < 0 ? "—" : primary.ToString())
                + "\n" + mode + "  ·  " + (snapshot.InCombat || GameState.InCombat ?
                    L("overview.in-combat", "Combat active") : L("overview.out-of-combat", "Outside combat"));
            if (GameState.Option?.TrialOfIron == true)
                session += "\n" + L("captain.iron", "Trial of Iron limits saves and edits.");
            if (GameState.IsCutsceneOrConversationRunning())
                session += "\n" + L("captain.script", "Wait for the cutscene or conversation to end before editing.");
            if (map != null && (map.IsSeaMap || map.IsWorldMap()))
                session += "\n" + L("captain.overland", "Enter a local area for field tools.");
            return session;
        }

        private string CaptainAccess()
        {
            var menu = captainKeys.Menu;
            string text = L("captain.open-both", "Infinity {0}  ·  Reforged {1}\nController  ·  Press both stick buttons.", Hub.PrimaryShortcut, menu);
            if (InfinityChord(menu))
                text += "\n" + L("captain.shared-binding", "Infinity takes priority. Change the Reforged key in Window settings.");
            else if (!menu.Equals(CaptainChord.Default) && NativeBinding(menu))
                text += "\n" + L("captain.native-binding", "Deadfire uses this key. Change the Reforged key in Window settings.");
            if (Overlap(0, menu))
                text += "\n" + L("captain.gameplay-binding", "A gameplay shortcut shares the menu key and is disabled.");
            if (captainKeys.Invalid || captainKeys.ReadOnly)
                text += "\n" + L("captain.binding-file", "Check CaptainKeys.xml for invalid bindings or read-only settings.");
            if (captainWriteFailed)
                text += "\n" + L("captain.keys.write", "Cannot save CaptainKeys.xml. The previous bindings are still active.");
            if (appearanceWriteFailed || positionWriteFailed || opacityWriteFailed)
                text += "\n" + L("captain.prefs-write", "Window preferences could not be saved. Check write access before restarting.");
            return text;
        }

        // Use the restored window dimensions. Previewing must never change a display setting.
        private string CaptainWindowSize(float screenWidth, float screenHeight)
        {
            float availableWidth = Mathf.Max(1f, screenWidth - 2f * Edge);
            float availableHeight = Mathf.Max(1f, screenHeight - 2f * Edge);
            float scale = Mathf.Min(interfaceScale,
                Mathf.Min(availableWidth / MinimumWindowWidth, availableHeight / MinimumWindowHeight));
            return Mathf.RoundToInt(Mathf.Min(requestedWidth * scale, availableWidth)) + " × " +
                Mathf.RoundToInt(Mathf.Min(requestedHeight * scale, availableHeight)) + " px";
        }

        private string CaptainScalePreview()
        {
            return L("captain.scale-preview", "Toolkit interface {0}%  ·  Toolkit text {1}%\nDeadfire interface  ·  {2}\nWindow at 1280 × 800  ·  {3}\nWindow at 1920 × 1080  ·  {4}",
                Mathf.RoundToInt(interfaceScale * 100f), Mathf.RoundToInt(textScale * 100f),
                NativeScaleLabel(), CaptainWindowSize(1280, 800), CaptainWindowSize(1920, 1080));
        }

        private void DrawOverview(Rect area)
        {
            float column = DrawVoyageFrame(area, Topics[(int)Control.Overview].Name);
            float width = Mathf.Max(25f, column - 19f);
            string session = CaptainSession();
            string how = CaptainAccess() + "\n\n" + CaptainScalePreview();
            string settings = Topics[(int)Control.WindowSettings].Name;
            string version = "Unity Console: Reforged  ·  6.0.0";
            float statusHeight = Mathf.Ceil(helpStyle.CalcHeight(new GUIContent(session), width - 24)) + 24;
            float infoHeight = Mathf.Ceil(helpStyle.CalcHeight(new GUIContent(how), width - 24)) + 24;
            float settingsY = 48 + statusHeight + infoHeight;
            float settingsHeight = Mathf.Max(44, Mathf.Ceil(deckButton.CalcHeight(new GUIContent(settings), width - 24)) + 12);
            float recoveryY = settingsY + settingsHeight + 8;
            float recoveryHeight = MeasureCaptainRecovery(width);
            float footerY = recoveryY + recoveryHeight;
            float footerHeight = Mathf.Max(34, Mathf.Ceil(mutedStyle.CalcHeight(new GUIContent(version), width)) + 8);
            var viewport = new Rect(area.x + 8, area.y + 55, column, Mathf.Max(1, area.height - 62));
            RevealCaptainRecovery(viewport, recoveryY, settingsY, settingsHeight);
            overviewScroll = GUI.BeginScrollView(viewport, overviewScroll, new Rect(0, 0, width, footerY + footerHeight + 6));
            try
            {
                DeckCaption(new Rect(0, 0, width, 39), L("overview.session", "Deadfire session"), deckHeading);
                Fill(new Rect(0, 48, width, statusHeight), Panel);
                Fill(new Rect(0, 48, 4, statusHeight), Accent);
                GUI.Label(new Rect(12, 60, width - 24, statusHeight - 12), session, helpStyle);
                GUI.Label(new Rect(12, 60 + statusHeight, width - 24, infoHeight - 12), how, helpStyle);
                bool settingsFocused = recoveryFocus == 0;
                if (DeckButton(new Rect(0, settingsY, width, settingsHeight), settings, false, settingsFocused,
                    deckButton, Topics[(int)Control.WindowSettings]))
                    ShowCaptainSettings(true);
                DrawCaptainRecovery(recoveryY, width);
                DeckCaption(new Rect(0, footerY, width, footerHeight), version, mutedStyle);
            }
            finally { GUI.EndScrollView(); }
        }
    }
}
