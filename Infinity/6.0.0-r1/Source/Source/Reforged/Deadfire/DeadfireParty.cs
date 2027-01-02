using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using Game;
using Game.GameData;
using Game.UI;
using UnityConsole.Reforged.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UnityConsole.Reforged.Deadfire
{
    internal enum DeadfirePartyState
    {
        Unavailable,
        Title,
        Loading,
        Ready
    }

    internal enum DeadfireCombatMode
    {
        Unknown,
        RealTimeWithPause,
        TurnBased
    }

    internal sealed class DeadfirePartyMember
    {
        internal DeadfirePartyMember(Guid? characterId, string name, int? level, float? currentHitPoints,
            float? maxHitPoints, float? uninjuredHitPoints, bool isDead, bool isPlayer)
        {
            CharacterId = characterId;
            Name = name;
            Level = level;
            CurrentHitPoints = currentHitPoints;
            MaxHitPoints = maxHitPoints;
            UninjuredHitPoints = uninjuredHitPoints;
            IsDead = isDead;
            IsPlayer = isPlayer;
        }

        internal Guid? CharacterId { get; }
        internal string Name { get; }
        internal int? Level { get; }
        internal float? CurrentHitPoints { get; }
        internal float? MaxHitPoints { get; }
        internal float? UninjuredHitPoints { get; }
        internal string HealthText => DeadfireParty.FormatHealth(CurrentHitPoints, MaxHitPoints, UninjuredHitPoints);
        internal bool IsDead { get; }
        internal bool IsPlayer { get; }
    }

    internal sealed class DeadfirePartySnapshot
    {
        internal DeadfirePartySnapshot(DeadfirePartyState state, DeadfireCombatMode mode, bool inCombat,
            IReadOnlyList<DeadfirePartyMember> members, int livePartyCount)
        {
            State = state;
            Mode = mode;
            InCombat = inCombat;
            Members = members;
            LivePartyCount = livePartyCount;
        }

        internal DeadfirePartyState State { get; }
        internal DeadfireCombatMode Mode { get; }
        internal bool InCombat { get; }
        internal IReadOnlyList<DeadfirePartyMember> Members { get; }
        internal int ActivePartyCount => Members.Count;
        internal int LivePartyCount { get; }
    }

    internal static class DeadfireParty
    {
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        private static readonly FieldInfo MutableNameInitialized =
            typeof(CharacterStatsMutable).GetField("m_initialized", PrivateInstance);
        private static readonly FieldInfo CachedMaxHealth =
            typeof(CharacterStats).GetField("m_cachedMaxHealth", PrivateInstance);
        private static readonly FieldInfo CachedUninjuredHealth =
            typeof(CharacterStats).GetField("m_cachedMaxHealthNoInjuries", PrivateInstance);
        private static readonly IReadOnlyList<DeadfirePartyMember> EmptyMembers = Array.Empty<DeadfirePartyMember>();

        // Invoke on Deadfire's Unity main thread.
        internal static DeadfirePartyState ReadState()
        {
            if (GameState.IsLoading || GameState.IsInSceneTransition)
                return DeadfirePartyState.Loading;
            if (UIMainMenuManager.InMainMenu)
                return DeadfirePartyState.Title;
            if (!GameState.IsInGameSession)
                return DeadfirePartyState.Unavailable;

            return SceneManager.GetActiveScene().isLoaded ? DeadfirePartyState.Ready : DeadfirePartyState.Loading;
        }

        internal static DeadfirePartySnapshot Read()
        {
            DeadfirePartyState state = ReadState();
            if (state != DeadfirePartyState.Ready)
                return new DeadfirePartySnapshot(state, DeadfireCombatMode.Unknown, false, EmptyMembers, 0);

            DeadfireCombatMode mode = ReadMode(GameState.Option);
            bool inCombat = GameState.InCombat;
            PartyManager manager = PartyManager.Instance;
            List<PartyMember> party = manager == null ? null : manager.GetActivePartyMembers();
            if (party == null || party.Count == 0)
                return new DeadfirePartySnapshot(state, mode, inCombat, EmptyMembers, 0);

            Player player = GameState.PlayerCharacter;
            var members = new List<DeadfirePartyMember>(party.Count);
            int livePartyCount = 0;
            foreach (PartyMember member in party)
            {
                if (member == null)
                    continue;

                try
                {
                    DeadfirePartyMember row = ReadMember(member, player);
                    members.Add(row);
                    if (!row.IsDead && row.CurrentHitPoints > 0f)
                        livePartyCount++;
                }
                catch (MissingReferenceException)
                {
                    // A departing member can outlive its Unity object in the active-party list.
                }
            }

            return new DeadfirePartySnapshot(state, mode, inCombat, members.AsReadOnly(), livePartyCount);
        }

        private static DeadfireCombatMode ReadMode(GameMode option)
        {
            if (option == null)
                return DeadfireCombatMode.Unknown;

            switch (option.TacticalMode)
            {
                case TacticalMode.Disabled: return DeadfireCombatMode.RealTimeWithPause;
                case TacticalMode.RoundBased: return DeadfireCombatMode.TurnBased;
                default: return DeadfireCombatMode.Unknown;
            }
        }

        private static DeadfirePartyMember ReadMember(PartyMember member, Player player)
        {
            CharacterStats stats = member.GetComponent<CharacterStats>();
            Health health = member.Health;
            Guid nativeId = stats != null ? stats.GetUniqueID() : Guid.Empty;
            int nativeLevel = stats != null ? stats.Level : 0;
            float? currentHitPoints = health != null ? Finite(health.CurrentHealth) : null;

            return new DeadfirePartyMember(nativeId != Guid.Empty ? (Guid?)nativeId : null,
                ReadName(stats), nativeLevel > 0 ? (int?)nativeLevel : null, currentHitPoints,
                EffectiveHealthCap(stats), UninjuredHealthCap(stats),
                health != null && health.IsDead, player != null && player.gameObject == member.gameObject);
        }

        // Reading the public getters can repopulate a cache and even add a status component.
        // A missing or invalidated cache is unknown until Deadfire refreshes it.
        private static float? ReadCap(CharacterStats stats, FieldInfo field) =>
            stats != null && field?.GetValue(stats) is float value && value > 0f ? Finite(value) : null;

        internal static float? EffectiveHealthCap(CharacterStats stats) => ReadCap(stats, CachedMaxHealth);
        internal static float? UninjuredHealthCap(CharacterStats stats) => ReadCap(stats, CachedUninjuredHealth);

        internal static string FormatHealth(float? current, float? maximum, float? uninjured)
        {
            if (!current.HasValue || !Finite(current.Value).HasValue)
                return OverlayLocalization.Text("party.hit-points-unavailable", "HP unavailable");

            string points = FormatPoints(current.Value);
            if (!(maximum > 0f) || float.IsInfinity(maximum.Value))
                return OverlayLocalization.Text("party.hit-points-current", "{0} HP · max —", points);

            float cap = maximum.Value;
            string text = OverlayLocalization.Text("party.hit-points", "{0} HP · max {1}", points, FormatPoints(cap));
            // Over-cap health can persist in a native save. Never clamp the displayed value or infer the cause.
            if (current.Value > cap)
                text += " · " + OverlayLocalization.Text("party.hit-points-excess", "+{0} over max", FormatPoints(current.Value - cap));
            if (uninjured > 0f && !float.IsInfinity(uninjured.Value) && uninjured.Value != cap)
                text += " · " + OverlayLocalization.Text("party.hit-points-uninjured", "uninjured {0}", FormatPoints(uninjured.Value));
            return text;
        }

        private static string FormatPoints(float value) =>
            value.ToString(value > 0f && value < 0.05f ? "G3" : "0.#", CultureInfo.CurrentCulture);

        private static string ReadName(CharacterStats stats)
        {
            if (stats == null)
                return "Unknown character";

            // On this build a mutable character's name getter invokes gameplay initialization until the flag is set.
            string name = stats is CharacterStatsMutable && !(MutableNameInitialized?.GetValue(stats) is bool ready && ready)
                ? stats.OverrideDisplayNameString
                : stats.GetName(Gender.Neuter);

            return string.IsNullOrWhiteSpace(name) || name == "*CharacterStats:no name set*"
                ? "Unknown character"
                : name;
        }

        private static float? Finite(float value)
        {
            return float.IsNaN(value) || float.IsInfinity(value) ? (float?)null : value;
        }
    }
}
