using System;
using System.Collections.Generic;
using System.Globalization;
using UnityConsole.Reforged.Deadfire;
using UnityEngine;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private enum InventoryControl
        {
            Search, Category, PreviousPage, NextPage, Item0, Item1, Item2, Item3, Item4, Item5, Item6, Item7,
            Less, Amount, More, LessThousand, LessHundred, MoreHundred, MoreThousand, Add, Remove,
            CopperAmount, AddCopper, RemoveCopper, Export, Undo, Apply, Cancel, Reputation, FreeRecipes, Transfer, Tools, Clear
        }

        private int InventoryPageSize = 3;
        private const float InventoryResultsTop = 73f;
        private const float InventoryRowStep = 29f;
        private float InventoryAmountTop => 193f + CaptainExtraRows;
        private float InventoryBulkTop => 219f + CaptainExtraRows;
        private float InventoryActionsTop => 250f + CaptainExtraRows;
        private const string InventorySearchField = "Reforged.Inventory.Search";
        private const string InventoryAmountField = "Reforged.Inventory.Amount";
        private static readonly InventoryControl[] InventoryControls =
            (InventoryControl[])Enum.GetValues(typeof(InventoryControl));
        private static readonly DeadfireInventoryCategory[] InventoryCategories =
            (DeadfireInventoryCategory[])Enum.GetValues(typeof(DeadfireInventoryCategory));
        private static readonly InventoryControl[] BulkQuantityControls = {
            InventoryControl.LessThousand, InventoryControl.LessHundred,
            InventoryControl.MoreHundred, InventoryControl.MoreThousand
        };
        private static readonly HelpTopic InventorySearchHelp = new HelpTopic("inventory.search", "Find an item",
            "Search by item name or internal ID. Clear the search box to browse the catalog.");
        private static readonly HelpTopic InventoryCategoryHelp = new HelpTopic("inventory.category", "Item classification",
            "Filter the results to a category. The text search still applies.");
        private static readonly HelpTopic InventoryPageHelp = new HelpTopic("inventory.page", "Browse results",
            "Change the displayed page of matching items.");
        private static readonly HelpTopic InventoryItemHelp = new HelpTopic("inventory.item", "Select an item",
            "Select an item to show how many the party has in its stash.");
        private static readonly HelpTopic InventoryAmountHelp = new HelpTopic("inventory.amount", "Quantity",
            "Type an amount or adjust it by 1, 100, or 1,000. Choose Add or Remove to apply it to the stash.");
        private static readonly HelpTopic InventoryAddHelp = new HelpTopic("inventory.add", "Add to stash",
            "Adds to the party stash, up to " + DeadfireInventory.MaximumQuantityAfterAdd.ToString("N0", CultureInfo.CurrentCulture) +
            " per item. Save in Deadfire to keep your inventory changes.");
        private static readonly HelpTopic InventoryRemoveHelp = new HelpTopic("inventory.withdraw", "Remove from stash",
            "Removes the requested quantity from the party stash. If there are too few, the stash stays as it was.");
        private static readonly HelpTopic EquipmentAddHelp = new HelpTopic("inventory.add", "Add to stash",
            "Adds up to " + DeadfireInventory.MaximumEquipmentPerAdd +
            " individual pieces of ordinary gear at a time. Save in Deadfire to keep them.");
        private static readonly HelpTopic EquipmentRemoveHelp = new HelpTopic("inventory.remove", "Remove from stash",
            "Removes ordinary, unmodified copies from the party stash. Equipped and modified gear are protected.");
        private static readonly HelpTopic InventoryUndoHelp = new HelpTopic("inventory.undo", "Undo inventory action",
            "Reverse the last action if the affected items, balance, or exported file still match the result.");
        private static readonly HelpTopic InventoryCopperHelp = new HelpTopic("inventory.copper", "Party copper",
            "The copper field is independent of item quantities. Review the final balance before applying.");
        private static readonly HelpTopic InventoryExportHelp = new HelpTopic("inventory.export", "Export item template",
            "Export the shipped definition of the selected template. Deadfire reads the resulting override bundle on startup.");
        private static readonly HelpTopic InventoryApplyHelp = new HelpTopic("inventory.apply", "Apply inventory action",
            "Apply the change shown in the preview.");
        private static readonly HelpTopic InventoryCancelHelp = new HelpTopic("inventory.cancel", "Cancel inventory action",
            "Discard the preview and return to the inventory controls.");
        private static readonly HelpTopic InventoryReputationHelp = new HelpTopic("inventory.reputation", "Reputation",
            "View the Watcher's dispositions, faction scores, and directed relationships between active companions.");
        private static readonly HelpTopic InventoryRecipesHelp = new HelpTopic("inventory.recipes", "Free recipes",
            "Use Deadfire's free recipe mode for this game process. It skips costs, skill checks, and creation conditions after the game checks recipe visibility and item compatibility.");
        private static readonly HelpTopic InventoryTransferHelp = new HelpTopic("inventory.transfer", "Storage tools",
            "Move ordinary items between the party stash and an active member. Sort or close empty slot gaps in either inventory.");

        private readonly OverlayEdits inventoryEdits = new OverlayEdits();
        private IReadOnlyList<DeadfireInventoryItem> inventoryResults = Array.Empty<DeadfireInventoryItem>();
        private string inventoryQuery = string.Empty, inventoryAmount = "1", inventoryStatus, selectedInventoryName;
        private string inventoryEditor, nextInventoryEditor;
        private Guid selectedInventoryItem;
        private int inventoryQuantity = -1, copperBalance = -1, inventoryPage;
        private Vector2 inventoryScroll;
        private InventoryControl? inventoryFocused, inventoryHovered;
        private DeadfireInventoryCategory inventoryCategory, pendingInventoryCategory, selectedInventoryCategory;
        private bool inventoryCategoryOpen;
        private int seenCatalogVersion;
        private static readonly HelpTopic InventoryToolsHelp = new HelpTopic("inventory.workbench", "Item tools",
            "Review item IDs and sources, choose recipients, add sets or recover encounter loot. Applying a batch requires a checkpoint.");

        private HelpTopic InventoryHelp
        {
            get
            {
                if (itemToolsOpen) return InventoryToolsHelp;
                if (inventoryReputationOpen)
                    return ReputationHelp;
                if (inventoryTransferOpen)
                    return InventoryTransferHelp;
                if (inventoryCategoryOpen)
                    return InventoryCategoryHelp;
                switch (pointerHelp ? inventoryHovered ?? inventoryFocused : inventoryFocused)
                {
                    case InventoryControl.Tools: return InventoryToolsHelp;
                    case InventoryControl.Clear:
                    case InventoryControl.Search: return InventorySearchHelp;
                    case InventoryControl.Category: return InventoryCategoryHelp;
                    case InventoryControl.PreviousPage:
                    case InventoryControl.NextPage: return InventoryPageHelp;
                    case InventoryControl.Item0:
                    case InventoryControl.Item1:
                    case InventoryControl.Item2:
                case InventoryControl.Item3:
                case InventoryControl.Item4:
                case InventoryControl.Item5:
                case InventoryControl.Item6:
                case InventoryControl.Item7: return CaptainItemHelp();
                    case InventoryControl.Amount:
                    case InventoryControl.Less:
                    case InventoryControl.More:
                    case InventoryControl.LessThousand:
                    case InventoryControl.LessHundred:
                    case InventoryControl.MoreHundred:
                    case InventoryControl.MoreThousand: return InventoryAmountHelp;
                    case InventoryControl.Add: return EquipmentSelected ? EquipmentAddHelp : InventoryAddHelp;
                    case InventoryControl.Remove: return EquipmentSelected ? EquipmentRemoveHelp : InventoryRemoveHelp;
                    case InventoryControl.AddCopper:
                    case InventoryControl.RemoveCopper: return InventoryCopperHelp;
                    case InventoryControl.CopperAmount: return InventoryCopperHelp;
                    case InventoryControl.Export: return InventoryExportHelp;
                    case InventoryControl.Undo: return InventoryUndoHelp;
                    case InventoryControl.Apply: return InventoryApplyHelp;
                    case InventoryControl.Cancel: return InventoryCancelHelp;
                    case InventoryControl.Reputation: return InventoryReputationHelp;
                    case InventoryControl.FreeRecipes: return InventoryRecipesHelp;
                    case InventoryControl.Transfer: return InventoryTransferHelp;
                    default: return null;
                }
            }
        }

        private bool IsInventoryReady => snapshot != null && snapshot.State == DeadfirePartyState.Ready;
        private bool EquipmentSelected => selectedInventoryCategory == DeadfireInventoryCategory.Weapons ||
            selectedInventoryCategory == DeadfireInventoryCategory.Armor;
        private int InventoryPageCount => Math.Max(1, (inventoryResults.Count + InventoryPageSize - 1) / InventoryPageSize);

        private void ResetInventorySelection()
        {
            ExitInventoryControls();
            inventoryResults = Array.Empty<DeadfireInventoryItem>();
            inventoryAmount = "1";
            captainCopper = "1";
            inventoryQuantity = -1;
            copperBalance = -1;
            selectedInventoryItem = Guid.Empty;
            selectedInventoryName = null;
            selectedInventoryCategory = DeadfireInventoryCategory.All;
            inventoryStatus = null;
        }

        private void ExitInventoryControls()
        {
            CloseItemTools();
            ExitReputation();
            ExitInventoryTransfer();
            inventoryEdits.Cancel();
            inventoryFocused = null;
            inventoryHovered = null;
            inventoryCategoryOpen = false;
            ClearInventoryEditor();
        }

        private void ClearInventoryEditor()
        {
            if (inventoryEditor != null || nextInventoryEditor != null)
                nextInventoryEditor = string.Empty;
            inventoryEditor = null;
        }

        private void UpdateInventoryEditorFocus(bool fieldsDrawn)
        {
            string current = GUI.GetNameOfFocusedControl();
            if (nextInventoryEditor != null)
            {
                if (nextInventoryEditor.Length != 0 && fieldsDrawn)
                    GUI.FocusControl(nextInventoryEditor);
                else if (nextInventoryEditor.Length == 0 && IsInventoryEditor(current))
                    GUIUtility.keyboardControl = 0;
                if (IsOpen || IsInventoryEditor(current))
                    nextInventoryEditor = null;
                current = GUI.GetNameOfFocusedControl();
            }
            inventoryEditor = fieldsDrawn && IsInventoryEditor(current) ? current : null;
        }

        private static bool IsInventoryEditor(string controlName) =>
            controlName == CaptainCopperField || controlName == InventorySearchField || controlName == InventoryAmountField;

        private static string InventoryFieldName(InventoryControl control) =>
            control == InventoryControl.Search ? InventorySearchField : control == InventoryControl.CopperAmount ? CaptainCopperField : InventoryAmountField;

        private void RefreshInventory()
        {
            inventoryResults = IsInventoryReady
                ? DeadfireInventory.Search(inventoryQuery, int.MaxValue, inventoryCategory)
                : Array.Empty<DeadfireInventoryItem>();
            seenCatalogVersion = DeadfireInventory.CatalogVersion;
            inventoryPage = Math.Min(inventoryPage, InventoryPageCount - 1);
            RefreshInventoryQuantity();
        }

        private void RefreshInventoryQuantity()
        {
            inventoryQuantity = IsInventoryReady && selectedInventoryItem != Guid.Empty
                ? DeadfireInventory.GetQuantity(selectedInventoryItem)
                : -1;
            copperBalance = IsInventoryReady ? DeadfireWallet.ReadBalance() : -1;
        }

        internal void OpenCatalogSearch(string query)
        {
            ExitInventoryControls();
            inventoryCategory = DeadfireInventoryCategory.All;
            inventoryQuery = (query ?? string.Empty).Trim();
            ResetInventoryResults();
            inventoryFocused = InventoryControl.Search;
        }

        private void SetInventoryQuery(string value)
        {
            if (value == inventoryQuery)
                return;
            inventoryQuery = value;
            ResetInventoryResults();
        }

        private void ResetInventoryResults()
        {
            inventoryPage = 0;
            inventoryScroll = Vector2.zero;
            inventoryStatus = null;
            selectedInventoryItem = Guid.Empty;
            selectedInventoryName = null;
            selectedInventoryCategory = DeadfireInventoryCategory.All;
            RefreshInventory();
        }

        private void SetInventoryAmount(string value)
        {
            if (value == inventoryAmount || value.Length > 10)
                return;
            foreach (char digit in value)
                if (digit < '0' || digit > '9')
                    return;
            inventoryAmount = value;
            inventoryStatus = null;
        }

        private bool TryGetInventoryAmount(out int amount) =>
            int.TryParse(inventoryAmount, NumberStyles.None, CultureInfo.InvariantCulture, out amount) && amount > 0;

        private bool NavigateInventory(OverlayNavigation direction)
        {
            if (!IsInventoryReady)
                return false;
            if (itemToolsOpen) return NavigateItemTools(direction);
            if (inventoryReputationOpen)
                return NavigateReputation(direction);
            if (inventoryTransferOpen)
                return NavigateInventoryTransfer(direction);
            if (inventoryEdits.HasPreview)
            {
                switch (direction)
                {
                    case OverlayNavigation.Accept: ActivateInventory(inventoryFocused ?? InventoryControl.Apply); break;
                    case OverlayNavigation.Back: ActivateInventory(InventoryControl.Cancel); break;
                    case OverlayNavigation.Left:
                    case OverlayNavigation.Right:
                    case OverlayNavigation.Up:
                    case OverlayNavigation.Down:
                        inventoryFocused = inventoryFocused == InventoryControl.Apply ? InventoryControl.Cancel : InventoryControl.Apply;
                        break;
                }
                return true;
            }
            if (inventoryCategoryOpen)
            {
                NavigateInventoryCategory(direction);
                return true;
            }
            if (inventoryEditor != null)
            {
                if (direction == OverlayNavigation.Back || direction == OverlayNavigation.Accept)
                    ClearInventoryEditor();
                return true;
            }
            if (!inventoryFocused.HasValue)
            {
                if (direction != OverlayNavigation.Right)
                    return false;
                inventoryFocused = inventoryResults.Count > 0 ? InventoryControl.Item0 : InventoryControl.Search;
                return true;
            }

            switch (direction)
            {
                case OverlayNavigation.Up:
                case OverlayNavigation.Down:
                    int step = direction == OverlayNavigation.Up ? -1 : 1;
                    int index = (int)inventoryFocused.Value;
                    do
                    {
                        index = (index + step + InventoryControls.Length) % InventoryControls.Length;
                    }
                    while (!IsInventoryControlAvailable(InventoryControls[index]));
                    inventoryFocused = InventoryControls[index];
                    break;
                case OverlayNavigation.Accept:
                    ActivateInventory(inventoryFocused.Value);
                    break;
                case OverlayNavigation.NextCategory:
                    ActivateInventory(InventoryControl.NextPage);
                    break;
                case OverlayNavigation.PreviousCategory:
                    ActivateInventory(InventoryControl.PreviousPage);
                    break;
                case OverlayNavigation.Left:
                    ExitInventoryControls();
                    break;
                case OverlayNavigation.Back:
                    Close();
                    break;
            }
            return true;
        }

        private bool InventoryUsesTextNavigation(KeyCode key) =>
            (inventoryEditor != null || reputationEditing) && (key == KeyCode.LeftArrow || key == KeyCode.RightArrow);

        private bool IsInventoryControlAvailable(InventoryControl control)
        {
            if (inventoryEdits.HasPreview)
                return control == InventoryControl.Apply || control == InventoryControl.Cancel;
            if (inventoryCategoryOpen)
                return control == InventoryControl.Category;

            int step = InventoryQuantityStep(control);
            if (step != 0)
            {
                int amount = TryGetInventoryAmount(out int current) ? current : 0;
                return step > 0 ? amount < int.MaxValue : amount > 1;
            }

            switch (control)
            {
                case InventoryControl.PreviousPage: return inventoryPage > 0;
                case InventoryControl.NextPage: return inventoryPage + 1 < InventoryPageCount;
                case InventoryControl.Item0:
                case InventoryControl.Item1:
                case InventoryControl.Item2:
                case InventoryControl.Item3:
                case InventoryControl.Item4:
                case InventoryControl.Item5:
                case InventoryControl.Item6:
                case InventoryControl.Item7:
                    return (int)control - (int)InventoryControl.Item0 < InventoryPageSize &&
                        InventoryItemIndex(control) < inventoryResults.Count;
                case InventoryControl.Add:
                case InventoryControl.Remove:
                    return inventoryQuantity >= 0 && TryGetInventoryAmount(out _) && !snapshot.InCombat &&
                        DeadfireInventory.Entry(selectedInventoryItem)?.CanCopy == true;
                case InventoryControl.AddCopper:
                case InventoryControl.RemoveCopper: return copperBalance >= 0 && CaptainCopper(out _);
                case InventoryControl.Export: return selectedInventoryItem != Guid.Empty && !snapshot.InCombat;
                case InventoryControl.Transfer: return !snapshot.InCombat;
                case InventoryControl.Undo: return inventoryEdits.HasUndo && !snapshot.InCombat;
                case InventoryControl.Apply:
                case InventoryControl.Cancel: return false;
                default:
                    return true;
            }
        }

        private int InventoryItemIndex(InventoryControl control) =>
            inventoryPage * InventoryPageSize + (int)control - (int)InventoryControl.Item0;

        private static int InventoryQuantityStep(InventoryControl control)
        {
            switch (control)
            {
                case InventoryControl.Less: return -1;
                case InventoryControl.More: return 1;
                case InventoryControl.LessHundred: return -100;
                case InventoryControl.MoreHundred: return 100;
                case InventoryControl.LessThousand: return -1000;
                case InventoryControl.MoreThousand: return 1000;
                default: return 0;
            }
        }

        private void NavigateInventoryCategory(OverlayNavigation direction)
        {
            switch (direction)
            {
                case OverlayNavigation.Up:
                case OverlayNavigation.Down:
                    int step = direction == OverlayNavigation.Up ? -1 : 1;
                    int index = ((int)pendingInventoryCategory + step + InventoryCategories.Length) % InventoryCategories.Length;
                    pendingInventoryCategory = InventoryCategories[index];
                    break;
                case OverlayNavigation.Accept:
                    ChooseInventoryCategory(pendingInventoryCategory);
                    break;
                case OverlayNavigation.Back:
                case OverlayNavigation.Left:
                    inventoryCategoryOpen = false;
                    break;
            }
        }

        private void ChooseInventoryCategory(DeadfireInventoryCategory category)
        {
            inventoryCategoryOpen = false;
            if (inventoryCategory == category)
                return;
            inventoryCategory = category;
            ResetInventoryResults();
        }

        private void ActivateInventory(InventoryControl control)
        {
            if (!IsOpen || section != Control.Inventory || !IsInventoryReady || !IsInventoryControlAvailable(control))
                return;
            inventoryFocused = control;
            ClearInventoryEditor();
            int step = InventoryQuantityStep(control);
            if (step != 0)
            {
                int current = TryGetInventoryAmount(out int amount) ? amount : 0;
                long changed = Math.Max(1L, Math.Min(int.MaxValue, (long)current + step));
                SetInventoryAmount(changed.ToString(CultureInfo.InvariantCulture));
                return;
            }

            switch (control)
            {
                case InventoryControl.Tools:
                    OpenItemTools();
                    break;
                case InventoryControl.Clear:
                    OpenCatalogSearch(string.Empty);
                    break;
                case InventoryControl.Search:
                case InventoryControl.Amount:
                case InventoryControl.CopperAmount:
                    nextInventoryEditor = InventoryFieldName(control);
                    break;
                case InventoryControl.Category:
                    inventoryCategoryOpen = !inventoryCategoryOpen;
                    pendingInventoryCategory = inventoryCategory;
                    break;
                case InventoryControl.PreviousPage:
                case InventoryControl.NextPage:
                    inventoryPage += control == InventoryControl.PreviousPage ? -1 : 1;
                    inventoryFocused = InventoryControl.Item0;
                    break;
                case InventoryControl.Item0:
                case InventoryControl.Item1:
                case InventoryControl.Item2:
                case InventoryControl.Item3:
                case InventoryControl.Item4:
                case InventoryControl.Item5:
                case InventoryControl.Item6:
                case InventoryControl.Item7:
                    DeadfireInventoryItem item = inventoryResults[InventoryItemIndex(control)];
                    selectedInventoryItem = item.ItemId;
                    selectedInventoryName = item.Name;
                    selectedInventoryCategory = item.Category;
                    inventoryStatus = CheckItemHelp(DeadfireInventory.Entry(item.ItemId));
                    RefreshInventoryQuantity();
                    break;
                case InventoryControl.Add:
                case InventoryControl.Remove:
                    TryGetInventoryAmount(out int amount);
                    PreviewInventoryChange(control == InventoryControl.Add ? amount : -amount);
                    break;
                case InventoryControl.AddCopper:
                case InventoryControl.RemoveCopper:
                    if (!CaptainCopper(out int copper)) return;
                    PreviewCopperChange(control == InventoryControl.AddCopper ? copper : -copper);
                    break;
                case InventoryControl.Export:
                    PreviewItemExport();
                    break;
                case InventoryControl.Reputation:
                    OpenReputation();
                    break;
                case InventoryControl.FreeRecipes:
                    PreviewFreeRecipes();
                    break;
                case InventoryControl.Transfer:
                    OpenInventoryTransfer();
                    break;
                case InventoryControl.Undo:
                    inventoryEdits.Undo(out inventoryStatus);
                    RefreshInventoryQuantity();
                    break;
                case InventoryControl.Apply:
                    inventoryEdits.Apply(out inventoryStatus);
                    inventoryFocused = InventoryControl.Undo;
                    if (!inventoryEdits.HasUndo)
                        inventoryFocused = InventoryControl.Add;
                    RefreshInventoryQuantity();
                    break;
                case InventoryControl.Cancel:
                    inventoryEdits.Cancel();
                    inventoryFocused = InventoryControl.Add;
                    RefreshInventoryQuantity();
                    break;
            }
        }

        private void PreviewInventoryChange(int delta)
        {
            var entry = DeadfireInventory.Entry(selectedInventoryItem);
            if (entry != null && (!entry.Legacy || entry.Special))
            {
                OpenItemTools();
                PreviewToolBatch(DeadfireInventory.Selection.One, entry.Category, delta < 0);
                return;
            }
            if (!DeadfireInventory.TryPreviewChange(selectedInventoryItem, delta,
                out DeadfireInventory.EditPreview preview, out inventoryStatus))
                return;

            string name = selectedInventoryName;
            string action = delta > 0 ? "Add" : "Remove";
            inventoryEdits.Stage($"{name}  ·  {selectedInventoryItem}\n{action} {Math.Abs(delta):N0}. Stash quantity {preview.CurrentQuantity:N0} → {preview.ProposedQuantity:N0}.",
                (out UndoOverlayEdit restore, out string message) =>
                {
                    restore = null;
                    if (!DeadfireInventory.TryApplyChange(preview, out DeadfireInventory.EditUndo undo, out message))
                        return false;
                    message = $"{name} · {preview.ProposedQuantity:N0} in stash.";
                    restore = (out string undoMessage) =>
                    {
                        if (!DeadfireInventory.TryUndoChange(undo, out undoMessage))
                            return false;
                        undoMessage = $"{name} · restored {preview.CurrentQuantity:N0} in stash.";
                        return true;
                    };
                    return true;
                });
            inventoryFocused = InventoryControl.Apply;
        }

        private void PreviewItemExport()
        {
            if (!DeadfireItemExport.TryPreview(selectedInventoryItem, out DeadfireItemExport.Preview preview, out inventoryStatus))
                return;
            inventoryEdits.Stage($"{selectedInventoryName} · shipped template\nWrite {System.IO.Path.Combine(Application.dataPath, preview.RelativePath)}\nStartup override. To remove, use Undo before editing the file or delete that bundle and restart.",
                (out UndoOverlayEdit restore, out string message) =>
                {
                    restore = null;
                    if (!DeadfireItemExport.TryExport(preview, out DeadfireItemExport.Exported exported, out message))
                        return false;
                    message = "Item template exported to the game's override/UnityConsoleReforged folder.";
                    restore = (out string undoMessage) =>
                    {
                        if (!DeadfireItemExport.TryRemove(exported, out undoMessage))
                            return false;
                        undoMessage = "Removed the exported item bundle.";
                        return true;
                    };
                    return true;
                });
            inventoryFocused = InventoryControl.Apply;
            ClearInventoryEditor();
        }

        private void PreviewCopperChange(int delta)
        {
            if (!DeadfireWallet.TryPreview(delta, out DeadfireWallet.Preview preview, out inventoryStatus))
                return;
            inventoryEdits.Stage($"Party copper\nBalance {preview.Before:N0} → {preview.After:N0}",
                (out UndoOverlayEdit restore, out string message) =>
                {
                    restore = null;
                    if (!DeadfireWallet.TryApply(preview, out message))
                        return false;
                    DeadfireInventory.DiscardUndo();
                    message = $"Party copper balance {preview.After:N0}.";
                    restore = (out string undoMessage) =>
                    {
                        if (!DeadfireWallet.TryUndo(preview, out undoMessage))
                            return false;
                        undoMessage = $"Restored the previous balance of {preview.Before:N0} copper.";
                        return true;
                    };
                    return true;
                });
            inventoryFocused = InventoryControl.Apply;
        }

        private void DrawInventory(Rect area)
        {
            inventoryHovered = null;
            if (!IsInventoryReady)
            {
                GUI.Label(new Rect(area.x + 14f, area.y + 12f, area.width - 28f, 28f), L("inventory.stash", "Party stash"), headingStyle);
                GUI.Label(new Rect(area.x + 14f, area.y + 48f, area.width - 28f, 48f),
                    L("inventory.load", "Load a game to manage the party stash."), helpStyle);
                return;
            }
            if (itemToolsOpen) { DrawItemTools(area); return; }
            if (seenCatalogVersion != DeadfireInventory.CatalogVersion && !inventoryEdits.HasPreview)
                RefreshInventory();
            if (inventoryReputationOpen)
            {
                DrawReputation(area);
                return;
            }
            if (inventoryTransferOpen)
            {
                DrawInventoryTransfer(area);
                return;
            }

            if (inventoryEdits.HasPreview)
            {
                GUI.Label(new Rect(area.x + 13f, area.y + 9f, area.width - 26f, 29f),
                    L("inventory.review", "Review inventory action"), headingStyle);
                float review = DrawCaptainTransaction(area, inventoryEdits.Description);
                DrawInventoryButton(new Rect(area.x + 13f, area.y + 50f + review, 91f, 29f), InventoryControl.Apply, "Apply");
                DrawInventoryButton(new Rect(area.x + 111f, area.y + 50f + review, 91f, 29f), InventoryControl.Cancel, "Cancel");
                return;
            }

            SizeCaptainStock(area.height);
            float contentHeight = inventoryCategoryOpen ? InventoryResultsTop + InventoryCategories.Length * InventoryRowStep + 8f : 528f + CaptainExtraRows;
            float width = area.width - (area.height < contentHeight ? 18f : 0f);
            KeepInventoryFocusVisible(area.height);
            inventoryScroll = GUI.BeginScrollView(area, inventoryScroll, new Rect(0, 0, width, contentHeight));
            try
            {
                const float left = 13f;
                float right = width - 13f;
                float categoryWidth = Mathf.Min(160f, (right - left) * 0.48f);
                var categoryButton = new Rect(left, 42f, categoryWidth, 25f);
                var categoryMenu = new Rect(left, InventoryResultsTop, categoryWidth, InventoryCategories.Length * InventoryRowStep);
                if (inventoryCategoryOpen && Event.current.type == EventType.MouseDown &&
                    !categoryButton.Contains(Event.current.mousePosition) && !categoryMenu.Contains(Event.current.mousePosition))
                {
                    inventoryCategoryOpen = false;
                    Event.current.Use();
                }

                GUI.Label(new Rect(left, 9f, 144f, 27f), L("inventory.find", "Find item"), headingStyle);
                Rect search = new Rect(left + 145f, 9f, right - left - 220f, 27f);
                DrawInventoryButton(new Rect(right - 69f, 9f, 69f, 27f), InventoryControl.Clear, L("inventory.clear", "Clear"));
                SetInventoryQuery(DrawInventoryField(search, InventoryControl.Search, inventoryQuery, 100));
                DrawInventoryButton(categoryButton, InventoryControl.Category,
                    InventoryCategoryName(inventoryCategory) + (inventoryCategoryOpen ? "  ▴" : "  ▾"), inventoryCategoryOpen);
                DrawInventoryResults(left, right, categoryMenu);
                if (inventoryCategoryOpen)
                    return;

                string selected = inventoryQuantity >= 0
                    ? EquipmentSelected && DeadfireInventory.Entry(selectedInventoryItem)?.Legacy == true ? L("inventory.selected.eligible", "{0} · {1} eligible in stash", selectedInventoryName, inventoryQuantity)
                        : L("inventory.selected.count", "{0} · {1} in stash", selectedInventoryName, inventoryQuantity)
                    : L("inventory.selected.none", "Select an item");
                GUI.Label(new Rect(left, 159f + CaptainExtraRows, right - left, 25f), selected, headingStyle);
                GUI.Label(new Rect(left, InventoryAmountTop, 76f, 26f), L("inventory.quantity", "Quantity"), bodyStyle);
                DrawInventoryButton(new Rect(left + 79f, InventoryAmountTop, 36f, 26f), InventoryControl.Less, "−1");
                SetInventoryAmount(DrawInventoryField(new Rect(left + 120f, InventoryAmountTop, 105f, 26f),
                    InventoryControl.Amount, inventoryAmount, 10));
                DrawInventoryButton(new Rect(left + 230f, InventoryAmountTop, 36f, 26f), InventoryControl.More, "+1");

                const float bulkGap = 7f;
                float bulkWidth = (right - left - (BulkQuantityControls.Length - 1) * bulkGap) / BulkQuantityControls.Length;
                for (int index = 0; index < BulkQuantityControls.Length; index++)
                {
                    InventoryControl control = BulkQuantityControls[index];
                    int step = InventoryQuantityStep(control);
                    string label = (step < 0 ? "−" : "+") + Math.Abs(step).ToString("N0", CultureInfo.CurrentCulture);
                    DrawInventoryButton(new Rect(left + index * (bulkWidth + bulkGap), InventoryBulkTop, bulkWidth, 25f), control, label);
                }

                float actionWidth = (right - left - 8f) / 2f;
                DrawInventoryButton(new Rect(left, InventoryActionsTop, actionWidth, 27f), InventoryControl.Add,
                    L("inventory.add.name", "Add to stash"));
                DrawInventoryButton(new Rect(left + actionWidth + 8f, InventoryActionsTop, actionWidth, 27f),
                    InventoryControl.Remove, L("inventory.remove.name", "Remove from stash"));
                float copperWidth = Mathf.Min(200f, (right - left - 112f) / 3f);
                string copperInput = DrawInventoryField(new Rect(right - 2f * copperWidth - 104f,
                    284f + CaptainExtraRows, 90f, 26f), InventoryControl.CopperAmount, captainCopper, 10);
                if (copperInput != captainCopper) { captainCopper = copperInput; inventoryStatus = null; }
                string walletLabel = DeadfireLegacyOptions.IsShopOpen ? L("inventory.wallet.shop", "Shop · Copper") :
                    L("inventory.wallet", "Copper");
                GUI.Label(new Rect(left, 284f + CaptainExtraRows, right - left - 2f * copperWidth - 110f, 26f),
                    copperBalance >= 0 ? $"{walletLabel} {copperBalance:N0}" :
                        L("inventory.copper-unavailable", "Copper unavailable"), bodyStyle);
                DrawInventoryButton(new Rect(right - 2f * copperWidth - 7f, 284f + CaptainExtraRows, copperWidth, 27f),
                    InventoryControl.AddCopper, L("inventory.copper.add", "Add copper"));
                DrawInventoryButton(new Rect(right - copperWidth, 284f + CaptainExtraRows, copperWidth, 27f),
                    InventoryControl.RemoveCopper, L("inventory.copper.remove", "Remove copper"));
                DrawInventoryButton(new Rect(left + actionWidth + 8f, 317f + CaptainExtraRows, actionWidth, 26f), InventoryControl.Export,
                    L("inventory.export.name", "Export item template"));
                DrawInventoryButton(new Rect(left, 349f + CaptainExtraRows, actionWidth, 26f), InventoryControl.Reputation,
                    L("inventory.reputation.name", "Reputation"));
                DrawInventoryButton(new Rect(left + actionWidth + 8f, 349f + CaptainExtraRows, actionWidth, 26f), InventoryControl.FreeRecipes,
                    L("inventory.recipes.name", "Free recipes") + " · " + LocalAction(DeadfireLegacyOptions.FreeRecipesEnabled ? "On" : "Off"));
                DrawInventoryButton(new Rect(left, 380f + CaptainExtraRows, actionWidth, 26f), InventoryControl.Transfer,
                    L("inventory.transfer.name", "Storage tools"));
                DrawInventoryButton(new Rect(left + actionWidth + 8f, 380f + CaptainExtraRows, actionWidth, 26f), InventoryControl.Tools,
                    L("inventory.tools", "Details, sets & loot"));
                string status = snapshot.InCombat ? L("inventory.combat", "Inventory changes are available outside combat.") : inventoryStatus;
                if (inventoryEdits.HasUndo)
                    DrawInventoryButton(new Rect(left, 317f + CaptainExtraRows, actionWidth, 26f), InventoryControl.Undo, "Undo");
                if (!string.IsNullOrEmpty(status))
                    GUI.Label(new Rect(left, 413f + CaptainExtraRows, right - left, 72f), status, helpStyle);

            }
            finally { GUI.EndScrollView(); }
        }

        private static string InventoryCategoryName(DeadfireInventoryCategory category)
        {
            switch (category)
            {
                case DeadfireInventoryCategory.All: return L("inventory.class.all", "All items");
                case DeadfireInventoryCategory.Consumables: return L("inventory.class.consumables", "Consumables");
                case DeadfireInventoryCategory.Ingredients: return L("inventory.class.ingredients", "Ingredients");
                case DeadfireInventoryCategory.Weapons: return L("inventory.class.weapons", "Weapons");
                case DeadfireInventoryCategory.Armor: return L("inventory.class.armor", "Armor");
                case DeadfireInventoryCategory.Shields: return L("inventory.class.shields", "Shields");
                case DeadfireInventoryCategory.Accessories: return L("inventory.class.accessories", "Accessories");
                case DeadfireInventoryCategory.Capes: return L("inventory.class.capes", "Capes");
                case DeadfireInventoryCategory.Unique: return L("inventory.class.unique", "Unique");
                case DeadfireInventoryCategory.Soulbound: return L("inventory.class.soulbound", "Soulbound");
                case DeadfireInventoryCategory.Artifacts: return L("inventory.class.artifacts", "Artifacts");
                case DeadfireInventoryCategory.Quest: return L("inventory.class.quest", "Quest & keys");
                case DeadfireInventoryCategory.Ship: return L("inventory.class.ship", "Ship");
                case DeadfireInventoryCategory.Other: return L("inventory.class.other", "Other");
                case DeadfireInventoryCategory.Advanced: return L("inventory.class.advanced", "Advanced gear");
                default: return category.ToString();
            }
        }

        private void DrawInventoryResults(float left, float right, Rect categoryMenu)
        {
            int count = inventoryResults.Count;
            string resultCount = count == 0 ? L("inventory.result.none", "No matching items") :
                count == 1 ? L("inventory.result.one", "1 item") : L("inventory.result.count", "{0} items", count);
            if (InventoryPageCount > 1)
                resultCount += "  ·  " + L("inventory.result.page", "Page {0} of {1}", inventoryPage + 1, InventoryPageCount);
            if (DeadfireInventory.Catalog != null && DeadfireInventory.Catalog.Scanned < DeadfireInventory.Catalog.Input.Count)
                resultCount = L("inventory.scanning", "Indexing… {0} found", count);
            float summaryLeft = categoryMenu.xMax + 10f;
            GUI.Label(new Rect(summaryLeft, 42f, Mathf.Max(0f, right - summaryLeft - 86f), 25f), resultCount, mutedStyle);
            DrawInventoryButton(new Rect(right - 78f, 42f, 36f, 25f), InventoryControl.PreviousPage, "‹");
            DrawInventoryButton(new Rect(right - 36f, 42f, 36f, 25f), InventoryControl.NextPage, "›");

            if (inventoryCategoryOpen)
            {
                foreach (DeadfireInventoryCategory option in InventoryCategories)
                {
                    var row = new Rect(categoryMenu.x, categoryMenu.y + (int)option * InventoryRowStep, categoryMenu.width, 26f);
                    bool focusedOption = option == pendingInventoryCategory;
                    bool hover = MarkInventoryHover(row, InventoryControl.Category);
                    Fill(row, hover || focusedOption ? Selection : Panel);
                    if (option == inventoryCategory)
                        Fill(new Rect(row.x, row.y, 3f, row.height), Accent);
                    if (GUI.Button(row, InventoryCategoryName(option), buttonStyle))
                        ChooseInventoryCategory(option);
                }
                return;
            }

            if (count == 0 && DeadfireInventory.Catalog?.Done == true)
                GUI.Label(new Rect(left, InventoryResultsTop, right - left, 75f),
                    L("inventory.hint", "Clear the category or try part of the name, the internal ID, or a GUID. Use Advanced gear for hidden templates."), helpStyle);
            for (int row = 0; row < InventoryPageSize; row++)
            {
                var control = (InventoryControl)((int)InventoryControl.Item0 + row);
                int index = InventoryItemIndex(control);
                if (index >= count)
                    break;
                DeadfireInventoryItem item = inventoryResults[index];
                float icon = CaptainThumbnail(item, left, InventoryResultsTop + row * InventoryRowStep);
                DrawInventoryButton(new Rect(left + icon, InventoryResultsTop + row * InventoryRowStep, right - left - icon, 26f),
                    control, item.Name + " · " + InventoryCategoryName(item.Category) + " · " +
                        item.ItemId.ToString("N").Substring(0, 8), selectedInventoryItem == item.ItemId);
            }
        }

        private void KeepInventoryFocusVisible(float height)
        {
            if (pointerHelp || !inventoryFocused.HasValue)
                return;

            float top;
            float visibleHeight = 29f;
            switch (inventoryFocused.Value)
            {
                case InventoryControl.Clear:
                case InventoryControl.Search: top = 9f; break;
                case InventoryControl.Category:
                    top = 42f;
                    if (inventoryCategoryOpen)
                        top = InventoryResultsTop + (int)pendingInventoryCategory * InventoryRowStep;
                    break;
                case InventoryControl.PreviousPage:
                case InventoryControl.NextPage: top = 42f; break;
                case InventoryControl.Item0:
                case InventoryControl.Item1:
                case InventoryControl.Item2:
                case InventoryControl.Item3:
                case InventoryControl.Item4:
                case InventoryControl.Item5:
                case InventoryControl.Item6:
                case InventoryControl.Item7:
                    top = InventoryResultsTop + ((int)inventoryFocused.Value - (int)InventoryControl.Item0) * InventoryRowStep;
                    break;
                case InventoryControl.Less:
                case InventoryControl.Amount:
                case InventoryControl.More: top = InventoryAmountTop; break;
                case InventoryControl.LessThousand:
                case InventoryControl.LessHundred:
                case InventoryControl.MoreHundred:
                case InventoryControl.MoreThousand: top = InventoryBulkTop; break;
                case InventoryControl.AddCopper:
                case InventoryControl.CopperAmount:
                case InventoryControl.RemoveCopper: top = 284f + CaptainExtraRows; break;
                case InventoryControl.Export:
                case InventoryControl.Undo:
                    top = 317f + CaptainExtraRows;
                    if (!string.IsNullOrEmpty(inventoryStatus))
                        visibleHeight = 74f;
                    break;
                case InventoryControl.Reputation:
                case InventoryControl.FreeRecipes: top = 349f + CaptainExtraRows; break;
                case InventoryControl.Tools:
                case InventoryControl.Transfer: top = 380f + CaptainExtraRows; break;
                default:
                    top = InventoryActionsTop;
                    if (!string.IsNullOrEmpty(inventoryStatus))
                        visibleHeight = 58f;
                    break;
            }
            inventoryScroll.y = Mathf.Max(0f, Mathf.Clamp(inventoryScroll.y, top + visibleHeight - height, top));
        }

        private string DrawInventoryField(Rect rect, InventoryControl control, string value, int length)
        {
            MarkInventoryHover(rect, control);
            if (!pointerHelp && inventoryFocused == control)
                Fill(new Rect(rect.x - 2, rect.y - 2, rect.width + 4, rect.height + 4), Accent);
            GUI.SetNextControlName(InventoryFieldName(control));
            bool previous = GUI.enabled;
            GUI.enabled = previous && IsInventoryControlAvailable(control);
            try { return GUI.TextField(rect, value, length, entryStyle); }
            finally { GUI.enabled = previous; }
        }

        private void DrawInventoryButton(Rect rect, InventoryControl control, string label, bool selected = false)
        {
            bool hover = MarkInventoryHover(rect, control);
            bool active = selected || (!pointerHelp && inventoryFocused == control);
            Fill(rect, active || hover ? Selection : Panel);
            if (active)
                Fill(new Rect(rect.x, rect.y, 3f, rect.height), Accent);
            bool previous = GUI.enabled;
            GUI.enabled = previous && IsInventoryControlAvailable(control);
            try
            {
                if (GUI.Button(rect, LocalAction(label, rect, buttonStyle), buttonStyle))
                    ActivateInventory(control);
            }
            finally { GUI.enabled = previous; }
        }

        private bool MarkInventoryHover(Rect rect, InventoryControl control)
        {
            bool hover = rect.Contains(Event.current.mousePosition);
            if (hover)
                inventoryHovered = control;
            return hover;
        }
    }
}
