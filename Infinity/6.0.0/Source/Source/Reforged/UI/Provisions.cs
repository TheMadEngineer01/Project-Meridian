using System;
using System.Collections.Generic;
using Game;
using Game.GameData;
using UnityConsole.Reforged.Deadfire;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        string provisions;
        void ReadProvisions(ShipConfiguration ship)
        {
            // Invoked only when the original Captain screen refreshes its ship snapshot.
            if (ship.CrewLayout == null || GameState.InCombat || ShipDuelManager.IsInCombatEncounter()) return;
            var crew = new HashSet<Guid>();
            foreach (var person in ship.CrewLayout.GetAllCrewMembers())
            {
                if (person == null || person.CrewObjectGuid == Guid.Empty || !crew.Add(person.CrewObjectGuid)) return;
            }
            var parts = new List<string> { "Crew assigned   " + crew.Count };
            foreach (var supply in new [] { ShipSupplyType.Ammunition, ShipSupplyType.Medicine, ShipSupplyType.Repair })
            {
                int count, limit;
                string reason;
                if (DeadfireShipCapacity.TryRead(supply, out count, out limit, out reason) && count >= 0 && limit >= count)
                    parts.Add(supply + "   " + count + "/" + limit + "   •   room for " + (limit - count));
                else parts.Add(supply + "   unavailable");
            }
            provisions = String.Join("\n", parts.ToArray());
        }
    }
}
