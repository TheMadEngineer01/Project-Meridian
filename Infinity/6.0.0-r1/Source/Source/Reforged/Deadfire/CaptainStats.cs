using System;
using Game;
namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class DeadfireCharacter
    {
        internal static string Explain(Guid id,Field field)
        {
            if(!TryGetCharacter(id,field,out var stats,out var error))return error;
            var breakdown=new StatBreakdown((IDisplayName)null);
            if(field.Attribute.HasValue)stats.CalculateAttribute(field.Attribute.Value,breakdown);
            else if(field.Skill!=null)stats.CalculateSkill(field.Skill,breakdown);
            return breakdown.GetString(field.Name,true);
        }
    }
}
