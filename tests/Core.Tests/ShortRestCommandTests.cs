using System.Collections.Immutable;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.RestFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// The short rest as a command, <see cref="ShortRestCommand"/> (M1-18b; AB 15; DH 11.3): its ticks against
/// <see cref="TickReference"/>, what interrupts it and what an interrupted one leaves, how its events are dispatched, and
/// its refusals.
/// </summary>
public class ShortRestCommandTests
{
    private const string Adamant = "prop.adamant";
    private const string Unbowed = "prop.unbowed";

    // The fixture's scene, where a wall hides the foe, with 2 supply.
    private static GameState Ready() => Scene() with { Supply = 2 };

    private static GameState Edit(GameState s, UnitId id, Func<Unit, Unit> edit)
    {
        var unit = s.FindUnit(id)!;
        return s with { Units = s.Units.Replace(unit, edit(unit)) };
    }

    private static int HpOf(GameState s, UnitId id) => s.FindUnit(id)!.Hp;

    // The rest, which must be accepted.
    private static (GameState State, ImmutableArray<GameEvent> Events) Rest(GameState s)
    {
        var r = Engine.Apply(s, new ShortRestCommand(), Rules);
        Assert.True(r.Ok, $"The rest was refused with {r.Error}.");
        return (r.State, r.Events);
    }

    // `count` reference ticks.
    private static (GameState State, ImmutableArray<GameEvent> Events) Reference(GameState s, int count)
    {
        ImmutableArray<GameEvent> events = [];
        for (int i = 0; i < count; i++)
        {
            var tick = TickReference.Run(Rules, s);
            s = tick.State;
            events = events.AddRange(tick.Events);
        }

        return (s, events);
    }

    private static GameEvent[] WithoutTicks(ImmutableArray<GameEvent> events) => [.. events.Where(e => e is not TickAdvanced)];

    // The hero wears the Ironwood Vest and the ally the Kneeguard Mail, each with its rest pool spent.
    private static GameState Worn(GameState s)
    {
        s = ItemFixtures.Seed(
            Rules,
            s,
            ("item.armour.ironwood_vest", new ArmourSlot(Hero), 1),
            ("item.armour.kneeguard_mail", new ArmourSlot(Ally), 1)).State;
        s = ChargeFixtures.Spend(s, Hero, 1, Adamant);
        return ChargeFixtures.Spend(s, Ally, 2, Unbowed);
    }

    private static (int Adamant, int Unbowed) Spends(GameState s) =>
        (ItemPools.Spent(s.Items[0], Adamant), ItemPools.Spent(s.Items[1], Unbowed));

    // --- A rest that completes ---

    [Fact]
    public void A_rest_takes_20_ticks_then_completes()
    {
        var s = Ready();

        var (after, events) = Rest(s);

        Assert.Equal((s.Tick + 20, s.Phase + 60), (after.Tick, after.Phase));
        Assert.Equal(s.Rng, after.Rng);
        Assert.Equal<GameEvent>(
            [
                .. Enumerable.Range(1, 20).Select(i => new TickAdvanced(i)),
                new SupplyChanged(-1, SupplySource.Rest),
                new HealApplied(Hero, HealSource.Rest, 10, 10, 0, 15),
                new HealApplied(Ally, HealSource.Rest, 10, 10, 0, 14),
                new RestCompleted(new RestMark(20, 0)),
            ],
            events);
        Assert.Equal(Snapshot.Save(Rests.Complete(Rules, Reference(s, 20).State).Next), Snapshot.Save(after));
        Assert.Equal(1, after.Supply);
    }

    [Theory]
    [InlineData(1, 15)]
    [InlineData(5, 40)]
    [InlineData(10, 70)]
    public void The_preview_equals_the_command_when_no_tick_does_damage(int level, int allyHp)
    {
        var s = Edit(Ready(), Hero, u => u with { Stats = u.Stats with { Level = level } });
        s = Edit(s, Ally, u => u with { Hp = allyHp, Stats = u.Stats with { Level = level } });

        var preview = Rests.Preview(Rules, s);
        var (after, events) = Rest(s);

        Assert.Equal([Hero, Ally], preview.Heals.Select(h => h.Unit));
        Assert.Equal(
            events.OfType<HealApplied>().Select(h => new RestHeal(h.Unit, h.Amount, h.Healed, h.Overheal, h.HpAfter)),
            preview.Heals);
        Assert.Equal(0, preview.Heals[0].Overheal);
        Assert.True(preview.Heals[1].Overheal > 0);
        Assert.All(preview.Heals, h => Assert.Equal(HpOf(after, h.Unit), h.HpAfter));
        Assert.Equal(after.Supply, preview.SupplyAfter);
    }

    [Fact]
    public void Tick_damage_comes_before_the_heal()
    {
        var s = Hold(Hold(Ready(), Hero, Bleeding, 1), Ally, Bleeding, 1);

        Assert.Equal([15, 14], Rests.Preview(Rules, s).Heals.Select(h => h.HpAfter));

        var after = Rest(s).State;
        Assert.Equal((12, 11), (HpOf(after, Hero), HpOf(after, Ally)));
    }

    [Fact]
    public void Bleeding_never_kills_a_resting_unit()
    {
        var s = Edit(Edit(Ready(), Hero, u => u with { Hp = 1 }), Ally, u => u with { Hp = 1 });
        s = Hold(Hold(s, Hero, Bleeding, 2), Ally, Bleeding, 2);

        var (after, events) = Rest(s);

        Assert.IsType<RestCompleted>(events[^1]);
        Assert.Equal((11, 11), (HpOf(after, Hero), HpOf(after, Ally)));
    }

    // --- A rest that is interrupted ---

    [Theory]
    [InlineData(Three, Reveal3, 3)]
    [InlineData(Twenty, Reveal20, 20)]
    public void An_interrupted_rest_equals_the_same_number_of_bare_ticks(string condition, string reveal, int ticks)
    {
        var s = Hold(Worn(Give(Hold(Ready(), Hero, condition), Hero, reveal)), Ally, Bleeding, 1);
        Assert.Equal((1, 1), Spends(s));

        var (after, events) = Rest(s);

        var reference = Reference(s, ticks);
        Assert.Equal<GameEvent>([.. reference.Events, new RestInterrupted(ticks)], events);
        Assert.DoesNotContain(events, e => e is SupplyChanged or HealApplied or RestCompleted);
        Assert.Equal(Snapshot.Save(reference.State), Snapshot.Save(after));
        Assert.Equal(2, after.Supply);
        Assert.Equal((1, 1), Spends(after));
        Assert.Equal((5, 1), (HpOf(after, Hero), HpOf(after, Ally)));

        var again = Engine.Apply(after, new ShortRestCommand(), Rules);
        Assert.Equal(CommandError.HostileAware, again.Error);
        Assert.Same(after, again.State);
    }

    [Fact]
    public void A_fight_that_starts_interrupts()
    {
        var (after, events) = Rest(Give(Hold(Ready(), Hero, Three), Hero, Fight));

        var told = WithoutTicks(events);
        Assert.IsType<CombatStarted>(told[^3]);
        Assert.IsType<TurnStarted>(told[^2]);
        Assert.Equal(new RestInterrupted(3), told[^1]);
        Assert.Equal(new RestInterrupted(3), events[^1]);
        Assert.NotNull(after.Combat);
        Assert.Equal((3L, 2), (after.Tick, after.Supply));
    }

    [Fact]
    public void A_fight_won_inside_a_tick_interrupts()
    {
        var s = Ready();
        s = Give(Hold(s with { Units = s.Units.Remove(s.FindUnit(Foe)!) }, Hero, Three), Hero, Fight);

        var (after, events) = Rest(s);

        Assert.IsType<CombatEnded>(events[^2]);
        Assert.Equal(new RestInterrupted(3), events[^1]);
        Assert.Null(after.Combat);
        Assert.Equal((3L, 2), (after.Tick, after.Supply));

        // Not completed: no mark, so armour may not change.
        Assert.Null(after.Rested);
        Assert.False(Inventory.ArmourChangeAllowed(after));
    }

    [Fact]
    public void A_fight_that_starts_in_a_turn_start_step_interrupts_at_0()
    {
        var s = Give(Hold(Ready(), Hero, Window), Hero, Fight);

        var (after, events) = Rest(s);

        // The begin half goes on through the later units in combat mode; the last TurnStarted is round 1's real start.
        Assert.Collection(
            events,
            e => Assert.Equal((Window, Hero), (Assert.IsType<ConditionEnded>(e).ConditionId, ((ConditionEnded)e).Holder)),
            e => Assert.Equal("test.fight", Assert.IsType<HookFired>(e).HookId),
            e => Assert.IsType<CombatStarted>(e),
            e => Assert.Equal(new TurnStarted(Ally, 1), e),
            e => Assert.Equal(new TurnStarted(Foe, 1), e),
            e => Assert.Equal(new TurnStarted(Foe, 1), e),
            e => Assert.Equal(new RestInterrupted(0), e));
        Assert.Equal((s.Tick, s.Phase + 3, ClockStep.Act), (after.Tick, after.Phase, after.Step));
        Assert.NotNull(after.Combat);
        Assert.False(after.Combat.BeforeRound1);
        Assert.Equal(2, after.Supply);
    }

    [Fact]
    public void A_run_that_ends_stops_the_rest()
    {
        var (after, events) = Rest(Give(Hold(Ready(), Hero, Three), Hero, KillHero));

        Assert.IsType<RunEnded>(events[^1]);
        Assert.DoesNotContain(events, e => e is RestInterrupted or RestCompleted);
        Assert.NotNull(after.Ended);
        Assert.Equal(2, after.Supply);
    }

    [Fact]
    public void A_pending_decision_throws()
    {
        var s = Give(Hold(Ready(), Hero, Three), Hero, Pend);

        Assert.Throws<InvalidOperationException>(() => Engine.Apply(s, new ShortRestCommand(), Rules));
    }

    // --- Dispatch ---

    [Fact]
    public void Triggers_fire_once_per_event_and_the_bound_is_per_tick()
    {
        var s = Ready();
        for (int i = 0; i < 40; i++)
        {
            s = Give(Give(s, Hero, Tick), Hero, Done);
        }

        // 20 ticks and one completion.
        Assert.Equal(40 * 21, Rest(s).Events.Count(e => e is HookFired { HookId: "test.count" }));

        var over = Ready();
        for (int i = 0; i < 65; i++)
        {
            over = Give(over, Hero, Tick);
        }

        Assert.Throws<TriggerLoopException>(() => Engine.Apply(over, new ShortRestCommand(), Rules));
    }

    [Fact]
    public void A_condition_that_ends_in_a_rest_fires_once()
    {
        var s = Give(Hold(Hold(Hold(Ready(), Hero, Three), Ally, Sore), Foe, Twenty), Ally, Count);

        var events = Rest(s).Events;

        Assert.Equal(3, events.Count(e => e is HookFired));
        int paid = events.IndexOf(new SupplyChanged(-1, SupplySource.Rest));
        Assert.Equal(2, events.Take(paid).Count(e => e is HookFired));
    }

    [Fact]
    public void A_fight_the_completion_starts_is_settled()
    {
        var (after, events) = Rest(Give(Ready(), Hero, DoneFight));

        // The rest completed, so the fight does not interrupt it; the settle step starts round 1.
        Assert.Contains(events, e => e is RestCompleted);
        Assert.DoesNotContain(events, e => e is RestInterrupted);
        Assert.IsType<TurnStarted>(events[^1]);
        Assert.NotNull(after.Combat);
        Assert.False(after.Combat.BeforeRound1);
        Assert.Equal((20L, 1), (after.Tick, after.Supply));
    }

    // --- Refusals ---

    [Fact]
    public void A_rest_in_combat_is_refused_and_refills_nothing()
    {
        var s = Worn(Ready());
        var fight = ItemFixtures.Fight(s, Hero, Ally, Foe);

        var r = Engine.Apply(fight, new ShortRestCommand(), Rules);

        Assert.Equal(CommandError.InCombat, r.Error);
        Assert.Equal((1, 1), Spends(r.State));

        // Out of combat the same party refills both.
        Assert.Equal((0, 0), Spends(Rest(s).State));
    }

    public static TheoryData<CommandError> Refusals =>
        [CommandError.RunEnded, CommandError.DecisionPending, CommandError.InCombat, CommandError.HostileAware, CommandError.NoSupply];

    [Theory]
    [MemberData(nameof(Refusals))]
    public void Refusals_return_the_same_state(CommandError error)
    {
        var ready = Ready();
        var s = error switch
        {
            CommandError.RunEnded => ready with { Ended = new RunEnd(RunEndCause.Victory, null) },
            CommandError.DecisionPending => ready with
            {
                Pending = new PendingDecision(new DecisionId(1), Hero, DecisionKind.ShrineBoon, [0, 1, 2], new GridPos(0, 0)),
            },
            CommandError.InCombat => ItemFixtures.Fight(ready, Hero, Ally, Foe),
            CommandError.HostileAware => Edit(ready, Foe, u => u with { Pos = new GridPos(3, 0) }),
            _ => ready with { Supply = 0 },
        };
        var digest = StateDigest.Of(s);

        var r = Engine.Apply(s, new ShortRestCommand(), Rules);

        Assert.Equal(error, r.Error);
        Assert.Same(s, r.State);
        Assert.Empty(r.Events);
        Assert.Equal(digest, StateDigest.Of(r.State));
    }
}
