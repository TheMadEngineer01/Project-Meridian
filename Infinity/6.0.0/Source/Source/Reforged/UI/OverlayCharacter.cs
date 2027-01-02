using System;
using System.Collections.Generic;
using UnityEngine;
using UnityConsole.Reforged.Deadfire;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private enum CharacterControl
        {
            Edit, PreviousMember, NextMember, PreviousField, NextField, Value, Preview, Restore, Confirm, Cancel,
            PreviousChoice, NextChoice, Undo
        }

        private static readonly HelpTopic[] CharacterTopics =
        {
            new HelpTopic("character.edit", "Edit Character", "Review character, companion and party controls or edit points on a native creation page."),
            new HelpTopic("character.previous", "Previous character", "Select the previous active party member."),
            new HelpTopic("character.next", "Next character", "Select the next active party member."),
            new HelpTopic("character.previous-field", "Previous field", "Select the previous editable character field."),
            new HelpTopic("character.next-field", "Next field", "Select the next editable character field."),
            new HelpTopic("character.value", "New value", "Type a new value or use Left and Right to adjust a number."),
            new HelpTopic("character.preview", "Preview Edit", "Review the exact character and proposed change before creating a checkpoint and applying the edit."),
            new HelpTopic("character.restore", "Restore checkpoint", "Reload the pre-edit save. Any progress made after that checkpoint will be discarded."),
            new HelpTopic("character.confirm", "Confirm", "Apply the previewed edit or restore the selected checkpoint."),
            new HelpTopic("character.cancel", "Cancel", "Return to the character editor without changing the game."),
            new HelpTopic("character.previous-choice", "Previous choice", "Select the previous available value for this field."),
            new HelpTopic("character.next-choice", "Next choice", "Select the next available value for this field."),
            new HelpTopic("character.undo", "Undo last edit", "Restore the previous live value if Deadfire still has the applied value.")
        };

        private const string CharacterValueField = "reforged-character-value";
        private CharacterControl? characterFocused, characterHovered;
        private bool editingCharacter, focusingCharacterValue, characterRestorePreview;
        private int characterMemberIndex, characterFieldIndex;
        private Guid characterId;
        private string characterValue = string.Empty, characterOriginal, characterStatus;
        private string characterChoiceFilter = string.Empty, effectiveCharacterValue;
        private Vector2 characterReviewScroll;
        private IReadOnlyList<DeadfireCharacter.Field> characterFields = Array.Empty<DeadfireCharacter.Field>();
        private IReadOnlyList<DeadfireCharacter.Choice> characterChoices = Array.Empty<DeadfireCharacter.Choice>();
        private DeadfireCharacter.Preview characterPreview;
        private DeadfireCharacter.Preview characterUndo;
        private DeadfireTravelCheckpoint characterCheckpoint;
        private readonly DeadfirePartyAutoHeal characterAutoHeal = new DeadfirePartyAutoHeal();
        private bool characterCreationMode;
        private IReadOnlyList<DeadfireCharacterCreation.PointField> creationFields = Array.Empty<DeadfireCharacterCreation.PointField>();
        private DeadfireCharacterCreation.Draft creationPreview, creationUndo;

        private HelpTopic CharacterHelp
        {
            get
            {
                CharacterControl? control = pointerHelp && characterHovered.HasValue ? characterHovered : characterFocused;
                if (editingCharacter && !characterCreationMode && SelectedCharacterField != null &&
                    (control == CharacterControl.Value || control == CharacterControl.NextField ||
                     control == CharacterControl.PreviousField || control == CharacterControl.NextChoice ||
                     control == CharacterControl.PreviousChoice)) return CaptainFieldHelp();
                return control.HasValue ? CharacterTopics[(int)control.Value] : null;
            }
        }

        private bool CharacterReady => snapshot?.State == DeadfirePartyState.Ready && snapshot.Members.Count > 0;
        private bool CharacterEditorAvailable => CharacterReady || DeadfireCharacterCreation.Available;
        private bool CharacterPreviewOpen => characterPreview != null || characterRestorePreview || creationPreview != null;
        private bool ShowCharacterValue => characterOriginal != null && (characterCreationMode ||
            characterChoices.Count > 0 || SelectedCharacterField?.Choices == null);
        private bool CharacterBusy => DeadfireCharacter.IsBusy || DeadfireTravel.IsBusy;
        private DeadfireCharacter.Field SelectedCharacterField => characterFieldIndex < characterFields.Count
            ? characterFields[characterFieldIndex] : null;
        private DeadfireCharacterCreation.PointField SelectedCreationField => characterFieldIndex < creationFields.Count
            ? creationFields[characterFieldIndex] : null;

        private void LateUpdate()
        {
            characterAutoHeal.Tick();
            DeadfireCharacter.TickBattleRecovery();
            DeadfireCharacter.ReleaseRangerGuardIfContextLost();
        }

        private void StopCharacterBackgroundActions()
        {
            characterAutoHeal.Stop();
            DeadfireCharacter.StopRangerAllocation();
        }

        private void ExitCharacterControls()
        {
            editingCharacter = false;
            focusingCharacterValue = false;
            characterFocused = null;
            characterHovered = null;
            characterPreview = null;
            characterRestorePreview = false;
            creationPreview = null;
            characterCreationMode = false;
        }

        private bool NavigateCharacter(OverlayNavigation direction)
        {
            if (!characterFocused.HasValue)
            {
                if (!CharacterEditorAvailable || direction != OverlayNavigation.Right)
                    return false;
                characterFocused = editingCharacter ? CharacterControl.PreviousMember : CharacterControl.Edit;
                return true;
            }
            if (focusingCharacterValue)
            {
                if (direction == OverlayNavigation.Accept || direction == OverlayNavigation.Back)
                    focusingCharacterValue = false;
                return true;
            }
            switch (direction)
            {
                case OverlayNavigation.Back:
                    if (CharacterPreviewOpen)
                        ActivateCharacter(CharacterControl.Cancel);
                    else if (editingCharacter)
                        ExitCharacterControls();
                    else
                        characterFocused = null;
                    return true;
                case OverlayNavigation.Left:
                case OverlayNavigation.Right:
                    if (characterFocused != CharacterControl.Value || CharacterPreviewOpen || CharacterBusy)
                    {
                        if (direction == OverlayNavigation.Left && !CharacterPreviewOpen)
                            characterFocused = null;
                        else if (direction == OverlayNavigation.Right)
                            CycleCharacterControl(1);
                        return true;
                    }
                    int step = direction == OverlayNavigation.Right ? 1 : -1;
                    if (characterChoices.Count > 0)
                        MoveCharacterChoice(step);
                    else if (characterCreationMode && DeadfireCharacterCreation.Current(SelectedCreationField) &&
                        int.TryParse(characterValue, out int creationValue))
                        characterValue = Mathf.Clamp(creationValue + step, SelectedCreationField.Minimum, SelectedCreationField.Maximum).ToString();
                    else if (SelectedCharacterField != null && !SelectedCharacterField.IsName &&
                        SelectedCharacterField.ReadExtra == null && int.TryParse(characterValue, out int number))
                        characterValue = Mathf.Clamp(number + step,
                            SelectedCharacterField.Attribute.HasValue ? 1 : 0, SelectedCharacterField.Attribute.HasValue ? 35 : 40).ToString();
                    return true;
                case OverlayNavigation.Up:
                case OverlayNavigation.Down:
                    CycleCharacterControl(direction == OverlayNavigation.Up ? -1 : 1);
                    return true;
                case OverlayNavigation.Accept:
                    ActivateCharacter(characterFocused.Value);
                    return true;
                default:
                    return CharacterPreviewOpen || CharacterBusy;
            }
        }

        private void CycleCharacterControl(int step)
        {
            int index = (int)characterFocused.Value;
            for (int offset = 1; offset <= CharacterTopics.Length; offset++)
            {
                var control = (CharacterControl)((index + step * offset + CharacterTopics.Length) % CharacterTopics.Length);
                if (!CharacterControlEnabled(control))
                    continue;
                characterFocused = control;
                return;
            }
        }

        private bool CharacterControlEnabled(CharacterControl control)
        {
            if (CharacterBusy)
                return false;
            if (CharacterPreviewOpen)
                return control == CharacterControl.Confirm || control == CharacterControl.Cancel;
            if (control == CharacterControl.Edit)
                return !editingCharacter && CharacterEditorAvailable;
            if (!editingCharacter)
                return false;
            switch (control)
            {
                case CharacterControl.PreviousMember:
                case CharacterControl.NextMember: return !characterCreationMode && CharacterReady && snapshot.Members.Count > 1;
                case CharacterControl.PreviousField:
                case CharacterControl.NextField: return (characterCreationMode ? creationFields.Count : characterFields.Count) > 1;
                case CharacterControl.Value: return ShowCharacterValue;
                case CharacterControl.Preview: return characterOriginal != null &&
                    (SelectedCharacterField?.Choices == null || characterChoices.Count > 0 || characterCreationMode);
                case CharacterControl.PreviousChoice:
                case CharacterControl.NextChoice: return !characterCreationMode && characterChoices.Count > 1;
                case CharacterControl.Restore: return !characterCreationMode && characterCheckpoint != null;
                case CharacterControl.Undo: return characterCreationMode
                    ? creationUndo != null && DeadfireCharacterCreation.Current(creationUndo.Field)
                    : characterUndo != null;
                default: return false;
            }
        }

        private void ActivateCharacter(CharacterControl control)
        {
            if (!CharacterControlEnabled(control))
                return;
            characterFocused = control;
            focusingCharacterValue = control == CharacterControl.Value;
            switch (control)
            {
                case CharacterControl.Edit:
                    editingCharacter = true;
                    characterFieldIndex = 0;
                    characterCreationMode = DeadfireCharacterCreation.Available;
                    characterFocused = CharacterControl.NextField;
                    if (characterCreationMode)
                    {
                        characterFields = Array.Empty<DeadfireCharacter.Field>();
                        creationFields = DeadfireCharacterCreation.ReadFields();
                        ResetCharacterField();
                    }
                    else
                    {
                        characterFields = DeadfireCharacter.CaptainFields(characterAutoHeal);
                        SelectCharacter(0);
                    }
                    break;
                case CharacterControl.PreviousMember:
                case CharacterControl.NextMember:
                    int count = snapshot.Members.Count;
                    SelectCharacter((characterMemberIndex + (control == CharacterControl.NextMember ? 1 : count - 1)) % count);
                    break;
                case CharacterControl.PreviousField:
                case CharacterControl.NextField:
                    int fields = characterCreationMode ? creationFields.Count : characterFields.Count;
                    characterFieldIndex = (characterFieldIndex + (control == CharacterControl.NextField ? 1 : fields - 1)) % fields;
                    ResetCharacterField();
                    break;
                case CharacterControl.Preview:
                    characterReviewScroll = Vector2.zero;
                    if (characterCreationMode)
                    {
                        if (!int.TryParse(characterValue, out int value))
                            characterStatus = "Enter a whole number.";
                        else if (DeadfireCharacterCreation.TryPreview(SelectedCreationField, value, out creationPreview, out characterStatus))
                            characterFocused = CharacterControl.Confirm;
                    }
                    else if (DeadfireCharacter.TryPreview(characterId, SelectedCharacterField, characterValue,
                        out characterPreview, out characterStatus))
                        characterFocused = CharacterControl.Confirm;
                    break;
                case CharacterControl.PreviousChoice:
                case CharacterControl.NextChoice:
                    MoveCharacterChoice(control == CharacterControl.NextChoice ? 1 : -1);
                    break;
                case CharacterControl.Undo:
                    bool restored = characterCreationMode
                        ? DeadfireCharacterCreation.TryChange(creationUndo, true, out characterStatus)
                        : DeadfireCharacter.TryUndoDirect(characterUndo, out characterStatus);
                    if (restored)
                    {
                        if (characterCreationMode) creationUndo = null;
                        else characterUndo = null;
                        ResetCharacterField();
                        characterStatus = "Restored the previous value.";
                        characterFocused = CharacterControl.Preview;
                    }
                    break;
                case CharacterControl.Restore:
                    characterRestorePreview = true;
                    characterFocused = CharacterControl.Confirm;
                    break;
                case CharacterControl.Confirm:
                    ConfirmCharacterAction();
                    break;
                case CharacterControl.Cancel:
                    characterPreview = null;
                    creationPreview = null;
                    characterRestorePreview = false;
                    characterFocused = CharacterControl.Preview;
                    break;
            }
        }

        private void SelectCharacter(int index)
        {
            characterMemberIndex = index;
            characterId = CharacterReady ? snapshot.Members[index].CharacterId ?? Guid.Empty : Guid.Empty;
            ResetCharacterField();
        }

        private void ResetCharacterField()
        {
            RefreshCaptainMember(true);
            effectiveCharacterValue = null;
            characterChoiceFilter = string.Empty;
            characterChoices = Array.Empty<DeadfireCharacter.Choice>();
            if (characterCreationMode)
            {
                var field = SelectedCreationField;
                characterOriginal = DeadfireCharacterCreation.Current(field) ? field.Current.ToString() : null;
                characterStatus = characterOriginal == null ? "Open the native attributes, abilities or proficiency page." : null;
            }
            else if (DeadfireCharacter.TryRead(characterId, SelectedCharacterField, out characterOriginal, out characterStatus))
            {
                characterChoices = DeadfireCharacter.ReadChoices(characterId, SelectedCharacterField);
                effectiveCharacterValue = DeadfireCharacter.EffectiveValue(characterId, SelectedCharacterField);
                if (SelectedCharacterField?.Choices != null && characterChoices.Count == 0)
                    characterStatus = DeadfireCharacter.ChoiceReason(characterId, SelectedCharacterField, "") ?? SelectedCharacterField.Description;
            }
            characterValue = characterChoices.Count > 0 ? characterChoices[0].Name : characterOriginal ?? string.Empty;
        }

        private void MoveCharacterChoice(int step)
        {
            int count = characterChoices.Count;
            if (count == 0)
                return;
            int before = -1;
            for (int index = 0; index < count; index++)
                if (string.Equals(characterChoices[index].Name, characterValue, StringComparison.CurrentCultureIgnoreCase))
                    before = index;
            if (before < 0) characterChoiceFilter = characterValue.Trim();
            if (before < 0) before = step > 0 ? -1 : 0;
            for (int distance = 1; distance <= count; distance++)
            {
                int next = (before + step * distance + count) % count;
                var option = characterChoices[next];
                if (characterChoiceFilter.Length != 0 &&
                    option.Name.IndexOf(characterChoiceFilter, StringComparison.CurrentCultureIgnoreCase) < 0 &&
                    option.Identity.IndexOf(characterChoiceFilter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                characterValue = option.Name;
                characterStatus = option.Restriction ?? (characterChoiceFilter.Length == 0 ? null :
                    L("character.match", "Filter “{0}”. Clear the value and use an arrow to show all choices.", characterChoiceFilter));
                return;
            }
            characterStatus = DeadfireCharacter.ChoiceReason(characterId, SelectedCharacterField, characterChoiceFilter) ??
                L("character.nomatch", "No match. Clear the value and use an arrow to show all choices.");
        }

        private void ConfirmCharacterAction()
        {
            if (creationPreview != null)
            {
                var draft = creationPreview;
                creationPreview = null;
                if (DeadfireCharacterCreation.TryChange(draft, false, out characterStatus))
                {
                    creationUndo = draft;
                    ResetCharacterField();
                    characterStatus = "Updated the native draft. Continue creation in Deadfire.";
                    characterFocused = CharacterControl.Undo;
                }
                else
                    characterFocused = CharacterControl.Preview;
                return;
            }
            if (characterRestorePreview)
            {
                characterRestorePreview = false;
                characterFocused = CharacterControl.NextField;
                StartCoroutine(DeadfireTravel.Restore(characterCheckpoint, error =>
                {
                    if (error == null)
                        characterCheckpoint = null;
                    ResetCharacterField();
                    characterStatus = error ?? L("party.reject.restored", "Character checkpoint restored.");
                }));
                return;
            }
            DeadfireCharacter.Preview preview = characterPreview;
            characterPreview = null;
            characterFocused = CharacterControl.Preview;
            if (preview?.CanUndoDirect == true)
            {
                if (DeadfireCharacter.TryApplyDirect(preview, out characterStatus))
                {
                    characterUndo = preview;
                    ResetCharacterField();
                    characterStatus = "Updated the live value.";
                    characterFocused = CharacterControl.Undo;
                }
                return;
            }
            StartCoroutine(DeadfireCharacter.Apply(preview, (checkpoint, error) =>
            {
                if (checkpoint != null)
                    characterCheckpoint = checkpoint;
                ResetCharacterField();
                characterStatus = error ?? L("party.reject.saved", "Character updated. Restore the checkpoint to undo the change.");
                if (error == null && (DeadfireCharacterCreation.Available || Game.UI.UIPartyManager.Instance?.IsVisible == true ||
                    Game.UI.UICharacterCustomizeManager.Instance?.IsVisible == true))
                    Close();
                if (DeadfireCharacter.HasRangerAllocation(checkpoint))
                    StartCoroutine(DeadfireCharacter.WatchRangerAllocation(checkpoint, (remaining, status) =>
                    {
                        characterCheckpoint = remaining;
                        ResetCharacterField();
                        characterStatus = status;
                    }));
            }));
        }

        private void DrawCharacterEditor(Rect area)
        {
            characterHovered = null;
            float x = area.x + 14f, y = area.y + 12f, width = area.width - 28f;
            if (CharacterPreviewOpen)
            {
                GUI.Label(new Rect(x, y, width, 28f), characterRestorePreview ? L("character.restore.name", "Restore checkpoint") :
                    L("character.review", "Review character edit"), headingStyle);
                string detail = characterRestorePreview
                    ? characterCheckpoint.Label + "\n" + L("character.restore.warning",
                        "Return to {0}. Restoring discards later progress.", characterCheckpoint.MapName)
                    : creationPreview != null
                        ? $"{creationPreview.Field.Name}\n{creationPreview.Before} → {creationPreview.After}\n" +
                            L("character.creation.draft", "Deadfire keeps the native draft open.")
                        : $"{characterPreview.CharacterName} · {characterPreview.Field.Label}\n{characterPreview.Before} → {characterPreview.After}\n" +
                            (characterPreview.Choice?.RequiresRangerCheckpoint == true
                                ? L("character.guard.warning", "Canceling retraining restores the checkpoint. Complete or restore to resume saving.")
                                : characterPreview.CanUndoDirect ? L("character.undo.warning", "Undo restores the previous live value.") :
                                    L("character.save.warning", "A separate save will preserve the previous state."));
                if (characterPreview != null)
                    detail += "\n" + DeadfireCharacter.CaptainEditDetails(characterPreview);
                if (characterRestorePreview) detail += "\n" + characterCheckpoint.FileName;
                if (!string.IsNullOrEmpty(characterPreview?.Choice?.Detail))
                    detail += "\n" + characterPreview.Choice.Detail;
                float fullHeight = Mathf.Max(72f, Mathf.Ceil(helpStyle.CalcHeight(new GUIContent(detail), width - 22f)));
                float detailHeight = Mathf.Min(fullHeight, Mathf.Max(72f, area.height - 108f));
                characterReviewScroll = GUI.BeginScrollView(new Rect(x, y + 36f, width, detailHeight),
                    characterReviewScroll, new Rect(0f, 0f, width - 22f, fullHeight));
                GUI.Label(new Rect(0f, 0f, width - 22f, fullHeight), detail, helpStyle);
                GUI.EndScrollView();
                DrawCharacterButton(new Rect(x, y + 46f + detailHeight, 90f, 28f), CharacterControl.Confirm, characterRestorePreview ? "Restore" : "Apply");
                DrawCharacterButton(new Rect(x + 98f, y + 46f + detailHeight, 90f, 28f), CharacterControl.Cancel, "Cancel");
                return;
            }

            string name = characterCreationMode ? L("character.creation.points", "Character creation points") :
                L("character.unavailable", "Character unavailable");
            if (CharacterReady && snapshot.Members.Count > characterMemberIndex && snapshot.Members[characterMemberIndex].CharacterId == characterId)
                name = snapshot.Members[characterMemberIndex].Name + "  ·  Lv " +
                    snapshot.Members[characterMemberIndex].Level + "  ·  " + captainClassPair;
            if (!characterCreationMode)
            {
                DrawCharacterButton(new Rect(x, y, 28f, 28f), CharacterControl.PreviousMember, "‹");
                DrawCharacterButton(new Rect(x + 34f, y, 28f, 28f), CharacterControl.NextMember, "›");
            }
            float headingOffset = characterCreationMode ? 0f : 70f;
            if (!characterCreationMode && captainPortrait != null)
            {
                GUI.DrawTexture(new Rect(x + 70, y, 28, 32), captainPortrait, ScaleMode.ScaleToFit);
                headingOffset += 34;
            }
            GUI.Label(new Rect(x + headingOffset, y, width - headingOffset, 28f), name, headingStyle);
            DrawCharacterButton(new Rect(x, y + 41f, 28f, 28f), CharacterControl.PreviousField, "‹");
            DrawCharacterButton(new Rect(x + 34f, y + 41f, 28f, 28f), CharacterControl.NextField, "›");
            string fieldName = characterCreationMode ? SelectedCreationField?.Name : SelectedCharacterField?.Label;
            GUI.Label(new Rect(x + 70f, y + 41f, width - 70f, 28f), DeadfireCharacter.CaptainGroup(characterCreationMode ? null : SelectedCharacterField) + "  ·  " + fieldName, bodyStyle);
            if (characterOriginal != null)
            {
                string current = L("character.current", "Current value: {0}", characterOriginal);
                if (effectiveCharacterValue != null)
                    current = L("character.effective", "Base: {0}  ·  With modifiers: {1}", characterOriginal, effectiveCharacterValue);
                bool healthField = !characterCreationMode && DeadfireCharacter.IsHealthField(SelectedCharacterField);
                float currentHeight = healthField
                    ? Mathf.Max(24f, Mathf.Ceil(partyDetailsStyle.CalcHeight(new GUIContent(current), width))) : 24f;
                GUI.Label(new Rect(x, y + 79f, width, currentHeight), current, healthField ? partyDetailsStyle : mutedStyle);
                if (ShowCharacterValue)
                    y += currentHeight - 24f;
            }
            if (ShowCharacterValue)
            {
                float valueOffset = characterChoices.Count > 1 ? 70f : 0f;
                if (valueOffset > 0f)
                {
                    DrawCharacterButton(new Rect(x, y + 112f, 28f, 26f), CharacterControl.PreviousChoice, "‹");
                    DrawCharacterButton(new Rect(x + 34f, y + 112f, 28f, 26f), CharacterControl.NextChoice, "›");
                }
                var valueArea = new Rect(x + valueOffset, y + 112f, Mathf.Min(width - valueOffset, 420f), 26f);
                if (valueArea.Contains(Event.current.mousePosition))
                    characterHovered = CharacterControl.Value;
                if (Event.current.type == EventType.MouseDown && valueArea.Contains(Event.current.mousePosition))
                    ActivateCharacter(CharacterControl.Value);
                GUI.SetNextControlName(CharacterValueField);
                string typed = GUI.TextField(valueArea, characterValue, characterChoices.Count > 0 ? 512 : 96, entryStyle);
                if (typed != characterValue)
                {
                    characterValue = typed;
                    characterChoiceFilter = string.Empty;
                    characterStatus = null;
                }
                if (focusingCharacterValue && GUI.GetNameOfFocusedControl() != CharacterValueField)
                    GUI.FocusControl(CharacterValueField);
                if (!focusingCharacterValue && GUI.GetNameOfFocusedControl() == CharacterValueField)
                    GUIUtility.keyboardControl = 0;
                DrawCharacterButton(new Rect(x, y + 149f, 191f, 28f), CharacterControl.Preview,
                    L("character.preview.name", "Preview Edit"));
            }
            if (characterCheckpoint != null)
                DrawCharacterButton(new Rect(x, y + 187f, 198f, 28f), CharacterControl.Restore,
                    L("character.restore.name", "Restore checkpoint"));
            if ((characterCreationMode ? creationUndo != null : characterUndo != null))
                DrawCharacterButton(new Rect(x + 206f, y + 187f, 177f, 28f), CharacterControl.Undo,
                    L("character.undo.live", "Undo live edit"));
            GUI.Label(new Rect(x, y + 227f, width, 55f), CharacterBusy ? L("character.busy", "Deadfire is working…") :
                DeadfireCharacter.RangerAllocationStatus ?? characterStatus ?? CaptainPartyStatus(), helpStyle);
            if (!characterCreationMode && area.yMax > y + 316)
            {
                if (GUI.Button(new Rect(x, y + 284, width * 0.29f, 28), "Party size", buttonStyle)) OpenFavorite("tool.Party");
                if (GUI.Button(new Rect(x + width * 0.30f, y + 284, width * 0.34f, 28), "Breakdown", buttonStyle)) OpenFavorite("desk.Breakdown");
                if (GUI.Button(new Rect(x + width * 0.65f, y + 284, width * 0.35f, 28), "Combat & recovery", buttonStyle)) OpenFavorite("tool.Combat");
            }
        }

        private void DrawCharacterButton(Rect area, CharacterControl control, string label)
        {
            bool over = area.Contains(Event.current.mousePosition);
            if (over)
                characterHovered = control;
            bool active = CharacterControlEnabled(control);
            Fill(area, active && (over || !pointerHelp && characterFocused == control) ? Selection : Panel);
            bool previous = GUI.enabled;
            bool clicked;
            try
            {
                GUI.enabled = previous && active;
                clicked = GUI.Button(area, new GUIContent(LocalAction(label, area, buttonStyle), CharacterTopics[(int)control].Description), buttonStyle);
            }
            finally { GUI.enabled = previous; }
            if (clicked)
                ActivateCharacter(control);
        }
    }
}
