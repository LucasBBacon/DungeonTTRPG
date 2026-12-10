using System;
using Dungeon.Core.Effects;

namespace Dungeon.Core.Combat;

/// <summary>
/// Skewer's geometry (W 7.6 "Skewer's line"; synth SK-2): the square behind the primary target, who may stand in it, and
/// the unit the line reaches (<see cref="SecondOf"/>). Nothing here draws.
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
    /// Skewer's second target (W 7.6; M1-16c-1 Task 6): the unit on <see cref="NextSquare"/> from
    /// <paramref name="user"/>'s square through <paramref name="anchor"/> (the primary's square after W 7.5 step 10, or the
    /// square it died on), or null when the line stops there. It stops, in this order, on a square that is off the map or
    /// a wall, one the user cannot see (<see cref="Sight.CanSee"/>), an empty one, one held by a unit of the user's
    /// faction (an ally), one held by a unit holding <c>cond.hidden</c> (lead's call: it counts as unseen, so the line
    /// leaks nothing; the test <c>Resolution</c>'s Search uses), or one held by a unit that is not
    /// <see cref="SecondaryEligible"/>. The preview and resolution both read it, on the paid state and after the landing.
    /// </summary>
    internal static UnitId? SecondOf(RulesContext rules, GameState s, UnitId user, GridPos anchor)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        var wielder = s.FindUnit(user) ?? throw new ArgumentException($"Unit {user.Value} is not on the map.", nameof(user));
        var next = NextSquare(wielder.Pos, anchor);
        if (!s.Map.IsWalkable(next) || !Sight.CanSee(s.Map, wielder.Pos, next) || s.UnitAt(next) is not { } second
            || second.Faction == wielder.Faction || Conditions.Conditions.HoldsHidden(s, second.Id)
            || !SecondaryEligible(s, second.Id))
        {
            return null;
        }

        return second.Id;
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
