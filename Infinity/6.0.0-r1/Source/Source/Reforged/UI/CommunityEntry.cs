using Game;
using Game.GameData;
using Game.UI;
using UnityConsole.Reforged.Deadfire;
using UnityConsole.Reforged.Host;
using UnityEngine;
using Hub = InfinityToolkit.Hub;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private bool infinityCapturing;

        private float launcherHeight = 46f;

        // The native input gate queries this outside OnGUI. Use the last measured
        // size so drawing and click suppression agree, even with translated labels.
        private Rect CaptainLauncherBounds
        {
            get
            {
                Rect area = Hub.LauncherRect(Screen.width, Screen.height);
                if (area.width <= 0) return new Rect();
                area.height = Mathf.Max(area.height, launcherHeight);
                if (area.yMax + 16 > Screen.height) return new Rect();
                return area;
            }
        }
        private float CaptainNoticeTop => CaptainLauncherBounds.yMax + 8f;
        private float CaptainLootTop => CaptainNoticeTop +
            (walkNotice != null && Time.unscaledTime < nextWalkNotice ? 84f : 0f);

        private GUIContent CaptainLauncherContent()
        {
            var text = new GUIContent(L("overlay.launch", "Open Reforged") + " / Infinity Toolkit / " + Hub.PrimaryShortcut,
                L("captain.launch-help", "Infinity {0}  ·  Reforged {1}  ·  Both stick buttons", Hub.PrimaryShortcut, captainKeys.Menu));
            launcherHeight = Mathf.Max(46f, Mathf.Ceil(buttonStyle.CalcHeight(text, Hub.LauncherRect(Screen.width, Screen.height).width)) + 8f);
            return text;
        }

        private static bool InfinityChord(CaptainChord chord)
        {
            return CaptainChord.TryParse(Hub.PrimaryShortcut, out var primary) && chord.Equals(primary);
        }

        internal void ConnectInfinity()
        {
            Hub.OpenTools = LaunchCaptain;
            Hub.CloseTools = CloseCaptain;
            Hub.ToolsVisible = () => IsOpen;
            Hub.InputBlocked = InfinityBusy;
            Hub.GameFocused = () => Application.isFocused;
            Hub.MenuReady = ShouldShowCaptainLauncher;
        }

        // Drawing and the native input gate must agree. A tactical pause, a
        // dialogue or an inventory screen must never leave an invisible button.
        private bool ShouldShowCaptainLauncher()
        {
            if (!initialized || IsOpen || Hub.Visible || Hub.FeatureActive || !Application.isFocused)
                return false;
            var state = DeadfireParty.ReadState();
            if (state != DeadfirePartyState.Title && state != DeadfirePartyState.Ready)
                return false;
            var options = UIOptionsManager.Instance;
            bool visible = options != null && options.IsVisible;
            if (state == DeadfirePartyState.Ready && !visible) return false;
            var ui = UIWindowManager.Instance;
            WindowType? active = ui == null ? null : ui.GetActiveWindowType();
            if (state == DeadfirePartyState.Title)
                return !visible && (!active.HasValue || active == WindowType.General) && !InfinityBusy();
            return options.NormalSubWindow != null && options.InGame &&
                (!active.HasValue || active == WindowType.Options) && !InfinityBusy();
        }

        private void LaunchCaptain()
        {
            if (!Hub.Visible && !InfinityBusy()) requestLaunch();
        }

        private bool CanLeaveCaptain()
        {
            if (!IsOpen || CaptainTextEntry || pendingKey >= 0 || IsMoving || resizing || adjustingOpacity ||
                InfinityUnavailable() || freeBusy || toolBusy || expandedPartyBusy || expandedCheckBusy) return false;
            switch (section)
            {
                case Control.Extensions: return pending == null && proposedAward == null && pendingField == null;
                case Control.Party: return !CharacterPreviewOpen;
                case Control.Inventory: return !inventoryEdits.HasPreview && !reputationEdits.HasPreview &&
                    !ConfirmingInventoryTransfer && !toolRestore && toolBatch == null;
                case Control.Enchantments: return !enchantmentEdits.HasPreview && !InspectorConfirming;
                case Control.Travel: return !InTravelPreview;
                case Control.Ship: return !HasShipPreview;
                case Control.Story: return !InStoryPreview;
                case Control.Toolkit: return expandedPartyPreview == null && !expandedPartyRestorePreview &&
                    expandedCheckPreview == null && !expandedCheckRestorePreview;
                default: return true;
            }
        }

        private void CloseCaptain()
        {
            if (!CanLeaveCaptain()) return;
            if (CaptainChord.TryParse(Hub.PrimaryShortcut, out var primary))
                NativeInputGate.RememberShortcut(primary.Key);
            Close();
        }

        private void OpenInfinity() => featurePending = "Overview";

        private void OpenFeature(string name)
        {
            if (!CanLeaveCaptain()) return;
            Hub.ShowFeature(name);
            if (!Hub.FeatureActive) return;
            RememberCaptain(true);
            favoriteFocus = -1;
            featureExpanded = true;
            featureFocus = System.Array.IndexOf(featurePages, name);
            if (featureFocus < 0) featureFocus = 0;
            requestDeckReveal = true;
        }

        private void LeaveInfinity()
        {
            if (Hub.FeatureActive) Hub.LeaveFeature();
            ResumeCaptain();
            captainOrigin = null;
            featureFocus = -1;
            featurePending = null;
        }

        private bool DrawInfinity()
        {
            try { Hub.DrawPillars(); }
            finally
            {
                if (infinityCapturing != Hub.Visible)
                {
                    // Reuse the host's native mouse, keyboard and controller release mask.
                    if (!IsOpen) setGameplayBlocked(Hub.Visible);
                    infinityCapturing = Hub.Visible;
                }
            }
            return Hub.Visible;
        }

        private bool InfinityBusy() => IsOpen || InfinityUnavailable();

        private bool InfinityUnavailable()
        {
            if (this == null || !initialized || !Application.isFocused || CaptainCapturing ||
                NativeTyping() || GameState.IsLoading || GameState.IsInSceneTransition ||
                !CanShow(DeadfireParty.ReadState()) || DeadfireTravel.IsBusy || DeadfireCharacter.IsBusy)
                return true;
            var ui = UIWindowManager.Instance;
            if (ui != null && ui.GetActiveWindowType() == WindowType.MessageBox) return true;
            if (UIMainMenuManager.InMainMenu) return false;
            if (GameState.HasPendingMap || GameState.IsCutsceneOrConversationRunning() ||
                ScriptedInteraction.ActiveInteraction != null) return true;
            if (UIOptionsManager.Instance != null && UIOptionsManager.Instance.IsVisible) return false;
            return ui != null && !UIWindowManager.KeyInputAvailable;
        }
    }
}
