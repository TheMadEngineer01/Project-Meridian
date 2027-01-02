using System;
using UnityConsole.Reforged.Deadfire;
using UnityEngine;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private Action<bool> saveGameplayShortcuts;
        internal bool GameplayShortcutsEnabled { get; private set; }

        internal void InitializeGameplayShortcuts(bool enabled, Action<bool> save)
        {
            GameplayShortcutsEnabled = enabled;
            saveGameplayShortcuts = save;
        }

        private void ToggleGameplayShortcuts()
        {
            bool next = !GameplayShortcutsEnabled;
            try
            {
                saveGameplayShortcuts?.Invoke(next);
                GameplayShortcutsEnabled = next;
            }
            catch (Exception error)
            {
                Debug.LogWarning("Reforged could not save the shortcut setting. " + error.GetType().Name);
                travelStatus = "The shortcut setting could not be saved.";
            }
        }

        internal void PreviewGameplayShortcut(int key)
        {
            if (IsOpen || !GameplayShortcutsEnabled || DeadfireParty.ReadState() != DeadfirePartyState.Ready || !TryOpen())
                return;
            if (key >= 8)
            {
                Activate(Control.Party);
                ActivateCharacter(CharacterControl.Edit);
                string name = key == 8 ? "Recover active party" : "Restore ability resources";
                for (int index = 0; index < characterFields.Count; index++)
                {
                    if (!string.Equals(characterFields[index].Name, name, StringComparison.Ordinal))
                        continue;
                    characterFieldIndex = index;
                    ResetCharacterField();
                    ActivateCharacter(CharacterControl.Preview);
                    return;
                }
                return;
            }

            Activate(Control.Travel);
            ActivateTravel(key == 7 ? TravelControl.Locations : TravelControl.TimeTab);
            switch (key)
            {
                case 1: ActivateTravel(TravelControl.Slow); break;
                case 2: ActivateTravel(TravelControl.Normal); break;
                case 3: ActivateTravel(TravelControl.Fast); break;
                case 4: ActivateTravel(TravelControl.Slower); break;
                case 5: ActivateTravel(TravelControl.Faster); break;
                case 6: ActivateTravel(TravelControl.Pause); break;
                case 7: ActivateTravel(TravelControl.ChooseLocal); break;
            }
        }
    }
}
