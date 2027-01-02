using System;
using System.Globalization;
using System.Text;

namespace InfinityToolkit
{
    internal static class CaptainReadPolicy
    {
        internal static string Branch(Guid id,string file)
        {
            if (id==Guid.Empty) return "";
            string name=System.IO.Path.GetFileName(file ?? "").ToUpperInvariant();
            using (var h=System.Security.Cryptography.SHA256.Create())
                return id.ToString("N")+"-"+BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(name)),0,12).Replace("-","");
        }
        internal static string Route(int n)
        {
            switch (n)
            {
                case 0: return "Undecided";
                case 1: return "Dispersal";
                case 2: return "Restoration";
                case 3: return "Tempering";
                default: return "Unknown";
            }
        }
        internal static string Fold(string text)
        {
            if (String.IsNullOrEmpty(text)) return "";
            var result=new StringBuilder(text.Length);
            try
            {
                foreach(char c in text.Normalize(NormalizationForm.FormD))
                    if (CharUnicodeInfo.GetUnicodeCategory(c)!=UnicodeCategory.NonSpacingMark)
                        result.Append(c=='’' ? '\'' : Char.ToUpperInvariant(c));
            }
            catch (ArgumentException) { return text.ToUpperInvariant(); }
            return result.ToString();
        }
        internal static bool Exact(string[] item,string id,string name,string identity)
        {
            if (item==null || item.Length!=5 || item[0]!="Meridian" || item[1]!=id ||
                !(item[2]==name || (id=="MER-002" && item[2]=="Defiant Apparel" && name=="Defiant Apparel (Tricorn Hat)") ||
                  (id=="MER-009" && item[2]=="Obsidian Colors" && name=="Obsidian Colors (Black Flag)"))) return false;
            var parts=identity.Split('·');
            if (parts.Length<2 || String.IsNullOrWhiteSpace(parts[0])) return false;
            string key=parts[1].Trim();
            if (!Guid.TryParseExact(key,"D",out var uid) || uid==Guid.Empty)
            {
                if (key.StartsWith("PathID ",StringComparison.Ordinal))
                {
                    if (parts.Length<3 || !Int64.TryParse(key.Substring(7),NumberStyles.AllowLeadingSign,
                        CultureInfo.InvariantCulture,out var pathId) || pathId==0) return false;
                    key+=" "+parts[2].Trim();
                }
                else if (!key.StartsWith("gui/portraits/player/",StringComparison.Ordinal) ||
                         !key.EndsWith("/"+parts[0].Trim()+"_{convo,lg,sm,si}.png",StringComparison.Ordinal)) return false;
            }
            string prefix=id+" "+item[2]+" ";
            return item[4].StartsWith(prefix,StringComparison.Ordinal) &&
                item[4].IndexOf(" "+parts[0].Trim()+" "+key+" ",StringComparison.Ordinal)>=0;
        }
        internal static readonly string[] Kinds={"All types","Ship upgrades","Pets","Equipment","Cosmetic references","Merchant offers","Other"};
        internal static bool Kind(int n,string text,string recorded)
        {
            if (n==0) return true;
            bool ship=text.Contains("ShipUpgradeGameData") || text.Contains(" SHP_UP_");
            bool pet=text.Contains(" ITEM_PET_") || text.Contains(" / Pets ");
            bool gear=!pet && !ship && (text.Contains("EquippableGameData") || text.Contains("WeaponGameData") || text.Contains("ArmorGameData"));
            bool cosmetic=text.Contains("Cosmetic") || text.Contains("Portrait") || text.Contains(" SHP_UP_Flag_") || text.Contains(" SHP_UP_Sails_");
            bool offer=recorded=="Merchant offer" || text.Contains("Vendor link.");
            return n==1 ? ship : n==2 ? pet : n==3 ? gear : n==4 ? cosmetic : n==5 ? offer :
                !ship && !pet && !gear && !cosmetic && !offer;
        }
        internal static string RouteInfo(string id,string group,string kind)
        {
            bool recover=id=="MER-002" || id=="MER-003" || id=="MER-008";
            string add=group==null ? "No local addition" : "Optional stash addition · "+group;
            string description=add+"   /   "+(recover ? "Recovery requires a fresh qualifying inspection." : "No recovery.");
            if (id=="MER-009") description+=" Obsidian Colors arrives unequipped. Open ship management and select the flag slot to equip it.";
            if (kind=="Merchant offer") description+=" Vendor evidence only. Inspect your inventory separately.";
            return description;
        }
    }
}
