using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using Game;
using Game.GameData;
using Game.UI;
using HarmonyLib;
using UnityEngine;
namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class CaptainRules
    {
        private sealed class Trade
        {
            internal Store Vendor;
            internal BaseInventory Selling,Stock;
            internal PlayerInventory Wallet;
            internal int Before;
            internal long Total,Start;
            internal Dictionary<Item,int> Lots=new Dictionary<Item,int>();
        }
        internal static bool TradeAvailable {get;private set;}
        internal static bool Cleanup {get;private set;}
        internal static bool Protect {get;private set;}=true;
        internal static string LastSale {get;private set;}
        private static readonly Queue<string> Receipts=new Queue<string>();
        internal static IEnumerable<string> History => Receipts.Reverse();
        internal static bool ConfigureTrade(bool cleanup,bool protect)
        {
            if(!TradeAvailable || !Active || DeadfireLegacyOptions.IsShopOpen || !Here)return false;
            Cleanup=cleanup;Protect=protect;return true;
        }
        private static void ResetTrade()
        {
            TradeRevision++;Sales.Clear();Receipts.Clear();LastSale=null;Cleanup=false;Protect=true;
        }
        private static readonly System.Reflection.FieldInfo Primary=AccessTools.Field(typeof(Store),"PrimaryInventory");
        private static void InstallTrade()
        {
            TradeAvailable=false;
            try
            {
                var method=AccessTools.DeclaredMethod(typeof(UIStoreStorePage),"FinalizeTransaction");
                owner.Patch(method,new HarmonyMethod(typeof(CaptainRules),nameof(BeforeSale)),
                    new HarmonyMethod(typeof(CaptainRules),nameof(AfterSale)));
                Installed.Add(method);TradeAvailable=true;
            }
            catch(Exception ex){UnityEngine.Debug.LogWarning("Trade tracking unavailable: "+ex.GetBaseException().Message);}
        }
        private static bool Disposable(Item i)
        {
            if(i==null || i.Destroyed || i.ItemData==null || (int)i.StackSize!=1 || i.MaxStackSize!=1)return false;
            var d=i.ItemData;
            if(!d.IsJunk && !(d is EquippableGameData))return false;
            if(d.ID==Guid.Empty || d.IsCurrency || d.IsPlaceholder || d.NeverDropAsLoot || d.IsAdventuringItem ||
               d.IsQuestItem || d.FilterType==ItemFilter.Quest || d.GetComponent<SoulbindComponent>()!=null ||
               d.GetComponent<DataScriptEventComponent>()!=null || (Protect && d.IsUnique))return false;
            if(d is EquippableGameData gear)
            {
                var eq=gear.EquippableComponent;
                if(eq==null || eq.CannotUnequip || eq.AttackSummonID!=Guid.Empty ||
                    eq.EquipmentSlot==PermittedEquipmentSlot.Pet || eq.EquipmentSlot==PermittedEquipmentSlot.Prop)return false;
            }
            return true;
        }
        private static void BeforeSale(Store ___m_Store,BaseInventory ___ToSellItems,BaseInventory ___ToBuyItems,
            PlayerInventory ___m_playerInventory,out Trade __state)
        {
            __state=null;
            try
            {
                if(!Active || !Here || ___m_Store==null || ___m_playerInventory==null || ___ToBuyItems==null ||
                    ___ToSellItems==null || !___ToBuyItems.IsEmpty() || ___ToSellItems.IsEmpty())return;
                var stock=___m_Store.GetStoreInventory();
                if(stock==null)return;
                var t=new Trade { Vendor=___m_Store,Wallet=___m_playerInventory,Before=(int)___m_playerInventory.Money,
                    Stock=stock,Selling=___ToSellItems,Start=Stopwatch.GetTimestamp() };
                foreach(var item in ___ToSellItems.ItemList)
                {
                    if(item==null || item.Destroyed || stock.Contains(item) || t.Lots.ContainsKey(item))return;
                    int price=(int)item.GetSellValue(t.Vendor);
                    if(price<0)return;
                    t.Total+=price;
                    t.Lots.Add(item,(int)item.StackSize);
                }
                if(t.Total>0 && (t.Before+t.Total)<=int.MaxValue)__state=t;
            }
            catch(Exception){__state=null;}
        }
        private static void AfterSale(Trade __state,UIInventoryItemGrid ___StoreGrid)
        {
            TradeRevision++;
            var t=__state;
            if(t==null)return;
            try
            {
                if(!Active || !Here || !t.Selling.IsEmpty() || t.Vendor==null ||
                    !ReferenceEquals(t.Vendor.GetStoreInventory(),t.Stock) || (int)t.Wallet.Money!=t.Before+t.Total)return;
                int removed=0;
                foreach(var pair in t.Lots)
                {
                    var item=pair.Key;
                    if(item.Destroyed || (int)item.StackSize!=pair.Value || !t.Stock.Contains(item))continue;
                    // Follow the exact sold instance. A merge, clone or ambiguous container keeps buyback intact.
                    var actual=item.StoredInventory as BaseInventory;
                    if(actual==null || !actual.Contains(item) || (int)t.Wallet.Money!=t.Before+t.Total)continue;
                    var line=TrackSale(t.Vendor,item);
                    if(!Cleanup || !Disposable(item))continue;
                    if(!ReferenceEquals(actual,t.Stock) && (!(t.Stock is CombinedInventory) ||
                        !ReferenceEquals(actual,Primary?.GetValue(t.Vendor))))continue;
                    var outItem=t.Stock.RemoveItem(item);
                    if(!ReferenceEquals(item,outItem) || actual.Contains(item) || t.Stock.Contains(item))
                    {
                        if(outItem!=null && !outItem.Destroyed && !actual.Contains(outItem))actual.AddItem(outItem);
                        break;
                    }
                    if(line!=null)line.Removed=true;
                    outItem.Destroy();
                    removed++;
                }
                if(removed>0 && ___StoreGrid!=null)___StoreGrid.Reload();
                double ms=(Stopwatch.GetTimestamp()-t.Start)*1000.0/Stopwatch.Frequency;
                LastSale=t.Vendor.name+"   +"+t.Total+"   ·   −"+removed+" / "+t.Lots.Count+"   ·   "+ms.ToString("0.00")+" ms";
                if(Receipts.Count==16)Receipts.Dequeue();Receipts.Enqueue(LastSale);
            }
            catch(Exception e){ Cleanup=false; UnityEngine.Debug.LogWarning("Sale tracking suspended: "+e.GetBaseException().Message); }
        }
    }
}
