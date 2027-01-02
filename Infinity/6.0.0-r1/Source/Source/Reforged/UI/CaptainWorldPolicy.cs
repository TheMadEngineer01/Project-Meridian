using System;

namespace UnityConsole.Reforged.UI
{
    internal static class WorldReviewPolicy
    {
        internal static readonly string[] Presets = { "bb_soulbound_vendor", "bb_explored_worldmap", "bb_fine_equipment" };

        internal static bool Preset(string name) => Array.IndexOf(Presets, name) >= 0;
        internal static bool ValidGlobal(string name, int value) => !Preset(name) || value == 0 || value == 1;
        internal static bool AmbiguousToggle(string command) =>
            string.Equals((command ?? "").Trim().Split(new[] { ' ', '\t' }, 2)[0], "IRoll20s", StringComparison.OrdinalIgnoreCase);

        internal static bool Contains(string query, params string[] values)
        {
            if (string.IsNullOrWhiteSpace(query)) return true;
            return Array.Exists(values, s => s != null &&
                s.IndexOf(query.Trim(), StringComparison.CurrentCultureIgnoreCase) >= 0);
        }

        internal static string Arrival(bool confirmed, bool script, string actual, string requested)
        {
            if (confirmed) return "Entrance observed · " + requested;
            var where = string.IsNullOrEmpty(actual) ? "Arrival unavailable" : "Observed · " + actual;
            return where + (script ? " · scripted introduction or redirect" : " · entrance unconfirmed")
                + ". Restore the travel checkpoint to return.";
        }
    }
}
