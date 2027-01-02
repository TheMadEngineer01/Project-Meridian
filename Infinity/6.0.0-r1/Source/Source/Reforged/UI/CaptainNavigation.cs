using System;
using UnityEngine;
using Hub = InfinityToolkit.Hub;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        // The Captain body stays mounted while Infinity is visible. Its selections,
        // editors, subpage and body scroll are already live. Restore only the rail
        // state we displaced. Never call Activate on a suspended body.
        private sealed class CaptainOrigin
        {
            internal Control Page, Focus;
            internal Vector2 Scroll;
            internal string Favorite, Query;
            internal bool Sidebar, Embedded;
        }

        private CaptainOrigin captainOrigin;

        private void RememberCaptain(bool embedded)
        {
            if (captainOrigin == null)
                captainOrigin = new CaptainOrigin {
                    Page = section, Focus = focused, Scroll = navigationScroll, Sidebar = deskSidebar,
                    Query = deckSearch, Favorite = favoriteFocus >= 0 && favoriteFocus < favoriteRows.Count
                        ? favoriteRows[favoriteFocus] : null
                };
            captainOrigin.Embedded |= embedded;
            if (embedded) ClearCaptainPress();
        }

        private void ClearCaptainPress()
        {
            confirmRow = toolAccept = false;
            repeatingDirection = 0;
        }

        private void ResumeCaptain()
        {
            if (Hub.FeatureActive || captainOrigin == null || !captainOrigin.Embedded) return;
            RestoreCaptain();
        }

        private void RestoreCaptain()
        {
            var origin = captainOrigin;
            captainOrigin = null;
            featureFocus = -1;
            featurePending = null;
            ClearCaptainPress();
            if (origin == null || !IsOpen || section != origin.Page)
            {
                focused = section;
                requestDeckReveal = true;
                return;
            }
            deskSidebar = origin.Sidebar;
            deckSearch = origin.Query;
            SortDeck();
            favoriteFocus = origin.Favorite == null ? -1 : favoriteRows.IndexOf(origin.Favorite);
            focused = Array.IndexOf(deckOrder, origin.Focus, 0, deckCount) < 0 ? section : origin.Focus;
            navigationScroll = origin.Scroll;
            requestDeckReveal = focused != origin.Focus || (origin.Favorite != null && favoriteFocus < 0);
            clearDeckFocus = true;
        }

        // Up through Filter, Pin and Search is the deliberate path to the title
        // controls. Require separate edges here even if the list was repeating.
        private static readonly Control[] captainTitle = {
            Control.Search, Control.WindowSettings, Control.Minimize, Control.Maximize, Control.Close
        };

        private bool MoveCaptainTitle(int step)
        {
            int i = Array.IndexOf(captainTitle, focused);
            if (i < 0 || (i == 0 && step > 0)) return false;
            focused = captainTitle[Math.Min(captainTitle.Length - 1, i - step)];
            steppedInList = false;
            return true;
        }

        // Rebuild live results after opening a search destination. Retaining
        // closures would let a stale party or an unloaded map be acted on.
        private sealed class SearchOrigin
        {
            internal string Query, Label, Detail;
            internal Vector2 Scroll;
            internal Guid Owner;
            internal Control Destination;
            internal int Checked;
        }

        private SearchOrigin captainSearchBack, captainSearchResume;

        private void OpenFound(Found found)
        {
            var back = new SearchOrigin { Query = findText, Label = found.Label, Detail = found.Detail,
                Owner = deskOwner, Scroll = deskScroll };
            found.Open();
            if (section == Control.Extensions && desk == Desk.Search) return;
            back.Destination = section;
            captainSearchBack = back;
        }

        private bool BackToCaptainSearch()
        {
            var back = captainSearchBack;
            if (back == null || section != back.Destination || !CanLeaveCaptain()) return false;
            captainSearchBack = null;
            Activate(Control.Extensions);
            ShowDesk(Desk.Search);
            findText = back.Query;
            FindAll();
            if (deskOwner == back.Owner) captainSearchResume = back;
            return true;
        }

        private void ResumeFound()
        {
            var back = captainSearchResume;
            if (back == null) return;
            if (back.Owner != deskOwner || back.Query != findText || results == null)
            {
                captainSearchResume = null;
                return;
            }
            while (back.Checked < results.Count)
            {
                int index = back.Checked++;
                Found current = results[index];
                if (current.Label != back.Label || current.Detail != back.Detail) continue;
                pageIndex = index / 8;
                rowIndex = nextRow + (results.Count > 8 ? 2 : 0) + index % 8;
                deskScroll = back.Scroll;
                revealRow = true;
                captainSearchResume = null;
                return;
            }
            if (findSteps == null)
            {
                captainSearchResume = null;
                notice = "The previous result is no longer available. The search has been refreshed.";
            }
        }
    }
}
