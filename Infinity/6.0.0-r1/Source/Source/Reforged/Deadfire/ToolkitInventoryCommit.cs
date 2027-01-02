using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Game;
using Game.GameData;
using static UnityConsole.Reforged.UI.OverlayLocalization;

namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class DeadfireInventory
    {
        private static bool IsolateNewGear(BatchLine line, Equippable item)
        {
            if (item.EquippedOwner != null || item.OwnerEquipment != null || item.IsSummoned || item.GetUniqueID() == Guid.Empty ||
                item.Soulbind?.IsBound == true || line.Entry.Bound && item.Soulbind == null) return false;
            var data = (EquippableGameData)line.Entry.Data;
            var ids = data.EquippableComponent.ItemModsIDs;
            if (ids != null && ids.Any(id => !item.AttachedItemMods.Any(mod => mod.ItemModData.ID == id))) return false;
            if (line.Quality == null) return true;
            if (line.Entry.Special || !ItemModManager.IsModQualityMod(line.Quality) ||
                !QualityOptions(line.Entry.Category).Contains(line.Quality)) return false;
            var quality = item.AttachedItemMods.Where(m => m.IsQualityMod).Select(m => m.ItemModData).ToArray();
            if (quality.Length > 1) return false;
            if (quality.Length == 1)
            {
                if (quality[0].ID == line.Quality.ID) return true;
                if (!item.DestroyFirstMod(quality[0])) return false;
            }
            return item.AttachItemMod(line.Quality) && item.AttachedItemMods.Count(m => m.IsQualityMod) == 1 &&
                item.AttachedItemMods.Any(m => m.ItemModData.ID == line.Quality.ID);
        }

        private sealed class ReceiptFailure : Exception { }

        private static bool NeedsReceipt(BatchLine line) => line.Delta > 0 && line.Store is StashInventory &&
            line.Entry.Special && line.Entry.Data is EquippableGameData;

        // Required receipts are processed before other edits, including personal-inventory additions.
        // Only reverse these exact newly allocated, unstacked native objects. Never search by template.
        private static bool UndoReceiptWrites(Batch batch, List<CopyReceipt> added)
        {
            try
            {
                if (!IsCurrentEquipmentStash(batch.Stash) || !CheckWinter(batch, false)) return false;
                for (int i = added.Count - 1; i >= 0; --i)
                {
                    var note = added[i];
                    var item = note.Item;
                    var store = note.Store;
                    if (!ReferenceEquals(GameState.PlayerCharacter, note.Player) || note.Session != note.Player.SessionID ||
                        note.Scene != GameState.NumSceneLoads || !ReferenceEquals(store, batch.Stash) ||
                        !StoredIn(store, item) || !store.Contains(item) || item.StackSize != 1 || item.Original ||
                        !item.LootedPreviously || Stamp(item) != note.State || !(item is Equippable gear) ||
                        gear.EquippedOwner != null || gear.OwnerEquipment != null || gear.Soulbind?.IsBound == true ||
                        batch.Before[store].All.ContainsKey(item.GetUniqueID())) return false;
                    Guid id = item.GetUniqueID();
                    Item removed = store.RemoveItem(item, 1);
                    if (!ReferenceEquals(item, removed) || store.Contains(item) || removed.StackSize != 1 ||
                        removed.StoredInventory != null && !ReferenceEquals(removed.StoredInventory, store)) return false;
                    if (Copies.TryGetValue(id, out var existing) && ReferenceEquals(existing, note)) Copies.Remove(id);
                    removed.StoredInventory = null;
                    removed.Destroy();
                }
                if (!batch.Before.All(p => p.Value.Current(p.Key)) || !CheckWinter(batch, false)) return false;
                batch.Verified = 0;
                return true;
            }
            catch (Exception) { return false; }
        }

        private static bool AddIncoming(Batch batch, BatchLine line, List<CopyReceipt> added)
        {
            if (batch.Recovery) return InsertRecovery(batch, line);
            ItemGameData data = line.Entry.Data;
            bool gear = data is EquippableGameData;
            int remaining = line.Delta;
            while (remaining > 0)
            {
                if (!IsCurrentEquipmentStash(batch.Stash) || !DestinationAccepts(line.Store, data)) return false;
                int amount = gear ? 1 : line.Store.InfiniteStacking ? remaining : Math.Min(remaining, data.MaxStackSize);
                int prior = TotalStored(line.Store, data.ID);
                if (prior < 0 || prior > MaximumQuantityAfterAdd - amount) return false;
                Item item = ItemManager.Allocate(data, false);
                if (item == null) return false;
                bool sent = false;
                try
                {
                    // Native collection scripts only run on first acquisition. A copy must never claim a reward.
                    item.Original = false;
                    item.LootedPreviously = true;
                    item.StackSize = amount;
                    if (!item.LootedPreviously || item.Original || item.StoredInventory != null || item.Destroyed ||
                        item.GetUniqueID() == Guid.Empty || !ReferenceEquals(item.ItemData, data) ||
                        gear && (!(item is Equippable piece) || !IsolateNewGear(line, piece))) return false;
                    if (!gear && !CanReceive(line.Store, item, amount)) return false;
                    if (gear && FreeSlots(line.Store) < 1) return false;
                    if (line.Store.AddItem(item, gear ? StackBehavior.DoNotAllowStacking : StackBehavior.AllowStacking) != null)
                        return false;
                    sent = true;
                    if (TotalStored(line.Store, data.ID) != prior + amount || !CheckWinter(batch, false) ||
                        gear && (!StoredIn(line.Store, item) || item.StackSize != 1 || !item.LootedPreviously)) return false;
                    if (line.Entry.Special && gear)
                    {
                        var player = GameState.PlayerCharacter;
                        var note = new CopyReceipt { Item = item, Store = line.Store, State = Stamp(item),
                            Player = player, Session = player.SessionID, Scene = GameState.NumSceneLoads };
                        if (NeedsReceipt(line))
                        {
                            added.Add(note);
                            if (!CopyFile(item, line.Store, true)) throw new ReceiptFailure();
                        }
                        Copies.Add(item.GetUniqueID(), note);
                    }
                    remaining -= amount;
                    batch.Verified += amount;
                }
                finally
                {
                    if (!sent && !item.Destroyed && item.StoredInventory == null) item.Destroy();
                }
            }
            return true;
        }

        private static bool CanReceive(BaseInventory store, Item item, int amount) =>
            CapacityFor(store, item, amount) >= amount;

        private static int CapacityFor(BaseInventory store, Item incoming, int maximum)
        {
            if (maximum <= 0 || !DestinationAccepts(store, incoming.ItemData)) return 0;
            int maxStack = store.InfiniteStacking ? int.MaxValue : Math.Max(1, incoming.MaxStackSize);
            long room = (long)FreeSlots(store) * maxStack;
            if (room >= maximum) return maximum;
            foreach (Item current in store)
            {
                if (StoredIn(store, current) && !ReferenceEquals(incoming, current) && Item.ItemsCanStack(current, incoming))
                    room += Math.Max(0, maxStack - current.StackSize.Value);
                if (room >= maximum) return maximum;
            }
            return (int)room;
        }

        private static bool RemoveExisting(Batch batch, BatchLine line)
        {
            if (line.Existing == null || line.Existing.GetUniqueID() != line.Identity ||
                !CanRemoveCopy(line.Entry, line.Store, line.Existing, line.Quality) || line.Existing.StackSize < -line.Delta)
                return false;
            int prior = TotalStored(line.Store, line.Entry.Data.ID);
            if (prior < -line.Delta) return false;
            Item detached = line.Store.RemoveItem(line.Existing, -line.Delta);
            // RemoveItem detaches the list entry, but retains the previous inventory pointer, also for splits.
            if (detached == null || detached.StackSize != -line.Delta || line.Store.Contains(detached) ||
                detached.StoredInventory != null && !ReferenceEquals(detached.StoredInventory, line.Store) ||
                TotalStored(line.Store, line.Entry.Data.ID) != prior + line.Delta) return false;
            Copies.Remove(line.Identity);
            detached.StoredInventory = null;
            detached.Destroy();
            batch.Verified += -line.Delta;
            return CheckWinter(batch, false);
        }

        internal static IEnumerator ApplyBatch(Batch batch, Action<DeadfireTravelCheckpoint, string> completed)
        {
            string stale = Text("batch.stale", "The party, inventory, or save changed. Review a fresh preview.");
            if (!BatchCurrent(batch)) { completed(null, stale); yield break; }
            DeadfireTravelCheckpoint checkpoint = null;
            string error = null;
            yield return DeadfireTravel.CreateCheckpoint(Text("batch.before", "Before inventory changes"), (saved, why) =>
                { checkpoint = saved; error = why; });
            if (checkpoint == null)
            {
                completed(null, error ?? Text("batch.save", "Deadfire could not verify the checkpoint."));
                yield break;
            }
            if (!batch.Context.Matches(checkpoint) || !BatchCurrent(batch)) { completed(checkpoint, stale); yield break; }
            batch.Attempted = true;
            var added = new List<CopyReceipt>();
            changing = true;
            try
            {
                DiscardUndo();
                IEnumerable<BatchLine> order = batch.Lines;
                if (!batch.Recovery && batch.Specials > 0) order = order.OrderByDescending(NeedsReceipt);
                foreach (BatchLine line in order)
                {
                    if (!IsCurrentEquipmentStash(batch.Stash) || !batch.Members.All(BatchRecipient) ||
                        !(line.Delta > 0 ? AddIncoming(batch, line, added) : RemoveExisting(batch, line)))
                        throw new InvalidOperationException();
                    batch.ConfirmedLines++;
                }
                foreach (var group in batch.Lines.GroupBy(line => (line.Store, line.Entry)))
                    if (TotalStored(group.Key.Store, group.Key.Entry.Data.ID) != group.First().Previously + group.Sum(l => l.Delta))
                        throw new InvalidOperationException();
                if (batch.Verified != batch.Planned || !CheckWinter(batch, false))
                    throw new InvalidOperationException();
            }
            catch (ReceiptFailure)
            {
                error = UndoReceiptWrites(batch, added)
                    ? Text("stock.receipt.rollback", "The local item receipt could not be saved and verified. Inventory restored. Check write access to ItemCopies.")
                    : Text("stock.receipt.restore", "The local item receipt failed. Inventory recovery is uncertain. Restore {0} before retrying.", checkpoint.FileName);
            }
            catch (Exception failure)
            {
                UnityEngine.Debug.LogWarning("Reforged inventory stopped after " + batch.Verified + " units. " + failure.GetType().Name);
                error = Text("batch.stop", "Stopped after verifying {0} of {1} units. The last edit may be incomplete. Restore {2} before retrying.",
                    batch.Verified, batch.Planned, checkpoint.FileName);
            }
            finally { changing = false; }
            if (error != null)
            {
                error += $"\nCompleted calls {batch.ConfirmedLines}/{batch.Lines.Count}  ·  untouched at least {Math.Max(0, batch.Lines.Count - batch.ConfirmedLines - 1)}.";
                try
                {
                    int matching = 0, untouched = 0, other = 0;
                    foreach (var group in batch.Lines.GroupBy(line => (line.Store, line.Entry)))
                    {
                        int before = group.First().Previously, now = TotalStored(group.Key.Store, group.Key.Entry.Data.ID);
                        if (now == before) untouched++;
                        else if (now == before + group.Sum(line => line.Delta)) matching++;
                        else other++;
                    }
                    error += $"\nCounts by item and owner  ·  as planned {matching}  ·  unchanged {untouched}  ·  partial {other}.";
                }
                catch (Exception) { error += "\nCounts unavailable. Inspect the recovery point."; }
            }
            completed(checkpoint, error);
        }
    }
}
