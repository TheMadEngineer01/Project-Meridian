using System;
using System.Linq;
using Game;
using Game.GameData;
using UnityEngine;
using UnityConsole.Reforged.Deadfire;
namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private ShipConfiguration provisionTarget;
        private Guid provisionSession;
        private bool repeatStock;
        private Player provisionOwner;
        private float nextProvision;
        private static bool MayProvision()=>CaptainRules.Here && !GameState.InCombat && !ShipDuelManager.IsInCombatEncounter() &&
            !DeadfireLegacyOptions.IsShopOpen && !GameState.IsCutsceneOrConversationRunning() && ScriptedInteraction.ActiveInteraction==null &&
            GameState.Option?.TrialOfIron==false && ShipManager.Instance!=null && ShipCrewManager.Instance!=null;
        private void ProvisionTick()
        {
            if(provisionTarget==null || Time.realtimeSinceStartup<nextProvision)return;
            nextProvision=Time.realtimeSinceStartup+2;
            if(!CaptainRules.Here || provisionSession!=GameState.PlayerCharacter.SessionID || !ReferenceEquals(provisionOwner,GameState.PlayerCharacter) ||
                ShipManager.Instance==null || !ReferenceEquals(ShipManager.Instance.GetActivePlayerShip(),provisionTarget))
            {provisionTarget=null;return;}
            if(!MayProvision() || !WorldMapGlobal.IsWorldMapActive || IsOpen) return;
            if(!DeadfireShipService.TryPreview(DeadfireShipService.Service.Restock,out var restock,out _) ||
                !ReferenceEquals(restock.Ship,provisionTarget))return;
            if(!restock.Current.Where((qty,i)=>(long)qty*2<restock.Maximum[i]).Any())return;
            // Disarm first. Only a successful refill can rearm a recurring request.
            var current=provisionTarget;
            provisionTarget=null;
            if(DeadfireShipService.TryApply(restock,out _) && repeatStock)provisionTarget=current;
        }
        private void DeskFleet()
        {
            if(!MayProvision()){DeskLine(L("fleet.safe","Load a ship outside combat, shops and scripted scenes. Trial of Iron is excluded."));return;}
            var ships=ShipManager.Instance;
            ShipConfiguration active=ships.GetActivePlayerShip();
            var inv=GameState.PlayerCharacter.Inventory;
            if(active==null || !active.IsPlayerShip || inv==null){DeskLine(L("fleet.none","No active ship."));return;}
            DeskLine("Active ship  ·  " + active.ShipName +
                "\nFirst stack is served first. Coverage uses the current daily rate. One-time and repeating refills stop on ship change or load.");
            foreach(var ship in ships.GetPlayerShips().Where(s=>s!=null && s.IsPlayerShip))
                DeskLine((ReferenceEquals(active,ship)?"◆  ":"")+ship.ShipName+"   ·   "+
                    ship.CurrentHullHealth+"/"+ship.GetMaxHullHealth()+"    "+ship.CurrentSailHealth+"/"+ship.GetMaxSailHealth());
            bool armed=provisionTarget!=null && !repeatStock;
            Row(L("fleet.auto","One automatic restock")+"   ·   "+(armed?L("desk.on","On"):L("desk.off","Off")),()=>
            {
                if(armed){provisionTarget=null;return;}
                AskDesk(active.ShipName+"\n"+L("fleet.threshold","At sea, when one supply falls below half, refill ammunition, medicine and repairs once. Changing ships or loading cancels. The added stock can persist in saves."),()=>
                {
                    if(!MayProvision() || !ReferenceEquals(ships.GetActivePlayerShip(),active))return;
                    provisionOwner=GameState.PlayerCharacter;provisionSession=provisionOwner.SessionID;repeatStock=false;provisionTarget=active;
                });
            });
            bool ongoing=provisionTarget!=null && repeatStock;
            Row(L("fleet.repeat","Keep ship stores stocked")+"   ·   "+(ongoing?L("desk.on","On"):L("desk.off","Off")),()=>
            {
                if(ongoing){provisionTarget=null;repeatStock=false;return;}
                AskDesk(active.ShipName+"\n"+L("fleet.ongoing","Repeat at sea when a supply drops below half. Refills ammunition, medicine and repairs. Switching ships or loading stops it. Added stock persists."),()=>
                {
                    if(!MayProvision() || !ReferenceEquals(ships.GetActivePlayerShip(),active))return;
                    provisionOwner=GameState.PlayerCharacter;provisionSession=provisionOwner.SessionID;repeatStock=true;provisionTarget=active;
                });
            });
            DrawQueue(active,inv.ShipFoodInventory,true);
            DrawQueue(active,inv.ShipDrinkInventory,false);
        }
        private void DrawQueue(ShipConfiguration ship,BaseInventory inv,bool food)
        {
            if(inv==null)return;
            string title=food?L("fleet.food","Food"):L("fleet.drink","Drink");
            var crew=ShipCrewManager.Instance;
            var before=food?crew.FoodRate:crew.DrinkRate;
            var after=before==ShipSupplyRate.Normal?ShipSupplyRate.Double:before==ShipSupplyRate.Double?ShipSupplyRate.Half:ShipSupplyRate.Normal;
            int daily=ship.GetDailyUsage(food?DailyResourceType.Food:DailyResourceType.Drink,null);
            int units=inv.GetItemCount().Value;
            string capacity=title+"   ·   "+units+" in stock  ·  "+daily+" per day  ·  "+(daily>0?(units/daily).ToString():"—")+" "+L("fleet.days","days");
            DeskLine(capacity);
            Row(title+"   ·   "+before,()=>AskDesk(ship.ShipName+"   ·   "+title+"   "+before+" → "+after+"\n"+
                L("fleet.rate","Changes daily consumption and morale. The game applies the ration at its next daily update."),()=>
                {
                    if(!MayProvision() || crew!=ShipCrewManager.Instance || !ReferenceEquals(ShipManager.Instance.GetActivePlayerShip(),ship) ||
                        (food?crew.FoodRate:crew.DrinkRate)!=before)return;
                    if(food)crew.SetFoodRate(after);else crew.SetDrinkRate(after);
                    notice=title+"   ·   "+(food?crew.FoodRate:crew.DrinkRate);
                }));
            var queue=inv.ItemList.Where(i=>i!=null && !i.Destroyed).OrderBy(i=>i.UiSlot).ToArray();
            if(queue.Length!=inv.ItemList.Count || queue.Any(i=>i.UiSlot<0 || i.StackSize.IsAnyInfinity || (int)i.StackSize<1) ||
                queue.Select(i=>i.UiSlot).Distinct().Count()!=queue.Length)return;
            for(int pos=0;pos<queue.Length;pos++)
            {
                int index=pos;
                var item=queue[index];
                string name=item.ItemData.GetDisplayName()+"   × "+(int)item.StackSize;
                Row((index==0?"◆  ":"↑  ")+name,()=>
                {
                    var slots=queue.Select(i=>i.UiSlot).ToArray();
                    var counts=queue.Select(i=>(int)i.StackSize).ToArray();
                    AskDesk(title+"   ·   "+name+"\n"+L("fleet.first","Serve this stack first. All quantities stay unchanged."),()=>
                    {
                        if(!MayProvision() || !ReferenceEquals(ship,ShipManager.Instance.GetActivePlayerShip()) ||
                            !ReferenceEquals(inv,food?(BaseInventory)GameState.PlayerCharacter.Inventory.ShipFoodInventory:GameState.PlayerCharacter.Inventory.ShipDrinkInventory) ||
                            !inv.ItemList.OrderBy(i=>i.UiSlot).SequenceEqual(queue) ||
                            queue.Where((i,k)=>i.UiSlot!=slots[k] || (int)i.StackSize!=counts[k]).Any())return;
                        try
                        {
                            for(int i=index;i>0;i--)queue[i-1].UiSlot=slots[i];
                            item.UiSlot=slots[0];
                            if(!ReferenceEquals(inv.ItemList.OrderBy(i=>i.UiSlot).First(),item) || inv.GetItemCount().Value!=units)
                                throw new InvalidOperationException();
                            notice=title+"  ·  "+name;
                        }
                        catch {for(int i=0;i<queue.Length;i++)queue[i].UiSlot=slots[i];throw;}
                    });
                },null,index!=0);
            }
        }
    }
}
