using System;
using System.Linq;
using Game.GameData;
using UnityConsole.Reforged.Deadfire;
using static UnityConsole.Reforged.Deadfire.DeadfireEnchantments;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private InspectionRow[] freeRows;
        private InspectionRow freeTarget;
        private ItemModGameData[] freeChoices;
        private DeadfireTravelCheckpoint freeSave;
        private bool freeRemove, freeBusy;

        private void ClearFreeSelection()
        {
            freeRows = null;
            freeChoices = null;
            freeTarget = null;
            freeRemove = false;
        }

        private void RefreshFreeGear()
        {
            ClearFreeSelection();
            freeRows = LooseGear();
            findText = "";
            pageIndex = rowIndex = 0;
            deskScroll = UnityEngine.Vector2.zero;
        }

        private void ReadLoose(InspectionRow item, bool remove)
        {
            freeChoices = LooseModifiers(item.Id, remove);
            freeTarget = item;
            freeRemove = remove;
            findText = "";
            pageIndex = rowIndex = 0;
            deskScroll = UnityEngine.Vector2.zero;
        }

        private void FreeEnchantments()
        {
            if (freeBusy) { DeskLine("Waiting for the checkpoint…"); return; }
            DeskLine("Reload is a separate confirmation. Changing Watcher, map, scene or game session invalidates the shortcut.");
            if (!FreeReady)
            {
                DeskLine("Load a regular local game outside combat, dialogue, trading and travel.");
                return;
            }
            if (freeSave != null && DeadfireStoryContext.TryRead(out var ctx, out _) && ctx.Matches(freeSave))
            {
                var saved = freeSave;
                Row("Undo by reloading the last enchantment checkpoint", () =>
                    AskDesk("Reload " + saved.FileName + "? All progress since that save will be lost.", () =>
                    {
                        if (freeBusy || !FreeReady || !ReferenceEquals(freeSave, saved) ||
                            !DeadfireStoryContext.TryRead(out var here, out _) || !here.Matches(saved))
                        { notice = "The checkpoint context changed."; return; }
                        if (!DeadfireTravel.RequestLocalRestore(saved, out var reason))
                        { notice = reason; return; }
                        freeSave = null;
                        ClearFreeSelection();
                        notice = "Deadfire accepted the checkpoint load request.";
                    }));
            }
            DeskLine("Choose a single unequipped item from inventory or stash. Search by name or ID. " +
                "This experiment ignores recipes and item families. Only standalone, reversible modifier types are listed.");
            Row("Refresh stored gear", RefreshFreeGear);
            if (freeRows == null) return;
            if (freeTarget == null)
            {
                DeskQuery();
                var rows = freeRows.Where(r => HasText(r.Name) || HasText(r.Id.ToString()) ||
                    HasText(r.DefinitionId.ToString()) || HasText(r.Location)).ToArray();
                if (rows.Length == 0) { DeskLine("No matching loose equipment."); return; }
                Pager(rows.Length);
                foreach (var row in rows.Skip(pageIndex * 8).Take(8))
                    Row(row.Name + " · " + row.Location + " · " + row.Id.ToString("N").Substring(0, 8),
                        () => ReadLoose(row, false), "Instance " + row.Id + "\nDefinition " + row.DefinitionId);
                return;
            }
            DeskLine(freeTarget.Name + " · " + freeTarget.Location + " · " + freeTarget.Id);
            Row(freeRemove ? "Switch to adding enchantments" : "Switch to removing enchantments",
                () => ReadLoose(freeTarget, !freeRemove));
            DeskQuery();
            var choices = freeChoices.Where(m => m != null && (HasText(m.DebugName) ||
                HasText(m.GetDisplayName()) || HasText(m.ID.ToString()))).ToArray();
            if (choices.Length == 0) { DeskLine("No matching supported modifiers."); return; }
            Pager(choices.Length);
            foreach (var mod in choices.Skip(pageIndex * 8).Take(8))
                Row((freeRemove ? "Remove " : "Add ") + mod.GetDisplayName() + " · " + mod.DebugName,
                    () => PreviewFree(mod), mod.ID.ToString());
        }

        private void PreviewFree(ItemModGameData mod)
        {
            if (!PreviewLoose(freeTarget, mod, freeRemove, out var plan, out var problem))
            { notice = problem ?? "Refresh this item before trying again."; return; }
            AskDesk(CaptainInspection(freeTarget) + "\n" + plan.Description +
                "\nRecipe and family checks are skipped. Cross-family effects are uncertain. Reloading the checkpoint discards later progress.", () =>
            {
                if (freeBusy || !FreeReady) { notice = "Wait for the active operation."; return; }
                freeBusy = true;
                try
                {
                    StartCoroutine(ApplyInspection(plan, (saved, error) =>
                    {
                        freeBusy = false;
                        if (saved != null && plan.Context.Matches(saved)) freeSave = saved;
                        ClearFreeSelection();
                        notice = error ?? "Modifier list verified. To undo, reload the checkpoint before leaving this area.";
                    }));
                }
                catch { freeBusy = false; throw; }
            });
        }
    }
}
