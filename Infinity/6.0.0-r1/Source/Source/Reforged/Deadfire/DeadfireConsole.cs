using System;
using System.Collections;
using Game;
using UnityEngine;

namespace UnityConsole.Reforged.Deadfire
{
    internal static class DeadfireConsole
    {
        internal sealed class Preview
        {
            internal string Command;
            internal PartyMember[] Party;
            internal Guid Owner;
            internal GameState Game;
            internal Player Player;
            internal int SceneLoads;
        }

        internal static bool IsBusy { get; private set; }

        internal static bool IsCheatToggle(string command) =>
            string.Equals(command?.Trim(), nameof(CommandLine.IRoll20s), StringComparison.OrdinalIgnoreCase);

        internal static bool TryPreview(string command, out Preview preview, out string error)
        {
            preview = null;
            if (IsBusy || DeadfireTravel.IsBusy || !CanUseConsole())
                return Refuse("Load a game outside combat and finish the current action before running a command.", out error);
            command = command?.Trim();
            if (string.IsNullOrEmpty(command) || command.Length > 512 ||
                command.IndexOfAny(new[] { '\r', '\n', '\0' }) >= 0)
                return Refuse("Enter one native Deadfire console command.", out error);

            if (UI.WorldReviewPolicy.AmbiguousToggle(command))
                return Refuse("Use the separate cheat access setting for IRoll20s.", out error);
            var members = PartyManager.Instance?.GetActivePartyMembers();
            if (members == null || members.Count == 0 || members.Exists(member => member == null))
                return Refuse("Wait for a stable active party.", out error);
            preview = new Preview
            {
                Party = members.ToArray(), Owner = GameState.PlayerCharacter.SessionID,
                Command = command, Game = GameState.Instance, Player = GameState.PlayerCharacter,
                SceneLoads = GameState.NumSceneLoads
            };
            error = null;
            return true;
        }

        internal static IEnumerator Run(Preview preview, Action<DeadfireTravelCheckpoint, string> complete)
        {
            if (IsBusy || DeadfireTravel.IsBusy || !Current(preview))
            {
                complete?.Invoke(null, "The game context changed. Preview the command again.");
                yield break;
            }

            IsBusy = true;
            DeadfireTravelCheckpoint save = null;
            string outcome = null;
            try
            {
                yield return DeadfireTravel.CreateCheckpoint("Before console command", (checkpoint, error) =>
                {
                    save = checkpoint;
                    outcome = error;
                });
                if (save == null)
                    outcome = outcome ?? "Deadfire could not verify the pre-command checkpoint.";
                else if (outcome == null)
                    outcome = Execute(preview);
            }
            finally
            {
                IsBusy = false;
            }
            complete?.Invoke(save, outcome);
        }

        private static string Execute(Preview preview)
        {
            if (!Current(preview))
                return "The game context changed after saving. Preview the command again.";
            try
            {
                return CommandLineRun.RunCommand(preview.Command)
                    ? null : "Deadfire declined the command. Check its console output.";
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Reforged native console command failed: " + exception.GetType().Name);
                return "Deadfire could not finish the command. Your checkpoint is available.";
            }
        }

        internal static bool Current(Preview preview) => preview != null && CanUseConsole() &&
            preview.Owner == GameState.PlayerCharacter.SessionID && PartyManager.Instance != null &&
            PartyManager.Instance.GetActivePartyMembers() is System.Collections.Generic.List<PartyMember> active &&
            active.Count == preview.Party.Length && Array.TrueForAll(preview.Party, member => member != null) &&
            System.Linq.Enumerable.SequenceEqual(active, preview.Party) &&
            ReferenceEquals(preview.Game, GameState.Instance) && ReferenceEquals(preview.Player, GameState.PlayerCharacter) &&
            preview.SceneLoads == GameState.NumSceneLoads;

        private static bool CanUseConsole() => GameState.IsMainThread &&
            DeadfireParty.ReadState() == DeadfirePartyState.Ready && !GameState.InCombat &&
            !Cutscene.CutsceneActive && GameState.PlayerCharacter != null;

        private static bool Refuse(string reason, out string error)
        {
            error = reason;
            return false;
        }
    }
}
