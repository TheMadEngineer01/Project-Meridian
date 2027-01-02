using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Game;
using Game.GameData;
using HarmonyLib;
using Onyx;
using static UnityConsole.Reforged.UI.OverlayLocalization;

namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class DeadfireInventory
    {
        // Single-selection quest recovery. These definitions have only an ItemComponent.
        private static readonly HashSet<Guid> StoryIds = new HashSet<Guid>(new[]
        {
            "f183a98b-6231-4aa1-875a-645617262a86", "2336908f-c538-44e0-8950-f0c1def7b12b",
            "cb11823c-88ad-4dbb-8228-c504f84da671", "a7e4834a-7e10-4053-b1a8-916ed28ebc0d",
            "dc7db362-5db6-4ded-8ee4-feebfe9e6934", "a91f8c5e-c005-4e3f-8ecd-d1e7c4c542c8",
            "8ff7578b-a071-4a7b-a699-0dcb2a11b7fb", "84d07535-27fd-4418-90ec-2cff2d9e3921"
        }.Select(s=>new Guid(s)));

        private static readonly Dictionary<Guid,string> RelicVariables = new Dictionary<Guid,string>
        {
            {new Guid("79ee178a-ad94-464d-a479-e716296254a8"),"LAX1_b_Watcher_Fight_Artifact_State"},
            {new Guid("96d99980-5d55-4fad-ad81-27805f8fc22c"),"LAX1_n_artifact_state_seeker_adra_pearl"},
            {new Guid("c7e6e28b-4af7-4650-8924-f3a7b3a3ec23"),"LAX1_n_artifact_state_survivor_diamond"},
            {new Guid("5cd4763b-dc3a-4025-800e-46f5d72bafe5"),"LAX1_n_artifact_state_seeker_fortuneteller"},
            {new Guid("3ab6afc5-b66a-46d6-b182-04681040f503"),"LAX1_n_artifact_state_slayer_lion_statue"},
            {new Guid("fec693d0-5568-423e-b84f-3d012ecf438e"),"LAX1_n_artifact_state_slayer_lucky_coin"},
            {new Guid("0176c458-7dba-4e41-89ea-4860f0b07102"),"LAX1_n_artifact_state_survivor_skull"},
            {new Guid("86884d4a-1f15-4bc8-b155-f548a7a80fad"),"LAX1_n_artifact_state_seeker_tapestry"},
            {new Guid("e2148402-462c-49c0-a10b-6d1844159f42"),"LAX1_n_artifact_state_slayer_titan_heart"},
            {new Guid("2d5c4d5a-8db8-40df-b377-e20ea7b8810c"),"LAX1_n_artifact_state_survivor_woedica_finger"},
            {new Guid("f4e0e582-c911-400e-ab84-e04a2ed9bf7c"),"LAX1_n_seeker_quest_stage"},
            {new Guid("da69edbc-ede0-4db3-aa35-023a1a09fcda"),"LAX1_n_slayer_quest_stage"},
            {new Guid("3e4fcc87-4e3c-4450-babe-62466bdd42c9"),"LAX1_n_survivor_quest_stage"}
        };

        internal static bool RecoveryEntry(CatalogEntry row)
        {
            ItemGameData d=row?.Data;
            if(d==null || d.GetType()!=typeof(ItemGameData) || d.ItemComponent==null || !row.Quest || row.Test ||
                !d.IsQuestItem || d.IsCurrency || d.IsPlaceholder || d.IsAdventuringItem || d.MaxStackSize!=1 ||
                d.Components==null || d.DisplayName<0) return false;
            if(d.FilterType==ItemFilter.Quest)
                return StoryIds.Contains(d.ID) && d.Components.Count==1 && !row.Scripted;
            var events=d.GetComponent<DataScriptEventComponent>()?.Scripts;
            return d.FilterType==ItemFilter.Artifact && RelicVariables.ContainsKey(d.ID) && d.Components.Count==2 &&
                events?.Length==2 && events.Count(e=>e.Event==DataScriptEvent.OnItemCollected)==1 &&
                events.Count(e=>e.Event==DataScriptEvent.OnItemSacrificed)==1;
        }

        private static Harmony copyHost;
        private static MethodInfo acquireMethod;
        [ThreadStatic] private static Item receivingCopy;
        [ThreadStatic] private static BaseInventory receivingStore;
        [ThreadStatic] private static bool receiptObserved;

        // Suppress only the new copy's acquisition callback, never a real pickup or later use.
        private static bool AllowAcquisition(BaseInventory __instance,Item __0)
        {
            if(ReferenceEquals(receivingCopy,null) || !ReferenceEquals(receivingCopy,__0) ||
                !ReferenceEquals(receivingStore,__instance)) return true;
            receiptObserved=true;
            return false;
        }
        private static bool AcquisitionReady()
        {
            if(copyHost!=null) return true;
            try
            {
                acquireMethod=AccessTools.DeclaredMethod(typeof(BaseInventory),"CallObtainedScripts",new[]{typeof(Item)});
                if(acquireMethod==null || acquireMethod.IsStatic || acquireMethod.ReturnType!=typeof(void)) return false;
                var h=new Harmony("unityconsole.reforged.inventory.recovery");
                h.Patch(acquireMethod,new HarmonyMethod(typeof(DeadfireInventory),nameof(AllowAcquisition)));
                copyHost=h;
                return true;
            }
            catch(Exception) { return false; }
        }

        private static void StopCopyGuard()
        {
            try { if(copyHost!=null) copyHost.Unpatch(acquireMethod,HarmonyPatchType.All,copyHost.Id); }
            catch(Exception e) { UnityEngine.Debug.LogWarning("Reforged inventory guard "+e.GetType().Name); }
            copyHost=null;
        }

        private static bool StoryFlag(Batch batch,CatalogEntry entry,bool capture)
        {
            if(!RelicVariables.TryGetValue(entry.Data.ID,out var variable)) return StoryIds.Contains(entry.Data.ID);
            if(GlobalVariables.Instance==null || !GlobalVariables.IsValid(variable)) return false;
            int value=GlobalVariables.Instance.GetVariable(variable,ExceptionMode.Rethrow);
            if(capture) batch.Flags.Add(variable,value);
            return batch.Flags.TryGetValue(variable,out int expected) && value==expected;
        }

        private static bool RecoveryCurrent(Batch batch,BatchLine line)
        {
            return copyHost!=null && line.Delta==1 && line.Quality==null && line.Existing==null &&
                ReferenceEquals(batch.Stash,line.Store) && RecoveryEntry(line.Entry) && StoryFlag(batch,line.Entry,false) &&
                TotalStored(batch.Stash,line.Entry.Data.ID)==0 &&
                !PartyManager.Instance.GetAllPartyItems(true).Any(item=>item?.ItemData?.ID==line.Entry.Data.ID);
        }

        private static bool InsertRecovery(Batch batch,BatchLine line)
        {
            if(!RecoveryCurrent(batch,line) || receivingCopy!=null || FreeSlots(line.Store)<1) return false;
            Item item=ItemManager.Allocate(line.Entry.Data,false);
            if(item==null) return false;
            try
            {
                item.Original=false;
                item.LootedPreviously=true;
                item.StackSize=1;
                if(item.Original || !item.LootedPreviously || item.Created || item.Destroyed || item.GetUniqueID()==Guid.Empty ||
                    item.StoredInventory!=null || !ReferenceEquals(item.ItemData,line.Entry.Data)) return false;
                receiptObserved=false;
                receivingCopy=item;
                receivingStore=line.Store;
                if(line.Store.AddItem(item,StackBehavior.DoNotAllowStacking)!=null || !receiptObserved ||
                    !StoredIn(line.Store,item) || item.StackSize!=1 || item.Original || !item.LootedPreviously ||
                    TotalStored(line.Store,line.Entry.Data.ID)!=1 || !StoryFlag(batch,line.Entry,false)) return false;
                batch.Verified++;
                return true;
            }
            finally
            {
                receivingCopy=null;
                receivingStore=null;
                receiptObserved=false;
                if(!item.Destroyed && item.StoredInventory==null && !line.Store.Contains(item)) item.Destroy();
            }
        }

        // Save-local authority is derived from native IDs. Receipts are immutable and contain no names or paths.
        private static bool CopyFile(Item item,BaseInventory store,bool save)
        {
            try
            {
                var player=GameState.PlayerCharacter;
                if(player==null || player.SessionID==Guid.Empty || !(store is StashInventory) ||
                    !ReferenceEquals(player.Inventory.StashInventory,store) || !(item is Equippable) ||
                    string.IsNullOrEmpty(ToolkitProfile.Folder) || item.GetUniqueID()==Guid.Empty || item.Original ||
                    !item.LootedPreviously || item.Created || item.StackSize!=1 || item.ItemData.IsQuestItem ||
                    !string.IsNullOrEmpty(item.OverrideDisplayName)) return false;
                string sessionId=player.SessionID.ToString("N");
                string instance=item.GetUniqueID().ToString("N");
                string dir=Path.Combine(ToolkitProfile.Folder,"ItemCopies",sessionId);
                string path=Path.Combine(dir,instance+".receipt");
                if(!save && !File.Exists(path))
                {
                    // The prologue can create a fresh live player on load. Only the exact loaded native
                    // save may offer another session. Never search other campaigns for a matching entry.
                    string name=Path.GetFileName(GameState.LoadedFileName);
                    if(string.IsNullOrEmpty(name) || !string.Equals(Path.GetExtension(name),".savegame",StringComparison.OrdinalIgnoreCase))
                        return false;
                    var metadata=SaveLoadManager.LoadSaveGameMetadata(name,Game.SaveGameMetadata.SizeStyle.DataOnly);
                    if(metadata==null || metadata.SessionID==Guid.Empty || metadata.SaveGameID==Guid.Empty ||
                        !metadata.IsSaveValidForCurrentPackage() || !string.Equals(metadata.FileName,name,StringComparison.OrdinalIgnoreCase))
                        return false;
                    sessionId=metadata.SessionID.ToString("N");
                    path=Path.Combine(ToolkitProfile.Folder,"ItemCopies",sessionId,instance+".receipt");
                }
                string text="stash-1/"+sessionId+"/"+instance+"/"+Stamp(item);
                if(text.Length>3500 || System.Text.Encoding.UTF8.GetByteCount(text)>4096) return false;
                if(!save)
                    return File.Exists(path) && new FileInfo(path).Length<=4096 &&
                        string.Equals(File.ReadAllText(path),text,StringComparison.Ordinal);
                Directory.CreateDirectory(dir);
                using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                using(var writer=new StreamWriter(file))
                {
                    writer.Write(text);
                    writer.Flush();
                    file.Flush(true);
                }
                return new FileInfo(path).Length<=4096 && string.Equals(File.ReadAllText(path),text,StringComparison.Ordinal);
            }
            catch(Exception) { return false; }
        }
    }
}
