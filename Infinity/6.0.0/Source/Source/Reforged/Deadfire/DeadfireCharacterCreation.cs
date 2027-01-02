using System;
using System.Collections.Generic;
using System.Linq;
using Game;
using Game.GameData;
using Game.UI;
using UnityEngine;

namespace UnityConsole.Reforged.Deadfire
{
    internal static class DeadfireCharacterCreation
    {
        internal sealed class PointField
        {
            internal UICharacterCreationManager Manager;
            internal CharacterCreationCharacter Character;
            internal UICharacterCreationController Controller;
            internal int Stage;
            internal int AttributeIndex = -1;
            internal SkillGameData Skill;
            internal int NativeBudget;
            internal UICharacterCreationManager.AbilitySelectionState AbilityPage;
            internal string Name;
            internal SkillGameData ChosenSkill => Skill.ActiveSkill ? Character.ActiveSkillSelection : Character.PassiveSkillSelection;
            internal int Current => AttributeIndex >= 0 ? Character.BaseStats[AttributeIndex] :
                Skill != null ? (ChosenSkill == Skill ? 1 : 0) : AbilityPage.Points;
            internal int Minimum => AttributeIndex >= 0 ? ProgressionTableManagerGameData.Instance.CharacterCreationAttributeMinimum :
                Skill != null ? 0 : AbilityPage.SelectedAbilities.Count;
            internal int Maximum => AttributeIndex >= 0 ? ProgressionTableManagerGameData.Instance.CharacterCreationAttributeMaximum :
                Skill != null ? (ChosenSkill == Skill || Onyx.DataObject.IsNullOrEmpty(ChosenSkill) ? 1 : 0) : NativeBudget;
        }

        internal sealed class Draft
        {
            internal PointField Field;
            internal int Before, After;
            internal int[] Attributes;
            internal UnlockableAbility[] Selected;
        }

        internal static bool Available => TryManager(out _, out _, out _);

        private static bool TryManager(out UICharacterCreationManager manager, out CharacterCreationCharacter character,
            out UICharacterCreationController controller)
        {
            manager = UICharacterCreationManager.Instance;
            character = null;
            controller = null;
            if (!GameState.IsMainThread || manager == null || !manager.IsVisible || GameState.IsLoading ||
                GameState.IsInSceneTransition)
                return false;
            character = manager.ActiveCharacter;
            controller = manager.GetCurrentController();
            return character != null && controller != null;
        }

        internal static IReadOnlyList<PointField> ReadFields()
        {
            if (!TryManager(out var manager, out var character, out var controller))
                return Array.Empty<PointField>();
            var fields = new List<PointField>();
            if (controller.Type == UICharacterCreationController.ControllerType.Cre_Attributes &&
                character.BaseStats?.Length == (int)AttributeType.Count && ProgressionTableManagerGameData.Instance != null)
            {
                for (int index = 0; index < character.BaseStats.Length; index++)
                    fields.Add(new PointField { Manager = manager, Character = character, Controller = controller,
                        Stage = manager.CurrentStage, AttributeIndex = index, Name = ((AttributeType)index).ToString() });
            }
            else if (controller.Type == UICharacterCreationController.ControllerType.LUp_Skills)
            {
                // Mirror the two native selection buckets. Releasing the chosen
                // skill is required before spending the same point elsewhere.
                var buttons = manager.GetComponentsInChildren<UICharacterCreationSkillAdjustment>();
                foreach (var skill in buttons.Where(button => button != null && button.gameObject.activeInHierarchy)
                    .Select(button => button.Skill).Where(skill => !Onyx.DataObject.IsNullOrEmpty(skill))
                    .Distinct().OrderBy(skill => skill.GetDisplayName()))
                    fields.Add(new PointField { Manager = manager, Character = character, Controller = controller,
                        Stage = manager.CurrentStage, Skill = skill, Name = skill.GetDisplayName() + " (0 / 1)" });
            }
            else if (character.AbilitySelectionStates != null)
            {
                foreach (var page in character.AbilitySelectionStates)
                {
                    if (!IsActiveAbilityPage(controller.Type, character, page))
                        continue;
                    string category = string.IsNullOrWhiteSpace(page.CategoryName) ? page.Category.ToString() : page.CategoryName;
                    string className = page.CharacterClass?.GetDisplayName();
                    fields.Add(new PointField { Manager = manager, Character = character, Controller = controller,
                        Stage = manager.CurrentStage, AbilityPage = page, NativeBudget = page.Points,
                        Name = string.IsNullOrEmpty(className) ? category : className + " / " + category });
                }
            }
            return fields;
        }

        private static bool IsActiveAbilityPage(UICharacterCreationController.ControllerType type,
            CharacterCreationCharacter character, UICharacterCreationManager.AbilitySelectionState page)
        {
            if (page?.SelectedAbilities == null)
                return false;
            switch (type)
            {
                case UICharacterCreationController.ControllerType.Cre_AbilitiesClass1:
                    return character.ClassSelections?.Length > 0 && page.CharacterClass == character.ClassSelections[0];
                case UICharacterCreationController.ControllerType.Cre_AbilitiesClass2:
                    return character.ClassSelections?.Length > 1 && page.CharacterClass == character.ClassSelections[1];
                case UICharacterCreationController.ControllerType.WeaponProficiency:
                    return (page.Category & ProgressionCategoryFlag.Proficiency) != 0;
                case UICharacterCreationController.ControllerType.LUp_Abilities:
                    return (page.Category & ProgressionCategoryFlag.Proficiency) == 0;
                default:
                    return false;
            }
        }

        internal static bool Current(PointField field)
        {
            if (field == null || !TryManager(out var manager, out var character, out var controller) ||
                !ReferenceEquals(manager, field.Manager) || !ReferenceEquals(character, field.Character) ||
                !ReferenceEquals(controller, field.Controller) || manager.CurrentStage != field.Stage)
                return false;
            if (field.Skill != null)
                return controller.Type == UICharacterCreationController.ControllerType.LUp_Skills &&
                    manager.GetComponentsInChildren<UICharacterCreationSkillAdjustment>().Any(button =>
                        button != null && button.gameObject.activeInHierarchy && button.Skill == field.Skill);
            return field.AttributeIndex >= 0 ? character.BaseStats?.Length == (int)AttributeType.Count &&
                ProgressionTableManagerGameData.Instance != null :
                character.AbilitySelectionStates?.Any(page => ReferenceEquals(page, field.AbilityPage)) == true &&
                IsActiveAbilityPage(controller.Type, character, field.AbilityPage);
        }

        internal static bool TryPreview(PointField field, int value, out Draft draft, out string error)
        {
            draft = null;
            if (!Current(field))
                return Refuse(DeadfireCharacter.PartyText("draft.changed", "The native creation page changed. Select a current field."), out error);
            int before = field.Current;
            if (value == before || value < field.Minimum || value > field.Maximum ||
                (field.AttributeIndex >= 0 && value > before &&
                    field.Manager.GetRemainingAttributePoints(field.Character) < value - before))
                return Refuse(DeadfireCharacter.PartyText("draft.budget", "Choose a different value within the available points."), out error);
            draft = new Draft { Field = field, Before = before, After = value,
                Attributes = field.AttributeIndex >= 0 ? (int[])field.Character.BaseStats.Clone() : null,
                Selected = field.AbilityPage?.SelectedAbilities.ToArray() };
            error = null;
            return true;
        }

        internal static bool TryChange(Draft draft, bool undo, out string error)
        {
            if (draft == null || !Current(draft.Field))
                return Refuse(DeadfireCharacter.PartyText("draft.gone", "The original native creation page is unavailable."), out error);
            PointField field = draft.Field;
            int previous = undo ? draft.After : draft.Before;
            int desired = undo ? draft.Before : draft.After;
            if (field.Current != previous || desired < field.Minimum || desired > field.Maximum ||
                (field.AttributeIndex >= 0 && (!MatchAttributes(draft, previous) || desired > previous &&
                    field.Manager.GetRemainingAttributePoints(field.Character) < desired - previous)) ||
                (field.AbilityPage != null && !field.AbilityPage.SelectedAbilities.SequenceEqual(draft.Selected)))
                return Refuse(DeadfireCharacter.PartyText("draft.review", "The native point allocation changed. Review the values again."), out error);
            try
            {
                Write(field, desired);
                if (Current(field) && field.Current == desired)
                {
                    error = null;
                    return true;
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Reforged could not refresh the native creation page: " + exception.GetType().Name);
            }
            if (Current(field) && field.Current == desired)
            {
                try { Write(field, previous); }
                catch (Exception exception) { Debug.LogWarning("Reforged could not refresh the restored point value: " + exception.GetType().Name); }
            }
            return Refuse(DeadfireCharacter.PartyText("draft.value", "Deadfire could not verify the new value."), out error);
        }

        private static bool MatchAttributes(Draft draft, int expected)
        {
            int[] current = draft.Field.Character.BaseStats;
            for (int index = 0; index < current.Length; index++)
                if (current[index] != (index == draft.Field.AttributeIndex ? expected : draft.Attributes[index]))
                    return false;
            return true;
        }

        private static void Write(PointField field, int value)
        {
            if (field.Skill != null)
            {
                if (value == 0 && field.ChosenSkill != field.Skill ||
                    value == 1 && !Onyx.DataObject.IsNullOrEmpty(field.ChosenSkill)) return;
                var selection = value == 1 ? field.Skill : SkillGameData.Empty;
                if (field.Skill.ActiveSkill) field.Character.ActiveSkillSelection = selection;
                else field.Character.PassiveSkillSelection = selection;
                field.Manager.SignalValueChanged(CharacterCreationValueType.Skill);
                return;
            }
            if (field.AttributeIndex >= 0)
                field.Character.BaseStats[field.AttributeIndex] = value;
            else
                field.AbilityPage.Points = value;
            field.Manager.SignalValueChanged(field.AttributeIndex >= 0 ? CharacterCreationValueType.Attribute : CharacterCreationValueType.Ability);
        }

        private static bool Refuse(string reason, out string error)
        {
            error = reason;
            return false;
        }
    }
}
