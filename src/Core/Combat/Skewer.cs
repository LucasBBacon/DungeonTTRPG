using System;
using System.Collections.Generic;
using Dungeon.Core.Effects;

namespace Dungeon.Core.Combat;

/// <summary>
/// Skewer's geometry (W 7.6 "Skewer's line"; synth SK-2): the square behind the primary target, the squares of the line
/// beyond it (<see cref="Line"/>, M1-16e-2), who may stand in them, and the unit the line reaches (<see cref="SecondOf"/>).
/// Nothing here draws.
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
    /// The squares the line from the centre of <paramref name="from"/> through the centre of <paramref name="target"/>
    /// enters after leaving the target's square, in order and without end (M1-16e-2 lead's call 12; W 7.6 :944-956). With
    /// <c>ax = |dx|</c>, <c>ay = |dy|</c> and <c>mx</c>, <c>my</c> the columns and rows already advanced from
    /// <paramref name="from"/>, the next step is along x when <c>(2·mx + 1)·ay &lt; (2·my + 1)·ax</c>, along y when greater,
    /// and diagonal when equal (exactly through a corner). Integers only, every product checked. The first square is
    /// <see cref="NextSquare"/>. The caller stops the walk; past the map edge a square is simply not walkable.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// <paramref name="from"/> equals <paramref name="target"/>: there is no line. Thrown on the call, before any square is
    /// asked for.
    /// </exception>
    internal static IEnumerable<GridPos> Line(GridPos from, GridPos target)
    {
        if (from == target)
        {
            throw new ArgumentException("Skewer's line needs two distinct squares.", nameof(target));
        }

        return Walk(from, target);
    }

    // Line's lazy walk, from the target's square onward; the arguments are already checked distinct.
    private static IEnumerable<GridPos> Walk(GridPos from, GridPos target)
    {
        int dx = checked(target.X - from.X);
        int dy = checked(target.Y - from.Y);
        long ax = Math.Abs((long)dx);
        long ay = Math.Abs((long)dy);
        int sx = Math.Sign(dx);
        int sy = Math.Sign(dy);
        long mx = ax;
        long my = ay;
        int x = target.X;
        int y = target.Y;
        while (true)
        {
            long alongX = checked(checked((2 * mx) + 1) * ay);
            long alongY = checked(checked((2 * my) + 1) * ax);
            if (alongX <= alongY)
            {
                mx = checked(mx + 1);
                x = checked(x + sx);
            }

            if (alongX >= alongY)
            {
                my = checked(my + 1);
                y = checked(y + sy);
            }

            yield return new GridPos(x, y);
        }
    }

    /// <summary>
    /// Skewer's second target (W 7.6; M1-16c-1 Task 6): the first unit on <see cref="Line"/> from <paramref name="user"/>'s
    /// square through <paramref name="anchor"/> (the primary's square after W 7.5 step 10, or the square it died on), or
    /// null when the line stops first. Walking the line, it stops, in this order, on a square that is off the map or a
    /// wall, one the user cannot see (<see cref="Sight.CanSee"/>), an empty one, one held by a unit of the user's faction
    /// (an ally), one held by a unit holding <c>cond.hidden</c> (lead's call: it counts as unseen, so the line leaks
    /// nothing; the test <c>Resolution</c>'s Search uses), or one held by a unit that is not
    /// <see cref="SecondaryEligible"/>. Long Skewer (M1-16e-2 lead's call 12; W 18.4): while
    /// <paramref name="allySkips"/> is above 0, an ally's square (walkable and seen, as every square must be) is passed
    /// over instead, one skip each, and the walk goes on to the next square of the line; the skipped ally takes nothing.
    /// With 0 skips only the first square is read, as before. The preview reads it on the paid state, with
    /// <c>WeaponAttack.SkewerAllySkipsFor</c> of the plan's item and verb; resolution after the landing, with
    /// <c>WeaponAttack.SkewerAllySkips</c> of the plan, which counts Skewer's Empower line too (M1-20e).
    /// </summary>
    internal static UnitId? SecondOf(RulesContext rules, GameState s, UnitId user, GridPos anchor, int allySkips)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        var wielder = s.FindUnit(user) ?? throw new ArgumentException($"Unit {user.Value} is not on the map.", nameof(user));
        int skips = allySkips;
        foreach (var square in Line(wielder.Pos, anchor))
        {
            if (!s.Map.IsWalkable(square) || !Sight.CanSee(s.Map, wielder.Pos, square) || s.UnitAt(square) is not { } unit)
            {
                return null;
            }

            if (unit.Faction == wielder.Faction)
            {
                if (skips <= 0)
                {
                    return null;
                }

                skips = checked(skips - 1);
                continue;
            }

            return Conditions.Conditions.HoldsHidden(s, unit.Id) || !SecondaryEligible(s, unit.Id) ? null : unit.Id;
        }

        return null;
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
