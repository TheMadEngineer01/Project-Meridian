using System;
using System.Linq;
using UnityConsole.Reforged.Deadfire;
namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private void DeskOutfits()
        {
            if(!CharacterReady || snapshot==null){DeskLine(L("catalogue.session","Load a playable party first."));return;}
            var actor=snapshot.Members.FirstOrDefault(m=>m.CharacterId==inspectMember);
            if(actor==null)
            {
                foreach(var person in snapshot.Members)
                {
                    if(!person.CharacterId.HasValue || person.IsDead) continue;
                    Guid id=person.CharacterId.Value;
                    Row(person.Name+"   ·   "+id,()=>{inspectMember=id;rowIndex=0;deskScroll=UnityEngine.Vector2.zero;});
                }
                return;
            }
            Row("‹  "+actor.Name,()=>ShowDesk(Desk.Outfits));
            Row("Character breakdown  ·  " + actor.Name, () => ShowDesk(Desk.Breakdown));
            DeskLine(L("gear.guide","Give the outfit a name. Export writes a new file in ReforgedProfiles. Import by name to compare gear, weapon sets and quick slots. Place the exact original items in the stash first."));
            DeskQuery();
            var valid=ToolkitProfile.ValidName(findText);
            Row(L("gear.export","Save and export outfit"),()=>notice=CaptainLoadout.Export(inspectMember,findText),null,valid);
            Row(L("gear.import","Import and compare"),()=>
            {
                var plan=CaptainLoadout.Compare(inspectMember,findText,out string detail);
                if(plan==null) {notice=detail;return;}
                AskDesk(actor.Name+"   ·   "+findText+"\n"+detail+"\n"+L("gear.recover","A recovery save will be created before any equipment moves."),()=>
                {
                    notice=L("gear.saving","Saving a checkpoint…");
                    StartCoroutine(CaptainLoadout.Restore(plan,text=>notice=text));
                });
            },null,valid);
        }
    }
}
