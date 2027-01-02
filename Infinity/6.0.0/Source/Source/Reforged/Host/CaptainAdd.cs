using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Game;
using Game.GameData;
using UnityEngine;
using UnityConsole.Reforged.Deadfire;

namespace InfinityToolkit
{
    // Local stash creation only. The shared opt-in and manual-save acknowledgment precede dispatch.
    internal static partial class PillarsReward
    {
        static Addition lastAddition;
        static Context restoreWorld;
        static DeadfireTravelCheckpoint restorePoint;
        static Completion adding;
        static int registration;

        internal static void RegisterAdditions()
        {
            ++registration;
            lastAddition=null;
            restoreWorld=null;
            restorePoint=null;
            if (adding!=null) adding.Finish(false,"The host changed. Inspect the current inventory before retrying.");
            Hub.CheckAddition=CheckAddition;
            Hub.AddRewards=AddRewards;
            Hub.UndoLabel=UndoLabel;
            Hub.UndoAddition=UndoAddition;
            Hub.RestoreLabel=RestoreLabel;
            Hub.RestoreAddition=RestoreAddition;
        }

        // Independent of the recovery allow-list. The exact component layouts on both builds match.
        sealed class Template
        {
            internal readonly string Slot,Kind;
            internal readonly bool Unique;
            internal readonly Guid Reference;
            internal readonly Guid[] Mods;
            internal Template(string slot,bool unique=false,string kind="None",string reference=null,params string[] mods)
            {
                Slot=slot; Unique=unique; Kind=kind;
                Reference=reference==null?Guid.Empty:new Guid(reference);
                Mods=mods.Select(v=>new Guid(v)).ToArray();
            }
            internal bool Extra { get { return Slot!="Pet" && Slot!="Flag"; } }
            internal bool Valid(Spec row,ItemGameData item)
            {
                if (!Matches(row,item) || item.ItemComponent==null || item.Components==null ||
                    item.DisplayName!=row.Title || row.Title<0 || item.IsQuestItem || item.IsPlaceholder ||
                    item.IsAdventuringItem || item.IsCurrency || item.NeverDropAsLoot || item.MaxStackSize!=1 ||
                    item.IsUnique!=Unique || String.IsNullOrEmpty(item.IconTextureLarge) ||
                    String.IsNullOrEmpty(item.IconTextureSmall) || item.GetComponent<DataScriptEventComponent>()!=null ||
                    item.GetComponent<SoulbindComponent>()!=null || item.GetComponent<TalkingItemComponent>()!=null ||
                    item.GetComponent<WorldMapPassiveItemComponent>()!=null || item.GetComponent<ShipItemComponent>()!=null ||
                    item.GetComponent<ShipSupplyItemComponent>()!=null) return false;
                if (Slot=="Flag")
                {
                    var flag=item as ShipUpgradeGameData;
                    return flag!=null && item.Components.Count==2 && flag.ShipUpgradeComponent!=null &&
                        flag.UpgradeType==ShipUpgradeType.Flag && !String.IsNullOrEmpty(flag.FlagIcon) &&
                        !String.IsNullOrEmpty(flag.FlagIconSmall) && !String.IsNullOrEmpty(flag.FlagIconCombat);
                }
                var eq=(item as EquippableGameData)?.EquippableComponent;
                if (eq==null || eq.CannotUnequip || eq.EquipmentSlot.ToString()!=Slot ||
                    eq.EquipmentType.ToString()!=Kind || !(eq.ItemModsIDs ?? new List<Guid>()).SequenceEqual(Mods) ||
                    Mods.Any(id=>ResourceManager.GetGameDataObject<ItemModGameData>(id)?.ID!=id)) return false;
                if (Slot=="Pet")
                    return item.Components.Count==2 && eq.AttackSummonID==Reference && eq.AttackSummon?.ID==Reference;
                if (eq.AttackSummonID!=Guid.Empty) return false;
                var weapon=item as WeaponGameData;
                return weapon==null ? item.Components.Count==2 && Reference==Guid.Empty :
                    item.Components.Count==3 && weapon.AttackID==Reference && weapon.Attack?.ID==Reference;
            }
        }
        static readonly Dictionary<string,Template> AdditionTypes=new Dictionary<string,Template>(StringComparer.Ordinal) {
            {"MER-004",new Template("Cape",true)},
            {"MER-005",new Template("AnyWeapon",true,"BattleAxe","ea5730c2-707a-4584-ae11-8349c09d8558",
                "7950f6e3-24b9-4fde-b3dc-c61004498ca2","a25b1665-6c7a-4f27-9f6f-8be4173305e4","e397fbec-10d1-4d0d-8426-2b9199372c65")},
            {"MER-006",new Template("Pet",false,"None","072fdc08-3639-4886-9090-e8b7df55cea9","db59d049-5533-4f3c-8cc0-cb7cab91402c")},
            {"MER-007",new Template("Pet",false,"None","5dba2b02-729d-4d48-8a00-dedf237b0544","5c1dfdd9-5a77-4b0a-8083-a4763ea131e8")},
            {"MER-008",new Template("SecondaryWeaponOnly",true,"Sabre","bbbc332e-6d85-4659-817d-25bd80151876",
                "3b430f53-8e88-4c9b-be12-a5ff1ce24384","39ad9ed8-4931-4dc0-a257-73736e637172","adc28984-8231-47e0-bfd7-7857390f645d")},
            {"MER-009",new Template("Flag")},
            {"MER-014",new Template("RingAnyHand")},
            {"MER-020",new Template("Pet",false,"None","05728b8a-e885-4a09-96c5-14ee37f8c9e9","d709e760-bbb6-4979-a659-cf11c7170b6d")},
            {"MER-021",new Template("Pet",false,"None","e3cbae43-a3ee-4d32-b631-9e701caec350","7e78ddaa-0619-449f-b88e-a269ef5476df")},
            {"MER-022",new Template("Pet",false,"None","765dfa7f-3b55-47f8-b26a-a7e4b380f339","fda144b4-d0bd-4c37-a7d7-e1552d03caf7")}
        };

        sealed class Context
        {
            internal DeadfireStoryContext Story;
            internal StashInventory Stash;
            internal object Ship;
            internal string Key;
        }
        static Context Current(bool restoring=false)
        {
            DeadfireStoryContext story;
            string error;
            if (!Ready() || working || pending!=null || DeadfireTravel.IsBusy || ShipDuelManager.IsInCombatEncounter() ||
                !DeadfireStoryContext.TryRead(out story,out error)) return null;
            var stash=story.Player.Inventory.GetComponent<StashInventory>();
            if (stash==null || (restoring ? !DeadfireInventory.IdleForRestore : !DeadfireInventory.CanAddLocal(stash))) return null;
            var ids=PartyManager.Instance.GetActivePrimaryPartyMembers().Select(p=>p.GetInstanceID()).OrderBy(v=>v);
            return new Context { Story=story, Stash=stash, Ship=ShipManager.Instance?.GetActivePlayerShip(),
                Key=registration+"/"+story.Player.SessionID.ToString("N")+"/"+GameState.NumSceneLoads+"/"+
                    story.Player.GetInstanceID()+"/"+story.MapId+"/"+stash.GetInstanceID()+"/"+String.Join(",",ids) };
        }
        static int Owned(ItemGameData data)
        {
            var c=Scan(data);
            if (!c.Full) return -1;
            // A listed ship flag already serves this purpose, even if its item is no longer in the stash.
            return Math.Max(c.Total,c.Flag?1:0);
        }
        static AddState CheckAddition(string id)
        {
            try
            {
                if (adding!=null) return new AddState { Block="Wait for the current stash operation." };
                var ctx=Current();
                if (ctx==null) return new AddState { Block="Use a regular save and an accessible stash outside combat, dialogue or travel." };
                Template type;
                var row=Lookup(id);
                if (row==null || !AdditionTypes.TryGetValue(id,out type)) return new AddState { Block="Outside this local item list." };
                var item=ResourceManager.GetGameDataObject(row.Id) as ItemGameData;
                if (!type.Valid(row,item)) return new AddState { Block="The current item definition is missing or different." };
                int n=Owned(item);
                if (n<0) return new AddState { Block="The active party or ship inventory is incomplete." };
                return new AddState { Context=ctx.Key,Count=n,Extra=type.Extra };
            }
            catch (Exception) { return new AddState { Block="Could not verify this item in the current area." }; }
        }

        // Preserve the native lists as observations. Missing tracking data is not an eligibility decision.
        sealed class NativeLists
        {
            readonly PromotionalUnlockTracker tracker=PromotionalUnlockTracker.Instance;
            readonly ShipManager manager=ShipManager.Instance;
            readonly Guid[] codes,bundles;
            readonly ShipUpgradeGameData[] flags;
            internal NativeLists()
            {
                codes=tracker?.m_claimedPetCodes?.ToArray();
                bundles=tracker?.m_grantedScavengerBundles?.ToArray();
                flags=manager?.AvailableFlags?.ToArray();
            }
            static bool Same<T>(T[] before,IEnumerable<T> current)
            { return before==null ? current==null : current!=null && before.SequenceEqual(current); }
            internal bool Unchanged()
            {
                return ReferenceEquals(tracker,PromotionalUnlockTracker.Instance) && ReferenceEquals(manager,ShipManager.Instance) &&
                    Same(codes,tracker?.m_claimedPetCodes) && Same(bundles,tracker?.m_grantedScavengerBundles) &&
                    Same(flags,manager?.AvailableFlags);
            }
        }
        sealed class Addition
        {
            internal readonly Context Initial;
            internal readonly DeadfireInventory.Stock Before;
            internal readonly NativeLists Lists;
            internal readonly List<Line> Lines=new List<Line>();
            internal DeadfireInventory.Stock After;
            internal DeadfireTravelCheckpoint Checkpoint;
            internal Addition(Context current)
            {
                Initial=current;
                Before=new DeadfireInventory.Stock(current.Stash);
                Lists=new NativeLists();
            }
            internal bool SameWorld()
            {
                var now=Current();
                return now!=null && Initial.Key==now.Key && ReferenceEquals(Initial.Ship,now.Ship) && ReferenceEquals(Initial.Stash,now.Stash) &&
                    Initial.Story.Matches(now.Story) && Hub.CheckAddition==CheckAddition;
            }
            internal bool Counts(int delta)
            {
                return Lists.Unchanged() && Lines.All(l=>l.Type.Valid(l.Row,l.Data) &&
                    ReferenceEquals(ResourceManager.GetGameDataObject(l.Row.Id),l.Data) && Owned(l.Data)==l.Prior+delta);
            }
        }
        sealed class Line
        {
            internal Spec Row;
            internal Template Type;
            internal ItemGameData Data;
            internal int Prior;
            internal DeadfireInventory.LocalCopy Copy;
        }
        sealed class Completion
        {
            readonly Action<bool,string> completed;
            internal bool Ended;
            internal Completion(Action<bool,string> callback) { completed=callback; }
            internal void Finish(bool good,string text)
            {
                if (Ended) return;
                Ended=true;
                if (ReferenceEquals(adding,this)) adding=null;
                completed(good,text);
            }
        }
        static void AddRewards(string[] ids,bool extra,Action<bool,string> completed)
        {
            var ticket=new Completion(completed);
            try
            {
                if (adding!=null || ids==null || ids.Length==0 || ids.Length>AdditionTypes.Count ||
                    extra && ids.Length!=1 || ids.Any(id=>id==null || !AdditionTypes.ContainsKey(id)) ||
                    ids.Distinct(StringComparer.Ordinal).Count()!=ids.Length)
                { ticket.Finish(false,"Invalid or duplicate selection, or another addition is in progress."); return; }
                var ctx=Current();
                if (ctx==null) { ticket.Finish(false,"The party or stash is unavailable.");return; }
                var batch=new Addition(ctx);
                foreach (string id in ids)
                {
                    var state=CheckAddition(id);
                    if (state.Block!=null || state.Context!=ctx.Key || state.Count<0 ||
                        state.Count>0 && extra && !state.Extra)
                    { ticket.Finish(false,state.Block ?? "The selection changed or an extra copy is unsafe.");return; }
                    if (state.Count>0 && !extra) continue;
                    var row=Lookup(id);
                    batch.Lines.Add(new Line { Row=row,Type=AdditionTypes[id],Prior=state.Count,
                        Data=ResourceManager.GetGameDataObject(row.Id) as ItemGameData });
                }
                if (batch.Lines.Count==0) { ticket.Finish(false,"All selected items are already accounted for.");return; }
                if (batch.Lines.Select(l=>l.Row.Id).Distinct().Count()!=batch.Lines.Count || !batch.Counts(0))
                { ticket.Finish(false,"The active inventory changed. Refresh before adding.");return; }
                adding=ticket;
                var routine=RunCheckpoint(batch,ticket);
                if (GameState.Instance.StartCoroutine(routine)==null && !ticket.Ended)
                    ticket.Finish(false,"Deadfire could not start the checkpoint.");
            }
            catch (Exception) { ticket.Finish(false,"The game could not prepare this addition. Refresh and try again."); }
        }
        static IEnumerator RunCheckpoint(Addition batch,Completion ticket)
        {
            // Keep exceptions from nested checkpoint enumerators on the same completion path.
            var stack=new Stack<IEnumerator>();
            string error=null;
            try
            {
                stack.Push(DeadfireTravel.CreateCheckpoint("Before local Digital Rewards additions",
                    (saved,why)=>{batch.Checkpoint=saved;error=why;}));
                while (stack.Count!=0 && !ticket.Ended)
                {
                    object wait;
                    try
                    {
                        var routine=stack.Peek();
                        if (!routine.MoveNext()) { (stack.Pop() as IDisposable)?.Dispose();continue; }
                        wait=routine.Current;
                        if (wait is IEnumerator nested) { stack.Push(nested);continue; }
                    }
                    catch (Exception) { error="Checkpoint interrupted. No stash items added.";break; }
                    yield return wait;
                }
                if (ticket.Ended) yield break;
                if (error!=null || batch.Checkpoint==null)
                { ticket.Finish(false,error ?? "No verified checkpoint. No stash items added.");yield break; }
                Commit(batch,ticket);
            }
            finally
            {
                while (stack.Count>0)
                    try { (stack.Pop() as IDisposable)?.Dispose(); } catch (Exception) { }
                ticket.Finish(false,"The checkpoint was interrupted. Verify the current inventory.");
            }
        }
        static void Commit(Addition batch,Completion ticket)
        {
            var stash=batch.Initial.Stash;
            bool began=false;
            try
            {
                restorePoint=null;
                restoreWorld=null;
                if (!ReferenceEquals(adding,ticket) || !batch.SameWorld() || !batch.Initial.Story.Matches(batch.Checkpoint) ||
                    !batch.Before.Current(stash) || !batch.Counts(0) || !DeadfireInventory.BeginLocal(stash,batch.Lines.Count))
                { ticket.Finish(false,"The party, inventory or checkpoint changed. Nothing was added.");return; }
                began=true;
                restoreWorld=batch.Initial;
                restorePoint=batch.Checkpoint;
                foreach (var line in batch.Lines)
                {
                    line.Copy=DeadfireInventory.NewLocal(stash,line.Data);
                    if (line.Copy==null || batch.Before.All.ContainsKey(line.Copy.Id))
                        throw new InvalidOperationException();
                }
                if (batch.Lines.Select(l=>l.Copy.Id).Distinct().Count()!=batch.Lines.Count)
                    throw new InvalidOperationException();
                foreach (var line in batch.Lines)
                {
                    if (!ReferenceEquals(batch.Initial.Ship,ShipManager.Instance?.GetActivePlayerShip()) || !batch.Lists.Unchanged())
                        throw new InvalidOperationException();
                    DeadfireInventory.InsertLocal(line.Copy);
                }
                batch.After=new DeadfireInventory.Stock(stash);
                if (!ReferenceEquals(batch.Initial.Ship,ShipManager.Instance?.GetActivePlayerShip()) || batch.After.All.Count!=batch.Before.All.Count+batch.Lines.Count ||
                    !batch.Before.All.All(pair=>batch.After.All.TryGetValue(pair.Key,out var match) &&
                        ReferenceEquals(pair.Value.Item,match.Item) && pair.Value.Amount==match.Amount && pair.Value.State==match.State) ||
                    !batch.Counts(1) || !batch.Lines.All(l=>l.Copy.Current())) throw new InvalidOperationException();
                lastAddition=batch;
                DeadfireInventory.EndLocal();
                began=false;
                ticket.Finish(true,"Verified "+batch.Lines.Count+" new stash item(s). Undo is available while unchanged. Checkpoint: "+
                    batch.Checkpoint.FileName);
            }
            catch (Exception)
            {
                bool restored=began && RollBack(batch);
                ticket.Finish(false,restored ? "Addition stopped. The previous stash and selected counts were verified." :
                    "Addition stopped. Restore checkpoint "+batch.Checkpoint.FileName+" before retrying.");
            }
            finally { if (began) DeadfireInventory.EndLocal(); }
        }
        static bool RollBack(Addition batch)
        {
            bool safe=true;
            for (int i=batch.Lines.Count-1;i>=0;i--)
            {
                var copy=batch.Lines[i].Copy;
                if (copy==null) continue;
                try { safe &= DeadfireInventory.RetireLocal(copy); }
                catch (Exception) { safe=false; }
            }
            try { return safe && batch.Before.Current(batch.Initial.Stash) && batch.Counts(0); }
            catch (Exception) { return false; }
        }
        static string UndoLabel()
        {
            if (lastAddition==null || adding!=null) return null;
            try { return lastAddition.SameWorld() ? "Undo last stash addition ("+lastAddition.Lines.Count+")" : null; }
            catch (Exception) { return null; }
        }
        static void UndoAddition(Action<bool,string> completed)
        {
            var batch=lastAddition;
            var ticket=new Completion(completed);
            bool began=false;
            try
            {
                if (batch==null || adding!=null || !batch.SameWorld() || !batch.After.Current(batch.Initial.Stash) ||
                    !batch.Counts(1) || !batch.Lines.All(l=>l.Copy.Current()) || !DeadfireInventory.BeginLocal(batch.Initial.Stash,0))
                { ticket.Finish(false,"Undo needs the unchanged stash and exact copies in the same area. Use the earlier checkpoint if needed.");return; }
                began=true; adding=ticket;lastAddition=null;
                bool ok=RollBack(batch);
                DeadfireInventory.EndLocal(); began=false;
                ticket.Finish(ok,ok ? "Removed only the last added copies and verified the prior counts." :
                    "Undo was incomplete. Restore checkpoint "+batch.Checkpoint.FileName+".");
            }
            catch (Exception) { ticket.Finish(false,"Undo interrupted. Restore the checkpoint if needed."); }
            finally { if (began) DeadfireInventory.EndLocal(); }
        }
        static string RestoreLabel()
        {
            try
            {
                if (restoreWorld==null || restorePoint==null || adding!=null || Hub.RestoreAddition!=RestoreAddition) return null;
                var current=Current(true);
                return current!=null && current.Key==restoreWorld.Key && ReferenceEquals(current.Ship,restoreWorld.Ship) && ReferenceEquals(current.Stash,restoreWorld.Stash) &&
                    restoreWorld.Story.Matches(current.Story) && current.Story.Matches(restorePoint)
                    ? restorePoint.FileName : null;
            }
            catch (Exception) { return null; }
        }
        static void RestoreAddition(string selected,Action<bool,string> completed)
        {
            var ticket=new Completion(completed);
            try
            {
                // Never construct a path from UI text. Only the remembered, verified native checkpoint may load.
                if (String.IsNullOrEmpty(selected) || !String.Equals(selected,RestoreLabel(),StringComparison.Ordinal))
                { ticket.Finish(false,"The checkpoint, session or current party changed. No load requested.");return; }
                adding=ticket;
                string reason;
                if (!DeadfireTravel.RequestLocalRestore(restorePoint,out reason))
                { ticket.Finish(false,reason ?? "The checkpoint could not be verified.");return; }
                restorePoint=null;
                restoreWorld=null;
                lastAddition=null;
                ticket.Finish(true,"Deadfire accepted the checkpoint request. Wait for the area to finish loading.");
            }
            catch (Exception) { ticket.Finish(false,"The checkpoint load could not be confirmed."); }
        }
    }
}

namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class DeadfireTravel
    {
        // Use the same path, double digest, package, save ID and metadata checks as Restore().
        // Report only native acceptance, independently of the later area transition.
        internal static bool RequestLocalRestore(DeadfireTravelCheckpoint checkpoint,out string error)
        {
            error="No valid addition checkpoint is available in this playthrough.";
            if (IsBusy || checkpoint==null || !IsSaveFileName(checkpoint.FileName) ||
                String.IsNullOrEmpty(checkpoint.Digest) || checkpoint.SaveGameId==Guid.Empty) return false;
            IsBusy=true;
            try
            {
                if (!TryReadSafeLocation(out var here,out error)) return false;
                if (!ReferenceEquals(here.Player,checkpoint.Source.Player) || here.Map.ID!=checkpoint.Source.Map.ID ||
                    here.SceneLoads!=checkpoint.Source.SceneLoads || here.SessionId!=checkpoint.Source.SessionId)
                { error="This checkpoint belongs to a different area or session.";return false; }
                return TryBeginRestore(checkpoint,here,out error);
            }
            finally { IsBusy=false; }
        }
    }
    internal static partial class DeadfireInventory
    {
        internal static bool IdleForRestore { get { return !changing && receivingCopy==null; } }
        // Reuse Reforged's exact-object, thread-local acquisition guard. No collectible scripts or grant calls.
        internal static bool CanAddLocal(StashInventory stash)
        {
            return !changing && stash!=null && IsCurrentEquipmentStash(stash) && stash.InfiniteStacking &&
                CanInsertEquipment(stash) && receivingCopy==null;
        }
        internal static bool BeginLocal(StashInventory stash,int n)
        {
            if (!CanAddLocal(stash) || n<0 || n>10 || n>FreeSlots(stash) || (n!=0 && !AcquisitionReady())) return false;
            DiscardUndo();
            changing=true;
            return true;
        }
        internal static void EndLocal() { changing=false; }
        internal sealed class LocalCopy
        {
            internal Item Item;
            internal Guid Id;
            internal ItemGameData Data;
            internal StashInventory Stash;
            internal string State;
            internal int Slot;
            internal bool Current()
            {
                if (!StoredIn(Stash,Item) || !Stash.Contains(Item) || !ReferenceEquals(Data,Item.ItemData) ||
                    Item.GetUniqueID()!=Id || Item.StackSize!=1 || Item.Original || Item.Created || !Item.LootedPreviously ||
                    Item.UiSlot!=Slot || State!=Stamp(Item)) return false;
                var eq=Item as Equippable;
                return eq==null || eq.EquippedOwner==null && eq.OwnerEquipment==null && eq.Soulbind==null && !eq.IsSummoned;
            }
        }
        internal static LocalCopy NewLocal(StashInventory stash,ItemGameData data)
        {
            if (!changing || !IsCurrentEquipmentStash(stash) || !DestinationAccepts(stash,data) ||
                data==null || !ReferenceEquals(data,ResourceManager.GetGameDataObject(data.ID))) return null;
            var item=ItemManager.Allocate(data,false);
            if (item==null) return null;
            bool keep=false;
            try
            {
                item.Original=false;
                item.LootedPreviously=true;
                item.StackSize=1;
                var id=item.GetUniqueID();
                if (item.Original || !item.LootedPreviously || item.Created || item.Destroyed || id==Guid.Empty ||
                    item.StoredInventory!=null || !ReferenceEquals(item.ItemData,data) || item.StackSize!=1) return null;
                if (item is Equippable eq)
                {
                    var source=data as EquippableGameData;
                    if (source==null || eq.EquippedOwner!=null || eq.OwnerEquipment!=null || eq.IsSummoned ||
                        eq.Soulbind!=null || eq.Grimoire!=null || !ReferenceEquals(eq.TalkingItem,null) ||
                        eq.AttachedItemMods==null || !eq.AttachedItemMods.Select(m=>m.ItemModData.ID).OrderBy(v=>v)
                            .SequenceEqual((source.EquippableComponent.ItemModsIDs ?? new List<Guid>()).OrderBy(v=>v))) return null;
                }
                else if (item is ShipUpgradeItem flag)
                {
                    var manager=ShipManager.Instance;
                    if (manager==null || !ReferenceEquals(flag.ShipUpgradeData,data) ||
                        flag.ShipUpgradeData.UpgradeType!=ShipUpgradeType.Flag) return null;
                    var ship=manager.GetActivePlayerShip();
                    if (ship!=null && !ship.CanEquipUpgrade(new ShipUpgradeSlotKey(ShipUpgradeSlotType.Flag,0),flag)) return null;
                }
                else return null;
                keep=true;
                return new LocalCopy { Item=item,Id=id,Data=data,Stash=stash };
            }
            finally
            {
                if (!keep && !item.Destroyed && item.StoredInventory==null && !stash.Contains(item)) item.Destroy();
            }
        }
        internal static void InsertLocal(LocalCopy copy)
        {
            if (!changing || receivingCopy!=null || !IsCurrentEquipmentStash(copy.Stash) ||
                !CanInsertEquipment(copy.Stash) || copy.Item.Destroyed || copy.Item.StoredInventory!=null ||
                !ReferenceEquals(ResourceManager.GetGameDataObject(copy.Data.ID),copy.Data)) throw new InvalidOperationException();
            bool observed=false;
            Item remainder;
            try
            {
                receiptObserved=false;
                receivingCopy=copy.Item;
                receivingStore=copy.Stash;
                remainder=copy.Stash.AddItem(copy.Item,StackBehavior.DoNotAllowStacking);
                observed=receiptObserved;
            }
            finally
            {
                receivingCopy=null;
                receivingStore=null;
                receiptObserved=false;
                if (StoredIn(copy.Stash,copy.Item))
                {
                    copy.Slot=copy.Item.UiSlot;
                    copy.State=Stamp(copy.Item);
                }
            }
            if (remainder!=null || !observed || !copy.Current()) throw new InvalidOperationException();
        }
        internal static bool RetireLocal(LocalCopy copy)
        {
            if (!changing || !IsCurrentEquipmentStash(copy.Stash)) return false;
            var item=copy.Item;
            if (!ReferenceEquals(item.ItemData,copy.Data) || item.Destroyed || item.GetUniqueID()!=copy.Id) return false;
            if (copy.Stash.Contains(item))
            {
                if (!copy.Current()) return false;
                var removed=copy.Stash.RemoveItem(item,1);
                if (!ReferenceEquals(removed,item) || copy.Stash.Contains(item) || item.StackSize!=1 ||
                    (item.StoredInventory!=null && !ReferenceEquals(item.StoredInventory,copy.Stash))) return false;
                item.StoredInventory=null;
            }
            else if (item.StoredInventory!=null || copy.State!=null) return false;
            item.Destroy();
            return true;
        }
    }
}
