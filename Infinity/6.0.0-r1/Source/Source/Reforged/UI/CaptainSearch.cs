using Game;
using Game.GameData;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityConsole.Reforged.Deadfire;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private sealed class Found
        {
            internal string Label,Detail;
            internal Action Open;
        }
        private List<Found> results;
        private IEnumerator<bool> findSteps;
        private double peakSearchMs;
        private void EndSearch()
        {
            if(findSteps!=null)findSteps.Dispose();
            findSteps=null;
        }
        private void SearchFrame()
        {
            if(findSteps==null)return;
            if(!IsOpen || section!=Control.Extensions || desk!=Desk.Search || resultText!=findText ||
                !CaptainRules.Here || GameState.PlayerCharacter.SessionID!=deskOwner)
            {
                EndSearch();
                return;
            }
            var watch=System.Diagnostics.Stopwatch.StartNew();
            try
            {
                while(watch.Elapsed.TotalMilliseconds<2.5)
                {
                    if(!findSteps.MoveNext()){EndSearch();break;}
                    if(!findSteps.Current)break;
                }
            }
            catch(Exception error)
            {
                EndSearch();
                notice=L("desk.error","Stopped. Check the current state before retrying.")+" "+error.GetBaseException().GetType().Name;
            }
            peakSearchMs=Math.Max(peakSearchMs,watch.Elapsed.TotalMilliseconds);
        }
        private Guid inspectMember;
        private string resultText;
        private void DeskFind()
        {
            DeskLine(L("find.hint","Enter a name or ID, then select Search. Only loaded records and local catalogues are searched."));
            DeskQuery();
            Row(L("find.run","Search"),FindAll);
            if(results==null || resultText!=findText) return;
            if(findSteps!=null)DeskLine("… "+results.Count);
            if(results.Count==0 && findSteps!=null)return;
            ResumeFound();
            Pager(results.Count);
            foreach(var r in results.Skip(pageIndex*8).Take(8)) Row(r.Label,()=>OpenFound(r),r.Detail);
        }
        private static List<T> Records<T>() where T:Onyx.GameDataObject
        {
            var list=new List<T>();
            ResourceManager.GetGameDataObjects(list);
            return list;
        }
        private void FindAll()
        {
            captainSearchResume=null;
            EndSearch();peakSearchMs=0;
            results=new List<Found>();resultText=findText;pageIndex=0;notice="";
            FindPages();
            if(!CaptainRules.Here || findText.Trim().Length<2) return;
            findSteps=SearchGroups();
        }
        private IEnumerator<bool> SearchGroups()
        {
            bool itemsSeen=false;
            if(DeadfireInventory.Catalog==null)DeadfireInventory.RestartCatalog(false);
            yield return false;
            if(snapshot!=null) foreach(var m in snapshot.Members)
            {
                if(!m.CharacterId.HasValue) continue;
                Guid id=m.CharacterId.Value;
                if(HasText(m.Name) || HasText(id.ToString())) FoundRow(Topics[1].Name,m.Name,id,()=>ViewStats(id));
            }
            var fields=DeadfireCharacter.ReadFields(characterAutoHeal);
            foreach(var field in fields)
            {
                if(!HasText(field.Name) && !HasText(field.Label) && !HasText(field.Skill?.ID.ToString()) && !HasText(field.Skill?.DebugName)) continue;
                if(field.Skill!=null)
                {
                    Guid skillId=field.Skill.ID;
                    FoundRow(Topics[1].Name,field.Label,skillId,()=>OpenSkill(skillId));
                }
                else results.Add(new Found {Label="Action  ·  "+Topics[1].Name+"  ·  "+field.Label,Detail=field.Description,Open=()=>OpenCharacterTool(field.Name)});
            }
            yield return false;
            foreach(var q in DeadfireQuests.Lookup(findText))
            {
                yield return true;
                if(q==null || (!storyQuestCatalogue && !q.Started))continue;
                FoundRow(Topics[6].Name,q.Title,q.Id,()=>{Activate(Control.Story);storyQuestCatalogue=!q.Started;storyQuestQuery=q.Id.ToString();ActivateStory(StoryControl.QuestsTab);RefreshQuestRows();});
            }
            yield return false;
            foreach(var g in DeadfireGlobals.Lookup(findText))
            {
                yield return true;
                if(g==null)continue;
                results.Add(new Found {Label="Record  ·  "+Topics[6].Name+"  ·  "+g.Name+" = "+g.CurrentValue,Open=()=>{
                    Activate(Control.Story);ActivateStory(StoryControl.GlobalsTab);storyQuery=g.Name;RefreshStory();
                    var exact=storyGlobals.ToList().FindIndex(x=>x.Name==g.Name);
                    if(exact>=0){storyIndex=exact;storyValue=storyGlobals[exact].CurrentValue.ToString();}
                }});
            }
            yield return false;
            if(DeadfireInventory.Catalog!=null && DeadfireInventory.Catalog.Done)
            {
                foreach(var i in DeadfireInventory.Search(findText,int.MaxValue))
                    FoundRow(InventoryCategoryName(i.Category),i.Name,i.ItemId,()=>OpenInventoryPage(i.ItemId.ToString()));
                itemsSeen=true;
            }
            yield return false;
            var seenMaps=new HashSet<Guid>();
            foreach(var d in DeadfireTravel.RouteSteps())
            {
                yield return true;
                if(d==null || !CaptainRouteVisible(d) || !seenMaps.Add(d.DestinationMapId))continue;
                if(HasText(d.DestinationName) || HasText(d.DestinationDebugName) || HasText(d.DestinationMapId.ToString()))
                    FoundRow(Topics[5].Name,d.DestinationName,d.DestinationMapId,()=>
                    {
                        Activate(Control.Travel);travelMapTab=travelTimeTab=false;
                        int index=travelDestinations.FindIndex(t=>t.Routes.Any(r=>r.DestinationMapId==d.DestinationMapId));
                        if(index>=0) SelectDestination(index);
                    });
            }
            yield return false;
            foreach(bool more in FindMerchants()) yield return more;
            yield return false;
            foreach(var a in Records<GenericAbilityGameData>())
            {
                yield return true;
                if(a!=null && (HasText(a.DebugName) || HasText(a.ID.ToString()) || HasText(a.GetDisplayName())))
                    FoundRow(L("find.ability","Ability"),a.GetDisplayName(),a.ID,()=>{Activate(Control.Toolkit);OpenTool(Tool.Catalogue);
                        catalogue=a.IsPassive?Catalogue.Passives:Catalogue.Abilities;catalogueQuery=a.ID.ToString();ResetCatalogue();});
            }
            yield return false;
            foreach(bool more in FindPartyEffects(fields.FirstOrDefault(f=>f.Name=="Inspect effects"))) yield return more;
            var formatter=new StatusEffectFormatProvider(null);
            foreach(var effect in Records<StatusEffectGameData>())
            {
                yield return true;
                if(effect==null)continue;
                string label=null;
                try {label=effect.GetDisplayString(formatter);}catch(Exception){ /* an origin may be required */ }
                if(!HasText(label) && !HasText(effect.DebugName) && !HasText(effect.ID.ToString())) continue;
                FoundRow(L("find.effect","Effect")+" · "+L("find.ref","Catalogue"),string.IsNullOrWhiteSpace(label)?effect.DebugName:label,effect.ID,()=>
                {notice=L("find.ref","Catalogue")+" · "+effect.DebugName+"\n"+effect.ID+"\n"+label;deskScroll=Vector2.zero;});
            }
            if(itemsSeen)yield break;
            while(DeadfireInventory.Catalog!=null && !DeadfireInventory.Catalog.Done && !DeadfireInventory.Catalog.Paused)
                yield return false;
            if(DeadfireInventory.Catalog!=null)
            {
                foreach(var i in DeadfireInventory.Search(findText,int.MaxValue))
                    FoundRow(InventoryCategoryName(i.Category),i.Name,i.ItemId,()=>OpenInventoryPage(i.ItemId.ToString()));
            }
        }
        private void FoundRow(string category,string title,Guid id,Action open)
        {
            results.Add(new Found {Label="Record  ·  "+category+"  ·  "+title+"  ["+id.ToString("N").Substring(0,8)+"]",Detail=title+"\n"+id,Open=open});
        }
        private void ViewStats(Guid id) {ShowDesk(Desk.Breakdown);inspectMember=id;}
        private void DeskStats()
        {
            if(!CharacterReady || snapshot==null){DeskLine(L("catalogue.session","Load a playable party first."));return;}
            foreach(var person in snapshot.Members)
            {
                if(!person.CharacterId.HasValue) continue;
                var id=person.CharacterId.Value;
                Row(person.Name+"   ·   "+id,()=>ViewStats(id));
            }
            if(inspectMember==Guid.Empty) return;
            var actor=snapshot.Members.FirstOrDefault(m=>m.CharacterId==inspectMember);
            if(actor==null)return;
            Row("Named loadouts  ·  " + actor.Name, () => ShowDesk(Desk.Outfits), null, !actor.IsDead);
            DeskLine(actor.Name+"   "+inspectMember+"\n"+L("find.stats","Base → effective. The breakdown uses native contributions. Any unlisted difference remains unattributed."));
            foreach(var field in DeadfireCharacter.ReadFields(characterAutoHeal).Where(f=>f.Attribute.HasValue || f.Skill!=null))
            {
                if(!DeadfireCharacter.TryRead(inspectMember,field,out string current,out _))continue;
                string display=field.Label+"   "+current+" → "+DeadfireCharacter.EffectiveValue(inspectMember,field);
                Row(display,()=>{notice=display+"\n"+DeadfireCharacter.Explain(inspectMember,field);deskScroll=Vector2.zero;});
            }
        }
    }
}
