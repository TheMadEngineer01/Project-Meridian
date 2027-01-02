using System;
using System.Collections.Generic;
using Game;
using Game.GameData;
using static UnityConsole.Reforged.UI.OverlayLocalization;

namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class DeadfireCharacter
    {
        private static readonly HashSet<Guid> PetMembers = new HashSet<Guid>();

        private static bool AllowPetSlot(Equipment gear)
        {
            if (!gear || !GameState.IsMainThread || GameState.IsLoading || GameState.IsInSceneTransition ||
                !GameState.IsInGameSession || gear.IsSlotLocked(EquipmentSlot.Pet)) return false;
            var actor = gear.GetComponent<CharacterStatsMutable>();
            var member = ActivePrimary(actor);
            if (member == null || IsWatcher(actor)) return false;
            // Keep a worn pet reachable after reload. Never spawn, dismiss or move a pet from this callback.
            return gear.EquippedItems?.Pet != null || (InRuleSession() && PetMembers.Contains(member.PartyMemberReferenceGuid));
        }

        private static bool PetEnabled(CharacterStatsMutable actor) => InRuleSession() &&
            ActivePrimary(actor) is PartyMemberData member && PetMembers.Contains(member.PartyMemberReferenceGuid);

        private static bool SetPetSlot(CharacterStatsMutable actor, bool value)
        {
            var member = ActivePrimary(actor);
            var gear = actor.GetComponent<Equipment>();
            if (member == null || IsWatcher(actor) || !helmetRuleInstalled || !gear || gear.EquippedItems == null ||
                gear.EquippedItems.Pet != null || actor.IsEquipmentLocked || gear.IsSlotLocked(EquipmentSlot.Pet) ||
                GameState.InCombat || GameState.IsLoading || !EnsureRuleSession() ||
                value && gear.HasEquipmentSlot(EquipmentSlot.Pet)) return false;
            if (value) PetMembers.Add(member.PartyMemberReferenceGuid);
            else PetMembers.Remove(member.PartyMemberReferenceGuid);
            return PetEnabled(actor) == value;
        }

        private static void AddEquipmentVisibility(List<Field> fields)
        {
            if (helmetRuleInstalled)
                fields.Add(new Field(Text("gear.pet", "Companion pet slot"),
                    Text("gear.pet.help", "Open the pet slot for this session only. Remove the pet before disabling the override or uninstalling."),
                    stats => stats.GetComponent<Equipment>()?.EquippedItems?.Pet != null
                        ? Text("gear.pet.remove", "Remove pet first") : RuleState(PetEnabled(stats)),
                    stats => stats.GetComponent<Equipment>()?.EquippedItems?.Pet != null ? Array.Empty<Choice>() :
                        FlagChoices(stats, PetEnabled, SetPetSlot, RuleState(true), RuleState(false)),
                    admit: stats => ActivePrimary(stats) != null && !IsWatcher(stats) && !stats.IsEquipmentLocked &&
                        stats.GetComponent<Equipment>() is Equipment gear && !gear.IsSlotLocked(EquipmentSlot.Pet) &&
                        (PetEnabled(stats) || gear.EquippedItems?.Pet != null || !gear.HasEquipmentSlot(EquipmentSlot.Pet))));
            AddVisibility(fields, EquipmentSlot.Head, Text("gear.head", "Show helmet"));
            AddVisibility(fields, EquipmentSlot.Cape, Text("gear.cape", "Show cape"));
            AddVisibility(fields, EquipmentSlot.Pet, Text("gear.show.pet", "Show pet"));
        }

        private static void AddVisibility(List<Field> fields, EquipmentSlot slot, string name)
        {
            bool Allowed(CharacterStatsMutable actor) => ActivePrimary(actor) != null && !actor.IsEquipmentLocked &&
                actor.GetComponent<NPCAppearance>() != null && actor.GetComponent<Equipment>() is Equipment gear &&
                gear.HasEquipmentSlot(slot) && !gear.IsSlotLocked(slot) && gear.EquippedItems?.GetItemInSlot(slot) != null;
            bool Visible(CharacterStatsMutable actor) => actor.GetComponent<NPCAppearance>().GetSlotVisibility(slot);
            bool Toggle(CharacterStatsMutable actor, bool value)
            {
                if (!Allowed(actor) || GameState.InCombat || GameState.IsLoading) return false;
                actor.GetComponent<NPCAppearance>().SetSlotVisibility(slot, value);
                return Visible(actor) == value;
            }
            fields.Add(new Field(name, Text("gear.visible", "Change only the game’s visibility setting. The equipped item and bonuses stay in place."),
                stats => RuleState(Visible(stats)), stats => FlagChoices(stats, Visible, Toggle, RuleState(true), RuleState(false)),
                admit: Allowed));
        }
    }
}
