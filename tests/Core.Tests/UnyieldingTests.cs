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
/// Unyielding (M1-12b Task 6; plan call 16; CO 12.3): step 5's <c>boss.downgrade</c>, step 7's re-check of the changed
/// condition, Unyielding's turn-part rules, and the <c>boss.downgrade</c> load checks.
/// </summary>
public class UnyieldingTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId P2 = new(2);
    private static readonly UnitId E3 = new(3);
    private static readonly UnitId E4 = new(4);

    // The hero P1 and P2 (party), enemies E3 and E4, seed 7, out of combat on floor 3 of a three-floor route.
    private static GameState Calm() =>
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
        };

    // In round 1 with the order [P1, P2, E3, E4], P1 holding the turn in its Act phase (phase 5).
    private static GameState Fight() =>
        Calm() with { Combat = new CombatState([P1, P2, E3, E4], 0, 1), Step = ClockStep.Act, Phase = 5 };

    // The fight held before round 1 in the given order.
    private static GameState Held(params UnitId[] order) =>
        Calm() with { Combat = new CombatState([.. order], 0, 1, BeforeRound1: true) };

    // E3 Unyielding, in Fight.
    private static GameState Boss() => Insert(Fight(), Conditions.UnyieldingId, E3, E3);

    private static ConditionApplication App(string id, UnitId target, UnitId? source, ImmutableArray<DurationTerm>? duration = null) =>
        new(id, target, new EffectSource(source), ConditionEntry.SkillAction, Duration: duration);

    private static GameState Insert(GameState s, string id, UnitId holder, UnitId? source) =>
        Conditions.Insert(Rules, s, id, holder, new EffectSource(source), ConditionInsert.None).Next;

    // Runs the application through Run, checking that Would and Apply agree with it and that a resist changed nothing.
    private static (ImmutableArray<GameEvent> Events, GameState Next, ConditionOutcome Outcome, ImmutableArray<PipelineStep> Ran) Run(
        GameState s, ConditionApplication app)
    {
        var run = Conditions.Run(Rules, s, app);
        Assert.Equal(run.Outcome.Kind, Conditions.Would(Rules, s, app).Kind);
        Assert.Equal(run.Outcome.ConditionId, Conditions.Would(Rules, s, app).ConditionId);
        var (events, next) = Conditions.Apply(Rules, s, app);
        Assert.Equal(run.Events.ToArray(), events.ToArray());
        if (run.Outcome.Kind == ConditionOutcomeKind.Resisted)
        {
            Assert.Equal(s.Effects.ToArray(), next.Effects.ToArray());
        }

        return run;
    }

    private static ConditionResistReason? Reason(GameState s, ConditionApplication app) => Run(s, app).Outcome.Reason;

    private static bool Holds(GameState s, string id, UnitId holder) => s.Effects.Any(e => e.EffectId == id && e.Holder == holder);

    private static EffectInstance Only(GameState s, string id, UnitId holder) =>
        Assert.Single(s.Effects, e => e.EffectId == id && e.Holder == holder);

    private static readonly ImmutableArray<PipelineStep> Unchanged =
    [
        PipelineStep.Blocks, PipelineStep.Contest, PipelineStep.Gear, PipelineStep.Ward, PipelineStep.Resolve,
        PipelineStep.Transform, PipelineStep.CancelOverride, PipelineStep.Stacking,
    ];

    private static readonly ImmutableArray<PipelineStep> Rechecked =
    [
        PipelineStep.Blocks, PipelineStep.Contest, PipelineStep.Gear, PipelineStep.Ward, PipelineStep.Resolve,
        PipelineStep.Transform, PipelineStep.Recheck, PipelineStep.CancelOverride, PipelineStep.Stacking,
    ];

    // --- The downgrade ---

    [Fact]
    public void Unyielding_turns_Stun_into_its_downgrade()
    {
        var s = Boss();
        long seq = s.NextEffectSeq;
        var (events, next, outcome, ran) = Run(s, App(Stun, E3, P1));
        Assert.Equal(ConditionOutcomeKind.Applied, outcome.Kind);
        Assert.Equal(Daze, outcome.ConditionId);
        Assert.Equal<GameEvent>([new ConditionApplied(seq, Daze, E3, new EffectSource(P1), 1, true)], events.ToArray());
        Assert.True(Holds(next, Daze, E3));
        Assert.False(Holds(next, Stun, E3));
        Assert.Equal(Rechecked.ToArray(), ran.ToArray());

        // The hard condition's duration override does not carry to the downgrade: Daze lands on its own record's terms.
        var window = Run(s, App(Stun, E3, P1, [new DurationTerm.UntilSourceTurnEnd()]));
        Assert.Equal(Daze, window.Outcome.ConditionId);
        Assert.Equal([new DurationTerm.Turns(1)], Only(window.Next, Daze, E3).Condition!.Terms.ToArray());

        // A unit that is not Unyielding takes the Stun, with no re-check.
        var plain = Run(Fight(), App(Stun, E3, P1));
        Assert.Equal(Stun, plain.Outcome.ConditionId);
        Assert.True(Holds(plain.Next, Stun, E3));
        Assert.Equal(Unchanged.ToArray(), plain.Ran.ToArray());

        // A non-hard application on an Unyielding unit is untouched.
        var slow = Run(s, App(Slow, E3, P1));
        Assert.Equal(Slow, slow.Outcome.ConditionId);
        Assert.Equal(Unchanged.ToArray(), slow.Ran.ToArray());
    }

    [Fact]
    public void A_none_downgrade_is_resisted_Unyielding()
    {
        var s = Boss();
        var (events, _, outcome, ran) = Run(s, App(Sleep, E3, P1));
        Assert.Equal(ConditionResistReason.Unyielding, outcome.Reason);
        Assert.Equal(Sleep, outcome.ConditionId);
        Assert.Equal<GameEvent>([new ConditionResisted(Sleep, E3, new EffectSource(P1), ConditionResistReason.Unyielding)], events.ToArray());
        Assert.Equal(
            [PipelineStep.Blocks, PipelineStep.Contest, PipelineStep.Gear, PipelineStep.Ward, PipelineStep.Resolve],
            ran.ToArray());

        // On a unit that is not Unyielding, Sleep lands.
        Assert.Equal(ConditionOutcomeKind.Applied, Run(Fight(), App(Sleep, E3, P1)).Outcome.Kind);
    }

    // --- CO 20.2, verbatim ---

    [Fact]
    public void An_Unyielding_downgrade_is_rechecked_against_composure()
    {
        // A Daze on Unyielding E3 ends: composure follows (a turn-part major ended).
        var dazed = Insert(Boss(), Daze, E3, P1);
        long daze = Only(dazed, Daze, E3).Seq;
        long composed = dazed.NextEffectSeq;
        var (ended, s) = Conditions.End(Rules, dazed, daze, ConditionEndReason.Expired);
        Assert.Equal<GameEvent>(
            [
                new ConditionEnded(daze, Daze, E3, ConditionEndReason.Expired),
                new ConditionApplied(composed, Conditions.ComposedId, E3, new EffectSource(E3), 1, true),
            ],
            ended.ToArray());

        // The Stun passes step 2 (it is no turn-part major), becomes a Daze at step 5, and the re-check resists it.
        var (events, _, outcome, ran) = Run(s, App(Stun, E3, P1));
        Assert.Equal(ConditionResistReason.Composure, outcome.Reason);
        Assert.Equal<GameEvent>([new ConditionResisted(Daze, E3, new EffectSource(P1), ConditionResistReason.Composure)], events.ToArray());
        Assert.Equal(
            [
                PipelineStep.Blocks, PipelineStep.Contest, PipelineStep.Gear, PipelineStep.Ward, PipelineStep.Resolve,
                PipelineStep.Transform, PipelineStep.Recheck,
            ],
            ran.ToArray());
    }

    // --- Unyielding's turn-part rules (CO 12.3) ---

    [Fact]
    public void Unyielding_holds_one_turn_part_major_at_a_time()
    {
        var s = Insert(Boss(), Nausea, E3, P1);

        // A different turn-part major is resisted, a Daze among them, whatever the source.
        Assert.Equal(ConditionResistReason.Unyielding, Reason(s, App(Daze, E3, P1)));
        Assert.Equal(ConditionResistReason.Unyielding, Reason(s, App(Daze, E3, E4)));

        // A Stun's downgrade is a turn-part major too: the re-check resists it.
        var stun = Run(s, App(Stun, E3, P1));
        Assert.Equal(ConditionResistReason.Unyielding, stun.Outcome.Reason);
        Assert.Equal(Daze, stun.Outcome.ConditionId);
        Assert.Contains(PipelineStep.Recheck, stun.Ran);

        // A non-turn-part condition lands beside it, and a unit that is not Unyielding takes a second turn-part major.
        Assert.Equal(ConditionOutcomeKind.Applied, Run(s, App(Slow, E3, P1)).Outcome.Kind);
        Assert.Equal(ConditionOutcomeKind.Applied, Run(Insert(Fight(), Nausea, E3, P1), App(Daze, E3, P1)).Outcome.Kind);
    }

    [Fact]
    public void Unyielding_is_immune_to_the_group_after_one_ends()
    {
        // E3, Unyielding and Dazed, takes the first turn: the Daze ends at its turn end and composure follows.
        var held = Insert(Insert(Held(E3, P1, E4), Conditions.UnyieldingId, E3, E3), Daze, E3, P1);
        var (_, s) = Turns.BeginRound1(Rules, held);
        Assert.Equal(E3, s.Combat!.CurrentUnit);
        s = End(s, out var events);
        Assert.Contains(events, e => e is ConditionEnded { ConditionId: Daze });
        Assert.True(Holds(s, Conditions.ComposedId, E3));

        // In P1's turn: any source's turn-part major is resisted, an ally's included; a Stun's downgrade too.
        Assert.Equal(P1, s.Combat!.CurrentUnit);
        Assert.Equal(ConditionResistReason.Composure, Reason(s, App(Nausea, E3, P1)));
        Assert.Equal(ConditionResistReason.Composure, Reason(s, App(Daze, E3, E4)));
        Assert.Equal(ConditionResistReason.Composure, Reason(s, App(Stun, E3, P1)));
        Assert.Equal(ConditionOutcomeKind.Applied, Run(s, App(Slow, E3, P1)).Outcome.Kind);

        // Through E3's next turn, until the end of its turn-end step; then the group lands again.
        s = End(End(s, out _), out _);
        Assert.Equal(E3, s.Combat!.CurrentUnit);
        Assert.Equal(ConditionResistReason.Composure, Reason(s, App(Daze, E3, P1)));
        s = End(s, out _);
        Assert.False(Holds(s, Conditions.ComposedId, E3));
        Assert.Equal(ConditionOutcomeKind.Applied, Run(s, App(Daze, E3, P1)).Outcome.Kind);
    }

    [Fact]
    public void Unyielding_resists_a_lockout_completer()
    {
        // Nausea then distract completes a lockout: marked hard on a plain unit, resisted Unyielding on E3.
        var plain = Run(Insert(Fight(), Nausea, E3, P1), App(Distract, E3, P1));
        Assert.Equal(ConditionOutcomeKind.Applied, plain.Outcome.Kind);
        Assert.True(Only(plain.Next, Distract, E3).Condition!.MarkedHard);

        var s = Insert(Boss(), Nausea, E3, P1);
        Assert.Equal(ConditionResistReason.Unyielding, Reason(s, App(Distract, E3, P1)));
        Assert.Equal(ConditionResistReason.Unyielding, Reason(s, App(Distract, E3, E4)));
    }

    // Ends the current turn through the engine.
    private static GameState End(GameState s, out ImmutableArray<GameEvent> events)
    {
        var r = Engine.Apply(s, new EndTurnCommand(s.Combat!.CurrentUnit), Rules);
        Assert.True(r.Ok, r.Error.ToString());
        events = r.Events;
        return r.State;
    }

    // --- Validation (CO 7.1, 20.1) ---

    private static ContentLoadException LoadFails(params string[] records) =>
        Assert.Throws<ContentLoadException>(() => Load([], records));

    private static ContentLoadException BuildFails(params string[] records) =>
        Assert.Throws<ContentLoadException>(() => RulesContext.Create(Load([], records)));

    [Fact]
    public void A_hard_record_without_a_downgrade_is_refused()
    {
        var ex = LoadFails("""{"id": "test.x", "polarity": "harmful", "tier": "hard", "duration": [{"turns": 1}]}""");
        Assert.Equal("$.conditions[0].boss.downgrade", ex.Field);
        Assert.Contains("downgrade", ex.Message);

        // The band is checked first, so a band breach keeps its path.
        Assert.Equal(
            "$.conditions[0].duration[0].turns",
            LoadFails("""{"id": "test.x", "polarity": "harmful", "tier": "hard", "duration": [{"turns": 2}]}""").Field);

        // An engineState record needs none; "none" and a non-hard id load.
        RulesContext.Create(Load([], ["""{"id": "test.x", "polarity": "harmful", "tier": "hard", "tags": ["engineState"], "duration": [{"turns": 1}]}"""]));
        RulesContext.Create(Load([], ["""{"id": "test.x", "polarity": "harmful", "tier": "hard", "duration": [{"turns": 1}], "boss": {"downgrade": "none"}}"""]));
        var rules = RulesContext.Create(Load(
            [],
            [
                """{"id": "test.x", "polarity": "harmful", "tier": "hard", "duration": [{"turns": 1}], "boss": {"downgrade": "test.y"}}""",
                """{"id": "test.y", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 1}]}""",
            ]));
        Assert.Equal("test.y", rules.Condition("test.x").Downgrade);
        Assert.Equal("none", RulesContext.Create(Load([], ["""{"id": "test.x", "polarity": "harmful", "tier": "hard", "duration": [{"turns": 1}], "boss": {"downgrade": "none"}}"""])).Condition("test.x").Downgrade);
    }

    [Theory]
    [InlineData("""{"id": "test.x", "polarity": "harmful", "tier": "major", "duration": [{"turns": 1}], "boss": {"downgrade": "none"}}""")]
    [InlineData("""{"id": "test.x", "polarity": "beneficial", "duration": [{"turns": 1}], "boss": {"downgrade": "none"}}""")]
    public void A_downgrade_on_a_non_hard_record_is_refused(string record)
    {
        var ex = LoadFails(record);
        Assert.Equal("$.conditions[0].boss.downgrade", ex.Field);
        Assert.Contains("hard", ex.Message);
    }

    [Fact]
    public void A_downgrade_naming_a_hard_condition_is_refused()
    {
        var ex = BuildFails(
            """{"id": "test.x", "polarity": "harmful", "tier": "hard", "duration": [{"turns": 1}], "boss": {"downgrade": "test.y"}}""",
            """{"id": "test.y", "polarity": "harmful", "tier": "hard", "duration": [{"turns": 1}], "boss": {"downgrade": "none"}}""");
        Assert.Equal("$.conditions[0].boss.downgrade", ex.Field);
        Assert.Contains("hard", ex.Message);

        // Itself, nothing, or an engine grant are refused too.
        Assert.Equal(
            "$.conditions[0].boss.downgrade",
            BuildFails("""{"id": "test.x", "polarity": "harmful", "tier": "hard", "duration": [{"turns": 1}], "boss": {"downgrade": "test.x"}}""").Field);
        var nothing = BuildFails("""{"id": "test.x", "polarity": "harmful", "tier": "hard", "duration": [{"turns": 1}], "boss": {"downgrade": "test.nothing"}}""");
        Assert.Equal("$.conditions[0].boss.downgrade", nothing.Field);
        Assert.Contains("names no condition", nothing.Message);
        Assert.Equal(
            "$.conditions[0].boss.downgrade",
            BuildFails($$$"""{"id": "test.x", "polarity": "harmful", "tier": "hard", "duration": [{"turns": 1}], "boss": {"downgrade": "{{{Conditions.UnyieldingId}}}"}}""").Field);
    }

    [Fact]
    public void Other_boss_keys_stay_refused()
    {
        var ex = LoadFails("""{"id": "test.x", "polarity": "harmful", "tier": "hard", "duration": [{"turns": 1}], "boss": {"downgrade": "none", "resolve": 2}}""");
        Assert.Equal("$.conditions[0].boss.resolve", ex.Field);
        Assert.Contains("M1-24", ex.Message);

        // An empty or non-object boss, and a downgrade that is not an id, are refused.
        Assert.Equal(
            "$.conditions[0].boss",
            LoadFails("""{"id": "test.x", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 1}], "boss": {}}""").Field);
        Assert.Equal(
            "$.conditions[0].boss",
            LoadFails("""{"id": "test.x", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 1}], "boss": "none"}""").Field);
        Assert.Equal(
            "$.conditions[0].boss.downgrade",
            LoadFails("""{"id": "test.x", "polarity": "harmful", "tier": "hard", "duration": [{"turns": 1}], "boss": {"downgrade": 3}}""").Field);
        Assert.Equal(
            "$.conditions[0].boss.downgrade",
            LoadFails("""{"id": "test.x", "polarity": "harmful", "tier": "hard", "duration": [{"turns": 1}], "boss": {"downgrade": "Not An Id"}}""").Field);
    }
}
