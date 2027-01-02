using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using Game;
using Game.GameData;
using UnityEngine;

namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class DeadfireCharacter
    {
        private static readonly FieldInfo Initialized = typeof(CharacterStatsMutable).GetField("m_initialized",
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);

        internal sealed class Field
        {
            internal string Name { get; }
            internal string Help { get; }
            internal string Label => LocalizedField(Name, Name, ".name");
            internal string Description => LocalizedField(Name, Help, ".help");
            internal AttributeType? Attribute { get; }
            internal SkillGameData Skill { get; }
            internal bool IsName => !Attribute.HasValue && Skill == null && ReadExtra == null;
            internal Func<CharacterStatsMutable, string> ReadExtra { get; }
            internal Func<CharacterStatsMutable, IReadOnlyList<Choice>> Choices { get; }
            internal Func<CharacterStatsMutable, string, string> WriteText { get; }
            internal Func<CharacterStatsMutable, string, string> ValidateText { get; }
            internal Func<CharacterStatsMutable, bool> Admit { get; }
            internal bool AllowCombat { get; }

            private static string LocalizedField(string name, string fallback, string suffix)
            {
                string key;
                switch (name)
                {
                    case "Change class": key = "class"; break;
                    case "Change subclass": key = "subclass"; break;
                    case "Reserve experience": key = "reserve"; break;
                    case "Godlike headgear": key = "helmet"; break;
                    case "Portable build": key = "build"; break;
                    case "Companion recovery": key = "recovery"; break;
                    case "Inspect effects": key = "effects"; break;
                    case "Rest and lodging": key = "rest"; break;
                    case "After combat · injuries": key = "injury"; break;
                    case "After combat · charges": key = "charges"; break;
                    case "After combat · spells": key = "spell"; break;
                    case "After combat · Empower": key = "empower"; break;
                    case "After combat · class resources": key = "pool"; break;
                    case "Remove learned ability": key = "remove"; break;
                    default: return fallback;
                }
                return PartyText("field." + key + suffix, fallback);
            }

            internal Field(string name, string help, AttributeType? attribute = null, SkillGameData skill = null)
            {
                Name = name;
                Help = help;
                Attribute = attribute;
                Skill = skill;
            }

            internal Field(string name, string help, Func<CharacterStatsMutable, string> read,
                Func<CharacterStatsMutable, IReadOnlyList<Choice>> choices = null,
                Func<CharacterStatsMutable, string, string> write = null, Func<CharacterStatsMutable, bool> admit = null,
                bool allowCombat = false, Func<CharacterStatsMutable, string, string> validate = null)
                : this(name, help)
            {
                ReadExtra = read;
                Choices = choices;
                WriteText = write;
                Admit = admit;
                AllowCombat = allowCombat;
                ValidateText = validate;
            }
        }

        internal sealed class Choice
        {
            internal string Name { get; }
            internal string Identity { get; }
            internal Func<CharacterStatsMutable, bool> Apply { get; }
            internal Func<CharacterStatsMutable, bool> Undo { get; }
            internal bool RequiresRangerCheckpoint { get; }
            internal string Detail { get; }
            internal string Restriction { get; }

            internal Choice(string name, string identity, Func<CharacterStatsMutable, bool> apply,
                Func<CharacterStatsMutable, bool> undo = null, bool requiresRangerCheckpoint = false, string detail = null, string restriction = null)
            {
                Name = name;
                Identity = identity;
                Apply = apply;
                Undo = undo;
                RequiresRangerCheckpoint = requiresRangerCheckpoint;
                Detail = detail;
                Restriction = restriction;
            }
        }

        internal sealed class Preview
        {
            internal Guid CharacterId;
            internal PartyMember[] Crew;
            internal Guid Session;
            internal CharacterStatsMutable Character;
            internal Player Player;
            internal int SceneLoads;
            internal string CharacterName;
            internal Field Field;
            internal string Before;
            internal string After;
            internal Choice Choice;
            internal bool CanUndoDirect => Choice?.Undo != null;
        }

        internal static bool IsBusy { get; private set; }

        internal static IReadOnlyList<Field> ReadFields(DeadfirePartyAutoHeal autoHeal = null)
        {
            var fields = new List<Field> { new Field("Name", "Change the native character name saved with this party member.") };
            foreach (AttributeType attribute in new[] { AttributeType.Might, AttributeType.Constitution, AttributeType.Dexterity,
                AttributeType.Perception, AttributeType.Intellect, AttributeType.Resolve })
            {
                fields.Add(new Field(attribute.ToString(), "Set the base attribute from 1 to 35. Equipment and effects still modify the result.", attribute));
            }
            var skills = new List<SkillGameData>();
            ResourceManager.GetGameDataObjects(skills);
            skills.RemoveAll(skill => skill == null || skill.SkillComponent == null || string.IsNullOrWhiteSpace(skill.GetDisplayName()));
            skills.Sort((left, right) => StringComparer.CurrentCultureIgnoreCase.Compare(left.GetDisplayName(), right.GetDisplayName()));
            foreach (SkillGameData skill in skills)
            {
                fields.Add(new Field(skill.GetDisplayName(),
                    "Set allocated skill ranks from 0 to 40. Class, background, and equipment bonuses still apply.", skill: skill));
            }
            AddExtraFields(fields, autoHeal);
            return fields.AsReadOnly();
        }

        internal static IReadOnlyList<Choice> ReadChoices(Guid characterId, Field field) =>
            field?.Choices != null && TryGetCharacter(characterId, field, out CharacterStatsMutable character, out _)
                ? field.Choices(character) : Array.Empty<Choice>();

        internal static bool TryRead(Guid characterId, Field field, out string value, out string error)
        {
            value = null;
            if (field == null)
                return Refuse("Select a character field.", out error);
            if (!TryGetCharacter(characterId, field, out CharacterStatsMutable character, out error))
                return false;
            value = Read(character, field);
            return value != null || Refuse("This option is unavailable for the selected character.", out error);
        }

        internal static bool TryPreview(Guid characterId, Field field, string input, out Preview preview, out string error)
        {
            preview = null;
            if (IsBusy || DeadfireTravel.IsBusy || RangerAllocationStatus != null)
                return Refuse("Finish the current change first.", out error);
            if (field == null)
                return Refuse("Select a character field.", out error);
            if (!TryGetCharacter(characterId, field, out CharacterStatsMutable character, out error) ||
                !Normalize(character, field, input, out string after, out Choice choice, out error))
                return false;
            string before = Read(character, field);
            if (before == null)
                return Refuse("This option is unavailable for the selected character.", out error);
            if (choice == null && string.Equals(before, after, StringComparison.Ordinal))
                return Refuse("This field already has that value.", out error);
            preview = new Preview { Crew = CaptainRoster(), CharacterId = characterId, Character = character, Player = GameState.PlayerCharacter,
                Session = GameState.PlayerCharacter.SessionID,
                SceneLoads = GameState.NumSceneLoads, CharacterName = character.GetName(character.Gender), Field = field,
                Before = before, After = after, Choice = choice };
            return true;
        }

        internal static IEnumerator Apply(Preview preview, Action<DeadfireTravelCheckpoint, string> completed)
        {
            if (IsBusy || DeadfireTravel.IsBusy || RangerAllocationStatus != null || !Current(preview))
            {
                completed?.Invoke(null, "The character or starting value changed. Preview the edit again.");
                yield break;
            }

            IsBusy = true;
            DeadfireTravelCheckpoint saved = null;
            string error = null;
            try
            {
                yield return DeadfireTravel.CreateCheckpoint("Before character edit", (checkpoint, failure) =>
                {
                    saved = checkpoint;
                    error = failure;
                });
                if (saved == null)
                    error = error ?? PartyText("save.refusal", "Deadfire could not verify the checkpoint before editing the character.");
                else if (error == null && (preview.Choice?.RequiresRangerCheckpoint != true ||
                    TryBeginRangerAllocation(preview, saved, out error)))
                {
                    writeCheckpoint = saved;
                    try { error = WriteVerified(preview); }
                    finally { writeCheckpoint = null; }
                    if (error != null && lossRollback)
                    {
                        lossRollback = false;
                        string failed = null;
                        yield return DeadfireTravel.Restore(saved, reason => failed = reason);
                        if (failed == null)
                        {
                            saved = null;
                            error = PartyText("loss.reverted", "Recovery did not verify. The pre-edit checkpoint was restored.");
                        }
                        else error = PartyText("guard.failed", "Restore the checkpoint before resuming play.") + " " + failed;
                    }
                }
            }
            finally { IsBusy = false; }
            completed?.Invoke(saved, error);
        }

        internal static bool TryApplyDirect(Preview preview, out string error)
        {
            if (preview == null || !preview.CanUndoDirect || IsBusy || DeadfireTravel.IsBusy || !Current(preview))
                return Refuse("The character or starting value changed. Preview the edit again.", out error);
            error = WriteVerified(preview);
            return error == null;
        }

        internal static bool TryUndoDirect(Preview preview, out string error)
        {
            if (preview == null || !preview.CanUndoDirect || IsBusy || DeadfireTravel.IsBusy ||
                !SameTarget(preview, out CharacterStatsMutable character))
                return Refuse("The original character session is unavailable.", out error);
            try
            {
                if (preview.Choice.Undo(character))
                {
                    error = null;
                    return true;
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Reforged could not restore the character edit: " + exception.GetType().Name);
            }
            return Refuse("The live value changed. Reforged left it unchanged.", out error);
        }

        private static bool TryGetCharacter(Guid id, Field field, out CharacterStatsMutable character, out string error)
        {
            character = null;
            if (id == Guid.Empty || !GameState.IsMainThread || GameState.PlayerCharacter == null ||
                (GameState.InCombat && !field.AllowCombat) ||
                DeadfireParty.ReadState() != DeadfirePartyState.Ready || PartyManager.Instance == null || Cutscene.CutsceneActive ||
                (ConversationManager.Instance != null && ConversationManager.Instance.IsConversationOrSIRunning()))
                return Refuse("Load a party on a local map outside combat and dialogue.", out error);

            List<PartyMember> members = PartyManager.Instance.GetActivePartyMembers();
            if (members != null)
            {
                foreach (PartyMember member in members)
                {
                if (member == null || member.Health == null || member.Health.IsDead)
                        continue;
                    var stats = member.GetComponent<CharacterStatsMutable>();
                    if (stats == null || stats.GetUniqueID() != id || !Equals(Initialized?.GetValue(stats), true))
                        continue;
                    if (character != null)
                        return Refuse("Deadfire reported more than one live character with that identity.", out error);
                    character = stats;
                }
            }
            if (character == null)
                return Refuse("This character has no editable native statistics in the active party.", out error);
            if (field.Admit == null ? !IsConscious(character) : !field.Admit(character))
            {
                if (field.Name == "Change class" || field.Name == "Change subclass")
                    return Refuse(BuildUnavailable, out error);
                return Refuse("This option is unavailable for the selected character.", out error);
            }
            error = null;
            return true;
        }

        private static string Read(CharacterStatsMutable character, Field field)
        {
            if (field.ReadExtra != null)
                return field.ReadExtra(character);
            if (field.IsName)
                return character.GetName(character.Gender);
            int value = field.Attribute.HasValue ? character.GetBaseAttribute(field.Attribute.Value) :
                character.GetSkillData().TryGetValue(field.Skill, out int rank) ? rank : 0;
            return value.ToString(CultureInfo.InvariantCulture);
        }

        internal static string EffectiveValue(Guid id, Field field)
        {
            if (field == null || (!field.Attribute.HasValue && field.Skill == null) ||
                !TryGetCharacter(id, field, out var stats, out _))
                return null;
            return Number(field.Attribute.HasValue ? stats.CalculateAttribute(field.Attribute.Value, null) :
                stats.CalculateSkill(field.Skill, null));
        }

        private static bool Normalize(CharacterStatsMutable character, Field field, string input, out string after,
            out Choice choice, out string error)
        {
            after = null;
            choice = null;
            input = input?.Trim();
            if (field.Choices != null)
            {
                if (string.IsNullOrWhiteSpace(input))
                    return Refuse(ChoiceReason(character.GetUniqueID(), field, input) ?? "Select an available choice.", out error);
                foreach (Choice available in field.Choices(character))
                {
                    if (!string.Equals(input, available.Name, StringComparison.CurrentCultureIgnoreCase))
                        continue;
                    if (choice != null)
                        return Refuse("More than one native option has that name. Select a distinct choice.", out error);
                    choice = available;
                }
                if (choice == null)
                    return Refuse(ChoiceReason(character.GetUniqueID(), field, input) ?? "Select an available choice using the arrow buttons.", out error);
                if (choice.Restriction != null) return Refuse(choice.Restriction, out error);
                after = choice.Name;
            }
            else if (field.WriteText != null)
            {
                if (string.IsNullOrEmpty(input) || input.Length > 96 || Array.Exists(input.ToCharArray(), char.IsControl))
                    return Refuse("Enter a value for this option.", out error);
                if (field.ValidateText != null && (error = field.ValidateText(character, input)) != null)
                    return false;
                after = input;
            }
            else if (field.IsName)
            {
                if (string.IsNullOrEmpty(input) || input.Length > 48 || input.IndexOfAny(new[] { '<', '>' }) >= 0 ||
                    Array.Exists(input.ToCharArray(), char.IsControl))
                    return Refuse("Enter a name of 1 to 48 characters without formatting tags.", out error);
                after = input;
            }
            else
            {
                int min = field.Attribute.HasValue ? 1 : 0;
                int max = field.Attribute.HasValue ? 35 : 40;
                if (!int.TryParse(input, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) || value < min || value > max)
                    return Refuse($"Enter a whole number from {min} to {max}.", out error);
                after = value.ToString(CultureInfo.InvariantCulture);
            }
            error = null;
            return true;
        }

        private static bool Current(Preview preview) => preview != null && preview.SceneLoads == GameState.NumSceneLoads &&
            SameTarget(preview, out CharacterStatsMutable character) &&
            string.Equals(Read(character, preview.Field), preview.Before, StringComparison.Ordinal) &&
            (preview.Field.ValidateText == null || preview.Field.ValidateText(character, preview.After) == null) &&
            (preview.Choice == null || HasChoice(character, preview.Field, preview.Choice.Identity));

        private static bool SameTarget(Preview preview, out CharacterStatsMutable character)
        {
            character = null;
            return CaptainRosterMatches(preview.Crew) && preview.SceneLoads == GameState.NumSceneLoads && ReferenceEquals(preview.Player, GameState.PlayerCharacter) &&
                preview.Player != null && preview.Session == preview.Player.SessionID &&
                TryGetCharacter(preview.CharacterId, preview.Field, out character, out _) && ReferenceEquals(character, preview.Character);
        }

        private static bool HasChoice(CharacterStatsMutable character, Field field, string identity)
        {
            foreach (Choice choice in field.Choices(character))
                if (choice.Restriction == null && choice.Identity == identity)
                    return true;
            return false;
        }

        private static string WriteVerified(Preview preview)
        {
            if (!Current(preview))
                return "The character or starting value changed after saving. Preview the edit again.";
            try
            {
                CharacterStatsMutable character = preview.Character;
                Field field = preview.Field;
                if (preview.Choice != null)
                    return preview.Choice.Apply(character) ? null :
                        (preview.CanUndoDirect ? "Deadfire could not confirm the live edit." :
                            PartyText("reject.restore", "The change was not confirmed. Restore the pre-edit checkpoint."));
                if (field.WriteText != null)
                    return field.WriteText(character, preview.After);
                if (field.IsName)
                    character.SetName(preview.After);
                else if (field.Attribute.HasValue)
                {
                    character.SetAttributeValue(field.Attribute.Value, int.Parse(preview.After, CultureInfo.InvariantCulture));
                    character.ResetCachedStats();
                }
                else
                    character.SetSkill(field.Skill, int.Parse(preview.After, CultureInfo.InvariantCulture));

                if (string.Equals(Read(character, field), preview.After, StringComparison.Ordinal))
                    return null;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Reforged could not confirm the character edit: " + exception.GetType().Name);
            }
            return "Deadfire could not confirm the character edit. Restore the pre-edit checkpoint to recover.";
        }

        private static bool Refuse(string message, out string error)
        {
            error = message;
            return false;
        }
    }
}
