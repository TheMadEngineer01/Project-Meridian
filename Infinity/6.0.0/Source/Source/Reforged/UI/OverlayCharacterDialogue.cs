using System;
using Game;
using UnityConsole.Reforged.Deadfire;
using Insight = UnityConsole.Reforged.Deadfire.ExpandedBanterDialogue.Insight;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private void DeskDialogue()
        {
            DeskLine("Watcher identity checks cover eligible background, culture, deity, gender and subrace conditions. Numerical changes only lower positive targets. Mixed conditions remain uncertain.");
            Row("Banter & dialogue  ·  Numerical adjustments", () => { Activate(Control.Toolkit); OpenTool(Tool.Banter); });
            if (!ExpandedBanterDialogue.Available)
            {
                DeskLine(L("banter.checks.unavailable", "The dialogue check hooks are unavailable."));
                return;
            }
            DeskLine(L("insight.info", "Show requirements records the last native response list. Passing a check affects future choices in this session. Mixed checks, payments, speakers and quest gates stay native."));
            InsightRow(Insight.Show, L("insight.show", "Show response requirements"), ExpandedBanterDialogue.InsightsAvailable);
            if (ExpandedBanterDialogue.IsSet(Insight.Show))
            {
                bool found = false;
                foreach (string item in ExpandedBanterDialogue.ObservedResponses())
                {
                    DeskLine(item);
                    found = true;
                }
                if (!found) DeskLine(L("insight.none", "No conditional response observed yet."));
            }
            InsightRow(Insight.Effects, L("effects.toggle", "Preview direct effects (spoilers)"));
            if (ExpandedBanterDialogue.IsSet(Insight.Effects))
            {
                DeskLine(L("effects.scope", "Response numbers match the game. Base points only. Conditions, later events and final totals are unknown."));
                var rows = ExpandedBanterDialogue.VisibleEffects();
                if (rows.Count == 0) DeskLine(L("effects.wait", "Wait for a list of dialogue responses."));
                foreach (string item in rows) DeskLine(item);
            }
            InsightRow(Insight.Skill, L("insight.skill", "Pass skill checks"));
            InsightRow(Insight.Attribute, L("insight.stat", "Pass attribute checks"));
            InsightRow(Insight.Class, L("insight.class", "Allow class responses"));
            InsightRow(Insight.Subclass, L("insight.sub", "Allow subclass responses"));
            InsightRow(Insight.Race, L("insight.race", "Allow race responses"));
            InsightRow(Insight.Culture, "Allow culture responses");
            InsightRow(Insight.Deity, "Allow deity responses");
            InsightRow(Insight.GenderCheck, "Allow gender responses");
            InsightRow(Insight.Ancestry, "Allow subrace responses");
            InsightRow(Insight.Origin, L("insight.origin", "Allow background responses"));
            InsightRow(Insight.Repair, L("insight.repair", "Recover missing text from one local match"), ExpandedBanterDialogue.RepairAvailable);
            DeskLine("Missing text requires a single local match. Rest adds one eligible banter roll. Reserve comments require an eligible companion nearby.");
            InsightRow(Insight.Rest, L("insight.rest", "Boost one eligible banter roll after resting"),
                ExpandedBanterDialogue.RestAvailable && ExpandedBanter.Available);
            InsightRow(Insight.Reserve, L("party.reserve.present", "Include nearby reserve companions in eligible comments"),
                ExpandedBanterDialogue.Available && ExpandedBanterComments.Available);
            Row(L("insight.reset", "Reset these dialogue switches"), () => ExpandedBanterDialogue.SetInsights(0));
            if (expandedCheckCheckpoint != null)
                Row(L("banter.checks.restore", "Preview recovery"), () => AskDesk(
                    L("insight.restore", "Load the dialogue checkpoint? Later progress will be lost."), RestoreExpandedCheckCheckpoint),
                    available: !expandedCheckBusy && !DeadfireTravel.IsBusy);
            if (!string.IsNullOrWhiteSpace(expandedCheckStatus)) DeskLine(expandedCheckStatus);
        }

        private void InsightRow(Insight flag, string label, bool available = true)
        {
            Insight state = ExpandedBanterDialogue.State;
            bool active = (state & flag) != 0;
            Row(label + " · " + (active ? L("party.rules.on", "On") : L("party.rules.off", "Off")), () =>
            {
                if (state != ExpandedBanterDialogue.State) return;
                if (active || flag == Insight.Show || flag == Insight.Repair || flag == Insight.Effects)
                {
                    ExpandedBanterDialogue.SetInsights(state ^ flag);
                    return;
                }
                if (!DeadfireStoryContext.TryRead(out var context, out _))
                {
                    notice = L("banter.checks.ready", "Wait until regular gameplay resumes to create a checkpoint.");
                    return;
                }
                AskDesk(label + "\n" + L("insight.warning", "A checkpoint will be created. Dialogue choices can have lasting consequences."), () =>
                {
                    if (expandedCheckBusy || DeadfireTravel.IsBusy || state != ExpandedBanterDialogue.State ||
                        !DeadfireStoryContext.TryRead(out var current, out _) || !context.Matches(current)) return;
                    expandedCheckBusy = true;
                    StartCoroutine(DeadfireTravel.CreateCheckpoint("Before dialogue changes", (checkpoint, error) =>
                    {
                        expandedCheckBusy = false;
                        if (error != null || checkpoint == null || !context.Matches(checkpoint) ||
                            state != ExpandedBanterDialogue.State || !DeadfireStoryContext.TryRead(out var live, out _) ||
                            !context.Matches(live))
                        {
                            expandedCheckStatus = error ?? L("banter.checks.saveFailed", "Deadfire could not verify the recovery checkpoint.");
                            return;
                        }
                        expandedCheckCheckpoint = checkpoint;
                        expandedCheckStatus = null;
                        ExpandedBanterDialogue.SetInsights(state | flag);
                    }));
                });
            }, available: available && GameState.PlayerCharacter != null && !DeadfireTravel.IsBusy && !expandedCheckBusy);
        }
    }
}
