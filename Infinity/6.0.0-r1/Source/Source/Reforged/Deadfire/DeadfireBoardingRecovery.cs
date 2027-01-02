using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Game;
using Game.GameData;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UnityConsole.Reforged.Deadfire
{
    internal static class DeadfireBoardingRecovery
    {
        private static readonly Guid ShipEncounter = new Guid("5bb98353-93dc-4585-9280-620df1ccc94c");
        private static readonly Guid InjuryAfflictionType = new Guid("86a25ab7-5687-4205-8866-65767ad567c2");
        private static readonly Dictionary<Guid, string> DeckScenes = new Dictionary<Guid, string>
        {
            { new Guid("f0cfda6d-0134-418b-8d89-9e7779fce897"), "RM_WorldMap_Sea_01" },
            { new Guid("e9fc1034-011a-499c-abea-ff8a3fb97390"), "RM_WorldMap_Sea_05" },
            { new Guid("2f3fd98a-e69c-4177-84f1-bb8d26b79b59"), "RM_WorldMap_Sea_Rathun" }
        };
        private static readonly MethodInfo WriteHealth = BindHealthSetter();

        internal enum Recovery { Heal, Revive, Cleanse, Restore }

        internal sealed class Formation
        {
            internal readonly Context Context;
            internal readonly Actor[] Actors;
            internal readonly int Wounded, Fallen, Afflicted, NeedsRecovery;

            internal Formation(Context context, Actor[] actors)
            {
                Context = context;
                Actors = actors;
                Wounded = actors.Count(actor => actor.Needs(Recovery.Heal));
                Fallen = actors.Count(actor => actor.Needs(Recovery.Revive));
                Afflicted = actors.Count(actor => actor.Needs(Recovery.Cleanse));
                NeedsRecovery = actors.Count(actor => actor.Needs(Recovery.Restore));
            }
        }

        internal sealed class Preview
        {
            internal readonly Context Context;
            internal readonly Recovery Operation;
            internal readonly Actor[] Targets;

            internal Preview(Context context, Recovery operation, Actor[] targets)
            {
                Context = context;
                Operation = operation;
                Targets = targets;
            }

            internal int AllyCount => Targets.Count(actor => actor.Allied);
            internal int NeutralCount => Targets.Length - AllyCount;
            internal int WoundedCount => Targets.Count(actor => actor.Needs(Recovery.Heal));
            internal int FallenCount => Targets.Count(actor => actor.Needs(Recovery.Revive));
            internal int AfflictedCount => Targets.Count(actor => actor.Afflictions.Length != 0);
            internal int InjuredCount => Targets.Count(actor => actor.Wounds.Length != 0);
            internal bool CanUndoHealth => Operation == Recovery.Heal ||
                (Operation == Recovery.Restore && FallenCount == 0 && AfflictedCount == 0 && InjuredCount == 0);
        }

        internal sealed class Context
        {
            internal readonly Player Player;
            internal readonly Faction PlayerFaction;
            internal readonly WorldMapEncounterGameData Encounter;
            internal readonly ShipDuelState Duel;
            internal readonly ShipConfiguration Ship;
            internal readonly ShipConfiguration Opponent;
            internal readonly Scene Scene;
            internal readonly int SceneLoads;

            internal Context(Player player, Faction faction, WorldMapEncounterGameData encounter,
                ShipDuelState duel, ShipConfiguration ship, ShipConfiguration opponent, Scene scene)
            {
                Player = player;
                PlayerFaction = faction;
                Encounter = encounter;
                Duel = duel;
                Ship = ship;
                Opponent = opponent;
                Scene = scene;
                SceneLoads = GameState.NumSceneLoads;
            }

            internal bool Matches(Context other) => ReferenceEquals(Player, other.Player) &&
                ReferenceEquals(PlayerFaction, other.PlayerFaction) && ReferenceEquals(Encounter, other.Encounter) &&
                ReferenceEquals(Duel, other.Duel) && ReferenceEquals(Ship, other.Ship) && ReferenceEquals(Opponent, other.Opponent) &&
                Scene == other.Scene && SceneLoads == other.SceneLoads;
        }

        internal sealed class Actor
        {
            internal readonly Faction Faction;
            internal readonly Health Health;
            internal readonly StatusEffectManager Effects;
            internal readonly StatusEffectInstance[] Afflictions, Wounds;
            internal readonly float Current, Maximum;
            internal readonly bool Fallen, Allied;

            internal Actor(Faction faction, Health health, StatusEffectManager effects, bool allied)
            {
                Faction = faction;
                Health = health;
                Effects = effects;
                Current = health.CurrentHealth;
                Maximum = health.MaxHealth;
                Fallen = health.IsUnconsciousButNotDead;
                Allied = allied;
                Afflictions = effects == null ? Array.Empty<StatusEffectInstance>() :
                    effects.StatusEffects.Where(IsRemovableAffliction).ToArray();
                Wounds = effects == null ? Array.Empty<StatusEffectInstance>() :
                    effects.StatusEffects.Where(IsOrdinaryWound).ToArray();
            }

            internal bool Needs(Recovery operation)
            {
                switch (operation)
                {
                    case Recovery.Heal: return !Fallen && Current > 0f && Current < Maximum;
                    case Recovery.Revive: return Fallen && Current == 0f;
                    case Recovery.Cleanse: return !Fallen && Afflictions.Length > 0;
                    case Recovery.Restore: return Fallen ? Current == 0f : Current > 0f &&
                        (Current < Maximum || Afflictions.Length > 0 || Wounds.Length > 0);
                    default: return false;
                }
            }

            internal bool SameIdentity(Actor other) => other != null && ReferenceEquals(Faction, other.Faction) &&
                ReferenceEquals(Health, other.Health) && Allied == other.Allied;

            internal bool SameActor(Actor other) => SameIdentity(other) && Maximum.Equals(other.Maximum);

            internal bool Matches(Actor other, Recovery operation)
            {
                if (!SameActor(other) || Fallen != other.Fallen)
                    return false;
                if (operation != Recovery.Cleanse && !Current.Equals(other.Current))
                    return false;
                return (operation != Recovery.Cleanse && operation != Recovery.Restore) ||
                    (ReferenceEquals(Effects, other.Effects) && Afflictions.SequenceEqual(other.Afflictions) &&
                     (operation != Recovery.Restore || Wounds.SequenceEqual(other.Wounds)));
            }
        }

        internal static bool TryRead(out Formation formation)
        {
            formation = null;
            if (!TryContext(out Context context))
                return false;

            var enrolled = new HashSet<GameObject>(PartyManager.Instance.GetActivePartyMembers()
                .Where(member => member != null).Select(member => member.gameObject));
            enrolled.Add(context.PlayerFaction.gameObject);
            foreach (ShipCrewMember member in context.Ship.CrewLayout.GetAllCrewMembers())
            {
                if (member == null || member.Destroyed)
                    continue;
                GameObject crew = ShipCrewManager.Instance.GetCrewMemberObject(member);
                if (crew != null)
                    enrolled.Add(crew);
            }

            var actors = new List<Actor>();
            var observed = new HashSet<Health>();
            foreach (Faction faction in Faction.ActiveFactionComponents)
            {
                if (TryReadActor(context, enrolled, faction, out Actor actor) && observed.Add(actor.Health))
                    actors.Add(actor);
            }
            // A knocked-out party member can temporarily leave the native active-faction list.
            foreach (GameObject entry in enrolled)
            {
                if (TryReadActor(context, enrolled, entry.GetComponent<Faction>(), out Actor actor) && observed.Add(actor.Health))
                    actors.Add(actor);
            }
            formation = new Formation(context, actors.OrderBy(actor => actor.Health.GetInstanceID()).ToArray());
            return true;
        }

        internal static bool TryPreview(Recovery operation, out Preview preview, out string error)
        {
            preview = null;
            if (!TryRead(out Formation formation))
                return Refuse("Boarding recovery requires an active ship boarding battle.", out error);
            if ((operation == Recovery.Heal || operation == Recovery.Restore) && !HasExactHealthSetter())
                return Refuse("The native health edit is unavailable on this build.", out error);
            Actor[] targets = Array.FindAll(formation.Actors, actor => actor.Needs(operation));
            if (targets.Length == 0)
                return Refuse("Nobody eligible needs this recovery.", out error);
            preview = new Preview(formation.Context, operation, targets);
            error = null;
            return true;
        }

        internal static bool TryApply(Preview preview, out int recovered, out string error)
        {
            recovered = 0;
            if (preview == null || !TryPreview(preview.Operation, out Preview live, out _) || !preview.Context.Matches(live.Context) ||
                preview.Targets.Length != live.Targets.Length ||
                !preview.Targets.Zip(live.Targets, (before, after) => before.Matches(after, preview.Operation)).All(match => match))
                return Refuse("The boarding battle changed. Open a fresh recovery preview.", out error);

            if (preview.CanUndoHealth)
            {
                if (!TryChangeHealth(preview, true, out error))
                    return false;
                recovered = preview.Targets.Length;
                return true;
            }

            foreach (Actor expected in preview.Targets)
            {
                if (!TryFindActor(preview.Context, expected, out Actor actor) || !expected.Matches(actor, preview.Operation))
                    break;
                try
                {
                    if (!ApplyEventfulRecovery(preview.Context, actor, preview.Operation))
                        break;
                    recovered++;
                }
                catch (Exception exception)
                {
                    Debug.LogWarning("Reforged boarding recovery stopped: " + exception.GetType().Name);
                    break;
                }
            }
            if (recovered != preview.Targets.Length)
                return Refuse($"Recovered {recovered} of {preview.Targets.Length}. Review the current battle before continuing.", out error);
            error = null;
            return true;
        }

        internal static bool TryUndoHeal(Preview preview, out string error) => TryChangeHealth(preview, false, out error);

        internal static bool CanCreateCheckpoint() => GameState.IsMainThread && GameState.IsInGameSession &&
            !GameState.IsLoading && !GameState.IsInSceneTransition && !GameState.HasPendingMap && !GameState.InCombat &&
            GameState.Option?.TrialOfIron == false && ConversationManager.Instance?.IsConversationOrSIRunning() == false &&
            !Cutscene.CutsceneActive && !ShipDuelManager.IsInCombatEncounter() && !DeadfireTravel.IsBusy &&
            IsSailing() &&
            ShipManager.Instance?.GetActivePlayerShip()?.IsPlayerShip == true;

        internal static bool IsSailing() => WorldMapGlobal.IsWorldMapActive && GameState.Instance?.IsAtSea == true &&
            WorldMapPlayer.Instance?.CurrentTransitMode == WorldMapTransitMode.Sailing;

        private static bool ApplyEventfulRecovery(Context context, Actor actor, Recovery operation)
        {
            if (operation == Recovery.Cleanse)
                return ClearCombatEffects(context, actor, false);

            if (actor.Fallen)
            {
                actor.Health.Revive(context.PlayerFaction.gameObject);
                if (actor.Health == null || actor.Health.IsDeadOrUnconscious || actor.Health.CurrentHealth <= 0f)
                    return false;
            }
            if (operation == Recovery.Revive)
                return true;

            if (((actor.Afflictions.Length != 0 || actor.Wounds.Length != 0) && !ClearCombatEffects(context, actor, true)) ||
                !TryFindActor(context, actor, out Actor recovered) || recovered.Fallen || recovered.Current <= 0f)
                return false;
            return FinishRestore(recovered);
        }

        private static bool FinishRestore(Actor recovered)
        {
            // Use the actor reacquired after native effects settle. A surplus requires no edit.
            if (recovered == null || recovered.Health == null || recovered.Health.IsDeadOrUnconscious ||
                !Finite(recovered.Current) || recovered.Current <= 0f || !Finite(recovered.Maximum) ||
                recovered.Maximum < 1f || recovered.Health.CurrentHealth != recovered.Current ||
                recovered.Health.MaxHealth != recovered.Maximum)
                return false;
            if (recovered.Current >= recovered.Maximum)
                return true;
            SetHealth(recovered, recovered.Maximum);
            return recovered.Health.CurrentHealth.Equals(recovered.Maximum);
        }

        private static bool TryFindActor(Context expected, Actor actor, out Actor live)
        {
            live = null;
            if (!TryRead(out Formation current) || !expected.Matches(current.Context))
                return false;
            live = Array.Find(current.Actors, actor.SameIdentity);
            return live != null;
        }

        private static bool TryContext(out Context context)
        {
            context = null;
            if (!GameState.IsMainThread || !GameState.IsInGameSession || !GameState.InCombat || GameState.IsLoading ||
                GameState.IsInSceneTransition || Cutscene.CutsceneActive || ConversationManager.Instance?.IsConversationOrSIRunning() != false)
                return false;

            MapGameData map = GameState.Instance?.CurrentMap;
            Scene scene = SceneManager.GetActiveScene();
            if (map == null || !map.IsSeaMap || !scene.isLoaded || !DeckScenes.TryGetValue(map.ID, out string sceneName) ||
                !string.Equals(scene.name, sceneName, StringComparison.OrdinalIgnoreCase) || !ShipDuelManager.IsInDeckToDeckCombat())
                return false;

            var encounter = RandomEncounterManager.Instance?.ActiveEncounter;
            ShipDuelState duel = ShipDuelManager.Instance?.CurrentState;
            ShipConfiguration ship = ShipManager.Instance?.GetActivePlayerShip();
            ShipConfiguration opponent = duel?.Opponent?.Configuration;
            var player = GameState.PlayerCharacter;
            var faction = player == null ? null : player.GetComponent<Faction>();
            if (encounter == null || encounter.ScriptedInteraction?.ID != ShipEncounter || duel == null || duel.Distance != 0 ||
                ship == null || !ship.IsPlayerShip || ship.CrewLayout == null || !ReferenceEquals(duel.Player?.Configuration, ship) ||
                opponent == null || opponent.IsPlayerShip || faction == null || faction.RealTeam == null ||
                TeamManager.Instance == null || PartyManager.Instance == null || ShipCrewManager.Instance == null)
                return false;
            if (!MatchesEncounterMap(encounter, map))
                return false;
            context = new Context(player, faction, encounter, duel, ship, opponent, scene);
            return true;
        }

        private static bool MatchesEncounterMap(WorldMapEncounterGameData encounter, MapGameData map)
        {
            MapGameData overrideMap = encounter.OverrideMap;
            if (overrideMap != null && overrideMap.ID != Guid.Empty)
                return overrideMap.ID == map.ID;
            return encounter.Biome?.Maps?.Any(candidate => candidate != null && candidate.ID == map.ID) == true;
        }

        private static bool TryReadActor(Context context, HashSet<GameObject> enrolled, Faction faction, out Actor actor)
        {
            actor = null;
            if (faction == null || !faction.gameObject.activeInHierarchy || faction.IsDominated)
                return false;

            GameObject body = faction.gameObject;
            bool known = enrolled.Contains(body);
            if (!known && body.scene != context.Scene)
                return false;
            var stats = body.GetComponent<CharacterStats>();
            var health = body.GetComponent<Health>();
            if (stats == null || health == null || health.IsDead ||
                !Finite(health.CurrentHealth) || !Finite(health.MaxHealth) || health.MaxHealth < 1f)
                return false;

            Relationship effective = faction.GetRelationshipToPlayer();
            var realTeam = faction.RealTeam;
            Relationship underlying = realTeam == null ? Relationship.Neutral :
                TeamManager.Instance.GetRelationship(realTeam, context.PlayerFaction.RealTeam);
            if ((effective != Relationship.Friendly && effective != Relationship.Neutral) ||
                (underlying != Relationship.Friendly && underlying != Relationship.Neutral) ||
                (!known && realTeam == null))
                return false;
            actor = new Actor(faction, health, stats.StatusEffectManager, known || effective == Relationship.Friendly);
            return true;
        }

        private static bool TryChangeHealth(Preview preview, bool apply, out string error)
        {
            if (preview == null || !preview.CanUndoHealth || !HasExactHealthSetter() ||
                !TryRead(out Formation live) || !preview.Context.Matches(live.Context))
                return Refuse("The boarding state changed. This health edit is unavailable.", out error);
            foreach (Actor expected in preview.Targets)
            {
                Actor actor = Array.Find(live.Actors, candidate => ReferenceEquals(candidate.Health, expected.Health));
                if (!expected.SameActor(actor) || actor.Fallen || !actor.Current.Equals(apply ? expected.Current : expected.Maximum))
                    return Refuse("An affected character changed. Review their current health.", out error);
            }

            var attempted = new List<Actor>();
            try
            {
                foreach (Actor target in preview.Targets)
                {
                    attempted.Add(target);
                    SetHealth(target, apply ? target.Maximum : target.Current);
                }
                error = null;
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Reforged boarding health edit stopped: " + exception.GetType().Name);
                bool restored = true;
                foreach (Actor target in attempted)
                {
                    try { SetHealth(target, apply ? target.Current : target.Maximum); }
                    catch (Exception) { restored = false; }
                }
                return Refuse(restored ? "Deadfire declined this health edit. The original health was restored."
                    : "Deadfire could not restore part of the health edit. Review the current battle.", out error);
            }
        }

        private static bool HasExactHealthSetter() => WriteHealth != null;

        private static MethodInfo BindHealthSetter()
        {
            const BindingFlags members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            Type health = typeof(Health);
            try
            {
                MethodInfo method = health.GetMethod("set_m_currentHealth", members, null, new[] { typeof(float) }, null);
                byte[] code = method?.GetMethodBody()?.GetILAsByteArray();
                // Require ldarg.0, ldfld <native health record>, ldarg.1, stfld <native current health>, ret.
                if (method == null || method.ReturnType != typeof(void) || code == null || code.Length != 13 ||
                    code[0] != 0x02 || code[1] != 0x7b || code[6] != 0x03 || code[7] != 0x7d || code[12] != 0x2a)
                    return null;

                FieldInfo record = method.Module.ResolveField(BitConverter.ToInt32(code, 2));
                FieldInfo value = method.Module.ResolveField(BitConverter.ToInt32(code, 8));
                return record.DeclaringType == health && record.Name == "m_persistentHealth" &&
                    value.DeclaringType == record.FieldType && value.Name == "m_currentHealth" && value.FieldType == typeof(float)
                    ? method : null;
            }
            catch (Exception error)
            {
                Debug.LogWarning("Reforged could not validate the native boarding health setter: " + error.GetType().Name);
                return null;
            }
        }

        private static void SetHealth(Actor actor, float value)
        {
            if (!Finite(value) || value <= 0f)
                throw new InvalidOperationException("Boarding healing requires a finite positive health value.");
            // The native field setter preserves the regeneration timer and emits no damage events.
            WriteHealth.Invoke(actor.Health, new object[] { value });
            if (!actor.Health.CurrentHealth.Equals(value))
                throw new InvalidOperationException("Native health did not match the requested value.");
        }

        private static bool IsRemovableAffliction(StatusEffectInstance effect)
        {
            if (effect == null || !effect.IsTypedAffliction || effect.GameData == null || !effect.GameData.IsHostile ||
                (effect.DurationType != StatusEffectDurationType.UseDurationTime &&
                 effect.DurationType != StatusEffectDurationType.UseDurationTimeUnadjusted))
                return false;
            var references = GlobalReferencesGameData.Instance;
            return references != null && references.SevereInjuryKeyword != null && references.InjuryKeywords != null &&
                !effect.HasKeyword(references.SevereInjuryKeyword) &&
                !references.InjuryKeywords.Any(keyword => keyword != null && effect.HasKeyword(keyword));
        }

        private static bool IsOrdinaryWound(StatusEffectInstance effect)
        {
            var references = GlobalReferencesGameData.Instance;
            return effect != null && effect.GameData is AfflictionGameData wound && wound.IsHostile &&
                wound.AfflictionTypeID == InjuryAfflictionType && effect.DurationType == StatusEffectDurationType.Infinite &&
                references?.SevereInjuryKeyword != null && !effect.HasKeyword(references.SevereInjuryKeyword) &&
                references.InjuryKeywords?.Any(keyword => keyword != null && effect.HasKeyword(keyword)) == true &&
                references.DamageTypeInjuries?.Any(set => set?.Injuries?.Any(item => item != null && item.ID == wound.ID) == true) == true;
        }

        private static bool ClearCombatEffects(Context expected, Actor actor, bool includeWounds)
        {
            var planned = includeWounds ? actor.Afflictions.Concat(actor.Wounds).ToArray() : actor.Afflictions;
            foreach (StatusEffectInstance effect in planned)
            {
                if (!TryFindActor(expected, actor, out Actor live) || live.Fallen || !ReferenceEquals(live.Effects, actor.Effects))
                    return false;
                if (live.Effects.StatusEffects.Contains(effect) &&
                    (!(live.Afflictions.Contains(effect) || (includeWounds && live.Wounds.Contains(effect))) ||
                     !live.Effects.ClearStatusEffect(effect, false, true, false)))
                    return false;
            }
            if (actor.Effects == null || planned.Any(actor.Effects.StatusEffects.Contains))
                return false;
            if (includeWounds && actor.Wounds.Length != 0)
            {
                actor.Health.ResetCachedStats();
                var animation = actor.Health.GetComponent<AnimationController>();
                if (animation != null)
                    animation.InjuryCount = actor.Health.CountInjuries();
            }
            return true;
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private static bool Refuse(string reason, out string error)
        {
            error = reason;
            return false;
        }
    }
}
