using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace InfinityToolkit
{
    public static partial class Hub
    {
        static string refreshed="", savedFilter;
        static int sourceChoice, kindChoice, savedOffset;
        static Vector2 savedPosition;
        static readonly Dictionary<string,RewardRow> exact=new Dictionary<string,RewardRow>();
        static readonly List<string> origin=new List<string>();
        static readonly Dictionary<string,string> folded=new Dictionary<string,string>();
        static bool indexReady;
        static void InvalidateAwards()
        {
            Interrupt();
            ClearAccessFocus();
            awards.Clear(); Platform.Clear();
            captainPositions.Remove("Achievements");
            refreshed=filter=""; offset=0; scroll=Vector2.zero;
            AchievementSummary=null;
        }
        static void ForgetCatalog()
        {
            savedFilter=null; origin.Clear(); exact.Clear(); folded.Clear();
            kindChoice=sourceChoice=0; indexReady=false;
        }
        static void SetupCatalog()
        {
            if (indexReady) return;
            ForgetCatalog();
            origin.Add("All sources");
            origin.Add("Expansion definition");
            origin.Add("Backer character");
            origin.Add("External download");
            origin.Add("Common update");
            if (rewardRows!=null || LoadRewards())
                foreach(var row in rewardRows)
                {
                    if (!origin.Contains(row.Source)) origin.Add(row.Source);
                    exact[row.Id]=row;
                }
            var used=new HashSet<string>(StringComparer.Ordinal);
            foreach(var item in catalog)
            {
                string id=item[1];
                if (!used.Add(id) || (exact.TryGetValue(id,out var r) &&
                    !CaptainReadPolicy.Exact(item,r.Id,r.Name,r.Identity))) exact.Remove(id);
                folded[id]=CaptainReadPolicy.Fold(item[4]);
            }
            indexReady=true;
        }
        static string SourceOf(string[] item,RewardRow r)
        {
            if (r!=null) return r.Source;
            if (item[4].Contains("Expansion definition /")) return origin[1];
            if (item[4].Contains("Backer character /")) return origin[2];
            if (item[3].Contains("External edition download")) return origin[3];
            if (item[4].Contains("Common update")) return "Common update";
            return "Other reference";
        }
        static void CatalogFilter(string title,IList<string> choices,ref int selected)
        {
            GUILayout.BeginHorizontal();
            bool back=Click("Previous "+title);
            Info(choices[selected]);
            bool next=Click("Next "+title);
            GUILayout.EndHorizontal();
            if (!back && !next) return;
            selected=(selected+choices.Count+(back?-1:1))%choices.Count;
            offset=0;
        }
        static void CaptainCatalog()
        {
            SetupCatalog();
            if (!origin.Contains("Other reference")) origin.Add("Other reference");
            Info("Search by ID, name or source. Prior sightings and merchant offers do not confirm current inventory.");
            CatalogFilter("source",origin,ref sourceChoice);
            CatalogFilter("type",CaptainReadPolicy.Kinds,ref kindChoice);
            Search();
            if (Click("Clear catalog filters")) { sourceChoice=kindChoice=offset=0; filter=""; }
            int found=0;
            string queryText=CaptainReadPolicy.Fold(filter);
            foreach(var item in catalog)
            {
                exact.TryGetValue(item[1],out var row);
                string source=SourceOf(item,row);
                if ((sourceChoice!=0 && source!=origin[sourceChoice]) ||
                    !CaptainReadPolicy.Kind(kindChoice,item[4],row==null ? "" : row.Kind) ||
                    !folded[item[1]].Contains(queryText)) continue;
                if (++found<=offset || found>offset+12) continue;
                Info(item[1]+"   /   "+item[2]+"   /   "+source+(row==null?"":" · "+row.Kind)+"\n"+item[3]);
                if (Click("Read "+item[1])) Narration.Play(Root,"",item[2]+". "+item[3]);
                if (row==null || !Click("Digital Rewards · "+row.Id)) continue;
                string old=filter; int start=offset; Vector2 pos=scroll;
                Select("Digital Rewards");
                savedFilter=old; savedOffset=start; savedPosition=pos;
                ChooseReward(row);
                return;
            }
            Info(found+" matches");
            GUILayout.BeginHorizontal();
            if (offset>0 && Click("Previous")) { offset-=12; scroll=Vector2.zero; }
            if (offset+12<found && Click("Next")) { offset+=12; scroll=Vector2.zero; }
            GUILayout.EndHorizontal();
        }
        static bool ReturnCatalog()
        {
            if (savedFilter==null || addBusy || addView || !Click("Return to catalog results")) return false;
            string old=savedFilter;
            Select("Catalog");
            filter=old; offset=savedOffset; scroll=savedPosition;
            return true;
        }
    }
}
