using System;
using System.Collections.Generic;
using System.Linq;
using Game;
using UnityEngine;
using UnityConsole.Reforged.Deadfire;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private bool travelSpoilers;
        private Guid travelOwner;
        private int travelScene = -1;
        private readonly HashSet<Guid> travelObserved = new HashSet<Guid>();
        private readonly List<int> matchingEntrances = new List<int>();
        private Vector2 worldReviewScroll;
        private string lastWorldReview, travelProgress;

        // A map seen during settled play is safe to list. Do not infer visits to
        // interiors from a parent island's fog or entry in the authored catalogue.
        private void ObserveCaptainMap()
        {
            if (GameState.IsLoading || GameState.IsInSceneTransition ||
                GameState.PlayerCharacter == null || GameState.Instance == null) return;
            Guid owner = GameState.PlayerCharacter.SessionID;
            if (owner == Guid.Empty || (owner == travelOwner && GameState.NumSceneLoads == travelScene)) return;
            var map = GameState.Instance.CurrentMap;
            if (map == null || map.ID == Guid.Empty) return;
            if (travelOwner != owner)
            {
                travelObserved.Clear();
                travelOwner = owner;
                travelSpoilers = false;
                travelProgress = null;
            }
            travelObserved.Add(map.ID);
            travelScene = GameState.NumSceneLoads;
        }

        private bool CaptainRouteVisible(DeadfireTravelRoute route) => travelSpoilers ||
            (travelObserved.Contains(route.DestinationMapId) && travelObserved.Contains(route.OriginMapId));

        private static bool RouteMatch(DeadfireTravelRoute route, string query) =>
            WorldReviewPolicy.Contains(query, route.DestinationName, route.DestinationDebugName,
                route.DestinationMapId.ToString(), route.EntranceName, route.EntryObjectName,
                route.EntryOverride, route.Key, route.OriginName);

        private void ChooseCaptainEntrance(int choice)
        {
            if (choice < 0 || choice >= travelFiltered.Count || choice >= matchingEntrances.Count) return;
            int place = travelFiltered[choice], entrance = matchingEntrances[choice];
            if (place < 0 || place >= travelDestinations.Count || entrance < 0 ||
                entrance >= travelDestinations[place].Routes.Count) return;
            SelectDestination(place);
            travelEntranceIndex = entrance;
        }

        private static string MovementReview(DeadfireLocalTravel.Preview preview)
        {
            return string.Join("\n", preview.Placements.Select(item =>
                DeadfireLocalTravel.ActorName(item.Member) + " → " + item.Destination.ToString("F1")).ToArray());
        }

        private void DrawWorldReview(Rect viewport, string text)
        {
            if (lastWorldReview != text)
            {
                worldReviewScroll = Vector2.zero;
                lastWorldReview = text;
            }
            float width = Math.Max(20, viewport.width - 19);
            float height = Mathf.Max(viewport.height, helpStyle.CalcHeight(new GUIContent(text), width) + 9);
            worldReviewScroll = GUI.BeginScrollView(viewport, worldReviewScroll, new Rect(0, 0, width, height));
            try { GUI.Label(new Rect(0, 0, width, height), text, helpStyle); }
            finally { GUI.EndScrollView(); }
        }

        private static string CaptainArea() => GameState.Instance?.CurrentMap?.GetDisplayName() ?? "Area unavailable";
    }
}
