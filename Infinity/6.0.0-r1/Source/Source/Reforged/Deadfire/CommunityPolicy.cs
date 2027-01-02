using System;
using System.Collections.Generic;

namespace UnityConsole.Reforged.Deadfire
{
    // No Unity calls in these policies. The detached checks run the same code as the player.
    internal static class CommunityPolicy
    {
        internal static readonly int[] Pace = {100, 125, 150, 175, 200, 250, 300, 400, 500, 25, 50, 75, 90};
        internal static readonly int[] Suspicion = {100, 75, 50, 25, 10, 0, 125, 150, 200};
        internal static readonly int[] Damage = {100, 75, 50, 25, 0};
        internal static readonly int[] Recovery = {100, 90, 75, 50, 25, 10, 0, 125, 150, 200};
        internal static readonly int[] SpellBonus = {0, 1, 2, 3, 5, 10};
        internal static float Scale(float n, int percent)
        {
            if (percent == 100 || percent < 0 || percent > 200 || !(n > 0) || float.IsInfinity(n)) return n;
            float scaled = n * (percent / 100f);
            return float.IsInfinity(scaled) ? n : scaled;
        }
        internal static int MoreCasts(int native, int extra)
        {
            return extra > 0 && extra <= 10 && native <= int.MaxValue - extra ? native + extra : native;
        }
        internal static bool SoundOff(HashSet<Guid> muted, Guid id, bool current, bool primary)
        {
            return current && primary && id != Guid.Empty && muted.Contains(id);
        }
        internal static bool CanSelect(Guid id, bool remove, IEnumerable<Guid> existing, bool quality, bool hasQuality)
        {
            if (id == Guid.Empty || (!remove && quality && hasQuality)) return false;
            var seen = new HashSet<Guid>();
            foreach (Guid current in existing)
                if (current == Guid.Empty || !seen.Add(current)) return false;
            return seen.Contains(id) == remove;
        }
        internal static bool PositiveIdentity(string signature, string value)
        {
            if (signature == "Boolean IsGender(Guid, Gender)") return value == "Male" || value == "Female";
            return signature == "Boolean IsSubrace(Guid, Subrace)" && !String.IsNullOrEmpty(value) &&
                value != "None" && value != "Count" && Char.IsLetter(value[0]);
        }
    }
}
