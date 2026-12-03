using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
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
/// Routing conditions into the CO 9.2 pipeline (M1-12b Task 3; plan calls 8, 9, 10 and 20): ability <c>effects</c> and
/// trigger <c>applyEffect</c>s that name a condition, the recorded difficulty, the load refusals, and the staged
/// <c>then</c> (Review Focus 3).
/// </summary>
public class ConditionRoutingTests
{
    private static readonly UnitId Hero = new(1);
    private static readonly UnitId P2 = new(2);
    private static readonly UnitId E3 = new(3);
    private static readonly UnitId E4 = new(4);

    private const long Unbeatable = 1000;

    /// <summary>Armour class +50: every attack misses but a natural 20.</summary>
    private const string Armoured = "route.armoured";

    /// <summary>Ability difficulty +3.</summary>
    private const string Sharp = "route.sharp";

    /// <summary>A trait whose <c>unitMoved</c> trigger (scope any) gives the mover <see cref="ConditionFixtures.Slow"/>.</summary>
    private const string Snare = "route.snare";

    /// <summary>An at-will strike: single, range 1, a Strength attack, a flat 1; effects <c>[Slow]</c>.</summary>
    private const string Hex = "route.hex";

    /// <summary>An at-will curse: single, range 6, a reflex save, no damage; effects <c>[Slow]</c>.</summary>
    private const string Curse = "route.curse";

    private static readonly ImmutableArray<AbilityDefinition> RouteAbilities =
    [
        new(AbilityFixtures.File, Hex, AbilityKind.AtWill, new AbilityCost(CostKind.Action), null,
            new TargetSpec(TargetShape.Single, 1, 1, 0, false), new AttackResolve(new AttackSpec(Stats.Ability.Strength, true)),
            [new DamagePart(DamageType.Bludgeoning, 0, 0, 1)], [new(Slow)], null),
        new(AbilityFixtures.File, Curse, AbilityKind.AtWill, new AbilityCost(CostKind.Action), null,
            new TargetSpec(TargetShape.Single, 6, 1, 0, false), new SaveResolve(Save.Reflex), [], [new(Slow)], null),
    ];

    private static readonly string[] RouteEffects =
    [
        ContestKit.Def(AbilityFixtures.Clumsy, "condition", ContestKit.Add("reflex", -50)),
        ContestKit.Def(AbilityFixtures.Nimble, "condition", ContestKit.Add("reflex", 50)),
        ContestKit.Def(AbilityFixtures.Exposed, "condition", ContestKit.Add("armourClass", -50)),
        ContestKit.Def(Armoured, "condition", ContestKit.Add("armourClass", 50)),
        ContestKit.Def(Sharp, "gear", ContestKit.Add("abilityDifficulty", 3)),
        $$"""{"id": "{{Snare}}", "kind": "trait", "triggers": [{"on": "unitMoved", "scope": "any", "do": [{"applyEffect": "{{Slow}}", "to": "subject"}]}]}""",
    ];

    private static readonly RulesContext RouteRules = RulesContext.Create(
        Load([.. EffectRecords, .. RouteEffects], Records),
        pools: AbilityFixtures.PoolTable,
        abilities: [.. AbilityFixtures.Definitions, .. RouteAbilities]);

    private static readonly GridMap Open = GridMap.Parse(".......", ".......", ".......");

    // The hero (1,1) beside foe 3 (2,1), foe 4 (5,1); the hero's turn of round 1. Effects land on the unit named.
    private static GameState Fight(ulong seed, params (UnitId Unit, string Effect)[] effects)
    {
        ImmutableArray<string> held = [.. AbilityFixtures.AllIds.Concat([Hex, Curse]).OrderBy(id => id, StringComparer.Ordinal)];
        var s = AbilityFixtures.InCombat(
            GameState.Create(
                Open,
                [AbilityFixtures.Party(1, 1, 1) with { Abilities = held }, AbilityFixtures.Foe(3, 2, 1), AbilityFixtures.Foe(4, 5, 1)],
                seed,
                hero: Hero),
            1, 3, 4);
        foreach (var (unit, effect) in effects)
        {
            s = Effects.Apply(s, effect, unit, new EffectSource(unit));
        }

        return s;
    }

    private static StepResult Use(GameState s, string ability, UnitId target)
    {
        var r = Engine.Apply(s, new UseAbilityCommand(Hero, ability, new UnitsTarget([target])), RouteRules);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    private static ConditionState StateOf(GameState s, string id, UnitId holder) =>
        Assert.Single(s.Effects, e => e.EffectId == id && e.Holder == holder).Condition!;

    // --- Routing (plan calls 8 and 9) ---

    [Fact]
    public void An_ability_condition_lands_from_the_user_with_its_difficulty()
    {
        // An attack records the user's abilityDifficulty at Land.
        var s = Fight(7, (E3, AbilityFixtures.Exposed));
        long difficulty = Effects.Number(RouteRules, s, Hero, "abilityDifficulty");
        var r = Use(s, Hex, E3);
        Assert.True(Assert.Single(r.Events.OfType<AttackRolled>()).Result.Hit);
        var applied = Assert.Single(r.Events.OfType<ConditionApplied>());
        Assert.Equal((Slow, E3, new EffectSource(Hero), 1, true), (applied.ConditionId, applied.Holder, applied.Source, applied.Value, applied.New));
        Assert.DoesNotContain(r.Events, e => e is EffectApplied);
        Assert.Equal(difficulty, StateOf(r.State, Slow, E3).RecordedDifficulty);

        // A save ability records the use's save difficulty.
        s = Fight(7, (E3, AbilityFixtures.Clumsy));
        long dc = Resolution.Difficulty(RouteRules, s, Hero, RouteRules.Ability(Curse));
        r = Use(s, Curse, E3);
        Assert.False(Assert.Single(r.Events.OfType<SaveRolled>()).Result.Success);
        applied = Assert.Single(r.Events.OfType<ConditionApplied>());
        Assert.Equal((Slow, E3, new EffectSource(Hero)), (applied.ConditionId, applied.Holder, applied.Source));
        Assert.DoesNotContain(r.Events, e => e is EffectApplied);
        Assert.Equal(dc, StateOf(r.State, Slow, E3).RecordedDifficulty);
    }

    [Fact]
    public void A_miss_applies_and_emits_nothing()
    {
        var r = Use(Fight(7, (E3, Armoured)), Hex, E3);
        Assert.False(Assert.Single(r.Events.OfType<AttackRolled>()).Result.Hit);
        Assert.DoesNotContain(r.Events, e => e is ConditionApplied or ConditionResisted or EffectApplied);
        Assert.DoesNotContain(r.State.Effects, e => e.EffectId == Slow);
    }

    [Fact]
    public void A_passed_save_emits_SavePassed()
    {
        var r = Use(Fight(7, (E3, AbilityFixtures.Nimble)), Curse, E3);
        Assert.True(Assert.Single(r.Events.OfType<SaveRolled>()).Result.Success);
        Assert.Equal(
            new ConditionResisted(Slow, E3, new EffectSource(Hero), ConditionResistReason.SavePassed),
            Assert.Single(r.Events.OfType<ConditionResisted>()));
        Assert.DoesNotContain(r.Events, e => e is ConditionApplied or EffectApplied);
        Assert.DoesNotContain(r.State.Effects, e => e.EffectId == Slow);
    }

    [Fact]
    public void A_trigger_applyEffect_of_a_condition_goes_through_the_pipeline()
    {
        // The hero holds the snare; foe 3 would pass any reflex save, but a trigger action skips the contest.
        var s = Fight(7, (Hero, Snare), (Hero, Sharp), (E3, AbilityFixtures.Nimble));
        long difficulty = Effects.Number(RouteRules, s, Hero, "abilityDifficulty");
        Assert.NotEqual(difficulty, Effects.Number(RouteRules, s, E3, "abilityDifficulty"));
        long seq = s.NextEffectSeq;

        var (state, events) = TriggerDispatch.Run(RouteRules, s, [new UnitMoved(E3, new GridPos(2, 1), new GridPos(2, 2))]);

        Assert.Contains(new ConditionApplied(seq, Slow, E3, new EffectSource(Hero), 1, true), events);
        Assert.DoesNotContain(events, e => e is EffectApplied or ConditionResisted);
        Assert.Equal(difficulty, StateOf(state, Slow, E3).RecordedDifficulty);
    }

    // --- Load refusals (plan call 10) ---

    private static AbilityDefinition Ability(string id, AbilityKind kind, PoolUse? pool, params string[] effects) =>
        kind == AbilityKind.Reaction
            ? new(AbilityFixtures.File, id, kind, new AbilityCost(CostKind.Reaction), pool, null, null, [], [.. effects.Select(e => new AbilityEffect(e))],
                new ReactionSpec(ReactionTrigger.OwnSave, 2, ReactionMode.Never))
            : new(AbilityFixtures.File, id, kind, new AbilityCost(CostKind.Action), pool,
                new TargetSpec(TargetShape.Single, 1, 1, 0, false), null, [], [.. effects.Select(e => new AbilityEffect(e))], null);

    private static RulesContext WithAbility(AbilityDefinition ability) =>
        RulesContext.Create(ConditionFixtures.Content, pools: AbilityFixtures.PoolTable, abilities: [ability]);

    [Theory]
    [InlineData(Conditions.SteeledId)]
    [InlineData(Conditions.UnyieldingId)]
    [InlineData(Conditions.ComposedId)]
    public void Core_ids_are_refused_in_effects_and_applyEffect(string id)
    {
        var ability = Assert.Throws<ContentLoadException>(() =>
            WithAbility(Ability("test.grant", AbilityKind.Limited, new PoolUse(AbilityFixtures.CampPool, 1), id)));
        Assert.Equal(("test/abilities", "$.abilities[test.grant].effects[0]"), (ability.File, ability.Field));
        Assert.Contains("engine grants only (CO 7.2)", ability.Message);

        // Every core id (cond.composed one since M1-12b Task 5) reaches the rules build.
        Assert.True(Conditions.IsCoreId(id));
        {
            var trigger = Assert.Throws<ContentLoadException>(() => RulesContext.Create(Load(
                [.. EffectRecords, $$"""{"id": "test.e", "kind": "trait", "triggers": [{"on": "unitMoved", "scope": "holder", "do": [{"applyEffect": "{{id}}", "to": "holder"}]}]}"""],
                Records)));
            Assert.Equal(("effects/effects.json", "$.effects[2].triggers[0].do[0].applyEffect"), (trigger.File, trigger.Field));
            Assert.Contains("engine grants only (CO 7.2)", trigger.Message);

            var own = Assert.Throws<ContentLoadException>(() => RulesContext.Create(Load(
                [],
                [
                    $$"""{"id": "test.c", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 1}], "triggers": [{"on": "unitMoved", "scope": "holder", "do": [{"applyEffect": "{{id}}", "to": "holder"}]}]}""",
                ])));
            Assert.Equal(("conditions/conditions.json", "$.conditions[0].triggers[0].do[0].applyEffect"), (own.File, own.Field));
            Assert.Contains("engine grants only (CO 7.2)", own.Message);
        }
    }

    [Fact]
    public void A_hard_condition_on_a_combatStarted_trigger_is_refused()
    {
        var ex = Assert.Throws<ContentLoadException>(() => RulesContext.Create(Load(
            [.. EffectRecords, $$"""{"id": "test.e", "kind": "trait", "triggers": [{"on": "combatStarted", "scope": "any", "do": [{"applyEffect": "{{Stun}}", "to": "holder"}]}]}"""],
            Records)));
        Assert.Equal(("effects/effects.json", "$.effects[2].triggers[0].do[0].applyEffect"), (ex.File, ex.Field));
        Assert.Contains("combatStarted", ex.Message);

        // A minor condition on combatStarted, and a hard one on another event, load.
        RulesContext.Create(Load(
            [
                .. EffectRecords,
                $$"""{"id": "test.e", "kind": "trait", "triggers": [{"on": "combatStarted", "scope": "any", "do": [{"applyEffect": "{{Slow}}", "to": "holder"}]}]}""",
                $$"""{"id": "test.f", "kind": "trait", "triggers": [{"on": "unitMoved", "scope": "any", "do": [{"applyEffect": "{{Stun}}", "to": "subject"}]}]}""",
            ],
            Records));
    }

    [Theory]
    [InlineData(AbilityKind.AtWill, null)]
    [InlineData(AbilityKind.Limited, null)]
    [InlineData(AbilityKind.Limited, "pool.turn")]
    [InlineData(AbilityKind.Reaction, null)]
    [InlineData(AbilityKind.Reaction, AbilityFixtures.CampPool)]
    public void A_hard_condition_on_an_at_will_or_a_reaction_is_refused(AbilityKind kind, string? pool)
    {
        var use = pool is null ? null : new PoolUse(pool, 1);
        var ex = Assert.Throws<ContentLoadException>(() => WithAbility(Ability("test.hard", kind, use, Slow, Stun)));
        Assert.Equal(("test/abilities", "$.abilities[test.hard].effects[1]"), (ex.File, ex.Field));
        Assert.Contains("CO 7.1", ex.Message);

        // A minor condition loads on the same ability.
        WithAbility(Ability("test.hard", kind, use, Slow));
    }

    [Fact]
    public void A_hard_condition_on_an_ability_that_spends_a_limited_pool_loads()
    {
        var rules = WithAbility(Ability("test.hard", AbilityKind.Limited, new PoolUse(AbilityFixtures.CampPool, 1), Stun));
        Assert.Equal([new AbilityEffect(Stun)], rules.Ability("test.hard").Effects.ToArray());
    }

    [Fact]
    public void The_through_the_pipeline_refusals_are_gone()
    {
        var rules = RulesContext.Create(
            Load(
                [.. EffectRecords, $$"""{"id": "test.e", "kind": "trait", "triggers": [{"on": "unitMoved", "scope": "holder", "do": [{"applyEffect": "{{Slow}}", "to": "holder"}]}]}"""],
                [
                    .. Records,
                    $$"""{"id": "test.c", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 1}], "triggers": [{"on": "unitMoved", "scope": "holder", "do": [{"applyEffect": "{{Daze}}", "to": "holder"}]}]}""",
                ]),
            abilities: [Ability("test.hex", AbilityKind.AtWill, null, Slow)]);
        Assert.Equal([new AbilityEffect(Slow)], rules.Ability("test.hex").Effects.ToArray());
    }

    [Theory]
    [InlineData(Slow)]
    [InlineData(Daze)]
    [InlineData(Conditions.SteeledId)]
    public void A_then_naming_a_non_hard_condition_is_refused(string then)
    {
        var ex = Assert.Throws<ContentLoadException>(() => Load(
            EffectRecords,
            [
                .. Records,
                $$$"""{"id": "test.a", "polarity": "harmful", "tier": "major", "flags": {"combatOnly": true}, "intensity": {"kind": "staged", "stages": 2}, "duration": [{"staged": {"stages": 2, "save": "will", "cap": 2, "then": "{{{then}}}"}}]}""",
            ]));
        Assert.Equal(("conditions/conditions.json", $"$.conditions[{Records.Length}].duration[0].staged.then"), (ex.File, ex.Field));
        Assert.Contains("hard", ex.Message);
    }

    // --- The staged then (plan call 20; Review Focus 3) ---

    /// <summary>As <see cref="ConditionFixtures.Calcify"/>, with <c>then: test.cond.tied</c> (hard, <c>sourceTied</c>).</summary>
    private const string Binding = "route.binding";

    private static readonly RulesContext StagedRules = RulesContext.Create(Load(
        EffectRecords,
        [
            .. Records,
            $$$"""{"id": "{{{Binding}}}", "polarity": "harmful", "tier": "major", "flags": {"combatOnly": true}, "intensity": {"kind": "staged", "stages": 3}, "duration": [{"staged": {"stages": 3, "save": "fortitude", "cap": 3, "then": "{{{Tied}}}"}}]}""",
        ]));

    // A fight being played (as ClockTests' driver): round 1 starts on construction; End ends the current turn through
    // the engine; every command's events are kept.
    private sealed class Play
    {
        public Play(GameState held)
        {
            var (events, s) = Turns.BeginRound1(StagedRules, held);
            S = s;
            Steps.Add(events);
        }

        public GameState S { get; private set; }

        public List<ImmutableArray<GameEvent>> Steps { get; } = [];

        public ImmutableArray<GameEvent> Last => Steps[^1];

        public Play End()
        {
            var r = Engine.Apply(S, new EndTurnCommand(S.Combat!.CurrentUnit), StagedRules);
            Assert.True(r.Ok, r.Error.ToString());
            S = r.State;
            Steps.Add(r.Events);
            return this;
        }

        public Play Insert(string id, UnitId holder, UnitId source)
        {
            var (events, s) = Conditions.Insert(
                StagedRules, S, id, holder, new EffectSource(source), new ConditionInsert(RecordedDifficulty: Unbeatable));
            S = s;
            Steps.Add(events);
            return this;
        }

        public Play Do(Func<GameState, GameState> change)
        {
            S = change(S);
            return this;
        }

        public long Seq(string id, UnitId holder) => Assert.Single(S.Effects, e => e.EffectId == id && e.Holder == holder).Seq;

        public ConditionState State(string id, UnitId holder) => StateOf(S, id, holder);

        public bool Holds(string id, UnitId holder) => S.Effects.Any(e => e.EffectId == id && e.Holder == holder);
    }

    // The hero and P2 (party), E3 (12 HP); the fight held before round 1, the hero first, then E3.
    private static GameState Held() =>
        GameState.Create(
            Open,
            [
                new Unit(Hero, new GridPos(0, 1), Faction.Party, [], Fixtures.Stats, FullHp),
                new Unit(P2, new GridPos(2, 1), Faction.Party, [], Fixtures.Stats, FullHp),
                new Unit(E3, new GridPos(4, 1), Faction.Enemy, [], EnemyStats, 12),
            ],
            7,
            hero: Hero) with
        {
            Combat = new CombatState([Hero, E3], 0, 1, BeforeRound1: true),
        };

    [Fact]
    public void Failing_into_the_last_stage_applies_then_and_ends_Staged()
    {
        var play = new Play(Held());
        play.Insert(Calcify, E3, Hero);
        long calcify = play.Seq(Calcify, E3);

        play.End().End();
        Assert.Equal(2, play.State(Calcify, E3).Value);

        // The second failed save would move it to stage 3: the stun lands from the calcify's source, carrying its
        // difficulty, and the calcify ends Staged.
        long stun = play.S.NextEffectSeq;
        play.End().End();
        var last = play.Last.ToList();
        Assert.False(Assert.Single(last.OfType<SaveRolled>()).Result.Success);
        int applied = last.IndexOf(new ConditionApplied(stun, Stun, E3, new EffectSource(Hero), 1, true));
        int ended = last.IndexOf(new ConditionEnded(calcify, Calcify, E3, ConditionEndReason.Staged));
        Assert.True(applied >= 0 && ended > applied, string.Join(", ", last));
        Assert.False(play.Holds(Calcify, E3));
        var state = play.State(Stun, E3);
        Assert.Equal((0, false, (long?)Unbeatable), (state.TurnsCounted, state.OwnTurn, state.RecordedDifficulty));

        // Applied in the turn-end step, it is not counted that turn and costs the next turn start (CO 20.2).
        play.End();
        Assert.Contains(new TurnStartLost(E3, 1), play.Last);
        Assert.True(play.Holds(Stun, E3));
        play.End();
        Assert.Contains(new ConditionEnded(stun, Stun, E3, ConditionEndReason.Expired), play.Last);
    }

    [Fact]
    public void Then_lands_after_the_source_died()
    {
        // P2, the calcify's source, is gone before the last stage: the stun is still applied from it, with its faction.
        var play = new Play(Held());
        play.Insert(Calcify, E3, P2);
        long calcify = play.Seq(Calcify, E3);
        play.End().End();
        play.Do(s => s with { Units = s.Units.Remove(s.FindUnit(P2)!) });

        long stun = play.S.NextEffectSeq;
        play.End().End();
        Assert.Contains(new ConditionApplied(stun, Stun, E3, new EffectSource(P2), 1, true), play.Last);
        Assert.Contains(new ConditionEnded(calcify, Calcify, E3, ConditionEndReason.Staged), play.Last);
        Assert.Equal(Faction.Party, play.State(Stun, E3).SourceFaction);
    }

    [Fact]
    public void A_resisted_then_keeps_the_stage_below_the_last_until_the_cap()
    {
        // The binding's then is sourceTied: with its source gone, it is resisted (SourceGone), and the binding stays at
        // stage 2 until its cap.
        var play = new Play(Held());
        play.Insert(Binding, E3, P2);
        long binding = play.Seq(Binding, E3);
        play.End().End();
        play.Do(s => s with { Units = s.Units.Remove(s.FindUnit(P2)!) });

        play.End().End();
        Assert.Contains(new ConditionResisted(Tied, E3, new EffectSource(P2), ConditionResistReason.SourceGone), play.Last);
        Assert.DoesNotContain(play.Last, e => e is ConditionEnded);
        Assert.Equal(2, play.State(Binding, E3).Value);

        play.End().End();
        Assert.Contains(new ConditionResisted(Tied, E3, new EffectSource(P2), ConditionResistReason.SourceGone), play.Last);
        Assert.Contains(new ConditionEnded(binding, Binding, E3, ConditionEndReason.Expired), play.Last);
    }
}
