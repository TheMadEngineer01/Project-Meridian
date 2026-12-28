using System;
using Game;
using UnityConsole.Reforged.Deadfire;
using UnityEngine;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private static readonly HelpTopic[] VoyageTopics =
        {
            new HelpTopic("captain.ship.manage", "Overview", "Inspect the active ship, repair hull and sails, or preview a service."),
            new HelpTopic("captain.ship.crew", "Crew", "Inspect the roster, heal injuries and train your sailors."),
            new HelpTopic("captain.ship.supplies", "Supplies", "Review capacities and stocks before previewing a change."),
            new HelpTopic("captain.ship.upgrades", "Upgrades", "Select shipyard vessels and equipment. Equip new gear in Deadfire’s ship management screen.")
        };
        private bool deckShipDetail;
        private int deckShipFocus = -1;
        private string deckShipName;
        private int deckHull = -1, deckSails = -1;
        private Vector2 voyageScroll, overviewScroll;

        private void ReadCaptainShip()
        {
            deckHull = deckSails = -1;
            deckShipName = null;
            if (!IsShipReady || !GameState.IsMainThread) return;
            try
            {
                ShipConfiguration ship = ShipManager.Instance?.GetActivePlayerShip();
                if (ship == null || !ship.IsPlayerShip) return;
                deckShipName = ship.ShipName;
                int hull = ship.GetMaxHullHealth(), sails = ship.GetMaxSailHealth();
                if (hull > 0) deckHull = Mathf.RoundToInt(ship.CurrentHullHealth * 100f / hull);
                if (sails > 0) deckSails = Mathf.RoundToInt(ship.CurrentSailHealth * 100f / sails);
            }
            catch (Exception)
            {
                // The ship can disappear partway through an area or fleet change.
                deckHull = deckSails = -1;
                deckShipName = null;
            }
        }

        private bool DirectShipControls => HasShipPreview || DeadfireShipDuel.IsActive || boardingFormation != null;

        private void OpenShipDetail(int page)
        {
            if (!IsShipReady) return;
            deckShipFocus = page;
            deckShipDetail = true;
            shipScroll.y = page == 0 ? 0 : page == 1 ? 35 : page == 2 ? 243 : ShipOperationFocusRow(ShipControl.PreviousVessel) - 46;
            ShipControl control = page == 0 ? ShipControl.RepairShip : page == 1 ? ShipControl.PreviousSailor :
                page == 2 ? ShipControl.PreviousSupply : ShipControl.PreviousShipGear;
            shipFocused = !pointerHelp && ShipControlEnabled(control) ? (ShipControl?)control : null;
        }

        private bool NavigateCaptainShip(OverlayNavigation direction)
        {
            if (DirectShipControls) return NavigateShip(direction);
            if (deckShipDetail)
            {
                if (NavigateShip(direction)) return true;
                if (direction != OverlayNavigation.Back && direction != OverlayNavigation.Left) return false;
                deckShipDetail = false;
                return true;
            }
            if (!IsShipReady) return false;
            if (deckShipFocus < 0)
            {
                if (direction != OverlayNavigation.Right) return false;
                deckShipFocus = 0;
                return true;
            }
            switch (direction)
            {
                case OverlayNavigation.Up: deckShipFocus = (deckShipFocus + 3) % 4; return true;
                case OverlayNavigation.Down: deckShipFocus = (deckShipFocus + 1) % 4; return true;
                case OverlayNavigation.Back:
                case OverlayNavigation.Left: deckShipFocus = -1; return true;
                case OverlayNavigation.Right:
                case OverlayNavigation.Accept: OpenShipDetail(deckShipFocus); return true;
                default: return false;
            }
        }

        private void DrawCaptainShip(Rect area)
        {
            if (DirectShipControls)
            {
                DrawShip(area);
                return;
            }
            if (deckShipDetail)
            {
                if (DeckButton(new Rect(area.x, area.y, area.width, 33), "‹  " + Topics[(int)Control.Ship].Name))
                {
                    shipFocused = null;
                    deckShipDetail = false;
                }
                DrawShip(new Rect(area.x, area.y + 38, area.width, area.height - 38));
                return;
            }
            shipHovered = null;
            float column = DrawVoyageFrame(area, Topics[(int)Control.Ship].Name);
            float width = column - 19f;
            float row = Mathf.Max(44, Mathf.Round(49f * textScale));
            foreach (HelpTopic item in VoyageTopics)
                row = Mathf.Max(row, deckButton.CalcHeight(new GUIContent(item.Name), width - 40) + 8);
            float title = Mathf.Ceil(deckHeading.CalcHeight(new GUIContent(deckShipName ?? ""), width)) + 8;
            var viewport = new Rect(area.x + 8, area.y + 54, column, area.height - 60);
            float height = title + 4 * (row + 7) + 73;
            if (!pointerHelp && deckShipFocus >= 0)
            {
                float top = title + deckShipFocus * (row + 7);
                voyageScroll.y = Mathf.Clamp(voyageScroll.y, Mathf.Max(0, top + row - viewport.height), top);
            }
            voyageScroll = GUI.BeginScrollView(viewport, voyageScroll, new Rect(0, 0, width, height));
            try
            {
                if (!IsShipReady)
                {
                    GUI.Label(new Rect(5, 8, width - 10, 90), L("ship.load", "Load a game to manage your ship."), helpStyle);
                    return;
                }
                if (!string.IsNullOrEmpty(deckShipName)) GUI.Label(new Rect(0, 0, width, title), deckShipName, deckHeading);
                for (int i = 0; i < VoyageTopics.Length; i++)
                {
                    Rect target = new Rect(0, title + i * (row + 7), width, row);
                    Fill(target, Panel);
                    if (DeckButton(target, VoyageTopics[i].Name, deckShipFocus == i, deckShipFocus == i,
                        deckButton, VoyageTopics[i])) OpenShipDetail(i);
                    DeckBorder(target, deckShipFocus == i ? Accent : Border);
                    GUI.Label(new Rect(width - 29, target.y, 23, row), "›", deckCenter);
                }
                string hull = deckHull < 0 ? "—" : deckHull + "%";
                string sails = deckSails < 0 ? "—" : deckSails + "%";
                GUI.Label(new Rect(0, height - 69, width, 64),
                    L("captain.ship.condition", "Hull  {0}       Sails  {1}", hull, sails), deckButton);
            }
            finally { GUI.EndScrollView(); }
        }

        private float DrawVoyageFrame(Rect area, string title)
        {
            DeckCaption(new Rect(area.x + 10, area.y + 2, area.width - 22, 40), title, deckHeading);
            Fill(new Rect(area.x + 10, area.y + 44, area.width - 20, 1), Border);
            float size = Mathf.Min(area.width * 0.46f, area.height - 66, 496);
            if (captainAtlas == null || size < 230 || area.width - size < 342 * textScale)
                return area.width - 17;
            float left = area.xMax - size - 10;
            Fill(new Rect(left - 9, area.y + 60, 1, area.height - 70), Border);
            // The top of the atlas also contains the mockup's divider on both sides.
            // Clip those two corners so the compass rose stands free of the window.
            float top = area.y + (area.height + 48 - size) * 0.5f;
            float band = Mathf.Round(size * 56f / 496f);
            DrawCaptainArt(new Rect(left, top + band, size, size - band), 988, 174, 502, 440);
            DrawCaptainArt(new Rect(left + size * 134f / 502f, top, size * 236f / 502f, band), 1122, 118, 236, 56);
            return left - area.x - 22;
        }

        private void DrawOverview(Rect area)
        {
            float column = DrawVoyageFrame(area, Topics[(int)Control.Overview].Name);
            float width = column - 19;
            bool loaded = snapshot != null && snapshot.State == DeadfirePartyState.Ready;
            string session = loaded ? L("overview.loaded", "Game loaded") : L("overview.menu", "Main menu");
            if (loaded)
            {
                string mode = snapshot.Mode == DeadfireCombatMode.TurnBased ? L("overview.turn-based", "Turn-based") :
                    snapshot.Mode == DeadfireCombatMode.RealTimeWithPause ? L("overview.real-time", "Real-time with pause") :
                        L("overview.mode-unavailable", "Combat mode unavailable");
                session += "\n" + mode + "\n" + (snapshot.InCombat ? L("overview.in-combat", "Combat active") :
                    L("overview.out-of-combat", "Outside combat"));
            }
            string how = L("captain.overview.open", "Open or close with {0} or both stick buttons.", captainKeys.Menu);
            if (captainKeys.Invalid || captainKeys.ReadOnly) how += "\n" + keyStatus;
            string version = "Unity Console: Reforged  ·  5.1.0";
            float statusHeight = helpStyle.CalcHeight(new GUIContent(session), width - 24) + 25;
            float infoHeight = helpStyle.CalcHeight(new GUIContent(how), width - 24) + 25;
            var viewport = new Rect(area.x + 8, area.y + 55, column, area.height - 62);
            overviewScroll = GUI.BeginScrollView(viewport, overviewScroll, new Rect(0, 0, width, statusHeight + infoHeight + 152));
            try
            {
                DeckCaption(new Rect(0, 0, width, 39), L("overview.session", "Deadfire session"), deckHeading);
                Fill(new Rect(0, 48, width, statusHeight), Panel);
                Fill(new Rect(0, 48, 4, statusHeight), Accent);
                GUI.Label(new Rect(12, 60, width - 24, statusHeight - 15), session, helpStyle);
                GUI.Label(new Rect(12, 66 + statusHeight, width - 24, infoHeight), how, helpStyle);
                if (DeckButton(new Rect(0, 59 + statusHeight + infoHeight, width, 44),
                    Topics[(int)Control.WindowSettings].Name, false, false, deckButton, Topics[(int)Control.WindowSettings]))
                    ShowCaptainSettings(true);
                DeckCaption(new Rect(0, 109 + statusHeight + infoHeight, width, 34), version, mutedStyle);
            }
            finally { GUI.EndScrollView(); }
        }
    }
}
