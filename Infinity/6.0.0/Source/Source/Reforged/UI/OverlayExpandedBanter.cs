using System;
using UnityConsole.Reforged.Deadfire;
using UnityEngine;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private bool expandedCheckSkills, expandedCheckAttributes, expandedCheckBusy;
        private int expandedCheckReduction = 1;
        private DeadfireStoryContext expandedCheckPreview;
        private DeadfireTravelCheckpoint expandedCheckCheckpoint;
        private bool expandedCheckRestorePreview;
        private string expandedCheckStatus;

        private void DrawExpandedBanter(Rect area)
        {
            bool originalGuiEnabled = GUI.enabled;
            bool banterEnabled = ExpandedBanter.Enabled;
            GUI.enabled = originalGuiEnabled && ExpandedBanter.Available &&
                (banterEnabled || DeadfireParty.ReadState() == DeadfirePartyState.Ready);
            bool chosen = ToolkitToggle(new Rect(area.x, area.y, area.width, 25),
                L("banter.enabled", "Banter Booster"), banterEnabled);
            if (chosen != banterEnabled)
                ExpandedBanter.SetEnabled(chosen);
            GUI.enabled = originalGuiEnabled;

            GUI.Label(new Rect(area.x, area.y + 27, area.width, 22), ExpandedBanter.Available
                ? L("banter.explanation", "Raises the chance of eligible native banter in this session.")
                : L("banter.unavailable", "The companion banter hook is unavailable."));
            if (banterEnabled && ExpandedBanter.PromotedRolls > 0)
                GUI.Label(new Rect(area.x, area.y + 48, area.width, 22),
                    L("banter.observed", "Additional ready rolls in this session ({0}).", ExpandedBanter.PromotedRolls));

            bool commentsEnabled = ExpandedBanterComments.Enabled;
            GUI.enabled = originalGuiEnabled && ExpandedBanterComments.Available &&
                (commentsEnabled || DeadfireParty.ReadState() == DeadfirePartyState.Ready);
            bool commentsChosen = ToolkitToggle(new Rect(area.x, area.y + 75, area.width, 25),
                L("banter.comments.enabled", "All Companion Comments"), commentsEnabled);
            if (commentsChosen != commentsEnabled)
                ExpandedBanterComments.SetEnabled(commentsChosen);
            GUI.enabled = originalGuiEnabled;
            GUI.Label(new Rect(area.x, area.y + 102, area.width, 22), ExpandedBanterComments.Available
                ? L("banter.comments.explanation", "Plays eligible comments in order at supported conversation branches.")
                : L("banter.comments.unavailable", "The companion comments hook is unavailable."));
            area.y += 61;

            GUI.Label(new Rect(area.x, area.y + 75, area.width, 22), L("banter.checks.heading", "Dialogue checks"));
            bool enabled = ExpandedBanterDialogue.Enabled;
            float half = area.width * 0.5f;
            float third = area.width / 3f;
            GUI.enabled = originalGuiEnabled && ExpandedBanterDialogue.Available &&
                !enabled && expandedCheckPreview == null && !expandedCheckBusy && !expandedCheckRestorePreview;
            expandedCheckSkills = ToolkitToggle(new Rect(area.x, area.y + 98, half - 4, 24),
                L("banter.checks.skill", "Skill checks"), expandedCheckSkills);
            expandedCheckAttributes = ToolkitToggle(new Rect(area.x + half, area.y + 98, half, 24),
                L("banter.checks.attribute", "Attribute checks"), expandedCheckAttributes);
            if (ToolkitButton(new Rect(area.x, area.y + 126, third - 4, 27),
                L("banter.checks.reduction", "Reduce target by {0}", expandedCheckReduction)))
                expandedCheckReduction = expandedCheckReduction % 3 + 1;

            GUI.enabled = originalGuiEnabled && ExpandedBanterDialogue.Available && !expandedCheckBusy;
            var checkButton = new Rect(area.x + third, area.y + 126, third - 4, 27);
            if (expandedCheckRestorePreview)
            {
                if (ToolkitButton(checkButton, L("banter.checks.confirmRestore", "Reload checkpoint")))
                    RestoreExpandedCheckCheckpoint();
            }
            else if (enabled)
            {
                if (ToolkitButton(checkButton, L("banter.checks.disable", "Disable check changes")))
                {
                    ExpandedBanterDialogue.Disable();
                    expandedCheckStatus = L("banter.checks.disabled", "Future dialogue uses the original targets.");
                }
            }
            else if (expandedCheckPreview != null)
            {
                if (ToolkitButton(checkButton, L("banter.checks.apply", "Save and enable")))
                    ApplyExpandedCheckPreview();
            }
            else
            {
                GUI.enabled &= expandedCheckSkills || expandedCheckAttributes;
                if (ToolkitButton(checkButton, L("banter.checks.preview", "Preview changes")))
                {
                    if (DeadfireStoryContext.TryRead(out expandedCheckPreview, out _))
                        expandedCheckStatus = null;
                    else
                        expandedCheckStatus = L("banter.checks.ready", "Wait until regular gameplay resumes to create a checkpoint.");
                }
            }

            var secondary = new Rect(area.x + third * 2, area.y + 126, third, 27);
            GUI.enabled = originalGuiEnabled && !expandedCheckBusy;
            if (expandedCheckPreview != null || expandedCheckRestorePreview)
            {
                if (ToolkitButton(secondary, L("banter.cancel", "Cancel")))
                {
                    expandedCheckPreview = null;
                    expandedCheckRestorePreview = false;
                    expandedCheckStatus = null;
                }
            }
            else if (expandedCheckCheckpoint != null &&
                ToolkitButton(secondary, L("banter.checks.restore", "Preview recovery")))
            {
                expandedCheckRestorePreview = true;
                expandedCheckStatus = null;
            }
            GUI.enabled = originalGuiEnabled;

            string explanation = L("banter.checks.explanation", "Selected checks affect future dialogue responses in this session.");
            if (!ExpandedBanterDialogue.Available)
                explanation = L("banter.checks.unavailable", "The dialogue check hooks are unavailable.");
            else if (expandedCheckBusy)
                explanation = L("banter.checks.wait", "Waiting for Deadfire to finish the checkpoint operation.");
            else if (expandedCheckPreview != null)
                explanation = L("banter.checks.previewDetails", "Eligible targets decrease by {0}. Apply creates a recovery save.", expandedCheckReduction);
            else if (expandedCheckRestorePreview)
                explanation = L("banter.checks.restoreDetails", "Reloading rewinds progress to the dialogue-check checkpoint.");
            else if (enabled && ExpandedBanterDialogue.LastOriginal > 0)
                explanation = L("banter.checks.observed", "Last observed authored target changed from {0} to {1}.",
                    ExpandedBanterDialogue.LastOriginal, ExpandedBanterDialogue.LastAdjusted);
            GUI.Label(new Rect(area.x, area.y + 158, area.width, 24), expandedCheckStatus ?? explanation);
            GUI.Label(new Rect(area.x, area.y + 186, area.width, 24),
                L("banter.checks.story", "Deadfire still evaluates authored story gates and applies dialogue outcomes."));
        }

        private void ApplyExpandedCheckPreview()
        {
            DeadfireStoryContext preview = expandedCheckPreview;
            expandedCheckPreview = null;
            if (DeadfireTravel.IsBusy || !DeadfireStoryContext.TryRead(out DeadfireStoryContext current, out _) || !preview.Matches(current))
            {
                expandedCheckStatus = L("banter.checks.stale", "The playthrough changed. Preview the check changes again.");
                return;
            }

            expandedCheckBusy = true;
            bool skills = expandedCheckSkills, attributes = expandedCheckAttributes;
            int amount = expandedCheckReduction;
            Guid session = preview.Player.SessionID;
            StartCoroutine(DeadfireTravel.CreateCheckpoint("Reforged checkpoint before dialogue checks", (checkpoint, error) =>
            {
                expandedCheckBusy = false;
                if (checkpoint == null || error != null || !preview.Matches(checkpoint))
                {
                    expandedCheckStatus = L("banter.checks.saveFailed", "Deadfire could not verify the recovery checkpoint.");
                    return;
                }
                expandedCheckCheckpoint = checkpoint;
                expandedCheckStatus = ExpandedBanterDialogue.TryEnable(preview.Player, session, skills, attributes, amount)
                    ? null
                    : L("banter.checks.stale", "The playthrough changed. Preview the check changes again.");
            }));
        }

        private void RestoreExpandedCheckCheckpoint()
        {
            if (DeadfireTravel.IsBusy || expandedCheckCheckpoint == null)
                return;
            expandedCheckRestorePreview = false;
            expandedCheckBusy = true;
            ExpandedBanterDialogue.Disable();
            ExpandedBanterDialogue.SetInsights(0);
            StartCoroutine(DeadfireTravel.Restore(expandedCheckCheckpoint, error =>
            {
                expandedCheckBusy = false;
                expandedCheckStatus = error == null
                    ? L("banter.checks.restored", "Deadfire reloaded the dialogue-check checkpoint.")
                    : L("banter.checks.manualRestore", "Automatic recovery failed. Select the native checkpoint in Load Game.");
            }));
        }
    }
}
