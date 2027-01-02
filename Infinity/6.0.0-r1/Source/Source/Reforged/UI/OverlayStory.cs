using System;
using System.Collections.Generic;
using System.Globalization;
using UnityConsole.Reforged.Deadfire;
using UnityEngine;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private enum StoryControl
        {
            GlobalsTab, QuestsTab, DialogueTab, ConsoleTab, AchievementsTab,
            Search, Previous, Next, Value, Edit, QuestPrevious, QuestNext, EvaluateQuest, OpenDialogue,
            Command, RunCommand, EnableCheats, DisableCheats, UndoCheats,
            EnableAchievements, DisableAchievements, UndoAchievements, Restore, Confirm, Cancel,
            RulesTab, RuleDifficulty, RuleScaling, RuleScaleUp, RuleExpert, RuleWael,
            QuestSearch, QuestCatalogue, QuestActionPrevious, QuestActionNext, PreviewQuestAction,
            DialogueRefresh, DialoguePrevious, DialogueNext, DialogueBranch, DialogueDebug, UndoDialogueDebug,
            ChooseDifficulty, ChooseScaling, ChooseGlobalPreset, ToggleGlobalPreset, ResetGlobal,
            CommandHelp, CommandPrevious, CommandNext, CommandOption, CommandCopy, PlatformResults
        }

        private static readonly HelpTopic[] StoryTopics =
        {
            new HelpTopic("story.globals", "Global values", "Browse and edit stored native global variables."),
            new HelpTopic("story.quests", "Quests", "Inspect the loaded journal and preview evaluating an active quest."),
            new HelpTopic("story.dialogue", "Dialogue", "Preview reopening an audited native conversation from its authored entrance."),
            new HelpTopic("story.console", "Console", "Use IRoll20s to preview a cheat toggle. Other native commands create a save checkpoint before running."),
            new HelpTopic("story.achievements", "Achievements", "Manage cheat access and achievement reporting for this save."),
            new HelpTopic("story.global.search", "Search global values", "Search Deadfire's native global variable names."),
            new HelpTopic("story.global.previous", "Previous global", "View the previous matching value."),
            new HelpTopic("story.global.next", "Next global", "View the next matching value."),
            new HelpTopic("story.global.value", "Proposed integer", "Enter the new signed integer for the selected global value."),
            new HelpTopic("story.global.edit", "Preview edit", "Compare the stored value with the proposed value before creating a save checkpoint."),
            new HelpTopic("story.quest.previous", "Previous quest", "View the previous started quest in the journal."),
            new HelpTopic("story.quest.next", "Next quest", "View the next started quest in the journal."),
            new HelpTopic("story.quest.evaluate", "Preview quest evaluation", "Create a checkpoint and let Deadfire apply the quest's authored conditions."),
            new HelpTopic("story.dialogue.open", "Preview greeting", "Create a checkpoint and use Namai's native interaction when the Watcher is within range."),
            new HelpTopic("story.console.command", "Native command", "Enter one Deadfire console command and its arguments."),
            new HelpTopic("story.console.run", "Preview command", "Review the exact command and recovery scope before running it."),
            new HelpTopic("story.cheats.enable", "Enable cheats", "Preview enabling commands that require cheats in this save."),
            new HelpTopic("story.cheats.disable", "Disable cheats", "Preview disabling commands that require cheats in this save."),
            new HelpTopic("story.cheats.undo", "Undo cheat setting", "Restore the previous cheat setting for this save."),
            new HelpTopic("story.achievements.enable", "Enable achievement reporting", "Resume achievement reporting. Deadfire may sync progress recorded while reporting was disabled."),
            new HelpTopic("story.achievements.disable", "Disable achievement reporting", "Pause achievement reporting. Deadfire may still record progress locally."),
            new HelpTopic("story.achievements.undo", "Undo achievement setting", "Restore the previous achievement reporting setting."),
            new HelpTopic("story.global.restore", "Restore checkpoint", "Preview restoring the native checkpoint recorded before the last checkpoint-backed Story action."),
            new HelpTopic("story.global.confirm", "Confirm", "Apply the previewed change or restore the listed checkpoint."),
            new HelpTopic("story.global.cancel", "Cancel", "Discard the preview."),
            new HelpTopic("story.rules", "Game rules", "View the playthrough's rules and preview changes to supported settings."),
            new HelpTopic("story.rules.difficulty", "Difficulty", "Preview the next native difficulty. The preview includes world effects and recovery."),
            new HelpTopic("story.rules.scaling", "Level scaling", "Preview cycling between no scaling, critical path, and all encounters."),
            new HelpTopic("story.rules.up", "Scale upwards", "Preview changing whether level-scaled encounters only scale upwards."),
            new HelpTopic("story.rules.expert", "Expert Mode", "Preview switching Expert Mode. Pause achievement reporting before enabling it."),
            new HelpTopic("story.rules.wael", "Wael's Challenge", "Preview changing the native challenge that hides combat numbers."),
            new HelpTopic("story.quest.search", "Find a quest", "Search by title, developer name, or quest ID."),
            new HelpTopic("story.quest.catalogue", "Quest catalogue", "Switch between your journal and all loaded quests, including quests you have not started."),
            new HelpTopic("story.quest.action.previous", "Previous quest action", "View the previous authored state or addendum available for the selected quest."),
            new HelpTopic("story.quest.action.next", "Next quest action", "View the next authored state or addendum available for the selected quest."),
            new HelpTopic("story.quest.action.preview", "Preview quest change", "Review the target state and recovery save before applying an authored quest action."),
            new HelpTopic("story.dialogue.refresh", "Refresh nearby speakers", "Find loaded conversation partners within the Watcher's native talking range."),
            new HelpTopic("story.dialogue.previous", "Previous speaker", "View the previous conversation partner."),
            new HelpTopic("story.dialogue.next", "Next speaker", "View the next conversation partner."),
            new HelpTopic("story.dialogue.branch", "Replay entry", "Choose the native greeting, a previously visited line, or a repeatable line whose conditions currently pass."),
            new HelpTopic("story.dialogue.debug", "Localization debugging", "Preview displaying Deadfire's native localization diagnostics."),
            new HelpTopic("story.dialogue.debug.undo", "Undo localization debugging", "Restore the prior localization display setting."),
            new HelpTopic("story.rules.difficulty.choose", "Choose difficulty", "Cycle the proposed difficulty before previewing an edit."),
            new HelpTopic("story.rules.scaling.choose", "Choose level scaling", "Cycle the proposed level-scaling mode before previewing an edit."),
            new HelpTopic("story.global.preset.choose", "Choose a preset flag", "Go to the next legacy preset for the unique item vendor, explored world map, or fine equipment."),
            new HelpTopic("story.global.preset.toggle", "Preview preset toggle", "Preview setting the selected preset flag to on or off. Deadfire applies its authored effects when the relevant content initializes."),
            new HelpTopic("story.global.reset", "Restore initial value", "Preview setting the selected global to its authored initial value."),
            new HelpTopic("story.command.help", "Command help", "Search native command signatures. Copy a choice into the editor, then preview it separately."),
            new HelpTopic("story.command.prev", "Previous command", "Review another matching command."),
            new HelpTopic("story.command.next", "Next command", "Review another matching command."),
            new HelpTopic("story.command.option", "Next argument", "Cycle suggested values without submitting a command."),
            new HelpTopic("story.command.copy", "Copy to editor", "Complete missing arguments and review the exact command."),
            new HelpTopic("story.results", "Platform results", "Read Infinity achievements without requesting a Captain award.")
        };

        private static readonly string[] GlobalPresetIds = WorldReviewPolicy.Presets;

        private const string StorySearchField = "Reforged.Story.Search";
        private const string StoryValueField = "Reforged.Story.Value";
        private const string StoryCommandField = "Reforged.Story.Command";
        private IReadOnlyList<DeadfireGlobalEntry> storyGlobals = Array.Empty<DeadfireGlobalEntry>();
        private StoryControl? storyFocused, storyHovered;
        private string storyQuery = string.Empty, storyValue = string.Empty, storyCommand = string.Empty, storyStatus;
        private string storyEditor, nextStoryEditor;
        private GUIStyle compactStoryButton;
        private readonly OverlayEdits cheatEdits = new OverlayEdits();
        private readonly OverlayEdits achievementEdits = new OverlayEdits();
        private int storyIndex;
        private DeadfireGlobalPreview storyPreview;
        private DeadfireConsole.Preview storyCommandPreview;
        private DeadfireTravelCheckpoint storyCheckpoint;
        private bool storyRestorePreview, storyAchievementsTab, storyConsoleTab;

        private bool StoryReady => snapshot != null && snapshot.State == DeadfirePartyState.Ready;
        private bool InStoryPreview => storyPreview != null || storyCommandPreview != null ||
            storyRestorePreview || cheatEdits.HasPreview || achievementEdits.HasPreview || HasStructuredStoryPreview ||
            storyRulePreview != null || dialogueDebugEdits.HasPreview;
        private DeadfireGlobalEntry SelectedGlobal => storyGlobals.Count == 0 ? null : storyGlobals[storyIndex];

        private HelpTopic StoryHelp
        {
            get
            {
                StoryControl? control = pointerHelp ? storyHovered : storyFocused;
                return control.HasValue ? StoryTopics[(int)control.Value] : null;
            }
        }

        private void RefreshStory()
        {
            if (Game.GameState.PlayerCharacter != null && storyOwner != Game.GameState.PlayerCharacter.SessionID)
            {
                storyOwner = Game.GameState.PlayerCharacter.SessionID;
                storyQuestCatalogue = false;
                storyQuestQuery = "";
                storyCommand = "";
                consoleHelpOpen = false;
                ConfirmCommandContext();
            }
            cheatEdits.ClearStaleUndo();
            achievementEdits.ClearStaleUndo();
            if (storyQuestsTab)
                RefreshQuestRows();
            if (storyDialogueTab)
                RefreshDialogueTargets();
            string previous = SelectedGlobal?.Name;
            storyGlobals = StoryReady ? DeadfireGlobals.Search(storyQuery) : Array.Empty<DeadfireGlobalEntry>();
            storyIndex = 0;
            for (int index = 0; index < storyGlobals.Count; index++)
            {
                if (!string.Equals(storyGlobals[index].Name, previous, StringComparison.Ordinal))
                    continue;
                storyIndex = index;
                break;
            }
            RestoreStoryValueField();
        }

        private void RestoreStoryValueField()
        {
            storyValue = SelectedGlobal?.CurrentValue.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
        }

        private void ExitStoryControls()
        {
            storyPreview = null;
            storyCommandPreview = null;
            storyRestorePreview = false;
            storyRulePreview = null;
            ExitStructuredStoryPreview();
            cheatEdits.Cancel();
            dialogueDebugEdits.Cancel();
            achievementEdits.Cancel();
            storyFocused = null;
            storyHovered = null;
            ClearStoryEditor();
        }

        private void ClearStoryEditor()
        {
            if (storyEditor != null || nextStoryEditor != null)
                nextStoryEditor = string.Empty;
            storyEditor = null;
        }

        private bool StoryUsesTextNavigation(KeyCode key) =>
            storyEditor != null && (key == KeyCode.LeftArrow || key == KeyCode.RightArrow);

        private bool NavigateStory(OverlayNavigation direction)
        {
            if (!StoryReady)
                return false;
            if (storyEditor != null)
            {
                if (direction == OverlayNavigation.Back || direction == OverlayNavigation.Accept)
                    ClearStoryEditor();
                return true;
            }
            if (!storyFocused.HasValue)
            {
                if (direction != OverlayNavigation.Right || !StoryControlEnabled(StoryControl.GlobalsTab))
                    return false;
                storyFocused = storyRulesTab ? StoryControl.RulesTab : storyAchievementsTab ? StoryControl.AchievementsTab :
                    storyConsoleTab ? StoryControl.ConsoleTab : storyQuestsTab ? StoryControl.QuestsTab :
                    storyDialogueTab ? StoryControl.DialogueTab : StoryControl.GlobalsTab;
                return true;
            }
            switch (direction)
            {
                case OverlayNavigation.Up:
                case OverlayNavigation.Down:
                case OverlayNavigation.Right:
                    int start = (int)storyFocused.Value;
                    int step = direction == OverlayNavigation.Up ? -1 : 1;
                    for (int offset = 1; offset <= StoryTopics.Length; offset++)
                    {
                        var control = (StoryControl)((start + step * offset + StoryTopics.Length) % StoryTopics.Length);
                        if (!StoryControlEnabled(control))
                            continue;
                        storyFocused = control;
                        break;
                    }
                    return true;
                case OverlayNavigation.Accept:
                    ActivateStory(storyFocused.Value);
                    return true;
                case OverlayNavigation.Back:
                case OverlayNavigation.Left:
                    if (InStoryPreview)
                        ActivateStory(StoryControl.Cancel);
                    else
                        storyFocused = null;
                    return true;
                default:
                    return false;
            }
        }

        private bool StoryControlEnabled(StoryControl control)
        {
            if (DeadfireGlobals.IsBusy || DeadfireTravel.IsBusy || DeadfireConsole.IsBusy || DeadfireQuests.IsBusy || DeadfireDialogue.IsBusy || DeadfireGameRules.IsBusy)
                return false;
            if (InStoryPreview)
                return control == StoryControl.Confirm || control == StoryControl.Cancel;
            switch (control)
            {
                case StoryControl.GlobalsTab:
                case StoryControl.AchievementsTab:
                case StoryControl.ConsoleTab:
                case StoryControl.QuestsTab:
                case StoryControl.RulesTab:
                case StoryControl.DialogueTab: return true;
                case StoryControl.RuleDifficulty:
                case StoryControl.RuleScaling:
                case StoryControl.RuleScaleUp:
                case StoryControl.RuleExpert:
                case StoryControl.ChooseDifficulty:
                case StoryControl.ChooseScaling:
                case StoryControl.RuleWael: return storyRulesTab;
                case StoryControl.Search: return WantsGlobals;
                case StoryControl.Previous:
                case StoryControl.Next: return WantsGlobals && storyGlobals.Count > 1;
                case StoryControl.Value: return WantsGlobals && SelectedGlobal != null;
                case StoryControl.Edit: return WantsGlobals && SelectedGlobal != null &&
                    TryStoryValue(out int number) && WorldReviewPolicy.ValidGlobal(SelectedGlobal.Name, number) && number != SelectedGlobal.CurrentValue;
                case StoryControl.ChooseGlobalPreset: return WantsGlobals;
                case StoryControl.ToggleGlobalPreset: return WantsGlobals && IsPresetGlobal;
                case StoryControl.ResetGlobal: return WantsGlobals && SelectedGlobal?.IsChanged == true;
                case StoryControl.Restore: return !storyAchievementsTab && storyCheckpoint != null;
                case StoryControl.EnableCheats:
                case StoryControl.DisableCheats: return storyAchievementsTab &&
                    DeadfireAchievements.TryRead(out DeadfireAchievements.State cheatState) &&
                    cheatState.IndependentCheatsAvailable &&
                    (control == StoryControl.EnableCheats ? !cheatState.Cheats && cheatState.CanEnableCheats : cheatState.Cheats);
                case StoryControl.UndoCheats: return (storyAchievementsTab || storyConsoleTab) && cheatEdits.HasUndo;
                case StoryControl.EnableAchievements:
                case StoryControl.DisableAchievements: return storyAchievementsTab &&
                    DeadfireAchievements.TryRead(out DeadfireAchievements.State achievementState) &&
                    achievementState.Disabled == (control == StoryControl.EnableAchievements);
                case StoryControl.UndoAchievements: return storyAchievementsTab && achievementEdits.HasUndo;
                case StoryControl.PlatformResults: return storyAchievementsTab && CanLeaveCaptain();
                case StoryControl.CommandHelp:
                case StoryControl.Command: return storyConsoleTab;
                case StoryControl.CommandPrevious:
                case StoryControl.CommandNext: return storyConsoleTab && consoleHelpOpen && matchedCommands.Length > 1;
                case StoryControl.CommandOption: return storyConsoleTab && consoleHelpOpen && CurrentGuide?.Choices.Length > 0;
                case StoryControl.CommandCopy: return storyConsoleTab && consoleHelpOpen && CurrentGuide != null;
                case StoryControl.RunCommand: return storyConsoleTab && !consoleHelpOpen && !string.IsNullOrWhiteSpace(storyCommand);
                case StoryControl.QuestPrevious:
                case StoryControl.QuestNext: return storyQuestsTab && storyQuests.Count > 1;
                case StoryControl.QuestSearch:
                case StoryControl.QuestCatalogue: return storyQuestsTab;
                case StoryControl.QuestActionPrevious:
                case StoryControl.QuestActionNext: return storyQuestsTab && storyQuestActions.Count > 1;
                case StoryControl.PreviewQuestAction: return storyQuestsTab && SelectedQuestAction != null;
                case StoryControl.EvaluateQuest: return storyQuestsTab && SelectedQuest?.Active == true;
                case StoryControl.DialogueRefresh:
                case StoryControl.DialogueDebug: return storyDialogueTab;
                case StoryControl.UndoDialogueDebug: return storyDialogueTab && dialogueDebugEdits.HasUndo;
                case StoryControl.DialoguePrevious:
                case StoryControl.DialogueNext: return storyDialogueTab && storyDialogueTargets.Length > 1;
                case StoryControl.DialogueBranch: return storyDialogueTab && storyDialogueBranches.Length > 0;
                case StoryControl.OpenDialogue: return storyDialogueTab && (SelectedSpeaker != null || DeadfireDialogue.IsAtSupportedLocation);
                default: return false;
            }
        }

        private bool WantsGlobals => !storyAchievementsTab && !storyConsoleTab && !storyQuestsTab && !storyDialogueTab && !storyRulesTab;

        private bool TryStoryValue(out int value) =>
            int.TryParse(storyValue, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);

        private void ActivateStory(StoryControl control)
        {
            if (!ConfirmCommandContext() || !StoryControlEnabled(control))
                return;
            ClearStoryEditor();
            storyFocused = control;
            storyStatus = null;
            switch (control)
            {
                case StoryControl.GlobalsTab:
                case StoryControl.AchievementsTab:
                case StoryControl.ConsoleTab:
                case StoryControl.QuestsTab:
                case StoryControl.DialogueTab:
                case StoryControl.RulesTab:
                    storyAchievementsTab = control == StoryControl.AchievementsTab;
                    storyConsoleTab = control == StoryControl.ConsoleTab;
                    storyQuestsTab = control == StoryControl.QuestsTab;
                    storyDialogueTab = control == StoryControl.DialogueTab;
                    storyRulesTab = control == StoryControl.RulesTab;
                    if (storyRulesTab)
                        ClearRuleChoices();
                    if (storyQuestsTab)
                        RefreshQuestRows();
                    if (storyDialogueTab)
                        RefreshDialogueTargets();
                    break;
                case StoryControl.RuleDifficulty:
                case StoryControl.RuleScaling:
                case StoryControl.RuleScaleUp:
                case StoryControl.RuleExpert:
                case StoryControl.RuleWael:
                    PreviewStoryRule(control);
                    break;
                case StoryControl.ChooseDifficulty:
                case StoryControl.ChooseScaling:
                    CycleStoryRule(control);
                    break;
                case StoryControl.QuestPrevious:
                case StoryControl.QuestNext:
                case StoryControl.QuestSearch:
                case StoryControl.QuestCatalogue:
                case StoryControl.QuestActionPrevious:
                case StoryControl.QuestActionNext:
                case StoryControl.PreviewQuestAction:
                case StoryControl.EvaluateQuest:
                case StoryControl.OpenDialogue:
                case StoryControl.DialogueRefresh:
                case StoryControl.DialoguePrevious:
                case StoryControl.DialogueNext:
                case StoryControl.DialogueBranch:
                case StoryControl.DialogueDebug:
                case StoryControl.UndoDialogueDebug:
                    ActivateStructuredStory(control);
                    break;
                case StoryControl.Search: nextStoryEditor = StorySearchField; break;
                case StoryControl.Value: nextStoryEditor = StoryValueField; break;
                case StoryControl.Previous:
                case StoryControl.Next:
                    int step = control == StoryControl.Next ? 1 : -1;
                    storyIndex = (storyIndex + step + storyGlobals.Count) % storyGlobals.Count;
                    RestoreStoryValueField();
                    break;
                case StoryControl.Edit:
                    if (TryStoryValue(out int value) &&
                        DeadfireGlobals.TryPreview(SelectedGlobal.Name, value, out storyPreview, out storyStatus))
                        storyFocused = StoryControl.Confirm;
                    break;
                case StoryControl.ChooseGlobalPreset:
                    int preset = Array.IndexOf(GlobalPresetIds, SelectedGlobal?.Name);
                    storyQuery = GlobalPresetIds[(preset + 1) % GlobalPresetIds.Length];
                    RefreshStory();
                    break;
                case StoryControl.ToggleGlobalPreset:
                case StoryControl.ResetGlobal:
                    int proposed = control == StoryControl.ResetGlobal ? SelectedGlobal.InitialValue : (SelectedGlobal.CurrentValue == 0 ? 1 : 0);
                    if (DeadfireGlobals.TryPreview(SelectedGlobal.Name, proposed, out storyPreview, out storyStatus))
                        storyFocused = StoryControl.Confirm;
                    break;
                case StoryControl.Restore:
                    storyRestorePreview = true;
                    storyFocused = StoryControl.Confirm;
                    break;
                case StoryControl.Cancel:
                    ExitStoryControls();
                    break;
                case StoryControl.EnableCheats: PreviewSaveSetting(true, true); break;
                case StoryControl.DisableCheats: PreviewSaveSetting(true, false); break;
                case StoryControl.UndoCheats:
                    if (cheatEdits.Undo(out storyStatus))
                        storyFocused = storyConsoleTab ? StoryControl.ConsoleTab : StoryControl.AchievementsTab;
                    break;
                case StoryControl.EnableAchievements: PreviewSaveSetting(false, true); break;
                case StoryControl.DisableAchievements: PreviewSaveSetting(false, false); break;
                case StoryControl.UndoAchievements:
                    if (achievementEdits.Undo(out storyStatus))
                        storyFocused = StoryControl.AchievementsTab;
                    break;
                case StoryControl.PlatformResults: featurePending = "Achievements"; break;
                case StoryControl.CommandHelp:
                case StoryControl.CommandPrevious:
                case StoryControl.CommandNext:
                case StoryControl.CommandOption:
                case StoryControl.CommandCopy:
                    ChangeCommandGuide(control);
                    break;
                case StoryControl.Command: nextStoryEditor = StoryCommandField; break;
                case StoryControl.RunCommand: PreviewStoryCommand(); break;
                case StoryControl.Confirm:
                    if (cheatEdits.HasPreview)
                        ApplyStorySetting(cheatEdits, StoryControl.UndoCheats,
                            storyConsoleTab ? StoryControl.ConsoleTab : StoryControl.AchievementsTab);
                    else if (achievementEdits.HasPreview)
                        ApplyStorySetting(achievementEdits, StoryControl.UndoAchievements, StoryControl.AchievementsTab);
                    else if (dialogueDebugEdits.HasPreview)
                        ApplyStorySetting(dialogueDebugEdits, StoryControl.UndoDialogueDebug, StoryControl.DialogueTab);
                    else
                        StartStoryChange();
                    break;
            }
        }

        private void PreviewStoryCommand()
        {
            if (!DeadfireConsole.IsCheatToggle(storyCommand))
            {
                if (DeadfireConsole.TryPreview(storyCommand, out storyCommandPreview, out storyStatus))
                    storyFocused = StoryControl.Confirm;
                return;
            }

            if (DeadfireAchievements.TryRead(out DeadfireAchievements.State state))
                PreviewSaveSetting(true, !state.Cheats);
            else
                storyStatus = "The save's cheat settings are unavailable.";
        }

        private void PreviewSaveSetting(bool cheats, bool enable)
        {
            DeadfireAchievements.Preview preview;
            bool ready = cheats
                ? DeadfireAchievements.TryPreviewCheats(enable, out preview, out storyStatus)
                : DeadfireAchievements.TryPreview(enable, out preview, out storyStatus);
            if (!ready)
                return;

            string subject = cheats ? "Cheats" : "Achievement reporting";
            bool before = cheats ? preview.Before.Cheats : preview.Before.Eligible;
            bool after = cheats ? preview.After.Cheats : preview.After.Eligible;
            string description = $"{subject} {(before ? "enabled" : "disabled")} → {(after ? "enabled" : "disabled")}";
            if (!cheats)
                description += "\nDeadfire may record progress while reporting is disabled and sync it when re-enabled.";

            OverlayEdits edits = cheats ? cheatEdits : achievementEdits;
            edits.Stage(description,
                (out UndoOverlayEdit restore, out string message) =>
                {
                    restore = null;
                    if (!DeadfireAchievements.TryApply(preview, out message))
                        return false;
                    message = $"{subject} {(after ? "enabled" : "disabled")} for this save.";
                    restore = (out string undoMessage) =>
                    {
                        if (!DeadfireAchievements.TryUndo(preview, out undoMessage))
                            return false;
                        undoMessage = cheats ? "Restored the previous cheat setting." :
                            "Restored the previous achievement reporting setting.";
                        return true;
                    };
                    return true;
                });
            storyFocused = StoryControl.Confirm;
        }

        private void ApplyStorySetting(OverlayEdits edits, StoryControl undo, StoryControl tab)
        {
            edits.Apply(out storyStatus);
            storyFocused = edits.HasUndo ? undo : tab;
        }

        private void StartStoryChange()
        {
            if (storyRestorePreview)
            {
                DeadfireTravelCheckpoint checkpoint = storyCheckpoint;
                ExitStoryControls();
                storyStatus = "Restoring the pre-edit save…";
                StartCoroutine(DeadfireTravel.Restore(checkpoint, error =>
                {
                    storyStatus = error ?? $"Restored your save in {checkpoint.MapName}.";
                    if (error == null)
                        storyCheckpoint = null;
                }));
                return;
            }

            if (StartStoryRuleChange() || StartStructuredStoryChange())
                return;

            if (storyCommandPreview != null)
            {
                DeadfireConsole.Preview command = storyCommandPreview;
                ExitStoryControls();
                storyStatus = "Creating the pre-command checkpoint…";
                StartCoroutine(DeadfireConsole.Run(command, (checkpoint, error) =>
                {
                    if (checkpoint != null)
                        storyCheckpoint = checkpoint;
                    storyStatus = error ?? "Command submitted to Deadfire. See its console output.";
                }));
                return;
            }

            DeadfireGlobalPreview preview = storyPreview;
            ExitStoryControls();
            storyStatus = "Creating a native save checkpoint…";
            StartCoroutine(DeadfireGlobals.Apply(preview, (checkpoint, error) =>
            {
                if (checkpoint != null)
                    storyCheckpoint = checkpoint;
                storyStatus = error ?? $"Set {preview.Entry.Name} to {preview.NewValue}.";
                if (IsOpen && section == Control.Story)
                    RefreshStory();
            }));
        }

        private void DrawStory(Rect area)
        {
            storyHovered = null;
            ConfirmCommandContext();
            const float pad = 13f;
            float x = area.x + pad;
            float y = area.y;
            float width = area.width - 2f * pad;
            if (!StoryReady)
            {
                GUI.Label(new Rect(x, y + 12f, width, 60f), L("story.load", "Load a game to view its Story controls."), helpStyle);
                return;
            }
            UpdateStoryEditor();
            if (InStoryPreview)
            {
                GUI.Label(new Rect(x, y + 8f, width, 28f),
                    cheatEdits.HasPreview ? L("story.cheats.preview", "Preview cheat setting") :
                    achievementEdits.HasPreview ? L("story.achievements.preview", "Preview achievement reporting") :
                    storyRulePreview != null ? L("story.rule.preview", "Preview game rule") :
                    dialogueDebugEdits.HasPreview ? L("story.localization.preview", "Preview localization debugging") :
                    HasStructuredStoryPreview ? StructuredStoryPreviewTitle :
                    storyCommandPreview != null ? L("story.console.preview", "Preview native command") :
                    storyRestorePreview ? L("checkpoint.preview", "Preview checkpoint restore") :
                    L("story.globals.preview", "Preview global value"), headingStyle);
                string description = cheatEdits.HasPreview ? cheatEdits.Description :
                    achievementEdits.HasPreview ? achievementEdits.Description :
                    storyRulePreview != null ? storyRulePreview.Text : dialogueDebugEdits.HasPreview ? dialogueDebugEdits.Description :
                    HasStructuredStoryPreview ? StructuredStoryPreviewText :
                    storyCommandPreview != null
                    ? storyCommandPreview.Command + "\n" + L("story.console.checkpoint",
                        "Reforged will create a native save checkpoint. Restoration covers the saved game state.")
                    : storyRestorePreview
                    ? storyCheckpoint.Label + "\n" + L("character.restore.warning", "Return to {0}. Restoring discards later progress.", storyCheckpoint.MapName)
                    : $"{storyPreview.Entry.Name}\n{storyPreview.Entry.CurrentValue} → {storyPreview.NewValue}\n" +
                        L("story.globals.checkpoint", "Reforged will create a separate save before writing the stored value.");
                float reviewY = Mathf.Clamp(area.height - 43f, 130f, 340f);
                DrawWorldReview(new Rect(x, y + 41f, width, reviewY - 48f), description + "\n" + StoryWarnings());
                DrawStoryButton(new Rect(x, y + reviewY, 92f, 28f), StoryControl.Confirm, storyRestorePreview ? "Restore" : "Apply");
                DrawStoryButton(new Rect(x + 100f, y + reviewY, 92f, 28f), StoryControl.Cancel, "Cancel");
                return;
            }

            const float gap = 5f;
            float tabWidth = (width - 5f * gap) / 6.5f;
            float tabX = x;
            DrawStoryButton(new Rect(tabX, y + 5f, tabWidth, 28f), StoryControl.GlobalsTab, L("story.globals.tab", "Globals"), WantsGlobals);
            tabX += tabWidth + gap;
            DrawStoryButton(new Rect(tabX, y + 5f, tabWidth, 28f), StoryControl.QuestsTab, L("story.quests.tab", "Quests"), storyQuestsTab);
            tabX += tabWidth + gap;
            DrawStoryButton(new Rect(tabX, y + 5f, tabWidth, 28f), StoryControl.DialogueTab, L("story.dialogue.tab", "Dialogue"), storyDialogueTab);
            tabX += tabWidth + gap;
            DrawStoryButton(new Rect(tabX, y + 5f, tabWidth, 28f), StoryControl.ConsoleTab, L("story.console.tab", "Console"), storyConsoleTab);
            tabX += tabWidth + gap;
            DrawStoryButton(new Rect(tabX, y + 5f, 1.5f * tabWidth, 28f), StoryControl.AchievementsTab,
                L("story.achievements.tab", "Achievements"), storyAchievementsTab);
            tabX += 1.5f * tabWidth + gap;
            DrawStoryButton(new Rect(tabX, y + 5f, tabWidth, 28f), StoryControl.RulesTab, L("story.rules.tab", "Rules"), storyRulesTab);
            if (storyRulesTab)
            {
                DrawStoryRules(new Rect(x, y + 41f, width, area.height - 49f));
                return;
            }
            if (storyQuestsTab || storyDialogueTab)
            {
                DrawStructuredStory(new Rect(x, y + 41f, width, area.height - 49f));
                UpdateStoryEditor();
                return;
            }
            if (storyAchievementsTab)
            {
                DrawAchievementSettings(x, y, width);
                return;
            }
            if (storyConsoleTab)
            {
                DrawStoryConsole(x, y, width);
                UpdateStoryEditor();
                return;
            }
            string query = DrawStoryField(new Rect(x, y + 39f, width - 130f, 25f), StoryControl.Search, StorySearchField, storyQuery, 90);
            if (!string.Equals(storyQuery, query, StringComparison.Ordinal))
            {
                storyQuery = query;
                RefreshStory();
            }
            DrawStoryButton(new Rect(x + width - 121f, y + 39f, 121f, 25f), StoryControl.ChooseGlobalPreset, "Preset globals ›");
            DeadfireGlobalEntry selected = SelectedGlobal;
            DrawStoryButton(new Rect(x, y + 74f, 32f, 26f), StoryControl.Previous, "‹");
            DrawStoryButton(new Rect(x + 38f, y + 74f, 32f, 26f), StoryControl.Next, "›");
            GUI.Label(new Rect(x + 80f, y + 74f, width - 80f, 26f), selected?.Name ??
                L("story.globals.none", "No matching global values"), bodyStyle);
            if (selected != null)
            {
                GUI.Label(new Rect(x, y + 106f, width, 25f),
                    L("story.globals.row", "Stored {0} · Initial {1} · {2}/{3}", selected.CurrentValue, selected.InitialValue,
                        storyIndex + 1, storyGlobals.Count), helpStyle);
                GUI.Label(new Rect(x, y + 137f, width, 42f), selected.Comment, helpStyle);
                storyValue = DrawStoryField(new Rect(x, y + 183f, 111f, 27f), StoryControl.Value, StoryValueField, storyValue, 11);
                DrawStoryButton(new Rect(x + 122f, y + 183f, Mathf.Min(width - 122f, 141f), 27f), StoryControl.Edit, "Preview Edit");
                DrawStoryButton(new Rect(x + 269f, y + 183f, Mathf.Min(width - 269f, 125f), 27f),
                    IsPresetGlobal ? StoryControl.ToggleGlobalPreset : StoryControl.ResetGlobal,
                    IsPresetGlobal ? "Preview toggle" : "Restore initial");
            }
            if (storyCheckpoint != null)
                DrawStoryButton(new Rect(x, y + 216f, Mathf.Min(width, 185f), 27f), StoryControl.Restore, "Restore checkpoint");
            GUI.Label(new Rect(x, y + 248f, width, 71f), storyStatus ?? (IsPresetGlobal ?
                "0 or 1. Presets apply when the relevant content initializes. Restoring a flag leaves previous script effects in place." :
                "No authored bounds confirmed. Restoring a number leaves previous script effects in place."), helpStyle);
            UpdateStoryEditor();
        }

        private bool IsPresetGlobal => SelectedGlobal != null && Array.IndexOf(GlobalPresetIds, SelectedGlobal.Name) >= 0;

        private void DrawAchievementSettings(float x, float y, float width)
        {
            if (!DeadfireAchievements.TryRead(out DeadfireAchievements.State state))
            {
                GUI.Label(new Rect(x, y + 49f, width, 40f), L("caption.thisSaveCheatAnd", "This save's cheat and achievement settings are unavailable."), helpStyle);
                return;
            }

            const float columnGap = 16f;
            float columnWidth = (width - columnGap) / 2f;
            float reportingX = x + columnWidth + columnGap;
            float buttonWidth = Mathf.Min(columnWidth, 180f);
            GUI.Label(new Rect(x, y + 49f, columnWidth, 27f), L("caption.cheats", "Cheats"), headingStyle);
            GUI.Label(new Rect(x, y + 80f, columnWidth, 23f), state.Cheats ? "Enabled" : "Disabled", helpStyle);
            DrawStoryButton(new Rect(x, y + 109f, buttonWidth, 27f),
                state.Cheats ? StoryControl.DisableCheats : StoryControl.EnableCheats,
                state.Cheats ? "Disable Cheats" : "Enable Cheats");
            if (cheatEdits.HasUndo)
                DrawStoryButton(new Rect(x, y + 145f, buttonWidth, 27f), StoryControl.UndoCheats, "Undo Cheats");
            else if (!state.IndependentCheatsAvailable || (!state.Cheats && !state.CanEnableCheats))
                GUI.Label(new Rect(x, y + 143f, columnWidth, 46f), L("caption.cheatChangesAreUnavailable", "Cheat changes are unavailable here."), helpStyle);

            GUI.Label(new Rect(reportingX, y + 49f, columnWidth, 27f), L("caption.achievements", "Achievements"), headingStyle);
            GUI.Label(new Rect(reportingX, y + 80f, columnWidth, 23f),
                state.Eligible ? "Reporting enabled" : "Reporting disabled", helpStyle);
            DrawStoryButton(new Rect(reportingX, y + 109f, buttonWidth, 27f),
                state.Disabled ? StoryControl.EnableAchievements : StoryControl.DisableAchievements,
                state.Disabled ? "Enable Reporting" : "Disable Reporting");
            if (achievementEdits.HasUndo)
                DrawStoryButton(new Rect(reportingX, y + 145f, buttonWidth, 27f), StoryControl.UndoAchievements, "Undo Reporting");
            DrawStoryButton(new Rect(x, y + 192f, width, 28f), StoryControl.PlatformResults, "Infinity · platform results (read only)");
            GUI.Label(new Rect(x, y + 226f, width, 80f), storyStatus ??
                "Cheats control console access. Deadfire tracks local progress separately. Deferred progress may sync when reporting and the storefront are available.", helpStyle);
        }

        private void DrawStoryConsole(float x, float y, float width)
        {
            GUI.Label(new Rect(x, y + 49f, width - 160f, 26f), consoleHelpOpen ? "Search native signatures" :
                L("caption.nativeConsoleCommand", "Native console command"), headingStyle);
            DrawStoryButton(new Rect(x + width - 154f, y + 48f, 154f, 28f), StoryControl.CommandHelp,
                consoleHelpOpen ? "Back to editor" : "Command help");
            if (consoleHelpOpen) { DrawCommandGuide(x, y, width); return; }
            storyCommand = DrawStoryField(new Rect(x, y + 84f, width, 26f), StoryControl.Command, StoryCommandField, storyCommand, 512);
            DrawStoryButton(new Rect(x, y + 122f, 143f, 27f), StoryControl.RunCommand, "Preview Command");
            float recoveryX = x;
            if (cheatEdits.HasUndo)
            {
                DrawStoryButton(new Rect(x, y + 163f, 119f, 27f), StoryControl.UndoCheats, "Undo Cheats");
                recoveryX += 127f;
            }
            if (storyCheckpoint != null)
                DrawStoryButton(new Rect(recoveryX, y + 163f, 172f, 27f), StoryControl.Restore, "Restore checkpoint");
            GUI.Label(new Rect(x, y + 208f, width, 72f), storyStatus ??
                "IRoll20s opens the separate cheat setting. Other commands require a verified checkpoint and confirmation.", helpStyle);
        }

        private void UpdateStoryEditor()
        {
            if (nextStoryEditor != null)
            {
                if (nextStoryEditor.Length > 0)
                    GUI.FocusControl(nextStoryEditor);
                else if (storyEditor != null || IsStoryField(GUI.GetNameOfFocusedControl()))
                    GUIUtility.keyboardControl = 0;
                nextStoryEditor = null;
            }
            string name = GUI.GetNameOfFocusedControl();
            storyEditor = IsStoryField(name) ? name : null;
        }

        private static bool IsStoryField(string name) =>
            name == StorySearchField || name == StoryValueField || name == StoryCommandField || name == QuestSearchField;

        private string DrawStoryField(Rect rect, StoryControl control, string name, string value, int limit)
        {
            if (rect.Contains(Event.current.mousePosition))
                storyHovered = control;
            bool previous = GUI.enabled;
            try
            {
                GUI.enabled = previous && StoryControlEnabled(control);
                GUI.SetNextControlName(name);
                return GUI.TextField(rect, value, limit, entryStyle);
            }
            finally { GUI.enabled = previous; }
        }

        private void DrawStoryButton(Rect rect, StoryControl control, string label, bool selected = false)
        {
            bool over = rect.Contains(Event.current.mousePosition);
            if (over)
                storyHovered = control;
            bool active = StoryControlEnabled(control);
            Fill(rect, active && (selected || over || (!pointerHelp && storyFocused == control)) ? Selection : Panel);
            bool previous = GUI.enabled;
            bool clicked;
            try
            {
                GUI.enabled = previous && active;
                if (compactStoryButton == null)
                    compactStoryButton = new GUIStyle(buttonStyle)
                    {
                        wordWrap = false,
                        alignment = TextAnchor.MiddleCenter,
                        padding = new RectOffset(3, 3, 0, 0)
                    };
                clicked = GUI.Button(rect, new GUIContent(LocalAction(label, rect, compactStoryButton), StoryTopics[(int)control].Description), compactStoryButton);
            }
            finally { GUI.enabled = previous; }
            if (clicked)
                ActivateStory(control);
        }
    }
}
