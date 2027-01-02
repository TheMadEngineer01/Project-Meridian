using System;
using System.Collections.Generic;
using System.Linq;
using Game;
using Game.GameData;

namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class DeadfireEnchantments
    {
        internal static bool FreeReady => CanRead() && CaptainRules.Local && !DeadfireLegacyOptions.IsShopOpen &&
            !changing && !DeadfireTravel.IsBusy && !DeadfireCharacter.IsBusy && DeadfireInventory.IdleForRestore &&
            GameState.Option?.TrialOfIron == false;

        // A loose item has no live equip effects. Cross-family experiments must start in storage.
        private static bool Loose(Equippable item) =>
            item.Location == Item.ItemLocation.Stored && item.StoredInventory != null &&
            ReferenceEquals(item.EquippedOwner, null) && item.StackSize == 1 &&
            !item.IsSummoned && !item.IsPlaceholder && !item.LockedVisible && item.Soulbind == null &&
            item.Grimoire == null && ReferenceEquals(item.TalkingItem, null) &&
            item.ItemData is EquippableGameData gear && !gear.IsQuestItem && !gear.IsPlaceholder &&
            gear.MaxStackSize == 1 && gear.GetComponent<SoulbindComponent>() == null &&
            gear.GetComponent<TalkingItemComponent>() == null;

        internal static InspectionRow[] LooseGear() => !FreeReady ? Array.Empty<InspectionRow>() :
            ReadTargets(true).Values.Where(t => Loose(t.Item)).Select(t => new InspectionRow(t))
                .OrderBy(r => r.Name).ThenBy(r => r.Id).ToArray();

        private static bool EligibleModifier(ItemModGameData mod)
        {
            try { return !Onyx.DataObject.IsNullOrEmpty(mod) && mod.ID != Guid.Empty && SupportsModifier(mod, true); }
            catch (Exception) { return false; }
        }

        internal static ItemModGameData[] LooseModifiers(Guid id, bool remove)
        {
            if (!FreeReady || !TryInspectionTarget(id, out var t) || !Loose(t.Item))
                return Array.Empty<ItemModGameData>();
            var item = t.Item;
            var current = new HashSet<Guid>(ModIds(item));
            if (current.Count != item.AttachedItemMods.Count || current.Contains(Guid.Empty))
                return Array.Empty<ItemModGameData>();
            if (remove) return Mods(item).Where(m => m.Abilities.Count == 0 && EligibleModifier(m.ItemModData))
                .Select(m => m.ItemModData).ToArray();
            bool quality = Mods(item).Any(m => m.IsQualityMod);
            var all = new List<ItemModGameData>();
            ResourceManager.GetGameDataObjects(all);
            return all.Where(m => EligibleModifier(m) && !current.Contains(m.ID) &&
                    (!quality || !ItemModManager.IsModQualityMod(m)))
                .GroupBy(m => m.ID).Where(g => g.Count() == 1).Select(g => g.Single())
                .OrderBy(m => m.DebugName).ThenBy(m => m.ID).ToArray();
        }

        internal static bool PreviewLoose(InspectionRow row, ItemModGameData data, bool remove,
            out InspectionChange preview, out string error)
        {
            preview = null;
            error = "Refresh the gear and choose one available modifier.";
            if (!FreeReady || row == null || !EligibleModifier(data) ||
                !TryInspectionTarget(row.Id, out var target) || row.DefinitionId != target.Item.ItemData.ID || !row.CaptainCurrent(target) ||
                !Loose(target.Item) || !DeadfireStoryContext.TryRead(out var context, out error)) return false;
            var item = target.Item;
            var before = Mods(item).ToArray();
            Guid modifier = data.ID;
            var ids = ModIds(item);
            var instances = before.Select(m => m.GetUniqueID()).ToArray();
            if (ids.Length != item.AttachedItemMods.Count || instances.Any(x => x == Guid.Empty) ||
                instances.Distinct().Count() != instances.Length ||
                !CommunityPolicy.CanSelect(modifier, remove, ids, ItemModManager.IsModQualityMod(data), before.Any(m => m.IsQualityMod)))
                return Refuse("Duplicate, missing or conflicting modifiers. Only one quality modifier is allowed.", out error);
            var wanted = remove ? ids.Where(id => id != modifier).ToArray() : ids.Concat(new[]{modifier}).ToArray();
            bool Current()
            {
                if (!FreeReady || !SameInspectionTarget(target) || !Loose(item) || item.GetUniqueID() != row.Id ||
                    item.ItemData.ID != row.DefinitionId || !before.SequenceEqual(item.AttachedItemMods) ||
                    !instances.SequenceEqual(before.Select(m => m.GetUniqueID())) || !ids.SequenceEqual(ModIds(item)) ||
                    !EligibleModifier(data) || data.ID != modifier ||
                    !ReferenceEquals(ResourceManager.GetGameDataObject<ItemModGameData>(modifier), data)) return false;
                if (remove) return before.Any(m => ReferenceEquals(m.ItemModData, data) && m.Abilities.Count == 0);
                if (ItemModManager.IsModQualityMod(data) && before.Any(m => m.IsQualityMod)) return false;
                var effects = new HashSet<Guid>(Effects(data).Select(e => e.ID));
                return effects.Count == 0 || !before.Any(m => Effects(m.ItemModData).Any(e => effects.Contains(e.ID)));
            }
            if (!Current()) return Refuse("The item changed, a status effect overlaps, or this definition is unavailable.", out error);
            bool intrinsic = TemplateModifiers((EquippableGameData)item.ItemData).Any(m => m != null && m.ID == modifier);
            var ordered = before.Where(m => !remove || m.ItemModData.ID != modifier).Select(m => m.ItemModData).ToList();
            if (!remove) ordered.Add(data);
            string sequence = string.Join("\n", ordered.Select((mod,index) => (index + 1) + ". " + mod.DebugName +
                "  ·  " + mod.ID + "\n" + string.Join("\n", Effects(mod).Select(e => "    " + e.DebugName + "  ·  " + e.ID).ToArray())).ToArray());
            string description = target.Name + " · " + target.Location + "\nInstance " + row.Id + "\n" +
                (remove ? "Remove " : "Add ") + data.GetDisplayName() + " · " + data.DebugName + "\n" + modifier +
                "\nModifiers " + ids.Length + " → " + wanted.Length + (intrinsic ? " · Native item property" : "") +
                "\nThis skips recipe and equipment-family rules. Effects may be ineffective or conflict. " +
                "Use a disposable save. Confirm to create a checkpoint first. Undo reloads it and discards later play." +
                "\nResulting modifiers and effects in order\n" + (ordered.Count == 0 ? "None" : sequence);
            preview = new InspectionChange(context, description, "Before free enchantment", Current, () =>
            {
                if (!Current()) return false;
                changing = true;
                try
                {
                    ++revision;
                    if (!(remove ? item.DestroyFirstMod(data) : item.AttachItemMod(data)) ||
                        !SameInspectionTarget(target) || !Loose(item) || item.GetUniqueID() != row.Id ||
                        item.ItemData.ID != row.DefinitionId || item.AttachedItemMods.Count != wanted.Length ||
                        !ModIds(item).SequenceEqual(wanted)) return false;
                    var retained = before.Where((m, i) => !remove || ids[i] != modifier);
                    return retained.SequenceEqual(item.AttachedItemMods.Take(remove ? wanted.Length : before.Length)) &&
                        (remove || ReferenceEquals(item.AttachedItemMods.Last().ItemModData, data));
                }
                finally { changing = false; }
            });
            error = null;
            return true;
        }
    }
}
