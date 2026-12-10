using System;
using System.IO;
using UnityConsole.Reforged.Deadfire;
using UnityConsole.Reforged.UI;
using UnityEngine;
using UnityModManagerNet;

namespace UnityConsole.Reforged.Host
{
    public sealed class ReforgedUmmSettings : UnityModManager.ModSettings
    {
        public string WindowPosition = string.Empty;
        public float WindowOpacity = 1f;
        public bool GameplayShortcuts;

        public override void Save(UnityModManager.ModEntry entry) => Save(this, entry);
    }

    public static class ReforgedUmmHost
    {
        private static Adapter owner;

        public static OverlayWindow Overlay => owner?.Runtime?.Overlay;
        public static bool IsCapturingGameInput => owner?.Runtime?.IsCapturingGameInput ?? false;
        public static bool TryOpenOverlay() => owner?.Runtime?.TryOpenOverlay() ?? false;
        public static void CloseOverlay() => owner?.Runtime?.CloseOverlay();

        public static bool Load(UnityModManager.ModEntry entry)
        {
            if (entry == null || string.IsNullOrWhiteSpace(entry.Path))
                return false;
            var adapter = new Adapter(entry);
            entry.OnToggle = adapter.Toggle;
            entry.OnUnload = adapter.Unload;
            return true;
        }

        private sealed class Adapter
        {
            private readonly UnityModManager.ModEntry entry;
            private GameObject hostObject;
            private ReforgedUmmSettings settings;

            internal Adapter(UnityModManager.ModEntry entry) => this.entry = entry;

            internal ReforgedRuntime Runtime { get; private set; }

            internal bool Toggle(UnityModManager.ModEntry mod, bool enabled)
            {
                if (!enabled)
                {
                    if (!CanDisable())
                        return false;
                    Stop();
                    return true;
                }
                if (Runtime?.OwnsLease == true)
                    return true;

                string incumbent = AppDomain.CurrentDomain.GetData(ReforgedRuntime.LeaseKey) as string;
                if (!string.IsNullOrEmpty(incumbent))
                {
                    entry.Logger.Log("REFORGED_UMM_PRODUCT_DUPLICATE owner_activation=" + incumbent);
                    return false;
                }

                try
                {
                    string profilePath = Path.Combine(Path.GetFullPath(entry.Path), "Settings.xml");
                    hostObject = new GameObject("Unity Console: Reforged UMM");
                    UnityEngine.Object.DontDestroyOnLoad(hostObject);
                    Runtime = new ReforgedRuntime(hostObject, ReforgedLoader.Umm, profilePath,
                        ReadWindowPosition, SaveWindowPosition, ReadWindowOpacity, SaveWindowOpacity, ReadShortcuts, SaveShortcuts,
                        entry.Logger.Log, entry.Logger.Warning,
                        entry.Logger.Error, () => owner = this, ClearOwner);
                    if (!Runtime.Start())
                    {
                        Stop();
                        return false;
                    }

                    entry.OnUpdate = Update;
                    Application.quitting += Stop;
                    return true;
                }
                catch (Exception error)
                {
                    entry.Logger.Error("Reforged UMM host refused: " + error.GetBaseException().Message);
                    Stop();
                    return false;
                }
            }

            internal bool Unload(UnityModManager.ModEntry mod)
            {
                if (!CanDisable())
                    return false;
                Stop();
                entry.OnToggle = null;
                entry.OnUnload = null;
                return true;
            }

            private bool CanDisable()
            {
                if (Runtime?.OwnsLease != true || DeadfireCharacter.RangerAllocationStatus == null)
                    return true;
                entry.Logger.Warning("Finish Ranger retraining or restore its checkpoint before disabling Reforged.");
                return false;
            }

            private void Update(UnityModManager.ModEntry mod, float deltaTime)
            {
                Runtime?.Tick();
                if (Runtime?.OwnsLease != true)
                    Stop();
            }

            private string ReadWindowPosition()
            {
                if (settings == null)
                    settings = UnityModManager.ModSettings.Load<ReforgedUmmSettings>(entry);
                return settings.WindowPosition;
            }

            private void SaveWindowPosition(string position)
            {
                if (settings == null)
                    return;
                settings.WindowPosition = position;
                settings.Save(entry);
            }

            private float ReadWindowOpacity() => settings?.WindowOpacity ?? 1f;

            private void SaveWindowOpacity(float opacity)
            {
                if (settings == null)
                    return;
                settings.WindowOpacity = opacity;
                settings.Save(entry);
            }

            private bool ReadShortcuts() => settings?.GameplayShortcuts ?? false;

            private void SaveShortcuts(bool enabled)
            {
                if (settings == null)
                    return;
                settings.GameplayShortcuts = enabled;
                settings.Save(entry);
            }

            private void ClearOwner()
            {
                if (ReferenceEquals(owner, this))
                    owner = null;
            }

            private void Stop()
            {
                entry.OnUpdate = null;
                Application.quitting -= Stop;
                Runtime?.Shutdown();
                Runtime = null;
                ClearOwner();
                if (hostObject != null)
                    UnityEngine.Object.Destroy(hostObject);
                hostObject = null;
            }
        }
    }
}
