using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Game;
using Game.GameData;
using Game.UI;
using Onyx;
using UnityEngine;

namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class DeadfireCharacter
    {
        private static void AddExtraFields(List<Field> fields, DeadfirePartyAutoHeal autoHeal)
        {
            fields.Insert(1, new Field("Experience", "Set experience without removing allocated levels.",
                character => Number(character.Experience), write: WriteExperience, validate: ValidateExperience));
            fields.Insert(2, new Field("Level by experience", "Set experience to the native threshold. Level up in Deadfire to allocate points.",
                character => Number(character.GetLevelBasedOnExperience()), write: WriteLevel, validate: ValidateLevel));
            fields.Add(new Field("Culture", "Select an authored culture compatible with the current background.",
                character => NameOf(character.Culture?.GetDisplayName()), CultureChoices));
            fields.Add(new Field("Background", "Select a background offered by the current culture.",
                character => NameOf(character.Background?.GetDisplayName()), BackgroundChoices));
            fields.Add(new Field("Culture and background", "Change both together using pairings offered in Deadfire's character creation.",
                character => NameOf(character.Culture?.GetDisplayName()) + " / " +
                    NameOf(character.Background?.GetDisplayName()), CultureBackgroundChoices));
            fields.Add(new Field("Stance", "Select an authored character personality and pose.",
                character => NameOf(character.PersonalityData?.GetLocalizedName()), PersonalityChoices));
            fields.Add(new Field("Race and ancestry", "Convert the Watcher to an authored race and ancestry. Deadfire rebuilds racial abilities and appearance.",
                character => character.CharacterRace + " / " + character.CharacterSubrace, AncestryChoices,
                admit: CanRebuildAppearance));
            fields.Add(new Field("Gender", "Change the Watcher's native gender and rebuild matching appearance parts.",
                character => character.Gender.ToString(), GenderChoices, admit: CanRebuildAppearance));
            fields.Add(new Field("Body model", "Select an authored body for the Watcher. Godlike use Deadfire's native body choices.",
                BodyRead, BodyChoices, admit: CanRebuildAppearance));
            fields.Add(new Field("Head model", "Choose a face from the selected party member's native head models.",
                character => PieceName(character.GetComponent<NPCAppearance>().headAppearance),
                character => AppearanceChoices(character, AppearancePieceType.Head), admit: CanStyle));
            fields.Add(new Field("Hairstyle", "Select a hairstyle matching this party member's gender and ancestry.",
                character => character.GetComponent<NPCAppearance>().hasHair ? PieceName(character.GetComponent<NPCAppearance>().hairAppearance) : "None",
                character => AppearanceChoices(character, AppearancePieceType.Hair), admit: CanStyle));
            fields.Add(new Field("Facial hair", "Select facial hair supported by this party member's ancestry.",
                character => character.GetComponent<NPCAppearance>().hasFacialHair ? PieceName(character.GetComponent<NPCAppearance>().facialHairAppearance) : "None",
                character => AppearanceChoices(character, AppearancePieceType.FacialHair), admit: CanStyle));
            AddColorField(fields, "Hair color", CharacterColorType.Hair);
            AddColorField(fields, "Skin color", CharacterColorType.Skin);
            AddColorField(fields, "Eye color", CharacterColorType.Eye);
            AddColorField(fields, "Primary clothing color", CharacterColorType.Major);
            AddColorField(fields, "Secondary clothing color", CharacterColorType.Minor);
            fields.Add(new Field("Native customization", "Open Deadfire's appearance, portrait and voice editor after creating a checkpoint.",
                character => "Native character appearance", NativeAppearanceChoices,
                admit: character => IsConscious(character) && character.GetComponent<NPCAppearance>() != null &&
                    CanOpenWindow(UICharacterCustomizeManager.Instance)));
            fields.Add(new Field("Learn ability", "Add a native progression ability whose requirements the character meets.",
                character => AbilitySummary(character), LearnChoices, admit: HasAbilities));
            fields.Add(new Field("Remove learned ability", "Remove a grant added here this session. Dependent upgrades, story rewards and native grants stay intact.",
                character => AbilitySummary(character), RemoveAbilityChoices, admit: HasAbilities));
            fields.Add(new Field("Remove effect", "Remove an active, standalone ailment. Equipment, class and linked effects stay intact.",
                character => EffectSummary(character.StatusEffectManager), RemoveEffectChoices));
            fields.Add(new Field("Retrain current class", "Reallocate progression in Deadfire once the character has earned level 2. Restore the checkpoint to recover the previous build.",
                character => character.CharacterClassTitle, RetrainChoices, admit: CanRetrain));
            fields.Add(new Field("Change subclass", "Choose a compatible subclass at level 2 or later. Rebuilding a companion switches that character to manual advancement. Restore the checkpoint to recover the original path.",
                character => character.CharacterClassTitle, SubclassChoices,
                admit: CanChangeBuild));
            fields.Add(new Field("Change class", "Replace one class from level 2. Companions and hires advance manually afterward. A named companion keeps their Ranger class and animal.",
                character => character.CharacterClassTitle, ClassChoices,
                admit: CanReplaceClass));
            fields.Add(new Field("Manage party roster", "Open Deadfire's party management after making a checkpoint. Use the native controls to choose a roster.",
                character => PartyManager.Instance.GetNumActivePrimaryPartyMembers() + " active party members", PartyRosterChoices,
                admit: character => IsConscious(character) && IsWatcher(character) && UIPartyManager.Instance != null &&
                    !UIPartyManager.Instance.IsVisible));
            AddCompanionFields(fields);
            AddAnimalFields(fields);
            AddRecoveryFields(fields, autoHeal);
            AddPartyRuleFields(fields);
        }

        private static bool IsConscious(CharacterStatsMutable character) =>
            character.GetComponent<Health>() is Health health && health != null &&
            !health.IsDeadOrUnconscious && health.CurrentHealth > 0f;

        private static string NameOf(string value) => string.IsNullOrWhiteSpace(value) ? "Unspecified" : value;
        private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
        private static bool IsWatcher(CharacterStatsMutable character) =>
            GameState.PlayerCharacter != null && character.gameObject == GameState.PlayerCharacter.gameObject;

        private static IReadOnlyList<Choice> Ordered(IEnumerable<Choice> choices)
        {
            Choice[] named = choices.Where(choice => !string.IsNullOrWhiteSpace(choice.Name)).ToArray();
            var duplicateNames = new HashSet<string>(named.GroupBy(choice => choice.Name, StringComparer.CurrentCultureIgnoreCase)
                .Where(group => group.Count() > 1).Select(group => group.Key), StringComparer.CurrentCultureIgnoreCase);
            return named.Select(choice => duplicateNames.Contains(choice.Name)
                    ? new Choice(choice.Name + " [" + choice.Identity.Substring(0, System.Math.Min(8, choice.Identity.Length)) + "]",
                        choice.Identity, choice.Apply, choice.Undo, choice.RequiresRangerCheckpoint, choice.Detail) : choice)
                .OrderBy(choice => choice.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
        }

        private static Choice DataChoice(GameDataObject item, string name, Func<CharacterStatsMutable, bool> apply) =>
            new Choice(name, item.ID.ToString("N"), apply);

        private static string WriteExperience(CharacterStatsMutable character, string input)
        {
            string error = ValidateExperience(character, input);
            if (error != null)
                return error;
            int value = int.Parse(input, CultureInfo.InvariantCulture);
            character.Experience = value;
            return character.Experience == value ? null : "Deadfire did not retain the requested experience.";
        }

        private static string ValidateExperience(CharacterStatsMutable character, string input)
        {
            int minimum = CharacterStatsUtility.ExperienceNeededForLevel(character.Level);
            return int.TryParse(input, NumberStyles.None, CultureInfo.InvariantCulture, out int value) &&
                value >= minimum && value <= character.GetMaxExperienceObtainable() ? null :
                "Enter experience between the current allocated level and Deadfire's experience cap.";
        }

        private static string WriteLevel(CharacterStatsMutable character, string input)
        {
            string validation = ValidateLevel(character, input);
            if (validation != null)
                return validation;
            int level = int.Parse(input, CultureInfo.InvariantCulture);
            string error = WriteExperience(character, Number(CharacterStatsUtility.ExperienceNeededForLevel(level)));
            return error ?? (character.GetLevelBasedOnExperience() == level ? null : "Deadfire did not retain the requested level threshold.");
        }

        private static string ValidateLevel(CharacterStatsMutable character, string input) =>
            int.TryParse(input, NumberStyles.None, CultureInfo.InvariantCulture, out int level) &&
            level >= character.Level && level <= CharacterStats.PlayerLevelCap ? null :
            "Enter a level between the character's allocated level and Deadfire's level cap.";

        private static IReadOnlyList<Choice> CultureChoices(CharacterStatsMutable character)
        {
            var list = new List<CultureGameData>();
            ResourceManager.GetGameDataObjects(list);
            return Ordered(list.Where(item => item != null && item != character.Culture &&
                item.CharacterCreationBackgrounds?.Contains(character.Background) == true)
                .Select(item => DataChoice(item, item.GetDisplayName(), target =>
                {
                    target.SetCulture(item);
                    target.ResetCachedStats();
                    return target.Culture == item;
                })));
        }

        private static IReadOnlyList<Choice> BackgroundChoices(CharacterStatsMutable character)
        {
            var options = character.Culture?.CharacterCreationBackgrounds;
            return options == null ? Array.Empty<Choice>() :
                Ordered(options.Where(item => item != null && item != character.Background)
                    .Select(item => DataChoice(item, item.GetDisplayName(), target =>
                    {
                        target.SetBackground(item);
                        target.ResetCachedStats();
                        return target.Background == item;
                    })));
        }

        private static IReadOnlyList<Choice> CultureBackgroundChoices(CharacterStatsMutable character)
        {
            var cultures = new List<CultureGameData>();
            ResourceManager.GetGameDataObjects(cultures);
            var choices = new List<Choice>();
            foreach (CultureGameData culture in cultures)
            {
                if (culture == null || culture.CharacterCreationBackgrounds == null || string.IsNullOrWhiteSpace(culture.GetDisplayName()))
                    continue;
                foreach (BackgroundGameData background in culture.CharacterCreationBackgrounds)
                {
                    if (background == null || string.IsNullOrWhiteSpace(background.GetDisplayName()) ||
                        (culture == character.Culture && background == character.Background))
                        continue;
                    choices.Add(new Choice(culture.GetDisplayName() + " / " + background.GetDisplayName(),
                        culture.ID.ToString("N") + "/" + background.ID, target =>
                        {
                            target.SetCulture(culture);
                            target.SetBackground(background);
                            target.ResetCachedStats();
                            return target.Culture == culture && target.Background == background;
                        }));
                }
            }
            return Ordered(choices);
        }

        private static IReadOnlyList<Choice> PersonalityChoices(CharacterStatsMutable character)
        {
            var list = new List<PersonalityGameData>();
            ResourceManager.GetGameDataObjects(list);
            return Ordered(list.Where(item => item != null && item != character.PersonalityData && item.AvailableInCharacterCreation)
                .Select(item => DataChoice(item, item.GetLocalizedName(), target =>
                {
                    target.SetPersonality(item);
                    return target.PersonalityData == item;
                })));
        }

        private static bool CanRebuildAppearance(CharacterStatsMutable character)
        {
            NPCAppearance appearance = character.GetComponent<NPCAppearance>();
            return IsConscious(character) && IsWatcher(character) && appearance != null &&
                string.IsNullOrEmpty(appearance.nudeModelOverride) && string.IsNullOrEmpty(appearance.skinPathOverride) &&
                string.IsNullOrEmpty(appearance.nudeAppearanceOverride) && character.Gender != Gender.Neuter;
        }

        private static IReadOnlyList<Choice> AncestryChoices(CharacterStatsMutable character)
        {
            var races = CharacterProgressionGameData.Instance?.CharacterCreationValidRaces;
            if (races == null)
                return Array.Empty<Choice>();
            return Ordered(races.Where(race => race != null && race.IsKith && race.CharacterCreationSubraces != null)
                .SelectMany(race => race.CharacterCreationSubraces)
                .Where(subrace => subrace != null && subrace.Race != null && subrace != character.SubraceData &&
                    HasHeadFor(subrace, character.Gender))
                .Select(subrace => DataChoice(subrace, subrace.Race.Type + " / " + subrace.Type,
                    target => ConvertAppearance(target, subrace, target.Gender))));
        }

        private static IReadOnlyList<Choice> GenderChoices(CharacterStatsMutable character)
        {
            Gender next = character.Gender == Gender.Male ? Gender.Female : Gender.Male;
            SubraceGameData ancestry = character.SubraceData;
            if (!HasHeadFor(ancestry, next))
                return Array.Empty<Choice>();
            return new[] { new Choice(next.ToString(), next.ToString(), target => ConvertAppearance(target, ancestry, next)) };
        }

        private static string BodyRead(CharacterStatsMutable character) =>
            character.GetComponent<NPCAppearance>().RacialBodyType.ToString();

        private static IReadOnlyList<Choice> BodyChoices(CharacterStatsMutable character)
        {
            Race race = character.CharacterRace;
            if (!HasHeadFor(character.SubraceData, character.Gender))
                return Array.Empty<Choice>();
            Race current = character.GetComponent<NPCAppearance>().RacialBodyType;
            if (race == Race.Godlike)
            {
                return Ordered(BodyRaces().Where(body => body.Type != current)
                    .Select(body => DataChoice(body, body.GetDisplayName(), target => ApplyBody(target, body.Type))));
            }
            return race == current ? Array.Empty<Choice>() :
                new[] { new Choice(race.ToString(), race.ToString(), target => ApplyBody(target, race)) };
        }

        private static IEnumerable<RaceGameData> BodyRaces() =>
            (CharacterProgressionGameData.Instance?.CharacterCreationValidRaces ?? new List<RaceGameData>())
            .Where(race => race != null && race.IsKith && race.Type != Race.Godlike);

        private static bool ApplyBody(CharacterStatsMutable target, Race race)
        {
            NPCAppearance appearance = target.GetComponent<NPCAppearance>();
            appearance.RacialBodyType = race;
            return RefreshAppearance(target, appearance) && appearance.RacialBodyType == race;
        }

        private static bool HasHeadFor(SubraceGameData subrace, Gender gender) =>
            HeadChoices(subrace, gender).Any(piece => piece != null && !string.IsNullOrEmpty(piece.ModelVisualDataPath));

        private static Game.GameData.AppearancePiece[] HeadChoices(SubraceGameData subrace, Gender gender)
        {
            if (subrace == null)
                return Array.Empty<Game.GameData.AppearancePiece>();
            SubraceAppearanceData data = NPCAppearanceOptionsGameData.Instance?.GetSubraceAppearanceData(subrace);
            return (gender == Gender.Male ? data?.MaleHeadAppearancePieces : data?.FemaleHeadAppearancePieces)
                ?? Array.Empty<Game.GameData.AppearancePiece>();
        }

        private static bool ConvertAppearance(CharacterStatsMutable target, SubraceGameData ancestry, Gender gender)
        {
            Game.GameData.AppearancePiece head = HeadChoices(ancestry, gender)
                .FirstOrDefault(piece => piece != null && !string.IsNullOrEmpty(piece.ModelVisualDataPath));
            NPCAppearance appearance = target.GetComponent<NPCAppearance>();
            if (head == null || appearance == null)
                return false;
            Race body = ancestry.Race.Type;
            if (body == Race.Godlike)
            {
                Race preferred = appearance.RacialBodyType;
                RaceGameData resolved = BodyRaces().FirstOrDefault(race => race.Type == preferred) ?? BodyRaces().FirstOrDefault();
                if (resolved == null)
                    return false;
                body = resolved.Type;
            }
            target.SetGender(gender);
            target.SetCharacterRace(ancestry.Race);
            target.SetCharacterSubrace(ancestry);
            appearance.RacialBodyType = body;
            appearance.headAppearance = new Game.AppearancePiece(head, AppearancePieceType.Head);
            appearance.hasHair = false;
            appearance.hasFacialHair = false;
            target.RefreshRacialAbilities();
            target.ResetCachedStats();
            if (!RefreshAppearance(target, appearance) || appearance.RacialBodyType != body || target.Gender != gender ||
                target.CharacterRace != ancestry.Race.Type || target.CharacterSubrace != ancestry.Type)
                return false;
            StringTableManager.PlayerGender = target.Gender;
            return true;
        }

        private static IReadOnlyList<Choice> AppearanceChoices(CharacterStatsMutable character, AppearancePieceType type)
        {
            SubraceAppearanceData ancestry = NPCAppearanceOptionsGameData.Instance?.GetSubraceAppearanceData(character.SubraceData);
            if (ancestry == null)
                return Array.Empty<Choice>();
            HairLists hair = character.Gender == Gender.Male ? NPCAppearanceOptionsGameData.Instance.MaleHairLists :
                NPCAppearanceOptionsGameData.Instance.FemaleHairLists;
            Game.GameData.AppearancePiece[] pieces = type == AppearancePieceType.Head ? HeadChoices(character.SubraceData, character.Gender) :
                type == AppearancePieceType.Hair && ancestry.CanHaveHair ? hair?.HairAppearancePieces :
                type == AppearancePieceType.FacialHair && ancestry.CanHaveFacialHair ? hair?.FacialHairAppearancePieces : null;
            if (pieces == null)
                return Array.Empty<Choice>();
            var options = new List<Choice>();
            for (int index = 0; index < pieces.Length; index++)
            {
                Game.GameData.AppearancePiece piece = pieces[index];
                if (piece == null || string.IsNullOrEmpty(piece.ModelVisualDataPath))
                    continue;
                options.Add(new Choice(type + " " + Number(index + 1),
                    character.CharacterSubrace + "/" + character.Gender + "/" + piece.ModelVisualDataPath,
                    target => WritePiece(target, type, piece)));
            }
            if (type != AppearancePieceType.Head)
                options.Insert(0, new Choice("None", "none", target => WritePiece(target, type, null)));
            return options;
        }

        private static string PieceName(Game.AppearancePiece piece) => piece?.modelVisualData != null ? piece.modelVisualData.name : NameOf(piece?.ModelVisualDataName);

        private static bool WritePiece(CharacterStatsMutable target, AppearancePieceType type, Game.GameData.AppearancePiece template)
        {
            NPCAppearance appearance = target.GetComponent<NPCAppearance>();
            Game.AppearancePiece replacement = template == null ? null : new Game.AppearancePiece(template, type);
            if (replacement != null && replacement.modelVisualData == null) return false;
            switch (type)
            {
                case AppearancePieceType.Head: appearance.headAppearance = replacement; break;
                case AppearancePieceType.Hair:
                    appearance.hasHair = replacement != null;
                    if (replacement != null) appearance.hairAppearance = replacement;
                    break;
                case AppearancePieceType.FacialHair:
                    appearance.hasFacialHair = replacement != null;
                    if (replacement != null) appearance.facialHairAppearance = replacement;
                    break;
            }
            return RefreshAppearance(target, appearance) && PieceMatches(appearance, type, replacement);
        }

        private static bool RefreshAppearance(CharacterStatsMutable character, NPCAppearance appearance)
        {
            appearance.ForceRegenerate();
            if (UICharacterSheetManager.Instance != null && UICharacterSheetManager.Instance.IsVisible)
                Paperdoll.LoadOrCreatePaperDoll(character.gameObject);
            return appearance != null;
        }

        private static IReadOnlyList<Choice> NativeAppearanceChoices(CharacterStatsMutable character) =>
            new[] { new Choice("Open customization", "customize", target =>
            {
                UICharacterCustomizeManager manager = UICharacterCustomizeManager.Instance;
                manager.LoadCharacter(target);
                UIWindowManager.Instance.SuspendFor(manager);
                return manager.ShowWindow() && manager.IsVisible && manager.SelectedObject == target;
            }) };

        private static void AddColorField(List<Field> fields, string name, CharacterColorType color)
        {
            fields.Add(new Field(name, "Enter a six-digit RGB color such as #866647. The checkpoint preserves the previous appearance.",
                character => "#" + ColorUtility.ToHtmlStringRGB(character.GetComponent<NPCAppearance>().GetColor(color)),
                write: (character, input) =>
                {
                    if (input.Length != 7 || input[0] != '#' || !ColorUtility.TryParseHtmlString(input, out Color value))
                        return "Enter a color in #RRGGBB format.";
                    NPCAppearance appearance = character.GetComponent<NPCAppearance>();
                    appearance.SetColor(color, value);
                    RefreshAppearance(character, appearance);
                    return ColorUtility.ToHtmlStringRGB(appearance.GetColor(color)) == ColorUtility.ToHtmlStringRGB(value)
                        ? null : "Deadfire could not confirm the new color.";
                }, admit: character => IsConscious(character) && character.GetComponent<NPCAppearance>() != null,
                validate: (character, input) => input.Length == 7 && input[0] == '#' && ColorUtility.TryParseHtmlString(input, out _)
                    ? null : "Enter a color in #RRGGBB format."));
        }

        private static bool HasAbilities(CharacterStatsMutable character) => IsConscious(character) && character.AbilityList != null;
        private static string AbilitySummary(CharacterStatsMutable character) => Number(character.AbilityList.Abilities.Count) + " current abilities";

        private static IEnumerable<GenericAbilityGameData> TrainableAbilities(CharacterStatsMutable character, bool animal)
        {
            var candidates = new Dictionary<Guid, GenericAbilityGameData>();
            CharacterStats.CoreData stats = character.GetCopyOfCoreData();
            foreach (CharacterClassGameData playerClass in character.GetClasses())
            {
                ClassProgressionTableGameData table = ProgressionTableManagerGameData.Instance?.GetClassProgressionTable(playerClass);
                if (table == null)
                    continue;
                foreach (UnlockableAbility entry in table.GetAbilities())
                {
                    if (entry == null || !(entry.AddAbility is GenericAbilityGameData ability) || ability == null ||
                        ability.GrantedViaScript || entry.Prerequisites?.IsMutuallyExclusiveUpgrade == true ||
                        entry.HideFromUI() || !entry.RequirementsMet(stats) || ability.IsModal || ability.AbilityClass != playerClass ||
                        (entry.ActivationObject == ProgressionActivationObject.AnimalCompanion) != animal)
                        continue;
                    candidates[ability.ID] = ability;
                }
            }
            return candidates.Values;
        }

        private static IReadOnlyList<Choice> LearnChoices(CharacterStatsMutable character) =>
            Ordered(TrainableAbilities(character, false).Where(ability => !character.AbilityList.HasAbility(ability))
                .Select(ability => DataChoice(ability, ability.GetDisplayName(character.Gender), target =>
                {
                    GenericAbility added = target.AbilityList.AddAbility(ability, AbilitySource.Script);
                    if (added == null || added.Source != AbilitySource.Script || target.AbilityList.GetAbilityInstanceCount(ability) != 1)
                        return false;
                    TrackLearnedAbility(target, added);
                    return true;
                })));

        private static IReadOnlyList<Choice> RemoveAbilityChoices(CharacterStatsMutable character) =>
            Ordered(character.AbilityList.Abilities.Where(ability => ability != null && ability.Source == AbilitySource.Script &&
                ability.GenericAbilityData != null && (!ability.IsActive || ability.GenericAbilityData.IsPassive) &&
                character.AbilityList.GetAbilityInstanceCount(ability.GenericAbilityData) == 1 && SafeToUnlearn(character, ability))
                .Select(ability => ability.GenericAbilityData)
                .Select(data => DataChoice(data, data.GetDisplayName(character.Gender), target =>
                    target.AbilityList.RemoveAbility(data, AbilitySource.Script) && !target.AbilityList.HasAbility(data))));

        private static bool CanOpenWindow(UIHudWindow window) =>
            window != null && !window.IsVisible && UIWindowManager.Instance != null && UIWindowManager.Instance.WindowCanShow(window);

        private static bool CanRetrain(CharacterStatsMutable character) =>
            IsConscious(character) && character.AbilityList != null && character.GetClasses().Count > 0 &&
            character.GetLevelBasedOnExperience() >= 2 &&
            CanOpenWindow(UICharacterCreationManager.Instance);

        private static bool CanChangeBuild(CharacterStatsMutable character) =>
            CanReplaceClass(character) && (character.GetClasses().Any(IsRanger)
                ? DeadfireRangerCompanionLifecycle.CanChange(character, true, true)
                : GameUtilities.FindAnimalCompanion(character.gameObject) == null);

        private static IReadOnlyList<Choice> RetrainChoices(CharacterStatsMutable character) =>
            new[] { new Choice("Retrain " + character.CharacterClassTitle, "retrain/" + ClassIdentity(character),
                target => OpenRetraining(target, null, null)) };

        private static string ClassIdentity(CharacterStatsMutable character) => string.Join("/", character.GetAllClassLevelData()
            .Where(pair => pair.Value.HasClass())
            .OrderBy(pair => pair.Key.ID)
            .Select(pair => pair.Key.ID + "/" + pair.Value.CharacterSubClass?.ID + "/" + pair.Value.ClassLevel));

        private static IReadOnlyList<Choice> SubclassChoices(CharacterStatsMutable character)
        {
            var choices = new List<Choice>();
            CharacterSubClassGameData none = GlobalReferencesGameData.Instance?.NoneSubclass;
            if (none == null)
                return choices;
            var subclasses = CustomGameDataLookup.GetAllSubclasses();
            Dictionary<CharacterClassGameData, CharacterClassLevelData> levels = character.GetAllClassLevelData();
            foreach (var pair in levels.Where(level => level.Value.HasClass()))
            {
                CharacterClassGameData selectedClass = pair.Key;
                if (IsRanger(selectedClass) && !EditableRangerSlot(character))
                    continue;
                CharacterSubClassGameData other = levels.Where(level => level.Key != selectedClass && level.Value.HasClass())
                    .Select(level => level.Value.CharacterSubClass).FirstOrDefault() ?? none;
                bool retainsBond = levels.Any(level => level.Value.HasClass() && IsRanger(level.Key));
                if (retainsBond && !DeadfireRangerCompanionLifecycle.CanChange(character, true, true))
                    continue;
                string context = ClassIdentity(character);
                string companionLabel = string.Empty;
                if (retainsBond)
                {
                    context += "/" + RangerCompanionIdentity(character, null);
                    companionLabel = " · " + RangerCompanionChangeLabel(character, true, true, null);
                }
                if (!selectedClass.RequireSubclass && CharacterSubClassGameData.SubclassesAreCompatible(other, none) &&
                    !DataObject.IsNullOrEmpty(pair.Value.CharacterSubClass) &&
                    pair.Value.CharacterSubClass != none &&
                    KeepsRangerCompanionStyle(selectedClass, pair.Value.CharacterSubClass, none))
                {
                    choices.Add(new Choice(selectedClass.GetDisplayName() + " / " + PartyText("reject.base", "Base class") + companionLabel,
                        "base/" + selectedClass.ID + "/" + context, target => OpenRetraining(target, selectedClass, none),
                        requiresRangerCheckpoint: retainsBond || !IsWatcher(character)));
                }
                foreach (CharacterSubClassGameData candidate in subclasses)
                {
                    if (candidate == null || candidate == pair.Value.CharacterSubClass || candidate.ForClass != selectedClass ||
                        candidate.HideInCharacterCreation || !CharacterSubClassGameData.SubclassesAreCompatible(other, candidate) ||
                        !KeepsRangerCompanionStyle(selectedClass, pair.Value.CharacterSubClass, candidate))
                        continue;
                    string identity = candidate.ID.ToString("N") + "/" + context;
                    choices.Add(new Choice(selectedClass.GetDisplayName() + " / " + candidate.GetDisplayName() + companionLabel,
                        identity, target => OpenRetraining(target, selectedClass, candidate),
                        requiresRangerCheckpoint: retainsBond || !IsWatcher(character)));
                }
            }
            return Ordered(choices);
        }

        private static bool OpenRetraining(CharacterStatsMutable character, CharacterClassGameData selectedClass,
            CharacterSubClassGameData subclass, CharacterClassGameData replace = null, GenericAbilityGameData companion = null)
        {
            if (selectedClass != null && !ValidClassDraft(character, selectedClass, subclass, replace))
                return false;
            if (replace == null && IsRanger(selectedClass) &&
                (!character.GetAllClassLevelData().TryGetValue(selectedClass, out CharacterClassLevelData rangerClass) ||
                    !KeepsRangerCompanionStyle(selectedClass, rangerClass.CharacterSubClass, subclass)))
                return false;
            int originalExperience = character.Experience;
            var retained = replace == null ? Array.Empty<KeyValuePair<CharacterClassGameData, CharacterSubClassGameData>>() :
                character.GetAllClassLevelData().Where(pair => pair.Key != replace && pair.Value.HasClass())
                    .Select(pair => new KeyValuePair<CharacterClassGameData, CharacterSubClassGameData>(pair.Key, pair.Value.CharacterSubClass))
                    .ToArray();
            bool retainsBond = replace == null && selectedClass != null && character.GetClasses().Any(IsRanger);
            bool wasRanger = retainsBond || (replace != null && (IsRanger(replace) || retained.Any(pair => IsRanger(pair.Key))));
            bool isRanger = retainsBond || (replace != null && (IsRanger(selectedClass) || retained.Any(pair => IsRanger(pair.Key))));
            void ResetProgression()
            {
                // A nonempty authored progression table forces the original class
                // and subclasses back into place even on the next inn retrain.
                // Use Deadfire's persistent manual path for a custom class only.
                if (selectedClass != null && !IsWatcher(character))
                    character.SetProgressionTable(null);
                if (replace != null)
                {
                    character.ClearAllProgressionAbilitiesAndTalents(false);
                    character.AbilityList.AbilitiesLevel1.RemoveAll(data => data != null && data.AbilityClass == replace);
                    // Incrementing through the native setter creates the sparse class row before applying its subclass.
                    character.SetClassLevel(selectedClass, 1);
                    character.SetSubclass(selectedClass, subclass);
                    character.SetClassLevel(replace, 0);
                    character.SetSubclass(replace, CharacterSubClassGameData.Empty);
                }
                else if (selectedClass != null)
                {
                    character.ClearAllProgressionAbilitiesAndTalents(false);
                    character.AbilityList.AbilitiesLevel1.RemoveAll(data => data != null && data.AbilityClass == selectedClass);
                    character.SetSubclass(selectedClass, subclass);
                }
                character.RefreshProgressionAbilities(selectedClass == null);
                var progression = IsWatcher(character) ? null : character.ProgressionTable;
                CharacterProgression.HandleCharacterProgressionPartyMember(character, progression, true, false);
                character.Experience = originalExperience;
            }

            if (wasRanger || isRanger)
            {
                if (!DeadfireRangerCompanionLifecycle.TryChange(character, wasRanger, isRanger, companion,
                    ResetProgression, out string error))
                {
                    Debug.LogWarning("Reforged Ranger replacement could not settle the native companion. " + error);
                    return false;
                }
            }
            else
                ResetProgression();

            Health health = character.GetComponent<Health>();
            health.ResetCachedStats();
            health.SetCurrentHealth(health.MaxHealth, null, null, true);
            if (selectedClass != null && (!character.GetAllClassLevelData().TryGetValue(selectedClass, out CharacterClassLevelData updated) ||
                updated.CharacterSubClass != subclass || !updated.HasClass() ||
                (replace != null && (character.GetClassLevel(replace) != 0 || character.GetClasses().Count != retained.Length + 1 ||
                    !retained.All(pair => character.GetAllClassLevelData().TryGetValue(pair.Key, out CharacterClassLevelData live) &&
                        live.HasClass() && live.CharacterSubClass == pair.Value)))))
                return false;
            UICharacterCreationManager manager = UICharacterCreationManager.Instance;
            manager.OpenCharacterCreation(UICharacterCreationManager.CharacterCreationType.LevelUp, character.gameObject,
                0, character.Level + 1, originalExperience, true);
            if (!manager.IsVisible || manager.TargetCharacter != character.gameObject ||
                manager.CreationType != UICharacterCreationManager.CharacterCreationType.LevelUp)
                return false;
            string name = null;
            if (isRanger)
            {
                if (manager.ActiveCharacter == null || !TryInitializeRangerName(character, companion, out name))
                    return false;
                if (name != null)
                    manager.ActiveCharacter.AnimalName = name;
            }
            return !(wasRanger || isRanger || (selectedClass != null && !IsWatcher(character))) ||
                RecordRangerDraft(character, isRanger, name);
        }

        private static IReadOnlyList<Choice> ClassChoices(CharacterStatsMutable character)
        {
            CharacterClassGameData[] currentClasses = character.GetClasses().ToArray();
            CharacterSubClassGameData none = GlobalReferencesGameData.Instance?.NoneSubclass;
            if (none == null || currentClasses.Any(entry => DataObject.IsNullOrEmpty(entry) || entry.ID == Guid.Empty))
                return Array.Empty<Choice>();
            var choices = new List<Choice>();
            var subclasses = CustomGameDataLookup.GetAllSubclasses();
            var tables = ProgressionTableManagerGameData.Instance?.ClassTables;
            if (tables == null)
                return choices;
            foreach (CharacterClassGameData current in currentClasses)
            {
                if (IsRanger(current) && !EditableRangerSlot(character)) continue;
                if (character.AbilityList.Abilities.Any(ability => ability != null && ability.AbilityClass == current &&
                    ability.IsActive && ability.GenericAbilityData?.IsPassive != true &&
                    (!IsRanger(current) || !IsRangerAnimalSummon(ability))))
                    continue;
                CharacterClassGameData otherClass = currentClasses.FirstOrDefault(entry => entry != current);
                CharacterSubClassGameData other = otherClass == null ? none :
                    character.GetAllClassLevelData()[otherClass].CharacterSubClass ?? none;
                foreach (ClassProgressionTable table in tables)
                {
                    CharacterClassGameData nextClass = table?.CharacterClass;
                    if (DataObject.IsNullOrEmpty(nextClass) || (IsRanger(nextClass) && !EditableRangerSlot(character)) || currentClasses.Contains(nextClass) ||
                        string.IsNullOrWhiteSpace(nextClass.GetDisplayName()) || character.GetClassLevel(nextClass) != 0)
                        continue;
                    bool keepsRanger = IsRanger(otherClass);
                    bool wasRanger = keepsRanger || IsRanger(current);
                    bool isRanger = keepsRanger || IsRanger(nextClass);
                    if ((wasRanger || isRanger)
                        ? !DeadfireRangerCompanionLifecycle.CanChange(character, wasRanger, isRanger)
                        : GameUtilities.FindAnimalCompanion(character.gameObject) != null)
                        continue;
                    if (!nextClass.RequireSubclass && CharacterSubClassGameData.SubclassesAreCompatible(other, none))
                        AddClassChoices(choices, character, current, nextClass, none, currentClasses.Length > 1, wasRanger, isRanger);
                    foreach (CharacterSubClassGameData subclass in subclasses)
                        if (subclass != null && !subclass.HideInCharacterCreation && subclass.ForClass == nextClass &&
                            CharacterSubClassGameData.SubclassesAreCompatible(other, subclass))
                            AddClassChoices(choices, character, current, nextClass, subclass, currentClasses.Length > 1, wasRanger, isRanger);
                }
            }
            return Ordered(choices);
        }

        private static bool IsRanger(CharacterClassGameData playerClass) =>
            !DataObject.IsNullOrEmpty(playerClass) && playerClass.ID == GlobalReferencesGameData.Instance?.RangerClassID;

        private static void AddClassChoices(List<Choice> choices, CharacterStatsMutable character,
            CharacterClassGameData current, CharacterClassGameData nextClass, CharacterSubClassGameData subclass,
            bool identifySource, bool wasRanger, bool isRanger)
        {
            if (!wasRanger && isRanger)
            {
                foreach (GenericAbilityGameData species in RangerSpecies(character, current, nextClass, subclass))
                    choices.Add(ClassChoice(character, current, nextClass, subclass, identifySource, wasRanger, isRanger, species));
                return;
            }
            choices.Add(ClassChoice(character, current, nextClass, subclass, identifySource, wasRanger, isRanger, null));
        }

        private static Choice ClassChoice(CharacterStatsMutable character, CharacterClassGameData current,
            CharacterClassGameData nextClass, CharacterSubClassGameData subclass, bool identifySource,
            bool wasRanger, bool isRanger, GenericAbilityGameData species)
        {
            bool rangerTransition = wasRanger || isRanger;
            string name = nextClass.GetDisplayName();
            if (!DataObject.IsNullOrEmpty(subclass) && subclass != GlobalReferencesGameData.Instance?.NoneSubclass)
                name += " / " + subclass.GetDisplayName();
            if (identifySource)
                name = current.GetDisplayName() + " → " + name;
            string identity = nextClass.ID.ToString("N") + "/" + current.ID + "/" + subclass?.ID + "/" + ClassIdentity(character);
            if (rangerTransition)
            {
                name += " · " + RangerCompanionChangeLabel(character, wasRanger, isRanger, species);
                identity += "/" + RangerCompanionIdentity(character, species);
            }
            return new Choice(name, identity, target => OpenRetraining(target, nextClass, subclass, current, species),
                requiresRangerCheckpoint: rangerTransition || !IsWatcher(character));
        }

        private static IReadOnlyList<Choice> PartyRosterChoices(CharacterStatsMutable character) =>
            new[] { new Choice("Open party management", "roster", target =>
            {
                UIPartyManager manager = UIPartyManager.Instance;
                return manager != null && manager.ShowWindowScripted(true) && manager.IsVisible;
            }) };
    }
}
