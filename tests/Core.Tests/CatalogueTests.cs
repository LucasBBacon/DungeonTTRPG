using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;
using Dungeon.Sim.Tools;
using Xunit;
using static Dungeon.Core.Tests.Fixtures;

namespace Dungeon.Core.Tests;

// The classes share their names with their namespaces, so name them explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// The repository's own content (<c>content/</c>), loaded exactly as the content-hashes command reads it, with the
/// ability fixtures and their pools: the M1 condition catalogue on its real ids (M1-13a Task 9; plan call 13).
/// </summary>
public static class Catalogue
{
    /// <summary>The repository content.</summary>
    public static readonly ContentSet Content =
        ContentLoader.Load(ContentDirectory.Read(Path.Combine(RepoRoot.Find(), "content")));

    /// <summary>The rules for <see cref="Content"/>, with the ability fixtures, the wards and the fixture pools.</summary>
    public static readonly RulesContext Rules = RulesContext.Create(
        Content,
        pools: AbilityFixtures.PoolTable,
        abilities: [.. AbilityFixtures.Definitions, .. AbilityFixtures.Wards]);

    public const string Bleeding = "cond.bleeding";
    public const string Dazed = "cond.dazed";
    public const string Dodging = Conditions.DodgingId;
    public const string Frightened = "cond.frightened";
    public const string Grappled = Conditions.GrappledId;
    public const string Grappling = Conditions.GrapplingId;
    public const string Hidden = Conditions.HiddenId;
    public const string Incapacitated = "cond.incapacitated";
    public const string Prone = Conditions.ProneId;
    public const string Stunned = "cond.stunned";
    public const string Surprised = Conditions.SurprisedId;
}

/// <summary>
/// M1-13a Task 9 (plan call 13; CO 18, 20.2): the M1 catalogue's records behave as CO 18 writes them, on the real ids
/// and through the real loader: Stunned, Dazed, Prone, Grappled, Frightened, Dodging and Bleeding, and the per-fight cap.
/// </summary>
public class CatalogueTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId P2 = new(2);
    private static readonly UnitId E3 = new(3);
    private static readonly UnitId E4 = new(4);

    private static readonly RulesContext R = Catalogue.Rules;

    private static readonly AttackSpec Swing = new(Ability.Strength, false);

    private static readonly GridMap Open = GridMap.Parse(".......", ".......", ".......");

    // P2 (0,1) and the hero P1 (1,1), party; E3 (2,1) adjacent to P1, E4 (5,1) four squares off. Out of combat, floor 3
    // of a three-floor route.
    private static GameState Calm(GridMap? map = null) =>
        GameState.Create(
            map ?? Open,
            [
                new Unit(P1, new GridPos(1, 1), Faction.Party, [], Fixtures.Stats, FullHp),
                new Unit(P2, new GridPos(0, 1), Faction.Party, [], Fixtures.Stats, FullHp),
                new Unit(E3, new GridPos(2, 1), Faction.Enemy, [], EnemyStats, 12),
                new Unit(E4, new GridPos(5, 1), Faction.Enemy, [], EnemyStats, 12),
            ],
            7,
            RunConfig.M1 with { RouteFloorCount = 3 },
            hero: P1) with
        {
            Floor = 3,
        };

    // Round 1 with the order [P1, P2, E3, E4], P1 in its Act phase (phase 5).
    private static GameState Fight(GridMap? map = null) =>
        Calm(map) with { Combat = new CombatState([P1, P2, E3, E4], 0, 1), Step = ClockStep.Act, Phase = 5 };

    // The fight held before round 1 in the given order.
    private static GameState Held(params UnitId[] order) =>
        Calm() with { Combat = new CombatState([.. order], 0, 1, BeforeRound1: true) };

    // The hero (1,1) holding every fixture ability, beside foe 3 (2,1); the hero's turn of round 1.
    private static GameState Armed() =>
        AbilityFixtures.InCombat(
            GameState.Create(Open, [AbilityFixtures.Party(1, 1, 1), AbilityFixtures.Foe(3, 2, 1)], 7, hero: P1),
            1, 3);

    private static GameState Insert(GameState s, string id, UnitId holder, UnitId? source, ConditionInsert? options = null) =>
        Conditions.Insert(R, s, id, holder, new EffectSource(source), options ?? ConditionInsert.None).Next;

    private static ConditionApplication App(string id, UnitId target, UnitId? source, int? value = null, int worsen = 0) =>
        new(id, target, new EffectSource(source), ConditionEntry.SkillAction, Value: value, Worsen: worsen);

    private static (ImmutableArray<GameEvent> Events, GameState Next, ConditionOutcome Outcome) Run(GameState s, ConditionApplication app)
    {
        var (events, next, outcome, _) = Conditions.Run(R, s, app);
        return (events, next, outcome);
    }

    private static bool Holds(GameState s, string id, UnitId holder) => s.Effects.Any(e => e.EffectId == id && e.Holder == holder);

    private static EffectInstance Only(GameState s, string id, UnitId holder) =>
        Assert.Single(s.Effects, e => e.EffectId == id && e.Holder == holder);

    private static RollMode Attack(GameState s, UnitId attacker, UnitId defender) =>
        Contests.PrepareAttack(R, s, attacker, defender, Swing).Mode;

    private static CommandError Try(GameState s, string ability) =>
        Engine.Apply(s, new UseAbilityCommand(P1, ability, new UnitsTarget([E3])), R).Error;

    private static (GameState State, ImmutableArray<GameEvent> Events) Dispatch(GameState s, GameEvent e) =>
        TriggerDispatch.Run(R, s, [e]);

    private static GameState Lost(GameState s, UnitId unit, int count)
    {
        var u = s.FindUnit(unit)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), u with { HardTurnsLostThisFight = count }) };
    }

    // A fight being played: round 1 starts on construction; End ends the current turn through the engine; every
    // command's events are kept, in order, in All.
    private sealed class Play
    {
        public Play(GameState held)
        {
            var (events, s) = Turns.BeginRound1(R, held);
            S = s;
            Last = events;
            All = events;
        }

        public GameState S { get; private set; }

        public ImmutableArray<GameEvent> Last { get; private set; }

        public ImmutableArray<GameEvent> All { get; private set; }

        public UnitId Current => S.Combat!.CurrentUnit;

        public Play End()
        {
            var r = Engine.Apply(S, new EndTurnCommand(S.Combat!.CurrentUnit), R);
            Assert.True(r.Ok, r.Error.ToString());
            S = r.State;
            Last = r.Events;
            All = [.. All, .. r.Events];
            return this;
        }

        public ConditionOutcome Apply(ConditionApplication app)
        {
            var (events, next) = Conditions.Apply(R, S, app);
            var outcome = Conditions.Would(R, S, app);
            S = next;
            Last = events;
            return outcome;
        }

        public ConditionOutcome Would(ConditionApplication app) => Conditions.Would(R, S, app);

        public bool Holds(string id, UnitId holder) => CatalogueTests.Holds(S, id, holder);
    }

    // --- The catalogue as a whole ---

    [Fact]
    public void The_catalogue_holds_the_eleven_M1_records_and_the_core_states()
    {
        Assert.Equal(
            [
                Catalogue.Bleeding, Conditions.ComposedId, Catalogue.Dazed, Catalogue.Dodging, Catalogue.Frightened,
                Catalogue.Grappled, Catalogue.Grappling, Catalogue.Hidden, Catalogue.Incapacitated, Catalogue.Prone,
                Conditions.SteeledId, Catalogue.Stunned, Catalogue.Surprised, Conditions.UnyieldingId,
            ],
            R.Conditions.Select(c => c.Id).ToArray());
        Assert.Equal(11, Catalogue.Content.RecordsIn("conditions/conditions.json").Length);
    }

    // --- Stunned ---

    [Fact]
    public void Stunned_denies_the_action_and_the_bonus()
    {
        Assert.Equal(new Denies(true, true, false), R.Condition(Catalogue.Stunned).Denies);

        var s = Insert(Armed(), Catalogue.Stunned, P1, E3);
        Assert.Equal(CommandError.ActionDenied, Try(s, AbilityFixtures.Sure));
        Assert.Equal(CommandError.BonusActionDenied, Try(s, AbilityFixtures.Jab));
        Assert.Equal(CommandError.None, Try(Armed(), AbilityFixtures.Sure));
    }

    [Fact]
    public void Stunned_implies_Incapacitated_with_no_instance_of_it()
    {
        var s = Insert(Fight(), Catalogue.Stunned, E3, P1);

        Assert.True(Conditions.Has(R, s, E3, Catalogue.Incapacitated));
        Assert.True(Conditions.Incapacitated(R, s, E3));
        Assert.DoesNotContain(s.Effects, e => e.EffectId == Catalogue.Incapacitated);
        Assert.True(Conditions.HasFlag(R, s, E3, Conditions.NoReactionFlag));
        Assert.True(Conditions.HasFlag(R, s, E3, Conditions.NoOwnMovementFlag));
        Assert.False(Conditions.Has(R, Fight(), E3, Catalogue.Incapacitated));
    }

    [Fact]
    public void Attacks_against_a_Stunned_unit_have_advantage_and_its_Reflex_saves_auto_fail()
    {
        var s = Insert(Fight(), Catalogue.Stunned, E3, P1);

        Assert.Equal(RollMode.Advantage, Attack(s, P1, E3));
        Assert.Equal(RollMode.Normal, Attack(Fight(), P1, E3));
        Assert.True(Conditions.AutoFails(R, s, E3, Save.Reflex));
        Assert.False(Conditions.AutoFails(R, s, E3, Save.Will));
        Assert.False(Conditions.AutoFails(R, Fight(), E3, Save.Reflex));
    }

    [Fact]
    public void An_Unyielding_holder_gets_Dazed_instead()
    {
        var s = Insert(Fight(), Conditions.UnyieldingId, E3, E3);
        var (_, next, outcome) = Run(s, App(Catalogue.Stunned, E3, P1));

        Assert.Equal(ConditionOutcomeKind.Applied, outcome.Kind);
        Assert.Equal(Catalogue.Dazed, outcome.ConditionId);
        Assert.True(Holds(next, Catalogue.Dazed, E3));
        Assert.False(Holds(next, Catalogue.Stunned, E3));
    }

    [Fact]
    public void Steeled_follows_Stunned_and_a_Steeled_holder_resists_it()
    {
        // P1 stuns E3 before round 1: E3 loses its first turn start, and the stun ends at its turn end with Steeled.
        var play = new Play(Insert(Held(P1, E3), Catalogue.Stunned, E3, P1));
        long stun = Only(play.S, Catalogue.Stunned, E3).Seq;
        play.End();
        Assert.Contains(new TurnStartLost(E3, 1), play.Last);
        play.End();
        Assert.Contains(new ConditionEnded(stun, Catalogue.Stunned, E3, ConditionEndReason.Expired), play.Last);
        Assert.True(play.Holds(Conditions.SteeledId, E3));
        Assert.Equal(ConditionResistReason.Steeled, play.Would(App(Catalogue.Stunned, E3, P1)).Reason);

        // A Steeled holder resists it, reason Steeled, and nothing changes.
        var steeled = Insert(Fight(), Conditions.SteeledId, E3, E3);
        var (events, next, outcome) = Run(steeled, App(Catalogue.Stunned, E3, P1));
        Assert.Equal(ConditionResistReason.Steeled, outcome.Reason);
        Assert.Equal<GameEvent>(
            [new ConditionResisted(Catalogue.Stunned, E3, new EffectSource(P1), ConditionResistReason.Steeled)],
            events.ToArray());
        Assert.Equal(steeled.Effects.ToArray(), next.Effects.ToArray());
    }

    [Fact]
    public void A_Stun_on_a_Surprised_unit_is_AlreadyControlled()
    {
        var surprised = Run(Fight(), new ConditionApplication(Catalogue.Surprised, E3, new EffectSource(E3), ConditionEntry.EngineGrant)).Next;
        Assert.Equal(ConditionResistReason.AlreadyControlled, Run(surprised, App(Catalogue.Stunned, E3, P1)).Outcome.Reason);
    }

    // --- Dazed ---

    [Fact]
    public void Dazed_is_oneOf_and_denies_reactions()
    {
        Assert.Equal(new Denies(false, false, true), R.Condition(Catalogue.Dazed).Denies);

        var s = Insert(Armed(), Catalogue.Dazed, P1, E3);
        Assert.True(Conditions.HasFlag(R, s, P1, Conditions.NoReactionFlag));
        Assert.False(Conditions.HasFlag(R, Armed(), P1, Conditions.NoReactionFlag));
        Assert.Equal(CommandError.None, Try(s, AbilityFixtures.Sure));
        Assert.Equal(CommandError.None, Try(s, AbilityFixtures.Jab));

        var used = Engine.Apply(s, new UseAbilityCommand(P1, AbilityFixtures.Sure, new UnitsTarget([E3])), R);
        Assert.True(used.Ok, used.Error.ToString());
        Assert.Equal(CommandError.BonusActionDenied, Try(used.State, AbilityFixtures.Jab));
    }

    [Fact]
    public void Party_composure_follows_Dazed()
    {
        // CO 20.2: a Daze on P1 ends at P1's first turn end, and composure follows from P1 itself.
        var play = new Play(Insert(Held(P1, E3), Catalogue.Dazed, P1, E3));
        long dazed = Only(play.S, Catalogue.Dazed, P1).Seq;
        long composed = play.S.NextEffectSeq;
        play.End();
        Assert.Equal(
            [
                new TurnEnded(P1),
                new ConditionEnded(dazed, Catalogue.Dazed, P1, ConditionEndReason.Expired),
                new ConditionApplied(composed, Conditions.ComposedId, P1, new EffectSource(P1), 1, true),
                new TurnStarted(E3, 1),
            ],
            play.Last.ToArray());
        Assert.Equal(ConditionResistReason.Composure, play.Would(App(Catalogue.Dazed, P1, E3)).Reason);
    }

    // --- Prone ---

    [Fact]
    public void Prone_gates_attacks_by_distance_and_its_own_attacks()
    {
        var s = Insert(Fight(), Catalogue.Prone, P1, E3);

        // E3 adjacent at distance 1 has advantage; E4 at distance 4 disadvantage; P1's own attacks disadvantage.
        Assert.Equal(RollMode.Advantage, Attack(s, E3, P1));
        Assert.Equal(RollMode.Disadvantage, Attack(s, E4, P1));
        Assert.Equal(RollMode.Disadvantage, Attack(s, P1, E3));

        // At distance 2 exactly: disadvantage.
        var two = s with { Units = s.Units.SetItem(s.Units.IndexOf(s.FindUnit(E4)!), s.FindUnit(E4)! with { Pos = new GridPos(3, 1) }) };
        Assert.Equal(RollMode.Disadvantage, Attack(two, E4, P1));
    }

    [Fact]
    public void Prone_ends_when_its_holder_stands_and_on_the_stand_cure()
    {
        var s = Insert(Fight(), Catalogue.Prone, P1, E3);
        long prone = Only(s, Catalogue.Prone, P1).Seq;

        var (stood, events) = Dispatch(s, new UnitStood(P1, StandRoute.Movement));
        Assert.Contains(new ConditionEnded(prone, Catalogue.Prone, P1, ConditionEndReason.Triggered), events);
        Assert.False(Holds(stood, Catalogue.Prone, P1));

        // Another unit standing does not end it.
        Assert.True(Holds(Dispatch(s, new UnitStood(P2, StandRoute.Movement)).State, Catalogue.Prone, P1));

        var (cured, next) = Cures.Apply(R, s, P1, "stand");
        Assert.Equal<GameEvent>([new ConditionEnded(prone, Catalogue.Prone, P1, ConditionEndReason.Cured)], cured.ToArray());
        Assert.False(Holds(next, Catalogue.Prone, P1));
    }

    // --- Grappled ---

    [Fact]
    public void Grappled_gives_speed_zero_and_disadvantage_against_anyone_but_its_holder()
    {
        var (_, s, outcome) = Run(Fight(), App(Catalogue.Grappled, P1, E3));
        Assert.Equal(ConditionOutcomeKind.Applied, outcome.Kind);
        Assert.Equal(Only(s, Catalogue.Grappled, P1).Seq, Only(s, Catalogue.Grappling, E3).Condition!.SustainedBy);

        Assert.Equal(0, Effects.Number(R, s, P1, "speed"));
        Assert.Equal(RollMode.Normal, Attack(s, P1, E3));
        Assert.Equal(RollMode.Disadvantage, Attack(s, P1, E4));
        Assert.Equal(RollMode.Normal, Attack(s, E4, P1));
    }

    [Fact]
    public void Grappled_ends_on_an_escape_and_takes_Grappling_with_it()
    {
        var (_, s, _) = Run(Fight(), App(Catalogue.Grappled, P1, E3));
        long grappled = Only(s, Catalogue.Grappled, P1).Seq;
        long grappling = Only(s, Catalogue.Grappling, E3).Seq;

        var (escaped, events) = Dispatch(s, new GrappleEscaped(P1, E3));
        Assert.Contains(new ConditionEnded(grappled, Catalogue.Grappled, P1, ConditionEndReason.Triggered), events);
        Assert.Contains(events, e => e is ConditionEnded { ConditionId: Catalogue.Grappling, Holder.Value: 3 });
        Assert.DoesNotContain(escaped.Effects, e => e.EffectId is Catalogue.Grappled or Catalogue.Grappling);

        var (cured, next) = Cures.Apply(R, s, P1, "escape");
        Assert.Equal(new ConditionEnded(grappled, Catalogue.Grappled, P1, ConditionEndReason.Cured), cured[0]);
        Assert.Contains(cured, e => e is ConditionEnded { Seq: var q } && q == grappling);
        Assert.DoesNotContain(next.Effects, e => e.EffectId is Catalogue.Grappled or Catalogue.Grappling);

        // noRefresh: a second grapple is resisted.
        Assert.Equal(ConditionOutcomeKind.Resisted, Run(s, App(Catalogue.Grappled, P1, E3)).Outcome.Kind);
    }

    // --- Frightened ---

    [Fact]
    public void Frightened_penalties_hold_only_while_its_source_is_in_sight()
    {
        var open = Insert(Fight(), Catalogue.Frightened, P1, E4);
        Assert.Equal(RollMode.Disadvantage, Attack(open, P1, E3));
        Assert.Equal(RollMode.Disadvantage, Contests.PrepareSkill(R, open, P1, Skill.Athletics, 10).Mode);

        // A wall between P1 (1,1) and E4 (5,1): out of sight, the penalties are off.
        var walled = Insert(Fight(GridMap.Parse("...#...", "...#...", "...#...")), Catalogue.Frightened, P1, E4);
        Assert.False(Sight.CanSee(walled.Map, new GridPos(1, 1), new GridPos(5, 1)));
        Assert.Equal(RollMode.Normal, Attack(walled, P1, E3));
        Assert.Equal(RollMode.Normal, Contests.PrepareSkill(R, walled, P1, Skill.Athletics, 10).Mode);
    }

    [Fact]
    public void Frightened_refuses_a_step_toward_its_source_and_ends_on_rally()
    {
        var s = Insert(Fight(), Catalogue.Frightened, P1, E4);
        var moved = s with { Units = s.Units.SetItem(s.Units.IndexOf(s.FindUnit(E3)!), s.FindUnit(E3)! with { Pos = new GridPos(2, 2) }) };
        Assert.Equal(CommandError.MovingTowardFear, Engine.Apply(moved, new MoveCommand(P1, Direction.E), R).Error);

        long fear = Only(s, Catalogue.Frightened, P1).Seq;
        var (cured, next) = Cures.Apply(R, s, P1, "rally");
        Assert.Equal<GameEvent>([new ConditionEnded(fear, Catalogue.Frightened, P1, ConditionEndReason.Cured)], cured.ToArray());
        Assert.False(Holds(next, Catalogue.Frightened, P1));
        Assert.True(R.Condition(Catalogue.Frightened).Flags.SourceTied);
    }

    [Fact]
    public void Out_of_combat_a_Stunned_unit_waits_its_Stun_out_through_moves()
    {
        // Final-review ruling F1: Stunned is not combatOnly, so out of combat a move waits the tick out in place. P1's
        // turn-end step in that tick counts Stunned's one turn: it ends Expired, and Steeled follows.
        var s = Run(Calm(), App(Catalogue.Stunned, P1, E3)).Next;
        long stun = Only(s, Catalogue.Stunned, P1).Seq;
        long steeled = s.NextEffectSeq;
        var wait = Engine.Apply(s, new MoveCommand(P1, Direction.S), R);
        Assert.True(wait.Ok, wait.Error.ToString());
        Assert.Equal<GameEvent>(
            [
                new MoveDenied(P1, CommandError.MovementDenied),
                new ConditionEnded(stun, Catalogue.Stunned, P1, ConditionEndReason.Expired),
                new ConditionApplied(steeled, Conditions.SteeledId, P1, new EffectSource(P1), 1, true),
                new TickAdvanced(s.Tick + 1),
            ],
            wait.Events.ToArray());
        Assert.Equal(new GridPos(1, 1), wait.State.FindUnit(P1)!.Pos);
        Assert.Equal(s.Tick + 1, wait.State.Tick);

        // The next move is taken.
        var moved = Engine.Apply(wait.State, new MoveCommand(P1, Direction.S), R);
        Assert.Equal(new UnitMoved(P1, new GridPos(1, 1), new GridPos(1, 2)), moved.Events[0]);

        // In combat the move stays refused, the state returned as it was.
        var fight = Run(Fight(), App(Catalogue.Stunned, P1, E3)).Next;
        var refused = Engine.Apply(fight, new MoveCommand(P1, Direction.S), R);
        Assert.Equal(CommandError.MovementDenied, refused.Error);
        Assert.Same(fight, refused.State);
        Assert.Empty(refused.Events);
    }

    // --- Dodging ---

    [Fact]
    public void Dodging_gives_disadvantage_against_it_and_advantage_on_Reflex()
    {
        var s = Insert(Fight(), Catalogue.Dodging, P1, P1);

        Assert.Equal(RollMode.Disadvantage, Attack(s, E3, P1));
        Assert.Equal(RollMode.Advantage, Contests.PrepareSave(R, s, P1, Save.Reflex, 10).Mode);
        Assert.Equal(RollMode.Normal, Contests.PrepareSave(R, s, P1, Save.Will, 10).Mode);
    }

    [Fact]
    public void Dodging_ends_at_its_holders_next_turn_start_and_on_a_Stun()
    {
        // P1 dodges in its own turn: it holds through E3's turn and ends as P1's next turn starts.
        var play = new Play(Held(P1, E3));
        play.Apply(new ConditionApplication(Catalogue.Dodging, P1, new EffectSource(P1), ConditionEntry.SkillAction));
        long dodge = Only(play.S, Catalogue.Dodging, P1).Seq;
        play.End();
        Assert.True(play.Holds(Catalogue.Dodging, P1));
        play.End();
        Assert.Equal(P1, play.Current);
        Assert.Contains(play.Last, e => e is ConditionEnded { Seq: var q } && q == dodge);
        Assert.False(play.Holds(Catalogue.Dodging, P1));

        // A Stun ends it.
        var dodging = Insert(Fight(), Catalogue.Dodging, E3, E3);
        long seq = Only(dodging, Catalogue.Dodging, E3).Seq;
        var (events, next, _) = Run(dodging, App(Catalogue.Stunned, E3, P1));
        Assert.Contains(new ConditionEnded(seq, Catalogue.Dodging, E3, ConditionEndReason.Ended), events);
        Assert.False(Holds(next, Catalogue.Dodging, E3));
    }

    // --- Bleeding ---

    [Fact]
    public void Bleeding_ticks_untyped_at_its_value_for_three_turns()
    {
        Assert.True(R.Condition(Catalogue.Bleeding).Tick!.Untyped);

        var play = new Play(Insert(Held(P1, E3), Catalogue.Bleeding, E3, P1, new ConditionInsert(Value: 2)));
        for (int i = 0; i < 6; i++)
        {
            play.End();
        }

        var dealt = play.All.OfType<DamageDealt>().Where(d => d.Target == E3).ToArray();
        Assert.Equal([2L, 2L, 2L], dealt.Select(d => d.Total).ToArray());
        Assert.Equal(6, play.S.FindUnit(E3)!.Hp);
        Assert.False(play.Holds(Catalogue.Bleeding, E3));
    }

    [Fact]
    public void A_higher_Bleeding_refreshes_and_worsen_caps_at_six()
    {
        var s = Insert(Fight(), Catalogue.Bleeding, E3, P1, new ConditionInsert(Value: 2));

        var (_, higher, outcome) = Run(s, App(Catalogue.Bleeding, E3, P1, value: 4));
        Assert.Equal(ConditionOutcomeKind.Replaced, outcome.Kind);
        Assert.Equal(4, Only(higher, Catalogue.Bleeding, E3).Condition!.Value);

        var (_, worse, raised) = Run(higher, App(Catalogue.Bleeding, E3, P1, value: 2, worsen: 5));
        Assert.Equal(ConditionOutcomeKind.Raised, raised.Kind);
        Assert.Equal(6, Only(worse, Catalogue.Bleeding, E3).Condition!.Value);
    }

    [Fact]
    public void A_hit_point_gain_ends_Bleeding_Cured()
    {
        var s = Insert(Fight(), Catalogue.Bleeding, E3, P1, new ConditionInsert(Value: 2));
        s = s with { Units = s.Units.SetItem(s.Units.IndexOf(s.FindUnit(E3)!), s.FindUnit(E3)! with { Hp = 8 }) };
        long bleed = Only(s, Catalogue.Bleeding, E3).Seq;

        var (result, next) = Healing.Gain(R, s, E3, 2, HealSource.Potion);
        Assert.Equal<GameEvent>(
            [
                new HealApplied(E3, HealSource.Potion, 2, 2, 0, 10),
                new ConditionEnded(bleed, Catalogue.Bleeding, E3, ConditionEndReason.Cured),
            ],
            result.Events.ToArray());
        Assert.False(Holds(next, Catalogue.Bleeding, E3));
    }

    // --- The per-fight cap (CO 20.2) ---

    [Fact]
    public void Losing_two_turn_starts_to_Stunned_grants_Unyielding()
    {
        // P1 stuns E3 before round 1: E3 loses its first turn start; Steeled follows the stun and lapses a turn later.
        var play = new Play(Insert(Held(P1, E3), Catalogue.Stunned, E3, P1));
        play.End();
        Assert.Contains(new TurnStartLost(E3, 1), play.Last);
        play.End().End().End();
        Assert.Equal(P1, play.Current);
        Assert.False(play.Holds(Conditions.SteeledId, E3));

        // A second stun in P1's turn costs E3's next turn start: the second this fight, so Unyielding.
        Assert.Equal(ConditionOutcomeKind.Applied, play.Apply(App(Catalogue.Stunned, E3, P1)).Kind);
        long unyielding = play.S.NextEffectSeq;
        play.End();
        Assert.Contains(new TurnStartLost(E3, 2), play.Last);
        Assert.Contains(new ConditionApplied(unyielding, Conditions.UnyieldingId, E3, new EffectSource(E3), 1, true), play.Last);
    }

    [Fact]
    public void Surprised_costs_no_turn_start()
    {
        // One turn start already lost: a Surprised E3 still does not reach the cap. The Surprised has a hostile source
        // (P1), so the faction exclusion does not apply: only the engineState exclusion (CO 5.7) keeps the turn start.
        var play = new Play(Lost(Insert(Held(P1, E3), Catalogue.Surprised, E3, P1), E3, 1));
        play.End();
        Assert.Equal(E3, play.Current);
        Assert.DoesNotContain(play.Last, e => e is TurnStartLost);
        Assert.Equal(1, play.S.FindUnit(E3)!.HardTurnsLostThisFight);
        Assert.False(play.Holds(Conditions.UnyieldingId, E3));

        // Self-sourced, as the combat-start grant makes it, it costs none either.
        var self = new Play(Lost(Insert(Held(P1, E3), Catalogue.Surprised, E3, E3), E3, 1));
        self.End();
        Assert.Equal(E3, self.Current);
        Assert.DoesNotContain(self.Last, e => e is TurnStartLost);
        Assert.Equal(1, self.S.FindUnit(E3)!.HardTurnsLostThisFight);
    }
}
