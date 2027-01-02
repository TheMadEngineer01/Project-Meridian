using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Game;
using Game.GameData;
using UnityEngine;

namespace UnityConsole.Reforged.Deadfire
{
    internal static class DeadfireRangerCompanionLifecycle
    {
        private static readonly Guid RangerClassId = new Guid("1718929c-1faf-4292-b82c-7e2a7c20b3ab");
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly FieldInfo PersistentManager = typeof(AnimalCompanionManager)
            .GetField("m_persistentAnimalCompanionManager", PrivateInstance);
        private static readonly FieldInfo UseSavedPosition = typeof(AnimalCompanionManager)
            .GetField("m_useSavedPosition", PrivateInstance);
        private static readonly MethodInfo ClearSavedCompanion = PersistentManager?.FieldType
            .GetMethod("Clear", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null);
        private static readonly PropertyInfo SavedSummonId = typeof(AnimalCompanionManager)
            .GetProperty("m_animalCompanionAbility", PrivateInstance);

        internal static bool CanChange(CharacterStatsMutable owner, bool wasRanger, bool isRanger) =>
            TryPrepare(owner, wasRanger, isRanger, out _);

        internal static bool TryChange(CharacterStatsMutable owner, bool wasRanger, bool isRanger,
            GenericAbilityGameData choice, Action reset, out string error)
        {
            if (reset == null || !TryPrepare(owner, wasRanger, isRanger, out CompanionState companion))
                return Refuse("Deadfire could not confirm the Ranger's animal companion. Try again in a settled local area.", out error);

            if (wasRanger && isRanger)
                return Retain(owner, companion, reset, out error);
            if (wasRanger && !TryRetire(owner, companion, out error))
                return false;
            if (!wasRanger && isRanger && !CanGrant(choice))
                return Refuse("Choose an authored Ranger animal companion available in this area.", out error);

            reset();
            if (isRanger)
                return Grant(owner, choice, out error);
            if (wasRanger && !TryInspect(owner, false, out _))
                return Refuse("Deadfire did not retire the former Ranger's summon.", out error);
            error = null;
            return true;
        }

        private static bool TryPrepare(CharacterStatsMutable owner, bool wasRanger, bool isRanger, out CompanionState result)
        {
            result = null;
            if ((wasRanger || isRanger) && !IsSettledLocalPartyMember(owner))
                return false;
            return TryInspect(owner, wasRanger, out result) &&
                (!wasRanger || isRanger || (ClearSavedCompanion != null && UseSavedPosition != null && SavedSummonId != null));
        }

        private static bool IsSettledLocalPartyMember(CharacterStatsMutable owner)
        {
            if (owner == null || !GameState.IsMainThread || GameState.IsLoading || GameState.IsInSceneTransition || GameState.InCombat ||
                PartyManager.Instance == null || !PartyManager.Instance.IsActivePartyMember(owner.gameObject) ||
                owner.GetComponent<AIController>() == null)
                return false;
            GameState state = GameState.Instance;
            MapGameData map = state == null ? null : state.CurrentMap;
            return map != null && !map.IsSeaMap && !map.IsWorldMap() && map.MapType != MapType.AR_2102_Prologue_Berath;
        }

        private static bool TryInspect(CharacterStatsMutable owner, bool expectsRanger, out CompanionState result)
        {
            result = null;
            if (owner == null || owner.AbilityList == null)
                return false;
            var manager = owner.GetComponent<AnimalCompanionManager>();
            var actor = manager == null ? null : manager.AnimalCompanion;
            var ai = owner.GetComponent<AIController>();
            var abilities = owner.AbilityList.Abilities.Where(ability => IsRangerSummon(ability?.GenericAbilityData)).Take(2).ToArray();
            if (!expectsRanger)
                return abilities.Length == 0 && actor == null && (manager == null || manager.AnimalCompanionAbility == null) &&
                    (ai == null || !ai.SummonedCreatureList.Any(child => IsOwnedAnimal(owner, child)));

            if (ai == null || PartyManager.Instance == null || abilities.Length != 1)
                return false;

            GenericAbility summon = abilities[0];
            if (summon.Destroyed || summon.Source != AbilitySource.Progression || summon.Owner != owner.gameObject ||
                summon.GetUniqueID() == Guid.Empty || !(summon.Attack is AttackSummon attack) ||
                attack.OverrideSummonType != AISummonType.NotSummoned ||
                (manager != null && manager.AnimalCompanionAbility != null && manager.AnimalCompanionAbility != summon))
                return false;

            if (actor == null)
            {
                if (!summon.GenericAbilityData.IsCombatOnly || summon.IsActive || ai.SummonedCreatureList.Any(child => IsOwnedAnimal(owner, child)))
                    return false;
            }
            else
            {
                Health health = actor.GetComponent<Health>();
                if (manager.AnimalCompanionAbility != summon || !IsOwnedAnimal(owner, actor) ||
                    !ai.SummonedCreatureList.Contains(actor) || !PartyManager.Instance.IsActivePartyMember(actor) ||
                    (summon.GenericAbilityData.IsPassive && !summon.IsActive) || health == null || health.IsDead ||
                    actor.GetComponent<AbilityList>() == null)
                    return false;
            }

            result = new CompanionState(manager, actor, summon);
            return true;
        }

        private static bool IsOwnedAnimal(CharacterStatsMutable owner, GameObject child) =>
            child != null && SummonedCharacter.FindAnimalCompanionSummoner(child) == owner.gameObject;

        private static bool IsRangerSummon(GenericAbilityGameData choice) =>
            choice != null && choice.AbilityClassID == RangerClassId &&
            choice.Attack is AttackSummonGameData attack && attack.SummonType == AISummonType.AnimalCompanion &&
            (choice.IsPassive && !choice.IsCombatOnly && attack.Duration == 0f ||
                !choice.IsPassive && choice.IsCombatOnly && attack.Duration > 0f);

        private static bool CanGrant(GenericAbilityGameData choice)
        {
            if (!IsRangerSummon(choice))
                return false;
            var attack = (AttackSummonGameData)choice.Attack;
            var paths = attack.SummonFileList;
            return paths != null && paths.Length == 1 && paths[0] != null && !string.IsNullOrWhiteSpace(paths[0].Filename) &&
                ResourceManager.LoadAsset(paths[0].Filename, AssetBundleHint.Characters,
                    false, RootObjectContainer.ContainerType.LocalScene) is GameObject prefab &&
                prefab != null && prefab.GetComponent<CharacterStats>() != null;
        }

        private static bool Grant(CharacterStatsMutable owner, GenericAbilityGameData choice, out string error)
        {
            if (!TryInspect(owner, false, out _))
                return Refuse("A different animal companion appeared while rebuilding the Ranger.", out error);
            AnimalCompanionManager manager = ResourceManager.GetOrAddComponent<AnimalCompanionManager>(owner.gameObject);
            GenericAbility summon = owner.AbilityList.AddAbility(choice, AbilitySource.Progression);
            if (manager == null || summon == null || !(summon.Attack is AttackSummon attack))
                return Refuse("Deadfire did not create the selected Ranger summon.", out error);
            summon.m_characterLevelAdded = 1;
            TrackLevelOne(owner.AbilityList, summon);

            if (choice.IsPassive && !summon.IsActive)
                summon.Activate(owner.gameObject);

            if (!TryInspect(owner, true, out CompanionState created) || created.Summon != summon ||
                created.Manager != manager || !owner.AbilityList.AbilitiesLevel1.Contains(choice) ||
                (choice.IsPassive ? created.Actor == null || !summon.IsActive || attack.ActiveSummons.Count != 1 :
                    created.Actor != null || summon.IsActive))
                return Refuse("Deadfire did not confirm the selected Ranger summon.", out error);
            error = null;
            return true;
        }

        private static bool TryRetire(CharacterStatsMutable owner, CompanionState prior, out string error)
        {
            Guid retiredPartyId = Guid.Empty;
            if (prior.Actor != null)
            {
                retiredPartyId = InstanceID.GetObjectID(prior.Actor);
                if (retiredPartyId == Guid.Empty)
                    return Refuse("Deadfire did not identify the old companion's party entry.", out error);
                prior.Actor.GetComponent<Health>().Unsummon();
            }
            if (prior.Manager != null)
            {
                if (prior.Manager.AnimalCompanion != null ||
                    (retiredPartyId != Guid.Empty && PartyManager.Instance.GetPartyMemberData(retiredPartyId) != null))
                    return Refuse("Deadfire did not remove the old Ranger companion from the party.", out error);

                // Native PreSave only writes the summon ID when an animal exists. Clear the old saved link explicitly.
                prior.Manager.AnimalCompanionAbility = null;
                ClearSavedCompanion.Invoke(PersistentManager.GetValue(prior.Manager), null);
                UseSavedPosition.SetValue(prior.Manager, false);
                if (!Equals(SavedSummonId.GetValue(prior.Manager, null), Guid.Empty))
                    return Refuse("Deadfire retained an old companion save link.", out error);
            }

            owner.AbilityList.AbilitiesLevel1.RemoveAll(data => data == prior.Summon.GenericAbilityData);
            if (!owner.AbilityList.Remove(prior.Summon) || !TryInspect(owner, false, out _))
                return Refuse("Deadfire retained the old Ranger summon.", out error);
            error = null;
            return true;
        }

        private static bool Retain(CharacterStatsMutable owner, CompanionState prior, Action reset, out string error)
        {
            GenericAbilityGameData[] tracked = prior.Manager == null ? Array.Empty<GenericAbilityGameData>() : prior.Manager.Abilities.ToArray();
            GenericAbilityGameData[] starting = prior.Manager == null ? Array.Empty<GenericAbilityGameData>() : prior.Manager.AbilitiesLevel1.ToArray();
            AbilityList animalAbilities = prior.Actor == null ? null : prior.Actor.GetComponent<AbilityList>();
            GenericAbility[] protectedAbilities = animalAbilities == null ? Array.Empty<GenericAbility>() :
                animalAbilities.Abilities.Where(ability => ability != null && ability.Source == AbilitySource.Progression).ToArray();

            // The stock reset clears Progression abilities on both characters. Keep these exact owned instances and their save IDs.
            prior.Summon.Source = AbilitySource.Script;
            try
            {
                foreach (GenericAbility ability in protectedAbilities)
                    ability.Source = AbilitySource.Script;
                reset();
            }
            finally
            {
                if (!prior.Summon.Destroyed)
                    prior.Summon.Source = AbilitySource.Progression;
                foreach (GenericAbility ability in protectedAbilities)
                    if (!ability.Destroyed)
                        ability.Source = AbilitySource.Progression;
            }

            if (!TryInspect(owner, true, out CompanionState current) || current.Manager != prior.Manager ||
                current.Actor != prior.Actor || current.Summon != prior.Summon ||
                protectedAbilities.Any(ability => ability.Destroyed || !animalAbilities.Abilities.Contains(ability)))
                return Refuse("Deadfire did not retain the Ranger's existing animal companion.", out error);

            TrackLevelOne(owner.AbilityList, prior.Summon);
            if (prior.Manager != null)
            {
                if (animalAbilities != null)
                {
                    var kept = new HashSet<GenericAbilityGameData>(protectedAbilities.Select(ability => ability.GenericAbilityData));
                    foreach (GenericAbility duplicate in animalAbilities.Abilities.Where(ability => ability != null &&
                        ability.Source == AbilitySource.Progression && !protectedAbilities.Contains(ability) &&
                        kept.Contains(ability.GenericAbilityData)).ToArray())
                        animalAbilities.Remove(duplicate);
                }
                RestoreDefinitions(prior.Manager.Abilities, tracked);
                RestoreDefinitions(prior.Manager.AbilitiesLevel1, starting);
            }
            error = null;
            return true;
        }

        private static void TrackLevelOne(AbilityList list, GenericAbility summon)
        {
            if (!list.AbilitiesLevel1.Contains(summon.GenericAbilityData))
                list.TrackLevel1Ability(summon);
        }

        private static void RestoreDefinitions(List<GenericAbilityGameData> target, GenericAbilityGameData[] before)
        {
            GenericAbilityGameData[] after = before.Concat(target).Distinct().ToArray();
            target.Clear();
            target.AddRange(after);
        }

        private static bool Refuse(string message, out string error)
        {
            error = message;
            return false;
        }

        private sealed class CompanionState
        {
            internal readonly AnimalCompanionManager Manager;
            internal readonly GameObject Actor;
            internal readonly GenericAbility Summon;

            internal CompanionState(AnimalCompanionManager manager, GameObject actor, GenericAbility summon)
            {
                Manager = manager;
                Actor = actor;
                Summon = summon;
            }
        }
    }
}
