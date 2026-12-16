using System;
using UnityConsole.Reforged.Deadfire;
using UnityEngine;

namespace UnityConsole.Reforged.UI
{
    public enum OverlayNavigation { Up, Down, Left, Right, Accept, Back, NextCategory, PreviousCategory }

    public sealed partial class OverlayWindow : MonoBehaviour
    {
        private enum Control { Overview, Party, Inventory, Ship, Enchantments, Travel, Story, Toolkit, Opacity, MoveWindow, Close }

        private sealed class HelpTopic
        {
            internal readonly string Key;
            private readonly string nameKey, helpKey;
            private readonly string englishName, englishDescription;
            internal string Name => LocalAction(L(nameKey, englishName));
            internal string Description => L(helpKey, englishDescription);

            internal HelpTopic(string key, string name, string description)
            {
                Key = key;
                nameKey = key + ".name";
                helpKey = key + ".help";
                englishName = name;
                englishDescription = description;
            }
        }

        private static readonly HelpTopic[] Topics =
        {
            new HelpTopic("overlay.overview", "Overview", "Shows the current Deadfire session and combat mode."),
            new HelpTopic("overlay.party", "Party", "View the active party and preview supported character edits."),
            new HelpTopic("overlay.inventory", "Inventory", "Find ordinary items and manage their quantities in the party stash."),
            new HelpTopic("overlay.ship", "Ship", "Manage crew injuries and the active ship's ammunition, medicine, and repair supply capacities."),
            new HelpTopic("overlay.enchantments", "Enchantments", "Inspect compatible enchantment branches and preview adding them to a specific owned item."),
            new HelpTopic("overlay.travel", "Travel", "Choose a destination and exact entrance. Reforged creates a separate save checkpoint before travel."),
            new HelpTopic("overlay.story", "Story", "Inspect game variables, preview edits, and restore their pre-change checkpoints."),
            new HelpTopic("overlay.toolkit", "Toolkit", "Change Reforged preferences and use the additional gameplay tools."),
            new HelpTopic("overlay.opacity", "Window Opacity", "Drag the slider, or select it and use Left and Right to adjust transparency. Reforged remembers the setting."),
            new HelpTopic("overlay.move", "Move Window", "Use the arrow keys or D-pad to reposition this window. Confirm or go back to finish. Reforged remembers the new position."),
            new HelpTopic("overlay.close", "Close", "Closes Reforged and returns control to Deadfire.")
        };

        private const int WindowId = 0x55435201;
        private const float Edge = 12f;
        private const float MoveStep = 24f;
        private const float MinimumOpacity = 0.20f;
        private static readonly Color Background = new Color32(19, 23, 31, 255);
        private static readonly Color Border = new Color32(73, 89, 108, 255);
        private static readonly Color Surface = new Color32(28, 35, 46, 255);
        private static readonly Color Panel = new Color32(37, 47, 62, 255);
        private static readonly Color Selection = new Color32(64, 84, 102, 255);
        private static readonly Color Accent = new Color32(157, 211, 204, 255);
        private static readonly Color Text = new Color32(236, 242, 247, 255);
        private static readonly Color Muted = new Color32(186, 200, 212, 255);

        private Action<Vector2> persistPosition;
        private Action<float> persistOpacity;
        private Action<bool> setGameplayBlocked;
        private Func<bool> requestLaunch;
        private Vector2 savedPosition;
        private Rect bounds;
        private Control section, focused;
        private Control? hovered;
        private bool initialized, moving, dragging, pointerHelp = true, positionChanged;
        private bool adjustingOpacity, opacityChanged;
        private float opacity = 1f;
        private float nextRefresh;
        private Vector2 partyScroll, navigationScroll;
        private Vector2 dragOffset;
        private Vector3 lastPointer;
        private DeadfirePartySnapshot snapshot;
        private DeadfirePartySnapshot measuredParty;
        private string measuredPartyLocale;
        private float measuredPartyWidth, measuredPartyHeight;
        private GUIContent[] partyDetails = Array.Empty<GUIContent>();
        private float[] partyRowHeights = Array.Empty<float>();
        private GUIStyle partyDetailsStyle;
        private GUIStyle titleStyle, headingStyle, bodyStyle, mutedStyle, helpStyle, buttonStyle, windowStyle, entryStyle;

        public bool IsOpen { get; private set; }
        public bool IsMoving { get { return moving || dragging; } }
        public Rect Bounds { get { return bounds; } }
        public float WindowOpacity => opacity;
        public string ActiveSection { get { return Topics[(int)section].Key; } }
        public string ActiveHelpKey { get { return IsOpen ? Topic.Key : null; } }
        public bool IsPointerOverLauncher
        {
            get
            {
                if (!initialized || IsOpen || !CanShow(DeadfireParty.ReadState()))
                    return false;
                Vector3 pointer = Input.mousePosition;
                return LauncherBounds.Contains(new Vector2(pointer.x, Screen.height - pointer.y));
            }
        }
        public int VisiblePartyCount
        {
            get { return IsOpen && section == Control.Party && snapshot != null ? snapshot.Members.Count : 0; }
        }

        private HelpTopic Topic
        {
            get
            {
                if (!moving && !adjustingOpacity && section == Control.Party && (!pointerHelp || !hovered.HasValue) &&
                    CharacterHelp != null)
                    return CharacterHelp;
                if (!moving && !adjustingOpacity && section == Control.Inventory && (!pointerHelp || !hovered.HasValue) &&
                    InventoryHelp != null)
                    return InventoryHelp;
                if (!moving && !adjustingOpacity && section == Control.Ship && (!pointerHelp || !hovered.HasValue) &&
                    ShipHelp != null)
                    return ShipHelp;
                if (!moving && !adjustingOpacity && section == Control.Enchantments && (!pointerHelp || !hovered.HasValue) &&
                    EnchantmentHelp != null)
                    return EnchantmentHelp;
                if (!moving && !adjustingOpacity && section == Control.Travel && (!pointerHelp || !hovered.HasValue) &&
                    TravelHelp != null)
                    return TravelHelp;
                if (!moving && !adjustingOpacity && section == Control.Story && (!pointerHelp || !hovered.HasValue) &&
                    StoryHelp != null)
                    return StoryHelp;
                if (!moving && !adjustingOpacity && section == Control.Toolkit && toolTip != null &&
                    (!pointerHelp || !hovered.HasValue))
                    return toolTip;
                Control control = moving ? Control.MoveWindow : adjustingOpacity ? Control.Opacity :
                    pointerHelp && hovered.HasValue ? hovered.Value : focused;
                return Topics[(int)control];
            }
        }

        private static Rect LauncherBounds { get { return new Rect(Screen.width - 184f, Edge, 172f, 34f); } }

        public void Initialize(Vector2 initialPosition, Action<Vector2> onSavePosition, Action<bool> onGameplayBlocked, Func<bool> onLaunch)
        {
            Initialize(initialPosition, onSavePosition, onGameplayBlocked, onLaunch, 1f, null);
        }

        public void Initialize(Vector2 initialPosition, Action<Vector2> onSavePosition, Action<bool> onGameplayBlocked,
            Func<bool> onLaunch, float initialOpacity, Action<float> onSaveOpacity)
        {
            if (initialized)
                throw new InvalidOperationException("The Reforged window is already initialized.");
            persistPosition = onSavePosition ?? throw new ArgumentNullException(nameof(onSavePosition));
            setGameplayBlocked = onGameplayBlocked ?? throw new ArgumentNullException(nameof(onGameplayBlocked));
            requestLaunch = onLaunch ?? throw new ArgumentNullException(nameof(onLaunch));
            persistOpacity = onSaveOpacity;
            opacity = float.IsNaN(initialOpacity) || float.IsInfinity(initialOpacity)
                ? 1f
                : Mathf.Clamp(initialOpacity, MinimumOpacity, 1f);
            savedPosition = initialPosition;
            LoadAppearance();
            initialized = true;
        }

        public bool TryOpen()
        {
            if (IsOpen)
                return true;
            if (!initialized || !CanShow(DeadfireParty.ReadState()))
                return false;

            try
            {
                Refresh();
                if (section == Control.Inventory)
                    RefreshInventory();
                if (section == Control.Enchantments)
                    RefreshEnchantments();
                if (section == Control.Travel)
                    RefreshTravel();
                if (section == Control.Story)
                    RefreshStory();
                SetScreenBounds();
                setGameplayBlocked(true);
                focused = section;
                hovered = null;
                IsOpen = true;
                return true;
            }
            catch (Exception error)
            {
                Debug.LogWarning("Reforged could not open its window. " + error.GetType().Name);
                return false;
            }
        }

        public void Close()
        {
            if (!IsOpen)
                return;
            IsOpen = false;
            moving = false;
            dragging = false;
            resizing = false;
            adjustingOpacity = false;
            hovered = null;
            snapshot = measuredParty = null;
            ExitCharacterControls();
            ResetInventorySelection();
            ExitShipControls();
            ExitEnchantmentControls();
            ExitTravelControls();
            ExitStoryControls();
            if (section == Control.Toolkit) OpenTool(Tool.Home);
            try
            {
                SavePosition();
                SaveOpacity();
                SaveAppearance();
            }
            finally { setGameplayBlocked(false); }
        }

        public void Navigate(OverlayNavigation direction)
        {
            if (!IsOpen)
                return;
            pointerHelp = false;
            if (adjustingOpacity)
            {
                AdjustOpacity(direction);
                return;
            }
            if (moving)
            {
                Move(direction);
                return;
            }
            if (section == Control.Party && NavigateCharacter(direction))
                return;
            if (section == Control.Inventory && NavigateInventory(direction))
                return;
            if (section == Control.Ship && NavigateShip(direction))
                return;
            if (section == Control.Enchantments && NavigateEnchantments(direction))
                return;
            if (section == Control.Travel && NavigateTravel(direction))
                return;
            if (section == Control.Story && NavigateStory(direction))
                return;
            if (section == Control.Toolkit && NavigateToolkit(direction))
                return;

            switch (direction)
            {
                case OverlayNavigation.Up:
                    focused = (Control)(((int)focused + Topics.Length - 1) % Topics.Length);
                    break;
                case OverlayNavigation.Down:
                    focused = (Control)(((int)focused + 1) % Topics.Length);
                    break;
                case OverlayNavigation.Left:
                case OverlayNavigation.PreviousCategory:
                    Activate(section == Control.Overview ? Control.Toolkit : section - 1);
                    break;
                case OverlayNavigation.Right:
                case OverlayNavigation.NextCategory:
                    Activate(section == Control.Toolkit ? Control.Overview : section + 1);
                    break;
                case OverlayNavigation.Accept:
                    Activate(focused);
                    break;
                case OverlayNavigation.Back:
                    Close();
                    break;
            }
        }

        private static bool CanShow(DeadfirePartyState state)
        {
            return state == DeadfirePartyState.Title || state == DeadfirePartyState.Ready || DeadfireCharacterCreation.Available;
        }

        private void Update()
        {
            if (initialized)
                RefreshLanguage();
            if (!IsOpen)
                return;
            if (!CanShow(DeadfireParty.ReadState()))
            {
                Close();
                return;
            }
            if (Time.unscaledTime >= nextRefresh)
                Refresh();
            if (opacityChanged && !adjustingOpacity && !Input.GetMouseButton(0))
                SaveOpacity();
            UpdateDrag();
        }

        private void OnDisable()
        {
            StopCharacterBackgroundActions();
            Close();
        }

        private void Refresh()
        {
            snapshot = DeadfireParty.Read();
            DeadfireInventory.ExpireUndo();
            inventoryEdits.ClearStaleUndo();
            if (section == Control.Inventory)
                RefreshInventoryQuantity();
            if (section == Control.Ship)
                RefreshShip();
            nextRefresh = Time.unscaledTime + 0.25f;
        }

        private void Move(OverlayNavigation direction)
        {
            Vector2 delta;
            switch (direction)
            {
                case OverlayNavigation.Up: delta = Vector2.up * -MoveStep; break;
                case OverlayNavigation.Down: delta = Vector2.up * MoveStep; break;
                case OverlayNavigation.Left: delta = Vector2.right * -MoveStep; break;
                case OverlayNavigation.Right: delta = Vector2.right * MoveStep; break;
                case OverlayNavigation.Accept:
                case OverlayNavigation.Back:
                    moving = false;
                    SavePosition();
                    return;
                default:
                    return;
            }
            UpdatePosition(bounds.position + delta);
        }

        private void Activate(Control control)
        {
            focused = control;
            if (adjustingOpacity && control != Control.Opacity)
            {
                adjustingOpacity = false;
                SaveOpacity();
            }
            ExitCharacterControls();
            ExitInventoryControls();
            ExitShipControls();
            ExitEnchantmentControls();
            ExitTravelControls();
            ExitStoryControls();
            switch (control)
            {
                case Control.Overview:
                case Control.Toolkit:
                    OpenTool(Tool.Home);
                    section = control;
                    break;
                case Control.Party:
                    section = control;
                    partyScroll = Vector2.zero;
                    break;
                case Control.Inventory:
                    section = control;
                    RefreshInventory();
                    break;
                case Control.Ship:
                    section = control;
                    RefreshShip();
                    break;
                case Control.Enchantments:
                    section = control;
                    RefreshEnchantments();
                    break;
                case Control.Travel:
                    section = control;
                    RefreshTravel();
                    break;
                case Control.Story:
                    section = control;
                    RefreshStory();
                    break;
                case Control.Opacity:
                    if (moving)
                    {
                        moving = false;
                        SavePosition();
                    }
                    adjustingOpacity = !adjustingOpacity;
                    if (!adjustingOpacity)
                        SaveOpacity();
                    break;
                case Control.MoveWindow:
                    moving = !moving;
                    if (!moving)
                        SavePosition();
                    break;
                case Control.Close:
                    Close();
                    break;
            }
        }

        private void SetScreenBounds()
        {
            float availableWidth = Mathf.Max(1f, Screen.width - 2f * Edge);
            float availableHeight = Mathf.Max(1f, Screen.height - 2f * Edge);
            effectiveScale = Mathf.Min(interfaceScale,
                Mathf.Min(availableWidth / MinimumWindowWidth, availableHeight / MinimumWindowHeight));
            float width = Mathf.Min(requestedWidth * effectiveScale, availableWidth);
            float height = Mathf.Min(requestedHeight * effectiveScale, availableHeight);
            Vector2 origin = savedPosition;
            if (float.IsNaN(origin.x) || float.IsNaN(origin.y) || float.IsInfinity(origin.x) || float.IsInfinity(origin.y))
                origin = new Vector2((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f);
            bounds = Clamp(new Rect(origin.x, origin.y, width, height));
        }

        private static Rect Clamp(Rect candidate)
        {
            candidate.x = Mathf.Clamp(candidate.x, Edge, Mathf.Max(Edge, Screen.width - candidate.width - Edge));
            candidate.y = Mathf.Clamp(candidate.y, Edge, Mathf.Max(Edge, Screen.height - candidate.height - Edge));
            return candidate;
        }

        private void UpdatePosition(Vector2 position)
        {
            Rect candidate = bounds;
            candidate.position = position;
            candidate = Clamp(candidate);
            if (candidate.position == bounds.position)
                return;
            bounds = candidate;
            savedPosition = candidate.position;
            positionChanged = true;
        }

        private void SavePosition()
        {
            if (!positionChanged)
                return;
            positionChanged = false;
            try { persistPosition(savedPosition); }
            catch (Exception error) { Debug.LogWarning("Reforged could not save window position. " + error.GetType().Name); }
        }

        private void AdjustOpacity(OverlayNavigation direction)
        {
            switch (direction)
            {
                case OverlayNavigation.Left: SetOpacity(opacity - 0.05f); break;
                case OverlayNavigation.Right: SetOpacity(opacity + 0.05f); break;
                case OverlayNavigation.Back:
                case OverlayNavigation.Accept:
                    adjustingOpacity = false;
                    SaveOpacity();
                    break;
            }
        }

        private void SetOpacity(float value)
        {
            value = Mathf.Clamp(Mathf.Round(value * 100f) / 100f, MinimumOpacity, 1f);
            if (Mathf.Approximately(opacity, value))
                return;
            opacity = value;
            opacityChanged = true;
        }

        private void SaveOpacity()
        {
            if (!opacityChanged)
                return;
            opacityChanged = false;
            try { persistOpacity?.Invoke(opacity); }
            catch (Exception error) { Debug.LogWarning("Reforged could not save window opacity. " + error.GetType().Name); }
        }

        private void UpdateDrag()
        {
            if (!Application.isFocused)
            {
                if (resizing)
                {
                    resizing = false;
                    SaveAppearance();
                }
                if (dragging)
                {
                    dragging = false;
                    SavePosition();
                }
                return;
            }

            Vector3 raw = Input.mousePosition;
            var pointer = new Vector2(raw.x, Screen.height - raw.y);
            if (UpdateResize(pointer))
                return;
            var header = new Rect(bounds.x + effectiveScale, bounds.y + effectiveScale,
                bounds.width - 61f * effectiveScale, 47f * effectiveScale);
            if (!moving && Input.GetMouseButtonDown(0) && header.Contains(pointer))
            {
                dragOffset = pointer - bounds.position;
                dragging = true;
            }
            if (!dragging)
                return;

            UpdatePosition(pointer - dragOffset);
            if (!Input.GetMouseButton(0))
            {
                dragging = false;
                SavePosition();
            }
        }

        private void OnGUI()
        {
            if (!initialized)
                return;
            EnsureStyles();
            int previousDepth = GUI.depth;
            GUI.depth = -40;
            try
            {
                if (!IsOpen)
                {
                    if (nextInventoryEditor != null)
                        UpdateInventoryEditorFocus(false);
                    if (CanShow(DeadfireParty.ReadState()))
                        DrawLauncher();
                    return;
                }
                SetScreenBounds();
                EventType input = Event.current.rawType;
                Vector3 pointer = Input.mousePosition;
                if ((pointer - lastPointer).sqrMagnitude > 1f || input == EventType.MouseDrag ||
                    input == EventType.MouseDown || input == EventType.ScrollWheel)
                    pointerHelp = true;
                lastPointer = pointer;
                if ((input == EventType.KeyDown || input == EventType.KeyUp) && IsNavigationKey(Event.current.keyCode) &&
                    !InventoryUsesTextNavigation(Event.current.keyCode) && !StoryUsesTextNavigation(Event.current.keyCode) &&
                    !(focusingCharacterValue && (Event.current.keyCode == KeyCode.LeftArrow || Event.current.keyCode == KeyCode.RightArrow)) &&
                    !TravelUsesTextNavigation(Event.current.keyCode) && !EditingToolkit)
                    Event.current.Use();
                Color previousColor = GUI.color;
                Matrix4x4 previousMatrix = GUI.matrix;
                GUI.color = new Color(previousColor.r, previousColor.g, previousColor.b, previousColor.a * opacity);
                GUI.matrix = previousMatrix * Matrix4x4.Scale(new Vector3(effectiveScale, effectiveScale, 1f));
                try
                {
                    var logicalBounds = new Rect(bounds.x / effectiveScale, bounds.y / effectiveScale,
                        bounds.width / effectiveScale, bounds.height / effectiveScale);
                    GUI.Window(WindowId, logicalBounds, DrawWindow, GUIContent.none, windowStyle);
                }
                finally
                {
                    GUI.color = previousColor;
                    GUI.matrix = previousMatrix;
                }
            }
            finally { GUI.depth = previousDepth; }
        }

        private static bool IsNavigationKey(KeyCode key)
        {
            return key == KeyCode.UpArrow || key == KeyCode.DownArrow || key == KeyCode.LeftArrow || key == KeyCode.RightArrow ||
                key == KeyCode.Return || key == KeyCode.KeypadEnter || key == KeyCode.Escape || key == KeyCode.PageUp || key == KeyCode.PageDown;
        }

        private void DrawLauncher()
        {
            Rect rect = LauncherBounds;
            Fill(rect, Surface);
            Fill(new Rect(rect.x, rect.y, 3f, rect.height), Accent);
            if (GUI.Button(rect, new GUIContent(L("overlay.launch", "Open Reforged"),
                L("overlay.launch.help", "Open Unity Console: Reforged")), buttonStyle))
                requestLaunch();
        }

        private void DrawWindow(int id)
        {
            float width = bounds.width / effectiveScale;
            float height = bounds.height / effectiveScale;
            float navWidth = Mathf.Clamp(width * 0.25f, 105f, 169f);
            float maximumHelpHeight = Mathf.Min(138f, height - 370f);
            float helpHeight = Mathf.Clamp(height * 0.28f * textScale, 86f, maximumHelpHeight);
            float contentHeight = height - helpHeight - 72f;
            var main = new Rect(navWidth + 26f, 60f, width - navWidth - 38f, contentHeight);
            var help = new Rect(12f, height - helpHeight, width - 24f, helpHeight - 12f);

            Fill(new Rect(0, 0, width, height), Border);
            Fill(new Rect(1, 1, width - 2f, height - 2f), Background);
            Fill(new Rect(1, 1, width - 2f, 48f), Surface);
            Fill(new Rect(1, 48f, width - 2f, 1f), Border);
            GUI.Label(new Rect(16, 4, width - 82f, 40f), "Unity Console: Reforged 2.0.0", titleStyle);

            hovered = null;
            DrawControl(new Rect(width - 53f, 9f, 42f, 31f), Control.Close, "×");
            DrawNavigation(new Rect(12f, main.y, navWidth, main.height));
            if (!IsOpen)
            {
                if (nextInventoryEditor != null)
                    UpdateInventoryEditorFocus(false);
                return;
            }

            Fill(main, Surface);
            if (section == Control.Party)
                DrawParty(main);
            else if (section == Control.Inventory)
                DrawInventory(main);
            else if (section == Control.Ship)
                DrawShip(main);
            else if (section == Control.Enchantments)
                DrawEnchantments(main);
            else if (section == Control.Travel)
                DrawTravel(main);
            else if (section == Control.Story)
                DrawStory(main);
            else if (section == Control.Toolkit)
                DrawToolkit(main);
            else
                DrawOverview(main);
            if (section == Control.Inventory || nextInventoryEditor != null)
                UpdateInventoryEditorFocus(section == Control.Inventory && IsInventoryReady);

            Fill(help, Panel);
            Fill(new Rect(help.x, help.y, 3f, help.height), Accent);
            HelpTopic topic = Topic;
            GUI.Label(new Rect(help.x + 13, help.y + 8, help.width - 23, 22f), topic.Name, headingStyle);
            GUI.Label(new Rect(help.x + 13, help.y + 32, help.width - 23, help.height - 37), topic.Description, helpStyle);
            DrawResizeGrip(width, height);
        }

        private void DrawNavigation(Rect area)
        {
            const float rowStep = 34f;
            const float opacityHeight = 41f;
            float height = Mathf.Max(32f, area.height - 36f);
            float contentHeight = (int)Control.Opacity * rowStep + opacityHeight;
            float contentWidth = area.width - (height < contentHeight ? 16f : 0f);
            if (!pointerHelp && focused <= Control.Opacity)
            {
                float row = (int)focused * rowStep;
                float rowHeight = focused == Control.Opacity ? opacityHeight : 29f;
                navigationScroll.y = Mathf.Clamp(navigationScroll.y, Mathf.Max(0f, row + rowHeight - height), row);
            }

            navigationScroll = GUI.BeginScrollView(new Rect(area.x, area.y, area.width, height), navigationScroll,
                new Rect(0f, 0f, contentWidth, contentHeight));
            try
            {
                for (int index = 0; index < (int)Control.Opacity; index++)
                    DrawControl(new Rect(0f, index * rowStep, contentWidth, 29f), (Control)index, Topics[index].Name);
                DrawOpacity(new Rect(0f, (int)Control.Opacity * rowStep, contentWidth, opacityHeight));
            }
            finally { GUI.EndScrollView(); }
            DrawControl(new Rect(area.x, area.y + height + 6f, area.width, 29f), Control.MoveWindow,
                moving ? L("overlay.move.finish", "Finish Moving") : Topics[(int)Control.MoveWindow].Name);
        }

        private void DrawOpacity(Rect area)
        {
            if (area.Contains(Event.current.mousePosition))
                hovered = Control.Opacity;
            bool selected = adjustingOpacity || !pointerHelp && focused == Control.Opacity;
            Fill(area, selected ? Selection : Surface);
            GUI.Label(new Rect(area.x + 10f, area.y + 1f, area.width - 20f, 22f),
                L("overlay.opacity.value", "Opacity {0}%", Mathf.RoundToInt(opacity * 100f)), bodyStyle);
            float value = GUI.HorizontalSlider(new Rect(area.x + 11f, area.y + 26f, area.width - 22f, 12f),
                opacity, MinimumOpacity, 1f);
            if (!Mathf.Approximately(value, opacity))
                SetOpacity(value);
        }

        private void DrawControl(Rect rect, Control control, string label)
        {
            bool selected = control == section || control == Control.MoveWindow && moving;
            bool hover = rect.Contains(Event.current.mousePosition);
            if (hover)
                hovered = control;
            Fill(rect, hover || selected || (!pointerHelp && focused == control) ? Selection : Surface);
            if (selected || (!pointerHelp && focused == control))
                Fill(new Rect(rect.x, rect.y, 3f, rect.height), Accent);
            if (GUI.Button(rect, new GUIContent(label, Topics[(int)control].Name), buttonStyle))
                Activate(control);
        }

        private void DrawOverview(Rect area)
        {
            GUI.Label(new Rect(area.x + 14, area.y + 12, area.width - 28f, 28f),
                L("overview.session", "Deadfire session"), headingStyle);
            string session = snapshot != null && snapshot.State == DeadfirePartyState.Ready ?
                L("overview.loaded", "Game loaded") : L("overview.menu", "Main menu");
            GUI.Label(new Rect(area.x + 14, area.y + 50, area.width - 28f, 28f), session, bodyStyle);
            if (snapshot == null || snapshot.State != DeadfirePartyState.Ready)
                return;
            string mode = snapshot.Mode == DeadfireCombatMode.TurnBased ? L("overview.turn-based", "Turn-based") :
                snapshot.Mode == DeadfireCombatMode.RealTimeWithPause ? L("overview.real-time", "Real-time with pause") :
                    L("overview.mode-unavailable", "Combat mode unavailable");
            GUI.Label(new Rect(area.x + 14, area.y + 78, area.width - 28f, 28f), mode, mutedStyle);
            GUI.Label(new Rect(area.x + 14, area.y + 106, area.width - 28f, 28f),
                snapshot.InCombat ? L("overview.in-combat", "Combat active") : L("overview.out-of-combat", "Outside combat"), mutedStyle);
        }

        private void DrawParty(Rect area)
        {
            if (editingCharacter)
            {
                DrawCharacterEditor(area);
                return;
            }
            characterHovered = null;
            if (DeadfireCharacterCreation.Available)
            {
                GUI.Label(new Rect(area.x + 14f, area.y + 12f, area.width - 28f, 28f),
                    L("party.creation", "Character creation"), headingStyle);
                DrawCharacterButton(new Rect(area.x + 14f, area.y + 50f, 149f, 28f), CharacterControl.Edit,
                    L("party.creation.edit", "Edit points"));
                return;
            }
            GUI.Label(new Rect(area.x + 14, area.y + 12, area.width - 28f, 28f), L("party.active", "Active party"), headingStyle);
            if (snapshot == null || snapshot.State != DeadfirePartyState.Ready || snapshot.Members.Count == 0)
            {
                string message = snapshot != null && snapshot.State == DeadfirePartyState.Ready ?
                    L("party.empty", "There are no active party members.") : L("party.load-game", "Load a game to view your party.");
                GUI.Label(new Rect(area.x + 14, area.y + 48, area.width - 28f, 48f), message, helpStyle);
                return;
            }

            DrawCharacterButton(new Rect(area.xMax - 184f, area.y + 12f, 170f, 28f), CharacterControl.Edit,
                L("party.edit-character", "Edit Character"));
            var viewport = new Rect(area.x + 14, area.y + 48, area.width - 28f, area.height - 58f);
            float rowWidth = viewport.width - 17f;
            MeasurePartyRows(rowWidth);
            var content = new Rect(0f, 0f, rowWidth, measuredPartyHeight);
            partyScroll = GUI.BeginScrollView(viewport, partyScroll, content);
            try
            {
                float y = 0f;
                for (int index = 0; index < snapshot.Members.Count; index++)
                {
                    float rowHeight = partyRowHeights[index];
                    Fill(new Rect(0, y, rowWidth, rowHeight - 5f), Panel);
                    GUI.Label(new Rect(10f, y + 4f, rowWidth - 20f, 24f), snapshot.Members[index].Name, bodyStyle);
                    GUI.Label(new Rect(10f, y + 27f, rowWidth - 20f, rowHeight - 34f),
                        partyDetails[index], partyDetailsStyle);
                    y += rowHeight;
                }
            }
            finally { GUI.EndScrollView(); }
        }

        private void MeasurePartyRows(float width)
        {
            // Measure once per snapshot, resize or language change, rather than for each GUI event.
            string locale = OverlayLocalization.Effective;
            if (ReferenceEquals(measuredParty, snapshot) && width == measuredPartyWidth && locale == measuredPartyLocale)
                return;
            int count = snapshot.Members.Count;
            if (partyDetails.Length != count)
            {
                partyDetails = new GUIContent[count];
                partyRowHeights = new float[count];
                for (int index = 0; index < count; index++)
                    partyDetails[index] = new GUIContent();
            }
            measuredPartyHeight = 0f;
            for (int index = 0; index < count; index++)
            {
                DeadfirePartyMember member = snapshot.Members[index];
                string level = member.Level.HasValue ? L("party.level", "Level {0}", member.Level.Value) :
                    L("party.level-unavailable", "Level unavailable");
                partyDetails[index].text = level + "   ·   " + member.HealthText;
                float detailsHeight = partyDetailsStyle.CalcHeight(partyDetails[index], width - 20f);
                partyRowHeights[index] = Mathf.Max(59f, 34f + Mathf.Ceil(detailsHeight));
                measuredPartyHeight += partyRowHeights[index];
            }
            measuredPartyWidth = width;
            measuredPartyLocale = locale;
            measuredParty = snapshot;
        }

        private void EnsureStyles()
        {
            if (titleStyle != null && styledTextScale == textScale && styledForChinese == OverlayLocalization.ChineseFontNeeded)
                return;
            styledTextScale = textScale;
            styledForChinese = OverlayLocalization.ChineseFontNeeded;
            compactStoryButton = null;
            windowStyle = new GUIStyle { padding = new RectOffset(), margin = new RectOffset(), border = new RectOffset() };
            titleStyle = Label(21, Text, FontStyle.Bold);
            headingStyle = Label(16, Accent, FontStyle.Bold);
            bodyStyle = Label(16, Text, FontStyle.Normal);
            mutedStyle = Label(14, Muted, FontStyle.Normal);
            partyDetailsStyle = new GUIStyle(mutedStyle) { wordWrap = true };
            measuredParty = null;
            helpStyle = Label(15, Text, FontStyle.Normal);
            helpStyle.alignment = TextAnchor.UpperLeft;
            helpStyle.wordWrap = true;
            buttonStyle = Label(15, Text, FontStyle.Bold);
            buttonStyle.padding = new RectOffset(12, 6, 0, 0);
            buttonStyle.wordWrap = true;
            buttonStyle.hover.textColor = Accent;
            buttonStyle.active.textColor = Accent;
            entryStyle = new GUIStyle(GUI.skin.textField) { fontSize = Mathf.RoundToInt(14f * textScale) };
            Font entryFont = AppearanceFont();
            if (entryFont != null)
                entryStyle.font = entryFont;
        }

        private GUIStyle Label(int size, Color color, FontStyle weight)
        {
            var style = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(size * textScale),
                fontStyle = weight,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip
            };
            Font font = AppearanceFont();
            if (font != null)
                style.font = font;
            style.normal.textColor = color;
            return style;
        }

        private static void Fill(Rect rect, Color color)
        {
            if (Event.current.type != EventType.Repaint)
                return;
            Color previous = GUI.color;
            GUI.color = new Color(color.r, color.g, color.b, color.a * previous.a);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }
    }
}
