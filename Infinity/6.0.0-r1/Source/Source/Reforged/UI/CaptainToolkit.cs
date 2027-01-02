using System;
using System.Collections.Generic;
using System.Linq;
using Game;
using UnityConsole.Reforged.Deadfire;
using UnityEngine;
using Policy = UnityConsole.Reforged.Deadfire.CaptainRules.Option;
using Rule = UnityConsole.Reforged.Deadfire.ToolkitProfile.Rule;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private ToolkitProfile previousProfile;
        private bool DraftChanged => draft != null && !draft.SameAs(ToolkitProfile.Current);

        private string ShortcutIssue(int index, CaptainChord chord)
        {
            if (chord.Key == KeyCode.None) return "disabled";
            if (InfinityChord(chord)) return "reserved by Infinity";
            if (index != 0 && chord.Equals(CaptainChord.Default)) return "reserved for the default menu key";
            if (WalkKeyReserved(chord)) return "reserved for walking";
            if (NativeBinding(chord)) return "bound in Deadfire";
            for (int other = 0; other < CaptainKeys.Actions.Length; ++other)
            {
                if (other == index) continue;
                int digit = other > 0 && other <= 9 ? draft.Key(other) : -1;
                if (captainKeys.Resolve(other, digit).Equals(chord))
                    return "also used by " + CaptainKeyName(other);
            }
            return GameState.Controls == null ? "native bindings unavailable" : "";
        }

        private string DraftConflict()
        {
            for (int index = 1; index <= 9; ++index)
            {
                int digit = draft.Key(index);
                if (digit == ToolkitProfile.Current.Key(index)) continue;
                // A custom binding masks the profile digit, but clearing it must remain safe.
                var candidate = new CaptainChord(KeyCode.Alpha0 + digit, true, true, false);
                string issue = ShortcutIssue(index, candidate);
                if (issue.Length != 0) return CaptainKeyName(index) + "  ·  " + candidate + "  ·  " + issue;
            }
            return "";
        }

        private string KeyReview()
        {
            var lines = new List<string> { CaptainAccess(), GameplayShortcutsEnabled ?
                "Gameplay bindings enabled outside text entry. Each edit still needs its usual review." :
                "Gameplay bindings disabled. The menu remains available." };
            for (int n = 1; n <= 9; ++n)
            {
                var key = captainKeys.Resolve(n, draft.Key(n));
                string issue = ShortcutIssue(n, key);
                if (issue.Length > 0 || captainKeys.Custom(n))
                    lines.Add(CaptainKeyName(n) + "  ·  " + (captainKeys.Custom(n) ? "custom " : "") +
                        key + (issue.Length == 0 ? "" : "  ·  " + issue));
            }
            lines.Add("Use Profile in Window settings to remove a custom binding. Preview native defaults in Gameplay profiles to reset all nine digits and thirteen rules.");
            return string.Join("\n", lines.ToArray());
        }

        private string SessionComparison(Policy key, Rule rule, bool multiply = false)
        {
            int active = CaptainRules.Read(key);
            int profile = ToolkitProfile.Current[rule];
            string label = RuleTitle(key);
            if (multiply)
                return label + "  ·  " + profile + "% × " + active + "% = " + (profile * active / 100f).ToString("0.##") + "%";
            return label + "  ·  " + profile + "% profile" +
                (active == 100 ? "" : " → " + active + "% session");
        }

        private string ToolkitReview()
        {
            switch (tool)
            {
                case Tool.Appearance:
                    return OverlayLocalization.PackSummary + "\n" + CaptainScalePreview() +
                           "\nReset here restores Toolkit size and both scales. Position and Deadfire panels stay unchanged.";
                case Tool.Party:
                    if (!CharacterReady || PartyManager.Instance == null) return "";
                    int primary = DeadfireExpandedParty.ActiveCount;
                    int animals = PartyManager.Instance.GetNumActivePartyMembers() - primary;
                    var reserves = PartyManager.Instance.GetPartyMembersOfInactiveStatus();
                    return "Ranger animals  ·  " + (primary < 0 || animals < 0 ? "—" : animals.ToString()) +
                        "     Reserves  ·  " + (reserves == null ? "—" : reserves.Count().ToString()) +
                        "\nSave cards show up to five portraits. Before removal, bench extra primary members, set the limit to five, then save and reload to verify the roster. Trial of Iron restrictions apply.";
                case Tool.Banter:
                    return "Session only  ·  Extra ready rolls do not force a line. Comments still require eligible companions. Lowering positive skill or attribute targets changes future checks. Saved outcomes persist.";
                case Tool.Exploration:
                    return "Local movement multiplies the profile rate. The selected stealth rate replaces walk or run while sneaking.\n" +
                        SessionComparison(Policy.Walk, Rule.Speed, true) + "\n" +
                        SessionComparison(Policy.Run, Rule.Speed, true) + "\n" +
                        SessionComparison(Policy.Sneak, Rule.Speed, true) + "\n" +
                        SessionComparison(Policy.Suspicion, Rule.Suspicion) +
                        "\nEarned XP  ·  " + ToolkitProfile.Current[Rule.Experience] + "%     Early level thresholds  ·  " +
                        CaptainRules.Read(Policy.LevelXP) + "%\nOnly routine arrival saves can be skipped. Challenges, scripted saves and Trial of Iron keep their rules.";
                case Tool.Combat:
                    return SessionComparison(Policy.FriendlyFire, Rule.FriendlyFire) + "\n" +
                        SessionComparison(Policy.Recovery, Rule.Recovery) +
                        "\nSession rates replace the profile for eligible local party members. New real-time recovery and timed cooldowns change. Turn order and existing timers stay native." +
                        "\nAutomatic healing  ·  " + (characterAutoHeal.Enabled ? "On" : "Off") +
                        "     Threshold  ·  " + RuleValue(ToolkitProfile.Current, Rule.HealBelow);
                case Tool.Shortcuts: return KeyReview();
                default: return "";
            }
        }

        private void DrawProfileComparison(float width)
        {
            bool original = GUI.enabled;
            GUI.enabled = original && previousProfile != null && !DraftChanged;
            if (ToolkitButton(new Rect(0, 216, width, 34), "Preview last applied profile before changes"))
                draft = previousProfile.Copy();
            GUI.enabled = original;
            const string heading = "Native     /     Applied     /     Preview";
            var lines = new List<string> { heading };
            var defaults = new ToolkitProfile();
            foreach (Rule r in Enum.GetValues(typeof(Rule)))
            {
                lines.Add((draft[r] == ToolkitProfile.Current[r] ? "" : "•  ") + RuleName(r) + "     " +
                    RuleValue(defaults, r) + "   /   " + RuleValue(ToolkitProfile.Current, r) + "   /   " + RuleValue(draft, r));
            }
            for (int i = 1; i <= 9; ++i)
                lines.Add((draft.Key(i) == ToolkitProfile.Current.Key(i) ? "" : "•  ") + CaptainKeyName(i) +
                    "     Ctrl + Alt     " + i + "   /   " + ToolkitProfile.Current.Key(i) + "   /   " + draft.Key(i));
            lines.Add("Apply replaces the marked preferences. Cancel discards the draft. The previous applied profile is available until the next change or restart. Session permissions, story data and custom key overrides stay separate.");
            string text = string.Join("\n", lines.ToArray());
            float height = Mathf.Ceil(helpStyle.CalcHeight(new GUIContent(text), width - 10)) + 16;
            GUI.Label(new Rect(4, 258, width - 10, height), text, helpStyle);
            profileComparisonHeight = height + 268;
        }

        private float profileComparisonHeight;

        private Control? catalogueOrigin;
        private Action returnCatalogue;
        private void KeepCatalogue(Result selected)
        {
            string query = catalogueQuery;
            Catalogue mode = catalogue;
            int target = catalogueMember;
            var category = inventoryCategory;
            int scene = catalogueScene;
            Guid player = catalogueSession;
            Guid?[] roster = catalogueRoster;
            Vector2 scroll = toolScroll;
            int focus = toolSelection;
            catalogueOrigin = mode == Catalogue.Items ? Control.Inventory :
                mode == Catalogue.Enchant ? Control.Enchantments : Control.Party;
            returnCatalogue = () =>
            {
                Activate(Control.Toolkit);
                OpenTool(Tool.Catalogue);
                if (GameState.NumSceneLoads != scene || GameState.PlayerCharacter?.SessionID != player ||
                    !CharacterReady || roster == null || !snapshot.Members.Select(m => m.CharacterId).SequenceEqual(roster))
                {
                    toolMessage = "The area or party changed. Search again.";
                    return;
                }
                catalogueQuery = query;
                catalogue = mode;
                catalogueMember = target;
                inventoryCategory = category;
                catalogueResume = selected;
                toolSelection = focus;
                toolScroll = scroll;
            };
        }

        // Resolve an exact copy again after an editor change. Do not replay UseResult or an earlier preview.
        private Result catalogueResume;
        private void RestoreCatalogueSelection()
        {
            if (catalogueResume == null) return;
            var row = catalogueResume;
            catalogueResume = null;
            int index = catalogueCache.FindIndex(r => row.Id == r.Id && row.Instance == r.Instance);
            if (index < 0)
            {
                toolMessage = "That result is no longer available.";
                toolSelection = 0;
                return;
            }
            catalogueSelection = catalogueCache[index];
            cataloguePage = index / ResultsPerPage;
        }

        private bool BackToCatalogue(OverlayNavigation direction)
        {
            if (returnCatalogue == null) return false;
            if (catalogueOrigin != section)
            {
                returnCatalogue = null;
                return false;
            }
            if (direction != OverlayNavigation.Back || !CanLeaveCaptain() ||
                captainSettings || captainMinimized || InfinityToolkit.Hub.FeatureActive) return false;
            var go = returnCatalogue;
            returnCatalogue = null;
            go();
            return true;
        }
    }
}
