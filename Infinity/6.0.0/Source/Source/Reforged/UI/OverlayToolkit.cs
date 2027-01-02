using System;
using System.Linq;
using UnityEngine;
using UnityConsole.Reforged.Deadfire;
using Rule = UnityConsole.Reforged.Deadfire.ToolkitProfile.Rule;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private enum Tool { Home, Appearance, Catalogue, Party, Banter, Exploration, Combat, Profiles, Shortcuts }
        private Tool tool;
        private int toolSelection = -1, toolCount, toolOrdinal;
        private bool toolAccept, toolReveal;
        private Vector2 toolScroll;
        private float toolHeight;
        private string toolMessage, profileName = "Custom";
        private ToolkitProfile draft;
        private bool editingToolkit, endToolkitEdit;
        internal bool EditingToolkit => IsOpen && (section == Control.Toolkit || section == Control.Extensions) && editingToolkit;
        internal void FinishToolkitEdit() => endToolkitEdit = true;

        private string ToolkitField(Rect position, string text, int limit)
        {
            const string name = "reforged.toolkit.text";
            GUI.SetNextControlName(name);
            string value = GUI.TextField(position, text, limit, entryStyle);
            if (endToolkitEdit || (Event.current.rawType == EventType.MouseDown &&
                !position.Contains(Event.current.mousePosition) && GUI.GetNameOfFocusedControl() == name))
            {
                GUI.FocusControl(null);
                endToolkitEdit = false;
            }
            editingToolkit = GUI.GetNameOfFocusedControl() == name;
            return value;
        }


        private bool NavigateToolkit(OverlayNavigation direction)
        {
            if (tool == Tool.Appearance && NavigateAppearance(direction))
                return true;
            if (direction == OverlayNavigation.Back || direction == OverlayNavigation.Left)
            {
                if (tool != Tool.Home)
                    OpenTool(Tool.Home);
                else if (toolSelection >= 0)
                    toolSelection = -1;
                else
                    return false;
                return true;
            }
            if (toolSelection < 0 && direction != OverlayNavigation.Right)
                return false;
            if (direction == OverlayNavigation.Accept)
            {
                toolAccept = true;
                return true;
            }
            if (direction == OverlayNavigation.NextCategory || direction == OverlayNavigation.PreviousCategory)
                return false;
            int count = Math.Max(1, toolCount);
            toolSelection = toolSelection < 0 ? 0 : (toolSelection + (direction == OverlayNavigation.Up ? -1 : 1) + count) % count;
            toolReveal = true;
            return true;
        }

        private void OpenTool(Tool page)
        {
            editingToolkit = endToolkitEdit = false;
            tool = page;
            if (draft == null) draft = ToolkitProfile.Current.Copy();
            toolSelection = page == Tool.Home ? -1 : 0;
            toolAccept = false;
            toolScroll = Vector2.zero;
            toolMessage = DraftChanged ? "Unsaved edits. Review all changes in Gameplay profiles." : null;
            cataloguePage = 0;
            catalogueQuery = "";
            catalogueCache = null;
            catalogueSelection = null;
        }

        private bool ToolkitButton(Rect rect, string label)
        {
            bool selected = toolOrdinal++ == toolSelection;
            if (selected && toolReveal)
            {
                toolScroll.y = Mathf.Clamp(toolScroll.y, Mathf.Max(0, rect.yMax - toolHeight + 8), rect.y);
                toolReveal = false;
            }
            Fill(rect, GUI.enabled && (rect.Contains(Event.current.mousePosition) || selected && !pointerHelp) ? Selection : Panel);
            bool pressed = GUI.Button(rect, label, buttonStyle);
            if (selected && toolAccept)
            {
                toolAccept = false;
                return GUI.enabled;
            }
            return pressed;
        }

        private bool ToolkitToggle(Rect rect, string label, bool enabled)
        {
            string state = enabled ? L("tool.on", "On") : L("tool.off", "Off");
            return ToolkitButton(rect, label + "  ·  " + state) ? !enabled : enabled;
        }

        private void DrawToolkit(Rect area)
        {
            if (draft == null)
                OpenTool(Tool.Home);
            toolOrdinal = 0;
            toolTip = null;

            float width = Mathf.Max(450, area.width - 34);
            toolHeight = area.height - 16;
            float height = tool == Tool.Home ? 235 : tool == Tool.Banter ? 438 :
                tool == Tool.Profiles ? Mathf.Max(830, profileComparisonHeight) : tool == Tool.Shortcuts ? 600 :
                tool == Tool.Combat ? 358 : tool == Tool.Exploration ? 427 : tool == Tool.Catalogue ? Mathf.Max(550, catalogueHeight) : 288;
            string review = ToolkitReview();
            float reviewHeight = review.Length == 0 ? 0 :
                Mathf.Ceil(helpStyle.CalcHeight(new GUIContent(review), width - 16)) + 18;
            float link = tool == Tool.Banter ? 42 : 0;
            toolScroll = GUI.BeginScrollView(new Rect(area.x + 6, area.y + 6, area.width - 12, area.height - 12),
                toolScroll, new Rect(0, 0, width, height + reviewHeight + link));
            try
            {
                if (tool == Tool.Home)
                {
                    string[] pages = {
                        L("tool.appearance", "Appearance & language"), L("tool.catalogue", "Search catalogues"),
                        L("tool.party", "Party size"), L("tool.dialogue", "Banter & dialogue"),
                        L("tool.explore", "Exploration & XP"), L("tool.combat", "Combat & recovery"),
                        L("tool.profiles", "Gameplay profiles"), L("tool.shortcuts", "Shortcut keys")
                    };
                    GUI.Label(new Rect(4, 0, width, 28), L("tool.title", "Toolkit"), headingStyle);
                    for (int i = 0; i < pages.Length; i++)
                        if (ToolkitButton(new Rect(i % 2 * (width + 6) / 2, 34 + i / 2 * 42, (width - 6) / 2, 36), pages[i]))
                            OpenTool((Tool)(i + 1));
                    GUI.Label(new Rect(4, 204, width, 28), ToolkitProfile.Warning != null ?
                        L("profile.unavailable", "Profile unavailable. Using native defaults.") :
                        L("tool.enter", "Right to enter  ·  Back to return"), mutedStyle);
                    return;
                }

                if (ToolkitButton(new Rect(0, 0, 116, 27), L("tool.back", "‹ Toolkit")))
                {
                    OpenTool(Tool.Home);
                    return;
                }
                GUI.Label(new Rect(125, 0, width - 125, 31), toolMessage ?? "", mutedStyle);
                var content = new Rect(0, 37, width, 275);
                switch (tool)
                {
                    case Tool.Appearance: DrawAppearance(content); break;
                    case Tool.Catalogue: DrawCatalogue(content); break;
                    case Tool.Party: DrawExpandedParty(content); break;
                    case Tool.Banter: DrawExpandedBanter(content); break;
                    case Tool.Exploration: case Tool.Combat: DrawRules(content); break;
                    case Tool.Profiles: DrawProfiles(content); break;
                    case Tool.Shortcuts: DrawKeys(content); break;
                }
                if (reviewHeight > 0)
                    GUI.Label(new Rect(8, height, width - 16, reviewHeight), review, helpStyle);
                if (tool == Tool.Banter && CanLeaveCaptain() &&
                    ToolkitButton(new Rect(0, height + reviewHeight, width, 36), "Conversation rules  ›  Watcher identity checks"))
                {
                    Activate(Control.Extensions);
                    ShowDesk(Desk.Dialogue);
                }
            }
            finally
            {
                toolCount = toolOrdinal;
                toolAccept = false;
                if (toolSelection >= toolCount) toolSelection = -1;
                GUI.EndScrollView();
            }
        }

        private static string RuleName(Rule rule)
        {
            switch (rule)
            {
                case Rule.Speed: return L("rule.speed", "Local party movement");
                case Rule.Suspicion: return L("rule.stealth", "Suspicion while sneaking");
                case Rule.FriendlyFire: return L("rule.damage", "Direct friendly damage");
                case Rule.Recovery: return L("rule.recovery", "Recovery time (real time)");
                case Rule.Cooldown: return L("rule.cooldown", "Timed cooldowns (real time)");
                case Rule.Disengagement: return L("rule.engage", "Disengagement against party");
                case Rule.HealBelow: return L("rule.heal", "Auto-heal below");
                case Rule.Zoom: return L("rule.zoom", "Local zoom range");
                case Rule.AreaLoot: return L("rule.loot", "Area loot distance");
                case Rule.Reach: return L("rule.reach", "Open loot reach");
                case Rule.Traps: return L("rule.traps", "Trap detection in sight");
                case Rule.TransitionSaves: return L("rule.saves", "Routine transition autosaves");
                default: return L("rule.xp", "Party XP awards");
            }
        }

        private static string RuleValue(ToolkitProfile profile, Rule rule)
        {
            int value = profile[rule];
            if (rule == Rule.Traps)
                return value == 200 ? L("rule.max", "Maximum") : L("rule.default", "Native");
            if (rule == Rule.Disengagement || rule == Rule.TransitionSaves)
                return value == 0 ? L("tool.off", "Off") : L("rule.default", "Native");
            return value + "%";
        }

        private HelpTopic toolTip;

        private static string RuleHint(Rule rule)
        {
            switch (rule)
            {
                case Rule.Speed: return L("hint.speed", "Scale walking and running on local maps. World travel and sailing keep their own speeds.");
                case Rule.Suspicion: return L("hint.stealth", "Reduce suspicion gained by party members during exploration. You can still be detected.");
                case Rule.FriendlyFire: return L("hint.damage", "Scale direct health loss caused by another controllable party member. Self damage and ongoing effects are excluded.");
                case Rule.Recovery: return L("hint.recovery", "Shorten new recovery timers in real time. Turn order is preserved in turn-based play.");
                case Rule.Cooldown: return L("hint.cooldown", "Shorten new timed cooldowns in real time. Use Restore ability resources to refill spent charges.");
                case Rule.Disengagement: return L("hint.engage", "Turn off attacks triggered by controllable party members leaving engagement.");
                case Rule.HealBelow: return L("hint.heal", "Set the health threshold for automatic healing in combat. Enable the feature under Auto-heal settings.");
                case Rule.Zoom: return L("hint.zoom", "Expand both ends of the local camera range. Zoom again after changing the limit.");
                case Rule.AreaLoot: return L("hint.loot", "Increase the area searched when looting nearby containers outside combat.");
                case Rule.Reach: return L("hint.reach", "Extend reach for accessible area loot. Ownership and interaction restrictions still apply.");
                case Rule.Traps: return L("hint.traps", "Check traps out to the native detection and sight limit. You still need to disarm them.");
                case Rule.TransitionSaves: return L("hint.saves", "Control routine saves on arrival. Scripted checkpoints, manual saves and challenge modes keep native saving.");
                default: return L("hint.xp", "Scale new party XP awards. Existing XP, level thresholds and crew training have separate controls.");
            }
        }

        private void DrawRules(Rect panel)
        {
            if (!ToolkitRules.Available)
            {
                GUI.Label(panel, L("rule.unavailable", "Gameplay overrides are unavailable. Check the loader log."), helpStyle);
                return;
            }
            bool combat = tool == Tool.Combat;
            Rule[] fields = combat
                ? new[] {Rule.FriendlyFire, Rule.Recovery, Rule.Cooldown, Rule.Disengagement, Rule.HealBelow}
                : new[] {Rule.Speed, Rule.Suspicion, Rule.Zoom, Rule.AreaLoot, Rule.Reach, Rule.Traps, Rule.TransitionSaves, Rule.Experience};
            float y = panel.y;
            foreach (Rule rule in fields)
            {
                GUI.Label(new Rect(2, y, panel.width - 208, 29), RuleName(rule), bodyStyle);
                string value = RuleValue(draft, rule);
                if (ToolkitProfile.Current[rule] != draft[rule])
                    value = RuleValue(ToolkitProfile.Current, rule) + " → " + value;
                if ((pointerHelp && new Rect(0, y, panel.width, 29).Contains(Event.current.mousePosition)) ||
                    (!pointerHelp && toolSelection == toolOrdinal))
                    toolTip = new HelpTopic("tool.rule." + rule, RuleName(rule), RuleHint(rule));
                if (ToolkitButton(new Rect(panel.width - 202, y, 202, 29), value))
                    draft.Cycle(rule);
                y += 33;
            }
            if (combat)
            {
                if (ToolkitButton(new Rect(0, y, panel.width / 2 - 3, 32), L("tool.restore", "Restore ability resources")))
                    OpenCharacterTool("Restore ability resources");
                if (ToolkitButton(new Rect(panel.width / 2 + 3, y, panel.width / 2 - 3, 32), L("tool.heal", "Auto-heal settings")))
                    OpenCharacterTool("Automatic party healing");
                y += 38;
            }
            DrawApply(panel.width, y);
            GUI.Label(new Rect(2, y + 39, panel.width - 4, 66), combat ?
                L("rule.combat.hint", "Only new timers change. Set auto-healing separately. Direct damage excludes self and ongoing effects.") :
                L("rule.explore.hint", "XP awards persist in saves. Keep a manual save. Trial of Iron, challenges and scripted saves keep native saving."), helpStyle);
        }

        private void DrawApply(float width, float y)
        {
            string conflict = DraftConflict();
            bool original = GUI.enabled;
            if (conflict.Length != 0) toolMessage = conflict;
            GUI.enabled = original && conflict.Length == 0;
            bool apply = ToolkitButton(new Rect(0, y, width / 2 - 3, 31), L("tool.applyall", "Apply all edits"));
            GUI.enabled = original;
            if (apply)
            {
                try
                {
                    var before = ToolkitProfile.Current.Copy();
                    if (!DraftChanged) { toolMessage = "No pending changes."; return; }
                    string issue = DraftConflict();
                    if (issue.Length != 0) { toolMessage = issue; return; }
                    draft.Apply();
                    previousProfile = before;
                    toolMessage = L("tool.saved", "Settings saved.");
                }
                catch (Exception)
                {
                    toolMessage = L("tool.conflict", "Check key conflicts and write access.");
                }
            }
            if (ToolkitButton(new Rect(width / 2 + 3, y, width / 2 - 3, 31), L("tool.cancelall", "Cancel all edits")))
            {
                draft = ToolkitProfile.Current.Copy();
                toolMessage = null;
            }
        }

        private bool ProfilePreview(Rect rect, string title)
        {
            if (!ToolkitButton(rect, title)) return false;
            if (!DraftChanged) return true;
            toolMessage = "Apply or cancel your pending edits before another preview.";
            return false;
        }

        private void DrawProfiles(Rect panel)
        {
            float half = (panel.width - 6) / 2;
            profileName = ToolkitField(new Rect(0, panel.y, panel.width, 28), profileName, 32);
            try
            {
                if (ToolkitButton(new Rect(0, 71, half, 29), L("profile.export", "Export current")))
                {
                    if (!ToolkitProfile.ValidName(profileName)) throw new ArgumentException();
                    ToolkitProfile.Current.Export(profileName);
                    toolMessage = L("profile.written", "Saved in ReforgedProfiles.");
                }
                if (ProfilePreview(new Rect(half + 6, 71, half, 29), L("profile.import", "Preview import")))
                {
                    if (!ToolkitProfile.ValidName(profileName)) throw new ArgumentException();
                    draft = ToolkitProfile.Import(profileName);
                    toolMessage = null;
                }
                if (ProfilePreview(new Rect(0, 106, panel.width, 28), L("profile.defaults", "Preview native defaults")))
                    draft = new ToolkitProfile();
            }
            catch (Exception) { toolMessage = L("profile.invalid", "Check the file, name or existing export."); }
            if (ProfilePreview(new Rect(0, 140, half, 32), L("profile.scout", "Preview scout")))
            {
                draft = ToolkitProfile.Current.Copy();
                draft.Preset(Rule.Suspicion, 50);
                draft.Preset(Rule.Traps, 200);
            }
            if (ProfilePreview(new Rect(half + 6, 140, half, 32), L("profile.fast", "Preview fast travel on foot")))
            {
                draft = ToolkitProfile.Current.Copy();
                draft.Preset(Rule.Speed, 150);
            }
            DrawApply(panel.width, 178);
            DrawProfileComparison(panel.width);
        }

        private void DrawKeys(Rect panel)
        {
            string[] actions = { L("keys.slow", "Slow"), L("keys.normal", "Normal"), L("keys.fast", "Fast"),
                L("keys.slower", "Slower"), L("keys.faster", "Faster"), L("keys.pause", "Pause"),
                L("keys.travel", "Local travel"), L("keys.recover", "Recover party"), L("keys.resources", "Restore resources") };
            if (ToolkitToggle(new Rect(0, panel.y, panel.width, 30), L("keys.enabled", "Gameplay shortcuts"), GameplayShortcutsEnabled)
                != GameplayShortcutsEnabled)
                ToggleGameplayShortcuts();
            for (int i = 1; i <= 9; i++)
            {
                int digit = draft.Key(i);
                float y = 71 + (i - 1) * 35;
                GUI.Label(new Rect(2, y, panel.width - 180, 30), actions[i - 1], bodyStyle);
                string label = "Ctrl + Alt + " + digit + (ShortcutIssue(i, captainKeys.Resolve(i, digit)).Length > 0 ? "  !" : "");
                if (ToolkitButton(new Rect(panel.width - 175, y, 175, 30), label))
                    draft.Swap(i, (digit + 1) % 10);
            }
            DrawApply(panel.width, 390);
            GUI.Label(new Rect(0,486,panel.width,60),L("keys.overrides","These digits belong to the active profile. Use Window settings to change global bindings."),helpStyle);
            DrawCaptainSettingsShortcut(new Rect(0,550,panel.width,34));
            GUI.Label(new Rect(0, 426, panel.width, 66), L("keys.check", "Selecting a used key swaps digits. ! indicates a reserved or unavailable binding."), helpStyle);
        }
    }
}
