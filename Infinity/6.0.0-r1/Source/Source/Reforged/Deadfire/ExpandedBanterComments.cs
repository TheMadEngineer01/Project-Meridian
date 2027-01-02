using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Security.Cryptography;
using System.Text;
using Game;
using HarmonyLib;
using OEIFormats.FlowCharts;
using OEIFormats.FlowCharts.Conversations;
using UnityEngine;

namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class ExpandedBanterComments
    {
        private const string PatchOwner = "unityconsole.reforged.companioncomments";
        private static readonly Harmony Patcher = new Harmony(PatchOwner);
        private static readonly MethodInfo EnterBank = AccessTools.DeclaredMethod(typeof(FlowChart),
            "GetNextNodeInBankNode", new[] { typeof(BankNode), typeof(FlowChartPlayer) });
        private static readonly MethodInfo ContinueBank = AccessTools.DeclaredMethod(typeof(FlowChart),
            nameof(FlowChart.GetNextNode), new[] { typeof(FlowChartPlayer) });
        private static readonly MethodInfo GetBankMode = AccessTools.PropertyGetter(typeof(BankNode), nameof(BankNode.BankNodePlayType));
        private static Player sessionPlayer;
        private static Guid sessionId;

        internal static bool Available { get; private set; }
        internal static bool Enabled => ExpandedBanter.MatchesSession(sessionPlayer, sessionId);

        internal static void Install()
        {
            if (Available)
                return;
            try
            {
                Patcher.Patch(EnterBank, transpiler: new HarmonyMethod(typeof(ExpandedBanterComments), nameof(PatchEntry)));
                Patcher.Patch(ContinueBank, transpiler: new HarmonyMethod(typeof(ExpandedBanterComments), nameof(PatchContinuation)));
                Available = true;
            }
            catch (Exception failure)
            {
                Shutdown();
                Debug.LogWarning("Reforged companion comments hooks unavailable. " + failure.GetType().Name);
            }
        }

        internal static void Shutdown()
        {
            Available = false;
            SetEnabled(false);
            foreach (MethodInfo target in new[] { EnterBank, ContinueBank })
            {
                if (target == null)
                    continue;
                try
                {
                    Patcher.Unpatch(target, HarmonyPatchType.Transpiler, PatchOwner);
                }
                catch (Exception failure)
                {
                    Debug.LogWarning("Reforged could not remove an inactive companion comments hook. " + failure.GetType().Name);
                }
            }
        }

        internal static void SetEnabled(bool value)
        {
            sessionPlayer = value && Available ? GameState.PlayerCharacter : null;
            sessionId = sessionPlayer == null ? Guid.Empty : sessionPlayer.SessionID;
        }

        private static IEnumerable<CodeInstruction> PatchEntry(IEnumerable<CodeInstruction> instructions) =>
            Redirect(instructions, 2, OpCodes.Ldarg_2);

        private static IEnumerable<CodeInstruction> PatchContinuation(IEnumerable<CodeInstruction> instructions) =>
            Redirect(instructions, 1, OpCodes.Ldarg_1);

        private static IEnumerable<CodeInstruction> Redirect(IEnumerable<CodeInstruction> source, int expectedCalls, OpCode loadPlayer)
        {
            var instructions = source.ToList();
            if (instructions.Count(instruction => instruction.Calls(GetBankMode)) != expectedCalls)
                throw new InvalidOperationException("The native companion-comment bank selector changed.");

            foreach (CodeInstruction instruction in instructions)
            {
                if (!instruction.Calls(GetBankMode))
                {
                    yield return instruction;
                    continue;
                }

                var chart = new CodeInstruction(OpCodes.Ldarg_0);
                chart.labels.AddRange(instruction.labels);
                chart.blocks.AddRange(instruction.blocks);
                yield return chart;
                yield return new CodeInstruction(loadPlayer);
                yield return new CodeInstruction(OpCodes.Call,
                    AccessTools.Method(typeof(ExpandedBanterComments), nameof(EffectiveMode)));
            }
        }

        private static BankNodePlayType EffectiveMode(BankNode bank, FlowChart chart, FlowChartPlayer player)
        {
            var original = bank.BankNodePlayType;
            if (!Enabled || !(chart is Conversation conversation) || player == null || player.Completed ||
                !ReferenceEquals(player.CurrentFlowChart, chart) ||
                (player.FlowChartDisplayMode != FlowChartPlayer.DisplayMode.Conversation &&
                    player.FlowChartDisplayMode != FlowChartPlayer.DisplayMode.BarkString) ||
                !AuditedBanks.TryGetValue(conversation.ID, out var banks) ||
                !banks.TryGetValue(bank.NodeID, out string fingerprint) ||
                bank.ChildNodeIDs == null || bank.ChildNodeIDs.Contains(player.StartNodeID))
                return original;

            return MatchesAuditedShape(bank, chart, fingerprint) ? BankNodePlayType.PlayAll : original;
        }

        internal static bool PresentReserve(Guid id)
        {
            var party = PartyManager.Instance;
            if (id == Guid.Empty || party == null || party.HasPushedParty ||
                party.GetPartyMemberStatus(id) != Game.GameData.PartyMemberStatus.InactiveAvailable) return false;
            var member = party.GetPartyMemberData(id);
            var actor = InstanceID.GetObjectByID(id);
            if (member == null || member.PartyMemberReferenceGuid != id || (!member.IsCompanion && !member.IsSidekick) ||
                actor == null || InstanceID.GetObjectID(actor) != id || !actor.activeInHierarchy ||
                CompanionManager.GetCompanionData(id)?.CompanionGuid != id ||
                !party.IsCompanionActiveInPartyOrPresent(id)) return false;
            var health = actor.GetComponent<Health>();
            return health != null && !health.IsDeadOrUnconscious && health.CurrentHealth > 0 &&
                actor.GetComponent<Faction>()?.IsHostileToPlayer() == false;
        }

        // Retain every other predicate and native persistence. Only an authored,
        // script-free child can substitute the game's physical presence test.
        internal static ConditionalExpression ReserveExpression(ConditionalExpression expression, FlowChart chart,
            TalkNode child, FlowChartPlayer flow)
        {
            if (!Available || expression?.Components == null || !(chart is Conversation conversation) ||
                flow == null || flow.Completed || !ReferenceEquals(flow.CurrentFlowChart, chart) ||
                (flow.FlowChartDisplayMode != FlowChartPlayer.DisplayMode.Conversation &&
                 flow.FlowChartDisplayMode != FlowChartPlayer.DisplayMode.BarkString) ||
                !AuditedBanks.TryGetValue(conversation.ID, out var banks) ||
                !banks.TryGetValue(child.ContainerNodeID, out var signature) ||
                !(chart.GetNode(child.ContainerNodeID) is BankNode bank) || bank.ChildNodeIDs == null ||
                !bank.ChildNodeIDs.Contains(child.NodeID) || bank.ChildNodeIDs.Contains(flow.StartNodeID)) return expression;
            int index = -1;
            Guid actor = Guid.Empty;
            for (int i = 0; i < expression.Components.Count; i++)
            {
                if (!(expression.Components[i] is ConditionalCall call) || call.Operator != LogicalOperator.And)
                    return expression;
                if (call.Data?.FullName != "Boolean IsCompanionActiveInParty(Guid)") continue;
                if (index != -1 || call.Not || call.Data.Parameters?.Count != 1 ||
                    !Guid.TryParse(call.Data.Parameters[0], out actor) || actor == Guid.Empty) return expression;
                index = i;
            }
            // SpeakerID identifies a voice record. CompanionGuid identifies the
            // actor that the party manager knows. Never use one as the other.
            if (index < 0 || expression.Operator != LogicalOperator.And || !PresentReserve(actor) ||
                CompanionManager.GetCompanionData(actor)?.SpeakerID != child.SpeakerGuid ||
                !MatchesAuditedShape(bank, chart, signature)) return expression;
            var items = new List<ExpressionComponent>(expression.Components);
            items[index] = new ConditionalCall("Boolean IsCompanionActiveInPartyOrPresent(Guid)",
                new List<string> { actor.ToString("D") }) { Operator = LogicalOperator.And };
            return new ConditionalExpression { Operator = LogicalOperator.And, Components = items };
        }

        private static bool MatchesAuditedShape(BankNode bank, FlowChart chart, string fingerprint)
        {
            if ((bank.BankNodePlayType != BankNodePlayType.PlayFirst && bank.BankNodePlayType != BankNodePlayType.PlayRandom) ||
                bank.ContainerNodeID != -1 || HasScripts(bank) || bank.ChildNodeIDs.Count < 2 ||
                bank.Links == null || bank.Links.Count > 1)
                return false;

            var shape = new StringBuilder();
            AppendNumber(shape, (int)bank.BankNodePlayType);
            AppendNumber(shape, (int)bank.Persistence);
            AppendNumber(shape, bank.Links.Count);
            foreach (FlowChartLink link in bank.Links)
            {
                if (link == null)
                    return false;
                AppendNumber(shape, link.ToNodeID);
                if (!AppendExpression(shape, link.Conditionals))
                    return false;
            }
            if (!AppendExpression(shape, bank.Conditionals))
                return false;

            var speakers = new HashSet<Guid>();
            AppendNumber(shape, bank.ChildNodeIDs.Count);
            foreach (int childId in bank.ChildNodeIDs)
            {
                if (!(chart.GetNode(childId) is TalkNode child) || child.ContainerNodeID != bank.NodeID ||
                    child.IsQuestionNode || child.IsTempText || child.HideSpeaker || child.PlayType != PlayType.Normal ||
                    child.Links?.Count != 0 || HasScripts(child) || !speakers.Add(child.SpeakerGuid))
                    return false;
                AppendNumber(shape, child.NodeID);
                shape.Append(child.SpeakerGuid.ToString("D")).Append('\n');
                AppendNumber(shape, (int)child.Persistence);
                if (!AppendExpression(shape, child.Conditionals))
                    return false;
            }

            using (var hash = SHA256.Create())
                return Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(shape.ToString()))) == fingerprint;
        }

        private static bool HasScripts(FlowChartNode node) =>
            (node.OnEnterScripts?.Count ?? 0) != 0 || (node.OnExitScripts?.Count ?? 0) != 0 || (node.OnUpdateScripts?.Count ?? 0) != 0;

        private static bool AppendExpression(StringBuilder shape, ConditionalExpression expression)
        {
            if (expression?.Components == null)
                return false;
            shape.Append("expr\n");
            AppendNumber(shape, (int)expression.Operator);
            AppendNumber(shape, expression.Components.Count);
            foreach (ExpressionComponent part in expression.Components)
            {
                if (part is ConditionalExpression nested)
                {
                    if (!AppendExpression(shape, nested))
                        return false;
                    continue;
                }

                if (!(part is ConditionalCall call) || call.Data?.Parameters == null || call.Data.FullName == null)
                    return false;
                shape.Append("call\n");
                AppendNumber(shape, (int)call.Operator);
                AppendNumber(shape, call.Not ? 1 : 0);
                shape.Append(call.Data.FullName).Append('\n');
                AppendNumber(shape, call.Data.Parameters.Count);
                foreach (string parameter in call.Data.Parameters)
                    shape.Append(parameter).Append('\n');
            }
            return true;
        }

        private static void AppendNumber(StringBuilder shape, int value) =>
            shape.Append(value.ToString(CultureInfo.InvariantCulture)).Append('\n');
    }
}
