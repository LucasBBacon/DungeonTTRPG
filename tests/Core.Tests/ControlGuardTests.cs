using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.ConditionFixtures;
using static Dungeon.Core.Tests.Fixtures;

namespace Dungeon.Core.Tests;

// The classes share their names with their namespaces, so name them explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// The CO 7.2 control guards at pipeline step 2 (M1-12b Task 5; plan calls 13, 14, 15 and 22; owner ruling 4): Steeled,
/// hard exclusivity, the depth gates, the composite lockout and its mark, composure, the guard order, the <c>denies</c>
/// load checks and <c>denies</c> in <c>Payable</c>.
/// </summary>
public class ControlGuardTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId P2 = new(2);
    private static readonly UnitId E3 = new(3);
    private static readonly UnitId E4 = new(4);
    private static readonly UnitId Gone = new(9);

    private const long Unbeatable = 1000;

    private static readonly ConditionInsert Marked = new(MarkedHard: true);

    // The hero P1 and P2 (party), enemies E3 and E4 (Standard), seed 7, out of combat on a three-floor route.
    private static GameState Calm(int floor = 1) =>
        GameState.Create(
            GridMap.Parse(".......", ".......", "......."),
            [
                new Unit(P1, new GridPos(0, 1), Faction.Party, [], Fixtures.Stats, FullHp),
                new Unit(P2, new GridPos(2, 1), Faction.Party, [], Fixtures.Stats, FullHp),
                new Unit(E3, new GridPos(4, 1), Faction.Enemy, [], EnemyStats, 12),
                new Unit(E4, new GridPos(6, 1), Faction.Enemy, [], EnemyStats, 12),
            ],
            7,
            RunConfig.M1 with { RouteFloorCount = 3 },
            hero: P1) with
        {
            Floor = floor,
        };

    // As Calm, in round 1 with the order [P1, P2, E3, E4], the given slot holding the turn, in its Act phase (phase 5).
    private static GameState Fight(int floor = 1, int current = 0) =>
        Calm(floor) with { Combat = new CombatState([P1, P2, E3, E4], current, 1), Step = ClockStep.Act, Phase = 5 };

    // As Calm, the fight held before round 1 in the given order.
    private static GameState Held(int floor, params UnitId[] order) =>
        Calm(floor) with { Combat = new CombatState([.. order], 0, 1, BeforeRound1: true) };

    private static ConditionApplication App(
        string id, UnitId target, UnitId? source, long? difficulty = null, ImmutableArray<DurationTerm>? duration = null,
        Faction? sourceFaction = null) =>
        new(id, target, new EffectSource(source), ConditionEntry.SkillAction, Duration: duration, RecordedDifficulty: difficulty,
            SourceFaction: sourceFaction);

    // Runs the application through Apply, checking that Would predicted it and that a resist changed nothing.
    private static (ImmutableArray<GameEvent> Events, GameState Next, ConditionOutcome Outcome) Apply(
        GameState s, ConditionApplication app, RulesContext? rules = null)
    {
        rules ??= Rules;
        var outcome = Conditions.Would(rules, s, app);
        var (events, next) = Conditions.Apply(rules, s, app);
        Assert.Equal(outcome.Kind, Conditions.Run(rules, s, app).Outcome.Kind);
        if (outcome.Kind == ConditionOutcomeKind.Resisted)
        {
            Assert.Equal<GameEvent>([new ConditionResisted(app.ConditionId, app.Target, app.Source, outcome.Reason!.Value)], events.ToArray());
            Assert.Equal(s.Effects.ToArray(), next.Effects.ToArray());
        }

        return (events, next, outcome);
    }

    private static ConditionResistReason? Reason(GameState s, ConditionApplication app) => Apply(s, app).Outcome.Reason;

    private static GameState Insert(GameState s, string id, UnitId holder, UnitId? source, ConditionInsert? options = null) =>
        Conditions.Insert(Rules, s, id, holder, new EffectSource(source), options ?? ConditionInsert.None).Next;

    private static EffectInstance Only(GameState s, string id, UnitId holder) =>
        Assert.Single(s.Effects, e => e.EffectId == id && e.Holder == holder);

    private static bool Holds(GameState s, string id, UnitId holder) => s.Effects.Any(e => e.EffectId == id && e.Holder == holder);

    private static GameState Ranked(GameState s, UnitId unit, UnitRank rank)
    {
        var u = s.FindUnit(unit)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), u with { Rank = rank }) };
    }

    private static GameState Lost(GameState s, UnitId unit, int count)
    {
        var u = s.FindUnit(unit)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), u with { HardTurnsLostThisFight = count }) };
    }

    // A fight being played: round 1 starts on construction; End ends the current turn through the engine; every
    // command's events are kept.
    private sealed class Play
    {
        private readonly RulesContext _rules;

        public Play(GameState held, RulesContext? rules = null)
        {
            _rules = rules ?? Rules;
            var (events, s) = Turns.BeginRound1(_rules, held);
            S = s;
            Last = events;
        }

        public GameState S { get; private set; }

        public ImmutableArray<GameEvent> Last { get; private set; }

        public UnitId Current => S.Combat!.CurrentUnit;

        public Play End()
        {
            var r = Engine.Apply(S, new EndTurnCommand(S.Combat!.CurrentUnit), _rules);
            Assert.True(r.Ok, r.Error.ToString());
            S = r.State;
            Last = r.Events;
            return this;
        }

        public Play Insert(string id, UnitId holder, UnitId? source, ConditionInsert? options = null)
        {
            S = Conditions.Insert(_rules, S, id, holder, new EffectSource(source), options ?? ConditionInsert.None).Next;
            return this;
        }

        public ConditionOutcome Apply(ConditionApplication app)
        {
            var (events, next, outcome) = ControlGuardTests.Apply(S, app, _rules);
            S = next;
            Last = events;
            return outcome;
        }

        public ConditionOutcome Would(ConditionApplication app) => Conditions.Would(_rules, S, app);

        public Play Do(Func<GameState, GameState> change)
        {
            S = change(S);
            return this;
        }

        public long Seq(string id, UnitId holder) => Only(S, id, holder).Seq;

        public ConditionState State(string id, UnitId holder) => Only(S, id, holder).Condition!;

        public bool Holds(string id, UnitId holder) => ControlGuardTests.Holds(S, id, holder);
    }

    // --- Steeled ---

    [Fact]
    public void Steeled_resists_Stun_and_a_lockout_completer_but_not_Daze()
    {
        var s = Insert(Fight(floor: 3), Conditions.SteeledId, E3, E3);
        Assert.Equal(ConditionResistReason.Steeled, Reason(s, App(Stun, E3, P1)));

        var nauseous = Insert(s, Nausea, E3, P1);
        Assert.True(Guards.CompletesLockout(Rules, nauseous, E3, Rules.Condition(Distract)));
        Assert.Equal(ConditionResistReason.Steeled, Reason(nauseous, App(Distract, E3, P1)));

        Assert.Equal(ConditionOutcomeKind.Applied, Apply(s, App(Daze, E3, P1)).Outcome.Kind);
        Assert.Equal(ConditionOutcomeKind.Applied, Apply(nauseous, App(Daze, E3, P1)).Outcome.Kind);
    }

    [Fact]
    public void The_Steeled_window_holds_at_the_next_turn_start_and_lapses_after_its_turn_end()
    {
        // A stun on E3 ends at its first turn end: Steeled from then until the end of its next turn-end step.
        var play = new Play(Insert(Held(3, P1, E3), Stun, E3, P1));
        play.End().End();
        Assert.True(play.Holds(Conditions.SteeledId, E3));
        Assert.Equal(ConditionResistReason.Steeled, play.Would(App(Stun, E3, P1)).Reason);

        // At E3's next turn start and in its Act phase it still holds.
        play.End();
        Assert.Equal(E3, play.Current);
        Assert.True(play.Holds(Conditions.SteeledId, E3));
        Assert.Equal(ConditionResistReason.Steeled, play.Would(App(Stun, E3, P1)).Reason);

        // After that turn's end step it has lapsed, and the stun lands.
        play.End();
        Assert.False(play.Holds(Conditions.SteeledId, E3));
        Assert.Equal(ConditionOutcomeKind.Applied, play.Apply(App(Stun, E3, P1)).Kind);
    }

    // --- Exclusivity (CO 6.6) ---

    [Fact]
    public void Stun_on_a_Stunned_Surprised_or_marked_unit_is_AlreadyControlled()
    {
        var s = Fight(floor: 3);
        foreach (var held in new[] { Insert(s, Stun, E3, P1), Insert(s, Surprised, E3, P1), Insert(s, Nausea, E3, P1, Marked) })
        {
            Assert.True(Guards.HoldsControl(Rules, held, E3));
            Assert.Equal(ConditionResistReason.AlreadyControlled, Reason(held, App(Stun, E3, P1)));
            Assert.Equal(ConditionResistReason.AlreadyControlled, Reason(held, App(Tied, E3, P1)));
        }

        Assert.False(Guards.HoldsControl(Rules, s, E3));
        Assert.False(Guards.HoldsControl(Rules, Insert(s, Nausea, E3, P1), E3));

        // A lockout completer is hard-like, so a stunned unit refuses it too.
        var both = Insert(Insert(s, Stun, E3, P1), Nausea, E3, P1);
        Assert.Equal(ConditionResistReason.AlreadyControlled, Reason(both, App(Distract, E3, P1)));
    }

    [Fact]
    public void Daze_on_a_Stunned_unit_lands()
    {
        var s = Insert(Fight(floor: 3), Stun, E3, P1);
        Assert.Equal(ConditionOutcomeKind.Applied, Apply(s, App(Daze, E3, P1)).Outcome.Kind);
        Assert.Equal(ConditionOutcomeKind.Applied, Apply(s, App(Nausea, E3, P1)).Outcome.Kind);
    }

    // --- The depth gates ---

    [Fact]
    public void The_depth_gate_by_floor_and_rank()
    {
        Assert.True(Guards.DepthGateBlocks(1, UnitRank.Boss));
        Assert.True(Guards.DepthGateBlocks(2, UnitRank.Standard));
        Assert.True(Guards.DepthGateBlocks(2, UnitRank.Minion));
        Assert.False(Guards.DepthGateBlocks(2, UnitRank.Elite));
        Assert.False(Guards.DepthGateBlocks(2, UnitRank.Boss));
        Assert.True(Guards.DepthGateBlocks(2, null));
        Assert.False(Guards.DepthGateBlocks(3, UnitRank.Minion));
        Assert.False(Guards.DepthGateBlocks(3, null));

        foreach (var rank in new[] { UnitRank.Minion, UnitRank.Standard, UnitRank.Elite, UnitRank.Boss })
        {
            Assert.Equal(ConditionResistReason.DepthGate, Reason(Ranked(Fight(floor: 1), E3, rank), App(Stun, P1, E3)));
            ConditionResistReason? floor2 = rank is UnitRank.Elite or UnitRank.Boss ? null : ConditionResistReason.DepthGate;
            Assert.Equal(floor2, Reason(Ranked(Fight(floor: 2), E3, rank), App(Stun, P1, E3)));
            Assert.Null(Reason(Ranked(Fight(floor: 3), E3, rank), App(Stun, P1, E3)));
        }

        // The environment is gated on floors 1 and 2; a gone source counts as Standard.
        Assert.Equal(ConditionResistReason.DepthGate, Reason(Fight(floor: 1), App(Stun, P1, null)));
        Assert.Equal(ConditionResistReason.DepthGate, Reason(Fight(floor: 2), App(Stun, P1, null)));
        Assert.Null(Reason(Fight(floor: 3), App(Stun, P1, null)));
        Assert.Equal(ConditionResistReason.DepthGate, Reason(Fight(floor: 2), App(Stun, P1, Gone, sourceFaction: Faction.Enemy)));
        Assert.Null(Reason(Fight(floor: 3), App(Stun, P1, Gone, sourceFaction: Faction.Enemy)));

        // Non-hard control is never gated.
        Assert.Null(Reason(Fight(floor: 1), App(Daze, P1, E3)));
    }

    [Fact]
    public void Enemy_on_enemy_and_ally_on_party_are_ungated()
    {
        var s = Fight(floor: 1);
        Assert.Null(Reason(s, App(Stun, E3, E4)));
        Assert.Null(Reason(s, App(Stun, E3, P1)));
        Assert.Null(Reason(s, App(Stun, P1, P2)));
        Assert.Null(Reason(s, App(Stun, P1, Gone, sourceFaction: Faction.Party)));
    }

    // --- The composite lockout (owner ruling 4) ---

    [Fact]
    public void Nausea_plus_distract_is_a_lockout_marked_for_life()
    {
        var s = Apply(Fight(floor: 3), App(Nausea, E3, P1)).Next;
        Assert.False(Only(s, Nausea, E3).Condition!.MarkedHard);
        Assert.True(Guards.CompletesLockout(Rules, s, E3, Rules.Condition(Distract)));

        var (_, locked, outcome) = Apply(s, App(Distract, E3, P1));
        Assert.Equal(ConditionOutcomeKind.Applied, outcome.Kind);
        var distract = Only(locked, Distract, E3);
        Assert.True(distract.Condition!.MarkedHard);
        Assert.False(distract.Condition.OwnTurn);
        Assert.False(Only(locked, Nausea, E3).Condition!.MarkedHard);
        Assert.True(Guards.HoldsControl(Rules, locked, E3));

        // Without the incoming instance the set already denies both parts, so nothing more completes it.
        Assert.False(Guards.CompletesLockout(Rules, locked, E3, Rules.Condition(Nausea)));

        // For life: the mark stays when the other part ends, and its end grants Steeled.
        var (_, after) = Conditions.End(Rules, locked, Only(locked, Nausea, E3).Seq, ConditionEndReason.Expired);
        Assert.True(Only(after, Distract, E3).Condition!.MarkedHard);
        var (ended, _) = Conditions.End(Rules, after, distract.Seq, ConditionEndReason.Expired);
        Assert.Contains(ended, e => e is ConditionApplied { ConditionId: Conditions.SteeledId });

        // Applied in the holder's own Act phase, the marked part is stamped own-turn (CO 5.2).
        var own = Apply(Apply(Fight(floor: 3, current: 2), App(Nausea, E3, P1)).Next, App(Distract, E3, P1)).Next;
        Assert.True(Only(own, Distract, E3).Condition!.MarkedHard);
        Assert.True(Only(own, Distract, E3).Condition!.OwnTurn);
    }

    [Fact]
    public void Daze_plus_distract_is_no_lockout()
    {
        var s = Apply(Fight(floor: 3), App(Daze, E3, P1)).Next;
        Assert.False(Guards.CompletesLockout(Rules, s, E3, Rules.Condition(Distract)));
        Assert.False(Guards.CompletesLockout(Rules, s, E3, Rules.Condition(Nausea)));
        var next = Apply(s, App(Distract, E3, P1)).Next;
        Assert.False(Only(next, Distract, E3).Condition!.MarkedHard);
        Assert.False(Guards.HoldsControl(Rules, next, E3));

        // So a Steeled or Stunned unit still takes it.
        Assert.Null(Reason(Insert(s, Conditions.SteeledId, E3, E3), App(Distract, E3, P1)));
        Assert.Null(Reason(Insert(s, Stun, E3, P1), App(Distract, E3, P1)));
    }

    [Fact]
    public void A_window_ending_before_the_next_turn_end_is_not_counted()
    {
        // P1's Act in the order [P1, P2, E3, E4]: P2's turn start and turn end come before E3's turn end, E4's after.
        var s = Fight(floor: 3);
        ImmutableArray<DurationTerm> start = [new DurationTerm.UntilSourceTurnStart()];
        ImmutableArray<DurationTerm> end = [new DurationTerm.UntilSourceTurnEnd()];

        foreach (var terms in new[] { start, end })
        {
            var early = Insert(s, Nausea, E3, P2, new ConditionInsert(Duration: terms));
            Assert.False(Guards.CompletesLockout(Rules, early, E3, Rules.Condition(Distract)));
            Assert.False(Only(Apply(early, App(Distract, E3, P1)).Next, Distract, E3).Condition!.MarkedHard);

            var late = Insert(s, Nausea, E3, E4, new ConditionInsert(Duration: terms));
            Assert.True(Guards.CompletesLockout(Rules, late, E3, Rules.Condition(Distract)));
            Assert.True(Only(Apply(late, App(Distract, E3, P1)).Next, Distract, E3).Condition!.MarkedHard);
        }

        // E3's own untilSourceTurnEnd window ends at its next turn end, so it counts; its untilSourceTurnStart window
        // ends at its turn start, so it does not.
        Assert.True(Guards.CompletesLockout(Rules, Insert(s, Nausea, E3, E3, new ConditionInsert(Duration: end)), E3, Rules.Condition(Distract)));
        Assert.False(Guards.CompletesLockout(Rules, Insert(s, Nausea, E3, E3, new ConditionInsert(Duration: start)), E3, Rules.Condition(Distract)));

        // A window whose source left the order ends at the round end, before E3's next turn end only once past it.
        var gone = Insert(s, Nausea, E3, P2, new ConditionInsert(Duration: start)) with
        {
            Combat = new CombatState([P1, E3, E4], 0, 1),
        };
        Assert.True(Guards.CompletesLockout(Rules, gone, E3, Rules.Condition(Distract)));
        var past = gone with { Combat = new CombatState([P1, E3, E4], 2, 1) };
        Assert.False(Guards.CompletesLockout(Rules, past, E3, Rules.Condition(Distract)));

        // Out of combat every live instance counts.
        var calm = Insert(Calm(3), Nausea, E3, P2, new ConditionInsert(Duration: start));
        Assert.True(Guards.CompletesLockout(Rules, calm, E3, Rules.Condition(Distract)));
    }

    // --- CO 20.2, verbatim cases ---

    [Fact]
    public void A_composite_lockout_counts_toward_the_per_fight_cap_and_is_resisted_from_a_floor_1_monster()
    {
        // From a floor 1 monster the completing part is resisted DepthGate; the first part lands.
        var floor1 = Apply(Fight(floor: 1, current: 2), App(Nausea, P1, E3)).Next;
        Assert.Equal(ConditionResistReason.DepthGate, Reason(floor1, App(Distract, P1, E3)));

        // On floor 3, with one turn start already lost, the lockout costs P1's next turn start: the second, so Unyielding.
        var play = new Play(Lost(Held(3, E3, P1), P1, 1));
        Assert.Equal(E3, play.Current);
        Assert.Equal(ConditionOutcomeKind.Applied, play.Apply(App(Nausea, P1, E3)).Kind);
        Assert.Equal(ConditionOutcomeKind.Applied, play.Apply(App(Distract, P1, E3)).Kind);
        Assert.True(play.State(Distract, P1).MarkedHard);
        long unyielding = play.S.NextEffectSeq;
        play.End();
        Assert.Equal(
            [
                new TurnEnded(E3),
                new TurnStarted(P1, 1),
                new TurnStartLost(P1, 2),
                new ConditionApplied(unyielding, Conditions.UnyieldingId, P1, new EffectSource(P1), 1, true),
            ],
            play.Last.ToArray());
    }

    [Fact]
    public void The_per_fight_cap_counts_a_lockout_but_not_own_turn_hard_Surprised_or_an_allys_hard_condition()
    {
        // A lockout: P1's turn start is lost.
        var lockout = new Play(Held(3, E3, P1));
        lockout.Apply(App(Nausea, P1, E3));
        lockout.Apply(App(Distract, P1, E3));
        lockout.End();
        Assert.Contains(new TurnStartLost(P1, 1), lockout.Last);

        // An own-turn hard condition: a stun on E3 in its own Act phase ends at its turn end, costing nothing.
        var own = new Play(Held(3, E3, P1));
        Assert.Equal(ConditionOutcomeKind.Applied, own.Apply(App(Stun, E3, P1)).Kind);
        Assert.True(own.State(Stun, E3).OwnTurn);
        own.End().End();
        Assert.Equal(E3, own.Current);
        Assert.DoesNotContain(own.Last, e => e is TurnStartLost);
        Assert.Equal(0, own.S.FindUnit(E3)!.HardTurnsLostThisFight);

        // Surprised (engineState) costs nothing.
        var surprised = new Play(Insert(Held(3, P1, E3), Surprised, E3, P1)).End();
        Assert.Equal(E3, surprised.Current);
        Assert.DoesNotContain(surprised.Last, e => e is TurnStartLost);

        // An ally's hard condition costs nothing: P2's stun on P1, applied in E3's turn.
        var ally = new Play(Held(3, E3, P1));
        Assert.Equal(ConditionOutcomeKind.Applied, ally.Apply(App(Stun, P1, P2)).Kind);
        ally.End();
        Assert.Equal(P1, ally.Current);
        Assert.DoesNotContain(ally.Last, e => e is TurnStartLost);
        Assert.Equal(0, ally.S.FindUnit(P1)!.HardTurnsLostThisFight);
    }

    [Fact]
    public void Party_composure_after_Dazed()
    {
        // A Daze on P1 ends at P1's first turn end: composure, from P1 itself.
        var play = new Play(Insert(Held(3, P1, E3), Daze, P1, E3));
        long daze = play.Seq(Daze, P1);
        long composed = play.S.NextEffectSeq;
        play.End();
        Assert.Equal(
            [
                new TurnEnded(P1),
                new ConditionEnded(daze, Daze, P1, ConditionEndReason.Expired),
                new ConditionApplied(composed, Conditions.ComposedId, P1, new EffectSource(P1), 1, true),
                new TurnStarted(E3, 1),
            ],
            play.Last.ToArray());

        // In E3's turn: a hostile Daze and nausea are resisted, as is the environment's; an ally's Daze would land.
        Assert.Equal(ConditionResistReason.Composure, play.Apply(App(Daze, P1, E3)).Reason);
        Assert.Equal(ConditionResistReason.Composure, play.Apply(App(Nausea, P1, E3)).Reason);
        Assert.Equal(ConditionResistReason.Composure, play.Apply(App(Daze, P1, null)).Reason);
        Assert.Equal(ConditionOutcomeKind.Applied, play.Would(App(Daze, P1, P2)).Kind);

        // Still in P1's next turn, until the end of its turn-end step.
        play.End();
        Assert.Equal(P1, play.Current);
        Assert.Equal(ConditionResistReason.Composure, play.Would(App(Daze, P1, E3)).Reason);
        play.End();
        Assert.Contains(new ConditionEnded(composed, Conditions.ComposedId, P1, ConditionEndReason.Expired), play.Last);
        Assert.False(play.Holds(Conditions.ComposedId, P1));
        Assert.Equal(ConditionOutcomeKind.Applied, play.Apply(App(Daze, P1, E3)).Kind);

        // An enemy unit gains no composure.
        var enemy = new Play(Insert(Held(3, P1, E3), Daze, E3, P1)).End().End();
        Assert.Contains(enemy.Last, e => e is ConditionEnded { ConditionId: Daze });
        Assert.False(enemy.Holds(Conditions.ComposedId, E3));

        // A Daze ending out of combat grants none, nor does a combat-end or combat-start end.
        var calm = Insert(Calm(3), Daze, P1, E3);
        Assert.Equal<GameEvent>(
            [new ConditionEnded(Only(calm, Daze, P1).Seq, Daze, P1, ConditionEndReason.Expired)],
            Conditions.End(Rules, calm, Only(calm, Daze, P1).Seq, ConditionEndReason.Expired).Events.ToArray());
        var fight = Insert(Fight(3), Daze, P1, E3);
        foreach (var reason in new[] { ConditionEndReason.CombatEnd, ConditionEndReason.CombatStart })
        {
            Assert.Single(Conditions.End(Rules, fight, Only(fight, Daze, P1).Seq, reason).Events);
        }
    }

    // --- Guard order (Review Focus 4) ---

    [Fact]
    public void A_lockout_completer_on_a_Steeled_unit_reports_Steeled()
    {
        // Steeled comes before exclusivity and the depth gate.
        var e3 = Insert(Insert(Insert(Fight(floor: 3), Conditions.SteeledId, E3, E3), Stun, E3, P1), Nausea, E3, P1);
        Assert.Equal(ConditionResistReason.Steeled, Reason(e3, App(Distract, E3, P1)));
        var p1 = Insert(Insert(Fight(floor: 1, current: 2), Conditions.SteeledId, P1, P1), Nausea, P1, E3);
        Assert.Equal(ConditionResistReason.Steeled, Reason(p1, App(Distract, P1, E3)));
        Assert.Equal(ConditionResistReason.Steeled, Reason(p1, App(Stun, P1, E3)));
    }

    [Fact]
    public void A_lockout_completer_on_an_Unyielding_unit_reports_Unyielding()
    {
        var s = Insert(Insert(Fight(floor: 3), Conditions.UnyieldingId, E3, E3), Nausea, E3, P1);
        Assert.Equal(ConditionResistReason.Unyielding, Reason(s, App(Distract, E3, P1)));

        // One turn-part major at a time: a different one is resisted, a Daze among them.
        Assert.Equal(ConditionResistReason.Unyielding, Reason(s, App(Daze, E3, P1)));
        Assert.Null(Reason(Insert(Fight(floor: 3), Conditions.UnyieldingId, E3, E3), App(Daze, E3, P1)));

        // Composure on an Unyielding holder blocks any source's turn-part major.
        var composed = Insert(Insert(Fight(floor: 3), Conditions.UnyieldingId, E3, E3), Conditions.ComposedId, E3, E3);
        Assert.Equal(ConditionResistReason.Composure, Reason(composed, App(Daze, E3, P1)));
        Assert.Equal(ConditionResistReason.Composure, Reason(composed, App(Daze, E3, E4)));
    }

    [Fact]
    public void A_band_breaking_application_on_a_composed_party_unit_reports_PartyFacing()
    {
        var s = Insert(Fight(floor: 3, current: 2), Conditions.ComposedId, P1, P1);
        Assert.Equal(ConditionResistReason.PartyFacing, Reason(s, App(Grip, P1, E3, difficulty: 10)));
        Assert.Equal(ConditionResistReason.Composure, Reason(s, App(Nausea, P1, E3)));

        // An enemy-facing grip lands on an enemy.
        Assert.Null(Reason(Fight(floor: 3), App(Grip, E3, P1, difficulty: 10)));
    }

    // --- Moved from Task 3: Steeled before the save, and the staged then (Review Focus 3) ---

    private const string Stunner = "guard.stunner";

    private static readonly RulesContext AbilityRules = RulesContext.Create(
        Load([.. EffectRecords, ContestKit.Def(AbilityFixtures.Nimble, "condition", ContestKit.Add("reflex", 50))], Records),
        pools: AbilityFixtures.PoolTable,
        abilities:
        [
            .. AbilityFixtures.Definitions,
            new(AbilityFixtures.File, Stunner, AbilityKind.Limited, new AbilityCost(CostKind.Action), new PoolUse(AbilityFixtures.CampPool, 1),
                new TargetSpec(TargetShape.Single, 6, 1, 0, false), new SaveResolve(Save.Reflex), [], [new(Stun)], null),
        ]);

    // The hero (1,1) beside foe 3 (2,1); the hero's turn of round 1.
    private static GameState Armed()
    {
        ImmutableArray<string> held = [.. AbilityFixtures.AllIds.Append(Stunner).OrderBy(id => id, StringComparer.Ordinal)];
        return AbilityFixtures.InCombat(
            GameState.Create(
                GridMap.Parse(".......", ".......", "......."),
                [AbilityFixtures.Party(1, 1, 1) with { Abilities = held }, AbilityFixtures.Foe(3, 2, 1)],
                7,
                hero: P1),
            1, 3);
    }

    private static StepResult Use(GameState s, string ability, UnitId target) =>
        Engine.Apply(s, new UseAbilityCommand(P1, ability, new UnitsTarget([target])), AbilityRules);

    [Fact]
    public void A_Steeled_target_reports_Steeled_before_the_save()
    {
        // Foe 3 would pass the save; Steeled is reported, not SavePassed.
        var s = Effects.Apply(Armed(), AbilityFixtures.Nimble, E3, new EffectSource(E3));
        s = Conditions.Insert(AbilityRules, s, Conditions.SteeledId, E3, new EffectSource(E3), ConditionInsert.None).Next;
        var r = Use(s, Stunner, E3);
        Assert.True(r.Ok, r.Error.ToString());
        Assert.True(Assert.Single(r.Events.OfType<SaveRolled>()).Result.Success);
        Assert.Equal(
            new ConditionResisted(Stun, E3, new EffectSource(P1), ConditionResistReason.Steeled),
            Assert.Single(r.Events.OfType<ConditionResisted>()));
        Assert.DoesNotContain(r.State.Effects, e => e.EffectId == Stun);
    }

    [Fact]
    public void A_Steeled_holder_resists_then_and_stays_at_the_previous_stage()
    {
        var play = new Play(Held(3, P1, E3));
        play.Insert(Calcify, E3, P2, new ConditionInsert(RecordedDifficulty: Unbeatable));
        long calcify = play.Seq(Calcify, E3);
        play.End().End();
        Assert.Equal(2, play.State(Calcify, E3).Value);

        // In E3's next Act phase it is Steeled, and the calcify's source dies.
        play.End();
        Assert.Equal(E3, play.Current);
        play.Insert(Conditions.SteeledId, E3, E3);
        play.Do(s => s with { Units = s.Units.Remove(s.FindUnit(P2)!) });

        // The failed save into the last stage applies then; Steeled resists it, and the calcify stays at stage 2.
        play.End();
        Assert.False(Assert.Single(play.Last.OfType<SaveRolled>()).Result.Success);
        Assert.Contains(new ConditionResisted(Stun, E3, new EffectSource(P2), ConditionResistReason.Steeled), play.Last);
        Assert.DoesNotContain(play.Last, e => e is ConditionEnded { Seq: var seq } && seq == calcify);
        Assert.Equal(2, play.State(Calcify, E3).Value);
        Assert.False(play.Holds(Stun, E3));
    }

    // --- Load checks (CO 7.1, 7.2) ---

    private static ContentLoadException LoadFails(string record) =>
        Assert.Throws<ContentLoadException>(() => Load([], [record]));

    [Theory]
    [InlineData("\"action\": true")]
    [InlineData("\"bonus\": true")]
    public void oneOf_with_action_or_bonus_is_refused(string part)
    {
        var ex = LoadFails($$"""{"id": "test.x", "polarity": "harmful", "tier": "major", "denies": {"oneOf": true, {{part}}}, "flags": {"turnPartGroup": true}, "duration": [{"turns": 1}]}""");
        Assert.Equal("$.conditions[0].denies.oneOf", ex.Field);
    }

    [Fact]
    public void A_non_hard_condition_denying_both_parts_is_refused()
    {
        var ex = LoadFails("""{"id": "test.x", "polarity": "harmful", "tier": "major", "denies": {"action": true, "bonus": true}, "flags": {"turnPartGroup": true}, "duration": [{"turns": 1}]}""");
        Assert.Equal("$.conditions[0].denies", ex.Field);

        // A hard one may.
        Load([], ["""{"id": "test.x", "polarity": "harmful", "tier": "hard", "denies": {"action": true, "bonus": true}, "duration": [{"turns": 1}], "boss": {"downgrade": "none"}}"""]);
    }

    [Theory]
    [InlineData("""{"id": "test.x", "polarity": "harmful", "tier": "minor", "denies": {"action": true}, "flags": {"turnPartGroup": true}, "duration": [{"turns": 1}]}""")]
    [InlineData("""{"id": "test.x", "polarity": "harmful", "tier": "hard", "denies": {"action": true}, "flags": {"turnPartGroup": true}, "duration": [{"turns": 1}], "boss": {"downgrade": "none"}}""")]
    [InlineData("""{"id": "test.x", "polarity": "harmful", "tier": "major", "flags": {"turnPartGroup": true}, "duration": [{"turns": 1}]}""")]
    [InlineData("""{"id": "test.x", "polarity": "beneficial", "flags": {"turnPartGroup": true}, "duration": [{"turns": 1}]}""")]
    public void turnPartGroup_needs_a_harmful_major_with_denies(string record)
    {
        Assert.Equal("$.conditions[0].flags.turnPartGroup", LoadFails(record).Field);
    }

    [Theory]
    [InlineData("{\"action\": true}")]
    [InlineData("{\"bonus\": true}")]
    [InlineData("{\"oneOf\": true}")]
    public void A_harmful_major_with_denies_needs_turnPartGroup(string denies)
    {
        var ex = LoadFails($$"""{"id": "test.x", "polarity": "harmful", "tier": "major", "denies": {{denies}}, "duration": [{"turns": 1}]}""");
        Assert.Equal("$.conditions[0].flags.turnPartGroup", ex.Field);
    }

    // --- denies in Payable (plan call 22) ---

    private static readonly RulesContext PayRules = AbilityRules;

    private static GameState Hampered(string condition) =>
        Conditions.Insert(PayRules, Armed(), condition, P1, new EffectSource(E3), ConditionInsert.None).Next;

    private static CommandError Try(GameState s, string ability) =>
        Engine.Apply(s, new UseAbilityCommand(P1, ability, new UnitsTarget([E3])), PayRules).Error;

    private static GameState Used(GameState s, string ability)
    {
        var r = Engine.Apply(s, new UseAbilityCommand(P1, ability, new UnitsTarget([E3])), PayRules);
        Assert.True(r.Ok, r.Error.ToString());
        return r.State;
    }

    [Fact]
    public void A_denied_action_is_refused_ActionDenied()
    {
        var s = Hampered(Nausea);
        Assert.Equal(CommandError.ActionDenied, Try(s, AbilityFixtures.Sure));
        Assert.Equal(CommandError.None, Try(s, AbilityFixtures.Jab));
        Assert.Equal(CommandError.None, Try(s, AbilityFixtures.Poke));
    }

    [Fact]
    public void A_denied_bonus_is_refused_BonusActionDenied()
    {
        var s = Hampered(Distract);
        Assert.Equal(CommandError.BonusActionDenied, Try(s, AbilityFixtures.Jab));
        Assert.Equal(CommandError.None, Try(s, AbilityFixtures.Sure));
    }

    [Fact]
    public void oneOf_refuses_the_second_part()
    {
        var s = Hampered(Daze);
        Assert.Equal(CommandError.None, Try(s, AbilityFixtures.Sure));
        Assert.Equal(CommandError.None, Try(s, AbilityFixtures.Jab));
        Assert.Equal(CommandError.BonusActionDenied, Try(Used(s, AbilityFixtures.Sure), AbilityFixtures.Jab));
        Assert.Equal(CommandError.ActionDenied, Try(Used(s, AbilityFixtures.Jab), AbilityFixtures.Sure));
    }
}
