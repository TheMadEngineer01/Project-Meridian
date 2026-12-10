using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using Game;
using Game.GameData;
using UnityEngine;

namespace UnityConsole.Reforged.Deadfire
{
    internal enum DeadfireInventoryCategory
    {
        All,
        Consumables,
        Ingredients,
        Weapons,
        Armor
    }

    internal sealed class DeadfireInventoryItem
    {
        internal DeadfireInventoryItem(Guid itemId, string name, DeadfireInventoryCategory category)
        {
            ItemId = itemId;
            Name = name;
            Category = category;
        }

        internal Guid ItemId { get; }
        internal string Name { get; }
        internal DeadfireInventoryCategory Category { get; }
    }

    internal static partial class DeadfireInventory
    {
        internal const int MaximumQuantityAfterAdd = 10000;
        internal const int MaximumEquipmentPerAdd = 100;

        // Pinned base templates with no default item mods or custom scripts.
        private static readonly HashSet<Guid> PlainEquipment = new HashSet<Guid>
        {
            new Guid("5282f80a-2527-4382-8144-2b80765519bb"), // Estoc
            new Guid("3530e7a2-ec4f-4d5f-a436-53e26ed3e075"), // Great Sword
            new Guid("471b717a-402c-4005-b664-8873dd348023"), // Mace
            new Guid("f1c45417-0b08-4d82-8b71-01b5b2293fec"), // Morning Star
            new Guid("3213c60a-3fa4-48a0-8742-815ed9427b5f"), // Pollaxe
            new Guid("b5924a1b-2194-49a2-ac78-300d80dfa179"), // Rod
            new Guid("9f15c1ec-aa81-4846-82de-165d582bfd57"), // Scepter
            new Guid("2b19eb13-bb2a-4c29-bba7-4dc3258c753d"), // Stiletto
            new Guid("a97a376c-8ad8-4fa5-8dbb-12840414b7d1"), // Sword
            new Guid("af824950-db20-421c-a60c-dd1f7c7a6f08"), // War Hammer
            new Guid("e766b0c9-5b30-4c31-925d-f7cdabcd3b29"), // Breastplate
            new Guid("d67b339f-3d90-4e80-af21-5d8f53decf43"), // Brigandine
            new Guid("a195e1cc-fc5e-4ecd-b138-60d0058fc537"), // Hide Armor
            new Guid("17d1c596-e8a8-4268-a392-97a9ba7d84ba"), // Leather Armor
            new Guid("ed06f45d-c8c6-4323-8382-9c2b2c6402b9"), // Mail Armor
            new Guid("2a1f93f2-832b-4f3b-9e14-3be87d433a52"), // Padded Armor
            new Guid("d5c3f316-0d3c-4e81-b3a4-400001562806"), // Plate Armor
            new Guid("61ffb6a3-beb2-4442-8889-ff1520b670d1")  // Scale Armor
        };

        private static readonly PropertyInfo GrantingProficiency = typeof(Equippable)
            .GetProperty("IsGrantingProficiencyAbility", BindingFlags.Instance | BindingFlags.NonPublic);

        private static List<ItemGameData> eligibleItems;
        private static bool changing;
        private static EditUndo lastUndo;

        internal sealed class EditPreview
        {
            internal readonly InventoryState Before;
            internal int Delta { get; }
            internal int CurrentQuantity => Before.Count;
            internal int ProposedQuantity => CurrentQuantity + Delta;

            internal EditPreview(InventoryState before, int delta)
            {
                Before = before;
                Delta = delta;
            }
        }

        internal sealed class EditUndo
        {
            internal readonly InventoryState Before, After;

            internal EditUndo(InventoryState before, InventoryState after)
            {
                Before = before;
                After = after;
            }
        }

        internal sealed class InventoryState
        {
            internal StashInventory Stash;
            internal ItemGameData Data;
            internal Player Player;
            internal int SceneLoads, Count;
            internal readonly Dictionary<Guid, EquipmentState> Items = new Dictionary<Guid, EquipmentState>();

            internal bool IsCurrent => Player != null && ReferenceEquals(GameState.PlayerCharacter, Player) &&
                GameState.NumSceneLoads == SceneLoads && IsCurrentEquipmentStash(Stash);

            internal bool Matches(InventoryState other)
            {
                if (!ReferenceEquals(Stash, other.Stash) || !ReferenceEquals(Data, other.Data) ||
                    !ReferenceEquals(Player, other.Player) || SceneLoads != other.SceneLoads ||
                    Count != other.Count || Items.Count != other.Items.Count)
                    return false;
                foreach (KeyValuePair<Guid, EquipmentState> entry in Items)
                {
                    if (!other.Items.TryGetValue(entry.Key, out EquipmentState state) || !entry.Value.Matches(state))
                        return false;
                }
                return true;
            }
        }

        // Call on the Unity main thread after the host admits the pinned Deadfire build.
        internal static IReadOnlyList<DeadfireInventoryItem> Search(string query, int limit = 30,
            DeadfireInventoryCategory category = DeadfireInventoryCategory.All)
        {
            if (limit <= 0 || !TryGetStash(out StashInventory stash))
                return Array.Empty<DeadfireInventoryItem>();

            string filter = query?.Trim();
            CompareInfo comparison = CultureInfo.CurrentCulture.CompareInfo;
            var matches = new List<DeadfireInventoryItem>();
            foreach (ItemGameData data in GetCatalog())
            {
                DeadfireInventoryCategory itemCategory = GetCategory(data.FilterType);
                if (category != DeadfireInventoryCategory.All && category != itemCategory)
                    continue;

                string name = data.GetDisplayName();
                if (string.IsNullOrWhiteSpace(name) || !Matches(data, name, filter, comparison))
                    continue;

                if (ReadQuantity(stash, data) >= 0)
                    matches.Add(new DeadfireInventoryItem(data.ID, name, itemCategory));
            }

            matches.Sort((left, right) =>
            {
                int order = comparison.Compare(left.Name, right.Name, CompareOptions.IgnoreCase);
                return order != 0 ? order : left.ItemId.CompareTo(right.ItemId);
            });
            if (matches.Count > limit)
                matches.RemoveRange(limit, matches.Count - limit);
            return matches.AsReadOnly();
        }

        // Zero means an eligible item is absent. A negative result means its quantity is unavailable.
        internal static int GetQuantity(Guid itemId)
        {
            if (itemId == Guid.Empty || !TryGetStash(out StashInventory stash))
                return -1;
            ItemGameData data = ResourceManager.GetGameDataObject<ItemGameData>(itemId);
            return IsEligible(data) ? ReadQuantity(stash, data) : -1;
        }

        internal static bool TryChange(Guid itemId, int delta, out string error)
        {
            return TryChangeCore(itemId, delta, false, out error);
        }

        internal static bool TryPreviewChange(Guid itemId, int delta, out EditPreview preview, out string error)
        {
            preview = null;
            if (!TryReadInventoryState(itemId, out InventoryState state, out error))
                return false;
            if (delta == 0)
                return Refuse("Enter a positive quantity to add or remove.", out error);
            long proposed = (long)state.Count + delta;
            if (proposed < 0)
                return Refuse("The party stash does not contain that many.", out error);
            if (proposed > int.MaxValue)
                return Refuse("The requested quantity exceeds the stash quantity range.", out error);
            if (state.Data is EquippableGameData)
            {
                if (delta > MaximumEquipmentPerAdd)
                    return Refuse("You can add up to " + MaximumEquipmentPerAdd + " pieces per operation.", out error);
                if (delta > 0 && !CanInsertEquipment(state.Stash))
                    return Refuse("The party stash cannot hold this equipment right now.", out error);
            }
            else if (delta > 0 && (proposed > MaximumQuantityAfterAdd ||
                proposed * Math.Abs((long)state.Data.GetValue()) > int.MaxValue))
                return Refuse("Adding that many would exceed the item's supported stash quantity.", out error);

            preview = new EditPreview(state, delta);
            return true;
        }

        internal static bool TryApplyChange(EditPreview preview, out EditUndo undo, out string error)
        {
            undo = null;
            if (!TryReadInventoryState(preview.Before.Data.ID, out InventoryState current, out error))
                return false;
            if (!preview.Before.Matches(current))
                return Refuse("The stash contents changed. Review a new preview.", out error);
            if (!TryChangeCore(preview.Before.Data.ID, preview.Delta, true, out error))
                return false;

            DiscardUndo();
            if (!TryReadInventoryState(preview.Before.Data.ID, out InventoryState after, out error))
                return Refuse("The stash change finished but its undo state could not be verified.", out error);
            undo = lastUndo = new EditUndo(preview.Before, after);
            return true;
        }

        internal static bool TryUndoChange(EditUndo undo, out string error)
        {
            if (undo == null || !ReferenceEquals(lastUndo, undo) || !undo.After.IsCurrent)
                return Refuse("The stash session changed. This edit is no longer available to undo.", out error);
            if (!TryReadInventoryState(undo.After.Data.ID, out InventoryState current, out error))
                return false;
            if (!undo.After.Matches(current))
                return Refuse("The affected stash items changed after Apply. Review the current quantities.", out error);

            var detached = new List<Item>();
            changing = true;
            try
            {
                if (RestoreInventoryState(undo.Before, undo.After, detached))
                {
                    lastUndo = null;
                    error = null;
                    return true;
                }
                bool reverted = RestoreInventoryState(undo.After, undo.Before, detached);
                return Refuse(reverted ? "Deadfire declined Undo. The applied change was preserved."
                    : "Deadfire could not complete Undo. Check the current stash before editing again.", out error);
            }
            finally
            {
                changing = false;
                foreach (Item item in detached)
                {
                    if (lastUndo == null || !undo.Before.Items.ContainsKey(item.GetUniqueID()))
                        DestroyDetached(undo.After.Stash, item);
                }
            }
        }

        internal static void ExpireUndo()
        {
            if (lastUndo != null && (GameState.NumSceneLoads != lastUndo.Before.SceneLoads ||
                !ReferenceEquals(GameState.PlayerCharacter, lastUndo.Before.Player)))
                lastUndo = null;
        }

        internal static void DiscardUndo()
        {
            EditUndo undo = lastUndo;
            lastUndo = null;
            if (undo == null || !undo.After.IsCurrent)
                return;
            foreach (KeyValuePair<Guid, EquipmentState> item in undo.Before.Items)
            {
                if (!undo.After.Items.ContainsKey(item.Key))
                    DestroyDetached(undo.Before.Stash, item.Value.Item);
            }
        }

        private static bool TryReadInventoryState(Guid itemId, out InventoryState state, out string error)
        {
            state = null;
            if (!TryGetStash(out StashInventory stash) || !IsCurrentEquipmentStash(stash))
                return Refuse("The party stash is currently unavailable.", out error);
            ItemGameData data = itemId == Guid.Empty ? null : ResourceManager.GetGameDataObject<ItemGameData>(itemId);
            if (!IsEligible(data))
                return Refuse("Choose an ordinary item from the catalog.", out error);

            var snapshot = new InventoryState
            {
                Stash = stash, Data = data, Player = GameState.PlayerCharacter, SceneLoads = GameState.NumSceneLoads
            };
            if (data is EquippableGameData equipment)
                snapshot.Count = CountEquipment(stash, equipment, snapshot.Items);
            else
            {
                var stacks = new List<Stack>();
                snapshot.Count = Count(stash, itemId, stacks);
                foreach (Stack stack in stacks)
                {
                    Guid id = stack.Item.GetUniqueID();
                    if (id == Guid.Empty || snapshot.Items.ContainsKey(id))
                        return Refuse("Deadfire returned an inconsistent stash item identity.", out error);
                    snapshot.Items.Add(id, new EquipmentState(stack.Item, true));
                }
            }
            if (snapshot.Count < 0)
                return Refuse("The selected stash items cannot be safely identified.", out error);
            state = snapshot;
            error = null;
            return true;
        }

        private static bool RestoreInventoryState(InventoryState target, InventoryState other, List<Item> detached)
        {
            try
            {
                if (!target.IsCurrent || !TryReadInventoryState(target.Data.ID, out InventoryState current, out _))
                    return false;
                foreach (KeyValuePair<Guid, EquipmentState> entry in current.Items)
                {
                    if (!target.Items.ContainsKey(entry.Key) && !other.Items.ContainsKey(entry.Key))
                        return false;
                }
                foreach (KeyValuePair<Guid, EquipmentState> entry in current.Items)
                {
                    EquipmentState existing = entry.Value;
                    int wanted = target.Items.TryGetValue(entry.Key, out EquipmentState prior) ? prior.UnitCount : 0;
                    if (existing.UnitCount <= wanted)
                        continue;
                    if (!existing.Editable || !target.IsCurrent || !target.Stash.Contains(existing.Item) ||
                        !existing.Matches(new EquipmentState(existing.Item, true)))
                        return false;
                    Item removed = target.Stash.RemoveItem(existing.Item, existing.UnitCount - wanted);
                    if (removed == null || removed.Destroyed)
                        return false;
                    detached.Add(removed);
                }
                foreach (EquipmentState prior in target.Items.Values)
                {
                    if (!prior.Editable)
                        continue;
                    Item item = prior.Item;
                    if (!target.IsCurrent || item.Destroyed ||
                        (item.StoredInventory != null && !ReferenceEquals(item.StoredInventory, target.Stash)))
                        return false;
                    if (target.Stash.Contains(item) && prior.Matches(new EquipmentState(item, true)))
                        continue;
                    if (!target.Stash.Contains(item))
                    {
                        if (!CanInsertEquipment(target.Stash))
                            return false;
                        item.StoredInventory = null;
                        item.StackSize = prior.UnitCount;
                        item.Original = false;
                        item.LootedPreviously = true;
                        if (target.Stash.AddItem(item, prior.UiSlot, StackBehavior.DoNotAllowStacking) != null)
                            return false;
                    }
                    else
                        item.StackSize = prior.UnitCount;
                    prior.RestorePlacement();
                }
                return TryReadInventoryState(target.Data.ID, out InventoryState after, out _) && target.Matches(after);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Unity Console Reforged stash Undo could not complete: " + exception.GetType().Name);
                return false;
            }
        }

        private static bool TryChangeCore(Guid itemId, int delta, bool retainRemoved, out string error)
        {
            error = null;
            if (delta == 0)
                return Refuse("Enter a positive quantity to add or remove.", out error);
            if (changing || !TryGetStash(out StashInventory stash))
                return Refuse("The party stash is currently unavailable.", out error);
            if (GameState.InCombat)
                return Refuse("The party stash can be edited after combat ends.", out error);
            if (!stash.IsPlayer || stash.OverrideRedirectToPlayer)
                return Refuse("Deadfire is redirecting items away from this stash.", out error);

            ItemGameData data = itemId == Guid.Empty ? null : ResourceManager.GetGameDataObject<ItemGameData>(itemId);
            if (!IsEligible(data))
                return Refuse("Choose an ordinary item from the catalog.", out error);
            if (data is EquippableGameData equipment)
                return TryChangeEquipment(stash, equipment, delta, retainRemoved, out error);

            var before = new List<Stack>();
            int previous = Count(stash, itemId, before);
            if (previous < 0)
                return Refuse("The stash contains a stack that cannot be changed for this item.", out error);
            long expected = (long)previous + delta;
            if (expected < 0)
                return Refuse("The party stash does not contain that many.", out error);
            if (expected > int.MaxValue)
                return Refuse("The requested quantity exceeds the stash quantity range.", out error);
            if (delta > 0 && (expected > MaximumQuantityAfterAdd ||
                expected * Math.Abs((long)data.GetValue()) > int.MaxValue))
                return Refuse("Adding that many would exceed the item’s supported stash quantity.", out error);

            var detached = new List<Item>(before.Count);
            Item incoming = null;
            bool committed = false;
            changing = true;
            try
            {
                if (delta > 0)
                {
                    // The native stash has unlimited slots and stacks for ordinary non-created items.
                    if (!stash.InfiniteStacking || !stash.GetMaxItems().IsPositiveInfinity)
                        return Refuse("The party stash cannot hold this quantity.", out error);
                    incoming = ItemManager.Allocate(data, false);
                    if (incoming == null)
                        return Refuse("Deadfire could not allocate the selected item.", out error);

                    incoming.StackSize = delta;
                    incoming.Original = false;
                    incoming.LootedPreviously = true;
                    if (GameState.InCombat || !TryGetStash(out StashInventory readyStash) ||
                        !ReferenceEquals(readyStash, stash))
                        return Refuse("The party stash is currently unavailable.", out error);

                    Item remainder = stash.AddItem(incoming);
                    if (remainder != null)
                    {
                        detached.Add(remainder);
                        throw new InvalidOperationException("The stash returned an unaccepted remainder.");
                    }
                }
                else
                {
                    Remove(stash, before, (int)-(long)delta, detached);
                }

                if (!TryGetStash(out StashInventory current) || !ReferenceEquals(current, stash) ||
                    Count(stash, itemId) != expected)
                    throw new InvalidOperationException("The stash did not report the expected quantity.");

                committed = true;
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Unity Console Reforged stash operation failed: " + exception.GetType().Name);
                return Refuse(TryRestore(stash, itemId, previous, before, detached)
                    ? "The stash declined the change. Its previous quantity was restored."
                    : "The stash change could not be verified. Check the current quantity before retrying.",
                    out error);
            }
            finally
            {
                try
                {
                    foreach (Item removed in detached)
                    {
                        if (!committed || !retainRemoved || !before.Exists(state => ReferenceEquals(state.Item, removed)))
                            DestroyDetached(stash, removed);
                    }
                    DestroyDetached(stash, incoming);
                }
                finally
                {
                    changing = false;
                }
            }
        }

        private static bool TryGetStash(out StashInventory stash)
        {
            stash = null;
            if (!GameState.IsMainThread || DeadfireParty.ReadState() != DeadfirePartyState.Ready)
                return false;

            Player player = GameState.PlayerCharacter;
            PlayerInventory inventory = player == null ? null : player.Inventory;
            stash = inventory == null ? null : inventory.StashInventory;
            return stash != null;
        }

        private static List<ItemGameData> GetCatalog()
        {
            if (eligibleItems == null)
            {
                var items = new List<ItemGameData>();
                ResourceManager.GetGameDataObjects(items);
                items.RemoveAll(item => !IsEligible(item));
                eligibleItems = items;
            }
            return eligibleItems;
        }

        private static bool Matches(ItemGameData data, string name, string filter, CompareInfo comparison)
        {
            return string.IsNullOrEmpty(filter) ||
                comparison.IndexOf(name, filter, CompareOptions.IgnoreCase) >= 0 ||
                data.DebugName?.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 ||
                data.ID.ToString("D").IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static DeadfireInventoryCategory GetCategory(ItemFilter itemFilter)
        {
            switch (itemFilter)
            {
                case ItemFilter.Consumables: return DeadfireInventoryCategory.Consumables;
                case ItemFilter.Ingredients: return DeadfireInventoryCategory.Ingredients;
                case ItemFilter.Weapons: return DeadfireInventoryCategory.Weapons;
                case ItemFilter.Armor: return DeadfireInventoryCategory.Armor;
                default: return DeadfireInventoryCategory.All;
            }
        }

        private static bool IsEligible(ItemGameData data)
        {
            if (data == null || data.ID == Guid.Empty || data.ItemComponent == null ||
                data.IsQuestItem || data.IsUnique || data.IsCurrency ||
                data.IsPlaceholder || data.IsAdventuringItem || data.ItemComponent.NeverDropAsLoot ||
                data.DebugName?.IndexOf("Summoned", StringComparison.OrdinalIgnoreCase) >= 0 ||
                data.GetComponent<DataScriptEventComponent>() != null ||
                data.GetComponent<WorldMapPassiveItemComponent>() != null ||
                data.GetComponent<ShipSupplyItemComponent>() != null ||
                data.GetComponent<ShipItemComponent>() != null)
                return false;

            if (data is EquippableGameData equipment)
                return IsPlainEquipmentDefinition(equipment);
            if (data.MaxStackSize <= 1)
                return false;

            if (data.GetType() == typeof(ItemGameData))
                return data.FilterType == ItemFilter.Ingredients && data.IsIngredient;

            return data.GetType() == typeof(ConsumableGameData) && data.FilterType == ItemFilter.Consumables &&
                data is ConsumableGameData consumable && consumable.SpoilHours < 0 &&
                consumable.UsageType == ConsumableUsageType.Fixed && consumable.UsageCount == 1;
        }

        private static bool IsPlainEquipmentDefinition(EquippableGameData data)
        {
            EquippableComponent component = data.EquippableComponent;
            if (!PlainEquipment.Contains(data.ID) || data.MaxStackSize != 1 || data.Components.Count != 3 ||
                component == null || component.CannotUnequip || component.RestrictedToPlayer ||
                component.AttackSummonID != Guid.Empty || component.ItemModsIDs?.Count > 0 ||
                component.RestrictedToClassIDs?.Count > 0 || component.EquipConditionals?.Components?.Count > 0)
                return false;

            if (data.FilterType == ItemFilter.Weapons)
                return data.GetType() == typeof(WeaponGameData) &&
                    data.GetComponent<WeaponComponent>() is WeaponComponent weapon &&
                    !(weapon.StatusEffectsOnLaunchIDs?.Count > 0);
            return data.FilterType == ItemFilter.Armor && data.GetType() == typeof(EquippableGameData) &&
                component.EquipmentSlot == PermittedEquipmentSlot.Armor && data.GetComponent<ArmorComponent>() != null;
        }

        private static int ReadQuantity(StashInventory stash, ItemGameData data)
        {
            return data is EquippableGameData equipment ? CountEquipment(stash, equipment) : Count(stash, data.ID);
        }

        private static int CountEquipment(StashInventory stash, EquippableGameData data,
            Dictionary<Guid, EquipmentState> states = null, List<EquipmentState> editable = null)
        {
            if (GrantingProficiency == null)
                return -1;

            long count = 0;
            foreach (Item item in stash)
            {
                if (item?.ItemData?.ID != data.ID)
                    continue;

                bool canEdit = IsPlainEquipment(item, data) && item.Location == Item.ItemLocation.Stored &&
                    ReferenceEquals(item.StoredInventory, stash);
                if (states != null)
                {
                    Guid id = item.GetUniqueID();
                    if (id == Guid.Empty || states.ContainsKey(id))
                        return -1;
                    states.Add(id, new EquipmentState(item, canEdit));
                    if (canEdit)
                        editable?.Add(states[id]);
                }

                if (canEdit && (count += item.StackSize.Value) > int.MaxValue)
                    return -1;
            }
            return (int)count;
        }

        private static bool IsPlainEquipment(Item item, EquippableGameData data)
        {
            Type expectedType = data is WeaponGameData ? typeof(Weapon) : typeof(Equippable);
            return item is Equippable piece && item.GetType() == expectedType && item.ItemData.ID == data.ID &&
                item.GetUniqueID() != Guid.Empty && !item.Destroyed && !item.Created &&
                !item.IsPlaceholder && !item.LockedVisible && !item.StackSize.IsAnyInfinity && item.StackSize.Value > 0 &&
                string.IsNullOrEmpty(item.OverrideDisplayName) && Onyx.DataObject.IsNullOrEmpty(item.OverrideIconsItem) &&
                ReferenceEquals(piece.EquippedOwner, null) && ReferenceEquals(piece.OwnerEquipment, null) &&
                piece.AttachedItemMods?.Count == 0 && piece.Grimoire == null && piece.Soulbind == null &&
                ReferenceEquals(piece.TalkingItem, null) && !piece.IsSummoned && !piece.NeverDropAsLoot &&
                Onyx.DataObject.IsNullOrEmpty(piece.LootDropAlternativeData) &&
                Onyx.DataObject.IsNullOrEmpty(piece.OverrideAttackSummonItem) &&
                piece.GetDurabilityDamage() == 0f && GrantingProficiency?.GetValue(piece) is bool granting && !granting;
        }

        private static bool TryChangeEquipment(StashInventory stash, EquippableGameData data, int delta, bool retainRemoved,
            out string error)
        {
            var before = new Dictionary<Guid, EquipmentState>();
            var eligible = new List<EquipmentState>();
            int previous = CountEquipment(stash, data, before, eligible);
            if (previous < 0)
                return Refuse("The stash equipment cannot be safely identified.", out error);

            long expectedCount = (long)previous + delta;
            if (expectedCount < 0)
                return Refuse("The party stash does not contain that many.", out error);
            if (delta > MaximumEquipmentPerAdd)
                return Refuse("You can add up to " + MaximumEquipmentPerAdd + " pieces per operation.", out error);
            if (expectedCount > int.MaxValue)
                return Refuse("The requested quantity exceeds the stash quantity range.", out error);

            bool adding = delta > 0;
            if (adding && !CanInsertEquipment(stash))
                return Refuse("The party stash cannot hold this equipment right now.", out error);

            var added = new List<Item>(adding ? delta : 0);
            var removed = new List<EquipmentState>();
            var detached = new List<Item>();
            var expected = new Dictionary<Guid, EquipmentState>(before);
            bool committed = false;
            changing = true;
            try
            {
                if (adding)
                {
                    for (int i = 0; i < delta; i++)
                    {
                        Item item = ItemManager.Allocate(data, false);
                        if (item == null)
                            throw new InvalidOperationException("Deadfire could not allocate the equipment.");
                        added.Add(item);
                        item.StackSize = 1;
                        item.Original = false;
                        item.LootedPreviously = true;
                        if (!IsPlainEquipment(item, data) || item.StoredInventory != null)
                            throw new InvalidOperationException("Deadfire allocated unexpected equipment state.");
                    }

                    foreach (Item item in added)
                    {
                        if (!IsCurrentEquipmentStash(stash) ||
                            stash.AddItem(item, StackBehavior.DoNotAllowStacking) != null ||
                            !stash.Contains(item) || !ReferenceEquals(item.StoredInventory, stash) ||
                            item.Location != Item.ItemLocation.Stored || item.StackSize != 1 || !IsPlainEquipment(item, data))
                            throw new InvalidOperationException("Deadfire could not store a distinct piece of equipment.");
                        expected.Add(item.GetUniqueID(), new EquipmentState(item, true));
                    }
                }
                else
                {
                    int remaining = (int)-(long)delta;
                    for (int index = eligible.Count - 1; index >= 0 && remaining > 0; index--)
                    {
                        EquipmentState state = eligible[index];
                        Item item = state.Item;
                        if (!IsCurrentEquipmentStash(stash) || !stash.Contains(item) ||
                            !IsPlainEquipment(item, data) ||
                            !state.Matches(new EquipmentState(item, true)))
                            throw new InvalidOperationException("Preflighted equipment changed before removal.");

                        // Removal may call a listener after detaching, so record the original reference first.
                        removed.Add(state);
                        int portion = Math.Min(remaining, state.UnitCount);
                        Item split = stash.RemoveItem(item, portion);
                        if (!IsPlainEquipment(split, data) || split.StackSize != portion || stash.Contains(split) ||
                            (split.StoredInventory != null && !ReferenceEquals(split.StoredInventory, stash)))
                            throw new InvalidOperationException("Deadfire could not detach the requested equipment quantity.");

                        int remainingInStack = state.UnitCount - portion;
                        if (remainingInStack == 0)
                        {
                            if (!ReferenceEquals(split, item))
                                throw new InvalidOperationException("Deadfire did not detach the original equipment.");
                            expected.Remove(item.GetUniqueID());
                        }
                        else
                        {
                            if (item.GetUniqueID() == split.GetUniqueID() || !stash.Contains(item))
                                throw new InvalidOperationException("Deadfire did not preserve the remaining equipment.");
                            expected[item.GetUniqueID()] = state.WithQuantity(remainingInStack);
                        }
                        detached.Add(split);
                        remaining -= portion;
                    }
                }

                if (!IsCurrentEquipmentStash(stash) || !MatchesEquipment(stash, data, expected))
                    throw new InvalidOperationException("The stash did not retain the expected equipment instances.");

                committed = true;
                error = null;
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Unity Console Reforged equipment operation failed: " + exception.GetType().Name);
                return Refuse(TryRestoreEquipment(stash, data, before, added, removed)
                    ? "The stash declined the change. Its original equipment was restored."
                    : "The equipment change could not be verified. Check the current quantity before retrying.",
                    out error);
            }
            finally
            {
                try
                {
                    foreach (Item item in added)
                        DestroyDetached(stash, item);
                    foreach (Item item in detached)
                    {
                        // Failed edits retain any detached originals that could not be reattached.
                        if ((committed && !retainRemoved) || !removed.Exists(state => ReferenceEquals(state.Item, item)))
                            DestroyDetached(stash, item);
                    }
                }
                finally
                {
                    changing = false;
                }
            }
        }

        private static bool IsCurrentEquipmentStash(StashInventory stash)
        {
            return !GameState.InCombat && TryGetStash(out StashInventory current) &&
                ReferenceEquals(current, stash) && stash.IsPlayer && !stash.OverrideRedirectToPlayer;
        }

        private static bool CanInsertEquipment(StashInventory stash)
        {
            if (!stash.GetMaxItems().IsPositiveInfinity)
                return false;

            // Native insertion calls RemoveEmpty. Refuse so it cannot clean up unrelated stash entries.
            foreach (Item item in stash)
            {
                if (item == null || item.StackSize == 0)
                    return false;
            }
            return true;
        }

        private static bool MatchesEquipment(StashInventory stash, EquippableGameData data,
            Dictionary<Guid, EquipmentState> expected)
        {
            var actual = new Dictionary<Guid, EquipmentState>();
            if (CountEquipment(stash, data, actual) < 0 || actual.Count != expected.Count)
                return false;

            foreach (KeyValuePair<Guid, EquipmentState> entry in expected)
            {
                if (!actual.TryGetValue(entry.Key, out EquipmentState state) || !entry.Value.Matches(state))
                    return false;
            }
            return true;
        }

        private static bool TryRestoreEquipment(StashInventory stash, EquippableGameData data,
            Dictionary<Guid, EquipmentState> before, List<Item> added, List<EquipmentState> removed)
        {
            try
            {
                if (!TryGetStash(out StashInventory current) || !ReferenceEquals(current, stash) ||
                    !stash.IsPlayer || stash.OverrideRedirectToPlayer)
                    return false;

                foreach (Item item in added)
                {
                    if (stash.Contains(item) && ReferenceEquals(item.StoredInventory, stash) &&
                        item.StackSize == 1 && IsPlainEquipment(item, data))
                        TryEquipmentUndo(() => stash.RemoveItem(item, 1));
                }

                foreach (EquipmentState state in removed)
                {
                    Item item = state.Item;
                    if (!IsPlainEquipment(item, data) ||
                        (item.StoredInventory != null && !ReferenceEquals(item.StoredInventory, stash)) ||
                        item.StackSize.Value > state.UnitCount)
                        continue;

                    if (stash.Contains(item))
                    {
                        if (ReferenceEquals(item.StoredInventory, stash) &&
                            state.WithQuantity(item.StackSize.Value).Matches(new EquipmentState(item, true)))
                            TryEquipmentUndo(() => item.StackSize = state.UnitCount);
                        continue;
                    }
                    if (item.StackSize != state.UnitCount || !CanInsertEquipment(stash))
                        continue;

                    // Native reattachment treats Original items as acquisitions, so restore those flags afterward.
                    item.Original = false;
                    item.LootedPreviously = true;
                    TryEquipmentUndo(() => stash.AddItem(item, state.UiSlot, StackBehavior.DoNotAllowStacking));
                    state.RestorePlacement();
                }
                return MatchesEquipment(stash, data, before);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Unity Console Reforged equipment recovery failed: " + exception.GetType().Name);
                return false;
            }
        }

        private static void TryEquipmentUndo(Action undo)
        {
            try
            {
                undo();
            }
            catch (Exception exception)
            {
                // Native events may throw after the item was already transferred. Inspect the inventory afterward.
                Debug.LogWarning("Unity Console Reforged equipment recovery callback failed: " + exception.GetType().Name);
            }
        }

        private static int Count(StashInventory stash, Guid itemId, List<Stack> stacks = null)
        {
            long result = 0;
            foreach (Item item in stash)
            {
                if (item?.ItemData?.ID != itemId)
                    continue;
                if (!IsOrdinaryStack(stash, item))
                    return -1;

                int quantity = (int)item.StackSize;
                if (quantity <= 0 || (result += quantity) > int.MaxValue)
                    return -1;
                stacks?.Add(new Stack(item, quantity));
            }
            return (int)result;
        }

        private static bool IsOrdinaryStack(BaseInventory stash, Item item)
        {
            if (!ReferenceEquals(item.StoredInventory, stash) || item.Destroyed || item.Created ||
                item.IsPlaceholder || item.StackSize.IsAnyInfinity || !string.IsNullOrEmpty(item.OverrideDisplayName) ||
                !Onyx.DataObject.IsNullOrEmpty(item.OverrideIconsItem))
                return false;

            if (!(item.ItemData is ConsumableGameData))
                return item.GetType() == typeof(Item);

            return item.GetType() == typeof(Consumable) && item is Consumable consumable &&
                consumable.UsesRemaining == consumable.UsageCount && consumable.SpoilTimes != null &&
                consumable.SpoilTimes.Count == 0;
        }

        private static void Remove(StashInventory stash, List<Stack> stacks, int quantity, List<Item> detached)
        {
            for (int index = stacks.Count - 1; index >= 0 && quantity > 0; index--)
            {
                Stack stack = stacks[index];
                if (GameState.InCombat || !stash.Contains(stack.Item) || (int)stack.Item.StackSize != stack.Quantity ||
                    !IsOrdinaryStack(stash, stack.Item))
                    throw new InvalidOperationException("A preflighted stash stack changed.");

                int portion = Math.Min(quantity, stack.Quantity);
                Item removed = stash.RemoveItem(stack.Item, portion);
                if (removed != null)
                    detached.Add(removed);
                if (removed == null || removed.Destroyed || (int)removed.StackSize != portion || stash.Contains(removed))
                    throw new InvalidOperationException("Deadfire could not remove the exact stack quantity.");
                quantity -= portion;
            }
        }

        private static bool TryRestore(StashInventory stash, Guid itemId, int previous, List<Stack> before,
            List<Item> detached)
        {
            try
            {
                if (!TryGetStash(out StashInventory currentStash) || !ReferenceEquals(currentStash, stash))
                    return false;

                var after = new List<Stack>();
                if (Count(stash, itemId, after) < 0)
                    return false;
                foreach (Stack stack in after)
                {
                    int original = before.Find(candidate => ReferenceEquals(candidate.Item, stack.Item)).Quantity;
                    if (stack.Quantity <= original)
                        continue;
                    Item extra = stash.RemoveItem(stack.Item, stack.Quantity - original);
                    if (extra != null)
                        detached.Add(extra);
                }

                foreach (Stack stack in before)
                {
                    if (stash.Contains(stack.Item))
                    {
                        // A partial removal can fail after the native split updates this original stack.
                        if ((int)stack.Item.StackSize < stack.Quantity)
                            stack.Item.StackSize = stack.Quantity;
                    }
                    else if (!stack.Item.Destroyed)
                    {
                        if (stack.Item.StoredInventory != null && !ReferenceEquals(stack.Item.StoredInventory, stash))
                            return false;
                        stack.Item.StoredInventory = null;
                        stack.Item.StackSize = stack.Quantity;
                        Item remainder = stash.AddItem(stack.Item, StackBehavior.DoNotAllowStacking);
                        if (remainder != null)
                            return false;
                    }
                }
                return Count(stash, itemId) == previous;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Unity Console Reforged stash recovery failed: " + exception.GetType().Name);
                return false;
            }
        }

        private static void DestroyDetached(StashInventory stash, Item item)
        {
            if (item == null || item.Destroyed || stash == null || stash.Contains(item) ||
                (item.StoredInventory != null && !ReferenceEquals(item.StoredInventory, stash)))
                return;

            try
            {
                item.StoredInventory = null;
                item.Destroy();
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Unity Console Reforged could not discard a detached item: " + exception.GetType().Name);
            }
        }

        private static bool Refuse(string message, out string error)
        {
            error = message;
            return false;
        }

        private readonly struct Stack
        {
            internal Stack(Item item, int quantity)
            {
                Item = item;
                Quantity = quantity;
            }

            internal Item Item { get; }
            internal int Quantity { get; }
        }

        internal readonly struct EquipmentState
        {
            internal EquipmentState(Item item, bool editable)
            {
                Item = item;
                Editable = editable;
                UiSlot = item.UiSlot;
                ChronologicalIndex = item.ChronologicalIndex;
                Original = item.Original;
                LootedPreviously = item.LootedPreviously;
                Inventory = item.StoredInventory;
                Location = item.Location;
                Quantity = item.StackSize;
            }

            private EquipmentState(EquipmentState state, int quantity)
            {
                Item = state.Item;
                Editable = state.Editable;
                UiSlot = state.UiSlot;
                ChronologicalIndex = state.ChronologicalIndex;
                Original = state.Original;
                LootedPreviously = state.LootedPreviously;
                Inventory = state.Inventory;
                Location = state.Location;
                Quantity = quantity;
            }

            internal Item Item { get; }
            internal int UiSlot { get; }
            internal int UnitCount => Quantity.Value;
            internal bool Editable { get; }
            private int ChronologicalIndex { get; }
            private bool Original { get; }
            private bool LootedPreviously { get; }
            private IItemContainer Inventory { get; }
            private Item.ItemLocation Location { get; }
            private Onyx.OnyxInt Quantity { get; }

            internal EquipmentState WithQuantity(int quantity) => new EquipmentState(this, quantity);

            internal bool Matches(EquipmentState other)
            {
                return ReferenceEquals(Item, other.Item) && Editable == other.Editable &&
                    UiSlot == other.UiSlot && ChronologicalIndex == other.ChronologicalIndex &&
                    Original == other.Original && LootedPreviously == other.LootedPreviously &&
                    ReferenceEquals(Inventory, other.Inventory) && Location == other.Location &&
                    Quantity == other.Quantity;
            }

            internal void RestorePlacement()
            {
                Item.UiSlot = UiSlot;
                Item.ChronologicalIndex = ChronologicalIndex;
                Item.Original = Original;
                Item.LootedPreviously = LootedPreviously;
            }
        }
    }
}
