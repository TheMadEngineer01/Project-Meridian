using System;
using Game;
using Game.UI;
using Onyx;
using UnityEngine;

namespace UnityConsole.Reforged.Deadfire
{
    internal static class DeadfireWallet
    {
        internal sealed class Preview
        {
            internal PlayerInventory Inventory;
            internal Player Player;
            internal int SceneLoads, Before, After;
        }

        internal static int ReadBalance()
        {
            return TryRead(out _, out int balance, out _) ? balance : -1;
        }

        internal static bool TryPreview(int delta, out Preview preview, out string error)
        {
            preview = null;
            if (!TryRead(out PlayerInventory inventory, out int current, out error))
                return false;
            if (delta == 0)
                return Refuse("Choose a positive copper quantity.", out error);
            long proposed = (long)current + delta;
            if (proposed < 0)
                return Refuse("The party does not have that much copper.", out error);
            if (proposed > int.MaxValue || ((OnyxInt)(int)proposed).IsAnyInfinity)
                return Refuse("That balance exceeds Deadfire's currency range.", out error);

            preview = new Preview
            {
                Inventory = inventory, Player = GameState.PlayerCharacter, SceneLoads = GameState.NumSceneLoads,
                Before = current, After = (int)proposed
            };
            return true;
        }

        internal static bool TryApply(Preview preview, out string error) => TrySet(preview, preview.Before, preview.After, out error);
        internal static bool TryUndo(Preview preview, out string error) => TrySet(preview, preview.After, preview.Before, out error);

        private static bool TryRead(out PlayerInventory inventory, out int balance, out string error)
        {
            inventory = null;
            balance = 0;
            if (!GameState.IsMainThread || DeadfireParty.ReadState() != DeadfirePartyState.Ready || GameState.InCombat)
                return Refuse("Copper changes require a loaded game outside combat.", out error);
            if (UIStoreManager.Instance != null && UIStoreManager.Instance.IsVisible)
                return Refuse("Close the native store before changing copper.", out error);
            inventory = GameState.PlayerCharacter?.Inventory;
            if (inventory == null || inventory.Money.IsAnyInfinity || inventory.Money.Value < 0)
                return Refuse("The party's copper balance is unavailable.", out error);
            balance = inventory.Money.Value;
            error = null;
            return true;
        }

        private static bool TrySet(Preview preview, int before, int after, out string error)
        {
            if (!TryRead(out PlayerInventory inventory, out int current, out error))
                return false;
            if (!ReferenceEquals(preview.Inventory, inventory) || !ReferenceEquals(preview.Player, GameState.PlayerCharacter) ||
                preview.SceneLoads != GameState.NumSceneLoads || current != before)
                return Refuse("The copper balance or game session changed. Check the current amount.", out error);
            try
            {
                inventory.Money = after;
                if (!inventory.Money.IsAnyInfinity && inventory.Money.Value == after)
                    return true;
                inventory.Money = before;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Reforged could not change party copper: " + exception.GetType().Name);
            }
            return Refuse("Deadfire did not confirm the copper change.", out error);
        }

        private static bool Refuse(string reason, out string error)
        {
            error = reason;
            return false;
        }
    }
}
