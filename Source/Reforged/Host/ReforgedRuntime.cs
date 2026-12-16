using System;
using System.Globalization;
using GripDigital.VirtualMouse;
using HarmonyLib;
using UnityConsole.Reforged.Deadfire;
using UnityConsole.Reforged.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UnityConsole.Reforged.Host
{
    internal sealed class ReforgedRuntime
    {
        internal const string PluginId = "unityconsole.reforged";
        internal const string LeaseKey = "unityconsole.reforged.owner";

        [Flags]
        private enum ControllerNavigation
        {
            None = 0,
            Up = 1 << 0,
            Down = 1 << 1,
            Left = 1 << 2,
            Right = 1 << 3,
            Accept = 1 << 4,
            Back = 1 << 5,
            NextCategory = 1 << 6,
            PreviousCategory = 1 << 7
        }

        internal OverlayWindow Overlay { get; private set; }
        internal bool IsCapturingGameInput => inputGate != null && inputGate.CapturesGameInput;
        internal bool OwnsLease => ownsLease;

        private readonly string leaseToken = Guid.NewGuid().ToString("N");
        private readonly GameObject componentOwner;
        private readonly ReforgedLoader loader;
        private readonly string configurationPath;
        private readonly Func<string> readPosition;
        private readonly Action<string> writePosition;
        private readonly Func<float> readOpacity;
        private readonly Action<float> writeOpacity;
        private readonly Func<bool> readShortcuts;
        private readonly Action<bool> writeShortcuts;
        private readonly Action<string> info, warning, errorLog;
        private readonly Action onReady, onStopped;
        private string admittedVersion;
        private NativeInputGate inputGate;
        private bool ownsLease, achievementPatchesStarted, shipCapacityStarted, priorControllerChord;
        private ControllerNavigation priorControllerNavigation;

        internal ReforgedRuntime(GameObject componentOwner, ReforgedLoader loader, string configurationPath,
            Func<string> readPosition, Action<string> writePosition, Func<float> readOpacity, Action<float> writeOpacity,
            Func<bool> readShortcuts, Action<bool> writeShortcuts,
            Action<string> info, Action<string> warning, Action<string> errorLog, Action onReady, Action onStopped)
        {
            this.componentOwner = componentOwner;
            this.loader = loader;
            this.configurationPath = configurationPath;
            this.readPosition = readPosition;
            this.writePosition = writePosition;
            this.readOpacity = readOpacity;
            this.writeOpacity = writeOpacity;
            this.readShortcuts = readShortcuts;
            this.writeShortcuts = writeShortcuts;
            this.info = info;
            this.warning = warning;
            this.errorLog = errorLog;
            this.onReady = onReady;
            this.onStopped = onStopped;
        }

        internal bool Start()
        {
            if (ownsLease)
                return true;

            try
            {
                admittedVersion = HostCompatibility.Verify(loader);
                if (!AcquireLease())
                    throw new InvalidOperationException("Another Reforged host already owns this game process.");

                try
                {
                    DeadfireAchievements.Initialize(new Harmony(PluginId + ".achievements"));
                    achievementPatchesStarted = true;
                }
                catch (Exception error)
                {
                    warning("Reforged's independent cheat settings are unavailable: " + error.GetBaseException().Message);
                }

                info("REFORGED_HOST_ADMITTED loader=" + loader + " activation=" + leaseToken);
                return true;
            }
            catch (Exception error)
            {
                errorLog("Reforged host refused: " + error.GetBaseException().Message);
                Shutdown();
                return false;
            }
        }

        internal bool TryOpenOverlay()
        {
            if (Overlay == null || inputGate == null)
                return false;
            return Overlay.TryOpen();
        }

        internal void CloseOverlay()
        {
            if (Overlay != null)
                Overlay.Close();
        }

        internal void Tick()
        {
            if (!ownsLease)
                return;

            string phase = "world-map session";
            try
            {
                DeadfireMapTraversal.AdvanceSession();
                phase = "scripted duel";
                DeadfireShipDuel.RefreshProtection();
                phase = "input";
                if (inputGate == null)
                {
                    DeadfirePartyState state = DeadfireParty.ReadState();
                    // MouseInput captures this native singleton in its static initializer during patching.
                    if ((state != DeadfirePartyState.Title && state != DeadfirePartyState.Ready) || VirtualMouse.Instance == null)
                        return;

                    InitializeOverlay();
                    return;
                }

                if (Overlay == null)
                {
                    Shutdown();
                    return;
                }

                inputGate.AdvanceRelease();

                bool controllerChord = inputGate.ControllerHeld(GamepadButton.LeftStick) &&
                    inputGate.ControllerHeld(GamepadButton.RightStick);
                bool controllerToggle = controllerChord && !priorControllerChord;
                priorControllerChord = controllerChord;

                bool keyboardToggle = NativeInputGate.KeyboardPressed(KeyCode.F8) &&
                    (NativeInputGate.KeyboardHeld(KeyCode.LeftControl) || NativeInputGate.KeyboardHeld(KeyCode.RightControl));
                if (controllerToggle || keyboardToggle)
                {
                    if (Overlay.IsOpen)
                        CloseOverlay();
                    else
                        TryOpenOverlay();
                    return;
                }

                if (Overlay.IsOpen)
                    NavigateFromCurrentInput();
                else if (Overlay.GameplayShortcutsEnabled && !inputGate.CapturesGameInput &&
                    (NativeInputGate.KeyboardHeld(KeyCode.LeftControl) || NativeInputGate.KeyboardHeld(KeyCode.RightControl)) &&
                    (NativeInputGate.KeyboardHeld(KeyCode.LeftAlt) || NativeInputGate.KeyboardHeld(KeyCode.RightAlt)))
                {
                    for (int key = 0; key <= 9; key++)
                    {
                        if (!NativeInputGate.KeyboardPressed((KeyCode)((int)KeyCode.Alpha0 + key)))
                            continue;
                        int action = ToolkitProfile.Current.Action(key);
                        if (action != 0 && !ToolkitProfile.Conflict(key))
                            Overlay.PreviewGameplayShortcut(action);
                        break;
                    }
                }
            }
            catch (Exception error)
            {
                Exception failure = error.GetBaseException();
                var method = failure.TargetSite;
                string location = method?.DeclaringType == null ? string.Empty : $" at {method.DeclaringType.Name}.{method.Name}";
                errorLog($"Reforged input released after {failure.GetType().Name} during {phase}{location}.");
                Shutdown();
            }
        }

        private void InitializeOverlay()
        {
            var gate = new NativeInputGate(() => Overlay != null && !Overlay.IsOpen && Overlay.IsPointerOverLauncher);
            inputGate = gate;
            gate.Install();
            try
            {
                shipCapacityStarted = true;
                DeadfireShipCapacity.Initialize(new Harmony(PluginId + ".shipcapacity"), configurationPath);
            }
            catch (Exception error)
            {
                ReleaseShipCapacity();
                warning("Reforged ship capacity is unavailable: " + error.GetBaseException().Message);
            }
            ToolkitProfile.Initialize(configurationPath);
            try
            {
                ToolkitRules.Install(new Harmony(PluginId + ".toolkit"));
            }
            catch (Exception error)
            {
                ToolkitRules.Shutdown();
                warning("Reforged gameplay overrides unavailable. " + error.GetBaseException().Message);
            }
            try
            {
                DeadfireExpandedParty.Initialize(new Harmony(PluginId + ".expandedparty"));
            }
            catch (Exception error)
            {
                warning("Reforged party expansion unavailable. " + error.GetBaseException().Message);
            }
            ExpandedBanter.Install();
            ExpandedBanterDialogue.Install();
            Overlay = componentOwner.AddComponent<OverlayWindow>();
            Overlay.Initialize(ReadPosition(), PersistPosition, enabled =>
            {
                if (enabled)
                    priorControllerNavigation = ReadControllerNavigation();
                gate.SetModal(enabled);
            }, TryOpenOverlay, readOpacity(), writeOpacity);
            Overlay.InitializeGameplayShortcuts(readShortcuts(), writeShortcuts);

            SceneManager.activeSceneChanged += OnActiveSceneChanged;
            onReady();
            info("REFORGED_HOST_READY loader=" + loader + " activation=" + leaseToken);
            info("Reforged overlay ready for Deadfire " + admittedVersion + ".");
        }

        private void NavigateFromCurrentInput()
        {
            ControllerNavigation held = ReadControllerNavigation();
            ControllerNavigation pressed = held & ~priorControllerNavigation;
            priorControllerNavigation = held;
            if (Overlay.EditingToolkit && pressed == ControllerNavigation.None)
            {
                if (NativeInputGate.KeyboardPressed(KeyCode.Return) ||
                    NativeInputGate.KeyboardPressed(KeyCode.KeypadEnter) ||
                    NativeInputGate.KeyboardPressed(KeyCode.Escape))
                    Overlay.FinishToolkitEdit();
                return;
            }

            if ((pressed & ControllerNavigation.Back) != 0 || NativeInputGate.KeyboardPressed(KeyCode.Escape))
                Overlay.Navigate(OverlayNavigation.Back);
            else if ((pressed & ControllerNavigation.Accept) != 0 ||
                NativeInputGate.KeyboardPressed(KeyCode.Return) || NativeInputGate.KeyboardPressed(KeyCode.KeypadEnter))
                Overlay.Navigate(OverlayNavigation.Accept);
            else if ((pressed & ControllerNavigation.Up) != 0 || NativeInputGate.KeyboardPressed(KeyCode.UpArrow))
                Overlay.Navigate(OverlayNavigation.Up);
            else if ((pressed & ControllerNavigation.Down) != 0 || NativeInputGate.KeyboardPressed(KeyCode.DownArrow))
                Overlay.Navigate(OverlayNavigation.Down);
            else if ((pressed & ControllerNavigation.Left) != 0 || NativeInputGate.KeyboardPressed(KeyCode.LeftArrow))
                Overlay.Navigate(OverlayNavigation.Left);
            else if ((pressed & ControllerNavigation.Right) != 0 || NativeInputGate.KeyboardPressed(KeyCode.RightArrow))
                Overlay.Navigate(OverlayNavigation.Right);
            else if ((pressed & ControllerNavigation.NextCategory) != 0 || NativeInputGate.KeyboardPressed(KeyCode.PageDown))
                Overlay.Navigate(OverlayNavigation.NextCategory);
            else if ((pressed & ControllerNavigation.PreviousCategory) != 0 || NativeInputGate.KeyboardPressed(KeyCode.PageUp))
                Overlay.Navigate(OverlayNavigation.PreviousCategory);
        }

        private ControllerNavigation ReadControllerNavigation()
        {
            ControllerNavigation held = ControllerNavigation.None;
            if (inputGate.ControllerHeld(GamepadButton.Up)) held |= ControllerNavigation.Up;
            if (inputGate.ControllerHeld(GamepadButton.Down)) held |= ControllerNavigation.Down;
            if (inputGate.ControllerHeld(GamepadButton.Left)) held |= ControllerNavigation.Left;
            if (inputGate.ControllerHeld(GamepadButton.Right)) held |= ControllerNavigation.Right;
            if (inputGate.ControllerHeld(GamepadButton.Action1)) held |= ControllerNavigation.Accept;
            if (inputGate.ControllerHeld(GamepadButton.Action2)) held |= ControllerNavigation.Back;
            if (inputGate.ControllerHeld(GamepadButton.RightBumper)) held |= ControllerNavigation.NextCategory;
            if (inputGate.ControllerHeld(GamepadButton.LeftBumper)) held |= ControllerNavigation.PreviousCategory;
            return held;
        }

        private Vector2 ReadPosition()
        {
            string[] parts = (readPosition() ?? string.Empty).Split(',');
            if (parts.Length == 2 &&
                float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float x) &&
                float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float y) &&
                IsFinite(x) && IsFinite(y))
                return new Vector2(x, y);

            return new Vector2(float.NaN, float.NaN);
        }

        private void PersistPosition(Vector2 position)
        {
            if (!IsFinite(position.x) || !IsFinite(position.y))
                return;

            try
            {
                writePosition(position.x.ToString("R", CultureInfo.InvariantCulture) +
                    "," + position.y.ToString("R", CultureInfo.InvariantCulture));
            }
            catch (Exception error)
            {
                warning("Reforged could not persist its window position: " + error.GetType().Name);
            }
        }

        private static bool IsFinite(float number) => !float.IsNaN(number) && !float.IsInfinity(number);

        private void OnActiveSceneChanged(Scene previous, Scene current)
        {
            try
            {
                CloseOverlay();
                DeadfireShipDuel.ResetProtection();
                if (current.name == "MainMenu" || DeadfireParty.ReadState() == DeadfirePartyState.Title)
                    DeadfireMapTraversal.Reset();
            }
            catch (Exception error)
            {
                errorLog("Reforged input released after a scene transition: " + error.GetType().Name);
                Shutdown();
            }
        }

        internal void Shutdown()
        {
            bool wasOwner = ownsLease;
            SceneManager.activeSceneChanged -= OnActiveSceneChanged;
            try
            {
                CloseOverlay();
            }
            catch (Exception error)
            {
                warning("Reforged window cleanup failed: " + error.GetType().Name);
            }

            ReleaseShipCapacity();
            if (wasOwner)
            {
                foreach (Action stop in new Action[] { ExpandedBanterDialogue.Shutdown, ExpandedBanter.Shutdown,
                    DeadfireExpandedParty.Shutdown, ToolkitRules.Shutdown })
                {
                    try { stop(); }
                    catch (Exception error) { warning("Reforged cleanup failed in " + stop.Method.DeclaringType.Name + " " + error.GetType().Name); }
                }
                DeadfireMapTraversal.Reset();
                DeadfireShipDuel.ResetProtection();
            }
            if (achievementPatchesStarted)
            {
                achievementPatchesStarted = false;
                try { DeadfireAchievements.Shutdown(); }
                catch (Exception error)
                {
                    warning("Reforged achievement-patch cleanup failed: " + error.GetType().Name);
                }
            }
            try
            {
                inputGate?.Dispose();
            }
            catch (Exception error)
            {
                warning("Reforged input-patch cleanup failed: " + error.GetType().Name);
            }
            finally
            {
                inputGate = null;
                OverlayWindow window = Overlay;
                Overlay = null;
                try
                {
                    if (window != null)
                    {
                        window.enabled = false;
                        UnityEngine.Object.Destroy(window);
                    }
                }
                catch (Exception error)
                {
                    warning("Reforged component cleanup failed: " + error.GetType().Name);
                }
                admittedVersion = null;
                priorControllerChord = false;
                priorControllerNavigation = ControllerNavigation.None;
                ReleaseLease();
                if (wasOwner)
                {
                    onStopped();
                    info("REFORGED_HOST_STOPPED loader=" + loader + " activation=" + leaseToken);
                }
            }
        }

        private void ReleaseShipCapacity()
        {
            if (!shipCapacityStarted)
                return;
            shipCapacityStarted = false;
            try { DeadfireShipCapacity.Shutdown(); }
            catch (Exception error)
            {
                warning("Reforged ship-capacity cleanup failed: " + error.GetType().Name);
            }
        }

        private bool AcquireLease()
        {
            AppDomain domain = AppDomain.CurrentDomain;
            lock (domain)
            {
                if (domain.GetData(LeaseKey) != null)
                    return false;
                domain.SetData(LeaseKey, leaseToken);
                ownsLease = true;
                return true;
            }
        }

        private void ReleaseLease()
        {
            if (!ownsLease)
                return;
            AppDomain domain = AppDomain.CurrentDomain;
            lock (domain)
            {
                if (string.Equals(domain.GetData(LeaseKey) as string, leaseToken, StringComparison.Ordinal))
                    domain.SetData(LeaseKey, null);
                ownsLease = false;
            }
        }
    }
}
