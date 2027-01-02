using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using Game;
using Game.GameData;
using HarmonyLib;
using UnityEngine;

namespace UnityConsole.Reforged.Deadfire
{
    internal static class DeadfireAchievements
    {
        private static readonly MethodInfo NativeCheatCommand = AccessTools.DeclaredMethod(typeof(CommandLine), nameof(CommandLine.IRoll20s));
        private static readonly MethodInfo NativeTrackerAwake = AccessTools.DeclaredMethod(typeof(AchievementTracker), "OnyxAwake");
        private static readonly MethodInfo LatchDisabledFlag = typeof(AchievementTracker)
            .GetProperty(nameof(AchievementTracker.DisableAchievements))?.GetSetMethod();
        private static readonly MethodInfo WriteDisabledFlag = typeof(AchievementTracker)
            .GetProperty("m_disableAchievements", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)?
            .GetSetMethod(true);
        private static Harmony nativePatches;

        internal static void Initialize(Harmony harmony)
        {
            if (NativeCheatCommand == null || NativeTrackerAwake == null || LatchDisabledFlag == null || WriteDisabledFlag == null)
                throw new MissingMethodException("Deadfire's cheat or achievement settings differ from the compatibility baseline.");

            var transpiler = new HarmonyMethod(typeof(DeadfireAchievements), nameof(RemoveCheatAchievementLatch));
            nativePatches = harmony;
            try
            {
                harmony.Patch(NativeCheatCommand, transpiler: transpiler);
                harmony.Patch(NativeTrackerAwake, transpiler: transpiler);
            }
            catch
            {
                Shutdown();
                throw;
            }
        }

        internal static void Shutdown()
        {
            Harmony harmony = nativePatches;
            if (harmony == null)
                return;
            nativePatches = null;
            try { harmony.Unpatch(NativeCheatCommand, HarmonyPatchType.Transpiler, harmony.Id); }
            finally { harmony.Unpatch(NativeTrackerAwake, HarmonyPatchType.Transpiler, harmony.Id); }
        }

        private static IEnumerable<CodeInstruction> RemoveCheatAchievementLatch(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
        {
            var body = new List<CodeInstruction>(instructions);
            var replacement = AccessTools.DeclaredMethod(typeof(DeadfireAchievements), nameof(ApplyNativeLatchIfInactive));
            CodeInstruction latch = null;
            foreach (CodeInstruction instruction in body)
            {
                if (__originalMethod == NativeCheatCommand && instruction.opcode == OpCodes.Ldstr &&
                    (string)instruction.operand == "Cheats Enabled - Warning - Achievements and Challenge Completion disabled for this game.")
                    instruction.operand = "Cheats enabled. Achievement reporting follows this save's achievement setting.";
                if (!instruction.Calls(LatchDisabledFlag))
                    continue;
                if (latch != null)
                    throw new InvalidOperationException("Unexpected achievement latch count in " + __originalMethod.Name + ".");
                latch = instruction;
            }
            if (latch == null)
                throw new InvalidOperationException("Missing achievement latch in " + __originalMethod.Name + ".");

            // Consume the same arguments as the native setter, keeping its surrounding control flow intact.
            latch.opcode = OpCodes.Call;
            latch.operand = replacement;
            return body;
        }

        private static void ApplyNativeLatchIfInactive(AchievementTracker tracker, bool disabled)
        {
            // Preserve stock behavior even if Harmony cannot remove an installed hook during cleanup.
            if (nativePatches == null)
                tracker.DisableAchievements = disabled;
        }

        internal sealed class Preview
        {
            internal State Before, After;
            internal bool ChangesCheats => Before.Cheats != After.Cheats;
        }

        internal sealed class State
        {
            internal AchievementTracker Tracker;
            internal GameState Game;
            internal Player Player;
            internal int SceneLoads;
            internal bool Disabled, Cheats;
            internal bool Eligible => !Disabled;
            internal bool IndependentCheatsAvailable => nativePatches != null;
            internal bool CanEnableCheats => IndependentCheatsAvailable && !CheatsForbidden;
        }

        private static bool CheatsForbidden => GodChallengeGameData.AnyEnabledChallenge(GodChallengeGameData.DisablesCheatsPredicate);

        internal static bool TryRead(out State state)
        {
            state = null;
            if (!GameState.IsMainThread || DeadfireParty.ReadState() != DeadfirePartyState.Ready ||
                GameState.Instance == null || GameState.PlayerCharacter == null || AchievementTracker.Instance == null)
                return false;
            state = new State
            {
                Game = GameState.Instance, Tracker = AchievementTracker.Instance, Player = GameState.PlayerCharacter,
                SceneLoads = GameState.NumSceneLoads, Disabled = AchievementTracker.Instance.DisableAchievements,
                Cheats = GameState.Instance.CheatsEnabled
            };
            return true;
        }

        internal static bool TryPreview(bool enabled, out Preview preview, out string error)
        {
            preview = null;
            if (!TryRead(out State before) || WriteDisabledFlag == null)
                return Refuse("The save's achievement settings are unavailable.", out error);
            if (enabled && before.Cheats && !before.IndependentCheatsAvailable)
                return Refuse("Turn off native cheats to enable achievements in this session.", out error);
            if (before.Eligible == enabled)
                return Refuse("That achievement setting is already active.", out error);

            preview = CreatePreview(before, disabled: !enabled, cheats: before.Cheats);
            error = null;
            return true;
        }

        internal static bool TryPreviewCheats(bool enabled, out Preview preview, out string error)
        {
            preview = null;
            if (!TryRead(out State before) || !before.IndependentCheatsAvailable)
                return Refuse("Independent cheat settings are unavailable in this session.", out error);
            if (enabled && !before.CanEnableCheats)
                return Refuse("An active God Challenge prevents enabling cheats.", out error);
            if (before.Cheats == enabled)
                return Refuse("That cheat setting is already active.", out error);

            preview = CreatePreview(before, disabled: before.Disabled, cheats: enabled);
            error = null;
            return true;
        }

        private static Preview CreatePreview(State before, bool disabled, bool cheats) => new Preview
        {
            Before = before,
            After = new State
            {
                Game = before.Game, Tracker = before.Tracker, Player = before.Player, SceneLoads = before.SceneLoads,
                Disabled = disabled, Cheats = cheats
            }
        };

        internal static bool TryApply(Preview preview, out string error) =>
            TryChange(preview.Before, preview.After, preview.ChangesCheats, restoring: false, out error);

        internal static bool TryUndo(Preview preview, out string error) =>
            TryChange(preview.After, preview.Before, preview.ChangesCheats, restoring: true, out error);

        private static bool TryChange(State expected, State proposed, bool cheats, bool restoring, out string error)
        {
            if (!TryRead(out State current) || !SameContext(expected, current) ||
                ReadFlag(expected, cheats) != ReadFlag(current, cheats) ||
                (!restoring && ReadFlag(expected, !cheats) != ReadFlag(current, !cheats)))
                return Refuse("The save's settings changed. Review the current flags before applying.", out error);
            if (cheats && (!current.IndependentCheatsAvailable || (proposed.Cheats && !current.CanEnableCheats)))
                return Refuse("The game currently prevents that cheat setting.", out error);
            if (!cheats && !proposed.Disabled && current.Cheats && !current.IndependentCheatsAvailable)
                return Refuse("Turn off native cheats to enable achievements in this session.", out error);

            bool previous = ReadFlag(current, cheats);
            bool desired = ReadFlag(proposed, cheats);
            try
            {
                WriteFlag(current, cheats, desired);
                if (TryRead(out State result) && SameContext(current, result) &&
                    ReadFlag(result, cheats) == desired && ReadFlag(result, !cheats) == ReadFlag(current, !cheats))
                {
                    error = null;
                    return true;
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Reforged could not change the save setting: " + exception.GetType().Name);
            }
            try
            {
                if (TryRead(out State result) && SameContext(current, result) && ReadFlag(result, cheats) == desired)
                    WriteFlag(result, cheats, previous);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Reforged could not restore the save setting: " + exception.GetType().Name);
            }
            return Refuse("Deadfire did not confirm the setting change.", out error);
        }

        private static bool ReadFlag(State state, bool cheats) => cheats ? state.Cheats : state.Disabled;

        private static void WriteFlag(State state, bool cheats, bool value)
        {
            // The public toggle latches once disabled. Its native persistent setter allows this
            // explicit save-level edit and its inverse without signaling platform awards.
            if (cheats)
                state.Game.CheatsEnabled = value;
            else
                WriteDisabledFlag.Invoke(state.Tracker, new object[] { value });
        }

        private static bool SameContext(State expected, State actual) =>
            ReferenceEquals(expected.Game, actual.Game) && ReferenceEquals(expected.Tracker, actual.Tracker) &&
            ReferenceEquals(expected.Player, actual.Player) && expected.SceneLoads == actual.SceneLoads;

        private static bool Refuse(string reason, out string error)
        {
            error = reason;
            return false;
        }
    }
}
