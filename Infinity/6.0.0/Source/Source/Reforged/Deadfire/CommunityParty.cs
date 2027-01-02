using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game;
using Game.GameData;
using Game.UI;
using HarmonyLib;
using UnityEngine;

namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class DeadfireCharacter
    {
        internal static bool IsCrew(CharacterStatsMutable actor)
        {
            if (actor == null || IsWatcher(actor) || PartyManager.Instance == null) return false;
            var member = actor.GetComponent<PartyMember>();
            return member != null && PartyManager.Instance.GetActivePrimaryPartyMembers().Contains(member);
        }

        private static bool CanStyle(CharacterStatsMutable actor)
        {
            if (IsWatcher(actor)) return CanRebuildAppearance(actor);
            if (!IsCrew(actor) || !IsConscious(actor) || actor.Gender == Gender.Neuter ||
                actor.SubraceData == null || actor.SubraceData.Race == null || !actor.SubraceData.Race.IsKith)
                return false;
            var look = actor.GetComponent<NPCAppearance>();
            return look != null && look.hasHead && !look.IsCreatingAppearance && look.headAppearance != null &&
                NPCAppearanceOptionsGameData.Instance?.GetSubraceAppearanceData(actor.SubraceData) != null;
        }

        private static void AddCompanionFields(List<Field> fields)
        {
            fields.Add(new Field("Companion voice · mute recordings",
                "Mute this companion's next recorded dialogue and chatter. The session reset clears all mutes. Text, choices and other speakers stay active.",
                a => CaptainRules.Silenced(a) ? "Muted" : "Audible", SoundOptions,
                admit:a => CaptainRules.VoiceAvailable && IsConscious(a) && IsCrew(a)));
            fields.Add(new Field("Companion portrait",
                "Select a portrait recognized by Deadfire. Both small and large textures must load. Restore the character checkpoint to undo.",
                a => a.GetComponent<Portrait>().TextureSmallPath ?? "", PortraitOptions,
                admit:a => IsCrew(a) && IsConscious(a) && a.GetComponent<Portrait>() != null));
        }

        private static IReadOnlyList<Choice> SoundOptions(CharacterStatsMutable actor)
        {
            bool muted = CaptainRules.Silenced(actor);
            return new[] {new Choice(muted ? "Unmute recordings" : "Mute recordings", muted ? "play" : "mute",
                target => CaptainRules.ToggleRecording(target, !muted),
                target => CaptainRules.ToggleRecording(target, muted))};
        }

        private static IEnumerable<string> NativePortraits()
        {
            var ui = typeof(UICharacterCustomizeManager);
            var field = AccessTools.Field(ui, "PortraitOptions");
            if (field == null || !field.IsStatic) return Array.Empty<string>();
            if (!(field.GetValue(null) is List<string> loaded) || loaded.Count == 0)
            {
                var read = AccessTools.Method(ui, "LoadPortraitCache", Type.EmptyTypes);
                if (read == null || !read.IsStatic) return Array.Empty<string>();
                read.Invoke(null, null);
            }
            var entries = field.GetValue(null) as List<string>;
            return entries == null ? Array.Empty<string>() :
                entries.Where(p => !String.IsNullOrWhiteSpace(p)).Distinct(StringComparer.Ordinal).ToArray();
        }

        private static IReadOnlyList<Choice> PortraitOptions(CharacterStatsMutable actor)
        {
            string prior = actor.GetComponent<Portrait>().TextureSmallPath;
            return NativePortraits().Where(path => path != prior).Select((path, i) =>
                new Choice((i + 1) + " · " + Path.GetFileNameWithoutExtension(path), path, target =>
                {
                    var portrait = target.GetComponent<Portrait>();
                    if (portrait == null || portrait.TextureSmallPath != prior || !NativePortraits().Contains(path) ||
                        ResourceManager.LoadTextureFromPath(path) == null ||
                        ResourceManager.LoadTextureFromPath(Portrait.GetLargePath(path)) == null) return false;
                    portrait.SetTextures(path);
                    return portrait.TextureSmallPath == path && portrait.TextureLargePath == Portrait.GetLargePath(path);
                })).ToArray();
        }

        private static bool PieceMatches(NPCAppearance appearance, AppearancePieceType type, Game.AppearancePiece piece)
        {
            if (appearance == null) return false;
            if (type == AppearancePieceType.Head) return piece != null && ReferenceEquals(appearance.headAppearance, piece);
            if (type == AppearancePieceType.Hair)
                return appearance.hasHair == (piece != null) && (piece == null || ReferenceEquals(appearance.hairAppearance, piece));
            return type == AppearancePieceType.FacialHair && appearance.hasFacialHair == (piece != null) &&
                (piece == null || ReferenceEquals(appearance.facialHairAppearance, piece));
        }
    }
}
