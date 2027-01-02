using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using Game;
using Game.GameData;
using D = UnityConsole.Reforged.Deadfire.DeadfireInventoryCategory;

namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class DeadfireInventory
    {
        internal enum Restriction { None, Protected, Quest, Script, Template, Unsupported, Confirm, Wintertide }
        internal static readonly Guid Wintertide = new Guid("8f620341-704f-4dbf-8ec8-dcd9d61b3411");

        internal sealed class CatalogEntry
        {
            internal ItemGameData Data;
            internal DeadfireInventoryItem Row;
            internal D Category => Row.Category;
            internal string Tags, Key, LootList, Recipe, Loadout;
            internal int LootCount, RecipeCount, LoadoutCount;
            internal bool Bound, Quest, Unlisted, Test, Scripted, Legacy;
            internal bool Advanced => Unlisted || Test;
            internal bool Special => Bound || Data.IsUnique || Advanced || Category == D.Artifacts || Scripted;
            internal Restriction Safety;
            internal bool CanCopy => Safety == Restriction.None || Safety == Restriction.Confirm || Safety == Restriction.Wintertide;
            internal bool Matches(D filter)
            {
                if (filter == D.Advanced) return Advanced;
                if (filter == D.Artifacts) return Data.FilterType == ItemFilter.Artifact;
                if (filter == D.Quest) return Quest;
                if (Advanced) return false;
                return filter == D.All || filter == Category || (filter == D.Unique && Data.IsUnique) ||
                    (filter == D.Soulbound && Bound) || (filter == D.Weapons && Category == D.Shields);
            }
        }

        // Browse and mutation eligibility intentionally have separate boundaries.
        internal sealed class CatalogIndex
        {
            internal readonly Dictionary<Guid, CatalogEntry> ById = new Dictionary<Guid, CatalogEntry>();
            internal readonly List<CatalogEntry> Rows = new List<CatalogEntry>();
            internal readonly List<ItemGameData> Input = new List<ItemGameData>();
            internal int Scanned, Invalid, Repeats, Failed, MissingNames, OriginFailures, Origins;
            internal bool Paused = false, Done, Descriptions;
            internal double PeakMs;
            internal IEnumerator<int> Steps;
        }

        internal static CatalogIndex Catalog { get; private set; }
        internal static string[] CurrentMerchants(Guid id)
        {
            if (!GameState.IsMainThread || id == Guid.Empty || GameState.IsLoading) return Array.Empty<string>();
            var names = new SortedSet<string>(StringComparer.CurrentCultureIgnoreCase);
            foreach (Store vendor in UnityEngine.Object.FindObjectsOfType<Store>())
            {
                if (!vendor || !vendor.gameObject.activeInHierarchy) continue;
                // This native getter returns existing stock. It never generates or replenishes a shop.
                BaseInventory stock = vendor.GetStoreInventory();
                if (stock == null) continue;
                foreach (Item item in stock)
                    if (item?.ItemData?.ID == id && !item.Destroyed && item.StackSize > 0)
                    {
                        names.Add(vendor.gameObject.name);
                        break;
                    }
            }
            return names.ToArray();
        }
        internal static int CatalogVersion { get; private set; }
        internal static CatalogEntry Entry(Guid id) =>
            Catalog != null && Catalog.ById.TryGetValue(id, out CatalogEntry entry) ? entry : null;

        internal static void RestartCatalog(bool descriptions)
        {
            var next = new CatalogIndex { Descriptions = descriptions };
            var watch = Stopwatch.StartNew();
            ResourceManager.GetGameDataObjects(next.Input);
            next.PeakMs = watch.Elapsed.TotalMilliseconds;
            next.Steps = IndexSteps(next).GetEnumerator();
            StopIndex();
            Catalog = next;
            UpdateIndex();
        }

        static partial void StopIndex()
        {
            Catalog?.Steps?.Dispose();
            Catalog = null;
            CatalogVersion++;
        }

        static partial void UpdateIndex()
        {
            CatalogIndex index = Catalog;
            if (index == null || index.Paused || index.Done || GameState.IsLoading || !GameState.IsInGameSession)
                return;
            var watch = Stopwatch.StartNew();
            int before = index.Scanned;
            try
            {
                for (int n = 0; n < 100 && watch.Elapsed.TotalMilliseconds < 1.4; n++)
                    if (!index.Steps.MoveNext()) { index.Done = true; break; }
            }
            catch (Exception) { index.OriginFailures++; index.Done = true; }
            if (index.Done || index.Scanned == index.Input.Count && before != index.Scanned || index.Scanned / 512 != before / 512)
                CatalogVersion++;
            index.PeakMs = Math.Max(index.PeakMs, watch.Elapsed.TotalMilliseconds);
        }

        private static IEnumerable<int> IndexSteps(CatalogIndex index)
        {
            foreach (ItemGameData data in index.Input)
            {
                index.Scanned++;
                try
                {
                    if (data == null || data.ID == Guid.Empty || data.ItemComponent == null || data.IsPlaceholder)
                        index.Invalid++;
                    else if (index.ById.ContainsKey(data.ID)) index.Repeats++;
                    else
                    {
                        CatalogEntry entry = Describe(data, index);
                        index.ById.Add(data.ID, entry);
                        index.Rows.Add(entry);
                    }
                }
                catch (Exception) { index.Failed++; }
                yield return 0;
            }
            var lists = new List<LootListGameData>();
            ResourceManager.GetGameDataObjects(lists);
            foreach (var source in lists)
            {
                try
                {
                    if (source?.Items != null)
                        foreach (var drop in source.Items)
                            if (drop != null && index.ById.TryGetValue(drop.ItemID, out CatalogEntry entry))
                            {
                                if (entry.LootCount++ == 0) entry.LootList = source.DebugName;
                            }
                    index.Origins++;
                }
                catch (Exception) { index.OriginFailures++; }
                yield return 0;
            }
            var recipes = new List<RecipeData>();
            ResourceManager.GetGameDataObjects(recipes);
            foreach (var recipe in recipes)
            {
                try
                {
                    if (recipe?.Output != null)
                        foreach (var product in recipe.Output)
                            if (product != null && index.ById.TryGetValue(product.ItemID, out CatalogEntry entry))
                            {
                                if (entry.RecipeCount++ == 0) entry.Recipe = recipe.DebugName;
                            }
                    index.Origins++;
                }
                catch (Exception) { index.OriginFailures++; }
                yield return 0;
            }
            var sets = new List<EquipmentSetData>();
            ResourceManager.GetGameDataObjects(sets);
            foreach (var set in sets)
            {
                try
                {
                    if (set.WeaponSets != null)
                        foreach (var weapons in set.WeaponSets)
                            foreach (Guid weapon in new[] { weapons.PrimaryWeaponID, weapons.SecondaryWeaponID })
                                if (index.ById.TryGetValue(weapon, out CatalogEntry gear))
                                    if (gear.LoadoutCount++ == 0) gear.Loadout = set.DebugName;
                    foreach (var id in new[] { set.HeadID, set.NeckID, set.CapeID, set.ChestID, set.HandsID,
                        set.RightHandRingID, set.LeftHandRingID, set.FeetID, set.WaistID, set.GrimoireOrTrinketID })
                        if (index.ById.TryGetValue(id, out CatalogEntry entry))
                        {
                            if (entry.LoadoutCount++ == 0) entry.Loadout = set.DebugName;
                        }
                    index.Origins++;
                }
                catch (Exception) { index.OriginFailures++; }
                yield return 0;
            }
        }

        private static CatalogEntry Describe(ItemGameData data, CatalogIndex index)
        {
            string name = null;
            try { name = data.GetDisplayName(); }
            catch (Exception) { }
            string debug = data.DebugName ?? string.Empty;
            if (string.IsNullOrWhiteSpace(name) || name.StartsWith("*Missing", StringComparison.OrdinalIgnoreCase))
            {
                name = string.IsNullOrEmpty(debug) ? data.ID.ToString("D") : debug;
                index.MissingNames++;
            }
            var gear = (data as EquippableGameData)?.EquippableComponent;
            D group = Classify(data, gear);
            string tokens = "_" + debug.ToLowerInvariant() + "_";
            var entry = new CatalogEntry
            {
                Data = data, Row = new DeadfireInventoryItem(data.ID, name, group),
                Quest = data.IsQuestItem || data.FilterType == ItemFilter.Quest || tokens.Contains("_key_"),
                Bound = data.GetComponent<SoulbindComponent>() != null,
                Unlisted = data.NeverDropAsLoot || tokens.Contains("_npc_"),
                Test = tokens.Contains("_test_") || tokens.Contains("_debug_") || tokens.Contains("_cut_") ||
                    tokens.Contains("_unused_") || tokens.Contains("_unobtainable_"),
                Scripted = data.GetComponent<DataScriptEventComponent>() != null,
                Legacy = IsEligible(data)
            };
            entry.Safety = CheckCopy(entry);
            entry.Tags = group.ToString() + " " + data.FilterType + " " + gear?.EquipmentType + " " + gear?.EquipmentSlot +
                (entry.Bound ? " Soulbound" : "") + (data.IsUnique ? " Unique" : "") + (entry.Quest ? " Quest" : "");
            string details = null;
            if (index.Descriptions)
                try { details = data.GetDescriptionText(); } catch (Exception) { index.MissingNames++; }
            entry.Key = Normalize(name + " " + debug + " " + entry.Tags + " " + data.ID.ToString("N") + " " + details);
            return entry;
        }

        private static Restriction CheckCopy(CatalogEntry entry)
        {
            ItemGameData data = entry.Data;
            if (entry.Quest) return Restriction.Quest;
            if (entry.Category == D.Ship || data.IsCurrency || data.IsPlaceholder || data.IsAdventuringItem ||
                data.GetComponent<WorldMapPassiveItemComponent>() != null || data.MaxStackSize < 1 ||
                data.DebugName?.IndexOf("Summoned", StringComparison.OrdinalIgnoreCase) >= 0)
                return Restriction.Protected;
            if (entry.Scripted)
            {
                var calls = data.GetComponent<DataScriptEventComponent>()?.Scripts;
                if (data.ID != Wintertide || !entry.Bound || !data.IsUnique || entry.Category != D.Shields ||
                    calls?.Length != 1 || calls[0].Event != DataScriptEvent.OnItemCollected)
                    return Restriction.Script;
            }
            if (entry.Legacy && !entry.Advanced) return Restriction.None;
            if (!(data is EquippableGameData piece)) return Restriction.Unsupported;
            var eq = piece.EquippableComponent;
            if (eq == null || eq.CannotUnequip || eq.AttackSummonID != Guid.Empty || data.MaxStackSize != 1 ||
                eq.EquipmentSlot == PermittedEquipmentSlot.Prop || eq.EquipmentSlot == PermittedEquipmentSlot.Pet ||
                string.IsNullOrEmpty(data.IconTextureSmall) || data.DisplayName < 0 ||
                (entry.Advanced && (entry.Category == D.Armor || entry.Category == D.Weapons || entry.Category == D.Shields) &&
                    string.IsNullOrEmpty(eq.AppearancePiece?.ModelVisualDataPath)))
                return Restriction.Template;
            if (eq.ItemModsIDs != null)
                foreach (Guid mod in eq.ItemModsIDs)
                    if (mod == Guid.Empty || ResourceManager.GetGameDataObject<ItemModGameData>(mod) == null)
                        return Restriction.Template;
            if (entry.Scripted) return Restriction.Wintertide;
            return entry.Special ? Restriction.Confirm : Restriction.None;
        }

        private static D Classify(ItemGameData data, EquippableComponent equipment)
        {
            if (data.FilterType == ItemFilter.Artifact) return D.Artifacts;
            if (data.IsQuestItem || data.FilterType == ItemFilter.Quest) return D.Quest;
            if (data.GetComponent<ShipSupplyItemComponent>() != null || data.GetComponent<ShipItemComponent>() != null ||
                data.FilterType.ToString().StartsWith("Ship", StringComparison.Ordinal)) return D.Ship;
            if (data.GetComponent<ShieldComponent>() != null || equipment?.EquipmentType == WeaponType.SmallShield ||
                equipment?.EquipmentType == WeaponType.MediumShield || equipment?.EquipmentType == WeaponType.LargeShield)
                return D.Shields;
            if (equipment?.EquipmentSlot == PermittedEquipmentSlot.Cape) return D.Capes;
            if (data.FilterType == ItemFilter.Weapons) return D.Weapons;
            if (data.FilterType == ItemFilter.Armor || equipment?.EquipmentSlot == PermittedEquipmentSlot.Armor)
                return D.Armor;
            if (equipment != null) return D.Accessories;
            if (data.FilterType == ItemFilter.Consumables || data.FilterType == ItemFilter.FoodOrDrink) return D.Consumables;
            if (data.IsIngredient || data.FilterType == ItemFilter.Ingredients) return D.Ingredients;
            return D.Other;
        }

        private static string Normalize(string value)
        {
            var clean = new StringBuilder(value.Length);
            foreach (char c in value.Normalize(NormalizationForm.FormD))
                if (char.IsLetterOrDigit(c)) clean.Append(char.ToLowerInvariant(c));
            return clean.ToString();
        }

        private static IReadOnlyList<DeadfireInventoryItem> SearchCatalog(string query, int limit, D category)
        {
            if (Catalog == null) RestartCatalog(false);
            var matches = new List<DeadfireInventoryItem>();
            string trimmed = (query ?? string.Empty).Trim();
            string key = Normalize(trimmed);
            string[] parts = trimmed.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++) parts[i] = Normalize(parts[i]);
            foreach (var row in Catalog.Rows)
            {
                if (!row.Matches(category)) continue;
                if (key.Length != 0 && !row.Key.Contains(key))
                {
                    bool pass = true;
                    foreach (string part in parts) if (!row.Key.Contains(part)) { pass = false; break; }
                    if (!pass) continue;
                }
                matches.Add(row.Row);
            }
            var comparison = CultureInfo.CurrentCulture.CompareInfo;
            matches.Sort((left, right) =>
            {
                int order = comparison.Compare(left.Name, right.Name, CompareOptions.IgnoreCase);
                return order != 0 ? order : left.ItemId.CompareTo(right.ItemId);
            });
            if (matches.Count > limit) matches.RemoveRange(limit, matches.Count - limit);
            return matches.AsReadOnly();
        }
    }
}
