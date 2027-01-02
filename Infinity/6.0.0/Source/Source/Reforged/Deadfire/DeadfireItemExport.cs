using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using Game;
using Game.GameData;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Onyx;
using UnityEngine;

namespace UnityConsole.Reforged.Deadfire
{
    internal static class DeadfireItemExport
    {
        internal sealed class Preview
        {
            internal ItemGameData Item;
            internal string RelativePath;
            internal JObject Definition;
        }

        internal sealed class Exported
        {
            internal string RelativePath;
            internal string SHA256;
        }

        internal static bool TryPreview(Guid id, out Preview preview, out string error)
        {
            preview = null;
            if (!GameState.IsMainThread || GameState.InCombat || DeadfireParty.ReadState() != DeadfirePartyState.Ready)
                return Refuse("Load a game outside combat to export an item template.", out error);
            ItemGameData item = id == Guid.Empty ? null : ResourceManager.GetGameDataObject<ItemGameData>(id);
            if (item == null || item.ItemComponent == null)
                return Refuse("The selected item template is unavailable.", out error);

            string relativePath = Path.Combine("override", "UnityConsoleReforged", "Item-" + id.ToString("D") + ".gamedatabundle");
            try
            {
                string target = GetTarget(relativePath, false);
                if (File.Exists(target) || Directory.Exists(target))
                    return Refuse("An export already exists for this template. Move or remove that file before exporting again.", out error);
                JObject definition = FindAuthoredDefinition(item);
                if (definition == null)
                    return Refuse("Reforged could not identify a unique shipped definition for this item.", out error);
                preview = new Preview { Item = item, RelativePath = relativePath, Definition = definition };
                error = null;
                return true;
            }
            catch (Exception exception) when (ExpectedFileError(exception))
            {
                return Refuse("Reforged could not read the shipped item data or access the override folder.", out error);
            }
        }

        internal static bool TryExport(Preview preview, out Exported exported, out string error)
        {
            exported = null;
            if (preview == null)
                return Refuse("Preview the export first.", out error);
            if (!TryPreview(preview.Item.ID, out Preview current, out error))
                return false;
            if (!ReferenceEquals(preview.Item, current.Item) || !string.Equals(preview.RelativePath, current.RelativePath, StringComparison.Ordinal) ||
                !JToken.DeepEquals(preview.Definition, current.Definition))
                return Refuse("The selected template changed. Preview the export again.", out error);

            string pending = null;
            try
            {
                string target = GetTarget(current.RelativePath, true);
                string staging = Path.Combine(Path.GetDirectoryName(target),
                    ".reforged-export-" + Guid.NewGuid().ToString("N") + ".pending");
                using (FileStream stream = File.Open(staging, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    pending = staging;
                    using (var text = new StreamWriter(stream))
                    using (var json = new JsonTextWriter(text) { Formatting = Formatting.Indented })
                        new JObject(new JProperty("GameDataObjects", new JArray(current.Definition))).WriteTo(json);
                }
                GameDataBundle readback = GameDataBundle.LoadJson(pending);
                if (readback?.DataObjects == null || readback.DataObjects.Count != 1 ||
                    !(readback.DataObjects[0] is ItemGameData saved) || saved.ID != current.Item.ID ||
                    !string.Equals(saved.DebugName, current.Item.DebugName, StringComparison.Ordinal))
                    return Refuse("Deadfire could not read back the staged item bundle. No override was installed.", out error);
                saved.AssignComponentLinks();
                if (saved.ItemComponent == null)
                    return Refuse("Deadfire could not link the exported item components. No override was installed.", out error);
                string digest = GetHash(pending);
                File.Move(pending, target);
                pending = null;
                exported = new Exported { RelativePath = current.RelativePath, SHA256 = digest };
                error = null;
                return true;
            }
            catch (Exception exception) when (ExpectedFileError(exception))
            {
                Debug.LogWarning("Reforged could not export the item template: " + exception.GetType().Name);
                return Refuse("Deadfire could not write the item bundle. Verify that the game's override folder is writable.", out error);
            }
            finally
            {
                if (pending != null)
                {
                    try { File.Delete(pending); }
                    catch (Exception exception) when (ExpectedFileError(exception))
                    {
                        Debug.LogWarning("Reforged could not remove the incomplete item export: " + exception.GetType().Name);
                    }
                }
            }
        }

        private static JObject FindAuthoredDefinition(ItemGameData item)
        {
            // Onyx stores references as GUIDs in authored bundles. Serializing the live graph would follow resolved cycles.
            JObject match = null;
            foreach (string path in ShippedItemBundles())
            {
                if (!File.Exists(path))
                    continue;
                using (var text = File.OpenText(path))
                using (var json = new JsonTextReader(text) { DateParseHandling = DateParseHandling.None })
                {
                    while (json.Read() && (json.TokenType != JsonToken.PropertyName || !Equals(json.Value, "GameDataObjects"))) { }
                    if (!json.Read() || json.TokenType != JsonToken.StartArray)
                        throw new JsonReaderException("The shipped item bundle has no game-data array.");
                    while (json.Read() && json.TokenType != JsonToken.EndArray)
                    {
                        JObject record = JObject.Load(json);
                        if (!Guid.TryParse((string)record["ID"], out Guid id) || id != item.ID)
                            continue;
                        if (match != null || !string.Equals((string)record["DebugName"], item.DebugName, StringComparison.Ordinal) ||
                            !(record["Components"] is JArray))
                            return null;
                        match = record;
                    }
                }
            }
            return match;
        }

        private static IEnumerable<string> ShippedItemBundles()
        {
            string data = Application.dataPath;
            yield return Path.Combine(data, "exported", "design", "gamedata", "items.gamedatabundle");
            foreach (string directory in Directory.EnumerateDirectories(data, "lax?_exported", SearchOption.TopDirectoryOnly))
            {
                string name = Path.GetFileName(directory);
                if (name.Length == 13 && name.StartsWith("lax", StringComparison.Ordinal) && name.EndsWith("_exported", StringComparison.Ordinal) &&
                    char.IsLetterOrDigit(name[3]) && (File.GetAttributes(directory) & FileAttributes.ReparsePoint) == 0)
                    yield return Path.Combine(directory, "design", "gamedata", name.Substring(0, 4) + "_items.gamedatabundle");
            }
        }

        internal static bool TryRemove(Exported exported, out string error)
        {
            if (exported == null)
                return Refuse("There is no item export to remove.", out error);
            try
            {
                string path = GetTarget(exported.RelativePath, false);
                if (!File.Exists(path) || (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0 ||
                    !string.Equals(GetHash(path), exported.SHA256, StringComparison.Ordinal))
                    return Refuse("The exported file was moved or changed. Reforged kept the current file.", out error);
                File.Delete(path);
                error = null;
                return true;
            }
            catch (Exception exception) when (ExpectedFileError(exception))
            {
                return Refuse("Reforged could not remove the exported file.", out error);
            }
        }

        private static string GetTarget(string path, bool createDirectory)
        {
            string data = Path.GetFullPath(Application.dataPath);
            string folder = Path.GetFullPath(Path.Combine(data, Path.GetDirectoryName(path)));
            string expected = Path.Combine(data, "override", "UnityConsoleReforged");
            if (!string.Equals(folder, expected, StringComparison.OrdinalIgnoreCase))
                throw new IOException("The requested file is outside the item export folder.");
            for (var entry = new DirectoryInfo(folder); entry != null; entry = entry.Parent)
            {
                if (entry.Exists && (entry.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("The item export folder traverses a redirected directory.");
            }
            if (createDirectory)
                Directory.CreateDirectory(folder);
            return Path.Combine(folder, Path.GetFileName(path));
        }

        private static string GetHash(string path)
        {
            using (FileStream stream = File.OpenRead(path))
            using (SHA256 sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", string.Empty);
        }

        private static bool ExpectedFileError(Exception exception) => exception is IOException ||
            exception is UnauthorizedAccessException || exception is ArgumentException || exception is NotSupportedException ||
            exception is GameDataBundleLoadException || exception is JsonException;

        private static bool Refuse(string message, out string error)
        {
            error = message;
            return false;
        }
    }
}
