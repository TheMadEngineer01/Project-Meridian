using System;
using System.Collections.Generic;
using Game;
using Game.UI;
using HarmonyLib;
using UnityConsole.Reforged.Deadfire;
using UnityEngine;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        // The game saves the campaign and actor IDs, but not the user's walk flag.
        // Only the explicit native toggle is a preference. Analogue input, terrain,
        // status effects and script-imposed movement remain owned by the game.
        private const string WalkMemoryKey = "UnityConsole.Reforged.Walk.1.";
        private bool rememberWalk, walkMemoryAvailable;
        private int walkToggleFrame = -1;
        private int walkMemoryScene = -1;
        private Player walkMemoryPlayer;
        private float nextWalkRosterCheck;
        private readonly HashSet<Mover> restoredWalkers = new HashSet<Mover>();

        private void InstallWalkMemory()
        {
            try
            {
                var poll = AccessTools.Method(typeof(GameInput), "GetControlDown",
                    new[] { typeof(MappedControl), typeof(bool) });
                if (poll == null) return;
                exploreOwner.Patch(poll, postfix: new HarmonyMethod(typeof(OverlayWindow), nameof(ObserveWalkToggle)));
                explorationHooks.Add(poll);
                walkMemoryAvailable = ExplorePatch(typeof(Player), "OnyxUpdate", nameof(RecordWalkToggle), false);
                rememberWalk = walkMemoryAvailable && PlayerPrefs.GetInt(WalkMemoryKey + "Enabled", 0) == 1;
            }
            catch (Exception error) { StopWalkMemory(error); }
        }

        private void ClearWalkRoster()
        {
            walkToggleFrame = walkMemoryScene = -1;
            walkMemoryPlayer = null;
            nextWalkRosterCheck = 0f;
            restoredWalkers.Clear();
        }

        private void StopWalkMemory(Exception error)
        {
            rememberWalk = walkMemoryAvailable = false;
            ClearWalkRoster();
            Debug.LogWarning("Reforged stopped remembering walk choices. " + error.GetType().Name);
        }

        private void SetRememberWalk(bool value)
        {
            if (rememberWalk == value || (value && !walkMemoryAvailable)) return;
            try
            {
                ClearWalkRoster();
                rememberWalk = value;
                if (value && CanRememberWalk()) StoreWalkChoices(PartyManager.Instance.GetActivePartyMembers());
                PlayerPrefs.SetInt(WalkMemoryKey + "Enabled", value ? 1 : 0);
                PlayerPrefs.Save();
            }
            catch (Exception error) { StopWalkMemory(error); }
        }

        private static bool CanRememberWalk()
        {
            if (!CaptainRules.Local || GameState.InCombat || GameState.ForceCombatMode ||
                GameState.Option?.TrialOfIron != false || PartyManager.Instance == null || GameInput.UsingGamepad)
                return false;
            var map = GameState.Instance?.CurrentMap;
            return map != null && !map.IsSeaMap && !map.IsWorldMap();
        }

        private static string WalkChoiceKey(PartyMember member)
        {
            if (member.PartyMemberData == null || member.IsSecondaryTemporaryPartyMember()) return null;
            Guid actor = InstanceID.GetObjectID(member.gameObject);
            if (actor == Guid.Empty || InstanceID.GetObjectByID(actor) != member.gameObject) return null;
            Guid game = GameState.PlayerCharacter.SessionID;
            return game == Guid.Empty ? null : WalkMemoryKey + game.ToString("N") + "." + actor.ToString("N");
        }

        private static void ObserveWalkToggle(MappedControl __0, bool __1, bool __result)
        {
            if (__result && __1 && __0 == MappedControl.WALK_TOGGLE && navigator != null && navigator.rememberWalk)
                navigator.walkToggleFrame = Time.frameCount;
        }

        private static void RecordWalkToggle(Player __instance)
        {
            var window = navigator;
            if (window == null || !window.rememberWalk || window.walkToggleFrame != Time.frameCount) return;
            window.walkToggleFrame = -1;
            try
            {
                if (window.IsOpen || __instance != GameState.PlayerCharacter || !CanRememberWalk()) return;
                window.StoreWalkChoices(PartyManager.Instance.GetSelectedPartyMembers());
            }
            catch (Exception error) { window.StopWalkMemory(error); }
        }

        private void StoreWalkChoices(List<PartyMember> members)
        {
            foreach (var member in members)
            {
                if (member == null || member.Mover == null || !member.IsControllable ||
                    !PartyManager.Instance.IsActivePartyMember(member)) continue;
                string key = WalkChoiceKey(member);
                if (key == null) continue;
                // PlayerPrefs is flushed on normal shutdown. Do not force a disk sync on a movement key.
                PlayerPrefs.SetInt(key, member.Mover.UserActivatedForceWalk ? 1 : 0);
                restoredWalkers.Add(member.Mover);
            }
        }

        private void TickWalkMemory(bool blocked)
        {
            if (!rememberWalk) return;
            try
            {
                var player = GameState.PlayerCharacter;
                if (!ReferenceEquals(walkMemoryPlayer, player) || walkMemoryScene != GameState.NumSceneLoads)
                {
                    ClearWalkRoster();
                    walkMemoryPlayer = player;
                    walkMemoryScene = GameState.NumSceneLoads;
                }
                if (blocked || IsOpen || Time.unscaledTime < nextWalkRosterCheck || !CanRememberWalk()) return;
                var clock = TimeController.Instance;
                var fade = FadeManager.Instance;
                if (clock == null || clock.IsPaused || clock.IsUiPaused || player.BlockPlayerInput ||
                    fade == null || fade.IsFadeActive() || fade.FadeValue > .01f ||
                    !UIWindowManager.KeyInputAvailable || DeadfireLocalTravel.IsBusy || DeadfireTravel.IsBusy) return;
                nextWalkRosterCheck = Time.unscaledTime + .5f;
                foreach (var member in PartyManager.Instance.GetActivePartyMembers())
                {
                    if (member == null || member.Mover == null || restoredWalkers.Contains(member.Mover) ||
                        !member.IsControllable || member.IsBusyInScriptedInteraction || member.Mover.Frozen ||
                        member.AIController == null || member.AIController.InCutscene) continue;
                    string key = WalkChoiceKey(member);
                    if (key == null) continue;
                    int mode = PlayerPrefs.GetInt(key, -1);
                    if (mode == 0 || mode == 1) member.Mover.UserActivatedForceWalk = mode == 1;
                    restoredWalkers.Add(member.Mover);
                }
            }
            catch (Exception error) { StopWalkMemory(error); }
        }
    }
}
