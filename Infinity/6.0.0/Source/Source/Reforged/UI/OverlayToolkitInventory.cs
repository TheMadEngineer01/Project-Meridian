using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityConsole.Reforged.Deadfire;
using Inv = UnityConsole.Reforged.Deadfire.DeadfireInventory;
using D = UnityConsole.Reforged.Deadfire.DeadfireInventoryCategory;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private sealed class ItemToolRow
        {
            internal string Caption;
            internal Action Select;
            internal float Y, Height;
        }

        private readonly List<ItemToolRow> itemRows = new List<ItemToolRow>();
        private bool itemToolsOpen, toolOverflow, toolBusy, toolRestore, toolLoot, toolExpanded;
        private Vector2 itemToolScroll;
        private int toolFocus, toolMember, toolPage;
        private IReadOnlyList<Inv.PersonalInventory> toolMembers = Array.Empty<Inv.PersonalInventory>();
        private Inv.Batch toolBatch;
        private string itemToolMessage;
        private string[] itemStock;
        private Game.GameData.ItemModGameData toolRank;
        private D toolFilter;
        private DeadfireTravelCheckpoint itemCheckpoint;
        private int toolVersion;
        private float toolRefresh;
        private static readonly D[] ToolGroups = { D.Weapons, D.Armor, D.Shields, D.Accessories, D.Capes, D.Consumables, D.Ingredients };
        private const int ToolPreviewPage = 12;
        private Inv.CatalogEntry ToolItem => Inv.Entry(selectedInventoryItem);
        private Inv.Recipients ToolTo => toolMember == 0 ? Inv.Recipients.Stash :
            toolMember == 1 ? Inv.Recipients.Distributed : toolMember == 2 ? Inv.Recipients.Each : Inv.Recipients.Member;
        private string ToolTarget => toolMember == 0 ? L("stock.stash", "Party stash") :
            toolMember == 1 ? L("stock.shared", "Active party · one shared set") :
            toolMember == 2 ? L("stock.each", "Active party · one set each") :
            L("stock.active", "{0} · active", toolMembers[toolMember - 3].Name);

        private static string CheckItemHelp(Inv.CatalogEntry item)
        {
            if (item == null) return null;
            if (Inv.RecoveryEntry(item)) return L("safe.tip", "Advanced recovery only. Add one missing copy to the stash without collecting its reward.");
            switch (item.Safety)
            {
                case Inv.Restriction.Wintertide: return L("stock.winter", "Add one unbound copy. A checkpoint protects your save and both relic flags are checked.");
                case Inv.Restriction.Quest: return L("stock.quest", "Quest item or key. View only until a complete hand-in test confirms safe duplication.");
                case Inv.Restriction.Script: return L("stock.script", "View only. This item has acquisition or story scripts.");
                case Inv.Restriction.Protected: return L("stock.protected", "View only. Use the game’s own currency, ship or story controls.");
                case Inv.Restriction.Template: return L("stock.invalid", "View only. This template has incomplete data or unsafe equipment restrictions.");
                case Inv.Restriction.Unsupported: return L("stock.unsupported", "View only. This item’s native creation rules are unknown.");
                case Inv.Restriction.Confirm: return L("stock.review", "Review the item and checkpoint before adding one independent copy. Existing gear is preserved.");
                default: return item.Data.DebugName;
            }
        }

        private void OpenItemTools()
        {
            ClearInventoryEditor();
            itemToolsOpen = true;
            toolMembers = Inv.BatchRecipients();
            toolMember = 0;
            itemToolMessage = null;
            toolFilter = ToolItem?.Category ?? D.Weapons;
            if (!ToolGroups.Contains(toolFilter)) toolFilter = D.Weapons;
            toolRank = null;
            toolOverflow = false;
            BuildItemTools(true);
        }

        private void CloseItemTools()
        {
            reviewedLoot = null;
            itemStock = null;
            itemToolsOpen = toolExpanded = toolLoot = toolRestore = false;
            toolBatch = null;
            itemRows.Clear();
            toolMembers = Array.Empty<Inv.PersonalInventory>();
        }

        private void ItemRow(string text, Action select = null)
        {
            if (!string.IsNullOrEmpty(text)) itemRows.Add(new ItemToolRow { Caption = text, Select = select });
        }

        private void ToolBack()
        {
            if (toolBusy) return;
            if (reviewedLoot != null) { reviewedLoot = null; BuildItemTools(true); return; }
            if (toolBatch != null || toolRestore || toolLoot)
            {
                toolBatch = null;
                toolRestore = toolLoot = false;
                itemToolMessage = null;
                BuildItemTools(true);
                return;
            }
            CloseItemTools();
            inventoryFocused = InventoryControl.Tools;
            for (int i = 0; i < inventoryResults.Count; ++i)
                if (inventoryResults[i].ItemId == selectedInventoryItem)
                {
                    inventoryPage = i / InventoryPageSize;
                    inventoryFocused = (InventoryControl)((int)InventoryControl.Item0 + i % InventoryPageSize);
                    break;
                }
            RefreshInventory();
        }

        private void PreviewToolBatch(Inv.Selection kind, D type, bool remove)
        {
            bool one = kind == Inv.Selection.One;
            int amount = one || type == D.Consumables || type == D.Ingredients ? TryGetInventoryAmount(out int q) ? q : 0 : 1;
            var request = new Inv.BatchRequest
            {
                Category = type, Id = selectedInventoryItem, To = ToolTo, Kind = kind,
                Member = ToolTo == Inv.Recipients.Member ? toolMembers[toolMember - 3] : null,
                Amount = amount, Overflow = toolOverflow && !remove, Remove = remove,
                Quality = toolFilter == type && (one ? ToolItem?.Special == false : kind == Inv.Selection.Regular) ? toolRank : null
            };
            if (kind == Inv.Selection.ProtectedOne || kind == Inv.Selection.Artifact)
            {
                request.To = Inv.Recipients.Stash;
                request.Member = null;
                request.Quality = null;
                request.Overflow = false;
                request.Amount = 1;
            }
            toolPage = 0;
            Inv.PrepareBatch(request, out toolBatch, out itemToolMessage);
            BuildItemTools(true);
        }

        private void ApplyToolBatch()
        {
            if (toolBusy || toolBatch == null) return;
            var batch = toolBatch;
            toolBatch = null;
            toolBusy = true;
            itemToolMessage = L("stock.saving", "Saving a checkpoint and verifying inventories…");
            BuildItemTools(true);
            StartCoroutine(Inv.ApplyBatch(batch, (checkpoint, error) =>
            {
                toolBusy = false;
                if (checkpoint != null) itemCheckpoint = checkpoint;
                itemToolMessage = error ?? L("stock.done", "Verified {0} · skipped {1} · stash overflow {2}",
                    batch.Verified, batch.Requested - batch.Verified, batch.Overflow);
                if (itemToolsOpen) { RefreshInventoryQuantity(); BuildItemTools(true); }
            }));
        }

        private void RestoreToolBatch()
        {
            if (toolBusy || itemCheckpoint == null) return;
            toolBusy = true;
            toolRestore = false;
            itemToolMessage = L("stock.restoring", "Restoring your checkpoint…");
            BuildItemTools(true);
            StartCoroutine(DeadfireTravel.Restore(itemCheckpoint, error =>
            {
                toolBusy = false;
                itemToolMessage = error ?? L("stock.restored", "Checkpoint restored.");
                if (error == null) itemCheckpoint = null;
                if (itemToolsOpen) { toolMembers = Inv.BatchRecipients(); toolMember = 0; BuildItemTools(true); }
            }));
        }

        private void AddBatchRows()
        {
            var batch = toolBatch;
            ItemRow(L("stock.overview", "Requested {0} · planned {1} · skipped {2} · stash overflow {3}",
                batch.Requested, batch.Planned, batch.Requested - batch.Planned, batch.Overflow));
            ItemRow(L("stock.confirm", "Apply creates a native checkpoint first. Restoring it replaces all changes made since that save."));
            if (batch.Winter) ItemRow(L("stock.winter.flags", "This shield copy grants no quest progress. Reforged checks both acquisition flags after the change."));
            if (batch.Recovery) ItemRow(L("safe.risk", "Quest risk. Possession or sacrifice can change later events. To undo, restore the checkpoint."));
            else if (batch.Specials > 0) ItemRow(L("safe.receipt", "Special copies {0}. Only an unchanged, unambiguous stash copy with its local receipt can be removed after reload.", batch.Specials));
            if (batch.Duplicates) ItemRow(L("stock.duplicate", "Warning · the party already owns at least one of these special items. A duplicate can affect the story or prevent removal."));
            if (batch.Multiplying) ItemRow(L("stock.multiply", "Each recipient gets a separate set. Confirm the multiplied total below."));
            foreach (var group in batch.Lines.GroupBy(line => line.Store))
                ItemRow(L("stock.byname", "{0} · {1}", group.First().Name ?? L("stock.stash", "Party stash"), group.Sum(l => Math.Abs(l.Delta))));
            foreach (var member in batch.Members)
                if (!batch.Lines.Any(line => ReferenceEquals(line.Store, member.Container)))
                    ItemRow(L("stock.byname", "{0} · {1}", member.Name, 0));
            if (batch.SkippedMembers.Count != 0)
                ItemRow(L("stock.skipped", "Reserve or unavailable · {0}", string.Join(", ", batch.SkippedMembers.ToArray())));
            var totals = batch.Lines.GroupBy(line => (line.Store, line.Entry))
                .ToDictionary(g => g.Key, g => g.First().Previously + g.Sum(l => l.Delta));
            int pages = (batch.Lines.Count + ToolPreviewPage - 1) / ToolPreviewPage;
            ItemRow(L("stock.rows", "Inventory changes · {0} / {1}", toolPage + 1, pages));
            foreach (var line in batch.Lines.Skip(ToolPreviewPage * toolPage).Take(ToolPreviewPage))
                ItemRow((line.Name ?? L("stock.stash", "Party stash")) + " · " + (line.Delta > 0 ? "+" : "") + line.Delta +
                    " × " + line.Entry.Row.Name + "  ·  " + line.Previously + " → " + totals[(line.Store, line.Entry)] +
                    (line.Overflow ? "  ·  overflow to stash" : "") + (line.Quality == null ? "" : " · " + line.Quality.GetDisplayName()) +
                    "\n" + (line.Existing == null ? line.Entry.Data.ID : line.Identity).ToString("D"));
            if (toolPage > 0) ItemRow(L("stock.previous", "Previous changes"), () => { toolPage--; BuildItemTools(true); });
            if (toolPage + 1 < pages) ItemRow(L("stock.next", "Next changes"), () => { toolPage++; BuildItemTools(true); });
            ItemRow(batch.Recovery ? L("safe.confirm", "Accept story risk and save before adding {0}", batch.Planned) :
                batch.Multiplying ? L("stock.apply.each", "Confirm all recipients · {0}", batch.Planned) :
                L("stock.apply", "Save checkpoint and apply · {0}", batch.Planned), ApplyToolBatch);
        }

        private void BuildItemTools(bool reset)
        {
            itemRows.Clear();
            toolVersion = Inv.CatalogVersion;
            toolRefresh = Time.unscaledTime + 0.6f;
            if (reset) { toolFocus = 0; itemToolScroll = Vector2.zero; }
            if (toolBusy) { ItemRow(itemToolMessage); return; }
            ItemRow(toolBatch != null || toolRestore ? L("stock.cancel", "Cancel without changes") :
                toolLoot ? L("stock.back", "Back to item tools") : L("stock.return", "Back to inventory"), ToolBack);
            ItemRow(itemToolMessage);
            if (toolLoot) { AddLootRows(); return; }
            if (toolRestore)
            {
                ItemRow(L("stock.restore", "Reload {0} and discard everything since that save?", itemCheckpoint.FileName));
                ItemRow(L("stock.restore.yes", "Restore checkpoint"), RestoreToolBatch);
                return;
            }
            if (toolBatch != null) { AddBatchRows(); return; }
            if (Inv.Catalog?.Done == true)
            {
                var excluded = Inv.Catalog.Rows.Where(e => e.Matches(toolFilter) && (!e.CanCopy || e.Special))
                    .GroupBy(e => e.Quest ? "Quest/key" : e.Scripted ? "Scripted" : e.Bound ? "Bound" :
                        e.Data.IsUnique ? "Unique" : e.Advanced ? "Advanced" : "Unavailable")
                    .Select(g => g.Key + " " + g.Count());
                ItemRow("Restricted or separate from ordinary sets  ·  " + string.Join("  /  ", excluded.ToArray()));
            }
            if (itemCheckpoint != null)
                ItemRow(L("stock.restore.pick", "Recover from {0}", itemCheckpoint.FileName), () => { toolRestore = true; BuildItemTools(true); });
            ItemRow(L("stock.loot", "Encounter loot"), () => { toolLoot = true; itemToolMessage = null; BuildItemTools(true); });
            ItemRow(L("stock.target", "Destination · {0}", ToolTarget), () => toolMember = (toolMember + 1) % (toolMembers.Count + 3));
            if (ToolTo != Inv.Recipients.Stash)
                ItemRow(L("stock.spill", "Send excess to party stash · {0}", LocalAction(toolOverflow ? "On" : "Off")), () => toolOverflow = !toolOverflow);
            ItemRow(L("stock.normal", "Type · {0}", InventoryCategoryName(toolFilter)), () =>
            {
                toolFilter = ToolGroups[(Array.IndexOf(ToolGroups, toolFilter) + 1) % ToolGroups.Length];
                toolRank = null;
            });
            if (toolFilter == D.Armor || toolFilter == D.Weapons || toolFilter == D.Shields)
            {
                ItemRow(L("stock.ranks", "Quality on new ordinary gear · {0}", toolRank?.GetDisplayName() ?? L("stock.native", "Native")), () =>
                {
                    var ranks = Inv.QualityOptions(toolFilter).ToList();
                    int at = ranks.IndexOf(toolRank) + 1;
                    toolRank = at >= ranks.Count ? null : ranks[at];
                });
                ItemRow(L("stock.rank.note", "Selected rank also filters removal. Native keeps original traits and removes eligible gear at any rank."));
            }
            var item = ToolItem;
            if (item != null)
            {
                ItemRow(item.Row.Name + " · " + InventoryCategoryName(item.Category) + "\n" + item.Data.DebugName + "\n" + item.Data.ID);
                ItemRow(CheckItemHelp(item));
                if (Inv.RecoveryEntry(item))
                    ItemRow(L("safe.entry", "Advanced · preview one missing copy in the stash"),
                        () => PreviewToolBatch(Inv.Selection.ProtectedOne, item.Category, false));
                if (item.CanCopy)
                {
                    ItemRow(L("stock.add.single", "Preview adding {0} × {1}", inventoryAmount, item.Row.Name), () => PreviewToolBatch(Inv.Selection.One, item.Category, false));
                    ItemRow(L("stock.remove.single", "Preview removing {0} × {1}", inventoryAmount, item.Row.Name), () => PreviewToolBatch(Inv.Selection.One, item.Category, true));
                }
                ItemRow(L("stock.sources", "Sources and restrictions"), () =>
                {
                    toolExpanded = !toolExpanded;
                    itemStock = toolExpanded ? Inv.CurrentMerchants(item.Data.ID) : null;
                });
                if (toolExpanded)
                {
                    ItemRow(L("stock.ref", "Native records are leads. They do not guarantee access in this campaign."));
                    if (itemStock?.Length > 0) ItemRow(L("stock.stock", "Seen in loaded shop inventories · {0}", string.Join(", ", itemStock)));
                    if (item.LootCount > 0) ItemRow(L("stock.reflist", "Loot references {0} · {1}", item.LootCount, item.LootList));
                    if (item.RecipeCount > 0) ItemRow(L("stock.refrecipe", "Recipe outputs {0} · {1}", item.RecipeCount, item.Recipe));
                    if (item.LoadoutCount > 0) ItemRow(L("stock.refgear", "Equipment sets {0} · {1}", item.LoadoutCount, item.Loadout));
                    if (item.LootCount + item.RecipeCount + item.LoadoutCount == 0 && !(itemStock?.Length > 0))
                        ItemRow(L("stock.refnone", "Acquisition unknown. No direct reference indexed yet."));
                    if (item.Test) ItemRow(L("stock.test", "Potential test or cut content by internal name only."));
                    if (item.Unlisted) ItemRow(L("stock.unlisted", "NPC hint or excluded from normal loot. Availability remains unknown."));
                    if (item.Quest) ItemRow(L("stock.key", "Quest or key protection is active."));
                    if (item.Scripted) ItemRow(L("stock.events", "Native scripts are present."));
                    if (item.Bound) ItemRow(L("stock.soul", "For an existing bound item, use Enchantments → Equipment inspector → Advance Soulbind."));
                }
            }
            ItemRow(L("stock.sets", "Add a set · one per equipment definition. Consumables and ingredients use the inventory amount."));
            foreach (D type in ToolGroups)
                ItemRow(L("stock.addset", "Preview ordinary {0}", InventoryCategoryName(type)), () => PreviewToolBatch(Inv.Selection.Regular, type, false));
            ItemRow(L("stock.remove.all", "Preview removing all eligible {0}", InventoryCategoryName(toolFilter)),
                () => PreviewToolBatch(Inv.Selection.Regular, toolFilter, true));
            foreach (D type in ToolGroups.Take(5))
                ItemRow(L("stock.addunique", "Preview unique {0}", InventoryCategoryName(type)), () => PreviewToolBatch(Inv.Selection.Unique, type, false));
            ItemRow(L("stock.soulset", "Preview unbound soulbound gear"), () => PreviewToolBatch(Inv.Selection.Soulbound, D.Soulbound, false));
            if (Inv.Catalog?.Rows.Any(e => e.Category == D.Artifacts && Inv.RecoveryEntry(e)) == true)
                ItemRow(L("safe.artifacts", "Advanced · preview missing artifacts in the stash"), () => PreviewToolBatch(Inv.Selection.Artifact, D.Artifacts, false));
            else ItemRow(L("stock.artview", "Protected artifacts are searchable under Artifacts. No safe set is available."));
            var index = Inv.Catalog;
            if (index == null) return;
            ItemRow(L("stock.audit", "Catalog · scanned {0}/{1} · indexed {2} · invalid {3} · duplicates {4} · failed {5}",
                index.Scanned, index.Input.Count, index.Rows.Count, index.Invalid, index.Repeats, index.Failed));
            ItemRow(L("stock.sources.audit", "Sources checked {0} · source errors {1} · missing text {2} · longest indexing step {3} ms",
                index.Origins, index.OriginFailures, index.MissingNames, index.PeakMs.ToString("0.00")));
            if (!index.Done)
                ItemRow(index.Paused ? L("stock.resume", "Resume indexing") : L("stock.pause", "Pause indexing"), () => index.Paused = !index.Paused);
            ItemRow(L("stock.descriptions", "Search descriptions · {0}", LocalAction(index.Descriptions ? "On" : "Off")),
                () => Inv.RestartCatalog(!index.Descriptions));
            ItemRow(L("stock.refresh", "Refresh localized index"), () => Inv.RestartCatalog(index.Descriptions));
        }

        partial void AddLootRows();

        private void SelectItemTool(int row)
        {
            if (row < 0 || row >= itemRows.Count || toolBusy || itemRows[row].Select == null) return;
            toolFocus = row;
            itemRows[row].Select();
            if (itemToolsOpen) BuildItemTools(false);
        }

        private bool NavigateItemTools(OverlayNavigation direction)
        {
            if (toolBusy) return true;
            if (direction == OverlayNavigation.Back || direction == OverlayNavigation.Left) { ToolBack(); return true; }
            if (direction == OverlayNavigation.Accept) { SelectItemTool(toolFocus); return true; }
            if (itemRows.Count == 0) return true;
            int step = direction == OverlayNavigation.Up || direction == OverlayNavigation.PreviousCategory ? -1 : 1;
            toolFocus = (toolFocus + itemRows.Count + step) % itemRows.Count;
            return true;
        }

        private void DrawItemTools(Rect area)
        {
            if (toolVersion != Inv.CatalogVersion || (Time.unscaledTime > toolRefresh &&
                (Inv.Catalog?.Done == false || toolLoot))) BuildItemTools(false);
            float width = Mathf.Max(100f, area.width - 43f);
            float height = 8f;
            if (toolFocus >= itemRows.Count) toolFocus = 0;
            foreach (var row in itemRows)
            {
                row.Y = height;
                row.Height = Mathf.Max(29f, helpStyle.CalcHeight(new GUIContent(row.Caption), width - 16f) + 8f);
                height += row.Height + 5f;
            }
            if (!pointerHelp && toolFocus < itemRows.Count)
            {
                var focus = itemRows[toolFocus];
                itemToolScroll.y = Mathf.Max(0f, Mathf.Clamp(itemToolScroll.y, focus.Y + focus.Height - area.height, focus.Y));
            }
            itemToolScroll = GUI.BeginScrollView(area, itemToolScroll, new Rect(0, 0, width + 22f, height + 10f));
            int selected = -1;
            try
            {
                for (int i = 0; i < itemRows.Count; i++)
                {
                    var row = itemRows[i];
                    if (row.Y + row.Height < itemToolScroll.y || row.Y > itemToolScroll.y + area.height) continue;
                    var rect = new Rect(10f, row.Y, width, row.Height);
                    bool active = pointerHelp ? rect.Contains(Event.current.mousePosition) : toolFocus == i;
                    if (row.Select != null) Fill(rect, active ? Selection : Panel);
                    if (active) Fill(new Rect(rect.x, rect.y, 3f, rect.height), Accent);
                    GUI.Label(new Rect(rect.x + 8f, row.Y + 4f, width - 16f, row.Height - 5f), row.Caption, helpStyle);
                    if (row.Select != null && GUI.Button(rect, GUIContent.none, GUIStyle.none)) selected = i;
                }
            }
            finally { GUI.EndScrollView(); }
            if (selected >= 0) SelectItemTool(selected);
        }
    }
}
