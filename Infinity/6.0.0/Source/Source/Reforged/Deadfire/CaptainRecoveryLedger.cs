using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game;
using GripDigital.Poe2.SaveGame;

namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class DeadfireTravel
    {
        // Only verified receipts from the native writer. A matching label in the
        // save directory cannot make an unrelated save a Toolkit checkpoint.
        private static readonly List<DeadfireTravelCheckpoint> captainReceipts = new List<DeadfireTravelCheckpoint>(6);

        private static void RememberCaptainCheckpoint(DeadfireTravelCheckpoint receipt)
        {
            if (receipt == null || receipt.SaveGameId == Guid.Empty || receipt.Source.SessionId == Guid.Empty) return;
            captainReceipts.RemoveAll(c => c.Source.SessionId != receipt.Source.SessionId || c.SaveGameId == receipt.SaveGameId);
            captainReceipts.Insert(0, receipt);
            if (captainReceipts.Count > 5) captainReceipts.RemoveAt(5);
        }

        internal static DeadfireTravelCheckpoint[] RecentCaptainCheckpoints()
        {
            if (!GameState.IsMainThread || GameState.IsLoading || !GameState.IsInGameSession ||
                GameState.PlayerCharacter == null || GameState.PlayerCharacter.SessionID == Guid.Empty)
                return Array.Empty<DeadfireTravelCheckpoint>();
            Guid owner = GameState.PlayerCharacter.SessionID;
            return captainReceipts.FindAll(c => c.Source.SessionId == owner).ToArray();
        }

        internal static string CaptainSaveBlock()
        {
            try
            {
                if (!GameState.IsMainThread || GameState.IsLoading || GameState.IsInSceneTransition || GameState.HasPendingMap)
                    return "Wait for the area to finish loading.";
                if (!GameState.IsInGameSession || GameState.PlayerCharacter == null) return "Load a game to use checkpoints.";
                if (GameState.Option == null) return "Game rules unavailable.";
                if (GameState.Option.TrialOfIron) return "Trial of Iron protects this save.";
                if (GameState.InCombat) return "Finish combat before saving.";
                if (GameState.IsCutsceneOrConversationRunning()) return "Wait for dialogue or the cutscene to end.";
                if (DeadfireCharacter.RangerAllocationStatus != null) return DeadfireCharacter.RangerAllocationStatus;
                if (IsBusy || DeadfireCharacter.IsBusy || (SaveIndicator.Instance != null && SaveIndicator.Instance.IsActive()))
                    return "Another save or Toolkit operation is running.";
                if (NativeSave == null || NativeSaveName == null || pendingSlot != null ||
                    (HarmonyLib.Harmony.GetPatchInfo(NativeSave)?.Owners.Any() ?? false))
                    return "The native checkpoint writer is unavailable.";
                if (!TryReadSafeLocation(out _, out _)) return "Wait for the map and party to stabilize.";
                return null;
            }
            catch (Exception) { return "Checkpoint readiness unavailable."; }
        }

        internal static string ReviewCaptainCheckpoint(DeadfireTravelCheckpoint receipt)
        {
            if (receipt == null || !captainReceipts.Contains(receipt) || !GameState.IsMainThread ||
                GameState.IsLoading || !GameState.IsInGameSession || GameState.PlayerCharacter == null ||
                GameState.PlayerCharacter.SessionID != receipt.Source.SessionId)
                return "Unavailable for this playthrough.";
            if (IsBusy || (SaveIndicator.Instance != null && SaveIndicator.Instance.IsActive()))
                return "Wait until saving finishes, then check again.";
            try
            {
                if (!IsSaveFileName(receipt.FileName)) return "Invalid checkpoint name.";
                string path = Path.GetFullPath(Path.Combine(SaveLoadUtils.GetSaveGamePath(CheckpointKind), receipt.FileName));
                if (!string.Equals(path, receipt.Path, StringComparison.OrdinalIgnoreCase) ||
                    string.IsNullOrEmpty(receipt.Digest) || TryGetDigest(path) != receipt.Digest)
                    return "Unavailable. The save is missing or changed.";
                var data = ReadCheckpointMetadata(receipt.FileName);
                if (!MatchesMetadata(data, receipt.FileName, receipt.Label, receipt.Source) ||
                    data.SaveGameID != receipt.SaveGameId || TryGetDigest(path) != receipt.Digest)
                    return "Unavailable. Deadfire could not verify the original save.";
                return "File verified. To restore, match the label and map in Load Game or use the original tool’s recovery control.";
            }
            catch (Exception) { return "Unavailable. Could not inspect this checkpoint."; }
        }
    }
}
