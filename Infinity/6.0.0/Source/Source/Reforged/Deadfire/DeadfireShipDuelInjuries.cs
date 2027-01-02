using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Game;
using Game.UI;
using UnityEngine;

namespace UnityConsole.Reforged.Deadfire
{
    internal static class DeadfireShipDuelInjuries
    {
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly;
        private static readonly FieldInfo InjuryList = typeof(ShipState).GetField("m_injuredCrewmen", Fields);
        private static readonly Type InjuryType = typeof(ShipState).GetNestedType("InjuredCrewmanEvent", BindingFlags.NonPublic | BindingFlags.Public);
        private static readonly FieldInfo InjuryShip = InjuryType?.GetField("OwnerState", Fields);
        private static readonly FieldInfo InjuryCrew = InjuryType?.GetField("Crewman", Fields);
        private static readonly FieldInfo InjuryProgress = InjuryType?.GetField("Progress", Fields);

        internal sealed class Preview
        {
            internal DeadfireShipDuel.Preview Decision;
            internal ShipCrewLayout Layout;
            internal SevereInjuryManager Manager;
            internal IList List;
            internal object[] Events;
            internal DeadfireCrewHealth.CrewState[] Crew;
            internal int SevereInjuries => Crew.Sum(member => member.Injuries.Length);
            internal int InjuredSailors => Crew.Length;
        }

        internal static bool TryPreview(out Preview preview, out string error)
        {
            preview = null;
            if (!DeadfireShipDuel.TryRead(out DeadfireShipDuel.Preview decision, out error))
                return false;
            if (InjuryList == null || InjuryShip?.FieldType != typeof(ShipState) || InjuryCrew?.FieldType != typeof(ShipCrewMember) ||
                InjuryProgress?.FieldType != typeof(float) || !InjuryType.IsValueType)
                return Refuse("Deadfire’s scripted crew injury layout is unavailable.", out error);
            ShipCrewLayout layout = decision.PlayerShip.CrewLayout;
            var list = InjuryList.GetValue(decision.PlayerShip) as IList;
            SevereInjuryManager injuries = SevereInjuryManager.Instance;
            ShipCrewManager crewManager = ShipCrewManager.Instance;
            if (layout == null || injuries?.InjuredCharacters == null || crewManager == null || list == null ||
                list.Count == 0 || list.Count != decision.PlayerShip.CurrentInjuredCrewCount)
                return Refuse("The current duel has no eligible injured crew.", out error);

            var all = new HashSet<ShipCrewMember>(layout.GetAllCrewMembers());
            var captured = new Dictionary<Guid, DeadfireCrewHealth.CrewState>();
            var keys = new HashSet<Guid>();
            Guid player = InstanceID.GetObjectID(decision.Player.gameObject);
            object[] events = list.Cast<object>().ToArray();
            foreach (object entry in events)
            {
                if (entry == null || entry.GetType() != InjuryType || !ReferenceEquals(InjuryShip.GetValue(entry), decision.PlayerShip) ||
                    !(InjuryCrew.GetValue(entry) is ShipCrewMember member) || !all.Contains(member) ||
                    !(InjuryProgress.GetValue(entry) is float progress) || !(progress >= 0f && progress <= 1f) ||
                    !DeadfireCrewHealth.TryAddMember(member, layout, crewManager, injuries, player, captured, keys))
                    return Refuse("Deadfire did not confirm the injured crew member’s live assignment.", out error);
            }
            if (captured.Count != events.Length)
                return Refuse("The duel injury roster includes crew that cannot be restored safely.", out error);

            preview = new Preview { Decision = decision, Layout = layout, Manager = injuries, List = list, Events = events, Crew = captured.Values.ToArray() };
            return true;
        }

        internal static bool TryApply(Preview change, out string error) => TryWrite(change, false, out error);
        internal static bool TryUndo(Preview change, out string error) => TryWrite(change, true, out error);

        private static bool TryWrite(Preview change, bool undo, out string error)
        {
            lock (ShipDuelManager.MinimaxStateLock)
            {
                if (!Matches(change, undo))
                    return Refuse("Duel injuries or assignments changed. Review the current decision.", out error);
                var touched = new List<DeadfireCrewHealth.CrewState>();
                bool listChanged = false;
                try
                {
                    foreach (var member in change.Crew)
                    {
                        if (member.Injuries.Length == 0)
                            continue;
                        if (!member.MatchesLive(change.Manager, undo))
                            throw new InvalidOperationException("Crew injury record changed during the duel edit.");
                        touched.Add(member);
                        DeadfireCrewHealth.SetInjuries(change.Manager, member, undo);
                    }
                    listChanged = true;
                    WriteEvents(change, undo);
                    if (!Matches(change, !undo))
                        throw new InvalidOperationException("The duel injury edit did not match its preview.");
                    UIScriptedInteractionManager.Instance?.DoUpdate();
                    error = null;
                    return true;
                }
                catch (Exception exception)
                {
                    Debug.LogWarning("Reforged could not complete duel crew recovery: " + exception.GetType().Name);
                }
                if (DeadfireShipDuel.TryRead(out DeadfireShipDuel.Preview live, out _) && DeadfireShipDuel.SameDecision(change.Decision, live))
                {
                    try
                    {
                        if (listChanged && ReferenceEquals(InjuryList.GetValue(live.PlayerShip), change.List))
                            WriteEvents(change, !undo);
                        for (int index = touched.Count - 1; index >= 0; index--)
                        {
                            var member = touched[index];
                            if (member.MatchesLive(change.Manager, !undo))
                                DeadfireCrewHealth.SetInjuries(change.Manager, member, !undo);
                        }
                    }
                    catch (Exception exception)
                    {
                        Debug.LogWarning("Reforged could not restore the prior duel injuries: " + exception.GetType().Name);
                    }
                }
                return Refuse(Matches(change, undo) ? "Deadfire declined the edit. The previous duel injuries were restored." :
                    "Deadfire could not verify the injury rollback. Review the duel’s current crew.", out error);
            }
        }

        private static bool Matches(Preview change, bool healed)
        {
            if (!DeadfireShipDuel.TryRead(out DeadfireShipDuel.Preview live, out _) || !DeadfireShipDuel.SameDecision(change.Decision, live) ||
                !ReferenceEquals(change.Manager, SevereInjuryManager.Instance) || !ReferenceEquals(change.Layout, live.PlayerShip.CrewLayout) ||
                !ReferenceEquals(change.List, InjuryList.GetValue(live.PlayerShip)))
                return false;
            if (healed ? change.List.Count != 0 : !change.List.Cast<object>().SequenceEqual(change.Events))
                return false;
            var present = new HashSet<ShipCrewMember>(change.Layout.GetAllCrewMembers());
            return change.Crew.All(member => present.Contains(member.Member) && member.MatchesLive(change.Manager, healed));
        }

        private static void WriteEvents(Preview change, bool restore)
        {
            change.List.Clear();
            if (!restore)
                return;
            foreach (object entry in change.Events)
                change.List.Add(entry);
        }

        private static bool Refuse(string message, out string error)
        {
            error = message;
            return false;
        }
    }
}
