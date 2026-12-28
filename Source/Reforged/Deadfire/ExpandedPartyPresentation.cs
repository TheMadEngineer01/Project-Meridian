using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using Game;
using Game.UI;
using HarmonyLib;
using UnityConsole.Reforged.UI;
using UnityEngine;

namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class DeadfireExpandedParty
    {
        private const int NativeInteractionSlots = 6;
        private static readonly FieldInfo PortraitsField = typeof(UIPartyPortraitBar).GetField("m_Portraits",
            BindingFlags.Instance | BindingFlags.NonPublic);

        private static PortraitPresentation portraits;
        private static UIPartyPortraitBar failedPortraitBar;
        private static RosterPresentation roster;

        private static bool HasExpandedPortraits => portraits != null && portraits.Bar != null &&
            ReferenceEquals(portraits.Bar, UIPartyPortraitBar.Instance) && portraits.HasSlots;

        private static void InstallPresentation()
        {
            if (PortraitsField?.FieldType != typeof(UIPartyPortrait[]))
                throw new InvalidOperationException("Reforged could not match the native portrait array.");
            Patch(typeof(UIPartyPortraitBar).GetMethod(nameof(UIPartyPortraitBar.RefreshPortraits), Type.EmptyTypes),
                prefix: Hook(nameof(PreparePortraits)), postfix: Hook(nameof(SyncPortraitMarker)));
            Patch(typeof(PartyWaypoint).GetMethod(nameof(PartyWaypoint.GetMarkerPosition),
                new[] { typeof(PartyMember), typeof(bool) }), prefix: Hook(nameof(TryExtendedWaypoint)));
            Patch(typeof(UsableWithPartyMarkers).GetMethod(nameof(UsableWithPartyMarkers.GetMarkerPosition),
                new[] { typeof(PartyMember), typeof(bool) }), prefix: Hook(nameof(TryExtendedInteraction)));
            Patch(typeof(UIFormationsGrid).GetMethod(nameof(UIFormationsGrid.LoadFormation), new[] { typeof(int) }),
                transpiler: Hook(nameof(ExpandFormationEditorLoad)));
            Patch(typeof(UIFormationsGrid).GetMethod(nameof(UIFormationsGrid.SetFormation), new[] { typeof(int), typeof(bool) }),
                transpiler: Hook(nameof(ExtendCustomFormationSave)));
        }

        private static void ClosePresentation()
        {
            ReleasePortraits();
            failedPortraitBar = null;
            ReleaseRoster();
        }

        private static void PreparePortraits(UIPartyPortraitBar __instance)
        {
            if (!installed || PartyManager.Instance == null)
                return;
            int count = PartyManager.Instance.GetNumActivePrimaryPartyMembers();
            if (!Enabled && count <= NativeLimit)
            {
                if (portraits != null)
                    ReleasePortraits();
                return;
            }
            if (count <= ExpandedLimit && !ReferenceEquals(__instance, failedPortraitBar) &&
                TryPreparePortraits(__instance))
                portraits.Fit(count);
        }

        private static void SyncPortraitMarker(UIPartyPortraitBar __instance)
        {
            if (portraits != null && ReferenceEquals(portraits.Bar, __instance))
                portraits.SyncMarker();
        }

        private static bool TryPreparePortraits(UIPartyPortraitBar bar)
        {
            if (bar == null)
                return false;
            if (portraits != null && ReferenceEquals(portraits.Bar, bar))
                return portraits.HasSlots;

            ReleasePortraits();
            try
            {
                portraits = new PortraitPresentation(bar);
                failedPortraitBar = null;
                return true;
            }
            catch (Exception error)
            {
                failedPortraitBar = bar;
                Debug.LogWarning("Reforged paused expanded-party admission because the native portrait bar could not expand: " + error.GetType().Name);
                return false;
            }
        }

        private static void ReleasePortraits()
        {
            try { portraits?.Restore(); }
            catch (Exception error)
            {
                Debug.LogWarning("Reforged could not restore the native party portrait bar: " + error.GetType().Name);
            }
            finally { portraits = null; }
        }

        private static void FitRoster(UIPartyManagementParty __instance)
        {
            if (!installed)
                return;
            if (roster != null && !ReferenceEquals(roster.Party, __instance))
                ReleaseRoster();
            if (__instance.ActiveChildCount <= NativeLimit)
            {
                ReleaseRoster();
                return;
            }
            UIGrid grid = __instance.GetComponent<UIGrid>();
            if (grid == null)
                return;
            try
            {
                if (roster == null)
                    roster = new RosterPresentation(__instance, grid);
                roster.Fit();
                int admission = DisplayedLimit();
                if (__instance.PartyCount != null && __instance.ActiveChildCount > admission)
                    __instance.PartyCount.text = OverlayLocalization.Text("party.capacity.bench.only",
                        "{0} active · bench only", __instance.ActiveChildCount);
            }
            catch (Exception error)
            {
                ReleaseRoster();
                Debug.LogWarning("Reforged could not fit the expanded native roster: " + error.GetType().Name);
            }
        }

        private static void ReleaseRoster()
        {
            try { roster?.Restore(); }
            catch (Exception error)
            {
                Debug.LogWarning("Reforged could not restore the native roster layout: " + error.GetType().Name);
            }
            finally { roster = null; }
        }

        private static bool TryExtendedWaypoint(PartyWaypoint __instance, PartyMember __0, ref Vector3 __result) =>
            TryOverflowMarker(__instance.transform, __0, ref __result);

        private static bool TryExtendedInteraction(UsableWithPartyMarkers __instance, PartyMember __0, ref Vector3 __result) =>
            TryOverflowMarker(__instance.transform, __0, ref __result);

        private static bool TryOverflowMarker(Transform marker, PartyMember member, ref Vector3 result)
        {
            PartyManager party = PartyManager.Instance;
            if (!installed || party == null || member == null ||
                party.GetNumActivePrimaryPartyMembers() <= NativeInteractionSlots)
                return true;
            int index = party.GetAbsoluteFormationIndex(member);
            if (index < NativeInteractionSlots || index >= ExpandedLimit)
                return true;

            int slot = index - NativeInteractionSlots;
            float lateral = (slot % 4 - 1.5f) * 1.3f;
            float rear = (slot / 4 + 1) * -1.4f;
            if (member.IsSecondaryPartyMember())
                lateral += 0.55f;
            Vector3 requested = marker.position + marker.right * lateral + marker.forward * rear;
            if (!NavMeshUtility.SamplePosition(requested, out Vector3 position, 0.95f, NavMeshUtility.WalkableAreasMask))
                return true;
            result = position;
            return false;
        }

        private static IEnumerable<CodeInstruction> ExpandFormationEditorLoad(IEnumerable<CodeInstruction> body)
        {
            MethodInfo positionCount = AccessTools.PropertyGetter(typeof(FormationManager.Formation),
                nameof(FormationManager.Formation.PositionCount));
            var instructions = new List<CodeInstruction>(ExpandMovementFormation(body));
            int countCall = instructions.FindIndex(instruction => instruction.opcode == OpCodes.Callvirt &&
                Equals(instruction.operand, positionCount));
            if (countCall < 0 || instructions.FindLastIndex(instruction => instruction.opcode == OpCodes.Callvirt &&
                Equals(instruction.operand, positionCount)) != countCall)
                throw new InvalidOperationException("Reforged could not match the native formation editor loop.");

            CodeInstruction call = instructions[countCall];
            var grid = new CodeInstruction(OpCodes.Ldarg_0);
            grid.labels.AddRange(call.labels);
            call.labels.Clear();
            instructions.Insert(countCall, grid);
            call.opcode = OpCodes.Call;
            call.operand = AccessTools.DeclaredMethod(typeof(DeadfireExpandedParty), nameof(FormationEditorCount));
            return instructions;
        }

        private static IEnumerable<CodeInstruction> ExtendCustomFormationSave(IEnumerable<CodeInstruction> body)
        {
            MethodInfo writeSlot = AccessTools.DeclaredMethod(typeof(FormationManager.Formation),
                nameof(FormationManager.Formation.SetFormationPosition), new[] { typeof(int), typeof(Vector3) });
            return ReplaceCall(body, writeSlot, nameof(SaveCustomFormationPosition));
        }

        private static int FormationEditorCount(FormationManager.Formation formation, UIFormationsGrid grid)
        {
            PartyManager party = PartyManager.Instance;
            int count = formation.PositionCount;
            if (!installed || party == null || party.GetNumActivePrimaryPartyMembers() <= NativeLimit)
                return count;
            return Mathf.Min(grid.Width * grid.Height, Mathf.Max(count, party.GetNumActivePartyMembers()));
        }

        private static void SaveCustomFormationPosition(FormationManager.Formation formation, int index, Vector3 position)
        {
            PartyManager party = PartyManager.Instance;
            if (installed && party != null && party.GetNumActivePrimaryPartyMembers() > NativeLimit &&
                index >= formation.PositionCount && index < party.GetNumActivePartyMembers())
            {
                while (formation.PositionCount < index)
                    formation.AddPosition(MovementFormationPosition(formation, formation.PositionCount));
                formation.AddPosition(position);
                return;
            }
            formation.SetFormationPosition(index, position);
        }

        private sealed class PortraitPresentation
        {
            internal readonly UIPartyPortraitBar Bar;
            private readonly UIPartyPortrait[] stock;
            private readonly UIPartyPortrait[] slots = new UIPartyPortrait[ExpandedLimit];
            private readonly List<GameObject> created = new List<GameObject>(ExpandedLimit - NativeLimit);
            private readonly Dictionary<Transform, Vector3> scales = new Dictionary<Transform, Vector3>();
            private readonly float stockWidth, stockSpacing;
            private readonly GameObject stockMarker;
            private GameObject lastMarker;
            private float currentScale = 1f;
            private bool wasUsingGamepad;

            internal PortraitPresentation(UIPartyPortraitBar bar)
            {
                Bar = bar;
                stock = (UIPartyPortrait[])PortraitsField.GetValue(bar);
                stockWidth = bar.PortraitWidth;
                stockSpacing = bar.Spacing;
                wasUsingGamepad = GameInput.UsingGamepad;
                UIConsole console = UIConsole.Instance;
                if (stock == null || stock.Length != NativeLimit || Array.Exists(stock, slot => slot == null) ||
                    bar.PartyPortrait == null || console == null || console.LastPartyPortraitMarker == null)
                    throw new InvalidOperationException("The native party portrait bar is unavailable or already modified.");
                stockMarker = console.LastPartyPortraitMarker;
                try
                {
                    Array.Copy(stock, slots, NativeLimit);
                    for (int index = NativeLimit; index < slots.Length; index++)
                    {
                        GameObject clone = NGUITools.AddChild(bar.gameObject, bar.PartyPortrait);
                        if (clone != null)
                            created.Add(clone);
                        UIPartyPortrait portrait = clone == null ? null : clone.GetComponent<UIPartyPortrait>();
                        if (portrait == null || portrait.StatusEffectStrip == null)
                            throw new InvalidOperationException("The expanded portrait template lacks its native controls.");
                        clone.SetActive(false);
                        slots[index] = portrait;
                    }
                    foreach (UIPartyPortrait slot in slots)
                        scales.Add(slot.transform, slot.transform.localScale);
                    PortraitsField.SetValue(bar, slots);
                }
                catch
                {
                    Restore();
                    throw;
                }
            }

            internal bool HasSlots => created.Count == ExpandedLimit - NativeLimit &&
                created[created.Count - 1] != null;

            internal void Fit(int count)
            {
                bool usingGamepad = GameInput.UsingGamepad;
                float scale = 1f;
                if (count > NativeLimit && Screen.height > 0)
                {
                    UIRoot root = Bar.GetComponentInParent<UIRoot>();
                    float viewportWidth = (root == null ? Screen.height : root.activeHeight) *
                        (float)Screen.width / Screen.height;
                    float occupied = stockWidth * count + stockSpacing * (count - 1);
                    if (occupied > 0f)
                    {
                        float available = usingGamepad ? viewportWidth * 0.82f : KeyboardPortraitWidth(viewportWidth);
                        scale = Mathf.Clamp(available / occupied, 0.1f, 1f);
                    }
                }
                bool deviceChanged = wasUsingGamepad != usingGamepad;
                wasUsingGamepad = usingGamepad;
                if (Mathf.Approximately(currentScale, scale) && !deviceChanged)
                    return;
                currentScale = scale;
                Bar.PortraitWidth = stockWidth * scale;
                Bar.Spacing = stockSpacing * scale;
                foreach (KeyValuePair<Transform, Vector3> slot in scales)
                {
                    if (slot.Key != null)
                        slot.Key.localScale = slot.Value * scale;
                }
                for (int index = 0; index < slots.Length; index++)
                {
                    Transform portrait = slots[index].transform;
                    Vector3 position = portrait.localPosition;
                    position.x = Bar.GetDesiredXPosition(index);
                    portrait.localPosition = position;
                }
            }

            private float KeyboardPortraitWidth(float viewportWidth)
            {
                int layer = Bar.gameObject.layer;
                UICamera ui = UICamera.FindCameraForLayer(layer);
                Camera camera = ui == null ? NGUITools.FindCameraForLayer(layer) : ui.cachedCamera;
                if (camera == null)
                    return viewportWidth * 0.31f;

                float start = camera.WorldToScreenPoint(Bar.transform.position).x;
                float unit = camera.WorldToScreenPoint(Bar.transform.TransformPoint(Vector3.right)).x - start;
                if (unit <= 0.001f)
                    return viewportWidth * 0.31f;

                // The keyboard command strip is centered and scales with display height.
                float keyboardSafeEdge = Screen.width * 0.5f - Screen.height * 0.25f;
                return Mathf.Max(0f, (keyboardSafeEdge - Mathf.Max(0f, start)) / unit);
            }

            internal void SyncMarker()
            {
                UIConsole console = UIConsole.Instance;
                if (console == null || Bar.ActivePortraitCount <= 0 || Bar.ActivePortraitCount > slots.Length)
                    return;
                var marker = slots[Bar.ActivePortraitCount - 1].StatusEffectStrip;
                if (marker != null && (console.LastPartyPortraitMarker == stockMarker ||
                    console.LastPartyPortraitMarker == lastMarker))
                {
                    lastMarker = marker.gameObject;
                    console.LastPartyPortraitMarker = lastMarker;
                }
            }

            internal void Restore()
            {
                if (Bar != null && ReferenceEquals(PortraitsField.GetValue(Bar), slots))
                {
                    Fit(0);
                    PortraitsField.SetValue(Bar, stock);
                }
                UIConsole console = UIConsole.Instance;
                if (console != null && lastMarker != null && console.LastPartyPortraitMarker == lastMarker)
                    console.LastPartyPortraitMarker = stockMarker;
                foreach (GameObject clone in created)
                {
                    if (clone == null)
                        continue;
                    clone.SetActive(false);
                    NGUITools.Destroy(clone);
                }
            }
        }

        private sealed class RosterPresentation
        {
            internal readonly UIPartyManagementParty Party;
            private readonly UIGrid grid;
            private readonly float cellWidth, cellHeight;
            private readonly int maximumPerLine;
            private readonly Vector3 position;
            private readonly Bounds stockCard;
            private readonly Dictionary<Transform, Vector3> scales = new Dictionary<Transform, Vector3>();

            internal RosterPresentation(UIPartyManagementParty party, UIGrid grid)
            {
                Party = party;
                this.grid = grid;
                cellWidth = grid.cellWidth;
                cellHeight = grid.cellHeight;
                maximumPerLine = grid.maxPerLine;
                position = grid.transform.localPosition;
                grid.Reposition();
                stockCard = CardBounds();
            }

            internal void Fit()
            {
                int count = Party.ActiveChildCount;
                const int columns = 7;
                int rows = (count + columns - 1) / columns;
                Bounds footprint = stockCard;
                float height = stockCard.size.y;
                // Include the hit target and surrounding frame in the fit. Textures alone
                // underestimate the native card, particularly at the bottom of row two.
                for (int index = 0; index < count; index++)
                {
                    GameObject clone = Party.GetClone(index);
                    if (clone == null)
                        continue;
                    Transform icon = clone.transform;
                    if (scales.TryGetValue(icon, out Vector3 stock))
                        icon.localScale = stock;
                    else
                        scales.Add(icon, icon.localScale);
                    var native = clone.GetComponent<UIPartyManagementIcon>();
                    if (native == null || native.Portrait == null)
                        continue;
                    Bounds portrait = NGUIMath.CalculateRelativeWidgetBounds(grid.transform, native.Portrait.transform);
                    Vector3 shift = stockCard.center - portrait.center;
                    footprint.Encapsulate(portrait.min + shift);
                    footprint.Encapsulate(portrait.max + shift);
                    if (native.Collider is BoxCollider box)
                    {
                        Vector3 half = box.size * 0.5f;
                        for (int corner = 0; corner < 8; corner++)
                        {
                            Vector3 local = box.center + new Vector3((corner & 1) == 0 ? -half.x : half.x,
                                (corner & 2) == 0 ? -half.y : half.y, (corner & 4) == 0 ? -half.z : half.z);
                            footprint.Encapsulate(grid.transform.InverseTransformPoint(box.transform.TransformPoint(local)) + shift);
                        }
                    }
                }
                float width = footprint.size.x;
                if (width <= 0f || height <= 0f || cellWidth <= 0f)
                    return;

                float stockSpan = stockCard.size.x + (NativeLimit - 1) * cellWidth;
                float inset = stockSpan * 0.018f;
                float rowGap = height * 0.052f;
                float usableHeight = height * 0.87f;
                float columnStride = (stockSpan - 2f * inset - width * 0.62f) / (columns - 1);
                float scale = Mathf.Min(0.62f, (columnStride - inset * 0.38f) / width,
                    (usableHeight - (rows - 1) * rowGap) / (rows * footprint.size.y));
                if (scale <= 0f)
                    return;
                for (int index = 0; index < count; index++)
                {
                    GameObject clone = Party.GetClone(index);
                    if (clone == null)
                        continue;
                    Transform icon = clone.transform;
                    icon.localScale = scales[icon] * scale;
                }
                float rowWidth = Mathf.Min(columns, count);
                grid.cellWidth = (stockSpan - 2f * inset - width * scale) / (rowWidth - 1f);
                grid.cellHeight = footprint.size.y * scale + rowGap;
                grid.maxPerLine = columns;
                grid.transform.localPosition = position;
                grid.Reposition();

                Bounds first = CardBounds();
                // Anchor in panel-local units. The native single row is below the
                // panel centre. A second row anchored to it crossed the Roster band.
                float panelCentre = stockCard.center.y + height * 0.265f;
                float centre = panelCentre + (rows - 1) * grid.cellHeight * 0.5f;
                Vector3 adjustment = new Vector3(stockCard.min.x + inset + (stockCard.min.x - footprint.min.x) * scale - first.min.x,
                    centre - first.center.y - (footprint.center.y - stockCard.center.y) * scale, 0f);
                Transform layout = grid.transform;
                layout.localPosition = position + layout.localRotation * Vector3.Scale(adjustment, layout.localScale);
            }

            private Bounds CardBounds()
            {
                GameObject clone = Party.GetClone(0);
                var icon = clone == null ? null : clone.GetComponent<UIPartyManagementIcon>();
                return icon?.Portrait != null
                    ? NGUIMath.CalculateRelativeWidgetBounds(grid.transform, icon.Portrait.transform)
                    : default;
            }

            internal void Restore()
            {
                foreach (KeyValuePair<Transform, Vector3> icon in scales)
                {
                    if (icon.Key != null)
                        icon.Key.localScale = icon.Value;
                }
                if (grid != null)
                {
                    grid.cellWidth = cellWidth;
                    grid.cellHeight = cellHeight;
                    grid.maxPerLine = maximumPerLine;
                    grid.transform.localPosition = position;
                    grid.Reposition();
                }
            }
        }
    }
}
