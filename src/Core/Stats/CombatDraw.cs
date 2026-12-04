using System;
using Dungeon.Core.Effects;

namespace Dungeon.Core.Stats;

/// <summary>
/// The one place a contest's d20 is drawn on <c>Rng.Combat</c> (M1-14a plan call 3). Out of combat no contest draws:
/// RR11 6.3 holds as an invariant, so a draw with no fight on is a bug and throws. Damage dice are not drawn here; ticks
/// deal damage out of combat.
/// </summary>
internal static class CombatDraw
{
    /// <summary>
    /// One d20 in <paramref name="mode"/> on <paramref name="s"/>'s combat stream, and the state with the stream moved on
    /// (nothing else changes). Throws <see cref="InvalidOperationException"/> when <see cref="GameState.Combat"/> is null.
    /// </summary>
    internal static (D20Roll Roll, GameState Next) D20(GameState s, RollMode mode)
    {
        ArgumentNullException.ThrowIfNull(s);
        if (s.Combat is null)
        {
            throw new InvalidOperationException("A contest draws on the combat stream only in a fight (RR11 6.3); no fight is on.");
        }

        var (roll, stream) = Dice.D20(s.Rng.Combat, mode);
        return (roll, s with { Rng = s.Rng with { Combat = stream } });
    }
}
