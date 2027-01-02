using System;
using System.Linq;
using UnityConsole.Reforged.Deadfire;

namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class DeadfireEnchantments
    {
        internal static string CaptainEffects(Target selected)
        {
            var names = Mods(selected.Item).Select(m => m.ItemModData.GetDisplayName()).ToArray();
            return selected.Location + "  ·  " + (selected.ActiveOwner == null ? "storage " + selected.Position : selected.Slot.ToString()) +
                "  ·  " + selected.Item.GetUniqueID() +
                "\nEffects in order  ·  " + (names.Length == 0 ? "none" : string.Join(" → ", names));
        }

        internal static string CaptainInspection(InspectionRow row)
        {
            if (row == null || !TryInspectionTarget(row.Id, out var target) || !row.CaptainCurrent(target))
                return "This copy changed. Refresh and select it again.";
            return CaptainEffects(target);
        }

        internal static bool CaptainInspectCurrent(InspectionRow row) =>
            row != null && TryInspectionTarget(row.Id, out var now) && row.CaptainCurrent(now);
    }
}

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private string captainInspectorSummary;

        private void CaptainRemoveUpgrade()
        {
            if (DeadfireEnchantments.TryPreviewRemoval(SelectedEnchantmentItem.ItemId, SelectedEnchantmentBranch.RecipeId,
                    out var preview, out enchantmentStatus))
                StageEnchantment(preview);
        }

        private void CaptainFreeUpgrade()
        {
            var selected = SelectedEnchantmentItem;
            if (selected == null || !CanLeaveCaptain()) return;
            var eligible = DeadfireEnchantments.LooseGear();
            var row = eligible.FirstOrDefault(r => r.Id == selected.ItemId && r.DefinitionId == selected.DefinitionId &&
                r.Location == selected.Location && r.CaptainCurrent(selected.CaptainTarget));
            if (row == null)
            {
                enchantmentStatus = "Store one unbound, ordinary copy outside combat. Quest items, grimoires and scripted gear are excluded.";
                return;
            }
            Activate(Control.Extensions);
            if (section != Control.Extensions) return;
            ShowDesk(Desk.FreeEnchant);
            freeRows = eligible;
            ReadLoose(row, false);
        }

        private string CaptainInspectorDetails()
        {
            if (InspectorItem == null) return "";
            string detail = DeadfireEnchantments.CaptainInspection(InspectorItem);
            if (InspectorSpell)
            {
                string old = inspectorSlot < inspectorSpells.Count ? inspectorSpells[inspectorSlot].GetDisplayName() : "Empty";
                return detail + "\nGrimoire chapter " + inspectorLevel + "  ·  slot " + (inspectorSlot + 1) + "  ·  " + old;
            }
            if (InspectorItem.HasSoulbind)
                return detail + "\nSoulbind  ·  " + DeadfireEnchantments.InspectSoulbind(InspectorItem.Id) +
                    ". Progression changes can skip authored unlock requirements.";
            return detail + "\nIndependent equipment modifiers";
        }
    }
}
