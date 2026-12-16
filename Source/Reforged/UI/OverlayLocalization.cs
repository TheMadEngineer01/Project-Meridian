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

        private static string LocalAction(string label)
        {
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
            native = NativeLocale(language?.SteamAPICode) ?? NativeLocale(language?.Folder) ??
                NativeLocale(language?.Name) ?? "en";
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
            }
            catch (Exception error) { Debug.LogWarning("Reforged could not save its language preference. " + error.GetType().Name); }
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
