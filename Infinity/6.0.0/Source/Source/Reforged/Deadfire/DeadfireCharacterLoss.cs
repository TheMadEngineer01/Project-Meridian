using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using Game;
using Game.GameData;
using HarmonyLib;
using Onyx;
using UnityEngine;

namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class DeadfireCharacter
    {
        // A witnessed combat death is different from an absent, departed, scripted
        // or never-recruited companion. Neither fabricate an actor nor replay joins.
        private sealed class Loss
        {
            internal DeadfireTravelCheckpoint Before;
            internal CharacterStatsMutable Actor;
            internal Health Body;
            internal PartyMemberData Member;
            internal Guid Id, StatsId;
            internal string Name, Script, Gear, Quests;
            internal int Scene, Experience, Level, Injuries;
            internal Dictionary<string, int> Variables;
            internal string ChangedFlag;
            internal bool Witnessed, Refused;
        }

        private static Loss lossWatch;
        private static DeadfireTravelCheckpoint writeCheckpoint;
        private static bool lossHook, lossRollback;
        private static readonly MethodInfo StageRevival = AccessTools.PropertySetter(typeof(Health), "DeathState");
        private static readonly MethodInfo SetDecay = AccessTools.PropertySetter(typeof(Health), nameof(Health.ShouldDecay));

        private static void InstallLossWitness(Harmony owner)
        {
            lossHook = false;
            var method = AccessTools.DeclaredMethod(typeof(Health), "HandleDeath", new[] { typeof(GameObject), typeof(DamageInfo) });
            var before = AccessTools.DeclaredMethod(typeof(DeadfireCharacter), nameof(WatchDeath));
            var after = AccessTools.DeclaredMethod(typeof(DeadfireCharacter), nameof(RecordDeath));
            if (StageRevival == null || SetDecay == null || method == null || method.ReturnType != typeof(bool) || method.IsStatic) return;
            try
            {
                owner.Patch(method, prefix: new HarmonyMethod(before), postfix: new HarmonyMethod(after));
                PartyHooks.Add(new KeyValuePair<MethodInfo, MethodInfo>(method, before));
                PartyHooks.Add(new KeyValuePair<MethodInfo, MethodInfo>(method, after));
                lossHook = true;
            }
            catch (Exception failure) { Debug.LogWarning("Reforged loss witness unavailable. " + failure.GetType().Name); }
        }

        private static bool LocalParty()
        {
            var map = GameState.Instance?.CurrentMap;
            var party = PartyManager.Instance;
            return party != null && !party.HasPushedParty && map != null && !map.IsSeaMap && !map.IsWorldMap() &&
                !WorldMapGlobal.IsWorldMapActive && !GameState.HasPendingMap && !GameState.IsInSceneTransition &&
                !GameState.IsLoading && !GameState.IsCutsceneOrConversationRunning() &&
                GameState.Option != null && !GameState.Option.TrialOfIron;
        }

        private static bool SameLoss(Loss loss) => loss != null && InRuleSession() &&
            loss.Scene == GameState.NumSceneLoads && loss.Actor != null && loss.Body != null &&
            loss.Body == loss.Actor.GetComponent<Health>() && loss.Actor.GetUniqueID() == loss.StatsId &&
            loss.Member != null && loss.Member.PartyMemberReferenceGuid == loss.Id &&
            InstanceID.GetObjectID(loss.Actor.gameObject) == loss.Id && InstanceID.GetObjectByID(loss.Id) == loss.Actor.gameObject &&
            CompanionManager.GetCompanionData(loss.Id)?.ScriptName == loss.Script;

        private static bool KnownCompanion(CharacterStatsMutable stats, PartyMemberData member)
        {
            if (member == null || (!member.IsCompanion && !member.IsSidekick) || member.IsPlayer ||
                member.MemberStatus != PartyMemberStatus.Active || stats.GetUniqueID() == Guid.Empty ||
                stats.GetClasses().Any(IsRanger) || GameUtilities.FindAnimalCompanion(stats.gameObject) != null ||
                stats.GetComponent<SummonedCharacter>() != null || stats.GetComponent<AIController>() == null ||
                stats.GetComponent<Equipment>() == null || member.PartyMemberReference == null ||
                member.PartyMemberReference.gameObject != stats.gameObject) return false;
            Guid id = member.PartyMemberReferenceGuid;
            var record = CompanionManager.GetCompanionData(id);
            return record != null && record.CompanionGuid == id && !string.IsNullOrEmpty(record.ScriptName) &&
                InstanceID.GetObjectByID(id) == stats.gameObject;
        }

        private static string RecoveryStatus(CharacterStatsMutable actor)
        {
            if (!IsWatcher(actor) || lossWatch == null || !InRuleSession()) return actor.GetName(actor.Gender);
            var loss = lossWatch;
            return loss.Name + " · " + (loss.Refused || !SameLoss(loss) || (loss.Witnessed && !CanRecover(loss)) ?
                PartyText("loss.blocked", "Use the pre-loss save") :
                loss.Witnessed ? PartyText("loss.present", "Death witnessed") : PartyText("loss.watch", "Watching for combat loss"));
        }

        private static IReadOnlyList<Choice> RecoveryChoices(CharacterStatsMutable actor)
        {
            var options = new List<Choice> { new Choice(PartyText("recovery.save", "Save before a loss"),
                "before-loss/" + actor.GetUniqueID(), current => ActivePrimary(current) != null && IsConscious(current)) };
            if (!lossHook || !LocalParty()) return options;
            var loss = InRuleSession() ? lossWatch : null;
            if (loss != null && IsWatcher(actor))
            {
                string tag = loss.Id + "/" + loss.Before.SaveGameId;
                if (CanRecover(loss))
                    options.Add(new Choice(PartyText("loss.recover", "Recover original companion") + " · " + loss.Name,
                        "recover/" + tag, current => IsWatcher(current) && RestoreLost(loss),
                        detail: PartyText("loss.confirm", "Restore the same body, equipment and party link. Injuries remain. No quests will be replayed.") +
                            (loss.ChangedFlag == null ? "" : "\n" + loss.ChangedFlag + " 1 → 0")));
                options.Add(new Choice(PartyText("loss.stop", "Stop watching") + " · " + loss.Name, "stop/" + tag,
                    current => { if (lossWatch != loss || !IsWatcher(current)) return false; lossWatch = null; return true; },
                    detail: loss.Before.FileName));
            }
            if (loss == null && !IsWatcher(actor))
            {
                var member = ActivePrimary(actor);
                if (!KnownCompanion(actor, member)) return options;
                options.Add(new Choice(PartyText("loss.arm", "Save and watch this companion"), "watch/" + member.PartyMemberReferenceGuid,
                    current =>
                    {
                        if (writeCheckpoint == null || writeCheckpoint.SaveGameId == Guid.Empty || !EnsureRuleSession() ||
                            lossWatch != null || !ReferenceEquals(member, ActivePrimary(current)) || !KnownCompanion(current, member)) return false;
                        lossWatch = new Loss { Actor = current, Body = current.GetComponent<Health>(), Member = member,
                            Id = member.PartyMemberReferenceGuid, StatsId = current.GetUniqueID(), Name = current.GetName(current.Gender),
                            Script = CompanionManager.GetCompanionData(member.PartyMemberReferenceGuid).ScriptName,
                            Scene = GameState.NumSceneLoads, Before = writeCheckpoint };
                        return true;
                    }, detail: PartyText("loss.instructions", "After a combat death, select the Watcher on this map. Leave the body untouched. If recovery is blocked, load the save from before the loss.")));
            }
            return options;
        }

        private static string GearStamp(CharacterStatsMutable actor)
        {
            var gear = actor.GetComponent<Equipment>()?.EquippedItems;
            if (gear?.Slots == null || gear.WeaponSets == null) throw new InvalidOperationException();
            string Mark(Item item)
            {
                if (item == null) return "-";
                if (item.Destroyed || item.GetUniqueID() == Guid.Empty || item.ItemData == null ||
                    item.StackSize.IsAnyInfinity || (int)item.StackSize <= 0) throw new InvalidOperationException();
                return item.GetUniqueID() + "/" + item.ItemData.ID + "/" + (int)item.StackSize;
            }
            var rows = gear.Slots.Select(item => Mark(item)).ToList();
            foreach (var set in gear.WeaponSets)
            {
                rows.Add(Mark(set?.GetItemInSlot(EquipmentSlot.PrimaryWeapon)));
                rows.Add(Mark(set?.GetItemInSlot(EquipmentSlot.SecondaryWeapon)));
            }
            foreach (var inventory in actor.GetComponents<Inventory>().OrderBy(item => item.GetInstanceID()))
                rows.Add(inventory.GetInstanceID() + "=" + string.Join("/", inventory.ItemList.Select(Mark).OrderBy(item => item)));
            return string.Join("|", rows);
        }

        private static string QuestStamp()
        {
            var manager = QuestManager.Instance;
            if (manager == null || !QuestManager.IsInitialized) throw new InvalidOperationException();
            var quests = manager.GetLoadedQuestList().Where(quest => quest != null && quest.IsStarted()).OrderBy(quest => quest.ID);
            return string.Join("|", quests.Select(q => q.ID + "/" + q.IsQuestFailed() + "/" + q.IsComplete() + "/" +
                manager.GetEndStateID(q) + "/" + string.Join(",", q.ActiveStates.OrderBy(id => id)) + "/" +
                string.Join(",", q.QuestData.Nodes.OfType<OEIFormats.FlowCharts.Quests.ObjectiveNode>().Select(node =>
                    node.NodeID + ":" + manager.IsStateVisited(q, node.NodeID) + manager.IsStateFailed(q, node.NodeID) +
                    q.IsQuestStateEnded(node.NodeID)))));
        }

        private static Dictionary<string, int> ReadVariables()
        {
            var store = GlobalVariables.Instance;
            if (store == null) throw new InvalidOperationException();
            var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (string key in GlobalVariables.GetAllVariableNames())
                if (!string.IsNullOrEmpty(key)) result[key] = store.GetVariable(key, ExceptionMode.Rethrow);
            return result;
        }

        private static bool DeathDelta(string actor, Dictionary<string, int> before, Dictionary<string, int> after, out string change)
        {
            change = null;
            if (before == null || after == null || before.Count != after.Count || string.IsNullOrEmpty(actor)) return false;
            string allowed = null;
            switch (actor.ToLowerInvariant())
            {
                case "c_eder": allowed = "b_Eder_Dead"; break;
                case "c_xoti": allowed = "b_Xoti_dead"; break;
                case "c_aloth": allowed = "b_aloth_p2_dead"; break;
                case "c_serafen": allowed = "b_Serafen_Dead"; break;
                case "c_pallegina": allowed = "b_Pallegina_Dead"; break;
                case "c_tekehu": allowed = "b_Tekehu_Dead"; break;
            }
            foreach (var entry in before)
            {
                if (!after.TryGetValue(entry.Key, out int value)) return false;
                bool owned = string.Equals(allowed, entry.Key, StringComparison.OrdinalIgnoreCase);
                if (owned && entry.Value != 0) return false;
                if (entry.Value == value) continue;
                if (!owned || value != 1 || change != null) return false;
                change = entry.Key;
            }
            return true;
        }

        private static void WatchDeath(Health __instance, GameObject __0, DamageInfo __1, out Loss __state)
        {
            __state = null;
            var loss = lossWatch;
            if (loss == null || loss.Refused || loss.Witnessed || !ReferenceEquals(loss.Body, __instance)) return;
            loss.Refused = true;
            try
            {
                if (__1 == null || !__1.AttackIsHostile || __0 == null || __0.GetComponent<Faction>()?.IsHostileToPlayer() != true ||
                    !GameState.InCombat || !LocalParty() || !SameLoss(loss) || __instance.WillGib ||
                    !ReferenceEquals(loss.Member, ActivePrimary(loss.Actor)) || !KnownCompanion(loss.Actor, loss.Member) ||
                    loss.Actor.GetComponent<AIController>().SummonedCreatureList.Any(item => item != null)) return;
                loss.Gear = GearStamp(loss.Actor);
                loss.Injuries = loss.Body.CountInjuries();
                loss.Level = loss.Actor.Level;
                loss.Experience = loss.Member.Experience; // refresh native cached XP before removal
                if (loss.Experience != loss.Actor.Experience) return;
                loss.Quests = QuestStamp();
                loss.Variables = ReadVariables();
                __state = loss;
            }
            catch (Exception) { loss.Refused = true; }
        }

        private static void RecordDeath(bool __result, Loss __state)
        {
            var loss = __state;
            if (loss == null || !__result || loss != lossWatch) return;
            try
            {
                if (!SameLoss(loss) || !loss.Body.IsDead || !LocalParty() || PartyManager.Instance.GetPartyMemberData(loss.Id) != null ||
                    GearStamp(loss.Actor) != loss.Gear || QuestStamp() != loss.Quests ||
                    !DeathDelta(loss.Script, loss.Variables, ReadVariables(), out loss.ChangedFlag)) return;
                loss.Refused = false;
                loss.Witnessed = true;
            }
            catch (Exception) { loss.Refused = true; }
            finally { loss.Variables = null; }
        }

        private static bool CanRecover(Loss loss)
        {
            try
            {
                if (loss == null || loss != lossWatch || !loss.Witnessed || loss.Refused || !SameLoss(loss) ||
                    !LocalParty() || !DeadfireStoryContext.TryRead(out _, out _) ||
                    !loss.Body.IsDead || !loss.Actor.gameObject.activeInHierarchy || loss.Actor.GetComponent<PartyMember>() != null ||
                    loss.Actor.Level != loss.Level || loss.Actor.Experience != loss.Experience || loss.Body.CountInjuries() != loss.Injuries ||
                    loss.Actor.GetComponent<AIController>() == null || loss.Actor.GetComponent<Faction>()?.IsHostileToPlayer() != false ||
                    PartyManager.Instance.GetPartyMemberData(loss.Id) != null ||
                    PartyManager.Instance.GetNumActivePrimaryPartyMembers() >= DeadfireExpandedParty.AdmissionLimit ||
                    GearStamp(loss.Actor) != loss.Gear || QuestStamp() != loss.Quests ||
                    (loss.ChangedFlag != null && GlobalVariables.Instance.GetVariable(loss.ChangedFlag, ExceptionMode.Rethrow) != 1)) return false;
                return File.Exists(loss.Before.Path);
            }
            catch (Exception) { return false; }
        }

        private static bool RestoreLost(Loss loss)
        {
            if (writeCheckpoint == null || writeCheckpoint.SaveGameId == Guid.Empty || !CanRecover(loss) ||
                (File.GetAttributes(loss.Before.Path) & FileAttributes.ReparsePoint) != 0) return false;
            using (var stream = File.OpenRead(loss.Before.Path))
            using (var hash = SHA256.Create())
                if (Convert.ToBase64String(hash.ComputeHash(stream)) != loss.Before.Digest) return false;
            var variables = ReadVariables();
            var manager = PartyManager.Instance;
            lossRollback = true;
            loss.Refused = true;
            // Revive only handles the unconscious state. Admit the witnessed body to
            // that native path. Do not alter the global Health implementation.
            StageRevival.Invoke(loss.Body, new object[] { DeathState.Unconscious });
            SetDecay.Invoke(loss.Body, new object[] { false });
            if (!manager.AddToParty(loss.Id, PartyMemberType.Primary, PartyMemberStatus.Active,
                loss.Member, PartyManager.AddToPartyFlags.None)) return false;
            loss.Body.Revive(GameState.PlayerCharacter.gameObject);
            if (loss.ChangedFlag != null)
            {
                variables[loss.ChangedFlag] = 0;
                GlobalVariables.Instance.SetVariable(loss.ChangedFlag, 0, ExceptionMode.Rethrow, shouldTriggerQuestEvents: false);
            }
            var current = ReadVariables();
            if (!IsConscious(loss.Actor) || loss.Body.CountInjuries() != loss.Injuries ||
                !ReferenceEquals(ActivePrimary(loss.Actor), loss.Member) ||
                !SameLoss(loss) || !KnownCompanion(loss.Actor, loss.Member) || loss.Actor.Level != loss.Level ||
                loss.Actor.Experience != loss.Experience || GearStamp(loss.Actor) != loss.Gear || QuestStamp() != loss.Quests ||
                current.Count != variables.Count || variables.Any(entry => !current.TryGetValue(entry.Key, out int value) || value != entry.Value) ||
                manager.GetActivePrimaryPartyMembers().Count(member => member.gameObject == loss.Actor.gameObject) != 1) return false;
            lossWatch = null;
            lossRollback = false;
            return true;
        }
    }
}
