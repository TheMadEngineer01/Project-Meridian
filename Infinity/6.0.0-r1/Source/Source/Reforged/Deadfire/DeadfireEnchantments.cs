using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Game;
using Game.GameData;
using OEIFormats.FlowCharts;
using UnityEngine;
using LogicalOperator = OEIFormats.FlowCharts.LogicalOperator;
using WeaponSet = Game.WeaponSet;

namespace UnityConsole.Reforged.Deadfire
{
    internal sealed class DeadfireEnchantmentItem
    {
        internal DeadfireEnchantments.Target CaptainTarget;
        internal string CaptainSummary;
        internal DeadfireEnchantmentItem(Guid itemId, Guid definitionId, string name, string location)
        {
            ItemId = itemId;
            DefinitionId = definitionId;
            Name = name;
            Location = location;
        }

        internal Guid ItemId { get; }
        internal Guid DefinitionId { get; }
        internal string Name { get; }
        internal string Location { get; }
    }

    internal sealed class DeadfireEnchantmentBranch
    {
        internal DeadfireEnchantmentBranch(Guid recipeId, string name, bool applied, string unavailable,
            IReadOnlyList<Guid> compatibleRecipeIds)
        {
            RecipeId = recipeId;
            Name = name;
            IsApplied = applied;
            UnavailableReason = unavailable;
            CompatibleRecipeIds = compatibleRecipeIds;
        }

        internal Guid RecipeId { get; }
        internal string Name { get; }
        internal bool IsApplied { get; }
        internal string UnavailableReason { get; }
        internal IReadOnlyList<Guid> CompatibleRecipeIds { get; }
    }

    internal sealed class DeadfireEnchantmentPreview
    {
        internal DeadfireEnchantmentPreview(DeadfireEnchantments.Plan change, string notes)
        {
            Change = change;
            Notes = notes;
            Additions = Array.AsReadOnly(change.Additions.Select(mod => mod.GetDisplayName()).ToArray());
            Removals = Array.AsReadOnly(change.Removals.Select(mod => mod.ItemModData.GetDisplayName()).ToArray());
            RetainedBranches = Array.AsReadOnly(change.Retained.Select(mod => mod.GetDisplayName()).ToArray());
        }

        internal DeadfireEnchantments.Plan Change { get; }
        internal string ItemName => Change.Before.Target.Name;
        internal string Location => Change.Before.Target.Location;
        internal IReadOnlyList<string> Additions { get; }
        internal IReadOnlyList<string> Removals { get; }
        internal IReadOnlyList<string> RetainedBranches { get; }
        internal string Notes { get; }
    }

    internal sealed class DeadfireEnchantmentUndo
    {
        internal DeadfireEnchantmentUndo(DeadfireEnchantments.State before, DeadfireEnchantments.State after,
            long revision)
        {
            Before = before;
            After = after;
            Revision = revision;
        }

        internal DeadfireEnchantments.State Before { get; }
        internal DeadfireEnchantments.State After { get; }
        internal long Revision { get; }
    }

    internal static partial class DeadfireEnchantments
    {
        // Native AttachItemModHelper and DestroyItemMod both invalidate this derived value after editing.
        private static readonly FieldInfo ItemModValue = typeof(Equippable)
            .GetField("m_itemModsValue", BindingFlags.Instance | BindingFlags.NonPublic);
        private static Dictionary<Guid, List<Branch>> catalog;
        private static long revision;
        private static bool changing;

        internal static IReadOnlyList<DeadfireEnchantmentItem> GetItems()
        {
            if (!CanRead())
                return Array.Empty<DeadfireEnchantmentItem>();

            var items = new List<DeadfireEnchantmentItem>();
            foreach (Target target in ReadTargets().Values)
            {
                items.Add(new DeadfireEnchantmentItem(target.Item.GetUniqueID(), target.Item.ItemData.ID,
                    target.Name, target.Location) {
                    CaptainTarget = target, CaptainSummary = CaptainEffects(target) });
            }
            items.Sort((left, right) =>
            {
                int order = string.Compare(left.Name, right.Name, StringComparison.CurrentCulture);
                return order != 0 ? order : left.ItemId.CompareTo(right.ItemId);
            });
            return items.AsReadOnly();
        }

        internal static IReadOnlyList<DeadfireEnchantmentBranch> GetBranches(Guid itemId)
        {
            if (!TryReadState(itemId, out State state, out _))
                return Array.Empty<DeadfireEnchantmentBranch>();

            List<Branch> authored = GetCatalog()[state.Target.Item.ItemData.ID];
            var output = new List<DeadfireEnchantmentBranch>();
            foreach (Branch branch in authored)
            {
                Guid[] compatible = authored.Where(other => IsCompatible(branch, other))
                    .Select(other => other.Recipe.ID).ToArray();
                bool applied = HasModifier(state, branch.Result.ID);
                string reason = applied ? null : CanPlan(state, branch, null, out _, out string error) ? null : error;
                output.Add(new DeadfireEnchantmentBranch(branch.Recipe.ID, branch.Recipe.GetDisplayName(),
                    applied, reason, Array.AsReadOnly(compatible)));
            }
            output.Sort((left, right) => string.Compare(left.Name, right.Name, StringComparison.CurrentCulture));
            return output.AsReadOnly();
        }

        internal static bool TryPreview(Guid itemId, Guid recipeId, out DeadfireEnchantmentPreview preview,
            out string error) => TryPreview(itemId, recipeId, Guid.Empty, out preview, out error);

        internal static bool TryPreview(Guid itemId, Guid firstRecipeId, Guid secondRecipeId,
            out DeadfireEnchantmentPreview preview, out string error)
        {
            preview = null;
            if (!TryReadState(itemId, out State before, out error))
                return false;

            List<Branch> authored = GetCatalog()[before.Target.Item.ItemData.ID];
            Branch first = authored.Find(branch => branch.Recipe.ID == firstRecipeId);
            Branch second = authored.Find(branch => branch.Recipe.ID == secondRecipeId);
            if (first == null || (secondRecipeId != Guid.Empty && (second == null || ReferenceEquals(first, second))))
                return Refuse("Choose authored branches for this exact item.", out error);
            if (!CanPlan(before, first, second, out Plan plan, out error))
                return false;

            string notes = "Uses no crafting ingredients. Deadfire determines how the effects stack.";
            if (plan.Additions.Concat(plan.Retained).Count(mod => mod.DamageProcs?.Length > 0) > 1)
                notes += " Both branches include native bonus damage.";
            preview = new DeadfireEnchantmentPreview(plan, notes);
            return true;
        }

        internal static bool TryPreviewRemoval(Guid itemId, Guid recipeId, out DeadfireEnchantmentPreview preview, out string error)
        {
            preview = null;
            if (!TryReadState(itemId, out State before, out error))
                return false;
            Branch branch = GetCatalog()[before.Target.Item.ItemData.ID].Find(b => b.Recipe.ID == recipeId);
            if (branch == null || !PlanRemoval(before, branch, out Plan plan, out error))
                return false;
            preview = new DeadfireEnchantmentPreview(plan, "Remove this upgrade without a refund. Save first. Undo requires the same item state.");
            return true;
        }

        private static bool PlanRemoval(State state, Branch branch, out Plan plan, out string error)
        {
            plan = null;
            var family = GetCatalog()[state.Target.Item.ItemData.ID];
            var mod = state.Mods.FirstOrDefault(m => m.ItemModData.ID == branch.Result.ID);
            // Keep one compatible branch so the consumed base modifier remains accounted for.
            var sibling = family.FirstOrDefault(b => IsCompatible(branch, b) && HasModifier(state, b.Result.ID));
            if (mod == null || mod.Abilities.Count != 0 || sibling == null ||
                family.Any(b => HasModifier(state, b.Result.ID) && (b.Recipe.PrerequisiteItemModID == branch.Result.ID ||
                    b.Conditions.Any(c => !c.Absent && c.ModifierId == branch.Result.ID))))
                return Refuse("Removal requires an independent paired upgrade with a compatible branch remaining.", out error);
            plan = new Plan(state, branch, null, Array.Empty<ItemModGameData>(), new[] { mod }, new[] { sibling.Result });
            error = null;
            return true;
        }

        internal static bool TryApply(DeadfireEnchantmentPreview preview, out DeadfireEnchantmentUndo undo,
            out string error)
        {
            undo = null;
            if (preview == null || preview.Change.Before.Revision != revision)
                return Refuse("Preview the current enchantments again.", out error);
            Plan plan = preview.Change;
            if (!TryReadState(plan.Before.Target.Item.GetUniqueID(), out State current, out error))
                return false;
            Plan refreshed;
            if (!plan.Before.Matches(current) || !(plan.Additions.Length == 0
                ? PlanRemoval(current, plan.First, out refreshed, out _)
                : CanPlan(current, plan.First, plan.Second, out refreshed, out _)))
                return Refuse("The item or its enchantments changed. Preview the change again.", out error);

            var created = new List<ItemMod>();
            changing = true;
            try
            {
                foreach (ItemModGameData data in refreshed.Additions)
                {
                    ItemMod mod = ItemModManager.Allocate(data);
                    if (mod == null)
                        throw new InvalidOperationException("Deadfire did not allocate the enchantment.");
                    created.Add(mod);
                    mod.Initialize(current.Target.Item);
                }
                ItemMod[] result = current.Mods.Where(mod => !refreshed.Removals.Contains(mod)).Concat(created).ToArray();
                if (!TryReplace(current, result, out State after, out error))
                    return false;
                undo = new DeadfireEnchantmentUndo(current, after, ++revision);
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Reforged could not allocate an enchantment: " + exception.GetType().Name);
                return Refuse("Deadfire could not create the selected enchantments.", out error);
            }
            finally
            {
                DestroyDetached(current.Target.Item, created);
                changing = false;
            }
        }

        internal static bool TryUndo(DeadfireEnchantmentUndo undo, out string error)
        {
            if (undo == null || undo.Revision != revision)
                return Refuse("This enchantment change can no longer be undone.", out error);
            if (!TryReadState(undo.After.Target.Item.GetUniqueID(), out State current, out error))
                return false;
            if (!undo.After.Matches(current) || !undo.Before.HasOriginalModifiers())
                return Refuse("The item or its enchantments changed. The previous change cannot be undone.", out error);

            changing = true;
            try
            {
                if (!TryReplace(current, undo.Before.Mods, out _, out error))
                    return false;
                DestroyDetached(current.Target.Item, current.Mods.Except(undo.Before.Mods));
                revision++;
                return true;
            }
            finally
            {
                changing = false;
            }
        }

        private static bool CanPlan(State state, Branch first, Branch second, out Plan result, out string error)
        {
            result = null;
            List<Branch> authored = GetCatalog()[state.Target.Item.ItemData.ID];
            List<Branch> alternatives = authored.Where(branch => AreAlternatives(first, branch)).ToList();
            Branch[] installed = alternatives.Where(branch => HasModifier(state, branch.Result.ID)).ToArray();
            if (second != null)
            {
                if (!IsCompatible(first, second))
                    return Refuse("These branches use incompatible or unsupported native effects.", out error);
                if (installed.Any(branch => !ReferenceEquals(branch, second)))
                    return Refuse("Another branch is already installed in this choice.", out error);
            }
            else
            {
                if (installed.Length > 1 || HasModifier(state, first.Result.ID))
                    return Refuse("The selected branch is already applied or this choice already has two branches.", out error);
                if (installed.Length == 1)
                    second = installed[0];
                if (second != null ? !IsCompatible(first, second) : !SupportsModifier(first.Result) ||
                    (first.Removal != null && !SupportsModifier(first.Removal)))
                    return Refuse("These branches use incompatible or unsupported native effects.", out error);
            }

            // Native status handling can coalesce matching effects across different recipe families.
            foreach (Branch candidate in new[] { first, second })
            {
                if (candidate == null || HasModifier(state, candidate.Result.ID))
                    continue;
                var effects = new HashSet<Guid>(Effects(candidate.Result).Select(effect => effect.ID));
                if (state.Mods.Any(mod => mod.ItemModData.ID != candidate.Removal?.ID &&
                    Effects(mod.ItemModData).Any(effect => effects.Contains(effect.ID))))
                    return Refuse("Another modifier already supplies one of these effects.", out error);
            }
            var additions = new List<ItemModGameData>();
            var removals = new List<ItemMod>();
            var retained = new List<ItemModGameData>();
            if (!TryPlanBranch(state, first, second, additions, removals, retained, out error) ||
                (second != null && !TryPlanBranch(state, second, first, additions, removals, retained, out error)))
                return false;
            if (additions.Count == 0)
                return Refuse("The selected branches are already applied.", out error);

            result = new Plan(state, first, second, additions.ToArray(), removals.ToArray(), retained.ToArray());
            error = null;
            return true;
        }

        private static bool TryPlanBranch(State state, Branch branch, Branch other, List<ItemModGameData> additions,
            List<ItemMod> removals, List<ItemModGameData> retained, out string error)
        {
            error = null;
            if (HasModifier(state, branch.Result.ID))
            {
                retained.Add(branch.Result);
                return true;
            }

            Guid otherResult = other?.Result.ID ?? Guid.Empty;
            foreach (Condition rule in branch.Conditions)
            {
                if (rule.Absent && rule.ModifierId == otherResult)
                    continue;
                if (HasModifier(state, rule.ModifierId) == rule.Absent)
                    return Refuse("The item's current enchantments do not satisfy the authored recipe.", out error);
            }

            Guid prerequisite = branch.Recipe.PrerequisiteItemModID;
            bool replacedByOther = other != null && other.Recipe.PrerequisiteItemModID == prerequisite &&
                other.Removal?.ID == prerequisite && HasModifier(state, otherResult);
            if (prerequisite != Guid.Empty && !HasModifier(state, prerequisite) && !replacedByOther)
                return Refuse("The item is missing the branch's authored prerequisite.", out error);

            if (branch.Removal != null)
            {
                ItemMod remove = state.Mods.FirstOrDefault(mod => mod.ItemModData.ID == branch.Removal.ID);
                if (remove == null && !replacedByOther)
                    return Refuse("The item is missing the modifier this branch replaces.", out error);
                if (remove != null && !removals.Contains(remove))
                {
                    if (remove.Abilities.Count != 0)
                        return Refuse("This modifier has a live ability and cannot be restored exactly.", out error);
                    removals.Add(remove);
                }
            }
            additions.Add(branch.Result);
            return true;
        }

        private static bool HasModifier(State state, Guid id) =>
            state.Mods.Any(mod => mod.ItemModData.ID == id);

        private static bool TryReplace(State before, ItemMod[] wanted, out State after, out string error)
        {
            after = null;
            Target target = before.Target;
            ItemMod[] changed = before.Mods.Except(wanted).Concat(wanted.Except(before.Mods)).ToArray();
            try
            {
                SetModifiers(target, wanted, changed);
                if (!TryReadStateCore(target.Item.GetUniqueID(), out after, out _) || !before.SameTarget(after) ||
                    !wanted.SequenceEqual(after.Mods))
                    throw new InvalidOperationException("Deadfire returned an unexpected modifier list.");
                error = null;
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Reforged enchantment change failed: " + exception.GetType().Name);
                try
                {
                    if (TryReadStateCore(target.Item.GetUniqueID(), out State current, out _) && before.SameTarget(current) &&
                        current.Mods.All(mod => wanted.Contains(mod) || before.Mods.Contains(mod)))
                        SetModifiers(target, before.Mods, changed);
                }
                catch (Exception recovery)
                {
                    Debug.LogWarning("Reforged enchantment recovery failed: " + recovery.GetType().Name);
                }
                bool restored = TryReadStateCore(target.Item.GetUniqueID(), out State restoredState, out _) &&
                    before.Matches(restoredState);
                return Refuse(restored
                    ? "Deadfire declined the change. The previous enchantments were restored."
                    : "The previous enchantments could not be verified. Check the item before retrying.", out error);
            }
        }

        private static void SetModifiers(Target target, ItemMod[] wanted, ItemMod[] changed)
        {
            Equippable item = target.Item;
            // Adjust native effects only for changed modifiers so unrelated abilities and charges remain intact.
            if (target.ActiveOwner != null)
            {
                foreach (ItemMod mod in changed)
                    mod.RemoveEquipEffects(target.ActiveOwner, item);
            }

            item.AttachedItemMods.Clear();
            item.AttachedItemMods.AddRange(wanted);
            if (target.ActiveOwner != null)
            {
                foreach (ItemMod mod in changed)
                {
                    if (wanted.Contains(mod))
                        mod.ApplyEquipEffects(target.ActiveOwner, target.Slot, Equippable.EquipmentSlotToAbilityType(target.Slot));
                }
            }
            ItemModValue.SetValue(item, (Onyx.OnyxInt)(-1));
            item.OnItemModsChanged.Trigger(item);
        }

        private static void DestroyDetached(Equippable item, IEnumerable<ItemMod> mods)
        {
            foreach (ItemMod mod in mods)
            {
                if (item.AttachedItemMods.Contains(mod))
                    continue;
                try { mod.Destroy(); }
                catch (Exception exception) { Debug.LogWarning("Reforged could not discard a detached enchantment: " + exception.GetType().Name); }
            }
        }

        private static bool TryReadState(Guid itemId, out State state, out string error)
        {
            if (changing)
            {
                state = null;
                return Refuse("An enchantment change is already in progress.", out error);
            }
            return TryReadStateCore(itemId, out state, out error);
        }

        private static bool TryReadStateCore(Guid itemId, out State state, out string error)
        {
            state = null;
            if (!CanRead())
                return Refuse("Enchantments require a loaded game outside combat.", out error);
            if (ItemModValue == null || !ReadTargets().TryGetValue(itemId, out Target target))
                return Refuse("Select an individual unique item in the party's possession.", out error);
            if (!target.Item.CanEnchantItem())
                return Refuse("Deadfire has locked this item's equipment slot.", out error);

            var seen = new HashSet<Guid>();
            var seenDefinitions = new HashSet<Guid>();
            foreach (ItemMod mod in target.Item.AttachedItemMods)
            {
                if (mod == null || Onyx.DataObject.IsNullOrEmpty(mod.ItemModData) || mod.GetUniqueID() == Guid.Empty ||
                    !seen.Add(mod.GetUniqueID()) || !seenDefinitions.Add(mod.ItemModData.ID))
                    return Refuse("The item has incomplete or duplicate enchantments.", out error);
            }
            state = new State(target, revision);
            error = null;
            return true;
        }

        private static bool CanRead() => GameState.IsMainThread &&
            DeadfireParty.ReadState() == DeadfirePartyState.Ready && !GameState.InCombat &&
            !ShipDuelManager.IsInCombatEncounter() && GameState.PlayerCharacter != null;

        private static Dictionary<Guid, Target> ReadTargets(bool inspection = false)
        {
            var items = new Dictionary<Guid, Target>();
            var conflicted = new HashSet<Guid>();
            var actors = new HashSet<GameObject>();
            Player player = GameState.PlayerCharacter;
            StashInventory stash = player.Inventory == null ? null : player.Inventory.GetComponent<StashInventory>();
            AddInventory(stash, "Party stash", items, conflicted, inspection);
            actors.Add(player.gameObject);
            PartyManager manager = PartyManager.Instance;
            if (manager != null)
            {
                foreach (PartyMember member in manager.GetActivePartyMembers())
                {
                    if (member != null && !member.IsDead)
                        actors.Add(member.gameObject);
                }
            }
            foreach (GameObject actor in actors)
            {
                AddInventory(actor.GetComponent<Inventory>(), inspection
                    ? CharacterStatsUtility.Name(actor) + " · Inventory" : "Party member inventory", items, conflicted, inspection);
                Equipment equipment = actor.GetComponent<Equipment>();
                EquipmentSet set = equipment == null ? null : equipment.EquippedItems;
                if (set == null || equipment.IsSwappingSummonedWeapon || equipment.HasSummonedWeapon)
                    continue;
                if (set.Slots != null)
                {
                    for (int index = 0; index < set.Slots.Length; index++)
                        AddEquipped(set.Slots[index], equipment, actor, (EquipmentSlot)index, true, items, conflicted, inspection);
                }
                if (set.WeaponSets != null)
                {
                    for (int index = 0; index < set.WeaponSets.Length; index++)
                    {
                        WeaponSet weapons = set.WeaponSets[index];
                        if (weapons == null)
                            continue;
                        bool active = index == set.SelectedWeaponSet;
                        AddEquipped(weapons.RealPrimaryWeapon, equipment, actor, EquipmentSlot.PrimaryWeapon, active, items, conflicted, inspection);
                        AddEquipped(weapons.RealSecondaryWeapon, equipment, actor, EquipmentSlot.SecondaryWeapon, active, items, conflicted, inspection);
                    }
                }
            }
            foreach (Guid id in conflicted)
                items.Remove(id);
            return items;
        }

        private static void AddInventory(BaseInventory inventory, string location, Dictionary<Guid, Target> items,
            HashSet<Guid> conflicted, bool inspection)
        {
            if (inventory == null)
                return;
            foreach (Item entry in inventory)
            {
                if (entry is Equippable item && item.Location == Item.ItemLocation.Stored &&
                    ReferenceEquals(item.StoredInventory, inventory) && ReferenceEquals(item.EquippedOwner, null))
                    AddTarget(item, inventory, null, EquipmentSlot.None, location, items, conflicted, inspection);
            }
        }

        private static void AddEquipped(Equippable item, Equipment equipment, GameObject actor, EquipmentSlot slot,
            bool active, Dictionary<Guid, Target> items, HashSet<Guid> conflicted, bool inspection)
        {
            if (item == null || (active && !ReferenceEquals(item.EquippedOwner, actor)))
                return;
            if (!active && item.EquippedOwner != null)
                return;
            string location = active ? "Equipped" : "Inactive weapon set";
            if (inspection)
                location += " · " + CharacterStatsUtility.Name(actor);
            AddTarget(item, equipment, active ? actor : null, slot, location, items, conflicted, inspection);
        }

        private static void AddTarget(Equippable item, object owner, GameObject activeOwner, EquipmentSlot slot,
            string location, Dictionary<Guid, Target> items, HashSet<Guid> conflicted, bool inspection)
        {
            if (item.Destroyed || item.Location == Item.ItemLocation.Dragged ||
                item.GetUniqueID() == Guid.Empty || item.IsSummoned || item.IsPlaceholder || item.LockedVisible ||
                item.AttachedItemMods == null || Onyx.DataObject.IsNullOrEmpty(item.ItemData))
                return;
            if (!inspection && (item.StackSize != 1 || item.Soulbind != null || item.Grimoire != null ||
                !ReferenceEquals(item.TalkingItem, null) || !GetCatalog().ContainsKey(item.ItemData.ID)))
                return;

            Guid id = item.GetUniqueID();
            if (items.TryGetValue(id, out Target existing))
            {
                if (!ReferenceEquals(existing.Item, item) || !ReferenceEquals(existing.Owner, owner))
                    conflicted.Add(id);
                return;
            }
            items.Add(id, new Target(item, owner, activeOwner, slot, location));
        }

        private static Dictionary<Guid, List<Branch>> GetCatalog()
        {
            if (catalog != null)
                return catalog;

            var recipes = new List<RecipeData>();
            ResourceManager.GetGameDataObjects(recipes);
            var grouped = new Dictionary<Guid, List<Branch>>();
            foreach (RecipeData recipe in recipes)
            {
                if (!TryReadBranch(recipe, out EquippableGameData definition, out Branch branch))
                    continue;
                if (!grouped.TryGetValue(definition.ID, out List<Branch> branches))
                    grouped.Add(definition.ID, branches = new List<Branch>());
                branches.Add(branch);
            }

            catalog = new Dictionary<Guid, List<Branch>>();
            foreach (KeyValuePair<Guid, List<Branch>> entry in grouped)
            {
                if (entry.Value.Any(branch => SupportsModifier(branch.Result)))
                    catalog.Add(entry.Key, entry.Value);
            }
            return catalog;
        }

        private static bool TryReadBranch(RecipeData recipe, out EquippableGameData definition, out Branch branch)
        {
            definition = null;
            branch = null;
            if (recipe?.RecipeComponent == null || recipe.CanModifySpecificItems?.Count != 1 ||
                recipe.ItemModsToAdd?.Count != 1 || recipe.ItemModsToRemove?.Count > 1 ||
                recipe.Output?.Length > 0 || recipe.CraftingLocation != CraftingLocation.None ||
                recipe.CanModifyWeapons || recipe.CanModifyArmor || recipe.CanModifyShields ||
                recipe.VisibilityConditions?.Components?.Count > 0)
                return false;

            definition = recipe.CanModifySpecificItems[0];
            if (Onyx.DataObject.IsNullOrEmpty(definition) || !definition.IsUnique || definition.IsQuestItem ||
                definition.IsPlaceholder || definition.MaxStackSize != 1 ||
                (definition.FilterType != ItemFilter.Weapons && definition.FilterType != ItemFilter.Armor) ||
                definition.GetComponent<SoulbindComponent>() != null ||
                definition.GetComponent<TalkingItemComponent>() != null)
                return false;

            ItemModGameData add = recipe.ItemModsToAdd[0];
            ItemModGameData remove = recipe.ItemModsToRemove?.Count == 1 ? recipe.ItemModsToRemove[0] : null;
            if (Onyx.DataObject.IsNullOrEmpty(add) ||
                (recipe.ItemModsToRemove?.Count == 1 && Onyx.DataObject.IsNullOrEmpty(remove)) ||
                (remove != null && remove.ID != recipe.PrerequisiteItemModID) ||
                !TryReadConditions(recipe.CreationConditions, out Condition[] conditions))
                return false;
            branch = new Branch(recipe, add, remove, conditions);
            return true;
        }

        private static bool TryReadConditions(ConditionalExpression expression, out Condition[] conditions)
        {
            conditions = null;
            if (expression?.Components == null || expression.Operator != LogicalOperator.And)
                return false;
            var rules = new List<Condition>(expression.Components.Count);
            foreach (ExpressionComponent component in expression.Components)
            {
                if (!(component is ConditionalCall call) || call.Operator != LogicalOperator.And ||
                    call.Data?.FullName != "Boolean HasItemMod(Guid)" || call.Data.Parameters?.Count != 1 ||
                    !Guid.TryParse(call.Data.Parameters[0], out Guid modifier) || modifier == Guid.Empty)
                    return false;
                rules.Add(new Condition(modifier, call.Not));
            }
            conditions = rules.ToArray();
            return true;
        }

        private static bool AreAlternatives(Branch left, Branch right) =>
            left.Result.ID != right.Result.ID && left.Recipe.PrerequisiteItemModID == right.Recipe.PrerequisiteItemModID &&
            left.Removal?.ID == right.Removal?.ID &&
            left.Conditions.Any(rule => rule.Absent && rule.ModifierId == right.Result.ID) &&
            right.Conditions.Any(rule => rule.Absent && rule.ModifierId == left.Result.ID);

        private static bool IsCompatible(Branch left, Branch right)
        {
            if (!AreAlternatives(left, right) || !SupportsModifier(left.Result) || !SupportsModifier(right.Result) ||
                (left.Removal != null && !SupportsModifier(left.Removal)))
                return false;

            // Overlapping status definitions can be merged or replaced by native status handling.
            var leftEffects = new HashSet<Guid>(Effects(left.Result).Select(effect => effect.ID));
            return !Effects(right.Result).Any(effect => leftEffects.Contains(effect.ID));
        }

        private static bool SupportsModifier(ItemModGameData mod, bool allowQuality = false) =>
            mod.ItemModComponent != null && mod.Components.Count == 1 && (allowQuality || !ItemModManager.IsModQualityMod(mod)) &&
            !mod.CursesItem && mod.DurabilityDamage == 0f && mod.AbilitiesOnEquip?.Count == 0 &&
            mod.AbilityModsOnEquip?.Count == 0 && !(mod.OnEquipVisualEffects?.Length > 0) &&
            mod.StatusEffectsOnEquip.All(effect => effect.DurationType == StatusEffectDurationType.Infinite &&
                effect.ApplicationType == StatusEffectApplyType.ApplyOnStart) && Effects(mod).All(SupportsEffect);

        private static IEnumerable<StatusEffectGameData> Effects(ItemModGameData mod) =>
            mod.StatusEffectsOnEquip.Concat(mod.StatusEffectsOnAttack).Concat(mod.StatusEffectsOnLaunch);

        private static bool SupportsEffect(StatusEffectGameData effect)
        {
            if (Onyx.DataObject.IsNullOrEmpty(effect) || effect.ItemValueID != Guid.Empty ||
                effect.AttackOverrideValue != OverrideAttackValue.None)
                return false;
            switch (effect.StatusEffectType)
            {
                case StatusEffectType.None:
                case StatusEffectType.Health:
                case StatusEffectType.ReviveAndAddHealth:
                case StatusEffectType.SummonConsumable:
                case StatusEffectType.SummonWeaponPrimarySlot:
                case StatusEffectType.SummonWeaponSecondarySlot:
                case StatusEffectType.SpellSteal:
                case StatusEffectType.BonusWeaponSets:
                    return false;
                default:
                    return true;
            }
        }

        private static bool Refuse(string message, out string error)
        {
            error = message;
            return false;
        }

        internal sealed class Target
        {
            internal readonly int Position;
            internal Target(Equippable item, object owner, GameObject activeOwner, EquipmentSlot slot, string location)
            {
                Item = item;
                Position = item.UiSlot;
                Owner = owner;
                ActiveOwner = activeOwner;
                Slot = slot;
                Location = location;
            }

            internal Equippable Item { get; }
            internal object Owner { get; }
            internal GameObject ActiveOwner { get; }
            internal EquipmentSlot Slot { get; }
            internal string Name => Item.GetName(Game.GameData.Gender.Male);
            internal string Location { get; }
        }

        internal sealed class State
        {
            private readonly Player player = GameState.PlayerCharacter;
            private readonly int sceneLoads = GameState.NumSceneLoads;
            private readonly Guid definition;
            private readonly Guid[] modifierDefinitions;

            internal State(Target target, long revision)
            {
                Target = target;
                Revision = revision;
                definition = target.Item.ItemData.ID;
                Mods = target.Item.AttachedItemMods.ToArray();
                modifierDefinitions = Mods.Select(mod => mod.ItemModData.ID).ToArray();
            }

            internal Target Target { get; }
            internal long Revision { get; }
            internal ItemMod[] Mods { get; }

            internal bool SameTarget(State other) =>
                ReferenceEquals(player, other.player) && sceneLoads == other.sceneLoads && definition == other.definition &&
                ReferenceEquals(Target.Item, other.Target.Item) && ReferenceEquals(Target.Owner, other.Target.Owner) &&
                ReferenceEquals(Target.ActiveOwner, other.Target.ActiveOwner) && Target.Slot == other.Target.Slot && Target.Position == other.Target.Position;

            internal bool HasOriginalModifiers() =>
                Mods.Select(mod => mod.ItemModData.ID).SequenceEqual(modifierDefinitions);

            internal bool Matches(State other) =>
                SameTarget(other) && Mods.SequenceEqual(other.Mods) && modifierDefinitions.SequenceEqual(other.modifierDefinitions);
        }

        internal sealed class Plan
        {
            internal Plan(State before, Branch first, Branch second, ItemModGameData[] additions,
                ItemMod[] removals, ItemModGameData[] retained)
            {
                Before = before;
                First = first;
                Second = second;
                Additions = additions;
                Removals = removals;
                Retained = retained;
            }

            internal State Before { get; }
            internal Branch First { get; }
            internal Branch Second { get; }
            internal ItemModGameData[] Additions { get; }
            internal ItemMod[] Removals { get; }
            internal ItemModGameData[] Retained { get; }
        }

        internal sealed class Branch
        {
            internal Branch(RecipeData recipe, ItemModGameData result, ItemModGameData removal, Condition[] conditions)
            {
                Recipe = recipe;
                Result = result;
                Removal = removal;
                Conditions = conditions;
            }
            internal RecipeData Recipe { get; }
            internal ItemModGameData Result { get; }
            internal ItemModGameData Removal { get; }
            internal Condition[] Conditions { get; }
        }

        internal readonly struct Condition
        {
            internal Condition(Guid modifierId, bool absent)
            {
                ModifierId = modifierId;
                Absent = absent;
            }
            internal Guid ModifierId { get; }
            internal bool Absent { get; }
        }
    }
}
