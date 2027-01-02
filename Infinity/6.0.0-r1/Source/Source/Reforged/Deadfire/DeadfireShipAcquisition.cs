using System;
using System.Collections;
using System.Collections.Generic;
using Game;
using Game.GameData;
using UnityEngine;

namespace UnityConsole.Reforged.Deadfire
{
    internal static class DeadfireShipAcquisition
    {
        private static readonly Guid[] ShipyardVessels =
        {
            new Guid("bbc9c7c8-085d-4f2c-b3d4-9922f5e17ef8"),
            new Guid("ad2b098c-250a-4f94-84c0-86c292f572bb"),
            new Guid("cff8bd36-b669-43c8-9d50-1a02d742c423"),
            new Guid("18faa923-cc32-48b9-9731-fe6ab0600c93")
        };

        internal const string CheckpointLabel = "Reforged checkpoint before acquiring a ship";

        internal sealed class Choice
        {
            internal Guid Id;
            internal string Name;
        }

        internal sealed class Preview
        {
            internal Player Player;
            internal ShipManager Manager;
            internal ShipConfiguration Active;
            internal ShipGameData Ship;
            internal int SceneLoads;
            internal string Name;
        }

        internal static IReadOnlyList<Choice> Read()
        {
            var rows = new List<Choice>();
            if (!TryReadContext(out ShipManager manager, out _, out _))
                return rows;
            foreach (Guid id in ShipyardVessels)
            {
                ShipGameData ship = ResourceManager.GetGameDataObject<ShipGameData>(id);
                if (TryReadShip(manager, ship, out string name))
                    rows.Add(new Choice { Id = id, Name = name });
            }
            return rows;
        }

        internal static bool TryPreview(Guid id, out Preview preview, out string error)
        {
            preview = null;
            if (!TryReadContext(out ShipManager manager, out ShipConfiguration active, out error))
                return false;
            ShipGameData ship = Array.IndexOf(ShipyardVessels, id) < 0 ? null : ResourceManager.GetGameDataObject<ShipGameData>(id);
            if (!TryReadShip(manager, ship, out string name))
                return Refuse("Choose an unowned shipyard vessel.", out error);
            preview = new Preview
            {
                Player = GameState.PlayerCharacter, Manager = manager, Active = active, Ship = ship,
                SceneLoads = GameState.NumSceneLoads, Name = name
            };
            return true;
        }

        internal static IEnumerator Acquire(Preview preview, Action<string> complete)
        {
            if (!SameContext(preview, out string refusal))
            {
                complete(refusal);
                yield break;
            }

            DeadfireTravelCheckpoint checkpoint = null;
            yield return DeadfireTravel.CreateCheckpoint(CheckpointLabel, (saved, error) =>
            {
                checkpoint = saved;
                refusal = error;
            });
            if (checkpoint == null)
            {
                complete(refusal ?? "Deadfire could not write a checkpoint.");
                yield break;
            }
            if (!SameContext(preview, out refusal))
            {
                complete(refusal);
                yield break;
            }

            string result;
            try
            {
                ShipConfiguration acquired = preview.Manager.AcquireShip(preview.Ship);
                bool verified = acquired != null && acquired.IsPlayerShip &&
                    ReferenceEquals(preview.Manager.GetPlayerShip(preview.Ship), acquired) &&
                    ReferenceEquals(preview.Manager.GetActivePlayerShip(), preview.Active);
                result = verified ? $"{preview.Name} added to your fleet. The prior fleet is in the checkpoint." :
                    "Deadfire did not confirm the acquisition. The prior fleet is in the checkpoint.";
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Reforged could not complete the ship acquisition: " + exception.GetType().Name);
                result = "Ship acquisition did not complete. The prior fleet is in the checkpoint.";
            }
            complete(result);
        }

        private static bool TryReadContext(out ShipManager manager, out ShipConfiguration active, out string error)
        {
            manager = null;
            active = null;
            if (!GameState.IsMainThread || DeadfireParty.ReadState() != DeadfirePartyState.Ready ||
                GameState.PlayerCharacter == null || GameState.InCombat || GameState.IsCutsceneOrConversationRunning() ||
                GameState.Option.TrialOfIron || ShipDuelManager.IsInCombatEncounter() ||
                DeadfireTravel.IsBusy || !DeadfireShipAccess.IsDockedInCurrentPort())
                return Refuse("Acquire a vessel while docked in your current port outside Trial of Iron.", out error);
            manager = ShipManager.Instance;
            active = manager?.GetActivePlayerShip();
            if (active == null || !active.IsPlayerShip || GlobalShipSettingsGameData.Instance == null)
                return Refuse("The current player fleet is unavailable.", out error);
            error = null;
            return true;
        }

        private static bool TryReadShip(ShipManager manager, ShipGameData ship, out string name)
        {
            name = null;
            if (Onyx.DataObject.IsNullOrEmpty(ship) || ship.ID == Guid.Empty || string.IsNullOrEmpty(ship.ShipPrefab) ||
                manager.GetPlayerShip(ship) != null)
                return false;
            name = ship.GetShipName();
            return !string.IsNullOrWhiteSpace(name) && !name.StartsWith("*", StringComparison.Ordinal);
        }

        private static bool SameContext(Preview preview, out string error)
        {
            if (!TryReadContext(out ShipManager manager, out ShipConfiguration active, out error))
                return false;
            if (!ReferenceEquals(manager, preview.Manager) || !ReferenceEquals(active, preview.Active) ||
                !ReferenceEquals(GameState.PlayerCharacter, preview.Player) || GameState.NumSceneLoads != preview.SceneLoads ||
                !TryReadShip(manager, preview.Ship, out _))
                return Refuse("The fleet or port changed. Review the available vessels.", out error);
            return true;
        }

        private static bool Refuse(string message, out string error)
        {
            error = message;
            return false;
        }
    }
}
