using System.Collections.Immutable;
using System.Globalization;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Xunit;
using static Dungeon.Core.Tests.ConditionFixtures;
using static Dungeon.Core.Tests.Fixtures;

namespace Dungeon.Core.Tests;

// The classes share their names with their namespaces, so name them explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// Condition rule events, event-driven ends and the win guards (M1-12b Task 1; plan calls 11, 12, 21 and 23):
/// <c>conditionApplied</c> and <c>conditionEnded</c> fire holder-scoped triggers; a <c>charges</c> term is spent and a
/// <c>trigger</c> term ends on its holder's event, after the event's firings, but not on an event queued before the
/// instance's own <see cref="ConditionApplied"/>; a fight won in a round-end or turn-start dispatch starts no further turn
/// and costs no turn start; and each action of a firing reads the instance as it is now.
/// </summary>
public class EventEndTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId P2 = new(2);
    private static readonly UnitId E3 = new(3);
    private static readonly UnitId E4 = new(4);

    private static readonly DamageRoll Lethal =
        new([new PartRoll(new DamagePart(DamageType.Slashing, 0, 0, 1000), [], 1000)], false);

    // What test.record saw, in call order. Tests in one class run one at a time; each clears it first.
    private static readonly List<EffectInstance> SeenInstances = [];

    /// <summary>Minor, <c>turns:3</c>; a <c>conditionEnded</c> trigger (holder) runs test.mark.</summary>
    private const string Ender = "test.ev.ender";

    /// <summary>Minor, <c>turns:3</c>; a <c>conditionApplied</c> trigger (holder) runs test.mark.</summary>
    private const string Greeter = "test.ev.greeter";

    /// <summary>A token, <c>charges:1 {on: unitMoved, fallback: turns:3}</c>; a <c>unitMoved</c> trigger (holder) runs test.mark.</summary>
    private const string Payoff = "test.ev.payoff";

    /// <summary>A token, <c>charges:1 {on: conditionApplied, fallback: turns:2}</c> (final-review fix F6).</summary>
    private const string Greeted = "test.ev.greeted";

    /// <summary>Minor, <c>turns:3</c>; a priority-0 <c>unitMoved</c> trigger (holder) applies <see cref="Hush"/> to its holder.</summary>
    private const string Husher = "test.ev.husher";

    /// <summary>Minor, <c>turns:3</c>; suppresses <see cref="Chatter"/>'s triggers.</summary>
    private const string Hush = "test.ev.hush";

    /// <summary>Minor, <c>turns:3</c>; a priority-1 <c>unitMoved</c> trigger (holder) runs test.mark.</summary>
    private const string Chatter = "test.ev.chatter";

    private static readonly string[] ExtraConditions =
    [
        $$$$"""{"id": "{{{{Greeted}}}}", "polarity": "token", "intensity": {"kind": "charges"}, "duration": [{"charges": {"count": 1, "on": "conditionApplied", "fallback": {"turns": 2}}}]}""",
        $$"""{"id": "{{Husher}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 3}], "triggers": [{"on": "unitMoved", "scope": "holder", "priority": 0, "do": [{"applyEffect": "{{Hush}}", "to": "holder"}]}]}""",
        $$"""{"id": "{{Hush}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 3}], "relations": [{"kind": "suppress", "target": {"condition": "{{Chatter}}"}, "parts": ["triggers"]}]}""",
        $$"""{"id": "{{Chatter}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 3}], "triggers": [{"on": "unitMoved", "scope": "holder", "priority": 1, "do": [{"hook": "test.mark"}]}]}""",
        $$"""{"id": "{{Ender}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 3}], "triggers": [{"on": "conditionEnded", "scope": "holder", "do": [{"hook": "test.mark"}]}]}""",
        $$"""{"id": "{{Greeter}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 3}], "triggers": [{"on": "conditionApplied", "scope": "holder", "do": [{"hook": "test.mark"}]}]}""",
        $$$$"""{"id": "{{{{Payoff}}}}", "polarity": "token", "intensity": {"kind": "charges"}, "duration": [{"charges": {"count": 1, "on": "unitMoved", "fallback": {"turns": 3}}}], "triggers": [{"on": "unitMoved", "scope": "holder", "do": [{"hook": "test.mark"}]}]}""",
    ];

    private static readonly string[] TriggerEffects =
    [
        Trigger("t.applied", "conditionApplied", "holder", "test.mark"),
        Trigger("t.ended.kill", "conditionEnded", "any", "test.kill", "3"),
        Trigger("t.start.kill", "turnStarted", "holder", "test.kill", "3"),
        Trigger("t.move.token", "unitMoved", "holder", "test.insert", Token),
        """{"id": "t.loop", "kind": "trait", "triggers": [{"on": "conditionApplied", "scope": "holder", "do": [{"hook": "test.end_applied"}]}, {"on": "conditionEnded", "scope": "holder", "do": [{"hook": "test.reapply"}]}]}""",
        """{"id": "t.two", "kind": "trait", "triggers": [{"on": "unitMoved", "scope": "holder", "do": [{"hook": "test.bump"}, {"hook": "test.record"}]}]}""",
    ];

    private static readonly HookRegistry Hooks = HookRegistry.Core
        .With("test.mark", ctx => ctx.State)
        .With("test.kill", ctx => Kill(ctx, new UnitId(int.Parse(ctx.Args[0], CultureInfo.InvariantCulture))))
        .With("test.insert", ctx => Emitting(ctx, Conditions.Insert(
            ctx.Rules, ctx.State, ctx.Args[0], ctx.Instance.Holder, new EffectSource(ctx.Instance.Holder), ConditionInsert.None)))
        .With("test.end_applied", ctx => Emitting(ctx, Conditions.End(
            ctx.Rules, ctx.State, ((ConditionApplied)ctx.Event).Seq, ConditionEndReason.Ended)))
        .With("test.reapply", ctx =>
        {
            var ended = (ConditionEnded)ctx.Event;
            return Emitting(ctx, Conditions.Insert(
                ctx.Rules, ctx.State, ended.ConditionId, ended.Holder, new EffectSource(ended.Holder), ConditionInsert.None));
        })
        .With("test.bump", ctx => ctx.State with
        {
            Effects = [.. ctx.State.Effects.Select(e => e.Seq == ctx.Instance.Seq ? e with { Source = EffectSource.Environment } : e)],
        })
        .With("test.record", ctx =>
        {
            SeenInstances.Add(ctx.Instance);
            return ctx.State;
        });

    private static readonly RulesContext EventRules = RulesContext.Create(
        Load([.. EffectRecords, .. TriggerEffects], [.. Records, .. ExtraConditions]),
        hooks: Hooks);

    // --- The driver ---

    // The hero P1 and companion P2 (party), enemies E3 and E4 (12 HP), seed 7; in a fight held before round 1 in the
    // given order, or out of combat with no order.
    private static GameState Units(UnitId[]? order = null)
    {
        var s = GameState.Create(
            GridMap.Parse(".......", ".......", "......."),
            [
                new Unit(P1, new GridPos(0, 1), Faction.Party, [], Fixtures.Stats, FullHp),
                new Unit(P2, new GridPos(2, 1), Faction.Party, [], Fixtures.Stats, FullHp),
                new Unit(E3, new GridPos(4, 1), Faction.Enemy, [], EnemyStats, 12),
                new Unit(E4, new GridPos(6, 1), Faction.Enemy, [], EnemyStats, 12),
            ],
            7,
            hero: P1);
        return order is null ? s : s with { Combat = new CombatState([.. order], 0, 1, BeforeRound1: true) };
    }

    // A fight being played: round 1 starts on construction; End ends the current turn through the engine.
    private sealed class Play
    {
        public Play(GameState held)
        {
            var (events, s) = Turns.BeginRound1(EventRules, held);
            S = s;
            Steps.Add(events);
        }

        public GameState S { get; private set; }

        public List<ImmutableArray<GameEvent>> Steps { get; } = [];

        public ImmutableArray<GameEvent> Last => Steps[^1];

        public Play End()
        {
            var r = Engine.Apply(S, new EndTurnCommand(S.Combat!.CurrentUnit), EventRules);
            Assert.True(r.Ok, r.Error.ToString());
            S = r.State;
            Steps.Add(r.Events);
            return this;
        }

        public Play Do(Func<GameState, GameState> change)
        {
            S = change(S);
            return this;
        }
    }

    private static (ImmutableArray<GameEvent> Events, GameState Next) Insert(GameState s, string id, UnitId holder, UnitId? source) =>
        Conditions.Insert(EventRules, s, id, holder, new EffectSource(source), ConditionInsert.None);

    private static GameState Give(GameState s, UnitId unit, string effect) => Effects.Apply(s, effect, unit, new EffectSource(unit));

    private static (GameState State, ImmutableArray<GameEvent> Events) Dispatch(GameState s, params GameEvent[] events) =>
        TriggerDispatch.Run(EventRules, s, [.. events]);

    private static UnitMoved Moved(GameState s, UnitId unit)
    {
        var at = s.FindUnit(unit)!.Pos;
        return new UnitMoved(unit, at, at);
    }

    private static long Seq(GameState s, string id, UnitId holder) =>
        Assert.Single(s.Effects, e => e.EffectId == id && e.Holder == holder).Seq;

    // --- Rule events (plan call 12) ---

    [Fact]
    public void A_conditionApplied_trigger_fires_for_its_holder_only()
    {
        var s = Give(Units(), E3, "t.applied");
        long watch = s.Effects[^1].Seq;

        var (other, onE4) = Insert(s, Slow, E4, P1);
        Assert.Equal(other.ToArray(), Dispatch(onE4, [.. other]).Events.ToArray());

        var (mine, onE3) = Insert(s, Slow, E3, P1);
        Assert.Equal([.. mine, new HookFired("test.mark", watch)], Dispatch(onE3, [.. mine]).Events.ToArray());

        // A condition's own conditionApplied trigger fires: the instance is there when its event is processed.
        var (greeted, withGreeter) = Insert(Units(), Greeter, E4, P1);
        long greeter = Seq(withGreeter, Greeter, E4);
        Assert.Equal([.. greeted, new HookFired("test.mark", greeter)], Dispatch(withGreeter, [.. greeted]).Events.ToArray());
    }

    [Fact]
    public void A_conditionEnded_trigger_fires_and_its_own_never_does()
    {
        var s = Insert(Units(), Ender, E3, P1).Next;
        long ender = Seq(s, Ender, E3);
        s = Insert(s, Slow, E3, P1).Next;
        long slow = Seq(s, Slow, E3);

        var (slowEnded, afterSlow) = Conditions.End(EventRules, s, slow, ConditionEndReason.Expired);
        Assert.Equal([.. slowEnded, new HookFired("test.mark", ender)], Dispatch(afterSlow, [.. slowEnded]).Events.ToArray());

        var (enderEnded, afterEnder) = Conditions.End(EventRules, afterSlow, ender, ConditionEndReason.Expired);
        Assert.Equal(enderEnded.ToArray(), Dispatch(afterEnder, [.. enderEnded]).Events.ToArray());
    }

    [Fact]
    public void A_self_reapplying_pair_hits_the_firing_bound()
    {
        var s = Give(Units(), P1, "t.loop");
        var (applied, next) = Insert(s, Slow, P1, E3);

        Assert.Throws<TriggerLoopException>(() => Dispatch(next, [.. applied]));
    }

    // --- The win guards (plan call 21) ---

    // E4 dies in P1's turn; a window on P1 from E4 ends at the round end, and P1's conditionEnded trigger (scope any)
    // kills E3, the last enemy. Returns the play in E3's turn.
    private static (Play Play, long Mark, long Kill) RoundEndWin()
    {
        var held = Give(Units([P1, E3, E4]), P1, "t.ended.kill");
        long kill = held.Effects[^1].Seq;
        held = Insert(held, MarkEnd, P1, E4).Next;
        long mark = Seq(held, MarkEnd, P1);
        var play = new Play(held).Do(s => Harm.Deal(EventRules, s, E4, Lethal).Next).End();
        Assert.Equal(E3, play.S.Combat!.CurrentUnit);
        return (play, mark, kill);
    }

    [Fact]
    public void A_win_in_a_round_end_trigger_starts_no_next_turn()
    {
        var (play, mark, kill) = RoundEndWin();

        play.End();

        var events = play.Last;
        Assert.Equal(
            [
                typeof(TurnEnded), typeof(ConditionEnded), typeof(HookFired), typeof(DamageDealt), typeof(UnitDied),
                typeof(CombatEnded),
            ],
            events.Select(e => e.GetType()).ToArray());
        Assert.Equal(new TurnEnded(E3), events[0]);
        Assert.Equal(new ConditionEnded(mark, MarkEnd, P1, ConditionEndReason.SourceGone), events[1]);
        Assert.Equal(new HookFired("test.kill", kill), events[2]);
        Assert.Equal(E3, ((UnitDied)events[4]).Unit);
        Assert.Null(play.S.Combat);
    }

    [Fact]
    public void A_win_in_a_round_end_trigger_through_Advance_leaves_the_turn_vacated_and_unwrapped()
    {
        var (play, mark, kill) = RoundEndWin();

        var (events, s) = Turns.Advance(EventRules, play.S);

        Assert.Equal(
            [typeof(TurnEnded), typeof(ConditionEnded), typeof(HookFired), typeof(DamageDealt), typeof(UnitDied)],
            events.Select(e => e.GetType()).ToArray());
        Assert.Equal(new ConditionEnded(mark, MarkEnd, P1, ConditionEndReason.SourceGone), events[1]);
        Assert.Equal(new HookFired("test.kill", kill), events[2]);
        var combat = Assert.IsType<CombatState>(s.Combat);
        Assert.Equal([P1], combat.Order.ToArray());
        Assert.True(combat.TurnVacated);
        Assert.Equal(combat.Order.Length, combat.Current);
        Assert.Equal(1, combat.Round);
        Assert.Null(s.Ended);
    }

    [Fact]
    public void A_win_in_a_turnStarted_trigger_costs_no_turn_start()
    {
        // P2 holds a hostile Stun; its turnStarted trigger kills E3, the last enemy (E4 is already dead), before the
        // lost-turn check.
        var held = Harm.Deal(EventRules, Units([P1, P2, E3]), E4, Lethal).Next;
        held = Insert(held, Stun, P2, E3).Next;
        held = Give(held, P2, "t.start.kill");

        var play = new Play(held).End();

        Assert.DoesNotContain(play.Last, e => e is TurnStartLost);
        Assert.Contains(play.Last, e => e is UnitDied d && d.Unit == E3);
        Assert.Equal(new CombatEnded(CombatEndReason.Win), play.Last[^1]);
        Assert.Equal(0, play.S.FindUnit(P2)!.HardTurnsLostThisFight);
    }

    // --- Event-driven ends (plan call 11) ---

    [Fact]
    public void A_charge_is_spent_on_its_holders_event_only()
    {
        var s = Insert(Units(), Token, E3, P1).Next;
        long token = Seq(s, Token, E3);

        var (other, otherEvents) = Dispatch(s, Moved(s, E4));
        Assert.Equal([Moved(s, E4)], otherEvents.ToArray());
        Assert.Equal(1, Assert.Single(other.Effects).Condition!.Charges);

        var (mine, mineEvents) = Dispatch(s, Moved(s, E3));
        Assert.Equal([Moved(s, E3), new ConditionEnded(token, Token, E3, ConditionEndReason.Consumed)], mineEvents.ToArray());
        Assert.Empty(mine.Effects);
    }

    [Fact]
    public void A_trigger_term_ends_Triggered()
    {
        var s = Insert(Units(), Trig, E3, P1).Next;
        long trig = Seq(s, Trig, E3);

        var (next, events) = Dispatch(s, Moved(s, E3));

        Assert.Equal([Moved(s, E3), new ConditionEnded(trig, Trig, E3, ConditionEndReason.Triggered)], events.ToArray());
        Assert.Empty(next.Effects);
    }

    [Fact]
    public void The_tokens_own_payoff_trigger_fires_before_its_charge_is_spent()
    {
        var s = Insert(Units(), Payoff, E3, P1).Next;
        long payoff = Seq(s, Payoff, E3);

        var (_, events) = Dispatch(s, Moved(s, E3));

        Assert.Equal(
            [Moved(s, E3), new HookFired("test.mark", payoff), new ConditionEnded(payoff, Payoff, E3, ConditionEndReason.Consumed)],
            events.ToArray());
    }

    [Fact]
    public void An_instance_applied_by_a_unitMoved_firing_keeps_its_charge()
    {
        var s = Give(Units(), E3, "t.move.token");
        long trigger = s.Effects[^1].Seq;
        long token = s.NextEffectSeq;

        var (next, events) = Dispatch(s, Moved(s, E3));

        Assert.Equal(
            [Moved(s, E3), new HookFired("test.insert", trigger), new ConditionApplied(token, Token, E3, new EffectSource(E3), 1, true)],
            events.ToArray());
        Assert.Equal(1, Assert.Single(next.Effects, e => e.Seq == token).Condition!.Charges);
    }

    [Fact]
    public void An_instance_born_later_in_the_queue_ignores_earlier_events()
    {
        // As an ability whose push moved the target before it applied the token: both events are in one command's list.
        var (applied, s) = Insert(Units(), Token, E3, P1);
        long token = Seq(s, Token, E3);
        var born = Assert.Single(applied);

        var (kept, keptEvents) = Dispatch(s, Moved(s, E3), born);
        Assert.Equal([Moved(s, E3), born], keptEvents.ToArray());
        Assert.Equal(1, Assert.Single(kept.Effects).Condition!.Charges);

        // An event queued after it spends the charge.
        var (spent, spentEvents) = Dispatch(s, born, Moved(s, E3));
        Assert.Equal([born, Moved(s, E3), new ConditionEnded(token, Token, E3, ConditionEndReason.Consumed)], spentEvents.ToArray());
        Assert.Empty(spent.Effects);
    }

    // --- The birth rule recognises replacements (final-review fix F6) ---

    [Fact]
    public void A_refreshed_conditionApplied_token_keeps_its_charge_on_its_own_refresh()
    {
        var s = Insert(Units(), Greeted, E3, P1).Next;

        // A refresh with a later fallback replaces it under CO 6.3: a fresh seq, ConditionApplied with New: false.
        long fresh = s.NextEffectSeq;
        var refresh = new ConditionApplication(
            Greeted, E3, new EffectSource(P1), ConditionEntry.SkillAction,
            Duration: [new DurationTerm.Charges(1, "conditionApplied", new DurationTerm.Turns(3))]);
        var (applied, refreshed) = Conditions.Apply(EventRules, s, refresh);
        Assert.Equal([new ConditionApplied(fresh, Greeted, E3, new EffectSource(P1), 1, false)], applied.ToArray());

        var (next, events) = Dispatch(refreshed, [.. applied]);
        Assert.Equal(applied.ToArray(), events.ToArray());
        Assert.Equal(1, Assert.Single(next.Effects, e => e.Seq == fresh).Condition!.Charges);
    }

    [Fact]
    public void A_refresh_after_an_earlier_unitMoved_keeps_its_unitMoved_charge()
    {
        // The held token has counted a turn, so a fresh one (fallback turns:3) ends later and replaces it.
        var s = Insert(Units(), Token, E3, P1).Next;
        var held = Assert.Single(s.Effects);
        s = s with { Effects = [held with { Condition = held.Condition! with { TurnsCounted = 1 } }] };
        long fresh = s.NextEffectSeq;
        var (applied, refreshed) = Conditions.Apply(
            EventRules, s, new ConditionApplication(Token, E3, new EffectSource(P1), ConditionEntry.SkillAction));
        var replaced = Assert.Single(applied);
        Assert.Equal(new ConditionApplied(fresh, Token, E3, new EffectSource(P1), 1, false), replaced);

        // As an ability whose push moved the target before it refreshed the token: the move does not spend the charge.
        var (kept, keptEvents) = Dispatch(refreshed, Moved(s, E3), replaced);
        Assert.Equal([Moved(s, E3), replaced], keptEvents.ToArray());
        Assert.Equal(1, Assert.Single(kept.Effects).Condition!.Charges);

        // An event queued after it spends the charge.
        var (spent, spentEvents) = Dispatch(refreshed, replaced, Moved(s, E3));
        Assert.Equal([replaced, Moved(s, E3), new ConditionEnded(fresh, Token, E3, ConditionEndReason.Consumed)], spentEvents.ToArray());
        Assert.Empty(spent.Effects);
    }

    [Fact]
    public void A_raise_is_never_answered_by_the_instance_it_raised()
    {
        // A raise keeps the seq and emits ConditionApplied with New: false. Born and raised in one command, the token
        // answers neither event; a later conditionApplied on its holder spends the charge.
        var (applied, s) = Insert(Units(), Greeted, E3, P1);
        var born = Assert.IsType<ConditionApplied>(Assert.Single(applied));
        var raise = born with { New = false };
        var (kept, _) = Dispatch(s, born, raise);
        Assert.Equal(1, Assert.Single(kept.Effects).Condition!.Charges);

        // Raised in this command (born earlier): its raise is its first ConditionApplied here, so it answers only later
        // events.
        Assert.Equal(1, Assert.Single(Dispatch(s, raise).State.Effects).Condition!.Charges);
        var other = new ConditionApplied(99, Slow, E3, new EffectSource(P1), 1, true);
        var (spent, events) = Dispatch(s, raise, other);
        Assert.Equal(new ConditionEnded(born.Seq, Greeted, E3, ConditionEndReason.Consumed), events[^1]);
        Assert.Empty(spent.Effects);
    }

    // --- Suppression is re-checked at each firing (final-review fix F7) ---

    [Fact]
    public void A_trigger_suppressed_by_an_earlier_firing_on_the_same_event_does_not_fire()
    {
        var s = Insert(Insert(Units(), Husher, E3, P1).Next, Chatter, E3, P1).Next;
        long chatter = Seq(s, Chatter, E3);

        var (next, events) = Dispatch(s, Moved(s, E3));

        Assert.True(next.Effects.Any(e => e.EffectId == Hush && e.Holder == E3));
        Assert.DoesNotContain(new HookFired("test.mark", chatter), events);

        // Unsuppressed, it fires.
        var lone = Insert(Units(), Chatter, E3, P1).Next;
        var (_, alone) = Dispatch(lone, Moved(s, E3));
        Assert.Contains(new HookFired("test.mark", Seq(lone, Chatter, E3)), alone);
    }

    // --- Stale context (plan call 23) ---

    [Fact]
    public void A_second_action_reads_the_current_instance()
    {
        SeenInstances.Clear();
        var s = Give(Units(), E3, "t.two");
        long two = s.Effects[^1].Seq;

        Dispatch(s, Moved(s, E3));

        var seen = Assert.Single(SeenInstances);
        Assert.Equal(two, seen.Seq);
        Assert.Equal(EffectSource.Environment, seen.Source);
    }

    // --- Helpers ---

    // A trait with one trigger on `on` (scope `scope`) running `hook` with `args`.
    private static string Trigger(string id, string on, string scope, string hook, params string[] args) =>
        $$"""{"id": "{{id}}", "kind": "trait", "triggers": [{"on": "{{on}}", "scope": "{{scope}}", "do": [{"hook": "{{hook}}", "args": [{{string.Join(", ", args.Select(a => "\"" + a + "\""))}}]}]}]}""";

    private static GameState Emitting(HookContext ctx, (ImmutableArray<GameEvent> Events, GameState Next) result)
    {
        foreach (var e in result.Events)
        {
            ctx.Emit(e);
        }

        return result.Next;
    }

    private static GameState Kill(HookContext ctx, UnitId target)
    {
        var (harm, next) = Harm.Deal(ctx.Rules, ctx.State, target, Lethal);
        foreach (var e in harm.Events)
        {
            ctx.Emit(e);
        }

        return next;
    }
}
