using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Game;
using Game.GameData;
using Game.UI;
using HarmonyLib;
using UnityEngine;

namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class DeadfireCharacter
    {
        private const string RangerSaveGuardId = "unityconsole.reforged.ranger-allocation";
        private static string RangerSavePause => PartyText("guard.busy", "Saving is paused until retraining ends or its checkpoint is restored.");
        private static readonly Guid GhostHeartSubclassId = new Guid("ed5dd843-caaa-4ab7-b41b-f8953fe9b09f");
        private static readonly MethodInfo NativeSave = AccessTools.DeclaredMethod(typeof(SaveLoadManager),
            nameof(SaveLoadManager.SaveGame), new[] { typeof(SaveLoadManager.SaveGameType), typeof(string) });
        private static readonly MethodInfo NativeSaveRequest = AccessTools.DeclaredMethod(typeof(GameResources),
            nameof(GameResources.SaveGame), new[] { typeof(string), typeof(string), typeof(string).MakeByRefType() });
        private static readonly MethodInfo NativeAutosave = AccessTools.DeclaredMethod(typeof(GameState), nameof(GameState.Autosave));
        private static RangerAllocation rangerAllocation;

        private sealed class RangerAllocation
        {
            internal Preview Edit;
            internal DeadfireTravelCheckpoint Checkpoint;
            internal UICharacterCreationManager Window;
            internal Guid PlayerSession;
            internal Guid PrimaryId;
            internal Guid[] StoryGrants;
            internal int Level, Experience;
            internal bool ObservedFinish, Restoring, LoggedSaveRefusal;
            internal bool HasRanger;
            internal string AnimalName;
            internal Guid AbilityId, AbilityDataId;
            internal AnimalCompanionManager CompanionManager;
            internal GameObject Animal;
            internal Dictionary<Guid, Guid> Classes;
            internal Harmony SaveGuard;

            internal bool MatchesPlayer => Edit.Player != null && ReferenceEquals(Edit.Player, GameState.PlayerCharacter) &&
                Edit.Player.SessionID == PlayerSession && Edit.SceneLoads == GameState.NumSceneLoads;

            internal bool MatchesActor => MatchesPlayer && Edit.Character != null &&
                (PrimaryId == Guid.Empty ? Edit.Player.GetComponent<CharacterStatsMutable>() == Edit.Character :
                    ActivePrimary(Edit.Character)?.PartyMemberReferenceGuid == PrimaryId) &&
                Edit.Character.GetUniqueID() == Edit.CharacterId;

            internal bool OwnWindow => Window != null && Window.IsVisible && Window.TargetCharacter == Edit.Character.gameObject &&
                Window.CreationType == UICharacterCreationManager.CharacterCreationType.LevelUp;

            internal void OnLevelUp(CharacterStats character)
            {
                if (Classes != null && MatchesActor && OwnWindow && ReferenceEquals(character, Edit.Character) &&
                    character.Level == Level && character.Experience == Experience)
                    ObservedFinish = true;
            }
        }

        internal static string RangerAllocationStatus => rangerAllocation?.MatchesPlayer == true ? RangerSavePause : null;

        private static bool TryBeginRangerAllocation(Preview edit, DeadfireTravelCheckpoint checkpoint, out string error)
        {
            Player player = GameState.PlayerCharacter;
            UICharacterCreationManager window = UICharacterCreationManager.Instance;
            if (rangerAllocation != null || player == null || player.SessionID == Guid.Empty || window == null ||
                NativeSave == null || NativeSaveRequest == null || NativeAutosave == null ||
                !ReferenceEquals(edit.Player, player) || (!IsWatcher(edit.Character) && !CanReplaceClass(edit.Character)))
                return Refuse(PartyText("guard.refused", "Saving could not be guarded. Your class is unchanged."), out error);
            var state = new RangerAllocation
            {
                Edit = edit,
                Checkpoint = checkpoint,
                Window = window,
                PlayerSession = player.SessionID,
                PrimaryId = IsWatcher(edit.Character) ? Guid.Empty : ActivePrimary(edit.Character).PartyMemberReferenceGuid,
                StoryGrants = edit.Character.AbilityList.Abilities.Where(ability => ability != null &&
                    ability.Source == AbilitySource.Script && ability.GenericAbilityData != null)
                    .Select(ability => ability.GenericAbilityData.ID).ToArray(),
                Level = edit.Character.GetMaxLevelCanLevelUpTo(),
                Experience = edit.Character.Experience,
                SaveGuard = new Harmony(RangerSaveGuardId)
            };
            rangerAllocation = state;
            try
            {
                PatchRangerSave(state, NativeSave, nameof(GuardRangerSave));
                PatchRangerSave(state, NativeSaveRequest, nameof(GuardRangerSaveRequest));
                PatchRangerSave(state, NativeAutosave, nameof(GuardRangerAutosave));
                edit.Character.OnLevelUp += state.OnLevelUp;
            }
            catch (Exception exception)
            {
                StopRangerAllocation();
                Debug.LogWarning("Reforged could not begin its Ranger checkpoint guard. " + exception.GetType().Name);
                return Refuse(PartyText("guard.refused", "Saving could not be guarded. Your class is unchanged."), out error);
            }
            error = null;
            return true;
        }

        private static void PatchRangerSave(RangerAllocation state, MethodInfo method, string prefix)
        {
            var handler = new HarmonyMethod(typeof(DeadfireCharacter), prefix) { priority = Priority.First };
            state.SaveGuard.Patch(method, prefix: handler);
            if (Harmony.GetPatchInfo(method)?.Prefixes.Any(patch => patch.owner == RangerSaveGuardId &&
                patch.PatchMethod == handler.method) != true)
                throw new InvalidOperationException("Deadfire's save guard could not be verified.");
        }

        private static bool RangerSaveAllowed()
        {
            RangerAllocation state = rangerAllocation;
            if (state?.MatchesPlayer != true)
                return true;
            if (!state.LoggedSaveRefusal)
            {
                state.LoggedSaveRefusal = true;
                Debug.Log(RangerSavePause);
            }
            return false;
        }

        private static bool GuardRangerSave(ref string __result)
        {
            if (RangerSaveAllowed())
                return true;
            __result = string.Empty;
            return false;
        }

        private static bool GuardRangerSaveRequest(ref bool __result, ref string __2)
        {
            if (RangerSaveAllowed())
                return true;
            __2 = string.Empty;
            __result = false;
            return false;
        }

        private static bool GuardRangerAutosave() => RangerSaveAllowed();

        private static GenericAbility[] OwnedRangerAbilities(CharacterStatsMutable character) =>
            character.AbilityList.Abilities.Where(IsRangerAnimalSummon).ToArray();

        private static bool IsRangerAnimalSummon(GenericAbility ability) => ability != null &&
            ability.Attack is AttackSummon attack && attack.AttackSummonData?.SummonType == AISummonType.AnimalCompanion;

        private static bool KeepsRangerCompanionStyle(CharacterClassGameData characterClass, CharacterSubClassGameData before,
            CharacterSubClassGameData after) => !IsRanger(characterClass) ||
            ((before?.ID == GhostHeartSubclassId) == (after?.ID == GhostHeartSubclassId));

        private static bool HasOtherGhostHeart(Dictionary<CharacterClassGameData, CharacterClassLevelData> classes,
            CharacterClassGameData selectedClass) => selectedClass != null && !IsRanger(selectedClass) &&
            classes.Any(pair => IsRanger(pair.Key) && pair.Value.HasClass() && pair.Value.CharacterSubClass?.ID == GhostHeartSubclassId);

        private static bool RecordRangerDraft(CharacterStatsMutable character, bool hasRanger, string name)
        {
            RangerAllocation state = rangerAllocation;
            if (state == null || !state.MatchesActor || !ReferenceEquals(state.Edit.Character, character) || !state.OwnWindow)
                return false;
            GenericAbility[] abilities = OwnedRangerAbilities(character);
            if (abilities.Length != (hasRanger ? 1 : 0))
                return false;
            AnimalCompanionManager manager = character.GetComponent<AnimalCompanionManager>();
            GameObject animal = manager == null ? null : manager.AnimalCompanion;
            if (!hasRanger && animal != null)
                return false;
            Guid abilityId = Guid.Empty;
            Guid abilityDataId = Guid.Empty;
            if (hasRanger)
            {
                GenericAbility summon = abilities[0];
                if (summon.Owner != character.gameObject || summon.GenericAbilityData == null)
                    return false;
                abilityId = summon.GetUniqueID();
                abilityDataId = summon.GenericAbilityData.ID;
                if (abilityId == Guid.Empty || abilityDataId == Guid.Empty)
                    return false;
            }
            state.HasRanger = hasRanger;
            state.AnimalName = name;
            state.CompanionManager = manager;
            state.Animal = animal;
            state.AbilityId = abilityId;
            state.AbilityDataId = abilityDataId;
            state.Classes = ActiveClassIds(character);
            return true;
        }

        private static Dictionary<Guid, Guid> ActiveClassIds(CharacterStatsMutable character) =>
            character.GetAllClassLevelData().Where(pair => pair.Value.HasClass()).ToDictionary(pair => pair.Key.ID,
                pair => pair.Value.CharacterSubClass?.ID ?? Guid.Empty);

        private static string RangerCompletionProblem(RangerAllocation state)
        {
            if (!state.MatchesActor || state.Classes == null)
                return "draft ownership";
            CharacterStatsMutable actor = state.Edit.Character;
            if (actor.Level != state.Level)
                return "native level";
            if (actor.Experience != state.Experience)
                return "native experience";
            if (!state.ObservedFinish)
                return "native completion event";
            if (state.PrimaryId != Guid.Empty && (!Onyx.DataObject.IsNullOrEmpty(actor.ProgressionTable) ||
                !state.StoryGrants.All(id => actor.AbilityList.Abilities.Any(ability =>
                    ability != null && ability.Source == AbilitySource.Script && ability.GenericAbilityData?.ID == id))))
                return "authored progression or story grant";
            Dictionary<Guid, Guid> classes = ActiveClassIds(actor);
            if (classes.Count != state.Classes.Count || !state.Classes.All(pair =>
                classes.TryGetValue(pair.Key, out Guid subclass) && subclass == pair.Value))
                return "class or subclass";
            GenericAbility[] abilities = OwnedRangerAbilities(actor);
            AnimalCompanionManager manager = actor.GetComponent<AnimalCompanionManager>();
            if (!state.HasRanger)
                return abilities.Length == 0 && manager?.AnimalCompanion == null ? null : "retired companion";
            if (abilities.Length != 1 || abilities[0].GetUniqueID() != state.AbilityId)
                return "companion ability identity";
            if (abilities[0].GenericAbilityData?.ID != state.AbilityDataId || abilities[0].Owner != actor.gameObject)
                return "companion ability or owner";
            if (state.AnimalName != null && manager?.AnimalName != state.AnimalName)
                return "companion name";
            if (ReferenceEquals(state.Animal, null))
                return manager?.AnimalCompanion == null ? null : "unexpected companion actor";
            if (state.Animal == null || manager == null || manager != state.CompanionManager || manager.AnimalCompanion != state.Animal ||
                !ReferenceEquals(manager.AnimalCompanionAbility, abilities[0]))
                return "companion actor or manager";
            return null;
        }

        internal static bool HasRangerAllocation(DeadfireTravelCheckpoint checkpoint) =>
            rangerAllocation != null && ReferenceEquals(rangerAllocation.Checkpoint, checkpoint);

        internal static IEnumerator WatchRangerAllocation(DeadfireTravelCheckpoint checkpoint,
            Action<DeadfireTravelCheckpoint, string> completed)
        {
            RangerAllocation state = rangerAllocation;
            if (state == null || !ReferenceEquals(state.Checkpoint, checkpoint))
                yield break;
            float? windowClosedDeadline = null;
            if (state.Classes == null && state.MatchesActor && state.OwnWindow)
            {
                state.Window.HandleCharacterCreationCancel();
                windowClosedDeadline = Time.realtimeSinceStartup + 20f;
            }
            while (ReferenceEquals(rangerAllocation, state) && state.MatchesActor && state.OwnWindow)
            {
                if (windowClosedDeadline.HasValue && Time.realtimeSinceStartup >= windowClosedDeadline.Value)
                {
                    completed(checkpoint, PartyText("guard.failed", "Restore the checkpoint before resuming play."));
                    yield break;
                }
                if (state.AnimalName != null && state.Window.ActiveCharacter != null)
                    state.Window.ActiveCharacter.AnimalName = state.AnimalName;
                yield return null;
            }
            if (!ReferenceEquals(rangerAllocation, state))
                yield break;

            float until = Time.realtimeSinceStartup + 20f;
            while (state.MatchesActor && !RangerFadeSettled() && Time.realtimeSinceStartup < until)
                yield return null;
            if (!state.MatchesActor)
            {
                StopRangerAllocation();
                completed(checkpoint, PartyText("guard.failed", "Restore the checkpoint before resuming play."));
                yield break;
            }
            if (!RangerFadeSettled())
            {
                completed(checkpoint, PartyText("guard.failed", "Restore the checkpoint before resuming play."));
                yield break;
            }
            string completionProblem = RangerCompletionProblem(state);
            if (completionProblem == null)
            {
                StopRangerAllocation();
                completed(checkpoint, PartyText("guard.complete", "Retraining complete. The checkpoint remains available."));
                yield break;
            }

            Debug.Log("Reforged is restoring the Ranger checkpoint because retraining could not confirm " + completionProblem + ".");
            state.Restoring = true;
            string failure = null;
            yield return DeadfireTravel.Restore(checkpoint, error => failure = error);
            state.Restoring = false;
            if (failure == null)
            {
                StopRangerAllocation();
                completed(null, PartyText("guard.back", "Restored the party from before retraining."));
            }
            else
                completed(checkpoint, PartyText("guard.failed", "Restore the checkpoint before resuming play.") + " " + failure);
        }

        private static bool RangerFadeSettled()
        {
            FadeManager fade = FadeManager.Instance;
            return fade != null && fade.FadeValue <= 0.01f && !fade.IsFadeActive() &&
                !GameState.IsLoading && !GameState.IsInSceneTransition;
        }

        internal static void ReleaseRangerGuardIfContextLost()
        {
            RangerAllocation state = rangerAllocation;
            if (state != null && !state.Restoring && !state.MatchesPlayer)
                StopRangerAllocation();
        }

        internal static void StopRangerAllocation()
        {
            RangerAllocation state = rangerAllocation;
            rangerAllocation = null;
            if (state == null)
                return;
            if (state.Edit.Character != null)
                state.Edit.Character.OnLevelUp -= state.OnLevelUp;
            foreach (MethodInfo method in new[] { NativeSave, NativeSaveRequest, NativeAutosave })
            {
                try { state.SaveGuard.Unpatch(method, HarmonyPatchType.Prefix, RangerSaveGuardId); }
                catch (Exception exception)
                {
                    Debug.LogWarning("Reforged could not remove a Ranger save guard. " + exception.GetType().Name);
                }
            }
        }

        private static IEnumerable<GenericAbilityGameData> RangerSpecies(CharacterStatsMutable character,
            CharacterClassGameData source, CharacterClassGameData ranger, CharacterSubClassGameData subclass)
        {
            ClassProgressionTableGameData table = ProgressionTableManagerGameData.Instance?.GetClassProgressionTable(ranger);
            if (table == null)
                yield break;

            CharacterStats.CoreData draft = character.GetCopyOfCoreData();
            draft.CharacterLevel = 1;
            draft.AllClassLevelData.Remove(source);
            draft.AllClassLevelData[ranger] = new CharacterClassLevelData(ranger)
            {
                ClassLevel = 1,
                CharacterSubClass = subclass
            };
            var admitted = new HashSet<Guid>();
            foreach (UnlockableAbility entry in table.GetAbilities())
            {
                if (entry == null || entry.Category != ProgressionCategoryFlag.Custom1 ||
                    entry.UnlockStyle != ProgressionUnlockStyle.Unlock || entry.ActivationObject != ProgressionActivationObject.Self ||
                    entry.Prerequisites?.MinimumCharacterLevel != 1 ||
                    !(entry.AddAbility is GenericAbilityGameData ability) || ability.ID == Guid.Empty || ability.AbilityClass != ranger ||
                    !(ability.Attack is AttackSummonGameData summon) || summon.SummonType != AISummonType.AnimalCompanion ||
                    !entry.RequirementsMet(draft) || string.IsNullOrWhiteSpace(ability.GetDisplayName(character.Gender)) ||
                    !admitted.Add(ability.ID))
                    continue;
                yield return ability;
            }
        }

        private static string RangerCompanionChangeLabel(CharacterStatsMutable character, bool wasRanger, bool isRanger,
            GenericAbilityGameData species)
        {
            if (!wasRanger && species != null)
                return "Choose " + species.GetDisplayName(character.Gender);
            AnimalCompanionManager manager = character.GetComponent<AnimalCompanionManager>();
            string name = manager?.AnimalName;
            if (string.IsNullOrWhiteSpace(name))
                name = OwnedRangerAbilities(character).FirstOrDefault()?.GenericAbilityData?.GetDisplayName(character.Gender);
            if (string.IsNullOrWhiteSpace(name))
                name = "animal companion";
            return (isRanger ? "Keep " : "Retire ") + name;
        }

        private static string RangerCompanionIdentity(CharacterStatsMutable character, GenericAbilityGameData species)
        {
            if (species != null)
                return species.ID.ToString("N");
            AnimalCompanionManager manager = character.GetComponent<AnimalCompanionManager>();
            GenericAbility summon = manager?.AnimalCompanionAbility ?? OwnedRangerAbilities(character).FirstOrDefault();
            return manager?.GetInstanceID() + "/" + summon?.GetUniqueID() + "/" +
                manager?.AnimalCompanion?.GetInstanceID() + "/" + manager?.AnimalName;
        }

        private static bool TryInitializeRangerName(CharacterStatsMutable character, GenericAbilityGameData species, out string name)
        {
            AnimalCompanionManager manager = character.GetComponent<AnimalCompanionManager>();
            name = manager?.AnimalName;
            if (species == null || !string.IsNullOrWhiteSpace(name))
                return true;
            GenericAbility[] abilities = OwnedRangerAbilities(character);
            if (manager == null || abilities.Length != 1 || abilities[0].GenericAbilityData != species ||
                !(abilities[0].Attack is AttackSummon attack))
                return false;
            name = species.GetDisplayName(character.Gender);
            if (string.IsNullOrWhiteSpace(name))
                return false;
            // A stock Level Up draft at a positive starting level skips persisting AnimalName when it closes.
            if (manager.AnimalCompanion != null)
                return RenameCompanion(character, name) == null;
            manager.AnimalName = name;
            attack.CreatureName = name;
            return manager.AnimalName == name && attack.CreatureName == name;
        }
    }
}
