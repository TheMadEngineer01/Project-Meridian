using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection.Emit;
using System.Xml;
using Game;
using Game.GameData;
using HarmonyLib;
using OEIFormats.FlowCharts;
using OEIFormats.FlowCharts.Conversations;
using UnityEngine;

namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class ExpandedBanterDialogue
    {
        private static readonly string[] ShippedPackages = { "exported", "lax1_exported", "lax2_exported", "lax3_exported",
            "laxa_exported", "laxb_exported", "laxc_exported", "laxd_exported", "laxe_exported",
            "laxf_exported", "laxg_exported", "laxh_exported", "laxi_exported" };

        private static IEnumerable<CodeInstruction> InsertTextRepair(IEnumerable<CodeInstruction> body)
        {
            var read = AccessTools.DeclaredMethod(typeof(StringTableManager), "GetText", new[] { typeof(string), typeof(int) });
            var code = body.ToList();
            if (read == null || code.Count(item => item.Calls(read)) != 1)
                throw new InvalidOperationException("Unexpected native conversation text lookup.");
            foreach (var item in code)
            {
                yield return item;
                if (!item.Calls(read)) continue;
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return new CodeInstruction(OpCodes.Ldarg_1);
                yield return new CodeInstruction(OpCodes.Ldarg_2);
                yield return new CodeInstruction(OpCodes.Call, AccessTools.DeclaredMethod(typeof(ExpandedBanterDialogue), nameof(RepairMissingLine)));
            }
        }

        private static string RepairMissingLine(string original, Conversation chart, FlowChartPlayer flow, FlowChartNode node)
        {
            // Only a native diagnostic marker is missing. A blank line may be deliberate.
            // Return before the engine formats tokens. Leave timing and speakers to it.
            if (!IsSet(Insight.Repair) || chart == null || flow == null || flow.Completed ||
                !ReferenceEquals(flow.CurrentFlowChart, chart) || node == null || node.NodeID <= 0 ||
                (!(node is TalkNode) && !(node is PlayerResponseNode)) ||
                string.IsNullOrEmpty(original) || original[0] != '*') return original;
            try
            {
                string table = AccessTools.PropertyGetter(typeof(Conversation), "StringTableName")?.Invoke(chart, null) as string;
                if (original != "*Missing string " + node.NodeID + "*" &&
                    original != "*String Table Not Loaded '" + table + "'*") return original;
                string folder = StringTableManager.CurrentLanguage?.Folder;
                if (string.IsNullOrEmpty(folder) || folder.Length > 12 ||
                    folder.Any(c => !char.IsLetter(c) && c != '-')) return original;
                var actor = GameState.PlayerCharacter?.GetComponent<CharacterStats>();
                if (actor == null) return original;
                return LocalEntry(Application.dataPath, folder, table, node.NodeID,
                    actor.Gender == Gender.Female) ?? original;
            }
            catch (Exception) { return original; }
        }

        internal static string LocalEntry(string root, string locale, string relative, int node, bool female)
        {
            if (string.IsNullOrEmpty(relative) || relative.Length > 208 || node <= 0 || string.IsNullOrEmpty(locale) ||
                locale.Any(c => !char.IsLetter(c) && c != '-')) return null;
            relative = relative.Replace('\\', '/');
            if (!relative.StartsWith("Text/Conversations/", StringComparison.OrdinalIgnoreCase) ||
                !relative.EndsWith(".stringtable", StringComparison.OrdinalIgnoreCase) ||
                relative.Split('/').Any(part => part.Length == 0 || part == "." || part == ".." ||
                    part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || part.Contains(":"))) return null;
            string replacement = null;
            foreach (string package in ShippedPackages)
            {
                string path = Path.Combine(root, package, "localized", locale, relative);
                var file = new FileInfo(path);
                if (!file.Exists) continue;
                if ((file.Attributes & FileAttributes.ReparsePoint) != 0 || file.Length > 1024 * 1024) return null;
                var document = new XmlDocument { XmlResolver = null };
                var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit,
                    XmlResolver = null, MaxCharactersInDocument = 1024 * 1024 };
                using (var stream = File.OpenRead(path))
                using (var reader = XmlReader.Create(stream, settings)) document.Load(reader);
                var table = document.DocumentElement;
                if (table?.Name != "StringTableFile" || !string.Equals(table["Name"]?.InnerText.Replace('\\', '/'),
                    relative.Substring(5, relative.Length - 5 - ".stringtable".Length), StringComparison.OrdinalIgnoreCase))
                    return null;
                var entries = table["Entries"];
                if (entries == null) return null;
                foreach (XmlNode entry in entries.ChildNodes)
                {
                    if (entry.Name != "Entry" || !int.TryParse(entry["ID"]?.InnerText, out var id) || id != node)
                        continue;
                    if (replacement != null) return null;
                    string line = female ? entry["FemaleText"]?.InnerText : null;
                    if (string.IsNullOrEmpty(line)) line = entry["DefaultText"]?.InnerText;
                    if (string.IsNullOrWhiteSpace(line) || line.Length > 4096) return null;
                    replacement = line;
                }
            }
            return replacement;
        }
    }
}
