using System;
using Game;
using Game.GameData;
using Game.UI;
using UnityEngine;

namespace UnityConsole.Reforged.Deadfire
{
    internal static class DeadfireShipService
    {
        internal enum Service { Repair, Restock }

        private static readonly ShipSupplyType[] Supplies =
            { ShipSupplyType.Ammunition, ShipSupplyType.Medicine, ShipSupplyType.Repair };

        internal sealed class Preview
        {
            internal Service Operation;
            internal ShipManager Manager;
            internal ShipConfiguration Ship;
            internal Player Player;
            internal int SceneLoads;
            internal int[] Current, Maximum;
        }

        internal static bool TryPreview(Service service, out Preview preview, out string error)
        {
            if (!TryRead(service, out preview, out error))
                return false;
            if (EqualValues(preview.Current, preview.Maximum))
                return Refuse(service == Service.Repair ? "The hull and sails are already repaired."
                    : "Ammunition, medicine, and repair supplies are already full.", out error);
            return true;
        }

        internal static bool TryApply(Preview preview, out string error) =>
            TrySet(preview, preview.Current, preview.Maximum, out error);

        internal static bool TryUndo(Preview preview, out string error) =>
            TrySet(preview, preview.Maximum, preview.Current, out error);

        private static bool TryRead(Service service, out Preview preview, out string error)
        {
            preview = null;
            if (!GameState.IsMainThread || DeadfireParty.ReadState() != DeadfirePartyState.Ready || GameState.PlayerCharacter == null)
                return Refuse("Load a game with an active player ship.", out error);
            if (GameState.InCombat || ShipDuelManager.IsInCombatEncounter())
                return Refuse("Ship maintenance is available outside combat.", out error);
            ShipManager manager = ShipManager.Instance;
            ShipConfiguration ship = manager?.GetActivePlayerShip();
            if (ship == null || !ship.IsPlayerShip)
                return Refuse("The active player ship is unavailable.", out error);

            int[] values;
            int[] limits;
            if (service == Service.Repair)
            {
                values = new[] { ship.CurrentHullHealth, ship.CurrentSailHealth };
                limits = new[] { ship.GetMaxHullHealth(), ship.GetMaxSailHealth() };
                if (values[0] <= 0 || limits[0] <= 0 || limits[1] <= 0)
                    return Refuse("The ship is unavailable for ordinary repairs.", out error);
            }
            else
            {
                UIStoreManager store = UIStoreManager.Instance;
                if (store != null && store.IsVisible && UnityEngine.Object.FindObjectOfType<UIResourceSlider>() != null)
                    return Refuse("Close the native supply shop before restocking.", out error);
                values = new int[Supplies.Length];
                limits = new int[Supplies.Length];
                for (int index = 0; index < Supplies.Length; index++)
                {
                    if (!DeadfireShipCapacity.TryRead(Supplies[index], out values[index], out limits[index], out error))
                        return false;
                }
            }
            for (int index = 0; index < values.Length; index++)
            {
                if (values[index] < 0 || values[index] > limits[index])
                    return Refuse("Deadfire returned an inconsistent ship value.", out error);
            }
            preview = new Preview
            {
                Operation = service, Manager = manager, Ship = ship, Player = GameState.PlayerCharacter,
                SceneLoads = GameState.NumSceneLoads, Current = values, Maximum = limits
            };
            error = null;
            return true;
        }

        private static bool TrySet(Preview preview, int[] before, int[] after, out string error)
        {
            if (!TryRead(preview.Operation, out Preview current, out error))
                return false;
            if (!SameContext(preview, current) || !EqualValues(before, current.Current))
                return Refuse("The ship state changed. Review its current values.", out error);
            try
            {
                SetValues(preview, after);
                if (Observe(preview, after))
                    return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Reforged ship maintenance could not finish: " + exception.GetType().Name);
            }
            try
            {
                if (TryRead(preview.Operation, out current, out _) && SameContext(preview, current))
                {
                    SetValues(preview, before);
                    if (Observe(preview, before))
                        return Refuse("The ship change was declined. The prior values were restored.", out error);
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Reforged ship maintenance could not restore its prior values: " + exception.GetType().Name);
            }
            return Refuse("Deadfire could not confirm ship maintenance. Review the current ship values.", out error);
        }

        private static void SetValues(Preview preview, int[] values)
        {
            if (preview.Operation == Service.Repair)
            {
                preview.Ship.CurrentHullHealth = values[0];
                preview.Ship.CurrentSailHealth = values[1];
            }
            else
            {
                for (int index = 0; index < Supplies.Length; index++)
                    preview.Manager.SetSupplyCount(Supplies[index], values[index]);
            }
        }

        private static bool Observe(Preview preview, int[] values) =>
            TryRead(preview.Operation, out Preview current, out _) && SameContext(preview, current) &&
            EqualValues(values, current.Current);

        private static bool SameContext(Preview expected, Preview actual) =>
            ReferenceEquals(expected.Manager, actual.Manager) && ReferenceEquals(expected.Ship, actual.Ship) &&
            ReferenceEquals(expected.Player, actual.Player) && expected.SceneLoads == actual.SceneLoads &&
            EqualValues(expected.Maximum, actual.Maximum);

        private static bool EqualValues(int[] left, int[] right)
        {
            for (int index = 0; index < left.Length; index++)
            {
                if (left[index] != right[index])
                    return false;
            }
            return true;
        }

        private static bool Refuse(string reason, out string error)
        {
            error = reason;
            return false;
        }
    }
}
