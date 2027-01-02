using UnityConsole.Reforged.Deadfire;
using UnityEngine;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private DeadfireExpandedParty.Preview expandedPartyPreview;
        private DeadfireTravelCheckpoint expandedPartyCheckpoint;
        private bool expandedPartyBusy;
        private bool expandedPartyRestorePreview;
        private string expandedPartyStatus;
        private int expandedPartyChoice = DeadfireExpandedParty.DefaultExpandedLimit;

        private void DrawExpandedParty(Rect area)
        {
            int configured = DeadfireExpandedParty.ConfiguredLimit;
            int activeCount = DeadfireExpandedParty.ActiveCount;
            bool hasExtraMember = activeCount > DeadfireExpandedParty.NativeLimit;
            float x = area.x;
            float y = area.y;
            float width = area.width;

            GUI.Label(new Rect(x, y, width, 25f), L("party.capacity.title", "Active party capacity"), bodyStyle);
            string count = activeCount < 0 ? L("party.capacity.outside", "Load a game to see the active roster.") :
                L("party.capacity.count", "{0} active primary members · {1} allowed", activeCount, DeadfireExpandedParty.AdmissionLimit);
            GUI.Label(new Rect(x, y + 25f, width, 22f), count, helpStyle);
            GUI.Label(new Rect(x, y + 48f, width, 48f), hasExtraMember
                ? L("party.capacity.bench", "Use Deadfire's party manager to bench companions before lowering the limit or removing Reforged.")
                : L("party.capacity.guide", "The limit covers the Watcher, companions and sidekicks. Ranger animals such as Ishiza have a separate native slot."), helpStyle);

            DeadfireExpandedParty.Result gate = DeadfireExpandedParty.CheckChange(expandedPartyChoice);
            bool guiEnabled = GUI.enabled;
            if (expandedPartyPreview != null || expandedPartyRestorePreview)
            {
                string message = expandedPartyRestorePreview
                    ? L("party.capacity.review.restore", "Reload the pre-expansion checkpoint. Progress made after that save will be discarded.")
                    : expandedPartyPreview.Limit > expandedPartyPreview.BeforeLimit
                        ? L("party.capacity.review.expand", "Create a checkpoint, then allow {0} primary members. Your current roster stays in place.", expandedPartyPreview.Limit)
                        : L("party.capacity.review.default", "Set the limit to {0} primary members. Your current roster stays in place.", expandedPartyPreview.Limit);
                GUI.Label(new Rect(x, y + 97f, width, 51f), message, helpStyle);
                GUI.enabled = guiEnabled && !expandedPartyBusy;
                if (ToolkitButton(new Rect(x, y + 150f, 178f, 28f), L("party.capacity.confirm", "Confirm")))
                    ApplyExpandedPartyChoice();
                if (ToolkitButton(new Rect(x + 185f, y + 150f, 178f, 28f), L("party.capacity.cancel", "Cancel")))
                {
                    expandedPartyPreview = null;
                    expandedPartyRestorePreview = false;
                    expandedPartyStatus = null;
                }
            }
            else
            {
                GUI.enabled = guiEnabled && !expandedPartyBusy;
                if (ToolkitButton(new Rect(x, y + 99f, 38f, 27f), "−"))
                    expandedPartyChoice = Mathf.Max(DeadfireExpandedParty.NativeLimit, expandedPartyChoice - 1);
                GUI.Label(new Rect(x + 47f, y + 100f, 224f, 26f),
                    L("party.capacity.target", "Primary limit · {0}", expandedPartyChoice), bodyStyle);
                if (ToolkitButton(new Rect(x + 274f, y + 99f, 38f, 27f), "+"))
                    expandedPartyChoice = Mathf.Min(DeadfireExpandedParty.ExpandedLimit, expandedPartyChoice + 1);
                if (ToolkitButton(new Rect(x + 320f, y + 99f, 140f, 27f), L("party.capacity.stock", "Choose five")))
                    expandedPartyChoice = DeadfireExpandedParty.NativeLimit;

                gate = DeadfireExpandedParty.CheckChange(expandedPartyChoice);
                GUI.enabled = guiEnabled && !expandedPartyBusy && gate == DeadfireExpandedParty.Result.Ready && expandedPartyChoice != configured;
                if (ToolkitButton(new Rect(x, y + 130f, 216f, 28f), L("party.capacity.change", "Preview party limit")))
                {
                    DeadfireExpandedParty.Result result = DeadfireExpandedParty.CreatePreview(expandedPartyChoice, out expandedPartyPreview);
                    expandedPartyStatus = result == DeadfireExpandedParty.Result.Ready ? null : ExpandedPartyResult(result);
                }
                GUI.enabled = guiEnabled && !expandedPartyBusy;
                if (expandedPartyCheckpoint != null &&
                    ToolkitButton(new Rect(x + 224f, y + 130f, 236f, 28f), L("party.capacity.restore", "Restore checkpoint")))
                {
                    expandedPartyRestorePreview = true;
                    expandedPartyStatus = null;
                }
                if (gate != DeadfireExpandedParty.Result.Ready && !expandedPartyBusy)
                    GUI.Label(new Rect(x, y + 162f, width, 32f), ExpandedPartyResult(gate), helpStyle);
            }
            GUI.enabled = guiEnabled;
            GUI.Label(new Rect(x, y + 194f, width, 40f), expandedPartyStatus, helpStyle);
        }

        private void ApplyExpandedPartyChoice()
        {
            expandedPartyBusy = true;
            if (expandedPartyRestorePreview)
            {
                expandedPartyRestorePreview = false;
                expandedPartyStatus = L("party.capacity.restoring", "Restoring the pre-expansion checkpoint…");
                StartCoroutine(DeadfireTravel.Restore(expandedPartyCheckpoint, error =>
                {
                    expandedPartyBusy = false;
                    if (error == null)
                        expandedPartyCheckpoint = null;
                    expandedPartyStatus = error ?? L("party.capacity.restored", "Restored the pre-expansion checkpoint.");
                }));
                return;
            }

            var preview = expandedPartyPreview;
            expandedPartyPreview = null;
            expandedPartyStatus = L("party.capacity.applying", "Applying party capacity…");
            StartCoroutine(DeadfireExpandedParty.Apply(preview,
                L("party.capacity.checkpoint", "Reforged checkpoint before party expansion"), (result, checkpoint, error) =>
            {
                expandedPartyBusy = false;
                if (checkpoint != null)
                    expandedPartyCheckpoint = checkpoint;
                expandedPartyStatus = error ?? (result == DeadfireExpandedParty.Result.Ready
                    ? L("party.capacity.applied", "The primary limit is {0}. Open Deadfire's party manager to change the roster.", preview.Limit)
                    : ExpandedPartyResult(result));
            }));
        }

        private string ExpandedPartyResult(DeadfireExpandedParty.Result result)
        {
            switch (result)
            {
                case DeadfireExpandedParty.Result.Unavailable:
                    return L("party.capacity.unavailable", "The native party capacity controls are unavailable on this installation.");
                case DeadfireExpandedParty.Result.Unsafe:
                    return L("party.capacity.unsafe", "Use a loaded, stable session outside combat, travel, dialogue, and Trial of Iron.");
                case DeadfireExpandedParty.Result.Restricted:
                    return L("party.capacity.restricted", "Deadfire restricts this party through a challenge or a scripted roster.");
                case DeadfireExpandedParty.Result.RosterOpen:
                    return L("party.capacity.roster.open", "Finish or cancel the open native party roster first.");
                case DeadfireExpandedParty.Result.BenchFirst:
                    return L("party.capacity.bench.first", "Bench enough companions in Deadfire's party manager to reach the requested limit first.");
                case DeadfireExpandedParty.Result.InvalidLimit:
                    return L("party.capacity.invalid", "Choose a primary party limit from five through fourteen.");
                case DeadfireExpandedParty.Result.CheckpointFailed:
                    return L("party.capacity.checkpoint.failed", "Deadfire could not create the pre-change checkpoint.");
                default:
                    return L("party.capacity.changed", "The party, session, or scene changed. Preview again.");
            }
        }
    }
}
