using System;
using UnityConsole.Reforged.Deadfire;
using UnityEngine;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private DeadfireTravelCheckpoint[] captainRecent = Array.Empty<DeadfireTravelCheckpoint>();
        private DeadfireTravelCheckpoint captainChecked;
        private int recoveryFocus = -1;
        private bool recoveryOpen, recoveryReveal;
        private string recoveryResult, recoveryStatus;
        private readonly Rect[] recoveryRows = new Rect[7];

        private void ExitCaptainRecovery()
        {
            recoveryFocus = -1;
            recoveryOpen = recoveryReveal = false;
            captainChecked = null;
            recoveryResult = null;
        }

        private void RefreshCaptainRecovery()
        {
            recoveryStatus = DeadfireTravel.CaptainSaveBlock() ?? "Checkpoints available. Each tool rechecks before saving.";
            var fresh = DeadfireTravel.RecentCaptainCheckpoints();
            if (fresh.Length != captainRecent.Length || (fresh.Length > 0 && fresh[0] != captainRecent[0]))
            {
                if (recoveryFocus > 1) recoveryFocus = 1;
                captainChecked = null;
                recoveryResult = null;
            }
            captainRecent = fresh;
        }

        private void OpenCaptainRecovery(int index)
        {
            if (index == 0) ShowCaptainSettings(true);
            else if (index == 1)
            {
                recoveryOpen = !recoveryOpen;
                captainChecked = null;
                recoveryResult = null;
            }
            else if (recoveryOpen && index - 2 < captainRecent.Length)
            {
                captainChecked = captainRecent[index - 2];
                recoveryResult = DeadfireTravel.ReviewCaptainCheckpoint(captainChecked);
            }
            recoveryReveal = true;
        }

        private bool NavigateCaptainRecovery(OverlayNavigation direction)
        {
            if (focused != Control.Overview || featureFocus >= 0 || favoriteFocus >= 0)
            {
                recoveryFocus = -1;
                return false;
            }
            if (recoveryFocus < 0)
            {
                if (direction != OverlayNavigation.Right) return false;
                recoveryFocus = 0;
            }
            else switch (direction)
            {
                case OverlayNavigation.Up: recoveryFocus = Math.Max(0, recoveryFocus - 1); break;
                case OverlayNavigation.Down:
                    recoveryFocus = Math.Min(1 + (recoveryOpen ? captainRecent.Length : 0), recoveryFocus + 1);
                    break;
                case OverlayNavigation.Accept: OpenCaptainRecovery(recoveryFocus); break;
                case OverlayNavigation.Back:
                case OverlayNavigation.Left: recoveryFocus = -1; break;
                case OverlayNavigation.Right: break;
                default: return false;
            }
            recoveryReveal = true;
            return true;
        }

        private void RevealCaptainRecovery(Rect viewport, float top, float settingsY, float settingsHeight)
        {
            if (!recoveryReveal) return;
            recoveryReveal = false;
            if (recoveryFocus < 0) { overviewScroll.y = 0; return; }
            Rect row = recoveryRows[recoveryFocus];
            float y = recoveryFocus == 0 ? settingsY : top + row.y;
            float bottom = recoveryFocus == 0 ? y + settingsHeight : top + row.yMax;
            overviewScroll.y = Mathf.Max(0, Mathf.Min(y, Mathf.Max(overviewScroll.y, bottom - viewport.height + 6)));
        }

        // Measure and draw with identical wrapping. A file check runs on explicit
        // activation only, never from IMGUI's layout or repaint events.
        private float MeasureCaptainRecovery(float width) => LayoutCaptainRecovery(0, width, false);
        private void DrawCaptainRecovery(float top, float width) => LayoutCaptainRecovery(top, width, true);

        private float LayoutCaptainRecovery(float top, float width, bool draw)
        {
            float y = 0;
            string summary = recoveryStatus ?? "Checking save status…";
            if (recoveryOpen)
                summary += captainRecent.Length == 0 ? "\nNo Toolkit checkpoints this session for this playthrough." :
                    "\nInspect up to five recent saves from this session. Reloading reverses the named action and discards ALL progress made after that save.";
            float height = Mathf.Ceil(helpStyle.CalcHeight(new GUIContent(summary), width - 24)) + 16;
            if (draw) GUI.Label(new Rect(12, top + 8, width - 24, height - 8), summary, helpStyle);
            y += height;
            int count = 1 + (recoveryOpen ? captainRecent.Length : 0);
            for (int i = 1; i <= count; i++)
            {
                var receipt = i > 1 ? captainRecent[i - 2] : null;
                bool selected = receipt == null ? recoveryOpen : receipt == captainChecked;
                string caption = receipt == null ? (recoveryOpen ? "Hide" : "Review") + " recent checkpoints (" + captainRecent.Length + ")" :
                    "Inspect  ·  " + receipt.Label + "  ·  " + receipt.Source.Scene;
                float h = Mathf.Max(44, Mathf.Ceil(deckButton.CalcHeight(new GUIContent(caption), width - 24)) + 12);
                float start = y;
                if (draw && DeckButton(new Rect(0, top + y, width, h), caption, selected, i == recoveryFocus, deckButton))
                {
                    recoveryFocus = i;
                    OpenCaptainRecovery(i);
                    return y;
                }
                y += h + 6;
                if (receipt != null && selected)
                {
                    string text = receipt.FileName + "\n" + recoveryResult;
                    float detail = Mathf.Ceil(helpStyle.CalcHeight(new GUIContent(text), width - 24)) + 12;
                    if (draw) GUI.Label(new Rect(12, top + y, width - 24, detail), text, helpStyle);
                    y += detail;
                }
                if (!draw) recoveryRows[i] = new Rect(0, start, width, y - start);
            }
            return y;
        }
    }
}
