using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Game;
using Game.GameData;
using HarmonyLib;
using OEIFormats.FlowCharts;
using OEIFormats.FlowCharts.Conversations;
using UnityConsole.Reforged.UI;
using UnityEngine;

namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class ExpandedBanterDialogue
    {
        [Flags]
        internal enum Insight { Show = 1, Skill = 2, Attribute = 4, Class = 8, Subclass = 16, Race = 32, Origin = 64, Repair = 128, Rest = 256, Reserve = 512, Effects = 1024, Culture = 2048, Deity = 4096, GenderCheck = 8192, Ancestry = 16384 }

        private sealed class Observation
        {
            internal int Id;
            internal string Description;
            internal bool Passed, Adjusted;
        }

        private static readonly Dictionary<int, Observation> Responses = new Dictionary<int, Observation>();
        private static readonly HashSet<int> Shown = new HashSet<int>();
        private static readonly List<KeyValuePair<MethodInfo, MethodInfo>> Observers = new List<KeyValuePair<MethodInfo, MethodInfo>>();
        private static readonly Guid Watcher = new Guid("b1a8e901-0000-0000-0000-000000000000");
        private static Player insightOwner;
        private static Guid insightSession;
        private static Insight switches;
        private static FlowChartPlayer currentPlayer;
        private static int currentNode;
        private static bool listObserved, rested;
        internal static bool InsightsAvailable { get; private set; }
        internal static bool RepairAvailable { get; private set; }
        internal static bool RestAvailable { get; private set; }
        private static bool CurrentSession => ExpandedBanter.MatchesSession(insightOwner, insightSession);
        internal static Insight State => switches != 0 && CurrentSession ? switches : 0;
        internal static bool IsSet(Insight flag) => (State & flag) != 0;
        private static bool AssistEnabled => (switches & (Insight.Skill | Insight.Attribute | Insight.Class |
            Insight.Subclass | Insight.Race | Insight.Origin | Insight.Culture | Insight.Deity | Insight.GenderCheck | Insight.Ancestry)) != 0 && CurrentSession;
        internal static bool ReadyAfterRest => rested && IsSet(Insight.Rest);
        internal static void ConsumeRestBoost() { rested = false; }
        private static void RestObserved() { rested = IsSet(Insight.Rest); }

        private static bool Watch(MethodInfo target, string callback, bool transform = false)
        {
            var hook = AccessTools.DeclaredMethod(typeof(ExpandedBanterDialogue), callback);
            if (target == null || hook == null) return false;
            try
            {
                if (transform) Patcher.Patch(target, transpiler: new HarmonyMethod(hook));
                else Patcher.Patch(target, postfix: new HarmonyMethod(hook));
                Observers.Add(new KeyValuePair<MethodInfo, MethodInfo>(target, hook));
                return true;
            }
            catch (Exception error)
            {
                Debug.LogWarning("Reforged dialogue option unavailable: " + callback + " " + error.GetType().Name);
                return false;
            }
        }

        private static void InstallInsights()
        {
            InsightsAvailable = Watch(AccessTools.DeclaredMethod(typeof(Conversation), "PassesConditionals",
                new[] { typeof(FlowChartNode), typeof(FlowChartPlayer), typeof(bool) }), nameof(SawEvaluation)) &&
                Watch(AccessTools.DeclaredMethod(typeof(Conversation), "GetResponseNodes",
                new[] { typeof(FlowChartPlayer), typeof(bool) }), nameof(SawList));
            RestAvailable = Watch(AccessTools.DeclaredMethod(typeof(Resting), "TriggerOnResting",
                new[] { typeof(bool), typeof(bool) }), nameof(RestObserved));
            var target = typeof(Conversation).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .SingleOrDefault(m => m.Name == "GetNodeText" && m.GetParameters().Length == 4);
            RepairAvailable = Watch(target, nameof(InsertTextRepair), true);
        }

        private static void RemoveInsights()
        {
            foreach (var hook in Observers)
                try { Patcher.Unpatch(hook.Key, hook.Value); }
                catch (Exception error) { Debug.LogWarning("Reforged dialogue observer cleanup: " + error.GetType().Name); }
            Observers.Clear();
            InsightsAvailable = RepairAvailable = RestAvailable = false;
            SetInsights(0);
        }

        internal static void SetInsights(Insight selection)
        {
            if (selection == 0 || !CurrentSession || (selection & Insight.Show) == 0)
            {
                currentPlayer = null;
                Responses.Clear();
                Shown.Clear();
                listObserved = false;
            }
            if (!CurrentSession || (selection & Insight.Effects) == 0) ClearEffectRows();
            if (!CurrentSession || (selection & Insight.Rest) == 0) rested = false;
            insightOwner = selection == 0 ? null : GameState.PlayerCharacter;
            insightSession = insightOwner == null ? Guid.Empty : insightOwner.SessionID;
            switches = selection;
        }

        private static bool CanPass(ConditionalCall condition)
        {
            if (condition == null || condition.Not || condition.Operator != OEIFormats.FlowCharts.LogicalOperator.And ||
                condition.Data?.Parameters == null) return false;
            var args = condition.Data.Parameters;
            if (args.Count < 2 || !Guid.TryParse(args[0], out var actor) || actor != Watcher) return false;
            bool threshold = args.Count >= 5 && (args[2] == "GreaterThan" || args[2] == "GreaterThanOrEqualTo") &&
                int.TryParse(args[3], NumberStyles.None, CultureInfo.InvariantCulture, out var value) && value > 0;
            if (args.Count == 2 && CommunityPolicy.PositiveIdentity(condition.Data.FullName, args[1]))
            {
                if (condition.Data.FullName == "Boolean IsGender(Guid, Gender)") return IsSet(Insight.GenderCheck);
                return IsSet(Insight.Ancestry) && Enum.IsDefined(typeof(Subrace), args[1]);
            }
            if (condition.Data.FullName == "Boolean IsAttributeScoreValue(Guid, AttributeType, Operator, Int32, Boolean)")
                return IsSet(Insight.Attribute) && threshold && args.Count == 5 &&
                    Enum.TryParse(args[1], out AttributeType attribute) && Enum.IsDefined(typeof(AttributeType), attribute) &&
                    attribute != AttributeType.Count && bool.TryParse(args[4], out _);
            if (!Guid.TryParse(args[1], out var id) || id == Guid.Empty) return false;
            if (condition.Data.FullName == "Boolean IsSkillValue(Guid, Guid, Operator, Int32, Boolean, Boolean)")
                return IsSet(Insight.Skill) && threshold && args.Count == 6 &&
                    bool.TryParse(args[4], out _) && bool.TryParse(args[5], out _) &&
                    ResourceManager.GetGameDataObject<SkillGameData>(id)?.ID == id;
            if (args.Count != 2) return false;
            switch (condition.Data.FullName)
            {
                case "Boolean HasClass(Guid, Guid)":
                    return IsSet(Insight.Class) && ResourceManager.GetGameDataObject<CharacterClassGameData>(id)?.ID == id;
                case "Boolean HasSubClass(Guid, Guid)":
                    return IsSet(Insight.Subclass) && ResourceManager.GetGameDataObject<CharacterSubClassGameData>(id)?.ID == id;
                case "Boolean IsRace(Guid, Guid)":
                    return IsSet(Insight.Race) && ResourceManager.GetGameDataObject<RaceGameData>(id)?.ID == id;
                case "Boolean IsCulture(Guid, Guid)":
                    return IsSet(Insight.Culture) && ResourceManager.GetGameDataObject<CultureGameData>(id)?.ID == id;
                case "Boolean IsDeity(Guid, Guid)":
                    return IsSet(Insight.Deity) && ResourceManager.GetGameDataObject<DeityGameData>(id)?.ID == id;
                case "Boolean IsBackground(Guid, Guid)":
                    return IsSet(Insight.Origin) && ResourceManager.GetGameDataObject<BackgroundGameData>(id)?.ID == id;
                default: return false;
            }
        }

        private static bool IsObservedPlayer(FlowChartPlayer flow, Conversation chart)
        {
            if (!IsSet(Insight.Show) || flow == null || flow.Completed ||
                flow.FlowChartDisplayMode != FlowChartPlayer.DisplayMode.Conversation ||
                !ReferenceEquals(flow.CurrentFlowChart, chart)) return false;
            if (!ReferenceEquals(flow, currentPlayer) || currentNode != flow.CurrentNodeID)
            {
                currentPlayer = flow;
                currentNode = flow.CurrentNodeID;
                Responses.Clear();
                Shown.Clear();
                listObserved = false;
            }
            return true;
        }

        private static void SawEvaluation(Conversation __instance, FlowChartNode __0, FlowChartPlayer __1, bool __result)
        {
            if (!(__0 is PlayerResponseNode) || !IsObservedPlayer(__1, __instance) ||
                __0.Conditionals?.Components == null || __0.Conditionals.Components.Count == 0 || Responses.Count >= 80) return;
            // Observe the game's own verdict. Never invoke scripts to predict an outcome.
            try
            {
                var observation = new Observation { Id = __0.NodeID, Passed = __result };
                var expression = __0.Conditionals;
                string unknown = OverlayLocalization.Text("insight.mixed", "Authored condition");
                if (expression.Components.Count != 1 || !IsFlatAnd(expression) ||
                    !(expression.Components[0] is ConditionalCall call) || call.Not || call.Data?.Parameters == null)
                    observation.Description = unknown;
                else
                {
                    observation.Description = DescribeCheck(call) ?? unknown;
                    observation.Adjusted = (AssistEnabled && CanPass(call)) ||
                        (Enabled && TryLowerThreshold(call, out _, out _));
                }
                Responses[__0.NodeID] = observation;
            }
            catch (Exception) { Responses.Remove(__0.NodeID); }
        }

        private static string DescribeCheck(ConditionalCall call)
        {
            var args = call.Data.Parameters;
            if (args.Count < 2 || !Guid.TryParse(args[0], out Guid who) || who != Watcher) return null;
            string comparison = args.Count >= 4 ? (args[2] == "GreaterThan" ? " > " :
                args[2] == "GreaterThanOrEqualTo" ? " ≥ " : null) : null;
            if (args.Count == 2 && CommunityPolicy.PositiveIdentity(call.Data.FullName, args[1])) return args[1];
            if (call.Data.FullName == "Boolean IsAttributeScoreValue(Guid, AttributeType, Operator, Int32, Boolean)")
                return comparison == null ? null : args[1] + comparison + args[3];
            if (!Guid.TryParse(args[1], out var id) || id == Guid.Empty) return null;
            switch (call.Data.FullName)
            {
                case "Boolean IsSkillValue(Guid, Guid, Operator, Int32, Boolean, Boolean)":
                    return comparison == null ? null : ResourceManager.GetGameDataObject<SkillGameData>(id)?.GetDisplayName() + comparison + args[3];
                case "Boolean HasClass(Guid, Guid)": return ResourceManager.GetGameDataObject<CharacterClassGameData>(id)?.GetDisplayName();
                case "Boolean HasSubClass(Guid, Guid)": return ResourceManager.GetGameDataObject<CharacterSubClassGameData>(id)?.GetDisplayName();
                case "Boolean IsRace(Guid, Guid)": return ResourceManager.GetGameDataObject<RaceGameData>(id)?.GetDisplayName();
                case "Boolean IsCulture(Guid, Guid)": return ResourceManager.GetGameDataObject<CultureGameData>(id)?.GetDisplayName();
                case "Boolean IsDeity(Guid, Guid)": return ResourceManager.GetGameDataObject<DeityGameData>(id)?.GetDisplayName();
                case "Boolean IsBackground(Guid, Guid)": return ResourceManager.GetGameDataObject<BackgroundGameData>(id)?.GetDisplayName();
                default: return null;
            }
        }

        private static void SawList(Conversation __instance, FlowChartPlayer __0, List<PlayerResponseNode> __result)
        {
            if (__result == null || !IsObservedPlayer(__0, __instance)) return;
            Shown.Clear();
            foreach (var result in __result)
                if (result != null) Shown.Add(result.NodeID);
            listObserved = true;
        }

        internal static IEnumerable<string> ObservedResponses()
        {
            if (!IsSet(Insight.Show) || !listObserved) yield break;
            foreach (var entry in Responses.Values.OrderBy(item => item.Id))
            {
                string state = !Shown.Contains(entry.Id) ? OverlayLocalization.Text("insight.hidden", "Not listed") :
                    entry.Passed ? OverlayLocalization.Text("insight.pass", "Available") :
                    OverlayLocalization.Text("insight.fail", "Disabled");
                yield return "#" + entry.Id + " · " + state + " · " + entry.Description +
                    (entry.Adjusted ? " · " + OverlayLocalization.Text("insight.adjust", "Adjusted") : string.Empty);
            }
        }
    }
}
