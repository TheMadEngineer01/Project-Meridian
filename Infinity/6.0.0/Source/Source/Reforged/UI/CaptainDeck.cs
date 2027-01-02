using System;
using System.IO;
using UnityEngine;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private const float DeckHeader = 68f;
        private const float DeckCommands = 326f;
        private const string DeckSearchField = "reforged.captain.search";
        private const string DeckPinPreference = AppearancePreferencePrefix + "PinnedSections";
        private readonly bool[] deckPins = new bool[(int)Control.Extensions + 1];
        private readonly Control[] deckOrder = new Control[Topics.Length];
        private readonly float[] deckRows = new float[(int)Control.Extensions + 1];
        private int deckCount;
        private bool captainMinimized, captainMaximized, captainSettings, deckFavorites;
        private bool focusDeckSearch, clearDeckFocus, requestDeckReveal, atlasAttempted;
        private string deckSearch = "", extensionQuery;
        private HelpTopic captainHelp, extensionTopic, previousHelp;
        private Vector2 helpScroll;
        private GUIStyle deckHeading, deckButton, deckSubtitle, deckCenter, deckSmall, deckNarrow;
        private bool compactSidebar;
        private GUIStyle DeckSidebar => compactSidebar ? deckNarrow : deckButton;
        private float SidebarPinWidth => compactSidebar ? 0f : 28f;
        private Texture2D captainAtlas;
        private Font deckFont;
        private bool deckFontChecked;
        internal bool CaptainOwnsFocus => InfinityToolkit.Hub.FeatureActive || captainSettings || captainMinimized || captainTyping;

        private void LoadDeckPreferences()
        {
            LoadFavoriteTools();
            string[] saved = PlayerPrefs.GetString(DeckPinPreference, "").Split('|');
            for (int i = 0; i < deckPins.Length; i++)
                deckPins[i] = Array.IndexOf(saved, Topics[i].Key) >= 0;
        }

        private void TogglePin(Control which)
        {
            int index = (int)which;
            if (index < 0 || index >= deckPins.Length) return;
            deckPins[index] = !deckPins[index];
            string ids = "";
            for (int i = 0; i < deckPins.Length; i++)
                if (deckPins[i]) ids += Topics[i].Key + "|";
            try
            {
                PlayerPrefs.SetString(DeckPinPreference, ids);
                PlayerPrefs.Save();
            }
            catch (Exception ex) { Debug.LogWarning("Could not save pinned sections. " + ex.GetType().Name); }
            requestDeckReveal = true;
        }

        private void SortDeck()
        {
            deckCount = 0;
            string query = deckSearch.Trim();
            for (int pinned = 1; pinned >= 0; pinned--)
                for (int i = 0; i < deckPins.Length; i++)
                {
                    if ((pinned == 1) != deckPins[i]) continue;
                    if ((Control)i != section && (deckFavorites && !deckPins[i] ||
                        (query.Length > 0 && Topics[i].Name.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) < 0 &&
                         Topics[i].Key.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0)))
                        continue;
                    deckOrder[deckCount++] = (Control)i;
                }
            for (int i = deckPins.Length; i < Topics.Length; i++) deckOrder[deckCount++] = (Control)i;
        }

        private void StepDeckFocus(int step)
        {
            SortDeck();
            int prior = Array.IndexOf(deckOrder, focused, 0, deckCount);
            if (StepIntoFeatures(step, prior)) return;
            if (favoriteRows.Count > 0 && ((step < 0 && prior == 0) || (step > 0 && prior == deckCount - 1)))
                favoriteFocus = step > 0 ? 0 : favoriteRows.Count - 1;
            else
                focused = deckOrder[(Math.Max(0, prior) + step + deckCount) % deckCount];
            requestDeckReveal = true;
        }

        private void OpenInventoryPage(string query)
        {
            Activate(Control.Inventory);
            OpenCatalogSearch(query ?? "");
        }

        private void CloseDeck()
        {
            returnCatalogue = null; catalogueResume = null;
            repeatingDirection = 0;
            steppedInList = deskSidebar = false;
            captainSearchBack = captainSearchResume = null;
            captainOrigin = null;
            ClearCaptainPress();
            LeaveInfinity();
            captainSettings = captainMinimized = captainTyping = focusDeckSearch = false;
            captainHelp = previousHelp = extensionTopic = null;
            captureKey = pendingKey = -1;
            clearDeckFocus = true;
            favoriteFocus = -1;
            deckShipFocus = -1;
            deckShipDetail = false;
            deckSearch = "";
        }

        private void FinishDeckSearch(bool submit)
        {
            clearDeckFocus = true;
            focusDeckSearch = captainTyping = false;
            if (submit)
            {
                extensionQuery = deckSearch.Trim();
                deckSearch = "";
                Activate(Control.Extensions);
            }
            else
            {
                deckSearch = "";
                focused = section;
            }
        }

        private bool NavigateDeck(OverlayNavigation direction)
        {
            ResumeCaptain();
            if (captainMinimized)
            {
                if (direction == OverlayNavigation.Back) Close();
                else if (direction == OverlayNavigation.Accept) ActivateDeck(Control.Minimize);
                return true;
            }
            if (captainSettings) return NavigateCaptainSettings(direction);
            if (captainTyping)
            {
                if (direction == OverlayNavigation.Back || direction == OverlayNavigation.Accept)
                    FinishDeckSearch(direction == OverlayNavigation.Accept);
                return true;
            }
            if (NavigateFeatures(direction) || NavigateFavorite(direction)) return true;
            if (direction == OverlayNavigation.Back && BackToCaptainSearch()) return true;
            if (captainSearchResume != null) captainSearchResume = null;
            return false;
        }

        private bool ActivateDeck(Control control)
        {
            if (control <= Control.Extensions) captainSearchBack = captainSearchResume = null;
            if (control != Control.Maximize && control != Control.Pin) LeaveInfinity();
            favoriteFocus = -1;
            if (control != Control.Search)
            {
                if (captainTyping) clearDeckFocus = true;
                captainTyping = focusDeckSearch = false;
            }
            if (control != Control.MoveWindow && moving)
            {
                moving = false;
                SavePosition();
            }
            if (control != Control.Opacity && adjustingOpacity)
            {
                adjustingOpacity = false;
                SaveOpacity();
            }
            switch (control)
            {
                case Control.Search:
                    focusDeckSearch = true;
                    break;
                case Control.Pin:
                    string id = SelectedToolId();
                    if (id != null) ToggleFavorite(id);
                    else TogglePin(section);
                    break;
                case Control.Filter:
                    deckFavorites = !deckFavorites;
                    focused = section;
                    requestDeckReveal = true;
                    break;
                case Control.WindowSettings:
                    ShowCaptainSettings(!captainSettings);
                    break;
                case Control.Minimize:
                    ClearCaptainPress();
                    captainMinimized = !captainMinimized;
                    captureKey = -1;
                    clearDeckFocus = true;
                    focused = section;
                    break;
                case Control.Maximize:
                    captainMaximized = !captainMaximized;
                    captainMinimized = false;
                    resizing = false;
                    SaveAppearance();
                    focused = section;
                    break;
                case Control.Opacity:
                    adjustingOpacity = !adjustingOpacity;
                    if (!adjustingOpacity) SaveOpacity();
                    focused = Control.Opacity;
                    break;
                case Control.MoveWindow:
                    captainMaximized = false;
                    moving = !moving;
                    if (!moving) SavePosition();
                    focused = Control.MoveWindow;
                    break;
                case Control.Close:
                    Close();
                    break;
                default:
                    requestDeckReveal = true;
                    return false;
            }
            return true;
        }

        private void EnsureCaptainArt()
        {
            if (atlasAttempted) return;
            atlasAttempted = true;
            try
            {
                using (Stream input = typeof(OverlayWindow).Assembly.GetManifestResourceStream("Meridian.Defiant.png"))
                {
                    if (input == null || input.Length <= 0 || input.Length > 16 * 1024 * 1024) return;
                    byte[] bytes = new byte[checked((int)input.Length)];
                    int offset = 0;
                    while (offset < bytes.Length)
                    {
                        int read = input.Read(bytes, offset, bytes.Length - offset);
                        if (read == 0) return;
                        offset += read;
                    }
                    var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (!ImageConversion.LoadImage(texture, bytes, true) || texture.width != 1672 || texture.height != 941)
                    {
                        Destroy(texture);
                        return;
                    }
                    texture.wrapMode = TextureWrapMode.Clamp;
                    texture.filterMode = FilterMode.Bilinear;
                    captainAtlas = texture;
                }
            }
            catch (Exception error) { Debug.LogWarning("Reforged artwork unavailable. " + error.GetType().Name); }
        }

        private void ReleaseCaptainArt()
        {
            if (captainAtlas != null) Destroy(captainAtlas);
            captainAtlas = null;
            atlasAttempted = false;
        }

        private void DrawCaptainArt(Rect target, float x, float y, float width, float height)
        {
            if (captainAtlas == null || Event.current.type != EventType.Repaint) return;
            GUI.DrawTextureWithTexCoords(target, captainAtlas,
                new Rect(x / 1672f, 1f - (y + height) / 941f, width / 1672f, height / 941f));
        }

        private void EnsureDeckStyles()
        {
            if (deckHeading != null) return;
            if (!deckFontChecked && !styledForChinese)
            {
                deckFontChecked = true;
                try
                {
                    if (Array.IndexOf(Font.GetOSInstalledFontNames(), "Georgia") >= 0)
                        deckFont = Font.CreateDynamicFontFromOSFont("Georgia", 20);
                }
                catch (Exception) { deckFont = null; }
            }
            deckHeading = Label(24, Text, FontStyle.Bold);
            deckSubtitle = Label(16, Text, FontStyle.Italic);
            deckButton = Label(16, Text, FontStyle.Bold);
            if (deckFont != null && !styledForChinese)
                deckHeading.font = deckSubtitle.font = deckButton.font = deckFont;
            deckButton.wordWrap = true;
            deckButton.padding = new RectOffset(11, 5, 2, 2);
            deckNarrow = new GUIStyle(deckButton) {
                font = bodyStyle.font, fontStyle = FontStyle.Normal,
                fontSize = Mathf.Min(17, deckButton.fontSize), padding = new RectOffset(7, 2, 2, 2)
            };
            deckCenter = new GUIStyle(deckButton) { alignment = TextAnchor.MiddleCenter, padding = new RectOffset(3, 3, 1, 1) };
            deckSmall = Label(14, Text, FontStyle.Bold);
            deckSmall.alignment = TextAnchor.MiddleCenter;
            deckSmall.wordWrap = true;
        }

        private static void DeckBorder(Rect rect, Color tint, float line = 1f)
        {
            Fill(new Rect(rect.x, rect.y, rect.width, line), tint);
            Fill(new Rect(rect.x, rect.yMax - line, rect.width, line), tint);
            Fill(new Rect(rect.x, rect.y, line, rect.height), tint);
            Fill(new Rect(rect.xMax - line, rect.y, line, rect.height), tint);
        }

        private bool DeckButton(Rect rect, string text, bool selected = false, bool focus = false,
            GUIStyle style = null, HelpTopic topic = null)
        {
            bool hover = rect.Contains(Event.current.mousePosition);
            bool held = hover && Input.GetMouseButton(0);
            Fill(rect, !GUI.enabled ? Background : held ? Accent : selected ? Selection : hover ? Panel : Surface);
            if (selected) Fill(new Rect(rect.x, rect.y, 5f, rect.height), Accent);
            if (focus && !pointerHelp || hover && pointerHelp) DeckBorder(rect, focus && !pointerHelp ? Accent : Border, 2f);
            if (topic != null && (hover && pointerHelp || focus && !pointerHelp)) captainHelp = topic;
            GUIStyle label = style ?? deckButton;
            Color old = label.normal.textColor;
            label.normal.textColor = !GUI.enabled ? Muted : held ? Background : selected ? Accent : Text;
            GUI.Label(rect, text, label);
            label.normal.textColor = old;
            return GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        private void DrawControl(Rect rect, Control control, string label)
        {
            if (rect.Contains(Event.current.mousePosition)) hovered = control;
            bool selected = (section == control && !InfinityToolkit.Hub.FeatureActive) || (control == Control.MoveWindow && moving) ||
                (control == Control.Filter && deckFavorites) || (control == Control.WindowSettings && captainSettings);
            if (DeckButton(rect, label, selected, featureFocus < 0 && favoriteFocus < 0 && focused == control,
                control <= Control.Extensions ? DeckSidebar : deckSmall, Topics[(int)control]))
                Activate(control);
        }

        // Fit the brand and one-line caption separately. Body text and action rows are
        // measured and wrap instead of shrinking to accommodate longer translations.
        private static void DeckCaption(Rect rect, string text, GUIStyle style)
        {
            int size = style.fontSize;
            bool wrap = style.wordWrap;
            style.wordWrap = false;
            var content = new GUIContent(text);
            float limit = rect.width - 8f;
            float measured = style.CalcSize(content).x;
            if (measured > limit && measured > 0)
                style.fontSize = Mathf.Max(11, Mathf.FloorToInt(size * limit / measured));
            while (style.fontSize > 11 && (style.CalcSize(content).x > limit || style.CalcSize(content).y > rect.height))
                --style.fontSize;
            GUI.Label(rect, content, style);
            style.wordWrap = wrap;
            style.fontSize = size;
        }

        private void DrawDeckHeader(float width)
        {
            float right = width - DeckCommands;
            // Sample inside the concept's horizontal window rules.
            DrawCaptainArt(new Rect(8, 7, 60, 52), 191, 13, 112, 93);
            Fill(new Rect(73, 10, 1, 46), Border);
            DeckCaption(new Rect(86, 2, right - 94, 34), "Unity Console: Reforged", deckHeading);
            DeckCaption(new Rect(86, 36, right - 94, 27),
                L("captain.subtitle", "The Captain’s Toolkit — Deadfire"), deckSubtitle);
            if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && Event.current.clickCount == 2 &&
                new Rect(0, 0, right, DeckHeader).Contains(Event.current.mousePosition))
            {
                dragging = false;
                ActivateDeck(captainMinimized ? Control.Minimize : Control.Maximize);
                Event.current.Use();
            }
            DrawControl(new Rect(right, 10, 174, 46), Control.WindowSettings, Topics[(int)Control.WindowSettings].Name);
            DrawControl(new Rect(right + 179, 10, 43, 46), Control.Minimize, captainMinimized ? "+" : "−");
            var maximize = new Rect(right + 227, 10, 43, 46);
            DrawControl(maximize, Control.Maximize, "");
            if (captainMaximized) DeckBorder(new Rect(maximize.x + 16, 23, 14, 13), Border);
            var frame = new Rect(maximize.x + 12, 27, 15, 13);
            Fill(frame, Surface);
            DeckBorder(frame, Text);
            DrawControl(new Rect(right + 275, 10, 43, 46), Control.Close, "×");
            Fill(new Rect(2f, DeckHeader - 2f, width - 4f, 1), Border);
        }

        private void DrawWindow(int id)
        {
            ResumeCaptain();
            EnsureCaptainArt();
            EnsureDeckStyles();
            float width = bounds.width / effectiveScale;
            float height = bounds.height / effectiveScale;
            hovered = null;
            captainHelp = null;
            Fill(new Rect(0, 0, width, height), Background);
            DeckBorder(new Rect(1, 1, width - 2, height - 2), Border);
            if (clearDeckFocus)
            {
                GUI.FocusControl(null);
                clearDeckFocus = false;
            }
            DrawDeckHeader(width);
            if (!IsOpen || captainMinimized) return;
            float navWidth = Mathf.Clamp(width * 0.212f, 157, 285);
            float footer = Mathf.Clamp(96 * textScale, 78, Mathf.Min(134f, height - 390f));
            float left = captainSettings ? 10 : navWidth + 21;
            var body = new Rect(left, DeckHeader + 8, width - left - 11, height - DeckHeader - footer - 22);
            var help = new Rect(left, body.yMax + 7, body.width, footer - 5);
            if (!captainSettings)
            {
                DrawNavigation(new Rect(9, body.y, navWidth, height - body.y - 9));
                Fill(new Rect(navWidth + 14, DeckHeader, 1f, height - DeckHeader - 2), Border);
            }
            if (!IsOpen) return;
            if (captainSettings) DrawCaptainSettings(body);
            else
            {
                DrawCaptainBody(body);
            }
            DrawDeckHelp(help);
            if (!captainMaximized) DrawResizeGrip(width, height);
        }

        private void DrawNativeBody(Rect body)
        {
                if (section != Control.Overview && section != Control.Ship) Fill(body, Surface);
                switch (section)
                {
                    case Control.Party: DrawParty(body); break;
                    case Control.Inventory: DrawInventory(body); break;
                    case Control.Ship: DrawCaptainShip(body); break;
                    case Control.Enchantments: DrawEnchantments(body); break;
                    case Control.Travel: DrawTravel(body); break;
                    case Control.Story: DrawStory(body); break;
                    case Control.Toolkit: DrawToolkit(body); break;
                    case Control.Extensions: DrawExtensions(body); break;
                    default: DrawOverview(body); break;
                }
                if (section == Control.Inventory || nextInventoryEditor != null)
                    UpdateInventoryEditorFocus(!captainTyping && section == Control.Inventory && IsInventoryReady);
        }

        private void DrawDeckHelp(Rect rect)
        {
            Fill(rect, Panel);
            DeckBorder(rect, Border);
            Fill(new Rect(rect.x, rect.y, 5, rect.height), Accent);
            HelpTopic topic = rect.Contains(Event.current.mousePosition) && previousHelp != null ? previousHelp : Topic;
            if (previousHelp == null || previousHelp.Key != topic.Key) helpScroll = Vector2.zero;
            previousHelp = topic;
            var viewport = new Rect(rect.x + 12, rect.y + 3, rect.width - 32, rect.height - 6);
            float w = viewport.width - 19;
            string title = topic.Name, text = topic.Description;
            float h = Mathf.Max(24, Mathf.Ceil(headingStyle.CalcHeight(new GUIContent(title), w)));
            float description = Mathf.Max(23, Mathf.Ceil(helpStyle.CalcHeight(new GUIContent(text), w)));
            helpScroll = GUI.BeginScrollView(viewport, helpScroll, new Rect(0, 0, w, h + description + 4));
            try
            {
                GUI.Label(new Rect(0, 0, w, h), title, headingStyle);
                GUI.Label(new Rect(0, h + 1, w, description + 1), text, helpStyle);
            }
            finally { GUI.EndScrollView(); }
        }

        private void DrawNavigation(Rect area)
        {
            string hint = Topics[(int)Control.Search].Name;
            Rect search = new Rect(area.x, area.y, area.width - 43, 33f);
            GUI.SetNextControlName(DeckSearchField);
            string changed = GUI.TextField(search, deckSearch, 96, entryStyle);
            if (focusDeckSearch) { GUI.FocusControl(DeckSearchField); focusDeckSearch = false; }
            if (Event.current.rawType == EventType.MouseDown && !search.Contains(Event.current.mousePosition) &&
                GUI.GetNameOfFocusedControl() == DeckSearchField)
                GUI.FocusControl(null);
            captainTyping = GUI.GetNameOfFocusedControl() == DeckSearchField;
            if (captainTyping && (InfinityToolkit.Hub.FeatureActive || featureFocus >= 0)) LeaveInfinity();
            if (captainTyping || !pointerHelp && focused == Control.Search) DeckBorder(search, Accent);
            if (captainTyping || search.Contains(Event.current.mousePosition)) captainHelp = Topics[(int)Control.Search];
            if (!captainTyping && changed.Length == 0)
                DeckCaption(new Rect(search.x + 5, search.y, search.width - 9, search.height), hint, mutedStyle);
            if (changed != deckSearch) { favoriteFocus = -1; deckSearch = changed; navigationScroll = Vector2.zero; }
            if (DeckButton(new Rect(search.xMax + 4, search.y, 39, 33), "›", false, false, deckCenter, Topics[(int)Control.Search]))
                FinishDeckSearch(true);
            Rect filter = new Rect(area.x, search.yMax + 4, area.width - 43, 36f);
            DrawControl(filter, Control.Filter, deckFavorites ? L("captain.showall", "Show all") : Topics[(int)Control.Filter].Name);
            string activeTool = SelectedToolId();
            bool pinned = activeTool == null ? deckPins[(int)section] : favoriteTools.Contains(activeTool);
            bool allowPin = GUI.enabled;
            if (InfinityToolkit.Hub.FeatureActive) GUI.enabled = false;
            DrawControl(new Rect(filter.xMax + 4, filter.y, 39, 36), Control.Pin, pinned ? "−" : "+");
            GUI.enabled = allowPin;

            var viewport = new Rect(area.x, filter.yMax + 5, area.width, area.yMax - filter.yMax - 95);
            SortDeck();
            float w = viewport.width - 17f;
            // At narrow widths the shared pin above the list replaces the row pins.
            compactSidebar = w < 182;
            float total = MeasureFavorites(w, viewport.height);
            for (int i = 0; i < deckCount && deckOrder[i] <= Control.Extensions; i++)
            {
                int index = (int)deckOrder[i];
                float row = Mathf.Max(31f, 4f + Mathf.Ceil(DeckSidebar.CalcHeight(new GUIContent(Topics[index].Name), w - SidebarPinWidth)));
                deckRows[index] = row;
                if (requestDeckReveal && featureFocus < 0 && favoriteFocus < 0 && (pointerHelp ? section : focused) == deckOrder[i])
                    navigationScroll.y = Mathf.Clamp(navigationScroll.y, Mathf.Max(0f, total + row - viewport.height), total);
                total += row + 2;
            }
            total = MeasureFeatureRows(w, total, viewport.height);
            requestDeckReveal = false;
            navigationScroll = GUI.BeginScrollView(viewport, navigationScroll, new Rect(0, 0, w, total));
            try
            {
                float y = DrawFavorites(w);
                for (int i = 0; i < deckCount && deckOrder[i] <= Control.Extensions; i++)
                {
                    int index = (int)deckOrder[i];
                    float row = deckRows[index];
                    DrawControl(new Rect(0, y, w - SidebarPinWidth, row), (Control)index, Topics[index].Name);
                    if (!compactSidebar && DeckButton(new Rect(w - 27, y, 27, row), deckPins[index] ? "−" : "+",
                        deckPins[index], false, deckSmall, Topics[(int)Control.Pin]))
                        TogglePin((Control)index);
                    Fill(new Rect(1, y + row, w - 2, 1), Border);
                    y += row + 2;
                }
                DrawFeatureRows(w, y);
            }
            finally { GUI.EndScrollView(); }
            DrawOpacity(new Rect(area.x, area.yMax - 87, area.width, 46));
            DrawControl(new Rect(area.x, area.yMax - 37, area.width, 36), Control.MoveWindow,
                moving ? L("overlay.move.finish", "Finish Moving") : Topics[(int)Control.MoveWindow].Name);
        }

        private void DrawOpacity(Rect area)
        {
            if (area.Contains(Event.current.mousePosition)) hovered = Control.Opacity;
            bool selected = adjustingOpacity || !pointerHelp && featureFocus < 0 && focused == Control.Opacity;
            Fill(area, selected ? Selection : Surface);
            DeckCaption(new Rect(area.x + 6, area.y + 1, area.width - 12, 26),
                L("overlay.opacity.value", "Opacity {0}%", Mathf.RoundToInt(opacity * 100f)), bodyStyle);
            float value = GUI.HorizontalSlider(new Rect(area.x + 8, area.y + 28, area.width - 16, 15), opacity, MinimumOpacity, 1f);
            if (!Mathf.Approximately(value, opacity))
                SetOpacity(Mathf.Round(value * 20f) / 20f);
        }
    }
}
