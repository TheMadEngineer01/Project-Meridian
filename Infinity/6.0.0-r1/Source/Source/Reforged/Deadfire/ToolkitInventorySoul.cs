using System;
using System.Linq;
using System.Reflection;
using Game;
using Game.GameData;
using static UnityConsole.Reforged.UI.OverlayLocalization;

namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class DeadfireEnchantments
    {
        private const BindingFlags SoulMethods=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
        private static readonly FieldInfo PendingUnlock=typeof(Soulbind).GetField("m_UnlockNextWhenAllowed",SoulMethods);
        private static readonly MethodInfo SetStage=typeof(Soulbind).GetMethod("SetUnlockLevel",SoulMethods,null,new[]{typeof(int)},null);
        private static readonly MethodInfo ResetStage=typeof(Soulbind).GetMethod("ResetUnlockProgress",SoulMethods,null,Type.EmptyTypes,null);
        private static readonly MethodInfo StageAction=typeof(Soulbind).GetMethod("set_LastUnlockStageIndex",SoulMethods,null,new[]{typeof(int)},null);
        private static readonly Guid[] KnownScriptedGear={
            new Guid("5894e353-1ade-4ce2-8ffd-84b8f68af52a"),new Guid("cb83a6b3-92bb-4b62-8255-59e4e4e20081"),
            new Guid("9c3d9ec9-c6e2-415f-ae7f-8070eb30e622"),new Guid("109b558f-c157-44e4-93eb-0b76a3b8cd2d")
        };

        private static bool StoredBond(Target target,Soulbind soul)
        {
            var item=target.Item;
            return soul!=null && ReferenceEquals(item.Soulbind,soul) && ReferenceEquals(soul.Equippable,item) &&
                soul.GameData!=null && soul.IsBound && soul.BoundCharacter!=null &&
                PartyManager.IsControllablePartyMember(soul.BoundCharacter) && item.StackSize==1 && item.StoredInventory!=null &&
                item.Location==Item.ItemLocation.Stored && item.OwnerEquipment==null && item.EquippedOwner==null &&
                PendingUnlock?.GetValue(soul) is int wait && wait<0;
        }

        private static bool CanSkipStory(Target target,Soulbind soul) => StoredBond(target,soul) &&
            KnownScriptedGear.Contains(target.Item.ItemData.ID) && SetStage!=null && ResetStage!=null && StageAction!=null;

        // DoUnlockNext runs arbitrary world and conversation scripts. Replicate only its item-local
        // progression using the same level, progress and modifier APIs on a stored, identified item.
        private static bool ApplyGearStage(Target target,Soulbind soul,SoulbindStage stage,int index)
        {
            if(!CanSkipStory(target,soul) || !ReferenceEquals(stage,soul.GameData.UnlockStages[index]) ||
                (int)NextSoulbindStage.GetValue(soul)!=index || soul.AreUnlocksComplete) return false;
            StageAction.Invoke(soul,new object[]{0});
            SetStage.Invoke(soul,new object[]{index});
            ResetStage.Invoke(soul,null);
            foreach(var old in stage.ItemModsToRemove) if(!target.Item.DestroyFirstMod(old)) return false;
            foreach(var next in stage.ItemModsToAdd) if(!target.Item.AttachItemMod(next)) return false;
            return StoredBond(target,soul);
        }

        private static bool PreviewUnbind(DeadfireStoryContext context,Target target,out InspectionChange preview,out string error)
        {
            preview=null;
            var item=target.Item;
            var soul=item.Soulbind;
            bool Allowed() => StoredBond(target,soul) && !soul.GameData.ProhibitUnbind &&
                item.ItemData is EquippableGameData && item.ItemData.GetComponent<DataScriptEventComponent>()?.Scripts?
                    .Any(e=>e.Event==DataScriptEvent.OnItemUnbind)!=true;
            if(!Allowed()) return Refuse(Text("plus.unbind.guard",
                "Store the bound item and keep its bearer active. Native restrictions and scripted unbinding are respected."),out error);
            var before=ModIds(item);
            var owner=soul.BoundCharacter;
            var level=soul.GetUnlockLevel();
            var defaults=TemplateModifiers((EquippableGameData)item.ItemData).ToArray();
            if(defaults.Any(Onyx.DataObject.IsNullOrEmpty)) return Refuse(Text("gear.malformed.mods","Missing item modifiers."),out error);
            var expected=defaults.Select(m=>m.ID).OrderBy(id=>id).ToArray();
            bool Current() => SameInspectionTarget(target) && Allowed() && ReferenceEquals(soul.BoundCharacter,owner) &&
                level==soul.GetUnlockLevel() && ModIds(item).SequenceEqual(before);
            string label=Text("plus.unbind","Unbind and reset");
            string note=Text("plus.unbind.warn","{0} · {1}. Unbinding removes progress and restores starting modifiers. Story changes remain.",
                target.Name,soul.GetBoundCharacterName());
            preview=new InspectionChange(context,note+"\n"+string.Join(", ",Mods(item).Select(m=>m.ItemModData.GetDisplayName()).ToArray()),
                label,Current,()=>
                {
                    if(!Current()) return false;
                    soul.Unbind();
                    return SameInspectionTarget(target) && ReferenceEquals(item.Soulbind,soul) && !soul.IsBound &&
                        soul.GetUnlockLevel()==-1 && ModIds(item).OrderBy(id=>id).SequenceEqual(expected);
                });
            error=null;
            return true;
        }
    }
}
