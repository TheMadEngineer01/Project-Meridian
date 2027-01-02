using System;
using System.Collections.Generic;
using Game;
using UnityConsole.Reforged.Deadfire;
using UnityEngine;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private IReadOnlyList<DeadfireQuestRow> storyQuests = Array.Empty<DeadfireQuestRow>();
        private IReadOnlyList<DeadfireQuests.Change> storyQuestActions = Array.Empty<DeadfireQuests.Change>();
        private const string QuestSearchField = "Reforged.Story.QuestSearch";
        private string storyQuestQuery = string.Empty;
        private bool storyQuestCatalogue;
        private int questActionIndex;
        private DeadfireQuests.Preview storyQuestPreview;
        private DeadfireDialogue.Preview storyDialoguePreview;
        private int storyQuestIndex;
        private float nextQuestRefresh;
        private Vector2 storyQuestScroll;
        private bool storyQuestsTab, storyDialogueTab;
        private NPCInteraction[] storyDialogueTargets = Array.Empty<NPCInteraction>();
        private int[] storyDialogueBranches = Array.Empty<int>();
        private int storySpeakerIndex, storyBranchIndex;
        private readonly OverlayEdits dialogueDebugEdits = new OverlayEdits();

        private bool HasStructuredStoryPreview => storyQuestPreview != null || storyDialoguePreview != null;
        private DeadfireQuestRow SelectedQuest => storyQuests.Count > 0 ? storyQuests[storyQuestIndex] : null;
        private DeadfireQuests.Change SelectedQuestAction => storyQuestActions.Count > 0 ? storyQuestActions[questActionIndex] : null;
        private string StructuredStoryPreviewTitle =>
            storyQuestPreview != null ? "Preview quest change" : "Preview conversation";

        private string StructuredStoryPreviewText => storyQuestPreview != null
            ? storyQuestPreview.Action == null
                ? $"{storyQuestPreview.State.Title}\nDeadfire will evaluate eligible transitions after creating a separate save."
                : $"{storyQuestPreview.State.Title}\n{storyQuestPreview.Action.Label}\n{DescribeQuestConfirmation(storyQuestPreview.Action)}"
            : $"{storyDialoguePreview.ActorName} · {DescribeDialogueEntry(storyDialoguePreview.ReplayNode)}\nReforged creates a separate save. Native responses use the current story conditions and may run their authored effects.";

        private static string DescribeQuestConfirmation(DeadfireQuests.Change action) => action.AuthoredNode == null
            ? "Reforged creates a separate save. Authored scripts, journal changes, or achievements can follow."
            : "After a separate save, Deadfire checks the current quest paths. The selected ending must be the only eligible next state. Native quest scripts and effects can follow.";

        private void RefreshQuestRows()
        {
            nextQuestRefresh = Time.unscaledTime + 1f;
            Guid previous = SelectedQuest?.Id ?? Guid.Empty;
            storyQuests = StoryReady ? DeadfireQuests.Read(storyQuestCatalogue, storyQuestQuery.Trim()) : Array.Empty<DeadfireQuestRow>();
            storyQuestIndex = 0;
            for (int index = 0; index < storyQuests.Count; index++)
            {
                if (storyQuests[index].Id != previous)
                    continue;
                storyQuestIndex = index;
                RefreshQuestActions(false);
                return;
            }
            storyQuestScroll = Vector2.zero;
            RefreshQuestActions(true);
        }

        private void RefreshQuestActions(bool reset)
        {
            storyQuestActions = SelectedQuest == null ? Array.Empty<DeadfireQuests.Change>() : DeadfireQuests.ReadChanges(SelectedQuest.Id);
            questActionIndex = reset ? 0 : Mathf.Clamp(questActionIndex, 0, Mathf.Max(0, storyQuestActions.Count - 1));
        }

        private void ExitStructuredStoryPreview()
        {
            storyQuestPreview = null;
            storyDialoguePreview = null;
        }

        private void ActivateStructuredStory(StoryControl control)
        {
            switch (control)
            {
                case StoryControl.QuestPrevious:
                case StoryControl.QuestNext:
                    int step = control == StoryControl.QuestNext ? 1 : -1;
                    storyQuestIndex = (storyQuestIndex + step + storyQuests.Count) % storyQuests.Count;
                    storyQuestScroll = Vector2.zero;
                    RefreshQuestActions(true);
                    break;
                case StoryControl.QuestSearch: nextStoryEditor = QuestSearchField; break;
                case StoryControl.QuestCatalogue:
                    storyQuestCatalogue = !storyQuestCatalogue;
                    RefreshQuestRows();
                    break;
                case StoryControl.QuestActionPrevious:
                case StoryControl.QuestActionNext:
                    int actionStep = control == StoryControl.QuestActionNext ? 1 : -1;
                    questActionIndex = (questActionIndex + actionStep + storyQuestActions.Count) % storyQuestActions.Count;
                    break;
                case StoryControl.PreviewQuestAction:
                    if (DeadfireQuests.TryPreviewChange(SelectedQuest.Id, SelectedQuestAction, out storyQuestPreview, out storyStatus))
                        storyFocused = StoryControl.Confirm;
                    break;
                case StoryControl.EvaluateQuest:
                    if (DeadfireQuests.TryPreview(SelectedQuest.Id, out storyQuestPreview, out storyStatus))
                        storyFocused = StoryControl.Confirm;
                    break;
                case StoryControl.OpenDialogue:
                    bool ready = SelectedSpeaker == null
                        ? DeadfireDialogue.TryPreview(out storyDialoguePreview, out storyStatus)
                        : DeadfireDialogue.TryPreview(SelectedSpeaker, SelectedBranch, out storyDialoguePreview, out storyStatus);
                    if (ready)
                        storyFocused = StoryControl.Confirm;
                    break;
                case StoryControl.DialogueRefresh: RefreshDialogueTargets(); break;
                case StoryControl.DialoguePrevious:
                case StoryControl.DialogueNext:
                    int speakerStep = control == StoryControl.DialogueNext ? 1 : -1;
                    storySpeakerIndex = (storySpeakerIndex + speakerStep + storyDialogueTargets.Length) % storyDialogueTargets.Length;
                    RefreshDialogueBranches();
                    break;
                case StoryControl.DialogueBranch:
                    storyBranchIndex = (storyBranchIndex + 1) % (storyDialogueBranches.Length + 1);
                    break;
                case StoryControl.DialogueDebug: PreviewDialogueDebug(); break;
                case StoryControl.UndoDialogueDebug:
                    if (dialogueDebugEdits.Undo(out storyStatus))
                        storyFocused = StoryControl.DialogueDebug;
                    break;
            }
        }

        private bool StartStructuredStoryChange()
        {
            if (storyQuestPreview != null)
            {
                var preview = storyQuestPreview;
                ExitStoryControls();
                storyStatus = "Creating the pre-change checkpoint…";
                StartCoroutine(DeadfireQuests.Evaluate(preview, (checkpoint, changed, error) =>
                {
                    if (checkpoint != null)
                        storyCheckpoint = checkpoint;
                    storyStatus = error ?? ((changed ? "Updated · " : "Unchanged · ") + ObservedQuest(preview.State.Id) +
                        (checkpoint == null ? "" : " · " + checkpoint.Label));
                    if (IsOpen && storyQuestsTab)
                        RefreshQuestRows();
                }));
                return true;
            }
            if (storyDialoguePreview != null)
            {
                var preview = storyDialoguePreview;
                ExitStoryControls();
                storyStatus = "Creating the pre-conversation checkpoint…";
                StartCoroutine(DeadfireDialogue.Open(preview, (checkpoint, entered, error) =>
                {
                    if (checkpoint != null)
                        storyCheckpoint = checkpoint;
                    storyStatus = error ?? $"Opened the selected conversation with {preview.ActorName}.";
                    if (entered)
                        Close();
                }));
                return true;
            }
            return false;
        }

        private void DrawStructuredStory(Rect area)
        {
            if (storyQuestsTab)
                DrawQuestJournal(area);
            else
                DrawStoryDialogue(area);
        }

        private void DrawQuestJournal(Rect area)
        {
            if (!DeadfireQuests.IsBusy && Time.unscaledTime >= nextQuestRefresh)
                RefreshQuestRows();
            float x = area.x;
            float y = area.y;
            float width = area.width;
            string query = DrawStoryField(new Rect(x, y + 2f, width - 130f, 25f), StoryControl.QuestSearch, QuestSearchField, storyQuestQuery, 90);
            if (!string.Equals(query, storyQuestQuery, StringComparison.Ordinal))
            {
                storyQuestQuery = query;
                RefreshQuestRows();
            }
            DrawStoryButton(new Rect(x + width - 122f, y + 2f, 122f, 25f), StoryControl.QuestCatalogue,
                storyQuestCatalogue ? "Journal only" : "All · spoilers", storyQuestCatalogue);
            y += 33f;
            float footerY = y + Mathf.Max(91f, area.yMax - y - 107f);
            DeadfireQuestRow selected = SelectedQuest;
            if (selected == null)
            {
                GUI.Label(new Rect(x, y + 4f, width, 36f), L("caption.noStartedQuestsIn", "No started quests in this journal."), helpStyle);
            }
            else
            {
                DrawStoryButton(new Rect(x, y + 2f, 31f, 26f), StoryControl.QuestPrevious, "‹");
                DrawStoryButton(new Rect(x + 37f, y + 2f, 31f, 26f), StoryControl.QuestNext, "›");
                GUI.Label(new Rect(x + 80f, y + 2f, width - 80f, 26f), selected.Title, bodyStyle);
                string state = selected.Failed ? "Failed" : selected.Complete ? "Complete" : selected.Active ? "Active" :
                    selected.Started ? "Inactive" : "Unstarted";
                GUI.Label(new Rect(x, y + 34f, width, 22f), $"{state} · {storyQuestIndex + 1}/{storyQuests.Count}", mutedStyle);
                float listHeight = Mathf.Max(24f, footerY - y - 63f);
                DrawQuestObjectives(new Rect(x, y + 59f, width, listHeight), selected.Objectives);
                DrawStoryButton(new Rect(x, footerY + 2f, 133f, 25f), StoryControl.EvaluateQuest, "Reevaluate");
                if (SelectedQuestAction != null)
                {
                    DrawStoryButton(new Rect(x, footerY + 33f, 30f, 25f), StoryControl.QuestActionPrevious, "‹");
                    DrawStoryButton(new Rect(x + 35f, footerY + 33f, 30f, 25f), StoryControl.QuestActionNext, "›");
                    GUI.Label(new Rect(x + 73f, footerY + 35f, width - 190f, 40f), SelectedQuestAction.Label, helpStyle);
                    DrawStoryButton(new Rect(x + width - 108f, footerY + 33f, 108f, 25f), StoryControl.PreviewQuestAction,
                        SelectedQuestAction.Kind == DeadfireQuests.ChangeKind.Addendum ? "Addendum" : "Preview state");
                }
            }
            if (storyCheckpoint != null)
            {
                float restoreX = selected == null ? x : x + 142f;
                DrawStoryButton(new Rect(restoreX, footerY + 2f, Mathf.Min(176f, area.xMax - restoreX), 27f), StoryControl.Restore, "Restore checkpoint");
            }
            GUI.Label(new Rect(x, footerY + 71f, width, 34f), storyStatus, helpStyle);
        }

        private void DrawQuestObjectives(Rect area, IReadOnlyList<DeadfireQuestObjective> objectives)
        {
            if (objectives.Count == 0)
            {
                GUI.Label(area, L("caption.noObjectivesRecorded", "No objectives recorded."), helpStyle);
                return;
            }

            float textWidth = Mathf.Max(100f, area.width - 23f);
            float height = 0f;
            foreach (DeadfireQuestObjective objective in objectives)
                height += 23f + QuestDescriptionHeight(objective, textWidth);
            storyQuestScroll = GUI.BeginScrollView(area, storyQuestScroll, new Rect(0, 0, textWidth, height));
            try
            {
                float y = 0f;
                foreach (DeadfireQuestObjective objective in objectives)
                {
                    string state = objective.Failed ? "Failed" : objective.Active ? "Active" : objective.Ended ? "Complete" : "Visited";
                    GUI.Label(new Rect(0, y, textWidth, 21f), $"{state} · {objective.Title}", bodyStyle);
                    float descriptionHeight = QuestDescriptionHeight(objective, textWidth);
                    GUI.Label(new Rect(3f, y + 20f, textWidth - 3f, descriptionHeight), objective.Description, helpStyle);
                    y += 23f + descriptionHeight;
                }
            }
            finally { GUI.EndScrollView(); }
        }

        private float QuestDescriptionHeight(DeadfireQuestObjective objective, float textWidth) =>
            string.IsNullOrWhiteSpace(objective.Description) ? 6f : helpStyle.CalcHeight(new GUIContent(objective.Description), textWidth - 3f) + 8f;

        private void DrawStoryDialogue(Rect area)
        {
            float x = area.x;
            float y = area.y;
            DrawStoryButton(new Rect(x, y + 4f, 125f, 26f), StoryControl.DialogueRefresh, "Refresh nearby");
            DrawStoryButton(new Rect(x + 134f, y + 4f, 30f, 26f), StoryControl.DialoguePrevious, "‹");
            DrawStoryButton(new Rect(x + 171f, y + 4f, 30f, 26f), StoryControl.DialogueNext, "›");
            GUI.Label(new Rect(x, y + 38f, area.width, 28f), SelectedSpeaker == null ? "No nearby conversation partners" :
                DeadfireDialogue.DisplayName(SelectedSpeaker) + " · " +
                    Vector3.Distance(Game.GameState.PlayerCharacter.transform.position, SelectedSpeaker.transform.position).ToString("0.0") +
                    " m", headingStyle);
            DrawStoryButton(new Rect(x, y + 71f, 190f, 25f), StoryControl.DialogueBranch, DescribeDialogueEntry(SelectedBranch));
            DrawStoryButton(new Rect(x + 200f, y + 71f, 153f, 25f), StoryControl.OpenDialogue, "Preview conversation");
            GUI.Label(new Rect(x, y + 105f, area.width, 36f), "Replay may run scripts. Localization debug is independent of History narration.", helpStyle);
            DrawStoryButton(new Rect(x, y + 145f, 183f, 26f), StoryControl.DialogueDebug,
                DeadfireLegacyOptions.DialogueDebugEnabled ? "Localization debug · On" : "Localization debug · Off");
            if (dialogueDebugEdits.HasUndo)
                DrawStoryButton(new Rect(x + 191f, y + 145f, 96f, 26f), StoryControl.UndoDialogueDebug, "Undo debug");
            if (storyCheckpoint != null)
                DrawStoryButton(new Rect(x, y + 178f, 174f, 27f), StoryControl.Restore, "Restore checkpoint");
            GUI.Label(new Rect(x, y + 213f, area.width, 45f), storyStatus, helpStyle);
        }

        private NPCInteraction SelectedSpeaker => storyDialogueTargets.Length == 0 ? null : storyDialogueTargets[storySpeakerIndex];
        private int? SelectedBranch => storyBranchIndex == 0 ? (int?)null : storyDialogueBranches[storyBranchIndex - 1];
        private static string DescribeDialogueEntry(int? node) => node.HasValue ? $"Authored line {node.Value}" : "Native greeting";

        private void RefreshDialogueTargets()
        {
            NPCInteraction old = SelectedSpeaker;
            storyDialogueTargets = DeadfireDialogue.ReadNearby();
            storySpeakerIndex = old == null ? 0 : Mathf.Max(0, Array.IndexOf(storyDialogueTargets, old));
            RefreshDialogueBranches();
        }

        private void RefreshDialogueBranches()
        {
            storyDialogueBranches = SelectedSpeaker == null ? Array.Empty<int>() : DeadfireDialogue.ReadReplayNodes(SelectedSpeaker);
            storyBranchIndex = 0;
        }

        private void PreviewDialogueDebug()
        {
            bool before = DeadfireLegacyOptions.DialogueDebugEnabled;
            dialogueDebugEdits.Stage($"Localization diagnostics · {(before ? "On → Off" : "Off → On")}",
                (out UndoOverlayEdit undo, out string message) =>
                {
                    undo = null;
                    if (!DeadfireLegacyOptions.TrySetDialogueDebug(before, !before, out message))
                        return false;
                    message = "Applied the localization display setting.";
                    undo = (out string error) => DeadfireLegacyOptions.TrySetDialogueDebug(!before, before, out error);
                    return true;
                });
            storyFocused = StoryControl.Confirm;
        }
    }
}
