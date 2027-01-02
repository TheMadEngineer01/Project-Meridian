using System;
using System.Linq;
using Game;
using Game.GameData;
using Game.UI;
using UnityConsole.Reforged.Deadfire;
using UnityEngine;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private ShipConfiguration reviewedShip, observedShip;
        private int reviewedShipScene;
        private bool reviewPortHealing = true;
        private string fleetDetails, fleetHeading, boardingReceipt;
        private float shipReviewButtons, shipDetailRefresh;
        private Guid boardingOwner;
        private Vector2 shipReadScroll;

        private static string SailorName(ShipCrewMember sailor) =>
            sailor == null ? "Unavailable" : sailor.GetName(sailor.GetGender());

        private static string CrewReview(DeadfireCrewHealPreview preview) =>
            preview == null ? "Injury roster unavailable." :
            "Living injured sailors across the fleet and reserves. Excludes the Watcher, dead or removed sailors and healthy crew.\n" +
            string.Join("\n", preview.Members.Select(m => m.Name + " · " + string.Join(", ", m.InjuryNames.ToArray())).ToArray());

        private static string CrewTrainingLimits(DeadfireCrewTraining.Preview preview)
        {
            int limit = GlobalShipSettingsGameData.Instance.GetMaxTraitLevel(preview.Before.Job);
            return "\nShared ranks " + preview.Before.Learned + " → " + preview.After.Learned + " / " + limit;
        }

        private static string CrewTrainingRoster(DeadfireCrewTraining.MaximumPreview preview)
        {
            return "\nOverride the shared training limit. Changes all working jobs, without granting crew XP.\n" +
                string.Join("\n", preview.Before.Select((m, i) =>
                    SailorName(m.Member) + " · " + m.Job + " rank " + m.Rank + " → " + preview.After[i].Rank +
                    " · Tales " + m.Tales + " → " + preview.After[i].Tales).ToArray());
        }

        private static string BoardingNames(DeadfireBoardingRecovery.Preview preview)
        {
            return string.Join("\n", preview.Targets.Select(actor =>
            {
                var stats = actor.Health.GetComponent<CharacterStats>();
                return (actor.Allied ? "Ally" : "Neutral") + " · " +
                    (stats == null ? actor.Health.name : stats.GetName(Gender.Neuter)) +
                    " · HP " + actor.Current.ToString("0.#") + "/" + actor.Maximum.ToString("0.#") +
                    " · afflictions " + actor.Afflictions.Length;
            }).ToArray());
        }

        private static ShipConfiguration CaptainVessel() =>
            GameState.IsMainThread && GameState.PlayerCharacter != null && !GameState.IsLoading
                ? ShipManager.Instance?.GetActivePlayerShip() : null;

        private bool CheckShipIdentity()
        {
            if (!HasShipPreview) return true;
            if (reviewedShip != null && ReferenceEquals(reviewedShip, CaptainVessel()) &&
                reviewedShipScene == GameState.NumSceneLoads) return true;
            ClearShipPreview();
            shipStatus = "The active ship or scene changed. Review a fresh proposal.";
            return false;
        }

        private static bool CanOpenShipGear() => !GameState.InCombat && !DeadfireTravel.IsBusy &&
            UIShipManagementManager.Instance != null && UIWindowManager.Instance != null &&
            UIShipManagementManager.Instance.CanShow();

        private void DrawShipContext(ref Rect area)
        {
            if (!IsShipReady) return;
            CheckShipIdentity();
            var ship = CaptainVessel();
            if (ship != observedShip || Time.unscaledTime >= shipDetailRefresh)
            {
                shipDetailRefresh = Time.unscaledTime + .5f;
                observedShip = ship;
                ReadCaptainShip();
                fleetHeading = "Ship unavailable";
                fleetDetails = "";
                if (ship != null && ship.IsPlayerShip)
                {
                    string condition = boardingFormation != null ? "Boarding" : DeadfireShipDuel.IsActive ? "Scripted duel" :
                        DeadfireShipAccess.IsDockedInCurrentPort() ? "In port" :
                        GameState.Instance.IsAtSea ? "At sea" : "Away from port";
                    fleetHeading = ship.ShipName + "  ·  " + condition + "  ·  Hull " + deckHull +
                        "%  ·  Sails " + deckSails + "%  ·  Active crew " + ship.GetActiveCrewCount();
                    if (boardingOwner == GameState.PlayerCharacter.SessionID && boardingReceipt != null)
                        fleetHeading += "\n" + boardingReceipt;
                    if (!DeadfireShipDuel.IsActive && boardingFormation == null)
                    {
                        string stock = !ReferenceEquals(provisionTarget, ship) ? "off" : repeatStock ? "repeat below half" : "once below half";
                        fleetDetails = "Fleet restocking " + stock + "  ·  " +
                            (crewMoraleAvailable ? "Morale " + crewMorale : "Morale unavailable") +
                            "\nRefill adds stock up to capacity. Capacity changes leave current stock aboard.\n" +
                            string.Join("  ·  ", ShipSupplies.Select(type =>
                                DeadfireShipCapacity.TryRead(type, out int count, out int limit, out _) ?
                                type + " " + count + "/" + limit : type + " unavailable").ToArray());
                        if (DeadfireCrewCondition.TryPreviewProvision(out var food, out _) || food?.Members != null)
                            fleetDetails += "\nDays without food / drink\n" + string.Join("  ·  ", food.Members.Select(m =>
                                SailorName(m.Native) + " " + m.Hungry + "/" + m.Thirsty).ToArray());
                        fleetDetails += "\nOwned ships · " + string.Join(", ", ShipManager.Instance.GetPlayerShips()
                            .Where(s => s != null && s.IsPlayerShip).Select(s => s.ShipName).ToArray()) +
                            "\nEligible additions in port · " + (availableVessels.Count == 0 ? "none available" :
                            string.Join(", ", availableVessels.Select(v => v.Name).ToArray())) +
                            "\n" + CrewReview(crewHealPreview);
                    }
                }
            }
            var height = Math.Min(area.height * .28f, helpStyle.CalcHeight(new GUIContent(fleetHeading), area.width) + 7);
            GUI.Label(new Rect(area.x, area.y, area.width, height), fleetHeading, helpStyle);
            area.yMin += height;
        }

        private void DrawShipReview(float left, float width, string text)
        {
            float h = shipReviewButtons - 41;
            float content = helpStyle.CalcHeight(new GUIContent(text), width - 20) + 9;
            shipReadScroll = GUI.BeginScrollView(new Rect(left, 37, width, h), shipReadScroll,
                new Rect(0, 0, width - 20, Math.Max(h, content)));
            try { GUI.Label(new Rect(0, 0, width - 20, content), text, helpStyle); }
            finally { GUI.EndScrollView(); }
        }
    }
}
