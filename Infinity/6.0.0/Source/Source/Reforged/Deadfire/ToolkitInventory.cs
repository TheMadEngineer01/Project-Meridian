using System;
using Game;

namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class DeadfireInventory
    {
        static partial void UpdateIndex();
        static partial void StopIndex();
        static partial void UpdateDrops();
        static partial void StopDrops();
        static partial void EndBatchSession();

        // Called by the host on the game thread, even when the window is closed.
        internal static void TickLoot()
        {
            DeadfireEnchantments.EnsureBookGuard();
            UpdateIndex();
            UpdateDrops();
        }

        internal static void ResetLoot()
        {
            StopDrops();
            StopIndex();
            EndBatchSession();
        }
    }
}
