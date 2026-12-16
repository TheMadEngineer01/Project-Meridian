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
