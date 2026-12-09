using Dungeon.Core.Combat;
using Dungeon.Core.Items;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>The per-unit count seams and the weapon tuning seam of <c>RulesContext</c> (M1-16b-2 Task 1, WA-38).</summary>
public class RulesSeamTests
{
    private static readonly UnitId Hero = Fixtures.Hero;

    private static GameState State() =>
        GameState.Create(
            GridMap.Parse("..."),
            [new Unit(Hero, new GridPos(0, 0), Faction.Party, [], Fixtures.Stats, Fixtures.FullHp)],
            7,
            hero: Hero);

    [Fact]
    public void Default_counts_are_one()
    {
        var rules = ItemFixtures.Rules();
        var s = State();
        Assert.Equal(1, Turns.AttacksPerAction(rules, s, Hero));
        Assert.Equal(1, Turns.ActionsPerTurn(rules, s, Hero));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(5, false)]
    [InlineData(1, true)]
    [InlineData(4, true)]
    public void Attacks_per_action_is_bounded(int n, bool ok)
    {
        var rules = ItemFixtures.Rules();
        if (ok)
        {
            Assert.Equal(n, Turns.AttacksPerAction(rules.WithAttacksPerAction(n), State(), Hero));
        }
        else
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => rules.WithAttacksPerAction(n));
        }
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(3, false)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    public void Actions_per_turn_is_bounded(int n, bool ok)
    {
        var rules = ItemFixtures.Rules();
        if (ok)
        {
            Assert.Equal(n, Turns.ActionsPerTurn(rules.WithActionsPerTurn(n), State(), Hero));
        }
        else
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => rules.WithActionsPerTurn(n));
        }
    }

    [Fact]
    public void The_tuning_seam_switches_Precision_on()
    {
        var rules = ItemFixtures.Rules();
        var on = rules.WithWeaponsTuning(WeaponsTuning.Default with { PrecisionEnabled = true });
        Assert.Equal(2, on.Weapons.PrecisionAt(5));
        Assert.Equal(0, rules.Weapons.PrecisionAt(5));
    }
}
