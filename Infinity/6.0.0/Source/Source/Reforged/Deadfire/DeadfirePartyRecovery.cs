using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Game;
using Game.GameData;
using Onyx;
using UnityEngine;

namespace UnityConsole.Reforged.Deadfire
{
    internal sealed class DeadfirePartyAutoHeal
    {
        private Player player;
        private Guid session;
        private float nextTick;

        internal bool Enabled
        {
            get
            {
                if (player == null)
                {
                    Stop();
                    return false;
                }
                DeadfirePartyState state = DeadfireParty.ReadState();
                if (state != DeadfirePartyState.Loading && (state != DeadfirePartyState.Ready ||
                    !ReferenceEquals(player, GameState.PlayerCharacter) || player.SessionID != session))
                    Stop();
                return player != null;
            }
        }

        internal bool Set(bool enabled)
        {
            if (!enabled)
            {
                Stop();
                return true;
            }
            Player current = GameState.PlayerCharacter;
            if (DeadfireParty.ReadState() != DeadfirePartyState.Ready || current == null || current.SessionID == Guid.Empty)
                return false;
            player = current;
            session = current.SessionID;
            nextTick = Time.realtimeSinceStartup + 1f;
            return true;
        }

        internal void Stop()
        {
            player = null;
            session = Guid.Empty;
        }

        internal void Tick()
        {
            if (!Enabled || DeadfireParty.ReadState() != DeadfirePartyState.Ready || !GameState.InCombat || Cutscene.CutsceneActive ||
                (ConversationManager.Instance != null && ConversationManager.Instance.IsConversationOrSIRunning()) ||
                PartyManager.Instance == null || Time.timeScale <= 0f || Time.realtimeSinceStartup < nextTick)
                return;
            nextTick = Time.realtimeSinceStartup + 1f;
            try
            {
                var members = PartyManager.Instance.GetActivePrimaryPartyMembers();
                if (members == null)
                    return;
                foreach (PartyMember member in members)
                {
                    if (member != null && PartyManager.IsControllablePartyMember(member) &&
                        member.Health != null && !member.Health.IsDeadOrUnconscious &&
                        member.Health.CurrentHealth > 0f && member.Health.CurrentHealth < member.Health.MaxHealth * ToolkitProfile.Current.Factor(ToolkitProfile.Rule.HealBelow))
                        DeadfireCharacter.SetPositiveHealth(member.Health, member.Health.MaxHealth);
                }
            }
            catch (Exception exception)
            {
                Stop();
                Debug.LogWarning("Reforged paused automatic party healing: " + exception.GetType().Name);
            }
        }
    }

    internal static partial class DeadfireCharacter
    {
        private static readonly Guid InjuryType = new Guid("86a25ab7-5687-4205-8866-65767ad567c2");
        private const BindingFlags PrivateMembers = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        private static readonly FieldInfo TargetableFlag = typeof(Health).GetField("m_canBeTargeted", PrivateMembers);
        private static readonly MethodInfo WriteHealthValue = typeof(Health).GetProperty("CurrentHealth",
            BindingFlags.Public | PrivateMembers)?.GetSetMethod(true);
        private static readonly PropertyInfo SpellCastsUsed = typeof(CharacterStats).GetProperty("SpellCastsUsed", PrivateMembers);

        private static void AddRecoveryFields(List<Field> fields, DeadfirePartyAutoHeal autoHeal)
        {
            fields.Add(new Field("Restore health", "Heal this living party member. Undo is available while the restored health is unchanged.",
                HealthSummary, HealChoices, allowCombat: true));
            fields.Add(new Field("Wake unconscious member", "Use native revival on an unconscious member and restore full health.",
                HealthSummary, WakeChoices, admit: CanWake));
            fields.Add(new Field("Heal wounds and afflictions", "Remove ordinary native wounds and stand-alone afflictions, then restore health.",
                character => EffectSummary(character.StatusEffectManager), CleanseChoices));
            fields.Add(new Field("Restore ability resources", "Reset spent spell casts, class resources, Empower and cooldowns, and refill accrued resources.",
                ResourceSummary, ResourceChoices));
            fields.Add(new Field("Recover active party", "Wake and heal the active primary party, remove supported wounds and afflictions, and refill ability resources.",
                PartyRecoverySummary, PartyRecoveryChoices, admit: character => IsConscious(character) || CanWake(character)));
            if (TargetableFlag?.FieldType == typeof(bool))
                fields.Add(new Field("Targetability", "Change the character's base targetable flag in this scene. Native targeting rules still apply.",
                    character => Targetable(character) ? "Can be targeted" : "Untargetable",
                    character => FlagChoices(character, Targetable, SetTargetable, "Can be targeted", "Untargetable"),
                    allowCombat: true));
            fields.Add(new Field("Damage protection", "Change native invulnerability in the current session.",
                character => ReadInvulnerable(character) ? "Invulnerable" : "Can take damage",
                character => FlagChoices(character, ReadInvulnerable, SetInvulnerable, "Invulnerable", "Can take damage"),
                allowCombat: true));
            if (autoHeal != null)
                fields.Add(new Field("Automatic party healing", "Heal living primary party members every second in unpaused combat, even when Reforged is closed. Toggle off to stop. Ends when you leave this session.",
                    character => autoHeal.Enabled ? "Enabled" : "Disabled",
                    character => FlagChoices(character, _ => autoHeal.Enabled, (_, enabled) => autoHeal.Set(enabled),
                        "Enable automatic healing", "Disable automatic healing"), allowCombat: true));
        }

        private static bool Targetable(CharacterStatsMutable character) =>
            Equals(TargetableFlag.GetValue(character.GetComponent<Health>()), true);

        private static bool SetTargetable(CharacterStatsMutable character, bool value)
        {
            TargetableFlag.SetValue(character.GetComponent<Health>(), value);
            return Targetable(character) == value;
        }

        private static bool ReadInvulnerable(CharacterStatsMutable character) => character.GetComponent<Health>().Invulnerable;

        private static bool SetInvulnerable(CharacterStatsMutable character, bool value)
        {
            character.GetComponent<Health>().Invulnerable = value;
            return ReadInvulnerable(character) == value;
        }

        private static IReadOnlyList<Choice> FlagChoices(CharacterStatsMutable character, Func<CharacterStatsMutable, bool> read,
            Func<CharacterStatsMutable, bool, bool> write, string on, string off)
        {
            bool previous = read(character);
            return new[] { new Choice(previous ? off : on, previous ? "off" : "on",
                target => read(target) == previous && write(target, !previous),
                target => read(target) == !previous && write(target, previous)) };
        }

        internal static bool IsHealthField(Field field) => field != null && field.ReadExtra == HealthSummary;

        private static string HealthSummary(CharacterStatsMutable character)
        {
            Health health = character.GetComponent<Health>();
            if (health.IsUnconsciousButNotDead)
                return "Unconscious";
            return DeadfireParty.FormatHealth(health.CurrentHealth, DeadfireParty.EffectiveHealthCap(character),
                DeadfireParty.UninjuredHealthCap(character));
        }

        private static string HealthIdentity(float current, float maximum) =>
            current.ToString("R", CultureInfo.InvariantCulture) + "/" + maximum.ToString("R", CultureInfo.InvariantCulture);

        private static IReadOnlyList<Choice> HealChoices(CharacterStatsMutable character)
        {
            Health health = character.GetComponent<Health>();
            float before = health.CurrentHealth;
            float? cached = DeadfireParty.EffectiveHealthCap(character);
            if (WriteHealthValue == null || !(before > 0f && before < cached))
                return Array.Empty<Choice>();
            float maximum = cached.Value;
            return new[] { new Choice("Heal to " + maximum.ToString("0.##", CultureInfo.InvariantCulture) + " HP", HealthIdentity(before, maximum),
                target => health == target.GetComponent<Health>() && health.CurrentHealth == before && health.MaxHealth == maximum &&
                    SetPositiveHealth(health, maximum),
                target => health == target.GetComponent<Health>() && health.CurrentHealth == maximum && health.MaxHealth == maximum &&
                    SetPositiveHealth(health, before)) };
        }

        internal static bool SetPositiveHealth(Health health, float value)
        {
            if (WriteHealthValue == null || health == null || health.IsDeadOrUnconscious || value <= 0f ||
                float.IsNaN(value) || float.IsInfinity(value) || value > health.MaxHealth)
                return false;
            WriteHealthValue.Invoke(health, new object[] { value });
            return health.CurrentHealth == value;
        }

        // Use the post-revival or post-cleanse maximum. Healing never spends an existing surplus.
        // The separate exact setter remains available for conditional Undo.
        internal static bool TopUpHealth(Health health)
        {
            if (health == null || health.IsDeadOrUnconscious)
                return false;
            float maximum = health.MaxHealth;
            float current = health.CurrentHealth;
            if (!(maximum > 0f && current > 0f) || float.IsInfinity(maximum) || float.IsInfinity(current))
                return false;
            return current >= maximum || SetPositiveHealth(health, maximum);
        }

        private static bool CanWake(CharacterStatsMutable character)
        {
            Health health = character.GetComponent<Health>();
            return health != null && health.IsUnconsciousButNotDead && !health.IsDead;
        }

        private static IReadOnlyList<Choice> WakeChoices(CharacterStatsMutable character) =>
            new[] { new Choice("Wake and heal", "wake", WakeMember) };

        private static bool WakeMember(CharacterStatsMutable character)
        {
            Health health = character.GetComponent<Health>();
            if (!CanWake(character))
                return false;
            health.Revive(character.gameObject);
            return TopUpHealth(health);
        }

        private static bool Clearable(StatusEffectInstance effect)
        {
            if (effect == null || !effect.IsApplied || effect.IsExpired || !effect.IsTypedAffliction ||
                !(effect.GameData is AfflictionGameData affliction) || !affliction.IsHostile ||
                effect.ParentEffect != null || effect.StackedParent != null || effect.StackCount > 1)
                return false;
            var references = GlobalReferencesGameData.Instance;
            if (references?.SevereInjuryKeyword == null || references.InjuryKeywords == null ||
                effect.HasKeyword(references.SevereInjuryKeyword))
                return false;
            bool injury = references.InjuryKeywords.Any(keyword => keyword != null && effect.HasKeyword(keyword));
            if (!injury)
                return effect.DurationType == StatusEffectDurationType.UseDurationTime ||
                    effect.DurationType == StatusEffectDurationType.UseDurationTimeUnadjusted;
            return affliction.AfflictionTypeID == InjuryType && effect.DurationType == StatusEffectDurationType.Infinite &&
                references.DamageTypeInjuries?.Any(set => set?.Injuries?.Any(item => item != null && item.ID == affliction.ID) == true) == true;
        }

        private static StatusEffectInstance[] ReadEffects(StatusEffectManager effects) =>
            effects?.StatusEffects.Where(Clearable).ToArray() ?? Array.Empty<StatusEffectInstance>();

        private static string EffectSummary(StatusEffectManager effects) => ReadEffects(effects).Length + " supported effects";

        private static IReadOnlyList<Choice> RemoveEffectChoices(CharacterStatsMutable character)
        {
            StatusEffectManager manager = character.StatusEffectManager;
            return Ordered(ReadEffects(manager).Select(effect => new Choice(effect.GetName(character.Gender),
                effect.GetUniqueID().ToString(), target => target.StatusEffectManager == manager && ClearEffect(target, effect))));
        }

        private static bool ClearEffect(CharacterStatsMutable character, StatusEffectInstance effect)
        {
            StatusEffectManager manager = character.StatusEffectManager;
            if (manager == null || !Clearable(effect) || !manager.StatusEffects.Contains(effect) ||
                !manager.ClearStatusEffect(effect, false, true, false) || manager.StatusEffects.Contains(effect))
                return false;
            Health health = character.GetComponent<Health>();
            health.ResetCachedStats();
            AnimationController animation = character.GetComponent<AnimationController>();
            if (animation != null)
                animation.InjuryCount = health.CountInjuries();
            return true;
        }

        private static IReadOnlyList<Choice> CleanseChoices(CharacterStatsMutable character)
        {
            StatusEffectInstance[] effects = ReadEffects(character.StatusEffectManager);
            return effects.Length == 0 ? Array.Empty<Choice>() :
                new[] { new Choice("Clear effects and heal", string.Join("/", effects.Select(effect => effect.GetUniqueID())),
                    target => RemoveCurrentEffects(target, effects) &&
                        TopUpHealth(target.GetComponent<Health>())) };
        }

        private static bool RemoveCurrentEffects(CharacterStatsMutable character, StatusEffectInstance[] effects)
        {
            foreach (StatusEffectInstance effect in effects)
                if (!ClearEffect(character, effect))
                    return false;
            return true;
        }

        private static AccruedResourceTrait[] Traits(CharacterStatsMutable character) =>
            character.AbilityList?.Abilities.OfType<AccruedResourceTrait>().ToArray() ?? Array.Empty<AccruedResourceTrait>();

        private static bool HasSpentSpellCasts(CharacterStatsMutable character)
        {
            if (!(SpellCastsUsed?.GetValue(character) is Dictionary<CharacterClassGameData, IntArray> counts))
                return false;
            foreach (IntArray levels in counts.Values)
                for (int level = 0; levels != null && level < levels.Length; level++)
                    if (levels[level] > 0)
                        return true;
            return false;
        }

        private static int MissingResource(AccruedResourceTrait trait)
        {
            int maximum = trait.GetResourceMax().Value;
            // FocusTrait.ValidateFocus clamps out-of-combat Focus to its fractional
            // starting value. Test and refill against that same native ceiling.
            if (trait is FocusTrait focus && !GameState.InCombat && focus.FocusTraitData != null)
            {
                float starting = maximum * focus.FocusTraitData.StartingFocusRatio;
                return Mathf.CeilToInt(Mathf.Max(0f, starting - focus.Focus));
            }
            return maximum - trait.GetResource().Value;
        }

        private static bool ResourcesSpent(CharacterStatsMutable character) =>
            character.EmpowerPoints.Value < character.MaxEmpowerPoints.Value ||
            character.EmpowerPointsForEncounter.Value <
                System.Math.Min(character.MaxEmpowerPoints.Value, character.MaxEmpowerPointsPerEncounter.Value) ||
            character.GetClasses().Any(playerClass => character.GetPowerPointsUsed(playerClass) > 0) ||
            HasSpentSpellCasts(character) || character.RecoveryTimer > 0f || character.CurrentGrimoireCooldown > 0f ||
            Traits(character).Any(trait => MissingResource(trait) > 0);

        private static string ResourceSummary(CharacterStatsMutable character) =>
            ResourcesSpent(character) ? "Resources or cooldowns can be restored" : "Resources ready";

        private static IReadOnlyList<Choice> ResourceChoices(CharacterStatsMutable character) =>
            character.AbilityList == null || SpellCastsUsed == null || !ResourcesSpent(character) ? Array.Empty<Choice>() :
                new[] { new Choice("Refill counters and clear cooldowns", "resources", RestoreResources) };

        private static bool RestoreResources(CharacterStatsMutable character)
        {
            character.ResetClassAbilityPoolPoints();
            character.ResetSpellCastCounts();
            character.ResetEmpower();
            if (character.EmpowerPoints.Value < character.MaxEmpowerPoints.Value)
                character.EmpowerPoints = character.MaxEmpowerPoints;
            character.RecoveryTimer = 0f;
            character.CurrentGrimoireCooldown = 0f;
            foreach (AccruedResourceTrait trait in Traits(character))
            {
                int missing = MissingResource(trait);
                if (missing > 0)
                    trait.RestoreResource(new OnyxInt(missing));
            }
            return !ResourcesSpent(character);
        }

        private static CharacterStatsMutable[] RecoveryParty()
        {
            List<PartyMember> members = PartyManager.Instance?.GetActivePrimaryPartyMembers();
            if (members == null)
                return Array.Empty<CharacterStatsMutable>();
            return members.Where(member => member != null && member.Health != null && !member.Health.IsDead)
                .Select(member => member.GetComponent<CharacterStatsMutable>())
                .Where(stats => stats != null && (IsConscious(stats) || CanWake(stats)) && stats.AbilityList != null)
                .ToArray();
        }

        private static string PartyRecoverySummary(CharacterStatsMutable selected) =>
            RecoveryParty().Length + " living or revivable primary party members";

        private static IReadOnlyList<Choice> PartyRecoveryChoices(CharacterStatsMutable selected)
        {
            CharacterStatsMutable[] party = RecoveryParty();
            return party.Length == 0 ? Array.Empty<Choice>() : new[] { new Choice("Recover " + party.Length + " party members",
                string.Join("/", party.Select(member => member.GetUniqueID())), _ => RecoverParty(party)) };
        }

        private static bool RecoverParty(CharacterStatsMutable[] party)
        {
            foreach (CharacterStatsMutable member in party)
            {
                if (CanWake(member) && !WakeMember(member))
                    return false;
                if (!IsConscious(member) || !RemoveCurrentEffects(member, ReadEffects(member.StatusEffectManager)) ||
                    !TopUpHealth(member.GetComponent<Health>()) || !RestoreResources(member))
                    return false;
            }
            return true;
        }
    }
}
