using BepInEx;
using BepInEx.Configuration;
using UnityConsole.Reforged.UI;
using UnityEngine;

namespace UnityConsole.Reforged.Host
{
    [BepInPlugin(PluginId, "Unity Console: Reforged — The Captain’s Toolkit", "6.0.0")]
    [DefaultExecutionOrder(-500)]
    public sealed class ReforgedBepInExHost : BaseUnityPlugin
    {
        public const string PluginId = ReforgedRuntime.PluginId;

        public static ReforgedBepInExHost Current { get; private set; }
        public OverlayWindow Overlay => runtime?.Overlay;
        public bool IsCapturingGameInput => runtime?.IsCapturingGameInput ?? false;

        private ReforgedRuntime runtime;
        private ConfigEntry<string> windowPosition;
        private ConfigEntry<float> windowOpacity;
        private ConfigEntry<bool> gameplayShortcuts;

        private void OnEnable()
        {
            if (runtime?.OwnsLease == true)
                return;
            runtime = new ReforgedRuntime(gameObject, ReforgedLoader.BepInEx, Config.ConfigFilePath,
                ReadWindowPosition, SaveWindowPosition, ReadWindowOpacity, SaveWindowOpacity, ReadShortcuts, SaveShortcuts,
                Logger.LogInfo, Logger.LogWarning, Logger.LogError,
                () => Current = this, ClearCurrent);
            runtime.Start();
        }

        public bool TryOpenOverlay() => runtime?.TryOpenOverlay() ?? false;

        public void CloseOverlay() => runtime?.CloseOverlay();

        private void Update() => runtime?.Tick();

        private string ReadWindowPosition()
        {
            if (windowPosition == null)
                windowPosition = Config.Bind("Overlay", "WindowPosition", string.Empty,
                    "Reforged window coordinates. An empty value centers the window on first open.");
            return windowPosition.Value;
        }

        private void SaveWindowPosition(string position)
        {
            if (windowPosition != null)
                windowPosition.Value = position;
        }

        private float ReadWindowOpacity()
        {
            if (windowOpacity == null)
                windowOpacity = Config.Bind("Overlay", "WindowOpacity", 1f,
                    new ConfigDescription("Reforged window opacity.", new AcceptableValueRange<float>(0.20f, 1f)));
            return windowOpacity.Value;
        }

        private void SaveWindowOpacity(float opacity)
        {
            if (windowOpacity != null)
                windowOpacity.Value = opacity;
        }

        private bool ReadShortcuts()
        {
            if (gameplayShortcuts == null)
                gameplayShortcuts = Config.Bind("Controls", "GameplayShortcuts", false,
                    "Enable Ctrl+Alt+1 through 9 to preview gameplay actions in Reforged.");
            return gameplayShortcuts.Value;
        }

        private void SaveShortcuts(bool enabled) => gameplayShortcuts.Value = enabled;

        private void ClearCurrent()
        {
            if (Current == this)
                Current = null;
        }

        private void OnDisable() => Shutdown();
        private void OnApplicationQuit() => Shutdown();
        private void OnDestroy() => Shutdown();

        private void Shutdown()
        {
            runtime?.Shutdown();
            runtime = null;
        }
    }
}
