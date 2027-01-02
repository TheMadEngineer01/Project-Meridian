using System;
using System.Collections.Generic;
using System.Linq;
using Game;
using Game.GameData;
using UnityEngine;
using UnityConsole.Reforged.Deadfire;
using Policy = UnityConsole.Reforged.Deadfire.CaptainRules.Option;
using Rule = UnityConsole.Reforged.Deadfire.ToolkitProfile.Rule;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private IEnumerable<Policy> OrderedCaptainRules()
        {
            DeskLine("Combat  ·  Session rates replace profile rates for eligible party members.\n" +
                SessionComparison(Policy.FriendlyFire, Rule.FriendlyFire) + "\n" +
                SessionComparison(Policy.Recovery, Rule.Recovery));
            yield return Policy.Invulnerable;
            yield return Policy.Untargetable;
            yield return Policy.FriendlyFire;
            yield return Policy.Recovery;
            yield return Policy.DamageDealt;
            yield return Policy.DamageTaken;
            yield return Policy.HostileHP;
            yield return Policy.AttackSpeed;
            yield return Policy.Reload;
            yield return Policy.Casting;
            yield return Policy.PartyRoll;
            yield return Policy.EnemyRoll;
            yield return Policy.PartyBonus;
            yield return Policy.EnemyBonus;
            yield return Policy.PartyOutcome;
            yield return Policy.EnemyOutcome;
            DeskLine("Movement  ·  Local rates multiply the profile. Sneaking replaces walk or run.\n" +
                SessionComparison(Policy.Walk, Rule.Speed, true) + "\n" +
                SessionComparison(Policy.Run, Rule.Speed, true) + "\n" +
                SessionComparison(Policy.Sneak, Rule.Speed, true) + "\n" +
                SessionComparison(Policy.Suspicion, Rule.Suspicion));
            yield return Policy.Walk;
            yield return Policy.Run;
            yield return Policy.Sneak;
            yield return Policy.Suspicion;
            DeskLine("Progression  ·  Thresholds do not change XP earned. Profile XP awards " + ToolkitProfile.Current[Rule.Experience] + "%.");
            yield return Policy.LevelXP;
            DeskLine("Spell uses and summons");
            yield return Policy.SpellUses;
            yield return Policy.SummonDuration;
            DeskLine("Economy  ·  Close stores before changing prices.");
            yield return Policy.BuyRate;
            yield return Policy.SellRate;
            yield return Policy.Lodging;
            DeskLine("Consumables and supplies");
            yield return Policy.PreserveConsumable;
            yield return Policy.KeepCharges;
            yield return Policy.KeepFood;
            yield return Policy.KeepDrink;
            DeskLine("Tracking  ·  Eligibility carries across saves until disabled or exit.");
            yield return Policy.Eligibility;
        }

        private void WalkPreferences()
        {
            DeskLine("Walk choices follow each actor in this campaign, even when loading an earlier save. Forgetting a choice leaves the current pace alone.");
            if (!CaptainRules.Local || PartyManager.Instance == null) return;
            foreach (var member in PartyManager.Instance.GetActivePartyMembers())
            {
                if (member == null) continue;
                string key = WalkChoiceKey(member);
                if (key == null || !PlayerPrefs.HasKey(key)) continue;
                string label = "Forget walk choice  ·  " + CharacterStatsUtility.Name(member.gameObject);
                Row(label, () => AskDesk(label + "?", () =>
                {
                    if (!CaptainRules.Local || member == null || WalkChoiceKey(member) != key ||
                        !PartyManager.Instance.IsActivePartyMember(member)) return;
                    try { PlayerPrefs.DeleteKey(key); PlayerPrefs.Save(); notice = "Walk choice cleared."; }
                    catch (Exception) { notice = "Could not save the walk preference."; }
                }));
            }
        }

        private int pointDistance = 2;
        private FieldOrder[] reviewedOrders;

        private void FindFieldTargets()
        {
            reviewedOrders = null;
            notice = FieldCancelled;
            if (!CanOrder || pendingField != null) return;
            var actor = FieldActor();
            if (actor == null) return;
            walkTransitions = FindObjectsOfType<SceneTransition>();
            var orders = new List<FieldOrder>();
            foreach (var target in FindObjectsOfType<Usable>())
            {
                if (target == null || (actor.transform.position - target.transform.position).sqrMagnitude > 16f) continue;
                foreach (var kind in new[] {FieldAction.Disarm, FieldAction.Unlock, FieldAction.Inspect})
                {
                    if (!FieldEligible(kind, actor, target)) continue;
                    orders.Add(new FieldOrder { Session = explorationSession, Scene = explorationScene,
                        Action = kind, Actor = actor, Target = target, Origin = actor.transform.position,
                        Position = target.transform.position });
                }
            }
            reviewedOrders = orders.OrderBy(r => (r.Origin-r.Position).sqrMagnitude).ToArray();
            notice = reviewedOrders.Length == 0 ? "No eligible targets within four metres." : "";
        }

        private static string DescribeOrder(FieldOrder request)
        {
            return CharacterStatsUtility.Name(request.Actor.gameObject) + "  ·  " + request.Action +
                "  ·  " + request.Target.name + "  #" + request.Target.GetInstanceID() +
                "  ·  " + request.Position.ToString("F1") + "\n" +
                (request.Action == FieldAction.Inspect ? "Private container. " + FieldRisk :
                request.Action == FieldAction.Unlock ? "Unowned lock. No lockpicks required." :
                "Detected non-player trap. Mechanics check satisfied. Nearby hazards may remain.");
        }

        private void FieldTargets(bool ready)
        {
            Row("List eligible targets for the selected actor", FindFieldTargets, null, ready);
            if (!ready || reviewedOrders == null) return;
            foreach (var order in reviewedOrders)
            {
                if (order.Actor == null || order.Target == null || order.Actor != FieldActor()) continue;
                string label = DescribeOrder(order);
                Row(label, () =>
                {
                    if (!StillEligible(order)) { notice = FieldCancelled; reviewedOrders = null; return; }
                    AskDesk(label + "\nSave a checkpoint, close the Toolkit and send one use order? Movement and scripts can follow.",
                        () => { reviewedOrders = null; SaveField(order); });
                });
            }
        }

        private void ControllerPoints()
        {
            if (!DeadfireLocalTravel.CanMark()) return;
            DeskLine(GameState.Instance.CurrentMap.GetDisplayName() + "  ·  " + marks.Count + " / 8 marks" +
                "\nChoose a local destination with the D-pad. These previews never reveal fog or open the world map.");
            Row("Distance from Watcher  ·  " + pointDistance + " m", () => pointDistance = pointDistance % 8 + 2);
            Vector3 here = GameState.PlayerCharacter.transform.position;
            var camera = CameraControl.MainCamera;
            if (camera == null) return;
            var right = camera.transform.right;
            right.y = 0;
            if (right.sqrMagnitude < .01f) return;
            right.Normalize();
            var forward = Vector3.Cross(right, Vector3.up);
            var offsets = new[] { forward, right, -forward, -right };
            string[] labels = { "Up", "Right", "Down", "Left" };
            for (int n = 0; n < 4; n++)
            {
                Vector3 spot = here + offsets[n] * pointDistance;
                Row("Preview  ·  " + labels[n] + "  ·  " + spot.ToString("F1"), () =>
                {
                    if (!DeadfireLocalTravel.CanMark() ||
                        !Physics.Raycast(spot + Vector3.up, Vector3.down, out RaycastHit hit, 2f, LayerMask.GetMask("Walkable")))
                    {
                        notice = "No walkable point here.";
                        return;
                    }
                    PreviewPoint(hit.point);
                });
            }
        }
    }
}
