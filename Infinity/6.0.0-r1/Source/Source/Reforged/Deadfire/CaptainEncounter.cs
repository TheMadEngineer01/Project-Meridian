using System;
using System.Collections.Generic;
using System.Linq;
using Game;
using Game.GameData;
using HarmonyLib;
using UnityEngine;

namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class CaptainRules
    {
        internal sealed class Encounter
        {
            internal Guid Player;
            internal int Scene;
            internal Health[] Targets;
            internal string[] Names;
        }
        private static bool Enemy(Faction faction)
        {
            if(!Local || !GameState.InCombat || !Hostile(faction) || !faction.gameObject.activeInHierarchy ||
                faction.GetComponent<PartyMember>()!=null || Party(faction)) return false;
            AIController ai=faction.GetComponent<AIController>();
            Health hp=faction.GetComponent<Health>();
            CharacterStats actor=faction.GetComponent<CharacterStats>();
            // Reject scripted, speaking, disguised, downed and protected actors even when currently hostile.
            return ai!=null && ai.IsInCombat && ai.ScriptedBehavior==ScriptedBehaviorType.None &&
                actor!=null && actor.Speaker==null &&
                !actor.IsPartyMember && !actor.IsPartySummon && !actor.IsImmuneToAttacks &&
                hp!=null && hp.CanDie && !hp.Invulnerable && !hp.IsDeadOrUnconscious &&
                faction.GetComponent<Conversation>()==null;
        }
        internal static Encounter Inspect()
        {
            if(!Local || !GameState.InCombat) return null;
            var targets=Faction.ActiveFactionComponents.Where(Enemy).Select(f=>f.GetComponent<Health>())
                .Distinct().OrderBy(h=>h.GetInstanceID()).ToArray();
            return new Encounter { Player=GameState.PlayerCharacter.SessionID,Scene=GameState.NumSceneLoads,
                Targets=targets,Names=targets.Select(h=>(h.GetComponent<CharacterStats>().OverrideDisplayNameString ?? h.name)
                    +"  #"+h.GetInstanceID()).ToArray() };
        }
        internal static int Resolve(Encounter approved)
        {
            Encounter fresh=Inspect();
            if(approved==null || fresh==null || approved.Scene!=fresh.Scene || approved.Player!=fresh.Player ||
               !approved.Targets.SequenceEqual(fresh.Targets) || !approved.Names.SequenceEqual(fresh.Names)) return -1;
            int count=0;
            foreach(Health h in approved.Targets)
            {
                if(h==null || !Enemy(h.GetComponent<Faction>())) break;
                h.KillAsPlayer();
                if(!h.IsDeadOrUnconscious) break;
                count++;
            }
            return count;
        }
        internal static bool Submit(AchievementGameData record, Guid player, string confirmation)
        {
            if(!Host.CaptainAdmission.KnownProvider(InfinityToolkit.Hub.Store) || !Here || GameState.PlayerCharacter.SessionID!=player || record==null || AchievementTracker.Instance==null ||
                AchievementTracker.Instance.DisableAchievements || string.IsNullOrEmpty(confirmation) ||
                confirmation!=record.AchievementAPIName) return false;
            var records=new List<AchievementGameData>();
            ResourceManager.GetGameDataObjects(records);
            if(records.Count(r=>r!=null && r.AchievementAPIName==confirmation)!=1 || !records.Contains(record)) return false;
            var method=AccessTools.DeclaredMethod(typeof(AchievementTracker),"SetAchievement",new[]{typeof(string)});
            if(method==null) return false;
            method.Invoke(method.IsStatic?null:AchievementTracker.Instance,new object[]{confirmation});
            return true; // A request has been sent. Only the platform can confirm the award.
        }
    }
}
