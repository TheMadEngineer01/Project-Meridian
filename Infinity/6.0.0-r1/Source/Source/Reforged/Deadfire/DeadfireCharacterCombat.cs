using System;
using System.Collections.Generic;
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
        [Flags]
        private enum BattleRecovery { Injuries = 1, Charges = 2, Spells = 4, Empower = 8, ClassResources = 16 }

        private static BattleRecovery recovery;
        private static int battleScene;
        private static readonly Dictionary<Guid, HashSet<Guid>> BeforeBattle = new Dictionary<Guid, HashSet<Guid>>();
        private static bool battleObserved;
        private static float battleEnded;

        private static void AddBattleFields(List<Field> fields)
        {
            fields.Add(new Field("Rest and lodging", "Open the rest menu, or visit an inn, close the shop and stay nearby to book a visible room at its current price.",
                stats => CanBookRoom(stats) ? PartyText("inn.title", "Local rooms") :
                    Resting.CanShowRestWindow() ? PartyText("rest.open", "Open native rest menu") :
                    PartyText("rest.blocked", "Rest is unavailable here"),
                RestChoices,
                admit: stats => IsWatcher(stats) && IsConscious(stats)));
            AddBattleField(fields, BattleRecovery.Injuries, "After combat · injuries",
                "Remove new ordinary damage injuries from this fight. Existing injuries, severe wounds and scripted effects stay intact.");
            AddBattleField(fields, BattleRecovery.Charges, "After combat · charges",
                "Restore spent per-encounter ability charges once. Excludes items, rest charges and timed cooldowns.");
            AddBattleField(fields, BattleRecovery.Spells, "After combat · spells",
                "Reset spent native spell casts after combat. Keeps cooldowns and equipment unchanged.");
            AddBattleField(fields, BattleRecovery.Empower, "After combat · Empower",
                "Restore Empower after combat. Does not rest the party or consume supplies.");
            AddBattleField(fields, BattleRecovery.ClassResources, "After combat · class resources",
                "Restore class pools and accrued resources to native out-of-combat limits.");
        }

        private static Inn visitedInn;
        private static readonly HashSet<Guid> seenRooms = new HashSet<Guid>();
        private static int innScene;
        private static Vector3 innVisit;

        private static void ObserveLodging(Inn __0)
        {
            try
            {
                var store = UIStoreManager.Instance;
                if (__0 == null || store == null || store.Inn != __0 || store.Page != UIStorePageType.Inn ||
                    __0.Rooms == null || !EnsureRuleSession()) return;
                visitedInn = __0;
                innScene = GameState.NumSceneLoads;
                innVisit = partyRulePlayer.transform.position;
                seenRooms.Clear();
                foreach (var entry in __0.Rooms)
                {
                    var room = entry?.Data;
                    if (room != null && room.ID != Guid.Empty && room.CanSee()) seenRooms.Add(room.ID);
                }
            }
            catch (Exception) { visitedInn = null; seenRooms.Clear(); }
        }

        private static bool CanBookRoom(CharacterStatsMutable actor) =>
            InRuleSession() && visitedInn != null && visitedInn.gameObject.activeInHierarchy && visitedInn.Rooms != null &&
            innScene == GameState.NumSceneLoads && seenRooms.Count > 0 && IsWatcher(actor) &&
            (actor.transform.position - innVisit).sqrMagnitude <= 9f &&
            UIStoreManager.Instance != null && !UIStoreManager.Instance.IsVisible &&
            !GameState.InCombat && !GameState.IsLoading && !GameState.IsInSceneTransition;

        private static IReadOnlyList<Choice> RestChoices(CharacterStatsMutable stats)
        {
            var result = new List<Choice>();
            if (Resting.CanShowRestWindow())
                result.Add(new Choice(PartyText("rest.open", "Open native rest menu"), "rest", ShowRest));
            if (!CanBookRoom(stats)) return result;
            var inn = visitedInn;
            foreach (var entry in inn.Rooms)
            {
                var room = entry?.Data;
                if (room == null || !seenRooms.Contains(room.ID) || !room.CanSee() || !inn.CanPurchaseRoom(room)) continue;
                int cost = inn.IsPlayerOwned ? 0 : room.GetCost(inn);
                if (cost < 0) continue;
                string bonus = DataObject.IsNullOrEmpty(room.RestBonus) ? "—" : room.RestBonus.GetDisplayName(stats.Gender);
                string label = room.GetDisplayName() + " · " + Number(cost);
                result.Add(new Choice(label, "inn/" + inn.GetInstanceID() + "/" + room.ID + "/" + cost + "/" + room.RestBonusID,
                    actor =>
                    {
                        if (!CanBookRoom(actor) || inn != visitedInn || !seenRooms.Contains(room.ID) ||
                            !inn.Rooms.Any(item => item?.Data == room) || !room.CanSee() ||
                            !inn.CanPurchaseRoom(room) || (inn.IsPlayerOwned ? 0 : room.GetCost(inn)) != cost) return false;
                        var inventory = GameState.PlayerCharacter.Inventory;
                        int coins = (int)inventory.Money;
                        if (coins < cost || inventory.Money.IsAnyInfinity) return false;
                        inn.PurchaseRoom(room);
                        return (int)inventory.Money == coins - cost && (DataObject.IsNullOrEmpty(room.RestBonus) ||
                            actor.StatusEffectManager.StatusEffects.Any(item => item != null && !item.IsExpired && item.GameData == room.RestBonus));
                    }, detail: PartyText("inn.confirm", "Apply pays the listed price and rests the party here. A new lodging bonus replaces the old one.") + "\n" + bonus));
            }
            return result;
        }

        private static bool ShowRest(CharacterStatsMutable stats)
        {
            if (!IsWatcher(stats) || !Resting.CanShowRestWindow()) return false;
            Resting.ShowRestWindow();
            return (UIRestManager.Instance != null && UIRestManager.Instance.IsVisible) ||
                (UIStoreManager.Instance != null && UIStoreManager.Instance.IsVisible);
        }

        private static void AddBattleField(List<Field> fields, BattleRecovery flag, string label, string description)
        {
            bool ReadFlag(CharacterStatsMutable stats) => InRuleSession() && (recovery & flag) != 0;
            bool SetFlag(CharacterStatsMutable stats, bool desired)
            {
                if (!IsWatcher(stats) || GameState.InCombat || !EnsureRuleSession()) return false;
                recovery = desired ? recovery | flag : recovery & ~flag;
                // Never grant a benefit for an earlier encounter when toggling on.
                ResetBattleTracking();
                return true;
            }
            fields.Add(new Field(label, description, stats => RuleState(ReadFlag(stats)),
                stats => FlagChoices(stats, ReadFlag, SetFlag, RuleState(true), RuleState(false)),
                admit: stats => IsWatcher(stats) && IsConscious(stats)));
        }

        private static void ResetBattleTracking()
        {
            BeforeBattle.Clear();
            battleObserved = false;
            battleEnded = 0f;
        }

        internal static void TickBattleRecovery()
        {
            if (recovery == 0) return;
            if (!InRuleSession())
            {
                ResetBattleTracking();
                recovery = 0;
                return;
            }
            if (DeadfireParty.ReadState() != DeadfirePartyState.Ready || PartyManager.Instance == null ||
                (battleObserved && GameState.NumSceneLoads != battleScene))
            {
                ResetBattleTracking();
                return;
            }
            try
            {
                if (GameState.InCombat)
                {
                    battleEnded = 0f;
                    if (battleObserved) return;
                    battleObserved = true;
                    battleScene = GameState.NumSceneLoads;
                    foreach (var member in PartyManager.Instance.GetActivePrimaryPartyMembers())
                    {
                        if (member == null || !PartyManager.IsControllablePartyMember(member)) continue;
                        var stats = member.GetComponent<CharacterStatsMutable>();
                        if (stats == null || !IsConscious(stats)) continue;
                        BeforeBattle[stats.GetUniqueID()] = new HashSet<Guid>(ReadEffects(stats.StatusEffectManager)
                            .Select(effect => effect.GetUniqueID()));
                    }
                    return;
                }
                if (!battleObserved) return;
                if (battleEnded == 0f) battleEnded = Time.realtimeSinceStartup;
                if (Time.realtimeSinceStartup - battleEnded > 20f)
                {
                    ResetBattleTracking();
                    return;
                }
                if (Time.realtimeSinceStartup - battleEnded < 0.25f || Time.timeScale <= 0f ||
                    Cutscene.CutsceneActive || (ConversationManager.Instance != null && ConversationManager.Instance.IsConversationOrSIRunning()) ||
                    IsBusy || DeadfireTravel.IsBusy || RangerAllocationStatus != null)
                    return;
                battleObserved = false;
                foreach (var member in PartyManager.Instance.GetActivePrimaryPartyMembers())
                {
                    if (member == null || !PartyManager.IsControllablePartyMember(member)) continue;
                    var stats = member.GetComponent<CharacterStatsMutable>();
                    if (stats == null || !IsConscious(stats) || !BeforeBattle.TryGetValue(stats.GetUniqueID(), out var previous))
                        continue;
                    RestoreAfterCombat(stats, previous);
                }
                ResetBattleTracking();
            }
            catch (Exception error)
            {
                recovery = 0;
                ResetBattleTracking();
                Debug.LogWarning("Reforged paused after-combat recovery: " + error.GetType().Name);
            }
        }

        private static void RestoreAfterCombat(CharacterStatsMutable stats, HashSet<Guid> previous)
        {
            if ((recovery & BattleRecovery.Injuries) != 0)
            {
                foreach (var effect in ReadEffects(stats.StatusEffectManager))
                    if (effect.GameData is AfflictionGameData injury && injury.AfflictionTypeID == InjuryType &&
                        !previous.Contains(effect.GetUniqueID()))
                        ClearEffect(stats, effect);
            }
            if ((recovery & BattleRecovery.Charges) != 0 && stats.AbilityList != null)
            {
                foreach (var skill in stats.AbilityList.Abilities.ToArray())
                    if (skill != null && (skill.Source == AbilitySource.Progression || skill.Source == AbilitySource.Native ||
                        skill.Source == AbilitySource.Talent) && skill.GenericAbilityData?.UsageType == CooldownType.PerEncounter &&
                        !skill.GenericAbilityData.IsPassive && skill.UsesLeft().Value < skill.MaxUses)
                        skill.ResetPerEncounter();
            }
            if ((recovery & BattleRecovery.Spells) != 0 && HasSpentSpellCasts(stats))
                stats.ResetSpellCastCounts();
            if ((recovery & BattleRecovery.Empower) != 0)
            {
                stats.ResetEmpower();
                if (stats.EmpowerPoints.Value < stats.MaxEmpowerPoints.Value)
                    stats.EmpowerPoints = stats.MaxEmpowerPoints;
            }
            if ((recovery & BattleRecovery.ClassResources) != 0)
            {
                stats.ResetClassAbilityPoolPoints();
                foreach (var trait in Traits(stats))
                {
                    int missing = MissingResource(trait);
                    if (missing > 0) trait.RestoreResource(new OnyxInt(missing));
                }
            }
        }
    }
}
