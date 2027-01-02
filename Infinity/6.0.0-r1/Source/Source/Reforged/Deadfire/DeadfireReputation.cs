using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Game;
using Game.GameData;
using UnityEngine;

namespace UnityConsole.Reforged.Deadfire
{
    internal enum DeadfireReputationKind { Dispositions, Factions, Companions }

    internal static class DeadfireReputation
    {
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly FieldInfo Attitudes = typeof(PartyManager).GetField("m_companionRelationships", PrivateInstance);
        private static readonly FieldInfo Relationships = typeof(CompanionAttitude).GetField("m_companionRelationships", PrivateInstance);
        private static readonly PropertyInfo WatcherRelationship = typeof(CompanionAttitude).GetProperty("m_playerRelationship", PrivateInstance);

        internal sealed class Entry
        {
            internal Entry(string key, string label, int value, int minimum, Func<LiveValue> resolve, bool editable = true)
            {
                Key = key;
                Label = label;
                Value = value;
                Minimum = minimum;
                Resolve = resolve;
                IsEditable = editable;
            }

            internal string Key { get; }
            internal string Label { get; }
            internal int Value { get; }
            internal int Minimum { get; }
            internal bool IsEditable { get; }
            internal Func<LiveValue> Resolve { get; }
        }

        internal sealed class LiveValue
        {
            internal LiveValue(object owner, int score, Action<int> write,
                CompanionRelationship relationship = null, Action<CompanionRelationship> setRelationship = null)
            {
                Owner = owner;
                Score = score;
                Write = write;
                Relationship = relationship;
                SetRelationship = setRelationship;
            }

            internal object Owner { get; }
            internal int Score { get; }
            internal Action<int> Write { get; }
            internal CompanionRelationship Relationship { get; }
            internal Action<CompanionRelationship> SetRelationship { get; }
        }

        internal sealed class Change
        {
            internal Change(Entry entry, LiveValue state, int value)
            {
                Row = entry;
                Owner = state.Owner;
                Before = state.Score;
                After = value;
                Relationship = state.Relationship;
                Threshold = Relationship?.CurrentThreshold;
                History = Relationship?.RelationshipHistory.ToArray();
                Player = GameState.PlayerCharacter;
                SceneLoads = GameState.NumSceneLoads;
            }

            internal Entry Row { get; }
            internal object Owner { get; }
            internal int Before { get; }
            internal int After { get; }
            internal CompanionRelationship Relationship { get; }
            internal RelationshipThreshold? Threshold { get; }
            internal RelationshipHistoryNode[] History { get; }
            internal Player Player { get; }
            internal int SceneLoads { get; }
        }

        internal static IReadOnlyList<Entry> Read(DeadfireReputationKind kind)
        {
            if (!CanRead)
                return Array.Empty<Entry>();
            var entries = new List<Entry>();
            if (kind == DeadfireReputationKind.Companions)
                AddCompanions(entries);
            else
            {
                ReputationManager manager = ReputationManager.Instance;
                if (!manager)
                    return entries;
                if (kind == DeadfireReputationKind.Factions)
                    AddFactions(manager, entries);
                else
                    AddDispositions(manager, entries);
            }
            return entries.OrderBy(entry => entry.Label, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(entry => entry.Key, StringComparer.Ordinal).ToArray();
        }

        internal static bool TryPreview(Entry row, int value, out Change preview, out string error)
        {
            preview = null;
            if (!CanEdit || row == null)
                return Refuse("Select a score in a loaded game outside combat.", out error);
            if (value < row.Minimum || value > 100)
                return Refuse($"Enter a score from {row.Minimum} to 100.", out error);
            LiveValue live = row.Resolve();
            if (live == null || live.Score != row.Value)
                return Refuse("This score changed. Refresh the panel before editing it.", out error);
            if (live.Relationship?.Resolved == true)
                return Refuse("Deadfire has resolved this relationship.", out error);
            if (live.Score == value)
                return Refuse("The proposed score matches the current value.", out error);
            preview = new Change(row, live, value);
            error = null;
            return true;
        }

        internal static bool TryApply(Change preview, out Change undo, out string error)
        {
            undo = null;
            LiveValue live = Resolve(preview);
            if (!Matches(preview, live, preview?.Before, preview?.Relationship, preview?.Threshold, preview?.History))
                return Refuse("This score or its history changed after preview.", out error);
            if (live.SetRelationship == null)
                live.Write(preview.After);
            else
                ChangeRelationship(preview, live);
            LiveValue applied = preview.Row.Resolve();
            if (applied == null || applied.Score != preview.After)
                return Refuse("Deadfire did not report the requested score.", out error);
            undo = new Change(preview.Row, applied, preview.Before);
            error = null;
            return true;
        }

        internal static bool TryUndo(Change original, Change applied, out string error)
        {
            LiveValue live = Resolve(applied);
            if (!Matches(applied, live, applied?.Before, applied?.Relationship, applied?.Threshold, applied?.History))
                return Refuse("This score or its history changed after applying the edit.", out error);
            if (live.SetRelationship == null)
                live.Write(original.Before);
            else if (original.Relationship == null)
                live.SetRelationship(null);
            else
            {
                live.Relationship.Value = original.Before;
                live.Relationship.CurrentThreshold = original.Threshold.Value;
                live.Relationship.RelationshipHistory.Clear();
                live.Relationship.RelationshipHistory.AddRange(original.History);
            }
            if (original.Row.Resolve()?.Score != original.Before)
                return Refuse("Deadfire did not report the restored score.", out error);
            error = null;
            return true;
        }

        private static LiveValue Resolve(Change change) => change != null && CanEdit &&
            ReferenceEquals(change.Player, GameState.PlayerCharacter) && change.SceneLoads == GameState.NumSceneLoads
            ? change.Row.Resolve() : null;

        private static bool Matches(Change change, LiveValue live, int? expectedValue,
            CompanionRelationship relationship, RelationshipThreshold? threshold, RelationshipHistoryNode[] history) =>
            live != null && ReferenceEquals(live.Owner, change.Owner) && live.Score == expectedValue &&
            ReferenceEquals(live.Relationship, relationship) && (relationship == null ||
                (!relationship.Resolved && relationship.CurrentThreshold == threshold &&
                 relationship.RelationshipHistory.SequenceEqual(history)));

        private static void ChangeRelationship(Change preview, LiveValue live)
        {
            CompanionRelationship relationship = live.Relationship ?? new CompanionRelationship();
            relationship.Value = preview.After;
            long difference = (long)preview.After - preview.Before;
            relationship.RelationshipHistory.Add(new RelationshipHistoryNode
            {
                Axis = difference < 0 ? Axis.Negative : Axis.Positive,
                Value = (int)Math.Min(int.MaxValue, Math.Abs(difference)),
                Map = GameState.Instance.CurrentMap,
                Text = $"Reforged score edit ({preview.Before} → {preview.After})"
            });
            int cap = PartyManager.Instance.MaxRelationshipHistoryNodes;
            if (cap > 0 && relationship.RelationshipHistory.Count > cap)
                relationship.RelationshipHistory.RemoveAt(0);
            if (live.Relationship == null)
                live.SetRelationship(relationship);
        }

        private static void AddDispositions(ReputationManager manager, List<Entry> entries)
        {
            Dictionary<DispositionGameData, int> scores = manager.PlayerDisposition?.Dispositions;
            if (scores == null)
                return;
            foreach (KeyValuePair<DispositionGameData, int> pair in scores)
            {
                DispositionGameData type = pair.Key;
                if (Onyx.DataObject.IsNullOrEmpty(type))
                    continue;
                entries.Add(new Entry(type.ID.ToString(), "Watcher disposition · " + type.GetDisplayName(), pair.Value, 0, () =>
                    ReferenceEquals(manager, ReputationManager.Instance) &&
                    ReferenceEquals(scores, manager.PlayerDisposition?.Dispositions) && scores.TryGetValue(type, out int score)
                        ? new LiveValue(scores, score, value => scores[type] = value)
                        : null));
            }
        }

        private static void AddFactions(ReputationManager manager, List<Entry> entries)
        {
            if (manager.Reputations == null)
                return;
            foreach (KeyValuePair<FactionGameData, Reputation> pair in manager.Reputations)
            {
                FactionGameData faction = pair.Key;
                Reputation score = pair.Value;
                if (Onyx.DataObject.IsNullOrEmpty(faction) || score == null)
                    continue;
                AddFactionAxis(manager, entries, faction, score, Axis.Positive);
                AddFactionAxis(manager, entries, faction, score, Axis.Negative);
            }
        }

        private static void AddFactionAxis(ReputationManager manager, List<Entry> entries,
            FactionGameData faction, Reputation score, Axis axis)
        {
            bool positive = axis == Axis.Positive;
            string name = faction.GetDisplayName();
            if (string.IsNullOrWhiteSpace(name) || name.StartsWith("*", StringComparison.Ordinal))
                name = faction.DebugName;
            entries.Add(new Entry(faction.ID + ":" + axis, "Faction · " + name + " · " + axis,
                positive ? score.Positive : score.Negative, 0, () =>
                    ReferenceEquals(manager, ReputationManager.Instance) &&
                    manager.Reputations.TryGetValue(faction, out Reputation current) && ReferenceEquals(current, score)
                        ? new LiveValue(score, positive ? score.Positive : score.Negative, value =>
                        {
                            if (positive) score.Positive = value;
                            else score.Negative = value;
                        })
                        : null));
        }

        private static void AddCompanions(List<Entry> entries)
        {
            PartyManager manager = PartyManager.Instance;
            if (!manager || !(Attitudes?.GetValue(manager) is Dictionary<CompanionGameData, CompanionAttitude> attitudes) ||
                Relationships == null || WatcherRelationship == null)
                return;
            var active = new Dictionary<CompanionGameData, GameObject>();
            foreach (CompanionGameData companion in attitudes.Keys)
            {
                GameObject actor = InstanceID.GetObjectByID(companion.CompanionGuid);
                if (actor && IsActive(manager, actor))
                    active.Add(companion, actor);
            }
            foreach (KeyValuePair<CompanionGameData, GameObject> origin in active)
            {
                AddRelationship(entries, manager, attitudes, origin.Key, origin.Value, null, null);
                foreach (KeyValuePair<CompanionGameData, GameObject> target in active)
                {
                    if (origin.Key != target.Key)
                        AddRelationship(entries, manager, attitudes, origin.Key, origin.Value, target.Key, target.Value);
                }
            }
        }

        private static void AddRelationship(List<Entry> entries, PartyManager manager,
            Dictionary<CompanionGameData, CompanionAttitude> attitudes, CompanionGameData origin, GameObject actor,
            CompanionGameData target, GameObject other)
        {
            CompanionAttitude attitude = attitudes[origin];
            LiveValue ReadRelationship()
            {
                if (!ReferenceEquals(manager, PartyManager.Instance) || !actor || !IsActive(manager, actor) ||
                    !attitudes.TryGetValue(origin, out CompanionAttitude current) || !ReferenceEquals(current, attitude))
                    return null;
                if (ReferenceEquals(target, null))
                {
                    var watcher = WatcherRelationship.GetValue(attitude) as CompanionRelationship;
                    return watcher == null ? null : new LiveValue(attitude, watcher.Value, null, watcher, _ => { });
                }
                if (!other || !IsActive(manager, other) ||
                    !(Relationships.GetValue(attitude) is Dictionary<CompanionGameData, CompanionRelationship> relations))
                    return null;
                relations.TryGetValue(target, out CompanionRelationship relationship);
                return new LiveValue(relations, relationship?.Value ?? 0, null, relationship, replacement =>
                {
                    if (replacement == null) relations.Remove(target);
                    else relations[target] = replacement;
                });
            }
            LiveValue live = ReadRelationship();
            if (live != null)
            {
                string targetName = other ? CharacterStatsUtility.Name(other) : "Watcher";
                entries.Add(new Entry(origin.ID + ":" + target?.ID,
                    CharacterStatsUtility.Name(actor) + " → " + targetName, live.Score, -100, ReadRelationship,
                    live.Relationship?.Resolved != true));
            }
        }

        private static bool IsActive(PartyManager manager, GameObject actor) =>
            manager.GetActivePartyMembers().Any(member => member && !member.IsDead && ReferenceEquals(member.gameObject, actor));

        private static bool CanRead => GameState.IsMainThread && DeadfireParty.ReadState() == DeadfirePartyState.Ready;
        private static bool CanEdit => CanRead && !GameState.InCombat && !ShipDuelManager.IsInCombatEncounter() &&
            !GameState.IsCutsceneOrConversationRunning() && !GameState.HasPendingMap;

        private static bool Refuse(string message, out string error)
        {
            error = message;
            return false;
        }
    }
}
