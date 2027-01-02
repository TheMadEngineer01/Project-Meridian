using System;
using System.Linq;
using Game;
using UnityConsole.Reforged.Deadfire;
using UnityEngine;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private bool storyRulesTab;
        private DeadfireGameRules.Preview storyRulePreview;
        private int? storyDifficultyChoice, storyScalingChoice;

        private void ClearRuleChoices()
        {
            storyDifficultyChoice = null;
            storyScalingChoice = null;
        }

        private void PreviewStoryRule(StoryControl control)
        {
            var rule = (DeadfireGameRules.Setting)((int)control - (int)StoryControl.RuleDifficulty);
            int? choice = rule == DeadfireGameRules.Setting.Difficulty ? storyDifficultyChoice :
                rule == DeadfireGameRules.Setting.Scaling ? storyScalingChoice : null;
            if (DeadfireGameRules.TryPreview(rule, choice, out storyRulePreview, out storyStatus))
                storyFocused = StoryControl.Confirm;
        }

        private void CycleStoryRule(StoryControl control)
        {
            bool difficulty = control == StoryControl.ChooseDifficulty;
            var rule = difficulty ? DeadfireGameRules.Setting.Difficulty : DeadfireGameRules.Setting.Scaling;
            int current = DeadfireGameRules.Read(GameState.Instance, rule);
            int? choice = difficulty ? storyDifficultyChoice : storyScalingChoice;
            int next = DeadfireGameRules.NextValue(rule, choice ?? DeadfireGameRules.NextValue(rule, current));
            if (next == current)
                next = DeadfireGameRules.NextValue(rule, next);
            if (difficulty)
                storyDifficultyChoice = next;
            else
                storyScalingChoice = next;
        }

        private bool StartStoryRuleChange()
        {
            if (storyRulePreview == null)
                return false;
            var preview = storyRulePreview;
            ExitStoryControls();
            storyStatus = L("rule.saving", "Creating the pre-change save…");
            StartCoroutine(DeadfireGameRules.Apply(preview, (checkpoint, error) =>
            {
                if (checkpoint != null)
                    storyCheckpoint = checkpoint;
                ClearRuleChoices();
                storyStatus = error ?? L("rule.done", "Deadfire applied the playthrough rule.");
                storyFocused = checkpoint == null ? StoryControl.RulesTab : StoryControl.Restore;
            }));
            return true;
        }

        private void DrawStoryRules(Rect area)
        {
            GameState game = GameState.Instance;
            if (game == null || GameState.Option == null)
                return;
            float x = area.x;
            float y = area.y;
            float column = (area.width - 8f) / 2f;
            DrawRuleChoice(new Rect(x, y + 4f, area.width, 26f), game, DeadfireGameRules.Setting.Difficulty,
                L("story.rules.difficulty.name", "Difficulty"), storyDifficultyChoice, StoryControl.ChooseDifficulty, StoryControl.RuleDifficulty);
            DrawRuleChoice(new Rect(x, y + 35f, area.width, 26f), game, DeadfireGameRules.Setting.Scaling,
                L("story.rules.scaling.name", "Level scaling"), storyScalingChoice, StoryControl.ChooseScaling, StoryControl.RuleScaling);
            DrawRuleButton(new Rect(x, y + 67f, column, 26f), game, StoryControl.RuleScaleUp, L("story.rules.up.name", "Scale upwards"));
            DrawRuleButton(new Rect(x + column + 8f, y + 67f, column, 26f), game, StoryControl.RuleExpert, L("story.rules.expert.name", "Expert Mode"));
            DrawRuleButton(new Rect(x, y + 98f, column, 26f), game, StoryControl.RuleWael, L("story.rules.wael.name", "Wael's Challenge"));
            GUI.Label(new Rect(x + column + 8f, y + 98f, column, 26f),
                L("rule.iron", "Trial of Iron")+" · "+(game.TrialOfIron ? L("tool.on","On") : L("tool.off","Off")), bodyStyle);
            var challenges = GameState.Option.EnabledGodChallenges.Where(challenge => challenge != null)
                .Select(challenge => challenge.GetDisplayName()).ToArray();
            string fires = challenges.Length == 0 ? L("rule.none", "None") : string.Join(", ", challenges);
            GUI.Label(new Rect(x, y + 128f, area.width, 43f), L("rule.active","Active challenges")+" · "+fires, helpStyle);
            DrawWorldReview(new Rect(x, y + 174f, area.width, 41f),
                (game.TrialOfIron ? "Trial of Iron blocks these edits. " : "") +
                "Pause reporting to enable Expert or edit Wael. Wael hides combat numbers. " +
                "Resetting preferences cannot undo previous encounters or restore completion credit.");
            if (storyCheckpoint != null)
                DrawStoryButton(new Rect(x, y + 219f, 174f, 26f), StoryControl.Restore, L("travel.restore.name", "Restore checkpoint"));
            GUI.Label(new Rect(x, y + 248f, area.width, 40f), storyStatus, helpStyle);
        }

        private void DrawRuleButton(Rect area, GameState game, StoryControl control, string label)
        {
            var rule = (DeadfireGameRules.Setting)((int)control - (int)StoryControl.RuleDifficulty);
            string current = DeadfireGameRules.Describe(rule, DeadfireGameRules.Read(game, rule));
            DrawStoryButton(area, control, $"{label} · {current}");
        }

        private void DrawRuleChoice(Rect area, GameState game, DeadfireGameRules.Setting rule, string label,
            int? selection, StoryControl cycle, StoryControl preview)
        {
            int current = DeadfireGameRules.Read(game, rule);
            int target = selection ?? DeadfireGameRules.NextValue(rule, current);
            DrawStoryButton(new Rect(area.x, area.y, area.width - 95f, area.height), cycle,
                $"{label} · {DeadfireGameRules.Describe(rule, current)} → {DeadfireGameRules.Describe(rule, target)}  ›");
            DrawStoryButton(new Rect(area.xMax - 88f, area.y, 88f, area.height), preview, L("action.preview", "Preview"));
        }
    }
}
