using System;
using System.Collections.Generic;
using System.Reflection;
using Game;
using Game.UI;
using HarmonyLib;
using UnityConsole.Reforged.Deadfire;
using UnityEngine;
using Clock = System.Diagnostics.Stopwatch;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private bool panReady, zoomReady, responseReady, scrollReady, witnessReady;
        private int panEase, zoomEase;
        private float manualZoomUntil;
        private SyncCameraOrthoSettings manualZoom;
        private float manualZoomTarget;
        private static readonly int[] EaseMs = { 0, 70, 130, 200 };
        private struct EaseSnapshot
        {
            internal bool Edited;
            internal float Old, Applied;
        }

        private bool Observe(Type type, string method, string prefix = null, string postfix = null,
            string finalizer = null, params Type[] signature)
        {
            try
            {
                MethodInfo target = AccessTools.DeclaredMethod(type, method, signature.Length == 0 ? null : signature);
                if (target == null) return false;
                HarmonyMethod Hook(string name) => name == null ? null : new HarmonyMethod(typeof(OverlayWindow), name);
                exploreOwner.Patch(target, prefix: Hook(prefix), postfix: Hook(postfix), finalizer: Hook(finalizer));
                explorationHooks.Add(target);
                return true;
            }
            catch (Exception error)
            {
                Debug.LogWarning("Reforged optional observation unavailable. " + method + " " + error.GetType().Name);
                return false;
            }
        }

        private void InstallFieldTools()
        {
            panReady = cameraFree != null && Observe(typeof(CameraControl), "HandlePanCamera", nameof(PanBegin),
                null, nameof(PanEnd));
            zoomReady = cameraFree != null && Observe(typeof(SyncCameraOrthoSettings), "SetZoomLevelDelta",
                null, nameof(ZoomIntent)) && Observe(typeof(SyncCameraOrthoSettings), "Update", nameof(ZoomBegin),
                null, nameof(ZoomEnd));
            responseReady = Observe(typeof(UIConversationResponse), "SelectResponse", nameof(ChoiceBegin)) &&
                Observe(typeof(UIConversationBox), "FillContent", null, nameof(ContentFilled));
            scrollReady = Observe(typeof(UIConversationResponses), "ScrollToAnswer", nameof(ScrollBegin), nameof(ScrollEnd));
            witnessReady = Observe(typeof(Player), "ObjectClicked", nameof(GuardContainer), null, null, typeof(Usable));
        }

        // Exponential settling maintains a constant response time despite varying frame intervals.
        // Unity clamps the original strength * dt when it reaches one, so a long frame can snap.
        internal static float StrengthForFrame(int milliseconds, float seconds, float baseline)
        {
            if (milliseconds < 1 || !(seconds > 0f) || seconds >= 0.25f || !(baseline > 0f) ||
                float.IsNaN(seconds) || float.IsInfinity(baseline)) return baseline;
            return (float)((1d - Math.Exp(-1000d * seconds / milliseconds)) / seconds);
        }

        private bool ManualCamera(CameraControl camera)
        {
            return GameState.IsMainThread && !IsOpen && Application.isFocused && ExplorationSession &&
                GameState.NumSceneLoads == explorationScene && CaptainRules.Local &&
                camera != null && camera == CameraControl.Instance && cameraFree != null &&
                cameraFree(camera) && !camera.FollowingSpline && !camera.InterpolatingToTarget &&
                !ownsFollow && !GameState.PlayerCharacter.BlockPlayerInput && !NativeTyping() &&
                GameState.Instance?.CurrentMap != null && !GameState.Instance.CurrentMap.IsSeaMap &&
                !GameState.Instance.CurrentMap.IsWorldMap() && !InGameUIManager.MouseOverUIBlockScroll;
        }

        private static void PanBegin(CameraControl __instance, ref float ___PanDirectionLerpStrength,
            out EaseSnapshot __state)
        {
            __state = default;
            var self = navigator;
            if (self == null || self.panEase == 0) return;
            try
            {
                if (!self.ManualCamera(__instance)) return;
                ApplyEase(ref ___PanDirectionLerpStrength, self.panEase, TimeController.SmoothUnscaledDeltaTime, out __state);
            }
            catch (Exception) { self.panEase = 0; }
        }
        private static void PanEnd(ref float ___PanDirectionLerpStrength, EaseSnapshot __state)
        {
            RestoreEase(ref ___PanDirectionLerpStrength, __state);
        }
        private static void ZoomIntent(SyncCameraOrthoSettings __instance)
        {
            var self = navigator;
            if (self == null || self.zoomEase == 0) return;
            try
            {
                var camera = CameraControl.Instance;
                if (!self.ManualCamera(camera) || camera.SyncSettings != __instance) return;
                self.manualZoom = __instance;
                self.manualZoomTarget = __instance.GetZoomLevel();
                self.manualZoomUntil = Time.unscaledTime + 1.25f;
            }
            catch (Exception) { self.zoomEase = 0; }
        }

        private static void ZoomBegin(SyncCameraOrthoSettings __instance, ref float ___ZoomLerpStrength,
            out EaseSnapshot __state)
        {
            __state = default;
            var self = navigator;
            if (self == null || self.zoomEase == 0 || self.manualZoom != __instance) return;
            try
            {
                if (Time.unscaledTime >= self.manualZoomUntil || !self.ManualCamera(CameraControl.Instance) ||
                    !Mathf.Approximately(__instance.GetZoomLevel(), self.manualZoomTarget))
                {
                    self.manualZoom = null;
                    return;
                }
                ApplyEase(ref ___ZoomLerpStrength, self.zoomEase, TimeController.UnscaledDeltaTime, out __state);
            }
            catch (Exception) { self.zoomEase = 0; }
        }
        private static void ZoomEnd(ref float ___ZoomLerpStrength, EaseSnapshot __state)
        {
            RestoreEase(ref ___ZoomLerpStrength, __state);
        }
        private static void ApplyEase(ref float raw, int index, float dt, out EaseSnapshot snapshot)
        {
            float value = StrengthForFrame(EaseMs[index], dt, raw);
            snapshot = new EaseSnapshot { Edited = raw != value, Old = raw, Applied = value };
            raw = value;
        }
        private static void RestoreEase(ref float raw, EaseSnapshot snapshot)
        {
            if (snapshot.Edited && raw == snapshot.Applied) raw = snapshot.Old;
        }

        private readonly LatencySeries voicedChoices = new LatencySeries(), quietChoices = new LatencySeries();
        private bool samplingDialogue, filterScroll, selectionVoiced;
        private long choiceAt, responseAt, previousScrollTicks;
        private int choiceCount, abandoned, responseFrame, previousScrollFrame = -1, repeatedScrolls;
        private Component previousNavigation;
        private UIConversationResponses previousResponses;
        private Vector3 previousPosition;
        private Transform previousParent;
        private UIConversationBox responseBox;
        private FlowChartPlayer choiceFlow;
        private int contentGeneration, previousGeneration;

        // Rolling samples only. Never collect dialogue text, speaker names, save IDs or typed choices.
        internal sealed class LatencySeries
        {
            private readonly double[] samples = new double[64];
            private int head;
            internal int Count { get; private set; }
            internal int Stalls { get; private set; }
            internal double Peak { get; private set; }
            internal double P95 { get; private set; }
            internal void Clear() { Count = head = Stalls = 0; Peak = P95 = 0; }
            internal void Add(double ms)
            {
                if (!(ms >= 0) || double.IsInfinity(ms)) return;
                samples[head] = ms;
                head = (head + 1) % samples.Length;
                Count = Math.Min(Count + 1, samples.Length);
                var sorted = new double[Count];
                Array.Copy(samples, sorted, Count);
                Array.Sort(sorted);
                Peak = sorted[Count - 1];
                P95 = sorted[(int)Math.Ceiling(0.95 * Count) - 1];
                Stalls = 0;
                foreach (double value in sorted) if (value > 50) Stalls++;
            }
        }

        private static void ChoiceBegin(UIConversationResponses ___m_parent)
        {
            var self = navigator;
            if (self == null || !self.samplingDialogue || !GameState.IsMainThread || ___m_parent == null) return;
            try
            {
                if (!self.ExplorationSession || self.IsOpen) return;
                var flow = ___m_parent.ActiveFlowChart;
                if (flow == null || ___m_parent.ActiveConversation == null) return;
                if (self.choiceAt != 0) self.abandoned++;
                self.DropChoice();
                self.choiceFlow = flow;
                self.choiceAt = Clock.GetTimestamp();
                self.choiceCount++;
                self.selectionVoiced = ___m_parent.ActiveConversation.IsVOPlaying(flow);
            }
            catch (Exception) { self.samplingDialogue = false; self.DropChoice(); }
        }

        private static void ContentFilled(UIConversationBox __instance, FlowChartPlayer __0)
        {
            var self = navigator;
            if (self == null || !GameState.IsMainThread) return;
            self.contentGeneration++;
            if (!self.samplingDialogue || self.choiceAt == 0 || !ReferenceEquals(self.choiceFlow, __0) ||
                self.responseAt != 0 || __instance == null) return;
            try
            {
                self.responseFrame = Time.frameCount;
                self.responseAt = Clock.GetTimestamp();
                self.responseBox = __instance;
                if (__0.CurrentFlowChart is Conversation dialogue && dialogue.IsVOPlaying(__0)) self.selectionVoiced = true;
            }
            catch (Exception) { self.DropChoice(); self.abandoned++; }
        }

        private void DropChoice()
        {
            choiceAt = responseAt = 0;
            responseBox = null;
            choiceFlow = null;
            selectionVoiced = false;
        }

        private void CheckResponse()
        {
            if (choiceAt == 0) return;
            long now = Clock.GetTimestamp();
            if (now - choiceAt > 15L * Clock.Frequency || !Application.isFocused || IsOpen)
            {
                abandoned++;
                DropChoice();
                return;
            }
            if (responseAt == 0 || Time.frameCount == responseFrame) return;
            if (responseBox != null && responseBox.gameObject.activeInHierarchy)
                (selectionVoiced ? voicedChoices : quietChoices).Add((now - choiceAt) * 1000.0 / Clock.Frequency);
            else abandoned++;
            DropChoice();
        }

        // A costly duplicate focus request within the same frame can repeat the full
        // descendant widget bounds scan. Never suppress a changed target or a redraw.
        private static bool ScrollBegin(UIConversationResponses __instance, Component __0, bool __1, out long __state)
        {
            __state = 0;
            var self = navigator;
            if (self == null || !self.filterScroll || !GameState.IsMainThread) return true;
            if (!__1 || __0 == null) { self.previousScrollFrame = -1; return true; }
            try
            {
                var parent = __0.transform.parent;
                if (parent == null || !self.ExplorationSession || self.IsOpen) return true;
                if (self.previousScrollFrame == Time.frameCount && self.previousNavigation == __0 &&
                    self.previousResponses == __instance && self.previousParent == parent &&
                    self.previousGeneration == self.contentGeneration && self.previousPosition == parent.position &&
                    self.previousScrollTicks >= Math.Max(1L, Clock.Frequency / 2000L))
                {
                    self.repeatedScrolls++;
                    return false;
                }
                __state = Clock.GetTimestamp();
            }
            catch (Exception) { self.filterScroll = false; }
            return true;
        }

        private static void ScrollEnd(UIConversationResponses __instance, Component __0, long __state)
        {
            var self = navigator;
            if (__state == 0 || self == null || __0 == null || !self.filterScroll) return;
            try
            {
                self.previousScrollTicks = Clock.GetTimestamp() - __state;
                self.previousScrollFrame = Time.frameCount;
                self.previousResponses = __instance;
                self.previousNavigation = __0;
                self.previousParent = __0.transform.parent;
                self.previousGeneration = self.contentGeneration;
                if (self.previousParent != null) self.previousPosition = self.previousParent.position;
            }
            catch (Exception) { self.filterScroll = false; }
        }

        private void ResetSignals()
        {
            previousNavigation = null;
            previousParent = null;
            previousResponses = null;
            previousScrollFrame = -1;
            previousScrollTicks = 0;
            DropChoice();
            quietChoices.Clear();
            voicedChoices.Clear();
            choiceCount = abandoned = repeatedScrolls = 0;
        }
    }
}
