using System;
using System.Collections.Generic;
using UnityConsole.Reforged.Deadfire;
using UnityEngine;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private enum TransferControl
        {
            Return, Previous, Next, ToStash, ToPersonal, Restore, Confirm, Cancel, OrderContainer, Sort, Compress, UndoOrder
        }
        private static readonly TransferControl[] TransferControls = (TransferControl[])Enum.GetValues(typeof(TransferControl));
        private IReadOnlyList<DeadfireInventory.PersonalInventory> transferInventories = Array.Empty<DeadfireInventory.PersonalInventory>();
        private bool inventoryTransferOpen, inventoryTransferRestore;
        private int transferIndex, transferAmount, transferPersonalQuantity;
        private string transferStatus;
        private DeadfireInventory.TransferPreview inventoryTransferPreview;
        private DeadfireInventory.OrderPreview inventoryOrderPreview;
        private DeadfireInventory.OrderPreview inventoryOrderUndo;
        private DeadfireTravelCheckpoint inventoryTransferCheckpoint;
        private bool orderStash = true;
        private Vector2 storageScroll;
        private TransferControl transferFocus;

        private DeadfireInventory.PersonalInventory TransferInventory =>
            transferInventories.Count == 0 ? null : transferInventories[transferIndex];
        private bool ConfirmingInventoryTransfer => inventoryTransferPreview != null ||
            inventoryOrderPreview != null || inventoryTransferRestore;

        private void OpenInventoryTransfer()
        {
            inventoryTransferOpen = true;
            transferFocus = TransferControl.Return;
            transferStatus = null;
            transferInventories = DeadfireInventory.ReadPersonalInventories();
            transferIndex = 0;
            TryGetInventoryAmount(out transferAmount);
            ReadPersonalQuantity();
        }

        private void ExitInventoryTransfer()
        {
            inventoryTransferOpen = false;
            inventoryTransferRestore = false;
            inventoryTransferPreview = null;
            inventoryOrderPreview = null;
            storageScroll = Vector2.zero;
        }

        private void ReadPersonalQuantity() =>
            transferPersonalQuantity = TransferInventory == null || selectedInventoryItem == Guid.Empty ? -1 :
                DeadfireInventory.GetPersonalQuantity(selectedInventoryItem, TransferInventory);

        private bool NavigateInventoryTransfer(OverlayNavigation direction)
        {
            switch (direction)
            {
                case OverlayNavigation.Back:
                case OverlayNavigation.Left:
                    ActivateInventoryTransfer(ConfirmingInventoryTransfer ? TransferControl.Cancel : TransferControl.Return);
                    break;
                case OverlayNavigation.Accept:
                    ActivateInventoryTransfer(transferFocus);
                    break;
                case OverlayNavigation.Up:
                case OverlayNavigation.Down:
                case OverlayNavigation.Right:
                    int step = direction == OverlayNavigation.Up ? -1 : 1;
                    int index = (int)transferFocus;
                    for (int offset = 1; offset <= TransferControls.Length; offset++)
                    {
                        var control = (TransferControl)((index + step * offset + TransferControls.Length) % TransferControls.Length);
                        if (!TransferControlEnabled(control))
                            continue;
                        transferFocus = control;
                        break;
                    }
                    break;
            }
            return true;
        }

        private bool TransferControlEnabled(TransferControl control)
        {
            if (ConfirmingInventoryTransfer)
                return control == TransferControl.Cancel || (control == TransferControl.Confirm && !DeadfireTravel.IsBusy);
            switch (control)
            {
                case TransferControl.Previous:
                case TransferControl.Next: return transferInventories.Count > 1;
                case TransferControl.ToStash: return CanTransfer && transferPersonalQuantity >= transferAmount;
                case TransferControl.ToPersonal: return CanTransfer && inventoryQuantity >= transferAmount;
                case TransferControl.Restore: return inventoryTransferCheckpoint != null && !DeadfireTravel.IsBusy;
                case TransferControl.OrderContainer: return TransferInventory != null;
                case TransferControl.Sort:
                case TransferControl.Compress: return (orderStash || TransferInventory != null) &&
                    !snapshot.InCombat && !DeadfireTravel.IsBusy;
                case TransferControl.UndoOrder: return inventoryOrderUndo != null &&
                    !snapshot.InCombat && !DeadfireTravel.IsBusy;
                case TransferControl.Confirm:
                case TransferControl.Cancel: return false;
                default: return true;
            }
        }

        private bool CanTransfer => transferAmount > 0 && TransferInventory != null &&
            selectedInventoryItem != Guid.Empty && !snapshot.InCombat && !DeadfireTravel.IsBusy;

        private void ActivateInventoryTransfer(TransferControl control)
        {
            if (!TransferControlEnabled(control))
                return;
            transferFocus = control;
            transferStatus = null;
            switch (control)
            {
                case TransferControl.Return:
                    ExitInventoryTransfer();
                    inventoryFocused = InventoryControl.Transfer;
                    break;
                case TransferControl.Previous:
                case TransferControl.Next:
                    int step = control == TransferControl.Next ? 1 : -1;
                    transferIndex = (transferIndex + step + transferInventories.Count) % transferInventories.Count;
                    ReadPersonalQuantity();
                    break;
                case TransferControl.ToStash:
                case TransferControl.ToPersonal:
                    if (DeadfireInventory.TryPreviewTransfer(selectedInventoryItem, TransferInventory,
                        control == TransferControl.ToStash, transferAmount, out inventoryTransferPreview, out transferStatus))
                        transferFocus = TransferControl.Confirm;
                    break;
                case TransferControl.Restore:
                    inventoryTransferRestore = true;
                    transferFocus = TransferControl.Confirm;
                    break;
                case TransferControl.OrderContainer:
                    orderStash = !orderStash;
                    break;
                case TransferControl.Sort:
                case TransferControl.Compress:
                    if (DeadfireInventory.TryPreviewOrder(orderStash ? null : TransferInventory, control == TransferControl.Compress,
                        out inventoryOrderPreview, out transferStatus))
                        transferFocus = TransferControl.Confirm;
                    break;
                case TransferControl.UndoOrder:
                    if (DeadfireInventory.TryUndoOrder(inventoryOrderUndo, out transferStatus))
                    {
                        inventoryOrderUndo = null;
                        transferStatus = "Previous inventory slots restored.";
                    }
                    break;
                case TransferControl.Confirm:
                    ConfirmInventoryTransfer();
                    break;
                case TransferControl.Cancel:
                    inventoryTransferRestore = false;
                    inventoryTransferPreview = null;
                    inventoryOrderPreview = null;
                    transferFocus = TransferControl.Return;
                    break;
            }
        }

        private void ConfirmInventoryTransfer()
        {
            transferFocus = TransferControl.Return;
            if (inventoryTransferRestore)
            {
                DeadfireTravelCheckpoint checkpoint = inventoryTransferCheckpoint;
                inventoryTransferRestore = false;
                transferStatus = "Restoring the inventory checkpoint…";
                StartCoroutine(DeadfireTravel.Restore(checkpoint, error =>
                {
                    transferStatus = error ?? "The previous save was restored.";
                    if (error == null)
                    {
                        inventoryTransferCheckpoint = null;
                        inventoryOrderUndo = null;
                    }
                    if (inventoryTransferOpen)
                    {
                        transferInventories = DeadfireInventory.ReadPersonalInventories();
                        transferIndex = 0;
                        RefreshInventoryQuantity();
                        ReadPersonalQuantity();
                    }
                }));
                return;
            }
            DeadfireInventory.TransferPreview change = inventoryTransferPreview;
            DeadfireInventory.OrderPreview reorder = inventoryOrderPreview;
            inventoryTransferPreview = null;
            inventoryOrderPreview = null;
            transferStatus = "Creating the native inventory checkpoint…";
            void Completed(DeadfireTravelCheckpoint checkpoint, string error)
            {
                if (checkpoint != null)
                    inventoryTransferCheckpoint = checkpoint;
                if (error == null)
                    inventoryOrderUndo = reorder;
                transferStatus = error ?? (reorder == null ? "Items moved." : "Inventory slots reordered.");
                if (inventoryTransferOpen)
                {
                    RefreshInventoryQuantity();
                    ReadPersonalQuantity();
                }
            }
            StartCoroutine(reorder == null ? DeadfireInventory.ApplyTransfer(change, Completed) :
                DeadfireInventory.ApplyOrder(reorder, Completed));
        }

        private void DrawInventoryTransfer(Rect area)
        {
            float x = area.x + 12f, y = area.y + 10f, width = area.width - 24f;
            if (ConfirmingInventoryTransfer)
            {
                string title = inventoryTransferRestore ? "Restore inventory checkpoint" : "Review inventory edit";
                string detail = inventoryTransferRestore
                    ? "Reload " + inventoryTransferCheckpoint.FileName + " and replace changes made since that save?"
                    : (inventoryOrderPreview?.Description ?? inventoryTransferPreview?.Description) +
                        " Reforged will create a native save first.";
                float height = Mathf.Max(50f, helpStyle.CalcHeight(new GUIContent(detail), width));
                GUI.Label(new Rect(x, y, width, 28f), title, headingStyle);
                GUI.Label(new Rect(x, y + 35f, width, height), detail, helpStyle);
                DrawTransferButton(new Rect(x, y + 44f + height, 89f, 26f), TransferControl.Confirm, "Confirm");
                DrawTransferButton(new Rect(x + 96f, y + 44f + height, 89f, 26f), TransferControl.Cancel, "Cancel");
                return;
            }

            const float contentHeight = 328f;
            if (!pointerHelp)
            {
                float focusY = TransferFocusRow();
                storageScroll.y = Mathf.Max(0f, Mathf.Clamp(storageScroll.y, focusY + 28f - area.height, focusY));
            }
            float contentWidth = area.width - (area.height < contentHeight ? 18f : 0f);
            width = contentWidth - 24f;
            storageScroll = GUI.BeginScrollView(area, storageScroll, new Rect(0f, 0f, contentWidth, contentHeight));
            try
            {
                x = 12f;
                DrawTransferButton(new Rect(x, 8f, 84f, 26f), TransferControl.Return, "Inventory");
                string itemName = selectedInventoryName == null ? "Select an item in Inventory" :
                    $"{selectedInventoryName} · Quantity {transferAmount}";
                GUI.Label(new Rect(x, 41f, width, 28f), itemName, headingStyle);
                DrawTransferButton(new Rect(x, 72f, 30f, 26f), TransferControl.Previous, "‹");
                DrawTransferButton(new Rect(x + 36f, 72f, 30f, 26f), TransferControl.Next, "›");
                GUI.Label(new Rect(x + 73f, 72f, width - 73f, 26f), TransferInventory?.Name ?? "No active inventories", bodyStyle);
                string personal = transferPersonalQuantity < 0 ? "—" : transferPersonalQuantity.ToString();
                string stash = inventoryQuantity < 0 ? "—" : inventoryQuantity.ToString();
                GUI.Label(new Rect(x, 104f, width, 24f), $"Party stash {stash} · Personal inventory {personal}", bodyStyle);
                float buttonWidth = (width - 8f) / 2f;
                DrawTransferButton(new Rect(x, 134f, buttonWidth, 26f), TransferControl.ToStash, "Move to stash");
                DrawTransferButton(new Rect(x + buttonWidth + 8f, 134f, buttonWidth, 26f), TransferControl.ToPersonal, "Move to member");
                DrawTransferButton(new Rect(x, 169f, width, 26f), TransferControl.OrderContainer,
                    orderStash ? "Order: party stash" : "Order: " + (TransferInventory?.Name ?? "personal inventory"));
                DrawTransferButton(new Rect(x, 200f, buttonWidth, 26f), TransferControl.Sort, "Sort items");
                DrawTransferButton(new Rect(x + buttonWidth + 8f, 200f, buttonWidth, 26f), TransferControl.Compress, "Compress slots");
                if (inventoryTransferCheckpoint != null)
                    DrawTransferButton(new Rect(x, 232f, 148f, 26f), TransferControl.Restore, "Restore checkpoint");
                if (inventoryOrderUndo != null)
                    DrawTransferButton(new Rect(x + 155f, 232f, 102f, 26f), TransferControl.UndoOrder, "Undo reorder");
                if (!string.IsNullOrEmpty(transferStatus))
                    GUI.Label(new Rect(x, 263f, width, 62f), transferStatus, helpStyle);
            }
            finally { GUI.EndScrollView(); }
        }

        private float TransferFocusRow()
        {
            switch (transferFocus)
            {
                case TransferControl.Previous:
                case TransferControl.Next: return 72f;
                case TransferControl.ToStash:
                case TransferControl.ToPersonal: return 134f;
                case TransferControl.OrderContainer: return 169f;
                case TransferControl.Sort:
                case TransferControl.Compress: return 200f;
                case TransferControl.Restore:
                case TransferControl.UndoOrder: return 232f;
                default: return 8f;
            }
        }

        private void DrawTransferButton(Rect rect, TransferControl control, string label)
        {
            bool enabled = TransferControlEnabled(control);
            bool over = rect.Contains(Event.current.mousePosition);
            Fill(rect, enabled && (over || (!pointerHelp && transferFocus == control)) ? Selection : Panel);
            bool previous = GUI.enabled;
            GUI.enabled = previous && enabled;
            try
            {
                if (GUI.Button(rect, LocalAction(label, rect, buttonStyle), buttonStyle))
                    ActivateInventoryTransfer(control);
            }
            finally { GUI.enabled = previous; }
        }
    }
}
