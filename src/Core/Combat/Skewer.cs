using System;

namespace Dungeon.Core.Combat;

/// <summary>
/// Skewer's geometry (W 7.6 "Skewer's line"; synth SK-2): the square behind the primary target, and who may stand in it.
/// Pure; nothing here draws or reads the map.
/// </summary>
internal static class Skewer
{
    /// <summary>
    /// The first square the line from <paramref name="from"/> through <paramref name="target"/> enters after leaving the
    /// target's square; exactly through a corner, the diagonal square (W 7.6). Integers only: the line leaves the target's
    /// square through the face on the longer axis, or through the corner when the two offsets are equal.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="from"/> equals <paramref name="target"/>: there is no line.</exception>
    internal static GridPos NextSquare(GridPos from, GridPos target)
    {
        if (from == target)
        {
            throw new ArgumentException("Skewer's line needs two distinct squares.", nameof(target));
        }

        var dx = checked(target.X - from.X);
        var dy = checked(target.Y - from.Y);
        var ax = checked(Math.Abs(dx));
        var ay = checked(Math.Abs(dy));
        return new GridPos(
            checked(target.X + (ax >= ay ? Math.Sign(dx) : 0)),
            checked(target.Y + (ay >= ax ? Math.Sign(dy) : 0)));
    }

    /// <summary>
    /// Whether <paramref name="unit"/> may be Skewer's second target on the roster alone: true with no fight, else only if
    /// the unit is in <see cref="CombatState.Order"/> (W 7.6). Ends at <see cref="BossGroupGuarded"/>.
    /// </summary>
    internal static bool SecondaryEligible(GameState s, UnitId unit) =>
        (s.Combat is null || s.Combat.Order.Contains(unit)) && !BossGroupGuarded(s, unit);

    /// <summary>The seam for M1-35's boss-group guard: nothing is guarded until then.</summary>
    private static bool BossGroupGuarded(GameState s, UnitId unit) => false;
}
