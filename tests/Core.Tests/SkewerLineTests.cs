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
