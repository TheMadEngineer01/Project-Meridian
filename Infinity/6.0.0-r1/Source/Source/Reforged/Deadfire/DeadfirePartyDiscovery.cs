using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Game;
using Game.GameData;
using Game.UI;
using HarmonyLib;
using UnityConsole.Reforged.UI;
using UnityEngine;

namespace UnityConsole.Reforged.Deadfire
{
    internal static class DeadfirePartyDiscovery
    {
        [Flags]
        internal enum Feature { Trap = 1, Hidden = 2, Pace = 4 }

        private static readonly List<KeyValuePair<MethodInfo, MethodInfo>> Hooks = new List<KeyValuePair<MethodInfo, MethodInfo>>();
        private static Harmony patches;
        private static Feature enabled, available;
        private static Player player;
        private static Guid session;
        [ThreadStatic] private static Feature detecting;
        [ThreadStatic] private static bool measuring;
        private static readonly int[] MeasuredAt = { -1, -1 };
        private static readonly float[] Speed = { 0f, 0f };

        internal static bool Local => CaptainRules.Local && !GameState.InCombat && PartyManager.Instance != null;
        internal static Feature State => player != null && ReferenceEquals(player, GameState.PlayerCharacter) &&
            session == player.SessionID ? enabled : 0;
        internal static bool Available(Feature flag) => (available & flag) != 0;

        internal static void Install(Harmony owner)
        {
            patches = owner;
            if (InstallHook(typeof(Detectable), "BroadcastDetection", new[] { typeof(GameObject) },
                    nameof(BeginDiscovery), nameof(EndDiscovery)) &&
                InstallHook(typeof(AutoPauseOptions), nameof(AutoPauseOptions.IsEventSet),
                    new[] { typeof(AutoPauseOptions.PauseEvent) }, null, nameof(IncludeDiscovery)))
                available |= Feature.Trap | Feature.Hidden;
            if (InstallHook(typeof(Mover), "GetRunSpeed", Type.EmptyTypes, null, nameof(MatchRun)) &&
                InstallHook(typeof(Mover), "GetWalkSpeed", Type.EmptyTypes, null, nameof(MatchWalk)))
                available |= Feature.Pace;
        }

        private static bool InstallHook(Type type, string method, Type[] args, string start, string finish)
        {
            try
            {
                var target = AccessTools.DeclaredMethod(type, method, args);
                if (target == null) return false;
                var first = start == null ? null : AccessTools.DeclaredMethod(typeof(DeadfirePartyDiscovery), start);
                var last = AccessTools.DeclaredMethod(typeof(DeadfirePartyDiscovery), finish);
                if (first != null)
                {
                    patches.Patch(target, prefix: new HarmonyMethod(first), finalizer: new HarmonyMethod(last));
                    Hooks.Add(new KeyValuePair<MethodInfo, MethodInfo>(target, first));
                }
                else patches.Patch(target, postfix: new HarmonyMethod(last) { priority = Priority.Last });
                Hooks.Add(new KeyValuePair<MethodInfo, MethodInfo>(target, last));
                return true;
            }
            catch (Exception error)
            {
                Debug.LogWarning("Reforged discovery feature unavailable: " + method + " " + error.GetType().Name);
                return false;
            }
        }

        internal static void Stop()
        {
            player = null;
            enabled = available = detecting = 0;
            foreach (var hook in Hooks)
                try { patches.Unpatch(hook.Key, hook.Value); }
                catch (Exception error) { Debug.LogWarning("Reforged discovery cleanup: " + error.GetType().Name); }
            Hooks.Clear();
            patches = null;
        }

        internal static void Set(Feature value)
        {
            if (!Local || GameState.PlayerCharacter == null || (value & ~available) != 0) return;
            player = GameState.PlayerCharacter;
            session = player.SessionID;
            enabled = value;
            MeasuredAt[0] = MeasuredAt[1] = -1;
        }

        private static void BeginDiscovery(Detectable __instance, GameObject __0, out Feature __state)
        {
            __state = detecting;
            detecting = 0;
            if ((enabled & (Feature.Trap | Feature.Hidden)) == 0 || !Local || __instance == null ||
                __0 == null || !PartyManager.IsControllablePartyMember(__0)) return;
            detecting = State & (__instance.Trap != null ? Feature.Trap : Feature.Hidden);
        }

        private static void EndDiscovery(Feature __state) { detecting = __state; }

        private static void IncludeDiscovery(AutoPauseOptions.PauseEvent __0, ref bool __result)
        {
            // A trap also raises HiddenObjectFound. Only the matching event gains a
            // pause. Never clear a native pause or write the game's option flags.
            if (detecting == Feature.Trap && __0 == AutoPauseOptions.PauseEvent.TrapDetected ||
                detecting == Feature.Hidden && __0 == AutoPauseOptions.PauseEvent.HiddenObjectFound)
                __result = true;
        }

        private static void MatchRun(Mover __instance, ref float __result) => Match(__instance, ref __result, 0);
        private static void MatchWalk(Mover __instance, ref float __result) => Match(__instance, ref __result, 1);

        private static void Match(Mover mover, ref float speed, int mode)
        {
            if ((enabled & Feature.Pace) == 0 || measuring || speed <= 0f || (State & Feature.Pace) == 0 ||
                !Local || mover == null || !PartyManager.IsControllablePartyMember(mover)) return;
            try
            {
                if (MeasuredAt[mode] != Time.frameCount)
                {
                    // Read the resolved native rates, including the current walk,
                    // run and stealth rules. Do not multiply a result a second time.
                    measuring = true;
                    float minimum = float.PositiveInfinity;
                    foreach (var member in PartyManager.Instance.GetActivePrimaryPartyMembers())
                    {
                        if (member == null || !PartyManager.IsControllablePartyMember(member) ||
                            member.Health == null || member.Health.IsDeadOrUnconscious) continue;
                        Mover candidate = member.GetComponent<Mover>();
                        if (candidate == null || candidate.Frozen) continue;
                        float value = mode == 0 ? candidate.GetRunSpeed() : candidate.GetWalkSpeed();
                        if (value > 0f) minimum = Math.Min(minimum, value);
                    }
                    Speed[mode] = minimum;
                    MeasuredAt[mode] = Time.frameCount;
                }
                speed = Math.Min(speed, Speed[mode]);
            }
            catch (Exception error)
            {
                enabled &= ~Feature.Pace;
                Debug.LogWarning("Reforged stopped pace matching: " + error.GetType().Name);
            }
            finally { measuring = false; }
        }

        internal static bool CanOpenStash()
        {
            var inventory = UIInventoryManager.Instance;
            var stash = GameState.PlayerCharacter?.Inventory?.StashInventory;
            if (!Local || inventory == null || inventory.IsVisible || !inventory.CanShow() || stash == null ||
                !stash.IsPlayer || stash.OverrideRedirectToPlayer || UIWindowManager.Instance == null ||
                !UIWindowManager.Instance.WindowCanShow(inventory)) return false;
            return true;
        }

        internal static bool OpenStash()
        {
            if (!CanOpenStash()) return false;
            var inventory = UIInventoryManager.Instance;
            inventory.ImmediateStashAccess();
            return inventory.IsVisible;
        }

        internal static string Nearby()
        {
            if (!Local) return string.Empty;
            var watcher = GameState.PlayerCharacter;
            int total = 0, avoiding = 0;
            foreach (var member in PartyManager.Instance.GetActivePrimaryPartyMembers())
            {
                if (member == null || !PartyManager.IsControllablePartyMember(member)) continue;
                var mover = member.GetComponent<Mover>();
                if (mover == null) continue;
                total++;
                if (mover.BiasToAvoidDetectedTraps) avoiding++;
            }
            var lines = new List<string> { OverlayLocalization.Text("detect.avoid", "Avoid known traps: {0}/{1}", avoiding, total) };
            var position = watcher.transform.position;
            // Only inspect already visible, detected and reachable local objects.
            // No use, theft, key consumption, award or script method is invoked.
            foreach (OCL item in UnityEngine.Object.FindObjectsOfType<OCL>()
                .Where(obj => obj != null && obj.isActiveAndEnabled && obj.IsDetected && obj.IsVisibleInFog &&
                    !obj.IsUnreachableByMouse && !obj.IsFadedOut && (obj.transform.position - position).sqrMagnitude <= 64f &&
                    (obj.CurrentState == OCLState.Locked || obj.IsForbidden || obj.IsOwned))
                .OrderBy(obj => (obj.transform.position - position).sqrMagnitude).Take(12))
            {
                string state = item.Sealed || item.MustHaveKey ? OverlayLocalization.Text("detect.lock", "Sealed or key required") :
                    item.CurrentState != OCLState.Locked ? string.Empty :
                    !item.CanPickLock(watcher.gameObject, null) ? OverlayLocalization.Text("detect.hard", "Watcher cannot pick this lock") :
                    OverlayLocalization.Text("detect.picks", "Lock {0} · picks {1}",
                        item.LockDifficulty, item.RequiredLockpicks(watcher.gameObject, null));
                string ownership = item.IsForbidden || item.IsOwned ? OverlayLocalization.Text("detect.owned", "Owned · theft risk") : string.Empty;
                lines.Add(Vector3.Distance(position, item.transform.position).ToString("0.0") + " m  " + state + "  " + ownership);
            }
            return string.Join("\n", lines);
        }
    }
}
