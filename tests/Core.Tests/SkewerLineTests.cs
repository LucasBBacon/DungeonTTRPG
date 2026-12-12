using Dungeon.Core.Combat;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-16c-1 Task 5 (W 7.6 "Skewer's line"; synth SK-2; test 19): the first square the extended line from the wielder
/// through the target enters after leaving the target's square, and who may be the second target.
/// </summary>
public class SkewerLineTests
{
    [Theory]
    [InlineData(1, 0, 2, 0)]
    [InlineData(-1, 0, -2, 0)]
    [InlineData(0, 1, 0, 2)]
    [InlineData(0, -1, 0, -2)]
    [InlineData(1, 1, 2, 2)]
    [InlineData(-1, 1, -2, 2)]
    [InlineData(1, -1, 2, -2)]
    [InlineData(-1, -1, -2, -2)]
    [InlineData(5, 2, 6, 2)]
    [InlineData(2, 5, 2, 6)]
    [InlineData(-2, 5, -2, 6)]
    [InlineData(-5, 2, -6, 2)]
    [InlineData(-5, -2, -6, -2)]
    [InlineData(-2, -5, -2, -6)]
    [InlineData(2, -5, 2, -6)]
    [InlineData(5, -2, 6, -2)]
    [InlineData(2, 1, 3, 1)]
    [InlineData(1, 2, 1, 3)]
    [InlineData(-2, 1, -3, 1)]
    [InlineData(-1, 2, -1, 3)]
    [InlineData(2, -1, 3, -1)]
    [InlineData(1, -2, 1, -3)]
    [InlineData(-2, -1, -3, -1)]
    [InlineData(-1, -2, -1, -3)]
    [InlineData(3, 3, 4, 4)]
    [InlineData(3, 2, 4, 2)]
    [InlineData(2, 3, 2, 4)]
    public void Next_square_follows_the_line(int tx, int ty, int nx, int ny) =>
        Assert.Equal(new GridPos(nx, ny), Skewer.NextSquare(new GridPos(0, 0), new GridPos(tx, ty)));

    [Fact]
    public void From_offset_origin() =>
        Assert.Equal(new GridPos(4, 7), Skewer.NextSquare(new GridPos(3, 4), new GridPos(4, 6)));

    [Fact]
    public void Same_square_throws() =>
        Assert.Throws<ArgumentException>(() => Skewer.NextSquare(new GridPos(2, 2), new GridPos(2, 2)));

    // M1-16e-2 Task 5 (lead's call 12; Review Focus 4): Line's first square is NextSquare on every row above.
    [Theory]
    [InlineData(1, 0)]
    [InlineData(-1, 0)]
    [InlineData(0, 1)]
    [InlineData(0, -1)]
    [InlineData(1, 1)]
    [InlineData(-1, 1)]
    [InlineData(1, -1)]
    [InlineData(-1, -1)]
    [InlineData(5, 2)]
    [InlineData(2, 5)]
    [InlineData(-2, 5)]
    [InlineData(-5, 2)]
    [InlineData(-5, -2)]
    [InlineData(-2, -5)]
    [InlineData(2, -5)]
    [InlineData(5, -2)]
    [InlineData(2, 1)]
    [InlineData(1, 2)]
    [InlineData(-2, 1)]
    [InlineData(-1, 2)]
    [InlineData(2, -1)]
    [InlineData(1, -2)]
    [InlineData(-2, -1)]
    [InlineData(-1, -2)]
    [InlineData(3, 3)]
    [InlineData(3, 2)]
    [InlineData(2, 3)]
    public void Line_first_square_equals_NextSquare(int tx, int ty)
    {
        var from = new GridPos(0, 0);
        var target = new GridPos(tx, ty);
        Assert.Equal(Skewer.NextSquare(from, target), Skewer.Line(from, target).First());
    }

    [Fact]
    public void Line_first_square_equals_NextSquare_from_an_offset_origin() =>
        Assert.Equal(
            Skewer.NextSquare(new GridPos(3, 4), new GridPos(4, 6)), Skewer.Line(new GridPos(3, 4), new GridPos(4, 6)).First());

    // The true centre line (W 7.6 :944-956): from (0,0) through (2,1) it enters (3,2), not (4,1), after (3,1).
    [Fact]
    public void Line_walks_the_centre_line_off_axis()
    {
        Assert.Equal(
            new[] { new GridPos(3, 1), new GridPos(3, 2), new GridPos(4, 2) },
            Skewer.Line(new GridPos(0, 0), new GridPos(2, 1)).Take(3).ToArray());
        Assert.Equal(
            new[] { new GridPos(2, 2), new GridPos(3, 3) }, Skewer.Line(new GridPos(0, 0), new GridPos(1, 1)).Take(2).ToArray());
        Assert.Equal(
            new[] { new GridPos(0, 3), new GridPos(0, 4) }, Skewer.Line(new GridPos(0, 0), new GridPos(0, 2)).Take(2).ToArray());
        Assert.Equal(
            new[] { new GridPos(8, 6), new GridPos(8, 7), new GridPos(9, 7) },
            Skewer.Line(new GridPos(5, 5), new GridPos(7, 6)).Take(3).ToArray());
    }

    // The check is eager: the call throws before any square is asked for.
    [Fact]
    public void Line_same_square_throws() =>
        Assert.Throws<ArgumentException>(() => Skewer.Line(new GridPos(2, 2), new GridPos(2, 2)));

    [Fact]
    public void Secondary_eligible_reads_the_order()
    {
        var s = Fixtures.ShrineState();
        Assert.True(Skewer.SecondaryEligible(s, new UnitId(9)));
        var inFight = s with { Combat = new CombatState([new UnitId(1), new UnitId(2)], 0, 1) };
        Assert.True(Skewer.SecondaryEligible(inFight, new UnitId(2)));
        Assert.False(Skewer.SecondaryEligible(inFight, new UnitId(3)));
    }
}
