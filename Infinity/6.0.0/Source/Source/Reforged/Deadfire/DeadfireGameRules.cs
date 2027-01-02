using System;
using System.Collections;
using System.Linq;
using Game;
using Game.GameData;
using UnityEngine;

namespace UnityConsole.Reforged.Deadfire
{
    internal static class DeadfireGameRules
    {
        internal enum Setting { Difficulty, Scaling, ScaleUp, Expert, Wael }

        private static readonly Guid WaelId = new Guid("25e1b809-8e9c-4ae9-bc22-f0b499dda8a1");
        private static readonly GameDifficulty[] Difficulties =
        {
            GameDifficulty.StoryTime, GameDifficulty.Easy, GameDifficulty.Normal, GameDifficulty.Hard,
            GameDifficulty.PathOfTheDamned
        };

        internal sealed class Preview
        {
            internal DeadfireStoryContext Context;
            internal GameState Game;
            internal GameMode Mode;
            internal Setting Rule;
            internal int Before, After;
            internal string Text;
        }

        internal static bool IsBusy { get; private set; }

        internal static string Describe(Setting rule, int number)
        {
            if (rule == Setting.Difficulty)
            {
                switch ((GameDifficulty)number)
                {
                    case GameDifficulty.StoryTime: return UI.OverlayLocalization.Text("overlay.story.name","Story");
                    case GameDifficulty.Easy: return UI.OverlayLocalization.Text("rule.easy", "Easy");
                    case GameDifficulty.Normal: return UI.OverlayLocalization.Text("rule.normal", "Normal");
                    case GameDifficulty.Hard: return UI.OverlayLocalization.Text("rule.veteran", "Veteran");
                    case GameDifficulty.PathOfTheDamned: return UI.OverlayLocalization.Text("rule.damned", "Path of the Damned");
                    default: return ((GameDifficulty)number).ToString();
                }
            }
            if (rule == Setting.Scaling)
                return (LevelScalingOption)number == LevelScalingOption.CritPath ? UI.OverlayLocalization.Text("rule.critical", "Critical path") : (LevelScalingOption)number == LevelScalingOption.All ? UI.OverlayLocalization.Text("rule.all", "All") : UI.OverlayLocalization.Text("rule.none", "None");
            return number == 0 ? UI.OverlayLocalization.Text("tool.off","Off") : UI.OverlayLocalization.Text("tool.on","On");
        }

        internal static bool TryPreview(Setting rule, int? selection, out Preview preview, out string error)
        {
            preview = null;
            if (IsBusy || DeadfireTravel.IsBusy)
                return Refuse(UI.OverlayLocalization.Text("rule.wait", "Wait for the current checkpoint or edit."), out error);
            if (!DeadfireStoryContext.TryRead(out DeadfireStoryContext context, out error))
                return false;

            GameState game = GameState.Instance;
            if (!CanChange(game, rule, out error))
                return false;
            int before = Read(game, rule);
            int after = selection ?? NextValue(rule, before);
            if (rule == Setting.Difficulty && !Difficulties.Contains((GameDifficulty)after) ||
                rule == Setting.Scaling && !Enum.IsDefined(typeof(LevelScalingOption), after))
                return Refuse(UI.OverlayLocalization.Text("rule.select", "Choose a supported native setting."), out error);
            if (after == before)
                return Refuse(UI.OverlayLocalization.Text("rule.same", "That setting is already active."), out error);
            preview = new Preview
            {
                Context = context, Game = game, Mode = GameState.Option, Rule = rule, Before = before, After = after,
                Text = $"{Describe(rule, before)} → {Describe(rule, after)}\n{Impact(rule)}\n" + UI.OverlayLocalization.Text("rule.save", "Reforged will create a separate save before applying.")
            };
            return true;
        }

        internal static IEnumerator Apply(Preview preview, Action<DeadfireTravelCheckpoint, string> complete)
        {
            if (preview == null || IsBusy || DeadfireTravel.IsBusy)
            {
                complete(null, UI.OverlayLocalization.Text("rule.retry", "Preview the setting again after the current action finishes."));
                yield break;
            }
            IsBusy = true;
            DeadfireTravelCheckpoint checkpoint = null;
            string error;
            try
            {
                if (Validate(preview, out error))
                {
                    string saveError = null;
                    yield return DeadfireTravel.CreateCheckpoint("Before game-rule change", (saved, failure) =>
                    {
                        checkpoint = saved;
                        saveError = failure;
                    });
                    error = saveError;
                    if (error == null && !preview.Context.Matches(checkpoint))
                        error = UI.OverlayLocalization.Text("rule.failed", "Deadfire did not verify the pre-change save.");
                    if (error == null && Validate(preview, out error))
                        error = Write(preview);
                }
            }
            finally { IsBusy = false; }
            complete(checkpoint, error);
        }

        internal static int Read(GameState game, Setting rule)
        {
            switch (rule)
            {
                case Setting.Difficulty: return (int)game.Difficulty;
                case Setting.Scaling: return (int)game.LevelScaling;
                case Setting.ScaleUp: return game.LevelScaleUpOnly ? 1 : 0;
                case Setting.Expert: return game.ExpertMode ? 1 : 0;
                case Setting.Wael: return GameState.Option.EnabledGodChallenges.Any(item => item != null && item.ID == WaelId) ? 1 : 0;
                default: throw new ArgumentOutOfRangeException(nameof(rule));
            }
        }

        internal static bool CanChange(GameState game, Setting rule, out string error)
        {
            if (game == null || GameState.Option == null || game.TrialOfIron)
                return Refuse(UI.OverlayLocalization.Text("rule.noSave", "This playthrough has no regular save checkpoint for a rule change."), out error);
            switch (rule)
            {
                case Setting.Difficulty:
                    if (GodChallengeGameData.AnyEnabledChallenge(GodChallengeGameData.PathOfTheDamnedPredicate))
                        return Refuse(UI.OverlayLocalization.Text("rule.lockDiff", "An active challenge fixes difficulty at Path of the Damned."), out error);
                    break;
                case Setting.Scaling:
                case Setting.ScaleUp:
                    if (GodChallengeGameData.AnyEnabledChallenge(GodChallengeGameData.LevelScalingOnlyUpPredicate))
                        return Refuse(UI.OverlayLocalization.Text("rule.lockScale", "An active challenge fixes level scaling."), out error);
                    break;
                case Setting.Expert:
                    if (!game.ExpertMode && (AchievementTracker.Instance == null || !AchievementTracker.Instance.DisableAchievements))
                        return Refuse(UI.OverlayLocalization.Text("rule.pauseExpert", "Pause achievement reporting before enabling Expert Mode in play."), out error);
                    if (GodChallengeGameData.AnyEnabledChallenge(GodChallengeGameData.ExpertModePredicate))
                        return Refuse(UI.OverlayLocalization.Text("rule.lockExpert", "An active challenge requires Expert Mode."), out error);
                    break;
                case Setting.Wael:
                    if (AchievementTracker.Instance == null || !AchievementTracker.Instance.DisableAchievements)
                        return Refuse(UI.OverlayLocalization.Text("rule.pauseWael", "Pause achievement reporting before editing Wael's Challenge in play."), out error);
                    if (Scripts.GetGameDataByGuid<GodChallengeGameData>(WaelId) == null)
                        return Refuse(UI.OverlayLocalization.Text("rule.noWael", "This build could not resolve Wael's Challenge."), out error);
                    break;
            }
            error = null;
            return true;
        }

        internal static int NextValue(Setting rule, int current)
        {
            switch (rule)
            {
                case Setting.Difficulty: return (int)Difficulties[(Array.IndexOf(Difficulties, (GameDifficulty)current) + 1) % Difficulties.Length];
                case Setting.Scaling: return current == (int)LevelScalingOption.All ? (int)LevelScalingOption.None : current + 1;
                case Setting.Expert: return current == 0 ? 1 : 0;
                default: return current == 0 ? 1 : 0;
            }
        }

        private static string Impact(Setting rule)
        {
            switch (rule)
            {
                case Setting.Difficulty: return UI.OverlayLocalization.Text("rule.impactDiff", "Difficulty can change health and enemy placement on unvisited maps.");
                case Setting.Expert: return UI.OverlayLocalization.Text("rule.impactExpert", "Deadfire reevaluates achievement requirements. Expert Mode changes available interface assistance.");
                case Setting.Wael: return UI.OverlayLocalization.Text("rule.impactWael", "Wael hides combat numbers. Challenge membership affects end-game completion credit.");
                default: return UI.OverlayLocalization.Text("rule.impactScale", "Applies the selected native level-scaling rule to this save.");
            }
        }

        private static bool Validate(Preview preview, out string error)
        {
            if (!DeadfireStoryContext.TryRead(out DeadfireStoryContext live, out error))
                return false;
            if (!preview.Context.Matches(live) || !ReferenceEquals(preview.Mode, GameState.Option) ||
                Read(preview.Game, preview.Rule) != preview.Before)
                return Refuse(UI.OverlayLocalization.Text("rule.changed", "The setting or scene changed. Preview the rule again."), out error);
            return CanChange(preview.Game, preview.Rule, out error);
        }

        private static string Write(Preview preview)
        {
            try
            {
                switch (preview.Rule)
                {
                    case Setting.Difficulty:
                        preview.Game.Difficulty = (GameDifficulty)preview.After;
                        GameState.OnDifficultyChanged.Trigger(preview.Game.Difficulty);
                        break;
                    case Setting.Scaling:
                        preview.Game.LevelScaling = (LevelScalingOption)preview.After;
                        GameState.OnLevelScalingChanged.Trigger(preview.Game.LevelScaling);
                        break;
                    case Setting.ScaleUp: preview.Game.LevelScaleUpOnly = preview.After != 0; break;
                    case Setting.Expert: preview.Game.ExpertMode = preview.After != 0; break;
                    case Setting.Wael: CommandLine.SetGodChallengeEnabled(WaelId, preview.After != 0); break;
                }
                if (Read(preview.Game, preview.Rule) == preview.After)
                    return null;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Reforged could not verify the game-rule change. " + exception.GetType().Name);
            }
            return UI.OverlayLocalization.Text("rule.restore", "Deadfire did not confirm the rule change. The pre-change checkpoint is available.");
        }

        private static bool Refuse(string message, out string error)
        {
            error = message;
            return false;
        }
    }
}
