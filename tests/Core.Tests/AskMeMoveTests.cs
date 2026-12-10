using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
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
}
