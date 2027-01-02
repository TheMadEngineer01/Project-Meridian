using System;
using System.Reflection;
using Game;
using Game.GameData;
using Game.UI;
using Onyx;
using UnityEngine;

namespace UnityConsole.Reforged.Deadfire
{
    internal static class DeadfireShipDuel
    {
        private static readonly FieldInfo ScriptedDisplayMode = typeof(UIScriptedInteractionManager)
            .GetField("s_displayMode", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
        private static Preview damageProtection;

        internal enum Operation { Repair, Refill }

        internal sealed class Preview
        {
            internal Operation Action;
            internal ShipDuelManager Duel;
            internal ShipDuelState State;
            internal ShipState PlayerShip;
            internal ShipDuelTurnKey Turn;
            internal ShipManager Manager;
            internal Player Player;
            internal int SceneLoads;
            internal float Hull, Sails;
            internal int MaxHull, MaxSails, Ammo, AmmoLimit;
        }

        internal static bool IsActive => ShipDuelManager.IsInCombatEncounter() &&
            !ShipDuelManager.IsInDeckToDeckCombat() && UIScriptedInteractionManager.Instance?.IsVisible == true &&
            ScriptedDisplayMode?.GetValue(null) is FlowChartPlayer.DisplayMode mode && mode == FlowChartPlayer.DisplayMode.ShipDuel;

        internal static bool HasDamageProtection => damageProtection != null && ShipDuelManager.NoShipDamage;

        internal static bool TryPreviewProtection(out Preview preview, out bool enable, out string error)
        {
            enable = false;
            if (!TryRead(out preview, out error))
                return false;
            if (ShipDuelManager.NoShipDamage && !HasDamageProtection)
                return Refuse("Deadfire’s duel damage switch is already active outside Reforged.", out error);
            enable = !HasDamageProtection;
            return true;
        }

        internal static bool TrySetProtection(Preview original, bool enable, bool sameTurn, out string error)
        {
            if (!TryRead(out Preview current, out error))
                return false;
            if (!SameEncounter(original, current) || (sameTurn && !original.Turn.Equals(current.Turn)) ||
                ShipDuelManager.NoShipDamage == enable || (!enable && !HasDamageProtection))
                return Refuse("The duel or native damage switch changed. Review the current state.", out error);
            ShipDuelManager.NoShipDamage = enable;
            damageProtection = enable ? current : null;
            return true;
        }

        internal static void RefreshProtection()
        {
            if (damageProtection == null)
                return;
            if (GameState.IsLoading || GameState.IsInSceneTransition || !IsActive ||
                !ReferenceEquals(damageProtection.Duel, ShipDuelManager.Instance) ||
                !ReferenceEquals(damageProtection.State, ShipDuelManager.Instance?.CurrentState) ||
                !ReferenceEquals(damageProtection.Player, GameState.PlayerCharacter) ||
                damageProtection.SceneLoads != GameState.NumSceneLoads || !ShipDuelManager.NoShipDamage)
                ResetProtection();
        }

        internal static void ResetProtection()
        {
            if (damageProtection == null)
                return;
            ShipDuelManager.NoShipDamage = false;
            damageProtection = null;
        }

        internal static bool TryPreview(Operation action, out Preview preview, out string error)
        {
            preview = null;
            if (!TryRead(out Preview current, out error))
                return false;
            if (action == Operation.Repair && current.Hull == current.MaxHull && current.Sails == current.MaxSails)
                return Refuse("The player ship is already fully repaired.", out error);
            if (action == Operation.Refill && (current.AmmoLimit <= 0 || current.Ammo >= current.AmmoLimit))
                return Refuse("The duel ammunition is full or its native capacity is unavailable.", out error);

            preview = current;
            preview.Action = action;
            return true;
        }

        internal static bool TryApply(Preview preview, out string error) => TryWrite(preview, false, out error);
        internal static bool TryUndo(Preview preview, out string error) => TryWrite(preview, true, out error);

        internal static bool TryRead(out Preview snapshot, out string error)
        {
            snapshot = null;
            if (!GameState.IsMainThread || !GameState.IsInGameSession || GameState.PlayerCharacter == null ||
                GameState.IsLoading || GameState.IsInSceneTransition || !IsActive ||
                !ShipDuelManager.IsWaitingForPlayer || ShipDuelManager.IsAIThreadRunning)
                return Refuse("Wait for the player's choice in the scripted ship duel.", out error);
            ShipDuelManager duel = ShipDuelManager.Instance;
            ShipDuelState state = duel?.CurrentState;
            ShipState ship = state?.Player;
            ShipManager manager = ShipManager.Instance;
            ShipConfiguration active = manager?.GetActivePlayerShip();
            if (state == null || state.IsSimulating || state.WhoseTurn != ShipDuelParticipant.Player ||
                ship == null || ship.IsDead || ship.HasUnappliedDamage ||
                active == null || !active.IsPlayerShip || !ReferenceEquals(active, ship.Configuration))
                return Refuse("Deadfire did not confirm an idle player ship in this duel.", out error);

            int hull = ship.GetMaxHullHealth();
            int sails = ship.GetMaxSailHealth();
            if (hull <= 0 || sails <= 0 || !(ship.CurrentHullHealth > 0f && ship.CurrentHullHealth <= hull) ||
                !(ship.CurrentSailHealth >= 0f && ship.CurrentSailHealth <= sails) ||
                active.CurrentHullHealth != (int)ship.CurrentHullHealth || active.CurrentSailHealth != (int)ship.CurrentSailHealth)
                return Refuse("The duel and persistent ship health disagree.", out error);
            int limit = 0;
            if (DeadfireShipCapacity.TryRead(ShipSupplyType.Ammunition, out int stock, out int cap, out _) &&
                ship.Ammunition == stock && stock >= 0 && cap >= stock)
                limit = cap;
            snapshot = new Preview
            {
                Duel = duel, State = state, PlayerShip = ship, Turn = state.CurrentTurn,
                Player = GameState.PlayerCharacter, SceneLoads = GameState.NumSceneLoads, Manager = manager,
                Hull = ship.CurrentHullHealth, Sails = ship.CurrentSailHealth, MaxHull = hull, MaxSails = sails,
                Ammo = ship.Ammunition, AmmoLimit = limit
            };
            error = null;
            return true;
        }

        private static bool TryWrite(Preview preview, bool undo, out string error)
        {
            lock (ShipDuelManager.MinimaxStateLock)
            {
                if (!TryRead(out Preview current, out error))
                    return false;
                if (!SameDecision(preview, current) || preview.MaxHull != current.MaxHull ||
                    preview.MaxSails != current.MaxSails || preview.AmmoLimit != current.AmmoLimit)
                    return Refuse("The duel reached a different turn or ship state. Review the current values.", out error);

                float hull = undo ? preview.Hull : preview.MaxHull;
                float sails = undo ? preview.Sails : preview.MaxSails;
                int ammo = undo ? preview.Ammo : preview.AmmoLimit;
                if (preview.Action == Operation.Repair &&
                    (current.Hull != (undo ? preview.MaxHull : preview.Hull) || current.Sails != (undo ? preview.MaxSails : preview.Sails)))
                    return Refuse("Duel damage changed. Review the current hull and sails.", out error);
                if (preview.Action == Operation.Refill &&
                    (current.AmmoLimit <= 0 || current.Ammo != (undo ? preview.AmmoLimit : preview.Ammo)))
                    return Refuse("Duel ammunition changed. Review the current stock.", out error);
                try
                {
                    WriteValues(preview, hull, sails, ammo);
                    if (TryRead(out Preview observed, out _) &&
                        (preview.Action == Operation.Repair ? observed.Hull == hull && observed.Sails == sails : observed.Ammo == ammo))
                        return true;
                }
                catch (Exception exception)
                {
                    Debug.LogWarning("Reforged could not change the scripted duel state: " + exception.GetType().Name);
                }
                try { WriteValues(preview, current.Hull, current.Sails, current.Ammo); }
                catch (Exception exception)
                {
                    Debug.LogWarning("Reforged could not restore the scripted duel values: " + exception.GetType().Name);
                }
                return Refuse("Deadfire did not confirm the scripted duel change.", out error);
            }
        }

        internal static bool SameDecision(Preview preview, Preview current) =>
            SameEncounter(preview, current) && preview.Turn.Equals(current.Turn);

        private static bool SameEncounter(Preview preview, Preview current) =>
            ReferenceEquals(preview.Duel, current.Duel) && ReferenceEquals(preview.State, current.State) &&
            ReferenceEquals(preview.PlayerShip, current.PlayerShip) &&
            ReferenceEquals(preview.Manager, current.Manager) && ReferenceEquals(preview.Player, current.Player) &&
            preview.SceneLoads == current.SceneLoads;

        private static void WriteValues(Preview preview, float hull, float sails, int ammo)
        {
            if (preview.Action == Operation.Repair)
            {
                preview.PlayerShip.CurrentHullHealth = hull;
                preview.PlayerShip.CurrentSailHealth = sails;
            }
            else
            {
                preview.PlayerShip.Ammunition = ammo;
                preview.Manager.SetSupplyCount(ShipSupplyType.Ammunition, (OnyxInt)ammo);
            }
            UIScriptedInteractionManager.Instance?.DoUpdate();
        }

        private static bool Refuse(string message, out string error)
        {
            error = message;
            return false;
        }
    }
}
