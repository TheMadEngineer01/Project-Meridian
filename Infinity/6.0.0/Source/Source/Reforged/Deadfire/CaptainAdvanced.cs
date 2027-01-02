using System;
using System.Linq;
using System.Collections.Generic;
using System.Reflection.Emit;
using Game;
using Game.GameData;
using UnityEngine;
using HarmonyLib;

namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class CaptainRules
    {
        private static readonly HashSet<Health> scaledEnemies=new HashSet<Health>();
        private static float census;
        private static void InstallAdvanced()
        {
            var hp=new[]{Option.HostileHP};
            Add(typeof(Health),"GetMaxHealth",nameof(ReadCombatHP),hp,Type.EmptyTypes);
            Add(typeof(Health),"get_CurrentHealth",nameof(ReadCombatHP),hp);
            Add(typeof(Health),"set_CurrentHealth",nameof(StoreCombatHP),hp,prefix:true);
            Add(typeof(CharacterStats),"GetMaxLevelCanLevelUpTo",nameof(LevelLimit),new[]{Option.LevelXP},Type.EmptyTypes);
            Add(typeof(CombatMath),"ComputeHitType",nameof(Aim),new[]{Option.PartyOutcome,Option.EnemyOutcome},
                new[]{typeof(int),typeof(CharacterStats),typeof(CharacterStats),typeof(DamageInfo)},prefix:true);
            Add(typeof(GenericAbility),"ConsumeResources",nameof(CounterChange),new[]{Option.KeepCharges},Type.EmptyTypes,rewrite:true);
            Add(typeof(ShipCrewManager),"DeductItems",nameof(Rations),new[]{Option.KeepFood,Option.KeepDrink},
                new[]{typeof(BaseInventory),typeof(Onyx.OnyxInt)},prefix:true);
        }
        // Keep native hit points in save units. Convert only the combat-facing pair and
        // its inverse write, so changing the factor never heals or damages anyone.
        private static void Census()
        {
            if(Values[(int)Option.HostileHP]==100 || !GameState.InCombat || !Local)
            {
                if(scaledEnemies.Count!=0)scaledEnemies.Clear();
                census=0;return;
            }
            float now=Time.realtimeSinceStartup;
            if(now<census)return;
            census=now+.25f;
            scaledEnemies.Clear();
            try {foreach(var f in Faction.ActiveFactionComponents) if(Enemy(f))scaledEnemies.Add(f.GetComponent<Health>());}
            catch {scaledEnemies.Clear();}
        }
        private static int CombatHP(Health hp)
        {
            int ratio=Values[(int)Option.HostileHP];
            if(ratio==100 || !GameState.IsMainThread || !Active || hp==null || !scaledEnemies.Contains(hp))return 100;
            return GameState.InCombat && Local && Hostile(hp.GetComponent<Faction>())?ratio:100;
        }
        private static void ReadCombatHP(Health __instance,ref float __result)
        {
            if(Values[(int)Option.HostileHP]==100 || !(__result>0))return;
            int ratio=CombatHP(__instance);
            if(ratio!=100)__result*=ratio*.01f;
        }
        private static void StoreCombatHP(Health __instance,ref float __0)
        {
            if(Values[(int)Option.HostileHP]==100 || !(__0>0))return;
            int ratio=CombatHP(__instance);
            if(ratio!=100)__0/=ratio*.01f;
        }
        // Taper to the native cap. For 50..150% the transformation is increasing,
        // with positive slope even at the cap. Never award XP or alter crew levels.
        internal static int Threshold(int raw,int max,int percent)
        {
            if(raw<=0 || max<=raw || percent==100)return raw;
            return (int)Math.Round(raw+((double)raw*(max-raw)/max)*((percent-100)/100.0));
        }
        private static void LevelLimit(CharacterStats __instance,ref int __result)
        {
            int rate=Values[(int)Option.LevelXP];
            if(rate==100 || !GameState.IsMainThread || __instance==null || FactorMember(__instance.gameObject)==null)return;
            int level=__instance.Level,cap=CharacterStats.PlayerLevelCap;
            if(level<1 || level>=cap || cap>100)return;
            int max=CharacterStatsUtility.ExperienceNeededForLevel(cap);
            if(max<=0)return;
            while(level<cap && Threshold(CharacterStatsUtility.ExperienceNeededForNextLevel(level),max,rate)<=__instance.Experience)level++;
            __result=level;
        }
        private static void Aim(ref int __0,CharacterStats __1,CharacterStats __2,DamageInfo __3)
        {
            int friendly=Values[(int)Option.PartyOutcome], enemy=Values[(int)Option.EnemyOutcome];
            if((friendly|enemy)==0 || !GameState.IsMainThread || !Active || !Local || !GameState.InCombat ||
                __1==null || __2==null || __3==null || __3.Immune || !__3.AttackIsHostile)return;
            int target=0;
            if(friendly!=0 && FactorMember(__1.gameObject)!=null && Hostile(__2.GetComponent<Faction>()))target=friendly;
            else if(enemy!=0 && Hostile(__1.GetComponent<Faction>()) && FactorMember(__2.gameObject)!=null)target=enemy;
            switch(target)
            {
                case 1: __0=__1.MinimumRollToGraze-1;break;
                case 2: __0=__1.MinimumRollToGraze;break;
                case 3: __0=__1.MinimumRollToHit;break;
                case 4: __0=__1.MinimumRollToCrit;break;
            }
        }
        // Replace only the counter increment. Keep native cost events, class pools,
        // empower, consumables and all action/recovery scheduling intact.
        private static IEnumerable<CodeInstruction> CounterChange(IEnumerable<CodeInstruction> code)
        {
            var body=code.ToList();
            var setter=AccessTools.PropertySetter(typeof(GenericAbility),"m_useCounter");
            int at=body.FindIndex(c=>c.Calls(setter));
            if(at<3 || body.Count(c=>c.Calls(setter))!=1 || body[at-1].opcode!=OpCodes.Add ||
                body[at-2].opcode!=OpCodes.Ldc_I4_1)throw new MissingMethodException();
            body.InsertRange(at,new[]{new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(CaptainRules),nameof(Charge)))});
            return body;
        }
        private static int Charge(int proposed,GenericAbility ability)
        {
            if(Values[(int)Option.KeepCharges]!=1 || proposed<=0 || !GameState.IsMainThread || ability==null ||
                ability.ConsumableOrigin!=null || ability.GenericAbilityData==null || FactorMember(ability.Owner)==null)return proposed;
            var use=ability.GenericAbilityData.UsageType;
            return use==CooldownType.PerEncounter || use==CooldownType.PerRest || use==CooldownType.Charged?proposed-1:proposed;
        }
        private static bool Rations(ShipCrewManager __instance,BaseInventory __0,Onyx.OnyxInt __1,ref AverageValue __result)
        {
            if((Values[(int)Option.KeepFood]|Values[(int)Option.KeepDrink])==0 || !GameState.IsMainThread ||
                !Active || !Here || !WorldMapGlobal.IsWorldMapActive || GameState.InCombat ||
                GameState.Option?.TrialOfIron!=false || ShipDuelManager.IsInCombatEncounter() ||
                __instance!=ShipCrewManager.Instance || __0==null)return true;
            var inv=GameState.PlayerCharacter.Inventory;
            if(inv==null || !(ReferenceEquals(__0,inv.ShipFoodInventory)&&Read(Option.KeepFood)==1 ||
                ReferenceEquals(__0,inv.ShipDrinkInventory)&&Read(Option.KeepDrink)==1))return true;
            int left=__1.Value;
            if(left<=0 || left>1000 || __0.GetItemCount().Value<left)return true;
            var average=new AverageValue();
            foreach(var item in __0.ItemList.Where(i=>i!=null).OrderBy(i=>i.UiSlot))
            {
                var data=item.ItemData as ConsumableGameData;
                if(data==null)return true;
                int take=Math.Min((int)item.StackSize,left);
                if(take<=0)return true;
                for(int i=0;i<take;i++)average.Add(data.ShipMoraleBonus);
                left-=take;
                if(left==0){__result=average;return false;}
            }
            return true;
        }
    }
}
