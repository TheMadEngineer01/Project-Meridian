using System;
using System.Reflection;
using Game;
using Game.GameData;
using UnityEngine;

namespace UnityConsole.Reforged.Deadfire
{
    internal static class DeadfireTime
    {
        private static readonly MethodInfo SetNativeScale = typeof(TimeController)
            .GetProperty(nameof(TimeController.TimeScale), BindingFlags.Public | BindingFlags.Static)?
            .GetSetMethod(true);
        private static readonly MethodInfo SetNativePause = typeof(TimeController)
            .GetProperty(nameof(TimeController.IsPaused), BindingFlags.Public | BindingFlags.Instance)?.GetSetMethod(true);

        internal sealed class Preview
        {
            internal Player Player;
            internal TimeController Controller;
            internal GameMode Mode;
            internal int SceneLoads;
            internal float LocalSpeed, CombatSpeed, EffectiveSpeed, ProposedSpeed;
            internal bool IsPaused;
            internal bool PlayerPaused, PauseChange;
        }

        internal static bool TryPreview(float speed, out Preview preview, out string error)
        {
            if (!TryRead(out preview, out error))
                return false;
            if (float.IsNaN(speed) || speed < 0.25f || speed > 4f)
                return Refuse("Choose a speed from 0.25× to 4×.", out error);
            if (speed < 1f && GodChallengeGameData.AnyEnabledChallenge(GodChallengeGameData.CannotSlowPredicate))
                return Refuse("An active challenge prevents slowing time.", out error);
            if (preview.LocalSpeed.Equals(speed) && preview.CombatSpeed.Equals(speed))
                return Refuse("This time preset is already active.", out error);
            preview.ProposedSpeed = speed;
            return true;
        }

        internal static bool TryPreviewPause(out Preview preview, out string error)
        {
            if (!TryRead(out preview, out error))
                return false;
            if (SetNativePause == null || (!preview.PlayerPaused &&
                (!TimeController.IsSafeToPause || !TimeController.IsPlayerPauseAllowed)))
                return Refuse("Deadfire currently prevents the player's pause control.", out error);
            preview.PauseChange = true;
            return true;
        }

        internal static bool TryApply(Preview preview, out string error) =>
            preview.PauseChange ? TrySetPause(preview, preview.PlayerPaused, out error) :
                TrySet(preview, preview.LocalSpeed, preview.CombatSpeed, preview.ProposedSpeed, preview.ProposedSpeed, out error);

        internal static bool TryUndo(Preview preview, out string error) =>
            preview.PauseChange ? TrySetPause(preview, !preview.PlayerPaused, out error) :
                TrySet(preview, preview.ProposedSpeed, preview.ProposedSpeed, preview.LocalSpeed, preview.CombatSpeed, out error);

        private static bool TryRead(out Preview state, out string error)
        {
            state = null;
            if (!GameState.IsMainThread || DeadfireParty.ReadState() != DeadfirePartyState.Ready ||
                TimeController.Instance == null || GameState.Option == null || GameState.PlayerCharacter == null)
                return Refuse("Load a game to change its time preset.", out error);
            TimeController controller = TimeController.Instance;
            if (SetNativeScale == null || !controller.OverrideTime.Equals(-1f) || Cutscene.CutsceneActive ||
                (ConversationManager.Instance != null && ConversationManager.Instance.IsConversationOrSIRunning()))
                return Refuse("Deadfire currently controls the time rate for this scene.", out error);
            state = new Preview
            {
                Player = GameState.PlayerCharacter, Controller = controller, Mode = GameState.Option,
                SceneLoads = GameState.NumSceneLoads, LocalSpeed = TimeController.TimeScale,
                CombatSpeed = GameState.Option.CombatSpeed, IsPaused = controller.IsPaused,
                PlayerPaused = controller.IsPlayerPaused, EffectiveSpeed = Time.timeScale
            };
            error = null;
            return true;
        }

        private static bool TrySet(Preview preview, float oldLocal, float oldCombat, float newLocal, float newCombat, out string error)
        {
            if (!TryRead(out Preview before, out error))
                return false;
            if (!SameContext(preview, before) || !before.LocalSpeed.Equals(oldLocal) || !before.CombatSpeed.Equals(oldCombat))
                return Refuse("The current time settings changed. Review the current preset.", out error);
            if ((newLocal < 1f || newCombat < 1f) && GodChallengeGameData.AnyEnabledChallenge(GodChallengeGameData.CannotSlowPredicate))
                return Refuse("An active challenge prevents slowing time.", out error);
            try
            {
                SetSpeeds(preview.Mode, newLocal, newCombat);
                if (TryRead(out Preview after, out _) && SameContext(before, after) &&
                    after.LocalSpeed.Equals(newLocal) && after.CombatSpeed.Equals(newCombat) &&
                    after.IsPaused == before.IsPaused && (!before.IsPaused || after.EffectiveSpeed.Equals(before.EffectiveSpeed)))
                    return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Reforged could not apply the time preset: " + exception.GetType().Name);
            }
            try
            {
                if (TryRead(out Preview live, out _) && SameContext(before, live))
                    SetSpeeds(preview.Mode, oldLocal, oldCombat);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Reforged could not restore the prior time preset: " + exception.GetType().Name);
            }
            return Refuse("Deadfire did not confirm the time change.", out error);
        }

        private static bool TrySetPause(Preview preview, bool expected, out string error)
        {
            if (!TryRead(out Preview current, out error))
                return false;
            if (!SameContext(preview, current) || current.PlayerPaused != expected)
                return Refuse("The current pause state changed. Preview it again.", out error);
            if (SetNativePause == null || (!expected && (!TimeController.IsSafeToPause || !TimeController.IsPlayerPauseAllowed)))
                return Refuse("Deadfire currently prevents the player's pause control.", out error);
            try
            {
                SetNativePause.Invoke(current.Controller, new object[] { !expected });
                if (current.Controller.IsPlayerPaused == !expected)
                    return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Reforged could not set the native player pause. " + exception.GetType().Name);
            }
            return Refuse("Deadfire did not confirm the player pause change.", out error);
        }

        private static bool SameContext(Preview left, Preview right) =>
            ReferenceEquals(left.Player, right.Player) && ReferenceEquals(left.Controller, right.Controller) &&
            ReferenceEquals(left.Mode, right.Mode) && left.SceneLoads == right.SceneLoads;

        private static void SetSpeeds(GameMode mode, float local, float combat)
        {
            SetNativeScale.Invoke(null, new object[] { local });
            mode.CombatSpeed = combat;
        }

        private static bool Refuse(string reason, out string error)
        {
            error = reason;
            return false;
        }
    }
}
