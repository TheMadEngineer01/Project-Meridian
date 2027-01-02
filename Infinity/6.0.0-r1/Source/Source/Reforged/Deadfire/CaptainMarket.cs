using System;
using System.Collections.Generic;
using System.Linq;
using Game;
using Game.GameData;
using UnityConsole.Reforged.UI;

namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class CaptainRules
    {
        // A definition is shared by all copies. Even an identical regenerated copy
        // must never acquire the original's sale marker.
        private sealed class SaleLine
        {
            internal WeakReference Owner, Goods;
            internal Guid Instance, Data, Merchant;
            internal int Count;
            internal string Text;
            internal bool Removed;
        }

        private static readonly Queue<SaleLine> Sales = new Queue<SaleLine>();
        internal static int TradeRevision { get; private set; }

        internal static Store[] LoadedStores() => !Here ? Array.Empty<Store>() :
            UnityEngine.Object.FindObjectsOfType<Store>().Where(s => s != null && s.gameObject.activeInHierarchy).ToArray();

        internal static VendorGameData Merchant(Store store)
        {
            // Game.Store.CacheComponents gets the vendor from this same object.
            var vendor = store.GetComponent<Vendor>();
            return vendor == null || vendor.GameData == null ? null : vendor.GameData.Data;
        }

        internal static string Address(Store store)
        {
            var map = GameState.Instance?.CurrentMap;
            var scene = store.gameObject.scene.name;
            var area = map != null && String.Equals(scene, map.SceneName, StringComparison.OrdinalIgnoreCase)
                ? map.GetName(Gender.Neuter) + " · " + scene : scene;
            var vendor = Merchant(store);
            string name = vendor == null ? "" : vendor.GetVendorName() + " · " + vendor.DebugName + " · " + vendor.ID + " · ";
            return name + store.name + " #" + store.GetInstanceID() + " · " + area;
        }

        private static string Product(Item item) =>
            item.ItemData.GetDisplayName() + " × " + item.StackSize + " · " + item.ItemData.DebugName +
            " · " + item.ItemData.ID + " / " + item.GetUniqueID();

        private static SaleLine TrackSale(Store store, Item item)
        {
            // A missing label must never interfere with a completed native trade.
            try
            {
                var line = new SaleLine { Owner = new WeakReference(store), Goods = new WeakReference(item),
                    Instance = item.GetUniqueID(), Data = item.ItemData.ID, Count = (int)item.StackSize,
                    Merchant = Merchant(store)?.ID ?? Guid.Empty, Text = Address(store) + "\n" + Product(item) };
                if (Sales.Count == 512) Sales.Dequeue();
                Sales.Enqueue(line);
                return line;
            }
            catch (Exception) { return null; }
        }

        private static bool SameLot(SaleLine line, object store, Guid merchant, object item, Guid instance, Guid data, int count) =>
            !line.Removed && instance != Guid.Empty && data != Guid.Empty && count > 0 && line.Instance == instance &&
            line.Data == data && line.Count == count && merchant == line.Merchant &&
            ReferenceEquals(line.Owner.Target, store) && ReferenceEquals(line.Goods.Target, item);

        private static string Quote(Store store, Item item)
        {
            // The native store computes its basket using GetBuyValue. Never add
            // anything to the basket, generate stock, open UI or submit a purchase.
            try
            {
                var wallet = GameState.PlayerCharacter?.Inventory;
                if (wallet == null || wallet.Money.IsAnyInfinity) return "";
                var price = item.GetBuyValue(store);
                if (price.IsAnyInfinity || price.Value < 0) return "";
                return " · " + OverlayLocalization.Text("trade.quote", "Buy price / wallet") +
                    " " + price.Value + " / " + wallet.Money.Value;
            }
            catch (Exception) { return ""; } // Never infer a quote on an uninitialized merchant.
        }

        private static bool MatchesMarket(string text, string query) =>
            string.IsNullOrEmpty(query) || text.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;

        internal static string[] Market(string filter, bool past) => ReadMarket(filter, past, null);
        internal static IEnumerable<string> Stock(string filter) => Market(filter, false);

        internal static string[] ReadMarket(string filter, bool past, Store only)
        {
            if (!Here || !Active) return Array.Empty<string>();
            string query = (filter ?? "").Trim();
            var results = new List<string>();
            var index = new Dictionary<Guid,SaleLine>();
            var current = new Dictionary<SaleLine,string>();
            foreach (var line in Sales) index[line.Instance] = line;
            foreach (var store in LoadedStores())
            {
                if (!ReferenceEquals(only, null) && !ReferenceEquals(only, store)) continue;
                var stock = store.GetStoreInventory();
                if (stock == null) continue;
                Guid merchant = Merchant(store)?.ID ?? Guid.Empty;
                string address = Address(store);
                bool all = MatchesMarket(address, query);
                foreach (var item in stock)
                {
                    if (item == null || item.Destroyed || item.ItemData == null) continue;
                    var uid = item.GetUniqueID();
                    string buyback = null;
                    if (index.TryGetValue(uid, out var sale) &&
                        SameLot(sale, store, merchant, item, uid, item.ItemData.ID, (int)item.StackSize))
                        current[sale] = buyback = Quote(store, item);
                    if (past) continue;
                    string text = Product(item);
                    if (all || MatchesMarket(text, query) || (buyback != null && query == "↩"))
                        results.Add((buyback != null ? "↩  " : "") + address + "\n" + text + buyback);
                }
            }
            if (past)
            {
                foreach (var line in Sales.Reverse())
                {
                    if (!ReferenceEquals(only, null) && !ReferenceEquals(only, line.Owner.Target)) continue;
                    var owner = line.Owner.Target as Store;
                    string status = current.TryGetValue(line, out var price) ? "↩" + price : line.Removed
                        ? OverlayLocalization.Text("trade.removed", "Removed by cleanup")
                        : owner == null || !owner.gameObject.activeInHierarchy
                        ? OverlayLocalization.Text("trade.unloaded", "Merchant unavailable")
                        : OverlayLocalization.Text("trade.unknown", "No current match");
                    if (MatchesMarket(line.Text, query) || MatchesMarket(status, query))
                        results.Add(status + "\n" + line.Text);
                }
            }
            return results.ToArray();
        }
    }
}
