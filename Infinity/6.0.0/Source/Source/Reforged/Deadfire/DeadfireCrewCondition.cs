using System;
using System.Linq;
using Game;
using UnityEngine;

namespace UnityConsole.Reforged.Deadfire
{
    internal static class DeadfireCrewCondition
    {
        internal sealed class Preview
        {
            internal Player Player;
            internal ShipConfiguration Ship;
            internal ShipCrewManager Crew;
            internal int SceneLoads, BeforeMorale, AfterMorale;
            internal CrewMember[] Members;
            internal bool IsMorale => Members == null;
            internal int Affected => Members?.Count(member => !member.Fed || !member.Watered || member.Hungry != 0 || member.Thirsty != 0) ?? 0;
        }

        internal sealed class CrewMember
        {
            internal readonly ShipCrewMember Native;
            internal readonly Guid Id;
            internal readonly int Hungry, Thirsty;
            internal readonly bool Fed, Watered;

            internal CrewMember(ShipCrewMember native)
            {
                Native = native;
                Id = native.GetUniqueID();
                Hungry = native.DaysWithoutFood;
                Thirsty = native.DaysWithoutDrink;
                Fed = native.HasHadFoodToday;
                Watered = native.HasHadDrinkToday;
            }

            internal bool Matches(bool supplied) =>
                Native.DaysWithoutFood == (supplied ? 0 : Hungry) &&
                Native.DaysWithoutDrink == (supplied ? 0 : Thirsty) &&
                Native.HasHadFoodToday == (supplied || Fed) &&
                Native.HasHadDrinkToday == (supplied || Watered);

            internal void Write(bool supplied)
            {
                Native.DaysWithoutFood = supplied ? 0 : Hungry;
                Native.DaysWithoutDrink = supplied ? 0 : Thirsty;
                Native.HasHadFoodToday = supplied || Fed;
                Native.HasHadDrinkToday = supplied || Watered;
            }
        }

        internal static bool TryReadMorale(out int morale, out string error)
        {
            morale = 0;
            if (!TryCapture(out Preview state, out error))
                return false;
            morale = state.BeforeMorale;
            return true;
        }

        internal static bool TryPreviewMorale(int delta, out Preview preview, out string error)
        {
            if (!TryCapture(out preview, out error))
                return false;
            preview.AfterMorale = (int)Math.Max(1L, Math.Min(100L, (long)preview.BeforeMorale + delta));
            return preview.AfterMorale != preview.BeforeMorale || Refuse("Crew morale is already at that limit.", out error);
        }

        internal static bool TryPreviewProvision(out Preview preview, out string error)
        {
            if (!TryCapture(out preview, out error))
                return false;
            preview.Members = ReadRoster(preview.Ship);
            if (preview.Members == null)
                return Refuse("Deadfire did not confirm a unique living crew roster.", out error);
            return preview.Affected != 0 || Refuse("The active crew already has food and drink.", out error);
        }

        internal static bool TryApply(Preview preview, out string error) => TrySet(preview, false, out error);
        internal static bool TryUndo(Preview preview, out string error) => TrySet(preview, true, out error);

        private static bool TryCapture(out Preview preview, out string error)
        {
            preview = null;
            if (!GameState.IsMainThread || DeadfireParty.ReadState() != DeadfirePartyState.Ready ||
                GameState.PlayerCharacter == null || GameState.InCombat || GameState.IsCutsceneOrConversationRunning() ||
                ShipDuelManager.IsInCombatEncounter())
                return Refuse("Manage crew provisions and morale outside encounters.", out error);
            ShipConfiguration ship = ShipManager.Instance?.GetActivePlayerShip();
            ShipCrewManager crew = ShipCrewManager.Instance;
            if (ship == null || !ship.IsPlayerShip || ship.CrewLayout == null || crew == null || !crew.HasCrewOnShip() ||
                crew.Morale < 1 || crew.Morale > 100)
                return Refuse("The active player ship has no available crew.", out error);
            preview = new Preview
            {
                Player = GameState.PlayerCharacter, Ship = ship, Crew = crew,
                SceneLoads = GameState.NumSceneLoads, BeforeMorale = crew.Morale
            };
            error = null;
            return true;
        }

        private static CrewMember[] ReadRoster(ShipConfiguration ship)
        {
            var members = ship.GetCrewMembers((ShipState)null)
                .Where(IsLivingCrew)
                .Select(member => new CrewMember(member)).OrderBy(member => member.Id).ToArray();
            if (members.Length == 0 || members.Any(member => member.Id == Guid.Empty || member.Hungry < 0 || member.Thirsty < 0) ||
                members.Select(member => member.Id).Distinct().Count() != members.Length)
                return null;
            return members;
        }

        private static bool IsLivingCrew(ShipCrewMember member)
        {
            if (member == null || member.Destroyed || member.Location == Item.ItemLocation.Destroyed)
                return false;
            GameObject actor = ShipCrewManager.Instance?.GetCrewMemberObject(member);
            Health health = actor == null ? null : actor.GetComponent<Health>();
            return health == null || !health.IsDead;
        }

        private static bool TrySet(Preview change, bool undo, out string error)
        {
            if (!TryCapture(out Preview current, out error))
                return false;
            if (!ReferenceEquals(change.Player, current.Player) || !ReferenceEquals(change.Ship, current.Ship) ||
                !ReferenceEquals(change.Crew, current.Crew) || change.SceneLoads != current.SceneLoads)
                return Refuse("The ship or crew changed. Review the current state.", out error);

            if (change.IsMorale)
            {
                int prior = undo ? change.AfterMorale : change.BeforeMorale;
                int target = undo ? change.BeforeMorale : change.AfterMorale;
                if (current.BeforeMorale != prior)
                    return Refuse("Crew morale changed. Review its current value.", out error);
                change.Crew.SetMorale(target);
                if (change.Crew.Morale == target)
                {
                    try { ShipCrewManager.OnShipMoraleChanged?.Trigger(); }
                    catch (Exception exception)
                    {
                        Debug.LogWarning("Reforged could not refresh the crew morale display: " + exception.GetType().Name);
                    }
                    return true;
                }
                change.Crew.SetMorale(prior);
                return Refuse("Deadfire did not confirm the morale change.", out error);
            }

            CrewMember[] roster = ReadRoster(change.Ship);
            if (roster == null || roster.Length != change.Members.Length)
                return Refuse("The active crew roster changed.", out error);
            for (int index = 0; index < roster.Length; index++)
            {
                if (!ReferenceEquals(roster[index].Native, change.Members[index].Native) || !change.Members[index].Matches(undo))
                    return Refuse("The crew or its provision status changed. Review the current state.", out error);
            }
            try
            {
                foreach (CrewMember member in change.Members)
                    member.Write(!undo);
                if (change.Members.All(member => member.Matches(!undo)))
                    return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Reforged could not update crew provisions: " + exception.GetType().Name);
            }
            foreach (CrewMember member in change.Members)
                member.Write(undo);
            return Refuse("Deadfire did not confirm the provision change.", out error);
        }

        private static bool Refuse(string message, out string error)
        {
            error = message;
            return false;
        }
    }
}
