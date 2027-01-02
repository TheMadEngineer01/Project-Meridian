using System;
using Game;
using HarmonyLib;
using UnityEngine;
namespace UnityConsole.Reforged.Deadfire
{
    // Keep the game's decision about analytics when native mode is selected.
    internal static class CaptainPrivacy
    {
        private const string Key="UnityConsole.Reforged.Privacy.NoAnalytics";
        private static Harmony hooks;
        private static volatile bool blocked;
        internal static bool Available {get;private set;}
        internal static bool Blocked=>blocked;
        internal static void Set(bool next)
        {
            if(!Available)return;
            PlayerPrefs.SetInt(Key,next?1:0);
            PlayerPrefs.Save();
            blocked=next;
        }
        private static bool Permit()=>!blocked;
        internal static void Start()
        {
            try
            {
                blocked=PlayerPrefs.GetInt(Key,1)==1;
                hooks=new Harmony("unityconsole.reforged.analytics");
                foreach(string key in new[]{"GetExternalIpAddress","InitDevAnalytics","SendMessage"})
                {
                    var method=AccessTools.DeclaredMethod(typeof(AnalyticsManager),key);
                    if(method==null)throw new MissingMethodException(key);
                    hooks.Patch(method,prefix:new HarmonyMethod(typeof(CaptainPrivacy),nameof(Permit)));
                }
                Available=true;
            }
            catch(Exception ex){Stop();Debug.LogWarning("Analytics preference unavailable: "+ex.GetBaseException().Message);}
        }
        internal static void Stop()
        {
            blocked=Available=false;
            if(hooks==null)return;
            try {
                foreach(string key in new[]{"GetExternalIpAddress","InitDevAnalytics","SendMessage"})
                {
                    var method=AccessTools.DeclaredMethod(typeof(AnalyticsManager),key);
                    if(method!=null)hooks.Unpatch(method,HarmonyPatchType.All,hooks.Id);
                }
            }catch(Exception ex){Debug.LogWarning(ex.Message);}
            hooks=null;
        }
    }
}
