using System;
using System.IO;
using System.Text;
using System.Xml;
using UnityEngine;

namespace UnityConsole.Reforged.UI
{
    // The captain's controls are local preferences. Loading a gameplay profile must
    // never prevent a user from opening the window or changing their menu key.
    internal struct CaptainChord : IEquatable<CaptainChord>
    {
        internal readonly KeyCode Key;
        internal readonly bool Ctrl, Alt, Shift;
        internal static readonly CaptainChord Default = new CaptainChord(KeyCode.F8, true, false, false);

        internal CaptainChord(KeyCode key, bool ctrl, bool alt, bool shift)
        {
            Key = key;
            Ctrl = ctrl;
            Alt = alt;
            Shift = shift;
        }

        public bool Equals(CaptainChord other)
        {
            return Key == other.Key && Ctrl == other.Ctrl && Alt == other.Alt && Shift == other.Shift;
        }

        internal bool Matches(bool ctrl, bool alt, bool shift)
        {
            return Key != KeyCode.None && Ctrl == ctrl && Alt == alt && Shift == shift;
        }

        internal bool Allowed
        {
            get
            {
                bool ordinary = (Key >= KeyCode.A && Key <= KeyCode.Z) ||
                                (Key >= KeyCode.Alpha0 && Key <= KeyCode.Alpha9);
                bool function = Key >= KeyCode.F1 && Key <= KeyCode.F12;
                if (!ordinary && !function)
                    return false;
                if ((Alt && Key == KeyCode.F4) || (Ctrl && !Alt && !Shift && Key == KeyCode.F4))
                    return false;
                // Preserve ordinary typing, dialogue answers and navigation.
                return function || Ctrl || Alt || Shift;
            }
        }

        internal static bool TryParse(string value, out CaptainChord chord)
        {
            chord = default(CaptainChord);
            if (string.IsNullOrEmpty(value) || value.Length > 48)
                return false;
            if (string.Equals(value.Trim(), "None", StringComparison.OrdinalIgnoreCase))
                return true;
            string[] parts = value.ToUpperInvariant().Split('+');
            if (parts.Length > 4)
                return false;
            bool ctrl = false, shift = false, alt = false;
            for (int i = 0; i + 1 < parts.Length; i++)
            {
                switch (parts[i].Trim())
                {
                    case "CTRL": if (ctrl) return false; ctrl = true; break;
                    case "ALT": if (alt) return false; alt = true; break;
                    case "SHIFT": if (shift) return false; shift = true; break;
                    default: return false;
                }
            }
            string main = parts[parts.Length - 1].Trim();
            KeyCode key;
            if (main.Length == 1 && main[0] >= '0' && main[0] <= '9')
                key = KeyCode.Alpha0 + (main[0] - '0');
            else if (main.Length == 1 && main[0] >= 'A' && main[0] <= 'Z')
                key = KeyCode.A + (main[0] - 'A');
            else if (main.Length >= 2 && main.Length <= 3 && main[0] == 'F' && main[1] != '0' &&
                     int.TryParse(main.Substring(1), out int function) && function >= 1 && function <= 12)
                key = KeyCode.F1 + (function - 1);
            else
                return false;
            chord = new CaptainChord(key, ctrl, alt, shift);
            return chord.Allowed;
        }

        public override string ToString()
        {
            string key = Key >= KeyCode.Alpha0 && Key <= KeyCode.Alpha9 ?
                ((int)Key - (int)KeyCode.Alpha0).ToString(System.Globalization.CultureInfo.InvariantCulture) : Key.ToString();
            return (Ctrl ? "Ctrl+" : "") + (Alt ? "Alt+" : "") + (Shift ? "Shift+" : "") + key;
        }
    }

    internal sealed class CaptainKeys
    {
        internal static readonly string[] Actions = { "Menu", "Slow", "Normal", "Fast", "Slower", "Faster",
            "Pause", "LocalTravel", "RecoverParty", "RestoreResources", "Fog", "Combat" };
        private readonly CaptainChord?[] overrides = new CaptainChord?[Actions.Length];
        private readonly string file;
        internal bool Invalid { get; private set; }
        internal bool ReadOnly { get; private set; }

        internal CaptainKeys(string folder)
        {
            file = string.IsNullOrEmpty(folder) ? null : Path.Combine(folder, "CaptainKeys.xml");
            if (file == null) { ReadOnly = true; return; }
            try
            {
                if (!File.Exists(file))
                {
                    if (!Write(0, CaptainChord.Default)) ReadOnly = true;
                    return;
                }
                var options = new XmlReaderSettings {
                    XmlResolver = null, DtdProcessing = DtdProcessing.Prohibit, MaxCharactersInDocument = 16384
                };
                using (var reader = XmlReader.Create(file, options))
                {
                    var document = new XmlDocument { XmlResolver = null };
                    document.Load(reader);
                    XmlElement root = document.DocumentElement;
                    if (root == null || root.Name != "CaptainKeys" ||
                        (root.HasAttribute("format") && root.GetAttribute("format") != "1"))
                        throw new FormatException();
                    for (int i = 0; i < Actions.Length; i++)
                    {
                        if (!root.HasAttribute(Actions[i])) continue;
                        if (!CaptainChord.TryParse(root.GetAttribute(Actions[i]), out CaptainChord chord) ||
                            (i == 0 && chord.Key == KeyCode.None) || Duplicate(i, chord))
                        {
                            Invalid = true;
                            continue;
                        }
                        overrides[i] = chord;
                    }
                }
            }
            catch (Exception)
            {
                // Keep malformed files intact for correction. Do not rewrite on launch.
                Array.Clear(overrides, 0, overrides.Length);
                Invalid = true;
                ReadOnly = true;
            }
        }

        internal CaptainChord Menu => overrides[0] ?? CaptainChord.Default;
        internal bool Custom(int index) => overrides[index].HasValue;

        internal CaptainChord Resolve(int index, int profileDigit)
        {
            if (index == 0) return Menu;
            if (overrides[index].HasValue) return overrides[index].Value;
            if (index > 9 || profileDigit < 0 || profileDigit > 9) return default(CaptainChord);
            return new CaptainChord(KeyCode.Alpha0 + profileDigit, true, true, false);
        }

        private bool Duplicate(int index, CaptainChord chord)
        {
            if (chord.Key == KeyCode.None) return false;
            if (index != 0 && Menu.Equals(chord)) return true;
            for (int i = 1; i < overrides.Length; i++)
                if (i != index && overrides[i].HasValue && overrides[i].Value.Equals(chord))
                    return true;
            return false;
        }

        internal bool Write(int index, CaptainChord? value)
        {
            if (ReadOnly || (index == 0 && (!value.HasValue || !value.Value.Allowed)) ||
                (value.HasValue && ((value.Value.Key != KeyCode.None && !value.Value.Allowed) || Duplicate(index, value.Value))))
                return false;
            string temporary = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true };
                using (var writer = XmlWriter.Create(temporary, settings))
                {
                    writer.WriteStartElement("CaptainKeys");
                    writer.WriteAttributeString("format", "1");
                    for (int i = 0; i < Actions.Length; i++)
                    {
                        CaptainChord? next = i == index ? value : overrides[i];
                        if (next.HasValue || i == 0)
                            writer.WriteAttributeString(Actions[i], (next ?? CaptainChord.Default).ToString());
                    }
                    writer.WriteEndElement();
                }
                if (File.Exists(file)) File.Replace(temporary, file, null);
                else File.Move(temporary, file);
                overrides[index] = value;
                Invalid = false;
                return true;
            }
            catch (Exception) { return false; }
            finally
            {
                try { if (File.Exists(temporary)) File.Delete(temporary); }
                catch (Exception) { }
            }
        }
    }
}
