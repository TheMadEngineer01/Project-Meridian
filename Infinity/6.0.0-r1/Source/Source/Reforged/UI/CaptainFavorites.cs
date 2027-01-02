using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        // Persist logical routes only. A translated label, result row, item ID or pending
        // action is never a shortcut target. Unknown routes are ignored on load.
        private const string FavoritePreference = AppearancePreferencePrefix + "FavoriteTools";
        private readonly HashSet<string> favoriteTools = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<string> favoriteRows = new List<string>();
        private readonly List<float> favoriteHeights = new List<float>();
        private int favoriteFocus = -1;

        private static string FavoriteLabel(string id)
        {
            switch (id)
            {
                case "desk.Search": return L("desk.find","Search the Toolkit");
                case "desk.Breakdown": return L("desk.stats","Character breakdown");
                case "desk.Outfits": return L("desk.gear","Named loadouts");
                case "desk.Dialogue": return L("desk.dialogue","Conversation rules");
                case "desk.Fleet": return L("desk.fleet","Fleet provisions");
                case "desk.Explore": return L("desk.explore","Exploration and camera");
                case "desk.Extras": return L("plus.field","Field actions and camera");
                case "desk.FreeEnchant": return "Free enchantments";
                case "desk.Identity": return L("plus.identity","Watcher portrait and voice");
                case "desk.Discovery": return L("desk.discovery","Discovery and locks");
                case "desk.Waypoints": return L("plus.waypoints","Waypoints");
                case "desk.Trade": return L("desk.trade","Merchants and buyback");
                case "desk.Rules": return L("desk.rules","Session rules");
                case "desk.Achievements": return L("desk.awards","Achievements");
                case "desk.Encounter": return L("desk.enemies","Preview hostile targets");
                case "tool.Appearance": return L("tool.appearance", "Appearance & language");
                case "tool.Catalogue": return L("tool.catalogue", "Search catalogues");
                case "tool.Party": return L("tool.party", "Party size");
                case "tool.Banter": return L("tool.dialogue", "Banter & dialogue");
                case "tool.Exploration": return L("tool.explore", "Exploration & XP");
                case "tool.Combat": return L("tool.combat", "Combat & recovery");
                case "tool.Profiles": return L("tool.profiles", "Gameplay profiles");
                case "tool.Shortcuts": return L("tool.shortcuts", "Shortcut keys");
                default: return null;
            }
        }

        private static bool FavoriteRoute(string id, out Desk page, out Tool panel)
        {
            page = Desk.Index;
            panel = Tool.Home;
            if (string.IsNullOrEmpty(id) || FavoriteLabel(id) == null) return false;
            if (id.StartsWith("desk.", StringComparison.Ordinal))
                return Enum.TryParse(id.Substring(5), false, out page) && page != Desk.Index;
            return id.StartsWith("tool.", StringComparison.Ordinal) &&
                Enum.TryParse(id.Substring(5), false, out panel) && panel != Tool.Home;
        }

        private string SelectedToolId()
        {
            if (section == Control.Extensions && desk != Desk.Index) return "desk." + desk;
            if (section == Control.Toolkit && tool != Tool.Home) return "tool." + tool;
            return null;
        }

        private void LoadFavoriteTools()
        {
            favoriteTools.Clear();
            string saved = PlayerPrefs.GetString(FavoritePreference, "");
            if (saved.Length > 2048) return;
            foreach (string id in saved.Split('|'))
                if (FavoriteRoute(id, out _, out _)) favoriteTools.Add(id);
        }

        private void ToggleFavorite(string id)
        {
            if (!FavoriteRoute(id, out _, out _)) return;
            if (!favoriteTools.Add(id)) favoriteTools.Remove(id);
            favoriteFocus = -1;
            navigationScroll = Vector2.zero;
            try
            {
                var ordered = new List<string>(favoriteTools);
                ordered.Sort(StringComparer.Ordinal);
                PlayerPrefs.SetString(FavoritePreference, string.Join("|", ordered.ToArray()));
                PlayerPrefs.Save();
            }
            catch (Exception e) { Debug.LogWarning("Reforged could not save favorites. " + e.GetType().Name); }
        }

        private void OpenFavorite(string id)
        {
            if (!FavoriteRoute(id, out Desk page, out Tool panel)) return;
            favoriteFocus = -1;
            if (page != Desk.Index)
            {
                Activate(Control.Extensions);
                ShowDesk(page);
            }
            else
            {
                Activate(Control.Toolkit);
                OpenTool(panel);
            }
        }

        private bool NavigateFavorite(OverlayNavigation direction)
        {
            if (favoriteFocus < 0 || favoriteFocus >= favoriteRows.Count) return false;
            switch (direction)
            {
                case OverlayNavigation.Up: favoriteFocus--; break;
                case OverlayNavigation.Down: favoriteFocus++; break;
                case OverlayNavigation.Right:
                case OverlayNavigation.Accept: OpenFavorite(favoriteRows[favoriteFocus]); return true;
                case OverlayNavigation.Left:
                case OverlayNavigation.Back: favoriteFocus = -1; focused = section; return true;
                default: favoriteFocus = -1; return false;
            }
            steppedInList = true;
            if (favoriteFocus < 0) focused = Control.Filter;
            else if (favoriteFocus >= favoriteRows.Count) { favoriteFocus = -1; focused = deckOrder[0]; }
            requestDeckReveal = true;
            return true;
        }

        private float MeasureFavorites(float width, float viewportHeight)
        {
            favoriteRows.Clear();
            favoriteHeights.Clear();
            string query = deckSearch.Trim();
            foreach (string id in ToolIds)
            {
                bool pinned = favoriteTools.Contains(id);
                if (!pinned && (deckFavorites || query.Length == 0)) continue;
                if (ToolMatches(id, query)) favoriteRows.Add(id);
            }
            favoriteRows.Sort(StringComparer.Ordinal);
            if (favoriteFocus >= favoriteRows.Count) favoriteFocus = -1;
            float total = 0;
            for (int i = 0; i < favoriteRows.Count; ++i)
            {
                string label = FavoriteLabel(favoriteRows[i]);
                float row = Mathf.Max(37f, 7f + Mathf.Ceil(DeckSidebar.CalcHeight(new GUIContent(label), width - SidebarPinWidth)));
                favoriteHeights.Add(row);
                if (requestDeckReveal && favoriteFocus == i)
                    navigationScroll.y = Mathf.Clamp(navigationScroll.y, Mathf.Max(0f, total + row - viewportHeight), total);
                total += row + 2;
            }
            return total;
        }

        private float DrawFavorites(float width)
        {
            float y = 0;
            string selected = SelectedToolId();
            for (int i = 0; i < favoriteRows.Count; i++)
            {
                string id = favoriteRows[i];
                float row = favoriteHeights[i];
                if (DeckButton(new Rect(0,y,width - SidebarPinWidth,row), FavoriteLabel(id), selected == id, favoriteFocus == i, DeckSidebar,
                    Topics[(int)Control.Filter]))
                    OpenFavorite(id);
                bool pinned = favoriteTools.Contains(id);
                if (!compactSidebar && DeckButton(new Rect(width - 27, y, 27, row), pinned ? "−" : "+", pinned, false, deckSmall, Topics[(int)Control.Pin]))
                    ToggleFavorite(id);
                Fill(new Rect(1, y + row, width - 2, 1), Accent);
                y += row + 2;
            }
            return y;
        }
    }
}
