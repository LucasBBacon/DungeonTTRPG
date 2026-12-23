using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>Gaining supply (M1-18b Task 2; ITEMS 5.1): banked up to the cap, the rest reported as excess.</summary>
public class SupplyTests
{
    private static readonly RulesContext Rules = ItemFixtures.Rules();

    private static GameState With(int supply) =>
        GameState.Create(GridMap.Parse("..."), [Fixtures.U(1, 0, 0), Fixtures.U(2, 1, 0)], 7) with { Supply = supply };

    [Theory]
    [InlineData(0, 2, 2, 2, 0)]
    [InlineData(2, 2, 3, 1, 1)]
    [InlineData(3, 1, 3, null, 1)]
    [InlineData(1, 0, 1, null, 0)]
    public void Gain_banks_up_to_the_cap(int supply, int amount, int after, int? delta, int excess)
    {
        Assert.Equal(3, Rules.Inventory.SupplyCap);
        var s = With(supply);

        var gained = Supply.Gain(Rules, s, amount, SupplySource.Start);

        Assert.Equal(after, gained.Next.Supply);
        Assert.Equal(excess, gained.Excess);
        GameEvent[] expected = delta is { } d ? [new SupplyChanged(d, SupplySource.Start)] : [];
        Assert.Equal(expected, gained.Events.ToArray());
        Assert.Equal(Snapshot.Save(s with { Supply = after }), Snapshot.Save(gained.Next));
    }

    /// <summary>A save from before a tuning change may hold more than the cap: it is neither cut nor grown.</summary>
    [Fact]
    public void Gain_above_the_cap_banks_nothing_and_takes_nothing()
    {
        var gained = Supply.Gain(Rules, With(5), 1, SupplySource.Start);

        Assert.Equal(5, gained.Next.Supply);
        Assert.Empty(gained.Events);
        Assert.Equal(1, gained.Excess);
    }

    [Fact]
    public void A_negative_gain_throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Supply.Gain(Rules, With(1), -1, SupplySource.Start));
}
