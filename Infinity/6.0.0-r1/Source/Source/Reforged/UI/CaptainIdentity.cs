using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Game;
using Game.UI;
using Game.GameData;
using HarmonyLib;
using UnityEngine;
using UnityConsole.Reforged.Deadfire;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private sealed class AppearanceChoice
        {
            internal string Name, Path;
            internal PlayerVoiceGameData Voice;
        }
        private AppearanceChoice[] appearanceOptions;
        private bool identitySaving;
        private Texture previewSmall, previewLarge;
        private int identityRow;
        private Vector2 identityScroll;
        private void DrawPortraitPair()
        {
            if (previewLarge == null || previewSmall == null) return;
            GUI.DrawTexture(new Rect(10,deskY,76,96),previewSmall,ScaleMode.ScaleToFit);
            GUI.DrawTexture(new Rect(96,deskY,150,192),previewLarge,ScaleMode.ScaleToFit);
            deskY += 198;
        }
        private static bool VoiceReady(PlayerVoiceGameData v,CharacterStatsMutable watcher)
        {
            return v!=null && v.SpeakerReference!=null && v.SpeakerReference.Gender==watcher.Gender &&
                ScriptManager.EvaluateExpression(v.Conditionals);
        }
        // Consult the game's own collections. No path from the search box is opened.
        private static AppearanceChoice[] ReadAppearance(CharacterStatsMutable watcher)
        {
            var options=new List<AppearanceChoice>();
            foreach(var v in Records<PlayerVoiceGameData>())
                if(VoiceReady(v,watcher))options.Add(new AppearanceChoice {Name=v.GetDisplayName(watcher.Gender)+"  ·  "+v.DebugName,Voice=v});
            var type=typeof(UICharacterCustomizeManager);
            var cache=AccessTools.Field(type,"PortraitOptions");
            if(cache!=null && cache.IsStatic)
            {
                if(!(cache.GetValue(null) is List<string> existing) || existing.Count==0)
                {
                    var load=AccessTools.Method(type,"LoadPortraitCache",Type.EmptyTypes);
                    if(load!=null && load.IsStatic)load.Invoke(null,null);
                }
                if(cache.GetValue(null) is List<string> paths)
                    foreach(string path in paths.Where(p=>!string.IsNullOrEmpty(p)).Distinct(StringComparer.OrdinalIgnoreCase))
                        options.Add(new AppearanceChoice {Name=System.IO.Path.GetFileNameWithoutExtension(path),Path=path});
            }
            return options.ToArray();
        }
        private void IdentityTools()
        {
            DeskLine(L("plus.personal","Watcher only. Includes installed packs recognized by Deadfire. A separate save precedes each change. Restore it from Story."));
            DeskLine("This page changes the Watcher’s portrait pair or recording set. Companion looks, individual mutes and synthesized narration are separate.");
            if(identitySaving || !CaptainRules.Local || GameState.InCombat || GameState.Option?.TrialOfIron!=false ||
                DeadfireLegacyOptions.IsShopOpen || DeadfireTravel.IsBusy)
            {DeskLine(L("desk.local","Enter a local area first. Sea and world maps are excluded."));return;}
            var watcher=GameState.PlayerCharacter.GetComponent<CharacterStatsMutable>();
            var portrait=GameState.PlayerCharacter.GetComponent<Portrait>();
            if(watcher==null || portrait==null || watcher.Speaker==null)return;
            string old=portrait.TextureSmallPath;
            var voice=watcher.Speaker;
            DeskLine(System.IO.Path.GetFileNameWithoutExtension(old)+"   ·   "+voice.DebugName);
            Row(L("desk.refresh","Refresh targets"),()=>{appearanceOptions=ReadAppearance(watcher);pageIndex=0;});
            if(appearanceOptions==null)return;
            DeskQuery();
            var filtered=appearanceOptions.Where(a=>string.IsNullOrWhiteSpace(findText) || HasText(a.Name) ||
                a.Voice!=null && HasText(a.Voice.ID.ToString())).ToArray();
            Pager(filtered.Length);
            foreach(var a in filtered.Skip(pageIndex*8).Take(8))
            {
                string before=a.Path!=null?System.IO.Path.GetFileNameWithoutExtension(old):voice.DebugName;
                Row(a.Name,()=>
                {
                    if(!DeadfireStoryContext.TryRead(out var context,out var reason)){notice=reason;return;}
                    identityRow = rowIndex;
                    identityScroll = deskScroll;
                    string detail;
                    if (a.Path != null)
                    {
                        previewSmall = ResourceManager.LoadTextureFromPath(a.Path);
                        previewLarge = ResourceManager.LoadTextureFromPath(Portrait.GetLargePath(a.Path));
                        if (previewSmall == null || previewLarge == null)
                        { previewSmall=previewLarge=null; notice="Both portrait sizes must be installed."; return; }
                        detail = "Small and large portraits";
                    }
                    else detail = "Recording set  ·  " + a.Voice.DebugName + "  ·  " + a.Voice.ID;
                    AskDesk(before+" → "+a.Name+"\n"+detail+"\n"+L("plus.personal","Watcher only. Includes installed packs recognized by Deadfire. A separate save precedes each change. Restore it from Story."),
                        ()=>StartCoroutine(CommitIdentity(context,watcher,portrait,old,voice,a)));
                },a.Path==null?a.Voice.ID.ToString():a.Name,a.Path==null?a.Voice.SpeakerReference!=voice:old!=a.Path);
            }
        }
        private static bool IdentityMatches(DeadfireStoryContext context,CharacterStatsMutable watcher,Portrait portrait,
            string old,SpeakerGameData voice,AppearanceChoice choice)
        {
            if(!DeadfireStoryContext.TryRead(out var current,out _) || !context.Matches(current) ||
                watcher==null || portrait==null || watcher!=GameState.PlayerCharacter.GetComponent<CharacterStatsMutable>() ||
                portrait!=watcher.GetComponent<Portrait>() || watcher.Speaker!=voice || portrait.TextureSmallPath!=old ||
                DeadfireLegacyOptions.IsShopOpen)return false;
            if(choice.Path==null)return VoiceReady(choice.Voice,watcher);
            if(!ReadAppearance(watcher).Any(x=>x.Path==choice.Path))return false;
            return ResourceManager.LoadTextureFromPath(choice.Path)!=null &&
                ResourceManager.LoadTextureFromPath(Portrait.GetLargePath(choice.Path))!=null;
        }
        private IEnumerator CommitIdentity(DeadfireStoryContext context,CharacterStatsMutable watcher,Portrait portrait,
            string old,SpeakerGameData voice,AppearanceChoice choice)
        {
            notice=L("desk.changed","State changed. Refresh the preview.");
            if(identitySaving || !IdentityMatches(context,watcher,portrait,old,voice,choice))yield break;
            identitySaving=true;
            try
            {
                DeadfireTravelCheckpoint backup=null;
                string problem=null;
                yield return DeadfireTravel.CreateCheckpoint("Before Watcher customization",(saved,error)=>{backup=saved;problem=error;});
                if(problem!=null){notice=problem;yield break;}
                if(!context.Matches(backup))yield break;
                storyCheckpoint=backup;
                if(!IdentityMatches(context,watcher,portrait,old,voice,choice))yield break;
                try
                {
                    if(choice.Path!=null)portrait.SetTextures(choice.Path);
                    else watcher.SetSpeaker(choice.Voice.SpeakerReference);
                    if(choice.Path!=null?portrait.TextureSmallPath!=choice.Path:watcher.Speaker!=choice.Voice.SpeakerReference)
                        throw new InvalidOperationException();
                    notice="✓  "+choice.Name;
                }
                catch
                {
                    notice=L("desk.error","Stopped. Check the current state before retrying.");
                    if(choice.Path!=null && !string.IsNullOrEmpty(old))portrait.SetTextures(old);
                    else if(choice.Path==null && voice!=null)watcher.SetSpeaker(voice);
                }
            }
            finally {identitySaving=false;}
        }
    }
}
