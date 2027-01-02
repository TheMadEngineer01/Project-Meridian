using System;
using System.Collections.Generic;
using Game;
using Game.GameData;
using OEIFormats.FlowCharts;
using UnityEngine;

namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class CaptainRules
    {
        private static readonly HashSet<Guid> Silent = new HashSet<Guid>();
        private static bool voiceHooks;

        private static void InstallCommunity()
        {
            // Skip only the final recording request. Chatter must stop before it borrows a Wwise event.
            int before = Installed.Count;
            Add(typeof(ConversationAudioManager), "PlayConversationVO", nameof(AudibleLine), new Option[0], prefix:true);
            Add(typeof(Chatter), "PlayVO", nameof(AudibleBark), new Option[0],
                new[]{typeof(FlowChartNode), typeof(FlowChartPlayer)}, prefix:true);
            voiceHooks = Installed.Count == before + 2;
            Add(typeof(CharacterStats), "GetBonusSpellCasts", nameof(SpellAllowance), new[]{Option.SpellUses},
                new[]{typeof(CharacterClassGameData), typeof(int)});
        }

        internal static bool VoiceAvailable => owner != null && voiceHooks && Active && Here;
        internal static bool Silenced(CharacterStatsMutable actor) =>
            VoiceAvailable && actor != null && Silent.Contains(actor.GetUniqueID());

        internal static bool ToggleRecording(CharacterStatsMutable actor, bool desired)
        {
            if (!VoiceAvailable || actor == null || actor.GetUniqueID() == Guid.Empty ||
                Silenced(actor) == desired || !DeadfireCharacter.IsCrew(actor)) return false;
            return desired ? Silent.Add(actor.GetUniqueID()) : Silent.Remove(actor.GetUniqueID());
        }

        private static bool Audible(GameObject speaker)
        {
            if (Silent.Count == 0 || !GameState.IsMainThread) return true;
            try
            {
                if (speaker == null || !VoiceAvailable) return true;
                var actor = speaker.GetComponent<CharacterStatsMutable>();
                return actor == null || !CommunityPolicy.SoundOff(Silent, actor.GetUniqueID(), Active,
                    DeadfireCharacter.IsCrew(actor));
            }
            catch (Exception) { return true; }
        }

        private static bool AudibleLine(GameObject __1) => Audible(__1);
        private static bool AudibleBark(FlowChartPlayer __1, ref bool __result)
        {
            if (__1 == null || Audible(__1.OwnerObject)) return true;
            __result = false;
            return false;
        }

        private static bool CustomParty(Component actor)
        {
            return GameState.IsMainThread && actor != null && GameState.Option?.TrialOfIron == false &&
                FactorMember(actor.gameObject) != null;
        }

        // Reuse the existing profile hooks. A temporary override replaces the profile factor once.
        internal static int SessionRate(Option key, Component actor, int fallback, GameObject source = null)
        {
            int value = Values[(int)key];
            if (value == 100) return fallback;
            try
            {
                if (!CustomParty(actor) || (key == Option.FriendlyFire && FactorMember(source) == null))
                    return fallback;
                return value;
            }
            catch (Exception) { Values[(int)key] = 100; return fallback; }
        }

        private static void SpellAllowance(CharacterStats __instance, CharacterClassGameData __0, int __1, ref int __result)
        {
            int value = Values[(int)Option.SpellUses];
            if (value == 0 || __1 <= 0) return;
            try
            {
                if (__0 != null && CustomParty(__instance) && __1 <= GlobalGameSettingsGameData.Instance.MaxSpellLevel)
                    __result = CommunityPolicy.MoreCasts(__result, value);
            }
            catch (Exception) { Values[(int)Option.SpellUses] = 0; }
        }

    }
}
