using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Game;
using Game.GameData;
using Game.UI;
using OEIFormats.FlowCharts;
using OEIFormats.FlowCharts.Conversations;
using UnityConsole.Reforged.UI;
using UnityEngine;

namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class ExpandedBanterDialogue
    {
        // Native response controls already hold the exact node and zero-based printed
        // index. Do not traverse links, query eligibility again or render native text.
        private static UIConversationResponse[] effectRows;
        private static readonly FieldInfo ResponseButton = typeof(UIConversationResponse).GetField(
            "m_imageButton", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        private static bool VisibleReply(UIConversationResponse row)
        {
            if (!row || !row.gameObject.activeInHierarchy || row.Index < 0 || !(row.Node is PlayerResponseNode))
                return false;
            // Some native layouts omit MaxAnchor. Use the button the game binds to
            // this response's label. An existing, hidden anchor still hides its row.
            if (row.MaxAnchor) return row.MaxAnchor.gameObject.activeInHierarchy;
            var button = ResponseButton?.GetValue(row) as Component;
            return button && button.gameObject.activeInHierarchy;
        }
        private static float nextRowLookup;
        private static void ClearEffectRows() { effectRows = null; nextRowLookup = 0; }

        internal static IReadOnlyList<string> VisibleEffects()
        {
            if (!IsSet(Insight.Effects) || GameState.IsLoading || GameState.IsInSceneTransition ||
                ConversationManager.Instance?.IsConversationOrSIRunning() != true || ScriptedInteraction.ActiveInteraction != null)
            {
                ClearEffectRows();
                return Array.Empty<string>();
            }
            try
            {
                if (effectRows == null || Time.realtimeSinceStartup >= nextRowLookup)
                {
                    effectRows = UnityEngine.Object.FindObjectsOfType<UIConversationResponse>();
                    nextRowLookup = Time.realtimeSinceStartup + 0.5f;
                }
                var rows = new List<string>();
                foreach (var group in effectRows.Where(VisibleReply)
                    .GroupBy(row => row.Index).OrderBy(group => group.Key))
                {
                    var response = group.Count() == 1 ? (PlayerResponseNode)group.First().Node : null;
                    rows.Add((group.Key + 1).ToString(CultureInfo.InvariantCulture) + ". " + PreviewEffects(response));
                }
                return rows;
            }
            catch (Exception) { ClearEffectRows(); return new[] { UnknownEffect() }; }
        }

        private static string UnknownEffect() => OverlayLocalization.Text("effects.unknown", "Unknown effect");

        internal static string PreviewEffects(PlayerResponseNode node)
        {
            if (node == null) return UnknownEffect();
            var parts = new List<string>();
            bool unknown = (node.OnUpdateScripts?.Count ?? 0) != 0;
            foreach (var list in new[] { node.OnEnterScripts, node.OnExitScripts })
            {
                if (list == null) continue;
                foreach (ScriptCall call in list)
                {
                    string result;
                    try { result = DirectEffect(call); }
                    catch (Exception) { result = null; }
                    if (string.IsNullOrWhiteSpace(result)) unknown = true;
                    else parts.Add(result);
                }
            }
            if (unknown || parts.Count == 0) parts.Add(UnknownEffect());
            return string.Join(" · ", parts.ToArray());
        }

        private static bool Ident(string text, out Guid id) =>
            Guid.TryParseExact(text, "D", out id) && id != Guid.Empty;

        private static ChangeStrengthGameData Strength(string text)
        {
            if (!Ident(text, out var id)) return null;
            var value = ResourceManager.GetGameDataObject<ChangeStrengthGameData>(id);
            return value?.ID == id ? value : null;
        }

        private static string Signed(string axis, int value)
        {
            if (value < 0 || (axis != "Positive" && axis != "Negative")) return null;
            return (axis == "Positive" ? "+" : "−") + value.ToString(CultureInfo.InvariantCulture);
        }

        private static string Participant(Guid id)
        {
            if (id == Watcher) return OverlayLocalization.Text("effects.watcher", "Watcher");
            var actor = CompanionManager.GetCompanionData(id);
            return actor?.CompanionGuid == id && !string.IsNullOrWhiteSpace(actor.ScriptName) ? actor.ScriptName : null;
        }

        // Whitelist exact authored signatures. Never invoke a ScriptCall, its
        // conditional expression, or a companion topic's EvaluateConditional.
        private static string DirectEffect(ScriptCall call)
        {
            if (call?.Data?.Parameters == null || !string.IsNullOrEmpty(call.Data.UnrealCall) ||
                call.Conditional?.Components == null || call.Conditional.Components.Count != 0) return null;
            var args = call.Data.Parameters;
            if (args.Count < 2 || !Ident(args[0], out var source)) return null;
            ChangeStrengthGameData power;
            string delta;
            switch (call.Data.FullName)
            {
                case "Void DispositionAddPoints(Guid, Guid)":
                    if (args.Count != 2 || (power = Strength(args[1])) == null) return null;
                    var trait = ResourceManager.GetGameDataObject<DispositionGameData>(source);
                    delta = Signed("Positive", power.DispositionValue);
                    return trait?.ID == source && delta != null ? trait.GetDisplayName() + " " + delta : null;
                case "Void ReputationAddPoints(Guid, Axis, Guid)":
                    if (args.Count != 3 || (power = Strength(args[2])) == null) return null;
                    var faction = ResourceManager.GetGameDataObject<FactionGameData>(source);
                    delta = Signed(args[1], power.ReputationValue);
                    return faction?.ID == source && delta != null ? faction.GetDisplayName() + " " + delta : null;
                case "Void CompanionAddRelationship(Guid, Guid, Axis, Guid, Boolean)":
                    if (args.Count != 5 || source == Watcher || !Ident(args[1], out var target) || source == target ||
                        (power = Strength(args[3])) == null || !bool.TryParse(args[4], out bool partyOnly)) return null;
                    string from = Participant(source), to = Participant(target);
                    delta = Signed(args[2], power.RelationshipValue);
                    if (from == null || to == null || delta == null) return null;
                    return from + " → " + to + " " + delta + (partyOnly ?
                        " " + OverlayLocalization.Text("effects.present", "(both in active party)") : "");
                case "Void TriggerTopic(Guid, Guid, Guid, Boolean)":
                    if (args.Count != 4 || !Ident(args[1], out var topicId) || (power = Strength(args[2])) == null ||
                        !bool.TryParse(args[3], out _)) return null;
                    var topic = ResourceManager.GetGameDataObject<TopicGameData>(topicId);
                    string speaker = Participant(source);
                    if (topic?.ID != topicId || speaker == null) return null;
                    var parts = new List<string> { topic.GetDisplayName() };
                    var party = PartyManager.Instance;
                    if (party == null) return null;
                    foreach (var actor in CustomGameDataLookup.GetAllCompanions())
                    {
                        if (actor == null || actor.CompanionGuid == source || actor.Topics == null ||
                            !party.IsCompanionActiveInPartyOrPresent(actor.CompanionGuid)) continue;
                        foreach (var item in actor.Topics)
                        {
                            if (item == null || item.TopicID != topicId) continue;
                            string who = Participant(actor.CompanionGuid);
                            if (who == null) continue;
                            // See PartyManager.CalculateRelationshipChange. A conditional
                            // attitude cannot be proven by inspecting topic metadata.
                            delta = null;
                            if (item.Conditional?.Components?.Count == 0)
                            {
                                var weight = item.Weight;
                                if (item.WeightID == Guid.Empty || weight?.ID == item.WeightID)
                                    delta = Signed(item.Axis.ToString(), checked(power.RelationshipValue * topic.Value *
                                        (item.WeightID == Guid.Empty ? 1 : weight.Value)));
                            }
                            parts.Add(who + " → " + speaker + " " + (delta ?? UnknownEffect()));
                        }
                    }
                    if (parts.Count == 1) parts.Add(UnknownEffect());
                    return string.Join(" · ", parts.ToArray());
                default: return null;
            }
        }
    }
}
