using System;
using System.Collections.Generic;
using System.Linq;
using Game;
using Game.GameData;
using UnityConsole.Reforged.Deadfire;
using UnityEngine;

namespace InfinityToolkit
{
    internal static partial class PillarsReward
    {
        // Kept separate from the names of the products, which are not collection identifiers.
        static readonly Dictionary<string,Guid> Collections=new Dictionary<string,Guid> {
            {"MER-001",new Guid("b904952b-7f0f-4974-8c8b-01f9e44954d6")},
            {"MER-002",new Guid("7e103bf4-01b4-4ea1-86be-a4cddb968875")},
            {"MER-003",new Guid("9c28cce2-31a9-4c07-acb0-4ce119fef414")}
        };
        static readonly Dictionary<string,Guid> Recovered=new Dictionary<string,Guid>();
        internal static bool LimitedItem(Guid id)
        {
            foreach (var spec in Records) if (id==spec.Id && IsLimited(spec.Audit)) return true;
            return false;
        }
        static bool Ready()
        {
            return GameState.IsMainThread && !GameState.IsLoading && !GameState.IsInSceneTransition &&
                GameState.IsInGameSession && GameState.PlayerCharacter!=null &&
                GameState.PlayerCharacter.Inventory!=null && PartyManager.Instance!=null;
        }
        static bool? Receipt(bool cosmic,Guid id)
        {
            if (!Ready() || id==Guid.Empty) return null;
            var tracker=PromotionalUnlockTracker.Instance;
            if (tracker==null) return null;
            var saved=cosmic ? tracker.m_claimedPetCodes : tracker.m_grantedScavengerBundles;
            if (saved==null || saved.Count>2048 || saved.Count(entry=>entry==id)>1) return null;
            return saved.Contains(id);
        }
        static string Proof(bool? receipt)
        {
            return receipt==null ? "unavailable" : receipt.Value ? "recorded" : "no matching record";
        }
        static bool Matches(Spec spec,Onyx.GameDataObject data)
        {
            return data!=null && spec.Matches(data.DebugName,data.ID) && spec.Type==data.GetType().Name;
        }
        static bool Footlocker(PromotionalItemCollectionGameData data)
        {
            if (data.DebugName!="PreOrderBonus") return false;
            var grants=data.PromotionalItemCollections.PromotionalItemCollection;
            if (grants.Length!=3) return false;
            foreach (var key in new [] {"MER-007","MER-008","MER-009"})
            {
                var spec=Lookup(key);
                if (grants.Count(g=>g!=null && g.ItemReferenceID==spec.Id && g.Quantity==1 &&
                    Matches(spec,g.ItemReference) && ReferenceEquals(g.ItemReference,ResourceManager.GetGameDataObject(spec.Id)))!=1)
                    return false;
            }
            return true;
        }
        sealed class Route
        {
            internal Guid Collection;
            internal bool Verified,Processed;
            internal string Text;
        }
        static Route Grant(Spec spec,ItemGameData data)
        {
            var result=new Route();
            if (spec.Audit=="MER-020" || spec.Audit=="MER-021" || spec.Audit=="MER-022")
            {
                var tracker=Ready()?PromotionalUnlockTracker.Instance:null;
                bool active=tracker!=null && tracker.CosmicPromos!=null && tracker.CosmicPromos.Count(p=>
                    p!=null && p.ItemReference!=null && p.ItemReference.ID==data.ID &&
                    ReferenceEquals(p.ItemReference.Data,data))==1;
                result.Text="Cosmic pet rule "+(active?"matched":"unavailable or unresolved")+
                    ". Native pet claim "+Proof(Receipt(true,data.ID))+". Separate from the tracked rewards.";
                return result;
            }
            var all=new List<PromotionalItemCollectionGameData>();
            ResourceManager.GetGameDataObjects(all);
            var hits=all.Where(c=>c!=null && c.PromotionalItemCollections!=null &&
                c.PromotionalItemCollections.PromotionalItemCollection!=null &&
                c.PromotionalItemCollections.PromotionalItemCollection.Any(i=>i!=null && i.ItemReferenceID==spec.Id)).ToList();
            Guid fixedId;
            bool fixedCollection=Collections.TryGetValue(spec.Audit,out fixedId);
            if (hits.Count!=1)
            {
                result.Text=hits.Count==0 ? "No matching loaded promotional collection." : "Multiple promotional collections reference this item.";
                if (fixedCollection) result.Text+=" Saved collection ID "+Proof(Receipt(false,fixedId))+".";
                else result.Text+=" Delivery history unresolved.";
                return result;
            }
            var match=hits[0];
            var entries=match.PromotionalItemCollections.PromotionalItemCollection;
            var processed=Receipt(false,match.ID);
            result.Collection=match.ID;
            result.Processed=processed==true;
            bool foot=spec.Audit=="MER-007" || spec.Audit=="MER-008" || spec.Audit=="MER-009";
            result.Verified=match.ID!=Guid.Empty && all.Count(c=>c!=null && c.ID==match.ID)==1 &&
                ReferenceEquals(ResourceManager.GetGameDataObject(match.ID),match) &&
                ((fixedCollection && match.ID==fixedId && entries.Length==1 && entries[0].Quantity==1 &&
                    ReferenceEquals(entries[0].ItemReference,data)) || (foot && Footlocker(match)));
            result.Text=(result.Verified ? "Matching collection" : "Unverified collection reference")+
                "   /   "+match.ID+". Saved processing "+Proof(processed)+". Processing precedes item delivery.";
            return result;
        }
        sealed class Count
        {
            readonly ItemGameData data;
            readonly HashSet<Item> seen=new HashSet<Item>();
            internal int Stash,Bags,Quick,Equipment,Ship;
            internal Item Stored;
            internal bool Full=true,Flag;
            internal int Total { get { return checked(Stash+Bags+Quick+Equipment+Ship); } }
            internal Count(ItemGameData definition) { data=definition; }
            internal int Include(Item item,bool stash=false)
            {
                if (item==null) return 0;
                if (item.ItemData==null) {Full=false;return 0;}
                if (item.ItemData.ID!=data.ID) return 0;
                if (!ReferenceEquals(item.ItemData,data) || item.Destroyed || item.IsPlaceholder ||
                    item.StackSize.IsAnyInfinity || item.StackSize.Value<=0 || !seen.Add(item))
                { Full=false;return 0; }
                if (stash) Stored=item;
                return item.StackSize.Value;
            }
            internal int Bag(BaseInventory store,bool stash=false)
            {
                if (store==null || store.ItemList==null) { Full=false;return 0; }
                int result=0;
                foreach (var item in store.ItemList) result=checked(result+Include(item,stash));
                return result;
            }
        }
        static Count Scan(ItemGameData data)
        {
            var c=new Count(data);
            var owner=GameState.PlayerCharacter.Inventory;
            // Native inventory properties can attach missing components. Inspection only reads existing ones.
            c.Stash=c.Bag(owner.GetComponent<StashInventory>(),true);
            var members=PartyManager.Instance.GetActivePrimaryPartyMembers();
            bool found=false;
            foreach (var member in members)
            {
                if (member==null) { c.Full=false;continue; }
                var bag=member.GetComponent<Inventory>();
                found|=ReferenceEquals(bag,owner);
                c.Bags+=c.Bag(bag);
                c.Quick+=c.Bag(member.GetComponent<QuickbarInventory>());
                var gear=member.GetComponent<Equipment>();
                if (gear==null || gear.EquippedItems==null) { c.Full=false;continue; }
                foreach (var item in gear) c.Equipment+=c.Include(item);
            }
            c.Full &= found;
            if (data is ShipUpgradeGameData)
            {
                var manager=ShipManager.Instance;
                if (manager==null) { c.Full=false;return c; }
                if (manager.AvailableFlags!=null) c.Flag=manager.AvailableFlags.Any(x=>ReferenceEquals(x,data));
                foreach (var ship in manager.GetPlayerShips())
                    if (ship!=null)
                        foreach (var fitting in ship.GetActiveUpgrades()) c.Ship+=c.Include(fitting);
            }
            return c;
        }
        static RewardStatus Snapshot(string audit,Spec spec)
        {
            if (spec==null) return null;
            if (!GameState.IsMainThread || GameState.IsLoading || GameState.IsInSceneTransition)
                return new RewardStatus { Note="Wait for the world to finish loading." };
            if (spec.Type=="Portrait")
            {
                var portrait=Ready()?GameState.PlayerCharacter.GetComponent<Portrait>():null;
                return PortraitFiles(spec,portrait!=null?portrait.TextureSmallPath:null);
            }
            if (spec.Type=="Appearance")
            {
                var paths=ResourceManager.GetAllAssetNames(AssetBundleHint.Items);
                int n=paths==null ? 0 : paths.Count(p=>String.Equals(p,spec.Path,StringComparison.OrdinalIgnoreCase));
                return new RewardStatus { Definition=n==1?"The exact asset path is indexed.":"The cosmetic path is missing or ambiguous in the item index.",
                    Inventory="Appearance asset. No inventory instance.",History="No individual receipt.",
                    Note="Variant names stay separate. The native index does not expose a serialized PathID." };
            }
            var raw=ResourceManager.GetGameDataObject(spec.Id);
            if (!Matches(spec,raw)) return new RewardStatus { Definition="The expected type, GUID and debug name could not be matched.",
                Inventory="Unresolved identity.",History="Unknown",Note="Check the installed data for this version." };
            var r=new RewardStatus { Definition=spec.Type+" matched by GUID and debug name.",
                Inventory="No current item count.",History="No individual promotional receipt available." };
            if (raw is PlayerVoiceGameData voice)
            {
                var player=Ready()?GameState.PlayerCharacter.GetComponent<CharacterStatsMutable>():null;
                r.Inventory=player==null || player.Speaker==null || voice.SpeakerReference==null?"Current voice unavailable.":
                    ReferenceEquals(player.Speaker,voice.SpeakerReference)?"Current speaker matches this voice.":"Current speaker differs.";
                return r;
            }
            var item=raw as ItemGameData;
            if (item==null) { r.Inventory="This record is not an inventory item.";return r; }
            bool label=spec.Title>=0 && spec.Title==item.DisplayName;
            bool icons=!String.IsNullOrEmpty(item.IconTextureSmall) && !String.IsNullOrEmpty(item.IconTextureLarge);
            r.Definition+=label ? " Title key "+item.DisplayName+"." : " Native title key unresolved.";
            if (!icons) r.Definition+=" Icon fields incomplete.";
            if (audit=="MER-169") r.Definition+=" Empty Sleeve lacks a verified short label. Inspection only.";
            var route=Grant(spec,item);
            r.History=route.Text;
            r.Note="Inventory and collection history cannot establish store ownership or transfer origin.";
            if (audit=="MER-004" || audit=="MER-005" || audit=="MER-006")
                r.Note+=" No verified Fig collection identity for recovery.";
            if (!Ready()) { r.Inventory="Load a stable party first.";return r; }
            var count=Scan(item);
            r.Inventory="Stash "+count.Stash+"   /   bags "+count.Bags+"   /   quick slots "+count.Quick+
                "   /   equipped "+count.Equipment+(item is ShipUpgradeGameData?
                "   /   ship fittings "+count.Ship+(count.Flag?"   /   flag listed":""):"")+(count.Full?"":"   /   incomplete");
            r.Note+=" Primary party only. Reserves and world containers are excluded.";
            int number=Int32.Parse(audit.Substring(4));
            if (number>=10 && number<=19)
            {
                var shops=DeadfireInventory.CurrentMerchants(spec.Id);
                r.Note+=" Current loaded vendors with matching stock: "+shops.Length+". Stock does not establish a purchase or Hunt grant.";
                if (audit=="MER-014") r.Note+=" No Golden Ring recovery.";
            }
            if (audit=="MER-002" || audit=="MER-003" || audit=="MER-008")
            {
                if (label && icons && Eligible(spec,item,route,count))
                {
                    if (DeadfireInventory.Catalog==null) DeadfireInventory.RestartCatalog(false);
                    if (DeadfireInventory.Entry(spec.Id)==null) r.Note+=" Wait for the inventory catalog, then inspect again.";
                    else if (PlanFor(spec,item,route,count)!=null)
                        r.Action=count.Total==0?"Review one stash copy":"Review undo of this stash copy";
                }
                if (r.Action==null) r.Note+=" Recovery needs verified processing, exact gear and an accessible party with no reserves.";
            }
            return r;
        }
        static string Session(Spec row) { return GameState.PlayerCharacter.SessionID.ToString("N")+"/"+row.Audit; }
        static bool Eligible(Spec spec,ItemGameData item,Route route,Count count)
        {
            if (!Ready() || GameState.PlayerCharacter.SessionID==Guid.Empty || GameState.InCombat ||
                GameState.Option==null || GameState.Option.TrialOfIron || ShipDuelManager.IsInCombatEncounter() ||
                PartyManager.Instance.GetPartyMembersOfInactiveStatus().Count!=0 ||
                !(item is EquippableGameData) || item.DisplayName!=spec.Title || spec.Title<0 ||
                String.IsNullOrEmpty(item.IconTextureSmall) || String.IsNullOrEmpty(item.IconTextureLarge) ||
                !Matches(spec,item) || !ReferenceEquals(ResourceManager.GetGameDataObject(spec.Id),item)) return false;
            Guid proof;
            bool seen=Recovered.TryGetValue(Session(spec),out proof);
            bool remove=count.Total==1;
            if (!Reviewable(spec.Audit,route.Verified,route.Processed,count.Full,count.Total,remove,seen)) return false;
            if (remove && (proof==Guid.Empty || count.Stash!=1 || count.Stored==null ||
                !DeadfireInventory.VerifiedDigitalCopy(count.Stored,proof))) return false;
            return PartyManager.Instance.GetAllPartyItems(true).Count(i=>i!=null && i.ItemData!=null && i.ItemData.ID==spec.Id)==count.Total;
        }
        static Plan Prepare(Spec spec)
        {
            if (spec==null || !Ready()) return null;
            var item=ResourceManager.GetGameDataObject(spec.Id) as ItemGameData;
            if (!Matches(spec,item)) return null;
            return PlanFor(spec,item,Grant(spec,item),Scan(item));
        }
        static Plan PlanFor(Spec spec,ItemGameData item,Route route,Count count)
        {
            if (!Eligible(spec,item,route,count)) return null;
            bool remove=count.Total==1;
            var entry=DeadfireInventory.Entry(spec.Id);
            if (entry==null || !ReferenceEquals(entry.Data,item) || !entry.Special || !entry.CanCopy || entry.Bound ||
                entry.Advanced || entry.Scripted || entry.Quest) return null;
            DeadfireInventory.Batch batch;
            string reason;
            if (!DeadfireInventory.PrepareBatch(new DeadfireInventory.BatchRequest {
                Kind=DeadfireInventory.Selection.One,Id=spec.Id,To=DeadfireInventory.Recipients.Stash,
                Amount=1,Remove=remove,Category=entry.Category },out batch,out reason) || batch.Lines.Count!=1 ||
                batch.Duplicates || batch.Planned!=1 || batch.Requested!=1 || batch.Specials!=1 ||
                !ReferenceEquals(batch.Lines[0].Entry,entry) || !ReferenceEquals(batch.Lines[0].Store,batch.Stash) ||
                (remove && !ReferenceEquals(batch.Lines[0].Existing,count.Stored))) return null;
            string token=Session(spec);
            var player=GameState.PlayerCharacter;
            int scene=GameState.NumSceneLoads;
            batch.DigitalCheck=()=>{
                if (!Ready() || !ReferenceEquals(player,GameState.PlayerCharacter) || GameState.NumSceneLoads!=scene ||
                    Session(spec)!=token) return false;
                var live=Scan(item);
                var source=Grant(spec,item);
                return live.Total==count.Total && source.Collection==route.Collection && Eligible(spec,item,source,live);
            };
            return new Plan(spec.Audit,(remove ? "Remove the one tracked stash copy" : "Add one local copy to the stash")+
                "   /   "+spec.Key+"   /   "+spec.Id+". Deadfire will create and verify a checkpoint before the change.",
                batch.DigitalCheck,done=>{
                    GameState.Instance.StartCoroutine(DeadfireInventory.ApplyBatch(batch,(checkpoint,error)=>{
                        if (error!=null)
                        {
                            if (checkpoint!=null) Recovered[token]=Guid.Empty;
                            done(error);return;
                        }
                        Recovered[token]=Guid.Empty;
                        try
                        {
                            if (checkpoint==null || !Ready() || Session(spec)!=token || batch.Verified!=1) throw new InvalidOperationException();
                            var after=Scan(item);
                            if (!after.Full || after.Total!=(remove?0:1)) throw new InvalidOperationException();
                            if (!remove)
                            {
                                if (after.Stored==null || !DeadfireInventory.VerifiedDigitalCopy(after.Stored,after.Stored.GetUniqueID()))
                                    throw new InvalidOperationException();
                                Recovered[token]=after.Stored.GetUniqueID();
                            }
                            done((remove?"Tracked copy removed.":"One new tracked copy verified. Inspect again to review undo.")+
                                " Checkpoint: "+checkpoint.FileName);
                        }
                        catch (Exception) { done("Readback uncertain. Restore the checkpoint before proceeding."); }
                    }));
                });
        }
    }
}

namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class DeadfireInventory
    {
        internal static bool VerifiedDigitalCopy(Item item,Guid id)
        {
            StashInventory stash;
            return item!=null && id!=Guid.Empty && item.GetUniqueID()==id && TryGetStash(out stash) &&
                StoredIn(stash,item) && IsTracked(item,stash) && item.LootedPreviously && !item.Original;
        }
    }
}
