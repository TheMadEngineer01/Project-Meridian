using System;
using Game;
using UnityConsole.Reforged.Deadfire;
using DiscoveryRule = UnityConsole.Reforged.Deadfire.DeadfirePartyDiscovery.Feature;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private void DeskDiscovery()
        {
            DeskLine(L("detect.info", "Session only. Native pauses remain active. Detection never disarms a trap or unlocks a door. Suspicion and search range use profile settings."));
            DeskLine(DeadfirePartyDiscovery.Local ? "Local inspection and stash request available. Deadfire checks access when opening." :
                "Enter a safe local area for inspection or stash access.");
            DiscoveryOption(DiscoveryRule.Trap, L("detect.trap", "Pause when a trap is found"));
            DiscoveryOption(DiscoveryRule.Hidden, L("detect.hidden", "Pause on a hidden object other than a trap"));
            DiscoveryOption(DiscoveryRule.Pace, L("detect.pace", "Match the slowest party pace outside combat"));
            Row(L("detect.scan", "Inspect nearby locks and ownership"), () => notice = DeadfirePartyDiscovery.Nearby(),
                available: DeadfirePartyDiscovery.Local);
            bool canOpen = DeadfirePartyDiscovery.CanOpenStash();
            DeskLine(canOpen ? "Native stash available" : "Native stash blocked by the current game state");
            Row(L("detect.stash", "Open the native stash"), () =>
            {
                if (DeadfirePartyDiscovery.OpenStash()) Close();
                else notice = L("detect.blocked", "Deadfire cannot open the stash here.");
            }, available: canOpen);
        }

        private void DiscoveryOption(DiscoveryRule key, string label)
        {
            var state = DeadfirePartyDiscovery.State;
            bool active = (state & key) != 0;
            Row(label + " · " + (active ? L("party.rules.on", "On") : L("party.rules.off", "Off")), () =>
            {
                if (GameState.PlayerCharacter == null) return;
                var actor = GameState.PlayerCharacter;
                Guid session = actor.SessionID;
                AskDesk(label + " → " + (active ? L("party.rules.off", "Off") : L("party.rules.on", "On")), () =>
                {
                    if (ReferenceEquals(actor, GameState.PlayerCharacter) && actor != null &&
                        actor.SessionID == session && state == DeadfirePartyDiscovery.State)
                        DeadfirePartyDiscovery.Set(state ^ key);
                });
            }, available: DeadfirePartyDiscovery.Local && DeadfirePartyDiscovery.Available(key));
        }
    }
}
