using System;
using System.Collections.Generic;
using System.Linq;
using Game;
using Game.GameData;
using UnityEngine;

namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class DeadfireCharacter
    {
        private static PartyMember[] CaptainRoster() =>
            PartyManager.Instance?.GetActivePartyMembers()?.Where(p => p != null).ToArray();

        // Reordering is harmless. Membership and Unity object identity are both
        // checked again after waiting for a checkpoint to finish.
        private static bool CaptainRosterMatches(PartyMember[] expected)
        {
            var now = CaptainRoster();
            return expected != null && now != null && expected.Length > 0 && expected.Length == now.Length &&
                expected.All(a => a != null && now.Count(b => ReferenceEquals(a, b)) == 1);
        }

        internal static string CaptainGroup(Field field)
        {
            if (field == null) return "Creation";
            if (field.Skill != null || field.Attribute.HasValue) return "Progression";
            string name = field.Name;
            if (name.StartsWith("Companion ") || name.Contains("companion")) return "Companion";
            if (name.Contains("class") || name.Contains("ability") || name == "Portable build") return "Class";
            if (name.Contains("party roster") || name == "Reserve experience" || name == "Recover active party") return "Party";
            if (name == "Experience" || name == "Level by experience") return "Progression";
            if (field.IsName || name.Contains("hair") || name.Contains("color") || name.Contains("model") ||
                name.Contains("Culture") || name == "Background" || name == "Stance" || name == "Race and ancestry" ||
                name == "Native customization" || name == "Gender" || name == "Hairstyle") return "Identity";
            return "Recovery";
        }

        internal static IReadOnlyList<Field> CaptainFields(DeadfirePartyAutoHeal heal)
        {
            string[] order = { "Identity", "Progression", "Class", "Companion", "Recovery", "Party" };
            return ReadFields(heal).OrderBy(field => Array.IndexOf(order, CaptainGroup(field))).ToArray();
        }

        private static string CaptainClasses(CharacterStatsMutable actor) =>
            string.Join(" + ", actor.GetAllClassLevelData().Where(p => p.Value.HasClass()).Select(p =>
                p.Key.GetDisplayName() + (Onyx.DataObject.IsNullOrEmpty(p.Value.CharacterSubClass) ||
                    p.Value.CharacterSubClass == GlobalReferencesGameData.Instance?.NoneSubclass ? "" :
                    "/" + p.Value.CharacterSubClass.GetDisplayName())));

        internal static string CaptainIdentity(Guid id, out Texture portrait, out string totals)
        {
            portrait = null;
            totals = "";
            if (PartyManager.Instance == null) return "";
            try
            {
                var primary = PartyManager.Instance.GetActivePrimaryPartyMembers();
                if (primary != null)
                    totals = primary.Count(p => p != null) + " primary  ·  " +
                        primary.Count(p => p != null && GameUtilities.FindAnimalCompanion(p.gameObject) != null) + " active Ranger animals";
                var actor = CaptainRoster()?.Select(p => p.GetComponent<CharacterStatsMutable>())
                    .FirstOrDefault(p => p != null && p.GetUniqueID() == id);
                if (actor == null) return "";
                var path = actor.GetComponent<Portrait>()?.TextureSmallPath;
                if (!string.IsNullOrWhiteSpace(path)) portrait = ResourceManager.LoadTextureFromPath(path);
                return CaptainClasses(actor);
            }
            catch (Exception) { return ""; }
        }

        internal static string CaptainEditDetails(Preview p)
        {
            var actor = p.Character;
            if (actor == null) return "Character unavailable. Cancel and review the roster again.";
            try
            {
                switch (p.Field.Name)
                {
                    case "Change class":
                    case "Change subclass":
                    case "Retrain current class":
                        string replace = p.Field.Name == "Change class" ? p.Choice.Identity.Split('/')[1] : "";
                        var affected = actor.GetClasses().FirstOrDefault(c => c.ID.ToString() == replace);
                        var grants = actor.AbilityList.Abilities.Where(a => a != null && a.GenericAbilityData != null &&
                            a.Source == AbilitySource.Progression).Select(a => a.GenericAbilityData).Distinct().ToArray();
                        string Names(bool losing) => string.Join(", ", grants.Where(g =>
                            (affected != null && g.AbilityClass == affected) == losing).Select(g => g.GetDisplayName()).ToArray());
                        return "Current classes  ·  " + CaptainClasses(actor) +
                            "\nOnly compatible native choices are shown. Continue in Deadfire’s level-up screen." +
                            (affected == null ? "" : "\nOutgoing class grants at risk  ·  " + Names(true)) +
                            "\nCurrent grants to recheck after allocation  ·  " + Names(false) +
                            "\nNative level-up determines the final grants. Check your animal companion or Ghost Heart summon before continuing.";
                    case "Restore ability resources":
                        return string.Join("\n", Traits(actor).Select(t => {
                            float maximum = t.GetResourceMax().Value;
                            if (t is FocusTrait focus && !GameState.InCombat && focus.FocusTraitData != null)
                                return $"Cipher Focus {focus.Focus:0.##} / {maximum * focus.FocusTraitData.StartingFocusRatio:0.##} starting focus outside combat";
                            return $"{t.GetType().Name.Replace("Trait", "")}  ·  {t.GetResource().Value} / {maximum}";
                        }).ToArray());
                    case "Companion portrait":
                        string path = p.Choice.Identity;
                        string large = Portrait.GetLargePath(path);
                        var smallTexture = ResourceManager.LoadTextureFromPath(path);
                        var largeTexture = ResourceManager.LoadTextureFromPath(large);
                        return smallTexture == null || largeTexture == null ? "Missing portrait pair. Choose another portrait." :
                            $"Small {smallTexture.width} × {smallTexture.height}  ·  {path}\nLarge {largeTexture.width} × {largeTexture.height}  ·  {large}";
                    case "Head model":
                    case "Hairstyle":
                    case "Facial hair":
                        return "Only compatible native appearance options are listed. Headgear can obscure the result.";
                    case "Companion voice · mute recordings":
                        return "This affects this companion’s recordings only. Watcher voice and Infinity narration stay unchanged.";
                    case "Learn ability":
                    case "Remove learned ability":
                        return "Toolkit learning is separate from class and equipment grants. Remove only a learned entry.";
                    case "Remove effect":
                        return "Only standalone effects qualify. Linked effects must be changed at their source.";
                    default: return p.Field.Description;
                }
            }
            catch (Exception) { return p.Field.Description; }
        }
    }
}
