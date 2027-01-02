using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using Game;
using Game.GameData;
using HarmonyLib;
using UnityEngine;
using Rule = UnityConsole.Reforged.Deadfire.ToolkitProfile.Rule;

namespace UnityConsole.Reforged.Deadfire
{
    internal static class ToolkitRules
    {
        private static readonly List<MethodInfo> Installed = new List<MethodInfo>();
        private static Harmony patches;
        internal static bool Available { get; private set; }
        private static ToolkitProfile Settings => ToolkitProfile.Current;
        private static bool Local => GameState.IsInGameSession && !GameState.IsLoading &&
            !GameState.IsInSceneTransition && !WorldMapGlobal.IsWorldMapActive && !Cutscene.CutsceneActive;
        private static bool Party(Component actor) => actor != null && Local && PartyManager.IsControllablePartyMember(actor);
        private static bool RealTime => GameState.Option != null && GameState.Option.TacticalMode == TacticalMode.Disabled;

        internal static void Install(Harmony harmony)
        {
            patches = harmony;
            Register(typeof(Mover), "GetRunSpeed", after: nameof(Speed));
            Register(typeof(Mover), "GetWalkSpeed", after: nameof(WalkSpeed));
            Register(typeof(Stealth), "AddSuspicion", nameof(Suspicion), signature: new[] {
                typeof(Guid), typeof(float), typeof(Relationship), typeof(DetectionType) });
            Register(typeof(Health), "AddHealth", nameof(FriendlyDamage));
            Register(typeof(CharacterStats), "StartRecovery", nameof(Recovery));
            Register(typeof(GenericAbility), "StartCooldown", nameof(Cooldown));
            Register(typeof(AttackBase), "CloneAndResolveDisengagement", nameof(Disengagement));
            Register(typeof(CharacterStats), "GetDetectionRange", nameof(TrapRange), signature: new[] {typeof(int), typeof(Detectable)});
            Register(typeof(PartyManager), "AssignXPToParty", nameof(Award));
            Register(typeof(UsableWithExposedRadius), "get_UsableRadius", after: nameof(ContainerReach));
            Register(typeof(Container), "FindAreaLootableContainersInRange", transform: nameof(ReadLimits));
            Register(typeof(SyncCameraOrthoSettings), "SetZoomLevel", transform: nameof(ReadLimits));
            Register(typeof(GameState), "FinalizeLevelLoad", transform: nameof(TransitionSave));
            CaptainRules.Install();
            Available = true;
        }

        private static void Register(Type type, string method, string before = null, string after = null,
            string transform = null, Type[] signature = null)
        {
            MethodInfo target = AccessTools.Method(type, method, signature);
            if (target == null)
                throw new MissingMethodException(type.Name, method);
            Installed.Add(target);
            patches.Patch(target, Hook(before), Hook(after), Hook(transform));
        }

        private static HarmonyMethod Hook(string name) =>
            name == null ? null : new HarmonyMethod(AccessTools.Method(typeof(ToolkitRules), name));

        internal static void Shutdown()
        {
            CaptainRules.Shutdown();
            Available = false;
            foreach (MethodInfo target in Installed)
                patches.Unpatch(target, HarmonyPatchType.All, patches.Id);
            Installed.Clear();
            patches = null;
        }

        private static void WalkSpeed(Mover __instance, ref float __result) => SpeedFactor(__instance,ref __result,true);
        private static void Speed(Mover __instance, ref float __result) => SpeedFactor(__instance,ref __result,false);
        private static void SpeedFactor(Mover __instance, ref float __result, bool walk)
        {
            if (__result > 0) __result *= CaptainRules.Movement(__instance,walk);
            if (Settings[Rule.Speed] != 100 && __result > 0 && Party(__instance))
                __result *= Settings.Factor(Rule.Speed);
        }

        private static void Suspicion(Stealth __instance, ref float __1)
        {
            int rate = CaptainRules.SessionRate(CaptainRules.Option.Suspicion, __instance, Settings[Rule.Suspicion]);
            if (rate != 100 && __1 > 0 && Party(__instance) && !GameState.InCombat)
                __1 = CommunityPolicy.Scale(__1, rate);
        }

        // Change the resolved health delta only. DamageInfo may be reused by the native effect pipeline.
        private static void FriendlyDamage(Health __instance, ref AdjustedValue __0, GameObject __1,
            DamageInfo __2, StatusEffectInstance __3)
        {
            int rate = CaptainRules.SessionRate(CaptainRules.Option.FriendlyFire, __instance, Settings[Rule.FriendlyFire], __1);
            if (rate == 100 || __2 == null || __3 != null || __1 == null ||
                __1 == __instance.gameObject || !Party(__instance) || !PartyManager.IsControllablePartyMember(__1))
                return;
            float delta = __0;
            if (delta < 0)
                __0 = -CommunityPolicy.Scale(-delta, rate);
        }

        private static void Recovery(CharacterStats __instance, ref float __1)
        {
            int rate = CaptainRules.SessionRate(CaptainRules.Option.Recovery, __instance, Settings[Rule.Recovery]);
            if (rate != 100 && __1 > 0 && RealTime && Party(__instance))
                __1 = CommunityPolicy.Scale(__1, rate);
        }

        private static void Cooldown(GenericAbility __instance, ref float __0)
        {
            if (Settings[Rule.Cooldown] != 100 && __0 > 0 && RealTime && __instance.IsCooldownUsageType &&
                __instance.Owner != null && Local && PartyManager.IsControllablePartyMember(__instance.Owner))
                __0 *= Settings.Factor(Rule.Cooldown);
        }

        private static bool Disengagement(GameObject __0) => Settings[Rule.Disengagement] != 0 ||
            __0 == null || !Local || !PartyManager.IsControllablePartyMember(__0);

        private static void TrapRange(CharacterStats __instance, ref int __0, Detectable __1)
        {
            // Keep native detection, fog distance, line of sight and disarming separate.
            if (Settings[Rule.Traps] == 200 && __1 != null && __1.Trap != null && Party(__instance))
                __0 = Math.Max(__0, 1000);
        }

        private static void Award(ref int __0)
        {
            if (Settings[Rule.Experience] != 100 && __0 > 0 && GameState.IsInGameSession)
                __0 = (int)Math.Min(int.MaxValue, Math.Max(1L, ((long)__0 * Settings[Rule.Experience] + 50) / 100));
        }

        private static void ContainerReach(UsableWithExposedRadius __instance, ref float __result)
        {
            if (Settings[Rule.Reach] == 100 || !Local || GameState.InCombat || __result <= 0)
                return;
            Container target = __instance.GetComponent<Container>();
            if (target != null && target.AreaLootable && !target.IsForbidden)
                __result *= Settings.Factor(Rule.Reach);
        }

        // Adjust only these reads. Deadfire's preferences and config serialization retain their original values.
        private static IEnumerable<CodeInstruction> ReadLimits(IEnumerable<CodeInstruction> instructions)
        {
            int matches = 0;
            foreach (CodeInstruction instruction in instructions)
            {
                yield return instruction;
                if (instruction.opcode != OpCodes.Ldfld || !(instruction.operand is FieldInfo field) ||
                    field.DeclaringType != typeof(GameMode))
                    continue;
                string hook = field.Name == "AreaLootRange" ? nameof(LootRange) :
                    field.Name == "MaxZoom" ? nameof(MaxZoom) : field.Name == "MinZoom" ? nameof(MinZoom) : null;
                if (hook == null)
                    continue;
                matches++;
                yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(ToolkitRules), hook));
            }
            if (matches != 2)
                throw new InvalidOperationException("Unexpected camera or area-loot limits.");
        }

        private static float LootRange(float value) => Settings[Rule.AreaLoot] != 100 && Local && !GameState.InCombat
            ? value * Settings.Factor(Rule.AreaLoot) : value;
        private static float MinZoom(float value) => Settings[Rule.Zoom] != 100 && Local ? value / Settings.Factor(Rule.Zoom) : value;
        private static float MaxZoom(float value) => Settings[Rule.Zoom] != 100 && Local ? value * Settings.Factor(Rule.Zoom) : value;

        private static IEnumerable<CodeInstruction> TransitionSave(IEnumerable<CodeInstruction> instructions)
        {
            int count = 0;
            MethodInfo save = AccessTools.Method(typeof(GameState), "Autosave");
            foreach (CodeInstruction instruction in instructions)
            {
                if (instruction.opcode == OpCodes.Call && Equals(instruction.operand, save))
                {
                    instruction.operand = AccessTools.Method(typeof(ToolkitRules), nameof(SaveOnArrival));
                    count++;
                }
                yield return instruction;
            }
            if (count != 1)
                throw new InvalidOperationException("Unexpected level autosave site.");
        }

        private static void SaveOnArrival()
        {
            GameMode options = GameState.Option;
            if (Settings[Rule.TransitionSaves] != 0 || options == null || options.TrialOfIron ||
                options.EnabledGodChallenges == null || options.EnabledGodChallenges.Count != 0)
                GameState.Autosave();
        }
    }
}
