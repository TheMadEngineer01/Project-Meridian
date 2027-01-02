using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Game;
using Game.GameData;
using UnityEngine;

namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class DeadfireInventory
    {
        private static readonly FieldInfo PrioritizedInventory = typeof(PlayerInventory)
            .GetField("m_prioritizedInventory", BindingFlags.Instance | BindingFlags.NonPublic);

        internal sealed class PersonalInventory
        {
            internal PersonalInventory(PartyMember owner, Inventory inventory)
            {
                Owner = owner;
                Container = inventory;
                Name = CharacterStatsUtility.Name(owner.gameObject);
            }
            internal PartyMember Owner { get; }
            internal Inventory Container { get; }
            internal string Name { get; private set; }

            internal void Distinguish()
            {
                var stats = Owner.GetComponent<CharacterStats>();
                string title = stats == null ? null : stats.CharacterClassTitle + " " + stats.Level;
                Name = RecipientLabel(Name, title, Owner.GetInstanceID());
            }
        }

        // Names are for presentation only. The live component ID is stable across a party reorder.
        private static string RecipientLabel(string name, string title, int instance) =>
            name + (string.IsNullOrWhiteSpace(title) ? "" : " · " + title) + " #" + instance.ToString("X");

        internal sealed class TransferPreview
        {
            internal TransferPreview(DeadfireStoryContext context, PersonalInventory personal, StashInventory stash,
                bool toStash, Item item, int quantity, Dictionary<Item, int> source, Dictionary<Item, int> destination)
            {
                Context = context;
                Personal = personal;
                Stash = stash;
                ToStash = toStash;
                Item = item;
                Quantity = quantity;
                SourceBefore = source;
                DestinationBefore = destination;
                string itemName = item.GetName(Gender.Male);
                Description = toStash
                    ? $"Move {quantity} × {itemName} from {personal.Name}'s inventory to the party stash."
                    : $"Move {quantity} × {itemName} from the party stash to {personal.Name}'s inventory.";
                int first = source.Values.Sum(), last = destination.Values.Sum();
                Description += $"\nSource slot {item.UiSlot}  ·  {first} → {first - quantity}   /   Destination {last} → {last + quantity}." +
                    "\nThis move creates a separate stack. Undo requires a reload and discards later progress.";
            }
            internal DeadfireStoryContext Context { get; }
            internal PersonalInventory Personal { get; }
            internal StashInventory Stash { get; }
            internal bool ToStash { get; }
            internal Item Item { get; }
            internal Guid Definition => Item.ItemData.ID;
            internal int Quantity { get; }
            internal BaseInventory Source => ToStash ? (BaseInventory)Personal.Container : Stash;
            internal BaseInventory Destination => ToStash ? (BaseInventory)Stash : Personal.Container;
            internal Dictionary<Item, int> SourceBefore { get; }
            internal Dictionary<Item, int> DestinationBefore { get; }
            internal string Description { get; }
        }

        internal static IReadOnlyList<PersonalInventory> ReadPersonalInventories()
        {
            if (!GameState.IsMainThread || DeadfireParty.ReadState() != DeadfirePartyState.Ready || !PartyManager.Instance)
                return Array.Empty<PersonalInventory>();
            var rows = new List<PersonalInventory>();
            foreach (PartyMember member in PartyManager.Instance.GetActivePartyMembers())
            {
                if (!member || member.IsDead)
                    continue;
                Inventory inventory = member.GetComponent<Inventory>();
                if (inventory)
                    rows.Add(new PersonalInventory(member, inventory));
            }
            foreach (var names in rows.GroupBy(r => r.Name, StringComparer.OrdinalIgnoreCase))
                if (names.Count() > 1)
                    foreach (var row in names) row.Distinguish();
            return rows;
        }

        internal static bool TryPreviewTransfer(Guid definition, PersonalInventory personal, bool toStash, int quantity,
            out TransferPreview preview, out string error)
        {
            preview = null;
            if (!DeadfireStoryContext.TryRead(out DeadfireStoryContext context, out error))
                return false;
            if (personal == null || !IsCurrentPersonalInventory(personal) ||
                !TryGetStash(out StashInventory stash) || quantity < 1)
                return Refuse("Select a positive quantity and an active party member's inventory.", out error);
            ItemGameData data = ResourceManager.GetGameDataObject<ItemGameData>(definition);
            if (!IsEligible(data))
                return Refuse("Select an ordinary catalog item for transfer.", out error);
            BaseInventory from = toStash ? (BaseInventory)personal.Container : stash;
            BaseInventory to = toStash ? (BaseInventory)stash : personal.Container;
            if (!DestinationAccepts(to, data))
                return Refuse("Deadfire routes this item to the stash or is prioritizing a different inventory.", out error);
            if (to.GetFreeSpace() <= 0)
                return Refuse("The destination has no free inventory slot.", out error);
            Dictionary<Item, int> source = ReadTransferStacks(from, definition);
            Dictionary<Item, int> destination = ReadTransferStacks(to, definition);
            foreach (KeyValuePair<Item, int> entry in source)
            {
                Item item = entry.Key;
                if (entry.Value < quantity || (!toStash && item.MaxStackSize < quantity) || !IsTransferable(from, item))
                    continue;
                preview = new TransferPreview(context, personal, stash, toStash, item, quantity, source, destination);
                error = null;
                return true;
            }
            return Refuse("Choose a quantity from one ordinary source stack that fits one destination slot.", out error);
        }

        internal static int GetPersonalQuantity(Guid definition, PersonalInventory personal)
        {
            if (personal == null || !IsCurrentPersonalInventory(personal))
                return -1;
            long count = ReadTransferStacks(personal.Container, definition)
                .Where(pair => IsTransferable(personal.Container, pair.Key)).Sum(pair => (long)pair.Value);
            return count > int.MaxValue ? -1 : (int)count;
        }

        internal static IEnumerator ApplyTransfer(TransferPreview preview, Action<DeadfireTravelCheckpoint, string> completed)
        {
            if (!TransferIsCurrent(preview))
            {
                completed?.Invoke(null, "The item or inventory changed after preview.");
                yield break;
            }
            DeadfireTravelCheckpoint checkpoint = null;
            string error = null;
            yield return DeadfireTravel.CreateCheckpoint("Before inventory transfer", (saved, failure) =>
            {
                checkpoint = saved;
                error = failure;
            });
            if (checkpoint == null)
            {
                completed?.Invoke(null, error ?? "The native checkpoint could not be verified.");
                yield break;
            }
            if (!preview.Context.Matches(checkpoint) || !TransferIsCurrent(preview))
            {
                completed?.Invoke(checkpoint, "The item or inventory changed while the checkpoint was being created.");
                yield break;
            }
            try
            {
                Item moved = preview.Source.RemoveItem(preview.Item, preview.Quantity);
                if (moved == null || moved.StackSize != preview.Quantity ||
                    preview.Destination.AddItem(moved, StackBehavior.DoNotAllowStacking) != null ||
                    !VerifyTransfer(preview, moved))
                    error = "Deadfire did not report the expected transfer. Restore the checkpoint to recover both inventories.";
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Reforged inventory transfer failed: " + exception.GetType().Name);
                error = "Deadfire interrupted the transfer. Restore the checkpoint to recover both inventories.";
            }
            completed?.Invoke(checkpoint, error);
        }

        private static bool TransferIsCurrent(TransferPreview preview) =>
            preview != null && DeadfireStoryContext.TryRead(out DeadfireStoryContext context, out _) &&
            preview.Context.Matches(context) && IsCurrentPersonalInventory(preview.Personal) &&
            TryGetStash(out StashInventory stash) && ReferenceEquals(stash, preview.Stash) &&
            preview.Destination.GetFreeSpace() > 0 && DestinationAccepts(preview.Destination, preview.Item.ItemData) &&
            IsTransferable(preview.Source, preview.Item) &&
            SameTransferStacks(preview.SourceBefore, ReadTransferStacks(preview.Source, preview.Definition)) &&
            SameTransferStacks(preview.DestinationBefore, ReadTransferStacks(preview.Destination, preview.Definition));

        private static bool VerifyTransfer(TransferPreview preview, Item moved)
        {
            if (!IsTransferable(preview.Destination, moved) || !preview.Destination.Contains(moved))
                return false;
            int remaining = preview.SourceBefore[preview.Item] - preview.Quantity;
            var source = new Dictionary<Item, int>(preview.SourceBefore);
            if (remaining == 0)
            {
                if (!ReferenceEquals(moved, preview.Item))
                    return false;
                source.Remove(preview.Item);
            }
            else
            {
                if (ReferenceEquals(moved, preview.Item) || moved.GetUniqueID() == preview.Item.GetUniqueID())
                    return false;
                source[preview.Item] = remaining;
            }
            var destination = new Dictionary<Item, int>(preview.DestinationBefore) { { moved, preview.Quantity } };
            return SameTransferStacks(source, ReadTransferStacks(preview.Source, preview.Definition)) &&
                SameTransferStacks(destination, ReadTransferStacks(preview.Destination, preview.Definition));
        }

        private static bool IsCurrentPersonalInventory(PersonalInventory personal) =>
            GameState.IsMainThread && PartyManager.Instance && personal.Owner && !personal.Owner.IsDead &&
            personal.Container && ReferenceEquals(personal.Container, personal.Owner.GetComponent<Inventory>()) &&
            PartyManager.Instance.GetActivePartyMembers().Contains(personal.Owner);

        private static bool DestinationAccepts(BaseInventory destination, ItemGameData data)
        {
            if (!(destination is Inventory))
                return true;
            if (BaseInventory.IsRedirectIngredient(data))
                return false;
            if (!(destination is PlayerInventory player))
                return true;
            return PrioritizedInventory != null && ReferenceEquals(PrioritizedInventory.GetValue(player), null);
        }

        private static Dictionary<Item, int> ReadTransferStacks(BaseInventory inventory, Guid definition)
        {
            var result = new Dictionary<Item, int>();
            foreach (Item item in inventory)
            {
                if (item?.ItemData?.ID == definition && !item.StackSize.IsAnyInfinity)
                    result.Add(item, item.StackSize.Value);
            }
            return result;
        }

        private static bool SameTransferStacks(Dictionary<Item, int> left, Dictionary<Item, int> right) =>
            left.Count == right.Count && left.All(pair => right.TryGetValue(pair.Key, out int quantity) && quantity == pair.Value);

        private static bool IsTransferable(BaseInventory inventory, Item item) =>
            item != null && item.Location == Item.ItemLocation.Stored && ReferenceEquals(inventory, item.StoredInventory) &&
            item.GetUniqueID() != Guid.Empty && !item.LockedVisible && !item.StackSize.IsAnyInfinity &&
            (item.ItemData is EquippableGameData equip ? IsPlainEquipment(item, equip) : IsOrdinaryStack(inventory, item));
    }
}
