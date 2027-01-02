using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Game;
using Game.GameData;
using Onyx;
using Math = System.Math;
using D = UnityConsole.Reforged.Deadfire.DeadfireInventoryCategory;
using static UnityConsole.Reforged.UI.OverlayLocalization;

namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class DeadfireInventory
    {
        internal enum Recipients { Stash, Member, Distributed, Each }
        internal enum Selection { One, Regular, Unique, Soulbound, Artifact, ProtectedOne }
        internal sealed class BatchRequest
        {
            internal D Category;
            internal Guid Id;
            internal Selection Kind;
            internal Recipients To;
            internal PersonalInventory Member;
            internal int Amount;
            internal ItemModGameData Quality;
            internal bool Remove, Overflow;
        }

        internal sealed class BatchLine
        {
            internal CatalogEntry Entry;
            internal BaseInventory Store;
            internal string Name;
            internal int Delta;
            internal Item Existing;
            internal Guid Identity;
            internal int Previously;
            internal ItemModGameData Quality;
            internal bool Overflow;
        }

        internal sealed class Batch
        {
            internal readonly List<BatchLine> Lines = new List<BatchLine>();
            internal readonly List<PersonalInventory> Members = new List<PersonalInventory>();
            internal readonly List<string> SkippedMembers = new List<string>();
            internal readonly Dictionary<BaseInventory, Stock> Before = new Dictionary<BaseInventory, Stock>();
            internal DeadfireStoryContext Context;
            internal StashInventory Stash;
            internal int Requested, Planned, Verified, Overflow, Specials;
            internal int ConfirmedLines;
            internal bool Attempted;
            internal bool Multiplying, Duplicates, Winter, Recovery;
            internal Func<bool> DigitalCheck;
            internal readonly Dictionary<string,int> Flags = new Dictionary<string,int>();
            internal int Guardian, Relic;
        }

        internal sealed class Stock
        {
            internal readonly Dictionary<Guid, (Item Item, int Amount, string State)> All =
                new Dictionary<Guid, (Item, int, string)>();
            internal readonly int Free;
            internal int Reserved;
            internal Stock(BaseInventory store)
            {
                Free = FreeSlots(store);
                foreach (Item item in store)
                {
                    if (item == null) continue;
                    if (item.ItemData == null || item.GetUniqueID() == Guid.Empty || item.StackSize.IsAnyInfinity)
                        throw new InvalidOperationException();
                    All.Add(item.GetUniqueID(), (item, item.StackSize.Value, Stamp(item)));
                }
            }
            internal bool Current(BaseInventory store)
            {
                if (Free != FreeSlots(store)) return false;
                int seen = 0;
                foreach (Item item in store)
                {
                    if (item == null) continue;
                    seen++;
                    if (!All.TryGetValue(item.GetUniqueID(), out var row) || !ReferenceEquals(row.Item, item) ||
                        item.StackSize.IsAnyInfinity || row.Amount != item.StackSize.Value || row.State != Stamp(item))
                        return false;
                }
                return seen == All.Count;
            }
        }

        private sealed class CopyReceipt
        {
            internal Item Item;
            internal BaseInventory Store;
            internal string State;
            internal Player Player;
            internal Guid Session;
            internal int Scene;
        }

        private static readonly Dictionary<Guid, CopyReceipt> Copies = new Dictionary<Guid, CopyReceipt>();
        private static List<ItemModGameData> ranks;
        static partial void EndBatchSession() { Copies.Clear(); ranks = null; StopCopyGuard(); DeadfireEnchantments.StopBookGuard(); }

        private static int FreeSlots(BaseInventory store)
        {
            var free = store.GetFreeSpace();
            return free.IsPositiveInfinity ? int.MaxValue : free.IsAnyInfinity ? 0 : Math.Max(free.Value, 0);
        }

        private static int TotalStored(BaseInventory store, Guid id)
        {
            long total = 0;
            foreach (Item item in store)
                if (item?.ItemData?.ID == id)
                {
                    if (item.StackSize.IsAnyInfinity || item.StackSize.Value <= 0) return -1;
                    total += item.StackSize.Value;
                }
            return total <= int.MaxValue ? (int)total : -1;
        }

        internal static IReadOnlyList<ItemModGameData> QualityOptions(D group)
        {
            string suffix = group == D.Weapons ? "_Weapon" : group == D.Shields ? "_Shield" : group == D.Armor ? "_Armor" : null;
            if (suffix == null) return Array.Empty<ItemModGameData>();
            if (ranks == null)
            {
                var all = new List<ItemModGameData>();
                ResourceManager.GetGameDataObjects(all);
                ranks = all.Where(mod => !DataObject.IsNullOrEmpty(mod) && !mod.CursesItem &&
                    ItemModManager.IsModQualityMod(mod) && !string.IsNullOrEmpty(mod.DebugName) &&
                    !string.IsNullOrEmpty(mod.GetDisplayName())).OrderBy(mod => mod.Cost).ToList();
            }
            return ranks.Where(m => m.DebugName.EndsWith(suffix, StringComparison.Ordinal)).ToArray();
        }

        private static string Stamp(Item item)
        {
            string state = item.ItemData.ID + "/" + item.Location + "/" + item.LockedVisible + "/" + item.Created +
                "/" + item.Original + "/" + item.Destroyed + "/" + item.OverrideDisplayName;
            if (item is Equippable eq)
                return state + "/" + eq.Soulbind?.IsBound + "/" + eq.Soulbind?.GetUnlockLevel() + "/" +
                    eq.GetDurabilityDamage() + "/" + string.Join(",", eq.AttachedItemMods.Select(mod => mod.ItemModData.ID.ToString("N")));
            if (item is Consumable consumable) return state + "/" + consumable.UsesRemaining;
            return state;
        }

        private static bool StoredIn(BaseInventory store, Item item) => item != null && item.ItemData != null &&
            !item.Destroyed && !item.IsPlaceholder && !item.LockedVisible && !item.StackSize.IsAnyInfinity &&
            item.StackSize.Value > 0 && item.GetUniqueID() != Guid.Empty && item.Location == Item.ItemLocation.Stored &&
            ReferenceEquals(item.StoredInventory, store);

        private static bool IsTracked(Item item, BaseInventory store)
        {
            Player player = GameState.PlayerCharacter;
            return player != null && Copies.TryGetValue(item.GetUniqueID(), out var note) &&
                ReferenceEquals(note.Player, player) && player.SessionID == note.Session && note.Scene == GameState.NumSceneLoads &&
                ReferenceEquals(note.Item, item) && ReferenceEquals(note.Store, store) && note.State == Stamp(item) &&
                !item.Original && item.StackSize == 1;
        }

        private static bool CanRemoveCopy(CatalogEntry entry, BaseInventory store, Item item, ItemModGameData rank)
        {
            if (!StoredIn(store, item) || !entry.CanCopy || item.ItemData.ID != entry.Data.ID ||
                item.Created || !string.IsNullOrEmpty(item.OverrideDisplayName) || !DataObject.IsNullOrEmpty(item.OverrideIconsItem))
                return false;
            if (!(item is Equippable eq)) return entry.Legacy && IsOrdinaryStack(store, item);
            if (eq.EquippedOwner != null || eq.OwnerEquipment != null || eq.IsSummoned || eq.Soulbind?.IsBound == true ||
                eq.GetDurabilityDamage() != 0f || eq.Grimoire != null || !ReferenceEquals(eq.TalkingItem, null))
                return false;
            if (entry.Special) return !entry.Quest && TotalStored(store, item.ItemData.ID) == 1 &&
                !PartyManager.Instance.GetAllPartyItems(true).Any(other => other?.ItemData?.ID == item.ItemData.ID &&
                    !ReferenceEquals(item, other)) && (IsTracked(item, store) || CopyFile(item, store, false));
            if (eq.Soulbind != null || eq.NeverDropAsLoot || !DataObject.IsNullOrEmpty(eq.LootDropAlternativeData) ||
                !DataObject.IsNullOrEmpty(eq.OverrideAttackSummonItem)) return false;
            var fixedIds = ((EquippableGameData)entry.Data).EquippableComponent.ItemModsIDs;
            var mods = eq.AttachedItemMods.Select(m => m.ItemModData).ToArray();
            if (mods.Any(m => !fixedIds.Contains(m.ID) && !ItemModManager.IsModQualityMod(m))) return false;
            if (fixedIds.Any(id => !mods.Any(m => m.ID == id) &&
                !ItemModManager.IsModQualityMod(ResourceManager.GetGameDataObject<ItemModGameData>(id)))) return false;
            return rank == null || mods.Any(m => m.ID == rank.ID);
        }

        private static bool Included(CatalogEntry item, BatchRequest request)
        {
            if (InfinityToolkit.PillarsReward.LimitedItem(item.Data.ID))
                return request.Kind == Selection.One && request.Amount == 1 && !request.Overflow &&
                    (request.To == Recipients.Stash || request.To == Recipients.Member) && item.Data.ID == request.Id;
            if (request.Kind == Selection.One || request.Kind == Selection.ProtectedOne) return item.Data.ID == request.Id;
            if (request.Kind == Selection.Artifact) return item.Category == D.Artifacts && RecoveryEntry(item);
            if (item.Advanced || item.Quest || item.Scripted) return false;
            if (request.Kind == Selection.Soulbound) return item.Bound;
            return !item.Bound && item.Category == request.Category && item.Data.IsUnique == (request.Kind == Selection.Unique);
        }

        private static bool CheckWinter(Batch batch, bool initial)
        {
            if (!batch.Winter) return true;
            const string acquired = "LAX2_b_frozen_guardian_shield_acquired";
            const string relic = "LAX2_n_relic_winter_bulwark";
            var variables = GlobalVariables.Instance;
            if (variables == null || !GlobalVariables.IsValid(acquired) || !GlobalVariables.IsValid(relic)) return false;
            int a = variables.GetVariable(acquired, ExceptionMode.Rethrow);
            int b = variables.GetVariable(relic, ExceptionMode.Rethrow);
            if (initial) { batch.Guardian = a; batch.Relic = b; }
            return batch.Guardian == a && batch.Relic == b;
        }

        // Equipment belongs to a present, controllable primary actor, never to a summoned or secondary follower.
        internal static IReadOnlyList<PersonalInventory> BatchRecipients() =>
            ReadPersonalInventories().Where(BatchRecipient).ToArray();

        private static bool BatchRecipient(PersonalInventory candidate) =>
            candidate != null && IsCurrentPersonalInventory(candidate) && candidate.Owner.gameObject.activeInHierarchy &&
            candidate.Owner.IsControllable && PartyManager.Instance.GetActivePrimaryPartyMembers().Contains(candidate.Owner);

        private static bool BatchCurrent(Batch batch)
        {
            try
            {
                if (batch == null || batch.Attempted || changing || (batch.DigitalCheck != null && !batch.DigitalCheck()) || !DeadfireStoryContext.TryRead(out var context, out _) ||
                    !batch.Context.Matches(context) || !TryGetStash(out var stash) || !ReferenceEquals(stash, batch.Stash) ||
                    !stash.IsPlayer || stash.OverrideRedirectToPlayer || !CheckWinter(batch, false) ||
                    !batch.Members.All(BatchRecipient) || !batch.Before.All(p => p.Value.Current(p.Key))) return false;
                foreach (BatchLine line in batch.Lines)
                    if (!ReferenceEquals(line.Entry, Entry(line.Entry.Data.ID)) ||
                        (batch.Recovery ? !RecoveryCurrent(batch, line) : !line.Entry.CanCopy) ||
                        !ReferenceEquals(ResourceManager.GetGameDataObject<ItemGameData>(line.Entry.Data.ID), line.Entry.Data) ||
                        (line.Delta > 0 ? !DestinationAccepts(line.Store, line.Entry.Data) :
                        !CanRemoveCopy(line.Entry, line.Store, line.Existing, line.Quality))) return false;
                return true;
            }
            catch (Exception) { return false; }
        }

        internal static bool PrepareBatch(BatchRequest request, out Batch result, out string error)
        {
            result = null;
            if (!DeadfireStoryContext.TryRead(out var context, out error)) return false;
            if (request == null || changing || Catalog == null || (request.Kind != Selection.One && !Catalog.Done) ||
                !TryGetStash(out var stash) || !stash.IsPlayer || stash.OverrideRedirectToPlayer || !stash.InfiniteStacking)
                return Refuse(Text("batch.notready", "Wait for the catalog and an accessible party stash."), out error);
            try
            {
                var batch = new Batch { Context = context, Stash = stash, Multiplying = request.To == Recipients.Each };
                if (!CanInsertEquipment(stash))
                    return Refuse(Text("batch.stash.empty", "The stash contains an empty or invalid stack. Tidy it before applying a batch."), out error);
                if (request.Amount <= 0 || request.Amount > MaximumQuantityAfterAdd)
                    return Refuse(Text("batch.quantity", "Enter a quantity from 1 to 10,000."), out error);
                batch.Recovery = request.Kind == Selection.ProtectedOne || request.Kind == Selection.Artifact;
                if (batch.Recovery && (request.To != Recipients.Stash || request.Amount != 1 || request.Remove ||
                    request.Overflow || request.Quality != null || !AcquisitionReady()))
                    return Refuse(Text("safe.block", "Protected copies need one empty stash entry and a working collection guard."), out error);
                if (request.To == Recipients.Member)
                {
                    if (request.Member == null || !BatchRecipient(request.Member))
                        return Refuse(Text("batch.member", "Choose an accessible active member."), out error);
                    batch.Members.Add(request.Member);
                }
                if (request.To == Recipients.Each || request.To == Recipients.Distributed)
                {
                    batch.Members.AddRange(BatchRecipients());
                    foreach (var reserve in PartyManager.Instance.GetPartyMembersOfInactiveStatus())
                        if (reserve != null) batch.SkippedMembers.Add(reserve.Name);
                    foreach (var member in PartyManager.Instance.GetActivePartyMembers())
                        if (member && !batch.Members.Any(p => p.Owner == member))
                            batch.SkippedMembers.Add(CharacterStatsUtility.Name(member.gameObject));
                }
                if (request.To != Recipients.Stash && batch.Members.Count == 0)
                    return Refuse(Text("batch.none", "No active party inventories are available."), out error);
                batch.Before.Add(stash, new Stock(stash));
                foreach (var person in batch.Members) batch.Before.Add(person.Container, new Stock(person.Container));
                int rotation = 0;
                foreach (CatalogEntry entry in Catalog.Rows.Where(row => Included(row, request)))
                {
                    if (batch.Recovery)
                    {
                        batch.Requested++;
                        if (!RecoveryEntry(entry) || TotalStored(stash, entry.Data.ID) != 0 ||
                            PartyManager.Instance.GetAllPartyItems(true).Any(item => item?.ItemData?.ID == entry.Data.ID) ||
                            !StoryFlag(batch, entry, true)) continue;
                        PlanIncoming(batch, entry, stash, null, 1, null, false);
                        continue;
                    }
                    bool gear = entry.Data is EquippableGameData;
                    int amount = request.Kind != Selection.One && gear ? 1 : request.Amount;
                    if (!request.Remove && gear && amount > MaximumEquipmentPerAdd)
                        return Refuse(Text("batch.limit", "Add at most 100 equipment copies per definition."), out error);
                    if (entry.Special && (request.Kind == Selection.One || entry.CanCopy) &&
                        (amount != 1 || request.To == Recipients.Each))
                        return Refuse(Text("batch.special.one", "Special gear needs one copy and one destination."), out error);
                    if (request.Quality != null && (entry.Special || entry.Category != request.Category ||
                        !QualityOptions(entry.Category).Contains(request.Quality)))
                        return Refuse(Text("batch.rank", "Choose a native rank for this ordinary equipment type."), out error);
                    bool oneOwner = request.To == Recipients.Distributed && (!request.Remove || request.Kind == Selection.One);
                    int n = batch.Members.Count;
                    int left = amount;
                    for (int i = 0; i < Math.Max(1, n); i++)
                    {
                        PersonalInventory person = n == 0 ? null : batch.Members[(rotation + i) % n];
                        BaseInventory store = person == null ? (BaseInventory)stash : person.Container;
                        int wanted = oneOwner ? left : amount;
                        if (request.Remove)
                        {
                            bool all = request.Kind != Selection.One;
                            int taken = 0;
                            foreach (Item item in store)
                            {
                                if (item?.ItemData?.ID != entry.Data.ID) continue;
                                if (all) batch.Requested += item.StackSize.Value;
                                if (!CanRemoveCopy(entry, store, item, request.Quality)) continue;
                                int count = Math.Min(item.StackSize.Value, all ? int.MaxValue : wanted - taken);
                                AddLine(batch, entry, store, person?.Name, -count, request.Quality, item, false);
                                taken += count;
                                if (!all && taken == wanted) break;
                            }
                            if (!all && (!oneOwner || i == 0)) batch.Requested += amount;
                            left -= taken;
                        }
                        else
                        {
                            if (!oneOwner || i == 0) batch.Requested += amount;
                            if (!entry.CanCopy) continue;
                            int fit = PlanIncoming(batch, entry, store, person?.Name, wanted, request.Quality, false);
                            if (oneOwner) left -= fit;
                            else if (fit < wanted && request.Overflow && person != null)
                                PlanIncoming(batch, entry, stash, null, wanted - fit, request.Quality, true);
                        }
                        if (oneOwner && left <= 0) break;
                    }
                    if (!request.Remove && entry.CanCopy && oneOwner && left > 0 && request.Overflow)
                        PlanIncoming(batch, entry, stash, null, left, request.Quality, true);
                    if (oneOwner) rotation = (rotation + 1) % n;
                }
                if (batch.Recovery && batch.Lines.Count == 0)
                    return Refuse(Text("safe.skip", "Already owned, unknown, or unavailable. Quest items cannot be removed here."), out error);
                if (batch.Lines.Count == 0)
                    return Refuse(Text("batch.empty", "No eligible copies or capacity. Special removal requires one unchanged toolkit copy in its original inventory."), out error);
                if (!CheckWinter(batch, true)) return Refuse(Text("batch.guard", "The shield’s two story flags could not be checked."), out error);
                if (batch.Specials != 0 && !request.Remove)
                {
                    var special = new HashSet<Guid>(batch.Lines.Where(l => l.Entry.Special).Select(l => l.Entry.Data.ID));
                    batch.Duplicates = PartyManager.Instance.GetAllPartyItems(true).Any(item => item?.ItemData != null && special.Contains(item.ItemData.ID)) ||
                        batch.Lines.Any(l => l.Entry.Special && (l.Previously > 0 || TotalStored(stash, l.Entry.Data.ID) > 0));
                }
                if (batch.Lines.Count > 4096 || batch.Planned > 100000 || batch.Requested < batch.Planned)
                    return Refuse(Text("batch.big", "Choose a smaller set or quantity."), out error);
                result = batch;
                return true;
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning("Reforged batch preview failed " + ex.GetType().Name);
                return Refuse(Text("batch.preview.error", "The inventory or template could not be verified. No edits were made."), out error);
            }
        }

        private static int PlanIncoming(Batch batch, CatalogEntry entry, BaseInventory store, string name, int wanted,
            ItemModGameData rank, bool excess)
        {
            ItemGameData data = entry.Data;
            if (!DestinationAccepts(store, data)) return 0;
            var stock = batch.Before[store];
            int prior = TotalStored(store, data.ID);
            if (prior < 0) return 0;
            int reserved = batch.Lines.Where(line => line.Store == store && line.Entry == entry).Sum(line => line.Delta);
            int maximum = Math.Min(MaximumQuantityAfterAdd, (int)(int.MaxValue / Math.Max(1L, Math.Abs((long)data.GetValue()))));
            int permitted = Math.Max(0, maximum - prior - reserved);
            int slots = Math.Max(0, stock.Free - stock.Reserved);
            int room = 0;
            bool gear = data is EquippableGameData;
            int size = gear ? 1 : store.InfiniteStacking ? MaximumQuantityAfterAdd : Math.Max(1, data.MaxStackSize);
            if (!gear && reserved == 0)
                foreach (Item item in store)
                    if (item?.ItemData?.ID == data.ID && StoredIn(store, item) && IsOrdinaryStack(store, item))
                        room += Math.Max(0, size - item.StackSize.Value);
            int accepted = (int)Math.Min(Math.Min(wanted, permitted), (long)slots * size + room);
            if (accepted <= 0) return 0;
            stock.Reserved += (Math.Max(0, accepted - room) + size - 1) / size;
            AddLine(batch, entry, store, name, accepted, rank, null, excess);
            return accepted;
        }

        private static void AddLine(Batch batch, CatalogEntry entry, BaseInventory store, string name, int change,
            ItemModGameData rank, Item existing, bool overflow)
        {
            batch.Lines.Add(new BatchLine { Store = store, Name = name, Entry = entry, Delta = change, Existing = existing,
                Identity = existing?.GetUniqueID() ?? Guid.Empty, Previously = TotalStored(store, entry.Data.ID),
                Quality = rank, Overflow = overflow });
            batch.Planned += Math.Abs(change);
            if (entry.Special) batch.Specials++;
            if (overflow) batch.Overflow += change;
            if (entry.Data.ID == Wintertide) batch.Winter = true;
        }
    }
}
