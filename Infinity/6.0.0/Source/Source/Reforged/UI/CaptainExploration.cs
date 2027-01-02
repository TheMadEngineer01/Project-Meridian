using System;
using System.Collections.Generic;
using System.Reflection;
using Game;
using Game.AI;
using Game.GameData;
using Game.UI;
using HarmonyLib;
using UnityConsole.Reforged.Deadfire;
using UnityConsole.Reforged.Host;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private sealed class WalkIntent
        {
            internal Guid Session;
            internal int Scene;
            internal Vector3 Position;
            internal PartyMember[] Selection;
            internal float Deadline;
        }

        private static OverlayWindow navigator;
        private static readonly KeyCode[][] WalkLayouts = {
            new[] { KeyCode.W, KeyCode.A, KeyCode.S, KeyCode.D },
            new[] { KeyCode.I, KeyCode.J, KeyCode.K, KeyCode.L }
        };
        private readonly Dictionary<PartyMember, MoveParams> directOrders = new Dictionary<PartyMember, MoveParams>();
        private readonly List<MethodInfo> explorationHooks = new List<MethodInfo>();
        private readonly List<PartyMember> trackedWalkers = new List<PartyMember>();
        private Harmony exploreOwner;
        private Func<CameraControl, bool> cameraFree;
        private readonly List<PartyMember> directActors = new List<PartyMember>();
        private bool mapWalking, followWalkers, ownsFollow, manualCamera, mapSupported, followSupported;
        private bool worldSpeedSupported, tacticalSupported, directLatch;
        private int directLayout, explorationScene, worldPercent = 100, stridePercent = 100;
        private Guid explorationSession;
        private float nextWalkCommand, nextWalkNotice;
        private string walkNotice;
        private WalkIntent walkIntent;
        private SmartCamera followedCamera;
        private Vector3 lastWalkDirection;
        private NavMeshPath walkPath;
        private SceneTransition[] walkTransitions;
        private bool ExplorationSession => explorationSession != Guid.Empty && CaptainRules.Here &&
            GameState.PlayerCharacter.SessionID == explorationSession;

        private void InitializeExploration()
        {
            if (exploreOwner != null) return;
            navigator = this;
            try
            {
                MethodInfo getter = AccessTools.PropertyGetter(typeof(CameraControl), "PlayerControlEnabled");
                if (getter != null)
                    cameraFree = (Func<CameraControl, bool>)Delegate.CreateDelegate(typeof(Func<CameraControl, bool>), getter);
            }
            catch (Exception) { cameraFree = null; }
            exploreOwner = new Harmony("unityconsole.reforged.navigation");
            InstallFieldTools();
            InstallWalkMemory();
            mapSupported = ExplorePatch(typeof(UIAreaMap), "OnRightClick", nameof(CaptainMapClick), true);
            followSupported = ExplorePatch(typeof(SmartCamera), "OnCameraPan", nameof(CaptainPan), false) &&
                ExplorePatch(typeof(SmartCamera), "OnCameraPointFocus", nameof(CaptainPan), false);
            worldSpeedSupported = ExplorePatch(typeof(WorldMapPlayer), "GetPlayerSpeed", nameof(CaptainTransit), false);
            tacticalSupported = ExplorePatch(typeof(Mover), "get_DesiredSpeed", nameof(CaptainStride), false);
        }

        private bool ExplorePatch(Type type, string name, string method, bool before)
        {
            try
            {
                MethodInfo target = AccessTools.Method(type, name, Type.EmptyTypes);
                if (target == null) return false;
                var hook = new HarmonyMethod(typeof(OverlayWindow), method);
                exploreOwner.Patch(target, before ? hook : null, before ? null : hook);
                explorationHooks.Add(target);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("Reforged navigation option unavailable. " + name + " " + e.GetType().Name);
                return false;
            }
        }

        internal void ShutdownExploration()
        {
            ClearWalkRoster();
            ResetExploration();
            if (ReferenceEquals(navigator, this)) navigator = null;
            if (exploreOwner == null) return;
            foreach (MethodInfo target in explorationHooks)
                try { exploreOwner.Unpatch(target, HarmonyPatchType.All, exploreOwner.Id); }
                catch (Exception ex) { Debug.LogWarning("Reforged navigation cleanup. " + ex.GetType().Name); }
            explorationHooks.Clear();
            exploreOwner = null;
        }

        private void ResetExploration()
        {
            ResetWalking();
            ClearFieldTools(true);
            explorationSession = Guid.Empty;
        }

        private void ResetWalking()
        {
            StopDirectWalk();
            StopFollowing();
            directLayout = 0;
            mapWalking = followWalkers = manualCamera = false;
            worldPercent = stridePercent = 100;
            walkIntent = null;
            walkTransitions = null;
            walkNotice = null;
            sampleFrames = -1;
        }

        private static void CaptainTransit(ref float __result)
        {
            var self = navigator;
            if (self == null || self.worldPercent == 100 || __result <= 0 || !GameState.IsMainThread ||
                !WorldMapGlobal.IsWorldMapActive || !self.ExplorationSession || WorldMapGlobal.Instance == null || !WorldMapGlobal.Instance.AllowTravel ||
                GameState.InCombat || GameState.IsCutsceneOrConversationRunning() || ScriptedInteraction.ActiveInteraction != null ||
                GameState.PlayerCharacter.BlockPlayerInput) return;
            __result *= self.worldPercent / 100f;
        }

        private static void CaptainStride(Mover __instance, ref float __result)
        {
            var self = navigator;
            if (self == null || self.stridePercent == 100 || __result <= 0 || !GameState.IsMainThread ||
                !GameState.InCombat || !self.ExplorationSession || !CaptainRules.Local || __instance == null ||
                !TacticalModeManager.IsInTacticalCombat(__instance.gameObject)) return;
            PartyMember actor = __instance.GetComponent<PartyMember>();
            if (actor != null && actor.IsControllable && !actor.IsBusyInScriptedInteraction &&
                PartyManager.Instance != null && PartyManager.Instance.IsActivePartyMember(actor))
                __result *= self.stridePercent / 100f;
        }

        private static void CaptainPan()
        {
            if (navigator != null && navigator.trackedWalkers.Count != 0)
                navigator.manualCamera = true;
        }

        private static bool Holding(KeyCode key) => NativeInputGate.KeyboardHeld(key);
        private static bool CtrlHeld => Holding(KeyCode.LeftControl) || Holding(KeyCode.RightControl);
        private static bool AltHeld => Holding(KeyCode.LeftAlt) || Holding(KeyCode.RightAlt);
        private static bool ShiftHeld => Holding(KeyCode.LeftShift) || Holding(KeyCode.RightShift);

        private bool WalkKeysAvailable(int layout)
        {
            if (layout <= 0 || layout > WalkLayouts.Length || GameState.Controls == null) return false;
            foreach (KeyCode key in WalkLayouts[layout - 1])
            {
                var chord = new CaptainChord(key, true, true, false);
                if (NativeBinding(chord) || Overlap(-1, chord)) return false;
            }
            return true;
        }

        private bool WalkKeyReserved(CaptainChord chord)
        {
            return directLayout > 0 && chord.Ctrl && chord.Alt && !chord.Shift &&
                Array.IndexOf(WalkLayouts[directLayout - 1], chord.Key) >= 0;
        }

        private bool LocalWalkScene()
        {
            if (!GameState.IsMainThread || !ExplorationSession || !CaptainRules.Local ||
                GameState.InCombat || GameState.ForceCombatMode || GameState.NumSceneLoads != explorationScene ||
                DeadfireLocalTravel.IsBusy || DeadfireTravel.IsBusy || DeadfireMapActions.IsBusy ||
                GameState.Option?.TrialOfIron != false || !Application.isFocused || IsOpen ||
                GameInput.UsingGamepad || NativeTyping() || PartyManager.Instance == null)
                return false;
            var map = GameState.Instance?.CurrentMap;
            Scene scene = SceneManager.GetActiveScene();
            var fade = FadeManager.Instance;
            return scene.isLoaded && map != null && !map.IsSeaMap && !map.IsWorldMap() && map.ID != Guid.Empty &&
                string.Equals(scene.name, map.SceneName, StringComparison.OrdinalIgnoreCase) &&
                fade != null && !fade.IsFadeActive() && fade.FadeValue <= 0.01f;
        }

        private bool FreeToWalk()
        {
            if (!LocalWalkScene()) return false;
            var timer = TimeController.Instance;
            var player = GameState.PlayerCharacter;
            var camera = CameraControl.Instance;
            return timer != null && !timer.IsPaused && !timer.IsUiPaused && !player.BlockPlayerInput &&
                !player.IsTargeting && !player.IsInForceAttackMode && !player.RotatingFormation &&
                !player.IsDragSelecting && !player.IsActionCursor() && camera != null &&
                cameraFree != null && cameraFree(camera) && !camera.FollowingSpline && !camera.InterpolatingToTarget &&
                UIWindowManager.KeyInputAvailable && UIWindowManager.MouseInputAvailable &&
                UIWindowManager.Instance != null && !UIWindowManager.Instance.WindowHasHudHidden &&
                !GameInput.GetControl((MappedControl)47, false); // Native movement queue modifier.
        }

        private static bool CaptainMapClick(UIAreaMap __instance)
        {
            OverlayWindow self = navigator;
            if (self == null || !self.mapWalking || self.IsOpen || !CtrlHeld || !ShiftHeld || AltHeld) return true;
            try
            {
                if (!self.QueueAreaWalk(__instance))
                    self.WalkNotice(L("explore.blocked", "No walk order. Choose visible, reachable ground on this level with free party members selected."));
            }
            catch (Exception e)
            {
                self.walkIntent = null;
                self.WalkNotice(L("explore.cancelled", "The walk order was cancelled."));
                Debug.LogWarning("Reforged could not resolve a walk destination. " + e.GetType().Name);
            }
            // Never fall through to a second command on the opted-in chord.
            return false;
        }

        private bool QueueAreaWalk(UIAreaMap surface)
        {
            walkIntent = null;
            var manager = UIAreaMapManager.Instance;
            var level = LevelInfo.Instance;
            var ngui = InGameUIManager.NGUICamera;
            if (!LocalWalkScene() || surface == null || manager == null || manager.AreaMap != surface ||
                !manager.IsVisible || level == null || ngui == null || CameraControl.MainCamera == null ||
                manager.AreaMapWidthFillPercentage <= 0 || manager.AreaMapHeightFillPercentage <= 0) return false;
            var party = PartyManager.Instance;
            var selected = party.GetSelectedPartyMembers();
            if (selected == null || selected.Count == 0 || selected[0] == null) return false;
            // Invert the native area map, including the current layer's letterboxing.
            Vector3 local = surface.transform.InverseTransformPoint(ngui.ScreenToWorldPoint(GameInput.MousePosition));
            float x = local.x / manager.AreaMapWidthFillPercentage + 0.5f;
            float y = local.y / manager.AreaMapHeightFillPercentage + 0.5f;
            if (!(x >= 0 && x <= 1 && y >= 0 && y <= 1)) return false;
            Vector3 plane = level.m_backgroundQuadOrigin + level.m_backgroundQuadAxisX * (x * level.m_backgroundQuadWidth) +
                level.m_backgroundQuadAxisY * (y * level.m_backgroundQuadHeight);
            Vector3 forward = CameraControl.MainCamera.transform.forward;
            if (Mathf.Abs(forward.y) < 0.01f) return false;
            Vector3 goal = plane + forward * ((selected[0].transform.position.y - plane.y) / forward.y);
            if (!Walkable(selected, goal, false, out Vector3 destination)) return false;
            if (!manager.HideWindow(false)) return false;
            walkIntent = new WalkIntent { Selection = selected.ToArray(), Session = explorationSession,
                Scene = explorationScene, Position = destination, Deadline = Time.unscaledTime + 1.25f };
            return true;
        }

        private void WalkNotice(string text)
        {
            walkNotice = text;
            nextWalkNotice = Time.unscaledTime + 3f;
        }

        private static bool SameWalkers(List<PartyMember> current, IList<PartyMember> original)
        {
            if (current == null || current.Count == 0 || current.Count != original.Count) return false;
            for (int i = 0; i < original.Count; ++i)
                if (original[i] == null || !current.Contains(original[i])) return false;
            return true;
        }

        private bool Walkable(List<PartyMember> selected, Vector3 goal, bool direct, out Vector3 destination)
        {
            destination = Vector3.zero;
            if (selected == null || selected.Count == 0 || selected.Count > 14 || selected[0] == null ||
                selected[0].Mover == null || float.IsNaN(goal.sqrMagnitude) || float.IsInfinity(goal.sqrMagnitude) ||
                !NavMeshUtility.SamplePosition(goal, out NavMeshHit hit, direct ? 0.55f : 0.80f, selected[0].Mover) ||
                FogOfWar.Instance == null || !FogOfWar.IsFullyOrPartiallyVisible(hit.position)) return false;
            destination = hit.position;
            if (walkTransitions == null) walkTransitions = FindObjectsOfType<SceneTransition>();
            if (walkPath == null) walkPath = new NavMeshPath();
            foreach (PartyMember member in selected)
            {
                if (member == null || !member.IsControllable || member.IsBusyInScriptedInteraction ||
                    !member.gameObject.activeInHierarchy || !PartyManager.Instance.IsActivePartyMember(member) ||
                    member.AIController == null || member.AIController.InCutscene) return false;
                Mover mover = member.Mover;
                var stack = member.AIController.BehaviorStack;
                if (mover == null || mover.CannotMove || mover.NavigationBlocked || mover.Frozen || stack == null ||
                    stack.BehaviorCount > 1 && (!direct || !directOrders.TryGetValue(member, out MoveParams own) ||
                    !ReferenceEquals(own, stack.GetBehavior(1)?.AIParams))) return false;
                Vector3 start = member.transform.position;
                if (!direct && Mathf.Abs(start.y - destination.y) > 1f) return false;
                if (!mover.NavMeshCalculatePath(start, destination, walkPath) || walkPath.status != NavMeshPathStatus.PathComplete)
                    return false;
                Vector3[] points = walkPath.corners;
                if (points.Length == 0 && (start - destination).sqrMagnitude > 0.25f) return false;
                float length = 0;
                Vector3 previous = start;
                foreach (Vector3 point in points)
                {
                    length += (point - previous).magnitude;
                    if (TouchesTransition(previous, point, mover.Radius)) return false;
                    previous = point;
                }
                if (direct && length > (start - destination).magnitude + 1.2f) return false;
            }
            return true;
        }

        private bool TouchesTransition(Vector3 from, Vector3 to, float radius)
        {
            return Deadfire.DeadfireLocalTravel.CrossesExit(walkTransitions, from, to, radius);
        }

        private void StartWalk(List<PartyMember> selected, Vector3 destination, bool direct)
        {
            GameState.PlayerCharacter.PartyMoveToPoint(destination);
            directActors.Clear();
            directOrders.Clear();
            trackedWalkers.Clear();
            foreach (PartyMember member in selected)
            {
                trackedWalkers.Add(member);
                if (!direct) continue;
                directActors.Add(member);
                // A native formation delay can sit above the move on this stack.
                var order = member.AIController?.BehaviorStack?.GetBehavior(1)?.AIParams as MoveParams;
                if (order != null && order.TargetObject == null && !order.ScriptCallback && !(order.ForcedPath?.Length > 0))
                    directOrders[member] = order;
            }
        }

        private void StopDirectWalk()
        {
            if (directOrders.Count > 0 && ExplorationSession && GameState.NumSceneLoads == explorationScene &&
                !GameState.InCombat && !GameState.IsCutsceneOrConversationRunning() && ScriptedInteraction.ActiveInteraction == null)
            {
                foreach (var item in directOrders)
                {
                    PartyMember member = item.Key;
                    var stack = member == null ? null : member.AIController?.BehaviorStack;
                    if (stack != null && stack.BehaviorCount >= 2 && ReferenceEquals(stack.GetBehavior(1)?.AIParams, item.Value) &&
                        member.IsControllable && !member.IsBusyInScriptedInteraction && !item.Value.ScriptCallback)
                        GameState.PlayerCharacter.CancelAction(member.gameObject);
                }
            }
            directOrders.Clear();
            directActors.Clear();
            lastWalkDirection = Vector3.zero;
        }

        private void StopFollowing()
        {
            if (ownsFollow && followedCamera != null && followedCamera.IsFollowActive)
                followedCamera.CancelFollow();
            ownsFollow = false;
            followedCamera = null;
            trackedWalkers.Clear();
        }

        private void UpdateWalkFollow(List<PartyMember> selected)
        {
            if (trackedWalkers.Count == 0) return;
            if (!followWalkers || manualCamera || !SameWalkers(selected, trackedWalkers) ||
                Input.GetMouseButton(2) || Mathf.Abs(Input.mouseScrollDelta.y) > 0.0001f ||
                (ownsFollow && (followedCamera == null || !followedCamera.IsFollowActive)))
            {
                manualCamera = true;
                StopFollowing();
                return;
            }
            bool movingNow = false;
            foreach (PartyMember actor in trackedWalkers)
                if (actor != null && actor.Mover != null && actor.Mover.IsMoving) { movingNow = true; break; }
            if (!movingNow)
            {
                if (ownsFollow || Time.unscaledTime - nextWalkCommand > 0.35f) StopFollowing();
                return;
            }
            SmartCamera camera = SmartCamera.Instance;
            if (camera != null && !camera.IsFollowActive && !ownsFollow)
            {
                camera.StartFollow();
                ownsFollow = true;
                followedCamera = camera;
            }
        }

        internal void TickExploration(bool blocked)
        {
            TickWalkMemory(blocked);
            try
            {
                if (explorationSession == Guid.Empty) return;
                if (!ExplorationSession)
                {
                    if (!GameState.IsInGameSession || GameState.PlayerCharacter == null || CaptainRules.Here) ResetExploration();
                    return;
                }
                if (GameState.NumSceneLoads != explorationScene)
                {
                    ClearFieldTools(false);
                    walkIntent = null;
                    directOrders.Clear();
                    directActors.Clear();
                    lastWalkDirection = Vector3.zero;
                    StopFollowing();
                    walkTransitions = null;
                    explorationScene = GameState.NumSceneLoads;
                    directLatch = true;
                }
                TickFieldTools(blocked);
                SampleExplorationCamera();
                if (directLayout == 0 && trackedWalkers.Count == 0 && walkIntent == null) return;
                UpdateWalking(blocked);
            }
            catch (Exception error)
            {
                ResetExploration();
                Debug.LogWarning("Reforged reset walking controls. " + error.GetType().Name);
            }
        }

        private void UpdateWalking(bool blocked)
        {
            KeyCode[] keys = directLayout == 0 ? null : WalkLayouts[directLayout - 1];
            bool pressed = keys != null && CtrlHeld && AltHeld && !ShiftHeld && !Holding(KeyCode.AltGr) &&
                !Holding(KeyCode.LeftWindows) && !Holding(KeyCode.RightWindows);
            float x = pressed ? (Holding(keys[3]) ? 1 : 0) - (Holding(keys[1]) ? 1 : 0) : 0;
            float y = pressed ? (Holding(keys[0]) ? 1 : 0) - (Holding(keys[2]) ? 1 : 0) : 0;
            bool held = x != 0 || y != 0;
            if (!held) directLatch = false;
            bool interrupted = blocked || IsOpen || !Application.isFocused || Input.GetMouseButton(0) ||
                Input.GetMouseButton(1) || Input.GetMouseButton(2);
            if (interrupted || !FreeToWalk())
            {
                if (interrupted || walkIntent != null && (Time.unscaledTime > walkIntent.Deadline || !LocalWalkScene()))
                    walkIntent = null;
                directLatch = held;
                StopDirectWalk();
                StopFollowing();
                return;
            }
            var selected = PartyManager.Instance.GetSelectedPartyMembers();
            if (walkIntent != null)
            {
                WalkIntent command = walkIntent;
                walkIntent = null;
                if (Time.unscaledTime <= command.Deadline && explorationSession == command.Session &&
                    command.Scene == explorationScene && SameWalkers(selected, command.Selection) &&
                    Walkable(selected, command.Position, false, out Vector3 destination))
                {
                    manualCamera = false;
                    nextWalkCommand = Time.unscaledTime;
                    StartWalk(selected, destination, false);
                }
                else WalkNotice(L("explore.cancelled", "The walk order was cancelled."));
            }
            if (!held || directLatch)
            {
                StopDirectWalk();
                UpdateWalkFollow(selected);
                return;
            }
            if (lastWalkDirection != Vector3.zero && !SameWalkers(selected, directActors))
            {
                directLatch = true;
                StopDirectWalk();
                StopFollowing();
                return;
            }
            Camera camera = CameraControl.MainCamera;
            if (camera == null) return;
            Vector3 forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
            Vector3 right = Vector3.ProjectOnPlane(camera.transform.right, Vector3.up).normalized;
            Vector3 direction = (forward * y + right * x).normalized;
            if (direction != lastWalkDirection || Time.unscaledTime >= nextWalkCommand)
            {
                if (lastWalkDirection == Vector3.zero) manualCamera = false;
                nextWalkCommand = Time.unscaledTime + 0.18f;
                Vector3 target = PartyManager.Instance.GetSelectedPartyCenter() + direction * 1.55f;
                if (!WalkKeysAvailable(directLayout) || !Walkable(selected, target, true, out Vector3 legal))
                {
                    StopDirectWalk();
                    StopFollowing();
                    directLatch = true;
                    WalkNotice(L("explore.rejected", "Walking stopped. Check selection, path and key conflicts."));
                    return;
                }
                StartWalk(selected, legal, true);
                lastWalkDirection = direction;
            }
            UpdateWalkFollow(selected);
        }
    }
}
