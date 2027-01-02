using System;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace InfinityToolkit
{
    // NGUI and the embedded TextMeshPro versions differ between the three Obsidian
    // games. Only inspect a requested, displayed control. Never run choice conditions.
    internal static class VisibleReader
    {
        static Type GameType(string name) { return Type.GetType(name+", Assembly-CSharp",false); }
        static readonly Type camera=GameType("UICamera"), input=GameType("UIInput"),
            label=GameType("UILabel"), tmp=GameType("TMPro.TextMeshPro"), tools=GameType("NGUITools");
        static object Get(Type type,object target,string name)
        {
            if (type==null) return null;
            BindingFlags flags=BindingFlags.Public | BindingFlags.FlattenHierarchy |
                (target==null ? BindingFlags.Static : BindingFlags.Instance);
            FieldInfo field=type.GetField(name,flags);
            if (field!=null) return field.GetValue(target);
            PropertyInfo property=type.GetProperty(name,flags);
            return property==null ? null : property.GetValue(target,null);
        }
        static bool Editable(GameObject obj)
        {
            if (input==null) return true;
            for (Transform t=obj.transform;t!=null;t=t.parent)
                if (t.gameObject.GetComponent(input)!=null) return true;
            return false;
        }
        static string Group(GameObject root)
        {
            if (root==null || !root.activeInHierarchy || Editable(root)) return "";
            var result=new StringBuilder();
            foreach (Type type in new Type[]{label,tmp})
            {
                if (type==null) continue;
                Component[] items=root.GetComponentsInChildren(type);
                if (items.Length>24) return "";
                foreach (Component item in items)
                {
                    Behaviour b=item as Behaviour;
                    if (b==null || !b.enabled || !b.gameObject.activeInHierarchy || Editable(b.gameObject)) continue;
                    object opacity=Get(type,item,"alpha");
                    if (!(opacity is float) || !((float)opacity>0f)) continue;
                    if (type==label)
                    {
                        if (!true.Equals(Get(type,item,"isVisible"))) continue;
                    }
                    else
                    {
                        object alpha=Get(type,item,"alphaWithPanel");
                        if (alpha is float && !((float)alpha>0f)) continue;
                        object renderer=Get(type,item,"renderer");
                        if (renderer==null || !true.Equals(Get(renderer.GetType(),renderer,"isVisible"))) continue;
                    }
                    string text=Get(type,item,type==label ? "processedText" : "text") as string;
                    if (String.IsNullOrEmpty(text) || text.Length>16384) continue;
                    MethodInfo strip=tools==null ? null : tools.GetMethod("StripSymbols",new Type[]{typeof(string)});
                    if (strip!=null && type==label) text=strip.Invoke(null,new object[]{text}) as string;
                    if (String.IsNullOrEmpty(text)) continue;
                    text=System.Text.RegularExpressions.Regex.Replace(text,@"</?[a-zA-Z][^<>]{0,128}>","").Trim();
                    if (text.Length==0) continue;
                    if (result.Length>0) result.Append(' ');
                    result.Append(text,0,Math.Min(4096-result.Length,text.Length));
                    if (result.Length>=4096) return result.ToString();
                }
            }
            return result.ToString();
        }
        internal static string Highlight(Game.UI.UIConversationBox box)
        {
            var nav=GameType("GripDigital.Poe2.UI.ConversationResponseNavigation");
            var state=GameType("GripDigital.Poe2.UI.Navigation")?.GetField("_highlighted",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public);
            var hovered=Get(camera,null,"hoveredObject") as GameObject;
            var selected=Get(camera,null,"selectedObject") as GameObject;
            Game.UI.UIConversationResponse chosen=null;
            foreach(var row in box.GetComponentsInChildren<Game.UI.UIConversationResponse>())
            {
                if (!row || !row.isActiveAndEnabled) continue;
                var pad=nav==null ? null : row.GetComponentInChildren(nav) as Behaviour;
                bool active=pad!=null && pad.isActiveAndEnabled && true.Equals(state?.GetValue(pad));
                if (!active && !(hovered && hovered.transform.IsChildOf(row.transform)) &&
                    !(selected && selected.transform.IsChildOf(row.transform))) continue;
                if (chosen!=null) return "";
                chosen=row;
            }
            return chosen==null ? "" : Group(chosen.gameObject);
        }
        internal static bool Typing()
        {
            try { return true.Equals(Get(camera,null,"inputHasFocus")); }
            catch (Exception) { return true; }
        }
        internal static string Current(string project,bool replies)
        {
            try
            {
                if (camera==null || Typing()) return "";
                if (!replies)
                {
                    var target=Get(camera,null,"hoveredObject") as GameObject;
                    if (target==null) target=Get(camera,null,"selectedObject") as GameObject;
                    return Group(target);
                }
                return "";
            }
            catch (Exception) { /* Unsupported UI surfaces stay silent. */ }
            return "";
        }
    }
}
