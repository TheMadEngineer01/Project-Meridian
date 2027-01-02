using System;
using System.Collections.Generic;
using Game;
using Game.GameData;
using UnityEngine;
using UnityEngine.SceneManagement;
using GameDateTime = Game.GameDateTime;

namespace UnityConsole.Reforged.Deadfire
{
    internal sealed class DeadfireCrewHealMember
    {
        internal DeadfireCrewHealMember(Guid crewId, string name, IReadOnlyList<string> injuryNames)
        {
            CrewId = crewId;
            Name = name;
            InjuryNames = injuryNames;
        }

        internal Guid CrewId { get; }
        internal string Name { get; }
        internal int InjuryCount => InjuryNames.Count;
        internal IReadOnlyList<string> InjuryNames { get; }
    }

    internal sealed class DeadfireCrewHealPreview
    {
        internal DeadfireCrewHealPreview(DeadfireCrewHealth.Snapshot state,
            IReadOnlyList<DeadfireCrewHealMember> members, int injuryCount, long revision)
        {
            State = state;
            Members = members;
            InjuryCount = injuryCount;
            Revision = revision;
        }

        internal int InjuredCrewCount => Members.Count;
        internal int InjuryCount { get; }
        internal IReadOnlyList<DeadfireCrewHealMember> Members { get; }
        internal DeadfireCrewHealth.Snapshot State { get; }
        internal long Revision { get; }
    }

    internal sealed class DeadfireCrewHealUndo
    {
        internal DeadfireCrewHealUndo(DeadfireCrewHealth.Snapshot state, long revision)
        {
            State = state;
            Revision = revision;
        }

        internal DeadfireCrewHealth.Snapshot State { get; }
        internal long Revision { get; }
    }

    internal static class DeadfireCrewHealth
    {
        private static long revision;
        private static bool changing;

        // Call on the Unity main thread after the loader admits the pinned Deadfire build.
        internal static bool TryPreview(out DeadfireCrewHealPreview preview, out string error)
        {
            preview = null;
            if (!TryCapture(out Snapshot state, out error))
                return false;

            var rows = new List<DeadfireCrewHealMember>();
            int injuryCount = 0;
            foreach (CrewState crew in state.Roster.Values)
            {
                if (crew.Injuries.Length == 0)
                    continue;

                string name = crew.Member.GetName(crew.Member.GetGender());
                if (string.IsNullOrWhiteSpace(name))
                    name = "Crew member";
                var injuries = new List<string>(crew.Injuries.Length);
                foreach (InjuryState injury in crew.Injuries)
                {
                    string label = injury.Recovery.Injury.GetDisplayName();
                    injuries.Add(string.IsNullOrWhiteSpace(label) ? "Severe injury" : label);
                }
                rows.Add(new DeadfireCrewHealMember(crew.Key, name, injuries.AsReadOnly()));
                injuryCount += crew.Injuries.Length;
            }
            rows.Sort((left, right) =>
            {
                int order = string.Compare(left.Name, right.Name, StringComparison.CurrentCulture);
                return order != 0 ? order : left.CrewId.CompareTo(right.CrewId);
            });
            preview = new DeadfireCrewHealPreview(state, rows.AsReadOnly(), injuryCount, revision);
            return true;
        }

        internal static bool TryApply(DeadfireCrewHealPreview preview, out DeadfireCrewHealUndo undo, out string error)
        {
            undo = null;
            if (preview == null || preview.Revision != revision)
                return Refuse("Preview the current crew injuries again.", out error);
            if (preview.InjuryCount == 0)
                return Refuse("No living crew members have injuries to heal.", out error);
            if (!TryChange(preview.State, false, out error))
                return false;
            undo = new DeadfireCrewHealUndo(preview.State, ++revision);
            return true;
        }

        internal static bool TryUndo(DeadfireCrewHealUndo undo, out string error)
        {
            if (undo == null || undo.Revision != revision)
                return Refuse("This crew heal can no longer be undone.", out error);
            if (!TryChange(undo.State, true, out error))
                return false;
            revision++;
            return true;
        }

        private static bool TryChange(Snapshot original, bool undo, out string error)
        {
            if (!TryCapture(out Snapshot current, out error))
                return false;
            if (!original.Matches(current, undo))
                return Refuse(undo
                    ? "The crew or recovery period has changed. The heal can no longer be undone."
                    : "The crew or injuries have changed. Preview the current injuries again.", out error);

            var touched = new List<CrewState>();
            changing = true;
            try
            {
                foreach (CrewState crew in original.Roster.Values)
                {
                    if (crew.Injuries.Length == 0)
                        continue;
                    if (!crew.MatchesLive(current.InjuryManager, undo))
                        throw new InvalidOperationException("The crew injury record changed during the operation.");
                    touched.Add(crew);
                    SetInjuries(current.InjuryManager, crew, undo);
                }

                if (!TryCaptureCore(out Snapshot after, out _) || !original.Matches(after, !undo))
                    throw new InvalidOperationException("Deadfire did not retain the expected crew injury state.");

                error = null;
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Unity Console Reforged crew healing failed: " + exception.GetType().Name);
                RollBack(original, touched, undo);
                return Refuse(TryCaptureCore(out Snapshot after, out _) && original.Matches(after, undo)
                    ? "Deadfire did not complete the change. The previous injury state was restored."
                    : "The crew change could not be verified. Check the current crew injuries before retrying.", out error);
            }
            finally
            {
                changing = false;
            }
        }

        internal static void SetInjuries(SevereInjuryManager manager, CrewState crew, bool restore)
        {
            if (!restore)
            {
                // This native operation clears the injury list and refreshes the crew without advancing time.
                manager.RemoveAllInjuries(crew.Key);
                return;
            }

            // Reuse the original rows so all recovery values and the native record identity survive Undo.
            foreach (InjuryState injury in crew.Injuries)
                crew.Record.Injuries.Add(injury.Recovery);
            SevereInjuryManager.OnCharacterInjured.Trigger(crew.Key);
        }

        private static void RollBack(Snapshot original, List<CrewState> touched, bool undo)
        {
            for (int index = touched.Count - 1; index >= 0; index--)
            {
                CrewState crew = touched[index];
                try
                {
                    if (TryCaptureCore(out Snapshot live, out _) && original.SameSession(live) &&
                        live.Roster.TryGetValue(crew.Member.GetUniqueID(), out CrewState current) &&
                        crew.SameIdentity(current) && crew.MatchesLive(live.InjuryManager, !undo))
                        SetInjuries(live.InjuryManager, crew, !undo);
                }
                catch (Exception exception)
                {
                    Debug.LogWarning("Unity Console Reforged crew recovery failed: " + exception.GetType().Name);
                }
            }
        }

        private static bool TryCapture(out Snapshot state, out string error)
        {
            state = null;
            if (changing)
                return Refuse("A crew healing operation is already in progress.", out error);
            return TryCaptureCore(out state, out error);
        }

        private static bool TryCaptureCore(out Snapshot state, out string error)
        {
            state = null;
            if (!GameState.IsMainThread || DeadfireParty.ReadState() != DeadfirePartyState.Ready)
                return Refuse("Crew healing requires a loaded game and a player ship.", out error);
            if (GameState.InCombat || ShipDuelManager.IsInCombatEncounter())
                return Refuse("Crew healing is unavailable during combat.", out error);

            GameState game = GameState.Instance;
            ShipManager ships = ShipManager.Instance;
            ShipCrewManager crewManager = ShipCrewManager.Instance;
            SevereInjuryManager injuries = SevereInjuryManager.Instance;
            WorldTime clock = WorldTime.Instance;
            Player player = GameState.PlayerCharacter;
            PlayerInventory inventory = player == null ? null : player.Inventory;
            ShipConfiguration active = ships == null ? null : ships.GetActivePlayerShip();
            if (game == null || crewManager == null || injuries == null || injuries.InjuredCharacters == null ||
                clock == null || inventory == null || active == null || !active.IsPlayerShip)
                return Refuse("The player ship and crew are unavailable.", out error);
            if (!game.IsAtSea && crewManager.DockedState != ShipDockedState.AtCity &&
                crewManager.DockedState != ShipDockedState.AtLanding)
                return Refuse("Crew healing is available while sailing or docked.", out error);

            var roster = new Dictionary<Guid, CrewState>();
            var keys = new HashSet<Guid>();
            Guid playerObjectId = InstanceID.GetObjectID(player.gameObject);
            foreach (ShipConfiguration ship in ships.GetPlayerShips())
            {
                if (ship?.CrewLayout == null || !ship.IsPlayerShip)
                    continue;
                foreach (ShipCrewMember member in ship.CrewLayout.GetAllCrewMembers())
                {
                    if (!TryAddMember(member, ship.CrewLayout, crewManager, injuries, playerObjectId, roster, keys))
                        return Refuse("The game returned an inconsistent crew injury roster.", out error);
                }
            }

            // The property lazily creates an inventory; a read-only preview only inspects one already present.
            ShipCrewInventory unassigned = inventory.GetComponent<ShipCrewInventory>();
            if (unassigned != null)
            {
                foreach (Item item in unassigned)
                {
                    if (item is ShipCrewMember member &&
                        !TryAddMember(member, unassigned, crewManager, injuries, playerObjectId, roster, keys))
                        return Refuse("The game returned an inconsistent crew injury roster.", out error);
                }
            }

            GameDateTime nextDawn = clock.CurrentTime.GetTimeOfNextHour(WorldTimeSettings.GetHourOfKeyTime(KeyTimeOfDay.Dawn));
            state = new Snapshot(game, player, active, injuries, SceneManager.GetActiveScene().handle,
                GameState.LoadedFileName, nextDawn, roster);
            error = null;
            return true;
        }

        internal static bool TryAddMember(ShipCrewMember member, object rosterOwner, ShipCrewManager crewManager,
            SevereInjuryManager injuries, Guid playerObjectId, Dictionary<Guid, CrewState> roster, HashSet<Guid> keys)
        {
            if (member == null || member.Destroyed || member.Location == Item.ItemLocation.Destroyed)
                return true;

            GameObject actor = crewManager.GetCrewMemberObject(member);
            Health health = actor == null ? null : actor.GetComponent<Health>();
            if (health != null && health.IsDead)
                return true;

            Guid id = member.GetUniqueID();
            Guid key = InstanceID.GetObjectID(member.CrewObjectGuid);
            if (key != Guid.Empty && key == playerObjectId)
                return true;
            if (id == Guid.Empty || roster.ContainsKey(id) || (key != Guid.Empty && !keys.Add(key)))
                return false;

            InjuredCharacter record = null;
            if (key != Guid.Empty && injuries.InjuredCharacters.TryGetValue(key, out record) &&
                (record == null || record.Character != key || record.Injuries == null))
                return false;
            var entries = new InjuryState[record?.Injuries.Count ?? 0];
            for (int index = 0; index < entries.Length; index++)
            {
                SevereInjuryRecovery injury = record.Injuries[index];
                if (injury == null || Onyx.DataObject.IsNullOrEmpty(injury.Injury))
                    return false;
                entries[index] = new InjuryState(injury);
            }
            roster.Add(id, new CrewState(member, rosterOwner, key, record, entries));
            return true;
        }

        private static bool Refuse(string message, out string error)
        {
            error = message;
            return false;
        }

        internal sealed class Snapshot
        {
            private readonly GameState game;
            private readonly Player player;
            private readonly ShipConfiguration ship;
            private readonly Dictionary<Guid, InjuredCharacter> injuryRecords;
            private readonly int scene;
            private readonly string loadedFile;
            private readonly GameDateTime nextDawn;

            internal Snapshot(GameState game, Player player, ShipConfiguration ship, SevereInjuryManager manager,
                int scene, string loadedFile, GameDateTime nextDawn, Dictionary<Guid, CrewState> roster)
            {
                this.game = game;
                this.player = player;
                this.ship = ship;
                InjuryManager = manager;
                injuryRecords = manager.InjuredCharacters;
                this.scene = scene;
                this.loadedFile = loadedFile;
                this.nextDawn = nextDawn;
                Roster = roster;
            }

            internal SevereInjuryManager InjuryManager { get; }
            internal Dictionary<Guid, CrewState> Roster { get; }

            internal bool SameSession(Snapshot current)
            {
                return ReferenceEquals(game, current.game) && ReferenceEquals(player, current.player) &&
                    ReferenceEquals(ship, current.ship) && ReferenceEquals(InjuryManager, current.InjuryManager) &&
                    ReferenceEquals(injuryRecords, current.injuryRecords) && scene == current.scene &&
                    loadedFile == current.loadedFile && nextDawn == current.nextDawn;
            }

            internal bool Matches(Snapshot current, bool healed)
            {
                if (!SameSession(current) || Roster.Count != current.Roster.Count)
                    return false;
                foreach (KeyValuePair<Guid, CrewState> entry in Roster)
                {
                    CrewState crew = entry.Value;
                    if (!current.Roster.TryGetValue(entry.Key, out CrewState other) ||
                        !crew.SameIdentity(other) || !crew.MatchesLive(current.InjuryManager, healed))
                        return false;
                }
                return true;
            }
        }

        internal sealed class CrewState
        {
            private readonly object rosterOwner;
            private readonly IItemContainer inventory;
            private readonly ShipCrewJobType job;
            private readonly Item.ItemLocation location;
            private readonly SevereInjuryRecoveryState recovery;

            internal CrewState(ShipCrewMember member, object rosterOwner, Guid key, InjuredCharacter record,
                InjuryState[] injuries)
            {
                Member = member;
                this.rosterOwner = rosterOwner;
                inventory = member.StoredInventory;
                job = member.AssignedJob;
                location = member.Location;
                Key = key;
                Record = record;
                recovery = record?.RecoveryState ?? default;
                Injuries = injuries;
            }

            internal ShipCrewMember Member { get; }
            internal Guid Key { get; }
            internal InjuredCharacter Record { get; }
            internal InjuryState[] Injuries { get; }

            internal bool SameIdentity(CrewState current)
            {
                return ReferenceEquals(Member, current.Member) && Key == current.Key &&
                    ReferenceEquals(rosterOwner, current.rosterOwner) && ReferenceEquals(inventory, current.inventory) &&
                    job == current.job && location == current.location && ReferenceEquals(Record, current.Record) &&
                    recovery == current.recovery;
            }

            internal bool MatchesLive(SevereInjuryManager manager, bool healed)
            {
                if (Member.Destroyed || Member.AssignedJob != job || Member.Location != location ||
                    !ReferenceEquals(Member.StoredInventory, inventory) || InstanceID.GetObjectID(Member.CrewObjectGuid) != Key)
                    return false;
                if (Key == Guid.Empty)
                    return Record == null && Injuries.Length == 0;
                bool exists = manager.InjuredCharacters.TryGetValue(Key, out InjuredCharacter live);
                if (Record == null)
                    return !exists;
                if (!ReferenceEquals(live, Record) || live.Character != Key || live.RecoveryState != recovery ||
                    live.Injuries == null || live.Injuries.Count != (healed ? 0 : Injuries.Length))
                    return false;
                for (int index = 0; index < Injuries.Length; index++)
                {
                    InjuryState injury = Injuries[index];
                    if (!injury.HasOriginalValues() || (!healed && !ReferenceEquals(live.Injuries[index], injury.Recovery)))
                        return false;
                }
                return true;
            }
        }

        internal readonly struct InjuryState
        {
            private readonly AfflictionGameData injury;
            private readonly float remaining;
            private readonly float maximum;
            private readonly int obsoleteRemaining;
            private readonly int obsoleteMaximum;

            internal InjuryState(SevereInjuryRecovery recovery)
            {
                Recovery = recovery;
                injury = recovery.Injury;
                remaining = recovery.RecoveryDaysRemaining;
                maximum = recovery.RecoveryDaysMaximum;
                obsoleteRemaining = recovery.ObsoleteRecoveryDaysRemaining;
                obsoleteMaximum = recovery.ObsoleteRecoveryDaysMaximum;
            }

            internal SevereInjuryRecovery Recovery { get; }

            internal bool HasOriginalValues()
            {
                return ReferenceEquals(injury, Recovery.Injury) && remaining.Equals(Recovery.RecoveryDaysRemaining) &&
                    maximum.Equals(Recovery.RecoveryDaysMaximum) &&
                    obsoleteRemaining == Recovery.ObsoleteRecoveryDaysRemaining &&
                    obsoleteMaximum == Recovery.ObsoleteRecoveryDaysMaximum;
            }
        }
    }
}
