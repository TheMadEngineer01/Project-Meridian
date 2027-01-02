using Game;
using Game.GameData;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityConsole.Reforged.Deadfire;
using Switch = UnityConsole.Reforged.Deadfire.CaptainRules.Option;
namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private enum Desk { Index, Rules, Encounter, Achievements, Search, Explore, Trade, Outfits, Fleet, Dialogue, Breakdown, Discovery, Extras, Identity, Waypoints, FreeEnchant }
        private Desk desk;
        private int rowIndex, nextRow, rowCount, pageIndex;
        private Vector2 deskScroll;
        private float deskY, deskWidth, deskHeight, deskTotal;
        private string findText="", notice="", approveText="";
        private bool confirmRow, revealRow;
        private Guid deskOwner;
        private Action afterDraw, pending;
        private string proposal;
        private CaptainRules.Encounter encounter;
        private AchievementGameData[] awards;
        private AchievementGameData proposedAward;

        internal void TickCaptain()
        {
            ObserveCaptainMap();
            CaptainRules.Sync();
            ProvisionTick();
            DeadfireInventory.TickLoot();
            SearchFrame();
            TickWaypoints();
        }
        internal void ExitCaptain()
        {
            ClearWaypoints();
            provisionTarget=null;provisionOwner=null;repeatStock=false;
            DeadfireInventory.ResetLoot();
            CaptainRules.Reset();
            ExitExtensions();
        }
        private void EnterExtensions(string query)
        {
            ShowDesk(string.IsNullOrWhiteSpace(query)?Desk.Index:Desk.Search);
            findText=query??"";
        }
        private void ExitExtensions()
        {
            cursorDeadline=0;
            reviewedOrders=null;
            previewSmall=previewLarge=null;
            confirmRow=revealRow=editingToolkit=endToolkitEdit=false;
            afterDraw=pending=null;
            proposedAward=null;
            lastMarketRefresh=null;ClearFreeSelection();appearanceOptions=null;EndSearch();awards=null;storeRows=null;marketStore=null;focusRule=null;results=null;inspectMember=Guid.Empty;
            notice=findText=approveText=proposal="";
            encounter=null;
            pageIndex=rowIndex=rowCount=0;
            deskScroll=Vector2.zero;
            deskTotal=0;
            deskOwner=Guid.Empty;
        }
        private void ShowDesk(Desk at)
        {
            Guid selected = inspectMember;
            bool keepMember = desk == Desk.Breakdown && at == Desk.Outfits || desk == Desk.Outfits && at == Desk.Breakdown;
            ExitExtensions();
            if (keepMember && CharacterReady && snapshot.Members.Any(m => m.CharacterId == selected && !m.IsDead))
                inspectMember = selected;
            deskOwner=CaptainRules.Here?GameState.PlayerCharacter.SessionID:Guid.Empty;
            deskSidebar=false;
            desk=at;
            if(at==Desk.Encounter) encounter=CaptainRules.Inspect();
        }
        private bool NavigateExtensions(OverlayNavigation d)
        {
            if(d==OverlayNavigation.NextCategory || d==OverlayNavigation.PreviousCategory) return false;
            if (d == OverlayNavigation.Left && CanLeaveCaptain())
            {
                deskSidebar = requestDeckReveal = true;
                focused = section;
                return true;
            }
            if(d==OverlayNavigation.Back)
            {
                if(pending!=null || proposedAward!=null) { CancelDesk();return true; }
                if(desk==Desk.Index) return false;
                ShowDesk(Desk.Index);
            }
            else if(d==OverlayNavigation.Accept) confirmRow=true;
            else
            {
                rowIndex=(rowIndex+(d==OverlayNavigation.Up || d==OverlayNavigation.Left?-1:1)+Math.Max(1,rowCount))%Math.Max(1,rowCount);
                revealRow=true;
            }
            return true;
        }
        private void CancelDesk()
        {
            proposal=notice=approveText="";
            pending=null;proposedAward=null;rowIndex=0;
            if (desk == Desk.Identity)
            {
                previewSmall = previewLarge = null;
                rowIndex = identityRow; deskScroll = identityScroll;
            }
            editingToolkit=confirmRow=false;
        }
        private void PreviewCaptainAction(string action)
        {
            if(action=="Fog" && CaptainRules.Local && GameState.Instance.CurrentMap!=null &&
                !GameState.Instance.CurrentMap.IsSeaMap && !GameState.Instance.CurrentMap.IsWorldMap())
            {
                Activate(Control.Travel);
                ActivateTravel(TravelControl.MapTab);
                PreviewMapAction(DeadfireMapActions.ActionKind.Reveal);
                return;
            }
            Activate(Control.Extensions);
            if(action=="Combat") ShowDesk(Desk.Encounter);
            else notice=L("desk.local","Enter a local area first. Sea and world maps are excluded.");
        }
        private void DrawExtensions(Rect area)
        {
            if(deskOwner!=(CaptainRules.Here?GameState.PlayerCharacter.SessionID:Guid.Empty)) ShowDesk(Desk.Index);
            deskWidth=area.width-36; deskHeight=area.height-12; nextRow=0;deskY=0;
            deskScroll=GUI.BeginScrollView(new Rect(area.x+6,area.y+6,area.width-12,deskHeight),deskScroll,
                new Rect(0,0,deskWidth,Math.Max(deskHeight,deskTotal)));
            try
            {
                extensionTopic=Topics[(int)Control.Extensions];
                if(!string.IsNullOrEmpty(notice)) DeskLine(notice);
                if(pending!=null)
                {
                    DeskLine(proposal);
                    if (desk == Desk.Identity) DrawPortraitPair();
                    Row(L("desk.cancel","Cancel"),CancelDesk);
                    Row(L("desk.confirm","Confirm change"),()=>{var a=pending;CancelDesk();a();});
                }
                else
                {
                    if(desk!=Desk.Index) Row(L("desk.return","‹  Captain’s tools"),()=>ShowDesk(Desk.Index));
                    switch(desk)
                    {
                        case Desk.Index: DeskHome();break;
                        case Desk.Rules: DeskRules();break;
                        case Desk.Encounter: DeskCombat();break;
                        case Desk.Achievements: DeskAwards();break;
                        case Desk.Breakdown: DeskStats();break;
                        case Desk.Outfits: DeskOutfits();break;
                        case Desk.Dialogue: DeskDialogue();break;
                        case Desk.Fleet: DeskFleet();break;
                        case Desk.Explore: DeskExplore();break;
                        case Desk.Extras: ExtraExploration();break;
                        case Desk.Identity: IdentityTools();break;
                        case Desk.FreeEnchant: FreeEnchantments();break;
                        case Desk.Waypoints: DrawWaypoints();break;
                        case Desk.Discovery: DeskDiscovery();break;
                        case Desk.Trade: DeskTrade();break;
                        case Desk.Search: DeskFind();break;
                    }
                }
            }
            finally
            {
                rowCount=nextRow;rowIndex=Math.Min(rowIndex,Math.Max(0,rowCount-1));deskTotal=deskY+6;
                confirmRow=false;GUI.EndScrollView();
            }
            var run=afterDraw; afterDraw=null;
            if(run!=null)
            {
                GUI.FocusControl(null);editingToolkit=false;
                try {run();}
                catch(Exception error) { CancelDesk();notice=L("desk.error","Stopped. Check the current state before retrying.")+" "+error.GetBaseException().GetType().Name; }
            }
        }
        private void DeskLine(string text)
        {
            if(string.IsNullOrEmpty(text)) return;
            float h=Math.Max(32,helpStyle.CalcHeight(new GUIContent(text),deskWidth-14)+8);
            GUI.Label(new Rect(6,deskY,deskWidth-14,h),text,helpStyle);
            deskY+=h+4;
        }
        private string lastSpokenResult;
        private void Row(string text,Action action,string tip=null,bool available=true)
        {
            var pos=new Rect(0,deskY,deskWidth,Mathf.Max(36,
                Mathf.Ceil(buttonStyle.CalcHeight(new GUIContent(text),deskWidth)) + 6));
            bool focus=nextRow++==rowIndex, over=pos.Contains(Event.current.mousePosition);
            if(focus && revealRow)
            {
                deskScroll.y=Mathf.Clamp(deskScroll.y,Math.Max(0,pos.yMax-deskHeight+6),pos.y);
                revealRow=false;
            }
            if(over || (focus && !pointerHelp)) extensionTopic=new HelpTopic("captain.context",text,tip??text);
            Fill(pos,over || (focus && !pointerHelp)?Selection:Panel);
            bool enabled=GUI.enabled;
            GUI.enabled=enabled && available;
            if((GUI.Button(pos,text,buttonStyle) || (focus && confirmRow)) && GUI.enabled && afterDraw==null) afterDraw=action;
            if (focus && !pointerHelp && desk == Desk.Search && Event.current.type == EventType.Repaint)
            {
                if (lastSpokenResult != text) InfinityToolkit.Hub.AnnounceCaptainPage(text);
                lastSpokenResult = text;
            }
            GUI.enabled=enabled;deskY+=pos.height+5;
        }
        private void AskDesk(string text,Action apply)
        {
            proposal=text;pending=apply;notice="";rowIndex=0;deskScroll=Vector2.zero;
        }
        private void DeskHome()
        {
            Row(InfinityLabel, OpenInfinity, InfinityHelp);
            Row(L("desk.find","Search the Toolkit"),()=>ShowDesk(Desk.Search));
            Row(L("desk.stats","Character breakdown"),()=>ShowDesk(Desk.Breakdown));
            Row(L("desk.gear","Named loadouts"),()=>ShowDesk(Desk.Outfits));
            Row(L("desk.dialogue","Conversation rules"),()=>ShowDesk(Desk.Dialogue));
            Row(L("desk.fleet","Fleet provisions"),()=>ShowDesk(Desk.Fleet));
            Row(L("desk.explore","Exploration and camera"),()=>ShowDesk(Desk.Explore));
            Row(L("plus.waypoints","Waypoints"),()=>ShowDesk(Desk.Waypoints));
            Row(L("plus.field","Field actions and camera"),()=>ShowDesk(Desk.Extras));
            Row(L("plus.identity","Watcher portrait and voice"),()=>ShowDesk(Desk.Identity));
            Row("Free enchantments",()=>ShowDesk(Desk.FreeEnchant));
            Row(L("desk.discovery","Discovery and locks"),()=>ShowDesk(Desk.Discovery));
            Row(L("desk.trade","Merchants and buyback"),()=>ShowDesk(Desk.Trade));
            Row(L("desk.rules","Session rules"),()=>ShowDesk(Desk.Rules));
            Row(L("desk.awards","Achievements"),()=>ShowDesk(Desk.Achievements));
            Row(L("desk.fog","Preview local map reveal"),()=>PreviewCaptainAction("Fog"));
            Row(L("desk.enemies","Preview hostile targets"),()=>ShowDesk(Desk.Encounter));
        }
        private void DeskRules()
        {
            DeskLine(L("desk.native","Session only. Reset restores native values for these controls. Profile modifiers are separate. Close shops before changing prices."));
            bool privacy=CaptainPrivacy.Blocked;
            string preference=L("desk.privacy","Block Deadfire analytics");
            Row(preference+"   ·   "+(privacy?L("desk.on","On"):L("desk.off","Off")),()=>AskDesk(preference+" → "+
                (privacy?L("desk.off","Off"):L("desk.on","On"))+"\n"+L("desk.privacyInfo","Saved preference. Restart for startup calls. Off restores the game's default. Achievement services remain independent."),
                ()=>CaptainPrivacy.Set(!privacy)),null,CaptainPrivacy.Available);
            Row(L("desk.reset","Reset session rules"),()=>AskDesk(L("desk.resetconfirm","Return all session rules to native values? Saved preferences stay unchanged."),()=>{if(!DeadfireLegacyOptions.IsShopOpen) CaptainRules.Reset();else notice=L("desk.shop","Close the shop first.");}));
            DeskLine("Session rules  ·  Eligibility can continue across loads until disabled or exit. Spent spell casts stay spent after a reset. Analytics is a separate saved preference.");
            foreach(Switch key in OrderedCaptainRules())
            {
                if(focusRule==key) { rowIndex=nextRow;revealRow=true;focusRule=null; }
                string label=RuleTitle(key);
                int[] choices=CaptainRules.Options(key);
                int before=CaptainRules.Read(key), after=choices[(Array.IndexOf(choices,before)+1)%choices.Length];
                bool ready=((int)key<(int)Switch.Suspicion || GameState.Option?.TrialOfIron==false) && CaptainRules.Here && CaptainRules.Supported(key) && !(CaptainRules.StoreRate(key) && DeadfireLegacyOptions.IsShopOpen);
                string caution=key==Switch.SpellUses?"Adds casts to available spell tiers. Spent casts still count. Reset removes the bonus. Regular local party only.":
                    key==Switch.Suspicion?"Changes positive suspicion outside combat. Zero stops new gain. This replaces the profile rate for the regular local party.":
                    key==Switch.FriendlyFire?"Direct damage from another controllable party member. Self damage and status effects stay native. Replaces the profile rate for the regular local party.":
                    key==Switch.Recovery?"New real-time recovery periods only. Zero removes the wait. Replaces the profile rate for the regular local party.":
                    key==Switch.Eligibility?L("desk.lifetime","Until disabled or the game exits, including other loaded saves.")+" "+L("desk.eligibility","Only bypass the disabled flag and positive difficulty requirements in the native tracker. Existing objectives and history remain. Platform awards may be permanent."):
                    key==Switch.Invulnerable?L("desk.lethal","Blocks hostile combat damage to controllable party members. Injuries and scripted deaths are separate."):
                    key==Switch.Lodging?L("desk.lodging","Changes future room quotes. Free rooms stay free. Close the shop before changing prices."):
                    key==Switch.SummonDuration?L("desk.summon","Only new timed party summons in real time. Reset leaves existing summons and pets alone."):
                    key==Switch.PreserveConsumable?L("desk.conserve","Keeps eligible ordinary items on use. Cooldowns and turn limits still apply."):
                    key==Switch.HostileHP?L("plus.hp","Ordinary hostile combatants only. Preserves health percentage. Damage still counts after reset."):
                    key==Switch.LevelXP?L("plus.xp","Adjusts early level thresholds for active party members, tapering to the native cap. XP stays unchanged. Earned levels persist."):
                    key==Switch.KeepCharges?L("plus.charge","Preserve remaining uses. Spells, class pools, Empower and action costs are unchanged."):
                    key==Switch.KeepFood || key==Switch.KeepDrink?L("plus.ration","At sea with a full ration available. The crew keeps the morale effect. Trial of Iron excluded."):
                    key==Switch.PartyOutcome || key==Switch.EnemyOutcome?L("plus.roll","Base result against the opposing side. Immunity and conversions still apply."):
                    key==Switch.Sneak?"Replaces the walk or run factor while sneaking. See Stealth suspicion gain for detection.":
                    key==Switch.AttackSpeed || key==Switch.Reload || key==Switch.Casting?L("desk.realtime","Applies during real-time play only."):L("desk.next","Select to preview the next value. Reset returns all session rules to native.");
                string summary=label+"   ·   "+ValueText(key,before);
                if (before != choices[0]) summary += "  (native " + ValueText(key, choices[0]) + ")";
                Row(summary,()=>AskDesk(summary+"   →   "+ValueText(key,after)+"\n"+caution,()=>
                    notice=CaptainRules.Apply(key,before,after)?label+"   ·   "+ValueText(key,after):L("desk.changed","State changed. Refresh the preview.")),caution,ready);
                if(before!=choices[0] && after!=choices[0])
                {
                    int native=choices[0];
                    string reset=label+"  ↺  "+ValueText(key,native);
                    Row(reset,()=>AskDesk(summary+" → "+ValueText(key,native)+"\n"+caution,()=>
                        notice=CaptainRules.Apply(key,before,native)?reset:L("desk.changed","State changed. Refresh the preview.")),caution,ready);
                }
                if(key==Switch.LevelXP && ready && before!=100 && CaptainRules.Local && PartyManager.Instance!=null)
                {
                    int limit=CharacterStats.PlayerLevelCap;
                    foreach(var person in PartyManager.Instance.GetActivePrimaryPartyMembers())
                    {
                        if(person==null || !person.IsControllable)continue;
                        var stats=person.GetComponent<CharacterStats>();
                        if(stats==null || stats.Level<1 || stats.Level>=limit)continue;
                        int raw=CharacterStatsUtility.ExperienceNeededForNextLevel(stats.Level);
                        int changed=CaptainRules.Threshold(raw,CharacterStatsUtility.ExperienceNeededForLevel(limit),before);
                        DeskLine(stats.GetName()+"   ·   "+stats.Experience+" / "+raw+"  →  "+changed);
                    }
                }
            }
        }
        private static string RuleTitle(Switch key)
        {
            string[] captions={"Block hostile damage","Untargetable to hostile AI","Walking pace","Running pace","Stealth pace","Damage dealt","Damage received","Party attack roll","Enemy attack roll","Vendor buy rate","Vendor sell rate","Restore achievement eligibility","Party roll bonus","Enemy roll bonus","Attack speed","Reload time","Casting time","Inn room price","Summon duration","Keep ordinary consumables","Enemy maximum health","Level thresholds","Party attack outcome","Enemy attack outcome","Keep ability charges","Keep ship food","Keep ship drink","Stealth suspicion gain","Friendly fire damage","Real-time recovery","Bonus spell uses per level"};
            return L("desk.rule."+key,captions[(int)key]);
        }
        private static string ValueText(Switch key,int value)
        {
            if(value==CaptainRules.Options(key)[0]) return L("desk.default","Native");
            switch(key)
            {
                case Switch.PartyOutcome:case Switch.EnemyOutcome:
                    return value==1?L("plus.miss","Miss"):value==2?L("plus.graze","Graze"):value==3?L("plus.hit","Hit"):L("plus.crit","Critical hit");
                case Switch.KeepCharges:case Switch.KeepFood:case Switch.KeepDrink:
                case Switch.PreserveConsumable:case Switch.Invulnerable:case Switch.Eligibility:case Switch.Untargetable:return L("desk.on","On");
                case Switch.PartyRoll:case Switch.EnemyRoll:return value.ToString();
                case Switch.SpellUses:case Switch.PartyBonus:case Switch.EnemyBonus:return value.ToString("+0;-0;0");
                default:return value+"%";
            }
        }
        private void DeskCombat()
        {
            Row(L("desk.refresh","Refresh targets"),()=>ShowDesk(Desk.Encounter));
            if(encounter==null || encounter.Targets.Length==0) {DeskLine(L("desk.emptycombat","No eligible hostile combatants in this area."));return;}
            DeskLine("Hostile at preview  ·  " + GameState.Instance?.CurrentMap?.GetDisplayName() +
                "\nScripted deaths may have permanent consequences. No combat checkpoint is available.");
            for (int i = 0; i < encounter.Targets.Length; ++i)
            {
                var unit = encounter.Targets[i];
                DeskLine(encounter.Names[i] + "  ·  " + (unit == null ? "unavailable" : unit.transform.position.ToString("F1")));
            }
            Row(L("desk.defeat","Defeat listed hostiles"),()=>AskDesk(L("desk.defeatrisk","The game will process deaths and consequences. There is no combat checkpoint. Return to an earlier save to recover.")+"\n"+string.Join("\n",encounter.Names),()=>
            {
                int done=CaptainRules.Resolve(encounter);
                notice=done<0?L("desk.changed","State changed. Refresh the preview."):
                    "Confirmed dead or unconscious  ·  " + done + " / " + encounter.Targets.Length +
                    "\n" + string.Join("\n", encounter.Names.Take(done).ToArray());
                encounter=CaptainRules.Inspect();
            }));
        }
        private void DeskQuery()
        {
            string next=ToolkitField(new Rect(0,deskY,deskWidth,32),findText,100);deskY+=39;
            if(next!=findText){findText=next;pageIndex=0;}
        }
        private bool HasText(string text) => (text??"").IndexOf(findText.Trim(),StringComparison.OrdinalIgnoreCase)>=0;
        private void DeskAwards()
        {
            if(!CaptainRules.Here){DeskLine(L("catalogue.session","Load a playable party first."));return;}
            DeskLine("Storefront request  ·  " + InfinityToolkit.Hub.Store +
                "  ·  A sent request is not account confirmation. There are no automatic retries.");
            if(proposedAward!=null)
            {
                if (!Host.CaptainAdmission.KnownProvider(InfinityToolkit.Hub.Store))
                {
                    DeskLine(proposedAward.GetDisplayName()+"\n"+proposedAward.GetDisplayDescription());
                    DeskLine("Local record only. Platform requests are unavailable.");
                    Row(L("desk.cancel","Cancel"),CancelDesk);
                    return;
                }
                DeskLine(proposedAward.GetDisplayName()+"\n"+proposedAward.GetDisplayDescription());
                DeskLine(L("desk.permanent","This sends an individual award request to your storefront. It may be permanent. Type the exact identifier below to proceed.")+"\n"+proposedAward.AchievementAPIName);
                approveText=ToolkitField(new Rect(0,deskY,deskWidth,32),approveText,120);deskY+=39;
                Row(L("desk.cancel","Cancel"),CancelDesk);
                Row(L("desk.request","Request this award"),()=>
                {
                    var target=proposedAward;var code=approveText;CancelDesk();
                    notice=CaptainRules.Submit(target,deskOwner,code)?L("desk.sent","Request sent. Only your storefront can confirm delivery."):L("desk.refuse","Request unavailable. Check the identifier, tracker and eligibility.");
                },null,approveText.Length>0 && approveText==proposedAward.AchievementAPIName);
                return;
            }
            DeskLine(L("desk.lookup","Search by localized name, description or platform ID. Selecting a result opens a review."));
            DeskQuery();
            if(awards==null)
            {
                var list=new List<AchievementGameData>();ResourceManager.GetGameDataObjects(list);
                awards=list.Where(a=>a!=null && !string.IsNullOrEmpty(a.AchievementAPIName)).OrderBy(a=>a.GetDisplayName()).ToArray();
            }
            if(awards.Length==0){DeskLine(L("desk.metadata","No achievement data available."));return;}
            var found=awards.Where(a=>HasText(a.GetDisplayName()) || HasText(a.AchievementAPIName) || HasText(a.GetDisplayDescription())).ToArray();
            Pager(found.Length);
            foreach(var a in found.Skip(pageIndex*8).Take(8))
                Row(a.GetDisplayName()+"   ·   "+a.AchievementAPIName,()=>{proposedAward=a;rowIndex=0;deskScroll=Vector2.zero;},a.GetDisplayDescription());
        }
        private void Pager(int count)
        {
            if(count==0){DeskLine(L("desk.none","No matches."));return;}
            int pages=(count+7)/8;
            pageIndex=Math.Min(pageIndex,pages-1);
            if(pages<=1)return;
            Row("‹  "+L("desk.prev","Previous page"),()=>{pageIndex--;deskScroll=Vector2.zero;},null,pageIndex>0);
            Row(L("desk.nextpage","Next page")+"  ›   "+(pageIndex+1)+" / "+pages,()=>{pageIndex++;deskScroll=Vector2.zero;},null,pageIndex+1<pages);
        }
    }
}
