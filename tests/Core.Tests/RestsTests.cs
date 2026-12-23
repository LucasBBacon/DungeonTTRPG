using Dungeon.Core.Combat;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.RestFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// The short rest, <see cref="Rests"/> (M1-18b; AB 15; DH 11.3): why one is refused, in order, and which units the
/// awareness stand-in counts.
/// </summary>
public class RestsTests
{
    // The fixture's scene, where a wall hides the foe, with 1 supply: a rest may start.
    private static GameState Ready() => Scene() with { Supply = 1 };

    // A corridor with 1 supply: a unit at x 0 behind a wall, a unit at x 2, and the foe at x 3, which sees only x 2.
    private static GameState Corridor(int heroX, int allyX) =>
        GameState.Create(
            GridMap.Parse(".#.."),
            [
                Fixtures.U(1, heroX, 0),
                Fixtures.U(2, allyX, 0),
                new Unit(Foe, new GridPos(3, 0), Faction.Enemy, [], Fixtures.EnemyStats, 9),
            ],
            7,
            hero: Hero) with { Supply = 1 };

    private static GameState Edit(GameState s, UnitId id, Func<Unit, Unit> edit)
    {
        var unit = s.FindUnit(id)!;
        return s with { Units = s.Units.Replace(unit, edit(unit)) };
    }

    private static GameState FoeInView(GameState s) => Edit(s, Foe, u => u with { Pos = new GridPos(3, 0) });

    [Theory]
    [InlineData(0, 2)] // the foe sees the ally
    [InlineData(2, 0)] // the foe sees the hero
    public void An_enemy_that_sees_only_one_member_blocks(int heroX, int allyX)
    {
        var s = Corridor(heroX, allyX);
        var foe = s.FindUnit(Foe)!.Pos;
        Assert.Equal(heroX == 2, Sight.CanSee(s.Map, foe, s.FindUnit(Hero)!.Pos));
        Assert.Equal(allyX == 2, Sight.CanSee(s.Map, foe, s.FindUnit(Ally)!.Pos));

        Assert.Equal(CommandError.HostileAware, Rests.Check(s));
    }

    [Fact]
    public void A_walled_off_or_dead_enemy_does_not_block()
    {
        Assert.Equal(CommandError.None, Rests.Check(Ready()));

        var seen = FoeInView(Ready());
        Assert.Equal(CommandError.HostileAware, Rests.Check(seen));
        Assert.Equal(CommandError.None, Rests.Check(Edit(seen, Foe, u => u with { Hp = 0 })));
    }

    [Theory]
    [InlineData(0, 2, 2)] // the ally is dead, in view
    [InlineData(2, 0, 1)] // the hero is dead, in view
    public void A_dead_member_in_view_does_not_block(int heroX, int allyX, int dead)
    {
        var s = Corridor(heroX, allyX);
        Assert.Equal(CommandError.HostileAware, Rests.Check(s));

        Assert.Equal(CommandError.None, Rests.Check(Edit(s, new UnitId(dead), u => u with { Hp = 0 })));
    }

    [Fact]
    public void A_hidden_member_in_view_still_blocks()
    {
        // The stand-in ignores Hidden until M1-35.
        var s = Hold(Corridor(0, 2), Ally, "cond.hidden");
        Assert.True(Dungeon.Core.Conditions.Conditions.HoldsHidden(s, Ally));

        Assert.Equal(CommandError.HostileAware, Rests.Check(s));
    }

    [Fact]
    public void Check_order()
    {
        // Every rule is broken, then fixed one at a time.
        var s = ItemFixtures.Fight(FoeInView(Scene()), Hero, Ally, Foe) with
        {
            Ended = new RunEnd(RunEndCause.Victory, null),
            Pending = new PendingDecision(new DecisionId(1), Hero, DecisionKind.ShrineBoon, [0, 1, 2], new GridPos(0, 0)),
        };
        Assert.Equal(CommandError.RunEnded, Rests.Check(s));

        s = s with { Ended = null };
        Assert.Equal(CommandError.DecisionPending, Rests.Check(s));

        s = s with { Pending = null };
        Assert.Equal(CommandError.InCombat, Rests.Check(s));

        s = s with { Combat = null };
        Assert.Equal(CommandError.HostileAware, Rests.Check(s));

        s = Edit(s, Foe, u => u with { Pos = new GridPos(1, 3) });
        Assert.Equal(CommandError.NoSupply, Rests.Check(s));

        s = s with { Supply = 1 };
        Assert.Equal(CommandError.None, Rests.Check(s));
    }

    [Fact]
    public void A_party_at_full_health_may_rest()
    {
        var s = Edit(Edit(Ready(), Hero, u => u with { Hp = Fixtures.FullHp }), Ally, u => u with { Hp = Fixtures.FullHp });
        Assert.All([Hero, Ally], id => Assert.Equal(HitPoints.Max(Rules, s, id), s.FindUnit(id)!.Hp));

        Assert.Equal(CommandError.None, Rests.Check(s));
    }
}
