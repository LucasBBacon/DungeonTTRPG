using Dungeon.Core.AbilityModel;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

// The classes share their names with their namespaces, so name them explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// M1-20c Task 3 (VG 7.4; W 8, CL-6; plan calls 5 to 8): an opportunity attack of a Vanguard that hits a foe leaving its
/// zone stops it before the step. V is the created Vanguard (1) at (1,1), its opportunity attack on always; F the foe (3) at
/// (2,1) on its turn, holding every action, whose step E leaves V's zone. <see cref="Exposed"/> makes every attack on F hit
/// but a natural 1, <see cref="Guarded"/> miss but a natural 20; the seeds avoid both.
/// </summary>
public class BarTheWayTests
{
    private static readonly UnitId V = new(1);
    private static readonly UnitId W = new(2);
    private static readonly UnitId F = new(3);
    private static readonly UnitId X = new(4);

    private const string Quick = "test.bar.quick";
    private const string Oa = "react.opportunity";

    private static readonly RulesContext R = RulesOn(ItemFixtures.Repository(Records));

    private static string[] Records => EffectRecords(ContestKit.Def(Quick, "condition", ContestKit.Add("speed", 2)));

    private static RulesContext RulesOn(Dungeon.Core.Content.ContentSet content) => RulesContext.Create(content);

    private static readonly GridMap Open = GridMap.Parse(".........", ".........", ".........", ".........");

    private static Unit Vanguard(int id, int x, int y, bool stance = true)
    {
        var u = ClassFixtures.Created(id, x, y);
        return stance ? u : u with { Class = new UnitClass(ClassFixtures.VanguardId) };
    }

    private static Unit Acting(Unit foe) => foe with { Abilities = Hero(9, 0, 0).Abilities };

    // V and F and `others`, F given `ac`, F's turn.
    private static GameState Scene(string ac = AbilityFixtures.Exposed, Unit? hero = null, ulong seed = 7, params Unit[] others)
    {
        var s = GameState.Create(Open, [hero ?? Vanguard(1, 1, 1), Acting(ToughFoe(3, 2, 1)), .. others], seed, hero: V);
        s = Give(s, F, ac);
        return InFight(s, [F, .. s.Units.Select(u => u.Id).Where(id => id != F)]);
    }

    private static Unit Unit(GameState s, UnitId id) => s.FindUnit(id)!;

    private static GameState Edit(GameState s, UnitId unit, Func<Unit, Unit> edit) =>
        s with { Units = s.Units.Replace(Unit(s, unit), edit(Unit(s, unit))) };

    private static long Left(GameState s, UnitId? unit = null) => Turns.MovementLeft(R, s, unit ?? F);

    private static GameState Ok(GameState s, Command c)
    {
        var r = Engine.Apply(s, c, R);
        Assert.True(r.Ok, r.Error.ToString());
        return r.State;
    }

    private static GameState Dash(GameState s) => Ok(s, new UseAbilityCommand(F, "act.dash", new SelfTarget()));

    private static MovementStopped[] Stops(StepResult r) => [.. r.Events.OfType<MovementStopped>()];

    // F's step E, hit and stopped: one stop by `by`, no step, no movement spent.
    private static GameState Stopped(StepResult r, UnitId? by = null)
    {
        Assert.Equal([new MovementStopped(F, by ?? V, ClassFixtures.BarTheWay)], Stops(r));
        Assert.DoesNotContain(r.Events, e => e is UnitMoved);
        Assert.Equal(0, Left(r.State));
        return r.State;
    }

    private static void NotStopped(StepResult r)
    {
        Assert.Empty(Stops(r));
        Assert.Contains(r.Events, e => e is UnitMoved { Unit: var u } && u == F);
        Assert.Equal((false, 0, 0), (Unit(r.State, F).Budget.Stopped, Unit(r.State, F).Budget.StopGranted, Unit(r.State, F).Budget.StopUsed));
    }

    [Fact]
    public void A_hit_stops_the_mover_before_its_step()
    {
        // One square within the zone first, so that a baseline is not 0.
        var s = Step(R, Scene(), F, Direction.S).State;
        var r = Step(R, s, F, Direction.E);

        Assert.Equal(
            [
                typeof(OpportunityAttacked), typeof(ReactionTaken), typeof(AttackDeclared), typeof(AttackRolled), typeof(DamageRolled),
                typeof(DamageDealt), typeof(MovementStopped),
            ],
            Types(r));
        var after = Unit(Stopped(r), F);
        Assert.Equal(new GridPos(2, 2), after.Pos);
        Assert.Equal(Unit(s, F).Budget with { Stopped = true, StopUsed = 1 }, after.Budget);
        Assert.Equal(6, Effects.Number(R, r.State, F, "speed"));
        Assert.True(Unit(r.State, V).Budget.ReactionUsed);

        // Its turn goes on, without movement: no step in any direction, and its action is there.
        Assert.True(r.State.Combat!.HoldsTurn(F));
        Assert.All(Enum.GetValues<Direction>(), d => Assert.Equal(
            CommandError.NoMovementLeft, Engine.Apply(r.State, new MoveCommand(F, d), R).Error));
        Assert.Equal(CommandError.None, AbilityUse.CheckUsable(R, r.State, F, "act.dash"));
    }

    [Fact]
    public void A_miss_does_not_stop()
    {
        var r = Step(R, Scene(AbilityFixtures.Guarded), F, Direction.E);
        Assert.False(Rolled(r).Hit);
        NotStopped(r);
        Assert.Equal(5, Left(r.State));
    }

    // A Graze is damage on a miss, not a hit.
    [Fact]
    public void A_Graze_does_not_stop()
    {
        var s = Arm(R, Scene(AbilityFixtures.Guarded), V, "item.weapon.greatsword");
        var r = Step(R, s, F, Direction.E);
        Assert.False(Rolled(r).Hit);
        Assert.Contains(r.Events, e => e is VerbFired { Verb: "verb.graze" });
        Assert.True(Unit(r.State, F).Hp < Unit(s, F).Hp);
        NotStopped(r);
    }

    // A Cleave's second attack is no opportunity attack: its target keeps its budget, and its miss does not save the mover.
    [Theory]
    [InlineData(AbilityFixtures.Exposed, true)]
    [InlineData(AbilityFixtures.Guarded, false)]
    public void A_Cleaves_second_target_is_not_stopped(string secondAc, bool secondHit)
    {
        var s = Give(Scene(others: ToughFoe(4, 2, 0)), X, secondAc);
        var r = Step(R, Arm(R, s, V, "item.weapon.greataxe"), F, Direction.E);

        Assert.Equal([(F, true), (X, secondHit)], r.Events.OfType<AttackRolled>().Select(a => (a.Target, a.Result.Hit)));
        Stopped(r);
        Assert.Equal(default, Unit(r.State, X).Budget);
    }

    // The mover's Parry comes before the roll's result is reported, so the stop reads the turned roll.
    [Fact]
    public void An_opportunity_attack_that_Parry_turns_into_a_miss_does_not_stop()
    {
        GameState Make(ulong seed) => Arm(
            R, InFight(GameState.Create(Open, [Vanguard(1, 1, 1), Acting(ToughFoe(3, 2, 1))], seed, hero: V), F, V), F, "item.weapon.longsword");
        ulong seed = SeedWhere(Make, s => Step(R, s, F, Direction.E), r => r.Events.OfType<ReactionTaken>().Any(t => t.Reactor == F));

        NotStopped(Step(R, Make(seed), F, Direction.E));
    }

    [Fact]
    public void A_mover_the_attack_kills_is_not_stopped()
    {
        var r = Step(R, Edit(Scene(), F, u => u with { Hp = 1 }), F, Direction.E);
        Assert.Null(r.State.FindUnit(F));
        Assert.Empty(Stops(r));
    }

    // V's unit block on the enemy side, without its class: a state may be made with it.
    private static Unit EnemyVanguard()
    {
        var foe = Vanguard(3, 1, 1);
        return foe with { Faction = Faction.Enemy, Stats = foe.Stats with { HpTier = ToughFoe(3, 1, 1).Stats.HpTier, TableHp = 60 }, Hp = 60, Class = null };
    }

    // A foe that holds the stance stops a party mover, W: M2-04's case. The class is written by hand, since a load refuses it.
    [Fact]
    public void A_foe_with_the_stance_stops_a_party_mover()
    {
        var s = GameState.Create(Open, [Hero(1, 2, 0), Hero(2, 2, 1), EnemyVanguard()], 7, hero: V);
        s = InFight(Give(s, W, AbilityFixtures.Exposed), W, V, F);
        s = Edit(s, F, u => u with { Class = Vanguard(9, 0, 0).Class });
        Assert.Contains(
            "unit 3 has a class; only a party unit has one.",
            Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(Snapshot.Save(s))).Message, StringComparison.Ordinal);

        var r = Step(R, s, W, Direction.E);

        Assert.Equal([new MovementStopped(W, F, ClassFixtures.BarTheWay)], Stops(r));
        Assert.Equal((new GridPos(2, 1), 0L), (Unit(r.State, W).Pos, Left(r.State, W)));
    }

    // RunEnded stays the last event: the same foe hits the ally W and its Cleave kills the hero V. W lives, and is not
    // stopped, since the run is over. A load refuses this state too, so no legal M1 state reaches the case.
    [Fact]
    public void A_run_that_ends_in_the_attack_stops_no_one()
    {
        var s = GameState.Create(Open, [Hero(1, 2, 0) with { Hp = 1 }, Hero(2, 2, 1), EnemyVanguard()], 7, hero: V);
        s = Give(Give(s, V, AbilityFixtures.Exposed), W, AbilityFixtures.Exposed);
        s = InFight(Arm(R, s, F, "item.weapon.greataxe"), W, V, F);
        s = Edit(s, F, u => u with { Class = Vanguard(9, 0, 0).Class });

        var r = Step(R, s, W, Direction.E);

        Assert.Equal([(W, true), (V, true)], r.Events.OfType<AttackRolled>().Select(a => (a.Target, a.Result.Hit)));
        Assert.NotNull(r.State.FindUnit(W));
        Assert.IsType<RunEnded>(r.Events[^1]);
        Assert.Empty(Stops(r));
        Assert.False(Unit(r.State, W).Budget.Stopped);
    }

    // The attack's Push ends the step's segment; the stop ends the turn's movement as well.
    [Fact]
    public void A_mover_the_attack_pushes_is_stopped_where_it_lands()
    {
        var r = Step(R, Arm(R, Scene(), V, "item.weapon.warhammer"), F, Direction.SE);

        Assert.Equal([new MovementStopped(F, V, ClassFixtures.BarTheWay)], Stops(r));
        Assert.Equal(new GridPos(3, 1), Unit(r.State, F).Pos);
        Assert.Equal(0, Unit(r.State, F).Budget.MovementUsed);
        Assert.Equal(0, Left(r.State));
    }

    // The stance is read from the unit's state, never its class: without it the attack is the same and the foe leaves.
    [Fact]
    public void A_hero_without_the_stance_stops_no_one()
    {
        foreach (var hero in new[] { Vanguard(1, 1, 1, stance: false), Vanguard(1, 1, 1) with { Class = null } })
        {
            var r = Step(R, Scene(hero: hero), F, Direction.E);
            Assert.True(Rolled(r).Hit);
            NotStopped(r);
        }
    }

    // A unit may hold several stances. Two that stop make one stop, under the first one's id.
    [Fact]
    public void A_unit_with_two_stances_that_stop_stops_once()
    {
        const string Second = "stance.test_bar";
        var rules = RulesOn(ItemFixtures.RepositoryWith(
            (StancesKind.File, t => t.Replace("\n]}", ",\n  {\"id\": \"" + Second + "\", \"wave\": \"M1\", \"effectKinds\": [\"movement.remainingZero\"], \"subject\": \"mover\", \"trigger\": \"keyedHit\", \"keyedTriggers\": [\"leaveZone\"], \"flag\": {\"heldBy\": \"turnPipeline\", \"display\": \"row\"}}\n]}")),
            ("strings/en.json", t => t.Replace(
                "{\"key\": \"stance.bar_the_way.name\"",
                "{\"key\": \"" + Second + ".name\", \"text\": \"Test Bar\", \"field\": \"name\"},\n    {\"key\": \"" + Second + ".text\", \"text\": \"A test.\", \"field\": \"line\"},\n    {\"key\": \"stance.bar_the_way.name\"")),
            EffectsEdit([])));
        var hero = Vanguard(1, 1, 1);
        hero = hero with { Class = hero.Class! with { Stances = [ClassFixtures.BarTheWay, Second] } };

        Stopped(Step(rules, Scene(hero: hero), F, Direction.E));
    }

    /// <summary>Only a stance keyed to the zone, and one that stops, does: a Receive's stance (M2-04) is not this one's.</summary>
    [Theory]
    [InlineData("[\"leaveZone\"]", "[\"setHit\"]")]
    [InlineData("[\"movement.remainingZero\"]", "[\"reactionAc.ally\"]")]
    public void A_stance_with_another_key_or_another_effect_stops_no_one(string from, string to)
    {
        var rules = RulesOn(ItemFixtures.RepositoryWith((StancesKind.File, t => t.Replace(from, to)), EffectsEdit([])));
        var r = Step(rules, Scene(), F, Direction.E);
        Assert.True(Rolled(r).Hit);
        NotStopped(r);
        Assert.Null(Threat.WouldStop(rules, Scene(), V, F));
    }

    // setHit is M2-04's: the pike's Receive hits the foe that steps in, and it goes on.
    [Fact]
    public void A_Receive_hit_does_not_stop()
    {
        var s = Edit(Arm(R, Scene(), V, "item.weapon.pike"), F, u => u with { Pos = new GridPos(4, 1), Rank = UnitRank.Elite });
        var r = Step(R, s, F, Direction.W);
        Assert.Equal(AttackRole.Receive, Assert.Single(r.Events.OfType<AttackDeclared>()).Role);
        Assert.True(Rolled(r).Hit);
        NotStopped(r);
        Assert.Equal(5, Left(r.State));
    }

    // The stop is raised before the reactor's Hidden ends (plan calls 5 and 6).
    [Fact]
    public void The_stop_comes_before_a_Hidden_reactors_Hidden_ends()
    {
        var s = Conditions.Insert(R, Scene(), Catalogue.Hidden, V, new EffectSource(V), ConditionInsert.None).Next;
        var r = Step(R, s, F, Direction.E);
        Assert.Equal([typeof(MovementStopped), typeof(ConditionEnded)], Types(r)[^2..]);
        Stopped(r);
    }

    // The other call site: an "ask me" opportunity attack, taken on the answer.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void An_asked_opportunity_attack_stops_when_it_is_taken_and_hits(bool take)
    {
        var s = Ok(Scene(), new SetReactionPolicyCommand(V, Oa, ReactionMode.AskMe));
        var asked = Step(R, s, F, Direction.E);
        Assert.Equal(V, asked.State.Pending!.Unit);
        Assert.Empty(Stops(asked));

        var r = Engine.Apply(asked.State, new AnswerDecisionCommand(asked.State.Pending.Id, take ? Resolution.Take : Resolution.Decline), R);
        Assert.True(r.Ok, r.Error.ToString());
        if (take)
        {
            Stopped(r);
        }
        else
        {
            NotStopped(r);
        }

        Assert.Null(r.State.Moving);
        Assert.Null(r.State.Pending);
    }

    // Two Vanguards whose zones the step leaves, in id order: a stop ends the walk, so the second keeps its reaction and an
    // "ask me" one is not asked. A miss of the first leaves the second its attack.
    [Theory]
    [InlineData(ReactionMode.Always)]
    [InlineData(ReactionMode.AskMe)]
    public void After_a_stop_no_later_unit_attacks_or_is_asked(ReactionMode second)
    {
        var s = Ok(Scene(others: Vanguard(2, 1, 2)), new SetReactionPolicyCommand(W, Oa, second));
        Assert.Equal([V, W], Queries.Provokers(R, s, F, Direction.E, false).ToArray());

        var after = Stopped(Step(R, s, F, Direction.E));

        Assert.Equal((true, false), (Unit(after, V).Budget.ReactionUsed, Unit(after, W).Budget.ReactionUsed));
        Assert.Null(after.Pending);
    }

    // The resumed walk: V is asked. Taken, its hit stops and W keeps its reaction; declined, W attacks and stops.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Behind_an_asked_unit_a_later_one_attacks_only_if_no_stop_came(bool take)
    {
        var s = Ok(Scene(others: Vanguard(2, 1, 2)), new SetReactionPolicyCommand(V, Oa, ReactionMode.AskMe));
        var asked = Step(R, s, F, Direction.E);
        var r = Engine.Apply(asked.State, new AnswerDecisionCommand(asked.State.Pending!.Id, take ? Resolution.Take : Resolution.Decline), R);
        Assert.True(r.Ok, r.Error.ToString());

        var after = Stopped(r, by: take ? V : W);
        Assert.Equal((take, !take), (Unit(after, V).Budget.ReactionUsed, Unit(after, W).Budget.ReactionUsed));
        Assert.Null(after.Moving);
        Assert.Null(after.Pending);
    }

    [Fact]
    public void A_later_unit_stops_a_mover_the_first_one_missed_or_only_hurt()
    {
        // V without the stance hits, and W stops.
        var r = Step(R, Scene(hero: Vanguard(1, 1, 1, stance: false), others: Vanguard(2, 1, 2)), F, Direction.E);
        Assert.Equal([V, W], r.Events.OfType<AttackRolled>().Select(a => a.Attacker));
        Stopped(r, by: W);

        // V misses, and W stops.
        GameState Make(ulong seed) => InFight(
            GameState.Create(Open, [Vanguard(1, 1, 1), Vanguard(2, 1, 2), Acting(ToughFoe(3, 2, 1))], seed, hero: V), F, V, W);
        ulong seed = SeedWhere(
            Make, s => Step(R, s, F, Direction.E),
            x => x.Events.OfType<AttackRolled>().Select(a => a.Result.Hit).SequenceEqual([false, true]));
        Stopped(Step(R, Make(seed), F, Direction.E), by: W);
    }

    // The last square: a stop that takes 1 movement, and a unit with none left never provokes.
    [Fact]
    public void A_mover_on_its_last_square_of_movement_loses_that_square()
    {
        var s = Edit(Scene(), F, u => u with { Budget = u.Budget with { MovementUsed = 5 } });
        Assert.Equal(1, Left(s));

        var after = Dash(Stopped(Step(R, s, F, Direction.E)));

        // The control: without the stop the Dash would leave 7.
        Assert.Equal((6, 7), (Left(after), Left(Dash(s))));
    }

    /// <summary>
    /// The roadmap's box in play: after the stop a speed raise gives back no movement, and a Dash gives the raised speed. A
    /// second Vanguard stops the foe again on its way, and what is left of the Dash is gone.
    /// </summary>
    [Fact]
    public void A_speed_raise_after_a_stop_gives_nothing_and_a_Dash_is_movement_until_the_next_stop()
    {
        var s = Give(Stopped(Step(R, Scene(others: Vanguard(2, 4, 2)), F, Direction.E)), F, Quick);
        Assert.Equal(8, Effects.Number(R, s, F, "speed"));
        Assert.Equal(0, Left(s));
        Assert.Equal(CommandError.NoMovementLeft, Engine.Apply(s, new MoveCommand(F, Direction.E), R).Error);

        s = Dash(s);
        Assert.Equal(8, Left(s));
        s = Step(R, s, F, Direction.E).State;
        Assert.Equal((new GridPos(3, 1), 7), (Unit(s, F).Pos, Left(s)));

        // Leaving W's zone, north and west.
        s = Stopped(Step(R, s, F, Direction.NW), by: W);
        Assert.Equal((1, 8, 1, 8), (Unit(s, F).Budget.MovementUsed, Unit(s, F).Budget.MovementGranted, Unit(s, F).Budget.StopUsed, Unit(s, F).Budget.StopGranted));
    }

    // Disengage prevents the attack, and with it the stop (VG 7.4); taken after a stop it gives no movement.
    [Fact]
    public void Disengage_before_the_step_prevents_the_stop_and_after_it_gives_nothing()
    {
        var disengage = new UseAbilityCommand(F, "act.disengage", new SelfTarget());
        NotStopped(Step(R, Ok(Scene(), disengage), F, Direction.E));

        var after = Ok(Stopped(Step(R, Scene(), F, Direction.E)), disengage);
        Assert.Equal(0, Left(after));
    }

    // A drag: the unit that walks is stopped, and the one it holds stays with it.
    [Fact]
    public void A_stopped_dragger_drags_no_one()
    {
        var s = Scene(others: Hero(4, 2, 2));
        var (_, held, outcome, _) = Conditions.Run(
            R, s, new ConditionApplication(Catalogue.Grappled, X, new EffectSource(F), ConditionEntry.SkillAction));
        Assert.Equal(ConditionOutcomeKind.Applied, outcome.Kind);

        var r = Engine.Apply(held, new MoveCommand(F, Direction.E, Drag: true), R);

        Assert.True(r.Ok, r.Error.ToString());
        var after = Stopped(r);
        Assert.Equal((new GridPos(2, 1), new GridPos(2, 2)), (Unit(after, F).Pos, Unit(after, X).Pos));
        Assert.True(Conditions.HoldsGrappled(after, X));
    }

    // The turn of the stop and the next one: F walks a square inside V's zone, so that a baseline is not 0; V is asked and
    // takes; F is stopped, Dashes, walks, and is free on its next turn.
    private static readonly Command[] Script =
    [
        new SetReactionPolicyCommand(V, Oa, ReactionMode.AskMe),
        new MoveCommand(F, Direction.S),
        new MoveCommand(F, Direction.E),
        new AnswerDecisionCommand(new DecisionId(1), Resolution.Take),
        new UseAbilityCommand(F, "act.dash", new SelfTarget()),
        new MoveCommand(F, Direction.E),
        new EndTurnCommand(F),
        new EndTurnCommand(V),
        new MoveCommand(F, Direction.E),
    ];

    // The digest after every command, since the turn that follows the stop wipes the marker.
    private static (GameState Final, List<GameEvent> Events, List<string> Digests) Play(int? cut = null)
    {
        var (s, events, digests) = (Scene(), new List<GameEvent>(), new List<string>());
        for (int i = 0; i < Script.Length; i++)
        {
            s = i == cut ? Snapshot.Load(Snapshot.Save(s)) : s;
            var r = Engine.Apply(s, Script[i], R);
            Assert.True(r.Ok, $"command {i}: {r.Error}");
            events.AddRange(r.Events);
            s = r.State;
            digests.Add(StateDigest.Of(s).ToString()!);
        }

        return (s, events, digests);
    }

    // One cut is while V is asked, and one between the stop and the next command.
    [Fact]
    public void A_stop_replays_from_its_log_and_goes_on_the_same_after_a_save_at_every_command()
    {
        var (final, events, digests) = Play();
        Assert.Single(events.OfType<MovementStopped>());
        Assert.Equal((new GridPos(4, 2), 5), (Unit(final, F).Pos, Left(final)));

        var log = CommandLog.Load(new CommandLog(7, [.. Script]).Save());
        Assert.Equal(StateDigest.Of(final), StateDigest.Of(Replay.Run(Snapshot.Load(Snapshot.Save(Scene())), log.Commands, R)));

        for (int cut = 0; cut < Script.Length; cut++)
        {
            var again = Play(cut);
            Assert.Equal(HeroReplayTests.Canon(events), HeroReplayTests.Canon(again.Events));
            Assert.Equal(digests, again.Digests);
        }

        // The save right after the stop holds it: nothing to walk with, a speed raise included.
        var saved = Snapshot.Load(Snapshot.Save(Script[..4].Aggregate(Scene(), Ok)));
        Assert.Equal((0, 0), (Left(saved), Left(Give(saved, F, Quick))));
    }

    // --- A Lunging grant (M1-16e-4's carry; plan call 9) ---

    // F holding a grant that names W, with `used` squares used. No command gives a foe one and M1 stops foes alone, so the
    // state is made by hand; it is a legal save.
    private static GameState Lunger(int used, int movementUsed = 0)
    {
        var s = Edit(Scene(others: Vanguard(2, 8, 3)), F, u => u with { Budget = u.Budget with { MovementUsed = movementUsed } });
        s = s with { Combat = s.Combat! with { Lunging = new LungingGrant(W, used) } };
        Assert.Equal(StateDigest.Of(s), StateDigest.Of(Snapshot.Load(Snapshot.Save(s))));
        return s;
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(0, 6)]
    [InlineData(1, 0)]
    [InlineData(1, 6)]
    public void A_stop_takes_the_squares_left_of_a_Lunging_grant(int used, int movementUsed)
    {
        var s = Lunger(used, movementUsed);
        Assert.True(Lunging.GrantedStep(R, s, F, new GridPos(3, 1), drag: false));

        var after = Stopped(Step(R, s, F, Direction.E));

        Assert.False(Lunging.GrantedStep(R, after, F, new GridPos(3, 1), drag: false));
        Assert.Equal(CommandError.NoMovementLeft, Engine.Apply(after, new MoveCommand(F, Direction.E), R).Error);

        // An unused grant is over, so it locks no attack; a used one keeps its lock on W.
        Assert.Equal(used == 0 ? null : new LungingGrant(W, PropertyRules.LungingSquares), after.Combat!.Lunging);
        Assert.Equal(used != 0, Lunging.LocksAttack(after, F, V));
        Assert.Equal(StateDigest.Of(after), StateDigest.Of(Snapshot.Load(Snapshot.Save(after))));
    }

    // Granted after the stop, its squares count, as a Dash's do; and they leave the stop as it is.
    [Fact]
    public void A_Lunging_grant_after_the_stop_adds_its_squares()
    {
        var s = Stopped(Step(R, Scene(others: Vanguard(2, 8, 3)), F, Direction.E));
        s = s with { Combat = s.Combat! with { Lunging = new LungingGrant(W, 0) } };

        for (int i = 0; i < PropertyRules.LungingSquares; i++)
        {
            s = Step(R, s, F, Direction.E).State;
        }

        Assert.Equal(new GridPos(4, 1), Unit(s, F).Pos);
        Assert.Equal(CommandError.NoMovementLeft, Engine.Apply(s, new MoveCommand(F, Direction.E), R).Error);
    }

    // Only the holder of the turn has a grant: another unit's stop leaves it.
    [Fact]
    public void A_stop_leaves_another_units_grant()
    {
        var s = Lunger(1);
        Assert.Same(s, Lunging.Stop(s, V));
    }

    // VG-16: what a scorer reads, without the class: who would be stopped, whether or not the attack is still to be had.
    [Fact]
    public void WouldStop_names_the_stance_of_a_hostile_reactor()
    {
        var s = Scene(others: Vanguard(2, 1, 2, stance: false));
        Assert.Equal(ClassFixtures.BarTheWay, Threat.WouldStop(R, s, V, F));
        Assert.Null(Threat.WouldStop(R, s, W, F));
        Assert.Null(Threat.WouldStop(R, s, F, V));
        Assert.Null(Threat.WouldStop(R, s, V, W));
        Assert.Null(Threat.WouldStop(R, s, V, new UnitId(9)));
        Assert.Null(Threat.WouldStop(R, s, new UnitId(9), F));
    }

    [Fact]
    public void MovementStopped_raises_no_rule_event() =>
        Assert.True(R.EventsRaisedBy(new MovementStopped(F, V, ClassFixtures.BarTheWay)).IsEmpty);
}
