using System;
using System.Collections.Generic;
using System.Reflection;
using Game;
using Game.UI;
using GripDigital.Poe2;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;

namespace UnityConsole.Reforged.Host
{
    internal sealed class NativeInputGate : IDisposable
    {
        private const string PatchOwner = "unityconsole.reforged.input";
        private static KeyCode lastShortcut;
        internal static void RememberShortcut(KeyCode key) => lastShortcut = key;
        private static readonly KeyCode[] OverlayKeys = {
            KeyCode.Escape, KeyCode.Return, KeyCode.KeypadEnter, KeyCode.Space,
            KeyCode.UpArrow, KeyCode.DownArrow, KeyCode.LeftArrow, KeyCode.RightArrow,
            KeyCode.Insert, KeyCode.Home, KeyCode.PageUp, KeyCode.PageDown, KeyCode.Mouse0, KeyCode.Mouse1, KeyCode.Mouse2,
            KeyCode.Mouse3, KeyCode.Mouse4, KeyCode.Mouse5, KeyCode.Mouse6, KeyCode.Tab, KeyCode.Backspace,
            KeyCode.LeftControl, KeyCode.RightControl, KeyCode.LeftShift, KeyCode.RightShift, KeyCode.LeftAlt, KeyCode.RightAlt
        };
        private static readonly GamepadButton[] OverlayButtons = {
            GamepadButton.Up, GamepadButton.Down, GamepadButton.Left, GamepadButton.Right,
            GamepadButton.Action1, GamepadButton.Action2, GamepadButton.LeftBumper, GamepadButton.RightBumper,
            GamepadButton.LeftStick, GamepadButton.RightStick, GamepadButton.Action3, GamepadButton.Action4,
            GamepadButton.LeftTrigger, GamepadButton.RightTrigger, GamepadButton.System1, GamepadButton.System2
        };

        private static NativeInputGate installed;
        [ThreadStatic] private static bool samplingOwnKeyboard;

        private readonly Harmony harmony = new Harmony(PatchOwner);
        private readonly List<MethodInfo> ownedPatches = new List<MethodInfo>();
        private readonly Func<bool> launcherUnderPointer;
        private readonly Func<GamepadButton, float> readNativeGamepad;
        private bool modal;
        private ulong releasingInputs;
        private int suppressThroughFrame = -1;
        private bool disposed;

        internal NativeInputGate(Func<bool> launcherUnderPointer)
        {
            this.launcherUnderPointer = launcherUnderPointer;
            MethodInfo sampler = typeof(GamepadInput).GetMethod("GetRawValue",
                BindingFlags.NonPublic | BindingFlags.Static, null, new[] { typeof(GamepadButton) }, null);
            if (sampler == null || sampler.ReturnType != typeof(float))
                throw new MissingMethodException("Deadfire native gamepad sampler differs from the compatibility baseline.");

            readNativeGamepad = (Func<GamepadButton, float>)Delegate.CreateDelegate(typeof(Func<GamepadButton, float>), sampler);
        }

        internal bool CapturesGameInput =>
            !disposed && (modal || InfinityToolkit.Hub.Visible || InfinityToolkit.Hub.FeatureActive ||
                releasingInputs != 0 || Time.frameCount <= suppressThroughFrame);

        internal void Install()
        {
            if (installed != null)
                throw new InvalidOperationException("The Reforged native input gate is already installed.");

            try
            {
                Patch(typeof(GameInput), nameof(AllowBoolean),
                    "GetControlUp", "GetControlDown", "GetControlHeld", "GetControlDownWithRepeat",
                    "GetControlUpWithoutModifiers", "GetControlDownWithoutModifiers", "GetControlDownWithoutModifiersWithRepeat",
                    "GetControl", "GetControlDragStart", "GetControlDragged", "GetControlDragEnd", "GetCancelTargetedAttack");
                Patch(typeof(GameInput), nameof(AllowKey),
                    "GetKeyDown", "GetKeyUp", "InputGetKeyDown", "InputGetKeyUp", "InputGetKey",
                    "GetDoublePressed", "GetHeld", "GetDragStart", "GetDragged", "GetDragEnd", "IsKeyUpAvailable");
                Patch(typeof(GameInput), nameof(AllowMouse),
                    "GetAnyMouseButtonUp", "GetAnyMouseButtonDown", "GetMouseButtonUp", "GetMouseButtonDown", "GetMouseButton");
                Patch(typeof(GameInput), nameof(AllowNumber),
                    "get_NumberPressed", "get_AlphaNumberPressed", "get_KeypadNumberPressed");
                Patch(typeof(MouseInput), nameof(AllowMouse),
                    "GetSystemMouseButtonDown", "GetSystemMouseButton", "GetSystemMouseButtonUp",
                    "GetMouseButtonDown", "GetMouseButton", "GetMouseButtonUp", "get_InputAllowed");
                Patch(typeof(MouseInput), nameof(AllowVector), "GetCameraPan");
                Patch(typeof(GameInput), nameof(AllowVector), "get_MouseDelta");
                Patch(typeof(GameInput), nameof(AllowUpdate), "OnyxGUI", "PerformPick");
                // The options dialog also reads Unity's raw mouse-up for rebinding.
                Patch(typeof(UIOptionsManager), nameof(AllowUpdate), "OnyxUpdate", "OnyxGUI");
                Patch(typeof(GamepadInput), nameof(AllowBoolean),
                    "GetAnyInput", "AnyPhysicalButtonDown", "GetAction", "GetActionDown", "GetActionUp",
                    "GetActionHold", "WasActionHeld");
                Patch(typeof(GamepadInput), nameof(AllowAxis), "GetActionValue", "GetVerticalInput", "GetHorizontalInput");
                Patch(typeof(GamepadInputController), nameof(AllowUpdate), "Update");
                Patch(typeof(EventSystem), nameof(AllowUpdate), "Update");
                Patch(typeof(StandaloneInputModule), nameof(AllowPointerDispatch), "ProcessMouseEvent");
                Patch(typeof(UICamera), nameof(AllowUpdate), "Update", "ProcessOthers");
                // FixedUpdate independently raycasts and writes hoveredObject.
                Patch(typeof(UICamera), nameof(AllowPointerDispatch),
                    "FixedUpdate", "ProcessMouse", "ProcessTouches", "ProcessTouch");
                MethodInfo showSubrow = typeof(UIAbilityBarSubmenuButton).GetMethod(
                    nameof(UIAbilityBarSubmenuButton.ShowSubrow), new[] { typeof(bool) });
                if (showSubrow == null || showSubrow.IsStatic || showSubrow.ReturnType != typeof(void))
                    throw new MissingMethodException(typeof(UIAbilityBarSubmenuButton).FullName, "ShowSubrow(Boolean)");
                PatchOne(showSubrow, nameof(AllowSpellSubrow));

                installed = this;
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        internal void SetModal(bool enabled)
        {
            if (enabled)
            {
                if (disposed || installed != this || ownedPatches.Count == 0)
                    throw new InvalidOperationException("Reforged could not take ownership of Deadfire input.");

                if (modal) return;
                modal = true;
                releasingInputs = 0;
                var camera = UICamera.eventHandler;
                if (camera != null) camera.ResetHoverObject();
                UICamera.hoveredObject = null;
                return;
            }

            if (!modal)
                return;

            modal = false;
            suppressThroughFrame = Time.frameCount + 1;
            releasingInputs = ReadOverlayInputMask();
        }

        internal void AdvanceRelease()
        {
            if (releasingInputs == 0)
                return;

            releasingInputs &= ReadOverlayInputMask();
            suppressThroughFrame = Time.frameCount + 1;
        }

        // Deadfire filters the directional axis first and preserves the selected direction's sign.
        internal bool ControllerHeld(GamepadButton button) => Mathf.Abs(readNativeGamepad(button)) > 0.5f;

        internal static bool KeyboardPressed(KeyCode key) => ReadKeyboard(key, true);

        internal static bool KeyboardHeld(KeyCode key) => ReadKeyboard(key, false);

        private static bool ReadKeyboard(KeyCode key, bool pressed)
        {
            bool previous = samplingOwnKeyboard;
            samplingOwnKeyboard = true;
            try
            {
                return pressed ? GameInput.InputGetKeyDown(key) : GameInput.InputGetKey(key);
            }
            finally
            {
                samplingOwnKeyboard = previous;
            }
        }

        private ulong ReadOverlayInputMask()
        {
            ulong mask = lastShortcut != KeyCode.None && KeyboardHeld(lastShortcut) ? 1UL << 63 : 0;
            if (mask == 0) lastShortcut = KeyCode.None;
            for (int i = 0; i < OverlayKeys.Length; i++)
                if (KeyboardHeld(OverlayKeys[i]))
                    mask |= 1UL << i;
            for (int i = 0; i < OverlayButtons.Length; i++)
                if (ControllerHeld(OverlayButtons[i]))
                    mask |= 1UL << (OverlayKeys.Length + i);
            return mask;
        }

        public void Dispose()
        {
            if (disposed)
                return;

            modal = false;
            releasingInputs = 0;
            suppressThroughFrame = -1;
            if (installed == this)
                installed = null;

            disposed = true;
            Exception failure = null;
            foreach (MethodInfo original in ownedPatches)
            {
                try
                {
                    harmony.Unpatch(original, HarmonyPatchType.Prefix, PatchOwner);
                }
                catch (Exception error)
                {
                    if (failure == null)
                        failure = error;
                }
            }
            ownedPatches.Clear();
            if (failure != null)
                throw new InvalidOperationException("Reforged could not remove an owned input prefix.", failure);
        }

        private void Patch(Type target, string prefixName, params string[] names)
        {
            const BindingFlags methods = BindingFlags.Instance | BindingFlags.Static |
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            foreach (string name in names)
            {
                int matched = 0;
                foreach (MethodInfo original in target.GetMethods(methods))
                {
                    if (original.Name != name)
                        continue;

                    PatchOne(original, prefixName);
                    matched++;
                }
                if (matched == 0)
                    throw new MissingMethodException(target.FullName, name);
            }
        }

        private void PatchOne(MethodInfo original, string prefixName)
        {
            MethodInfo prefix = typeof(NativeInputGate).GetMethod(prefixName, BindingFlags.Static | BindingFlags.NonPublic);
            Patches previous = Harmony.GetPatchInfo(original);
            if (previous != null && previous.Owners.Contains(PatchOwner))
                throw new InvalidOperationException("An earlier Reforged input prefix is still installed.");

            ownedPatches.Add(original);
            harmony.Patch(original, prefix: new HarmonyMethod(prefix) { priority = Priority.First });
            Patches patches = Harmony.GetPatchInfo(original);
            if (patches != null)
                foreach (Patch patch in patches.Prefixes)
                    if (patch.owner == PatchOwner && patch.PatchMethod.Module == prefix.Module &&
                        patch.PatchMethod.MetadataToken == prefix.MetadataToken)
                        return;
            throw new InvalidOperationException("Reforged could not verify ownership of an input prefix.");
        }

        private static bool AllowSpellSubrow(UIAbilityBarSubmenuButton __instance)
        {
            if (installed == null || __instance.TargetAction != AbilityBarButtonType.SubmenuSpells)
                return true;

            // During a device or turn change the hovered spell button may outlive its caster.
            // Check before ShowSubrow allocates or locks a row. Native hover can retry on the
            // next update, and the normal selection refresh remains in charge of the new actor.
            UIAbilityBar bar = UIAbilityBar.Instance;
            return bar != null && bar.SelectedObject != null;
        }

        private static bool BlockNative => !samplingOwnKeyboard && installed != null && installed.CapturesGameInput;

        private static bool BlockPointer => BlockNative ||
            (!samplingOwnKeyboard && installed != null && installed.launcherUnderPointer());

        private static bool AllowBoolean(ref bool __result)
        {
            if (!BlockNative)
                return true;
            __result = false;
            return false;
        }

        private static bool AllowKey(KeyCode __0, ref bool __result)
        {
            if (!BlockNative && (__0 < KeyCode.Mouse0 || __0 > KeyCode.Mouse6 || !BlockPointer))
                return true;
            __result = false;
            return false;
        }

        private static bool AllowMouse(ref bool __result)
        {
            if (!BlockPointer)
                return true;
            __result = false;
            return false;
        }

        private static bool AllowNumber(ref int __result)
        {
            if (!BlockNative)
                return true;
            __result = -1;
            return false;
        }

        private static bool AllowAxis(ref float __result)
        {
            if (!BlockNative)
                return true;
            __result = 0;
            return false;
        }

        private static bool AllowVector(ref Vector3 __result)
        {
            if (!BlockNative)
                return true;
            __result = Vector3.zero;
            return false;
        }

        private static bool AllowUpdate() => !BlockNative;

        private static bool AllowPointerDispatch() => !BlockPointer;
    }
}
