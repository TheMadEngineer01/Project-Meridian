using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using Game;
using HarmonyLib;
using OEIFormats.FlowCharts;
using OEIFormats.FlowCharts.Conversations;
using UnityEngine;

namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class ExpandedBanterDialogue
    {
        private const string PatchOwner = "unityconsole.reforged.dialoguechecks";
        private static readonly Harmony Patcher = new Harmony(PatchOwner);
        private static readonly MethodInfo[] Targets =
        {
            AccessTools.Method(typeof(FlowChart), "PassesConditionals",
                new[] { typeof(FlowChartNode), typeof(FlowChartPlayer), typeof(bool) }),
            AccessTools.Method(typeof(Conversation), "GetNodeQualifiersHelper",
                new[] { typeof(FlowChartNode), typeof(FlowChartPlayer), typeof(bool?) })
        };
        private static readonly MethodInfo GetConditions = AccessTools.PropertyGetter(typeof(FlowChartNode), nameof(FlowChartNode.Conditionals));

        private static Player player;
        private static Guid session;
        private static bool adjustSkills, adjustAttributes;
        private static int reduction;
        internal static bool Available { get; private set; }
        internal static bool Enabled => ExpandedBanter.MatchesSession(player, session);
        internal static int LastOriginal { get; private set; }
        internal static int LastAdjusted { get; private set; }

        internal static void Install()
        {
            if (Available)
                return;
            try
            {
                foreach (MethodInfo target in Targets)
                    Patcher.Patch(target, transpiler: new HarmonyMethod(typeof(ExpandedBanterDialogue), nameof(PatchExpression)));
                InstallInsights();
                Available = true;
            }
            catch (Exception error)
            {
                Shutdown();
                Debug.LogWarning("Reforged dialogue-check hooks unavailable. " + error.GetType().Name);
            }
        }

        internal static void Shutdown()
        {
            Disable();
            RemoveInsights();
            Available = false;
            foreach (MethodInfo target in Targets)
            {
                if (target == null)
                    continue;
                try
                {
                    Patcher.Unpatch(target, HarmonyPatchType.Transpiler, PatchOwner);
                }
                catch (Exception error)
                {
                    Debug.LogWarning("Reforged could not remove an inactive dialogue-check hook. " + error.GetType().Name);
                }
            }
        }

        internal static bool TryEnable(Player targetPlayer, Guid targetSession, bool skills, bool attributes, int amount)
        {
            if (!Available || !(skills || attributes) || amount < 1 || amount > 3 ||
                !ExpandedBanter.MatchesSession(targetPlayer, targetSession))
                return false;
            player = targetPlayer;
            session = targetSession;
            adjustSkills = skills;
            adjustAttributes = attributes;
            reduction = amount;
            LastOriginal = LastAdjusted = 0;
            return true;
        }

        internal static void Disable()
        {
            player = null;
            session = Guid.Empty;
            LastOriginal = LastAdjusted = 0;
        }

        private static IEnumerable<CodeInstruction> PatchExpression(IEnumerable<CodeInstruction> instructions)
        {
            var body = instructions.ToList();
            int index = body.FindIndex(instruction => instruction.Calls(GetConditions));
            if (index < 0 || body.Count(instruction => instruction.Calls(GetConditions)) != 1)
                throw new InvalidOperationException("The native dialogue check signature changed.");

            body.InsertRange(index + 1, new[]
            {
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Ldarg_1),
                new CodeInstruction(OpCodes.Ldarg_2),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(ExpandedBanterDialogue), nameof(AdjustExpression)))
            });
            return body;
        }

        private static ConditionalExpression AdjustExpression(ConditionalExpression expression, FlowChart chart,
            FlowChartNode node, FlowChartPlayer flowPlayer)
        {
            if (node is TalkNode talk && (switches & Insight.Reserve) != 0 && CurrentSession)
                return ExpandedBanterComments.ReserveExpression(expression, chart, talk, flowPlayer);
            if (expression?.Components == null || !(node is PlayerResponseNode) ||
                !(chart is Conversation) || flowPlayer == null || flowPlayer.Completed ||
                flowPlayer.FlowChartDisplayMode != FlowChartPlayer.DisplayMode.Conversation ||
                !ReferenceEquals(chart, flowPlayer.CurrentFlowChart) ||
                (!Enabled && !AssistEnabled) || !IsFlatAnd(expression))
                return expression;

            // The broad pass switches are for a single, positive, player-only
            // predicate. Never drop a second condition or substitute an actor.
            if (AssistEnabled && expression.Components.Count == 1 &&
                CanPass((ConditionalCall)expression.Components[0]))
            {
                return new ConditionalExpression
                {
                    Operator = LogicalOperator.And,
                    Components = new List<ExpressionComponent> {
                        new ConditionalCall("Boolean AlwaysTrue()", new List<string>()) { Operator = LogicalOperator.And }
                    }
                };
            }
            if (!Enabled) return expression;

            List<ExpressionComponent> revised = null;
            for (int index = 0; index < expression.Components.Count; index++)
            {
                var call = (ConditionalCall)expression.Components[index];
                if (!TryLowerThreshold(call, out int original, out int lower))
                    continue;

                if (revised == null)
                    revised = new List<ExpressionComponent>(expression.Components);
                var parameters = new List<string>(call.Data.Parameters);
                parameters[3] = lower.ToString(CultureInfo.InvariantCulture);
                var replacement = new ConditionalCall(call.Data.FullName, parameters) { Operator = call.Operator };
                replacement.Data.UnrealCall = call.Data.UnrealCall;
                revised[index] = replacement;
                if (LastOriginal == 0)
                    Debug.Log("Reforged adjusted an opted-in authored dialogue response check.");
                LastOriginal = original;
                LastAdjusted = lower;
            }
            return revised == null ? expression : new ConditionalExpression
            {
                Operator = expression.Operator,
                Components = revised
            };
        }

        private static bool IsFlatAnd(ConditionalExpression expression) =>
            expression.Operator == LogicalOperator.And &&
            expression.Components.All(component => component is ConditionalCall call && call.Operator == LogicalOperator.And);

        private static bool TryLowerThreshold(ConditionalCall call, out int original, out int lower)
        {
            original = lower = 0;
            if (call.Not || call.Data?.Parameters == null)
                return false;
            string signature = call.Data.FullName;
            List<string> arguments = call.Data.Parameters;
            bool eligible = (adjustSkills && signature == "Boolean IsSkillValue(Guid, Guid, Operator, Int32, Boolean, Boolean)" &&
                arguments.Count == 6) ||
                (adjustSkills && signature == "Boolean IsSkillValueScaled(Guid, Guid, Operator, Int32, Boolean, DifficultyScaler, Boolean)" &&
                arguments.Count == 7) ||
                (adjustAttributes && signature == "Boolean IsAttributeScoreValue(Guid, AttributeType, Operator, Int32, Boolean)" &&
                arguments.Count == 5);
            if (!eligible || (arguments[2] != "GreaterThan" && arguments[2] != "GreaterThanOrEqualTo") ||
                !int.TryParse(arguments[3], NumberStyles.None, CultureInfo.InvariantCulture, out original) || original <= 1)
                return false;

            lower = Math.Max(1, original - reduction);
            return lower < original;
        }
    }
}
