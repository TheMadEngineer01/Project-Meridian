using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Game;
using Game.GameData;
using Onyx;

namespace UnityConsole.Reforged.Deadfire
{
    internal sealed class DeadfireGlobalEntry
    {
        internal DeadfireGlobalEntry(string name, int initialValue, int currentValue, string comment)
        {
            Name = name;
            InitialValue = initialValue;
            CurrentValue = currentValue;
            Comment = comment;
        }

        internal string Name { get; }
        internal int InitialValue { get; }
        internal int CurrentValue { get; }
        internal string Comment { get; }
        internal bool IsChanged => CurrentValue != InitialValue;
    }

    internal sealed class DeadfireGlobalPreview
    {
        internal DeadfireGlobalPreview(DeadfireGlobalEntry entry, int newValue, DeadfireGlobals.Context context)
        {
            Entry = entry;
            NewValue = newValue;
            Source = context;
        }

        internal DeadfireGlobalEntry Entry { get; }
        internal int NewValue { get; }
        internal DeadfireGlobals.Context Source { get; }
    }

    internal static class DeadfireGlobals
    {
        private const string CheckpointLabel = "Reforged checkpoint before global value edit";
        private static readonly IReadOnlyList<DeadfireGlobalEntry> Empty = Array.Empty<DeadfireGlobalEntry>();

        internal static bool IsBusy { get; private set; }

        // Unified search advances one candidate per step, including misses.
        internal static IEnumerable<DeadfireGlobalEntry> Lookup(string query)
        {
            if(!TryGetStore(out GlobalVariables store))yield break;
            string filter=(query??"").Trim();
            foreach(string name in GlobalVariables.GetAllVariableNames().ToArray())
            {
                DeadfireGlobalEntry entry=null;
                if(!string.IsNullOrWhiteSpace(name))
                {
                    string comment=GlobalVariables.GetComments(name)??"";
                    if(name.IndexOf(filter,StringComparison.OrdinalIgnoreCase)>=0 || comment.IndexOf(filter,StringComparison.OrdinalIgnoreCase)>=0)
                        TryReadEntry(store,name,comment,out entry);
                }
                yield return entry;
            }
        }

        internal static IReadOnlyList<DeadfireGlobalEntry> Search(string query, int limit = 100, bool? changed = null)
        {
            if (limit <= 0 || !TryGetStore(out GlobalVariables store))
                return Empty;

            string filter = (query ?? string.Empty).Trim();
            var result = new List<DeadfireGlobalEntry>();
            foreach (string name in GlobalVariables.GetAllVariableNames().OrderBy(name => name, StringComparer.OrdinalIgnoreCase))
            {
                if (string.IsNullOrWhiteSpace(name))
                    continue;
                string comment = GlobalVariables.GetComments(name) ?? string.Empty;
                if (name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0 &&
                    comment.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                if (!TryReadEntry(store, name, comment, out DeadfireGlobalEntry entry) ||
                    (changed.HasValue && changed.Value != entry.IsChanged))
                    continue;
                result.Add(entry);
                if (result.Count == limit)
                    break;
            }
            return result.AsReadOnly();
        }

        internal static bool TryPreview(string name, int newValue, out DeadfireGlobalPreview preview, out string error)
        {
            preview = null;
            if (IsBusy || DeadfireTravel.IsBusy)
                return Refuse("Wait for the current checkpoint or edit to finish.", out error);
            if (!TryReadContext(out Context source, out error))
                return false;
            if (string.IsNullOrWhiteSpace(name) || !GlobalVariables.IsValid(name) ||
                !TryReadEntry(source.Store, name, GlobalVariables.GetComments(name) ?? string.Empty, out DeadfireGlobalEntry entry))
                return Refuse("Choose an existing global value from the game.", out error);
            if (!UI.WorldReviewPolicy.ValidGlobal(name, newValue) ||
                GlobalVariables.GetAllVariableNames().Count(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase)) != 1)
                return Refuse("The flag value is unsupported or the global name is ambiguous.", out error);
            if (entry.CurrentValue == newValue)
                return Refuse("That global already has this value.", out error);
            preview = new DeadfireGlobalPreview(entry, newValue, source);
            return true;
        }

        internal static IEnumerator Apply(DeadfireGlobalPreview preview, Action<DeadfireTravelCheckpoint, string> completed)
        {
            if (preview == null || IsBusy || DeadfireTravel.IsBusy)
            {
                completed?.Invoke(null, "Finish the current operation and preview the global value again.");
                yield break;
            }

            IsBusy = true;
            DeadfireTravelCheckpoint checkpoint = null;
            string error;
            try
            {
                yield return null;
                if (TryValidate(preview, out error))
                {
                    string saveError = null;
                    yield return DeadfireTravel.CreateCheckpoint(CheckpointLabel, (saved, failure) =>
                    {
                        checkpoint = saved;
                        saveError = failure;
                    });
                    error = saveError;
                    if (error == null)
                    {
                        if (checkpoint == null || !preview.Source.Matches(checkpoint.Source))
                            error = "Deadfire did not verify a checkpoint for the original scene and playthrough.";
                        else if (TryValidate(preview, out error))
                            TryWrite(preview, out error);
                    }
                }
            }
            finally
            {
                IsBusy = false;
            }
            completed?.Invoke(checkpoint, error);
        }

        private static bool TryGetStore(out GlobalVariables store)
        {
            store = null;
            if (!GameState.IsMainThread || DeadfireParty.ReadState() != DeadfirePartyState.Ready)
                return false;
            store = GlobalVariables.Instance;
            return store != null;
        }

        private static bool TryReadEntry(GlobalVariables store, string name, string comment, out DeadfireGlobalEntry entry)
        {
            entry = null;
            try
            {
                int current = store.GetVariable(name, ExceptionMode.Rethrow);
                entry = new DeadfireGlobalEntry(name, GlobalVariables.GetInitialValue(name), current, comment);
                return true;
            }
            catch (GlobalVariableNotFoundException)
            {
                return false;
            }
        }

        private static bool TryReadContext(out Context context, out string error)
        {
            context = null;
            if (!TryGetStore(out GlobalVariables store))
                return Refuse("Load a playthrough to edit its global values.", out error);

            Player player = GameState.PlayerCharacter;
            MapGameData map = GameState.Instance == null ? null : GameState.Instance.CurrentMap;
            FadeManager fade = FadeManager.Instance;
            if (player == null || player.SessionID == Guid.Empty || map == null || map.ID == Guid.Empty ||
                GameState.Option == null || GameState.Option.TrialOfIron || GameState.InCombat ||
                GameState.IsCutsceneOrConversationRunning() || GameState.HasPendingMap ||
                fade == null || fade.FadeValue > 0.01f || fade.IsFadeActive())
                return Refuse("Wait for a safe moment outside combat, conversations, loading, and Trial of Iron.", out error);

            context = new Context(store, player, map.ID, GameState.NumSceneLoads);
            error = null;
            return true;
        }

        private static bool TryValidate(DeadfireGlobalPreview preview, out string error)
        {
            if (!TryReadContext(out Context now, out error))
                return false;
            DeadfireGlobalEntry entry = preview.Entry;
            if (!preview.Source.Matches(now) || !GlobalVariables.IsValid(entry.Name) ||
                !TryReadEntry(now.Store, entry.Name, entry.Comment, out DeadfireGlobalEntry current) ||
                current.CurrentValue != entry.CurrentValue || current.InitialValue != entry.InitialValue)
                return Refuse("The scene or global value changed. Preview the edit again.", out error);
            return true;
        }

        private static bool TryWrite(DeadfireGlobalPreview preview, out string error)
        {
            string name = preview.Entry.Name;
            try
            {
                GlobalVariables store = preview.Source.Store;
                store.SetVariable(name, preview.NewValue, ExceptionMode.Rethrow, shouldTriggerQuestEvents: false);
                if (store.GetVariable(name, ExceptionMode.Rethrow) != preview.NewValue)
                    return Refuse("Deadfire did not retain the requested value. The checkpoint is available to restore.", out error);
                error = null;
                return true;
            }
            catch (Exception)
            {
                return Refuse("Deadfire could not confirm this edit. The checkpoint is available to restore.", out error);
            }
        }

        private static bool Refuse(string message, out string error)
        {
            error = message;
            return false;
        }

        internal sealed class Context
        {
            internal Context(GlobalVariables store, Player player, Guid map, int sceneLoads)
            {
                Store = store;
                this.player = player;
                playthrough = player.SessionID;
                this.map = map;
                this.sceneLoads = sceneLoads;
            }

            private readonly Player player;
            private readonly Guid playthrough;
            private readonly Guid map;
            private readonly int sceneLoads;
            internal GlobalVariables Store { get; }

            internal bool Matches(Context other) => ReferenceEquals(Store, other.Store) &&
                ReferenceEquals(player, other.player) && playthrough == other.playthrough &&
                map == other.map && sceneLoads == other.sceneLoads;

            internal bool Matches(DeadfireTravel.Location saved) => ReferenceEquals(player, saved.Player) &&
                playthrough == saved.SessionId && map == saved.Map.ID && sceneLoads == saved.SceneLoads;
        }
    }
}
