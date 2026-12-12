using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.Fixtures;

namespace Dungeon.Core.Tests;

// The classes share their names with their namespaces, so name them explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// M1-14b Task 5 (plan call 7; AB 7.3, W 8; M1-12a plan call 12): a party provoker whose opportunity attack is on "ask
/// me" suspends the mover's step before any d20, holding it in <see cref="GameState.Moving"/> with a
/// <see cref="DecisionKind.Reaction"/> decision pending. Taking resolves the attack and walks on; declining walks on to
/// the provoker's next candidate, then the next provoker. When the walk finishes the step is taken, and the held events
/// dispatch once, after it. Unless a test says otherwise E3 (a foe) steps W from (2,2) to (1,2) on its turn; P1 (party,
/// the hero) at (3,2) holds the fixture "ask me" opportunity attack, and P2 (party) at (3,1) the <c>always</c> one; the
/// step leaves both zones.
/// </summary>
public class AskMeMoveTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId P2 = new(2);
    private static readonly UnitId E3 = new(3);
    private static readonly UnitId P4 = new(4);
    private static readonly UnitId E4 = new(4);

    private const string Oa = AbilityFixtures.OpportunityAttack;
    private const string OaNever = "test.oa_never";
    private const string OaAsk = "test.oa_ask";
    private const string Exposed = AbilityFixtures.Exposed;
    private const string Guarded = AbilityFixtures.Guarded;
    private const string Watch = "test.watch";
    private const string Mark = "test.mark";

    private static RulesContext R => OpportunityAttackTests.R;

    private static readonly GridMap Open = GridMap.Parse(".........", ".........", ".........", ".........", ".........", ".........");

    private static GridPos P(int x, int y) => new(x, y);

    private static ImmutableArray<string> Sorted(string[] abilities) => [.. abilities.OrderBy(a => a, StringComparer.Ordinal)];

    private static Unit Hero(int id, int x, int y, params string[] abilities) => U(id, x, y) with { Abilities = Sorted(abilities) };

    private static Unit Foe(int id, int x, int y, int hp = 12, params string[] abilities) =>
        new(new UnitId(id), P(x, y), Faction.Enemy, [], EnemyStats, hp) { Abilities = Sorted(abilities) };

    // The units in a fight in id order, `first`'s turn, P1 the hero.
    private static GameState Fight(GridMap map, UnitId first, params Unit[] units)
    {
        var s = GameState.Create(map, [.. units], 7, hero: P1);
        var order = s.Units.Select(u => u.Id).ToImmutableArray();
        return s with { Combat = new CombatState(order, order.IndexOf(first), 1), Step = ClockStep.Act, Phase = 5 };
    }

    private static GameState With(GameState s, UnitId unit, string effect) =>
        Effects.Apply(s, effect, unit, new EffectSource(unit));

    // The usual scene: P1 on "ask me", P2 on always, E3 Guarded (only a natural 20 hits it) on its turn.
    private static GameState Scene(GridMap? map = null) =>
        With(Fight(map ?? Open, E3, Hero(1, 3, 2, OaAsk), Hero(2, 3, 1, Oa), Foe(3, 2, 2)), E3, Guarded);

    private static StepResult Ok(GameState s, Command c)
    {
        var r = Engine.Apply(s, c, R);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    private static MoveCommand Step(Direction d = Direction.W) => new(E3, d);

    private static AnswerDecisionCommand Answer(GameState s, bool take) => new(s.Pending!.Id, take ? Resolution.Take : Resolution.Decline);

    private static ulong Counter(GameState s) => s.Rng.Combat.Counter;

    private static bool Used(GameState s, UnitId unit) => s.FindUnit(unit)!.Budget.ReactionUsed;

    private static (UnitId Reactor, string AbilityId)[] Attacks(StepResult r) =>
        [.. r.Events.OfType<OpportunityAttacked>().Select(e => (e.Reactor, e.AbilityId))];

    private static string Names(StepResult r) => string.Join(", ", r.Events.Select(e => e.GetType().Name));

    // --- The ask (Review Focus 2) ---

    [Fact]
    public void A_party_askMe_holder_is_asked_before_any_d20()
    {
        var s = Scene();
        var r = Ok(s, Step());

        var pending = r.State.Pending!;
        Assert.Equal(DecisionKind.Reaction, pending.Kind);
        Assert.Equal(P1, pending.Unit);
        Assert.Equal(P(3, 2), pending.Source);
        Assert.Equal([Resolution.Decline, Resolution.Take], pending.Options.ToArray());
        Assert.Equal([new DecisionRequested(pending)], r.Events.ToArray());

        var frame = r.State.Moving!;
        Assert.Equal((E3, Direction.W, false, P1, OaAsk), (frame.Mover, frame.Dir, frame.Drag, frame.Reactor, frame.Candidate));
        Assert.Empty(frame.Held);
        Assert.Null(r.State.Resolution);

        // Nothing drawn, nothing spent, nobody moved.
        Assert.Equal(Counter(s), Counter(r.State));
        Assert.Equal(P(2, 2), r.State.FindUnit(E3)!.Pos);
        Assert.Equal(0, r.State.FindUnit(E3)!.Budget.MovementUsed);
        Assert.False(Used(r.State, P1));
        Assert.False(Used(r.State, P2));
    }

    [Fact]
    public void A_monster_is_never_asked()
    {
        // P1 steps W from (2,2), leaving E3 (3,2), whose fixture record defaults to "ask me".
        var s = Fight(Open, P1, Hero(1, 2, 2), Foe(3, 3, 2, 12, OaAsk));
        Assert.Equal(ReactionMode.AskMe, Reactions.Mode(R, s, E3, OaAsk));
        Assert.Equal([E3], Queries.Provokers(R, s, P1, Direction.W, false).ToArray());

        var r = Ok(s, new MoveCommand(P1, Direction.W));
        Assert.Equal([typeof(UnitMoved)], r.Events.Select(e => e.GetType()).ToArray());
        Assert.Null(r.State.Pending);
        Assert.Null(r.State.Moving);
        Assert.False(Used(r.State, E3));
        Assert.Equal(Counter(s), Counter(r.State));

        // And setting "ask me" on a monster is refused.
        Assert.Equal(CommandError.AskMeIsPartyOnly, Engine.Apply(s, new SetReactionPolicyCommand(E3, OaAsk, ReactionMode.AskMe), R).Error);
    }

    [Fact]
    public void Decline_walks_to_the_next_candidate_then_the_next_provoker_then_steps()
    {
        // P1 also holds test.oa_never, set to always: after the declined ask it fires, then P2's.
        var s = With(
            Fight(
                Open,
                E3,
                Hero(1, 3, 2, OaAsk, OaNever) with { Reactions = [new ReactionSetting(OaNever, ReactionMode.Always)] },
                Hero(2, 3, 1, Oa),
                Foe(3, 2, 2)),
            E3,
            Guarded);
        var asked = Ok(s, Step()).State;
        Assert.Equal(OaAsk, asked.Moving!.Candidate);

        var r = Ok(asked, Answer(asked, take: false));
        Assert.Equal(new DecisionResolved(asked.Pending!.Id, P1, Resolution.Decline), r.Events[0]);
        Assert.Equal([(P1, OaNever), (P2, Oa)], Attacks(r));
        Assert.Equal(new UnitMoved(E3, P(2, 2), P(1, 2)), r.Events[^1]);
        Assert.True(Used(r.State, P1));
        Assert.True(Used(r.State, P2));
        Assert.Null(r.State.Pending);
        Assert.Null(r.State.Moving);
        Assert.Equal(1, r.State.FindUnit(E3)!.Budget.MovementUsed);

        // With no other candidate, the decline passes P1 by: P2 attacks, and P1's reaction is not spent.
        var plain = Ok(Scene(), Step()).State;
        var passed = Ok(plain, Answer(plain, take: false));
        Assert.Equal([(P2, Oa)], Attacks(passed));
        Assert.False(Used(passed.State, P1));
        Assert.Equal(new UnitMoved(E3, P(2, 2), P(1, 2)), passed.Events[^1]);
    }

    [Fact]
    public void Take_resolves_the_OA_then_continues()
    {
        var s = Scene();
        var asked = Ok(s, Step()).State;
        var r = Ok(asked, Answer(asked, take: true));

        Assert.Equal(new DecisionResolved(asked.Pending!.Id, P1, Resolution.Take), r.Events[0]);
        Assert.Equal(new OpportunityAttacked(P1, E3, OaAsk), r.Events[1]);
        Assert.Equal(new ReactionTaken(P1, OaAsk), r.Events[2]);
        Assert.Equal([(P1, OaAsk), (P2, Oa)], Attacks(r));
        Assert.Equal([P1, P2], r.Events.OfType<AttackRolled>().Select(a => a.Attacker));
        Assert.Equal(new UnitMoved(E3, P(2, 2), P(1, 2)), r.Events[^1]);
        Assert.True(Used(r.State, P1));
        Assert.True(Used(r.State, P2));
        Assert.Null(r.State.Moving);
        Assert.True(Counter(r.State) - Counter(s) >= 2);
    }

    // --- Equivalence and held events (Review Focus 2) ---

    // P1 (the hero) at (3,2): a Hidden always holder; P2 at (3,1) holds the "ask me" record on `mode` (the record's own
    // default when null); E3 Guarded steps W; P4 far off holds a conditionEnded watcher, which marks P4.
    private static GameState Watched(ReactionMode? mode)
    {
        var b = Hero(2, 3, 1, OaAsk);
        var s = Fight(
            Open,
            E3,
            Hero(1, 3, 2, Oa),
            mode is { } m ? b with { Reactions = [new ReactionSetting(OaAsk, m)] } : b,
            Foe(3, 2, 2),
            Hero(4, 7, 5));
        s = With(With(s, E3, Guarded), P4, Watch);
        return Conditions.Insert(R, s, Catalogue.Hidden, P1, new EffectSource(P1), ConditionInsert.None).Next;
    }

    private static ConditionEnded HiddenEnded(StepResult r) =>
        Assert.Single(r.Events.OfType<ConditionEnded>(), e => e.Holder == P1 && e.ConditionId == Catalogue.Hidden);

    // The save with what the runs set up differently set aside: the ask consumes decision ids, and P2's policy is the
    // runs' input.
    private static string Outcome(GameState s)
    {
        var b = s.FindUnit(P2)!;
        return Snapshot.Save(s with { NextDecisionId = 1, Units = s.Units.SetItem(s.Units.IndexOf(b), b with { Reactions = [] }) });
    }

    // An event as text; a damage roll holds an array, so it is spelled out.
    private static string Text(GameEvent e) => e is DamageRolled d
        ? $"DamageRolled {d.Target.Value} {d.Roll.Crit} {string.Join(";", d.Roll.Parts.Select(p => p.ToString()))}"
        : e.ToString()!;

    private static string[] Texts(IEnumerable<GameEvent> events) =>
        [.. events.Where(e => e is not (DecisionRequested or DecisionResolved)).Select(Text)];

    [Fact]
    public void Declined_equals_never_and_taken_equals_always()
    {
        foreach (bool take in new[] { false, true })
        {
            var auto = Ok(Watched(take ? ReactionMode.Always : ReactionMode.Never), Step());
            Assert.Null(auto.State.Pending);
            Assert.Equal(take ? [(P1, Oa), (P2, OaAsk)] : [(P1, Oa)], Attacks(auto));

            var asked = Ok(Watched(null), Step());
            Assert.NotEmpty(asked.State.Moving!.Held);
            var answered = Ok(asked.State, Answer(asked.State, take));

            Assert.Equal(Outcome(auto.State), Outcome(answered.State));
            Assert.Equal(Texts(auto.Events), Texts([.. asked.Events, .. answered.Events]));
        }
    }

    [Fact]
    public void Held_events_dispatch_once_on_completion()
    {
        var asked = Ok(Watched(null), Step());
        var ended = HiddenEnded(asked);
        Assert.Equal([ended], asked.State.Moving!.Held.ToArray());
        Assert.Equal(typeof(DecisionRequested), asked.Events[^1].GetType());
        Assert.DoesNotContain(asked.Events, e => e is EffectApplied);
        Assert.DoesNotContain(asked.State.Effects, e => e.EffectId == Mark);

        foreach (bool take in new[] { false, true })
        {
            var r = Ok(asked.State, Answer(asked.State, take));
            var marked = Assert.Single(r.Events.OfType<EffectApplied>(), e => e.EffectId == Mark);
            Assert.Equal(P4, marked.Holder);
            int moved = r.Events.IndexOf(Assert.Single(r.Events.OfType<UnitMoved>()));
            Assert.True(r.Events.IndexOf(marked) > moved, Names(r));

            // The held event is not reported again.
            Assert.DoesNotContain(r.Events, e => e is ConditionEnded);
            Assert.Single(r.State.Effects, e => e.EffectId == Mark && e.Holder == P4);
            Assert.Null(r.State.Moving);
        }
    }

    // --- Each step judged on its own ---

    [Fact]
    public void A_holder_that_declined_is_asked_again_on_a_later_leaving_step()
    {
        var s = Ok(Scene(), new SetReactionPolicyCommand(P2, Oa, ReactionMode.Never)).State;
        var asked = Ok(s, Step()).State;
        var first = Ok(asked, Answer(asked, take: false));
        Assert.Equal(P(1, 2), first.State.FindUnit(E3)!.Pos);
        Assert.False(Used(first.State, P1));

        // Back E into P1's zone (an enter provokes nothing), then W again: P1 is asked again.
        var back = Ok(first.State, Step(Direction.E));
        Assert.Equal([typeof(UnitMoved)], back.Events.Select(e => e.GetType()).ToArray());
        var again = Ok(back.State, Step());
        Assert.Equal(DecisionKind.Reaction, again.State.Pending!.Kind);
        Assert.Equal(P1, again.State.Pending.Unit);
        Assert.Equal(OaAsk, again.State.Moving!.Candidate);
        Assert.NotEqual(asked.Pending!.Id, again.State.Pending.Id);
    }

    [Fact]
    public void While_a_move_frame_is_pending_every_other_command_is_DecisionPending()
    {
        var asked = Ok(Scene(), Step()).State;
        Command[] others =
        [
            Step(),
            Step(Direction.E),
            new MoveCommand(P1, Direction.E),
            new EndTurnCommand(E3),
            new StandCommand(E3),
            new EscapeCommand(E3, Skill.Athletics),
            new ReleaseCommand(E3),
            new SetReactionPolicyCommand(P1, OaAsk, ReactionMode.Always),
            new UseAbilityCommand(E3, Oa, new SelfTarget()),
        ];
        foreach (var command in others)
        {
            var r = Engine.Apply(asked, command, R);
            Assert.Equal(CommandError.DecisionPending, r.Error);
            Assert.Same(asked, r.State);
            Assert.Empty(r.Events);
        }

        // A wrong answer is refused too, and the frame stays.
        var wrong = Engine.Apply(asked, new AnswerDecisionCommand(new DecisionId(asked.Pending!.Id.Value + 1), 0), R);
        Assert.Equal(CommandError.WrongDecision, wrong.Error);
        Assert.Same(asked, wrong.State);
    }

    [Fact]
    public void A_take_that_kills_the_mover_ends_the_command_with_no_step()
    {
        // E3 has 1 HP and is Exposed; E4 far off keeps the fight going.
        var s = With(Fight(Open, E3, Hero(1, 3, 2, OaAsk), Hero(2, 3, 1, Oa), Foe(3, 2, 2, 1), Foe(4, 7, 5)), E3, Exposed);
        var asked = Ok(s, Step()).State;
        var r = Ok(asked, Answer(asked, take: true));

        Assert.Equal([(P1, OaAsk)], Attacks(r));
        Assert.Contains(new UnitDied(E3, P(2, 2)), r.Events);
        Assert.DoesNotContain(r.Events, e => e is UnitMoved);
        Assert.Null(r.State.FindUnit(E3));
        Assert.False(Used(r.State, P2));
        Assert.Null(r.State.Moving);
        Assert.Null(r.State.Ended);

        // The vacated turn resumed with E4's.
        Assert.Equal(E4, r.State.Combat!.CurrentUnit);
    }

    // M1-16d-1 Task 6 (W 8 :1034-1046; lead's call 8): the weapon fixtures' rules with the fixture OAs (always and ask me).
    private static readonly RulesContext WR =
        WeaponFixtures.RulesWith([AbilityFixtures.Opportunity(), AbilityFixtures.Opportunity(OaAsk, ReactionMode.AskMe)]);

    private static void AssertRoundTrips(GameState s)
    {
        var json = Snapshot.Save(s);
        var loaded = Snapshot.Load(json);
        Assert.Equal(json, Snapshot.Save(loaded));
        Assert.Equal(StateDigest.Of(s), StateDigest.Of(loaded));
    }

    [Fact]
    public void An_ask_me_opportunity_attack_that_pushes_ends_the_step()
    {
        // P1 (Strength 2, a warhammer, the ask-me OA) at (0,0); E2 (a tough foe, exposed) at (1,1) steps E to (2,1) on its
        // turn. P1 is asked as in the first row; it takes, and the push along (0,0) -> (1,1) moves E2 to (2,2): the step
        // ends there.
        var e2 = new UnitId(2);
        var move = new MoveCommand(e2, Direction.E);
        GameState Make(ulong seed)
        {
            var hero = WeaponFixtures.Hero(1, 0, 0, str: 2);
            Unit[] units = [hero with { Abilities = Sorted([.. hero.Abilities, OaAsk]) }, WeaponFixtures.ToughFoe(2, 1, 1)];
            var s = GameState.Create(Open, units, seed, hero: P1);
            s = WeaponFixtures.Give(WeaponFixtures.Arm(WR, s, P1, "item.weapon.warhammer"), e2, Exposed);
            return WeaponFixtures.InFight(s, e2, P1);
        }

        StepResult Taken(GameState x)
        {
            var asked = Engine.Apply(x, move, WR);
            return Engine.Apply(asked.State, Answer(asked.State, take: true), WR);
        }

        var s = Make(WeaponFixtures.SeedWhere(Make, Taken, WeaponFixtures.PlainHit));
        var asked = Engine.Apply(s, move, WR);
        Assert.True(asked.Ok, asked.Error.ToString());
        var pending = asked.State.Pending!;
        Assert.Equal((DecisionKind.Reaction, P1), (pending.Kind, pending.Unit));
        Assert.Equal([new DecisionRequested(pending)], asked.Events.ToArray());
        Assert.Equal(Counter(s), Counter(asked.State));
        AssertRoundTrips(asked.State);

        var r = Engine.Apply(asked.State, Answer(asked.State, take: true), WR);
        Assert.True(r.Ok, r.Error.ToString());
        Assert.Equal(new DecisionResolved(pending.Id, P1, Resolution.Take), r.Events[0]);
        Assert.Equal([(P1, OaAsk)], Attacks(r));
        var verb = Assert.Single(r.Events.OfType<VerbFired>());
        Assert.Equal((Items.VerbIds.Push, VerbResult.Applied), (verb.Verb, verb.Result));
        Assert.Equal(new UnitMoved(e2, P(1, 1), P(2, 2)), Assert.Single(r.Events.OfType<UnitMoved>()));
        Assert.DoesNotContain(r.Events.Skip(r.Events.IndexOf(verb) + 1), e => e is UnitMoved);
        var mover = r.State.FindUnit(e2)!;
        Assert.Equal(P(2, 2), mover.Pos);
        Assert.Equal((0, 0), (mover.Budget.MovementUsed, mover.Budget.SquaresMoved));
        Assert.Null(r.State.Pending);
        Assert.Null(r.State.Moving);
        AssertRoundTrips(r.State);
    }

    [Fact]
    public void A_resumed_step_onto_a_shrine_raises_its_decision()
    {
        var shrine = GridMap.Parse(".........", ".........", ".*.......", ".........", ".........", ".........");
        var asked = Ok(Scene(shrine), Step()).State;
        var r = Ok(asked, Answer(asked, take: false));

        Assert.Equal(new UnitMoved(E3, P(2, 2), P(1, 2)), r.Events[^2]);
        var requested = Assert.IsType<DecisionRequested>(r.Events[^1]);
        Assert.Equal(DecisionKind.ShrineBoon, requested.Decision.Kind);
        Assert.Equal(P(1, 2), requested.Decision.Source);
        Assert.Equal(DecisionKind.ShrineBoon, r.State.Pending!.Kind);
        Assert.Null(r.State.Moving);
    }

    // --- M1-16d-2 Task 7: ask-me Receive, the Enter frame (lead's calls 1, 2, 9 and 28; Review Focus 2 and 8) ---
    //
    // Unless a row says otherwise: H (1, the hero, a pike, Strength 1: the pike is heavy) at (2,2), its Receive on the
    // policy the row names; M (2, a tough foe, 60 HP) at (5,2) steps W to (4,2) on its turn, entering H's reach from
    // distance 3. Every step is one the engine accepts (no corner cut), and no row is a distance-1 Receive.

    private static readonly UnitId H = new(1);
    private static readonly UnitId M = new(2);
    private static readonly UnitId P3 = new(3);
    private static readonly UnitId P5 = new(5);

    private const string Receive = "verb.receive";
    private const string Pike = "item.weapon.pike";
    private const string MovedWatch = "test.watch_moved";
    private const string MovedMark = "test.moved_mark";
    private const string EndedWatch = "test.watch_ended";
    private const string EndedMark = "test.ended_mark";

    // The weapon fixtures' rules with the fixture OAs (always and ask me) and two watchers: a unitMoved one and a
    // conditionEnded one, each marking its holder.
    private static readonly RulesContext RR = RulesContext.Create(
        ItemFixtures.Repository(
            [
                .. WeaponFixtures.EffectRecords(
                    ContestKit.Def(MovedMark, "trait"),
                    ContestKit.Def(EndedMark, "trait"),
                    $$"""{"id": "{{MovedWatch}}", "kind": "trait", "triggers": [{"on": "unitMoved", "scope": "any", "do": [{"applyEffect": "{{MovedMark}}", "to": "holder"}]}]}""",
                    $$"""{"id": "{{EndedWatch}}", "kind": "trait", "triggers": [{"on": "conditionEnded", "scope": "any", "do": [{"applyEffect": "{{EndedMark}}", "to": "holder"}]}]}"""),
            ]),
        pools: AbilityFixtures.PoolTable,
        abilities: [AbilityFixtures.Opportunity(), AbilityFixtures.Opportunity(OaAsk, ReactionMode.AskMe)],
        items: [.. ItemFixtures.All, WeaponFixtures.Wand]);

    private static readonly GridMap Field =
        GridMap.Parse(".........", ".........", ".........", ".........", ".........", ".........", ".........");

    private static readonly MoveCommand West = new(M, Direction.W);

    private static StepResult Go(GameState s, Command c)
    {
        var r = Engine.Apply(s, c, RR);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    private static GameState Policy(GameState s, UnitId unit, ReactionMode mode) =>
        Go(s, new SetReactionPolicyCommand(unit, Receive, mode)).State;

    private static GameState Edit(GameState s, UnitId unit, Func<Unit, Unit> edit)
    {
        var u = s.FindUnit(unit)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), edit(u)) };
    }

    private static Unit Holding(Unit unit, params string[] abilities) =>
        unit with { Abilities = [.. unit.Abilities.Concat(abilities).Order(StringComparer.Ordinal)] };

    // H, M, then `extra`, on `map`; a fight on M's turn, H next, then the extras; H's Receive on `policy`.
    private static GameState Pikes(ReactionMode policy, GridMap? map = null, ulong seed = 1, params Unit[] extra)
    {
        var s = GameState.Create(
            map ?? Field, [WeaponFixtures.Hero(1, 2, 2, str: 1), WeaponFixtures.ToughFoe(2, 5, 2), .. extra], seed, hero: H);
        s = WeaponFixtures.InFight(WeaponFixtures.Arm(RR, s, H, Pike), [M, H, .. extra.Select(u => u.Id)]);
        return Policy(s, H, policy);
    }

    private static bool Received(IEnumerable<GameEvent> events, UnitId holder) =>
        events.Contains(new ReactionTaken(holder, Receive));

    private static int Count(IEnumerable<GameEvent> events, string mark) =>
        events.Count(e => e is EffectApplied a && a.EffectId == mark);

    // The save with the runs' differences set aside: the ask consumes a decision id, and H's policy is the runs' input.
    private static string ReceiveOutcome(GameState s) =>
        Snapshot.Save(Edit(s, H, u => u with { Reactions = [] }) with { NextDecisionId = 1 });

    [Fact]
    public void An_ask_me_Receive_suspends_after_the_step_before_any_d20()
    {
        var s = Pikes(ReactionMode.AskMe);
        Assert.Equal(ReactionMode.AskMe, Reactions.Mode(RR, s, H, Receive));
        var before = s.FindUnit(M)!.Budget;

        var r = Go(s, West);

        var moved = new UnitMoved(M, P(5, 2), P(4, 2));
        var pending = r.State.Pending!;
        Assert.Equal([moved, new DecisionRequested(pending)], r.Events.ToArray());
        Assert.Equal((DecisionKind.Reaction, H, P(2, 2)), (pending.Kind, pending.Unit, pending.Source));
        Assert.Equal([Resolution.Decline, Resolution.Take], pending.Options.ToArray());

        var frame = r.State.Moving!;
        Assert.Equal(
            (M, Direction.W, false, H, Receive, MovePhase.Enter),
            (frame.Mover, frame.Dir, frame.Drag, frame.Reactor, frame.Candidate, frame.Phase));
        Assert.Equal([moved], frame.Held.ToArray());
        Assert.Null(r.State.Resolution);

        // The step is taken and spent; no d20 is drawn (the step itself draws nothing, so the counter right after the
        // step is the counter before it), and H's reaction is unspent.
        var mover = r.State.FindUnit(M)!;
        Assert.Equal(P(4, 2), mover.Pos);
        Assert.Equal(before.MovementUsed + 1, mover.Budget.MovementUsed);
        Assert.Equal(Counter(s), Counter(r.State));
        Assert.False(Used(r.State, H));
    }

    [Fact]
    public void A_declined_Receive_equals_never_and_a_taken_one_equals_always()
    {
        ulong seed = WeaponFixtures.SeedWhere(x => Pikes(ReactionMode.Always, seed: x), x => Go(x, West), WeaponFixtures.PlainHit);
        foreach (bool take in new[] { false, true })
        {
            var auto = Go(Pikes(take ? ReactionMode.Always : ReactionMode.Never, seed: seed), West);
            Assert.Null(auto.State.Pending);
            Assert.Equal(take, Received(auto.Events, H));

            var asked = Go(Pikes(ReactionMode.AskMe, seed: seed), West);
            Assert.Equal(MovePhase.Enter, asked.State.Moving!.Phase);
            var answered = Go(asked.State, Answer(asked.State, take));

            Assert.Equal(new DecisionResolved(asked.State.Pending!.Id, H, take ? Resolution.Take : Resolution.Decline), answered.Events[0]);
            Assert.Equal(Texts(auto.Events), Texts([.. asked.Events, .. answered.Events]));
            Assert.Equal(ReceiveOutcome(auto.State), ReceiveOutcome(answered.State));
        }
    }

    // H (1) at (2,3) on `first`, P3 (3) at (6,3) on always, both pikes; M (2) steps S from (4,0) to (4,1), entering both
    // reach-2 zones from distance 3.
    private static GameState TwoPikes(ReactionMode first, GridMap map)
    {
        var s = GameState.Create(
            map,
            [WeaponFixtures.Hero(1, 2, 3, str: 1), WeaponFixtures.ToughFoe(2, 4, 0), WeaponFixtures.Hero(3, 6, 3, str: 1)],
            1,
            hero: H);
        s = WeaponFixtures.InFight(WeaponFixtures.Arm(RR, WeaponFixtures.Arm(RR, s, H, Pike), P3, Pike), M, H, P3);
        return Policy(s, H, first);
    }

    [Fact]
    public void A_resumed_Receive_walks_later_receivers_then_the_shrine()
    {
        // M steps S onto the shrine at (4,1). H is asked; on either answer P3 Receives after it, then the shrine asks.
        var shrine = GridMap.Parse(".........", "....*....", ".........", ".........", ".........", ".........", ".........");
        var asked = Go(TwoPikes(ReactionMode.AskMe, shrine), new MoveCommand(M, Direction.S));
        Assert.Equal([H, P3], Queries.Receivers(RR, asked.State, M, Direction.S, false).ToArray());
        Assert.Equal((H, MovePhase.Enter), (asked.State.Moving!.Reactor, asked.State.Moving.Phase));
        Assert.False(Used(asked.State, P3));
        Assert.DoesNotContain(asked.Events, e => e is DecisionRequested { Decision.Kind: DecisionKind.ShrineBoon });

        foreach (bool take in new[] { false, true })
        {
            var r = Go(asked.State, Answer(asked.State, take));

            Assert.IsType<DecisionResolved>(r.Events[0]);
            Assert.Equal(take, Received(r.Events, H));
            int p3 = r.Events.IndexOf(new ReactionTaken(P3, Receive));
            Assert.True(p3 > 0, Names(r));
            if (take)
            {
                Assert.True(r.Events.IndexOf(new ReactionTaken(H, Receive)) < p3);
            }

            var requested = Assert.IsType<DecisionRequested>(r.Events[^1]);
            Assert.Equal((DecisionKind.ShrineBoon, M, P(4, 1)), (requested.Decision.Kind, requested.Decision.Unit, requested.Decision.Source));
            Assert.Equal(DecisionKind.ShrineBoon, r.State.Pending!.Kind);
            Assert.Null(r.State.Moving);
            Assert.DoesNotContain(r.Events, e => e is UnitMoved);
            Assert.Equal(take, Used(r.State, H));
            Assert.True(Used(r.State, P3));
        }
    }

    [Fact]
    public void A_resumed_enter_frame_asks_no_receiver_at_or_below_the_reactor()
    {
        // P1 (2,3) on never, P2 (4,3) on ask me, P3 (6,3) on always, all pikes; E4 (a tough foe) steps S from (4,0) to
        // (4,1), entering all three reach-2 zones from distance 3. P1 Receives but does not fire, and P2 is asked.
        var s = GameState.Create(
            Field,
            [
                WeaponFixtures.Hero(1, 2, 3, str: 1), WeaponFixtures.Hero(2, 4, 3, str: 1), WeaponFixtures.Hero(3, 6, 3, str: 1),
                WeaponFixtures.ToughFoe(4, 4, 0),
            ],
            1,
            hero: P1);
        s = WeaponFixtures.InFight(
            WeaponFixtures.Arm(RR, WeaponFixtures.Arm(RR, WeaponFixtures.Arm(RR, s, P1, Pike), P2, Pike), P3, Pike), E4, P1, P2, P3);
        s = Policy(Policy(s, P1, ReactionMode.Never), P2, ReactionMode.AskMe);

        var asked = Go(s, new MoveCommand(E4, Direction.S)).State;
        Assert.Equal([P1, P2, P3], Queries.Receivers(RR, asked, E4, Direction.S, false).ToArray());
        Assert.Equal((P2, MovePhase.Enter), (asked.Moving!.Reactor, asked.Moving.Phase));
        Assert.False(Used(asked, P1));

        // P1's override hand-edited to always while the step is suspended: the resume still asks no receiver at or below P2.
        var edited = Edit(asked, P1, u => u with { Reactions = [new ReactionSetting(Receive, ReactionMode.Always)] });
        Assert.Equal(ReactionMode.Always, Reactions.Mode(RR, edited, P1, Receive));
        var r = Go(edited, Answer(edited, take: false));

        Assert.Equal([P3], r.Events.OfType<ReactionTaken>().Select(e => e.Reactor).ToArray());
        Assert.False(Used(r.State, P1));
        Assert.False(Used(r.State, P2));
        Assert.True(Used(r.State, P3));
        Assert.DoesNotContain(r.Events, e => e is UnitMoved);
    }

    [Fact]
    public void An_ask_me_OA_then_an_ask_me_Receive_in_one_step_dispatch_held_events_once()
    {
        // Review Focus 8 (carry b): P3 (3) at (6,1), Hidden, holds the always OA; P4 (4) at (6,2) the ask-me OA; P5 far off
        // holds both watchers. M leaves both zones: P3 attacks (its Hidden ends, held), P4 is asked (a Leave frame); the
        // answer takes the step, and H, on ask me, is asked about Receive (an Enter frame) holding the Hidden end and the
        // step. The last answer dispatches each held event exactly once.
        GameState Make(ulong seed)
        {
            var s = Pikes(
                ReactionMode.AskMe,
                seed: seed,
                extra: [Holding(WeaponFixtures.Hero(3, 6, 1), Oa), Holding(WeaponFixtures.Hero(4, 6, 2), OaAsk), WeaponFixtures.Hero(5, 8, 6)]);
            s = WeaponFixtures.Give(WeaponFixtures.Give(s, P5, MovedWatch), P5, EndedWatch);
            return Conditions.Insert(RR, s, Catalogue.Hidden, P3, new EffectSource(P3), ConditionInsert.None).Next;
        }

        foreach (bool take in new[] { false, true })
        {
            var first = Go(Make(1), West);
            var leave = first.State.Moving!;
            Assert.Equal((P4, OaAsk, MovePhase.Leave), (leave.Reactor, leave.Candidate, leave.Phase));
            var ended = Assert.Single(first.Events.OfType<ConditionEnded>(), e => e.Holder == P3 && e.ConditionId == Catalogue.Hidden);
            Assert.Contains(ended, leave.Held);
            Assert.DoesNotContain(first.Events, e => e is UnitMoved);

            var second = Go(first.State, Answer(first.State, take));
            var enter = second.State.Moving!;
            Assert.Equal((H, Receive, MovePhase.Enter), (enter.Reactor, enter.Candidate, enter.Phase));
            var moved = Assert.Single(second.Events.OfType<UnitMoved>());
            Assert.Equal(new UnitMoved(M, P(5, 2), P(4, 2)), moved);
            Assert.Equal(take, second.Events.Any(e => e is OpportunityAttacked { Reactor: var a } && a == P4));
            Assert.Contains(ended, enter.Held);
            Assert.Contains(moved, enter.Held);
            Assert.True(enter.Held.IndexOf(ended) < enter.Held.IndexOf(moved));
            Assert.IsType<DecisionRequested>(second.Events[^1]);

            var third = Go(second.State, Answer(second.State, take));
            Assert.Null(third.State.Moving);
            Assert.Null(third.State.Pending);
            Assert.Equal(take, Received(third.Events, H));
            Assert.DoesNotContain(third.Events, e => e is UnitMoved or ConditionEnded);

            // Each held event dispatched once, by the command that completed the step, and by no other.
            GameEvent[] all = [.. first.Events, .. second.Events, .. third.Events];
            Assert.Equal(1, Count(all, MovedMark));
            Assert.Equal(1, Count(all, EndedMark));
            Assert.Equal(1, Count(third.Events, MovedMark));
            Assert.Equal(1, Count(third.Events, EndedMark));
            Assert.Single(third.State.Effects, e => e.EffectId == MovedMark && e.Holder == P5);
            Assert.Single(third.State.Effects, e => e.EffectId == EndedMark && e.Holder == P5);
        }
    }

    [Fact]
    public void A_resumed_enter_frame_never_steps_again()
    {
        // A plain step (cost 1) and a drag (cost 2): M grapples the party X (3) at (6,2) and drags it W, X following into
        // (5,2). The resume spends no movement and moves nobody.
        GameState Dragging()
        {
            var s = Pikes(ReactionMode.AskMe, extra: [WeaponFixtures.Hero(3, 6, 2)]);
            var (_, grappled, outcome, _) = Conditions.Run(
                RR, s, new ConditionApplication(Catalogue.Grappled, P3, new EffectSource(M), ConditionEntry.SkillAction));
            Assert.Equal(ConditionOutcomeKind.Applied, outcome.Kind);
            return grappled;
        }

        var cases = new (GameState Scene, MoveCommand Move, int Cost)[]
        {
            (Pikes(ReactionMode.AskMe), West, 1),
            (Dragging(), new MoveCommand(M, Direction.W, Drag: true), 2),
        };
        foreach (var (s, move, cost) in cases)
        {
            foreach (bool take in new[] { false, true })
            {
                var before = s.FindUnit(M)!.Budget;
                var asked = Go(s, move);
                Assert.Equal((MovePhase.Enter, move.Drag), (asked.State.Moving!.Phase, asked.State.Moving.Drag));
                var r = Go(asked.State, Answer(asked.State, take));

                Assert.Single([.. asked.Events, .. r.Events], e => e is UnitMoved { Unit: var u } && u == M);
                Assert.DoesNotContain(r.Events, e => e is UnitMoved or ForcedMoved);
                Assert.Equal(take, Received(r.Events, H));
                var after = r.State.FindUnit(M)!;
                Assert.Equal(P(4, 2), after.Pos);
                Assert.Equal(before.MovementUsed + cost, after.Budget.MovementUsed);
                Assert.Equal(before.SquaresMoved + 1, after.Budget.SquaresMoved);
                Assert.Equal(asked.State.FindUnit(M)!.Budget.MovementUsed, after.Budget.MovementUsed);
                if (move.Drag)
                {
                    Assert.Equal(P(5, 2), r.State.FindUnit(P3)!.Pos);
                }

                Assert.Null(r.State.Moving);
                Assert.Null(r.State.Pending);
            }
        }
    }

    [Fact]
    public void An_ask_me_Receive_on_a_shrine_defers_the_shrine_to_the_answer()
    {
        // Review Focus 8 (carry c): M steps onto the shrine at (4,2), entering H's reach.
        var shrine = GridMap.Parse(".........", ".........", "....*....", ".........", ".........", ".........", ".........");
        var asked = Go(Pikes(ReactionMode.AskMe, shrine), West);

        Assert.Equal(DecisionKind.Reaction, asked.State.Pending!.Kind);
        Assert.Equal(MovePhase.Enter, asked.State.Moving!.Phase);
        Assert.Single(asked.Events.OfType<DecisionRequested>());
        Assert.DoesNotContain(asked.Events, e => e is DecisionRequested { Decision.Kind: DecisionKind.ShrineBoon });

        foreach (bool take in new[] { false, true })
        {
            var r = Go(asked.State, Answer(asked.State, take));

            Assert.Equal(take, Received(r.Events, H));
            var requested = Assert.IsType<DecisionRequested>(r.Events[^1]);
            Assert.Equal((DecisionKind.ShrineBoon, M, P(4, 2)), (requested.Decision.Kind, requested.Decision.Unit, requested.Decision.Source));
            Assert.Equal(DecisionKind.ShrineBoon, r.State.Pending!.Kind);
            Assert.Null(r.State.Moving);
        }
    }
    // --- M1-16e-4 Task 6: ask-me Kiter's Step, an Enter frame (lead's calls 12 and 13; Review Focus 1) ---
    //
    // Unless a row says otherwise: the archer K (1, the hero, Strength 1) at (3,2) holds the Kiter's crossbow in its active
    // main hand, its Kiter's Step on ask me; the tough foe E (2) steps E from (1,2) to (2,2) on its turn, adjacent to K
    // from distance 2. K's square is (4,2). The charge fixtures' rules hold the crossbow, the fixture OAs and the watchers.

    private static readonly UnitId K = new(1);
    private static readonly UnitId E = new(2);
    private const string Kiter = PropertyRules.KitersStepId;

    private static readonly RulesContext KR = ChargeFixtures.RulesWith(
        [AbilityFixtures.Opportunity(), AbilityFixtures.Opportunity(OaAsk, ReactionMode.AskMe)],
        ContestKit.Def(MovedMark, "trait"),
        ContestKit.Def(EndedMark, "trait"),
        $$"""{"id": "{{MovedWatch}}", "kind": "trait", "triggers": [{"on": "unitMoved", "scope": "any", "do": [{"applyEffect": "{{MovedMark}}", "to": "holder"}]}]}""",
        $$"""{"id": "{{EndedWatch}}", "kind": "trait", "triggers": [{"on": "conditionEnded", "scope": "any", "do": [{"applyEffect": "{{EndedMark}}", "to": "holder"}]}]}""");

    private static readonly MoveCommand East = new(E, Direction.E);

    private static StepResult KGo(GameState s, Command c)
    {
        var r = Engine.Apply(s, c, KR);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    // `holder` holding the Kiter's crossbow in its active main hand.
    private static GameState Bow(GameState s, UnitId holder)
    {
        s = ItemFixtures.Seed(KR, s, [(ChargeFixtures.KitersCrossbow, new WeaponSetSlot(holder, WeaponSetId.A, Hand.Main), 1)]).State;
        Assert.False(Weapons.IsStrained(KR, s, holder, KR.FindItem(ChargeFixtures.KitersCrossbow)!));
        return s;
    }

    private static int? Uses(GameState s, UnitId holder) =>
        ItemPools.Current(
            KR, s, Inventory.At(s, new WeaponSetSlot(holder, WeaponSetId.A, Hand.Main))!, Kiter);

    private static GameState KiterPolicy(GameState s, UnitId unit, ReactionMode mode) =>
        KGo(s, new SetReactionPolicyCommand(unit, Kiter, mode)).State;

    // K and E, then `extra`, on `map`; a fight on E's turn, K next, then the extras; K with the crossbow on `policy`.
    private static GameState Kiters(ReactionMode policy, GridMap? map = null, params Unit[] extra)
    {
        var s = GameState.Create(
            map ?? Field, [WeaponFixtures.Hero(1, 3, 2, str: 1), WeaponFixtures.ToughFoe(2, 1, 2), .. extra], 1, hero: K);
        s = WeaponFixtures.InFight(Bow(s, K), [E, K, .. extra.Select(u => u.Id)]);
        return KiterPolicy(s, K, policy);
    }

    private static bool Kited(IEnumerable<GameEvent> events, UnitId holder) =>
        events.Contains(new ReactionTaken(holder, Kiter));

    [Fact]
    public void An_ask_me_Kiters_Step_suspends_after_the_step()
    {
        var s = Kiters(ReactionMode.AskMe);
        Assert.Equal(ReactionMode.AskMe, Reactions.Mode(KR, s, K, Kiter));

        var r = KGo(s, East);

        var moved = new UnitMoved(E, P(1, 2), P(2, 2));
        var pending = r.State.Pending!;
        Assert.Equal([moved, new DecisionRequested(pending)], r.Events.ToArray());
        Assert.Equal((DecisionKind.Reaction, K, P(3, 2)), (pending.Kind, pending.Unit, pending.Source));
        Assert.Equal([Resolution.Decline, Resolution.Take], pending.Options.ToArray());

        var frame = r.State.Moving!;
        Assert.Equal(
            (E, Direction.E, false, K, Kiter, MovePhase.Enter),
            (frame.Mover, frame.Dir, frame.Drag, frame.Reactor, frame.Candidate, frame.Phase));
        Assert.Equal([moved], frame.Held.ToArray());

        // K has not stepped, spent or used its reaction.
        Assert.DoesNotContain(r.Events, e => e is UnitMoved { Unit: var u } && u == K);
        Assert.Equal(P(3, 2), r.State.FindUnit(K)!.Pos);
        Assert.Equal(1, Uses(r.State, K));
        Assert.False(Used(r.State, K));
    }

    [Fact]
    public void Taking_it_steps_and_spends()
    {
        var asked = KGo(Kiters(ReactionMode.AskMe), East).State;
        int bow = Inventory.At(asked, new WeaponSetSlot(K, WeaponSetId.A, Hand.Main))!.Id;

        var r = KGo(asked, Answer(asked, take: true));

        Assert.Equal(
            new GameEvent[]
            {
                new DecisionResolved(asked.Pending!.Id, K, Resolution.Take),
                new ReactionTaken(K, Kiter),
                new ItemChargeSpent(K, bow, Kiter),
                new UnitMoved(K, P(3, 2), P(4, 2)),
            },
            r.Events.ToArray());
        Assert.Equal(P(4, 2), r.State.FindUnit(K)!.Pos);
        Assert.True(Used(r.State, K));
        Assert.Equal(0, Uses(r.State, K));
        Assert.Null(r.State.Moving);
        Assert.Null(r.State.Pending);
    }

    [Fact]
    public void Declining_spends_nothing_and_walks_on()
    {
        // K (1) at (3,2) on ask me, K2 (3) at (3,3) on always: both adjacent to (2,2) from distance 2. Declining K leaves K
        // as it was, and the walk goes on to K2, which steps.
        var k2 = new UnitId(3);
        var s = Kiters(ReactionMode.AskMe, extra: [WeaponFixtures.Hero(3, 3, 3, str: 1)]);
        s = Bow(s, k2);
        Assert.Equal(ReactionMode.Always, Reactions.Mode(KR, s, k2, Kiter));
        var asked = KGo(s, East).State;
        Assert.Equal(K, asked.Moving!.Reactor);
        Assert.False(Used(asked, k2));

        var r = KGo(asked, Answer(asked, take: false));

        Assert.Equal(new DecisionResolved(asked.Pending!.Id, K, Resolution.Decline), r.Events[0]);
        Assert.False(Kited(r.Events, K));
        Assert.DoesNotContain(r.Events, e => e is UnitMoved { Unit: var u } && u == K);
        Assert.Equal(P(3, 2), r.State.FindUnit(K)!.Pos);
        Assert.False(Used(r.State, K));
        Assert.Equal(1, Uses(r.State, K));

        Assert.True(Kited(r.Events, k2));
        Assert.True(Used(r.State, k2));
        Assert.Equal(0, Uses(r.State, k2));
        Assert.NotEqual(P(3, 3), r.State.FindUnit(k2)!.Pos);
        Assert.Null(r.State.Moving);
        Assert.Null(r.State.Pending);
    }

    [Fact]
    public void An_ask_me_Receive_then_an_ask_me_Kiters_Step_ask_in_turn()
    {
        // Review Focus 1: the pikeman X (3, Strength 1) at (4,4), on ask me for Receive (its reach-2 zone holds (2,2) and
        // not (1,2)), and K on ask me. X is asked first (the Receive walk), then K (the Kiter walk), never over X's frame.
        // P5 (5) far off holds both watchers: the held step and K's step each dispatch once, by the last answer.
        var x = new UnitId(3);
        GameState Make()
        {
            var s = Kiters(ReactionMode.AskMe, extra: [WeaponFixtures.Hero(3, 4, 4, str: 1), WeaponFixtures.Hero(4, 8, 6), WeaponFixtures.Hero(5, 8, 5)]);
            s = WeaponFixtures.Arm(KR, s, x, Pike);
            Assert.False(Weapons.IsStrained(KR, s, x, KR.FindItem(Pike)!));
            s = KGo(s, new SetReactionPolicyCommand(x, Receive, ReactionMode.AskMe)).State;
            return WeaponFixtures.Give(WeaponFixtures.Give(s, P5, MovedWatch), P5, EndedWatch);
        }

        foreach (bool take in new[] { false, true })
        {
            var first = KGo(Make(), East);
            var receive = first.State.Moving!;
            Assert.Equal((x, Receive, MovePhase.Enter), (receive.Reactor, receive.Candidate, receive.Phase));
            Assert.False(Kited(first.Events, K));
            Assert.Single(first.Events.OfType<DecisionRequested>());

            var second = KGo(first.State, Answer(first.State, take));
            var kiter = second.State.Moving!;
            Assert.Equal((K, Kiter, MovePhase.Enter), (kiter.Reactor, kiter.Candidate, kiter.Phase));
            Assert.Equal((DecisionKind.Reaction, K), (second.State.Pending!.Kind, second.State.Pending.Unit));
            Assert.Equal(take, Received(second.Events, x));
            Assert.IsType<DecisionRequested>(second.Events[^1]);
            Assert.Contains(new UnitMoved(E, P(1, 2), P(2, 2)), kiter.Held);

            var third = KGo(second.State, Answer(second.State, take));
            Assert.Null(third.State.Moving);
            Assert.Null(third.State.Pending);
            Assert.Equal(take, Kited(third.Events, K));

            // Each held event dispatched once, by the command that completed the step: E's step, and K's own on a take.
            GameEvent[] all = [.. first.Events, .. second.Events, .. third.Events];
            int moves = take ? 2 : 1;
            Assert.Equal(moves, Count(all, MovedMark));
            Assert.Equal(moves, Count(third.Events, MovedMark));
            Assert.Equal(0, Count(first.Events, MovedMark) + Count(second.Events, MovedMark));
        }
    }

    [Fact]
    public void An_ask_me_Kiters_Step_on_a_shrine_defers_the_shrine_to_the_answer()
    {
        // Review Focus 1: E steps onto the shrine at (2,2), next to K.
        var shrine = GridMap.Parse(".........", ".........", "..*......", ".........", ".........", ".........", ".........");
        var asked = KGo(Kiters(ReactionMode.AskMe, shrine), East);

        Assert.Equal((DecisionKind.Reaction, K), (asked.State.Pending!.Kind, asked.State.Pending.Unit));
        Assert.Equal(Kiter, asked.State.Moving!.Candidate);
        Assert.Single(asked.Events.OfType<DecisionRequested>());
        Assert.DoesNotContain(asked.Events, e => e is DecisionRequested { Decision.Kind: DecisionKind.ShrineBoon });

        foreach (bool take in new[] { false, true })
        {
            var r = KGo(asked.State, Answer(asked.State, take));

            Assert.Equal(take, Kited(r.Events, K));
            var requested = Assert.Single(r.Events.OfType<DecisionRequested>());
            Assert.Same(requested, r.Events[^1]);
            Assert.Equal((DecisionKind.ShrineBoon, E, P(2, 2)), (requested.Decision.Kind, requested.Decision.Unit, requested.Decision.Source));
            Assert.Equal(DecisionKind.ShrineBoon, r.State.Pending!.Kind);
            Assert.Null(r.State.Moving);
        }
    }
}
