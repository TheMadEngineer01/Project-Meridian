using System;
using Game;
using System.Linq;
using UnityConsole.Reforged.Deadfire;
namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private string[] storeRows;
        private Store marketStore;
        private string marketQuery, lastMarketRefresh;
        private int marketRevision, marketScene;

        private void RefreshMarket(bool past, Store store = null)
        {
            marketStore=store;
            storeRows=null;
            marketScene=GameState.NumSceneLoads;
            marketRevision=CaptainRules.TradeRevision;
            marketQuery=findText;
            storeRows=CaptainRules.ReadMarket(findText,past,store);
            if (!past) lastMarketRefresh=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            pageIndex=0;
            notice=past?L("trade.past","Recent sold items"):L("trade.snapshot","Loaded stock at last refresh");
        }
        private void DeskTrade()
        {
            DeskLine(L("trade.help","Only direct sales with matched payment and intact single items qualify. Merged stacks, mixed buy/sell transactions, special containers, quest goods and soulbound items stay with the merchant."));
            bool clean=CaptainRules.Cleanup, protect=CaptainRules.Protect;
            if (clean) DeskLine("Buyback warning  ·  The next qualifying sale permanently removes matching goods." +
                (protect ? " Unique items are protected." : " Unique items can also be removed."));
            if (lastMarketRefresh != null) DeskLine("Last stock refresh  ·  " + lastMarketRefresh + " local time");
            bool can=CaptainRules.Here && CaptainRules.TradeAvailable && !DeadfireLegacyOptions.IsShopOpen;
            string yes=L("desk.on","On"), no=L("desk.off","Off");
            string toggle=L("trade.toggle","Remove eligible sales"),keep=L("trade.keep","Keep uniques");
            Row(toggle+"   ·   "+(clean?yes:no),()=>AskTrade(!clean,protect),null,can);
            Row(keep+"   ·   "+(protect?yes:no),()=>AskTrade(clean,!protect),null,can);
            DeskLine(L("trade.info","Browse loaded stock. ↩ marks an exact sale observed this session. The shop determines buyback eligibility. Refresh after trading or a restock."));
            DeskQuery();
            Row(L("trade.lookup","Refresh merchant stock"),()=>RefreshMarket(false),null,CaptainRules.Here);
            Row(L("trade.past","Recent sold items"),()=>RefreshMarket(true),null,CaptainRules.Here);
            if(storeRows!=null && marketScene==GameState.NumSceneLoads && marketQuery==findText && marketRevision==CaptainRules.TradeRevision &&
                (ReferenceEquals(marketStore,null) || marketStore!=null && marketStore.gameObject.activeInHierarchy))
            {
                Pager(storeRows.Length);
                foreach(string s in storeRows.Skip(pageIndex*8).Take(8)) DeskLine(s);
            }
            if(CaptainRules.LastSale!=null)
            {
                DeskLine(L("trade.receipts","Recent sales · copper credited · removed / offered · transaction time"));
                foreach(string receipt in CaptainRules.History)DeskLine(receipt);
            }
        }
        private void AskTrade(bool clean,bool keep)
        {
            string on=L("desk.on","On"), off=L("desk.off","Off");
            string state=L("trade.toggle","Remove eligible sales")+" · "+(clean?on:off)+"\n"+L("trade.keep","Keep uniques")+" · "+(keep?on:off);
            AskDesk(state+"\n"+L("trade.warn","Removed goods cannot be bought back. Turning off unique protection can permanently remove unique items. Make a separate save before trading."),()=>
                notice=CaptainRules.ConfigureTrade(clean,keep)?state:L("desk.shop","Close the shop first."));
        }
    }
}
