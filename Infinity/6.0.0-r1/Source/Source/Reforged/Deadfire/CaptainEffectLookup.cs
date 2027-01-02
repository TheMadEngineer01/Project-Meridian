using System;
using System.Collections.Generic;
using Game;

namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class DeadfireCharacter
    {
        internal static IEnumerable<StatusEffectInstance> ActiveForSearch(Guid id, Field inspector)
        {
            if (inspector?.Name != "Inspect effects" || !TryGetCharacter(id, inspector, out var stats, out _)) yield break;
            foreach (var effect in stats.StatusEffectManager.StatusEffects)
                if (effect != null && effect.IsApplied && !effect.IsExpired && effect.GameData != null &&
                    effect.GameData.ID != Guid.Empty && effect.GetUniqueID() != Guid.Empty)
                    yield return effect;
        }
    }
}
