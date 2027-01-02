using System;
using UnityEngine;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private const string AppearancePreferencePrefix = "UnityConsole.Reforged.Overlay.";
        private const float DefaultWindowWidth = 1120f;
        private const float DefaultWindowHeight = 700f;
        private const float MinimumWindowWidth = 710f;
        private const float MinimumWindowHeight = 486f;
        private const float MaximumWindowWidth = 1600f;
        private const float MaximumWindowHeight = 1120f;
        private const float ResizeGrip = 20f;
        private float requestedWidth = DefaultWindowWidth, requestedHeight = DefaultWindowHeight;
        private float interfaceScale = 1f, textScale = 1f, effectiveScale = 1f;
        private bool resizing, appearanceDirty;
        private Vector2 resizeStart, resizeSize;
        private int appearanceRow;
        private Font chineseFont;
        private bool checkedChineseFont, styledForChinese;
        private bool revealAppearanceRow;
        private float styledTextScale;
        private float nextLanguageRefresh;

        private void LoadAppearance()
        {
            requestedWidth = AppearancePreference("Width", DefaultWindowWidth, MinimumWindowWidth, MaximumWindowWidth);
            requestedHeight = AppearancePreference("Height", DefaultWindowHeight, MinimumWindowHeight, MaximumWindowHeight);
            interfaceScale = AppearancePreference("InterfaceScale", 1f, 0.80f, 1.30f);
            textScale = AppearancePreference("TextScale", 1f, 0.85f, 1.30f);
            OverlayLocalization.Refresh();
        }

        private static float AppearancePreference(string name, float fallback, float minimum, float maximum)
        {
            float value = PlayerPrefs.GetFloat(AppearancePreferencePrefix + name, fallback);
            return float.IsNaN(value) || float.IsInfinity(value) ? fallback : Mathf.Clamp(value, minimum, maximum);
        }

        private void SaveAppearance()
        {
            if (!appearanceDirty)
                return;
            appearanceDirty = false;
            try
            {
                PlayerPrefs.SetFloat(AppearancePreferencePrefix + "Width", requestedWidth);
                PlayerPrefs.SetFloat(AppearancePreferencePrefix + "Height", requestedHeight);
                PlayerPrefs.SetFloat(AppearancePreferencePrefix + "InterfaceScale", interfaceScale);
                PlayerPrefs.SetFloat(AppearancePreferencePrefix + "TextScale", textScale);
                PlayerPrefs.Save();
                appearanceWriteFailed = false;
            }
            catch (Exception error) { appearanceWriteFailed = true; Debug.LogWarning("Reforged could not save window appearance. " + error.GetType().Name); }
        }

        private void RefreshLanguage()
        {
            if (Time.unscaledTime < nextLanguageRefresh)
                return;
            nextLanguageRefresh = Time.unscaledTime + 1f;
            OverlayLocalization.Refresh();
        }

        private Font AppearanceFont()
        {
            if (!OverlayLocalization.ChineseFontNeeded)
                return null;
            if (!checkedChineseFont)
            {
                checkedChineseFont = true;
                foreach (string name in Font.GetOSInstalledFontNames())
                {
                    if (name != "Microsoft YaHei" && name != "Microsoft YaHei UI" &&
                        name != "DengXian" && name != "SimHei" && name != "SimSun")
                        continue;
                    chineseFont = Font.CreateDynamicFontFromOSFont(name, 16);
                    if (chineseFont != null)
                        break;
                }
                if (chineseFont == null)
                    Debug.LogWarning("Reforged could not find a Windows font for Simplified Chinese. Install Windows Simplified Chinese supplemental fonts.");
            }
            return chineseFont;
        }

        private void DrawResizeGrip(float width, float height)
        {
            var grip = new Rect(width - ResizeGrip, height - ResizeGrip, ResizeGrip - 2f, ResizeGrip - 2f);
            if (resizing || grip.Contains(Event.current.mousePosition))
                Fill(grip, Selection);
            for (int notch = 0; notch < 3; notch++)
                Fill(new Rect(grip.xMax - 5f - notch * 4f, grip.yMax - 3f - notch * 4f, 3f, 2f), Accent);
        }

        private bool UpdateResize(Vector2 pointer)
        {
            var grip = new Rect(bounds.xMax - ResizeGrip * effectiveScale, bounds.yMax - ResizeGrip * effectiveScale,
                ResizeGrip * effectiveScale, ResizeGrip * effectiveScale);
            if (!moving && !dragging && Input.GetMouseButtonDown(0) && grip.Contains(pointer))
            {
                resizing = true;
                resizeStart = pointer;
                resizeSize = bounds.size / effectiveScale;
            }
            if (!resizing)
                return false;
            Vector2 requested = resizeSize + (pointer - resizeStart) / effectiveScale;
            SetAppearanceValue(3, Mathf.Round(requested.x), false);
            SetAppearanceValue(4, Mathf.Round(requested.y), false);
            if (!Input.GetMouseButton(0))
            {
                resizing = false;
                SaveAppearance();
            }
            return true;
        }

        private void DrawAppearance(Rect area)
        {
            if (revealAppearanceRow)
            {
                float y = area.y + 29f + appearanceRow * 34f;
                toolScroll.y = Mathf.Clamp(toolScroll.y, Mathf.Max(0f, y + 34f - toolHeight), y);
                revealAppearanceRow = false;
            }
            GUI.Label(new Rect(area.x, area.y, area.width, 26f), L("appearance.title", "Appearance and language"), headingStyle);
            DrawAppearanceRow(area, 0, L("appearance.language", "Language"),
                OverlayLocalization.ChoiceName(OverlayLocalization.ChoiceIndex));
            DrawAppearanceRow(area, 1, L("captain.ui", "Toolkit interface"),
                L("appearance.percent", "{0}%", Mathf.RoundToInt(interfaceScale * 100f)));
            DrawAppearanceRow(area, 2, L("captain.type", "Toolkit text"),
                L("appearance.percent", "{0}%", Mathf.RoundToInt(textScale * 100f)));
            DrawAppearanceRow(area, 3, L("appearance.width", "Window width"),
                L("appearance.pixels", "{0} px", Mathf.RoundToInt(requestedWidth)));
            DrawAppearanceRow(area, 4, L("appearance.height", "Window height"),
                L("appearance.pixels", "{0} px", Mathf.RoundToInt(requestedHeight)));
            var reset = new Rect(area.x, area.y + 201f, area.width, 28f);
            Fill(reset, !pointerHelp && appearanceRow == 5 ? Selection : Panel);
            if (GUI.Button(reset, L("appearance.reset", "Reset size and scaling"), buttonStyle))
                ResetAppearance();
        }

        private void DrawAppearanceRow(Rect area, int row, string label, string value)
        {
            float y = area.y + 29f + row * 34f;
            Fill(new Rect(area.x, y, area.width, 30f), !pointerHelp && row == appearanceRow ? Selection : Panel);
            float split = area.width * 0.40f;
            GUI.Label(new Rect(area.x + 8f, y, split - 12f, 30f), label, bodyStyle);
            if (GUI.Button(new Rect(area.x + split, y, 38f, 30f), "‹", buttonStyle))
            {
                appearanceRow = row;
                ChangeAppearance(-1);
            }
            GUI.Label(new Rect(area.x + split + 43f, y, area.width - split - 88f, 30f), value, bodyStyle);
            if (GUI.Button(new Rect(area.xMax - 38f, y, 38f, 30f), "›", buttonStyle))
            {
                appearanceRow = row;
                ChangeAppearance(1);
            }
        }

        private bool NavigateAppearance(OverlayNavigation direction)
        {
            switch (direction)
            {
                case OverlayNavigation.Up:
                    appearanceRow = (appearanceRow + 5) % 6;
                    revealAppearanceRow = true;
                    return true;
                case OverlayNavigation.Down:
                    appearanceRow = (appearanceRow + 1) % 6;
                    revealAppearanceRow = true;
                    return true;
                case OverlayNavigation.Left: ChangeAppearance(-1); return true;
                case OverlayNavigation.Right: ChangeAppearance(1); return true;
                case OverlayNavigation.Accept:
                    if (appearanceRow == 5)
                        ResetAppearance();
                    else
                        ChangeAppearance(1);
                    return true;
                default:
                    return false;
            }
        }

        private void ChangeAppearance(int direction)
        {
            switch (appearanceRow)
            {
                case 0:
                    int count = OverlayLocalization.ChoiceCount;
                    OverlayLocalization.Select((OverlayLocalization.ChoiceIndex + direction + count) % count);
                    break;
                case 1: SetAppearanceValue(1, Mathf.Round((interfaceScale + 0.05f * direction) * 100f) / 100f); break;
                case 2: SetAppearanceValue(2, Mathf.Round((textScale + 0.05f * direction) * 100f) / 100f); break;
                case 3: SetAppearanceValue(3, requestedWidth + 32f * direction); break;
                case 4: SetAppearanceValue(4, requestedHeight + 24f * direction); break;
            }
        }

        private void SetAppearanceValue(int row, float value, bool persist = true)
        {
            switch (row)
            {
                case 1: interfaceScale = Mathf.Clamp(value, 0.80f, 1.30f); break;
                case 2: textScale = Mathf.Clamp(value, 0.85f, 1.30f); break;
                case 3: requestedWidth = Mathf.Clamp(value, MinimumWindowWidth, MaximumWindowWidth); break;
                case 4: requestedHeight = Mathf.Clamp(value, MinimumWindowHeight, MaximumWindowHeight); break;
            }
            appearanceDirty = true;
            if (persist)
                SaveAppearance();
        }

        private void ResetAppearance()
        {
            interfaceScale = textScale = 1f;
            requestedWidth = DefaultWindowWidth;
            requestedHeight = DefaultWindowHeight;
            appearanceDirty = true;
            SaveAppearance();
        }
    }
}
