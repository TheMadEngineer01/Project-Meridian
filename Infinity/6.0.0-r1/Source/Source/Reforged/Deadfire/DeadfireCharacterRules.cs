using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using Game;
using Game.GameData;
using HarmonyLib;
using Onyx;
using UnityConsole.Reforged.UI;
using UnityEngine;

namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class DeadfireCharacter
    {
        private static readonly HashSet<Guid> HelmetMembers = new HashSet<Guid>();
        private static readonly List<KeyValuePair<MethodInfo, MethodInfo>> PartyHooks =
            new List<KeyValuePair<MethodInfo, MethodInfo>>();
        private static Harmony ruleOwner;
        private static Player partyRulePlayer;
        private static Guid partyRuleSession;
        private static bool reserveRuleInstalled, helmetRuleInstalled, correctReserveXP;

        internal static void InstallPartyRules(Harmony owner)
        {
            ruleOwner = owner;
            InstallLossWitness(owner);
            DeadfirePartyDiscovery.Install(owner);
            InstallRule(typeof(Game.UI.UIStoreInnPage), nameof(Game.UI.UIStoreInnPage.Set), typeof(Inn), nameof(ObserveLodging), false);
            reserveRuleInstalled = InstallRule(typeof(PartyManager), "AssignXPToInactiveParty", typeof(int),
                nameof(SeparateReserveAwards), true);
            helmetRuleInstalled = InstallRule(typeof(Equipment), nameof(Equipment.HasEquipmentSlot), typeof(EquipmentSlot),
                nameof(AllowGodlikeHelmet), false);
        }

        private static bool InstallRule(Type type, string name, Type parameter, string callback, bool rewrite)
        {
            var target = AccessTools.DeclaredMethod(type, name, new[] { parameter });
            var hook = AccessTools.DeclaredMethod(typeof(DeadfireCharacter), callback);
            if (target == null || hook == null || target.IsStatic)
                return false;
            try
            {
                if (rewrite)
                    ruleOwner.Patch(target, transpiler: new HarmonyMethod(hook));
                else
                    ruleOwner.Patch(target, postfix: new HarmonyMethod(hook));
                PartyHooks.Add(new KeyValuePair<MethodInfo, MethodInfo>(target, hook));
                return true;
            }
            catch (Exception error)
            {
                Debug.LogWarning("Reforged could not install " + callback + ": " + error.GetType().Name);
                return false;
            }
        }

        internal static void StopPartyRules()
        {
            foreach (var item in PartyHooks)
            {
                try { ruleOwner.Unpatch(item.Key, item.Value); }
                catch (Exception error) { Debug.LogWarning("Reforged party rule cleanup: " + error.GetType().Name); }
            }
            PartyHooks.Clear();
            DeadfirePartyDiscovery.Stop();
            helmetRuleInstalled = reserveRuleInstalled = false;
            ruleOwner = null;
            SetPartyRuleSession(null);
        }

        private static void SetPartyRuleSession(Player player)
        {
            partyRulePlayer = player;
            lossWatch = null;
            visitedInn = null;
            seenRooms.Clear();
            partyRuleSession = player == null ? Guid.Empty : player.SessionID;
            HelmetMembers.Clear();
            PetMembers.Clear();
            FavoriteEffects.Clear();
            LearnedSkills.Clear();
            correctReserveXP = false;
            recovery = 0;
            ResetBattleTracking();
        }

        private static bool InRuleSession() => partyRulePlayer != null &&
            ReferenceEquals(partyRulePlayer, GameState.PlayerCharacter) && partyRuleSession == partyRulePlayer.SessionID;

        private static bool EnsureRuleSession()
        {
            if (!InRuleSession())
                SetPartyRuleSession(GameState.PlayerCharacter);
            return InRuleSession();
        }

        private static PartyMemberData ActivePrimary(CharacterStatsMutable stats)
        {
            PartyManager manager = PartyManager.Instance;
            if (manager == null || stats == null || !manager.IsActivePartyMember(stats.gameObject))
                return null;
            PartyMemberData data = manager.GetPartyMemberData(stats.gameObject);
            return data != null && data.MemberType == PartyMemberType.Primary && data.PartyMemberReferenceGuid != Guid.Empty
                ? data : null;
        }

        private static bool CanReplaceClass(CharacterStatsMutable stats)
        {
            if (!CanRetrain(stats) || stats.GetClasses().Count > 2)
                return false;
            if (IsWatcher(stats))
                return true;
            var member = ActivePrimary(stats);
            if (member == null || !(member.IsCompanion || member.IsSidekick || member.IsPlayerMade))
                return false;
            if (!stats.GetClasses().Any(IsRanger))
                return GameUtilities.FindAnimalCompanion(stats.gameObject) == null;
            return DeadfireRangerCompanionLifecycle.CanChange(stats, true, true);
        }

        // An authored companion's species, Ranger class and unique subclass form a
        // single bond. Only their other class may change. Hires use the Watcher path.
        private static bool EditableRangerSlot(CharacterStatsMutable stats)
        {
            if (IsWatcher(stats)) return true;
            var member = ActivePrimary(stats);
            return member != null && member.IsPlayerMade && !member.IsCompanion && !member.IsSidekick;
        }

        private static bool ValidClassDraft(CharacterStatsMutable stats, CharacterClassGameData selected,
            CharacterSubClassGameData subclass, CharacterClassGameData replace) =>
            ClassDraftReason(stats, selected, subclass, replace) == null;

        private static string MissingClass => PartyText("reject.path", "Change one class at a time. Keep its level and the other class unchanged.");
        private static string BondRestriction => PartyText("reject.bond", "The Ranger class or animal bond is protected. Keep the original pairing.");
        private static string SubclassMismatch => PartyText("reject.sub", "This subclass is hidden or belongs to another class.");
        private static string BuildUnavailable => PartyText("build.unavailable", "Requires a living active member at level 2 and a verified animal bond for Rangers.");

        private static string ClassDraftReason(CharacterStatsMutable stats, CharacterClassGameData selected,
            CharacterSubClassGameData subclass, CharacterClassGameData replace)
        {
            var none = GlobalReferencesGameData.Instance?.NoneSubclass;
            if (!CanReplaceClass(stats)) return BuildUnavailable;
            if (DataObject.IsNullOrEmpty(selected) || none == null || subclass == null) return MissingClass;
            if ((IsRanger(selected) || IsRanger(replace)) && !EditableRangerSlot(stats)) return BondRestriction;
            if (subclass == none && selected.RequireSubclass)
                return PartyText("reject.required", "This class requires a subclass.");
            if (subclass != none && (subclass.HideInCharacterCreation || subclass.ForClass != selected))
                return SubclassMismatch;
            var levels = stats.GetAllClassLevelData();
            CharacterClassGameData source = replace ?? selected;
            if (!levels.TryGetValue(source, out var oldLevel) || !oldLevel.HasClass() ||
                (replace != null && stats.GetClassLevel(selected) != 0)) return MissingClass;
            var retained = levels.Where(pair => pair.Key != source && pair.Value.HasClass()).ToArray();
            if (retained.Length > 1) return MissingClass;
            CharacterSubClassGameData other = retained.Length == 0 ? none : retained[0].Value.CharacterSubClass ?? none;
            if (retained.Length == 1 && (retained[0].Key == selected || (other == none ?
                retained[0].Key.RequireSubclass : other.ForClass != retained[0].Key))) return MissingClass;
            return CharacterSubClassGameData.SubclassesAreCompatible(other, subclass) ? null :
                PartyText("reject.pair", "Deadfire does not allow this subclass pair.");
        }

        // Resolve an exact typed subclass only to explain a refusal. It cannot
        // create a choice or bypass the ordinary retraining and checkpoint path.
        internal static string ChoiceReason(Guid id, Field field, string input)
        {
            if (field == null) return null;
            if (field.Name == "Portable build") return PartyText("reject.build", "Use a compatible Build-*.ucrbuild file in ReforgedProfiles.");
            if (field.Name != "Change class" && field.Name != "Change subclass") return null;
            if (!TryGetCharacter(id, field, out var stats, out var error)) return error;
            var keys = stats.GetClasses();
            var term = (input ?? "").Trim();
            var none = GlobalReferencesGameData.Instance?.NoneSubclass;
            if (none == null) return BuildUnavailable;
            var matches = CustomGameDataLookup.GetAllSubclasses().Where(sub => sub != null && sub != none &&
                term.Length > 0 && (sub.ID.ToString("D") == term || sub.ID.ToString("N") == term ||
                string.Equals(sub.GetDisplayName(), term, StringComparison.CurrentCultureIgnoreCase) ||
                (sub.ForClass != null && string.Equals(sub.ForClass.GetDisplayName() + " / " + sub.GetDisplayName(),
                    term, StringComparison.CurrentCultureIgnoreCase)))).Take(2).ToArray();
            if (matches.Length == 1)
            {
                var sub = matches[0];
                if (sub.HideInCharacterCreation || DataObject.IsNullOrEmpty(sub.ForClass)) return SubclassMismatch;
                if (field.Name == "Change subclass")
                {
                    if (!keys.Contains(sub.ForClass)) return SubclassMismatch;
                    string reason = ClassDraftReason(stats, sub.ForClass, sub, null);
                    if (reason != null) return reason;
                    var existing = stats.GetAllClassLevelData()[sub.ForClass].CharacterSubClass;
                    if (!KeepsRangerCompanionStyle(sub.ForClass, existing, sub)) return BondRestriction;
                }
                else
                {
                    if (keys.Contains(sub.ForClass)) return MissingClass;
                    var reasons = keys.Select(source => ClassDraftReason(stats, sub.ForClass, sub, source)).Distinct().ToArray();
                    if (reasons.Length == 1 && reasons[0] != null) return reasons[0];
                }
            }
            if (keys.Count == 1 && keys.Any(IsRanger) && !EditableRangerSlot(stats)) return BondRestriction;
            return PartyText("reject.pick", "Select a different, compatible class path with the arrows. Active abilities can block retraining.");
        }

        private static IEnumerable<CodeInstruction> SeparateReserveAwards(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
        {
            // Native code mutates xp in the loop. Retain its level checks, percentages,
            // primary filter and one setter per recipient. Restore only the next input.
            var code = instructions.ToList();
            var setter = AccessTools.PropertySetter(typeof(PartyMemberData), nameof(PartyMemberData.Experience));
            if (setter == null || code.Count(item => item.Calls(setter)) != 1 ||
                code.Count(item => item.opcode == OpCodes.Starg_S || item.opcode == OpCodes.Starg) != 2)
                throw new InvalidOperationException("Unexpected reserve experience loop.");
            var original = generator.DeclareLocal(typeof(int));
            yield return new CodeInstruction(OpCodes.Ldarg_1);
            yield return new CodeInstruction(OpCodes.Stloc, original);
            foreach (var item in code)
            {
                if (item.opcode == OpCodes.Ble_S) item.opcode = OpCodes.Ble;
                if (item.opcode == OpCodes.Brtrue_S) item.opcode = OpCodes.Brtrue;
                yield return item;
                if (!item.Calls(setter))
                    continue;
                yield return new CodeInstruction(OpCodes.Ldarg_1);
                yield return new CodeInstruction(OpCodes.Ldloc, original);
                yield return new CodeInstruction(OpCodes.Call, AccessTools.DeclaredMethod(typeof(DeadfireCharacter), nameof(NextReserveAward)));
                yield return new CodeInstruction(OpCodes.Starg_S, (byte)1);
            }
        }

        private static int NextReserveAward(int current, int original) =>
            correctReserveXP && InRuleSession() ? original : current;

        private static bool HasHelmet(Equipment gear) => gear != null && gear.EquippedItems?.Head != null;

        private static bool HelmetEnabled(CharacterStatsMutable stats)
        {
            var member = ActivePrimary(stats);
            return member != null && InRuleSession() && HelmetMembers.Contains(member.PartyMemberReferenceGuid);
        }

        private static bool SetHelmet(CharacterStatsMutable stats, bool value)
        {
            Equipment equipment = stats.GetComponent<Equipment>();
            var member = ActivePrimary(stats);
            if (!helmetRuleInstalled || member == null || stats.CharacterRace != Race.Godlike || equipment == null ||
                equipment.IsSlotLocked(EquipmentSlot.Head) || (!value && HasHelmet(equipment)) || !EnsureRuleSession())
                return false;
            if (value)
                HelmetMembers.Add(member.PartyMemberReferenceGuid);
            else
                HelmetMembers.Remove(member.PartyMemberReferenceGuid);
            return HelmetEnabled(stats) == value;
        }

        private static void AllowGodlikeHelmet(Equipment __instance, EquipmentSlot __0, ref bool __result)
        {
            if (!__result && helmetRuleInstalled && __0 == EquipmentSlot.Pet)
            {
                __result = AllowPetSlot(__instance);
                return;
            }
            if (__result || !helmetRuleInstalled || __0 != EquipmentSlot.Head || __instance == null || GameState.IsLoading)
                return;
            var stats = __instance.GetComponent<CharacterStatsMutable>();
            if (stats == null || stats.CharacterRace != Race.Godlike || ActivePrimary(stats) == null || __instance.IsSlotLocked(__0))
                return;
            // After reload a worn item must remain accessible for removal. Do
            // not transfer, delete, unequip or create equipment in this hook.
            __result = HelmetEnabled(stats) || HasHelmet(__instance);
        }

        internal static string PartyText(string key, string fallback) => OverlayLocalization.Text("party." + key, fallback);
        private static string RuleState(bool value) => value ? PartyText("rules.on", "On") : PartyText("rules.off", "Off");

        private static void AddPartyRuleFields(List<Field> fields)
        {
            AddBattleFields(fields);
            AddInspectionFields(fields);
            AddEquipmentVisibility(fields);
            if (reserveRuleInstalled)
                fields.Add(new Field("Reserve experience", "Give each inactive primary member the native share of the same future award. No back pay. Applies this session only.",
                    stats => RuleState(correctReserveXP && InRuleSession()), stats =>
                        FlagChoices(stats, c => correctReserveXP && InRuleSession(),
                            (c, value) => IsWatcher(c) && EnsureRuleSession() && (correctReserveXP = value) == value,
                            RuleState(true), RuleState(false)), admit: IsWatcher));
            if (helmetRuleInstalled)
                fields.Add(new Field("Godlike headgear", "Open this Godlike's head slot for the session. Helmets may clip. Remove the helmet before disabling or uninstalling.",
                    stats => HasHelmet(stats.GetComponent<Equipment>()) ? PartyText("helmet.remove", "Remove helmet first") :
                        RuleState(HelmetEnabled(stats)),
                    stats => HasHelmet(stats.GetComponent<Equipment>()) ? Array.Empty<Choice>() :
                        FlagChoices(stats, HelmetEnabled, SetHelmet, RuleState(true), RuleState(false)),
                    admit: stats => stats.CharacterRace == Race.Godlike && ActivePrimary(stats) != null &&
                        stats.GetComponent<Equipment>() is Equipment gear && !gear.IsSlotLocked(EquipmentSlot.Head)));
        }
    }
}
