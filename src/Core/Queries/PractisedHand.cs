using System;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Effects;

namespace Dungeon.Core;

public static partial class Queries
{
    /// <summary>
    /// Whether <paramref name="unit"/> holds Practised Hand and has its use of this round left (M1-21e; VG 8.1), in a fight or out of
    /// one. It does not say that a hit could use it: that depends on the weapon, its verb's Empower line and the target. False for a
    /// unit that is not in the state.
    /// </summary>
    public static bool PractisedHandReady(RulesContext rules, GameState s, UnitId unit)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        return PractisedHand.Ready(rules, s, unit);
    }
}
