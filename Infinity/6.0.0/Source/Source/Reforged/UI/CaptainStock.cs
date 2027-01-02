using System;
using System.Collections.Generic;
using System.Globalization;
using Game;
using UnityConsole.Reforged.Deadfire;
using UnityEngine;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private string captainCopper = "1";
        private const string CaptainCopperField = "Reforged.Inventory.Copper";
        private float CaptainExtraRows => (InventoryPageSize - 3) * InventoryRowStep;
        private readonly Dictionary<Guid, Texture> captainIcons = new Dictionary<Guid, Texture>();
        private string captainStockReview;
        private Vector2 captainStockReviewScroll;

        private bool CaptainCopper(out int value) =>
            int.TryParse(captainCopper, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value > 0;

        private void SizeCaptainStock(float height)
        {
            int size = Mathf.Clamp(3 + Mathf.FloorToInt((height - 490) / InventoryRowStep), 3, 8);
            if (size == InventoryPageSize) return;
            int anchor = inventoryPage * InventoryPageSize;
            bool moving = inventoryFocused.HasValue && inventoryFocused >= InventoryControl.Item0 &&
                inventoryFocused <= InventoryControl.Item7;
            if (moving) anchor = InventoryItemIndex(inventoryFocused.Value);
            InventoryPageSize = size;
            inventoryPage = Math.Min(InventoryPageCount - 1, anchor / size);
            if (moving) inventoryFocused = (InventoryControl)((int)InventoryControl.Item0 + anchor % size);
        }

        private float CaptainThumbnail(DeadfireInventoryItem item, float x, float y)
        {
            if (!captainIcons.TryGetValue(item.ItemId, out Texture icon))
            {
                if (captainIcons.Count >= 48) captainIcons.Clear();
                string path = DeadfireInventory.Entry(item.ItemId)?.Data?.IconTextureSmall;
                try { if (!string.IsNullOrWhiteSpace(path)) icon = ResourceManager.LoadTextureFromPath(path); }
                catch (Exception) { icon = null; }
                captainIcons[item.ItemId] = icon;
            }
            if (icon != null) GUI.DrawTexture(new Rect(x, y + 1, 24, 24), icon, ScaleMode.ScaleToFit);
            return 28;
        }

        private HelpTopic CaptainItemHelp()
        {
            var current = pointerHelp ? inventoryHovered ?? inventoryFocused : inventoryFocused;
            if (!current.HasValue) return InventoryItemHelp;
            int i = InventoryItemIndex(current.Value);
            if (i < 0 || i >= inventoryResults.Count) return InventoryItemHelp;
            var item = DeadfireInventory.Entry(inventoryResults[i].ItemId);
            if (item == null) return InventoryItemHelp;
            string source = item.Test ? "Possible test content" :
                item.LootCount + item.RecipeCount + item.LoadoutCount > 0 ? "Reference leads available" : "No source indexed";
            string ownership = item.Data.ID == selectedInventoryItem && inventoryQuantity >= 0
                ? inventoryQuantity + " eligible in stash" : "Select for stash count";
            return new HelpTopic("captain.item." + item.Data.ID, item.Row.Name,
                item.Data.DebugName + "  ·  " + item.Data.ID + "\n" + ownership + "  ·  " + source +
                "\nDetails, sets & loot shows quality, loaded shops and reference leads.\n" + CheckItemHelp(item));
        }

        private float DrawCaptainTransaction(Rect area, string message)
        {
            if (message != captainStockReview) captainStockReviewScroll = Vector2.zero;
            captainStockReview = message;
            float width = Mathf.Max(1, area.width - 48);
            float height = Mathf.Max(56, Mathf.Ceil(helpStyle.CalcHeight(new GUIContent(message), width)) + 8);
            float panel = Mathf.Min(height, Mathf.Max(32, area.height - 88));
            captainStockReviewScroll = GUI.BeginScrollView(new Rect(area.x + 13, area.y + 44, width + 20, panel),
                captainStockReviewScroll, new Rect(0, 0, width, height));
            try { GUI.Label(new Rect(0, 0, width, height), message, helpStyle); }
            finally { GUI.EndScrollView(); }
            return panel;
        }
    }
}
