using System;
using System.Collections.Generic;
using UnityConsole.Reforged.Deadfire;
using Rule = UnityConsole.Reforged.Deadfire.CaptainRules.Option;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private Rule? focusRule;
        private static readonly string[] ToolIds = AllToolIds();

        private static string[] AllToolIds()
        {
            var ids = new List<string>();
            foreach (Desk target in Enum.GetValues(typeof(Desk)))
                if (target != Desk.Index) ids.Add("desk." + target);
            foreach (Tool target in Enum.GetValues(typeof(Tool)))
                if (target != Tool.Home) ids.Add("tool." + target);
            return ids.ToArray();
        }

        private static string Aliases(string id)
        {
            switch (id)
            {
                case "desk.Trade": return "vendor merchant stock prior sales cleanup";
                case "desk.Explore": return "camera smoothing zoom pan";
                case "desk.Waypoints": return "cursor saved points";
                case "desk.Dialogue": return "dialogue conversation culture deity gender subrace ancestry";
                case "desk.FreeEnchant": return "unrestricted add remove modifier equipment gear";
                case "desk.Outfits": return "equipment outfits gear";
                case "desk.Fleet": return "ship food drink morale";
                case "desk.Extras": return "traps unlock containers theft";
                case "desk.Encounter": return "enemies hostile combat";
                case "desk.Discovery": return "lockpicking";
                case "tool.Appearance": return "window opacity localization scale";
                case "tool.Party": return "expanded party limit";
                case "tool.Banter": return "all companion comments banter booster";
                case "tool.Shortcuts": return "hotkeys keybindings";
                default: return "";
            }
        }

        private static bool ToolMatches(string id, string text) =>
            FavoriteLabel(id) != null && (FavoriteLabel(id).IndexOf(text, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
            id.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0 ||
            Aliases(id).IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0);

        // The route list contains only navigation actions. Do not replay input or
        // invoke command, purchase, apply, preview or checkpoint controls here.
        private void FindPages()
        {
            for (int i = 0; i <= (int)Control.Extensions; i++)
            {
                Control page = (Control)i;
                var topic = Topics[i];
                string destination = page == Control.Overview ? "Captain’s Overview" : topic.Name;
                if (HasText(destination) || HasText(topic.Name) || HasText(topic.Key) || HasText(page.ToString()))
                    results.Add(new Found { Label = "Page  ·  " + destination, Detail = topic.Description + "\n" + topic.Key, Open = () => Activate(page) });
            }
            foreach (string id in ToolIds)
            {
                if (!ToolMatches(id, findText.Trim())) continue;
                var page = id.StartsWith("desk.", StringComparison.Ordinal) ? Control.Extensions : Control.Toolkit;
                results.Add(new Found { Label = "Page  ·  " + Topics[(int)page].Name + " · " + FavoriteLabel(id), Detail = id, Open = () => OpenFavorite(id) });
            }
            void Page(Control sectionId, string title, string key, string aliases, Action open)
            {
                if (!HasText(title) && !HasText(key) && !HasText(aliases)) return;
                results.Add(new Found { Label = (key.StartsWith("desk.rule.", StringComparison.Ordinal) ? "Action  ·  Session rules" :
                    key.StartsWith("infinity.", StringComparison.Ordinal) ? "Page  ·  Infinity features" :
                    "Page  ·  " + Topics[(int)sectionId].Name) + " · " + title, Detail = title + "\n" + key,
                    Open = () => { Activate(sectionId); open(); } });
            }
            foreach (var control in new[] { StoryControl.GlobalsTab, StoryControl.QuestsTab, StoryControl.DialogueTab,
                StoryControl.ConsoleTab, StoryControl.AchievementsTab, StoryControl.RulesTab })
            {
                var topic = StoryTopics[(int)control];
                Page(Control.Story, topic.Name, topic.Key, control == StoryControl.RulesTab ? "expert mode difficulty challenges" :
                    control == StoryControl.QuestsTab ? "journal" : control == StoryControl.ConsoleTab ? "iroll20s cheats commands" : "",
                    () => ActivateStory(control));
            }
            foreach (var control in new[] { TravelControl.Locations, TravelControl.TimeTab, TravelControl.MapTab })
            {
                var topic = TravelTopics[(int)control];
                Page(Control.Travel, topic.Name, topic.Key, control == TravelControl.MapTab ? "fog reveal" :
                    control == TravelControl.TimeTab ? "pause speed" : "teleport entrances", () => ActivateTravel(control));
            }
            for (int n = 0; n < VoyageTopics.Length; n++)
            {
                int page = n;
                var t = VoyageTopics[page];
                Page(Control.Ship, t.Name, t.Key, new[] { "hull sails repair", "sailors heal crew training", "ammunition medicine capacity",
                    "shipyard equipment" }[page], () => OpenShipDetail(page));
            }
            Page(Control.Inventory, InventoryReputationHelp.Name, InventoryReputationHelp.Key, "dispositions factions companions relationships",
                () => ActivateInventory(InventoryControl.Reputation));
            Page(Control.Inventory, InventoryTransferHelp.Name, InventoryTransferHelp.Key, "transfer stash",
                () => ActivateInventory(InventoryControl.Transfer));
            Page(Control.Inventory, InventoryToolsHelp.Name, InventoryToolsHelp.Key, "batch quantities quality",
                () => ActivateInventory(InventoryControl.Tools));
            Page(Control.Inventory, L("stock.loot", "Encounter loot"), "stock.loot", "automatic loot auto loot", () =>
            {
                ActivateInventory(InventoryControl.Tools);
                if (itemToolsOpen) { toolLoot = true; BuildItemTools(true); }
            });
            var inspect = EnchantmentTopics[(int)EnchantmentControl.Inspector];
            Page(Control.Enchantments, inspect.Name, inspect.Key, "soulbind modifiers grimoire spells",
                () => ActivateEnchantment(EnchantmentControl.Inspector));
            string[] tabs = { L("cat.items", "Items"), L("cat.abilities", "Abilities"), L("cat.talents", "Talents / feats"),
                L("cat.remove", "Remove ability"), L("cat.enchant", "Enchantments"), L("cat.source", "Item sources") };
            foreach (Catalogue tab in Enum.GetValues(typeof(Catalogue)))
                Page(Control.Toolkit, tabs[(int)tab], "catalogue." + tab, "", () => { OpenTool(Tool.Catalogue); catalogue = tab; });
            Page(Control.Extensions, "Infinity Overview", "infinity.open", "open infinity shared options " + InfinityLabel, OpenInfinity);
            foreach (string name in InfinityToolkit.Hub.FeaturePages())
                if (name != "Overview")
                    Page(Control.Extensions, FeatureLabel(name), "infinity." + name, InfinityToolkit.Hub.CaptainPageName(name) + " " + name + " infinity", () => featurePending = name);
            foreach (Rule key in Enum.GetValues(typeof(Rule)))
                Page(Control.Extensions, RuleTitle(key), "desk.rule." + key, key == Rule.Sneak ? "stealth speed" : "",
                    () => { ShowDesk(Desk.Rules); focusRule = key; });
        }
    }
}
