using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Game;
using Game.GameData;
using DataObject = Onyx.DataObject;
using UnityConsole.Reforged.UI;

namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class DeadfireCharacter
    {
        private static readonly UTF8Encoding BuildEncoding = new UTF8Encoding(false, true);

        // v2 adds a typed class path and learnable ability references. A path
        // change uses native retraining first. Allocation edits and individual
        // grants remain separate previews with their own live preconditions.
        private sealed class Allocation
        {
            internal string Context, Path;
            internal Guid[] Abilities;
            internal int[] Attributes;
            internal SkillGameData[] Skills;
            internal int[] Ranks;

            internal string Content() => Context + Path + "\n" + string.Join(",", Attributes.Select(Number)) + "\n" +
                string.Join("\n", Skills.Select((skill, i) => skill.ID.ToString("N") + "=" + Number(Ranks[i]))) +
                "\nlearn/" + string.Join(",", Abilities.Select(id => id.ToString("N")));

            internal string Overview() => string.Join("  ", Attributes.Select((value, i) =>
                ((AttributeType)i).ToString() + " " + Number(value))) + "\n" +
                string.Join("  ", Skills.Select((skill, i) => skill.GetDisplayName() + " " + Number(Ranks[i])));

            internal int Pool(bool active) => Skills.Select((skill, i) => skill.ActiveSkill == active ? Ranks[i] : 0).Sum();

            internal string Difference(Allocation target)
            {
                var diff = new List<string>();
                for (int i = 0; i < Attributes.Length; i++)
                    if (Attributes[i] != target.Attributes[i])
                        diff.Add((AttributeType)i + " " + Number(Attributes[i]) + " → " + Number(target.Attributes[i]));
                for (int i = 0; i < Skills.Length; i++)
                    if (Ranks[i] != target.Ranks[i])
                        diff.Add(Skills[i].GetDisplayName() + " " + Number(Ranks[i]) + " → " + Number(target.Ranks[i]));
                return string.Join("\n", diff);
            }

            internal void Apply(CharacterStatsMutable stats)
            {
                for (int i = 0; i < Attributes.Length; i++)
                    if (stats.GetBaseAttribute((AttributeType)i) != Attributes[i])
                        stats.SetAttributeValue((AttributeType)i, Attributes[i]);
                var existing = stats.GetSkillData();
                for (int i = 0; i < Skills.Length; i++)
                    if ((existing.TryGetValue(Skills[i], out int old) ? old : 0) != Ranks[i])
                        stats.SetSkill(Skills[i], Ranks[i]);
                stats.ResetCachedStats();
                stats.GetComponent<Health>().ResetCachedStats();
            }
        }

        private static Allocation CaptureAllocation(CharacterStatsMutable stats)
        {
            var skills = new List<SkillGameData>();
            ResourceManager.GetGameDataObjects(skills);
            var known = skills.Where(skill => skill != null && skill.SkillComponent != null &&
                skill.ID != Guid.Empty && !string.IsNullOrWhiteSpace(skill.GetDisplayName())).OrderBy(skill => skill.ID).ToArray();
            if (known.Length == 0 || known.Length > 256 || known.GroupBy(skill => skill.ID).Any(group => group.Count() != 1))
                return null;
            var raw = stats.GetSkillData();
            if (raw == null || raw.Any(pair => pair.Value != 0 && !known.Contains(pair.Key))) return null;
            return new Allocation
            {
                Context = "UCR-DRAFT/2 " + ProductConfiguration.GetVersion() + " " + Number(stats.Level) + " " +
                    stats.CharacterRace + " " + stats.CharacterSubrace + " " + stats.Culture?.ID + " " +
                    stats.Background?.ID + " ",
                Path = ClassIdentity(stats),
                Abilities = BuildAbilities(stats),
                Attributes = Enumerable.Range(0, (int)AttributeType.Count).Select(index => stats.GetBaseAttribute((AttributeType)index)).ToArray(),
                Skills = known,
                Ranks = known.Select(skill => raw.TryGetValue(skill, out int value) ? value : 0).ToArray()
            };
        }

        private static IEnumerable<Guid> BuildCatalogue(IEnumerable<CharacterClassGameData> classes)
        {
            foreach (var key in classes)
            {
                var table = ProgressionTableManagerGameData.Instance?.GetClassProgressionTable(key);
                if (table == null) continue;
                foreach (var entry in table.GetAbilities())
                    if (entry?.AddAbility is GenericAbilityGameData data && data != null && data.ID != Guid.Empty &&
                        data.AbilityClass == key && !data.GrantedViaScript && !data.IsModal && !entry.HideFromUI() &&
                        entry.Prerequisites?.IsMutuallyExclusiveUpgrade != true &&
                        entry.ActivationObject != ProgressionActivationObject.AnimalCompanion &&
                        !(data.Attack is AttackSummonGameData summon && summon.SummonType == AISummonType.AnimalCompanion))
                        yield return data.ID;
            }
        }

        private static Guid[] BuildAbilities(CharacterStatsMutable stats)
        {
            if (stats.AbilityList == null) return Array.Empty<Guid>();
            var known = new HashSet<Guid>(BuildCatalogue(stats.GetClasses()));
            return stats.AbilityList.Abilities.Where(ability => ability != null && ability.GenericAbilityData != null &&
                    (ability.Source == AbilitySource.Progression || (InRuleSession() && LearnedSkills.Contains(ability))) &&
                    known.Contains(ability.GenericAbilityData.ID))
                .Select(ability => ability.GenericAbilityData.ID).Distinct().OrderBy(id => id).ToArray();
        }

        private static Guid[] ParseBuildAbilities(string line)
        {
            if (!line.StartsWith("learn/", StringComparison.Ordinal)) return null;
            if (line.Length == 6) return Array.Empty<Guid>();
            if (line.Length > 6 + 256 * 33) return null;
            var ids = new HashSet<Guid>();
            foreach (var token in line.Substring(6).Split(','))
                if (!Guid.TryParseExact(token, "N", out var id) || id == Guid.Empty || !ids.Add(id)) return null;
            return ids.OrderBy(id => id).ToArray();
        }

        // Use only an exact single-slot change. A second class cannot be changed
        // behind the player's back while they are editing the first.
        private static bool ValidateBuildPath(CharacterStatsMutable stats, Allocation draft, out string prefix, out bool replace) =>
            BuildPathReason(stats, draft, out prefix, out replace) == null;

        private static string BuildPathReason(CharacterStatsMutable stats, Allocation draft, out string prefix, out bool replace)
        {
            prefix = null;
            replace = false;
            var fields = draft.Path.Split('/');
            var rows = stats.GetAllClassLevelData().Where(entry => entry.Value.HasClass()).ToArray();
            if (rows.Length < 1 || rows.Length > 2 || fields.Length != rows.Length * 3) return MissingClass;
            var classes = new HashSet<CharacterClassGameData>();
            var none = GlobalReferencesGameData.Instance?.NoneSubclass;
            if (none == null) return MissingClass;
            CharacterClassGameData changed = null;
            CharacterSubClassGameData next = null;
            var unchanged = new HashSet<CharacterClassGameData>();
            int changedRank = 0;
            for (int i = 0; i < fields.Length; i += 3)
            {
                if (!Guid.TryParseExact(fields[i], "D", out var id) || id == Guid.Empty ||
                    !int.TryParse(fields[i + 2], NumberStyles.None, CultureInfo.InvariantCulture, out int level) || level <= 0)
                    return MissingClass;
                var key = ResourceManager.GetGameDataObject<CharacterClassGameData>(id);
                if (key == null || key.ID != id || !classes.Add(key)) return MissingClass;
                var sub = none;
                if (fields[i + 1].Length != 0)
                {
                    if (!Guid.TryParseExact(fields[i + 1], "D", out var subId)) return MissingClass;
                    if (subId != Guid.Empty && subId != none.ID)
                    {
                        sub = ResourceManager.GetGameDataObject<CharacterSubClassGameData>(subId);
                        if (sub == null || sub.ID != subId || sub.ForClass != key) return SubclassMismatch;
                    }
                }
                if (key.RequireSubclass && sub == none) return PartyText("reject.required", "This class requires a subclass.");
                if (rows.Any(row => row.Key == key && row.Value.ClassLevel == level &&
                    (row.Value.CharacterSubClass == sub || (sub == none && DataObject.IsNullOrEmpty(row.Value.CharacterSubClass)))))
                    unchanged.Add(key);
                else
                {
                    if (changed != null) return MissingClass;
                    changed = key;
                    next = sub;
                    changedRank = level;
                }
            }
            if (draft.Abilities.Length > 0 && draft.Abilities.Except(BuildCatalogue(classes)).Any())
                return PartyText("reject.learn", "An ability is missing or unavailable to these classes.");
            if (changed == null) return null;
            var source = rows.Single(row => !unchanged.Contains(row.Key));
            if (source.Value.ClassLevel != changedRank) return MissingClass;
            replace = source.Key != changed;
            string problem = ClassDraftReason(stats, changed, next, replace ? source.Key : null);
            if (problem != null) return problem;
            prefix = replace ? changed.ID.ToString("N") + "/" + source.Key.ID + "/" + next.ID + "/" :
                next == none ? "base/" + changed.ID + "/" : next.ID.ToString("N") + "/";
            return null;
        }

        private static bool LegalAllocation(Allocation draft, int level)
        {
            var rules = ProgressionTableManagerGameData.Instance;
            return draft != null && rules != null && level > 0 && draft.Abilities != null && draft.Abilities.Length <= 256 && draft.Attributes.All(number =>
                number >= rules.CharacterCreationAttributeMinimum && number <= rules.CharacterCreationAttributeMaximum) &&
                draft.Ranks.All(rank => rank >= 0 && rank <= Math.Min(level, 40));
        }

        private static string FileProblem => PartyText("reject.file", "The build is unreadable, linked, empty or too large.");
        private static string InvalidFormat => PartyText("reject.format", "Invalid build data. Export a new copy for this game version.");
        private static Choice RejectedBuild(string name, string reason) =>
            new Choice("× " + name, "refused/" + name, actor => false, restriction: reason);

        private static Allocation ReadAllocation(string path, Allocation baseline, int level, out string problem)
        {
            problem = FileProblem;
            var file = new FileInfo(path);
            if (!file.Exists || file.Length <= 0 || file.Length > 32768 || (file.Attributes & FileAttributes.ReparsePoint) != 0)
                return null;
            string[] lines;
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (stream.Length > 32768) return null;
                using (var reader = new StreamReader(stream, BuildEncoding, false))
                    lines = reader.ReadToEnd().Replace("\r\n", "\n").Split('\n');
            }
            return ParseBuildChecked(lines, baseline, level, out problem);
        }

        private static Allocation ParseBuildDocument(string[] lines, Allocation baseline, int level) =>
            ParseBuildChecked(lines, baseline, level, out _);

        private static Allocation ParseBuildChecked(string[] lines, Allocation baseline, int level, out string problem)
        {
            problem = InvalidFormat;
            bool legacy = lines.Length == baseline.Skills.Length + 2 &&
                lines[0] == baseline.Context.Replace("UCR-DRAFT/2 ", "UCR-DRAFT/1 ") + baseline.Path;
            if (!legacy && lines.Length != baseline.Skills.Length + 3) return null;
            if (!legacy && !lines[0].StartsWith(baseline.Context, StringComparison.Ordinal))
            {
                problem = PartyText("reject.origin", "Match the game version, level, race, ancestry, culture and background.");
                return null;
            }
            var draft = new Allocation { Context = baseline.Context, Skills = baseline.Skills,
                Path = legacy ? baseline.Path : lines[0].Substring(baseline.Context.Length),
                Abilities = legacy ? Array.Empty<Guid>() : ParseBuildAbilities(lines[lines.Length - 1]),
                Attributes = new int[baseline.Attributes.Length], Ranks = new int[baseline.Ranks.Length] };
            if (draft.Abilities == null || draft.Path.Length == 0 || draft.Path.Length > 170) return null;
            string[] attrs = lines[1].Split(',');
            if (attrs.Length != draft.Attributes.Length) return null;
            for (int i = 0; i < attrs.Length; i++)
                if (!int.TryParse(attrs[i], NumberStyles.None, CultureInfo.InvariantCulture, out draft.Attributes[i])) return null;
            for (int i = 0; i < draft.Skills.Length; i++)
            {
                string expected = draft.Skills[i].ID.ToString("N") + "=";
                if (!lines[i + 2].StartsWith(expected, StringComparison.Ordinal) ||
                    !int.TryParse(lines[i + 2].Substring(expected.Length), NumberStyles.None, CultureInfo.InvariantCulture,
                        out draft.Ranks[i])) return null;
            }
            if (!LegalAllocation(draft, level) || draft.Attributes.Sum() != baseline.Attributes.Sum() ||
                draft.Pool(true) != baseline.Pool(true) || draft.Pool(false) != baseline.Pool(false))
            {
                problem = PartyText("reject.budget", "Ranks exceed limits or attribute and skill totals do not match.");
                return null;
            }
            problem = null;
            return draft;
        }

        private static bool SaveAllocation(Allocation snapshot)
        {
            string dir = ToolkitProfile.Folder;
            if (string.IsNullOrWhiteSpace(dir)) return false;
            Directory.CreateDirectory(dir);
            if ((File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0) return false;
            string name = "Build-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture) + ".ucrbuild";
            string path = Path.Combine(dir, name);
            using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(stream, BuildEncoding))
                writer.Write(snapshot.Content());
            return File.ReadAllText(path, BuildEncoding) == snapshot.Content();
        }

        private static bool CommitAllocation(CharacterStatsMutable stats, Allocation before, Allocation draft)
        {
            if (CaptureAllocation(stats)?.Content() != before.Content()) return false;
            bool retained = false;
            try
            {
                draft.Apply(stats);
                var after = CaptureAllocation(stats);
                retained = after != null && after.Path == before.Path && after.Context == before.Context &&
                    after.Abilities.SequenceEqual(before.Abilities) && after.Skills.SequenceEqual(draft.Skills) &&
                    after.Attributes.SequenceEqual(draft.Attributes) && after.Ranks.SequenceEqual(draft.Ranks);
                return retained;
            }
            finally
            {
                if (!retained) before.Apply(stats);
            }
        }

        private static IReadOnlyList<Choice> AllocationChoices(CharacterStatsMutable stats)
        {
            var current = CaptureAllocation(stats);
            if (!LegalAllocation(current, stats.Level) || string.IsNullOrEmpty(ToolkitProfile.Folder))
                return Array.Empty<Choice>();
            string identity = current.Content();
            var choices = new List<Choice> { new Choice(PartyText("build.export", "Export current build"),
                "export/" + identity, actor => SaveAllocation(current), detail: stats.CharacterClassTitle + " · " +
                    PartyText("path.skills", "Class abilities") + " ×" + Number(current.Abilities.Length) + "\n" + current.Overview()) };
            IReadOnlyList<Choice> classes = null, subclasses = null, learn = null;
            try
            {
                string dir = ToolkitProfile.Folder;
                if (!Directory.Exists(dir)) return choices;
                if ((File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0)
                {
                    choices.Add(RejectedBuild("ReforgedProfiles", FileProblem));
                    return choices;
                }
                foreach (string path in Directory.EnumerateFiles(dir, "Build-*.ucrbuild").Take(128).OrderByDescending(name => name))
                {
                    var name = Path.GetFileNameWithoutExtension(path);
                    if (name.Length > 55 || name.Any(item => !char.IsLetterOrDigit(item) && item != '-' && item != '_'))
                        continue;
                    Allocation draft;
                    string reason;
                    try { draft = ReadAllocation(path, current, stats.Level, out reason); }
                    catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is DecoderFallbackException)
                    { choices.Add(RejectedBuild(name, FileProblem)); continue; }
                    if (draft == null) { choices.Add(RejectedBuild(name, reason ?? InvalidFormat)); continue; }
                    string source = name + "/" + identity + "/" + draft.Content();
                    reason = BuildPathReason(stats, draft, out var pathPrefix, out bool replace);
                    if (reason != null) { choices.Add(RejectedBuild(name, reason)); continue; }
                    if (pathPrefix != null)
                    {
                        if (!CanReplaceClass(stats)) { choices.Add(RejectedBuild(name, BuildUnavailable)); continue; }
                        int previous = choices.Count;
                        var options = replace ? classes ?? (classes = ClassChoices(stats)) :
                            subclasses ?? (subclasses = SubclassChoices(stats));
                        foreach (var option in options.Where(row => row.Identity.StartsWith(pathPrefix, StringComparison.Ordinal)))
                            choices.Add(new Choice(name + " · " + option.Name,
                                "path/" + source + "/" + option.Identity, option.Apply,
                                requiresRangerCheckpoint: option.RequiresRangerCheckpoint,
                                detail: PartyText("path.retrain", "Finish native retraining. Reopen this build to review ranks and learn available abilities one at a time.")));
                        if (choices.Count == previous)
                            choices.Add(RejectedBuild(name, PartyText("reject.pick", "Select a different, compatible class path with the arrows. Active abilities can block retraining.")));
                        continue;
                    }
                    int before = choices.Count;
                    if (draft.Abilities.Length > 0 && HasAbilities(stats))
                    {
                        if (learn == null) learn = LearnChoices(stats);
                        var wanted = new HashSet<string>(draft.Abilities.Select(id => id.ToString("N")));
                        foreach (var option in learn.Where(row => wanted.Contains(row.Identity)))
                            choices.Add(new Choice(name + " · " + option.Name, "learn/" + source + "/" + option.Identity,
                                option.Apply, detail: PartyText("path.learn", "Grant this eligible class ability separately. No progression points are spent. Existing grants stay intact.")));
                    }
                    string changes = current.Difference(draft);
                    if (changes.Length == 0)
                    {
                        if (choices.Count == before)
                            choices.Add(RejectedBuild(name, PartyText("reject.same", "Ranks match. No new eligible abilities.")));
                        continue;
                    }
                    choices.Add(new Choice(PartyText("build.import", "Import") + " " + name,
                        source, actor => CommitAllocation(actor, current, draft), detail: changes));
                }
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            { choices.Add(RejectedBuild("ReforgedProfiles", FileProblem)); }
            return choices;
        }
    }
}
