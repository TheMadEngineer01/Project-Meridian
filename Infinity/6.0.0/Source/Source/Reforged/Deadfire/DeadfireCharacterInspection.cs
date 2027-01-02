using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Game;
using Game.GameData;
using UnityConsole.Reforged.UI;

namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class DeadfireCharacter
    {
        private static readonly HashSet<Guid> FavoriteEffects = new HashSet<Guid>();
        private static readonly HashSet<GenericAbility> LearnedSkills = new HashSet<GenericAbility>();

        private static void TrackLearnedAbility(CharacterStatsMutable stats, GenericAbility ability)
        {
            if (stats != null && ability != null && EnsureRuleSession())
                LearnedSkills.Add(ability);
        }

        private static bool SafeToUnlearn(CharacterStatsMutable stats, GenericAbility ability)
        {
            // Script is also a source for quest rewards. A source flag on its own
            // is never proof that a grant originated in this editor.
            if (!InRuleSession() || !LearnedSkills.Contains(ability) || ability.GenericAbilityData.GrantedViaScript ||
                ability.StatusEffectGrantingAbility != null)
                return false;
            var id = ability.GenericAbilityData.ID;
            if (stats.AbilityList.Abilities.Any(skill => skill != null && skill.GenericAbilityData?.UpgradedFromID == id))
                return false;
            foreach (var key in stats.GetClasses())
            {
                var table = ProgressionTableManagerGameData.Instance?.GetClassProgressionTable(key);
                if (table == null) return false;
                if (table.GetAbilities().Any(entry => entry?.Prerequisites?.RequiresAbilityID == id &&
                    entry.AddAbility is GenericAbilityGameData dependency && stats.AbilityList.HasAbility(dependency)))
                    return false;
            }
            return true;
        }

        private static void AddInspectionFields(List<Field> fields)
        {
            fields.Add(new Field("Portable build", "Share ranks, class choices and eligible abilities via ReforgedProfiles. Match the game version, level, origin and budgets. Review each change separately.",
                stats => stats.CharacterClassTitle, AllocationChoices,
                admit: stats => ActivePrimary(stats) != null && IsConscious(stats)));
            fields.Add(new Field("Inspect effects", "Type part of a name or source, then use the arrows to find it. Preview shows source and duration. Apply toggles a favorite for this session only.",
                stats => Number(stats.StatusEffectManager.StatusEffects.Count()) + " · ★ " + Number(FavoriteEffects.Count),
                EffectChoices, admit: stats => stats.StatusEffectManager != null, allowCombat: true));
            fields.Add(new Field(PartyText("timer.title", "Effect duration"),
                PartyText("timer.help", "Change one timer by six seconds. Stacks and permanent effects are protected. Undo requires the same active timer."),
                stats => Number(stats.StatusEffectManager.StatusEffects.Count(TimedEffect)), DurationChoices,
                admit: stats => stats.StatusEffectManager != null, allowCombat: true));
            fields.Add(new Field("Companion recovery", "Select a living companion before combat. Watch one companion on this map or save the whole party. Select the Watcher to review a loss.",
                RecoveryStatus, RecoveryChoices,
                admit: stats => ActivePrimary(stats) != null && IsConscious(stats)));
        }

        private static readonly System.Reflection.PropertyInfo BonusTime = HarmonyLib.AccessTools.Property(typeof(StatusEffectInstance), "BonusDuration");
        private static readonly System.Reflection.MethodInfo RecomputeTime = HarmonyLib.AccessTools.DeclaredMethod(typeof(StatusEffectInstance), "RecalculateDuration", Type.EmptyTypes);

        private static bool TimedEffect(StatusEffectInstance effect) =>
            BonusTime?.CanRead == true && BonusTime.CanWrite && RecomputeTime != null &&
            effect != null && effect.GetUniqueID() != Guid.Empty && effect.GameData is AfflictionGameData data &&
            effect.IsApplied && !effect.IsExpired && !effect.IsSuspended && effect.UsesDuration &&
            (effect.DurationType == StatusEffectDurationType.UseDurationTime ||
             effect.DurationType == StatusEffectDurationType.UseDurationTimeUnadjusted) &&
            effect.ParentEffect == null && effect.StackedParent == null && effect.StackCount <= 1 &&
            effect.StackedEffects.Count == 0 && !effect.ShouldStack && effect.DurationLeft > 0f &&
            effect.TotalDuration > 0f && effect.TotalDuration <= 600f && effect.DurationLeft <= effect.TotalDuration &&
            effect.CachedGameDataOrigin is GenericAbilityGameData ability && !ability.GrantedViaScript &&
            !ability.IsPassive && !ability.IsModal && (data.IsHostile ? Clearable(effect) : effect.IsTypedAffliction);

        private static bool TimerFits(float total, float left, float delta) =>
            (delta == 6f || delta == -6f) && left > 0f && left <= total && left + delta >= 1f && total + delta <= 600f;

        private static IReadOnlyList<Choice> DurationChoices(CharacterStatsMutable stats)
        {
            var choices = new List<Choice>();
            foreach (var effect in stats.StatusEffectManager.StatusEffects.Where(TimedEffect))
            {
                var uid = effect.GetUniqueID();
                string source = effect.CachedDisplayNameOrigin?.GetName(stats.Gender) ?? effect.CachedGameDataOrigin?.DebugName;
                string label = effect.GetName(stats.Gender) + " · " + source + " [" + uid.ToString("N").Substring(0, 6) + "]";
                float total = effect.TotalDuration;
                float bonus = (float)BonusTime.GetValue(effect, null);
                bool Change(CharacterStatsMutable actor, float expected, float delta)
                {
                    float prior = expected == total ? bonus : bonus - delta;
                    if (!actor.StatusEffectManager.StatusEffects.Contains(effect) || !TimedEffect(effect) ||
                        effect.GetUniqueID() != uid || effect.TotalDuration != expected ||
                        !TimerFits(expected, effect.DurationLeft, delta) || (float)BonusTime.GetValue(effect, null) != prior)
                        return false;
                    bool valid = false;
                    try
                    {
                        // AddBonusDuration also sets an override and re-adds existing
                        // bonuses. Change just the saved adjustment, retaining the
                        // original calculation and distinguishing it from a new cast.
                        BonusTime.SetValue(effect, expected == total ? bonus + delta : bonus, null);
                        RecomputeTime.Invoke(effect, null);
                        valid = !effect.IsExpired && Math.Abs(effect.TotalDuration - (expected + delta)) < .01f;
                        return valid;
                    }
                    finally
                    {
                        if (!valid)
                        {
                            BonusTime.SetValue(effect, prior, null);
                            RecomputeTime.Invoke(effect, null);
                        }
                    }
                }
                foreach (float step in new[] { -6f, 6f })
                {
                    if (!TimerFits(total, effect.DurationLeft, step)) continue;
                    string amount = (step > 0 ? "+" : "−") + "6 s";
                    choices.Add(new Choice(label + " · " + amount, uid + "/" + total.ToString("R", CultureInfo.InvariantCulture) + "/" + amount,
                        actor => Change(actor, total, step), actor => Change(actor, total + step, -step),
                        detail: (effect.GameData.IsHostile ? PartyText("effects.hostile", "Hostile") : PartyText("effects.other", "Non-hostile")) +
                            " · " + effect.DurationLeft.ToString("0.#", CultureInfo.CurrentCulture) + " s · " + amount));
                }
            }
            return Ordered(choices);
        }

        private static bool SetFavorite(StatusEffectInstance effect, bool enabled)
        {
            if (effect?.GameData == null || effect.GameData.ID == Guid.Empty || !EnsureRuleSession()) return false;
            if (enabled) FavoriteEffects.Add(effect.GameData.ID);
            else FavoriteEffects.Remove(effect.GameData.ID);
            return FavoriteEffects.Contains(effect.GameData.ID) == enabled;
        }

        private static IReadOnlyList<Choice> EffectChoices(CharacterStatsMutable stats)
        {
            var choices = new List<Choice>();
            foreach (var effect in stats.StatusEffectManager.StatusEffects)
            {
                if (effect == null || !effect.IsApplied || effect.IsExpired || effect.GameData == null ||
                    effect.GameData.ID == Guid.Empty || effect.GetUniqueID() == Guid.Empty) continue;
                bool pinned = FavoriteEffects.Contains(effect.GameData.ID);
                string name = effect.GetName(stats.Gender);
                if (string.IsNullOrWhiteSpace(name)) name = effect.GameData.DebugName;
                string source = effect.CachedDisplayNameOrigin?.GetName(stats.Gender);
                if (string.IsNullOrWhiteSpace(source)) source = effect.CachedGameDataOrigin?.DebugName;
                if (string.IsNullOrWhiteSpace(source)) source = PartyText("effects.native", "Unknown source");
                string duration = effect.UsesDuration ? effect.DurationLeft.ToString("0.#", CultureInfo.CurrentCulture) + " s" :
                    effect.DurationType.ToString();
                string key = effect.GetUniqueID().ToString("N");
                string label = (pinned ? "★ " : string.Empty) + name + " · " + source;
                string status = effect.GameData.IsHostile ? PartyText("effects.hostile", "Hostile") :
                    PartyText("effects.other", "Non-hostile");
                string detail = status + " · " + duration + " · ×" + Math.Max(1, effect.StackCount) + " · " +
                    (Clearable(effect) ? PartyText("effects.clearable", "Standalone") : PartyText("effects.locked", "Protected")) +
                    "\n" + (pinned ? PartyText("effects.unpin", "Remove favorite") : PartyText("effects.pin", "Add favorite"));
                choices.Add(new Choice(label, key + "/" + pinned,
                    actor => actor.StatusEffectManager.StatusEffects.Contains(effect) &&
                        FavoriteEffects.Contains(effect.GameData.ID) == pinned && SetFavorite(effect, !pinned),
                    actor => FavoriteEffects.Contains(effect.GameData.ID) != pinned && SetFavorite(effect, pinned), detail: detail));
            }
            return Ordered(choices).OrderByDescending(option => option.Name.StartsWith("★", StringComparison.Ordinal)).ToArray();
        }
    }
}
