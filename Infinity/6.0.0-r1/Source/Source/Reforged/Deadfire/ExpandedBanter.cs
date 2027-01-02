using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using Game;
using HarmonyLib;
using UnityEngine;

namespace UnityConsole.Reforged.Deadfire
{
    internal static class ExpandedBanter
    {
        private const string PatchOwner = "unityconsole.reforged.companionbanter";
        private static readonly Harmony Patcher = new Harmony(PatchOwner);
        private static readonly MethodInfo NativeRoll = AccessTools.Method(typeof(Scripts),
            nameof(Scripts.RandomizeGlobalValueWithGlobal), new[] { typeof(string), typeof(string), typeof(string) });
        private static readonly MethodInfo RangeInclusive = AccessTools.Method(typeof(OEIRandom), nameof(OEIRandom.RangeInclusive),
            new[] { typeof(int), typeof(int) });

        private static Player player;
        private static Guid session;
        internal static bool Available { get; private set; }
        internal static bool Enabled => MatchesSession(player, session);
        internal static int PromotedRolls { get; private set; }

        internal static void Install()
        {
            ExpandedBanterComments.Install();
            if (Available)
                return;
            try
            {
                Patcher.Patch(NativeRoll, transpiler: new HarmonyMethod(typeof(ExpandedBanter), nameof(PatchRoll)));
                Available = true;
            }
            catch (Exception error)
            {
                RemoveNativeHook();
                Debug.LogWarning("Reforged companion banter hook unavailable. " + error.GetType().Name);
            }
        }

        internal static void Shutdown()
        {
            ExpandedBanterComments.Shutdown();
            RemoveNativeHook();
        }

        private static void RemoveNativeHook()
        {
            SetEnabled(false);
            Available = false;
            if (NativeRoll == null)
                return;
            try
            {
                Patcher.Unpatch(NativeRoll, HarmonyPatchType.Transpiler, PatchOwner);
            }
            catch (Exception error)
            {
                Debug.LogWarning("Reforged could not remove the inactive banter hook. " + error.GetType().Name);
            }
        }

        internal static void SetEnabled(bool value)
        {
            player = value && Available ? GameState.PlayerCharacter : null;
            session = player == null ? Guid.Empty : player.SessionID;
            PromotedRolls = 0;
        }

        internal static bool MatchesSession(Player expected, Guid expectedSession)
        {
            if (!GameState.IsMainThread || GameState.IsLoading || expected == null || expectedSession == Guid.Empty)
                return false;
            return ReferenceEquals(GameState.PlayerCharacter, expected) && expected.SessionID == expectedSession;
        }

        private static IEnumerable<CodeInstruction> PatchRoll(IEnumerable<CodeInstruction> instructions)
        {
            var body = instructions.ToList();
            int index = body.FindIndex(instruction => instruction.Calls(RangeInclusive));
            if (index < 0 || body.Count(instruction => instruction.Calls(RangeInclusive)) != 1)
                throw new InvalidOperationException("The native banter roll signature changed.");
            body.InsertRange(index + 1, new[]
            {
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Ldarg_1),
                new CodeInstruction(OpCodes.Ldarg_2),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(ExpandedBanter), nameof(AdjustRoll)))
            });
            return body;
        }

        private static int AdjustRoll(int rolled, string target, string minimum, string maximum)
        {
            if (rolled != 4 || target != "b_Banter_Ready_p2" || minimum != "n_Banter_Chance_Min_p2" ||
                maximum != "n_Banter_Chance_Max_p2" || (!Enabled && !ExpandedBanterDialogue.ReadyAfterRest) ||
                GameState.InCombat || GameState.IsCutsceneOrConversationRunning())
                return rolled;

            var globals = GlobalVariables.Instance;
            if (globals == null || globals.GetVariable(maximum) < 5 || globals.GetVariable("b_Banter_Disabled_p2") != 0)
                return rolled;

            ExpandedBanterDialogue.ConsumeRestBoost();
            if (PromotedRolls++ == 0)
                Debug.Log("Reforged mapped an eligible companion banter scheduling roll from 4 to 5.");
            return 5;
        }
    }
}
