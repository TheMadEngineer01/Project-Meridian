using System;
using Game;

namespace UnityConsole.Reforged.UI
{
    internal delegate bool UndoOverlayEdit(out string message);
    internal delegate bool ApplyOverlayEdit(out UndoOverlayEdit undo, out string message);

    internal sealed class OverlayEdits
    {
        private ApplyOverlayEdit pending;
        private UndoOverlayEdit lastUndo;
        private Player undoPlayer;
        private int undoSceneLoads;

        internal string Description { get; private set; }
        internal bool HasPreview => pending != null;
        internal bool HasUndo => lastUndo != null && undoSceneLoads == GameState.NumSceneLoads &&
            ReferenceEquals(undoPlayer, GameState.PlayerCharacter);

        internal void Stage(string description, ApplyOverlayEdit apply)
        {
            Description = description;
            pending = apply ?? throw new ArgumentNullException(nameof(apply));
        }

        internal void Cancel()
        {
            pending = null;
            Description = null;
        }

        internal bool Apply(out string message)
        {
            ApplyOverlayEdit apply = pending;
            Cancel();
            return Commit(apply, out message);
        }

        internal bool Commit(ApplyOverlayEdit apply, out string message)
        {
            if (apply == null)
            {
                message = "Preview the change first.";
                return false;
            }
            if (!apply(out UndoOverlayEdit undo, out message))
                return false;
            lastUndo = undo;
            undoPlayer = undo == null ? null : GameState.PlayerCharacter;
            undoSceneLoads = GameState.NumSceneLoads;
            return true;
        }

        internal bool Undo(out string message)
        {
            if (!HasUndo)
            {
                ClearUndo();
                message = "There is no change to undo.";
                return false;
            }
            if (!lastUndo(out message))
                return false;
            ClearUndo();
            return true;
        }

        internal void ClearStaleUndo()
        {
            if (!HasUndo)
                ClearUndo();
        }

        private void ClearUndo()
        {
            lastUndo = null;
            undoPlayer = null;
        }
    }
}
