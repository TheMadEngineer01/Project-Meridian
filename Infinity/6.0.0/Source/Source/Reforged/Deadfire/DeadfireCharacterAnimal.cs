using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Game;
using Game.GameData;

namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class DeadfireCharacter
    {
        private static void AddAnimalFields(List<Field> fields)
        {
            fields.Add(new Field("Animal companion name", "Rename the current ranger companion and its future summon.",
                character => NameOf(character.GetComponent<AnimalCompanionManager>().AnimalName),
                write: RenameCompanion, admit: HasCompanionSummon,
                validate: (character, name) => name.Length <= 48 && name.IndexOfAny(new[] { '<', '>' }) < 0 &&
                    (character.GetComponent<AnimalCompanionManager>().AnimalCompanion == null || CompanionStats(character) != null)
                    ? null : "Enter a name of 1 to 48 characters without formatting tags."));
            for (int index = 0; index < (int)AttributeType.Count; index++)
            {
                AttributeType attribute = (AttributeType)index;
                fields.Add(new Field("Companion " + attribute,
                    "Set the current animal companion's base attribute from 1 to 35. A newly summoned companion may use native defaults.",
                    character => Number(CompanionStats(character).GetBaseAttribute(attribute)),
                    write: (character, text) => SetAnimalAttribute(character, attribute, text),
                    admit: character => HasAnimal(character) && CompanionStats(character) != null,
                    validate: (_, text) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int value) &&
                        value >= 1 && value <= 35 ? null : "Enter a whole number from 1 to 35."));
            }
            fields.Add(new Field("Teach companion ability", "Teach an authored companion progression ability that this ranger qualifies for.",
                character => Number(character.GetComponent<AnimalCompanionManager>().Abilities.Count) + " progression abilities",
                CompanionAbilityChoices, admit: HasAnimal));
            fields.Add(new Field("Remove companion ability", "Remove an optional companion ability. Starting abilities remain available.",
                character => Number(character.GetComponent<AnimalCompanionManager>().Abilities.Count) + " progression abilities",
                RemoveCompanionAbilityChoices, admit: HasAnimal));
        }

        private static bool HasAnimal(CharacterStatsMutable character)
        {
            AnimalCompanionManager manager = character.GetComponent<AnimalCompanionManager>();
            return HasCompanionSummon(character) && manager.AnimalCompanion != null &&
                manager.AnimalCompanion.GetComponent<Health>() is Health health && health != null && !health.IsDead;
        }

        private static bool HasCompanionSummon(CharacterStatsMutable character)
        {
            AnimalCompanionManager manager = character.GetComponent<AnimalCompanionManager>();
            return IsConscious(character) && manager != null && manager.AnimalCompanionAbility?.Attack is AttackSummon;
        }

        private static CharacterStatsMutable CompanionStats(CharacterStatsMutable character) =>
            character.GetComponent<AnimalCompanionManager>().AnimalCompanion.GetComponent<CharacterStatsMutable>();

        private static string RenameCompanion(CharacterStatsMutable character, string name)
        {
            AnimalCompanionManager manager = character.GetComponent<AnimalCompanionManager>();
            var attack = manager.AnimalCompanionAbility.Attack as AttackSummon;
            CharacterStatsMutable stats = manager.AnimalCompanion != null ? CompanionStats(character) : null;
            manager.AnimalName = name;
            attack.CreatureName = name;
            if (stats != null)
                stats.SetName(name);
            return manager.AnimalName == name && attack.CreatureName == name &&
                (stats == null || stats.GetName(stats.Gender) == name)
                ? null : "Deadfire did not confirm the companion's name.";
        }

        private static string SetAnimalAttribute(CharacterStatsMutable character, AttributeType attribute, string input)
        {
            if (!int.TryParse(input, NumberStyles.None, CultureInfo.InvariantCulture, out int value) || value < 1 || value > 35)
                return "Enter a whole number from 1 to 35.";
            CharacterStatsMutable stats = CompanionStats(character);
            stats.SetAttributeValue(attribute, value);
            stats.ResetCachedStats();
            return stats.GetBaseAttribute(attribute) == value ? null : "Deadfire did not retain the companion's attribute.";
        }

        private static IReadOnlyList<Choice> CompanionAbilityChoices(CharacterStatsMutable character)
        {
            AnimalCompanionManager manager = character.GetComponent<AnimalCompanionManager>();
            AbilityList companion = manager.AnimalCompanion.GetComponent<AbilityList>();
            if (companion == null)
                return Array.Empty<Choice>();
            return Ordered(TrainableAbilities(character, true)
                .Where(ability => !manager.Abilities.Contains(ability) && !companion.HasAbility(ability))
                .Select(ability => DataChoice(ability, ability.GetDisplayName(character.Gender), target =>
                {
                    AnimalCompanionManager live = target.GetComponent<AnimalCompanionManager>();
                    if (live != manager || live.AnimalCompanion.GetComponent<AbilityList>() != companion)
                        return false;
                    GenericAbility added = live.AddAbility(ability, AbilitySource.Progression);
                    return added != null && live.Abilities.Contains(ability) && companion.GetAbilityInstanceCount(ability) == 1;
                })));
        }

        private static IReadOnlyList<Choice> RemoveCompanionAbilityChoices(CharacterStatsMutable character)
        {
            AnimalCompanionManager manager = character.GetComponent<AnimalCompanionManager>();
            AbilityList companion = manager.AnimalCompanion.GetComponent<AbilityList>();
            if (companion == null || manager.Abilities == null || manager.AbilitiesLevel1 == null)
                return Array.Empty<Choice>();
            return Ordered(manager.Abilities.Where(ability => ability != null && !manager.AbilitiesLevel1.Contains(ability) &&
                companion.GetAbilityInstanceCount(ability) == 1 &&
                companion.FindAbilityInstance(ability) is GenericAbility instance && instance.Source == AbilitySource.Progression &&
                (!instance.IsActive || ability.IsPassive)).Distinct().Select(data => DataChoice(data, data.GetDisplayName(character.Gender), target =>
                {
                    AnimalCompanionManager live = target.GetComponent<AnimalCompanionManager>();
                    return live == manager && live.AnimalCompanion.GetComponent<AbilityList>() == companion &&
                        live.RemoveAbility(data) && !live.Abilities.Contains(data) && !companion.HasAbility(data);
                })));
        }
    }
}
