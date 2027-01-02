using System;
using System.Collections.Generic;
using System.Linq;
using Game;
using Game.GameData;
using UnityEngine;

namespace UnityConsole.Reforged.Deadfire
{
    internal static class DeadfireShipEquipment
    {
        internal sealed class Choice
        {
            internal Guid Id;
            internal string Name;
            internal ShipUpgradeType Type;
        }

        internal sealed class Preview
        {
            internal Player Player;
            internal StashInventory Stash;
            internal ShipUpgradeGameData Data;
            internal int SceneLoads;
            internal string Name;
        }

        internal sealed class Undo
        {
            internal Preview Change;
            internal ShipUpgradeItem Item;
            internal Guid Id;
        }

        internal static IReadOnlyList<Choice> Read()
        {
            if (!TryReadStash(out _, out _))
                return Array.Empty<Choice>();
            var items = new List<ShipUpgradeGameData>();
            ResourceManager.GetGameDataObjects(items);
            var rows = new List<Choice>();
            foreach (ShipUpgradeGameData item in items)
            {
                if (TryName(item, out string name))
                    rows.Add(new Choice { Id = item.ID, Name = name, Type = item.UpgradeType });
            }
            return rows.OrderBy(row => row.Type).ThenBy(row => row.Name, StringComparer.CurrentCulture).ToArray();
        }

        internal static bool TryPreview(Guid id, out Preview preview, out string error)
        {
            preview = null;
            if (!TryReadStash(out StashInventory stash, out error))
                return false;
            ShipUpgradeGameData data = id == Guid.Empty ? null : ResourceManager.GetGameDataObject<ShipUpgradeGameData>(id);
            if (!TryName(data, out string name))
                return Refuse("Choose an ordinary ship upgrade from the equipment catalog.", out error);
            preview = new Preview
            {
                Data = data, Stash = stash, Name = name,
                Player = GameState.PlayerCharacter, SceneLoads = GameState.NumSceneLoads
            };
            return true;
        }

        internal static bool TryApply(Preview change, out Undo undo, out string error)
        {
            undo = null;
            if (!SameContext(change, out error))
                return false;
            Item created = null;
            try
            {
                created = ItemManager.Allocate(change.Data, false);
                if (!(created is ShipUpgradeItem item) || item.GetUniqueID() == Guid.Empty ||
                    item.StoredInventory != null || item.StackSize != 1)
                    return Refuse("Deadfire could not create a distinct piece of ship equipment.", out error);
                item.Original = false;
                item.LootedPreviously = true;
                if (change.Stash.AddItem(item, StackBehavior.DoNotAllowStacking) != null || !Stored(change, item))
                    return Refuse("Deadfire could not confirm the equipment in your party stash.", out error);

                undo = new Undo { Change = change, Item = item, Id = item.GetUniqueID() };
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Reforged could not store ship equipment: " + exception.GetType().Name);
                return Refuse("Deadfire could not store the ship equipment.", out error);
            }
            finally
            {
                if (undo == null && created != null && !created.Destroyed)
                {
                    try
                    {
                        if (change.Stash.Contains(created) && created.StackSize == 1)
                            created = change.Stash.RemoveItem(created, 1);
                        if (created != null && created.StoredInventory == null)
                            created.Destroy();
                    }
                    catch (Exception exception)
                    {
                        Debug.LogWarning("Reforged could not roll back ship equipment: " + exception.GetType().Name);
                    }
                }
            }
        }

        internal static bool TryUndo(Undo undo, out string error)
        {
            if (!SameContext(undo.Change, out error))
                return false;
            if (undo.Item.GetUniqueID() != undo.Id || !Stored(undo.Change, undo.Item))
                return Refuse("The added equipment moved, was equipped, or changed. Its stash undo is unavailable.", out error);
            Item removed = undo.Change.Stash.RemoveItem(undo.Item, 1);
            if (!ReferenceEquals(removed, undo.Item) || undo.Change.Stash.Contains(undo.Item))
                return Refuse("Deadfire could not confirm that the exact equipment was removed.", out error);
            removed.Destroy();
            return true;
        }

        private static bool Stored(Preview change, ShipUpgradeItem item) =>
            !item.Destroyed && item.StackSize == 1 && item.Location == Item.ItemLocation.Stored &&
            ReferenceEquals(item.ShipUpgradeData, change.Data) && ReferenceEquals(item.StoredInventory, change.Stash) &&
            change.Stash.Contains(item);

        private static bool TryName(ShipUpgradeGameData data, out string name)
        {
            name = null;
            if (Onyx.DataObject.IsNullOrEmpty(data) || data.ID == Guid.Empty || data.IsQuestItem || data.Value <= 0 ||
                data.UpgradeType == ShipUpgradeType.None)
                return false;
            ShipSlotUpgradePair[] placeholders = GlobalShipSettingsGameData.Instance?.SlotPlaceholderItems;
            if (placeholders == null || placeholders.Any(slot => slot != null && slot.UpgradeID == data.ID))
                return false;
            name = data.GetUpgradeDisplayName();
            return !string.IsNullOrWhiteSpace(name) && !name.StartsWith("*", StringComparison.Ordinal);
        }

        private static bool TryReadStash(out StashInventory stash, out string error)
        {
            stash = null;
            if (!GameState.IsMainThread || DeadfireParty.ReadState() != DeadfirePartyState.Ready ||
                GameState.PlayerCharacter == null || GameState.InCombat || GameState.IsCutsceneOrConversationRunning() ||
                ShipDuelManager.IsInCombatEncounter() || ShipManager.Instance?.GetActivePlayerShip()?.IsPlayerShip != true)
                return Refuse("Use ship equipment on an active player ship outside encounters.", out error);
            stash = GameState.PlayerCharacter.Inventory?.StashInventory;
            if (stash == null)
                return Refuse("The party stash is unavailable.", out error);
            error = null;
            return true;
        }

        private static bool SameContext(Preview change, out string error)
        {
            if (!TryReadStash(out StashInventory stash, out error))
                return false;
            if (!ReferenceEquals(stash, change.Stash) || !ReferenceEquals(GameState.PlayerCharacter, change.Player) ||
                GameState.NumSceneLoads != change.SceneLoads)
                return Refuse("The party stash changed. Review its current equipment.", out error);
            return true;
        }

        private static bool Refuse(string message, out string error)
        {
            error = message;
            return false;
        }
    }
}
