using System;
using System.Collections;
using System.Collections.Generic;
using Game;
using Game.GameData;

namespace UnityConsole.Reforged.Deadfire
{
    internal sealed class DeadfireCrewTrainingRow
    {
        internal Guid Id { get; }
        internal string Name { get; }
        internal ShipCrewJobType Job { get; }
        internal int Tales { get; }
        internal int Rank { get; }
        internal bool CanTrain { get; }

        internal DeadfireCrewTrainingRow(Guid id, string name, ShipCrewJobType job, int tales, int rank, bool canTrain)
        {
            Id = id;
            Name = string.IsNullOrWhiteSpace(name) ? "Sailor" : name;
            Job = job;
            Tales = tales;
            Rank = rank;
            CanTrain = canTrain;
        }
    }

    internal static class DeadfireCrewTraining
    {
        internal sealed class Preview
        {
            internal readonly State Before;
            internal readonly State After;
            internal int CurrentTales => Before.Tales;
            internal int ProposedTales => After.Tales;
            internal int CurrentRank => Before.Rank;
            internal int ProposedRank => After.Rank;

            internal Preview(State before, State after)
            {
                Before = before;
                After = after;
            }
        }

        internal sealed class MaximumPreview
        {
            internal readonly State[] Before, After;
            internal readonly bool WholeCrew;
            internal int Sailors => Before.Length;
            internal int MaximumRank { get; }
            internal int TalesThreshold { get; }

            internal MaximumPreview(State[] before, State[] after, bool wholeCrew, int rank, int tales)
            {
                Before = before;
                After = after;
                WholeCrew = wholeCrew;
                MaximumRank = rank;
                TalesThreshold = tales;
            }
        }

        internal sealed class ExperiencePreview
        {
            internal State Original;
            internal int Current, Proposed;
        }

        internal const string ExperienceCheckpoint = "Reforged checkpoint before crew experience";

        internal sealed class State
        {
            internal readonly ShipConfiguration Ship;
            internal readonly ShipCrewMember Member;
            internal readonly Player Player;
            internal readonly int SceneLoads, Tales, Learned;
            internal readonly ShipCrewJobType Job;
            internal readonly ShipCrewTraitGameData[] Traits;
            private readonly IItemContainer inventory;
            private readonly Item.ItemLocation location;
            internal int Rank => Traits[(int)Job].Rank;

            internal State(ShipConfiguration ship, ShipCrewMember member)
            {
                Ship = ship;
                Member = member;
                Player = GameState.PlayerCharacter;
                SceneLoads = GameState.NumSceneLoads;
                Job = member.AssignedJob;
                Tales = member.SailorTales;
                Learned = member.JobTraitLearnedCount;
                Traits = (ShipCrewTraitGameData[])member.JobTraits.Clone();
                inventory = member.StoredInventory;
                location = member.Location;
            }

            internal State(State original, int tales, int additionalRanks)
            {
                Ship = original.Ship;
                Member = original.Member;
                Player = original.Player;
                SceneLoads = original.SceneLoads;
                Job = original.Job;
                Tales = tales;
                Learned = original.Learned + additionalRanks;
                Traits = (ShipCrewTraitGameData[])original.Traits.Clone();
                Traits[(int)Job] = ShipCrewTraitGameData.GetRankByIndex(original.Rank + additionalRanks);
                inventory = original.inventory;
                location = original.location;
            }

            internal State(State original, int tales, int rank, ShipCrewTraitGameData trait)
                : this(original, tales, 0)
            {
                Learned = Math.Max(original.Learned, rank);
                for (int index = (int)ShipCrewJobType.Boatswain; index <= (int)ShipCrewJobType.Surgeon; index++)
                {
                    if (Traits[index].Rank < rank)
                        Traits[index] = trait;
                }
            }

            internal State(State original, int tales, int learned, ShipCrewTraitGameData[] traits)
                : this(original, tales, 0)
            {
                Learned = learned;
                Traits = traits;
            }

            internal bool Matches(ShipConfiguration ship, ShipCrewMember member)
            {
                if (!ReferenceEquals(Ship, ship) || !ReferenceEquals(Member, member) ||
                    !ReferenceEquals(Player, GameState.PlayerCharacter) || SceneLoads != GameState.NumSceneLoads ||
                    !ReferenceEquals(inventory, member.StoredInventory) || location != member.Location ||
                    member.AssignedJob != Job || member.SailorTales != Tales || member.JobTraitLearnedCount != Learned ||
                    member.JobTraits == null || member.JobTraits.Length != Traits.Length)
                    return false;
                for (int index = 0; index < Traits.Length; index++)
                {
                    if (!ReferenceEquals(member.JobTraits[index], Traits[index]))
                        return false;
                }
                return true;
            }

            internal void Restore()
            {
                Member.SailorTales = Tales;
                Member.JobTraitLearnedCount = Learned;
                Member.JobTraits = (ShipCrewTraitGameData[])Traits.Clone();
            }
        }

        internal static IReadOnlyList<DeadfireCrewTrainingRow> Read(out string error)
        {
            if (!TryGetShip(out ShipConfiguration ship, out error))
                return Array.Empty<DeadfireCrewTrainingRow>();

            var rows = new List<DeadfireCrewTrainingRow>();
            if (!TryReadRoster(ship, out Dictionary<Guid, ShipCrewMember> roster, out error))
                return Array.Empty<DeadfireCrewTrainingRow>();

            foreach (ShipCrewMember sailor in roster.Values)
            {
                if (!CanRead(sailor))
                    continue;
                int rank = sailor.JobTraits[(int)sailor.AssignedJob].Rank;
                rows.Add(new DeadfireCrewTrainingRow(sailor.GetUniqueID(), sailor.GetName(sailor.GetGender()),
                    sailor.AssignedJob, sailor.SailorTales, rank, RemainingRanks(sailor.AssignedJob, rank, sailor.JobTraitLearnedCount) > 0));
            }
            rows.Sort((first, second) =>
            {
                int byName = string.Compare(first.Name, second.Name, StringComparison.CurrentCulture);
                return byName == 0 ? first.Id.CompareTo(second.Id) : byName;
            });
            return rows;
        }

        internal static bool TryPreviewMaximum(Guid? sailorId, out MaximumPreview preview, out string error)
        {
            preview = null;
            if (!TryGetShip(out ShipConfiguration ship, out error) ||
                !TryReadRoster(ship, out Dictionary<Guid, ShipCrewMember> roster, out error))
                return false;
            if (sailorId.HasValue && !roster.ContainsKey(sailorId.Value))
                return Refuse("The selected sailor is no longer on your roster.", out error);
            if (roster.Count == 0)
                return Refuse("Recruit a sailor before training your crew.", out error);

            ShipCrewLevelUpThreshold[] thresholds = GlobalShipSettingsGameData.Instance.CrewTraitUnlockRequirements;
            int rank = thresholds.Length - 1;
            int tales = thresholds[rank].SailorTales;
            ShipCrewTraitGameData trait = ShipCrewTraitGameData.GetRankByIndex(rank);
            var before = new List<State>();
            var after = new List<State>();
            bool changed = false;
            foreach (KeyValuePair<Guid, ShipCrewMember> sailor in roster)
            {
                if (sailorId.HasValue && sailor.Key != sailorId.Value)
                    continue;
                State initial = new State(ship, sailor.Value);
                State maximum = new State(initial, Math.Max(initial.Tales, tales), rank, trait);
                before.Add(initial);
                after.Add(maximum);
                changed |= !maximum.Matches(ship, sailor.Value);
            }
            if (!changed)
                return Refuse("The selected crew already has maximum training.", out error);

            preview = new MaximumPreview(before.ToArray(), after.ToArray(), !sailorId.HasValue, rank, tales);
            return true;
        }

        internal static bool TryApplyMaximum(MaximumPreview preview, out string error) =>
            TryChangeRoster(preview.Before, preview.After, preview.WholeCrew, out error);

        internal static bool TryUndoMaximum(MaximumPreview preview, out string error) =>
            TryChangeRoster(preview.After, preview.Before, preview.WholeCrew, out error);

        internal static bool TryPreview(Guid sailorId, bool toCap, out Preview preview, out string error)
        {
            preview = null;
            if (!TryGetSailor(sailorId, out ShipConfiguration ship, out ShipCrewMember member, out error))
                return false;
            State before = new State(ship, member);
            int remaining = RemainingRanks(before.Job, before.Rank, before.Learned);
            if (remaining <= 0)
                return Refuse("This sailor cannot gain another rank in the assigned job.", out error);

            GlobalShipSettingsGameData settings = GlobalShipSettingsGameData.Instance;
            int targetUnlocks = before.Learned + (toCap ? remaining : 1);
            int tales = Math.Max(before.Tales, settings.CrewTraitUnlockRequirements[targetUnlocks].SailorTales);
            int unlocked = settings.GetCrewTraitLevel(tales);
            int ranks = Math.Min(remaining, unlocked - before.Learned);
            if (ranks <= 0)
                return Refuse("Deadfire did not return a training rank for this sailor.", out error);

            preview = new Preview(before, new State(before, tales, ranks));
            return true;
        }

        internal static bool TryApply(Preview preview, out string error) =>
            TryChange(preview.Before, preview.After, "The sailor's progression changed. Preview training again.", out error);

        internal static bool TryUndo(Preview preview, out string error) =>
            TryChange(preview.After, preview.Before, "The sailor's progression changed. Check their current ranks before training again.", out error);

        internal static bool TryPreviewTales(Guid sailorId, int addition, out Preview preview, out string error)
        {
            preview = null;
            if (!TryGetSailor(sailorId, out ShipConfiguration ship, out ShipCrewMember member, out error))
                return false;
            State before = new State(ship, member);
            if (before.Tales < 0 || addition < 1 || (long)before.Tales + addition > int.MaxValue)
                return Refuse("That Sailor Tales adjustment exceeds the game’s range.", out error);
            int tales = before.Tales + addition;
            int unlocked = GlobalShipSettingsGameData.Instance.GetCrewTraitLevel(tales);
            int gained = Math.Max(0, Math.Min(RemainingRanks(before.Job, before.Rank, before.Learned), unlocked - before.Learned));
            preview = new Preview(before, new State(before, tales, gained));
            return true;
        }

        internal static bool TryPreviewReset(Guid sailorId, out Preview preview, out string error)
        {
            preview = null;
            if (!TryGetSailor(sailorId, out ShipConfiguration ship, out ShipCrewMember member, out error))
                return false;
            State before = new State(ship, member);
            ShipCrewTraitGameData starter = ShipCrewTraitGameData.GetRankByIndex(0);
            ShipCrewJobTraitStructure[] defaults = member.CrewMemberData?.DefaultTraits;
            if (starter == null || defaults == null)
                return Refuse("Deadfire did not provide the sailor’s original training.", out error);
            var traits = new ShipCrewTraitGameData[before.Traits.Length];
            for (int index = 0; index < traits.Length; index++)
                traits[index] = starter;
            int learned = 0;
            foreach (ShipCrewJobTraitStructure entry in defaults)
            {
                if (entry == null || entry.CrewTrait == null || (int)entry.JobType < 0 ||
                    (int)entry.JobType >= traits.Length || entry.CrewTrait.Rank < 0)
                    return Refuse("Deadfire returned an invalid starting crew trait.", out error);
                traits[(int)entry.JobType] = entry.CrewTrait;
                learned += entry.CrewTrait.Rank;
            }
            GlobalShipSettingsGameData settings = GlobalShipSettingsGameData.Instance;
            if (learned >= settings.CrewTraitUnlockRequirements.Length)
                return Refuse("Deadfire returned an invalid starting crew rank.", out error);
            int tales = learned == 0 ? 0 : settings.GetSailorTalesForTraitLevel(learned);
            State after = new State(before, tales, learned, traits);
            if (after.Matches(ship, member))
                return Refuse("This sailor already has their original training.", out error);
            preview = new Preview(before, after);
            return true;
        }

        internal static bool TryPreviewExperience(Guid sailorId, int amount, out ExperiencePreview preview, out string error)
        {
            preview = null;
            if (GameState.Option.TrialOfIron || DeadfireTravel.IsBusy)
                return Refuse("Crew experience editing needs a checkpoint outside Trial of Iron.", out error);
            if (!TryGetSailor(sailorId, out ShipConfiguration ship, out ShipCrewMember member, out error))
                return false;
            if (amount < 1 || member.Experience < 0 || (long)member.Experience + amount > int.MaxValue)
                return Refuse("That experience change exceeds the game’s range.", out error);
            UnityEngine.GameObject actor = ShipCrewManager.Instance?.GetCrewMemberObject(member);
            CharacterStats stats = actor == null ? null : actor.GetComponent<CharacterStats>();
            if (stats != null && (stats.Experience < 0 || (long)stats.Experience + amount > int.MaxValue))
                return Refuse("The sailor’s native actor cannot accept that experience amount.", out error);
            preview = new ExperiencePreview
            {
                Original = new State(ship, member), Current = member.Experience, Proposed = member.Experience + amount
            };
            return true;
        }

        internal static IEnumerator GrantExperience(ExperiencePreview change, Action<string> complete)
        {
            if (!CanGrantExperience(change, out string error))
            {
                complete(error);
                yield break;
            }
            DeadfireTravelCheckpoint checkpoint = null;
            yield return DeadfireTravel.CreateCheckpoint(ExperienceCheckpoint, (saved, failure) =>
            {
                checkpoint = saved;
                error = failure;
            });
            if (checkpoint == null)
            {
                complete(error ?? "Deadfire could not write a checkpoint.");
                yield break;
            }
            if (!CanGrantExperience(change, out error))
            {
                complete(error);
                yield break;
            }
            string result;
            try
            {
                change.Original.Member.AddExperience(change.Proposed - change.Current);
                result = change.Original.Member.Experience == change.Proposed
                    ? $"Crew experience is now {change.Proposed:N0}. The earlier state is in the checkpoint." :
                    "Deadfire did not confirm the experience change. The earlier state is in the checkpoint.";
            }
            catch (Exception exception)
            {
                UnityEngine.Debug.LogWarning("Reforged could not grant crew experience: " + exception.GetType().Name);
                result = "Crew experience did not update completely. The earlier state is in the checkpoint.";
            }
            complete(result);
        }

        private static bool CanGrantExperience(ExperiencePreview change, out string error)
        {
            if (!TryPreviewExperience(change.Original.Member.GetUniqueID(), change.Proposed - change.Current,
                out ExperiencePreview current, out error))
                return false;
            if (current.Current != change.Current || !change.Original.Matches(current.Original.Ship, current.Original.Member))
                return Refuse("The sailor’s experience or assignment changed. Review the current value.", out error);
            return true;
        }

        private static bool TryChange(State expected, State target, string stale, out string error)
        {
            if (!TryGetSailor(expected.Member.GetUniqueID(), out ShipConfiguration ship, out ShipCrewMember member, out error))
                return false;
            if (!expected.Matches(ship, member))
                return Refuse(stale, out error);

            // Write the same three values as native promotion. This keeps rank preview read-only and
            // allows undo to restore the learned traits without firing one-off combat/tutorial scripts.
            target.Restore();
            if (target.Matches(ship, member))
                return true;
            expected.Restore();
            return Refuse("Deadfire did not confirm the crew training change.", out error);
        }

        private static bool TryChangeRoster(State[] expected, State[] target, bool wholeCrew, out string error)
        {
            if (!TryGetShip(out ShipConfiguration ship, out error) ||
                !TryReadRoster(ship, out Dictionary<Guid, ShipCrewMember> roster, out error))
                return false;
            if ((wholeCrew && roster.Count != expected.Length) || !MatchesRoster(expected, ship, roster))
                return Refuse("The crew or their training changed. Review the current roster.", out error);

            foreach (State sailor in target)
                sailor.Restore();
            if (MatchesRoster(target, ship, roster))
                return true;

            foreach (State sailor in expected)
                sailor.Restore();
            return Refuse("Deadfire did not confirm maximum training for the full selection.", out error);
        }

        private static bool MatchesRoster(State[] states, ShipConfiguration ship, Dictionary<Guid, ShipCrewMember> roster)
        {
            foreach (State state in states)
            {
                if (!roster.TryGetValue(state.Member.GetUniqueID(), out ShipCrewMember member) || !state.Matches(ship, member))
                    return false;
            }
            return true;
        }

        private static int RemainingRanks(ShipCrewJobType job, int rank, int learned)
        {
            if (job < ShipCrewJobType.Boatswain || job > ShipCrewJobType.Surgeon || learned < 0)
                return 0;
            int maximum = GlobalShipSettingsGameData.Instance.GetMaxTraitLevel(job);
            return Math.Max(0, Math.Min(maximum - rank, maximum - learned));
        }

        private static bool TryGetSailor(Guid sailorId, out ShipConfiguration ship, out ShipCrewMember member, out string error)
        {
            member = null;
            if (!TryGetShip(out ship, out error))
                return false;
            if (!TryReadRoster(ship, out Dictionary<Guid, ShipCrewMember> roster, out error))
                return false;
            return roster.TryGetValue(sailorId, out member) || Refuse("Choose a sailor on your roster.", out error);
        }

        private static bool TryReadRoster(ShipConfiguration active, out Dictionary<Guid, ShipCrewMember> roster, out string error)
        {
            roster = new Dictionary<Guid, ShipCrewMember>();
            ShipManager ships = ShipManager.Instance;
            foreach (ShipConfiguration ship in ships.GetPlayerShips())
            {
                if (ship?.CrewLayout == null || !ship.IsPlayerShip)
                    continue;
                foreach (ShipCrewMember sailor in ship.CrewLayout.GetAllCrewMembers())
                {
                    if (!TryInclude(sailor, roster))
                        return Refuse("Deadfire returned a duplicate sailor identity.", out error);
                }
            }
            foreach (ShipCrewMember sailor in active.CrewLayout.GetAllCrewMembers())
            {
                if (!TryInclude(sailor, roster))
                    return Refuse("Deadfire returned a duplicate sailor identity.", out error);
            }
            ShipCrewInventory unassigned = GameState.PlayerCharacter.Inventory?.GetComponent<ShipCrewInventory>();
            if (unassigned != null)
            {
                foreach (Item item in unassigned)
                {
                    if (item is ShipCrewMember sailor && !TryInclude(sailor, roster))
                        return Refuse("Deadfire returned a duplicate sailor identity.", out error);
                }
            }
            error = null;
            return true;
        }

        private static bool TryInclude(ShipCrewMember sailor, Dictionary<Guid, ShipCrewMember> roster)
        {
            if (!CanRead(sailor) || sailor.AssignedJob == ShipCrewJobType.Captain)
                return true;
            Guid id = sailor.GetUniqueID();
            if (roster.TryGetValue(id, out ShipCrewMember prior))
                return ReferenceEquals(prior, sailor);
            roster.Add(id, sailor);
            return true;
        }

        private static bool TryGetShip(out ShipConfiguration ship, out string error)
        {
            ship = null;
            if (!GameState.IsMainThread || DeadfireParty.ReadState() != DeadfirePartyState.Ready ||
                GameState.PlayerCharacter == null)
                return Refuse("Load a game to train your crew.", out error);
            if (GameState.InCombat || ShipDuelManager.IsInCombatEncounter())
                return Refuse("Crew training is available outside combat.", out error);
            ship = ShipManager.Instance?.GetActivePlayerShip();
            if (ship == null || !ship.IsPlayerShip || ship.CrewLayout == null || GlobalShipSettingsGameData.Instance == null)
                return Refuse("Train crew members assigned to an active player ship.", out error);
            error = null;
            return true;
        }

        private static bool CanRead(ShipCrewMember member)
        {
            if (member == null || member.Destroyed || member.Location == Item.ItemLocation.Destroyed ||
                member.GetUniqueID() == Guid.Empty)
                return false;
            int job = (int)member.AssignedJob;
            if (member.JobTraits == null || member.JobTraits.Length <= (int)ShipCrewJobType.Surgeon ||
                job < 0 || job >= member.JobTraits.Length || member.JobTraits[job] == null)
                return false;
            for (int index = (int)ShipCrewJobType.Boatswain; index <= (int)ShipCrewJobType.Surgeon; index++)
            {
                if (member.JobTraits[index] == null)
                    return false;
            }
            UnityEngine.GameObject actor = ShipCrewManager.Instance?.GetCrewMemberObject(member);
            Health health = actor == null ? null : actor.GetComponent<Health>();
            return health == null || !health.IsDead;
        }

        private static bool Refuse(string reason, out string error)
        {
            error = reason;
            return false;
        }
    }
}
