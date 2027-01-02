using UnityConsole.Reforged.Deadfire;
using UnityEngine;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private const string BoardingCheckpointLabel = "Reforged checkpoint before boarding";
        private const string BoardingCheckpointDescription = "Create a separate pre-boarding save.\nSelect it in Deadfire’s Load Game menu to return here when safe.";
        private DeadfireBoardingRecovery.Formation boardingFormation;
        private bool boardingCheckpointPreview;

        private void PreviewBoardingCheckpoint()
        {
            boardingCheckpointPreview = true;
            shipFocused = ShipControl.Apply;
        }

        private void SaveBoardingCheckpoint()
        {
            if (!DeadfireBoardingRecovery.CanCreateCheckpoint())
            {
                shipStatus = "Wait until your ship is sailing safely before saving a checkpoint.";
                return;
            }
            boardingOwner = Game.GameState.PlayerCharacter.SessionID;
            shipStatus = boardingReceipt = "Saving a pre-boarding checkpoint…";
            StartCoroutine(DeadfireTravel.CreateCheckpoint(BoardingCheckpointLabel, (checkpoint, error) =>
            {
                shipStatus = boardingReceipt = checkpoint == null ? error : "Pre-boarding checkpoint saved · " + checkpoint.Label + " · Load Game";
            }));
        }

        private void PreviewBoardingRecovery(DeadfireBoardingRecovery.Recovery operation)
        {
            if (!DeadfireBoardingRecovery.TryPreview(operation, out DeadfireBoardingRecovery.Preview preview, out shipStatus))
                return;

            string action;
            switch (operation)
            {
                case DeadfireBoardingRecovery.Recovery.Heal: action = "Restore full health to the wounded."; break;
                case DeadfireBoardingRecovery.Recovery.Revive: action = "Revive unconscious characters at one hit point."; break;
                case DeadfireBoardingRecovery.Recovery.Cleanse: action = "Clear harmful combat afflictions."; break;
                default: action = $"Restore full health and clear ordinary injuries and combat afflictions.\n{preview.WoundedCount} low HP, {preview.FallenCount} unconscious, {preview.AfflictedCount} afflicted, {preview.InjuredCount} injured"; break;
            }
            string scope = $"{preview.AllyCount} allied, {preview.NeutralCount} neutral";
            string confirmation = action + "\n" + scope;
            if (!preview.CanUndoHealth)
                confirmation += "\nLoad a pre-boarding save to reverse lasting battle effects.";
            shipEdits.Stage(confirmation + "\n" + BoardingNames(preview),
                (out UndoOverlayEdit undo, out string message) =>
                {
                    undo = null;
                    if (!DeadfireBoardingRecovery.TryApply(preview, out int recovered, out message))
                        return false;
                    boardingOwner = Game.GameState.PlayerCharacter.SessionID;
                    boardingReceipt = $"Last boarding action · {operation} · {recovered} of {preview.Targets.Length} recovered";
                    message = $"Recovered {recovered} {(recovered == 1 ? "character" : "characters")}.";
                    if (preview.CanUndoHealth)
                    {
                        undo = (out string undoMessage) =>
                        {
                            if (!DeadfireBoardingRecovery.TryUndoHeal(preview, out undoMessage))
                                return false;
                            undoMessage = "Restored the previous hit points.";
                            return true;
                        };
                    }
                    return true;
                });
            shipFocused = ShipControl.Apply;
        }

        private void DrawBoardingRecovery(float left, float width)
        {
            GUI.Label(new Rect(left, 6f, width, 25f), L("caption.boardingRecovery", "Boarding recovery"), headingStyle);
            GUI.Label(new Rect(left, 32f, width, 29f), L("caption.alliedAndNeutralCharacters", "Allied and neutral characters in this battle"), helpStyle);
            DrawShipButton(new Rect(left, 62f, 172f, 28f), ShipControl.BoardingRestore, "Restore Allies & Neutrals");
            GUI.Label(new Rect(left + 181f, 62f, width - 181f, 28f), $"{boardingFormation.NeedsRecovery} eligible", helpStyle);
            DrawShipButton(new Rect(left, 97f, 172f, 28f), ShipControl.BoardingHeal, "Heal Wounded");
            GUI.Label(new Rect(left + 181f, 97f, width - 181f, 28f), $"{boardingFormation.Wounded} wounded", helpStyle);
            DrawShipButton(new Rect(left, 132f, 172f, 28f), ShipControl.BoardingRevive, "Revive Fallen");
            GUI.Label(new Rect(left + 181f, 132f, width - 181f, 28f), $"{boardingFormation.Fallen} unconscious", helpStyle);
            DrawShipButton(new Rect(left, 167f, 172f, 28f), ShipControl.BoardingCleanse, "Clear Afflictions");
            GUI.Label(new Rect(left + 181f, 167f, width - 181f, 28f), $"{boardingFormation.Afflicted} afflicted", helpStyle);
            if (shipEdits.HasUndo)
                DrawShipButton(new Rect(left, 204f, 80f, 28f), ShipControl.Undo, "Undo");
            float shift = shipEdits.HasUndo ? 90f : 0f;
            GUI.Label(new Rect(left + shift, 204f, width - shift, 44f), shipStatus, helpStyle);
        }
    }
}
