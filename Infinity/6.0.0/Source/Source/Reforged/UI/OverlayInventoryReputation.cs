using System;
using System.Collections.Generic;
using System.Globalization;
using UnityConsole.Reforged.Deadfire;
using UnityEngine;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private enum ReputationControl { Return, Refresh, Dispositions, Factions, Companions, Previous, Next, Score, Preview, Undo, Apply, Cancel }
        private const string ReputationScoreField = "Reforged.Inventory.Reputation.Score";
        private static readonly ReputationControl[] ReputationControls =
            (ReputationControl[])Enum.GetValues(typeof(ReputationControl));
        private static readonly HelpTopic ReputationBrowseHelp = new HelpTopic("reputation.browse", "Browse reputation",
            "Choose a group and use the arrows to select one native score. Companion relationships are directional.");
        private static readonly HelpTopic ReputationEditHelp = new HelpTopic("reputation.edit", "Change a score",
            "Preview the exact score. Edits update the native value without running threshold scripts or awarding achievements.");
        private readonly OverlayEdits reputationEdits = new OverlayEdits();
        private IReadOnlyList<DeadfireReputation.Entry> reputationRows = Array.Empty<DeadfireReputation.Entry>();
        private DeadfireReputationKind reputationKind;
        private ReputationControl reputationFocus;
        private bool inventoryReputationOpen, reputationEditing;
        private int reputationIndex;
        private string reputationScore = string.Empty, reputationStatus;

        private HelpTopic ReputationHelp => reputationFocus >= ReputationControl.Score ? ReputationEditHelp : ReputationBrowseHelp;
        private DeadfireReputation.Entry SelectedReputation =>
            reputationRows.Count == 0 ? null : reputationRows[reputationIndex];

        private void OpenReputation()
        {
            inventoryReputationOpen = true;
            reputationFocus = ReputationControl.Dispositions;
            RefreshReputation();
        }

        private void ExitReputation()
        {
            if (!inventoryReputationOpen)
                return;
            inventoryReputationOpen = false;
            reputationEdits.Cancel();
            reputationEditing = false;
            if (GUIUtility.keyboardControl != 0)
                GUIUtility.keyboardControl = 0;
        }

        private void RefreshReputation()
        {
            string key = SelectedReputation?.Key;
            reputationRows = DeadfireReputation.Read(reputationKind);
            int previous = FindIndexByKey();
            reputationIndex = previous < 0 ? 0 : previous;
            ReadReputationScore();
            reputationEdits.ClearStaleUndo();

            int FindIndexByKey()
            {
                for (int index = 0; index < reputationRows.Count; index++)
                {
                    if (reputationRows[index].Key == key)
                        return index;
                }
                return -1;
            }
        }

        private void ReadReputationScore() =>
            reputationScore = SelectedReputation?.Value.ToString(CultureInfo.InvariantCulture) ?? string.Empty;

        private void PreviewFreeRecipes()
        {
            bool original = DeadfireLegacyOptions.FreeRecipesEnabled;
            string action = original ? "Disable" : "Enable";
            inventoryEdits.Stage(action + " free recipes for this game process?\nSkip costs, skill and creation checks. Visibility and item compatibility still apply. Disabling leaves crafted items intact.", (out UndoOverlayEdit undo, out string message) =>
            {
                undo = null;
                if (!DeadfireLegacyOptions.TrySetFreeRecipes(original, !original, out message))
                    return false;
                undo = (out string error) => DeadfireLegacyOptions.TrySetFreeRecipes(!original, original, out error);
                message = "Free recipes " + (original ? "disabled." : "enabled.");
                return true;
            });
            inventoryFocused = InventoryControl.Apply;
        }

        private void StageReputation()
        {
            if (!int.TryParse(reputationScore, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int score))
            {
                reputationStatus = "Enter a whole-number score.";
                return;
            }
            if (!DeadfireReputation.TryPreview(SelectedReputation, score, out DeadfireReputation.Change change, out reputationStatus))
                return;
            reputationEdits.Stage($"{change.Row.Label}  ·  {change.Before} → {change.After}\nScore only. Story and threshold scripts may stay unchanged.",
                (out UndoOverlayEdit undo, out string message) =>
                {
                    undo = null;
                    if (!DeadfireReputation.TryApply(change, out DeadfireReputation.Change applied, out message))
                        return false;
                    undo = (out string error) => DeadfireReputation.TryUndo(change, applied, out error);
                    message = "Score updated.";
                    return true;
                });
            reputationFocus = ReputationControl.Apply;
        }

        private bool NavigateReputation(OverlayNavigation direction)
        {
            if (reputationEditing)
            {
                if (direction == OverlayNavigation.Accept || direction == OverlayNavigation.Back)
                {
                    reputationEditing = false;
                    GUIUtility.keyboardControl = 0;
                }
                return true;
            }
            switch (direction)
            {
                case OverlayNavigation.Back:
                case OverlayNavigation.Left:
                    ActivateReputation(reputationEdits.HasPreview ? ReputationControl.Cancel : ReputationControl.Return);
                    break;
                case OverlayNavigation.Accept:
                    ActivateReputation(reputationFocus);
                    break;
                case OverlayNavigation.Up:
                case OverlayNavigation.Down:
                case OverlayNavigation.Right:
                    int step = direction == OverlayNavigation.Up ? -1 : 1;
                    int index = (int)reputationFocus;
                    do
                    {
                        index = (index + step + ReputationControls.Length) % ReputationControls.Length;
                    } while (!ReputationControlEnabled(ReputationControls[index]));
                    reputationFocus = ReputationControls[index];
                    break;
            }
            return true;
        }

        private bool ReputationControlEnabled(ReputationControl control)
        {
            if (reputationEdits.HasPreview)
                return control == ReputationControl.Apply || control == ReputationControl.Cancel;
            switch (control)
            {
                case ReputationControl.Previous: return reputationIndex > 0;
                case ReputationControl.Next: return reputationIndex + 1 < reputationRows.Count;
                case ReputationControl.Score:
                case ReputationControl.Preview: return SelectedReputation?.IsEditable == true && !snapshot.InCombat;
                case ReputationControl.Undo: return reputationEdits.HasUndo && !snapshot.InCombat;
                case ReputationControl.Apply:
                case ReputationControl.Cancel: return false;
                default: return true;
            }
        }

        private void ActivateReputation(ReputationControl control)
        {
            if (!ReputationControlEnabled(control))
                return;
            reputationFocus = control;
            reputationStatus = null;
            switch (control)
            {
                case ReputationControl.Return:
                    ExitReputation();
                    inventoryFocused = InventoryControl.Reputation;
                    break;
                case ReputationControl.Refresh:
                    RefreshReputation();
                    break;
                case ReputationControl.Dispositions:
                case ReputationControl.Factions:
                case ReputationControl.Companions:
                    reputationKind = (DeadfireReputationKind)((int)control - (int)ReputationControl.Dispositions);
                    RefreshReputation();
                    break;
                case ReputationControl.Previous:
                case ReputationControl.Next:
                    reputationIndex += control == ReputationControl.Previous ? -1 : 1;
                    ReadReputationScore();
                    break;
                case ReputationControl.Score:
                    reputationEditing = true;
                    break;
                case ReputationControl.Preview:
                    StageReputation();
                    break;
                case ReputationControl.Apply:
                    reputationEdits.Apply(out reputationStatus);
                    reputationFocus = reputationEdits.HasUndo ? ReputationControl.Undo : ReputationControl.Preview;
                    RefreshReputation();
                    break;
                case ReputationControl.Cancel:
                    reputationEdits.Cancel();
                    reputationFocus = ReputationControl.Preview;
                    break;
                case ReputationControl.Undo:
                    if (reputationEdits.Undo(out reputationStatus))
                        reputationStatus = "Previous score restored.";
                    reputationFocus = ReputationControl.Preview;
                    RefreshReputation();
                    break;
            }
        }

        private void DrawReputation(Rect area)
        {
            float x = area.x + 12f, y = area.y + 10f, width = area.width - 24f;
            if (reputationEdits.HasPreview)
            {
                GUI.Label(new Rect(x, y, width, 28f), L("caption.reviewReputationEdit", "Review reputation edit"), headingStyle);
                GUI.Label(new Rect(x, y + 38f, width, 68f), reputationEdits.Description, helpStyle);
                DrawReputationButton(new Rect(x, y + 111f, 84f, 26f), ReputationControl.Apply, "Apply");
                DrawReputationButton(new Rect(x + 91f, y + 111f, 84f, 26f), ReputationControl.Cancel, "Cancel");
                return;
            }

            DrawReputationButton(new Rect(x, y, 84f, 26f), ReputationControl.Return, "Inventory");
            DrawReputationButton(new Rect(x + 91f, y, 84f, 26f), ReputationControl.Refresh, "Refresh");
            float tabWidth = (width - 12f) / 3f;
            DrawReputationButton(new Rect(x, y + 34f, tabWidth, 26f), ReputationControl.Dispositions, "Dispositions");
            DrawReputationButton(new Rect(x + tabWidth + 6f, y + 34f, tabWidth, 26f), ReputationControl.Factions, "Factions");
            DrawReputationButton(new Rect(x + 2f * (tabWidth + 6f), y + 34f, tabWidth, 26f), ReputationControl.Companions, "Companions");
            DeadfireReputation.Entry item = SelectedReputation;
            GUI.Label(new Rect(x, y + 71f, width, 27f), item?.Label ?? "No scores available", headingStyle);
            DrawReputationButton(new Rect(x, y + 103f, 34f, 25f), ReputationControl.Previous, "<");
            GUI.Label(new Rect(x + 41f, y + 102f, 90f, 25f),
                item == null ? "0 / 0" : $"{reputationIndex + 1} / {reputationRows.Count}", bodyStyle);
            DrawReputationButton(new Rect(x + 137f, y + 103f, 34f, 25f), ReputationControl.Next, ">");
            if (item != null)
            {
                GUI.Label(new Rect(x, y + 142f, 130f, 26f), $"Current {item.Value}", bodyStyle);
                GUI.SetNextControlName(ReputationScoreField);
                bool oldEnabled = GUI.enabled;
                GUI.enabled = oldEnabled && ReputationControlEnabled(ReputationControl.Score);
                reputationScore = GUI.TextField(new Rect(x + 137f, y + 142f, 93f, 25f), reputationScore, 12, entryStyle);
                GUI.enabled = oldEnabled;
                if (reputationEditing && Event.current.type == EventType.Repaint)
                    GUI.FocusControl(ReputationScoreField);
                if (GUI.GetNameOfFocusedControl() == ReputationScoreField)
                    reputationEditing = true;
                DrawReputationButton(new Rect(x, y + 178f, 118f, 26f), ReputationControl.Preview, "Preview score");
                DrawReputationButton(new Rect(x + 126f, y + 178f, 84f, 26f), ReputationControl.Undo, "Undo");
            }
            if (!string.IsNullOrEmpty(reputationStatus))
                GUI.Label(new Rect(x, y + 213f, width, 62f), reputationStatus, helpStyle);
        }

        private void DrawReputationButton(Rect rect, ReputationControl control, string label)
        {
            bool hover = rect.Contains(Event.current.mousePosition);
            if (pointerHelp && hover && Event.current.type == EventType.MouseMove)
                reputationFocus = control;
            Fill(rect, hover || (!pointerHelp && reputationFocus == control) ? Selection : Panel);
            bool previous = GUI.enabled;
            GUI.enabled = previous && ReputationControlEnabled(control);
            try
            {
                if (GUI.Button(rect, LocalAction(label, rect, buttonStyle), buttonStyle))
                {
                    reputationEditing = false;
                    GUIUtility.keyboardControl = 0;
                    ActivateReputation(control);
                }
            }
            finally { GUI.enabled = previous; }
        }
    }
}
