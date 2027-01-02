using System;
using UnityEngine;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private const int FirstCaptainKey = 9;
        private static readonly HelpTopic DeckLayoutHelp = new HelpTopic("captain.layout", "Window layout",
            "Reset restores Toolkit size, position, interface and text scales. Deadfire panels, language and keys stay unchanged. Overview shows window sizes.");
        private static readonly HelpTopic DeckLanguageHelp = new HelpTopic("captain.language", "Language",
            "Choose a Reforged language or follow the game. English restores only this preference.");
        private static readonly HelpTopic DeckNativeHelp = new HelpTopic("captain.native", "Game interface",
            "Scale Deadfire’s native panels for this session. The effective percentage is limited on small displays. Choose Native to undo.");
        private static readonly HelpTopic DeckKeyHelp = new HelpTopic("captain.bindings", "Keyboard shortcuts",
            "Select a key, press the new combination, then confirm. Changes save to CaptainKeys.xml. The dual-stick shortcut stays available.");
        private static readonly HelpTopic DeckProfileHelp = new HelpTopic("captain.overrides", "Gameplay shortcuts",
            "A custom binding replaces the active profile’s digit. Clear disables it. Profile restores its digit. A conflict (!) disables a shortcut.");
        private int settingsRow;
        private bool revealSetting;
        private Vector2 settingsScroll;
        private int LastSettingsRow => FirstCaptainKey + CaptainKeys.Actions.Length;

        private void ShowCaptainSettings(bool visible)
        {
            if (visible) LeaveInfinity();
            captainMinimized = false;
            captainSettings = visible;
            captainTyping = focusDeckSearch = false;
            captureKey = pendingKey = -1;
            clearDeckFocus = true;
            focused = section;
            settingsRow = 0;
            settingsScroll = Vector2.zero;
            revealSetting = true;
        }

        private void DrawCaptainSettingsShortcut(Rect area)
        {
            if (!ToolkitButton(area, DeckKeyHelp.Name)) return;
            ShowCaptainSettings(true);
            settingsRow = FirstCaptainKey;
        }

        private void ResetCaptainLayout()
        {
            captainMinimized = captainMaximized = false;
            ResetAppearance();
            savedPosition = new Vector2(Mathf.Max(Edge, (Screen.width - DefaultWindowWidth) * 0.5f),
                Mathf.Max(Edge, (Screen.height - DefaultWindowHeight) * 0.5f));
            positionChanged = true;
            SavePosition();
        }

        private void StartCaptainCapture(int index)
        {
            captureKey = index;
            pendingKey = -1;
            keyStatus = null;
            settingsRow = FirstCaptainKey + index;
            revealSetting = true;
            clearDeckFocus = true;
        }

        private void AdjustCaptainSetting(int change)
        {
            if (settingsRow < 5)
            {
                if (settingsRow == 3 || settingsRow == 4) captainMaximized = false;
                int previous = appearanceRow;
                appearanceRow = settingsRow;
                ChangeAppearance(change);
                appearanceRow = previous;
            }
            else if (settingsRow == 5) ResetCaptainLayout();
            else if (settingsRow == 6) ChangeNativeScale(change);
            else if (settingsRow == 7) { scaleConflict = false; ResetNativeInterface(); }
            else if (settingsRow == 8) ToggleGameplayShortcuts();
            else if (settingsRow == LastSettingsRow) SetCaptainKey(0, CaptainChord.Default);
            else StartCaptainCapture(settingsRow - FirstCaptainKey);
            revealSetting = true;
        }

        private bool NavigateCaptainSettings(OverlayNavigation direction)
        {
            if (captureKey >= 0 || pendingKey >= 0)
            {
                if (direction == OverlayNavigation.Back)
                {
                    captureKey = pendingKey = -1;
                    keyStatus = null;
                }
                else if (direction == OverlayNavigation.Accept && pendingKey >= 0)
                    SetCaptainKey(pendingKey, pendingChord);
                return true;
            }
            int count = LastSettingsRow + 1;
            switch (direction)
            {
                case OverlayNavigation.Back: ShowCaptainSettings(false); break;
                case OverlayNavigation.Up: settingsRow = (settingsRow + count - 1) % count; break;
                case OverlayNavigation.Down: settingsRow = (settingsRow + 1) % count; break;
                case OverlayNavigation.NextCategory: settingsRow = FirstCaptainKey; break;
                case OverlayNavigation.PreviousCategory: settingsRow = 0; break;
                case OverlayNavigation.Accept: AdjustCaptainSetting(1); break;
                case OverlayNavigation.Left:
                case OverlayNavigation.Right:
                    int delta = direction == OverlayNavigation.Left ? -1 : 1;
                    if (settingsRow < 5 || settingsRow == 6) AdjustCaptainSetting(delta);
                    else if (settingsRow > FirstCaptainKey && settingsRow < LastSettingsRow)
                        SetCaptainKey(settingsRow - FirstCaptainKey, delta < 0 ? (CaptainChord?)default(CaptainChord) : null);
                    break;
            }
            revealSetting = true;
            return true;
        }

        private string CaptainSettingTitle(int index)
        {
            switch (index)
            {
                case 0: return L("appearance.language", "Language");
                case 1: return L("captain.ui", "Toolkit interface");
                case 2: return L("captain.type", "Toolkit text");
                case 3: return L("appearance.width", "Window width");
                case 4: return L("appearance.height", "Window height");
                case 5: return L("captain.restore.ui", "Reset Toolkit window and text");
                case 6: return L("captain.game.ui", "Deadfire interface");
                case 7: return L("captain.restore.game", "Reset Deadfire interface only");
                case 8: return L("keys.enabled", "Gameplay shortcuts");
                default: return index == LastSettingsRow ? L("captain.keys.reset", "Reset menu key to Ctrl+F8") :
                    CaptainKeyName(index - FirstCaptainKey);
            }
        }

        private string CaptainSettingValue(int index)
        {
            switch (index)
            {
                case 0: return OverlayLocalization.ChoiceName(OverlayLocalization.ChoiceIndex);
                case 1: return L("appearance.percent", "{0}%", Mathf.RoundToInt(interfaceScale * 100f));
                case 2: return L("appearance.percent", "{0}%", Mathf.RoundToInt(textScale * 100f));
                case 3: return L("appearance.pixels", "{0} px", Mathf.RoundToInt(requestedWidth));
                case 4: return L("appearance.pixels", "{0} px", Mathf.RoundToInt(requestedHeight));
                case 6: return NativeScaleLabel();
                case 8: return GameplayShortcutsEnabled ? L("tool.on", "On") : L("tool.off", "Off");
                default: return "";
            }
        }

        private void DrawCaptainSettings(Rect area)
        {
            DeckCaption(new Rect(area.x + 5, area.y, area.width - 340, 40), Topics[(int)Control.WindowSettings].Name, deckHeading);
            if (DeckButton(new Rect(area.xMax - 322, area.y, 137, 40), "English", false, false, deckSmall, DeckLanguageHelp))
                OverlayLocalization.Select(1);
            if (DeckButton(new Rect(area.xMax - 180, area.y, 180, 40), LocalAction("Back"), false, false, deckSmall))
                NavigateCaptainSettings(OverlayNavigation.Back);
            bool confirming = pendingKey >= 0;
            bool recording = captureKey >= 0;
            bool message = recording || confirming || !string.IsNullOrEmpty(keyStatus);
            float bottom = message ? Mathf.Ceil(64 * textScale) : 0;
            float step = Mathf.Ceil(58 * textScale);
            var viewport = new Rect(area.x, area.y + 46, area.width, area.height - 48 - bottom);
            float width = viewport.width - 19;
            if (revealSetting)
            {
                float top = settingsRow * step;
                settingsScroll.y = Mathf.Clamp(settingsScroll.y, Mathf.Max(0, top + step - viewport.height), top);
                revealSetting = false;
            }
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && !recording && !confirming;
            settingsScroll = GUI.BeginScrollView(viewport, settingsScroll, new Rect(0, 0, width, step * (LastSettingsRow + 1)));
            try
            {
                for (int i = 0; i <= LastSettingsRow; ++i)
                {
                    float y = step * i;
                    if (y + step < settingsScroll.y || y > settingsScroll.y + viewport.height) continue;
                    DrawCaptainRow(new Rect(0, y, width, step - 4), i);
                }
            }
            finally
            {
                GUI.EndScrollView();
                GUI.enabled = enabled;
            }
            if (!message) return;
            var status = new Rect(area.x, area.yMax - bottom + 2, area.width, bottom - 2);
            Fill(status, Panel);
            string text = recording ? L("captain.keys.press", "Press the new shortcut for {0}. Esc cancels.", CaptainKeyName(captureKey)) :
                confirming ? L("captain.keys.confirm", "{0}   {1} → {2}", CaptainKeyName(pendingKey), CurrentChord(pendingKey), pendingChord) : keyStatus;
            float right = status.xMax - 118;
            float space = confirming ? 247 : 127;
            GUI.Label(new Rect(status.x + 7, status.y, status.width - space - 8, status.height), text, deckSmall);
            if (confirming && DeckButton(new Rect(right - 121, status.y + 2, 118, status.height - 4),
                LocalAction("Confirm"), true, false, deckSmall))
                SetCaptainKey(pendingKey, pendingChord);
            if (DeckButton(new Rect(right, status.y + 2, 118, status.height - 4),
                recording || confirming ? LocalAction("Cancel") : "×", false, false, deckSmall))
            {
                keyStatus = null;
                captureKey = pendingKey = -1;
            }
        }

        private void DrawCaptainRow(Rect rect, int row)
        {
            bool keyboard = !pointerHelp && row == settingsRow;
            if (pointerHelp && rect.Contains(Event.current.mousePosition) || keyboard)
                captainHelp = row == 0 ? DeckLanguageHelp : row <= 5 ? DeckLayoutHelp : row <= 7 ? DeckNativeHelp :
                    row == FirstCaptainKey || row == LastSettingsRow ? DeckKeyHelp : DeckProfileHelp;
            Fill(rect, row % 2 == 0 ? Panel : Surface);
            string title = CaptainSettingTitle(row);
            if (row == 5 || row == 7 || row == LastSettingsRow)
            {
                if (DeckButton(rect, title, false, keyboard, deckSmall))
                {
                    settingsRow = row;
                    AdjustCaptainSetting(1);
                }
                return;
            }
            float split = rect.width * 0.36f;
            GUI.Label(new Rect(6, rect.y, split - 12, rect.height), title, deckSmall);
            float width = rect.width - split;
            if (row < FirstCaptainKey)
            {
                string value = CaptainSettingValue(row);
                if (row == 8)
                {
                    if (DeckButton(new Rect(split, rect.y, width, rect.height), value, GameplayShortcutsEnabled, keyboard, deckSmall))
                        ToggleGameplayShortcuts();
                }
                else
                {
                    int change = 0;
                    if (DeckButton(new Rect(split, rect.y, 42, rect.height), "‹", false, false, deckCenter)) change = -1;
                    GUI.Label(new Rect(split + 45, rect.y, width - 90, rect.height), value, deckSmall);
                    if (DeckButton(new Rect(rect.xMax - 42, rect.y, 42, rect.height), "›", false, false, deckCenter)) change = 1;
                    if (change != 0) { settingsRow = row; AdjustCaptainSetting(change); }
                }
            }
            else
            {
                int index = row - FirstCaptainKey;
                CaptainChord chord = CurrentChord(index);
                string label = chord.Key == KeyCode.None ? L("captain.keys.none", "Unbound") : chord.ToString();
                if (Overlap(index, chord) || NativeBinding(chord) || InfinityChord(chord)) label += "  !";
                int extras = index == 0 ? 0 : index > 9 ? 1 : 2;
                float other = width * 0.26f;
                if (DeckButton(new Rect(split, rect.y, width - extras * other, rect.height), label,
                    captainKeys.Custom(index), keyboard, deckSmall))
                    StartCaptainCapture(index);
                if (extras >= 1 && DeckButton(new Rect(rect.xMax - extras * other + 2, rect.y, other - 2, rect.height),
                    LocalAction("Clear"), false, false, deckSmall))
                    SetCaptainKey(index, default(CaptainChord));
                if (extras == 2 && DeckButton(new Rect(rect.xMax - other + 2, rect.y, other - 2, rect.height),
                    L("captain.keys.profile", "Profile"), !captainKeys.Custom(index), false, deckSmall))
                    SetCaptainKey(index, null);
            }
            if (keyboard) DeckBorder(rect, Accent, 2);
        }
    }
}
