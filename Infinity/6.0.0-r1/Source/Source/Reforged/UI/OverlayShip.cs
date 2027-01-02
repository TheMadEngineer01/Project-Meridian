using System;
using System.Collections.Generic;
using Game.GameData;
using UnityConsole.Reforged.Deadfire;
using UnityEngine;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private enum ShipControl
        {
            Heal, PreviousSailor, NextSailor, Train, TrainToCap, MaxSailor, MaxCrew,
            PreviousSupply, NextSupply, LessTen, Less, More, MoreTen, RepairShip, RefillSupplies,
            BoardingCheckpoint, BoardingRestore, BoardingHeal, BoardingRevive, BoardingCleanse, Undo, Apply, Cancel,
            MoraleLess, MoraleMore, ProvisionCrew, CrewTales, ResetCrewTraining, PreviousVessel, NextVessel, AcquireVessel,
            PreviousShipGear, NextShipGear, AddShipGear, RepairDuel, RefillDuel, CrewExperience, HealDuelCrew, DuelDamage, ReviewHealing, ManageGear, FleetProvisions
        }

        private static readonly ShipSupplyType[] ShipSupplies =
        {
            ShipSupplyType.Ammunition, ShipSupplyType.Medicine, ShipSupplyType.Repair
        };

        private static readonly HelpTopic[] ShipTopics =
        {
            new HelpTopic("ship.heal", "Heal Entire Crew", "Heal all injured living crew members, including reserves. Use the displayed preview to heal with one click while in port. At sea, confirm in the preview window."),
            new HelpTopic("ship.crew.previous", "Previous sailor", "Select the previous sailor from this ship's roster."),
            new HelpTopic("ship.crew.next", "Next sailor", "Select the next sailor from this ship's roster."),
            new HelpTopic("ship.crew.train", "Train to next rank", "Preview the Sailor Tales needed for the selected sailor's next rank in their assigned job."),
            new HelpTopic("ship.crew.trainmax", "Train to rank cap", "Preview training the selected sailor to their remaining native rank limit."),
            new HelpTopic("ship.crew.maxsailor", "Max All Jobs", "Preview maximum training in every working job for this sailor, beyond the usual shared rank limit."),
            new HelpTopic("ship.crew.maxcrew", "Max Entire Crew", "Preview maximum training in every working job for all your sailors, including reserves and unassigned sailors."),
            new HelpTopic("ship.supply.previous", "Previous supply", "Select the previous supply type."),
            new HelpTopic("ship.supply.next", "Next supply", "Select the next supply type."),
            new HelpTopic("ship.supply.less10", "Decrease capacity", "Preview lowering the capacity by up to ten units, while leaving room for supplies already aboard."),
            new HelpTopic("ship.supply.less", "Decrease capacity", "Preview lowering the capacity by one unit."),
            new HelpTopic("ship.supply.more", "Increase capacity", "Preview raising the capacity by one unit."),
            new HelpTopic("ship.supply.more10", "Increase capacity", "Preview raising the capacity by up to ten units."),
            new HelpTopic("ship.repair", "Repair Hull and Sails", "Preview restoring the hull and sails to full health without waiting for the ship's repair crew."),
            new HelpTopic("ship.refill", "Refill Supplies", "Preview filling ammunition, medicine, and repair supplies to their current capacities."),
            new HelpTopic("ship.boarding.checkpoint", "Save Pre-Boarding Checkpoint", "Create a separate native save while sailing safely, then select it in Deadfire's Load Game menu to return here."),
            new HelpTopic("ship.boarding.restore", "Restore Allies & Neutrals", "Preview reviving unconscious characters, clearing ordinary injuries and timed combat afflictions, and restoring hit points."),
            new HelpTopic("ship.boarding.heal", "Heal Wounded", "Preview restoring hit points to wounded allies and neutral characters in this boarding battle. Undo is available while their health still matches."),
            new HelpTopic("ship.boarding.revive", "Revive Fallen", "Preview reviving unconscious allies and neutral characters at one hit point."),
            new HelpTopic("ship.boarding.cleanse", "Clear Afflictions", "Preview clearing harmful combat afflictions from conscious allies and neutral characters."),
            new HelpTopic("ship.undo", "Undo last ship change", "Restore the last reversible ship change while the affected native state still matches."),
            new HelpTopic("ship.apply", "Apply", "Confirm the previewed change."),
            new HelpTopic("ship.cancel", "Cancel", "Discard the preview and return to the ship controls."),
            new HelpTopic("ship.morale.less", "Lower morale", "Preview reducing the active crew’s morale by up to ten points."),
            new HelpTopic("ship.morale.more", "Raise morale", "Preview raising the active crew’s morale by up to ten points."),
            new HelpTopic("ship.crew.provision", "Feed and Water Crew", "Preview clearing hunger and thirst for the active crew."),
            new HelpTopic("ship.crew.tales", "Add 10 Sailor Tales", "Preview ten more Sailor Tales and any resulting rank in the selected sailor’s assigned job."),
            new HelpTopic("ship.crew.reset", "Reset Training", "Restore the selected sailor’s starting job proficiencies and Sailor Tales."),
            new HelpTopic("ship.vessel.previous", "Previous hull", "Select the previous unowned shipyard vessel."),
            new HelpTopic("ship.vessel.next", "Next hull", "Select the next unowned shipyard vessel."),
            new HelpTopic("ship.vessel.acquire", "Acquire Ship", "Save a separate checkpoint and add the selected vessel to the fleet through Deadfire."),
            new HelpTopic("ship.gear.previous", "Previous equipment", "Select the previous ship equipment item."),
            new HelpTopic("ship.gear.next", "Next equipment", "Select the next ship equipment item."),
            new HelpTopic("ship.gear.add", "Add to Stash", "Add one item to the party stash and use Deadfire’s ship management screen to equip it."),
            new HelpTopic("ship.duel.repair", "Repair Hull and Sails", "Preview repairing your ship during the current duel decision."),
            new HelpTopic("ship.duel.refill", "Refill Ammunition", "Preview filling your available ammunition during the current duel decision."),
            new HelpTopic("ship.crew.experience", "Add 100 Crew XP", "Save a checkpoint before granting native crew experience. Deadfire can advance the sailor’s actor level."),
            new HelpTopic("ship.duel.crew", "Heal Injured Crew", "Heal living crew with an active injury during the current scripted duel decision."),
            new HelpTopic("ship.duel.damage", "Duel Damage Both Ships", "Change Deadfire’s damage protection for both ships in this scripted duel."),
            new HelpTopic("ship.review.crew", "Review crew healing", "Enable a confirmation in port for this session. At sea always requires confirmation."),
            new HelpTopic("ship.open.gear", "Ship management", "Close the Toolkit and open Deadfire’s native equipment window when available."),
            new HelpTopic("ship.open.fleet", "Fleet provisions", "Review replenishment rules, food and drink.")
        };

        private ShipControl? shipFocused, shipHovered;
        private readonly OverlayEdits shipEdits = new OverlayEdits();
        private string shipStatus, shipCrewUnavailable, shipSupplyUnavailable, shipTrainingUnavailable;
        private int shipSupplyIndex, shipStock, shipLimit;
        private int shipSailorIndex;
        private IReadOnlyList<DeadfireCrewTrainingRow> shipSailors = Array.Empty<DeadfireCrewTrainingRow>();
        private DeadfireCrewHealPreview crewHealPreview;
        private bool shipInPort;
        private Vector2 shipScroll;

        private HelpTopic ShipHelp
        {
            get
            {
                ShipControl? control = pointerHelp ? shipHovered : shipFocused;
                return control.HasValue ? ShipTopics[(int)control.Value] : null;
            }
        }

        private ShipSupplyType SelectedSupply => ShipSupplies[shipSupplyIndex];

        private string SelectedSupplyName => SelectedSupply == ShipSupplyType.Repair
            ? "Repair supplies"
            : SelectedSupply.ToString();

        private bool IsShipReady => snapshot != null && snapshot.State == DeadfirePartyState.Ready;
        private bool HasShipPreview => boardingCheckpointPreview || shipEdits.HasPreview;
        private DeadfireCrewTrainingRow SelectedSailor => shipSailorIndex < shipSailors.Count ? shipSailors[shipSailorIndex] : null;

        private void RefreshShip()
        {
            shipEdits.ClearStaleUndo();
            boardingFormation = null;
            if (!IsShipReady)
                return;
            if (DeadfireBoardingRecovery.TryRead(out boardingFormation))
                return;
            RefreshShipOperations();
            if (DeadfireShipDuel.IsActive)
                return;

            DeadfireCrewHealth.TryPreview(out crewHealPreview, out shipCrewUnavailable);
            shipInPort = DeadfireShipAccess.IsDockedInCurrentPort();
            DeadfireShipCapacity.TryRead(SelectedSupply, out shipStock, out shipLimit, out shipSupplyUnavailable);
            Guid selected = SelectedSailor?.Id ?? Guid.Empty;
            shipSailors = DeadfireCrewTraining.Read(out shipTrainingUnavailable);
            shipSailorIndex = Math.Min(shipSailorIndex, Math.Max(0, shipSailors.Count - 1));
            for (int index = 0; index < shipSailors.Count; index++)
            {
                if (shipSailors[index].Id != selected)
                    continue;
                shipSailorIndex = index;
                break;
            }
        }

        private void ExitShipControls()
        {
            shipFocused = null;
            shipHovered = null;
            shipEdits.Cancel();
            boardingCheckpointPreview = false;
            shipStatus = null;
            shipScroll = Vector2.zero;
        }

        private bool NavigateShip(OverlayNavigation direction)
        {
            if (!IsShipReady)
                return false;
            if (!shipFocused.HasValue)
            {
                if (direction != OverlayNavigation.Right)
                    return false;
                shipFocused = DeadfireShipDuel.IsActive ? ShipControl.RepairDuel :
                    boardingFormation != null ? ShipControl.BoardingRestore :
                    ShipControlEnabled(ShipControl.Heal) ? ShipControl.Heal : ShipControl.PreviousSupply;
                return true;
            }

            switch (direction)
            {
                case OverlayNavigation.Up:
                case OverlayNavigation.Down:
                case OverlayNavigation.Right:
                    int step = direction == OverlayNavigation.Up ? -1 : 1;
                    int initial = (int)shipFocused.Value;
                    for (int offset = 1; offset <= ShipTopics.Length; offset++)
                    {
                        var control = (ShipControl)((initial + step * offset + ShipTopics.Length) % ShipTopics.Length);
                        if (!ShipControlEnabled(control))
                            continue;
                        shipFocused = control;
                        break;
                    }
                    return true;
                case OverlayNavigation.Accept:
                    ActivateShip(shipFocused.Value);
                    return true;
                case OverlayNavigation.Back:
                case OverlayNavigation.Left:
                    if (HasShipPreview)
                        ActivateShip(ShipControl.Cancel);
                    else
                        shipFocused = null;
                    return true;
                default:
                    return false;
            }
        }

        private bool ShipControlEnabled(ShipControl control)
        {
            if (HasShipPreview)
                return control == ShipControl.Cancel || (control == ShipControl.Apply &&
                    (!boardingCheckpointPreview || DeadfireBoardingRecovery.CanCreateCheckpoint()));
            if (DeadfireShipDuel.IsActive)
                return IsDuelControlEnabled(control);
            if (boardingFormation != null)
            {
                switch (control)
                {
                    case ShipControl.BoardingRestore: return boardingFormation.NeedsRecovery > 0;
                    case ShipControl.BoardingHeal: return boardingFormation.Wounded > 0;
                    case ShipControl.BoardingRevive: return boardingFormation.Fallen > 0;
                    case ShipControl.BoardingCleanse: return boardingFormation.Afflicted > 0;
                    case ShipControl.Undo: return shipEdits.HasUndo;
                    default: return false;
                }
            }
            switch (control)
            {
                case ShipControl.ReviewHealing: return true;
                case ShipControl.ManageGear: return CanOpenShipGear();
                case ShipControl.FleetProvisions: return CanLeaveCaptain();
                case ShipControl.Heal: return crewHealPreview?.InjuredCrewCount > 0;
                case ShipControl.PreviousSailor:
                case ShipControl.NextSailor: return shipSailors.Count > 1;
                case ShipControl.Train:
                case ShipControl.TrainToCap: return SelectedSailor?.CanTrain == true;
                case ShipControl.MaxSailor: return SelectedSailor != null;
                case ShipControl.MaxCrew: return shipSailors.Count > 0;
                case ShipControl.PreviousSupply:
                case ShipControl.NextSupply: return true;
                case ShipControl.LessTen:
                case ShipControl.Less: return shipSupplyUnavailable == null && shipLimit > shipStock;
                case ShipControl.More:
                case ShipControl.MoreTen: return shipSupplyUnavailable == null && shipLimit < DeadfireShipCapacity.MaximumCapacity;
                case ShipControl.RepairShip:
                case ShipControl.RefillSupplies: return !snapshot.InCombat;
                case ShipControl.BoardingCheckpoint: return DeadfireBoardingRecovery.CanCreateCheckpoint();
                case ShipControl.Undo: return shipEdits.HasUndo;
                default: return IsShipOperationsControlEnabled(control);
            }
        }

        private void ActivateShip(ShipControl control)
        {
            if (!CheckShipIdentity() || !ShipControlEnabled(control))
                return;
            shipFocused = control;
            shipStatus = null;
            if (!HasShipPreview)
            {
                reviewedShip = CaptainVessel();
                reviewedShipScene = Game.GameState.NumSceneLoads;
                shipReadScroll = Vector2.zero;
            }
            switch (control)
            {
                case ShipControl.ReviewHealing:
                    reviewPortHealing = !reviewPortHealing;
                    break;
                case ShipControl.ManageGear:
                    if (CanOpenShipGear())
                    {
                        Close();
                        Game.UI.UIWindowManager.Instance.ShowWindow(typeof(Game.UI.UIShipManagementManager));
                    }
                    return;
                case ShipControl.FleetProvisions:
                    OpenFavorite("desk.Fleet");
                    return;
                case ShipControl.Heal:
                    if (!reviewPortHealing && shipInPort && DeadfireShipAccess.IsDockedInCurrentPort())
                        shipEdits.Commit((out UndoOverlayEdit undo, out string message) =>
                            ApplyCrewHeal(crewHealPreview, out undo, out message), out shipStatus);
                    else
                        PreviewCrewHeal();
                    break;
                case ShipControl.PreviousSailor:
                case ShipControl.NextSailor:
                    int crewStep = control == ShipControl.NextSailor ? 1 : -1;
                    shipSailorIndex = (shipSailorIndex + crewStep + shipSailors.Count) % shipSailors.Count;
                    break;
                case ShipControl.Train: PreviewCrewTraining(false); break;
                case ShipControl.TrainToCap: PreviewCrewTraining(true); break;
                case ShipControl.MaxSailor: PreviewCrewMaximum(false); break;
                case ShipControl.MaxCrew: PreviewCrewMaximum(true); break;
                case ShipControl.PreviousSupply:
                case ShipControl.NextSupply:
                    int step = control == ShipControl.NextSupply ? 1 : -1;
                    shipSupplyIndex = (shipSupplyIndex + step + ShipSupplies.Length) % ShipSupplies.Length;
                    break;
                case ShipControl.LessTen: PreviewSupplyCapacity(-10); break;
                case ShipControl.Less: PreviewSupplyCapacity(-1); break;
                case ShipControl.More: PreviewSupplyCapacity(1); break;
                case ShipControl.MoreTen: PreviewSupplyCapacity(10); break;
                case ShipControl.RepairShip: PreviewShipService(DeadfireShipService.Service.Repair); break;
                case ShipControl.RefillSupplies: PreviewShipService(DeadfireShipService.Service.Restock); break;
                case ShipControl.BoardingCheckpoint: PreviewBoardingCheckpoint(); break;
                case ShipControl.BoardingRestore: PreviewBoardingRecovery(DeadfireBoardingRecovery.Recovery.Restore); break;
                case ShipControl.BoardingHeal: PreviewBoardingRecovery(DeadfireBoardingRecovery.Recovery.Heal); break;
                case ShipControl.BoardingRevive: PreviewBoardingRecovery(DeadfireBoardingRecovery.Recovery.Revive); break;
                case ShipControl.BoardingCleanse: PreviewBoardingRecovery(DeadfireBoardingRecovery.Recovery.Cleanse); break;
                case ShipControl.Apply:
                    if (boardingCheckpointPreview)
                        SaveBoardingCheckpoint();
                    else
                        shipEdits.Apply(out shipStatus);
                    ClearShipPreview();
                    break;
                case ShipControl.Cancel:
                    ClearShipPreview();
                    break;
                case ShipControl.Undo:
                    shipEdits.Undo(out shipStatus);
                    break;
                default:
                    ActivateShipOperation(control);
                    break;
            }
            RefreshShip();
        }

        private void ClearShipPreview()
        {
            shipEdits.Cancel();
            boardingCheckpointPreview = false;
            shipFocused = DeadfireShipDuel.IsActive ? ShipControl.RepairDuel :
                boardingFormation != null ? ShipControl.BoardingRestore : ShipControl.PreviousSupply;
        }

        private void PreviewCrewHeal()
        {
            if (!DeadfireCrewHealth.TryPreview(out DeadfireCrewHealPreview preview, out shipStatus))
                return;
            if (preview.InjuryCount == 0)
            {
                shipStatus = "The crew is already healthy.";
                return;
            }
            shipEdits.Stage($"Heals {preview.InjuryCount} injuries across {preview.InjuredCrewCount} crew members. Undo restores their prior injuries.\n" + CrewReview(preview),
                (out UndoOverlayEdit undo, out string message) => ApplyCrewHeal(preview, out undo, out message));
            shipFocused = ShipControl.Apply;
        }

        private static bool ApplyCrewHeal(DeadfireCrewHealPreview preview, out UndoOverlayEdit restore, out string message)
        {
            restore = null;
            if (!DeadfireCrewHealth.TryApply(preview, out DeadfireCrewHealUndo undo, out message))
                return false;
            message = "Crew healed.";
            restore = (out string undoMessage) =>
            {
                if (!DeadfireCrewHealth.TryUndo(undo, out undoMessage))
                    return false;
                undoMessage = "Prior crew injuries restored.";
                return true;
            };
            return true;
        }

        private void PreviewCrewTraining(bool toCap)
        {
            DeadfireCrewTrainingRow sailor = SelectedSailor;
            if (!DeadfireCrewTraining.TryPreview(sailor.Id, toCap, out DeadfireCrewTraining.Preview preview, out shipStatus))
                return;

            shipEdits.Stage($"{sailor.Name} · {sailor.Job}\nSailor Tales {preview.CurrentTales} → {preview.ProposedTales}\nRank {preview.CurrentRank} → {preview.ProposedRank}" + CrewTrainingLimits(preview),
                (out UndoOverlayEdit restore, out string message) =>
                {
                    restore = null;
                    if (!DeadfireCrewTraining.TryApply(preview, out message))
                        return false;
                    message = $"{sailor.Name} reached {sailor.Job} rank {preview.ProposedRank}.";
                    restore = (out string undoMessage) =>
                    {
                        if (!DeadfireCrewTraining.TryUndo(preview, out undoMessage))
                            return false;
                        undoMessage = $"Restored {sailor.Name}'s prior rank and Sailor Tales.";
                        return true;
                    };
                    return true;
                });
            shipFocused = ShipControl.Apply;
        }

        private void PreviewSupplyCapacity(int step)
        {
            if (!DeadfireShipCapacity.TryRead(SelectedSupply, out int stock, out int maximum, out shipStatus))
                return;
            int proposal = (int)Math.Min(DeadfireShipCapacity.MaximumCapacity, Math.Max((long)stock, (long)maximum + step));
            if (!DeadfireShipCapacity.TryPreview(SelectedSupply, proposal, out DeadfireShipCapacityPreview preview, out shipStatus))
                return;

            string name = SelectedSupplyName;
            shipEdits.Stage($"{name} capacity {maximum:N0} → {proposal:N0}. {stock:N0} aboard. Undo restores the prior capacity.",
                (out UndoOverlayEdit restore, out string message) =>
            {
                restore = null;
                if (!DeadfireShipCapacity.TryApply(preview, out message))
                    return false;
                message = $"{name} capacity set to {proposal:N0}.";
                restore = (out string undoMessage) =>
                {
                    if (!DeadfireShipCapacity.TryUndo(out undoMessage))
                        return false;
                    undoMessage = $"{name} capacity restored.";
                    return true;
                };
                return true;
            });
            shipFocused = ShipControl.Apply;
        }

        private void PreviewCrewMaximum(bool wholeCrew)
        {
            DeadfireCrewTrainingRow sailor = SelectedSailor;
            Guid? target = wholeCrew ? null : (Guid?)sailor.Id;
            if (!DeadfireCrewTraining.TryPreviewMaximum(target, out DeadfireCrewTraining.MaximumPreview preview, out shipStatus))
                return;

            string name = wholeCrew ? $"{preview.Sailors} sailors" : sailor.Name;
            shipEdits.Stage($"{name}\nEvery working job reaches rank {preview.MaximumRank} or higher.\nSailor Tales reach at least {preview.TalesThreshold}. Undo restores the prior training." + CrewTrainingRoster(preview),
                (out UndoOverlayEdit restore, out string message) =>
                {
                    restore = null;
                    if (!DeadfireCrewTraining.TryApplyMaximum(preview, out message))
                        return false;
                    message = wholeCrew ? "Crew training maximized." : $"{sailor.Name}'s training maximized.";
                    restore = (out string undoMessage) =>
                    {
                        if (!DeadfireCrewTraining.TryUndoMaximum(preview, out undoMessage))
                            return false;
                        undoMessage = "Restored prior ranks and Sailor Tales.";
                        return true;
                    };
                    return true;
                });
            shipFocused = ShipControl.Apply;
        }

        private void PreviewShipService(DeadfireShipService.Service service)
        {
            if (!DeadfireShipService.TryPreview(service, out DeadfireShipService.Preview preview, out shipStatus))
                return;
            int[] oldValues = preview.Current;
            int[] newValues = preview.Maximum;
            bool repair = service == DeadfireShipService.Service.Repair;
            string description = repair
                ? $"Hull {oldValues[0]} → {newValues[0]}\nSails {oldValues[1]} → {newValues[1]}"
                : $"Ammunition {oldValues[0]} → {newValues[0]}\nMedicine {oldValues[1]} → {newValues[1]}\nRepair supplies {oldValues[2]} → {newValues[2]}";
            shipEdits.Stage(description, (out UndoOverlayEdit restore, out string message) =>
            {
                restore = null;
                if (!DeadfireShipService.TryApply(preview, out message))
                    return false;
                message = repair ? "Hull and sails repaired." : "Supplies refilled.";
                restore = (out string undoMessage) =>
                {
                    if (!DeadfireShipService.TryUndo(preview, out undoMessage))
                        return false;
                    undoMessage = repair ? "Restored prior hull and sail health." : "Restored prior supply quantities.";
                    return true;
                };
                return true;
            });
            shipFocused = ShipControl.Apply;
        }

        private void DrawShip(Rect area)
        {
            shipHovered = null;
            if (!IsShipReady)
            {
                GUI.Label(new Rect(area.x + 14f, area.y + 12f, area.width - 28f, 62f),
                    L("ship.load", "Load a game to manage your ship."), helpStyle);
                return;
            }

            bool showCheckpoint = boardingFormation == null && DeadfireBoardingRecovery.IsSailing();
            float statusRow = showCheckpoint ? 438f : 402f;
            bool duel = DeadfireShipDuel.IsActive;
            shipReviewButtons = Mathf.Clamp(area.height - 42f, 119f, 380f);
            float fleetHeight = helpStyle.CalcHeight(new GUIContent(fleetDetails ?? ""), area.width - 44f) + 12;
            float contentHeight = HasShipPreview ? shipReviewButtons + 38f : duel ? 280f : boardingFormation != null ? 255f : statusRow + 394f + fleetHeight;
            float width = area.width - (area.height < contentHeight ? 18f : 0f);
            RevealShipFocus(area.height);
            shipScroll = GUI.BeginScrollView(area, shipScroll, new Rect(0f, 0f, width, contentHeight));
            try
            {
                const float left = 12f;
                float bodyWidth = width - 2f * left;
                if (HasShipPreview)
                {
                    GUI.Label(new Rect(left, 8f, bodyWidth, 28f), L("ship.preview", "Preview ship change"), headingStyle);
                    DrawShipReview(left, bodyWidth, boardingCheckpointPreview ? BoardingCheckpointDescription : shipEdits.Description);
                    DrawShipButton(new Rect(left, shipReviewButtons, 92f, 29f), ShipControl.Apply, "Apply");
                    DrawShipButton(new Rect(left + 99f, shipReviewButtons, 92f, 29f), ShipControl.Cancel, "Cancel");
                    return;
                }

                if (boardingFormation != null)
                {
                    DrawBoardingRecovery(left, bodyWidth);
                    return;
                }
                if (duel)
                {
                    DrawShipDuel(left, bodyWidth);
                    return;
                }

                GUI.Label(new Rect(left, 5f, bodyWidth, 27f), L("ship.crew", "Crew management"), headingStyle);
                DrawShipButton(new Rect(left, 34f, (bodyWidth - 8f) / 2, 29f), ShipControl.Heal,
                    !reviewPortHealing && shipInPort ? "Heal crew now" : "Review crew healing");
                DrawShipButton(new Rect(left + (bodyWidth + 8f) / 2, 34f, (bodyWidth - 8f) / 2, 29f),
                    ShipControl.ReviewHealing, "Confirm in port · " + (reviewPortHealing ? "On" : "Off"));
                string crewInfo = shipCrewUnavailable ?? (crewHealPreview.InjuredCrewCount == 0
                    ? L("ship.injuries.none", "No injured crew members.")
                    : L("ship.injuries.count", "{0} injuries across {1} crew members", crewHealPreview.InjuryCount, crewHealPreview.InjuredCrewCount) +
                        (shipInPort ? " · " + L("ship.undo.available", "Undo available") : "."));
                GUI.Label(new Rect(left, 65f, bodyWidth, 23f), crewInfo, helpStyle);

                DrawCrewTraining(left, bodyWidth);

                GUI.Label(new Rect(left, 248f, bodyWidth, 27f), L("ship.capacity", "Supply capacity"), headingStyle);
                DrawShipButton(new Rect(left, 278f, 34f, 27f), ShipControl.PreviousSupply, "‹");
                DrawShipButton(new Rect(left + 39f, 278f, 34f, 27f), ShipControl.NextSupply, "›");
                GUI.Label(new Rect(left + 82f, 278f, bodyWidth - 82f, 27f), SelectedSupplyName, bodyStyle);
                string supplyInfo = shipSupplyUnavailable ?? L("ship.supply.count", "{0} aboard / {1} maximum",
                    shipStock.ToString("N0"), shipLimit.ToString("N0"));
                GUI.Label(new Rect(left, 306f, bodyWidth, 23f), supplyInfo, helpStyle);
                float stepWidth = Mathf.Min(65f, (bodyWidth - 18f) / 4f);
                DrawShipButton(new Rect(left, 332f, stepWidth, 27f), ShipControl.LessTen, "−10");
                DrawShipButton(new Rect(left + stepWidth + 6f, 332f, stepWidth, 27f), ShipControl.Less, "−1");
                DrawShipButton(new Rect(left + 2f * (stepWidth + 6f), 332f, stepWidth, 27f), ShipControl.More, "+1");
                DrawShipButton(new Rect(left + 3f * (stepWidth + 6f), 332f, stepWidth, 27f), ShipControl.MoreTen, "+10");
                float serviceWidth = Mathf.Min((bodyWidth - 8f) / 2f, 175f);
                DrawShipButton(new Rect(left, 367f, serviceWidth, 27f), ShipControl.RepairShip,
                    L("ship.repair", "Repair Hull and Sails"));
                DrawShipButton(new Rect(left + serviceWidth + 8f, 367f, serviceWidth, 27f), ShipControl.RefillSupplies,
                    L("ship.refill", "Refill Supplies"));
                if (showCheckpoint)
                    DrawShipButton(new Rect(left, 402f, Mathf.Min(226f, bodyWidth), 29f), ShipControl.BoardingCheckpoint, "Save Pre-Boarding Checkpoint");
                if (shipEdits.HasUndo)
                    DrawShipButton(new Rect(left, statusRow, 80f, 29f), ShipControl.Undo, "Undo");
                float statusX = shipEdits.HasUndo ? left + 90f : left;
                GUI.Label(new Rect(statusX, statusRow - 3f, width - statusX - left, 44f), shipStatus, helpStyle);
                DrawShipOperations(left, bodyWidth, statusRow + 51f);
                DrawShipButton(new Rect(left, statusRow + 324, (bodyWidth - 8) / 2, 30), ShipControl.ManageGear, "Ship management");
                DrawShipButton(new Rect(left + (bodyWidth + 8) / 2, statusRow + 324, (bodyWidth - 8) / 2, 30),
                    ShipControl.FleetProvisions, "Fleet provisions");
                GUI.Label(new Rect(left, statusRow + 363, bodyWidth, fleetHeight), fleetDetails, helpStyle);
            }
            finally { GUI.EndScrollView(); }
        }

        private void DrawCrewTraining(float left, float width)
        {
            GUI.Label(new Rect(left, 92f, width, 27f), L("ship.training", "Crew training"), headingStyle);
            DeadfireCrewTrainingRow sailor = SelectedSailor;
            if (sailor == null)
            {
                GUI.Label(new Rect(left, 124f, width, 46f),
                    shipTrainingUnavailable ?? L("ship.training.assign", "Assign a sailor to your ship to train them."), helpStyle);
                return;
            }

            DrawShipButton(new Rect(left, 122f, 34f, 27f), ShipControl.PreviousSailor, "‹");
            DrawShipButton(new Rect(left + 39f, 122f, 34f, 27f), ShipControl.NextSailor, "›");
            GUI.Label(new Rect(left + 82f, 122f, width - 82f, 27f), $"{sailor.Name} · {sailor.Job}", bodyStyle);
            GUI.Label(new Rect(left, 151f, width, 23f), L("ship.training.score", "{0} Sailor Tales · Job rank {1}", sailor.Tales, sailor.Rank), helpStyle);
            float buttonWidth = Mathf.Min(150f, (width - 8f) / 2f);
            DrawShipButton(new Rect(left, 176f, buttonWidth, 27f), ShipControl.Train, L("ship.training.next", "Next rank"));
            DrawShipButton(new Rect(left + buttonWidth + 8f, 176f, buttonWidth, 27f), ShipControl.TrainToCap,
                L("ship.training.cap", "Train to cap"));
            DrawShipButton(new Rect(left, 209f, buttonWidth, 27f), ShipControl.MaxSailor,
                L("ship.training.max-jobs", "Max All Jobs"));
            DrawShipButton(new Rect(left + buttonWidth + 8f, 209f, buttonWidth, 27f), ShipControl.MaxCrew,
                L("ship.training.max-crew", "Max Entire Crew"));
        }

        private void RevealShipFocus(float viewport)
        {
            if (pointerHelp || !shipFocused.HasValue)
                return;
            float row;
            switch (shipFocused.Value)
            {
                case ShipControl.Heal: row = 34f; break;
                case ShipControl.PreviousSailor:
                case ShipControl.NextSailor: row = 122f; break;
                case ShipControl.Train:
                case ShipControl.TrainToCap: row = 176f; break;
                case ShipControl.MaxSailor:
                case ShipControl.MaxCrew: row = 209f; break;
                case ShipControl.PreviousSupply:
                case ShipControl.NextSupply: row = 278f; break;
                case ShipControl.RepairShip:
                case ShipControl.RefillSupplies: row = 367f; break;
                case ShipControl.BoardingCheckpoint: row = 402f; break;
                case ShipControl.BoardingRestore: row = 62f; break;
                case ShipControl.BoardingHeal: row = 97f; break;
                case ShipControl.BoardingRevive: row = 132f; break;
                case ShipControl.BoardingCleanse: row = 167f; break;
                case ShipControl.Undo: row = DeadfireShipDuel.IsActive ? 209f :
                    boardingFormation != null ? 204f : DeadfireBoardingRecovery.IsSailing() ? 438f : 402f; break;
                case ShipControl.Apply:
                case ShipControl.Cancel: row = shipReviewButtons; break;
                case ShipControl.ReviewHealing: row = 34f; break;
                case ShipControl.ManageGear:
                case ShipControl.FleetProvisions: row = DeadfireBoardingRecovery.IsSailing() ? 762f : 726f; break;
                default: row = ShipOperationFocusRow(shipFocused.Value); break;
            }
            shipScroll.y = Mathf.Clamp(shipScroll.y, Mathf.Max(0f, row + 29f - viewport), row);
        }

        private void DrawShipButton(Rect rect, ShipControl control, string label)
        {
            bool over = rect.Contains(Event.current.mousePosition);
            if (over)
                shipHovered = control;
            bool active = ShipControlEnabled(control);
            Fill(rect, active && (over || (!pointerHelp && shipFocused == control)) ? Selection : Panel);
            bool previous = GUI.enabled;
            bool clicked;
            try
            {
                GUI.enabled = previous && active;
                clicked = GUI.Button(rect, new GUIContent(LocalAction(label, rect, buttonStyle), ShipTopics[(int)control].Description), buttonStyle);
            }
            finally { GUI.enabled = previous; }
            if (clicked)
                ActivateShip(control);
        }
    }
}
