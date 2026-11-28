using System.Collections.Immutable;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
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
/// The CO 9.2 pipeline driver (M1-12b Task 2; plan calls 1 to 7 and call 16's engine grants): the entry table, the
/// step-2 refusals that protect <c>Insert</c>, the contest, and step-9 stacking (CO 6.3 to 6.5). Every application in
/// this file goes through <see cref="Apply"/>, which checks that <c>Would</c> predicted what <c>Apply</c> committed.
/// </summary>
public class PipelineTests
{
    private static readonly UnitId P = new(1);
    private static readonly UnitId Q = new(2);
    private static readonly UnitId E = new(3);
    private static readonly UnitId Gone = new(9);

    private static readonly ImmutableArray<PipelineStep> FromBlocks =
    [
        PipelineStep.Blocks, PipelineStep.Contest, PipelineStep.Gear, PipelineStep.Ward, PipelineStep.Resolve,
        PipelineStep.Transform, PipelineStep.CancelOverride, PipelineStep.Stacking,
    ];

    // Party units 1 and 2 and an enemy 3 (table HP 12), out of combat, seed 7, phase 0.
    private static GameState Calm() =>
        GameState.Create(
            GridMap.Parse(".....", ".....", "....."),
            [
                new Unit(P, new GridPos(0, 1), Faction.Party, [], Fixtures.Stats, FullHp),
                new Unit(Q, new GridPos(2, 1), Faction.Party, [], Fixtures.Stats, FullHp),
                new Unit(E, new GridPos(4, 1), Faction.Enemy, [], EnemyStats, 12),
            ],
            7);

    // As Calm, in round 1 with the order [P, Q, E] and the given slot holding the turn, in the given step and phase.
    private static GameState Fight(int current = 0, ClockStep step = ClockStep.Act, long phase = 5) =>
        Calm() with { Combat = new CombatState([P, Q, E], current, 1), Step = step, Phase = phase };

    private static ConditionApplication App(
        string id, UnitId target, UnitId? source, ConditionEntry entry = ConditionEntry.SkillAction, bool contestPassed = true,
        int? value = null, int worsen = 0, ImmutableArray<DurationTerm>? duration = null, long? difficulty = null,
        long? sustainedBy = null, Faction? sourceFaction = null) =>
        new(id, target, new EffectSource(source), entry, contestPassed, value, worsen, duration, difficulty, sustainedBy, sourceFaction);

    // Runs the application through Apply, checking Would's outcome against what Apply committed, and that nothing drew.
    private static (ImmutableArray<GameEvent> Events, GameState Next, ConditionOutcome Outcome) Apply(GameState s, ConditionApplication app)
    {
        var outcome = Conditions.Would(Rules, s, app);
        var (events, next) = Conditions.Apply(Rules, s, app);
        Assert.Equal(s.Rng, next.Rng);
        CheckCommitted(s, app, outcome, events, next);
        return (events, next, outcome);
    }

    // What Apply committed is what Would predicted.
    private static void CheckCommitted(
        GameState s, ConditionApplication app, ConditionOutcome outcome, ImmutableArray<GameEvent> events, GameState next)
    {
        Assert.Equal(app.ConditionId, outcome.ConditionId);
        if (outcome.Kind == ConditionOutcomeKind.Resisted)
        {
            Assert.NotNull(outcome.Reason);
            Assert.Equal<GameEvent>([new ConditionResisted(app.ConditionId, app.Target, app.Source, outcome.Reason!.Value)], events.ToArray());
            Assert.Equal(s.Effects.ToArray(), next.Effects.ToArray());
            Assert.Equal(s.NextEffectSeq, next.NextEffectSeq);
            return;
        }

        Assert.Null(outcome.Reason);
        var applied = Assert.IsType<ConditionApplied>(events[^1]);
        Assert.DoesNotContain(events, e => e is ConditionEnded or ConditionResisted);
        var instance = Assert.Single(next.Effects, e => e.Seq == applied.Seq);
        Assert.Equal(app.ConditionId, instance.EffectId);
        Assert.Equal(app.Target, instance.Holder);
        Assert.Equal(outcome.Value, instance.Condition!.Value);
        Assert.Equal(outcome.Value, applied.Value);
        Assert.Equal(outcome.Terms.ToArray(), instance.Condition.Terms.ToArray());
        Assert.Equal(outcome.Kind == ConditionOutcomeKind.Applied, applied.New);
        bool kept = s.Effects.Any(e => e.Seq == applied.Seq);
        Assert.Equal(outcome.Kind == ConditionOutcomeKind.Raised || (outcome.Kind == ConditionOutcomeKind.Replaced && kept), kept);
    }

    private static EffectInstance Only(GameState s, string id, UnitId holder) =>
        Assert.Single(s.Effects, e => e.EffectId == id && e.Holder == holder);

    // The instance's counted turns set to n, as if n wearer turn ends had passed the counting test.
    private static GameState Counted(GameState s, string id, UnitId holder, int n)
    {
        var instance = Only(s, id, holder);
        return s with
        {
            Effects = s.Effects.SetItem(s.Effects.IndexOf(instance), instance with { Condition = instance.Condition! with { TurnsCounted = n } }),
        };
    }

    // --- The entry table ---

    [Fact]
    public void The_entry_table_is_the_plan_call_2_table()
    {
        Assert.Equal((PipelineStep.RiderGate, ImmutableArray<PipelineStep>.Empty), Normal(EntryTable.Of(ConditionEntry.AbilityUse)));
        foreach (var entry in new[] { ConditionEntry.SkillAction, ConditionEntry.AuraPulse, ConditionEntry.Terrain, ConditionEntry.BurningSpread })
        {
            Assert.Equal((PipelineStep.Blocks, ImmutableArray<PipelineStep>.Empty), Normal(EntryTable.Of(entry)));
        }

        Assert.Equal<PipelineStep>([PipelineStep.Contest], EntryTable.Of(ConditionEntry.TriggerAction).Skips.ToArray());
        Assert.Equal<PipelineStep>([PipelineStep.Contest, PipelineStep.Gear, PipelineStep.Ward], EntryTable.Of(ConditionEntry.Relation).Skips.ToArray());
        Assert.Equal<PipelineStep>([PipelineStep.Contest, PipelineStep.Gear, PipelineStep.Ward], EntryTable.Of(ConditionEntry.StagedLastStage).Skips.ToArray());
        Assert.Equal(PipelineStep.Stacking, EntryTable.Of(ConditionEntry.EngineGrant).EntersAt);

        static (PipelineStep, ImmutableArray<PipelineStep>) Normal((PipelineStep EntersAt, ImmutableArray<PipelineStep> Skips) row) =>
            (row.EntersAt, row.Skips.IsDefault ? ImmutableArray<PipelineStep>.Empty : row.Skips);
    }

    [Fact]
    public void The_driver_records_the_steps_it_entered()
    {
        Assert.Equal<PipelineStep>([PipelineStep.RiderGate, .. FromBlocks], Ran(ConditionEntry.AbilityUse));
        Assert.Equal<PipelineStep>([.. FromBlocks], Ran(ConditionEntry.SkillAction));
        Assert.Equal<PipelineStep>([.. FromBlocks.Where(x => x != PipelineStep.Contest)], Ran(ConditionEntry.TriggerAction));
        Assert.Equal<PipelineStep>(
            [PipelineStep.Blocks, PipelineStep.Resolve, PipelineStep.Transform, PipelineStep.CancelOverride, PipelineStep.Stacking],
            Ran(ConditionEntry.Relation));
        Assert.Equal<PipelineStep>([PipelineStep.Stacking], Ran(ConditionEntry.EngineGrant));
        Assert.Empty(Ran(ConditionEntry.Talisman));

        static PipelineStep[] Ran(ConditionEntry entry)
        {
            var run = Conditions.Run(Rules, Fight(), App(Slow, E, P, entry));
            Assert.Equal(ConditionOutcomeKind.Applied, run.Outcome.Kind);
            return run.Ran.ToArray();
        }
    }

    // --- First application ---

    [Fact]
    public void A_first_application_inserts_New_true()
    {
        var s = Fight();
        var (events, next, outcome) = Apply(s, App(Slow, E, P));
        Assert.Equal<GameEvent>([new ConditionApplied(s.NextEffectSeq, Slow, E, new EffectSource(P), 1, true)], events.ToArray());
        Assert.Equal(new ConditionOutcome(ConditionOutcomeKind.Applied, Slow, null, 1, outcome.Terms, false), outcome);
        Assert.Equal<DurationTerm>([new DurationTerm.Turns(3)], outcome.Terms.ToArray());
        Assert.Equal(5, Only(next, Slow, E).Condition!.AppliedPhase);
    }

    [Fact]
    public void Apply_draws_nothing()
    {
        var s = Fight();
        var (_, next, _) = Apply(s, App(Held, E, P, ConditionEntry.AbilityUse, difficulty: 12));
        Assert.Equal(s.Rng, next.Rng);
        var (_, again, _) = Apply(next, App(Held, E, P, ConditionEntry.AbilityUse, difficulty: 12));
        Assert.Equal(s.Rng, again.Rng);
    }

    [Fact]
    public void Would_equals_Apply()
    {
        // Every case in this file goes through Apply, which checks this; here a sweep over one state.
        var s = Fight();
        s = Apply(s, App(Burn, E, P, value: 2)).Next;
        s = Apply(s, App(Weary, E, P)).Next;
        foreach (var app in new[]
        {
            App(Burn, E, P, value: 3), App(Burn, E, P, value: 1), App(Burn, E, P, worsen: 2), App(Weary, E, P),
            App(Slow, E, P, contestPassed: false), App(Held, P, E, difficulty: 10), App(Tied, E, Gone, sourceFaction: Faction.Party),
            App(Slow, E, Gone, sourceFaction: Faction.Party), App(Conditions.SteeledId, P, P, ConditionEntry.EngineGrant),
        })
        {
            Apply(s, app);
        }
    }

    [Fact]
    public void A_failed_contest_is_resisted_SavePassed_unless_the_entry_skips_the_contest()
    {
        var (_, _, outcome) = Apply(Fight(), App(Slow, E, P, contestPassed: false));
        Assert.Equal(ConditionResistReason.SavePassed, outcome.Reason);
        Assert.Equal(ConditionOutcomeKind.Applied, Apply(Fight(), App(Slow, E, P, ConditionEntry.TriggerAction, contestPassed: false)).Outcome.Kind);
    }

    [Fact]
    public void A_repeat_save_with_no_recorded_difficulty_is_a_caller_bug()
    {
        Assert.Throws<ArgumentException>(() => Conditions.Apply(Rules, Fight(), App(Held, E, P)));
        Assert.Throws<ArgumentException>(() => Conditions.Would(Rules, Fight(), App(Held, E, P)));
        Assert.Throws<ArgumentException>(() => Conditions.Apply(Rules, Calm(), App(Switch, E, P)));
        Assert.Throws<ArgumentException>(
            () => Conditions.Apply(Rules, Fight(), App(Held, E, P, duration: [new DurationTerm.SaveEnds(Save.Will, 1, 0)])));
        Apply(Calm(), App(Switch, E, P, difficulty: 10));
    }

    // --- CO 6.3: the refresh is not an end (Review Focus 1) ---

    [Fact]
    public void A_higher_value_replaces()
    {
        var s = Apply(Fight(phase: 5), App(Burn, E, P, value: 2, difficulty: 11)).Next;
        long old = Only(s, Burn, E).Seq;
        var later = s with { Phase = 7 };
        var (events, next, outcome) = Apply(later, App(Burn, E, Q, value: 3, difficulty: 14));
        Assert.Equal(ConditionOutcomeKind.Replaced, outcome.Kind);
        var instance = Only(next, Burn, E);
        Assert.NotEqual(old, instance.Seq);
        Assert.Equal(later.NextEffectSeq, instance.Seq);
        Assert.Equal(7, instance.Condition!.AppliedPhase);
        Assert.Equal(new EffectSource(Q), instance.Source);
        Assert.Equal(Faction.Party, instance.Condition.SourceFaction);
        Assert.Equal(14, instance.Condition.RecordedDifficulty);
        Assert.Equal(3, instance.Condition.Value);
        Assert.Equal<GameEvent>([new ConditionApplied(instance.Seq, Burn, E, new EffectSource(Q), 3, false)], events.ToArray());
    }

    [Fact]
    public void An_equal_value_with_a_later_end_replaces()
    {
        var s = Counted(Apply(Fight(), App(Slow, E, P)).Next, Slow, E, 1);
        long old = Only(s, Slow, E).Seq;
        var (_, next, outcome) = Apply(s, App(Slow, E, Q));
        Assert.Equal(ConditionOutcomeKind.Replaced, outcome.Kind);
        var instance = Only(next, Slow, E);
        Assert.NotEqual(old, instance.Seq);
        Assert.Equal(0, instance.Condition!.TurnsCounted);
    }

    [Fact]
    public void An_equal_or_earlier_end_is_AlreadyPresent_and_changes_nothing()
    {
        var s = Apply(Fight(), App(Slow, E, P)).Next;
        var (events, next, outcome) = Apply(s, App(Slow, E, Q));
        Assert.Equal(ConditionResistReason.AlreadyPresent, outcome.Reason);
        Assert.Equal<GameEvent>([new ConditionResisted(Slow, E, new EffectSource(Q), ConditionResistReason.AlreadyPresent)], events.ToArray());
        Assert.Same(s.Effects.Single(), next.Effects.Single());

        Assert.Equal(
            ConditionResistReason.AlreadyPresent,
            Apply(s, App(Slow, E, Q, duration: [new DurationTerm.Turns(1)])).Outcome.Reason);
    }

    [Fact]
    public void A_lower_value_with_a_later_end_is_AlreadyPresent()
    {
        var s = Counted(Apply(Fight(), App(Burn, E, P, value: 3)).Next, Burn, E, 1);
        var (_, next, outcome) = Apply(s, App(Burn, E, P, value: 2));
        Assert.Equal(ConditionResistReason.AlreadyPresent, outcome.Reason);
        Assert.Equal(3, Only(next, Burn, E).Condition!.Value);
    }

    [Fact]
    public void The_counting_test_breaks_the_tie()
    {
        // An off-turn turns:2 with 2 left ends at the wearer's next turn end but one.
        var s = Apply(Fight(current: 0, phase: 5), App(Burn, E, P)).Next;
        long old = Only(s, Burn, E).Seq;

        // Applied in the wearer's own Act phase, this turn's end does not count it, so it ends one turn end later.
        var own = s with { Combat = s.Combat! with { Current = 2 }, Step = ClockStep.Act, Phase = 9 };
        var (_, next, outcome) = Apply(own, App(Burn, E, Q));
        Assert.Equal(ConditionOutcomeKind.Replaced, outcome.Kind);
        Assert.NotEqual(old, Only(next, Burn, E).Seq);

        // Off-turn, the two tie.
        var off = s with { Combat = s.Combat! with { Current = 1 }, Phase = 9 };
        Assert.Equal(ConditionResistReason.AlreadyPresent, Apply(off, App(Burn, E, Q)).Outcome.Reason);
    }

    [Fact]
    public void A_sustained_dependent_follows_the_replacement()
    {
        var s = Apply(Fight(), App(Burn, E, P, value: 1)).Next;
        long burn = Only(s, Burn, E).Seq;
        s = Apply(s, App(Sustained, E, P, sustainedBy: burn)).Next;
        long dependent = Only(s, Sustained, E).Seq;

        var (events, next, outcome) = Apply(s, App(Burn, E, P, value: 2));
        Assert.Equal(ConditionOutcomeKind.Replaced, outcome.Kind);
        long fresh = Only(next, Burn, E).Seq;
        var kept = Only(next, Sustained, E);
        Assert.Equal(dependent, kept.Seq);
        Assert.Equal(fresh, kept.Condition!.SustainedBy);
        Assert.Equal<GameEvent>([new ConditionApplied(fresh, Burn, E, new EffectSource(P), 2, false)], events.ToArray());

        // The dependent still ends with its new sustainer.
        var (ended, _) = Conditions.End(Rules, next, fresh, ConditionEndReason.Expired);
        Assert.Equal<GameEvent>(
            [new ConditionEnded(fresh, Burn, E, ConditionEndReason.Expired), new ConditionEnded(dependent, Sustained, E, ConditionEndReason.Ended)],
            ended.ToArray());
    }

    // --- CO 6.4 and 6.5 ---

    [Fact]
    public void Worsen_raises_to_the_cap_keeping_seq_and_terms()
    {
        var s = Apply(Fight(phase: 5), App(Burn, E, P, value: 2)).Next;
        var before = Only(s, Burn, E);
        s = Counted(s, Burn, E, 1) with { Phase = 7 };

        var (events, next, outcome) = Apply(s, App(Burn, E, Q, worsen: 2));
        Assert.Equal(ConditionOutcomeKind.Raised, outcome.Kind);
        var raised = Only(next, Burn, E);
        Assert.Equal(before.Seq, raised.Seq);
        Assert.Equal(4, raised.Condition!.Value);
        Assert.Equal(before.Condition!.Terms.ToArray(), raised.Condition.Terms.ToArray());
        Assert.Equal(5, raised.Condition.AppliedPhase);
        Assert.Equal(1, raised.Condition.TurnsCounted);
        Assert.Equal(new EffectSource(P), raised.Source);
        Assert.Equal<GameEvent>([new ConditionApplied(before.Seq, Burn, E, new EffectSource(P), 4, false)], events.ToArray());

        next = Apply(next, App(Burn, E, Q, worsen: 3)).Next;
        Assert.Equal(5, Only(next, Burn, E).Condition!.Value);
        Assert.Equal(ConditionResistReason.AlreadyPresent, Apply(next, App(Burn, E, Q, worsen: 1)).Outcome.Reason);
    }

    [Fact]
    public void Worsen_with_no_instance_lands_the_base_value()
    {
        var (events, next, outcome) = Apply(Fight(), App(Burn, E, P, value: 2, worsen: 2));
        Assert.Equal(ConditionOutcomeKind.Applied, outcome.Kind);
        Assert.Equal(2, Only(next, Burn, E).Condition!.Value);
        Assert.True(((ConditionApplied)Assert.Single(events)).New);
    }

    [Fact]
    public void Accumulating_adds_a_level_then_is_AlreadyPresent_at_the_cap()
    {
        var s = Apply(Fight(), App(Weary, E, P)).Next;
        var first = Only(s, Weary, E);
        var (events, next, outcome) = Apply(s with { Phase = 8 }, App(Weary, E, P));
        Assert.Equal(ConditionOutcomeKind.Raised, outcome.Kind);
        var raised = Only(next, Weary, E);
        Assert.Equal(first.Seq, raised.Seq);
        Assert.Equal(2, raised.Condition!.Value);
        Assert.Equal(first.Condition!.AppliedPhase, raised.Condition.AppliedPhase);
        Assert.Equal<GameEvent>([new ConditionApplied(first.Seq, Weary, E, new EffectSource(P), 2, false)], events.ToArray());

        Assert.Equal(ConditionResistReason.AlreadyPresent, Apply(next, App(Weary, E, P)).Outcome.Reason);
    }

    [Fact]
    public void Staged_and_noRefresh_reapplication_is_AlreadyPresent()
    {
        var s = Apply(Fight(), App(Calcify, E, P, difficulty: 12)).Next;
        Assert.Equal(ConditionResistReason.AlreadyPresent, Apply(s, App(Calcify, E, P, difficulty: 15)).Outcome.Reason);

        s = Apply(Fight(), App(Blessed, P, P, value: 1)).Next;
        Assert.Equal(ConditionResistReason.AlreadyPresent, Apply(s, App(Blessed, P, P, value: 4)).Outcome.Reason);
        Assert.Equal(1, Only(s, Blessed, P).Condition!.Value);
    }

    // --- Call 7's refusals ---

    [Fact]
    public void Out_of_combat_a_repeat_save_is_resisted_OutOfCombat()
    {
        Assert.Equal(ConditionResistReason.OutOfCombat, Apply(Calm(), App(Held, E, P, difficulty: 10)).Outcome.Reason);
        Assert.Equal(
            ConditionResistReason.OutOfCombat,
            Apply(Calm(), App(Held, E, P, duration: [new DurationTerm.SaveEnds(Save.Will, 1, 0)], difficulty: 10)).Outcome.Reason);

        // The out-of-combat list rolls none, so the application lands.
        Assert.Equal(ConditionOutcomeKind.Applied, Apply(Calm(), App(Switch, E, P, difficulty: 10)).Outcome.Kind);
    }

    [Fact]
    public void A_party_holder_with_a_band_breaking_record_is_resisted_PartyFacing()
    {
        // On floor 3, past the depth gate, which comes first for a hostile hard condition on a party unit (Task 5).
        var (events, _, outcome) = Apply(Fight() with { Floor = 3 }, App(Held, P, E, difficulty: 10));
        Assert.Equal(ConditionResistReason.PartyFacing, outcome.Reason);
        Assert.Equal<GameEvent>([new ConditionResisted(Held, P, new EffectSource(E), ConditionResistReason.PartyFacing)], events.ToArray());

        // PartyFacing is checked before OutOfCombat.
        Assert.Equal(ConditionResistReason.PartyFacing, Apply(Calm() with { Floor = 3 }, App(Held, P, E, difficulty: 10)).Outcome.Reason);

        // An override within the band lands.
        Assert.Equal(
            ConditionOutcomeKind.Applied,
            Apply(Fight() with { Floor = 3 }, App(Held, P, E, duration: [new DurationTerm.Turns(1)])).Outcome.Kind);
    }

    [Fact]
    public void A_sourceTied_application_with_a_gone_source_is_resisted_SourceGone()
    {
        Assert.Equal(ConditionResistReason.SourceGone, Apply(Fight(), App(Tied, E, Gone, sourceFaction: Faction.Party)).Outcome.Reason);
        Assert.Equal(ConditionResistReason.SourceGone, Apply(Fight(), App(Tied, E, Gone)).Outcome.Reason);
        Assert.Equal(ConditionOutcomeKind.Applied, Apply(Fight(), App(Tied, E, P)).Outcome.Kind);
    }

    [Fact]
    public void A_gone_source_with_a_faction_inserts()
    {
        var (events, next, outcome) = Apply(Fight(), App(Slow, E, Gone, sourceFaction: Faction.Party));
        Assert.Equal(ConditionOutcomeKind.Applied, outcome.Kind);
        var instance = Only(next, Slow, E);
        Assert.Equal(new EffectSource(Gone), instance.Source);
        Assert.Equal(Faction.Party, instance.Condition!.SourceFaction);
        Assert.Equal<GameEvent>([new ConditionApplied(instance.Seq, Slow, E, new EffectSource(Gone), 1, true)], events.ToArray());

        // A present source's own faction wins; a gone one needs a faction.
        Assert.Equal(Faction.Party, Only(Apply(Fight(), App(Slow, E, P, sourceFaction: Faction.Enemy)).Next, Slow, E).Condition!.SourceFaction);
        Assert.Throws<ArgumentException>(() => Conditions.Apply(Rules, Fight(), App(Slow, E, Gone)));
        Assert.Throws<ArgumentException>(
            () => Conditions.Insert(Rules, Fight(), Slow, E, new EffectSource(Gone), ConditionInsert.None));
        var inserted = Conditions.Insert(Rules, Fight(), Slow, E, new EffectSource(Gone), new ConditionInsert(SourceFaction: Faction.Enemy)).Next;
        Assert.Equal(Faction.Enemy, Only(inserted, Slow, E).Condition!.SourceFaction);
    }

    // --- Engine grants ---

    [Fact]
    public void Steeled_goes_through_EngineGrant_and_restamps()
    {
        var s = Fight(phase: 5);
        var run = Conditions.Run(Rules, s, App(Conditions.SteeledId, P, P, ConditionEntry.EngineGrant));
        Assert.Equal<PipelineStep>([PipelineStep.Stacking], run.Ran.ToArray());
        long seq = s.NextEffectSeq;
        Assert.Equal<GameEvent>([new ConditionApplied(seq, Conditions.SteeledId, P, new EffectSource(P), 1, true)], run.Events.ToArray());

        var (again, next, outcome) = Apply(run.Next with { Phase = 9 }, App(Conditions.SteeledId, P, E, ConditionEntry.EngineGrant));
        Assert.Equal(ConditionOutcomeKind.Replaced, outcome.Kind);
        var steeled = Only(next, Conditions.SteeledId, P);
        Assert.Equal(seq, steeled.Seq);
        Assert.Equal(9, steeled.Condition!.AppliedPhase);
        Assert.Equal(new EffectSource(P), steeled.Source);
        Assert.Equal<GameEvent>([new ConditionApplied(seq, Conditions.SteeledId, P, new EffectSource(P), 1, false)], again.ToArray());

        // A hard end still grants it, with the M1-12a events.
        var stunned = Conditions.Insert(Rules, Fight(), Stun, E, new EffectSource(P), ConditionInsert.None).Next;
        long stun = Only(stunned, Stun, E).Seq;
        var (ended, _) = Conditions.End(Rules, stunned, stun, ConditionEndReason.Expired);
        Assert.Equal<GameEvent>(
            [
                new ConditionEnded(stun, Stun, E, ConditionEndReason.Expired),
                new ConditionApplied(stunned.NextEffectSeq, Conditions.SteeledId, E, new EffectSource(E), 1, true),
            ],
            ended.ToArray());
    }

    [Fact]
    public void A_talisman_inserts_at_once_and_still_holds_one_instance()
    {
        // No step runs: not even the contest.
        var run = Conditions.Run(Rules, Fight(), App(Slow, E, P, ConditionEntry.Talisman, contestPassed: false));
        Assert.Equal(ConditionOutcomeKind.Applied, run.Outcome.Kind);
        Assert.Empty(run.Ran);
        Assert.Equal(ConditionResistReason.AlreadyPresent, Apply(run.Next, App(Slow, E, P, ConditionEntry.Talisman)).Outcome.Reason);
    }
}
