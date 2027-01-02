using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using Game;
using UnityEngine;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private static string L(string key, string english, params object[] args)
        {
            return OverlayLocalization.Text(key, english, args);
        }

        // Nine legacy button renderers use fixed rectangles. Bound measurement to the
        // visible caption, never a whole catalogue or cached game state. Keep the help
        // topic in the selected language even if only the short original caption fits.
        private static string LocalAction(string label, Rect area, GUIStyle style)
        {
            string translated = LocalAction(label);
            if (translated == label || string.IsNullOrEmpty(translated)) return translated;
            var content = new GUIContent(translated);
            Vector2 measured = style.CalcSize(content);
            if (measured.x <= area.width && measured.y <= area.height) return translated;
            if (style.wordWrap && area.width > 0 && style.CalcHeight(content, area.width) <= area.height)
                return translated;
            return label;
        }

        private static string LocalAction(string label)
        {
            // The native English captions include short forms chosen for each control.
            if (OverlayLocalization.Effective == "en") return label;
            switch (label)
            {
                case "Apply": return L("action.apply", label);
                case "Back": return L("action.back", label);
                case "Cancel": return L("action.cancel", label);
                case "Clear": return L("action.clear", label);
                case "Close": return L("overlay.close.name", label);
                case "Confirm": return L("action.confirm", label);
                case "Next": return L("action.next", label);
                case "Preview": return L("action.preview", label);
                case "Previous": return L("action.previous", label);
                case "Refresh": return L("action.refresh", label);
                case "Restore": return L("action.restore", label);
                case "Search": return L("action.search", label);
                case "Undo": return L("action.undo", label);
                case "On": return L("action.on", label);
                case "Off": return L("action.off", label);
                // These are button captions, never names of game objects or user text.
                // Resolve known literals directly, without looking up HelpTopic.Name here.
                case "Equipment inspector": return L("enchant.inspector.name", "Equipment inspector");
                case "Add Branch": return L("enchant.branch.add.name", "Add branch");
                case "Add Both Branches": return L("enchant.pair.add.name", "Add both branches");
                case "Inventory": return L("overlay.inventory.name", "Inventory");
                case "Restore checkpoint": return L("character.restore.name", "Restore checkpoint");
                case "Save Pre-Boarding Checkpoint": return L("ship.boarding.checkpoint.name", "Save Pre-Boarding Checkpoint");
                case "Restore Allies & Neutrals": return L("ship.boarding.restore.name", "Restore Allies & Neutrals");
                case "Heal Wounded": return L("ship.boarding.heal.name", "Heal Wounded");
                case "Revive Fallen": return L("ship.boarding.revive.name", "Revive Fallen");
                case "Clear Afflictions": return L("ship.boarding.cleanse.name", "Clear Afflictions");
                case "Feed and Water Crew": return L("ship.crew.provision.name", "Feed and Water Crew");
                case "Add 10 Sailor Tales": return L("ship.crew.tales.name", "Add 10 Sailor Tales");
                case "Reset Training": return L("ship.crew.reset.name", "Reset Training");
                case "Add 100 Crew XP": return L("ship.crew.experience.name", "Add 100 Crew XP");
                case "Acquire Ship": return L("ship.vessel.acquire.name", "Acquire Ship");
                case "Add to Stash": return L("ship.gear.add.name", "Add to Stash");
                case "Repair Hull and Sails": return L("ship.repair", "Repair Hull and Sails");
                case "Refill Ammunition": return L("ship.duel.refill.name", "Refill Ammunition");
                case "Heal Injured Crew": return L("ship.duel.crew.name", "Heal Injured Crew");
                case "Enable Cheats": return L("story.cheats.enable.name", "Enable cheats");
                case "Disable Cheats": return L("story.cheats.disable.name", "Disable cheats");
                case "Enable Reporting": return L("story.achievements.enable.name", "Enable achievement reporting");
                case "Disable Reporting": return L("story.achievements.disable.name", "Disable achievement reporting");
                case "Preview Command": return L("story.console.run.name", "Preview command");
                case "Preview Edit":
                case "Preview edit": return L("story.global.edit.name", "Preview edit");
                case "Restore initial": return L("story.global.reset.name", "Restore initial value");
                case "Refresh nearby": return L("story.dialogue.refresh.name", "Refresh nearby speakers");
                case "Undo Cheats": return L("story.cheats.undo.name", "Undo cheat setting");
                case "Undo Reporting": return L("story.achievements.undo.name", "Undo achievement setting");
                case "Undo debug": return L("story.dialogue.debug.undo.name", "Undo localization debugging");
                case "Preview value": return L("travel.map.preview.name", "Preview map value");
                case "Preview actors": return L("travel.map.actors.preview.name", "Preview actor action");
                case "Undo value": return L("travel.map.undo.name", "Undo map value");
                case "0.5× Slow": return "0.5× " + L("keys.slow", "Slow");
                case "1× Normal": return "1× " + L("keys.normal", "Normal");
                case "2× Fast": return "2× " + L("keys.fast", "Fast");
                case "Branches": return L("caption.branches", "Branches");
                case "Inspect in game": return L("caption.inspectInGame", "Inspect in game");
                case "Remove spell": return L("caption.removeSpell", "Remove spell");
                case "Dispositions": return L("caption.dispositions", "Dispositions");
                case "Factions": return L("caption.factions", "Factions");
                case "Companions": return L("caption.companions", "Companions");
                case "Preview score": return L("caption.previewScore", "Preview score");
                case "Move to stash": return L("caption.moveToStash", "Move to stash");
                case "Move to member": return L("caption.moveToMember", "Move to member");
                case "Sort items": return L("caption.sortItems", "Sort items");
                case "Compress slots": return L("caption.compressSlots", "Compress slots");
                case "Undo reorder": return L("caption.undoReorder", "Undo reorder");
                case "Preview map reveal": return L("caption.previewMapReveal", "Preview map reveal");
                case "Evaluate quest": return L("caption.evaluateQuest", "Evaluate quest");
                case "Preview state": return L("caption.previewState", "Preview state");
                case "Preview conversation": return L("caption.previewConversation", "Preview conversation");
                case "Preset globals ›": return L("caption.presetGlobals", "Preset globals ›");
                case "Pause": return L("keys.pause", "Pause");
                case "Gameplay shortcuts · On": return L("keys.enabled", "Gameplay shortcuts") + " · " + L("action.on", "On");
                case "Gameplay shortcuts · Off": return L("keys.enabled", "Gameplay shortcuts") + " · " + L("action.off", "Off");
                case "Localization debug · On": return L("story.dialogue.debug.name", "Localization debugging") + " · " + L("action.on", "On");
                case "Localization debug · Off": return L("story.dialogue.debug.name", "Localization debugging") + " · " + L("action.off", "Off");
            }
            // Rule buttons append a native value. Keep that value and any arrows verbatim.
            if (label == null) return null;
            int separator = label.IndexOf(" · ", StringComparison.Ordinal);
            if (separator < 0) return label;
            switch (label.Substring(0, separator))
            {
                case "Difficulty": return L("story.rules.difficulty.name", "Difficulty") + label.Substring(separator);
                case "Scaling": return L("story.rules.scaling.name", "Level scaling") + label.Substring(separator);
                case "Scale upwards": return L("story.rules.up.name", "Scale upwards") + label.Substring(separator);
                case "Expert Mode": return L("story.rules.expert.name", "Expert Mode") + label.Substring(separator);
                case "Wael's Challenge": return L("story.rules.wael.name", "Wael's Challenge") + label.Substring(separator);
                default: return label;
            }
        }
    }

    internal static class OverlayLocalization
    {
        private const string PreferenceKey = "UnityConsole.Reforged.Overlay.Language";
        private const long MaximumPackBytes = 512 * 1024;
        private const int MaximumEntries = 2500;
        private const int MaximumTextLength = 1200;
        private static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(true, true);
        private static readonly Regex KeyPattern = new Regex(@"\A[a-z][A-Za-z0-9._-]{0,95}\z", RegexOptions.CultureInvariant);
        private static readonly string[] LocaleCodes = { "en", "fr", "de", "es-ES", "pl", "ru", "it", "pt-BR", "zh-CN" };
        private static readonly string[] LocaleNames = { "English", "Français", "Deutsch", "Español", "Polski", "Русский", "Italiano", "Português (Brasil)", "简体中文" };
        private static readonly Dictionary<string, Dictionary<string, string>> Packs = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        private static readonly Dictionary<string, KeyValuePair<string, string>> Resolved =
            new Dictionary<string, KeyValuePair<string, string>>(StringComparer.Ordinal);
        private static Dictionary<string, string> englishPack, activePack;
        private static string selected, effective, native;
        private static CultureInfo culture = CultureInfo.InvariantCulture;

        private static string detectedLocale;
        private static bool failedWrite;
        internal static string PackSummary => "Game  ·  " + (detectedLocale ?? "unrecognized") +
            "     Choice  ·  " + ChoiceName(ChoiceIndex) + "     Pack  ·  " + Effective +
            (activePack == null || activePack.Count == 0 || englishPack == null || englishPack.Count == 0 ?
             " (unavailable, using English)" : " (missing text uses English)") +
            (failedWrite ? "\nCould not save the language preference." : "");
        internal static int ChoiceCount => LocaleCodes.Length + 1;
        internal static int ChoiceIndex => Array.IndexOf(LocaleCodes, selected) + 1;
        internal static bool ChineseFontNeeded => effective == "zh-CN" || native == "zh-CN";
        internal static string Effective => effective ?? "en";

        internal static string ChoiceName(int index)
        {
            return index == 0 ? Text("appearance.language.game", "Follow game language") : LocaleNames[index - 1];
        }

        internal static void Refresh()
        {
            if (selected == null)
            {
                string preference = PlayerPrefs.GetString(PreferenceKey, string.Empty);
                selected = Array.IndexOf(LocaleCodes, preference) >= 0 ? preference : string.Empty;
                englishPack = Pack("en");
            }
            Game.Language language = StringTableManager.CurrentLanguage;
            detectedLocale = NativeLocale(language?.SteamAPICode) ?? NativeLocale(language?.Folder) ??
                NativeLocale(language?.Name);
            native = detectedLocale ?? "en";
            string next = selected.Length == 0 ? native : selected;
            if (effective == next)
                return;
            effective = next;
            activePack = Pack(effective);
            Resolved.Clear();
            culture = CultureInfo.GetCultureInfo(effective);
        }

        internal static void Select(int index)
        {
            if (index < 0 || index >= ChoiceCount || index == ChoiceIndex)
                return;
            selected = index == 0 ? string.Empty : LocaleCodes[index - 1];
            try
            {
                PlayerPrefs.SetString(PreferenceKey, selected);
                PlayerPrefs.Save();
                failedWrite = false;
            }
            catch (Exception error) { failedWrite = true; Debug.LogWarning("Reforged could not save its language preference. " + error.GetType().Name); }
            Refresh();
        }

        internal static string Text(string key, string english, params object[] arguments)
        {
            if (selected == null)
                Refresh();
            if (!Resolved.TryGetValue(key, out KeyValuePair<string, string> known) || known.Key != english)
            {
                bool registered = englishPack.TryGetValue(key, out string packedEnglish) && packedEnglish == english;
                string value = registered && activePack.TryGetValue(key, out string packedTranslation) &&
                    IsCompatible(packedTranslation, english) ? packedTranslation : english;
                known = new KeyValuePair<string, string>(english, value);
                Resolved[key] = known;
            }
            string translation = known.Value;
            if (arguments.Length == 0)
                return translation;
            try { return string.Format(culture, translation, arguments); }
            catch (FormatException)
            {
                try { return string.Format(culture, english, arguments); }
                catch (FormatException) { return english; }
            }
        }

        private static Dictionary<string, string> Pack(string locale)
        {
            if (Packs.TryGetValue(locale, out Dictionary<string, string> pack))
                return pack;
            try
            {
                string assemblyDirectory = Path.GetDirectoryName(typeof(OverlayLocalization).Assembly.Location);
                string path = Path.Combine(Path.Combine(assemblyDirectory, "Languages"), locale + ".xml");
                pack = LoadPack(path, locale);
            }
            catch (Exception error) when (error is IOException || error is InvalidDataException || error is UnauthorizedAccessException ||
                error is ArgumentException || error is XmlException || error is SecurityException ||
                error is NotSupportedException)
            {
                Debug.LogWarning("Reforged language pack " + locale + " could not be loaded. " + error.GetType().Name);
                pack = new Dictionary<string, string>(StringComparer.Ordinal);
            }
            Packs.Add(locale, pack);
            return pack;
        }

        internal static Dictionary<string, string> LoadPack(string path, string expectedLocale)
        {
            var settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                IgnoreComments = true,
                IgnoreWhitespace = true,
                MaxCharactersInDocument = MaximumPackBytes
            };
            var entries = new Dictionary<string, string>(StringComparer.Ordinal);
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (stream.Length > MaximumPackBytes)
                    throw new InvalidDataException("Language pack exceeds the byte limit.");
                using (var characters = new StreamReader(stream, StrictUtf8, false))
                using (XmlReader reader = XmlReader.Create(characters, settings))
                {
                    if (reader.Read() && reader.NodeType == XmlNodeType.XmlDeclaration &&
                        !string.Equals(reader.GetAttribute("encoding") ?? "utf-8", "utf-8", StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("Language pack must use UTF-8.");
                    reader.MoveToContent();
                    if (reader.Name != "language" || reader.NamespaceURI.Length != 0 ||
                        reader.GetAttribute("locale") != expectedLocale)
                        throw new InvalidDataException("Language pack header does not match its locale.");
                    if (reader.IsEmptyElement)
                    {
                        reader.Read();
                        if (reader.MoveToContent() != XmlNodeType.None)
                            throw new InvalidDataException("Unexpected data after language pack.");
                        return entries;
                    }
                    reader.ReadStartElement("language");
                    while (reader.MoveToContent() == XmlNodeType.Element)
                    {
                        if (reader.Name != "text" || reader.NamespaceURI.Length != 0 || entries.Count >= MaximumEntries)
                            throw new InvalidDataException("Unexpected language pack entry.");
                        string key = reader.GetAttribute("key");
                        if (key == null || !KeyPattern.IsMatch(key) || entries.ContainsKey(key))
                            throw new InvalidDataException("Language pack contains an invalid or duplicate key.");
                        string value = reader.ReadElementContentAsString();
                        if (value.Length <= MaximumTextLength && !string.IsNullOrWhiteSpace(value))
                            entries.Add(key, value);
                        else
                            entries.Add(key, null);
                    }
                    reader.ReadEndElement();
                    if (reader.MoveToContent() != XmlNodeType.None)
                        throw new InvalidDataException("Unexpected data after language pack.");
                }
            }
            return entries;
        }

        private static bool IsCompatible(string candidate, string source)
        {
            if (candidate == null)
                return false;
            if (candidate == source)
                return true;
            return FormatTokens.TryRead(source, out ushort expected) &&
                FormatTokens.TryRead(candidate, out ushort translated) && expected == translated;
        }

        private static class FormatTokens
        {
            // Keep the external format vocabulary bounded. Format numbers and dates as arguments in code.
            internal static bool TryRead(string pattern, out ushort arguments)
            {
                arguments = 0;
                for (int i = 0; i < pattern.Length; i++)
                {
                    char character = pattern[i];
                    if (character != '{' && character != '}')
                        continue;
                    if (i + 1 < pattern.Length && pattern[i + 1] == character)
                    {
                        i++;
                        continue;
                    }
                    if (character == '}' || ++i >= pattern.Length || pattern[i] < '0' || pattern[i] > '9')
                        return false;
                    int index = pattern[i] - '0';
                    if (++i < pattern.Length && pattern[i] >= '0' && pattern[i] <= '9')
                        index = index * 10 + pattern[i++] - '0';
                    if (index >= 16 || i >= pattern.Length || pattern[i] != '}')
                        return false;
                    arguments |= (ushort)(1 << index);
                }
                return true;
            }
        }

        internal static string NativeLocale(string language)
        {
            switch (language?.ToLowerInvariant())
            {
                case "en": case "english": return "en";
                case "fr": case "french": return "fr";
                case "de": case "german": return "de";
                case "es": case "es-es": case "spanish": return "es-ES";
                case "pl": case "polish": return "pl";
                case "ru": case "russian": return "ru";
                case "it": case "italian": return "it";
                case "pt": case "pt-br": case "portuguese": case "brazilian": return "pt-BR";
                case "zh": case "zh-cn": case "chinese": case "schinese": return "zh-CN";
                default: return null;
            }
        }
    }
}
