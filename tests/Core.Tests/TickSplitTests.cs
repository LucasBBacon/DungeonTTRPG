using System.Collections.Immutable;
using Dungeon.Core.Items;
using Xunit;
using static Dungeon.Core.Tests.RestFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// The out-of-combat tick against <see cref="TickReference"/> (M1-18b Task 1; CO 5.5; AB 6.8): whole saved states and
/// whole event lists.
/// </summary>
public class TickSplitTests
{
    private static readonly MoveCommand Wait = new(Hero, Direction.S);

    // Conditions on all three units that end at ticks 3 and 20, Bleeding down to the 1 HP floor, and a trigger on each end.
    private static GameState Timed() =>
        Give(Hold(Hold(Hold(Scene(), Hero, Three), Ally, Bleeding, 2), Foe, Twenty), Ally, Count);

    // Timed, with the hero's moves denied for 20 ticks.
    private static GameState TimedHeld() => Hold(Timed(), Hero, Held);

    private static (GameState State, ImmutableArray<GameEvent> Events) Apply(GameState s, Command command)
    {
        var r = Engine.Apply(s, command, Rules);
        Assert.True(r.Ok, $"{command} was refused with {r.Error}.");
        return (r.State, r.Events);
    }

    private static void AssertSame(
        (GameState State, ImmutableArray<GameEvent> Events) expected, (GameState State, ImmutableArray<GameEvent> Events) actual)
    {
        Assert.Equal<GameEvent>(expected.Events, actual.Events);
        Assert.Equal(Snapshot.Save(expected.State), Snapshot.Save(actual.State));
    }

    [Fact]
    public void Waits_match_the_reference_tick_for_20_ticks()
    {
        var expected = TimedHeld();
        var actual = expected;
        int fired = 0;
        for (int i = 0; i < 20; i++)
        {
            var reference = TickReference.Run(
                Rules, expected, s => ([new MoveDenied(Hero, CommandError.NoMovementLeft)], s));
            var wait = Apply(actual, Wait);
            AssertSame(reference, wait);
            (expected, actual) = (reference.State, wait.State);
            fired += wait.Events.OfType<HookFired>().Count();
        }

        // The scene is not idle: Three, Bleeding, Twenty and Held each ended, and each end fired the ally's trigger.
        Assert.Equal((20L, 60L), (actual.Tick, actual.Phase));
        Assert.Equal(4, fired);
        Assert.Equal(1, actual.FindUnit(Ally)!.Hp);
    }

    [Fact]
    public void A_step_matches_the_reference_tick()
    {
        var s = TimedHeld();
        var (from, to) = (new GridPos(1, 0), new GridPos(1, 1));

        var reference = TickReference.Run(Rules, s, t =>
        {
            var ally = t.FindUnit(Ally)!;
            return ([new UnitMoved(Ally, from, to)], t with { Units = t.Units.Replace(ally, ally with { Pos = to }) });
        });

        AssertSame(reference, Apply(s, new MoveCommand(Ally, Direction.S)));
    }

    [Fact]
    public void A_drink_matches_the_reference_tick()
    {
        const int potion = 1;
        var s = ItemFixtures.Seed(Rules, TimedHeld(), (ItemFixtures.HealingPotion, new BeltSlot(Ally, 0), 2)).State;

        var reference = TickReference.Run(Rules, s, t => Drinking.Resolve(Rules, t, Ally, potion));

        // The heal cures the ally's Bleeding, so the drink's own events fire its trigger.
        Assert.Single(reference.Events.OfType<HookFired>());
        AssertSame(reference, Apply(s, new DrinkCommand(Ally, potion)));
    }

    [Fact]
    public void WaitTick_matches_the_reference_tick_for_20_ticks()
    {
        var expected = Timed();
        var actual = expected;
        for (int i = 0; i < 20; i++)
        {
            var reference = TickReference.Run(Rules, expected);
            var wait = Engine.WaitTick(Rules, actual);
            AssertSame(reference, wait);
            (expected, actual) = (reference.State, wait.State);
        }

        Assert.Equal((20L, 60L), (actual.Tick, actual.Phase));
    }

    [Fact]
    public void Twenty_WaitTicks_equal_twenty_wait_moves()
    {
        var moved = TimedHeld();
        var waited = moved;
        for (int i = 0; i < 20; i++)
        {
            var move = Apply(moved, Wait);
            Assert.Single(move.Events.OfType<MoveDenied>());
            var wait = Engine.WaitTick(Rules, waited);
            AssertSame((move.State, [.. move.Events.Where(e => e is not MoveDenied)]), wait);
            (moved, waited) = (move.State, wait.State);
        }

        Assert.Equal(20L, waited.Tick);
    }

    [Fact]
    public void A_WaitTick_that_starts_a_fight_settles_it()
    {
        var s = Give(Hold(Scene(), Hero, Three), Hero, Fight);
        ImmutableArray<GameEvent> last = [];
        for (int i = 0; i < 3; i++)
        {
            Assert.Null(s.Combat);
            (s, last) = Engine.WaitTick(Rules, s);
        }

        Assert.NotNull(s.Combat);
        Assert.False(s.Combat.BeforeRound1);
        Assert.IsType<TurnStarted>(last[^1]);
    }
}
