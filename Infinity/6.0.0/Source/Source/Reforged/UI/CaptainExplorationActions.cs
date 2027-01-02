using System;
using System.Collections.Generic;
using Game;
using Game.GameData;
using UnityConsole.Reforged.Deadfire;
using UnityEngine;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private enum FieldAction { Disarm, Unlock, Inspect }
        private sealed class FieldOrder
        {
            internal FieldAction Action;
            internal Guid Session;
            internal int Scene;
            internal PartyMember Actor;
            internal Usable Target;
            internal Vector3 Origin, Position;
            internal float Deadline;
            internal int Armed;
        }

        private bool avoidKnown;
        private int guardMode;
        private FieldOrder pendingField;
        private DeadfireTravelCheckpoint fieldSave;
        private float nextRoutingCheck;
        private readonly List<Mover> guardedPaths = new List<Mover>();

        // Touch only movers on which we acquired a false -> true change. Leave pre-existing
        // preferences alone and yield if anything else changes the flag while we are active.
        private void UpdateRouting(bool off)
        {
            for (int i = guardedPaths.Count - 1; i >= 0; --i)
            {
                var mover = guardedPaths[i];
                if (mover != null)
                {
                    var member = mover.GetComponent<PartyMember>();
                    if (!off && member != null && member.isActiveAndEnabled &&
                        PartyManager.IsControllablePartyMember(member) && PartyManager.Instance.IsActivePartyMember(member))
                        continue;
                    if (mover.BiasToAvoidDetectedTraps) mover.BiasToAvoidDetectedTraps = false;
                }
                guardedPaths.RemoveAt(i);
            }
            if (off) return;
            foreach (var member in PartyManager.Instance.GetActivePrimaryPartyMembers())
            {
                if (member == null || !member.isActiveAndEnabled || !PartyManager.IsControllablePartyMember(member) ||
                    member.IsBusyInScriptedInteraction || member.AIController == null || member.AIController.InCutscene) continue;
                var mover = member.Mover;
                if (mover == null || mover.Frozen || mover.BiasToAvoidDetectedTraps || guardedPaths.Contains(mover)) continue;
                guardedPaths.Add(mover);
                mover.BiasToAvoidDetectedTraps = true;
            }
        }

        private bool LocalField => ExplorationSession && GameState.NumSceneLoads == explorationScene &&
            CaptainRules.Local && !GameState.InCombat && !GameState.ForceCombatMode &&
            PartyManager.Instance != null && GameState.Instance?.CurrentMap != null &&
            !GameState.Instance.CurrentMap.IsSeaMap && !GameState.Instance.CurrentMap.IsWorldMap();
        private bool CanOrder => LocalField && GameState.Option?.TrialOfIron == false &&
            !DeadfireTravel.IsBusy && !DeadfireLocalTravel.IsBusy && !DeadfireMapActions.IsBusy &&
            cameraFree != null && Application.isFocused && !GameInput.UsingGamepad;

        private static bool GuardContainer(Player __instance, Usable __0)
        {
            var self = navigator;
            if (self == null || self.guardMode == 0 || !GameState.IsMainThread ||
                !(__0 is Game.Container box) || box == null || __instance != GameState.PlayerCharacter) return true;
            try
            {
                if (!self.LocalField || (!box.IsForbidden && !box.IsOwned)) return true;
                if (self.guardMode == 1 && !box.PlayerHasBeenCaughtStealingFrom)
                {
                    var party = PartyManager.Instance.GetSelectedPartyMembers();
                    if (party != null && party.Count > 0)
                    {
                        bool risk = false;
                        foreach (var member in party)
                            if (member == null || box.CanBeCaughtStealing(member.gameObject)) { risk = true; break; }
                        if (!risk) return true;
                    }
                }
                self.WalkNotice(L("field.blocked", "Container blocked by the theft guard."));
            }
            catch (Exception) { return false; }
            return false;
        }

        private PartyMember FieldActor()
        {
            var selected = PartyManager.Instance.GetSelectedPartyMembers();
            if (selected == null || selected.Count != 1) return null;
            var unit = selected[0];
            if (unit == null || !unit.IsControllable || !unit.isActiveAndEnabled || unit.IsBusyInScriptedInteraction ||
                !PartyManager.Instance.IsActivePartyMember(unit) || unit.AIController == null ||
                unit.AIController.InCutscene || unit.AIController.BehaviorStack == null ||
                unit.AIController.BehaviorStack.BehaviorCount > 1 || unit.Mover == null || unit.Mover.IsMoving ||
                unit.Mover.Frozen || unit.Mover.CannotMove || unit.Mover.NavigationBlocked) return null;
            return unit;
        }

        private bool FieldEligible(FieldAction kind, PartyMember unit, Usable target)
        {
            if (target == null || !target.isActiveAndEnabled || !target.IsDetected || !target.IsVisibleInFog ||
                target.IsUnreachableByMouse || target.IsFadedOut || !target.IsUsable || target.IsGatedBySiblingUsable ||
                target.GetComponentInParent<SceneTransition>() != null) return false;
            var start = unit.transform.position;
            var end = target.transform.position;
            if ((start - end).sqrMagnitude > 16f || Mathf.Abs(start.y - end.y) > 1f ||
                FogOfWar.Instance == null || !FogOfWar.IsFullyOrPartiallyVisible(end) ||
                !GameUtilities.LineofSight(start, target.gameObject) ||
                TouchesTransition(start, end, unit.Mover.Radius)) return false;
            if (kind == FieldAction.Disarm)
            {
                var trap = target as Trap;
                if (trap == null || !trap.IsVisible || trap.Disarmed || trap.DisableDisarm || trap.IsPlayerOwnedTrap ||
                    trap.OCLOwner != null || trap.IsFromHazardAttack || trap.IsPulsing) return false;
                var stats = unit.GetComponent<CharacterStats>();
                return stats != null && SkillManager.MechanicsSkill != null &&
                    stats.CalculateSkillWithAssists(SkillManager.MechanicsSkill, null) >= trap.GetDisarmDifficulty();
            }
            var item = target as OCL;
            if (item == null || item.Sealed || item.MustHaveKey || item.Trap != null && !item.Trap.Disarmed) return false;
            if (kind == FieldAction.Unlock)
                return item.CurrentState == OCLState.Locked && !item.IsOwned && !item.IsForbidden &&
                    !item.PartyHasKey() && item.CanPickLock(unit.gameObject, null) &&
                    item.RequiredLockpicks(unit.gameObject, null) == 0;
            var box = item as Game.Container;
            return guardMode != 2 && box != null && box.CurrentState != OCLState.Locked && !box.IsEmpty &&
                !box.AreaLootable && box.IsForbidden && !box.PlayerHasBeenCaughtStealingFrom &&
                Stealth.IsInStealthMode(unit.gameObject, false) && !box.CanBeCaughtStealing(unit.gameObject);
        }

        private string FieldCancelled => L("field.cancel", "No order sent. Check selection, range, skill, visibility and witnesses.");
        private void PreviewField(FieldAction kind, string caption)
        {
            notice = FieldCancelled;
            if (!CanOrder || pendingField != null) return;
            try
            {
                var unit = FieldActor();
                if (unit == null) return;
                walkTransitions = FindObjectsOfType<SceneTransition>();
                Usable[] objects = kind == FieldAction.Disarm ? (Usable[])FindObjectsOfType<Trap>() : FindObjectsOfType<OCL>();
                var start = unit.transform.position;
                Usable best = null;
                float distance = 16.01f;
                foreach (var target in objects)
                {
                    if (target == null) continue;
                    float d = (start - target.transform.position).sqrMagnitude;
                    if (d >= distance || !FieldEligible(kind, unit, target)) continue;
                    best = target;
                    distance = d;
                }
                if (best == null) return;
                var request = new FieldOrder { Session = explorationSession, Scene = explorationScene,
                    Action = kind, Actor = unit, Target = best, Origin = start, Position = best.transform.position };
                string cost = kind == FieldAction.Inspect ? "\n" + FieldRisk : "";
                AskDesk(DescribeOrder(request) + "\n" + caption + "  ·  " + Mathf.Sqrt(distance).ToString("0.0") + " m\n" +
                    L("field.ask", "Save a checkpoint, close Reforged and send one use order? Movement and scripts can follow.") +
                    cost, () => SaveField(request));
            }
            catch (Exception) { notice = FieldCancelled; }
        }

        private bool StillEligible(FieldOrder request)
        {
            if (request == null || !CanOrder || request.Session != explorationSession || request.Scene != explorationScene ||
                request.Actor == null || request.Target == null || request.Actor != FieldActor() ||
                (request.Origin - request.Actor.transform.position).sqrMagnitude > 0.01f ||
                (request.Position - request.Target.transform.position).sqrMagnitude > 0.01f) return false;
            walkTransitions = FindObjectsOfType<SceneTransition>();
            return FieldEligible(request.Action, request.Actor, request.Target);
        }

        private void SaveField(FieldOrder request)
        {
            try
            {
                if (!IsOpen || pendingField != null || !StillEligible(request)) { notice = FieldCancelled; return; }
                pendingField = request;
                StartCoroutine(DeadfireTravel.CreateCheckpoint(L("field.save", "Before field action"), (saved, error) =>
                {
                    if (!ReferenceEquals(pendingField, request)) return;
                    pendingField = null;
                    if (saved == null || error != null || !IsOpen || !ExplorationSession ||
                        request.Session != explorationSession || request.Scene != GameState.NumSceneLoads)
                    { notice = error ?? FieldCancelled; return; }
                    fieldSave = saved;
                    Close();
                    request.Deadline = Time.unscaledTime + 1.25f;
                    request.Armed = Time.frameCount + 2;
                    pendingField = request;
                }));
            }
            catch (Exception) { pendingField = null; notice = FieldCancelled; }
        }

        private void TickFieldTools(bool blocked)
        {
            CheckResponse();
            if (avoidKnown || guardedPaths.Count != 0)
            {
                bool off = !avoidKnown || !LocalField;
                if (off && guardedPaths.Count != 0 || !off && Time.unscaledTime >= nextRoutingCheck)
                {
                    UpdateRouting(off);
                    nextRoutingCheck = Time.unscaledTime + 0.5f;
                }
            }
            var request = pendingField;
            if (request == null) return;
            if (request.Armed == 0)
            {
                if (!IsOpen) pendingField = null;
                return;
            }
            if (Time.frameCount < request.Armed) return;
            if (!IsOpen && Application.isFocused && Time.unscaledTime < request.Deadline && blocked) return;
            pendingField = null; // Never issue a second command after cancellation, rejection or an exception.
            try
            {
                if (blocked || Time.unscaledTime >= request.Deadline || !FreeToWalk() || !StillEligible(request))
                { WalkNotice(FieldCancelled); return; }
                GameState.PlayerCharacter.ObjectClicked(request.Target);
                WalkNotice(L("field.sent", "Use order sent. Check the result in game."));
            }
            catch (Exception) { WalkNotice(FieldCancelled); }
        }

        private void ClearFieldTools(bool resetSession)
        {
            pendingField = null;
            manualZoom = null;
            nextRoutingCheck = 0;
            if (choiceAt != 0) { abandoned++; DropChoice(); }
            previousScrollFrame = -1;
            if (guardedPaths.Count != 0) UpdateRouting(true);
            if (!resetSession) return;
            guardMode = panEase = zoomEase = 0;
            samplingDialogue = filterScroll = avoidKnown = false;
            fieldSave = null;
            ResetSignals();
        }
    }
}
