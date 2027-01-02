using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using Game;
using Game.GameData;
using HarmonyLib;
using UnityEngine;

namespace UnityConsole.Reforged.Deadfire
{
    // Runtime overrides live only for this player object. No modified game data or global stat caches.
    internal static partial class CaptainRules
    {
        internal enum Option
        {
            Invulnerable, Untargetable, Walk, Run, Sneak, DamageDealt, DamageTaken, PartyRoll, EnemyRoll,
            BuyRate, SellRate, Eligibility, PartyBonus, EnemyBonus, AttackSpeed, Reload, Casting, Lodging, SummonDuration, PreserveConsumable,
            HostileHP, LevelXP, PartyOutcome, EnemyOutcome, KeepCharges, KeepFood, KeepDrink, Suspicion, FriendlyFire, Recovery, SpellUses
        }
        private static readonly int[] Ratios = {100, 125, 150, 200, 300, 50, 75};
        private static readonly int[] Outcomes={0,3,4,1,2};
        private static readonly int[] LevelRates={100,90,75,50,110,125,150};
        private static readonly int[] Binary = {0,1};
        private static readonly int[] Rolls = {0,1,25,50,75,100};
        private static readonly int[] Bonuses = {0,5,10,20,30,-5,-10,-20};
        internal static int[] Options(Option id)
        {
            switch(id)
            {
                case Option.Walk: case Option.Run: case Option.Sneak: return CommunityPolicy.Pace;
                case Option.Suspicion: return CommunityPolicy.Suspicion;
                case Option.FriendlyFire: return CommunityPolicy.Damage;
                case Option.Recovery: return CommunityPolicy.Recovery;
                case Option.SpellUses: return CommunityPolicy.SpellBonus;
                case Option.PartyOutcome: case Option.EnemyOutcome: return Outcomes;
                case Option.LevelXP: return LevelRates;
                case Option.KeepCharges: case Option.KeepFood: case Option.KeepDrink:
                case Option.PreserveConsumable: case Option.Eligibility: case Option.Invulnerable: case Option.Untargetable: return Binary;
                case Option.PartyRoll: case Option.EnemyRoll: return Rolls;
                case Option.PartyBonus: case Option.EnemyBonus: return Bonuses;
                default: return Ratios;
            }
        }
        private static readonly int[] Values = Enum.GetValues(typeof(Option)).Cast<Option>().Select(o => Options(o)[0]).ToArray();
        private static readonly HashSet<Option> Missing = new HashSet<Option>();
        private static readonly List<MethodInfo> Installed = new List<MethodInfo>();
        private static Harmony owner;
        private static Player bound;
        private static Guid session;
        private static bool eligibilityRun;
        internal static bool Here => GameState.IsInGameSession && !GameState.IsLoading && !GameState.IsInSceneTransition &&
            !GameState.HasPendingMap && GameState.PlayerCharacter != null && GameState.PlayerCharacter.SessionID != Guid.Empty;
        internal static bool Local => Here && !WorldMapGlobal.IsWorldMapActive && !ShipDuelManager.IsInCombatEncounter() &&
            !GameState.IsCutsceneOrConversationRunning() && ScriptedInteraction.ActiveInteraction == null;
        private static bool Active => bound != null && ReferenceEquals(bound,GameState.PlayerCharacter) && bound.SessionID == session;
        internal static void Sync()
        {
            if (!Here)
            {
                if (bound != null && (!GameState.IsInGameSession || GameState.PlayerCharacter == null)) Reset(false);
                return;
            }
            if (Active) {Census();return;}
            Reset(false);
            bound=GameState.PlayerCharacter;
            session=bound.SessionID;
        }
        internal static void Reset(bool clearRun=true)
        {
            for (int i=0; i<Values.Length; i++) Values[i]=Options((Option)i)[0];
            if(clearRun)eligibilityRun=false;
            Silent.Clear();
            scaledEnemies.Clear();census=0;
            ResetTrade();
            bound=null;
            session=Guid.Empty;
        }
        internal static int Read(Option key) => key==Option.Eligibility ? (eligibilityRun?1:0) : Active ? Values[(int)key] : Options(key)[0];
        internal static bool Supported(Option key) => owner!=null && !Missing.Contains(key);
        internal static bool StoreRate(Option key) => key==Option.Lodging || key==Option.SellRate || key==Option.BuyRate;
        internal static bool Apply(Option key,int old,int next)
        {
            if (!Active || !Here || !Supported(key) || !Options(key).Contains(next) || Read(key)!=old ||
                StoreRate(key) && DeadfireLegacyOptions.IsShopOpen) return false;
            if(key==Option.Eligibility)eligibilityRun=next==1;
            Values[(int)key]=next;
            return true;
        }
        private static void Add(Type type,string name,string handler,Option[] keys,Type[] args=null, bool prefix=false, bool rewrite=false)
        {
            try
            {
                MethodInfo m=AccessTools.Method(type,name,args);
                if(m==null) throw new MissingMethodException();
                var hook=new HarmonyMethod(typeof(CaptainRules),handler);
                owner.Patch(m,prefix?hook:null,prefix||rewrite?null:hook,rewrite?hook:null);
                Installed.Add(m);
            }
            catch(Exception e)
            {
                foreach(Option k in keys) Missing.Add(k);
                Debug.LogWarning("Captain's Toolkit disabled "+name+" ("+e.GetBaseException().GetType().Name+")");
            }
        }
        internal static void Install()
        {
            if(owner!=null) return;
            owner=new Harmony("unityconsole.reforged.captain.rules");
            InstallTrade();
            InstallFactors();
            InstallAdvanced();
            InstallCommunity();
            Add(typeof(Health),"AddHealth",nameof(ScaleDamage), new[]{Option.Invulnerable,Option.DamageTaken,Option.DamageDealt},prefix:true);
            Add(typeof(AIController),"IsTargetable",nameof(Target),new[]{Option.Untargetable},new[]{typeof(GameObject),typeof(AttackBase)});
            Add(typeof(AttackBase),"RollToHit",nameof(RollFromAttacker),new[]{Option.PartyRoll,Option.EnemyRoll,Option.PartyBonus,Option.EnemyBonus},
                new[]{typeof(GameObject),typeof(DamageInfo)},rewrite:true);
            Add(typeof(CharacterStats),"get_StatAttackSpeedMultiplier",nameof(Attack),new[]{Option.AttackSpeed});
            Add(typeof(AttackFirearm),"GetReloadTime",nameof(ReloadTime),new[]{Option.Reload});
            Add(typeof(AttackBaseGameData),"GetAnimationHitDuration",nameof(CastTime),new[]{Option.Casting});
            Add(typeof(Store),"GetBuyMultiplier",nameof(Buy),new[]{Option.BuyRate});
            Add(typeof(Store),"GetSellMultiplier",nameof(Sell),new[]{Option.SellRate});
            Add(typeof(AchievementTracker),"CheckAchievement",nameof(EligibilityChecks),new[]{Option.Eligibility},rewrite:true);
        }
        internal static void Shutdown()
        {
            Reset();
            if(owner!=null) foreach(MethodInfo target in Installed)
                try { owner.Unpatch(target,HarmonyPatchType.All,owner.Id); } catch(Exception e) { Debug.LogWarning(e.Message); }
            Installed.Clear(); Missing.Clear(); owner=null;
        }
        private static bool Party(Component c) => c!=null && PartyManager.IsControllablePartyMember(c);
        private static bool Hostile(Faction f) => f!=null && !f.IsInPlayerFaction && f.RealTeam!=null &&
            f.GetRelationshipToPlayer()==Relationship.Hostile && GameState.PlayerCharacter.Faction!=null &&
            GameState.PlayerCharacter.Faction.RealTeam!=null && TeamManager.Instance!=null &&
            TeamManager.Instance.GetRelationship(f.RealTeam,GameState.PlayerCharacter.Faction.RealTeam)==Relationship.Hostile;
        private static void Target(AIController __instance,GameObject __0,ref bool __result)
        {
            if(__result && Values[(int)Option.Untargetable]==1 && Active && Local && __0!=null &&
                PartyManager.IsControllablePartyMember(__0) && Hostile(__instance.Faction)) __result=false;
        }
        private static void ScaleDamage(Health __instance,ref AdjustedValue __0,GameObject __1,DamageInfo __2)
        {
            if(Values[(int)Option.Invulnerable]==0 && Values[(int)Option.DamageTaken]==100 && Values[(int)Option.DamageDealt]==100) return;
            float amount=__0;
            if(amount>=0 || __2==null || !__2.AttackIsHostile || !Active || !Local || __1==null || !GameState.InCombat) return;
            if(Party(__instance) && Hostile(__1.GetComponent<Faction>()))
                __0=Read(Option.Invulnerable)==1 ? 0f : amount*(Read(Option.DamageTaken)/100f);
            else if(PartyManager.IsControllablePartyMember(__1) && Hostile(__instance.GetComponent<Faction>()))
                __0=amount*(Read(Option.DamageDealt)/100f);
        }
        private static IEnumerable<CodeInstruction> RollFromAttacker(IEnumerable<CodeInstruction> instructions)
        {
            // RollToHit asks the defender for an override. Keep the resolved die
            // on the stack and use the current attack to identify its owner.
            var body=instructions.ToList();
            MethodInfo resolve=AccessTools.DeclaredMethod(typeof(CharacterStats),"GetAttackerToHitRollOverride",new[]{typeof(int)});
            MethodInfo adjust=AccessTools.DeclaredMethod(typeof(CaptainRules),nameof(Roll));
            if(resolve==null || resolve.ReturnType!=typeof(int) || resolve.IsStatic || adjust==null ||
                body.Count(i=>i.Calls(resolve))!=1) throw new MissingMethodException("Unexpected attack roll path.");
            int site=body.FindIndex(i=>i.Calls(resolve));
            body.Insert(site+1,new CodeInstruction(OpCodes.Ldarg_0));
            body.Insert(site+2,new CodeInstruction(OpCodes.Call,adjust));
            return body;
        }
        private static int Roll(int value,AttackBase attack)
        {
            if((Values[(int)Option.PartyRoll]|Values[(int)Option.EnemyRoll]|Values[(int)Option.PartyBonus]|Values[(int)Option.EnemyBonus])==0 ||
                !Active || !Local || !GameState.InCombat || value<1 || value>100 || attack==null) return value;
            GameObject attacker=attack.Owner;
            if(attacker==null) return value;
            bool own=PartyManager.IsControllablePartyMember(attacker);
            if(!own && !Hostile(attacker.GetComponent<Faction>())) return value;
            int rolled=Read(own?Option.PartyRoll:Option.EnemyRoll);
            return Mathf.Clamp((rolled==0?value:rolled)+Read(own?Option.PartyBonus:Option.EnemyBonus),1,100);
        }
        internal static float Movement(Mover mover,bool walk)
        {
            if(Values[(int)Option.Walk]==100 && Values[(int)Option.Run]==100 && Values[(int)Option.Sneak]==100) return 1f;
            if(!Active || !Local || GameState.InCombat || !Party(mover)) return 1f;
            return Read(Stealth.IsInStealthMode(mover.gameObject,false) ? Option.Sneak : walk ? Option.Walk : Option.Run)/100f;
        }
        private static void Attack(CharacterStats __instance,ref float __result)
        {
            if(Values[(int)Option.AttackSpeed]!=100 && Active && __result>0 && Local &&
                GameState.Option?.TacticalMode==TacticalMode.Disabled && Party(__instance)) __result*=Read(Option.AttackSpeed)/100f;
        }
        private static bool RealTimeParty(GameObject who) => Active && Local && GameState.Option?.TacticalMode==TacticalMode.Disabled &&
            who!=null && PartyManager.IsControllablePartyMember(who);
        private static void ReloadTime(AttackFirearm __instance, ref AdjustedValue __result)
        {
            if(Values[(int)Option.Reload]!=100 && RealTimeParty(__instance.Owner) && (float)__result>0)
                __result=__result*(Read(Option.Reload)/100f);
        }
        private static void CastTime(AttackBaseGameData __instance,GameObject __1, ref AdjustedValue __result)
        {
            if(Values[(int)Option.Casting]!=100 && RealTimeParty(__1) && (float)__result>0 && __instance.CastSpeed!=null &&
               __instance.CastSpeed.Duration>0) __result=__result*(Read(Option.Casting)/100f);
        }
        private static void Buy(ref float __result)
        {
            if(Values[(int)Option.BuyRate]!=100 && __result>0 && Active && Here) __result*=Read(Option.BuyRate)/100f;
        }
        private static void Sell(ref float __result)
        {
            if(Values[(int)Option.SellRate]!=100 && __result>0 && Active && Here) __result*=Read(Option.SellRate)/100f;
        }

        // Only the native achievement evaluator sees the optional difficulty exception.
        // Native objectives, completion history and platform calls remain under the game's control.
        private static bool Bypass(AchievementTracker tracker) => eligibilityRun && GameState.IsInGameSession &&
            ReferenceEquals(tracker,AchievementTracker.Instance);
        private static bool Disabled(AchievementTracker tracker) => !Bypass(tracker) && tracker.DisableAchievements;
        private static Func<AchievementTracker,TrackedAchievementStat,Game.GameData.Operator,int,bool> compare;
        private static bool Criteria(AchievementTracker tracker,TrackedAchievementStat stat,Game.GameData.Operator op,int value)
        {
            bool positive=(value==1 && (op==Game.GameData.Operator.EqualTo || op==Game.GameData.Operator.GreaterThanOrEqualTo))
                || (value==0 && op==Game.GameData.Operator.GreaterThan);
            if(positive && Bypass(tracker) && (stat==TrackedAchievementStat.ExpertModeOn || stat==TrackedAchievementStat.TrialOfIronOn ||
                stat==TrackedAchievementStat.PathOfTheDamnedOn)) return true;
            return compare(tracker,stat,op,value);
        }
        private static IEnumerable<CodeInstruction> EligibilityChecks(IEnumerable<CodeInstruction> instructions)
        {
            var body=instructions.ToList();
            var check=AccessTools.DeclaredMethod(typeof(AchievementTracker),"EqualityCompare");
            var disabled=AccessTools.PropertyGetter(typeof(AchievementTracker),"DisableAchievements");
            var kind=typeof(Func<AchievementTracker,TrackedAchievementStat,Game.GameData.Operator,int,bool>);
            compare=(Func<AchievementTracker,TrackedAchievementStat,Game.GameData.Operator,int,bool>)Delegate.CreateDelegate(kind,check);
            if(body.Count(i=>i.Calls(check))!=1 || body.Count(i=>i.Calls(disabled))!=2) throw new MissingMethodException();
            foreach(var ins in body)
            {
                var replacement=ins.Calls(check)?nameof(Criteria):ins.Calls(disabled)?nameof(Disabled):null;
                if(replacement==null) continue;
                ins.opcode=OpCodes.Call;
                ins.operand=AccessTools.DeclaredMethod(typeof(CaptainRules),replacement);
            }
            return body;
        }
    }
}
