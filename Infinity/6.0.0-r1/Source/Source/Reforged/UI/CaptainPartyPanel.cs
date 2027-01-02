using System;
using UnityConsole.Reforged.Deadfire;
using UnityEngine;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private Texture captainPortrait;
        private string captainClassPair, captainRosterCount;

        private void RefreshCaptainMember(bool force)
        {
            if (!editingCharacter || characterCreationMode || !CharacterReady) return;
            int index = -1;
            for (int i = 0; i < snapshot.Members.Count; ++i)
                if (snapshot.Members[i].CharacterId == characterId) { index = i; break; }
            if (index < 0)
            {
                captainPortrait = null;
                captainClassPair = "";
                characterOriginal = null;
                characterStatus = "Member left the active party. Select a character again.";
                return;
            }
            if (force || characterMemberIndex != index)
                captainClassPair = DeadfireCharacter.CaptainIdentity(characterId, out captainPortrait, out captainRosterCount);
            characterMemberIndex = index;
        }

        private string CaptainPartyStatus()
        {
            if (characterCreationMode)
            {
                var draft = SelectedCreationField;
                return draft == null || !DeadfireCharacterCreation.Current(draft) ? "Return to the current creation page." :
                    $"Creation step {draft.Stage}  ·  current {draft.Current}  ·  range {draft.Minimum}–{draft.Maximum}. Cancel in Deadfire to abandon the draft.";
            }
            string threshold = ToolkitProfile.Current.Factor(ToolkitProfile.Rule.HealBelow).ToString("P0");
            return captainRosterCount + "  ·  Automatic healing " + (characterAutoHeal.Enabled ? "on after closing" : "off") +
                "  ·  below " + threshold + " HP";
        }

        private HelpTopic CaptainFieldHelp()
        {
            string detail = SelectedCharacterField.Description;
            if (SelectedCharacterField.Name == "Automatic party healing")
                detail += "\n" + CaptainPartyStatus() +
                    "\nSet the threshold in Combat & recovery. Injury-adjusted maximum HP applies. Surplus HP stays. Paused, dead, unconscious and uncontrollable members are skipped.";
            if (SelectedCharacterField.Name == "Manage party roster")
                detail += "\n" + CaptainPartyStatus() + "\nUse Party size for the limit and Character breakdown for the selected member’s statistics.";
            if (characterChoices.Count > 0)
                detail += "\n" + characterChoices.Count + " choices. " + characterValue;
            return new HelpTopic("captain.character.detail", SelectedCharacterField.Label, detail);
        }
    }
}
