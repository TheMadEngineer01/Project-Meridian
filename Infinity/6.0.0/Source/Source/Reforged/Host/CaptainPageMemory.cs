using System;
using System.Collections.Generic;
using UnityEngine;

namespace InfinityToolkit
{
    public static partial class Hub
    {
        // Store position only. Never retain account data, pending actions, typed text or a confirmation.
        private struct CaptainPosition
        {
            internal Vector2 Scroll;
            internal int Row;
        }
        private static readonly Dictionary<string, CaptainPosition> captainPositions =
            new Dictionary<string, CaptainPosition>(StringComparer.Ordinal);
        internal static Func<string> CaptainIntegration;

        public static string CaptainPageName(string name)
        {
            return name == "Overview" ? "Infinity Overview" :
                name == "History" ? "Dialogue history" : name;
        }

        public static void AnnounceCaptainPage(string name)
        {
            if (focusSpeech && !string.IsNullOrEmpty(name)) Narration.Play(Root, "", name);
        }

        private static void RememberCaptainPage()
        {
            if (!FeatureActive || !featureLayout || string.IsNullOrEmpty(page)) return;
            captainPositions[page] = new CaptainPosition { Scroll = scroll, Row = cursor };
        }

        private static void ResumeCaptainPage()
        {
            if (!FeatureActive) return;
            if (captainPositions.TryGetValue(page, out var last))
            {
                scroll = last.Scroll;
                cursor = last.Row;
            }
            AnnounceCaptainPage(CaptainPageName(page));
        }
    }
}
