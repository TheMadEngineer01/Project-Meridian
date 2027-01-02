using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Game;
using Game.GameData;
using Game.UI;
using UnityEngine;
using static UnityConsole.Reforged.UI.OverlayLocalization;

namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class DeadfireEnchantments
    {
        internal enum InspectionAction { AttachModifier, RemoveModifier, CopyModifiers, AdvanceSoulbind, EditSpell, ClearAdded, CompleteSoulbind, ExtendSpell, TrimSpells, UnbindSoul }

        internal sealed class InspectionRow
        {
            private readonly Target captainOriginal;
            internal bool CaptainCurrent(Target target) =>
                target != null && ReferenceEquals(target.Item, captainOriginal.Item) &&
                ReferenceEquals(target.Owner, captainOriginal.Owner) && target.Slot == captainOriginal.Slot &&
                target.Position == captainOriginal.Position && ReferenceEquals(target.ActiveOwner, captainOriginal.ActiveOwner);
            internal InspectionRow(Target target)
            {
                captainOriginal = target;
                Id = target.Item.GetUniqueID();
                DefinitionId = target.Item.ItemData.ID;
                Name = target.Name;
                Location = target.Location;
                Quantity = target.Item.StackSize.IsAnyInfinity ? -1 : (int)target.Item.StackSize;
                HasGrimoire = target.Item.Grimoire != null;
                HasSoulbind = target.Item.Soulbind != null;
                if (CanEditModifiers(target.Item))
                    ModifierKind = ModifierEquipmentType((EquippableGameData)target.Item.ItemData);
            }
            internal Guid Id { get; }
            internal Guid DefinitionId { get; }
            internal string Name { get; }
            internal string Location { get; }
            internal int Quantity { get; }
            internal bool HasGrimoire { get; }
            internal bool HasSoulbind { get; }
            private (Type, PermittedEquipmentSlot, WeaponType)? ModifierKind { get; }
            internal bool CanCopyFrom(InspectionRow source) =>
                Id != source.Id && ModifierKind.HasValue && ModifierKind == source.ModifierKind;
        }

        internal sealed class InspectionChange
        {
            internal InspectionChange(DeadfireStoryContext context, string description, string checkpointLabel,
                Func<bool> stillCurrent, Func<bool> apply)
            {
                Context = context;
                Description = description;
                CheckpointLabel = checkpointLabel;
                StillCurrent = stillCurrent;
                Apply = apply;
            }
            internal DeadfireStoryContext Context { get; }
            internal string Description { get; }
            internal string CheckpointLabel { get; }
            internal Func<bool> StillCurrent { get; }
            internal Func<bool> Apply { get; }
        }

        private static readonly FieldInfo NextSoulbindStage =
            typeof(Soulbind).GetField("m_NextUnlockLevel", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo GrimoireSpellLevels =
            typeof(Grimoire).GetField("m_spells", BindingFlags.Instance | BindingFlags.NonPublic);
        private static List<GenericAbilityGameData> wizardSpells;
        private static ILookup<(Type, PermittedEquipmentSlot, WeaponType), ItemModGameData> transferableModifiers;

        internal static IReadOnlyList<InspectionRow> InspectItems() => !CanInspect
            ? Array.Empty<InspectionRow>()
            : ReadTargets(true).Values.Select(target => new InspectionRow(target))
                .OrderBy(row => row.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(row => row.Id).ToArray();

        internal static bool OpenNativeInspection(Guid id)
        {
            if (!TryInspectionTarget(id, out Target target))
                return false;
            UIItemInspectManager.ExamineReadOnly(target.Item, target.ActiveOwner);
            return true;
        }

        internal static IReadOnlyList<ItemModGameData> InspectModifiers(Guid id, bool available)
        {
            if (!TryInspectionTarget(id, out Target target))
                return Array.Empty<ItemModGameData>();
            if (!available)
                return Mods(target.Item).Select(mod => mod.ItemModData).ToArray();
            if (!CanEditModifiers(target.Item))
                return Array.Empty<ItemModGameData>();
            var present = new HashSet<Guid>(ModIds(target.Item));
            bool hasQuality = Mods(target.Item).Any(mod => mod.IsQualityMod);
            return CompatibleInspectionModifiers((EquippableGameData)target.Item.ItemData)
                .Where(mod => !present.Contains(mod.ID) && (!hasQuality || !ItemModManager.IsModQualityMod(mod)))
                .OrderBy(mod => mod.GetDisplayName(), StringComparer.CurrentCultureIgnoreCase).ToArray();
        }

        internal static bool CanCopyInspectionModifiers(Guid destination, Guid source) =>
            TryInspectionTarget(destination, out Target item) && TryInspectionTarget(source, out Target original) &&
            !ReferenceEquals(original.Item, item.Item) && CanEditModifiers(item.Item) && CanEditModifiers(original.Item) &&
            ModifierEquipmentType((EquippableGameData)item.Item.ItemData) ==
                ModifierEquipmentType((EquippableGameData)original.Item.ItemData);

        internal static IReadOnlyList<GenericAbilityGameData> InspectSpells(Guid id, int level)
        {
            if (!TryInspectionTarget(id, out Target target) || !SupportsGrimoireLevel(target.Item.Grimoire, level))
                return Array.Empty<GenericAbilityGameData>();
            return NativeSpells(target.Item.Grimoire, level);
        }

        internal static int InspectSpellLevelCount(Guid id) => TryInspectionTarget(id, out Target target) &&
            target.Item.Grimoire != null && GrimoireSpellLevels?.GetValue(target.Item.Grimoire) is Array levels
                ? levels.Length : 0;

        internal static IReadOnlyList<GenericAbilityGameData> SpellChoices(int level)
        {
            if (!CanInspect)
                return Array.Empty<GenericAbilityGameData>();
            if (wizardSpells == null)
            {
                var all = new List<GenericAbilityGameData>();
                ResourceManager.GetGameDataObjects(all);
                wizardSpells = all.Where(spell => !Onyx.DataObject.IsNullOrEmpty(spell) && spell.IsSpellUsageType &&
                    !Onyx.DataObject.IsNullOrEmpty(spell.AbilityClass) && spell.AbilityClass.UsesGrimoires &&
                    spell.DisplayName > 0).OrderBy(spell => spell.GetDisplayName(), StringComparer.CurrentCultureIgnoreCase).ToList();
            }
            return wizardSpells.Where(spell => spell.AbilityLevel == level).ToArray();
        }

        internal static string InspectSoulbind(Guid id)
        {
            if (!TryInspectionTarget(id, out Target target) || target.Item.Soulbind == null)
                return string.Empty;
            Soulbind soul = target.Item.Soulbind;
            if (!soul.IsBound)
                return "Unbound";
            int count = soul.GameData?.UnlockStages?.Length ?? 0;
            return $"{soul.GetBoundCharacterName()} · Stage {soul.GetUnlockLevel() + 1}/{count}";
        }

        internal static bool TryPreviewInspection(Guid id, InspectionAction action, Guid argument, int level, int index,
            out InspectionChange preview, out string error)
        {
            preview = null;
            if (!DeadfireStoryContext.TryRead(out DeadfireStoryContext context, out error))
                return false;
            if (!TryInspectionTarget(id, out Target target) || target.Item.StackSize != 1)
                return Refuse("Select a single party item. Packed equipment cannot be edited here.", out error);
            if (action == InspectionAction.ExtendSpell || action == InspectionAction.TrimSpells)
                return PreviewExtension(context, target, level, argument, action == InspectionAction.TrimSpells, out preview, out error);
            if (action == InspectionAction.EditSpell)
                return PreviewSpell(context, target, argument, level, index, out preview, out error);
            if (action == InspectionAction.UnbindSoul)
                return PreviewUnbind(context, target, out preview, out error);
            if (action == InspectionAction.AdvanceSoulbind || action == InspectionAction.CompleteSoulbind)
                return PreviewSoulbind(context, target, action == InspectionAction.CompleteSoulbind, out preview, out error);
            return PreviewModifiers(context, target, action, argument, out preview, out error);
        }

        internal static IEnumerator ApplyInspection(InspectionChange preview, Action<DeadfireTravelCheckpoint, string> completed)
        {
            string beforeError = "Preview the equipment edit first.";
            if (preview == null || !ReadInspectionState(preview, out beforeError))
            {
                completed?.Invoke(null, beforeError);
                yield break;
            }
            DeadfireTravelCheckpoint checkpoint = null;
            string error = null;
            yield return DeadfireTravel.CreateCheckpoint(preview.CheckpointLabel, (saved, failure) =>
            {
                checkpoint = saved;
                error = failure;
            });
            if (checkpoint != null && ReadInspectionState(preview, out error) && preview.Context.Matches(checkpoint))
            {
                try
                {
                    if (!preview.Apply())
                        error = "Deadfire did not report the expected item result. Restore the checkpoint to recover its prior state.";
                }
                catch (Exception exception)
                {
                    Debug.LogWarning("Reforged equipment edit failed: " + exception.GetType().Name);
                    error = "Deadfire interrupted the item edit. Restore the checkpoint to recover its prior state.";
                }
            }
            else if (error == null)
                error = "The original equipment context could not be verified.";
            completed?.Invoke(checkpoint, error);
        }

        private static bool ReadInspectionState(InspectionChange preview, out string error)
        {
            if (!DeadfireStoryContext.TryRead(out DeadfireStoryContext current, out error))
                return false;
            return (preview.Context.Matches(current) && preview.StillCurrent()) ||
                Refuse("The equipment, owner, or playthrough changed after preview.", out error);
        }

        private static bool PreviewModifiers(DeadfireStoryContext context, Target target, InspectionAction action,
            Guid modifierId, out InspectionChange preview, out string error)
        {
            preview = null;
            Equippable item = target.Item;
            if (!CanEditModifiers(item))
                return Refuse("Modifier edits require an individual, non-Soulbound item with equipment editing enabled.", out error);
            Guid[] before = ModIds(item);
            if (before.Length != item.AttachedItemMods.Count || before.Distinct().Count() != before.Length)
                return Refuse("The item contains an unsupported modifier list.", out error);
            bool reset = action == InspectionAction.ClearAdded;
            bool remove = action == InspectionAction.RemoveModifier || reset;
            var innate = new HashSet<Guid>(TemplateModifiers((EquippableGameData)item.ItemData).Select(mod => mod.ID));
            Target source = null;
            Guid[] sourceMods = Array.Empty<Guid>();
            ItemModGameData[] changes;
            if (reset)
            {
                changes = Mods(item).Select(m => m.ItemModData).Where(mod => !innate.Contains(mod.ID) &&
                    SupportsModifier(mod) && IsTransferableCategory(mod.EnchantCategory)).ToArray();
            }
            else if (action == InspectionAction.CopyModifiers)
            {
                if (!CanCopyInspectionModifiers(item.GetUniqueID(), modifierId) || !TryInspectionTarget(modifierId, out source))
                    return Refuse("Select another individual item with the same kind of equipment as the modifier source.", out error);
                sourceMods = ModIds(source.Item);
                var choices = new HashSet<Guid>(InspectModifiers(item.GetUniqueID(), true)
                    .Where(mod => !ItemModManager.IsModQualityMod(mod)).Select(mod => mod.ID));
                changes = Mods(source.Item).Select(mod => mod.ItemModData).Where(mod => choices.Contains(mod.ID))
                    .GroupBy(mod => mod.ID).Select(group => group.First()).ToArray();
            }
            else
            {
                IReadOnlyList<ItemModGameData> rows = InspectModifiers(item.GetUniqueID(), !remove);
                ItemModGameData modifier = rows.FirstOrDefault(mod => mod.ID == modifierId);
                changes = modifier == null || !SupportsModifier(modifier, true) ? Array.Empty<ItemModGameData>() : new[] { modifier };
            }
            if (changes.Length == 0)
                return Refuse("No compatible ordinary modifiers are available for this operation. Use Enchantment branches for authored upgrades.", out error);
            Guid[] wanted = remove ? before.Where(id => !changes.Any(change => change.ID == id)).ToArray() : before.Concat(changes.Select(mod => mod.ID)).ToArray();
            string names = string.Join(", ", changes.Select(mod => mod.GetDisplayName()));
            string description = source != null ? $"Copy {names} from {source.Name} to {target.Name}."
                : $"{(remove ? "Remove" : "Attach")} {names} {(remove ? "from" : "to")} {target.Name}.";
            description += "\n" + Text("gear.before", "Modifiers {0} → {1} · intrinsic {2}", before.Length, wanted.Length,
                string.Join(", ", changes.Where(mod => innate.Contains(mod.ID)).Select(mod => mod.GetDisplayName()).ToArray()));
            preview = new InspectionChange(context, description,
                "Before item modifiers", () => SameInspectionTarget(target) && CanEditModifiers(item) && ModIds(item).SequenceEqual(before) &&
                    (source == null || (SameInspectionTarget(source) && CanEditModifiers(source.Item) && ModIds(source.Item).SequenceEqual(sourceMods))),
                () =>
                {
                    foreach (ItemModGameData change in changes)
                    {
                        if (!(remove ? item.DestroyFirstMod(change) : item.AttachItemMod(change)))
                            return false;
                    }
                    return SameInspectionTarget(target) && ModIds(item).SequenceEqual(wanted);
                });
            error = null;
            return true;
        }

        private static bool PreviewSoulbind(DeadfireStoryContext context, Target target, bool all,
            out InspectionChange preview, out string error)
        {
            preview = null;
            Soulbind soul = target.Item.Soulbind;
            if (soul == null || !soul.IsBound || soul.AreUnlocksComplete || NextSoulbindStage == null ||
                !ReferenceEquals(soul.Equippable, target.Item))
                return Refuse("This item needs a bound bearer and an unfinished Soulbind stage.", out error);
            int next = (int)NextSoulbindStage.GetValue(soul);
            int previous = soul.GetUnlockLevel();
            SoulbindStage[] stages = soul.GameData?.UnlockStages;
            if (stages == null || next <= previous || next >= stages.Length || stages[next] == null ||
                stages[next].Scripts?.Count > 0 && !CanSkipStory(target, soul))
                return Refuse("This Soulbind stage has additional authored scripts or cannot safely advance in the inspector.", out error);
            var boundClass = soul.BoundClass;
            var remaining = Enumerable.Range(next, stages.Length - next)
                .Where(i => stages[i] != null && (stages[i].EligibleClasses == null || stages[i].EligibleClasses.Count == 0 ||
                    stages[i].EligibleClasses.Any(candidate => candidate != null && candidate.Equals(boundClass)))).ToArray();
            if (remaining.Length == 0 || remaining[0] != next)
                return Refuse(Text("gear.stage.class", "This bearer cannot receive the next class reward."), out error);
            int[] path = all ? remaining : new[] { next };
            bool localOnly = path.Any(i => stages[i].Scripts?.Count > 0);
            if (localOnly && !CanSkipStory(target, soul))
                return Refuse(Text("plus.stage.store","Store this item and keep its bearer active. Only reviewed stage types can skip story scripts."),out error);
            bool completing = path.Length == remaining.Length;
            if (completing && !AchievementReportingDisabled())
                return Refuse("Disable achievement reporting for this save before completing a Soulbind with the inspector.", out error);
            var bearer = soul.BoundCharacter;
            Guid[] modifiers = ModIds(target.Item);
            var expected = new List<Guid>(modifiers);
            var steps = new List<Guid[]>();
            var details = new List<string>();
            foreach (int stage in path)
            {
                var step = stages[stage];
                if (step.ItemModsToRemove == null || step.ItemModsToAdd == null ||
                    step.ItemModsToRemove.Any(m => Onyx.DataObject.IsNullOrEmpty(m) || !expected.Remove(m.ID)) ||
                    step.ItemModsToAdd.Any(m => Onyx.DataObject.IsNullOrEmpty(m) || expected.Contains(m.ID)))
                    return Refuse(Text("gear.stage.unsafe", "This progression contains scripts or conflicting modifiers."), out error);
                expected.AddRange(step.ItemModsToAdd.Select(m => m.ID));
                steps.Add(expected.ToArray());
                details.Add((stage + 1) + " · " + string.Join(", ", step.ItemModsToRemove.Select(m => "−" + m.GetDisplayName())
                    .Concat(step.ItemModsToAdd.Select(m => "+" + m.GetDisplayName())).ToArray()));
            }
            bool Bound() => SameInspectionTarget(target) && ReferenceEquals(target.Item.Soulbind, soul) &&
                ReferenceEquals(soul.BoundCharacter, bearer) && ReferenceEquals(soul.BoundClass, boundClass) &&
                soul.IsBound && (!localOnly || CanSkipStory(target, soul)) && (!completing || AchievementReportingDisabled());
            string description = Text("gear.stage", "{0} · Soulbind {1} → {2}", target.Name, previous + 1, path.Last() + 1) +
                "\n" + string.Join("\n", details.ToArray());
            if (localOnly) description = Text("plus.stage.risk",
                "Gear only. Skipping story scripts can block dialogue, quests or map reveals. Restore the checkpoint to undo.") + "\n" + description;
            preview = new InspectionChange(context, description, "Before Soulbind advancement",
                () => Bound() && soul.GetUnlockLevel() == previous && !soul.AreUnlocksComplete &&
                    (int)NextSoulbindStage.GetValue(soul) == next && ModIds(target.Item).SequenceEqual(modifiers),
                () =>
                {
                    for (int i = 0; i < path.Length; i++)
                    {
                        if (!Bound() || GameState.InCombat || GameState.IsLoading || soul.AreUnlocksComplete ||
                            (int)NextSoulbindStage.GetValue(soul) != path[i]) return false;
                        if (localOnly)
                        {
                            if (!ApplyGearStage(target, soul, stages[path[i]], path[i])) return false;
                        }
                        else
                        {
                            if (soul.GameData.UnlockStages[path[i]].Scripts?.Count > 0) return false;
                            soul.DebugLevelUp();
                        }
                        if (!Bound() || soul.GetUnlockLevel() != path[i] ||
                            !ModIds(target.Item).OrderBy(id => id).SequenceEqual(steps[i].OrderBy(id => id))) return false;
                    }
                    return !completing || soul.AreUnlocksComplete;
                });
            error = null;
            return true;
        }

        private static bool PreviewSpell(DeadfireStoryContext context, Target target, Guid spellId, int level, int index,
            out InspectionChange preview, out string error)
        {
            preview = null;
            Grimoire grimoire = target.Item.Grimoire;
            int capacity = GlobalGameSettingsGameData.Instance.GrimoireMaxSpellsPerLevel;
            if (!SupportsGrimoireLevel(grimoire, level) || grimoire.IsCasting ||
                !ReferenceEquals(grimoire.AttachedItem, target.Item) || capacity <= 0)
                return Refuse("Select a valid spell level on an idle grimoire.", out error);
            GenericAbilityGameData[] prior = NativeSpells(grimoire, level);
            bool remove = spellId == Guid.Empty;
            if (prior.Length > capacity && !remove)
                return Refuse(Text("gear.cap", "Above the native limit. Remove excess spells first. No slots are erased automatically."), out error);
            if (prior.Any(spell => spell.AbilityLevel != level) || prior.Select(spell => spell.ID).Distinct().Count() != prior.Length ||
                GrimoireSpellLevels.GetValue(grimoire) is List<GenericAbilityGameData>[] known && prior.Length != known[level - 1].Count)
                return Refuse(Text("gear.malformed", "The spell level contains duplicate, missing or mismatched spells."), out error);
            if (index < 0 || index > prior.Length || (index == prior.Length && (remove || prior.Length >= capacity)))
                return Refuse("Select an occupied spell slot or an available slot at the end of the level.", out error);
            GenericAbilityGameData original = index < prior.Length ? prior[index] : null;
            GenericAbilityGameData replacement = remove ? null : SpellChoices(level).FirstOrDefault(spell => spell.ID == spellId);
            if (!remove && (replacement == null || prior.Any(spell => spell.ID == replacement.ID)))
                return Refuse("Choose a different Wizard spell from this grimoire level.", out error);
            var expected = prior.Where((_, position) => position != index);
            if (!remove)
                expected = expected.Concat(new[] { replacement });
            Guid[] wanted = expected.Select(spell => spell.ID).ToArray();
            string operation = remove ? $"Remove {original.GetDisplayName()} from {target.Name}."
                : original == null ? $"Add {replacement.GetDisplayName()} to {target.Name}."
                : $"Replace {original.GetDisplayName()} with {replacement.GetDisplayName()} in {target.Name}.";
            operation += "\n" + Text("gear.level", "Spell level {0} · {1} → {2} / {3} slots", level, prior.Length, wanted.Length, capacity);
            preview = new InspectionChange(context, operation, "Before grimoire spell edit", () => SameInspectionTarget(target) &&
                    ReferenceEquals(target.Item.Grimoire, grimoire) && !grimoire.IsCasting &&
                    GlobalGameSettingsGameData.Instance.GrimoireMaxSpellsPerLevel == capacity &&
                    SupportsGrimoireLevel(grimoire, level) && NativeSpells(grimoire, level).SequenceEqual(prior),
                () =>
                {
                    if (original != null && !grimoire.RemoveSpell(original, true))
                        return false;
                    if (replacement != null && !grimoire.AddSpell(replacement, true))
                        return false;
                    return SameInspectionTarget(target) && NativeSpells(grimoire, level).Select(spell => spell.ID).SequenceEqual(wanted);
                });
            error = null;
            return true;
        }

        private static bool CanInspect => GameState.IsMainThread &&
            DeadfireParty.ReadState() == DeadfirePartyState.Ready && GameState.PlayerCharacter != null;

        private static IEnumerable<ItemModGameData> CompatibleInspectionModifiers(EquippableGameData definition)
        {
            if (transferableModifiers == null)
            {
                var equipment = new List<EquippableGameData>();
                ResourceManager.GetGameDataObjects(equipment);
                var recipes = new List<RecipeData>();
                ResourceManager.GetGameDataObjects(recipes);
                var recipeMods = new HashSet<Guid>(recipes.Where(recipe => !Onyx.DataObject.IsNullOrEmpty(recipe))
                    .SelectMany(recipe => (IEnumerable<ItemModGameData>)recipe.ItemModsToAdd ?? Array.Empty<ItemModGameData>())
                    .Where(mod => !Onyx.DataObject.IsNullOrEmpty(mod)).Select(mod => mod.ID));
                transferableModifiers = equipment.Where(item => !Onyx.DataObject.IsNullOrEmpty(item))
                    .SelectMany(item => TemplateModifiers(item).Where(mod => !Onyx.DataObject.IsNullOrEmpty(mod) &&
                            IsTransferableCategory(mod.EnchantCategory) && !recipeMods.Contains(mod.ID) && SupportsModifier(mod))
                        .Select(mod => (Kind: ModifierEquipmentType(item), Mod: mod)))
                    .ToLookup(pair => pair.Kind, pair => pair.Mod);
            }
            return TemplateModifiers(definition).Where(mod => !Onyx.DataObject.IsNullOrEmpty(mod) && SupportsModifier(mod, true))
                .Concat(transferableModifiers[ModifierEquipmentType(definition)])
                .GroupBy(mod => mod.ID).Select(group => group.First());
        }

        private static (Type, PermittedEquipmentSlot, WeaponType) ModifierEquipmentType(EquippableGameData item) =>
            (item.GetType(), item.EquipmentSlot, item.EquipmentType);
        private static IEnumerable<ItemModGameData> TemplateModifiers(EquippableGameData item) =>
            (IEnumerable<ItemModGameData>)item.ItemMods ?? Array.Empty<ItemModGameData>();

        private static bool IsTransferableCategory(EnchantCategory category) =>
            category == EnchantCategory.Lashing || category == EnchantCategory.Slaying ||
            category == EnchantCategory.Proofing || category == EnchantCategory.Attributes;
        private static bool AchievementReportingDisabled() =>
            DeadfireAchievements.TryRead(out DeadfireAchievements.State state) && state.Disabled;
        private static bool SupportsGrimoireLevel(Grimoire grimoire, int level) =>
            grimoire != null && GrimoireSpellLevels?.GetValue(grimoire) is List<GenericAbilityGameData>[] levels &&
            level > 0 && level <= levels.Length && levels[level - 1] != null;
        private static bool CanEditModifiers(Equippable item) => item.StackSize == 1 && item.CanEnchantItem() &&
            item.ItemData is EquippableGameData && item.Soulbind == null && ReferenceEquals(item.TalkingItem, null);
        private static bool TryInspectionTarget(Guid id, out Target target)
        {
            target = null;
            return CanInspect && id != Guid.Empty && ReadTargets(true).TryGetValue(id, out target);
        }
        private static bool SameInspectionTarget(Target expected) =>
            TryInspectionTarget(expected.Item.GetUniqueID(), out Target current) &&
            ReferenceEquals(expected.Item, current.Item) && ReferenceEquals(expected.Owner, current.Owner) &&
            ReferenceEquals(expected.ActiveOwner, current.ActiveOwner) && expected.Slot == current.Slot && expected.Position == current.Position &&
            current.Item.StackSize == 1;
        private static GenericAbilityGameData[] NativeSpells(Grimoire grimoire, int level) =>
            grimoire.GetSpellsInLevel(level).Where(spell => !Onyx.DataObject.IsNullOrEmpty(spell)).ToArray();
        private static IEnumerable<ItemMod> Mods(Equippable item) => item.AttachedItemMods.Where(mod =>
            mod != null && !Onyx.DataObject.IsNullOrEmpty(mod.ItemModData));
        private static Guid[] ModIds(Equippable item) => Mods(item).Select(mod => mod.ItemModData.ID).ToArray();
    }
}
