using System;
using Game;
using Game.GameData;
using UnityConsole.Reforged.Deadfire;
using UnityEngine;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private int sampleFrames = -1, cameraStalls, cameraReversals, cameraSampleScene;
        private float sampleElapsed, cameraMaxFrame, cameraMaxPan, cameraMaxZoom;
        private Vector3 cameraPreviousPosition, cameraPreviousStep;
        private float cameraPreviousZoom;
        private Camera sampledCamera;
        private string sampleReport;

        private void SampleExplorationCamera()
        {
            if (sampleFrames < 0 || IsOpen) return;
            Camera camera = CameraControl.MainCamera;
            if (camera == null || !Application.isFocused || GameState.NumSceneLoads != cameraSampleScene ||
                !CaptainRules.Local || sampledCamera != null && sampledCamera != camera)
            {
                sampleFrames = -1;
                sampleReport = L("explore.sample.interrupted", "Sample interrupted by a change of camera, focus or scene.");
                return;
            }
            float zoom = camera.orthographic ? camera.orthographicSize : camera.fieldOfView;
            Vector3 position = camera.transform.position;
            if (sampleFrames > 0)
            {
                float frameTime = Time.unscaledDeltaTime;
                sampleElapsed += frameTime;
                cameraMaxFrame = Mathf.Max(cameraMaxFrame, frameTime);
                if (frameTime > 0.05f) cameraStalls++;
                Vector3 step = position - cameraPreviousPosition;
                if (Vector3.Dot(step, cameraPreviousStep) < -0.000001f) cameraReversals++;
                cameraPreviousStep = step;
                cameraMaxPan = Mathf.Max(cameraMaxPan, step.magnitude);
                cameraMaxZoom = Mathf.Max(cameraMaxZoom, Mathf.Abs(zoom - cameraPreviousZoom));
            }
            sampledCamera = camera;
            cameraPreviousPosition = position;
            cameraPreviousZoom = zoom;
            sampleFrames++;
            if (sampleElapsed < 10 && sampleFrames < 6000) return;
            sampleReport = L("explore.sample.report",
                "{0} frames · mean {1} ms · max {2} ms · over 50 ms: {3}. Max camera step {4} · zoom step {5} · reversals {6}.",
                sampleFrames - 1, (sampleElapsed * 1000f / Math.Max(1, sampleFrames - 1)).ToString("F2"),
                (cameraMaxFrame * 1000f).ToString("F2"), cameraStalls, cameraMaxPan.ToString("F3"), cameraMaxZoom.ToString("F3"), cameraReversals);
            sampleFrames = -1;
            sampledCamera = null;
        }

        private void ArmCameraSample()
        {
            cameraSampleScene = GameState.NumSceneLoads;
            sampleElapsed = cameraMaxFrame = cameraMaxPan = cameraMaxZoom = 0;
            cameraPreviousStep = Vector3.zero;
            cameraStalls = cameraReversals = sampleFrames = 0;
            sampledCamera = null;
            sampleReport = null;
        }

        private static int NextTravelFactor(int current)
        {
            switch (current)
            {
                case 100: return 125;
                case 125: return 150;
                case 150: return 200;
                case 200: return 75;
                default: return 100;
            }
        }

        private void SetTravelFactor(bool tactical)
        {
            int prior = tactical ? stridePercent : worldPercent;
            int next = NextTravelFactor(prior);
            if (next < 100 && GodChallengeGameData.AnyEnabledChallenge(GodChallengeGameData.CannotSlowPredicate))
                next = 100;
            int scene = GameState.NumSceneLoads;
            Guid session = explorationSession;
            string action = tactical ? L("explore.stride", "Turn-based stride") : L("explore.transit", "World map speed");
            AskDesk(L("explore.confirm", "{0} · {1}% → {2}%. Applies to this session only.", action, prior, next), () =>
            {
                if (!ExplorationSession || session != explorationSession || scene != GameState.NumSceneLoads ||
                    GameState.InCombat || GameState.IsCutsceneOrConversationRunning() ||
                    ScriptedInteraction.ActiveInteraction != null || (tactical ? stridePercent : worldPercent) != prior)
                {
                    notice = L("explore.changed", "The scene or session changed. Review the settings again.");
                    return;
                }
                if (tactical) stridePercent = next;
                else worldPercent = next;
            });
        }

        private void DeskExplore()
        {
            if (!CaptainRules.Here)
            {
                DeskLine(L("explore.load", "Load a saved game before using exploration tools."));
                return;
            }
            if (!ExplorationSession)
            {
                ResetExploration();
                explorationSession = GameState.PlayerCharacter.SessionID;
                explorationScene = GameState.NumSceneLoads;
            }
            bool local = CaptainRules.Local && !GameState.InCombat && GameState.Option?.TrialOfIron == false &&
                GameState.Instance?.CurrentMap != null && !GameState.Instance.CurrentMap.IsSeaMap &&
                !GameState.Instance.CurrentMap.IsWorldMap() && cameraFree != null;
            string active = L("tool.on", "On"), inactive = L("tool.off", "Off");
            DeskLine(L("explore.intro", "Walking is optional. Select free party members in a local area. Close Reforged and unpause. Release the movement keys before changing selection."));
            Row(L("explore.rememberWalk", "Remember Walk Toggle") + " · " + (rememberWalk ? active : inactive),
                () => SetRememberWalk(!rememberWalk),
                L("explore.rememberWalkHelp", "Remember walking or running for each selected party member in this campaign. Restore it after loading, outside combat. Off by default."),
                rememberWalk || (local && walkMemoryAvailable));
            WalkPreferences();
            Row("Controller destination  ·  Waypoints", () => ShowDesk(Desk.Waypoints));
            Row(L("explore.reset", "Reset walking, follow and travel factors"), () =>
                AskDesk(L("explore.reset.confirm", "Restore native walking, camera follow and travel factors? Your profile and game speed stay unchanged."), () => { SetRememberWalk(false); ResetWalking(); }));
            if (!local) DeskLine(L("explore.lock", "Walking needs a local area outside combat, dialogue, cutscenes and Trial of Iron."));
            for (int i = 1; i <= 2; ++i)
            {
                int layout = i;
                bool available = WalkKeysAvailable(layout);
                string keys = i == 1 ? "Ctrl+Alt+WASD" : "Ctrl+Alt+IJKL";
                Row(L("explore.walk", "Walk · {0} · {1}", keys, directLayout == i ? active : available ? inactive : "!"), () =>
                {
                    StopDirectWalk();
                    directLayout = directLayout == layout ? 0 : WalkKeysAvailable(layout) ? layout : 0;
                    directLatch = true;
                }, available ? L("explore.walk.help", "Hold the chord to steer selected actors relative to the camera. Mouse input or a blocked path stops movement.") :
                    L("explore.conflict", "A binding is already in use. Choose another layout or free the conflicting key."),
                    directLayout == i || local && available);
            }
            Row(L("explore.map", "Area map · Ctrl+Shift+right click · {0}", mapWalking ? active : inactive),
                () => { mapWalking = !mapWalking; walkIntent = null; },
                L("explore.map.help", "On the local area map, choose visible ground on your current level. A valid click closes the map and orders selected actors to walk. No teleport or transition."),
                mapWalking || local && mapSupported);
            Row(L("explore.follow", "Follow selected walkers · {0}", followWalkers ? active : inactive), () =>
            {
                followWalkers = !followWalkers;
                if (!followWalkers) StopFollowing();
            }, L("explore.follow.help", "Use Deadfire’s own smooth camera tracking during toolkit walking. Manual panning or zooming returns control to you."),
                followWalkers || local && followSupported);
            if (!string.IsNullOrEmpty(walkNotice)) DeskLine(walkNotice);
            bool canAdjust = !GameState.InCombat && !GameState.IsCutsceneOrConversationRunning() && ScriptedInteraction.ActiveInteraction == null;
            Row(L("explore.time", "Game time and speed presets"), () => { Activate(Control.Travel); ActivateTravel(TravelControl.TimeTab); });
            Row(L("explore.rules", "Walking, running and sneaking speeds"), () => ShowDesk(Desk.Rules));
            Row(L("explore.factor", "{0} · {1}%", L("explore.transit", "World map speed"), worldPercent),
                () => SetTravelFactor(false),
                L("explore.transit.help", "Adjust the player’s travel speed. Native weather and terrain still apply. Faster journeys can use fewer supplies. No adjustments to prices or time itself."),
                worldSpeedSupported && canAdjust);
            Row(L("explore.factor", "{0} · {1}%", L("explore.stride", "Turn-based stride"), stridePercent),
                () => SetTravelFactor(true),
                L("explore.stride.help", "Outside combat, choose the party’s stride for later turn-based encounters. Action counts and initiative stay native."),
                tacticalSupported && canAdjust && GameState.Option?.TacticalMode == TacticalMode.RoundBased);
            Row(sampleFrames >= 0 ? L("explore.sample.stop", "Cancel camera sample") :
                L("explore.sample", "Measure camera motion for 10 seconds"),
                () => { if (sampleFrames >= 0) sampleFrames = -1; else ArmCameraSample(); },
                L("explore.sample.help", "Close the toolkit, pan and zoom, then return for frame intervals and camera movement. Reversals can be intentional. Camera settings stay unchanged."),
                CaptainRules.Local);
            if (!string.IsNullOrEmpty(sampleReport)) DeskLine(sampleReport);
        }
    }
}
