using System.Collections.Immutable;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Xunit;
using static Dungeon.Core.Tests.Fixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-13b Task 7 (plan calls 7 and 9; CO 10.1): the pure forced-movement plan (parts, the straight-line pick, pull, shift,
/// the stops and the collision flag) and the stop-short predicate behind the <see cref="RulesContext"/> seam.
/// </summary>
public class ForcedPlanTests
{
    private static readonly UnitId Causer = new(1);
    private static readonly UnitId Moved = new(2);
    private static readonly UnitId Other = new(3);

    private static ForcedPart Push(int n, bool verb = false) => new(ForcedKind.Push, n, verb);

    private static ForcedPart Pull(int n, bool verb = false) => new(ForcedKind.Pull, n, verb);

    private static ForcedPart Shift(int n, bool verb = false) => new(ForcedKind.Shift, n, verb);

    private static GridMap Open(int w, int h)
    {
        var rows = new string[h];
        for (int i = 0; i < h; i++)
        {
            rows[i] = new string('.', w);
        }

        return GridMap.Parse(rows);
    }

    // The causer (1) on the source, the moved unit (2) on t0, and an optional third unit (3).
    private static GameState State(GridMap map, GridPos source, GridPos t0, GridPos? other = null)
    {
        var units = new List<Unit> { U(1, source.X, source.Y), U(2, t0.X, t0.Y) };
        if (other is { } o)
        {
            units.Add(U(3, o.X, o.Y));
        }

        return GameState.Create(map, units, 7);
    }

    private static ForcedPlan Plan(GameState s, params ForcedPart[] parts) =>
        Plan(RulesContext.Empty, s, parts);

    private static ForcedPlan Plan(RulesContext rules, GameState s, params ForcedPart[] parts) =>
        ForcedMovement.Plan(rules, s, Causer, s.FindUnit(Causer)!.Pos, Moved, [.. parts]);

    private static GridPos P(int x, int y) => new(x, y);

    [Fact]
    public void A_push_moves_straight_away_orthogonally_and_diagonally()
    {
        var straight = Plan(State(Open(9, 9), P(1, 4), P(2, 4)), Push(3));
        Assert.Equal<GridPos>([P(3, 4), P(4, 4), P(5, 4)], straight.Path);
        Assert.Equal(ForcedStop.Full, straight.Stop);
        Assert.False(straight.StoppedEarly);
        Assert.False(straight.Collides);
        Assert.Equal(ForcedKind.Push, straight.Kind);
        Assert.Equal(Causer, straight.Causer);
        Assert.Equal(Moved, straight.Moved);
        Assert.Equal(P(1, 4), straight.Source);
        Assert.Null(straight.Struck);

        var diagonal = Plan(State(Open(9, 9), P(1, 1), P(2, 2)), Push(2));
        Assert.Equal<GridPos>([P(3, 3), P(4, 4)], diagonal.Path);
        Assert.Equal(ForcedStop.Full, diagonal.Stop);
    }

    [Fact]
    public void The_straight_line_pick_off_axis()
    {
        // From (2,1) the candidates (3,0), (3,1), (3,2) score 3, 1, 1: (3,1) by the fixed order. From (3,1) the candidates
        // (4,0), (4,1), (4,2) score 4, 2, 0: (4,2). CO 10.1's tie rule read as "nearest to the line, then fixed order".
        var plan = Plan(State(Open(6, 4), P(0, 0), P(2, 1)), Push(2));
        Assert.Equal<GridPos>([P(3, 1), P(4, 2)], plan.Path);
        Assert.Equal(ForcedStop.Full, plan.Stop);
    }

    [Fact]
    public void A_blocked_pick_stops_with_no_sliding()
    {
        // The pick from (1,1) is (2,1), a wall; (2,0) and (2,2) are open, and the unit does not slide to them.
        var map = GridMap.Parse("....", "..#.", "....");
        var plan = Plan(State(map, P(0, 1), P(1, 1)), Push(2));
        Assert.Empty(plan.Path);
        Assert.Equal(ForcedStop.Wall, plan.Stop);

        // One square in, then the wall.
        var later = Plan(State(GridMap.Parse(".....", "...#.", "....."), P(0, 1), P(1, 1)), Push(3));
        Assert.Equal<GridPos>([P(2, 1)], later.Path);
        Assert.Equal(ForcedStop.Wall, later.Stop);
        Assert.True(later.StoppedEarly);
        Assert.True(later.Collides);
    }

    [Fact]
    public void Wall_edge_corner_and_unit_stops_are_stopped_early()
    {
        var edge = Plan(State(GridMap.Parse("...."), P(0, 0), P(2, 0)), Push(3));
        Assert.Equal<GridPos>([P(3, 0)], edge.Path);
        Assert.Equal(ForcedStop.Edge, edge.Stop);
        Assert.True(edge.StoppedEarly);
        Assert.Null(edge.Struck);

        // From (1,1) the pick is (2,2); the diagonal passes the wall at (2,1).
        var corner = Plan(State(GridMap.Parse("....", "..#.", "....", "...."), P(0, 0), P(1, 1)), Push(2));
        Assert.Empty(corner.Path);
        Assert.Equal(ForcedStop.CornerCut, corner.Stop);
        Assert.True(corner.StoppedEarly);

        var wall = Plan(State(GridMap.Parse("..#."), P(0, 0), P(1, 0)), Push(2));
        Assert.Equal(ForcedStop.Wall, wall.Stop);
        Assert.True(wall.StoppedEarly);

        var unit = Plan(State(Open(6, 1), P(0, 0), P(1, 0), P(3, 0)), Push(3));
        Assert.Equal<GridPos>([P(2, 0)], unit.Path);
        Assert.Equal(ForcedStop.Unit, unit.Stop);
        Assert.True(unit.StoppedEarly);
        Assert.True(unit.Collides);
        Assert.Equal(Other, unit.Struck);
        Assert.Null(unit.ShortReason);
    }

    [Fact]
    public void A_0_square_block_is_stopped_early()
    {
        var plan = Plan(State(GridMap.Parse("..#."), P(0, 0), P(1, 0)), Push(1));
        Assert.Empty(plan.Path);
        Assert.Equal(ForcedStop.Wall, plan.Stop);
        Assert.True(plan.StoppedEarly);
        Assert.True(plan.Collides);
    }

    [Fact]
    public void A_stop_short_square_stops_the_move_first_and_is_not_early()
    {
        var rules = RulesContext.Empty.WithStopShortSquares([P(3, 0)]);
        Assert.Empty(RulesContext.Empty.StopShortSquares);
        Assert.Equal<GridPos>([P(3, 0)], rules.StopShortSquares);

        var s = State(Open(6, 1), P(0, 0), P(1, 0));
        Assert.Equal(StopShortReason.Hazard, StopShort.Before(rules, s, Moved, P(3, 0)));
        Assert.Null(StopShort.Before(rules, s, Moved, P(2, 0)));
        Assert.Null(StopShort.Before(RulesContext.Empty, s, Moved, P(3, 0)));

        var plan = Plan(rules, s, Push(3));
        Assert.Equal<GridPos>([P(2, 0)], plan.Path);
        Assert.Equal(ForcedStop.StopShort, plan.Stop);
        Assert.Equal(StopShortReason.Hazard, plan.ShortReason);
        Assert.False(plan.StoppedEarly);
        Assert.False(plan.Collides);

        // An occupied stop-short square: the stop-short check comes first, so no unit is struck and nothing collides.
        var occupied = Plan(RulesContext.Empty.WithStopShortSquares([P(2, 0)]), State(Open(6, 1), P(0, 0), P(1, 0), P(2, 0)), Push(3));
        Assert.Empty(occupied.Path);
        Assert.Equal(ForcedStop.StopShort, occupied.Stop);
        Assert.Equal(StopShortReason.Hazard, occupied.ShortReason);
        Assert.False(occupied.StoppedEarly);
        Assert.False(occupied.Collides);
        Assert.Null(occupied.Struck);
    }

    [Fact]
    public void A_pull_reaching_the_source_stops_PullReached_without_collision()
    {
        var plan = Plan(State(Open(6, 1), P(0, 0), P(3, 0)), Pull(3));
        Assert.Equal<GridPos>([P(2, 0), P(1, 0)], plan.Path);
        Assert.Equal(ForcedStop.PullReached, plan.Stop);
        Assert.False(plan.StoppedEarly);
        Assert.False(plan.Collides);
        Assert.Equal(ForcedKind.Pull, plan.Kind);

        var adjacent = Plan(State(Open(6, 1), P(0, 0), P(1, 0)), Pull(2));
        Assert.Empty(adjacent.Path);
        Assert.Equal(ForcedStop.PullReached, adjacent.Stop);
        Assert.False(adjacent.StoppedEarly);
        Assert.False(adjacent.Collides);

        // A pull that ends 2 away has moved its full distance.
        var full = Plan(State(Open(6, 1), P(0, 0), P(4, 0)), Pull(2));
        Assert.Equal<GridPos>([P(3, 0), P(2, 0)], full.Path);
        Assert.Equal(ForcedStop.Full, full.Stop);
    }

    [Fact]
    public void A_shift_walks_the_ring_and_never_collides()
    {
        // Source (2,2), the moved unit east of it. Shift 2 walks E -> N -> W: W is farthest along the ring (4 of 8).
        var plan = Plan(State(Open(5, 5), P(2, 2), P(3, 2)), Shift(2));
        Assert.Equal<GridPos>([P(2, 1), P(1, 2)], plan.Path);
        Assert.Equal(ForcedStop.Full, plan.Stop);
        Assert.Equal(ForcedKind.Shift, plan.Kind);
        Assert.DoesNotContain(P(2, 2), plan.Path);
        Assert.False(plan.Collides);

        // Shift 1: N and S tie at 2 along the ring, so the fixed order picks N.
        var one = Plan(State(Open(5, 5), P(2, 2), P(3, 2)), Shift(1));
        Assert.Equal<GridPos>([P(2, 1)], one.Path);

        // Hemmed in by walls on every ring square: no move, and even a non-verb shift never collides.
        var boxed = Plan(State(GridMap.Parse("#####", "#####", "##..#", "#####", "#####"), P(2, 2), P(3, 2)), Shift(2));
        Assert.Empty(boxed.Path);
        Assert.False(boxed.Collides);
    }

    [Fact]
    public void A_shift_blocked_at_N_ends_at_the_farthest_reachable_ring_square()
    {
        // A wall north of the source and a unit south of it: from E only NE and SE are reachable, tied at 1 along the
        // ring, so the fixed order picks NE.
        var map = GridMap.Parse(".....", "..#..", ".....", ".....", ".....");
        var plan = Plan(State(map, P(2, 2), P(3, 2), P(2, 3)), Shift(3));
        Assert.Equal<GridPos>([P(3, 1)], plan.Path);
        Assert.False(plan.Collides);
        Assert.Null(plan.Struck);
    }

    [Fact]
    public void A_shift_of_a_non_adjacent_unit_does_not_move_it()
    {
        var plan = Plan(State(Open(5, 5), P(2, 2), P(4, 2)), Shift(2));
        Assert.Empty(plan.Path);
        Assert.Equal(ForcedStop.NotMoved, plan.Stop);
        Assert.False(plan.StoppedEarly);
        Assert.False(plan.Collides);
    }

    [Fact]
    public void Push_and_pull_cancel_and_a_shift_with_them_is_dropped()
    {
        var s = State(Open(9, 1), P(0, 0), P(4, 0));

        var even = Plan(s, Push(1), Pull(1));
        Assert.Empty(even.Path);
        Assert.Equal(ForcedStop.NotMoved, even.Stop);
        Assert.False(even.StoppedEarly);
        Assert.Empty(even.Contributing);
        Assert.Equal(ForcedKind.Push, even.Kind);

        var net = Plan(s, Push(2), Pull(1, verb: true));
        Assert.Equal<ForcedPart>([Push(1)], net.Contributing);
        Assert.Equal(ForcedKind.Push, net.Kind);
        Assert.Equal<GridPos>([P(5, 0)], net.Path);

        var pulled = Plan(s, Push(1), Pull(2, verb: true));
        Assert.Equal<ForcedPart>([Pull(1, verb: true)], pulled.Contributing);
        Assert.Equal(ForcedKind.Pull, pulled.Kind);
        Assert.Equal<GridPos>([P(3, 0)], pulled.Path);

        var dropped = Plan(s, Push(1), Shift(1, verb: true));
        Assert.Equal<ForcedPart>([Push(1)], dropped.Contributing);
        Assert.Equal<GridPos>([P(5, 0)], dropped.Path);
    }

    [Fact]
    public void The_total_is_cut_to_3_from_the_last_part()
    {
        var s = State(Open(9, 1), P(0, 0), P(1, 0));

        var cut = Plan(s, Push(2), Push(2, verb: true));
        Assert.Equal<ForcedPart>([Push(2), Push(1, verb: true)], cut.Contributing);
        Assert.Equal(3, cut.Path.Length);

        var gone = Plan(s, Push(3), Push(1, verb: true));
        Assert.Equal<ForcedPart>([Push(3)], gone.Contributing);
        Assert.Equal(3, gone.Path.Length);
    }

    [Fact]
    public void Collides_only_with_a_contributing_non_verb_part()
    {
        var s = State(GridMap.Parse("...#"), P(0, 0), P(1, 0));

        var verbOnly = Plan(s, Push(2, verb: true));
        Assert.True(verbOnly.StoppedEarly);
        Assert.False(verbOnly.Collides);

        var mixed = Plan(s, Push(1), Push(2, verb: true));
        Assert.True(mixed.StoppedEarly);
        Assert.True(mixed.Collides);

        // A non-verb pull cancelled to nothing by a verb push does not contribute: the 0-square block does not collide.
        var cancelled = Plan(State(GridMap.Parse("...#"), P(0, 0), P(2, 0)), Pull(1), Push(2, verb: true));
        Assert.Equal<ForcedPart>([Push(1, verb: true)], cancelled.Contributing);
        Assert.Empty(cancelled.Path);
        Assert.True(cancelled.StoppedEarly);
        Assert.False(cancelled.Collides);

        var notEarly = Plan(State(Open(9, 1), P(0, 0), P(1, 0)), Push(2));
        Assert.False(notEarly.StoppedEarly);
        Assert.False(notEarly.Collides);
    }

    [Fact]
    public void Plan_draws_nothing_and_changes_no_state()
    {
        var rules = RulesContext.Empty.WithStopShortSquares([P(5, 0)]);
        var s = State(Open(8, 3), P(0, 0), P(2, 1), P(4, 2));
        var before = StateDigest.Of(s);

        var first = Plan(rules, s, Push(2), Push(1, verb: true));
        var second = Plan(rules, s, Push(2), Push(1, verb: true));

        Assert.Equal(before, StateDigest.Of(s));
        Assert.Equal<GridPos>(first.Path, second.Path);
        Assert.Equal<ForcedPart>(first.Contributing, second.Contributing);
        Assert.Equal(first.Stop, second.Stop);
        Assert.Equal(first.Struck, second.Struck);
    }
}
