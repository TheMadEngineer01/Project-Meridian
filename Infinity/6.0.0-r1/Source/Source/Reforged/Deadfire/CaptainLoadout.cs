using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Game;
using Game.GameData;

namespace UnityConsole.Reforged.Deadfire
{
    internal static class CaptainLoadout
    {
        internal sealed class Place
        {
            internal string Key;
            internal int Index;
            internal EquipmentSlot Slot;
            internal bool Quick;
            internal Item Before, After;
            internal string Label=>Key+"   "+Name(Before)+" → "+Name(After);
            private static string Name(Item item)=>item==null?"—":item.ItemData.GetDisplayName();
        }
        internal sealed class Plan
        {
            internal Guid Actor;
            internal Equipment Gear;
            internal QuickbarInventory Bar;
            internal StashInventory Stash;
            internal int Scene;
            internal string File, Fingerprint, Summary, Request;
            internal DeadfireStoryContext Context;
            internal readonly List<Place> Changes=new List<Place>();
        }
        private static bool busy;
        private static string FileName(string name)
        {
            if(!ToolkitProfile.ValidName(name))throw new InvalidDataException("Invalid outfit name.");
            return Path.Combine(ToolkitProfile.Folder,"Outfit-"+name+".loadout");
        }
        private static bool Safe()=>CaptainRules.Local && !GameState.InCombat && GameState.Option?.TrialOfIron==false &&
            !DeadfireLegacyOptions.IsShopOpen && DeadfireParty.ReadState()==DeadfirePartyState.Ready;
        private static List<Place> Read(Guid actor,out Plan p)
        {
            if(!Safe())throw new InvalidOperationException("Load a safe exploration area.");
            var member=PartyManager.Instance.GetActivePartyMembers().FirstOrDefault(m=>m!=null && !m.IsDead &&
                m.IsControllable && m.GetComponent<CharacterStats>()?.GetUniqueID()==actor);
            var gear=member==null?null:member.GetComponent<Equipment>();
            if(gear==null || gear.HasSummonedWeapon || gear.IsSwappingSummonedWeapon || gear.EquippedItems==null ||
                member.QuickbarInventory==null || member.GetComponent<Health>().IsDeadOrUnconscious ||
                member.GetComponent<CharacterStats>().IsEquipmentLocked)throw new InvalidOperationException("Unavailable character.");
            p=new Plan {Actor=actor,Gear=gear,Bar=member.QuickbarInventory,Scene=GameState.NumSceneLoads,
                Stash=GameState.PlayerCharacter.Inventory.StashInventory};
            if(!DeadfireStoryContext.TryRead(out p.Context,out _) || p.Stash==null || !p.Stash.IsPlayer ||
                p.Stash.OverrideRedirectToPlayer || p.Bar.ItemList.Any(i=>i==null || i.Destroyed || i.StackSize.IsAnyInfinity || (int)i.StackSize<1))
                throw new InvalidOperationException("Unavailable inventory.");
            var slots=new List<Place>();
            var set=gear.EquippedItems;
            for(int i=0;i<set.Slots.Length && i<(int)EquipmentSlot.Pet;i++)
            {
                var s=(EquipmentSlot)i;
                if(gear.HasEquipmentSlot(s) && !gear.IsSlotLocked(s))slots.Add(new Place {Key=s.ToString(),Slot=s,Before=set.Slots[i]});
            }
            for(int i=0;i<Math.Min(gear.WeaponSetCount,set.WeaponSets.Length);i++)
            {
                Game.WeaponSet weapons=set.WeaponSets[i];
                if(weapons==null || !gear.IsWeaponSetValid(i)) continue;
                foreach(var s in new[]{EquipmentSlot.PrimaryWeapon,EquipmentSlot.SecondaryWeapon})
                {
                    if(weapons.IsItemGhosted(s) || gear.IsSlotLocked(s))continue;
                    slots.Add(new Place {Key=s+"-"+i,Index=i,Slot=s,Before=weapons.GetItemInSlot(s)});
                }
            }
            for(int i=0;i<member.GetComponent<CharacterStats>().MaxQuickSlots;i++)
                slots.Add(new Place {Key="Quick-"+i,Index=i,Quick=true,Before=p.Bar.ItemList.SingleOrDefault(item=>item.UiSlot==i)});
            p.Fingerprint=String.Join("\n",slots.Select(x=>x.Key+"|"+Identity(x.Before)));
            return slots;
        }
        private static string Identity(Item item) => item==null?"-":item.GetUniqueID().ToString("N")+"|"+item.ItemData.ID.ToString("N")+"|"+(int)item.StackSize;
        internal static string Export(Guid actor,string name)
        {
            string file=FileName(name);
            Read(actor,out Plan p);
            Directory.CreateDirectory(ToolkitProfile.Folder);
            using(var stream=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            using(var output=new StreamWriter(stream))
            {
                output.WriteLine("Outfit1|"+actor.ToString("N"));output.WriteLine(p.Fingerprint);
            }
            return Path.GetFileName(file);
        }
        private static bool Eligible(Item i) => i==null || (!i.Destroyed && !i.LockedVisible && !i.IsPlaceholder && !i.StackSize.IsAnyInfinity &&
            (int)i.StackSize>0 && i.GetUniqueID()!=Guid.Empty && i.ItemData!=null &&
            !i.ItemData.IsCurrency && !i.ItemData.IsQuestItem && i.ItemData.FilterType!=ItemFilter.Quest && i.ItemData.GetComponent<SoulbindComponent>()==null &&
            i.ItemData.GetComponent<DataScriptEventComponent>()==null && i.ItemData.GetComponent<EquippableComponent>()?.CannotUnequip!=true);
        internal static Plan Compare(Guid actor,string name,out string message)
        {
            message="";
            var places=Read(actor,out Plan p);
            var file=new FileInfo(FileName(name));
            if(!file.Exists || file.Length>16384 || (file.Attributes&FileAttributes.ReparsePoint)!=0)
            { message="Missing or invalid loadout.";return null; }
            var lines=File.ReadAllLines(file.FullName);
            if(lines.Length!=places.Count+1 || lines[0]!="Outfit1|"+actor.ToString("N"))
            { message="Wrong character or slot count.";return null; }
            var used=new HashSet<Guid>();
            var issues=new List<string>();
            for(int i=0;i<places.Count;i++)
            {
                var x=places[i];
                string line=lines[i+1];
                if(!line.StartsWith(x.Key+"|",StringComparison.Ordinal)) {message="Slot mismatch.";return null;}
                string identity=line.Substring(x.Key.Length+1);
                if(identity==Identity(x.Before))continue;
                if(identity!="-")
                {
                    x.After=p.Stash.ItemList.SingleOrDefault(item=>item!=null && !item.Destroyed && Identity(item)==identity);
                    if(x.After==null || !ReferenceEquals(x.After.StoredInventory,p.Stash) || x.After.Location!=Item.ItemLocation.Stored || !used.Add(x.After.GetUniqueID()))
                    {issues.Add(x.Key+" · missing exact stash item "+identity);continue;}
                }
                if(!Eligible(x.Before) || !Eligible(x.After) ||
                   (x.Before is Equippable old && !old.CanUnequip()) ||
                   (!x.Quick && x.After!=null && (!(x.After is Equippable eq) || !eq.CanUseSlot(x.Slot) || !eq.CanEquip(p.Gear.gameObject,x.Slot))) ||
                   (x.Quick && x.After!=null && (!(x.After.ItemData is ConsumableGameData) ||
                       x.After.ItemData.FilterType!=ItemFilter.Consumables || (int)p.Bar.CanAddItem(x.After,x.Before!=null)<(int)x.After.StackSize)) ||
                   (x.Before is Equippable first && first.IsTwoHanded) || (x.After is Equippable next && next.IsTwoHanded))
                {issues.Add(x.Key+" · protected or incompatible");continue;}
                p.Changes.Add(x);
            }
            if(issues.Count>0){message=string.Join("\n",issues);return null;}
            if(p.Changes.Count==0){message="All recorded slots match.";return null;}
            p.File=name;p.Request=string.Join("\n",lines);
            p.Summary=string.Join("\n",p.Changes.Select(x=>x.Label));
            message=p.Summary;
            return p;
        }
        private static Item At(Plan p,Place x)
        {
            if(x.Quick)return p.Bar.ItemList.SingleOrDefault(i=>i.UiSlot==x.Index);
            if(x.Slot==EquipmentSlot.PrimaryWeapon || x.Slot==EquipmentSlot.SecondaryWeapon)
                return p.Gear.EquippedItems.GetWeaponSet(x.Index).GetItemInSlot(x.Slot);
            return p.Gear.EquippedItems.GetItemInSlot(x.Slot);
        }
        private static void Check(bool condition)
        {
            if(!condition)throw new InvalidOperationException();
        }
        private static void Deposit(Plan p,Place x,Item item,Stack<Action> undo)
        {
            if(item==null)return;
            Check(ReferenceEquals(item,At(p,x)));
            Item removed=x.Quick?p.Bar.RemoveItem(item):p.Gear.UnEquip(x.Slot,x.Index,EquipFlags.None);
            Check(ReferenceEquals(removed,item));
            undo.Push(()=>Put(p,x,item));
            Check(At(p,x)==null);
            var remaining=p.Stash.AddItem(item,StackBehavior.DoNotAllowStacking);
            if(p.Stash.Contains(item))undo.Push(()=>Check(ReferenceEquals(item,p.Stash.RemoveItem(item))));
            Check(remaining==null && p.Stash.Contains(item));
        }
        private static void Put(Plan p,Place x,Item item)
        {
            Check(At(p,x)==null);
            Item left=x.Quick?p.Bar.AddItem(item,x.Index,StackBehavior.DoNotAllowStacking):
                p.Gear.Equip((Equippable)item,x.Slot,x.Index,EquipFlags.None);
            Check(left==null && ReferenceEquals(At(p,x),item));
        }
        private static string ApplyNow(Plan old)
        {
            var p=Compare(old.Actor,old.File,out string why);
            if(p==null || !old.Context.Matches(p.Context) || old.Request!=p.Request || p.Gear!=old.Gear || p.Scene!=old.Scene || p.Stash!=old.Stash || p.Bar!=old.Bar ||
                p.Fingerprint!=old.Fingerprint || p.Changes.Count!=old.Changes.Count ||
                p.Changes.Where((x,i)=>!ReferenceEquals(x.After,old.Changes[i].After) || x.Key!=old.Changes[i].Key ||
                     !ReferenceEquals(x.Before,old.Changes[i].Before)).Any())return "Loadout changed. Preview again.";
            var undo=new Stack<Action>();
            try
            {
                foreach(var x in p.Changes)
                {
                    Deposit(p,x,x.Before,undo);
                    if(x.After==null)continue;
                    var item=x.After;
                    Check(ReferenceEquals(p.Stash.RemoveItem(item),item));
                    undo.Push(()=>Check(p.Stash.AddItem(item,StackBehavior.DoNotAllowStacking)==null && p.Stash.Contains(item)));
                    try {Put(p,x,item);}
                    finally
                    {
                        if(ReferenceEquals(At(p,x),item))
                            undo.Push(()=>Check(ReferenceEquals(item,x.Quick?p.Bar.RemoveItem(item):p.Gear.UnEquip(x.Slot,x.Index,EquipFlags.None))));
                    }
                }
                Check(p.Changes.All(x=>ReferenceEquals(x.After,At(p,x)) && (x.Before==null || p.Stash.Contains(x.Before)) &&
                    (x.After==null || !p.Stash.Contains(x.After))));
                return "Loadout restored.";
            }
            catch(Exception)
            {
                try
                {
                    while(undo.Count>0)undo.Pop()();
                    Read(old.Actor,out Plan check);
                    Check(check.Fingerprint==old.Fingerprint && old.Changes.All(x=>x.After==null || p.Stash.Contains(x.After)));
                    return "Move refused. Restored prior slots.";
                }
                catch(Exception){return "Stop and reload the checkpoint. Rollback could not be verified.";}
            }
        }
        internal static IEnumerator Restore(Plan preview,Action<string> done)
        {
            if(busy || !Safe()){done("Unavailable.");yield break;}
            busy=true;
            try
            {
                DeadfireTravelCheckpoint cp=null;
                string error=null;
                yield return DeadfireTravel.CreateCheckpoint("Before outfit change",(slot,e)=>{cp=slot;error=e;});
                if(cp==null || error!=null || !preview.Context.Matches(cp)){done(error??"No checkpoint.");yield break;}
                string outcome;
                try {outcome=ApplyNow(preview);}catch(Exception e){outcome=e.GetBaseException().GetType().Name+" · check the recovery save.";}
                done(outcome+"\n"+cp.FileName);
            }
            finally {busy=false;}
        }
    }
}
