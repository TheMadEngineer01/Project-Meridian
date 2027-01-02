using System;
using System.Collections.Generic;
using System.Reflection;
using Game;
using Game.GameData;
using UnityEngine;

namespace UnityConsole.Reforged.Deadfire
{
    internal static class DeadfireMapTraversal
    {
        internal enum Setting
        {
            Walking, Sailing, ShallowWater, WalkingFog, SailingFog,
            WalkingDiscovery, SailingDiscovery, WalkingIdentify, SailingIdentify
        }

        private const BindingFlags Properties = BindingFlags.Instance | BindingFlags.Public;
        private static readonly PropertyInfo[] Settings =
        {
            typeof(WorldMapSettings).GetProperty(nameof(WorldMapSettings.BaseWalkSpeed), Properties),
            typeof(WorldMapSettings).GetProperty(nameof(WorldMapSettings.BaseSailSpeed), Properties),
            typeof(WorldMapSettings).GetProperty(nameof(WorldMapSettings.ShallowWaterSpeedMultiplier), Properties)
        };
        private static readonly PropertyInfo WalkingRadius = typeof(WorldMapTransitModeValues)
            .GetProperty(nameof(WorldMapTransitModeValues.Walking), Properties);
        private static readonly PropertyInfo SailingRadius = typeof(WorldMapTransitModeValues)
            .GetProperty(nameof(WorldMapTransitModeValues.Sailing), Properties);
        private static readonly FieldInfo PersistentPlayer = typeof(Player)
            .GetField("m_persistentPlayer", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);

        private static readonly Dictionary<Setting, Adjustment> SessionChanges = new Dictionary<Setting, Adjustment>();
        private static Guid modifiedSession;

        internal sealed class Adjustment
        {
            internal GameState Game;
            internal Player Player;
            internal object Source;
            internal PropertyInfo Accessor;
            internal Setting Target;
            internal Guid SessionId;
            internal int SceneLoads;
            internal float Before, After;
        }

        internal static bool TryRead(Setting setting, out float value, out string error)
        {
            value = 0f;
            if (!TryCapture(setting, out Adjustment state, out error))
                return false;
            value = state.Before;
            return true;
        }

        internal static bool TryPreview(Setting setting, float proposed, out Adjustment preview, out string error)
        {
            preview = null;
            bool radius = setting >= Setting.WalkingFog;
            float minimum = radius ? 0f : 0.1f;
            float maximum = radius ? IsSailingRadius(setting) ? 50f : 20f : setting == Setting.ShallowWater ? 5f : 10f;
            if (float.IsNaN(proposed) || float.IsInfinity(proposed) || proposed < minimum || proposed > maximum)
                return Refuse($"Enter a value from {minimum} through {maximum}.", out error);
            if (!TryCapture(setting, out Adjustment state, out error))
                return false;
            if (state.Before.Equals(proposed))
                return Refuse("That traversal value is already active.", out error);
            preview = state;
            preview.After = proposed;
            return true;
        }

        internal static bool TryApply(Adjustment preview, out string error) => TryWrite(preview, preview.Before, preview.After, out error);
        internal static bool TryUndo(Adjustment preview, out string error) => TryWrite(preview, preview.After, preview.Before, out error);

        internal static bool TryRestoreBeforeCheckpoint(Adjustment preview, out string error)
        {
            if (preview == null || preview.Target < Setting.WalkingFog || preview.After <= preview.Before)
                return Refuse("The checkpoint has no expanded map radius to restore.", out error);
            AdvanceSession();
            if (!TryCapture(preview.Target, out Adjustment current, out error, false))
                return false;
            if (current.SessionId != preview.SessionId || !ReferenceEquals(current.Source, preview.Source))
                return Refuse("The playthrough or radius setting changed after the checkpoint.", out error);

            bool tracked = SessionChanges.TryGetValue(preview.Target, out Adjustment owned) &&
                owned.SessionId == current.SessionId && ReferenceEquals(owned.Source, current.Source);
            if (current.Before.Equals(preview.Before))
            {
                if (tracked && owned.After.Equals(preview.After))
                    RecordSessionValue(owned, current.Before);
                return true;
            }
            if (!tracked || !owned.After.Equals(current.Before))
                return Refuse("Another edit changed the map radius. Restore its earlier value before reloading the checkpoint.", out error);
            return TryCommit(current, preview.Before, out error);
        }

        internal static void Reset()
        {
            foreach (Adjustment change in SessionChanges.Values)
            {
                PropertyInfo property = change.Accessor;
                try
                {
                    if (((float)property.GetValue(change.Source, null)).Equals(change.After))
                        property.GetSetMethod(true).Invoke(change.Source, new object[] { change.Before });
                }
                catch (Exception exception)
                {
                    Debug.LogWarning("Reforged could not restore a world-map traversal setting: " + exception.GetType().Name);
                }
            }
            SessionChanges.Clear();
            modifiedSession = Guid.Empty;
        }

        internal static void AdvanceSession()
        {
            if (modifiedSession == Guid.Empty || GameState.IsLoading || GameState.IsInSceneTransition ||
                !GameState.IsInGameSession)
                return;
            Player player = GameState.PlayerCharacter;
            // Unity can retain a destroyed wrapper or expose a Player before its save data is installed.
            if (player == null || PersistentPlayer?.GetValue(player) == null)
                return;
            Guid current = player.SessionID;
            if (current != Guid.Empty && current != modifiedSession)
                Reset();
        }

        private static bool TryCapture(Setting setting, out Adjustment state, out string error, bool requireWorldMap = true)
        {
            state = null;
            if (setting < Setting.Walking || setting > Setting.SailingIdentify)
                return Refuse("That native traversal setting is unavailable.", out error);
            if (!GameState.IsMainThread || !GameState.IsInGameSession || GameState.Instance == null ||
                GameState.InCombat || GameState.IsLoading ||
                GameState.IsInSceneTransition || GameState.IsCutsceneOrConversationRunning() || ShipDuelManager.IsInCombatEncounter() ||
                (requireWorldMap && (!WorldMapGlobal.IsWorldMapActive || WorldMapPlayer.Instance == null)))
                return Refuse(requireWorldMap ? "Open the world map outside combat or scripted interactions." :
                    "Wait for the current playthrough to settle before restoring the map radius.", out error);
            Player player = GameState.PlayerCharacter;
            if (player == null || PersistentPlayer?.GetValue(player) == null || player.SessionID == Guid.Empty)
                return Refuse("Wait for Deadfire to finish loading the playthrough.", out error);
            WorldMapSettings source = GlobalGameSettingsGameData.Instance?.WorldMapSettings;
            if (source == null || ReferenceEquals(source, WorldMapSettings.Empty))
                return Refuse("The world-map traversal settings are unavailable.", out error);
            object target = source;
            PropertyInfo property = setting >= Setting.WalkingFog
                ? IsSailingRadius(setting) ? SailingRadius : WalkingRadius
                : Settings[(int)setting];
            switch (setting)
            {
                case Setting.WalkingFog:
                case Setting.SailingFog: target = source.PlayerFogRevealRadius; break;
                case Setting.WalkingDiscovery:
                case Setting.SailingDiscovery: target = source.DiscoveryRadius; break;
                case Setting.WalkingIdentify:
                case Setting.SailingIdentify: target = source.IdentifyRadius; break;
            }
            if (target == null || property?.GetSetMethod(true) == null)
                return Refuse("That native traversal setting is unavailable.", out error);
            float value = (float)property.GetValue(target, null);
            if (float.IsNaN(value) || float.IsInfinity(value) || value < 0f || (value == 0f && setting < Setting.WalkingFog))
                return Refuse("Deadfire returned an invalid world-map setting.", out error);
            state = new Adjustment
            {
                Source = target, Accessor = property, Game = GameState.Instance, Player = player,
                SessionId = player.SessionID,
                SceneLoads = GameState.NumSceneLoads, Target = setting, Before = value
            };
            error = null;
            return true;
        }

        private static bool TryWrite(Adjustment change, float expected, float value, out string error)
        {
            AdvanceSession();
            if (!TryCapture(change.Target, out Adjustment current, out error))
                return false;
            if (!ReferenceEquals(change.Source, current.Source) || !ReferenceEquals(change.Game, current.Game) ||
                !ReferenceEquals(change.Player, current.Player) || change.SceneLoads != current.SceneLoads ||
                !current.Before.Equals(expected))
                return Refuse("The map or traversal setting changed. Review its current value.", out error);
            return TryCommit(current, value, out error);
        }

        private static bool TryCommit(Adjustment current, float value, out string error)
        {
            PropertyInfo property = current.Accessor;
            MethodInfo setter = property.GetSetMethod(true);
            try
            {
                setter.Invoke(current.Source, new object[] { value });
                if (((float)property.GetValue(current.Source, null)).Equals(value))
                {
                    if (!SessionChanges.TryGetValue(current.Target, out Adjustment session) ||
                        session.SessionId != current.SessionId || !ReferenceEquals(session.Source, current.Source) ||
                        !session.After.Equals(current.Before))
                    {
                        session = current;
                        SessionChanges[current.Target] = session;
                    }
                    RecordSessionValue(session, value);
                    error = null;
                    return true;
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Reforged could not edit a world-map traversal setting: " + exception.GetType().Name);
            }
            try { setter.Invoke(current.Source, new object[] { current.Before }); }
            catch (Exception exception)
            {
                Debug.LogWarning("Reforged could not roll back a world-map traversal setting: " + exception.GetType().Name);
            }
            return Refuse("Deadfire did not confirm the traversal adjustment.", out error);
        }

        private static void RecordSessionValue(Adjustment original, float value)
        {
            if (original.Before.Equals(value))
                SessionChanges.Remove(original.Target);
            else
                original.After = value;
            modifiedSession = SessionChanges.Count == 0 ? Guid.Empty : original.SessionId;
        }

        private static bool IsSailingRadius(Setting setting) =>
            setting == Setting.SailingFog || setting == Setting.SailingDiscovery || setting == Setting.SailingIdentify;

        private static bool Refuse(string message, out string error)
        {
            error = message;
            return false;
        }
    }
}
