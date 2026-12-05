using System;
using System.Collections.Immutable;

namespace Dungeon.Core.Items;

/// <summary>
/// The holder-death drop (M1-15b plan call 7; owner rulings 3 and 8; ENM 15.6, "Loot is never destroyed"): where a dying
/// unit's items land, and the drop itself, which <c>Combat.Harm.Deal</c> runs between a non-hero's
/// <see cref="UnitDied"/> and its removal. Nothing here draws from a stream (ITEMS 18.4).
/// </summary>
public static class Drops
{
    /// <summary>
    /// The square a holder standing on <paramref name="at"/> drops its items to (owner ruling 8; ENM 15.6): <paramref name="at"/>
    /// itself when it is walkable (in M1, "safe" means walkable; M1-30 adds hazards). Otherwise the first walkable square
    /// on the rings at Chebyshev distance 1, 2, … around it; within a ring the lowest <see cref="Direction"/> (enum order
    /// N, NE, E, SE, S, SW, W, NW) whose <see cref="DirectionExt.Offset"/> is the signs of the square's offset from
    /// <paramref name="at"/> wins, so (+1,−2) and (+2,−1) are both NE and (0,−2) is N, and then the lowest square index
    /// (<c>y * width + x</c>). The ordering beyond ring 1 is a plan-level reading of ENM 15.6, which is silent there.
    /// Throws <see cref="InvalidOperationException"/> when no square of the map is walkable.
    /// </summary>
    public static GridPos Square(GridMap map, GridPos at)
    {
        ArgumentNullException.ThrowIfNull(map);
        if (map.IsWalkable(at))
        {
            return at;
        }

        // Past this radius every ring lies wholly outside the map.
        int last = checked(Math.Max(
            Math.Max(Math.Abs(at.X), Math.Abs(checked(map.Width - 1 - at.X))),
            Math.Max(Math.Abs(at.Y), Math.Abs(checked(map.Height - 1 - at.Y)))));
        for (int r = 1; r <= last; r++)
        {
            // A scan of the ring's bounding square keeping the best (direction, index) key: no sort.
            GridPos? best = null;
            int bestDirection = int.MaxValue;
            int bestIndex = int.MaxValue;
            for (int y = Math.Max(0, checked(at.Y - r)); y <= Math.Min(checked(map.Height - 1), checked(at.Y + r)); y++)
            {
                for (int x = Math.Max(0, checked(at.X - r)); x <= Math.Min(checked(map.Width - 1), checked(at.X + r)); x++)
                {
                    int dx = checked(x - at.X);
                    int dy = checked(y - at.Y);
                    var square = new GridPos(x, y);
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r || !map.IsWalkable(square))
                    {
                        continue;
                    }

                    int direction = DirectionIndex(Math.Sign(dx), Math.Sign(dy));
                    int index = checked(y * map.Width + x);
                    if (direction < bestDirection || (direction == bestDirection && index < bestIndex))
                    {
                        (best, bestDirection, bestIndex) = (square, direction, index);
                    }
                }
            }

            if (best is { } found)
            {
                return found;
            }
        }

        throw new InvalidOperationException($"No walkable square to drop items to from ({at.X}, {at.Y}).");
    }

    /// <summary>
    /// Drops everything <paramref name="holder"/> holds (plan call 7; owner ruling 3): every item whose
    /// <see cref="ItemLocation.Holder"/> is <paramref name="holder"/> (carried items, every party place and claimed items)
    /// gets one <see cref="ItemDropped"/> with <see cref="DropReason.Death"/>, in id order, to <see cref="Square"/> of
    /// <paramref name="at"/> with the current fight's id (<see cref="GameState.FightCount"/>), or 0 out of combat, and each
    /// is folded through <see cref="InventoryFold.Apply(GameState, GameEvent)"/>. <see cref="PartyKeys"/> items have no
    /// holder and stay. Returns the state and the events.
    /// </summary>
    internal static (GameState Next, ImmutableArray<GameEvent> Events) OnDeath(GameState s, UnitId holder, GridPos at)
    {
        var events = ImmutableArray.CreateBuilder<GameEvent>();
        GroundSpot? spot = null;

        // s.Items is sorted by id, and a drop changes a location only, so this walk is in id order.
        foreach (var item in s.Items)
        {
            if (item.Location.Holder != holder)
            {
                continue;
            }

            spot ??= new GroundSpot(Square(s.Map, at), s.CombatActive ? s.FightCount : 0);
            var dropped = new ItemDropped(item.Id, holder, item.Location, spot, DropReason.Death);
            events.Add(dropped);
        }

        foreach (var e in events)
        {
            s = InventoryFold.Apply(s, e);
        }

        return (s, events.ToImmutable());
    }

    private static int DirectionIndex(int sx, int sy)
    {
        var offset = new GridPos(sx, sy);
        for (int i = 0; i < DirectionExt.All.Length; i++)
        {
            if (DirectionExt.All[i].Offset() == offset)
            {
                return i;
            }
        }

        throw new InvalidOperationException($"No direction has offset ({sx}, {sy}).");
    }
}
