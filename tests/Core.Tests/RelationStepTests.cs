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
/// The relation steps (M1-12b Task 8; plan call 19; CO 9.1, 9.2, 5.4): step 6's transform and its fallback, step 8's
/// cancel then override, step 9's consumed source and <c>onApply</c>, and <c>onEnd</c> in <c>Conditions.End</c>.
/// </summary>
public class RelationStepTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId P2 = new(2);
    private static readonly UnitId E3 = new(3);
    private static readonly UnitId E4 = new(4);

    private const long Difficulty = 13;

    private const string X = "test.rel.x";
    private const string Src = "test.rel.src";
    private const string Res = "test.rel.res";
    private const string Keep = "test.rel.keep";
    private const string A = "test.rel.a";
    private const string B = "test.rel.b";
    private const string C = "test.rel.c";
    private const string Ra = "test.rel.ra";
    private const string Rb = "test.rel.rb";
    private const string Rc = "test.rel.rc";
    private const string SrcA = "test.rel.src_a";
    private const string SrcB = "test.rel.src_b";
    private const string SrcC = "test.rel.src_c";
    private const string Jolt = "test.rel.jolt";
    private const string Lure = "test.rel.lure";
    private const string Ice = "test.rel.ice";
    private const string Fire = "test.rel.fire";
    private const string Stage = "test.rel.stage";
    private const string After = "test.rel.after";
    private const string Douse = "rel.douse";

    private static readonly string[] Extra =
    [
        $$$"""{"id": "{{{X}}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 2}]}""",
        // A consuming source, with an onEnd that a Transformed end never runs; its result overrides it.
        $$$"""{"id": "{{{Src}}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 3}], "relations": [{"kind": "transform", "by": {"condition": "{{{X}}}"}, "into": "{{{Res}}}", "fallback": "none"}, {"kind": "onEnd", "except": ["cancelled"], "apply": "{{{Prone}}}"}]}""",
        $$$"""{"id": "{{{Res}}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 2}], "relations": [{"kind": "override", "target": {"condition": "{{{Src}}}"}}]}""",
        $$$"""{"id": "{{{Keep}}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 3}], "relations": [{"kind": "transform", "by": {"condition": "{{{Chill}}}"}, "into": "{{{Freeze}}}", "fallback": "{{{Chill}}}", "consumes": false}]}""",
        $$$"""{"id": "{{{A}}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 2}]}""",
        $$$"""{"id": "{{{B}}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 2}]}""",
        $$$"""{"id": "{{{C}}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 2}]}""",
        $$$"""{"id": "{{{Ra}}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 2}]}""",
        $$$"""{"id": "{{{Rb}}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 2}]}""",
        $$$"""{"id": "{{{Rc}}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 2}], "relations": [{"kind": "onApply", "apply": "{{{B}}}", "to": "holder"}]}""",
        $$$"""{"id": "{{{SrcA}}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 3}], "relations": [{"kind": "transform", "by": {"condition": "{{{A}}}"}, "into": "{{{Ra}}}", "fallback": "none"}]}""",
        $$$"""{"id": "{{{SrcB}}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 3}], "relations": [{"kind": "transform", "by": {"condition": "{{{B}}}"}, "into": "{{{Rb}}}", "fallback": "none"}]}""",
        $$$"""{"id": "{{{SrcC}}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 3}], "relations": [{"kind": "transform", "by": {"condition": "{{{C}}}"}, "into": "{{{Rc}}}", "fallback": "none"}]}""",
        // An onApply whose override breaks the party-facing turn-part band (turns:1), not the enemy-facing one.
        $$$"""{"id": "{{{Jolt}}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 1}], "relations": [{"kind": "onApply", "apply": "{{{Daze}}}", "to": "holder", "duration": [{"turns": 2}]}]}""",
        $$$"""{"id": "{{{Lure}}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 1}], "relations": [{"kind": "onApply", "apply": "{{{Prone}}}", "to": "source"}]}""",
        // A hard cancel partner whose cancelled end applies X (Review Focus 5's order).
        $$$"""{"id": "{{{Ice}}}", "polarity": "harmful", "tier": "hard", "duration": [{"turns": 1}], "boss": {"downgrade": "none"}, "relations": [{"kind": "cancel", "with": "{{{Fire}}}"}, {"kind": "onEnd", "reasons": ["cancelled"], "apply": "{{{X}}}"}]}""",
        $$$"""{"id": "{{{Fire}}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 1}], "relations": [{"kind": "cancel", "with": "{{{Ice}}}"}]}""",
        // A staged chain whose then overrides the staged instance itself.
        $$$"""{"id": "{{{Stage}}}", "polarity": "harmful", "tier": "major", "flags": {"combatOnly": true}, "intensity": {"kind": "staged", "stages": 2}, "duration": [{"staged": {"stages": 2, "save": "fortitude", "cap": 3, "then": "{{{After}}}"}}]}""",
        $$$"""{"id": "{{{After}}}", "polarity": "harmful", "tier": "hard", "duration": [{"turns": 1}], "boss": {"downgrade": "none"}, "relations": [{"kind": "override", "target": {"condition": "{{{Stage}}}"}}]}""",
    ];

    // An at-will curse: single, range 6, a reflex save, no damage; effects [A, B].
    private static readonly ImmutableArray<AbilityDefinition> RelAbilities =
    [
        new(AbilityFixtures.File, Douse, AbilityKind.AtWill, new AbilityCost(CostKind.Action), null,
            new TargetSpec(TargetShape.Single, 6, 1, 0, false), new SaveResolve(Save.Reflex), [], [new(A), new(B)], null),
    ];

    private static readonly RulesContext R = RulesContext.Create(
        Load([.. EffectRecords, ContestKit.Def(AbilityFixtures.Clumsy, "condition", ContestKit.Add("reflex", -50))], [.. Records, .. Extra]),
        pools: AbilityFixtures.PoolTable,
        abilities: [.. AbilityFixtures.Definitions, .. RelAbilities]);

    // P1 and P2 (party), E3 and E4 (enemy), seed 7, floor 3, in round 1 with P1 holding the turn in its Act phase.
    private static GameState Fight() =>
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
            Floor = 3,
            Combat = new CombatState([P1, P2, E3, E4], 0, 1),
            Step = ClockStep.Act,
            Phase = 5,
        };

    private static EffectSource From(UnitId? unit) => new(unit);

    private static GameState Insert(GameState s, string id, UnitId holder, UnitId? source) =>
        Conditions.Insert(R, s, id, holder, From(source), new ConditionInsert(RecordedDifficulty: Difficulty)).Next;

    private static ConditionApplication App(string id, UnitId target, UnitId? source) =>
        new(id, target, From(source), ConditionEntry.SkillAction, RecordedDifficulty: Difficulty);

    private static long Seq(GameState s, string id, UnitId holder) => Assert.Single(s.Effects, e => e.EffectId == id && e.Holder == holder).Seq;

    private static ConditionState State(GameState s, string id, UnitId holder) =>
        Assert.Single(s.Effects, e => e.EffectId == id && e.Holder == holder).Condition!;

    private static bool Holds(GameState s, string id, UnitId holder) => s.Effects.Any(e => e.EffectId == id && e.Holder == holder);

    private static GameState Without(GameState s, UnitId unit) => s with { Units = s.Units.Remove(s.FindUnit(unit)!) };

    // --- onApply ---

    [Fact]
    public void Knock_applies_prone_after_itself()
    {
        var s = Fight();
        long knock = s.NextEffectSeq;
        var (events, next) = Conditions.Apply(R, s, App(Knock, E3, P1));
        Assert.Equal<GameEvent>(
            [
                new ConditionApplied(knock, Knock, E3, From(P1), 1, true),
                new ConditionApplied(knock + 1, Prone, E3, From(P1), 1, true),
            ],
            events.ToArray());

        // The prone is its own instance, from the knock's source, inheriting its difficulty and faction (plan call 8).
        var prone = State(next, Prone, E3);
        Assert.Equal(((long?)Difficulty, (Faction?)Faction.Party, (long?)null), (prone.RecordedDifficulty, prone.SourceFaction, prone.SustainedBy));

        // Prone outlives knock: the knock's end leaves it.
        var (ended, after) = Conditions.End(R, next, knock, ConditionEndReason.Expired);
        Assert.Equal<GameEvent>([new ConditionEnded(knock, Knock, E3, ConditionEndReason.Expired)], ended.ToArray());
        Assert.True(Holds(after, Prone, E3));
        Assert.False(Holds(after, Knock, E3));
    }

    [Fact]
    public void A_held_float_blocks_the_onApply_but_knock_lands()
    {
        var s = Insert(Fight(), Float, E3, E4);
        long knock = s.NextEffectSeq;
        var (events, next) = Conditions.Apply(R, s, App(Knock, E3, P1));
        Assert.Equal<GameEvent>(
            [
                new ConditionApplied(knock, Knock, E3, From(P1), 1, true),
                new ConditionResisted(Prone, E3, From(P1), ConditionResistReason.Blocked),
            ],
            events.ToArray());
        Assert.True(Holds(next, Knock, E3));
        Assert.False(Holds(next, Prone, E3));
    }

    [Fact]
    public void An_onApply_override_breaking_the_party_facing_band_is_resisted_PartyFacing()
    {
        // Daze with turns:2 is within the enemy-facing major band but not the party-facing turn-part one (turns:1).
        var s = Fight();
        long jolt = s.NextEffectSeq;
        var (events, next) = Conditions.Apply(R, s, App(Jolt, P1, E3));
        Assert.Equal<GameEvent>(
            [
                new ConditionApplied(jolt, Jolt, P1, From(E3), 1, true),
                new ConditionResisted(Daze, P1, From(E3), ConditionResistReason.PartyFacing),
            ],
            events.ToArray());
        Assert.False(Holds(next, Daze, P1));

        // On an enemy the override lands as the record's data says.
        var (_, enemy) = Conditions.Apply(R, s, App(Jolt, E3, P1));
        Assert.Equal([new DurationTerm.Turns(2)], State(enemy, Daze, E3).Terms.ToArray());
    }

    [Fact]
    public void An_onApply_to_source_goes_to_the_source_and_is_skipped_when_it_is_gone_or_the_environment()
    {
        var s = Fight();
        long lure = s.NextEffectSeq;
        var (events, next) = Conditions.Apply(R, s, App(Lure, E3, P1));
        Assert.Equal<GameEvent>(
            [
                new ConditionApplied(lure, Lure, E3, From(P1), 1, true),
                new ConditionApplied(lure + 1, Prone, P1, From(P1), 1, true),
            ],
            events.ToArray());
        Assert.True(Holds(next, Prone, P1));

        // The environment: no recipient.
        var (environment, _) = Conditions.Apply(R, s, App(Lure, E3, null));
        Assert.Equal<GameEvent>([new ConditionApplied(lure, Lure, E3, From(null), 1, true)], environment.ToArray());

        // A gone source (its faction given): no recipient.
        var (gone, _) = Conditions.Apply(R, Without(s, P2), App(Lure, E3, P2) with { SourceFaction = Faction.Party });
        Assert.Equal<GameEvent>([new ConditionApplied(lure, Lure, E3, From(P2), 1, true)], gone.ToArray());
    }

    // --- onEnd ---

    [Fact]
    public void Haste_expiring_applies_daze_after_its_end()
    {
        var s = Insert(Fight(), Haste, E3, E4);
        long haste = Seq(s, Haste, E3);
        long daze = s.NextEffectSeq;
        var (events, next) = Conditions.End(R, s, haste, ConditionEndReason.Expired);
        Assert.Equal<GameEvent>(
            [
                new ConditionEnded(haste, Haste, E3, ConditionEndReason.Expired),
                new ConditionApplied(daze, Daze, E3, From(E4), 1, true),
            ],
            events.ToArray());
        Assert.Equal(((long?)Difficulty, (Faction?)Faction.Enemy), (State(next, Daze, E3).RecordedDifficulty, State(next, Daze, E3).SourceFaction));

        // A dead source still works: the haste's recorded faction is inherited.
        var dead = Without(s, E4);
        var (afterDeath, gone) = Conditions.End(R, dead, haste, ConditionEndReason.Expired);
        Assert.Contains(new ConditionApplied(daze, Daze, E3, From(E4), 1, true), afterDeath);
        Assert.Equal(((long?)Difficulty, (Faction?)Faction.Enemy), (State(gone, Daze, E3).RecordedDifficulty, State(gone, Daze, E3).SourceFaction));
    }

    [Fact]
    public void A_cancelled_haste_applies_nothing()
    {
        var s = Insert(Fight(), Haste, E3, E4);
        long haste = Seq(s, Haste, E3);
        var (events, next) = Conditions.Apply(R, s, App(Chill, E3, P1));
        Assert.Equal<GameEvent>(
            [
                new ConditionEnded(haste, Haste, E3, ConditionEndReason.Cancelled),
                new ConditionResisted(Chill, E3, From(P1), ConditionResistReason.Cancelled),
            ],
            events.ToArray());
        Assert.False(Holds(next, Daze, E3));
        Assert.False(Holds(next, Chill, E3));
        Assert.False(Holds(next, Haste, E3));
    }

    [Fact]
    public void Combat_start_and_transformed_ends_run_no_onEnd()
    {
        var s = Insert(Fight(), Haste, E3, E4);
        long haste = Seq(s, Haste, E3);
        var (events, _) = Conditions.End(R, s, haste, ConditionEndReason.CombatStart);
        Assert.Equal<GameEvent>([new ConditionEnded(haste, Haste, E3, ConditionEndReason.CombatStart)], events.ToArray());
        (events, _) = Conditions.End(R, s, haste, ConditionEndReason.Transformed);
        Assert.Equal<GameEvent>([new ConditionEnded(haste, Haste, E3, ConditionEndReason.Transformed)], events.ToArray());
    }

    // --- cancel (Review Focus 5) ---

    [Fact]
    public void Scorch_on_soak_cancels_both_and_stops()
    {
        var s = Insert(Fight(), Soak, E3, E4);
        long soak = Seq(s, Soak, E3);
        var (events, next, outcome, ran) = Conditions.Run(R, s, App(Scorch, E3, P1));
        Assert.Equal<GameEvent>(
            [
                new ConditionEnded(soak, Soak, E3, ConditionEndReason.Cancelled),
                new ConditionResisted(Scorch, E3, From(P1), ConditionResistReason.Cancelled),
            ],
            events.ToArray());
        Assert.Equal((ConditionOutcomeKind.Resisted, (ConditionResistReason?)ConditionResistReason.Cancelled), (outcome.Kind, outcome.Reason));
        Assert.Equal(PipelineStep.CancelOverride, ran[^1]);
        Assert.False(Holds(next, Soak, E3));
        Assert.False(Holds(next, Scorch, E3));
        var would = Conditions.Would(R, s, App(Scorch, E3, P1));
        Assert.Equal((outcome.Kind, outcome.Reason), (would.Kind, would.Reason));
    }

    [Fact]
    public void A_cancel_ends_with_onEnd_then_Steeled_then_the_resist()
    {
        // Review Focus 5: ConditionEnded(B, Cancelled), B's onEnd, Steeled, ConditionResisted(A, Cancelled).
        var s = Insert(Fight(), Ice, E3, E4);
        long ice = Seq(s, Ice, E3);
        long x = s.NextEffectSeq;
        var (events, next) = Conditions.Apply(R, s, App(Fire, E3, P1));
        Assert.Equal<GameEvent>(
            [
                new ConditionEnded(ice, Ice, E3, ConditionEndReason.Cancelled),
                new ConditionApplied(x, X, E3, From(E4), 1, true),
                new ConditionApplied(x + 1, Conditions.SteeledId, E3, From(E3), 1, true),
                new ConditionResisted(Fire, E3, From(P1), ConditionResistReason.Cancelled),
            ],
            events.ToArray());
        Assert.False(Holds(next, Fire, E3));
    }

    // --- override ---

    [Fact]
    public void Soak_overrides_grime()
    {
        var s = Insert(Fight(), Grime, E3, E4);
        long grime = Seq(s, Grime, E3);
        long soak = s.NextEffectSeq;
        var (events, next) = Conditions.Apply(R, s, App(Soak, E3, P1));
        Assert.Equal<GameEvent>(
            [
                new ConditionEnded(grime, Grime, E3, ConditionEndReason.Overridden),
                new ConditionApplied(soak, Soak, E3, From(P1), 1, true),
            ],
            events.ToArray());
        Assert.True(Holds(next, Soak, E3));
        Assert.False(Holds(next, Grime, E3));
    }

    // --- transform ---

    [Fact]
    public void Chill_on_soak_transforms_into_freeze_and_consumes_soak()
    {
        var s = Insert(Fight(), Soak, E3, E4);
        long soak = Seq(s, Soak, E3);
        long freeze = s.NextEffectSeq;
        var (events, next, outcome, ran) = Conditions.Run(R, s, App(Chill, E3, P1));
        Assert.Equal<GameEvent>(
            [
                new ConditionApplied(freeze, Freeze, E3, From(P1), 1, true),
                new ConditionEnded(soak, Soak, E3, ConditionEndReason.Transformed),
            ],
            events.ToArray());
        Assert.Equal((ConditionOutcomeKind.Applied, Freeze, true), (outcome.Kind, outcome.ConditionId, outcome.TransformUsed));
        Assert.Contains(PipelineStep.Recheck, ran);
        Assert.True(Holds(next, Freeze, E3));
        Assert.False(Holds(next, Soak, E3));
        Assert.False(Holds(next, Chill, E3));
    }

    [Fact]
    public void A_consumed_source_runs_no_onEnd_and_is_not_overridden_while_pending()
    {
        // Res overrides Src, but Src is the pending transform source: it ends Transformed, with no onEnd (Prone).
        var s = Insert(Fight(), Src, E3, E4);
        long src = Seq(s, Src, E3);
        long res = s.NextEffectSeq;
        var (events, next) = Conditions.Apply(R, s, App(X, E3, P1));
        Assert.Equal<GameEvent>(
            [
                new ConditionApplied(res, Res, E3, From(P1), 1, true),
                new ConditionEnded(src, Src, E3, ConditionEndReason.Transformed),
            ],
            events.ToArray());
        Assert.False(Holds(next, Prone, E3));
    }

    [Fact]
    public void consumes_false_keeps_the_source()
    {
        var s = Insert(Fight(), Keep, E3, E4);
        long freeze = s.NextEffectSeq;
        var (events, next) = Conditions.Apply(R, s, App(Chill, E3, P1));
        Assert.Equal<GameEvent>([new ConditionApplied(freeze, Freeze, E3, From(P1), 1, true)], events.ToArray());
        Assert.True(Holds(next, Keep, E3));
        Assert.True(Holds(next, Freeze, E3));
    }

    // --- The one-transform rule ---

    [Fact]
    public void One_ability_use_transforms_once()
    {
        // E3 holds two transform sources; the douse carries A then B, each meeting one. Only A transforms.
        var s = AbilityFixtures.InCombat(
            GameState.Create(
                GridMap.Parse(".......", ".......", "......."),
                [AbilityFixtures.Party(1, 1, 1) with { Abilities = [.. AbilityFixtures.AllIds.Append(Douse).OrderBy(id => id, StringComparer.Ordinal)] }, AbilityFixtures.Foe(3, 2, 1)],
                7,
                hero: P1),
            1, 3);
        s = Effects.Apply(s, AbilityFixtures.Clumsy, E3, From(E3));
        s = Insert(s, SrcA, E3, E3);
        s = Insert(s, SrcB, E3, E3);
        long srcA = Seq(s, SrcA, E3);
        long ra = s.NextEffectSeq;
        var r = Engine.Apply(s, new UseAbilityCommand(P1, Douse, new UnitsTarget([E3])), R);
        Assert.True(r.Ok, r.Error.ToString());
        var conditions = r.Events.Where(e => e is ConditionApplied or ConditionEnded or ConditionResisted).ToArray();
        Assert.Equal<GameEvent>(
            [
                new ConditionApplied(ra, Ra, E3, From(P1), 1, true),
                new ConditionEnded(srcA, SrcA, E3, ConditionEndReason.Transformed),
                new ConditionApplied(ra + 1, B, E3, From(P1), 1, true),
            ],
            conditions);
        Assert.True(Holds(r.State, SrcB, E3));
        Assert.False(Holds(r.State, Rb, E3));
    }

    [Fact]
    public void A_transform_results_onApply_never_transforms()
    {
        // C on SrcC becomes Rc, whose onApply gives B: B meets SrcB, but carries a used event, so it lands as B.
        var s = Insert(Insert(Fight(), SrcC, E3, E4), SrcB, E3, E4);
        long srcC = Seq(s, SrcC, E3);
        long rc = s.NextEffectSeq;
        var (events, next, outcome, _) = Conditions.Run(R, s, App(C, E3, P1));
        Assert.Equal<GameEvent>(
            [
                new ConditionApplied(rc, Rc, E3, From(P1), 1, true),
                new ConditionEnded(srcC, SrcC, E3, ConditionEndReason.Transformed),
                new ConditionApplied(rc + 1, B, E3, From(P1), 1, true),
            ],
            events.ToArray());
        Assert.True(outcome.TransformUsed);
        Assert.True(Holds(next, SrcB, E3));
        Assert.False(Holds(next, Rb, E3));

        // An application whose damage event has used its transform never transforms.
        var used = Conditions.Run(R, s, App(B, E3, P1) with { DamageEvent = new DamageEvent(TransformUsed: true) });
        Assert.Equal((ConditionOutcomeKind.Applied, B, true), (used.Outcome.Kind, used.Outcome.ConditionId, used.Outcome.TransformUsed));
        Assert.True(Holds(used.Next, SrcB, E3));
    }

    // --- The staged then (carried item: its end is guarded) ---

    [Fact]
    public void A_then_that_overrides_its_staged_instance_ends_it_once()
    {
        var held = GameState.Create(
            GridMap.Parse(".......", ".......", "......."),
            [
                new Unit(P1, new GridPos(0, 1), Faction.Party, [], Fixtures.Stats, FullHp),
                new Unit(E3, new GridPos(4, 1), Faction.Enemy, [], EnemyStats, 12),
            ],
            7,
            hero: P1) with
        {
            Combat = new CombatState([P1, E3], 0, 1, BeforeRound1: true),
        };
        var (_, s) = Turns.BeginRound1(R, held);
        s = Conditions.Insert(R, s, Stage, E3, From(P1), new ConditionInsert(RecordedDifficulty: 1000)).Next;
        long stage = Seq(s, Stage, E3);
        var log = new List<GameEvent>();
        for (int i = 0; i < 2; i++)
        {
            var r = Engine.Apply(s, new EndTurnCommand(s.Combat!.CurrentUnit), R);
            Assert.True(r.Ok, r.Error.ToString());
            s = r.State;
            log.AddRange(r.Events);
        }

        // The failed save into the last stage applies After, whose override ends the staged instance: no Staged end.
        Assert.Contains(new ConditionEnded(stage, Stage, E3, ConditionEndReason.Overridden), log);
        Assert.DoesNotContain(new ConditionEnded(stage, Stage, E3, ConditionEndReason.Staged), log);
        Assert.Single(log, e => e is ConditionEnded { ConditionId: Stage });
        Assert.True(Holds(s, After, E3));
        Assert.False(Holds(s, Stage, E3));
    }
}
