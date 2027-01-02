using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Game;
using OEIFormats.FlowCharts;
using OEIFormats.FlowCharts.Quests;

namespace UnityConsole.Reforged.Deadfire
{
    internal sealed class DeadfireStoryContext
    {
        private DeadfireStoryContext(GameState game, Player player, Guid map, int sceneLoads)
        {
            Game = game;
            Player = player;
            MapId = map;
            SessionId = player.SessionID;
            SceneLoads = sceneLoads;
        }

        private GameState Game { get; }
        internal Player Player { get; }
        internal Guid MapId { get; }
        private Guid SessionId { get; }
        private int SceneLoads { get; }

        internal static bool TryRead(out DeadfireStoryContext context, out string error)
        {
            context = null;
            if (!GameState.IsMainThread || DeadfireParty.ReadState() != DeadfirePartyState.Ready)
            {
                error = "Load a playthrough before making a story change.";
                return false;
            }

            var game = GameState.Instance;
            var player = GameState.PlayerCharacter;
            var map = game == null ? null : game.CurrentMap;
            var fade = FadeManager.Instance;
            if (player == null || player.SessionID == Guid.Empty || map == null || map.ID == Guid.Empty ||
                GameState.Option == null || GameState.Option.TrialOfIron || GameState.InCombat ||
                GameState.IsCutsceneOrConversationRunning() || GameState.HasPendingMap ||
                fade == null || fade.FadeValue > 0.01f || fade.IsFadeActive())
            {
                error = "Wait until the current combat, conversation, or transition ends. Story checkpoints require a regular playthrough.";
                return false;
            }

            context = new DeadfireStoryContext(game, player, map.ID, GameState.NumSceneLoads);
            error = null;
            return true;
        }

        internal bool Matches(DeadfireStoryContext current) => ReferenceEquals(Game, current.Game) &&
            ReferenceEquals(Player, current.Player) && MapId == current.MapId && SessionId == current.SessionId &&
            SceneLoads == current.SceneLoads;

        internal bool Matches(DeadfireTravelCheckpoint checkpoint) => checkpoint != null &&
            ReferenceEquals(Player, checkpoint.Source.Player) && MapId == checkpoint.Source.Map.ID &&
            SessionId == checkpoint.Source.SessionId && SceneLoads == checkpoint.Source.SceneLoads;
    }

    internal sealed class DeadfireQuestObjective
    {
        internal DeadfireQuestObjective(int id, string title, string description, bool active, bool failed, bool ended)
        {
            Id = id;
            Title = title;
            Description = description;
            Active = active;
            Failed = failed;
            Ended = ended;
        }

        internal int Id { get; }
        internal string Title { get; }
        internal string Description { get; }
        internal bool Active { get; }
        internal bool Failed { get; }
        internal bool Ended { get; }
    }

    internal sealed class DeadfireQuestRow
    {
        internal DeadfireQuestRow(QuestManager manager, Quest quest, int[] activeNodes)
        {
            Id = quest.ID;
            Title = quest.GetQuestTitle();
            Started = quest.IsStarted();
            Failed = quest.IsQuestFailed();
            Complete = quest.IsComplete();
            Active = manager.IsQuestActive(Id) && !Complete && !Failed;
            EndNode = manager.GetEndStateID(quest);
            Updated = manager.GetQuestUpdateTime(quest);
            ActiveNodes = activeNodes;
            var objectives = new List<DeadfireQuestObjective>();
            foreach (ObjectiveNode node in quest.QuestData.Nodes.OfType<ObjectiveNode>())
            {
                bool active = activeNodes.Contains(node.NodeID);
                if (!active && !manager.IsStateVisited(quest, node.NodeID))
                    continue;
                objectives.Add(new DeadfireQuestObjective(node.NodeID, quest.GetObjectiveTitle(node),
                    quest.GetObjectiveDescription(node), active, manager.IsStateFailed(quest, node.NodeID),
                    quest.IsQuestStateEnded(node.NodeID)));
            }
            Objectives = objectives.AsReadOnly();
        }

        internal Guid Id { get; }
        internal string Title { get; }
        internal bool Started { get; }
        internal bool Active { get; }
        internal bool Complete { get; }
        internal bool Failed { get; }
        internal int EndNode { get; }
        internal GameDateTime Updated { get; }
        internal IReadOnlyList<int> ActiveNodes { get; }
        internal IReadOnlyList<DeadfireQuestObjective> Objectives { get; }

        internal bool Matches(DeadfireQuestRow current, bool checkUpdated = true) => Id == current.Id && Started == current.Started && Active == current.Active &&
            Complete == current.Complete && Failed == current.Failed && EndNode == current.EndNode &&
            (!checkUpdated || Updated.Equals(current.Updated)) && ActiveNodes.SequenceEqual(current.ActiveNodes) &&
            Objectives.Select(node => (node.Id, node.Active, node.Failed, node.Ended))
                .SequenceEqual(current.Objectives.Select(node => (node.Id, node.Active, node.Failed, node.Ended)));
    }

    internal static class DeadfireQuests
    {
        internal enum ChangeKind { Start, Ending, Addendum }

        internal sealed class Change
        {
            internal Change(ChangeKind kind, int id, bool flag, string label, EndStateNode authoredNode = null)
            {
                Kind = kind;
                Id = id;
                Flag = flag;
                Label = label;
                AuthoredNode = authoredNode;
                AuthoredNodeId = authoredNode?.NodeID;
            }

            internal ChangeKind Kind { get; }
            internal int Id { get; }
            internal bool Flag { get; }
            internal string Label { get; }
            internal EndStateNode AuthoredNode { get; }
            internal int? AuthoredNodeId { get; }
            internal bool Matches(Change other) => other != null && Kind == other.Kind && Id == other.Id &&
                Flag == other.Flag && AuthoredNodeId == other.AuthoredNodeId && ReferenceEquals(AuthoredNode, other.AuthoredNode);
        }

        internal sealed class Preview
        {
            internal Preview(DeadfireStoryContext context, QuestManager manager, Quest quest, DeadfireQuestRow state)
            {
                Context = context;
                Manager = manager;
                Quest = quest;
                State = state;
            }

            internal DeadfireStoryContext Context { get; }
            internal QuestManager Manager { get; }
            internal Quest Quest { get; }
            internal DeadfireQuestRow State { get; }
            internal Change Action { get; set; }
        }

        internal static bool IsBusy { get; private set; }

        internal static IEnumerable<DeadfireQuestRow> Lookup(string query)
        {
            if(!GameState.IsMainThread || DeadfireParty.ReadState()!=DeadfirePartyState.Ready || !QuestManager.IsInitialized ||
                QuestManager.Instance==null)yield break;
            var manager=QuestManager.Instance;
            foreach(var quest in manager.GetLoadedQuestList().ToArray())
            {
                if(manager!=QuestManager.Instance)yield break;
                if(quest!=null && quest.QuestData?.Nodes!=null &&
                    (quest.GetQuestTitle()?.IndexOf(query,StringComparison.CurrentCultureIgnoreCase)>=0 ||
                    quest.DebugName?.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0 ||
                    quest.ID.ToString().IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0))yield return Capture(manager,quest);
                else yield return null;
            }
        }

        internal static IReadOnlyList<DeadfireQuestRow> Read(bool includeUnstarted, string query)
        {
            if (!GameState.IsMainThread || DeadfireParty.ReadState() != DeadfirePartyState.Ready ||
                !QuestManager.IsInitialized || QuestManager.Instance == null)
                return Array.Empty<DeadfireQuestRow>();

            var manager = QuestManager.Instance;
            return manager.GetLoadedQuestList().Where(quest => quest != null && (includeUnstarted || quest.IsStarted()) && quest.QuestData?.Nodes != null)
                .Where(quest => string.IsNullOrWhiteSpace(query) || quest.GetQuestTitle()?.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                    quest.DebugName?.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 || quest.ID.ToString().IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                .Select(quest => Capture(manager, quest)).OrderByDescending(quest => quest.Active)
                .ThenBy(quest => quest.Title, StringComparer.CurrentCultureIgnoreCase).ToArray();
        }

        internal static IReadOnlyList<Change> ReadChanges(Guid id)
        {
            QuestManager manager = QuestManager.Instance;
            return manager == null || id == Guid.Empty ? Array.Empty<Change>() : ReadChanges(manager, manager.GetQuestByID(id));
        }

        private static IReadOnlyList<Change> ReadChanges(QuestManager manager, Quest quest)
        {
            if (quest?.QuestData?.Nodes == null || quest.IsComplete() || quest.IsQuestFailed())
                return Array.Empty<Change>();
            if (!quest.IsStarted() && !manager.IsQuestActive(quest.ID))
                return new[] { new Change(ChangeKind.Start, 0, false, "Start quest") };
            if (!manager.IsQuestActive(quest.ID))
                return Array.Empty<Change>();

            var options = new List<Change>();
            var endNodes = quest.QuestData.Nodes.OfType<EndStateNode>().ToLookup(node => node.EndStateID);
            foreach (QuestEndState ending in quest.QuestData.EndStates.Where(state => state != null).OrderBy(state => state.EndStateID))
            {
                int endId = ending.EndStateID;
                string name = quest.GetEndStateDisplayName(endId);
                string title = string.IsNullOrWhiteSpace(name) ? $"Ending {endId}" : $"{name} ({endId})";
                EndStateNode[] nodes = endNodes[endId].OrderBy(node => node.NodeID).ToArray();
                if (nodes.Length == 0)
                {
                    options.Add(new Change(ChangeKind.Ending, endId, false, $"Complete · {title}"));
                    continue;
                }
                foreach (EndStateNode node in nodes)
                {
                    string location = nodes.Length > 1 ? $" · State {node.NodeID}" : string.Empty;
                    options.Add(new Change(ChangeKind.Ending, endId, node.Failed,
                        $"{(node.Failed ? "Fail" : "Complete")} · {title}{location}", node));
                }
            }
            foreach (int addendum in quest.QuestData.AddendumIDs.Distinct().OrderBy(id => id))
            {
                bool set = !manager.IsAddendumTriggered(quest.ID, addendum);
                ObjectiveNode objective = quest.QuestData.Nodes.OfType<ObjectiveNode>()
                    .FirstOrDefault(node => node.AddendumIDs.Contains(addendum));
                string title = objective == null ? string.Empty : $" · {quest.GetObjectiveTitle(objective)}";
                options.Add(new Change(ChangeKind.Addendum, addendum, set,
                    $"{(set ? "Show" : "Clear")} addendum {addendum}{title}"));
            }
            return options;
        }

        internal static bool TryPreview(Guid id, out Preview preview, out string error)
            => TryPreviewChange(id, null, out preview, out error);

        internal static bool TryPreviewChange(Guid id, Change action, out Preview preview, out string error)
        {
            preview = null;
            if (IsBusy || DeadfireTravel.IsBusy)
            {
                error = "Wait for the current story action or checkpoint to finish.";
                return false;
            }
            if (!DeadfireStoryContext.TryRead(out DeadfireStoryContext context, out error))
                return false;
            QuestManager manager = QuestManager.Instance;
            Quest quest = manager == null || id == Guid.Empty ? null : manager.GetQuestByID(id);
            if (quest == null || quest.QuestData?.Nodes == null ||
                (action == null && (!manager.IsQuestActive(id) || !quest.IsStarted() || quest.IsComplete() || quest.IsQuestFailed())) ||
                (action != null && !ReadChanges(manager, quest).Any(action.Matches)))
            {
                error = "The selected quest or authored action is no longer available.";
                return false;
            }
            if (action?.AuthoredNode != null && !HasEndingSource(manager, quest, action.AuthoredNode))
            {
                error = "This ending is outside the current quest paths. Play its prerequisites or use Evaluate quest.";
                return false;
            }
            preview = new Preview(context, manager, quest, Capture(manager, quest)) { Action = action };
            return true;
        }

        internal static IEnumerator Evaluate(Preview preview, Action<DeadfireTravelCheckpoint, bool, string> completed)
        {
            if (preview == null || IsBusy || DeadfireTravel.IsBusy)
            {
                completed?.Invoke(null, false, "Preview the active quest again after the current action finishes.");
                yield break;
            }
            IsBusy = true;
            DeadfireTravelCheckpoint checkpoint = null;
            bool changed = false;
            string error;
            try
            {
                if (Validate(preview, out error))
                {
                    string saveError = null;
                    yield return DeadfireTravel.CreateCheckpoint("Reforged checkpoint before quest change", (saved, failure) =>
                    {
                        checkpoint = saved;
                        saveError = failure;
                    });
                    error = saveError;
                    if (error == null)
                    {
                        if (!preview.Context.Matches(checkpoint))
                            error = "Deadfire could not verify a checkpoint for the original scene and playthrough.";
                        // QuestManager stamps shown addenda on a later native update while the checkpoint yields.
                        else if (Validate(preview, out error, checkUpdated: preview.Action?.Kind != ChangeKind.Addendum))
                            changed = RunEvaluation(preview, out error);
                    }
                }
            }
            finally
            {
                IsBusy = false;
            }
            completed?.Invoke(checkpoint, changed, error);
        }

        private static DeadfireQuestRow Capture(QuestManager manager, Quest quest) =>
            new DeadfireQuestRow(manager, quest, quest.ActiveStates.ToArray());

        private static IEnumerable<FlowChartNode> EndingSources(Quest quest) =>
            quest.ActiveStates.Concat(new[] { -10 }).Distinct().Select(quest.GetNode).Where(node => node != null);

        private static bool HasEndingSource(QuestManager manager, Quest quest, EndStateNode ending) =>
            ReferenceEquals(quest.GetNode(ending.NodeID), ending) && !manager.IsStateVisited(quest, ending.NodeID) &&
            EndingSources(quest).Any(source => source.Links != null &&
                source.Links.OfType<QuestLink>().Any(link => link.ToNodeID == ending.NodeID));

        private static bool TryReadEndingCondition(ConditionalExpression expression, Quest scope, out bool passes)
        {
            passes = false;
            if (!IsReadOnlyEndingCondition(expression))
                return false;
            passes = scope == null ? ScriptManager.EvaluateExpression(expression) :
                ScriptManager.EvaluateExpression(expression, scope, null, Onyx.ExceptionMode.RethrowExceptFinal);
            return true;
        }

        private static bool IsReadOnlyEndingCondition(ConditionalExpression expression) => expression?.Components == null ||
            expression.Components.All(component => component is ConditionalExpression nested ? IsReadOnlyEndingCondition(nested) :
                component is ConditionalCall call && IsReadOnlyQuestPredicate(call.Data?.FullName));

        private static bool IsReadOnlyQuestPredicate(string function)
        {
            switch (function)
            {
                case "Boolean AlwaysFalse()":
                case "Boolean HasConversationNodeBeenPlayed(Guid, Int32)":
                case "Boolean IsGlobalValue(String, Operator, Int32)":
                case "Boolean IsItemCount(Guid, Operator, Int32)":
                case "Boolean IsQuestActive(Guid)":
                case "Boolean IsQuestAddendumTriggered(Guid, Int32)":
                case "Boolean IsQuestCompleted(Guid)":
                case "Boolean IsQuestEventTriggered(Guid, Int32)":
                    return true;
                default:
                    return false;
            }
        }

        private static bool CanAdvanceToEnding(Preview preview, out string error)
        {
            Quest quest = preview.Quest;
            EndStateNode ending = preview.Action.AuthoredNode;
            if (!HasEndingSource(preview.Manager, quest, ending) || preview.Manager.GetEndStateID(quest) != -1)
            {
                error = "This ending is outside the current quest paths. Play its prerequisites or use Evaluate quest.";
                return false;
            }

            int matchingLinks = 0;
            int nextLinks = 0;
            // Match native first-link selection without running any quest scripts in the preflight.
            foreach (FlowChartNode source in EndingSources(quest))
            {
                bool firstOnly = source is ObjectiveNode objective
                    ? objective.LinkEvaluation == LinkEvaluation.FirstLinkThatPasses
                    : source is QuestNode start && start.LinkEvaluation == LinkEvaluation.FirstLinkThatPasses;
                bool acceptedLink = false;
                if (source.Links == null)
                {
                    error = "Deadfire could not read the current quest links. Use Evaluate quest to continue.";
                    return false;
                }
                foreach (FlowChartLink link in source.Links)
                {
                    FlowChartNode target = link == null ? null : quest.GetNode(link.ToNodeID);
                    if (target == null)
                        continue;
                    if (!(link is QuestLink questLink) || !TryReadEndingCondition(link.Conditionals, null, out bool linkPasses))
                    {
                        error = "Deadfire's next quest transition cannot be checked without evaluating an unfamiliar condition. Use Evaluate quest.";
                        return false;
                    }
                    if (!linkPasses)
                        continue;
                    if (!TryReadEndingCondition(target.Conditionals, quest, out bool targetPasses))
                    {
                        error = "Deadfire's next quest transition cannot be checked without evaluating an unfamiliar condition. Use Evaluate quest.";
                        return false;
                    }
                    if (!targetPasses || (firstOnly && acceptedLink && !questLink.RequiredToExitObjective))
                        continue;
                    acceptedLink = true;
                    if (preview.Manager.IsStateVisited(quest, target.NodeID))
                        continue;
                    nextLinks++;
                    if (ReferenceEquals(target, ending))
                        matchingLinks++;
                }
            }
            if (matchingLinks == 0)
                error = "Deadfire's current prerequisites do not lead to this ending. Play them or use Evaluate quest.";
            else if (nextLinks != 1)
                error = "Deadfire can take more than one quest transition from here. Use Evaluate quest to continue.";
            else
                error = null;
            return error == null;
        }

        private static bool Validate(Preview preview, out string error, bool checkUpdated = true)
        {
            if (!DeadfireStoryContext.TryRead(out DeadfireStoryContext current, out error))
                return false;
            if (!preview.Context.Matches(current) || !ReferenceEquals(QuestManager.Instance, preview.Manager) ||
                !ReferenceEquals(preview.Manager.GetQuestByID(preview.State.Id), preview.Quest) ||
                !preview.State.Matches(Capture(preview.Manager, preview.Quest), checkUpdated) ||
                (preview.Action != null && !ReadChanges(preview.Manager, preview.Quest).Any(preview.Action.Matches)))
            {
                error = "The current quest or scene changed. Preview the quest again.";
                return false;
            }
            return true;
        }

        private static bool RunEvaluation(Preview preview, out string error)
        {
            try
            {
                Guid id = preview.State.Id;
                Change action = preview.Action;
                if (action == null)
                    preview.Manager.AdvanceQuest(id);
                else
                {
                    switch (action.Kind)
                    {
                        case ChangeKind.Start: preview.Manager.StartQuest(id, preview.Context.Player.gameObject); break;
                        case ChangeKind.Ending:
                            if (action.AuthoredNode == null)
                                preview.Manager.TriggerQuestEndState(id, action.Id, action.Flag);
                            else
                            {
                                if (!CanAdvanceToEnding(preview, out error))
                                    return false;
                                preview.Manager.AdvanceQuest(id);
                            }
                            break;
                        case ChangeKind.Addendum: preview.Manager.SetQuestAddendumState(id, action.Id, action.Flag); break;
                    }
                }
                Quest current = preview.Manager.GetQuestByID(preview.State.Id);
                if (current == null)
                {
                    error = "The quest no longer appears in the native journal. The checkpoint is available to restore.";
                    return false;
                }
                if (action != null)
                {
                    bool confirmed = action.Kind == ChangeKind.Addendum ? preview.Manager.IsAddendumTriggered(id, action.Id) == action.Flag :
                        action.Kind == ChangeKind.Start ? current.IsStarted() :
                        preview.Manager.GetEndStateID(current) == action.Id && current.IsQuestFailed() == action.Flag &&
                        (action.Flag || current.IsComplete()) && (action.AuthoredNode == null ||
                            (ReferenceEquals(current, preview.Quest) && preview.Manager.IsStateVisited(current, action.AuthoredNodeId.Value)));
                    error = confirmed ? null : "Deadfire did not confirm the requested quest state. The checkpoint is available to restore.";
                    return confirmed;
                }
                error = null;
                return !preview.State.Matches(Capture(preview.Manager, current));
            }
            catch (Exception exception)
            {
                UnityEngine.Debug.LogWarning("Reforged could not verify the quest evaluation. " + exception.GetType().Name);
                error = "Deadfire could not verify the quest evaluation. The checkpoint is available to restore.";
                return false;
            }
        }
    }
}
