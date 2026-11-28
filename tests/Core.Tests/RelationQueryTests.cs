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
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// The relation data and the query relations (M1-12b Task 7; plan calls 17 and 18; CO 8, 9.1, 17.2, 20.1): <c>implies</c>
/// and <c>suppress</c> are queries, never stored; <c>blocks</c> stops the pipeline at step 2; and every call-17 load rule
/// refuses with its path.
/// </summary>
public class RelationQueryTests
{
    private const string File = "conditions/conditions.json";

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

    private static GameState Insert(GameState s, string id, UnitId holder, UnitId? source, ConditionInsert? options = null) =>
        Conditions.Insert(Rules, s, id, holder, new EffectSource(source), options ?? ConditionInsert.None).Next;

    private static ConditionApplication App(string id, UnitId target, UnitId? source) =>
        new(id, target, new EffectSource(source), ConditionEntry.SkillAction);

    private static EffectInstance Only(GameState s, string id, UnitId holder) =>
        Assert.Single(s.Effects, e => e.EffectId == id && e.Holder == holder);

    private static bool Holds(GameState s, string id, UnitId holder) => s.Effects.Any(e => e.EffectId == id && e.Holder == holder);

    private static long Speed(GameState s, UnitId unit) => Effects.Number(Rules, s, unit, "speed");

    // --- implies ---

    [Fact]
    public void Freeze_implies_incap_as_a_query()
    {
        var s = Fight();
        long before = Speed(s, E3);
        long seq = s.NextEffectSeq;
        var (events, held) = Conditions.Apply(Rules, s, App(Freeze, E3, E4));

        // One instance and one event: the implied flag is never stored (CO 17.2).
        Assert.Equal<GameEvent>([new ConditionApplied(seq, Freeze, E3, new EffectSource(E4), 1, true)], events.ToArray());
        Assert.False(Holds(held, Incap, E3));
        Assert.Equal(before - 3, Speed(held, E3));
        Assert.True(Conditions.Has(Rules, held, E3, Incap));
        Assert.True(Conditions.Has(Rules, held, E3, Freeze));
        Assert.False(Conditions.Has(Rules, held, E4, Incap));
        Assert.Equal([Incap], Relations.Implied(Rules, held, E3).ToArray());

        // Ending the parent ends the flag: one ConditionEnded, the parent's.
        var (ended, after) = Conditions.End(Rules, held, seq, ConditionEndReason.Expired);
        Assert.Equal([new ConditionEnded(seq, Freeze, E3, ConditionEndReason.Expired)], ended.OfType<ConditionEnded>().ToArray());
        Assert.False(Conditions.Has(Rules, after, E3, Incap));
        Assert.Empty(Relations.Implied(Rules, after, E3));
        Assert.Equal(before, Speed(after, E3));
    }

    [Fact]
    public void Implied_flags_follow_their_parents_in_seq_order_first_occurrence_kept()
    {
        var content = Load(
            EffectRecords,
            [
                """{"id": "test.x", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 1}]}""",
                """{"id": "test.y", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 1}]}""",
                """{"id": "test.a", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 1}], "implies": ["test.y", "test.x"]}""",
                """{"id": "test.b", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 1}], "implies": ["test.x"]}""",
            ]);
        var rules = RulesContext.Create(content);
        var s = Conditions.Insert(rules, Fight(), "test.b", E3, new EffectSource(P1), ConditionInsert.None).Next;
        s = Conditions.Insert(rules, s, "test.a", E3, new EffectSource(P1), ConditionInsert.None).Next;
        Assert.Equal(["test.x", "test.y"], Relations.Implied(rules, s, E3).ToArray());
    }

    // --- suppress ---

    [Fact]
    public void Suppressing_a_tick_keeps_its_decay_and_end()
    {
        // Freeze (from E3's ally, so no turn start is lost) suppresses Venom's tick: no tick, but the value decays.
        var play = new Play(Held(P1, E3));
        play.Do(s => Insert(s, Freeze, E3, E4)).Do(s => Insert(s, Venom, E3, P1, new ConditionInsert(Value: 3)));
        long freeze = play.Seq(Freeze, E3);
        Assert.True(Relations.Suppressed(Rules, play.S, Only(play.S, Venom, E3), SuppressPart.Tick));
        Assert.False(Relations.Suppressed(Rules, play.S, Only(play.S, Venom, E3), SuppressPart.Modifiers));

        play.End(); // E3's turn starts: the tick is suppressed.
        Assert.DoesNotContain(play.Last, e => e is DamageDealt d && d.Target == E3);
        Assert.Equal(3, play.State(Venom, E3).Value);

        play.End(); // E3's turn ends: Venom decays as ever, and Freeze runs out.
        Assert.Equal(2, play.State(Venom, E3).Value);
        Assert.Contains(new ConditionEnded(freeze, Freeze, E3, ConditionEndReason.Expired), play.Last);

        play.End(); // With Freeze gone, the tick is back.
        Assert.Contains(play.Last, e => e is DamageDealt { Total: 2 } d && d.Target == E3);

        // A suppressed tick still ends on schedule: Venom 1 decays to 0 under Freeze and ends, never having ticked.
        var last = new Play(Held(P1, E3));
        last.Do(s => Insert(s, Freeze, E3, E4)).Do(s => Insert(s, Venom, E3, P1, new ConditionInsert(Value: 1)));
        long one = last.Seq(Venom, E3);
        last.End().End();
        Assert.Contains(new ConditionEnded(one, Venom, E3, ConditionEndReason.Expired), last.Last);
        Assert.DoesNotContain(last.Log, e => e is DamageDealt d && d.Target == E3);
    }

    [Fact]
    public void Full_suppression_stops_modifiers_and_triggers()
    {
        var s = Fight();
        long before = Speed(s, E3);
        s = Insert(s, Slow, E3, P1);
        s = Insert(s, Watch, E3, P1);
        s = Insert(s, Freeze, E3, P1);
        s = Insert(s, Token, E3, P1);
        Assert.Equal(before - 3, Speed(s, E3));
        Assert.True(Conditions.Has(Rules, s, E3, Incap));

        // Watch fires on a move while nothing suppresses it.
        var moved = new UnitMoved(E3, new GridPos(4, 1), new GridPos(4, 1));
        var (_, free) = TriggerDispatch.Run(Rules, s, [moved]);
        Assert.Contains(free, e => e is EffectApplied { EffectId: Plain });

        // Stone suppresses everything else on its holder: modifiers (Slow's, and Freeze's implies), triggers and ticks.
        s = Insert(s, Stone, E3, P1);
        Assert.Equal(before, Speed(s, E3));
        Assert.False(Conditions.Has(Rules, s, E3, Incap));
        Assert.True(Conditions.Has(Rules, s, E3, Freeze));
        foreach (var part in new[] { SuppressPart.Tick, SuppressPart.Modifiers, SuppressPart.Triggers })
        {
            Assert.True(Relations.Suppressed(Rules, s, Only(s, Slow, E3), part));
        }

        // A suppressor works whatever its own suppression: Stone is not suppressed by itself.
        Assert.False(Relations.Suppressed(Rules, s, Only(s, Stone, E3), SuppressPart.Modifiers));

        // Watch's trigger stays silent, but the token's charge is still spent (suppression never stops an end).
        long token = Only(s, Token, E3).Seq;
        var (after, events) = TriggerDispatch.Run(Rules, s, [moved]);
        Assert.DoesNotContain(events, e => e is EffectApplied);
        Assert.Contains(new ConditionEnded(token, Token, E3, ConditionEndReason.Consumed), events);
        Assert.False(Holds(after, Token, E3));

        // Suppression is the holder's own: E4's Slow is untouched.
        var other = Insert(s, Slow, E4, P1);
        Assert.False(Relations.Suppressed(Rules, other, Only(other, Slow, E4), SuppressPart.Modifiers));
    }

    [Fact]
    public void Steeled_is_never_suppressed()
    {
        // Stone suppresses all, but never Steeled, Unyielding, composure or an engineState record (CO 8).
        var s = Fight();
        s = Insert(s, Conditions.SteeledId, E3, E3);
        s = Insert(s, Conditions.UnyieldingId, E3, E3);
        s = Insert(s, Conditions.ComposedId, E3, E3);
        s = Insert(s, Surprised, E3, null);
        s = Insert(s, Stone, E3, P1);
        foreach (string id in new[] { Conditions.SteeledId, Conditions.UnyieldingId, Conditions.ComposedId, Surprised })
        {
            foreach (var part in new[] { SuppressPart.Tick, SuppressPart.Modifiers, SuppressPart.Triggers })
            {
                Assert.False(Relations.Suppressed(Rules, s, Only(s, id, E3), part));
            }
        }

        // Steeled still resists a hard condition.
        var run = Conditions.Run(Rules, s, App(Stun, E3, P1));
        Assert.Equal(ConditionResistReason.Steeled, run.Outcome.Reason);
    }

    // --- blocks ---

    [Fact]
    public void Blocks_resists_Blocked_and_draws_nothing()
    {
        var s = Insert(Fight(), Float, E3, E4);
        var (events, next, outcome, _) = Conditions.Run(Rules, s, App(Prone, E3, P1));
        Assert.Equal(ConditionResistReason.Blocked, outcome.Reason);
        Assert.Equal<GameEvent>([new ConditionResisted(Prone, E3, new EffectSource(P1), ConditionResistReason.Blocked)], events.ToArray());
        Assert.Equal(s.Rng, next.Rng);
        Assert.Equal(s.Effects.ToArray(), next.Effects.ToArray());
        Assert.Equal(ConditionResistReason.Blocked, Conditions.Would(Rules, s, App(Prone, E3, P1)).Reason);

        // Only the holder's own blocker counts, and only against its target.
        Assert.Equal(ConditionOutcomeKind.Applied, Conditions.Run(Rules, s, App(Prone, E4, P1)).Outcome.Kind);
        Assert.Equal(ConditionOutcomeKind.Applied, Conditions.Run(Rules, s, App(Slow, E3, P1)).Outcome.Kind);

        // A suppressed blocker blocks nothing.
        var stoned = Insert(s, Stone, E3, P1);
        Assert.Equal(ConditionOutcomeKind.Applied, Conditions.Run(Rules, stoned, App(Prone, E3, P1)).Outcome.Kind);
    }

    // --- The load rules (plan call 17), each refused with its path ---

    private const string X = """{"id": "test.x", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 1}]}""";
    private const string H = """{"id": "test.h", "polarity": "harmful", "tier": "hard", "duration": [{"turns": 1}], "boss": {"downgrade": "none"}}""";
    private const string I = """{"id": "test.i", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 1}], "implies": ["test.x"]}""";
    private const string E = """{"id": "test.e", "polarity": "harmful", "tier": "hard", "tags": ["engineState"], "duration": [{"turns": 1}]}""";
    private const string C = """{"id": "test.c", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 1}], "relations": [{"kind": "onEnd", "except": ["cancelled"], "apply": "test.a"}]}""";
    private const string S = """{"id": "test.s", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 1}], "relations": [{"kind": "suppress", "target": {"condition": "test.a"}}]}""";

    private const string A = """{"id": "test.a", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 1}], """;

    [Theory]
    // Refused, with the owner.
    [InlineData(A + """ "relations": [{"kind": "transform", "by": {"damageType": "cold"}, "into": "test.x", "fallback": "none"}]}""", "$.conditions[0].relations[0].by.damageType", "damage-triggered transforms arrive with M2")]
    [InlineData(A + """ "relations": [{"kind": "transform", "by": {"property": "freezing"}, "into": "test.x", "fallback": "none"}]}""", "$.conditions[0].relations[0].by.property", "properties")]
    [InlineData(A + """ "relations": [{"kind": "suppress", "target": {"condition": "test.x"}, "parts": ["cures"]}]}""", "$.conditions[0].relations[0].parts[0]", "M2")]
    [InlineData(A + """ "relations": [{"kind": "implies", "target": {"condition": "test.x"}}]}""", "$.conditions[0].relations[0].kind", "top-level implies")]
    [InlineData(A + """ "relations": [{"kind": "onEnd", "reasons": ["expired", "transformed"], "apply": "test.x"}]}""", "$.conditions[0].relations[0].reasons[1]", "transformed")]
    [InlineData(A + """ "relations": [{"kind": "onEnd", "except": ["combatStart"], "apply": "test.x"}]}""", "$.conditions[0].relations[0].except[0]", "combatStart")]
    // The shapes.
    [InlineData(A + """ "relations": [{"kind": "blocks", "target": {"all": true}}]}""", "$.conditions[0].relations[0].target.all", "suppress")]
    [InlineData(A + """ "relations": [{"kind": "onEnd", "apply": "test.x"}]}""", "$.conditions[0].relations[0]", "reasons or except")]
    [InlineData(A + """ "relations": [{"kind": "cancel", "with": "test.a"}]}""", "$.conditions[0].relations[0].with", "itself")]
    [InlineData(A + """ "relations": [{"kind": "transform", "by": {"condition": "test.x"}, "into": "test.x"}]}""", "$.conditions[0].relations[0].fallback", "fallback")]
    [InlineData(A + """ "relations": [{"kind": "blocks", "target": {"condition": "test.x"}}, {"kind": "blocks", "target": {"condition": "test.x"}}]}""", "$.conditions[0].relations[1]", "twice")]
    [InlineData(A + """ "implies": ["test.x", "test.x"]}""", "$.conditions[0].implies[1]", "twice")]
    [InlineData("""{"id": "test.a", "polarity": "harmful", "tier": "minor", "denies": {"action": true}, "duration": [{"untilRest": true}]}""", "$.conditions[0].denies", "lingering")]
    // Every partner resolves to a condition.
    [InlineData(A + """ "relations": [{"kind": "onApply", "apply": "test.none"}]}""", "$.conditions[0].relations[0].apply", "names no condition")]
    [InlineData(A + """ "relations": [{"kind": "override", "target": {"condition": "test.none"}}]}""", "$.conditions[0].relations[0].target.condition", "names no condition")]
    [InlineData(A + """ "relations": [{"kind": "transform", "by": {"condition": "test.x"}, "into": "test.x", "fallback": "test.none"}]}""", "$.conditions[0].relations[0].fallback", "names no condition")]
    [InlineData(A + """ "implies": ["test.none"]}""", "$.conditions[0].implies[0]", "names no condition")]
    // A cancel is declared on both sides.
    [InlineData(A + """ "relations": [{"kind": "cancel", "with": "test.x"}]}""", "$.conditions[0].relations[0].with", "both sides")]
    // Steeled, Unyielding and an engineState record are never suppressed.
    [InlineData(A + """ "relations": [{"kind": "suppress", "target": {"condition": "cond.steeled"}}]}""", "$.conditions[0].relations[0].target.condition", "never suppressed")]
    [InlineData(A + """ "relations": [{"kind": "suppress", "target": {"condition": "test.e"}}]}""", "$.conditions[0].relations[0].target.condition", "never suppressed")]
    // implies is depth 1 and names no core definition.
    [InlineData(A + """ "implies": ["test.i"]}""", "$.conditions[0].implies[0]", "depth 1")]
    [InlineData(A + """ "implies": ["cond.steeled"]}""", "$.conditions[0].implies[0]", "core")]
    // No onApply/onEnd cycle, and no hard apply target.
    [InlineData(A + """ "relations": [{"kind": "onApply", "apply": "test.c"}]}""", "$.conditions[0].relations[0].apply", "cycle")]
    [InlineData(A + """ "relations": [{"kind": "onApply", "apply": "test.h"}]}""", "$.conditions[0].relations[0].apply", "hard")]
    // Two records may not suppress each other.
    [InlineData(A + """ "relations": [{"kind": "suppress", "target": {"condition": "test.s"}}]}""", "$.conditions[0].relations[0].target", "each other")]
    // A transform fallback names no hard condition (final-review fix F9).
    [InlineData(A + """ "relations": [{"kind": "transform", "by": {"condition": "test.x"}, "into": "test.x", "fallback": "test.h"}]}""", "$.conditions[0].relations[0].fallback", "hard")]
    // An application-level override is checked against the band, as at insert.
    [InlineData(A + """ "relations": [{"kind": "onApply", "apply": "test.x", "duration": [{"turns": 4}]}]}""", "$.conditions[0].relations[0].duration[0].turns", "at most 3 turns")]
    [InlineData(A + """ "relations": [{"kind": "onEnd", "reasons": ["expired"], "apply": "test.x", "value": 2}]}""", "$.conditions[0].relations[0].value", "1 to 1")]
    public void A_relation_rule_is_refused_with_its_path(string record, string path, string problem)
    {
        var ex = Assert.Throws<ContentLoadException>(() => RulesContext.Create(Load(EffectRecords, [record, X, H, I, E, C, S])));
        Assert.Equal((File, path), (ex.File, ex.Field));
        Assert.Contains(problem, ex.Message);
    }

    [Fact]
    public void Two_hard_all_suppressors_load_since_they_are_never_held_together()
    {
        // Final-review fix F8 (CO 19's Petrified and Banished): each suppress {all} matches the other, but both are hard,
        // so exclusivity (CO 6.6) never lets one holder hold both.
        const string Petrify = """{"id": "test.petrify", "polarity": "harmful", "tier": "hard", "duration": [{"turns": 1}], "boss": {"downgrade": "none"}, "relations": [{"kind": "suppress", "target": {"all": true}}]}""";
        const string Banish = """{"id": "test.banish", "polarity": "harmful", "tier": "hard", "duration": [{"turns": 1}], "boss": {"downgrade": "none"}, "relations": [{"kind": "suppress", "target": {"all": true}}]}""";
        var rules = RulesContext.Create(Load(EffectRecords, [Petrify, Banish]));
        Assert.True(rules.Condition("test.petrify").IsHard && rules.Condition("test.banish").IsHard);

        // A non-hard all-suppressor beside a hard one is still refused: the two can be held together.
        const string Hush = """{"id": "test.hush", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 1}], "relations": [{"kind": "suppress", "target": {"all": true}}]}""";
        var ex = Assert.Throws<ContentLoadException>(() => RulesContext.Create(Load(EffectRecords, [Petrify, Hush])));
        Assert.Contains("each other", ex.Message);
    }

    [Fact]
    public void Every_relation_kind_parses_into_its_record()
    {
        var soak = Rules.Condition(Soak);
        Assert.Equal<Relation>(
            [
                new Relation.Cancel(Scorch),
                new Relation.Override(new ConditionSelector(Grime, null, false)),
                new Relation.Transform(Chill, Freeze, Chill, true),
            ],
            soak.Relations.ToArray());
        var freeze = Rules.Condition(Freeze);
        Assert.Equal([Incap], freeze.Implies.ToArray());
        var suppress = Assert.IsType<Relation.Suppress>(Assert.Single(freeze.Relations));
        Assert.Equal(new ConditionSelector(Venom, null, false), suppress.Target);
        Assert.Equal([SuppressPart.Tick], suppress.Parts.ToArray());
        var all = Assert.IsType<Relation.Suppress>(Assert.Single(Rules.Condition(Stone).Relations));
        Assert.Equal([SuppressPart.Tick, SuppressPart.Modifiers, SuppressPart.Triggers], all.Parts.ToArray());
        var onEnd = Assert.IsType<Relation.OnEnd>(Rules.Condition(Haste).Relations[1]);
        Assert.Equal((Daze, true), (onEnd.Apply, onEnd.Except));
        Assert.Equal([ConditionEndReason.Cancelled], onEnd.Reasons.ToArray());
        var onApply = Assert.IsType<Relation.OnApply>(Assert.Single(Rules.Condition(Knock).Relations));
        Assert.Equal((Prone, RelationTo.Holder, (int?)null), (onApply.Apply, onApply.To, onApply.Value));
        Assert.Equal(new Relation.Blocks(new ConditionSelector(Prone, null, false)), Assert.Single(Rules.Condition(Float).Relations));

        // An override, a source recipient, a tag selector and a non-consuming transform all load.
        var rules = RulesContext.Create(Load(
            EffectRecords,
            [
                X,
                A + """ "relations": [{"kind": "onApply", "apply": "test.x", "to": "source", "duration": [{"turns": 2}], "value": 1}, {"kind": "blocks", "target": {"tag": "fear"}}, {"kind": "transform", "by": {"condition": "test.x"}, "into": "test.x", "fallback": "none", "consumes": false}]}""",
            ]));
        var a = rules.Condition("test.a");
        var given = Assert.IsType<Relation.OnApply>(a.Relations[0]);
        Assert.Equal((RelationTo.Source, 1), (given.To, given.Value));
        Assert.Equal([new DurationTerm.Turns(2)], given.Duration!.Value.ToArray());
        Assert.Equal(new Relation.Blocks(new ConditionSelector(null, "fear", false)), a.Relations[1]);
        Assert.Equal(new Relation.Transform("test.x", "test.x", Relation.NoFallback, false), a.Relations[2]);

        // The core definitions carry none.
        Assert.Empty(Rules.Condition(Conditions.SteeledId).Relations);
        Assert.Empty(Rules.Condition(Conditions.SteeledId).Implies);
    }

    // --- A driver: a fight from round 1; End ends the current turn through the engine. ---

    private static GameState Held(params UnitId[] order) =>
        Calm() with { Combat = new CombatState([.. order], 0, 1, BeforeRound1: true) };

    private sealed class Play
    {
        public Play(GameState held)
        {
            var (events, s) = Turns.BeginRound1(Rules, held);
            S = s;
            Steps.Add(events);
        }

        public GameState S { get; private set; }

        public List<ImmutableArray<GameEvent>> Steps { get; } = [];

        public ImmutableArray<GameEvent> Last => Steps[^1];

        public IEnumerable<GameEvent> Log => Steps.SelectMany(e => e);

        public Play End()
        {
            var r = Engine.Apply(S, new EndTurnCommand(S.Combat!.CurrentUnit), Rules);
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

        public long Seq(string id, UnitId holder) => Assert.Single(S.Effects, e => e.EffectId == id && e.Holder == holder).Seq;

        public ConditionState State(string id, UnitId holder) =>
            Assert.Single(S.Effects, e => e.EffectId == id && e.Holder == holder).Condition!;
    }
}
