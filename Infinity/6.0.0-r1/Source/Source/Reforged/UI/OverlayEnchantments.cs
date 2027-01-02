using System;
using System.Collections.Generic;
using System.Linq;
using UnityConsole.Reforged.Deadfire;
using UnityEngine;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private enum EnchantmentControl
        {
            PreviousItem, NextItem, PreviousBranch, NextBranch, NextPartner, AddBranch, AddBoth,
            Refresh, Undo, Apply, Cancel, Inspector, RemoveUpgrade, FreeUpgrade
        }

        private static readonly HelpTopic[] EnchantmentTopics =
        {
            new HelpTopic("enchant.item.previous", "Previous item", "Select the previous eligible item you own."),
            new HelpTopic("enchant.item.next", "Next item", "Select the next eligible item you own."),
            new HelpTopic("enchant.branch.previous", "Previous branch", "Select the previous enchantment branch for this item."),
            new HelpTopic("enchant.branch.next", "Next branch", "Select the next enchantment branch for this item."),
            new HelpTopic("enchant.partner.next", "Change paired branch", "Select a different compatible partner for the selected branch."),
            new HelpTopic("enchant.branch.add", "Add branch", "Preview adding the selected branch to this exact item."),
            new HelpTopic("enchant.pair.add", "Add both branches", "Preview putting the two listed branches on the same item, including replacements and effects."),
            new HelpTopic("enchant.refresh", "Refresh", "Read eligible items again from the party's inventory and equipment."),
            new HelpTopic("enchant.undo", "Undo", "Restore the previous enchantments on the item edited most recently."),
            new HelpTopic("enchant.apply", "Apply", "Apply the previewed enchantments to the listed item instance."),
            new HelpTopic("enchant.cancel", "Cancel", "Discard the preview and return to item selection."),
            new HelpTopic("enchant.inspector", "Equipment inspector", "Inspect a specific item, its modifiers, Soulbind stage, or grimoire spells."),
            new HelpTopic("captain.gear.remove", "Remove upgrade", "A compatible, independent upgrade must remain. No ingredients are refunded."),
            new HelpTopic("captain.gear.free", "Free enchantments", "Advanced. One unequipped, unbound copy. Ignores recipe and family restrictions. Cross-family effects are uncertain. Undo requires reloading the checkpoint.")
        };

        private readonly OverlayEdits enchantmentEdits = new OverlayEdits();
        private IReadOnlyList<DeadfireEnchantmentItem> enchantmentItems = Array.Empty<DeadfireEnchantmentItem>();
        private IReadOnlyList<DeadfireEnchantmentBranch> enchantmentBranches = Array.Empty<DeadfireEnchantmentBranch>();
        private IReadOnlyList<DeadfireEnchantmentBranch> enchantmentPartners = Array.Empty<DeadfireEnchantmentBranch>();
        private EnchantmentControl? enchantmentFocused, enchantmentHovered;
        private int enchantmentItemIndex, enchantmentBranchIndex, enchantmentPartnerIndex;
        private Vector2 enchantmentScroll;
        private string enchantmentStatus;

        private HelpTopic EnchantmentHelp
        {
            get
            {
                if (inspectorOpen)
                    return InspectorHelp;
                EnchantmentControl? control = pointerHelp ? enchantmentHovered : enchantmentFocused;
                return control.HasValue ? EnchantmentTopics[(int)control.Value] : null;
            }
        }

        private bool IsEnchantmentReady => snapshot != null && snapshot.State == DeadfirePartyState.Ready;
        private DeadfireEnchantmentItem SelectedEnchantmentItem =>
            enchantmentItems.Count == 0 ? null : enchantmentItems[enchantmentItemIndex];
        private DeadfireEnchantmentBranch SelectedEnchantmentBranch =>
            enchantmentBranches.Count == 0 ? null : enchantmentBranches[enchantmentBranchIndex];
        private DeadfireEnchantmentBranch SelectedEnchantmentPartner =>
            enchantmentPartners.Count == 0 ? null : enchantmentPartners[enchantmentPartnerIndex];

        private void RefreshEnchantments()
        {
            enchantmentEdits.ClearStaleUndo();
            Guid itemId = SelectedEnchantmentItem?.ItemId ?? Guid.Empty;
            Guid recipeId = SelectedEnchantmentBranch?.RecipeId ?? Guid.Empty;
            Guid partnerId = SelectedEnchantmentPartner?.RecipeId ?? Guid.Empty;
            enchantmentItems = IsEnchantmentReady ? DeadfireEnchantments.GetItems() : Array.Empty<DeadfireEnchantmentItem>();
            enchantmentItemIndex = FindIndex(enchantmentItems, itemId, item => item.ItemId);
            RefreshEnchantmentBranches(recipeId, partnerId);
        }

        private void RefreshEnchantmentBranches(Guid recipeId, Guid partnerId)
        {
            enchantmentBranches = SelectedEnchantmentItem == null
                ? Array.Empty<DeadfireEnchantmentBranch>()
                : DeadfireEnchantments.GetBranches(SelectedEnchantmentItem.ItemId);
            enchantmentBranchIndex = FindIndex(enchantmentBranches, recipeId, branch => branch.RecipeId);
            RefreshEnchantmentPartners(partnerId);
        }

        private void RefreshEnchantmentPartners(Guid partnerId)
        {
            DeadfireEnchantmentBranch branch = SelectedEnchantmentBranch;
            enchantmentPartners = branch == null ? Array.Empty<DeadfireEnchantmentBranch>()
                : enchantmentBranches.Where(candidate => branch.CompatibleRecipeIds.Contains(candidate.RecipeId)).ToArray();
            enchantmentPartnerIndex = FindIndex(enchantmentPartners, partnerId, candidate => candidate.RecipeId);
        }

        private static int FindIndex<T>(IReadOnlyList<T> values, Guid id, Func<T, Guid> getId)
        {
            for (int index = 0; index < values.Count; index++)
            {
                if (getId(values[index]) == id)
                    return index;
            }
            return 0;
        }

        private void ExitEnchantmentControls()
        {
            ExitEquipmentInspector();
            enchantmentEdits.Cancel();
            enchantmentFocused = null;
            enchantmentHovered = null;
            enchantmentStatus = null;
            enchantmentScroll = Vector2.zero;
        }

        private bool NavigateEnchantments(OverlayNavigation direction)
        {
            if (!IsEnchantmentReady)
                return false;
            if (inspectorOpen)
                return NavigateEquipmentInspector(direction);
            if (!enchantmentFocused.HasValue)
            {
                if (direction != OverlayNavigation.Right)
                    return false;
                enchantmentFocused = EnchantmentControl.Refresh;
                return true;
            }
            switch (direction)
            {
                case OverlayNavigation.Up:
                case OverlayNavigation.Down:
                case OverlayNavigation.Right:
                    int start = (int)enchantmentFocused.Value;
                    int step = direction == OverlayNavigation.Up ? -1 : 1;
                    for (int offset = 1; offset <= EnchantmentTopics.Length; offset++)
                    {
                        var choice = (EnchantmentControl)((start + step * offset + EnchantmentTopics.Length) % EnchantmentTopics.Length);
                        if (!EnchantmentControlEnabled(choice))
                            continue;
                        enchantmentFocused = choice;
                        break;
                    }
                    return true;
                case OverlayNavigation.Accept:
                    ActivateEnchantment(enchantmentFocused.Value);
                    return true;
                case OverlayNavigation.Back:
                case OverlayNavigation.Left:
                    if (enchantmentEdits.HasPreview)
                        ActivateEnchantment(EnchantmentControl.Cancel);
                    else
                        enchantmentFocused = null;
                    return true;
                default:
                    return false;
            }
        }

        private bool EnchantmentControlEnabled(EnchantmentControl control)
        {
            if (enchantmentEdits.HasPreview)
                return control == EnchantmentControl.Apply || control == EnchantmentControl.Cancel;
            DeadfireEnchantmentBranch branch = SelectedEnchantmentBranch;
            switch (control)
            {
                case EnchantmentControl.PreviousItem:
                case EnchantmentControl.NextItem: return enchantmentItems.Count > 1;
                case EnchantmentControl.PreviousBranch:
                case EnchantmentControl.NextBranch: return enchantmentBranches.Count > 1;
                case EnchantmentControl.NextPartner: return enchantmentPartners.Count > 1;
                case EnchantmentControl.AddBranch: return branch != null && !branch.IsApplied && branch.UnavailableReason == null;
                case EnchantmentControl.AddBoth: return SelectedEnchantmentPartner != null && (!branch.IsApplied || !SelectedEnchantmentPartner.IsApplied);
                case EnchantmentControl.Refresh: return true;
                case EnchantmentControl.Inspector: return true;
                case EnchantmentControl.RemoveUpgrade: return branch != null && branch.IsApplied;
                case EnchantmentControl.FreeUpgrade: return SelectedEnchantmentItem != null;
                case EnchantmentControl.Undo: return enchantmentEdits.HasUndo;
                default: return false;
            }
        }

        private void ActivateEnchantment(EnchantmentControl control)
        {
            if (!EnchantmentControlEnabled(control))
                return;
            enchantmentFocused = control;
            enchantmentStatus = null;
            switch (control)
            {
                case EnchantmentControl.PreviousItem:
                case EnchantmentControl.NextItem:
                    int itemStep = control == EnchantmentControl.NextItem ? 1 : -1;
                    enchantmentItemIndex = (enchantmentItemIndex + itemStep + enchantmentItems.Count) % enchantmentItems.Count;
                    RefreshEnchantmentBranches(Guid.Empty, Guid.Empty);
                    break;
                case EnchantmentControl.PreviousBranch:
                case EnchantmentControl.NextBranch:
                    int branchStep = control == EnchantmentControl.NextBranch ? 1 : -1;
                    enchantmentBranchIndex = (enchantmentBranchIndex + branchStep + enchantmentBranches.Count) % enchantmentBranches.Count;
                    RefreshEnchantmentPartners(Guid.Empty);
                    break;
                case EnchantmentControl.NextPartner:
                    enchantmentPartnerIndex = (enchantmentPartnerIndex + 1) % enchantmentPartners.Count;
                    break;
                case EnchantmentControl.AddBranch: PreviewEnchantment(false); break;
                case EnchantmentControl.AddBoth: PreviewEnchantment(true); break;
                case EnchantmentControl.Refresh: RefreshEnchantments(); break;
                case EnchantmentControl.Inspector: OpenEquipmentInspector(); break;
                case EnchantmentControl.RemoveUpgrade: CaptainRemoveUpgrade(); break;
                case EnchantmentControl.FreeUpgrade: CaptainFreeUpgrade(); break;
                case EnchantmentControl.Apply:
                    enchantmentEdits.Apply(out enchantmentStatus);
                    enchantmentFocused = EnchantmentControl.Refresh;
                    RefreshEnchantments();
                    break;
                case EnchantmentControl.Cancel:
                    enchantmentEdits.Cancel();
                    enchantmentFocused = EnchantmentControl.Refresh;
                    break;
                case EnchantmentControl.Undo:
                    enchantmentEdits.Undo(out enchantmentStatus);
                    RefreshEnchantments();
                    break;
            }
        }

        private void PreviewEnchantment(bool both)
        {
            Guid item = SelectedEnchantmentItem.ItemId;
            Guid branch = SelectedEnchantmentBranch.RecipeId;
            DeadfireEnchantmentPreview preview;
            bool ready = both
                ? DeadfireEnchantments.TryPreview(item, branch, SelectedEnchantmentPartner.RecipeId, out preview, out enchantmentStatus)
                : DeadfireEnchantments.TryPreview(item, branch, out preview, out enchantmentStatus);
            if (!ready)
                return;
            StageEnchantment(preview);
        }

        private void StageEnchantment(DeadfireEnchantmentPreview preview)
        {
            var current = preview.Change.Before.Target;
            var selected = SelectedEnchantmentItem;
            if (selected != null && selected.ItemId == current.Item.GetUniqueID() &&
                (!ReferenceEquals(selected.CaptainTarget?.Item, current.Item) ||
                !ReferenceEquals(selected.CaptainTarget.Owner, current.Owner) ||
                selected.CaptainTarget.Position != current.Position || selected.CaptainTarget.Slot != current.Slot))
            { enchantmentStatus = "Copy changed. Refresh and select it again."; return; }
            var description = new List<string> { preview.ItemName, DeadfireEnchantments.CaptainEffects(current),
                "Live Undo requires the same copy, owner, slot and effects." };
            if (selected?.ItemId == current.Item.GetUniqueID() && SelectedEnchantmentBranch != null)
            {
                var options = new List<string>();
                foreach (var partner in enchantmentPartners) options.Add(partner.Name);
                description.Add("Compatible partners  ·  " + (options.Count == 0 ? "none" : string.Join(", ", options)));
                foreach (var candidate in enchantmentBranches)
                    if (!candidate.IsApplied && !string.IsNullOrEmpty(candidate.UnavailableReason))
                        description.Add(candidate.Name + "  ·  " + candidate.UnavailableReason);
            }
            if (preview.Additions.Count != 0)
                description.Add(L("enchant.preview.add", "Add {0}", string.Join(", ", preview.Additions)));
            if (preview.Removals.Count != 0)
                description.Add(preview.Additions.Count == 0 ? L("enchant.preview.remove", "Remove {0}", string.Join(", ", preview.Removals)) :
                    L("enchant.preview.replace", "Replace {0}", string.Join(", ", preview.Removals)));
            if (preview.RetainedBranches.Count != 0)
                description.Add(L("enchant.preview.keep", "Keep {0}", string.Join(", ", preview.RetainedBranches)));
            if (!string.IsNullOrEmpty(preview.Notes))
                description.Add(preview.Notes);

            enchantmentEdits.Stage(string.Join("\n", description), (out UndoOverlayEdit restore, out string message) =>
            {
                restore = null;
                if (!DeadfireEnchantments.TryApply(preview, out DeadfireEnchantmentUndo undo, out message))
                    return false;
                message = L("enchant.applied", "Enchantment change applied to {0}.", preview.ItemName);
                restore = (out string undoMessage) =>
                {
                    if (!DeadfireEnchantments.TryUndo(undo, out undoMessage))
                        return false;
                    undoMessage = L("enchant.restored", "Restored the prior enchantments on {0}.", preview.ItemName);
                    return true;
                };
                return true;
            });
            enchantmentFocused = EnchantmentControl.Apply;
            enchantmentScroll = Vector2.zero;
        }

        private void DrawEnchantments(Rect area)
        {
            enchantmentHovered = null;
            if (!IsEnchantmentReady)
            {
                GUI.Label(new Rect(area.x + 14f, area.y + 12f, area.width - 28f, 62f),
                    L("enchant.load", "Load a game to edit enchantments."), helpStyle);
                return;
            }
            if (inspectorOpen)
            {
                DrawEquipmentInspector(area);
                return;
            }

            float width = area.width - 36f;
            float descriptionHeight = enchantmentEdits.HasPreview
                ? helpStyle.CalcHeight(new GUIContent(enchantmentEdits.Description), width)
                : 0f;
            string summary = SelectedEnchantmentItem?.CaptainSummary ?? "";
            float statusHeight = Mathf.Max(42, helpStyle.CalcHeight(new GUIContent(enchantmentStatus ?? ""), width) + 8);
            float summaryHeight = helpStyle.CalcHeight(new GUIContent(summary), width) + 10;
            float contentHeight = enchantmentEdits.HasPreview ? 97f + descriptionHeight : 295f + statusHeight + summaryHeight;
            enchantmentScroll = GUI.BeginScrollView(area, enchantmentScroll, new Rect(0f, 0f, area.width - 18f, contentHeight));
            try
            {
                const float x = 10f;
                if (enchantmentEdits.HasPreview)
                {
                    GUI.Label(new Rect(x, 7f, width, 30f), L("enchant.preview", "Preview enchantments"), headingStyle);
                    GUI.Label(new Rect(x, 42f, width, descriptionHeight), enchantmentEdits.Description, helpStyle);
                    DrawEnchantmentButton(new Rect(x, 50f + descriptionHeight, 84f, 29f), EnchantmentControl.Apply, "Apply");
                    DrawEnchantmentButton(new Rect(x + 91f, 50f + descriptionHeight, 84f, 29f), EnchantmentControl.Cancel, "Cancel");
                    return;
                }
                GUI.Label(new Rect(x, 7f, width, 28f), L("enchant.branches", "Enchantment branches"), headingStyle);
                DrawEnchantmentButton(new Rect(x, 37f, 31f, 27f), EnchantmentControl.PreviousItem, "‹");
                DrawEnchantmentButton(new Rect(x + 36f, 37f, 31f, 27f), EnchantmentControl.NextItem, "›");
                DeadfireEnchantmentItem item = SelectedEnchantmentItem;
                string itemLabel = item == null ? L("enchant.no-items", "No eligible items") : $"{item.Name} · {item.Location}";
                GUI.Label(new Rect(x + 76f, 37f, width - 76f, 27f), itemLabel, bodyStyle);
                if (item != null)
                    DrawEnchantmentSelection(x, width, item);

                DrawEnchantmentButton(new Rect(x, 227f, 82f, 27f), EnchantmentControl.Refresh, "Refresh");
                if (enchantmentEdits.HasUndo)
                    DrawEnchantmentButton(new Rect(x + 88f, 227f, 74f, 27f), EnchantmentControl.Undo, "Undo");
                DrawEnchantmentButton(new Rect(x, 259f, 155f, 27f), EnchantmentControl.Inspector, "Equipment inspector");
                DrawEnchantmentButton(new Rect(x + 170, 227f, width - 170, 27f), EnchantmentControl.RemoveUpgrade, "Remove upgrade");
                DrawEnchantmentButton(new Rect(x + 170, 259f, width - 170, 27f), EnchantmentControl.FreeUpgrade, "Advanced · Free enchantments");
                GUI.Label(new Rect(x, 291f, width, statusHeight), enchantmentStatus, helpStyle);
                GUI.Label(new Rect(x, 291f + statusHeight, width, summaryHeight), summary, helpStyle);
            }
            finally { GUI.EndScrollView(); }
        }

        private void DrawEnchantmentSelection(float x, float width, DeadfireEnchantmentItem item)
        {
            GUI.Label(new Rect(x + 76f, 67f, width - 76f, 23f), $"Item {item.ItemId.ToString("N").Substring(24)}", mutedStyle);
            DrawEnchantmentButton(new Rect(x, 96f, 31f, 27f), EnchantmentControl.PreviousBranch, "‹");
            DrawEnchantmentButton(new Rect(x + 36f, 96f, 31f, 27f), EnchantmentControl.NextBranch, "›");
            DeadfireEnchantmentBranch branch = SelectedEnchantmentBranch;
            if (branch == null)
                return;
            GUI.Label(new Rect(x + 76f, 96f, width - 76f, 27f), BranchLabel(branch), bodyStyle);
            DeadfireEnchantmentBranch partner = SelectedEnchantmentPartner;
            if (partner != null)
            {
                DrawEnchantmentButton(new Rect(x, 129f, 31f, 27f), EnchantmentControl.NextPartner, "›");
                GUI.Label(new Rect(x + 43f, 129f, width - 43f, 27f), $"Paired with {BranchLabel(partner)}", bodyStyle);
            }
            float buttonWidth = Mathf.Min(160f, (width - 8f) / 2f);
            DrawEnchantmentButton(new Rect(x, 161f, buttonWidth, 27f), EnchantmentControl.AddBranch, "Add Branch");
            DrawEnchantmentButton(new Rect(x + buttonWidth + 8f, 161f, buttonWidth, 27f), EnchantmentControl.AddBoth, "Add Both Branches");
            GUI.Label(new Rect(x, 192f, width, 33f), branch.UnavailableReason, helpStyle);
        }

        private static string BranchLabel(DeadfireEnchantmentBranch branch) =>
            branch.IsApplied ? $"{branch.Name} · Applied" : branch.Name;

        private void DrawEnchantmentButton(Rect rect, EnchantmentControl control, string label)
        {
            bool over = rect.Contains(Event.current.mousePosition);
            if (over)
                enchantmentHovered = control;
            bool active = EnchantmentControlEnabled(control);
            Fill(rect, active && (over || (!pointerHelp && enchantmentFocused == control)) ? Selection : Panel);
            bool previous = GUI.enabled;
            bool clicked;
            try
            {
                GUI.enabled = previous && active;
                clicked = GUI.Button(rect, new GUIContent(LocalAction(label, rect, buttonStyle), EnchantmentTopics[(int)control].Description), buttonStyle);
            }
            finally { GUI.enabled = previous; }
            if (clicked)
                ActivateEnchantment(control);
        }
    }
}
