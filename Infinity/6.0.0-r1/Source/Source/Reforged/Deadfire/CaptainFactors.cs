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
    internal static partial class CaptainRules
    {
        private static FieldInfo summonOverride;

        private static void InstallFactors()
        {
            Add(typeof(Inn),"GetCostMultiplier",nameof(LodgingPrice),new[]{Option.Lodging},Type.EmptyTypes);
            summonOverride=typeof(AttackSummon).GetField("OverrideSummonType",
                BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic);
            if(summonOverride==null || summonOverride.FieldType!=typeof(AISummonType))
                Missing.Add(Option.SummonDuration);
            else
                Add(typeof(AttackSummonGameData),"GetAdjustedDuration",nameof(SummonLength),new[]{Option.SummonDuration},
                    new[]{typeof(AttackBase),typeof(GameObject),typeof(StatBreakdown)});
            Add(typeof(Consumable),"ExpendUse",nameof(ConsumableUses),new[]{Option.PreserveConsumable},
                new[]{typeof(GameObject)},rewrite:true);
        }

        private static void LodgingPrice(Inn __instance,ref float __result)
        {
            int percent=Values[(int)Option.Lodging];
            if(percent==100 || !(__result>0f) || float.IsInfinity(__result)) return;
            try
            {
                if(GameState.IsMainThread && Active && Here && __instance!=null && __instance.GetComponent<Vendor>()!=null)
                {
                    float price=__result*(percent/100f);
                    if(price>0f && price<=10000f) __result=price;
                }
            }
            catch(Exception) { Values[(int)Option.Lodging]=100; }
        }

        private static PartyMember FactorMember(GameObject who)
        {
            if(!Active || !Local || who==null || !who.activeInHierarchy || PartyManager.Instance==null ||
                !PartyManager.IsControllablePartyMember(who)) return null;
            var member=who.GetComponent<PartyMember>();
            var faction=who.GetComponent<Faction>();
            return member!=null && member.enabled && member.IsControllable && faction!=null && faction.IsInPlayerFaction &&
                PartyManager.Instance.GetActivePrimaryPartyMembers().Contains(member) ? member : null;
        }

        // Adjust the return value for a new owned cast only. Leave active lifetimes and definitions untouched.
        private static void SummonLength(AttackSummonGameData __instance,AttackBase __0,GameObject __1,ref AdjustedValue __result)
        {
            int percent=Values[(int)Option.SummonDuration];
            if(percent==100) return;
            try
            {
                if(!GameState.IsMainThread || !RealTimeParty(__1) || FactorMember(__1)==null ||
                    !(__0 is AttackSummon attack) || attack==null || attack.Owner!=__1 ||
                    attack.AbilityOrigin==null || attack.AbilityOrigin.Owner!=__1 || __instance==null ||
                    !ReferenceEquals(attack.AttackSummonData,__instance) || __instance.SummonType!=AISummonType.Summoned ||
                    (__instance.TeamType!=SummonTeam.JoinParty && __instance.TeamType!=SummonTeam.JoinTeam) ||
                    __instance.OverrideTeamID!=Guid.Empty || __instance.HasLoot || !(__instance.Duration>0f)) return;
                var kind=(AISummonType)summonOverride.GetValue(attack);
                if(kind!=AISummonType.NotSummoned && kind!=AISummonType.Summoned) return;
                float seconds=__result;
                if(seconds>0f && seconds<=float.MaxValue/3f) __result=__result*(percent/100f);
            }
            catch(Exception) { Values[(int)Option.SummonDuration]=100; }
        }

        // Preserve the native ExpendUse path, including analytics and turn-based potion limits.
        // Only gate the single stored-item debit. A changed method shape disables this control.
        private static IEnumerable<CodeInstruction> ConsumableUses(IEnumerable<CodeInstruction> instructions,ILGenerator generator)
        {
            var body=instructions.ToList();
            var spend=AccessTools.DeclaredMethod(typeof(Item),"DestroyOne",Type.EmptyTypes);
            var keep=AccessTools.DeclaredMethod(typeof(CaptainRules),nameof(KeepConsumable));
            if(spend==null || spend.IsStatic || spend.ReturnType!=typeof(void) || keep==null ||
                body.Count(i=>i.Calls(spend))!=1) throw new MissingMethodException("Unexpected consumable use path.");
            int index=body.FindIndex(i=>i.Calls(spend));
            if(index<1 || index+1>=body.Count || body[index-1].opcode!=OpCodes.Ldarg_0 ||
                body[index].opcode!=OpCodes.Call || body[index].labels.Count!=0 || body[index].blocks.Count!=0 ||
                body[index-1].blocks.Count!=0 || body[index+1].blocks.Count!=0)
                throw new MissingMethodException("Unexpected consumable debit.");
            var next=generator.DefineLabel();
            body[index+1].labels.Add(next);
            var start=new CodeInstruction(OpCodes.Ldarg_0);
            start.labels.AddRange(body[index-1].labels);
            body[index-1].labels.Clear();
            body.InsertRange(index-1,new[]{start,new CodeInstruction(OpCodes.Ldarg_1),new CodeInstruction(OpCodes.Call,keep),
                new CodeInstruction(OpCodes.Brtrue,next)});
            return body;
        }

        private static bool KeepConsumable(Consumable item,GameObject who)
        {
            if(Values[(int)Option.PreserveConsumable]!=1) return false;
            try
            {
                if(!GameState.IsMainThread || item==null || item.Destroyed || item.Created || item.IsPlaceholder ||
                    item.LockedVisible || item.Location!=Item.ItemLocation.Stored || item.StackSize.IsAnyInfinity ||
                    item.StackSize.Value<=0 || item.GetUniqueID()==Guid.Empty || item.UsageType!=ConsumableUsageType.Fixed ||
                    item.UsageCount!=1 || item.UsesRemaining!=1 || (item.ConsumableType!=ConsumableType.Potion &&
                    item.ConsumableType!=ConsumableType.Scroll && item.ConsumableType!=ConsumableType.Explosive)) return false;
                var member=FactorMember(who);
                if(member==null || member.QuickbarInventory==null ||
                    !ReferenceEquals(item.StoredInventory,member.QuickbarInventory) || !member.QuickbarInventory.Contains(item)) return false;
                var data=item.ItemData as ConsumableGameData;
                return data!=null && data.ID!=Guid.Empty && data.ItemComponent!=null && data.FilterType==ItemFilter.Consumables &&
                    data.UsageType==ConsumableUsageType.Fixed && data.UsageCount==1 && data.SpoilHours<0 &&
                    !data.IsQuestItem && !data.IsUnique && !data.IsCurrency && !data.IsPlaceholder &&
                    !data.IsAdventuringItem && !data.ItemComponent.NeverDropAsLoot &&
                    data.GetComponent<DataScriptEventComponent>()==null && data.GetComponent<ShipSupplyItemComponent>()==null &&
                    data.GetComponent<ShipItemComponent>()==null && data.GetComponent<WorldMapPassiveItemComponent>()==null;
            }
            catch(Exception) { Values[(int)Option.PreserveConsumable]=0; return false; }
        }
    }
}
