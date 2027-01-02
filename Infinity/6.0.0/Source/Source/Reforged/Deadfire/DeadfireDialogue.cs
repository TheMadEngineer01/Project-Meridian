using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Game;
using OEIFormats.FlowCharts;
using OEIFormats.FlowCharts.Conversations;
using UnityEngine;

namespace UnityConsole.Reforged.Deadfire
{
    internal static class DeadfireDialogue
    {
        internal const string SpeakerName = "Namai";
        private static readonly Guid AreaId = new Guid("ae25894e-db29-4c98-b7f1-3475e1de4797");
        private static readonly Guid InstanceId = new Guid("c164ad1a-49fc-4043-8689-8b794ec492a9");
        private static readonly Guid ConversationId = new Guid("ff4512cc-eb4d-4311-9caa-7b5cbb82b451");
        private static readonly int[] AuthoredNodes = { -200, 0, 1, 3, 4, 5, 6, 7, 20, 21 };
        private static readonly FieldInfo NativeActiveConversation = typeof(NPCInteraction)
            .GetField("m_activeConversation", BindingFlags.Instance | BindingFlags.NonPublic);

        internal sealed class Preview
        {
            internal Preview(DeadfireStoryContext context, NPCInteraction npc, PartyMember watcher, ConversationManager manager,
                int? replayNode = null, bool strict = true)
            {
                Context = context;
                Npc = npc;
                Watcher = watcher;
                Manager = manager;
                Conversation = npc.Conversation.ID;
                ActorName = DisplayName(npc);
                ReplayNode = replayNode;
                Strict = strict;
            }

            internal DeadfireStoryContext Context { get; }
            internal NPCInteraction Npc { get; }
            internal PartyMember Watcher { get; }
            internal ConversationManager Manager { get; }
            internal Guid Conversation { get; }
            internal string ActorName { get; }
            internal int? ReplayNode { get; }
            internal bool Strict { get; }
        }

        internal static bool IsBusy { get; private set; }

        internal static bool IsAtSupportedLocation => GameState.IsMainThread && GameState.Instance != null &&
            GameState.Instance.CurrentMap != null && GameState.Instance.CurrentMap.ID == AreaId;

        internal static NPCInteraction[] ReadNearby()
        {
            if (!DeadfireStoryContext.TryRead(out DeadfireStoryContext context, out _))
                return Array.Empty<NPCInteraction>();
            var watcher = context.Player.GetComponent<PartyMember>();
            if (watcher == null || !PartyManager.IsControllablePartyMember(watcher))
                return Array.Empty<NPCInteraction>();
            return UnityEngine.Object.FindObjectsOfType<NPCInteraction>().Where(npc => BasicTarget(npc) &&
                (npc.transform.position - watcher.transform.position).sqrMagnitude < 225f && WithinTalkingDistance(npc, watcher))
                .OrderBy(npc => (npc.transform.position - watcher.transform.position).sqrMagnitude)
                .ThenBy(DisplayName, StringComparer.CurrentCultureIgnoreCase).ToArray();
        }

        internal static string DisplayName(NPCInteraction npc)
        {
            if (npc == null)
                return string.Empty;
            var stats = npc.GetComponent<CharacterStats>();
            string name = stats == null ? null : stats.GetName(stats.Gender);
            return string.IsNullOrWhiteSpace(name) ? npc.gameObject.name : name;
        }

        internal static int[] ReadReplayNodes(NPCInteraction npc)
        {
            if (!BasicTarget(npc) || NativeActiveConversation == null || ConversationManager.Instance == null)
                return Array.Empty<int>();
            Guid id = npc.Conversation.ID;
            return ReadAuthored(id, data =>
            {
                if (HasScripts(data.ConversationScriptNode))
                    return Array.Empty<int>();
                return data.Nodes.OfType<TalkNode>().Where(node => node.NodeID >= 0 && !HasScripts(node) &&
                    (ConversationManager.Instance.HasConversationNodeBeenPlayed(id, node.NodeID) ||
                    ((int)node.Persistence == 0 && IsReadOnly(node.Conditionals) &&
                    ((node.Conditionals?.Components?.Count ?? 0) == 0 || ScriptManager.EvaluateExpression(node.Conditionals)))))
                    .Select(node => node.NodeID).Distinct().OrderBy(node => node).ToArray();
            }) ?? Array.Empty<int>();
        }

        internal static bool TryPreview(NPCInteraction npc, int? replayNode, out Preview preview, out string error)
        {
            preview = null;
            if (IsBusy || DeadfireTravel.IsBusy)
                return Refuse("Wait for the current story action or checkpoint to finish.", out error);
            return TryReadTarget(npc, replayNode, out preview, out error);
        }

        internal static bool TryPreview(out Preview preview, out string error)
        {
            preview = null;
            if (IsBusy || DeadfireTravel.IsBusy)
                return Refuse("Wait for the current story action or checkpoint to finish.", out error);
            if (!TryReadTarget(out preview, out error))
                return false;
            if (!HasVerifiedDialogue())
            {
                preview = null;
                return Refuse("Deadfire could not verify Namai's authored greeting.", out error);
            }
            return true;
        }

        internal static IEnumerator Open(Preview preview, Action<DeadfireTravelCheckpoint, bool, string> completed)
        {
            if (preview == null || IsBusy || DeadfireTravel.IsBusy)
            {
                completed?.Invoke(null, false, "Preview the conversation again after the current action finishes.");
                yield break;
            }
            IsBusy = true;
            DeadfireTravelCheckpoint checkpoint = null;
            bool entered = false;
            string error;
            try
            {
                if (Validate(preview, out error))
                {
                    string saveError = null;
                    yield return DeadfireTravel.CreateCheckpoint("Reforged checkpoint before conversation", (saved, failure) =>
                    {
                        checkpoint = saved;
                        saveError = failure;
                    });
                    error = saveError;
                    if (error == null)
                    {
                        if (!preview.Context.Matches(checkpoint))
                            error = "Deadfire could not verify a checkpoint for the original scene and playthrough.";
                        else if (Validate(preview, out error))
                            entered = BeginConversation(preview, out error);
                    }
                }
            }
            finally
            {
                IsBusy = false;
            }
            completed?.Invoke(checkpoint, entered, error);
        }

        private static bool TryReadTarget(out Preview candidate, out string error)
        {
            candidate = null;
            if (!DeadfireStoryContext.TryRead(out DeadfireStoryContext context, out error))
                return false;
            if (context.MapId != AreaId)
                return Refuse("Visit Namai in the Port Maje Huana settlement.", out error);

            var actor = InstanceID.GetObjectByID(InstanceId);
            var npc = actor != null && actor.activeInHierarchy ? actor.GetComponent<NPCInteraction>() : null;
            var watcher = context.Player.GetComponent<PartyMember>();
            var manager = ConversationManager.Instance;
            if (npc == null || !npc.enabled || !npc.IsUsable || npc.IsDeadOrUnconscious ||
                npc.Conversation == null || npc.Conversation.ID != ConversationId || npc.GetComponent<OVS>() != null ||
                HasOnUseScript(npc))
                return Refuse("Namai's verified conversation is unavailable in the current scene.", out error);
            if (watcher == null || !PartyManager.IsControllablePartyMember(watcher) ||
                Stealth.IsInStealthMode(watcher.gameObject, false) || !WithinTalkingDistance(npc, watcher))
                return Refuse("Bring the Watcher within talking range and leave stealth.", out error);
            if (manager == null || !GameState.CutsceneAllowed || manager.IsConversationOrSIRunning())
                return Refuse("Wait until Deadfire can start a conversation.", out error);

            candidate = new Preview(context, npc, watcher, manager);
            return true;
        }

        private static bool TryReadTarget(NPCInteraction npc, int? replayNode, out Preview candidate, out string error)
        {
            candidate = null;
            if (!DeadfireStoryContext.TryRead(out DeadfireStoryContext context, out error))
                return false;
            if (!BasicTarget(npc))
                return Refuse("Choose an available conversation partner in the current scene.", out error);
            var watcher = context.Player.GetComponent<PartyMember>();
            if (watcher == null || !PartyManager.IsControllablePartyMember(watcher) ||
                Stealth.IsInStealthMode(watcher.gameObject, false) || !WithinTalkingDistance(npc, watcher))
                return Refuse("Bring the Watcher within talking range and leave stealth.", out error);
            var manager = ConversationManager.Instance;
            if (manager == null || !GameState.CutsceneAllowed || manager.IsConversationOrSIRunning() ||
                NativeActiveConversation?.GetValue(npc) is FlowChartPlayer active && !active.Completed)
                return Refuse("Wait until Deadfire can start a new conversation.", out error);
            if (replayNode.HasValue ? !ReadReplayNodes(npc).Contains(replayNode.Value) :
                ReadAuthored(npc.Conversation.ID, _ => new object()) == null)
                return Refuse("Deadfire could not verify the authored conversation entry.", out error);
            candidate = new Preview(context, npc, watcher, manager, replayNode, strict: false);
            return true;
        }

        private static bool BasicTarget(NPCInteraction npc) => npc != null && npc.enabled && npc.gameObject.activeInHierarchy &&
            npc.IsUsable && !npc.IsDeadOrUnconscious && npc.Conversation != null && npc.Conversation.ID != Guid.Empty &&
            npc.GetComponent<OVS>() == null && !HasOnUseScript(npc);

        private static bool HasScripts(FlowChartNode node) => node != null &&
            ((node.OnEnterScripts?.Count ?? 0) > 0 || (node.OnExitScripts?.Count ?? 0) > 0);

        private static T ReadAuthored<T>(Guid id, Func<ConversationData, T> read) where T : class
        {
            ConversationDataManager manager = ResourceManager.ConversationDataManager;
            if (manager == null || !manager.DoesConversationExist(id))
                return null;
            ConversationData data = null;
            try
            {
                data = manager.LoadConversationData(id);
                return data != null && data.ID == id && data.ConversationType == ConversationType.Conversation && data.Nodes != null
                    ? read(data) : null;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Reforged could not inspect the authored conversation. " + exception.GetType().Name);
                return null;
            }
            finally
            {
                if (data != null)
                    manager.FreeConversationData(id);
            }
        }

        private static bool WithinTalkingDistance(NPCInteraction npc, PartyMember watcher)
        {
            Mover mover = watcher.GetComponent<AIController>()?.Mover;
            if (mover == null || mover.IsMoving)
                return false;

            // Use the target's native interaction point and the usable radius from CalculateInteractionPoint.
            float range = npc.UsableRadius + mover.Radius;
            ISelectionCircle circle = npc.GetComponent<ISelectionCircle>();
            if (!npc.HasInteractionObject && circle != null)
                range += circle.Radius;
            Vector3 origin = watcher.transform.position;
            Vector3 point = npc.GetClosestInteractionPoint(origin, Mathf.Max(range, npc.ArrivalRadius), watcher.gameObject);
            return (point - origin).sqrMagnitude <= range * range;
        }

        private static bool HasOnUseScript(NPCInteraction npc) =>
            npc.GetComponent<ScriptEvent>()?.Scripts?.Any(action =>
                action == null || action.eventType == ScriptEvent.ScriptEvents.OnUsed) == true;

        private static bool HasVerifiedDialogue()
        {
            ConversationDataManager manager = ResourceManager.ConversationDataManager;
            if (manager == null || !manager.DoesConversationExist(ConversationId))
                return false;
            ConversationData data = null;
            try
            {
                data = manager.LoadConversationData(ConversationId);
                return data != null && data.ID == ConversationId && data.ConversationType == ConversationType.Conversation &&
                    data.ConversationScriptNode != null && IsPlainNode(data.ConversationScriptNode) && data.Nodes != null &&
                    data.Nodes.All(IsPlainNode) && data.Nodes.Select(node => node.NodeID).OrderBy(id => id).SequenceEqual(AuthoredNodes);
            }
            catch (Exception exception)
            {
                UnityEngine.Debug.LogWarning("Reforged could not inspect Namai's authored greeting. " + exception.GetType().Name);
                return false;
            }
            finally
            {
                if (data != null)
                    manager.FreeConversationData(ConversationId);
            }
        }

        private static bool IsPlainNode(FlowChartNode node) =>
            node != null && (node.GetType() == typeof(TalkNode) || node.GetType() == typeof(BankNode) || node.GetType() == typeof(ScriptNode)) &&
            (!(node is DialogueNode line) || (int)line.Persistence == 0) &&
            (node.OnEnterScripts?.Count ?? 0) == 0 && (node.OnExitScripts?.Count ?? 0) == 0 && IsReadOnly(node.Conditionals) &&
            (node.Links == null || node.Links.All(link => link != null && AuthoredNodes.Contains(link.ToNodeID) && IsReadOnly(link.Conditionals)));

        private static bool IsReadOnly(ConditionalExpression expression) => expression?.Components == null ||
            expression.Components.All(component => component is ConditionalExpression nested ? IsReadOnly(nested) :
                component is ConditionalCall call && IsReadOnlyCondition(call.Data?.FullName));

        private static bool IsReadOnlyCondition(string function)
        {
            switch (function)
            {
                case "Boolean IsCulture(Guid, Guid)":
                case "Boolean IsGlobalValue(String, Operator, Int32)":
                case "Boolean IsSubrace(Guid, Subrace)":
                case "Boolean IsTeamRelationshipToPlayer(Guid, Relationship)":
                    return true;
                default:
                    return false;
            }
        }

        private static bool Validate(Preview preview, out string error)
        {
            Preview current;
            if (!(preview.Strict ? TryReadTarget(out current, out error) : TryReadTarget(preview.Npc, preview.ReplayNode, out current, out error)))
                return false;
            if (!preview.Context.Matches(current.Context) || !ReferenceEquals(preview.Npc, current.Npc) ||
                !ReferenceEquals(preview.Watcher, current.Watcher) || !ReferenceEquals(preview.Manager, current.Manager) ||
                preview.Conversation != current.Conversation || (preview.Strict && !HasVerifiedDialogue()))
                return Refuse("The conversation or scene changed. Preview it again.", out error);
            return true;
        }

        private static bool BeginConversation(Preview preview, out string error)
        {
            bool observed = false;
            ConversationManager.FlowChartPlayerDelegate witness = player =>
            {
                if (player != null && player.OwnerObject == preview.Npc.gameObject &&
                    player.CurrentFlowChart != null && player.CurrentFlowChart.ID == preview.Conversation &&
                    (!preview.Strict || AuthoredNodes.Contains(player.CurrentNodeID)))
                    observed = true;
            };
            preview.Manager.FlowChartPlayerAdded += witness;
            try
            {
                bool accepted;
                if (preview.ReplayNode.HasValue)
                {
                    FlowChartPlayer player = preview.Manager.StartConversation(preview.Conversation, preview.ReplayNode.Value,
                        preview.Npc.gameObject);
                    accepted = player != null && !player.Completed;
                    if (accepted)
                    {
                        NativeActiveConversation.SetValue(preview.Npc, player);
                        NPCInteraction.SetSpeakerAI(player, preview.Npc.gameObject, preview.Watcher.gameObject,
                            preview.Npc.FaceInteractionUser);
                    }
                }
                else
                    accepted = preview.Npc.Use(preview.Watcher.gameObject);
                if (!accepted || !observed)
                    return Refuse("Deadfire did not confirm the expected conversation. The checkpoint is available to restore.", out error);
                error = null;
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Reforged could not verify the native conversation. " + exception.GetType().Name);
                return Refuse("Deadfire could not verify the conversation. The checkpoint is available to restore.", out error);
            }
            finally
            {
                preview.Manager.FlowChartPlayerAdded -= witness;
            }
        }

        private static bool Refuse(string message, out string error)
        {
            error = message;
            return false;
        }
    }
}
