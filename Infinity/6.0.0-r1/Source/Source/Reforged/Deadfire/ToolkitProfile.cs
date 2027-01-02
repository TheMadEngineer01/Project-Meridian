using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using Game;
using UnityEngine;

namespace UnityConsole.Reforged.Deadfire
{
    internal sealed class ToolkitProfile
    {
        internal enum Rule
        {
            Speed, Suspicion, FriendlyFire, Recovery, Cooldown, Disengagement, HealBelow,
            Zoom, AreaLoot, Reach, Traps, TransitionSaves, Experience
        }

        // Discrete choices bound imported values to the same options as the editor.
        private static readonly int[][] Choices = {
            new[] {100, 125, 150, 200, 75}, new[] {100, 75, 50, 25}, new[] {100, 50, 0},
            new[] {100, 75, 50, 25}, new[] {100, 75, 50, 25, 0}, new[] {100, 0},
            new[] {100, 90, 75, 50, 25}, new[] {100, 110, 125, 150}, new[] {100, 150, 200, 300},
            new[] {100, 125, 150, 200}, new[] {100, 200}, new[] {100, 0}, new[] {100, 125, 150, 200, 300, 50}
        };
        internal static ToolkitProfile Current { get; private set; } = new ToolkitProfile();
        internal static string Folder { get; private set; }
        internal static string Warning { get; private set; }
        private readonly int[] values = Choices.Select(row => row[0]).ToArray();
        private readonly int[] keys = Enumerable.Range(1,9).ToArray();
        internal int this[Rule rule] => values[(int)rule];
        internal float Factor(Rule rule) => this[rule] / 100f;

        internal bool SameAs(ToolkitProfile other) =>
            other != null && values.SequenceEqual(other.values) && keys.SequenceEqual(other.keys);

        internal ToolkitProfile Copy()
        {
            var result = new ToolkitProfile();
            values.CopyTo(result.values, 0);
            keys.CopyTo(result.keys, 0);
            return result;
        }

        internal void Preset(Rule rule, int value)
        {
            if (!Choices[(int)rule].Contains(value))
                throw new ArgumentOutOfRangeException(nameof(value));
            values[(int)rule] = value;
        }

        internal void Cycle(Rule rule)
        {
            int[] options = Choices[(int)rule];
            values[(int)rule] = options[(Array.IndexOf(options, this[rule]) + 1) % options.Length];
        }

        internal int Key(int action) => keys[action - 1];
        internal int Action(int digit) => Array.IndexOf(keys, digit) + 1;
        internal static bool Conflict(int digit)
        {
            if (GameState.Controls == null)
                return true;
            var chord = new KeyControl(KeyCode.Alpha0 + digit) { CtrlKey = true, AltKey = true };
            return GameInput.ControlIsBound(chord);
        }

        internal void Swap(int action, int digit)
        {
            int previous = Action(digit);
            if (previous != 0)
                keys[previous - 1] = Key(action);
            keys[action - 1] = digit;
        }

        internal static void Initialize(string config)
        {
            Current = new ToolkitProfile();
            Folder = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(config)), "ReforgedProfiles");
            Warning = null;
            try
            {
                if (File.Exists(FilePath("_active")))
                    Current = Import("_active");
            }
            catch (Exception)
            {
                Warning = "Profile unavailable. Using native defaults.";
            }
        }

        internal static bool ValidName(string name) => !string.IsNullOrWhiteSpace(name) && name.Length <= 32 &&
            name == name.Trim() && name.All(c => char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '_') &&
            !name.StartsWith("_", StringComparison.Ordinal);

        private static string FilePath(string name)
        {
            if (name != "_active" && !ValidName(name))
                throw new InvalidDataException();
            return Path.Combine(Folder, "Profile-" + name + ".xml");
        }

        internal static ToolkitProfile Import(string name)
        {
            var doc = new XmlDocument { XmlResolver = null };
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null,
                MaxCharactersInDocument = 8192, IgnoreComments = true };
            using (var stream = File.OpenRead(FilePath(name)))
            using (var reader = XmlReader.Create(stream, settings))
                doc.Load(reader);
            XmlElement root = doc.DocumentElement;
            var profile = new ToolkitProfile();
            if (root == null || root.Name != "Reforged" || root.HasChildNodes || root.GetAttribute("format") != "1" ||
                root.Attributes.Count != Choices.Length + 2)
                throw new InvalidDataException();
            for (int i = 0; i < Choices.Length; i++)
            {
                if (!int.TryParse(root.GetAttribute(((Rule)i).ToString()), NumberStyles.None, CultureInfo.InvariantCulture, out int value)
                    || !Choices[i].Contains(value))
                    throw new InvalidDataException();
                profile.values[i] = value;
            }
            string digits = root.GetAttribute("keys");
            if (digits.Length != 9 || digits.Distinct().Count() != 9 || digits.Any(c => c < '0' || c > '9'))
                throw new InvalidDataException();
            for (int i = 0; i < digits.Length; i++)
                profile.keys[i] = digits[i] - '0';
            return profile;
        }

        internal void Export(string name)
        {
            string path = FilePath(name);
            Directory.CreateDirectory(Folder);
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var xml = XmlWriter.Create(temp, new XmlWriterSettings { Indent = true }))
                {
                    xml.WriteStartElement("Reforged");
                    xml.WriteAttributeString("format", "1");
                    xml.WriteAttributeString("keys", string.Concat(keys.Select(n => n.ToString(CultureInfo.InvariantCulture)).ToArray()));
                    for (int i = 0; i < values.Length; i++)
                        xml.WriteAttributeString(((Rule)i).ToString(), values[i].ToString(CultureInfo.InvariantCulture));
                    xml.WriteEndElement();
                }
                if (name == "_active" && File.Exists(path))
                    File.Replace(temp, path, null);
                else
                    File.Move(temp, path);
            }
            finally
            {
                if (File.Exists(temp))
                    File.Delete(temp);
            }
        }

        internal void Apply()
        {
            if (keys.Where((digit, i) => digit != Current.keys[i]).Any(Conflict))
                throw new InvalidOperationException("Native shortcut conflict");
            Export("_active");
            Current = Copy();
            Warning = null;
        }
    }
}
