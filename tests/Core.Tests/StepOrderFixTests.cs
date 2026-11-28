using System.Collections.Immutable;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Xunit;
using static Dungeon.Core.Tests.ConditionFixtures;
using static Dungeon.Core.Tests.Fixtures;

namespace Dungeon.Core.Tests;

// The classes share their names with their namespaces, so name them explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// The M1-12b final-review fixes to the pipeline's step order and guards: the guards run again on the state step 8
/// leaves (F1); step 8's ends carry the damage event (F2); an onEnd sees the Steeled about to be granted (F3); a refresh
/// of a marked lockout part is hard-like (F4); a consumed transform source is not in the lockout set (F5).
/// </summary>
public class StepOrderFixTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId P2 = new(2);
    private static readonly UnitId E3 = new(3);
    private static readonly UnitId E4 = new(4);

    private const long Difficulty = 13;

    private const string Xo = "test.fix.xo";
    private const string Y = "test.fix.y";
    private const string Y2 = "test.fix.y2";
    private const string B2 = "test.fix.b2";
    private const string C2 = "test.fix.c2";
    private const string Rb2 = "test.fix.rb2";
    private const string Rc2 = "test.fix.rc2";
    private const string SrcB2 = "test.fix.src_b2";
    private const string SrcC2 = "test.fix.src_c2";
    private const string Ov2 = "test.fix.ov2";
    private const string IceH = "test.fix.ice";
    private const string KeepF = "test.fix.keep";
    private const string HardL = "test.fix.hard_l";
    private const string A5 = "test.fix.a5";
    private const string R5 = "test.fix.r5";
    private const string X5 = "test.fix.x5";

    private static readonly string[] Extra =
    [
        // F1: a turn-part major denying the action that overrides Nausea and Y.
        $$$"""{"id": "{{{Xo}}}", "polarity": "harmful", "tier": "major", "denies": {"action": true}, "flags": {"turnPartGroup": true}, "duration": [{"turns": 1}], "relations": [{"kind": "override", "target": {"condition": "{{{Nausea}}}"}}, {"kind": "override", "target": {"condition": "{{{Y}}}"}}]}""",
        $$$"""{"id": "{{{Y}}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 3}], "relations": [{"kind": "onEnd", "reasons": ["overridden"], "apply": "{{{Distract}}}"}]}""",
        // F2: C2 on SrcC2 becomes Rc2, which overrides Y2, whose onEnd applies B2, which SrcB2 would transform.
        $$$"""{"id": "{{{Y2}}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 3}], "relations": [{"kind": "onEnd", "reasons": ["overridden"], "apply": "{{{B2}}}"}]}""",
        $$$"""{"id": "{{{B2}}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 2}]}""",
        $$$"""{"id": "{{{C2}}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 2}]}""",
        $$$"""{"id": "{{{Rb2}}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 2}]}""",
        $$$"""{"id": "{{{Rc2}}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 2}], "relations": [{"kind": "override", "target": {"condition": "{{{Y2}}}"}}]}""",
        $$$"""{"id": "{{{Ov2}}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 2}], "relations": [{"kind": "override", "target": {"condition": "{{{Y2}}}"}}]}""",
        $$$"""{"id": "{{{SrcB2}}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 3}], "relations": [{"kind": "transform", "by": {"condition": "{{{B2}}}"}, "into": "{{{Rb2}}}", "fallback": "none"}]}""",
        $$$"""{"id": "{{{SrcC2}}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 3}], "relations": [{"kind": "transform", "by": {"condition": "{{{C2}}}"}, "into": "{{{Rc2}}}", "fallback": "none"}]}""",
        // F3: hard instances whose expiry applies Chill (which KeepF turns into the hard Freeze) or Nausea.
        $$$"""{"id": "{{{IceH}}}", "polarity": "harmful", "tier": "hard", "duration": [{"turns": 1}], "boss": {"downgrade": "none"}, "relations": [{"kind": "onEnd", "reasons": ["expired"], "apply": "{{{Chill}}}"}]}""",
        $$$"""{"id": "{{{KeepF}}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 3}], "relations": [{"kind": "transform", "by": {"condition": "{{{Chill}}}"}, "into": "{{{Freeze}}}", "fallback": "{{{Chill}}}", "consumes": false}]}""",
        $$$"""{"id": "{{{HardL}}}", "polarity": "harmful", "tier": "hard", "duration": [{"turns": 1}], "boss": {"downgrade": "none"}, "relations": [{"kind": "onEnd", "reasons": ["expired"], "apply": "{{{Nausea}}}"}]}""",
        // F5: an action-denier consumed when X5 transforms into the bonus-denier R5.
        $$$"""{"id": "{{{A5}}}", "polarity": "harmful", "tier": "major", "denies": {"action": true}, "flags": {"turnPartGroup": true}, "duration": [{"turns": 1}], "relations": [{"kind": "transform", "by": {"condition": "{{{X5}}}"}, "into": "{{{R5}}}", "fallback": "none"}]}""",
        $$$"""{"id": "{{{R5}}}", "polarity": "harmful", "tier": "major", "denies": {"bonus": true}, "flags": {"turnPartGroup": true}, "duration": [{"turns": 1}]}""",
        $$$"""{"id": "{{{X5}}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 1}]}""",
    ];

    private static readonly RulesContext R = RulesContext.Create(Load(EffectRecords, [.. Records, .. Extra]));

    private static readonly ConditionInsert Marked = new(RecordedDifficulty: Difficulty, MarkedHard: true);

    // P1 and P2 (party), E3 and E4 (enemy, Standard), seed 7, in round 1 with P1 holding the turn in its Act phase (5).
    private static GameState Fight(int floor = 3) =>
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
            Combat = new CombatState([P1, P2, E3, E4], 0, 1),
            Step = ClockStep.Act,
            Phase = 5,
        };

    private static EffectSource From(UnitId? unit) => new(unit);

    private static GameState Insert(GameState s, string id, UnitId holder, UnitId? source, ConditionInsert? options = null) =>
        Conditions.Insert(R, s, id, holder, From(source), options ?? new ConditionInsert(RecordedDifficulty: Difficulty)).Next;

    private static ConditionApplication App(string id, UnitId target, UnitId? source) =>
        new(id, target, From(source), ConditionEntry.SkillAction, RecordedDifficulty: Difficulty);

    private static long Seq(GameState s, string id, UnitId holder) => Assert.Single(s.Effects, e => e.EffectId == id && e.Holder == holder).Seq;

    private static ConditionState State(GameState s, string id, UnitId holder) =>
        Assert.Single(s.Effects, e => e.EffectId == id && e.Holder == holder).Condition!;

    private static bool Holds(GameState s, string id, UnitId holder) => s.Effects.Any(e => e.EffectId == id && e.Holder == holder);

    private static GameState Ranked(GameState s, UnitId unit, UnitRank rank)
    {
        var u = s.FindUnit(unit)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), u with { Rank = rank }) };
    }

    // Runs the application, checking that Would agrees with Run.
    private static (ImmutableArray<GameEvent> Events, GameState Next, ConditionOutcome Outcome) Run(GameState s, ConditionApplication app)
    {
        var (events, next, outcome, _) = Conditions.Run(R, s, app);
        var would = Conditions.Would(R, s, app);
        Assert.Equal(
            (outcome.Kind, outcome.ConditionId, outcome.Reason, outcome.TransformUsed),
            (would.Kind, would.ConditionId, would.Reason, would.TransformUsed));
        return (events, next, outcome);
    }

    // --- F1: the guards run again on the state step 8 leaves ---

    [Fact]
    public void An_override_that_lets_the_incoming_condition_complete_a_lockout_on_a_newly_Steeled_holder_is_resisted_Steeled()
    {
        // E3 holds Nausea (marked: it completed the lockout) and Distract. Xo overrides Nausea: at step 2 the set already
        // denies both parts, so Xo is not hard-like; the override ends the marked Nausea, which grants Steeled, and then
        // Xo would complete the lockout with Distract.
        var s = Insert(Insert(Fight(), Distract, E3, E4), Nausea, E3, E4, Marked);
        long nausea = Seq(s, Nausea, E3);
        long steeled = s.NextEffectSeq;
        var (events, next, outcome) = Run(s, App(Xo, E3, P1));
        Assert.Equal<GameEvent>(
            [
                new ConditionEnded(nausea, Nausea, E3, ConditionEndReason.Overridden),
                new ConditionApplied(steeled, Conditions.SteeledId, E3, From(E3), 1, true),
                new ConditionResisted(Xo, E3, From(P1), ConditionResistReason.Steeled),
            ],
            events.ToArray());
        Assert.Equal((ConditionOutcomeKind.Resisted, (ConditionResistReason?)ConditionResistReason.Steeled), (outcome.Kind, outcome.Reason));

        // The step-8 events and state are kept.
        Assert.False(Holds(next, Nausea, E3));
        Assert.False(Holds(next, Xo, E3));
        Assert.True(Holds(next, Conditions.SteeledId, E3));
    }

    [Fact]
    public void An_override_that_lets_the_incoming_condition_complete_a_lockout_beside_a_marked_part_is_AlreadyControlled()
    {
        // E3 holds Nausea and Distract (marked). Xo overrides the unmarked Nausea, then would complete the lockout with the
        // marked Distract: a second hard control.
        var s = Insert(Insert(Fight(), Nausea, E3, E4), Distract, E3, E4, Marked);
        long nausea = Seq(s, Nausea, E3);
        var (events, next, outcome) = Run(s, App(Xo, E3, P1));
        Assert.Equal<GameEvent>(
            [
                new ConditionEnded(nausea, Nausea, E3, ConditionEndReason.Overridden),
                new ConditionResisted(Xo, E3, From(P1), ConditionResistReason.AlreadyControlled),
            ],
            events.ToArray());
        Assert.Equal(ConditionResistReason.AlreadyControlled, outcome.Reason);
        Assert.False(Holds(next, Xo, E3));
        Assert.Single(next.Effects, e => e.Holder == E3 && e.Condition is { MarkedHard: true });
    }

    [Fact]
    public void An_onEnd_from_an_override_that_adds_a_lockout_partner_on_an_Unyielding_holder_is_resisted_Unyielding()
    {
        // E3 is Unyielding and holds Y. Xo overrides Y; Y's onEnd gives Distract, and Xo would then complete a lockout.
        var s = Insert(Insert(Fight(), Conditions.UnyieldingId, E3, E3), Y, E3, E4);
        long y = Seq(s, Y, E3);
        long distract = s.NextEffectSeq;
        var (events, next, outcome) = Run(s, App(Xo, E3, P1));
        Assert.Equal<GameEvent>(
            [
                new ConditionEnded(y, Y, E3, ConditionEndReason.Overridden),
                new ConditionApplied(distract, Distract, E3, From(E4), 1, true),
                new ConditionResisted(Xo, E3, From(P1), ConditionResistReason.Unyielding),
            ],
            events.ToArray());
        Assert.Equal(ConditionResistReason.Unyielding, outcome.Reason);
        Assert.False(Holds(next, Xo, E3));
        Assert.DoesNotContain(next.Effects, e => e.Holder == E3 && e.Condition is { MarkedHard: true });
    }

    [Fact]
    public void The_post_override_guard_run_skips_composure_so_an_override_still_sidesteps_it()
    {
        // The M1-12b note flagged for the CO owner (C19): a hostile turn-part major overriding a held one on a party unit
        // lands, though the end it causes grants composure.
        var s = Insert(Fight(), Nausea, P1, E4);
        long nausea = Seq(s, Nausea, P1);
        long composed = s.NextEffectSeq;
        var (events, next, _) = Run(s, App(Xo, P1, E3));
        Assert.Equal<GameEvent>(
            [
                new ConditionEnded(nausea, Nausea, P1, ConditionEndReason.Overridden),
                new ConditionApplied(composed, Conditions.ComposedId, P1, From(P1), 1, true),
                new ConditionApplied(composed + 1, Xo, P1, From(E3), 1, true),
            ],
            events.ToArray());
        Assert.True(Holds(next, Xo, P1));
    }

    // --- F2: step 8's ends carry the damage event ---

    [Fact]
    public void A_transform_results_override_whose_onEnd_meets_a_second_transform_source_does_not_transform_again()
    {
        // C2 on SrcC2 becomes Rc2, which overrides Y2; Y2's onEnd gives B2, which meets SrcB2 but carries a used event.
        var s = Insert(Insert(Insert(Fight(), SrcC2, E3, E4), Y2, E3, E4), SrcB2, E3, E4);
        long srcC = Seq(s, SrcC2, E3);
        long y2 = Seq(s, Y2, E3);
        long b2 = s.NextEffectSeq;
        var (events, next, outcome) = Run(s, App(C2, E3, P1) with { DamageEvent = new DamageEvent(TransformUsed: false) });
        Assert.Equal<GameEvent>(
            [
                new ConditionEnded(y2, Y2, E3, ConditionEndReason.Overridden),
                new ConditionApplied(b2, B2, E3, From(E4), 1, true),
                new ConditionApplied(b2 + 1, Rc2, E3, From(P1), 1, true),
                new ConditionEnded(srcC, SrcC2, E3, ConditionEndReason.Transformed),
            ],
            events.ToArray());
        Assert.Equal((Rc2, true), (outcome.ConditionId, outcome.TransformUsed));
        Assert.True(Holds(next, SrcB2, E3));
        Assert.False(Holds(next, Rb2, E3));
    }

    [Fact]
    public void An_overrides_onEnd_transform_is_reported_in_the_outcome()
    {
        // Ov2 (no transform of its own, an unused damage event) overrides Y2; Y2's onEnd B2 transforms into Rb2. The
        // damage event's one transform is now used, and the outcome says so.
        var s = Insert(Insert(Fight(), Y2, E3, E4), SrcB2, E3, E4);
        var (_, next, outcome) = Run(s, App(Ov2, E3, P1) with { DamageEvent = new DamageEvent(TransformUsed: false) });
        Assert.Equal((ConditionOutcomeKind.Applied, true), (outcome.Kind, outcome.TransformUsed));
        Assert.True(Holds(next, Rb2, E3));

        // With no damage event, nothing is reported.
        Assert.False(Run(s, App(Ov2, E3, P1)).Outcome.TransformUsed);
    }

    // --- F3: an onEnd sees the Steeled about to be granted ---

    [Fact]
    public void A_hard_instances_onEnd_transformed_into_a_hard_result_takes_the_fallback()
    {
        // IceH expires; its onEnd Chill meets KeepF, whose into (Freeze) is hard. Steeled is about to be granted, so the
        // dry run refuses Freeze and the fallback, Chill, lands; then Steeled.
        var s = Insert(Insert(Fight(), KeepF, E3, E4), IceH, E3, E4);
        long ice = Seq(s, IceH, E3);
        long chill = s.NextEffectSeq;
        var (events, next) = Conditions.End(R, s, ice, ConditionEndReason.Expired);
        Assert.Equal<GameEvent>(
            [
                new ConditionEnded(ice, IceH, E3, ConditionEndReason.Expired),
                new ConditionApplied(chill, Chill, E3, From(E4), 1, true),
                new ConditionApplied(chill + 1, Conditions.SteeledId, E3, From(E3), 1, true),
            ],
            events.ToArray());
        Assert.False(Holds(next, Freeze, E3));
    }

    [Fact]
    public void A_hard_instances_onEnd_that_would_complete_a_lockout_is_resisted_Steeled()
    {
        var s = Insert(Insert(Fight(), Distract, E3, E4), HardL, E3, E4);
        long hard = Seq(s, HardL, E3);
        long steeled = s.NextEffectSeq;
        var (events, next) = Conditions.End(R, s, hard, ConditionEndReason.Expired);
        Assert.Equal<GameEvent>(
            [
                new ConditionEnded(hard, HardL, E3, ConditionEndReason.Expired),
                new ConditionResisted(Nausea, E3, From(E4), ConditionResistReason.Steeled),
                new ConditionApplied(steeled, Conditions.SteeledId, E3, From(E3), 1, true),
            ],
            events.ToArray());
        Assert.False(Holds(next, Nausea, E3));
    }

    // --- F4: a refresh of a marked part counts as hard ---

    [Fact]
    public void A_refresh_of_a_marked_part_on_a_holder_under_other_hard_control_is_AlreadyControlled()
    {
        // E3 holds Nausea and Distract (marked). A Distract with a later end would replace the marked one.
        var s = Insert(Insert(Fight(), Nausea, E3, E4), Distract, E3, E4, Marked);
        var refresh = App(Distract, E3, P1) with { Duration = [new DurationTerm.Turns(2)] };

        // Alone, the refresh lands and keeps the mark.
        var (_, alone, landed) = Run(s, refresh);
        Assert.Equal(ConditionOutcomeKind.Replaced, landed.Kind);
        Assert.True(State(alone, Distract, E3).MarkedHard);

        // Under a Stun too, it is a second hard control.
        var stunned = Insert(s, Stun, E3, E4);
        var (events, next, outcome) = Run(stunned, refresh);
        Assert.Equal<GameEvent>([new ConditionResisted(Distract, E3, From(P1), ConditionResistReason.AlreadyControlled)], events.ToArray());
        Assert.Equal(ConditionResistReason.AlreadyControlled, outcome.Reason);
        Assert.Equal(stunned.Effects.ToArray(), next.Effects.ToArray());
    }

    [Fact]
    public void A_floor_2_Standard_refreshing_a_party_units_marked_part_is_DepthGate()
    {
        // P1, in its Act phase, holds Nausea and Distract (marked), applied in an earlier phase: a Distract applied now
        // ends a turn later, so it would replace the marked one.
        var s = Ranked(Fight(floor: 2), E4, UnitRank.Elite) with { Phase = 2 };
        s = Insert(Insert(s, Nausea, P1, E4), Distract, P1, E4, Marked) with { Phase = 5 };

        var (events, next, outcome) = Run(s, App(Distract, P1, E3));
        Assert.Equal<GameEvent>([new ConditionResisted(Distract, P1, From(E3), ConditionResistReason.DepthGate)], events.ToArray());
        Assert.Equal(ConditionResistReason.DepthGate, outcome.Reason);
        Assert.Equal(s.Effects.ToArray(), next.Effects.ToArray());

        // The Elite's refresh passes the gate and lands, marked.
        var (_, elite, refreshed) = Run(s, App(Distract, P1, E4));
        Assert.Equal(ConditionOutcomeKind.Replaced, refreshed.Kind);
        Assert.True(State(elite, Distract, P1).MarkedHard);
    }

    // --- F5: a consumed transform source is not in the lockout set ---

    [Fact]
    public void A_transform_result_does_not_complete_a_lockout_with_the_source_it_consumes()
    {
        // A5 denies the action; X5 transforms into R5 (denies the bonus) and consumes A5. R5 is left alone: no lockout.
        var s = Insert(Fight(), A5, E3, E4);
        var (_, next, outcome) = Run(s, App(X5, E3, P1));
        Assert.Equal((ConditionOutcomeKind.Applied, R5), (outcome.Kind, outcome.ConditionId));
        Assert.False(Holds(next, A5, E3));
        Assert.False(State(next, R5, E3).MarkedHard);

        // Not hard-like either: a Steeled holder takes it.
        var steeled = Insert(s, Conditions.SteeledId, E3, E3);
        Assert.Equal(ConditionOutcomeKind.Applied, Run(steeled, App(X5, E3, P1)).Outcome.Kind);
    }
}
