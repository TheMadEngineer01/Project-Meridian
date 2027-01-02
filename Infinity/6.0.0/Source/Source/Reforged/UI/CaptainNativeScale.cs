using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        // Keep NGUI's own activeHeight and pixelSizeAdjustment in sync. Never scale
        // individual panels, fonts, camera matrices, collider bounds or pointer input.
        private sealed class NativeRootSize
        {
            internal UIRoot Root;
            internal UIRoot.Scaling OriginalStyle;
            internal int OriginalHeight, OwnedHeight;
            internal int Minimum, Maximum;
            internal bool StillOwned => Root != null && (int)Root.scalingStyle == 1 && Root.manualHeight == OwnedHeight;
        }

        // 0 is the native baseline. Live changes are intentionally session-only.
        private static readonly int[] CaptainScalePercent = { 0, -1, 85, 90, 95, 105, 110, 115, 120 };
        private readonly List<NativeRootSize> nativeRoots = new List<NativeRootSize>();
        private int nativeScaleChoice, lastScaleWidth, lastScaleHeight;
        private float scaleRefresh;
        private bool scaleConflict;
        private int refreshAnchors = -1;

        // Let the native root apply its scale before the layout manager's next late pass.
        // Request one recomputation per size change. A recurring dirty mark would be costly.
        private void RefreshNativeAnchors()
        {
            refreshAnchors = -1;
            try
            {
                var layout = Game.UI.UILayoutManager.Instance;
                if (layout != null) layout.DirtyAll();
            }
            catch (Exception error)
            {
                Debug.LogWarning("Reforged could not refresh game panel positions. " + error.GetType().Name);
            }
        }

        internal static int CaptainRootHeight(int baseline, int width, int height, int percent)
        {
            if (width <= 0 || height <= 0 || baseline <= 0 || percent == 0) return baseline;
            // Retain the native workspace if it is already smaller than the usual floor.
            // Narrow screens need additional vertical units to keep the HUD reachable.
            int floor = Math.Min(baseline, Math.Max(720, (int)Math.Ceiling(1280d * height / width)));
            double scale = percent < 0 ? Math.Max(0.85, Math.Min(1.20, Math.Min(width / 1920d, height / 1080d)))
                                       : percent / 100d;
            return Math.Max(floor, (int)Math.Round(baseline / scale));
        }

        private static int OriginalHeight(NativeRootSize saved)
        {
            if ((int)saved.OriginalStyle == 1) return saved.OriginalHeight;
            return Mathf.Clamp(Screen.height, saved.Minimum, saved.Maximum);
        }

        private void ChangeNativeScale(int direction)
        {
            nativeScaleChoice = (nativeScaleChoice + direction + CaptainScalePercent.Length) % CaptainScalePercent.Length;
            scaleConflict = false;
            if (nativeScaleChoice == 0) ResetNativeInterface();
            else
            {
                scaleRefresh = 0;
                TickInterfaceScale();
            }
        }

        internal void TickInterfaceScale()
        {
            if (refreshAnchors >= 0 && Time.frameCount != refreshAnchors) RefreshNativeAnchors();
            if (nativeScaleChoice == 0 || Screen.width <= 0 || Screen.height <= 0 ||
                (Screen.width == lastScaleWidth && Screen.height == lastScaleHeight && Time.unscaledTime < scaleRefresh))
                return;
            try
            {
                lastScaleWidth = Screen.width;
                lastScaleHeight = Screen.height;
                scaleRefresh = Time.unscaledTime + 0.25f;
                for (int i = nativeRoots.Count - 1; i >= 0; --i)
                {
                    NativeRootSize saved = nativeRoots[i];
                    if (saved.Root == null) { nativeRoots.RemoveAt(i); continue; }
                    if (!saved.StillOwned)
                    {
                        // If another owner takes over, yield all remaining roots as a unit.
                        scaleConflict = true;
                        ResetNativeInterface();
                        return;
                    }
                }
                List<UIRoot> roots = UIRoot.list;
                if (roots == null) return;
                for (int i = 0; i < roots.Count; ++i)
                {
                    UIRoot root = roots[i];
                    if (root == null || !root.isActiveAndEnabled || root.activeHeight <= 0) continue;
                    NativeRootSize saved = null;
                    for (int j = 0; j < nativeRoots.Count; ++j)
                        if (nativeRoots[j].Root == root) { saved = nativeRoots[j]; break; }
                    if (saved == null)
                    {
                        saved = new NativeRootSize {
                            Root = root, OriginalStyle = root.scalingStyle, OriginalHeight = root.manualHeight,
                            Minimum = root.minimumHeight, Maximum = root.maximumHeight
                        };
                        nativeRoots.Add(saved);
                    }
                    int before = saved.OwnedHeight;
                    saved.OwnedHeight = CaptainRootHeight(OriginalHeight(saved), lastScaleWidth, lastScaleHeight,
                        CaptainScalePercent[nativeScaleChoice]);
                    if (before != saved.OwnedHeight) refreshAnchors = Time.frameCount;
                    root.manualHeight = saved.OwnedHeight;
                    root.scalingStyle = (UIRoot.Scaling)1;
                }
                // UIRoot.Update applies the transform on the native update pass.
            }
            catch (Exception error)
            {
                scaleConflict = true;
                Debug.LogWarning("Reforged restored the native interface. " + error.GetType().Name);
                ResetNativeInterface();
            }
        }

        internal void ResetNativeInterface()
        {
            nativeScaleChoice = 0;
            for (int i = nativeRoots.Count - 1; i >= 0; --i)
            {
                NativeRootSize saved = nativeRoots[i];
                if (!saved.StillOwned) continue;
                refreshAnchors = Time.frameCount;
                saved.Root.manualHeight = saved.OriginalHeight;
                saved.Root.scalingStyle = saved.OriginalStyle;
            }
            nativeRoots.Clear();
        }

        private string NativeScaleLabel()
        {
            if (scaleConflict) return L("captain.scale.conflict", "Native · another interface setting changed");
            if (nativeScaleChoice == 0) return L("captain.scale.native", "Native");
            string preset = nativeScaleChoice == 1 ? L("captain.scale.auto", "Automatic") :
                L("appearance.percent", "{0}%", CaptainScalePercent[nativeScaleChoice]);
            if (nativeRoots.Count == 0) return preset;
            NativeRootSize first = nativeRoots[0];
            if (first.OwnedHeight <= 0) return preset;
            int effective = Mathf.RoundToInt(100f * OriginalHeight(first) / first.OwnedHeight);
            return L("captain.scale.live", "{0} · effective {1}%", preset, effective);
        }
    }
}
