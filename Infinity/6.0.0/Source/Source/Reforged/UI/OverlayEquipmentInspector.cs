using System;
using System.Collections.Generic;
using System.Linq;
using Game.GameData;
using UnityConsole.Reforged.Deadfire;
using UnityEngine;
using static UnityConsole.Reforged.Deadfire.DeadfireEnchantments;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private enum InspectorControl
        {
            Return, Refresh, PreviousItem, NextItem, Inspect, PreviousAction, NextAction,
            PreviousLevel, NextLevel, PreviousSlot, NextSlot, PreviousOption, NextOption,
            Preview, RemoveSpell, Restore, Confirm, Cancel
        }

        private static readonly InspectorControl[] InspectorControls =
            (InspectorControl[])Enum.GetValues(typeof(InspectorControl));
        private static readonly HelpTopic InspectorBrowseHelp = new HelpTopic("enchant.inspector.browse", "Equipment inspection",
            "Select a specific party stash, inventory, or equipped item. Native inspection opens Deadfire's item window.");
        private static readonly HelpTopic InspectorActionHelp = new HelpTopic("enchant.inspector.action", "Edit this item",
            "Preview an eligible modifier, Soulbind stage, or grimoire spell change before creating a recovery save.");
        private static readonly HelpTopic InspectorRestoreHelp = new HelpTopic("enchant.inspector.restore", "Restore the checkpoint",
            "Reload the native save captured before the equipment change. Any later play is replaced when you confirm.");

        private IReadOnlyList<InspectionRow> inspectorItems = Array.Empty<InspectionRow>();
        private IReadOnlyList<InspectionRow> inspectorSources = Array.Empty<InspectionRow>();
        private IReadOnlyList<ItemModGameData> inspectorMods = Array.Empty<ItemModGameData>();
        private IReadOnlyList<GenericAbilityGameData> inspectorSpells = Array.Empty<GenericAbilityGameData>();
        private IReadOnlyList<GenericAbilityGameData> inspectorSpellOptions = Array.Empty<GenericAbilityGameData>();
        private InspectionAction[] inspectorActions = Array.Empty<InspectionAction>();
        private InspectorControl inspectorFocus;
        private InspectorControl? inspectorHover;
        private InspectionChange inspectorPreview;
        private DeadfireTravelCheckpoint inspectorCheckpoint;
        private bool inspectorOpen, inspectorRestore;
        private string inspectorStatus, inspectorSoulbind;
        private Vector2 inspectorScroll, inspectorReview;
        private int inspectorIndex, inspectorAction, inspectorOption, inspectorLevel = 1, inspectorSlot, inspectorLevelCount;

        private HelpTopic InspectorHelp
        {
            get
            {
                InspectorControl? control = pointerHelp ? inspectorHover : inspectorFocus;
                if (control == null)
                    return null;
                if (inspectorRestore || control.Value == InspectorControl.Restore)
                    return InspectorRestoreHelp;
                return control.Value < InspectorControl.PreviousAction ? InspectorBrowseHelp : InspectorActionHelp;
            }
        }

        private InspectionRow InspectorItem => inspectorItems.Count == 0 ? null : inspectorItems[inspectorIndex];
        private InspectionAction InspectorAction => inspectorActions.Length == 0
            ? InspectionAction.RemoveModifier : inspectorActions[inspectorAction];
        private readonly HashSet<Guid> intrinsicModifiers = new HashSet<Guid>();
        private bool InspectorSelf => InspectorAction == InspectionAction.AdvanceSoulbind ||
            InspectorAction == InspectionAction.CompleteSoulbind || InspectorAction == InspectionAction.TrimSpells ||
            InspectorAction == InspectionAction.UnbindSoul || InspectorAction == InspectionAction.ClearAdded;
        private bool InspectorSpell => inspectorActions.Length > 0 && (InspectorAction == InspectionAction.EditSpell ||
            InspectorAction == InspectionAction.ExtendSpell || InspectorAction == InspectionAction.TrimSpells);
        private bool InspectorConfirming => inspectorPreview != null || inspectorRestore;
        private int InspectorSlotCount => Math.Max(1, inspectorSpells.Count +
            (inspectorSpells.Count < GlobalGameSettingsGameData.Instance.GrimoireMaxSpellsPerLevel ? 1 : 0));
        private int InspectorOptionCount
        {
            get
            {
                switch (InspectorAction)
                {
                    case InspectionAction.AttachModifier:
                    case InspectionAction.RemoveModifier: return inspectorMods.Count;
                    case InspectionAction.CopyModifiers: return inspectorSources.Count;
                    case InspectionAction.ExtendSpell:
                    case InspectionAction.EditSpell: return inspectorSpellOptions.Count;
                    default: return 0;
                }
            }
        }

        private void OpenEquipmentInspector()
        {
            inspectorOpen = true;
            inspectorFocus = InspectorControl.Refresh;
            inspectorItems = Array.Empty<DeadfireEnchantments.InspectionRow>();
            RefreshEquipmentInspector();
        }

        private void ExitEquipmentInspector()
        {
            inspectorOpen = false;
            inspectorPreview = null;
            inspectorRestore = false;
            inspectorHover = null;
            inspectorScroll = Vector2.zero;
        }

        private void RefreshEquipmentInspector()
        {
            Guid previous = InspectorItem?.Id ?? SelectedEnchantmentItem?.ItemId ?? Guid.Empty;
            inspectorItems = DeadfireEnchantments.InspectItems();
            inspectorIndex = FindIndex(inspectorItems, previous, item => item.Id);
            RefreshInspectorActions();
        }

        private void RefreshInspectorActions()
        {
            InspectionRow item = InspectorItem;
            inspectorAction = 0;
            inspectorSlot = 0;
            inspectorLevel = 1;
            inspectorLevelCount = item == null ? 0 : DeadfireEnchantments.InspectSpellLevelCount(item.Id);
            if (item == null)
                inspectorActions = Array.Empty<InspectionAction>();
            else
            {
                var actions = new List<InspectionAction> {
                    InspectionAction.RemoveModifier, InspectionAction.AttachModifier, InspectionAction.CopyModifiers
                };
                if (item.HasSoulbind)
                {
                    actions.Add(InspectionAction.AdvanceSoulbind);
                    actions.Add(InspectionAction.CompleteSoulbind);
                    actions.Add(InspectionAction.UnbindSoul);
                }
                else actions.Add(InspectionAction.ClearAdded);
                if (inspectorLevelCount > 0)
                {
                    actions.Add(InspectionAction.EditSpell);
                    actions.Add(InspectionAction.ExtendSpell);
                    actions.Add(InspectionAction.TrimSpells);
                }
                inspectorActions = actions.ToArray();
            }
            intrinsicModifiers.Clear();
            if (item != null)
            {
                var gear = Game.ResourceManager.GetGameDataObject<EquippableGameData>(item.DefinitionId);
                if (gear?.EquippableComponent?.ItemModsIDs != null)
                    foreach (Guid mod in gear.EquippableComponent.ItemModsIDs) intrinsicModifiers.Add(mod);
            }
            inspectorSoulbind = item?.HasSoulbind == true ? DeadfireEnchantments.InspectSoulbind(item.Id) : null;
            RefreshInspectorOptions();
        }

        private void RefreshInspectorOptions()
        {
            inspectorOption = 0;
            InspectionRow item = InspectorItem;
            Guid id = item?.Id ?? Guid.Empty;
            inspectorMods = Array.Empty<ItemModGameData>();
            inspectorSources = Array.Empty<InspectionRow>();
            inspectorSpells = Array.Empty<GenericAbilityGameData>();
            inspectorSpellOptions = Array.Empty<GenericAbilityGameData>();
            if (item == null)
                return;
            switch (InspectorAction)
            {
                case InspectionAction.AttachModifier:
                case InspectionAction.RemoveModifier:
                    inspectorMods = DeadfireEnchantments.InspectModifiers(id, InspectorAction == InspectionAction.AttachModifier);
                    break;
                case InspectionAction.CopyModifiers:
                    inspectorSources = inspectorItems.Where(item.CanCopyFrom).ToArray();
                    break;
                case InspectionAction.TrimSpells:
                case InspectionAction.ExtendSpell:
                case InspectionAction.EditSpell:
                    inspectorSpells = DeadfireEnchantments.InspectSpells(id, inspectorLevel);
                    inspectorSlot = Math.Min(inspectorSlot, InspectorSlotCount - 1);
                    var present = new HashSet<Guid>(inspectorSpells.Select(spell => spell.ID));
                    inspectorSpellOptions = DeadfireEnchantments.SpellChoices(inspectorLevel)
                        .Where(spell => !present.Contains(spell.ID)).ToArray();
                    break;
            }
        }

        private bool NavigateEquipmentInspector(OverlayNavigation direction)
        {
            if (InspectorConfirming && (direction == OverlayNavigation.NextCategory || direction == OverlayNavigation.PreviousCategory))
            {
                inspectorReview.y = Mathf.Max(0f, inspectorReview.y + (direction == OverlayNavigation.NextCategory ? 60f : -60f));
                return true;
            }
            switch (direction)
            {
                case OverlayNavigation.Back:
                case OverlayNavigation.Left:
                    ActivateEquipmentInspector(InspectorConfirming ? InspectorControl.Cancel : InspectorControl.Return);
                    return true;
                case OverlayNavigation.Accept:
                    ActivateEquipmentInspector(inspectorFocus);
                    return true;
                case OverlayNavigation.Up:
                case OverlayNavigation.Down:
                case OverlayNavigation.Right:
                    int step = direction == OverlayNavigation.Up ? -1 : 1;
                    int start = (int)inspectorFocus;
                    for (int offset = 1; offset <= InspectorControls.Length; offset++)
                    {
                        var control = (InspectorControl)((start + step * offset + InspectorControls.Length) % InspectorControls.Length);
                        if (InspectorControlEnabled(control))
                        {
                            inspectorFocus = control;
                            break;
                        }
                    }
                    return true;
                default:
                    return false;
            }
        }

        private bool InspectorControlEnabled(InspectorControl control)
        {
            if (InspectorConfirming)
                return control == InspectorControl.Cancel || (control == InspectorControl.Confirm && !DeadfireTravel.IsBusy);
            switch (control)
            {
                case InspectorControl.PreviousItem:
                case InspectorControl.NextItem: return inspectorItems.Count > 1;
                case InspectorControl.Inspect: return InspectorItem != null && !DeadfireTravel.IsBusy;
                case InspectorControl.PreviousAction:
                case InspectorControl.NextAction: return inspectorActions.Length > 1;
                case InspectorControl.PreviousLevel: return InspectorSpell && inspectorLevel > 1;
                case InspectorControl.NextLevel: return InspectorSpell && inspectorLevel < inspectorLevelCount;
                case InspectorControl.PreviousSlot: return InspectorAction == InspectionAction.EditSpell && inspectorSlot > 0;
                case InspectorControl.NextSlot: return InspectorAction == InspectionAction.EditSpell && inspectorSlot + 1 < InspectorSlotCount;
                case InspectorControl.PreviousOption:
                case InspectorControl.NextOption: return InspectorOptionCount > 1;
                case InspectorControl.Preview: return InspectorItem?.Quantity == 1 && !snapshot.InCombat && !DeadfireTravel.IsBusy &&
                    (InspectorSelf || InspectorOptionCount > 0);
                case InspectorControl.RemoveSpell: return InspectorAction == InspectionAction.EditSpell && InspectorItem?.Quantity == 1 && !snapshot.InCombat &&
                    !DeadfireTravel.IsBusy && inspectorSlot < inspectorSpells.Count;
                case InspectorControl.Restore: return inspectorCheckpoint != null && !DeadfireTravel.IsBusy;
                case InspectorControl.Confirm:
                case InspectorControl.Cancel: return false;
                default: return true;
            }
        }

        private void ActivateEquipmentInspector(InspectorControl control)
        {
            if (!InspectorControlEnabled(control))
                return;
            inspectorFocus = control;
            inspectorReview = Vector2.zero;
            inspectorStatus = null;
            switch (control)
            {
                case InspectorControl.Return:
                    ExitEquipmentInspector();
                    enchantmentFocused = EnchantmentControl.Inspector;
                    break;
                case InspectorControl.Refresh:
                    RefreshEquipmentInspector();
                    break;
                case InspectorControl.PreviousItem:
                case InspectorControl.NextItem:
                    inspectorIndex = InspectorMove(inspectorIndex, inspectorItems.Count, control == InspectorControl.NextItem);
                    RefreshInspectorActions();
                    break;
                case InspectorControl.Inspect:
                    Guid id = InspectorItem.Id;
                    Close();
                    DeadfireEnchantments.OpenNativeInspection(id);
                    break;
                case InspectorControl.PreviousAction:
                case InspectorControl.NextAction:
                    inspectorAction = InspectorMove(inspectorAction, inspectorActions.Length, control == InspectorControl.NextAction);
                    RefreshInspectorOptions();
                    break;
                case InspectorControl.PreviousLevel:
                case InspectorControl.NextLevel:
                    inspectorLevel += control == InspectorControl.NextLevel ? 1 : -1;
                    inspectorSlot = 0;
                    RefreshInspectorOptions();
                    break;
                case InspectorControl.PreviousSlot:
                case InspectorControl.NextSlot:
                    inspectorSlot += control == InspectorControl.NextSlot ? 1 : -1;
                    break;
                case InspectorControl.PreviousOption:
                case InspectorControl.NextOption:
                    inspectorOption = InspectorMove(inspectorOption, InspectorOptionCount, control == InspectorControl.NextOption);
                    break;
                case InspectorControl.Preview:
                case InspectorControl.RemoveSpell:
                    if (!CaptainInspectCurrent(InspectorItem)) { inspectorStatus = "Copy changed. Refresh before editing."; break; }
                    captainInspectorSummary = CaptainInspectorDetails();
                    Guid argument = control == InspectorControl.RemoveSpell ? Guid.Empty : InspectorArgument();
                    if (DeadfireEnchantments.TryPreviewInspection(InspectorItem.Id, InspectorAction, argument,
                        inspectorLevel, inspectorSlot, out inspectorPreview, out inspectorStatus))
                        inspectorFocus = InspectorControl.Confirm;
                    break;
                case InspectorControl.Restore:
                    inspectorRestore = true;
                    inspectorFocus = InspectorControl.Confirm;
                    break;
                case InspectorControl.Confirm:
                    ConfirmEquipmentInspector();
                    break;
                case InspectorControl.Cancel:
                    inspectorRestore = false;
                    inspectorPreview = null;
                    inspectorFocus = InspectorControl.Refresh;
                    break;
            }
        }

        private void ConfirmEquipmentInspector()
        {
            inspectorFocus = InspectorControl.Refresh;
            if (inspectorRestore)
            {
                DeadfireTravelCheckpoint checkpoint = inspectorCheckpoint;
                inspectorRestore = false;
                inspectorStatus = "Restoring the native checkpoint…";
                StartCoroutine(DeadfireTravel.Restore(checkpoint, error =>
                {
                    inspectorStatus = error ?? "The previous save was restored.";
                    if (error == null)
                        inspectorCheckpoint = null;
                    if (inspectorOpen)
                        RefreshEquipmentInspector();
                }));
                return;
            }
            InspectionChange change = inspectorPreview;
            inspectorPreview = null;
            inspectorStatus = "Creating the native pre-edit checkpoint…";
            StartCoroutine(DeadfireEnchantments.ApplyInspection(change, (checkpoint, error) =>
            {
                if (checkpoint != null)
                    inspectorCheckpoint = checkpoint;
                inspectorStatus = error ?? "Equipment updated.";
                if (inspectorOpen)
                    RefreshEquipmentInspector();
            }));
        }

        private static int InspectorMove(int index, int count, bool forward) =>
            (index + (forward ? 1 : -1) + count) % count;

        private Guid InspectorArgument()
        {
            switch (InspectorAction)
            {
                case InspectionAction.AttachModifier:
                case InspectionAction.RemoveModifier: return inspectorMods[inspectorOption].ID;
                case InspectionAction.CopyModifiers: return inspectorSources[inspectorOption].Id;
                case InspectionAction.ExtendSpell:
                case InspectionAction.EditSpell: return inspectorSpellOptions[inspectorOption].ID;
                default: return Guid.Empty;
            }
        }

        private void DrawEquipmentInspector(Rect area)
        {
            inspectorHover = null;
            if (InspectorConfirming)
            {
                float left = area.x + 12f, width = area.width - 24f, top = area.y + 10f;
                string title = inspectorRestore ? "Restore equipment checkpoint" : "Review equipment edit";
                string description = inspectorRestore
                    ? "Reload " + inspectorCheckpoint.FileName + " and replace changes made since that save?"
                    : captainInspectorSummary + "\n" + inspectorPreview.Description + "\nCheckpoint  ·  " +
                        inspectorPreview.CheckpointLabel + ". Reloading discards all subsequent progress.";
                float height = Mathf.Max(55f, helpStyle.CalcHeight(new GUIContent(description), width));
                GUI.Label(new Rect(left, top, width, 27f), title, headingStyle);
                width -= 20f;
                height = Mathf.Max(height, helpStyle.CalcHeight(new GUIContent(description), width));
                float review = Mathf.Min(height, Mathf.Max(28f, area.height - 92f));
                inspectorReview = GUI.BeginScrollView(new Rect(left, top + 34f, width + 19f, review), inspectorReview,
                    new Rect(0f, 0f, width, height));
                try { GUI.Label(new Rect(0f, 0f, width, height), description, helpStyle); }
                finally { GUI.EndScrollView(); }
                DrawInspectorButton(new Rect(left, top + 42f + review, 85f, 26f), InspectorControl.Confirm, "Confirm");
                DrawInspectorButton(new Rect(left + 92f, top + 42f + review, 85f, 26f), InspectorControl.Cancel, "Cancel");
                return;
            }

            float contentHeight = InspectorSpell ? 444f : 352f;
            if (!pointerHelp)
            {
                float focusY = InspectorFocusRow();
                inspectorScroll.y = Mathf.Max(0f, Mathf.Clamp(inspectorScroll.y, focusY + 28f - area.height, focusY));
            }
            float innerWidth = area.width - (area.height < contentHeight ? 18f : 0f);
            inspectorScroll = GUI.BeginScrollView(area, inspectorScroll, new Rect(0f, 0f, innerWidth, contentHeight));
            try
            {
                const float x = 11f;
                float width = innerWidth - x * 2f;
                DrawInspectorButton(new Rect(x, 7f, 91f, 26f), InspectorControl.Return, "Branches");
                DrawInspectorButton(new Rect(x + 98f, 7f, 79f, 26f), InspectorControl.Refresh, "Refresh");
                DrawInspectorButton(new Rect(x + 184f, 7f, 123f, 26f), InspectorControl.Inspect, "Inspect in game");
                InspectionRow item = InspectorItem;
                string itemLabel = item == null ? "No party equipment" : $"{item.Name} · {item.Location}";
                DrawInspectorSelector(x, 41f, width, InspectorControl.PreviousItem, InspectorControl.NextItem, itemLabel);
                if (item != null)
                {
                    string identity = item.Id.ToString("N").Substring(24);
                    string count = item.Quantity == 1 ? string.Empty : $" · Quantity {item.Quantity}";
                    GUI.Label(new Rect(x + 73f, 69f, width - 73f, 25f), $"{identity}{count}", mutedStyle);
                    DrawInspectorSelector(x, 99f, width, InspectorControl.PreviousAction, InspectorControl.NextAction,
                        InspectorActionLabel());
                    if (InspectorSpell)
                    {
                        DrawInspectorSelector(x, 131f, width, InspectorControl.PreviousLevel, InspectorControl.NextLevel,
                            L("gear.spell.level", "Level {0} · {1}/{2}", inspectorLevel, inspectorSpells.Count,
                                GlobalGameSettingsGameData.Instance.GrimoireMaxSpellsPerLevel));
                        string spell = inspectorSlot >= inspectorSpells.Count ? "Empty" : inspectorSpells[inspectorSlot].GetDisplayName();
                        if (InspectorAction == InspectionAction.EditSpell)
                            DrawInspectorSelector(x, 163f, width, InspectorControl.PreviousSlot, InspectorControl.NextSlot, spell);
                        else GUI.Label(new Rect(x, 163f, width, 28f), InspectorActionLabel(), helpStyle);
                    }
                    if (!InspectorSelf)
                        DrawInspectorSelector(x, 195f, width, InspectorControl.PreviousOption, InspectorControl.NextOption, InspectorOptionLabel());
                    DrawInspectorButton(new Rect(x, 230f, 106f, 26f), InspectorControl.Preview, "Preview edit");
                    if (InspectorAction == InspectionAction.EditSpell)
                        DrawInspectorButton(new Rect(x + 114f, 230f, 117f, 26f), InspectorControl.RemoveSpell, "Remove spell");
                }
                if (inspectorCheckpoint != null)
                    DrawInspectorButton(new Rect(x, 263f, 148f, 26f), InspectorControl.Restore, "Restore checkpoint");
                if (!string.IsNullOrEmpty(inspectorStatus))
                    GUI.Label(new Rect(x, 294f, width, 55f), inspectorStatus, helpStyle);
                if (InspectorSpell)
                    GUI.Label(new Rect(x, 354f, width, 87f), DeadfireEnchantments.BookWarning(), helpStyle);
            }
            finally { GUI.EndScrollView(); }
        }

        private float InspectorFocusRow()
        {
            switch (inspectorFocus)
            {
                case InspectorControl.PreviousItem:
                case InspectorControl.NextItem: return 41f;
                case InspectorControl.PreviousAction:
                case InspectorControl.NextAction: return 99f;
                case InspectorControl.PreviousLevel:
                case InspectorControl.NextLevel: return 131f;
                case InspectorControl.PreviousSlot:
                case InspectorControl.NextSlot: return 163f;
                case InspectorControl.PreviousOption:
                case InspectorControl.NextOption: return 195f;
                case InspectorControl.Preview:
                case InspectorControl.RemoveSpell: return 230f;
                case InspectorControl.Restore: return 263f;
                default: return 7f;
            }
        }

        private string InspectorActionLabel()
        {
            switch (InspectorAction)
            {
                case InspectionAction.AttachModifier: return "Attach an authored modifier";
                case InspectionAction.RemoveModifier: return "Inspect or remove a modifier";
                case InspectionAction.CopyModifiers: return "Copy compatible modifiers";
                case InspectionAction.UnbindSoul: return L("plus.unbind", "Unbind and reset") + " · " + inspectorSoulbind;
                case InspectionAction.AdvanceSoulbind: return "Advance Soulbind · " + inspectorSoulbind;
                case InspectionAction.ClearAdded: return L("gear.reset.mods", "Remove added transferable modifiers");
                case InspectionAction.CompleteSoulbind: return L("gear.finish", "Complete safe Soulbind stages") + " · " + inspectorSoulbind;
                case InspectionAction.ExtendSpell: return L("plus.book.add", "Append an extra spell");
                case InspectionAction.TrimSpells: return L("plus.book.trim", "Trim extra spells at this level");
                case InspectionAction.EditSpell: return L("gear.edit.spells", "Edit grimoire spells");
                default: return string.Empty;
            }
        }

        private string InspectorOptionLabel()
        {
            if (InspectorOptionCount == 0)
                return "No options available";
            switch (InspectorAction)
            {
                case InspectionAction.AttachModifier:
                case InspectionAction.RemoveModifier:
                    var mod = inspectorMods[inspectorOption];
                    return mod.GetDisplayName() + " · " + (intrinsicModifiers.Contains(mod.ID) ?
                        L("gear.intrinsic", "Intrinsic") : InspectorAction == InspectionAction.AttachModifier ?
                        L("gear.compatible", "Compatible") : L("gear.added", "Added"));
                case InspectionAction.CopyModifiers:
                    return "From " + inspectorSources[inspectorOption].Name + " · " + inspectorSources[inspectorOption].Location + " · " +
                        inspectorSources[inspectorOption].Id.ToString("N").Substring(24);
                case InspectionAction.ExtendSpell:
                case InspectionAction.EditSpell: return "New spell: " + inspectorSpellOptions[inspectorOption].GetDisplayName();
                default: return string.Empty;
            }
        }

        private void DrawInspectorSelector(float x, float y, float width, InspectorControl previous, InspectorControl next, string value)
        {
            DrawInspectorButton(new Rect(x, y, 30f, 26f), previous, "‹");
            DrawInspectorButton(new Rect(x + 36f, y, 30f, 26f), next, "›");
            GUI.Label(new Rect(x + 73f, y, width - 73f, 26f), value, bodyStyle);
        }

        private void DrawInspectorButton(Rect rect, InspectorControl control, string label)
        {
            bool hover = rect.Contains(Event.current.mousePosition);
            if (hover)
                inspectorHover = control;
            bool enabled = InspectorControlEnabled(control);
            Fill(rect, enabled && (hover || (!pointerHelp && inspectorFocus == control)) ? Selection : Panel);
            bool previous = GUI.enabled;
            GUI.enabled = previous && enabled;
            try
            {
                if (GUI.Button(rect, LocalAction(label, rect, buttonStyle), buttonStyle))
                    ActivateEquipmentInspector(control);
            }
            finally { GUI.enabled = previous; }
        }
    }
}
