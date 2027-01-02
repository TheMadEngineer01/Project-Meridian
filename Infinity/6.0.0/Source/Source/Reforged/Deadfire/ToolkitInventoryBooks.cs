using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Game;
using Game.GameData;
using HarmonyLib;
using static UnityConsole.Reforged.UI.OverlayLocalization;

namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class DeadfireEnchantments
    {
        private static readonly MethodInfo MarkBook = AccessTools.DeclaredMethod(typeof(Grimoire),
            "SetSpellLevelModified",new[]{typeof(int)});
        private static readonly PropertyInfo SavedSpells = AccessTools.Property(typeof(Grimoire),"SpellsFlat");
        private static readonly MethodInfo BookLoad = AccessTools.DeclaredMethod(typeof(Grimoire),"PostLoad",Type.EmptyTypes);
        private static Harmony bookHost;
        private static bool bookAttempted;

        internal static bool BookReady => bookHost!=null;

        internal static void EnsureBookGuard()
        {
            if(bookAttempted || string.IsNullOrEmpty(ToolkitProfile.Folder)) return;
            bookAttempted=true;
            try
            {
                if(MarkBook==null || BookLoad==null || SavedSpells==null || GrimoireSpellLevels==null ||
                    SavedSpells.PropertyType!=typeof(List<GenericAbilityGameData>)) return;
                var h=new Harmony("unityconsole.reforged.books");
                h.Patch(BookLoad,null,new HarmonyMethod(typeof(DeadfireEnchantments),nameof(RestoreBookTail)));
                bookHost=h;
            }
            catch(Exception ex) { UnityEngine.Debug.LogWarning("Reforged extra spell slots unavailable "+ex.GetType().Name); }
        }

        internal static void StopBookGuard()
        {
            try { if(bookHost!=null) bookHost.Unpatch(BookLoad,HarmonyPatchType.All,bookHost.Id); }
            catch(Exception ex) { UnityEngine.Debug.LogWarning("Reforged spell slots teardown "+ex.GetType().Name); }
            bookHost=null;
            bookAttempted=false;
        }

        // A receipt can never grant a spell. The native save must itself contain the same spell in that exact book.
        private static bool BookReceipt(Equippable item,GenericAbilityGameData spell,bool write)
        {
            try
            {
                if(item==null || item.GetUniqueID()==Guid.Empty || item.ItemData==null || item.ItemData.ID==Guid.Empty ||
                    Onyx.DataObject.IsNullOrEmpty(spell) || spell.ID==Guid.Empty || string.IsNullOrEmpty(ToolkitProfile.Folder)) return false;
                string code=item.GetUniqueID().ToString("N");
                string dir=Path.Combine(ToolkitProfile.Folder,"BookSlots",code);
                string path=Path.Combine(dir,spell.ID.ToString("N")+".receipt");
                string expected="spell-1/"+code+"/"+item.ItemData.ID+"/"+spell.AbilityLevel+"/"+spell.ID;
                if(File.Exists(path)) return new FileInfo(path).Length<256 &&
                    string.Equals(File.ReadAllText(path),expected,StringComparison.Ordinal);
                if(!write) return false;
                Directory.CreateDirectory(dir);
                using(var writer=new StreamWriter(new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)))
                    writer.Write(expected);
                return true;
            }
            catch(Exception) { return false; }
        }

        private static bool ExtraSpell(GenericAbilityGameData spell,int level) =>
            !Onyx.DataObject.IsNullOrEmpty(spell) && spell.AbilityLevel==level && spell.IsSpellUsageType &&
            !Onyx.DataObject.IsNullOrEmpty(spell.AbilityClass) && spell.AbilityClass.UsesGrimoires && spell.DisplayName>0;

        private static void RestoreBookTail(Grimoire __instance)
        {
            try
            {
                if(__instance==null || __instance.AttachedItem==null || __instance.IsCasting ||
                    !(GrimoireSpellLevels.GetValue(__instance) is List<GenericAbilityGameData>[] levels) ||
                    !(SavedSpells.GetValue(__instance,null) is List<GenericAbilityGameData> flat)) return;
                int cap=GlobalGameSettingsGameData.Instance.GrimoireMaxSpellsPerLevel;
                if(cap<1 || cap>16 || flat.Count==0 || flat.Count>(cap+2)*levels.Length) return;
                foreach(var group in flat.Where(s=>!Onyx.DataObject.IsNullOrEmpty(s)).GroupBy(s=>s.AbilityLevel))
                {
                    int level=group.Key;
                    if(level<1 || level>levels.Length) continue;
                    var row=levels[level-1];
                    var saved=group.ToArray();
                    if(row==null || row.Count!=cap || saved.Length<=cap || saved.Length>cap+2 ||
                        !row.SequenceEqual(saved.Take(cap)) || saved.Select(s=>s.ID).Distinct().Count()!=saved.Length ||
                        saved.Skip(cap).Any(s=>!ExtraSpell(s,level) || !BookReceipt(__instance.AttachedItem,s,false))) continue;
                    row.AddRange(saved.Skip(cap));
                }
            }
            catch(Exception ex) { UnityEngine.Debug.LogWarning("Reforged could not recover extra spells "+ex.GetType().Name); }
        }

        private static bool BookStored(Target t) => t.Item.EquippedOwner==null && t.Item.OwnerEquipment==null &&
            t.Item.Location==Item.ItemLocation.Stored && t.Item.StoredInventory!=null && !t.Item.Created &&
            t.Item.Grimoire!=null && !t.Item.Grimoire.IsCasting && ReferenceEquals(t.Item.Grimoire.AttachedItem,t.Item);

        private static bool PreviewExtension(DeadfireStoryContext context,Target target,int level,Guid spellId,bool trim,
            out InspectionChange preview,out string error)
        {
            preview=null;
            Grimoire book=target.Item.Grimoire;
            int cap=GlobalGameSettingsGameData.Instance.GrimoireMaxSpellsPerLevel;
            if(!BookReady || !BookStored(target) || !SupportsGrimoireLevel(book,level) || cap<1 || cap>16)
                return Refuse(Text("plus.book.store","Unequip the book first. Extra slots require a working reload guard."),out error);
            var row=((List<GenericAbilityGameData>[])GrimoireSpellLevels.GetValue(book))[level-1];
            var before=row.ToArray();
            if(before.Length<(trim ? cap+1 : cap) || before.Length>(trim ? cap+2 : cap+1) ||
                before.Any(s=>Onyx.DataObject.IsNullOrEmpty(s) || s.AbilityLevel!=level) ||
                before.Select(s=>s.ID).Distinct().Count()!=before.Length ||
                before.Skip(cap).Any(s=>!BookReceipt(target.Item,s,false)))
                return Refuse(Text("plus.book.full","Fill native slots first. Only two extra spells per level are supported."),out error);
            var spell=trim ? null : SpellChoices(level).FirstOrDefault(s=>s.ID==spellId);
            if(!trim && (!ExtraSpell(spell,level) || before.Any(s=>s.ID==spellId)))
                return Refuse(Text("gear.malformed","The spell level contains duplicate, missing or mismatched spells."),out error);
            var after=trim ? before.Take(cap).ToArray() : before.Concat(new[]{spell}).ToArray();
            bool Current() => SameInspectionTarget(target) && BookReady && BookStored(target) &&
                ReferenceEquals(book,target.Item.Grimoire) && GlobalGameSettingsGameData.Instance.GrimoireMaxSpellsPerLevel==cap &&
                SupportsGrimoireLevel(book,level) && ReferenceEquals(row,((List<GenericAbilityGameData>[])GrimoireSpellLevels.GetValue(book))[level-1]) &&
                row.SequenceEqual(before);
            var change=trim ? string.Join(", ",before.Skip(cap).Select(s=>"−"+s.GetDisplayName()).ToArray()) : "+"+spell.GetDisplayName();
            string label=Text("gear.level","Spell level {0} · {1} → {2} / {3} slots",level,before.Length,after.Length,cap+2);
            preview=new InspectionChange(context,target.Name+" · "+label+"\n"+change+"\n"+BookWarning(),label,Current,()=>
            {
                if(!Current()) return false;
                if(trim)
                {
                    foreach(var old in before.Skip(cap).Reverse()) if(!book.RemoveSpell(old,true)) return false;
                }
                else
                {
                    if(!BookReceipt(target.Item,spell,true)) return false;
                    MarkBook.Invoke(book,new object[]{level-1});
                    row.Add(spell);
                }
                return SameInspectionTarget(target) && row.SequenceEqual(after) && NativeSpells(book,level).SequenceEqual(after);
            });
            error=null;
            return true;
        }

        internal static string BookWarning() => Text("plus.book.warning",
            "Keep this mod and the BookSlots folder. Loading without them can drop extra spells. Trim each extended level before uninstalling.");
    }
}
