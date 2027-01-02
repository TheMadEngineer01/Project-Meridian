using System;
using System.Linq;
using System.Reflection;
using Game;
using UnityConsole.Reforged.Deadfire;
using UnityEngine;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private int consoleHelpIndex, consoleOption;
        private bool consoleHelpOpen;
        private string consoleQuery = "";
        private Guid storyOwner;

        private sealed class CommandGuide
        {
            internal string Name, Help;
            internal string[] Choices;
            internal CommandGuide(string name, string help, params string[] choices)
            {
                Name = name;
                Help = help;
                Choices = choices;
            }
        }

        // Controller presets only populate the command editor. The normal
        // checkpoint and the independent confirmation are still required.
        private static readonly CommandGuide[] controllerCommands = {
            new CommandGuide(nameof(CommandLine.TooltipCombatAbilities), "Combat ability tooltips", "true", "false"),
            new CommandGuide(nameof(CommandLine.SkillCheckDebug), "Skill check diagnostics", "true", "false"),
            new CommandGuide(nameof(CommandLine.AddExperienceToActiveCrew), "Add XP to the active crew", "10", "25", "50", "100"),
            new CommandGuide(nameof(CommandLine.SetFollowCameraEnabled), "Follow camera", "true", "false")
        };
        private CommandGuide[] commandIndex;
        private CommandGuide[] matchedCommands = new CommandGuide[0];

        private void SearchConsoleHelp()
        {
            if (commandIndex == null)
            {
                var native = typeof(CommandLine).GetMethods(BindingFlags.Public | BindingFlags.Static)
                    .Where(m => !m.IsSpecialName && !m.ContainsGenericParameters &&
                        !DeadfireConsole.IsCheatToggle(m.Name) && !controllerCommands.Any(c => c.Name == m.Name))
                    .Select(m => new CommandGuide(m.Name, string.Join("  ", m.GetParameters()
                        .Select(p => "<" + p.Name + " " + p.ParameterType.Name + ">").ToArray())))
                    .OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase);
                commandIndex = controllerCommands.Concat(native).ToArray();
            }
            matchedCommands = commandIndex.Where(c => WorldReviewPolicy.Contains(consoleQuery, c.Name, c.Help)).ToArray();
            consoleHelpIndex = consoleOption = 0;
        }

        private CommandGuide CurrentGuide => matchedCommands.Length == 0 ? null : matchedCommands[consoleHelpIndex];
        private string GuideCommand => CurrentGuide.Name + (CurrentGuide.Choices.Length == 0 ?
            "" : " " + CurrentGuide.Choices[consoleOption]);

        private void ChangeCommandGuide(StoryControl control)
        {
            switch (control)
            {
                case StoryControl.CommandHelp:
                    consoleHelpOpen = !consoleHelpOpen;
                    if (consoleHelpOpen) SearchConsoleHelp();
                    break;
                case StoryControl.CommandNext:
                case StoryControl.CommandPrevious:
                    int n = matchedCommands.Length;
                    consoleHelpIndex = (consoleHelpIndex + n + (control == StoryControl.CommandNext ? 1 : -1)) % n;
                    consoleOption = 0;
                    break;
                case StoryControl.CommandOption:
                    consoleOption = (consoleOption + 1) % CurrentGuide.Choices.Length;
                    break;
                case StoryControl.CommandCopy:
                    storyCommand = GuideCommand;
                    consoleHelpOpen = false;
                    storyFocused = StoryControl.Command;
                    break;
            }
        }

        private void DrawCommandGuide(float x, float y, float width)
        {
            string query = DrawStoryField(new Rect(x, y + 84, width, 26), StoryControl.Command, StoryCommandField, consoleQuery, 96);
            if (query != consoleQuery) { consoleQuery = query; SearchConsoleHelp(); }
            if (CurrentGuide == null)
            {
                GUI.Label(new Rect(x, y + 119, width, 55), "No matching commands. Use Achievements to review IRoll20s.", helpStyle);
                return;
            }
            DrawStoryButton(new Rect(x, y + 120, 32, 28), StoryControl.CommandPrevious, "‹");
            DrawStoryButton(new Rect(x + 38, y + 120, 32, 28), StoryControl.CommandNext, "›");
            GUI.Label(new Rect(x + 76, y + 120, width - 76, 28),
                (consoleHelpIndex + 1) + "/" + matchedCommands.Length + " · " + GuideCommand, bodyStyle);
            DrawStoryButton(new Rect(x, y + 155, 144, 27), StoryControl.CommandOption, "Next argument");
            DrawStoryButton(new Rect(x + 152, y + 155, 160, 27), StoryControl.CommandCopy, "Copy to editor");
            GUI.Label(new Rect(x, y + 190, width, 110), CurrentGuide.Help +
                "\nNative signatures show possible arguments. Availability depends on the loaded game and console permissions.", helpStyle);
        }

        private bool ConfirmCommandContext()
        {
            if (storyCommandPreview == null || (DeadfireConsole.Current(storyCommandPreview) &&
                string.Equals(storyCommandPreview.Command, storyCommand.Trim(), StringComparison.Ordinal))) return true;
            storyCommandPreview = null;
            storyFocused = StoryControl.Command;
            storyStatus = "The command, area or party changed. Review a new preview.";
            return false;
        }

        private string StoryWarnings()
        {
            if (storyPreview != null) return "Initial " + storyPreview.Entry.InitialValue +
                (WorldReviewPolicy.Preset(storyPreview.Entry.Name) ? " · 0 or 1. Effects apply when content initializes." : " · No authored bounds confirmed.") +
                " Restoring a value cannot undo prior script effects.";
            if (storyQuestPreview != null) return storyQuestPreview.Action == null ?
                "Requires an active quest. Deadfire reevaluates eligible transitions and may run quest scripts." :
                "Requires an unchanged journal and eligible authored path. Scripts and achievement changes may follow.";
            if (storyDialoguePreview != null) return "Replay can run scripts. The speaker must remain in range and available.";
            if (storyCommandPreview != null) return "Loaded party · " +
                string.Join(", ", storyCommandPreview.Party.Select(DeadfireLocalTravel.ActorName).ToArray()) +
                ". External or account effects can survive a reload.";
            if (storyRulePreview != null) return "Restoring preferences cannot reverse completed encounters or scripts.";
            return "";
        }

        private static string ObservedQuest(Guid id)
        {
            var state = DeadfireQuests.Read(true, id.ToString()).FirstOrDefault(row => row.Id == id);
            return state == null ? "Journal state unavailable." : state.Title + " · " +
                (state.Failed ? "Failed" : state.Complete ? "Complete" : state.Active ? "Active" :
                 state.Started ? "Inactive" : "Unstarted");
        }
    }
}
