using System;
using Game;
using UnityConsole.Reforged.Deadfire;
using UnityConsole.Reforged.Host;
using UnityEngine;
using UnityEngine.EventSystems;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private CaptainKeys captainKeys;
        private int captureKey = -1, pendingKey = -1;
        private CaptainChord pendingChord;
        private string keyStatus;
        private bool captainTyping;
        private int captainPressFrame = -1;
        private KeyCode captainHeldKey;
        internal bool CaptainCapturing => captureKey >= 0;

        private void LoadCaptainKeys()
        {
            captainKeys = new CaptainKeys(ToolkitProfile.Folder);
            if (captainKeys.Invalid || captainKeys.ReadOnly)
            {
                keyStatus = L("captain.keys.invalid", "Check CaptainKeys.xml. Invalid bindings use defaults. Menu key: {0}.", captainKeys.Menu);
                Debug.LogWarning("Reforged could not use all settings in CaptainKeys.xml. Menu key: " + captainKeys.Menu);
            }
        }

        private static bool NativeTyping()
        {
            if (UICamera.inputHasFocus || Game.UI.UIConsole.Focused)
                return true;
            GameObject selected = EventSystem.current == null ? null : EventSystem.current.currentSelectedGameObject;
            if (selected == null) return false;
            var field = selected.GetComponent<UnityEngine.UI.InputField>();
            return (field != null && field.isFocused) || selected.GetComponent("TMP_InputField") != null;
        }

        private static bool NativeBinding(CaptainChord chord)
        {
            if (chord.Key == KeyCode.None || GameState.Controls == null)
                return false;
            return GameInput.ControlIsBound(new KeyControl(chord.Key)
                { CtrlKey = chord.Ctrl, AltKey = chord.Alt, ShiftKey = chord.Shift });
        }

        private CaptainChord CurrentChord(int index)
        {
            int digit = index > 0 && index <= 9 ? ToolkitProfile.Current.Key(index) : -1;
            return captainKeys.Resolve(index, digit);
        }

        private bool Overlap(int index, CaptainChord chord)
        {
            if (chord.Key == KeyCode.None) return false;
            for (int other = 0; other < CaptainKeys.Actions.Length; other++)
                if (index != other && CurrentChord(other).Equals(chord))
                    return true;
            return false;
        }

        private bool CaptainTextEntry => captainTyping || (!captainSettings && !captainMinimized && (
            section == Control.Inventory && (inventoryEditor != null || reputationEditing) ||
            section == Control.Story && storyEditor != null ||
            section == Control.Party && focusingCharacterValue ||
            section == Control.Travel && (travelSearchFocused || mapValueEditing) ||
            (section == Control.Toolkit || section == Control.Extensions) && editingToolkit));

        // Returns -1 for no action. Menu and gameplay are intentionally disjoint.
        internal int ReadCaptainShortcut(bool allowGameplay)
        {
            if (!Application.isFocused || captureKey >= 0 || captainPressFrame == Time.frameCount ||
                (IsOpen && CaptainTextEntry))
                return -1;
            if (captainHeldKey != KeyCode.None)
            {
                if (NativeInputGate.KeyboardHeld(captainHeldKey)) return -1;
                captainHeldKey = KeyCode.None;
            }
            if (!Input.anyKeyDown) return -1;
            bool ctrl = NativeInputGate.KeyboardHeld(KeyCode.LeftControl) || NativeInputGate.KeyboardHeld(KeyCode.RightControl);
            bool alt = NativeInputGate.KeyboardHeld(KeyCode.LeftAlt) || NativeInputGate.KeyboardHeld(KeyCode.RightAlt);
            bool shift = NativeInputGate.KeyboardHeld(KeyCode.LeftShift) || NativeInputGate.KeyboardHeld(KeyCode.RightShift);
            if (IsOpen && !CaptainOwnsFocus && !moving && !adjustingOpacity && !ctrl && !alt && !shift &&
                !NativeInputGate.KeyboardHeld(KeyCode.LeftWindows) && !NativeInputGate.KeyboardHeld(KeyCode.RightWindows))
            {
                if (NativeInputGate.KeyboardPressed(KeyCode.Insert))
                {
                    ActivateDeck(Control.Pin);
                    return -1;
                }
                if (NativeInputGate.KeyboardPressed(KeyCode.Home) && favoriteRows.Count > 0)
                {
                    pointerHelp = false;
                    favoriteFocus = 0;
                    requestDeckReveal = true;
                    return -1;
                }
            }
            int count = allowGameplay && GameplayShortcutsEnabled && !IsOpen ? CaptainKeys.Actions.Length : 1;
            for (int index = 0; index < count; index++)
            {
                CaptainChord chord = CurrentChord(index);
                if (!chord.Matches(ctrl, alt, shift) || !NativeInputGate.KeyboardPressed(chord.Key))
                    continue;
                if (NativeInputGate.KeyboardHeld(KeyCode.LeftWindows) || NativeInputGate.KeyboardHeld(KeyCode.RightWindows) ||
                    NativeInputGate.KeyboardHeld(KeyCode.AltGr) || (!IsOpen && NativeTyping()))
                    return -1;
                if ((index > 0 && (Overlap(index, chord) || NativeBinding(chord) || GameState.Controls == null)) ||
                    (index == 0 && !chord.Equals(CaptainChord.Default) && NativeBinding(chord)))
                    return -1;
                if (InfinityChord(chord)) return -1;
                captainHeldKey = chord.Key;
                captainPressFrame = Time.frameCount;
                NativeInputGate.RememberShortcut(chord.Key);
                return index;
            }
            return -1;
        }

        internal void InvokeCaptainShortcut(int index)
        {
            if (index >= 1 && index <= 9)
                PreviewGameplayShortcut(index);
            else if ((index == 10 || index == 11) && !IsOpen && GameplayShortcutsEnabled &&
                     DeadfireParty.ReadState() == DeadfirePartyState.Ready && TryOpen())
                PreviewCaptainAction(index == 10 ? "Fog" : "Combat");
        }

        private bool CaptureCaptainKey(Event input)
        {
            if (captureKey < 0 || input.type != EventType.KeyDown)
                return false;
            KeyCode key = input.keyCode;
            var chord = new CaptainChord(key, input.control, input.alt, input.shift);
            bool meta = input.command || input.functionKey && key == KeyCode.None;
            input.Use();
            if (key == KeyCode.None || key == KeyCode.LeftControl || key == KeyCode.RightControl ||
                key == KeyCode.LeftShift || key == KeyCode.RightShift || key == KeyCode.LeftAlt || key == KeyCode.RightAlt)
                return true;
            int index = captureKey;
            captureKey = -1;
            if (key == KeyCode.Escape) { keyStatus = null; return true; }
            if (meta || !chord.Allowed || NativeInputGate.KeyboardHeld(KeyCode.AltGr) ||
                NativeInputGate.KeyboardHeld(KeyCode.LeftWindows) || NativeInputGate.KeyboardHeld(KeyCode.RightWindows))
                keyStatus = L("captain.keys.unsupported", "Use F1–F12, or a letter or number with Ctrl, Alt or Shift. Reserved keys are unavailable.");
            else if (CaptainBindingAvailable(index, chord))
            {
                pendingKey = index;
                pendingChord = chord;
                keyStatus = null;
            }
            return true;
        }

        private bool CaptainBindingAvailable(int index, CaptainChord chord)
        {
            if ((index != 0 && chord.Equals(CaptainChord.Default)) || InfinityChord(chord) || Overlap(index, chord) || NativeBinding(chord) || WalkKeyReserved(chord))
            {
                keyStatus = L("captain.keys.conflict", "{0} is reserved or already in use by Deadfire, the menu or a shortcut. Choose another key.", chord);
                return false;
            }
            return true;
        }

        private void SetCaptainKey(int index, CaptainChord? chord)
        {
            pendingKey = captureKey = -1;
            CaptainChord effective = chord ?? (index >= 1 && index <= 9
                ? new CaptainChord(KeyCode.Alpha0 + ToolkitProfile.Current.Key(index), true, true, false)
                : default(CaptainChord));
            if (!(index == 0 && effective.Equals(CaptainChord.Default)) && !CaptainBindingAvailable(index, effective))
                return;
            captainWriteFailed = !captainKeys.Write(index, chord);
            if (captainWriteFailed)
                keyStatus = L("captain.keys.write", "Cannot save CaptainKeys.xml. The previous bindings are still active.");
            else
                keyStatus = L("captain.keys.saved", "Saved {0} to CaptainKeys.xml.", CaptainKeyName(index));
        }

        private static string CaptainKeyName(int index)
        {
            switch (index)
            {
                case 0: return L("captain.keys.menu", "Open or close Reforged");
                case 1: return L("keys.slow", "Slow");
                case 2: return L("keys.normal", "Normal");
                case 3: return L("keys.fast", "Fast");
                case 4: return L("keys.slower", "Slower");
                case 5: return L("keys.faster", "Faster");
                case 6: return L("keys.pause", "Pause");
                case 7: return L("keys.travel", "Local travel");
                case 8: return L("keys.recover", "Recover party");
                case 9: return L("keys.resources", "Restore resources");
                case 10: return L("captain.keys.fog", "Fog of war");
                default: return L("captain.keys.combat", "Combat");
            }
        }
    }
}
