using System;
using System.Collections.Generic;
using System.Linq;
using Game;
using Game.GameData;

using UnityEngine;
using UnityConsole.Reforged.Deadfire;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private enum Catalogue { Items, Abilities, Passives, Remove, Enchant, Sources }
        private sealed class Result
        {
            internal Guid Id, Instance;
            internal string Name, Detail, DebugName;
            internal bool Installed;
        }

        private float catalogueHeight;
        private Catalogue catalogue;
        private string catalogueQuery = "";
        private List<Result> catalogueCache;
        private int cataloguePage, catalogueMember, catalogueScene;
        private Guid catalogueSession;
        private string catalogueLanguage;
        private Guid?[] catalogueRoster;
        private Guid catalogueTarget;
        private Result catalogueSelection;
        private const int ResultsPerPage = 6;

        private void OpenCharacterTool(string field, Result result = null)
        {
            if (!CharacterReady || DeadfireCharacterCreation.Available || CharacterBusy)
            {
                toolMessage = L("catalogue.session", "Load a playable party first.");
                return;
            }
            int member = result == null ? 0 : snapshot.Members.ToList().FindIndex(m => m.CharacterId == catalogueTarget);
            if (member < 0)
            {
                ResetCatalogue();
                return;
            }
            Activate(Control.Party);
            ActivateCharacter(CharacterControl.Edit);
            int index = characterFields.ToList().FindIndex(f => f.Name == field);
            if (index < 0)
                return;
            characterFieldIndex = index;
            SelectCharacter(member);
            if (result == null)
                return;
            var choice = characterChoices.FirstOrDefault(c => c.Identity == result.Id.ToString("N"));
            if (choice == null)
            {
                characterStatus = L("catalogue.stale", "Eligibility changed. Refresh the catalogue.");
                return;
            }
            characterValue = choice.Name;
            ActivateCharacter(CharacterControl.Preview);
        }

        private void ResetCatalogue()
        {
            cataloguePage = 0;
            catalogueCache = null;
            catalogueHeight = 0; catalogueResume = null;
            catalogueSelection = null;
            toolMessage = null;
        }

        private void ReadCatalogue()
        {
            catalogueCache = new List<Result>();
            if (!CharacterReady || GameState.PlayerCharacter == null || snapshot.Members.Count == 0)
                return;
            catalogueScene = GameState.NumSceneLoads;
            catalogueSession = GameState.PlayerCharacter.SessionID;
            catalogueLanguage = OverlayLocalization.Effective;
            catalogueRoster = snapshot.Members.Select(m => m.CharacterId).ToArray();
            if (catalogue == Catalogue.Sources)
            {
                var items = new List<ItemGameData>();
                ResourceManager.GetGameDataObjects(items);
                foreach (var item in items)
                {
                    if (item == null || item.ItemComponent == null || item.IsPlaceholder || item.ID == Guid.Empty)
                        continue;
                    string source = LocalSource(ToolkitProvenance.Describe(item.ID));
                    if (source == null && string.IsNullOrWhiteSpace(catalogueQuery))
                        continue;
                    string name = item.GetDisplayName();
                    if (string.IsNullOrWhiteSpace(name))
                        continue;
                    if (!string.IsNullOrWhiteSpace(catalogueQuery) && !ToolkitProvenance.Matches(item.ID, catalogueQuery) &&
                        (source == null || source.IndexOf(catalogueQuery, StringComparison.CurrentCultureIgnoreCase) < 0) &&
                        name.IndexOf(catalogueQuery, StringComparison.CurrentCultureIgnoreCase) < 0 &&
                        item.ID.ToString().IndexOf(catalogueQuery, StringComparison.OrdinalIgnoreCase) < 0)
                        continue;
                    catalogueCache.Add(new Result { Id = item.ID, Name = name, Detail = source });
                }
                catalogueCache.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
                return;
            }
            if (catalogue == Catalogue.Items)
            {
                foreach (var item in DeadfireInventory.Search(catalogueQuery, int.MaxValue, inventoryCategory))
                    catalogueCache.Add(new Result { Id = item.ItemId, Name = item.Name, Detail = InventoryCategoryName(item.Category) });
                return;
            }
            if (catalogue == Catalogue.Enchant)
            {
                foreach (var item in DeadfireEnchantments.GetItems())
                    foreach (var recipe in DeadfireEnchantments.GetBranches(item.ItemId))
                        catalogueCache.Add(new Result { Name = item.Name + " · " + recipe.Name, Id = recipe.RecipeId,
                            Instance = item.ItemId, Detail = recipe.UnavailableReason ?? item.Location, Installed = recipe.IsApplied });
                return;
            }

            catalogueMember = Math.Min(catalogueMember, snapshot.Members.Count - 1);
            catalogueTarget = snapshot.Members[catalogueMember].CharacterId ?? Guid.Empty;
            string fieldName = catalogue == Catalogue.Remove ? "Remove learned ability" : "Learn ability";
            var field = DeadfireCharacter.ReadFields(characterAutoHeal).FirstOrDefault(f => f.Name == fieldName);
            foreach (var choice in DeadfireCharacter.ReadChoices(catalogueTarget, field))
            {
                if (!Guid.TryParse(choice.Identity, out Guid id))
                    continue;
                var ability = Scripts.GetGameDataByGuid<GenericAbilityGameData>(id);
                if (ability == null || (catalogue != Catalogue.Remove && ability.IsPassive != (catalogue == Catalogue.Passives)))
                    continue;
                catalogueCache.Add(new Result { Id = id, Name = choice.Name, DebugName = ability.DebugName, Detail = ability.DebugName });
            }
        }

        private void UseResult(Result row, bool remove)
        {
            KeepCatalogue(row);
            if (catalogue == Catalogue.Items)
            {
                Activate(Control.Inventory);
                SetInventoryQuery(row.Id.ToString());
                RefreshInventory();
                if (inventoryResults.Count == 1 && inventoryResults[0].ItemId == row.Id)
                    ActivateInventory(InventoryControl.Item0);
            }
            else if (catalogue == Catalogue.Enchant)
            {
                Activate(Control.Enchantments);
                enchantmentItemIndex = FindIndex(enchantmentItems, row.Instance, item => item.ItemId);
                RefreshEnchantmentBranches(row.Id, Guid.Empty);
                if (SelectedEnchantmentItem?.ItemId != row.Instance || SelectedEnchantmentBranch?.RecipeId != row.Id)
                {
                    enchantmentStatus = L("catalogue.stale", "Eligibility changed. Refresh the catalogue.");
                    return;
                }
                if (remove && DeadfireEnchantments.TryPreviewRemoval(row.Instance, row.Id, out var preview, out enchantmentStatus))
                    StageEnchantment(preview);
            }
            else
                OpenCharacterTool(catalogue == Catalogue.Remove ? "Remove learned ability" : "Learn ability", row);
        }

        private void DrawCatalogue(Rect area)
        {
            if (!CharacterReady || GameState.PlayerCharacter == null || snapshot.Members.Count == 0)
            {
                GUI.Label(area, L("catalogue.session", "Load a playable party first."), bodyStyle);
                ResetCatalogue();
                return;
            }
            if (catalogueCache != null && (catalogueScene != GameState.NumSceneLoads ||
                catalogueSession != GameState.PlayerCharacter.SessionID || catalogueLanguage != OverlayLocalization.Effective ||
                catalogueRoster == null || !snapshot.Members.Select(m => m.CharacterId).SequenceEqual(catalogueRoster)))
                ResetCatalogue();
            string[] modes = { L("cat.items", "Items"), L("cat.abilities", "Abilities"), L("cat.talents", "Talents / feats"),
                L("cat.remove", "Remove ability"), L("cat.enchant", "Enchantments"), L("cat.source", "Item sources") };
            float width = area.width, slot = (width + 6) / 3;
            for (int i = 0; i < modes.Length; i++)
            {
                var rect = new Rect(i % 3 * slot, area.y + i / 3 * 32, slot - 6, 28);
                if (ToolkitButton(rect, ((int)catalogue == i ? "• " : "") + modes[i]))
                {
                    catalogue = (Catalogue)i;
                    catalogueQuery = "";
                    ResetCatalogue();
                }
            }
            bool itemMode = catalogue == Catalogue.Items;
            bool refreshOnly = catalogue == Catalogue.Sources || catalogue == Catalogue.Enchant;
            string query = ToolkitField(new Rect(0, 104, width - 186, 28), catalogueQuery, 80);
            if (query != catalogueQuery)
            {
                catalogueQuery = query;
                ResetCatalogue();
            }
            catalogueMember = Math.Min(catalogueMember, snapshot.Members.Count - 1);
            string filter = itemMode ? InventoryCategoryName(inventoryCategory) : refreshOnly ?
                L("cat.refresh", "Refresh") : snapshot.Members[catalogueMember].Name;
            if (ToolkitButton(new Rect(width - 180, 104, 180, 28), filter))
            {
                if (itemMode)
                    inventoryCategory = InventoryCategories[(Array.IndexOf(InventoryCategories, inventoryCategory) + 1) % InventoryCategories.Length];
                else if (!refreshOnly)
                    catalogueMember = (catalogueMember + 1) % snapshot.Members.Count;
                ResetCatalogue();
            }
            if (catalogueCache == null)
            {
                ReadCatalogue();
                if (!itemMode && catalogue != Catalogue.Sources && !string.IsNullOrWhiteSpace(query))
                {
                    string term = query.Trim();
                    catalogueCache.RemoveAll(r => r.Name.IndexOf(term, StringComparison.CurrentCultureIgnoreCase) < 0 &&
                        (r.DebugName ?? "").IndexOf(term, StringComparison.OrdinalIgnoreCase) < 0 &&
                        r.Id.ToString("N").IndexOf(term.Replace("-", ""), StringComparison.OrdinalIgnoreCase) < 0);
                }
            }
            RestoreCatalogueSelection();
            int pages = Math.Max(1, (catalogueCache.Count + ResultsPerPage - 1) / ResultsPerPage);
            if (ToolkitButton(new Rect(0, 137, 53, 26), "‹")) cataloguePage = (cataloguePage + pages - 1) % pages;
            if (ToolkitButton(new Rect(width - 53, 137, 53, 26), "›")) cataloguePage = (cataloguePage + 1) % pages;
            GUI.Label(new Rect(65, 137, width - 130, 26), L("cat.matches", "{0} results  ·  {1} / {2}",
                catalogueCache.Count, cataloguePage + 1, pages), mutedStyle);
            for (int i = 0; i < ResultsPerPage && cataloguePage * ResultsPerPage + i < catalogueCache.Count; i++)
            {
                Result row = catalogueCache[cataloguePage * ResultsPerPage + i];
                if (ToolkitButton(new Rect(0, 168 + i * 30, width, 27), (row.Installed ? "✓ " : "") + row.Name))
                {
                    catalogueSelection = row;
                    toolScroll.y = Mathf.Max(0, 542 - toolHeight);
                }
            }
            string target = snapshot.Members[catalogueMember].Name;
            string purpose = catalogue == Catalogue.Sources ? "Reference only. Unverified locations are leads." :
                catalogue == Catalogue.Enchant ? "Stored copy and modifier" :
                catalogue == Catalogue.Items ? "Catalogue record" : "Eligible character action";
            GUI.Label(new Rect(0, 348, width, 48), target + "  ·  " + purpose, helpStyle);
            if (catalogueSelection == null)
                return;
            Result selected = catalogueSelection;
            string detail = selected.Detail;
            if (catalogue == Catalogue.Sources)
                detail = selected.Detail ?? L("cat.unknown", "Source unknown");
            string note = selected.Name + " · " + selected.Id +
                (selected.Instance == Guid.Empty ? "" : "\nCopy  ·  " + selected.Instance) +
                "\n" + detail + (catalogue == Catalogue.Sources ? "" : "\nReturn with Back after closing the editor preview.");
            float h = Mathf.Max(76, Mathf.Ceil(helpStyle.CalcHeight(new GUIContent(note), width)) + 10);
            GUI.Label(new Rect(0, 398, width, h), note, helpStyle);
            catalogueHeight = 442 + h;
            if (catalogue != Catalogue.Sources && ToolkitButton(new Rect(0, 400 + h, width / 2 - 3, 32), L("cat.open", "Review selection")))
                UseResult(selected, false);
            if (selected.Installed && ToolkitButton(new Rect(width / 2 + 3, 400 + h, width / 2 - 3, 32),
                L("cat.drop", "Preview branch removal")))
                UseResult(selected, true);
        }
    }
}
