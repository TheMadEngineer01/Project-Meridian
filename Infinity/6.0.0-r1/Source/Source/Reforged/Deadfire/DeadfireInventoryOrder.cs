using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Game;
using Game.GameData;
using UnityEngine;

namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class DeadfireInventory
    {
        private static readonly ItemFilter[] InventoryFilterOrder = {
            ItemFilter.Weapons, ItemFilter.Armor, ItemFilter.Clothing, ItemFilter.Consumables, ItemFilter.Ingredients,
            ItemFilter.Quest, ItemFilter.Misc, ItemFilter.Artifact, ItemFilter.FoodOrDrink, ItemFilter.ShipSails,
            ItemFilter.ShipHulls, ItemFilter.ShipFlags, ItemFilter.ShipCannons, ItemFilter.ShipUpgrades,
            ItemFilter.ShipPermanentUpgrades, ItemFilter.ShipCrew
        };

        internal sealed class OrderPreview
        {
            internal OrderPreview(DeadfireStoryContext context, BaseInventory inventory, PersonalInventory personal,
                bool compress, OrderedItem[] before, OrderedItem[] desired)
            {
                Context = context;
                Inventory = inventory;
                Personal = personal;
                Compress = compress;
                Before = before;
                Desired = desired;
                string container = personal == null ? "the party stash" : $"{personal.Name}'s inventory";
                Description = compress ? $"Close empty slot gaps in {container} while retaining the visible item sequence."
                    : $"Sort {container} by quality, category, equipment type, and value.";
                Description += "\n" + before.Length + " slots reviewed. No stacks merged. Live Undo requires the same items and order.";
            }
            internal DeadfireStoryContext Context { get; }
            internal BaseInventory Inventory { get; }
            internal PersonalInventory Personal { get; }
            internal bool Compress { get; }
            internal OrderedItem[] Before { get; }
            internal OrderedItem[] Desired { get; }
            internal string Description { get; }
        }

        internal readonly struct OrderedItem
        {
            internal OrderedItem(Item item)
            {
                Item = item;
                Id = item.GetUniqueID();
                Definition = item.ItemData.ID;
                Slot = item.UiSlot;
                Quantity = item.StackSize;
            }
            internal Item Item { get; }
            internal Guid Id { get; }
            internal Guid Definition { get; }
            internal int Slot { get; }
            internal Onyx.OnyxInt Quantity { get; }
            internal bool Matches(OrderedItem current, int slot) => ReferenceEquals(Item, current.Item) &&
                Id == current.Id && Definition == current.Definition && Quantity == current.Quantity && slot == current.Slot;
        }

        internal static bool TryPreviewOrder(PersonalInventory personal, bool compress, out OrderPreview preview, out string error)
        {
            preview = null;
            if (!DeadfireStoryContext.TryRead(out DeadfireStoryContext context, out error))
                return false;
            BaseInventory inventory = ReadOrderContainer(personal);
            if (!TryReadOrder(inventory, out OrderedItem[] before))
                return Refuse("The inventory contains entries or slots Deadfire cannot safely reorder.", out error);
            if (!TryPlanOrder(before, compress, out OrderedItem[] desired))
                return Refuse("Deadfire could not compare all items in this inventory.", out error);
            if (OrderedAs(before, desired, true))
                return Refuse("This inventory already has that slot order.", out error);
            preview = new OrderPreview(context, inventory, personal, compress, before, desired);
            error = null;
            return true;
        }

        internal static IEnumerator ApplyOrder(OrderPreview preview, Action<DeadfireTravelCheckpoint, string> completed)
        {
            if (!OrderIsCurrent(preview))
            {
                completed?.Invoke(null, "The inventory or slot order changed after preview.");
                yield break;
            }
            DeadfireTravelCheckpoint checkpoint = null;
            string error = null;
            yield return DeadfireTravel.CreateCheckpoint("Before inventory reorder", (saved, failure) =>
            {
                checkpoint = saved;
                error = failure;
            });
            if (checkpoint == null)
            {
                completed?.Invoke(null, error ?? "The native checkpoint could not be verified.");
                yield break;
            }
            if (!preview.Context.Matches(checkpoint) || !OrderIsCurrent(preview))
            {
                completed?.Invoke(checkpoint, "The inventory or slot order changed while the checkpoint was created.");
                yield break;
            }
            try
            {
                // Unassigned stash entries share -1. Native CompressSlots does not preserve the
                // relative order of equal slots, so use the same native slot-writing path with a
                // stable planned permutation whenever the source contains ties.
                if (preview.Compress && preview.Before.Select(entry => entry.Slot).Distinct().Count() == preview.Before.Length)
                    preview.Inventory.CompressSlots();
                else
                    SetNativeOrder(preview.Inventory, preview.Desired, false);
                if (!TryReadOrder(preview.Inventory, out OrderedItem[] after) || !OrderedAs(after, preview.Desired, true))
                    error = "Deadfire did not report the expected slot order. Restore the checkpoint for the previous inventory.";
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Reforged inventory order failed: " + exception.GetType().Name);
                error = "Deadfire interrupted the reorder. Restore the checkpoint for the previous inventory.";
            }
            completed?.Invoke(checkpoint, error);
        }

        internal static bool TryUndoOrder(OrderPreview applied, out string error)
        {
            if (applied == null || !DeadfireStoryContext.TryRead(out DeadfireStoryContext context, out _) ||
                !applied.Context.Matches(context) || !ReferenceEquals(applied.Inventory, ReadOrderContainer(applied.Personal)) ||
                !TryReadOrder(applied.Inventory, out OrderedItem[] current) || !OrderedAs(current, applied.Desired, true))
                return Refuse("The inventory no longer matches the completed reorder. Use the native checkpoint for save recovery.", out error);
            try
            {
                SetNativeOrder(applied.Inventory, applied.Before, true);
                if (TryReadOrder(applied.Inventory, out OrderedItem[] restored) && OrderedAs(restored, applied.Before, false))
                {
                    error = null;
                    return true;
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Reforged inventory undo failed: " + exception.GetType().Name);
            }
            return Refuse("Deadfire could not verify the original order. Use the native checkpoint for save recovery.", out error);
        }

        private static void SetNativeOrder(BaseInventory inventory, OrderedItem[] expected, bool restoreSlots)
        {
            var positions = new Dictionary<Item, int>();
            for (int index = 0; index < expected.Length; index++)
                positions.Add(expected[index].Item, index);
            inventory.Sort((left, right) => positions[left].CompareTo(positions[right]));
            if (!restoreSlots)
                return;
            // Native Sort assigns contiguous slots. An exact Undo also restores the original
            // signed slot on each of these same live items, including unassigned and tied slots.
            foreach (OrderedItem entry in expected)
                entry.Item.UiSlot = entry.Slot;
        }

        private static BaseInventory ReadOrderContainer(PersonalInventory personal)
        {
            if (personal != null)
                return IsCurrentPersonalInventory(personal) ? personal.Container : null;
            return TryGetStash(out StashInventory stash) ? stash : null;
        }

        private static bool OrderIsCurrent(OrderPreview preview) =>
            preview != null && DeadfireStoryContext.TryRead(out DeadfireStoryContext context, out _) &&
            preview.Context.Matches(context) && ReferenceEquals(preview.Inventory, ReadOrderContainer(preview.Personal)) &&
            TryReadOrder(preview.Inventory, out OrderedItem[] current) && OrderedAs(current, preview.Before, false) &&
            TryPlanOrder(current, preview.Compress, out OrderedItem[] desired) && OrderedAs(desired, preview.Desired, false);

        private static bool TryPlanOrder(OrderedItem[] before, bool compress, out OrderedItem[] desired)
        {
            try
            {
                desired = compress ? before.OrderBy(entry => entry.Slot).ToArray()
                    : before.OrderByDescending(entry => ItemQuality(entry.Item))
                        .ThenBy(entry => ItemTypeOrder(entry.Item))
                        .ThenBy(entry => (int)entry.Item.ItemData.FilterType)
                        .ThenBy(entry => EquipmentTypeOrder(entry.Item))
                        .ThenByDescending(entry => SingleItemValue(entry.Item))
                        .ThenBy(entry => entry.Slot).ToArray();
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Reforged inventory comparison failed: " + exception.GetType().Name);
                desired = null;
                return false;
            }
        }

        private static bool TryReadOrder(BaseInventory inventory, out OrderedItem[] order)
        {
            order = null;
            if (inventory == null)
                return false;
            var found = new List<OrderedItem>();
            var ids = new HashSet<Guid>();
            foreach (Item item in inventory)
            {
                if (item == null || item.Destroyed || item.Location != Item.ItemLocation.Stored ||
                    !ReferenceEquals(inventory, item.StoredInventory) || Onyx.DataObject.IsNullOrEmpty(item.ItemData) ||
                    item.StackSize <= 0 || item.GetUniqueID() == Guid.Empty || !ids.Add(item.GetUniqueID()))
                    return false;
                found.Add(new OrderedItem(item));
            }
            order = found.ToArray();
            return true;
        }

        private static bool OrderedAs(OrderedItem[] actual, OrderedItem[] expected, bool contiguous)
        {
            if (actual.Length != expected.Length)
                return false;
            for (int index = 0; index < actual.Length; index++)
            {
                if (!expected[index].Matches(actual[index], contiguous ? index : expected[index].Slot))
                    return false;
            }
            return true;
        }

        private static int ItemQuality(Item item) => item is Equippable equipment
            ? equipment.AttachedItemMods?.FirstOrDefault(mod => mod != null && mod.IsQualityMod)?.ItemModData?.Cost ?? 0
            : -1;
        private static int ItemTypeOrder(Item item)
        {
            int index = Array.IndexOf(InventoryFilterOrder, item.ItemData.FilterType);
            return index < 0 ? InventoryFilterOrder.Length : index;
        }
        private static int EquipmentTypeOrder(Item item) =>
            item.ItemData is WeaponGameData weapon ? -(int)weapon.EquipmentType :
            item.ItemData is EquippableGameData equipment ? (int)equipment.EquipmentSlot : 0;
        private static int SingleItemValue(Item item)
        {
            Onyx.OnyxInt value = item.GetSingleItemValue();
            return value.IsAnyInfinity ? int.MaxValue : value.Value;
        }
    }
}
