using System;
using System.Collections.Generic;
using UnityConsole.Reforged.Deadfire;
using UnityEngine;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private IReadOnlyList<DeadfireShipAcquisition.Choice> availableVessels = Array.Empty<DeadfireShipAcquisition.Choice>();
        private IReadOnlyList<DeadfireShipEquipment.Choice> availableShipGear = Array.Empty<DeadfireShipEquipment.Choice>();
        private int selectedVessel, selectedShipGear, crewMorale;
        private bool crewMoraleAvailable, supplyingCrew, acquiringVessel, grantingCrewExperience, duelDamageAvailable;
        private DeadfireShipDuel.Preview duelRepair, duelRefill;
        private DeadfireShipDuelInjuries.Preview duelCrew;

        private void RefreshShipOperations()
        {
            if (DeadfireShipDuel.IsActive)
            {
                DeadfireShipDuel.TryPreview(DeadfireShipDuel.Operation.Repair, out duelRepair, out _);
                DeadfireShipDuel.TryPreview(DeadfireShipDuel.Operation.Refill, out duelRefill, out _);
                DeadfireShipDuelInjuries.TryPreview(out duelCrew, out _);
                duelDamageAvailable = DeadfireShipDuel.TryPreviewProtection(out _, out _, out _);
                return;
            }
            duelRepair = null;
            duelRefill = null;
            duelCrew = null;
            duelDamageAvailable = false;
            crewMoraleAvailable = DeadfireCrewCondition.TryReadMorale(out crewMorale, out _);
            supplyingCrew = DeadfireCrewCondition.TryPreviewProvision(out _, out _);
            Guid vesselId = SelectedVessel?.Id ?? Guid.Empty;
            Guid gearId = SelectedShipGear?.Id ?? Guid.Empty;
            availableVessels = DeadfireShipAcquisition.Read();
            availableShipGear = DeadfireShipEquipment.Read();
            selectedVessel = FindShipSelection(availableVessels, vesselId, item => item.Id, selectedVessel);
            selectedShipGear = FindShipSelection(availableShipGear, gearId, item => item.Id, selectedShipGear);
        }

        private static int FindShipSelection<T>(IReadOnlyList<T> rows, Guid id, Func<T, Guid> readId, int fallback)
        {
            for (int index = 0; index < rows.Count; index++)
            {
                if (readId(rows[index]) == id)
                    return index;
            }
            return Math.Min(fallback, Math.Max(0, rows.Count - 1));
        }

        private DeadfireShipAcquisition.Choice SelectedVessel =>
            selectedVessel < availableVessels.Count ? availableVessels[selectedVessel] : null;

        private DeadfireShipEquipment.Choice SelectedShipGear =>
            selectedShipGear < availableShipGear.Count ? availableShipGear[selectedShipGear] : null;

        private bool IsDuelControlEnabled(ShipControl control)
        {
            switch (control)
            {
                case ShipControl.RepairDuel: return duelRepair != null;
                case ShipControl.RefillDuel: return duelRefill != null;
                case ShipControl.HealDuelCrew: return duelCrew != null;
                case ShipControl.DuelDamage: return duelDamageAvailable;
                case ShipControl.Undo: return shipEdits.HasUndo;
                default: return false;
            }
        }

        private bool IsShipOperationsControlEnabled(ShipControl control)
        {
            switch (control)
            {
                case ShipControl.MoraleLess: return crewMoraleAvailable && crewMorale > 1;
                case ShipControl.MoraleMore: return crewMoraleAvailable && crewMorale < 100;
                case ShipControl.ProvisionCrew: return supplyingCrew;
                case ShipControl.CrewTales:
                case ShipControl.ResetCrewTraining: return SelectedSailor != null;
                case ShipControl.CrewExperience: return !grantingCrewExperience && SelectedSailor != null && !DeadfireTravel.IsBusy;
                case ShipControl.PreviousVessel:
                case ShipControl.NextVessel: return !acquiringVessel && availableVessels.Count > 1;
                case ShipControl.AcquireVessel: return !acquiringVessel && SelectedVessel != null;
                case ShipControl.PreviousShipGear:
                case ShipControl.NextShipGear: return availableShipGear.Count > 1;
                case ShipControl.AddShipGear: return SelectedShipGear != null;
                default: return false;
            }
        }

        private void ActivateShipOperation(ShipControl control)
        {
            switch (control)
            {
                case ShipControl.MoraleLess: PreviewCrewCondition(-10); break;
                case ShipControl.MoraleMore: PreviewCrewCondition(10); break;
                case ShipControl.ProvisionCrew: PreviewCrewCondition(0); break;
                case ShipControl.CrewTales: PreviewTrainingExtra(false); break;
                case ShipControl.ResetCrewTraining: PreviewTrainingExtra(true); break;
                case ShipControl.CrewExperience: PreviewCrewExperience(); break;
                case ShipControl.PreviousVessel:
                case ShipControl.NextVessel:
                    selectedVessel = Cycle(selectedVessel, availableVessels.Count, control == ShipControl.NextVessel);
                    break;
                case ShipControl.AcquireVessel: PreviewAcquireShip(); break;
                case ShipControl.PreviousShipGear:
                case ShipControl.NextShipGear:
                    selectedShipGear = Cycle(selectedShipGear, availableShipGear.Count, control == ShipControl.NextShipGear);
                    break;
                case ShipControl.AddShipGear: PreviewAddShipGear(); break;
                case ShipControl.RepairDuel: PreviewDuel(DeadfireShipDuel.Operation.Repair); break;
                case ShipControl.RefillDuel: PreviewDuel(DeadfireShipDuel.Operation.Refill); break;
                case ShipControl.HealDuelCrew: PreviewDuelCrew(); break;
                case ShipControl.DuelDamage: PreviewDuelProtection(); break;
            }
        }

        private static int Cycle(int index, int count, bool forward) => (index + (forward ? 1 : -1) + count) % count;

        private void PreviewCrewCondition(int moraleChange)
        {
            DeadfireCrewCondition.Preview preview;
            bool available = moraleChange == 0
                ? DeadfireCrewCondition.TryPreviewProvision(out preview, out shipStatus)
                : DeadfireCrewCondition.TryPreviewMorale(moraleChange, out preview, out shipStatus);
            if (!available)
                return;

            string description = preview.IsMorale
                ? $"Crew morale {preview.BeforeMorale} → {preview.AfterMorale}."
                : $"Clear hunger and thirst for {preview.Affected} active crew members.";
            shipEdits.Stage(description, (out UndoOverlayEdit undo, out string message) =>
            {
                undo = null;
                if (!DeadfireCrewCondition.TryApply(preview, out message))
                    return false;
                undo = (out string error) => DeadfireCrewCondition.TryUndo(preview, out error);
                message = preview.IsMorale ? $"Crew morale is now {preview.AfterMorale}." : "Food and drink restored.";
                return true;
            });
            shipFocused = ShipControl.Apply;
        }

        private void PreviewTrainingExtra(bool reset)
        {
            DeadfireCrewTrainingRow sailor = SelectedSailor;
            if (sailor == null)
                return;
            DeadfireCrewTraining.Preview preview;
            bool available = reset
                ? DeadfireCrewTraining.TryPreviewReset(sailor.Id, out preview, out shipStatus)
                : DeadfireCrewTraining.TryPreviewTales(sailor.Id, 10, out preview, out shipStatus);
            if (!available)
                return;
            string description = reset ? $"Restore {sailor.Name}’s starting job proficiencies." : $"Award 10 Sailor Tales to {sailor.Name}.";
            description += $"\nSailor Tales {preview.CurrentTales} → {preview.ProposedTales} · assigned rank {preview.CurrentRank} → {preview.ProposedRank}" + CrewTrainingLimits(preview);
            shipEdits.Stage(description, (out UndoOverlayEdit undo, out string message) =>
            {
                undo = null;
                if (!DeadfireCrewTraining.TryApply(preview, out message))
                    return false;
                undo = (out string error) => DeadfireCrewTraining.TryUndo(preview, out error);
                message = $"{sailor.Name}’s training was updated.";
                return true;
            });
            shipFocused = ShipControl.Apply;
        }

        private void PreviewAcquireShip()
        {
            DeadfireShipAcquisition.Choice choice = SelectedVessel;
            if (choice == null || !DeadfireShipAcquisition.TryPreview(choice.Id, out DeadfireShipAcquisition.Preview preview, out shipStatus))
                return;

            shipEdits.Stage($"Add {preview.Name} to your fleet without paying. Keep your current ship active.\n" +
                "Reforged saves a checkpoint first. Acquisition can count toward Deadfire’s ship achievement.",
                (out UndoOverlayEdit undo, out string message) =>
                {
                    undo = null;
                    acquiringVessel = true;
                    StartCoroutine(DeadfireShipAcquisition.Acquire(preview, result =>
                    {
                        acquiringVessel = false;
                        shipStatus = result;
                        RefreshShip();
                    }));
                    message = "Saving a checkpoint before ship acquisition…";
                    return true;
                });
            shipFocused = ShipControl.Apply;
        }

        private void PreviewCrewExperience()
        {
            var sailor = SelectedSailor;
            if (sailor == null || !DeadfireCrewTraining.TryPreviewExperience(sailor.Id, 100,
                out DeadfireCrewTraining.ExperiencePreview preview, out shipStatus))
                return;
            shipEdits.Stage($"{sailor.Name}’s crew experience {preview.Current:N0} → {preview.Proposed:N0}.\n" +
                $"Crew level {preview.Original.Member.GetLevel()}. Checkpoint first. Actor level may advance. Job training is separate.",
                (out UndoOverlayEdit undo, out string message) =>
                {
                    undo = null;
                    grantingCrewExperience = true;
                    StartCoroutine(DeadfireCrewTraining.GrantExperience(preview, result =>
                    {
                        grantingCrewExperience = false;
                        shipStatus = result;
                        RefreshShip();
                    }));
                    message = "Saving a checkpoint before granting crew experience…";
                    return true;
                });
            shipFocused = ShipControl.Apply;
        }

        private void PreviewAddShipGear()
        {
            DeadfireShipEquipment.Choice choice = SelectedShipGear;
            if (choice == null || !DeadfireShipEquipment.TryPreview(choice.Id, out DeadfireShipEquipment.Preview preview, out shipStatus))
                return;
            shipEdits.Stage($"Add one {preview.Name} to the party stash. Equip it in Deadfire’s ship management screen.",
                (out UndoOverlayEdit undo, out string message) =>
                {
                    undo = null;
                    if (!DeadfireShipEquipment.TryApply(preview, out DeadfireShipEquipment.Undo added, out message))
                        return false;
                    undo = (out string error) => DeadfireShipEquipment.TryUndo(added, out error);
                    message = $"{preview.Name} added to the party stash.";
                    return true;
                });
            shipFocused = ShipControl.Apply;
        }

        private void PreviewDuel(DeadfireShipDuel.Operation operation)
        {
            if (!DeadfireShipDuel.TryPreview(operation, out DeadfireShipDuel.Preview preview, out shipStatus))
                return;
            string detail = operation == DeadfireShipDuel.Operation.Repair
                ? $"Hull {preview.Hull:0.#} → {preview.MaxHull} · sails {preview.Sails:0.#} → {preview.MaxSails}."
                : $"Duel ammunition and ship stock {preview.Ammo} → {preview.AmmoLimit}.";
            shipEdits.Stage(detail + "\nUndo is available while this duel decision remains unchanged.",
                (out UndoOverlayEdit undo, out string message) =>
                {
                    undo = null;
                    if (!DeadfireShipDuel.TryApply(preview, out message))
                        return false;
                    undo = (out string error) => DeadfireShipDuel.TryUndo(preview, out error);
                    message = "Updated the player ship in the current duel.";
                    return true;
                });
            shipFocused = ShipControl.Apply;
        }

        private void PreviewDuelCrew()
        {
            if (!DeadfireShipDuelInjuries.TryPreview(out DeadfireShipDuelInjuries.Preview preview, out shipStatus))
                return;
            shipEdits.Stage($"Heal {preview.InjuredSailors} living crew members and clear {preview.SevereInjuries} severe injuries.\n" +
                "Undo is available while the current duel decision remains unchanged.\n" +
                string.Join(", ", Array.ConvertAll(preview.Crew, m => SailorName(m.Member))),
                (out UndoOverlayEdit undo, out string message) =>
                {
                    undo = null;
                    if (!DeadfireShipDuelInjuries.TryApply(preview, out message))
                        return false;
                    undo = (out string error) => DeadfireShipDuelInjuries.TryUndo(preview, out error);
                    message = "Restored the injured crew in the current duel.";
                    return true;
                });
            shipFocused = ShipControl.Apply;
        }

        private void PreviewDuelProtection()
        {
            if (!DeadfireShipDuel.TryPreviewProtection(out DeadfireShipDuel.Preview preview, out bool enable, out shipStatus))
                return;
            string description = enable ? "Prevent damage to both ships and their crews in this scripted duel." :
                "Resume normal damage for both ships for the rest of this scripted duel.";
            shipEdits.Stage(description + "\nEarlier turns keep their results. Protection ends when the duel closes.",
                (out UndoOverlayEdit undo, out string message) =>
                {
                    undo = null;
                    if (!DeadfireShipDuel.TrySetProtection(preview, enable, true, out message))
                        return false;
                    undo = (out string error) => DeadfireShipDuel.TrySetProtection(preview, !enable, false, out error);
                    message = enable ? "Damage protection is active for both ships." : "Both ships take normal damage.";
                    return true;
                });
            shipFocused = ShipControl.Apply;
        }

        private void DrawShipOperations(float left, float width, float row)
        {
            GUI.Label(new Rect(left, row, width, 25f), L("caption.crewProvisionsAndMorale", "Crew provisions and morale"), headingStyle);
            DrawShipButton(new Rect(left, row + 27f, 42f, 26f), ShipControl.MoraleLess, "−10");
            DrawShipButton(new Rect(left + 47f, row + 27f, 42f, 26f), ShipControl.MoraleMore, "+10");
            GUI.Label(new Rect(left + 96f, row + 27f, 85f, 26f), crewMoraleAvailable ? $"{crewMorale} morale" : "Unavailable", bodyStyle);
            DrawShipButton(new Rect(left + 187f, row + 27f, Mathf.Max(0f, width - 187f), 26f), ShipControl.ProvisionCrew, "Feed and Water Crew");
            float split = (width - 7f) / 2f;
            DrawShipButton(new Rect(left, row + 61f, split, 26f), ShipControl.CrewTales, "Add 10 Sailor Tales");
            DrawShipButton(new Rect(left + split + 7f, row + 61f, split, 26f), ShipControl.ResetCrewTraining, "Reset Training");
            DrawShipButton(new Rect(left, row + 95f, split, 26f), ShipControl.CrewExperience, "Add 100 Crew XP");

            GUI.Label(new Rect(left, row + 130f, width, 25f), L("caption.shipyard", "Shipyard"), headingStyle);
            DrawShipSelector(left, width, row + 158f, ShipControl.PreviousVessel, ShipControl.NextVessel,
                SelectedVessel?.Name ?? "No unowned shipyard vessel in this port.", ShipControl.AcquireVessel, "Acquire Ship");
            GUI.Label(new Rect(left, row + 195f, width, 25f), L("caption.shipEquipment", "Ship equipment"), headingStyle);
            var item = SelectedShipGear;
            DrawShipSelector(left, width, row + 223f, ShipControl.PreviousShipGear, ShipControl.NextShipGear,
                item == null ? "No equipment available." : $"{item.Name} · {item.Type}", ShipControl.AddShipGear, "Add to Stash");
        }

        private void DrawShipSelector(float left, float width, float row, ShipControl previous,
            ShipControl next, string label, ShipControl action, string actionLabel)
        {
            DrawShipButton(new Rect(left, row, 29f, 26f), previous, "‹");
            DrawShipButton(new Rect(left + 33f, row, 29f, 26f), next, "›");
            float actionWidth = Mathf.Min(114f, width / 3f);
            GUI.Label(new Rect(left + 68f, row, width - actionWidth - 74f, 26f), label, bodyStyle);
            DrawShipButton(new Rect(left + width - actionWidth, row, actionWidth, 26f), action, actionLabel);
        }

        private void DrawShipDuel(float left, float width)
        {
            GUI.Label(new Rect(left, 6f, width, 25f), L("caption.scriptedShipDuel", "Scripted ship duel"), headingStyle);
            GUI.Label(new Rect(left, 36f, width, 40f), L("caption.changesAreAvailableBetween", "Changes are available between duel actions."), helpStyle);
            DrawShipButton(new Rect(left, 76f, Mathf.Min(170f, width), 27f), ShipControl.RepairDuel, "Repair Hull and Sails");
            DrawShipButton(new Rect(left, 109f, Mathf.Min(170f, width), 27f), ShipControl.RefillDuel, "Refill Ammunition");
            DrawShipButton(new Rect(left, 142f, Mathf.Min(170f, width), 27f), ShipControl.HealDuelCrew, "Heal Injured Crew");
            DrawShipButton(new Rect(left, 175f, Mathf.Min(247f, width), 27f), ShipControl.DuelDamage,
                DeadfireShipDuel.HasDamageProtection ? "Resume Damage to Both Ships" : "Prevent Damage to Both Ships");
            if (shipEdits.HasUndo)
                DrawShipButton(new Rect(left, 209f, 80f, 27f), ShipControl.Undo, "Undo");
            float offset = shipEdits.HasUndo ? 90f : 0f;
            GUI.Label(new Rect(left + offset, 209f, width - offset, 44f), shipStatus, helpStyle);
        }

        private static float ShipOperationFocusRow(ShipControl control)
        {
            float row = (DeadfireBoardingRecovery.IsSailing() ? 438f : 402f) + 51f;
            switch (control)
            {
                case ShipControl.MoraleLess:
                case ShipControl.MoraleMore:
                case ShipControl.ProvisionCrew: return row + 27f;
                case ShipControl.CrewTales:
                case ShipControl.ResetCrewTraining: return row + 61f;
                case ShipControl.CrewExperience: return row + 95f;
                case ShipControl.PreviousVessel:
                case ShipControl.NextVessel:
                case ShipControl.AcquireVessel: return row + 158f;
                case ShipControl.PreviousShipGear:
                case ShipControl.NextShipGear:
                case ShipControl.AddShipGear: return row + 223f;
                case ShipControl.RepairDuel: return 76f;
                case ShipControl.RefillDuel: return 109f;
                case ShipControl.HealDuelCrew: return 142f;
                case ShipControl.DuelDamage: return 175f;
                default: return 332f;
            }
        }
    }
}
