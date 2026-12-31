using Dungeon.Core.AbilityModel;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.MomentumKit;
using static Dungeon.Core.Tests.PivotKit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// Pivot (M1-21c Task 3; VG 7.6): a hit of the hero's own turn that takes Press may pull the target or shift it 1 square around the
/// hero in place of the push. The hero is unit 1 at (1,1), the foe unit 2, at (2,1) unless a test says otherwise. A Cleave's hit is
/// in <see cref="PivotCleaveTests"/>.
/// </summary>
public class PivotTests
{
    private const string Pike = "item.weapon.pike";

    private static GameState Make(ulong seed, string weapon = Longsword, Unit? foe = null, Unit? third = null) =>
        Scene(seed, Hero(Pivot, Press), weapon, foe, third);

    // The plain hit of the scene `make` builds, with Press taken.
    private static StepResult Asked(Func<ulong, GameState> make) => Taken(R, Attack(Hitting(make)));

    private static GridPos FoeAt(StepResult r) => r.State.FindUnit(F)!.Pos;

    private static ForcedMoved Moved(StepResult r) => Assert.Single(r.Events.OfType<ForcedMoved>());

    [Fact]
    public void Press_is_paid_and_then_asks_how_the_target_moves()
    {
        var hit = Attack(Hitting(seed => Make(seed)));
        var r = Answer(R, hit.State, Resolution.Take);

        Assert.Equal([typeof(DecisionResolved), typeof(AbilityCostPaid), typeof(DecisionRequested)], Types(r));
        Assert.Equal(1, Left(r.State));
        var frame = r.State.Resolution!;
        Assert.Equal((Pivot, Press, ChargePayer.Paid), (frame.Candidate, frame.Taken, frame.Payer!.Value));
        Assert.Equal((DecisionKind.OnHitTalent, H, new GridPos(1, 1)), (r.State.Pending!.Kind, r.State.Pending.Unit, r.State.Pending.Source));
        Assert.Equal(r.State.Pending, Assert.Single(r.Events.OfType<DecisionRequested>()).Decision);

        // Push, then the four squares around the hero that one step from (2,1) reaches; a pull has nowhere to go.
        Assert.Equal([0, To(1, 0), To(2, 0), To(1, 2), To(2, 2)], Options(r));
    }

    /// <summary>Every answer lands the hit where it says, once: the damage, then the move, and no second payment.</summary>
    [Theory]
    [InlineData(0, 3, 1, ForcedKind.Push)]
    [InlineData(3, 1, 0, ForcedKind.Shift)]
    [InlineData(4, 2, 0, ForcedKind.Shift)]
    [InlineData(8, 1, 2, ForcedKind.Shift)]
    [InlineData(9, 2, 2, ForcedKind.Shift)]
    public void The_answer_moves_the_target_there(int option, int x, int y, ForcedKind kind)
    {
        var asked = Asked(seed => Make(seed));

        var r = Answer(R, asked.State, option);

        Assert.Equal(new DecisionResolved(asked.State.Pending!.Id, H, option), r.Events[0]);
        Assert.Equal(
            [typeof(DecisionResolved), typeof(DamageRolled), typeof(DamageDealt), typeof(UnitMoved), typeof(ForcedMoved), typeof(MomentumGained), typeof(AbilityResolved)],
            Types(r));
        Assert.Equal(new ForcedMoved(H, F, kind, new GridPos(2, 1), new GridPos(x, y), 1, ForcedStop.Full, null), Moved(r));
        Assert.Equal(new GridPos(x, y), FoeAt(r));
        Assert.Equal((1, null, null), (Left(r.State), r.State.Pending, r.State.Resolution));
        Assert.Equal(new Momentum(F, Momentum.Fresh), Held(r.State));
    }

    /// <summary>
    /// The push, asked for or not, is the hit of a hero without the talent, to the byte: with a weapon that does not push and with
    /// one that does, on the state and the events but for the question itself.
    /// </summary>
    [Theory]
    [InlineData(Longsword)]
    [InlineData(Warhammer)]
    public void The_push_is_the_hit_without_the_talent(string weapon)
    {
        ulong seed = SeedWhere(x => Make(x, weapon), Attack, PlainHit);
        var asked = Taken(R, Attack(Make(seed, weapon)));
        var pushed = Answer(R, asked.State, PushChoice.Push);
        var plain = Taken(R, Attack(Scene(seed, Hero(null, Press), weapon)));

        Assert.Null(plain.State.Pending);
        Assert.Equal(
            HeroReplayTests.Canon([.. plain.Events]),
            HeroReplayTests.Canon([.. asked.Events.SkipLast(1), .. pushed.Events.Skip(1)]));
        var hero = pushed.State.FindUnit(H)!;
        var bare = pushed.State with
        {
            NextDecisionId = plain.State.NextDecisionId,
            Units = pushed.State.Units.Replace(hero, hero with { Class = plain.State.FindUnit(H)!.Class }),
        };
        Assert.Equal(Snapshot.Save(plain.State), Snapshot.Save(bare));
    }

    /// <summary>From 2 squares a pike pulls the target next to the hero. A shift needs a target that is there already.</summary>
    [Fact]
    public void A_target_two_squares_away_can_be_pulled_and_not_shifted()
    {
        var asked = Asked(seed => Make(seed, Pike, ToughFoe(2, 3, 1)));
        Assert.Equal([0, 1], Options(asked));

        var r = Answer(R, asked.State, PushChoice.Pull);

        Assert.Equal(new ForcedMoved(H, F, ForcedKind.Pull, new GridPos(3, 1), new GridPos(2, 1), 1, ForcedStop.Full, null), Moved(r));
        Assert.Empty(r.Events.OfType<Collided>());
        Assert.Equal(new GridPos(4, 1), FoeAt(Answer(R, asked.State, PushChoice.Push)));
    }

    /// <summary>
    /// A pull is a Technique's as the push is: stopped by a unit it collides, 2 damage to each. It is offered though the target
    /// does not move.
    /// </summary>
    [Fact]
    public void A_blocked_pull_is_offered_and_collides()
    {
        var asked = Asked(seed => Make(seed, Pike, ToughFoe(2, 3, 1), ToughFoe(3, 2, 1)));
        Assert.Equal([0, 1], Options(asked));

        var r = Answer(R, asked.State, PushChoice.Pull);

        Assert.Equal((0, ForcedStop.Unit), (Moved(r).Squares, Moved(r).Stop));
        Assert.Equal(new Collided(H, F, X, new GridPos(3, 1), 2), Assert.Single(r.Events.OfType<Collided>()));
        Assert.Equal((new GridPos(3, 1), 58), (FoeAt(r), r.State.FindUnit(X)!.Hp));
    }

    /// <summary>
    /// Only squares the target can enter are listed: not one with a unit, a wall or no floor, nor one behind a wall's corner. From
    /// a corner of the ring one step reaches two squares.
    /// </summary>
    [Fact]
    public void The_shifts_offered_are_the_squares_the_target_can_enter()
    {
        Assert.Equal([0, To(1, 0), To(1, 2), To(2, 2)], Options(Asked(seed => Make(seed, third: ToughFoe(3, 2, 0)))));
        Assert.Equal([0, To(1, 0), To(2, 1)], Options(Asked(seed => Make(seed, foe: ToughFoe(2, 2, 0)))));

        // The wall at (2,0) shuts that square and, past its corner, (1,0).
        Assert.Equal([0, To(1, 2), To(2, 2)], Options(Asked(seed => On(Make(seed), "..#....", ".......", "......."))));

        // No floor on either side.
        Assert.Equal([], Options(Asked(seed => On(Make(seed), "#######", ".......", "#######"))));
    }

    /// <summary>Nor is a square that a forced move stops short of (CO 10.1): the shift there would move nobody.</summary>
    [Fact]
    public void A_square_that_a_forced_move_stops_short_of_is_not_offered() =>
        Assert.Equal([0, To(1, 0), To(1, 2), To(2, 2)], Options(AskedBeside(new GridPos(2, 0)).Asked));

    /// <summary>
    /// Press is offered wherever its push has a square to go, whatever stops it: with such a square right behind the target the push
    /// moves nobody and nothing collides, and Pivot still asks.
    /// </summary>
    [Fact]
    public void A_push_that_stops_at_once_is_offered_and_may_be_made_a_shift()
    {
        var (rules, asked) = AskedBeside(new GridPos(3, 1));
        Assert.Equal([0, To(1, 0), To(2, 0), To(1, 2), To(2, 2)], Options(asked));

        var pushed = Answer(rules, asked.State, PushChoice.Push);
        Assert.Equal(new GridPos(2, 1), FoeAt(pushed));
        Assert.Empty(pushed.Events.OfType<Collided>());
        Assert.Equal(new GridPos(2, 0), FoeAt(Answer(rules, asked.State, To(2, 0))));
    }

    // The plain hit with Press taken, under rules in which a forced move stops short of `square`.
    private static (RulesContext Rules, StepResult Asked) AskedBeside(GridPos square)
    {
        var rules = R.WithStopShortSquares([square]);
        StepResult Swing(GameState s) => Use(rules, s, H, F);
        GameState Plain(ulong seed) => Make(seed);
        return (rules, Taken(rules, Swing(Plain(SeedWhere(Plain, Swing, PlainHit)))));
    }

    /// <summary>With nothing but the push to choose the hit asks nothing more and pushes at once.</summary>
    [Fact]
    public void With_no_other_move_the_push_lands_unasked()
    {
        var r = Asked(seed => On(Make(seed), "#######", ".......", "#######"));
        Assert.Null(r.State.Pending);
        Assert.Equal((ForcedKind.Push, new GridPos(3, 1)), (Moved(r).Kind, FoeAt(r)));
        Assert.Single(r.Events.OfType<DecisionRequested>());
    }

    /// <summary>
    /// A warhammer pushes by itself. The push of both goes 2 squares and fires the verb; a shift takes the weapon's push off the
    /// hit, so the target goes 1 square, no verb fires and no verb has moved it this round.
    /// </summary>
    [Fact]
    public void A_shift_declines_the_weapons_own_push()
    {
        var asked = Asked(seed => Make(seed, Warhammer));
        Assert.Equal([0, To(1, 0), To(2, 0), To(1, 2), To(2, 2)], Options(asked));

        var push = Answer(R, asked.State, PushChoice.Push);
        Assert.Equal((2, VerbIds.Push), (Moved(push).Squares, Assert.Single(push.Events.OfType<VerbFired>()).Verb));
        Assert.True(GameState.RoundMarked(push.State, F, RoundKeys.VerbMoved));

        var shift = Answer(R, asked.State, To(2, 0));
        Assert.Equal((ForcedKind.Shift, 1, new GridPos(2, 0)), (Moved(shift).Kind, Moved(shift).Squares, FoeAt(shift)));
        Assert.Empty(shift.Events.OfType<VerbFired>());
        Assert.False(GameState.RoundMarked(shift.State, F, RoundKeys.VerbMoved));
    }

    /// <summary>The bash of a shield pushes as a weapon does, and a shift declines that push too.</summary>
    [Fact]
    public void A_shift_on_a_bash_declines_the_shields_push()
    {
        static StepResult Bash(GameState s) => Use(R, s, H, F, AttackMode.Bash);
        static GameState Shielded(ulong seed) =>
            InFight(Arm(R, Scene(seed, Hero(Pivot, Press), null) with { Combat = null }, H, Longsword, "item.shield.shield"), H, F);
        var asked = Taken(R, Bash(Shielded(SeedWhere(Shielded, Bash, PlainHit))));

        Assert.Single(Answer(R, asked.State, PushChoice.Push).Events.OfType<VerbFired>());
        var shift = Answer(R, asked.State, To(1, 2));
        Assert.Empty(shift.Events.OfType<VerbFired>());
        Assert.Equal(new GridPos(1, 2), FoeAt(shift));
    }

    /// <summary>Driving follows the weapon's push, so a shift leaves the hero where it is.</summary>
    [Fact]
    public void Driving_does_not_follow_a_shift()
    {
        var rules = RulesContext.Create(ItemFixtures.RepositoryWith([.. SignatureFixtures.Edits, EffectsEdit([])]));
        GameState Armed(ulong seed)
        {
            var s = GameState.Create(ClassFixtures.Field, [Hero(Pivot, Press), ToughFoe(2, 2, 1)], seed, hero: H);
            return InFight(Arm(rules, s, H, SignatureFixtures.DrivingWarhammer), H, F);
        }

        StepResult Swing(GameState s) => Use(rules, s, H, F);
        var asked = Taken(rules, Swing(Armed(SeedWhere(Armed, Swing, PlainHit))));

        Assert.Equal(new GridPos(2, 1), Answer(rules, asked.State, PushChoice.Push).State.FindUnit(H)!.Pos);
        Assert.Equal(new GridPos(1, 1), Answer(rules, asked.State, To(2, 2)).State.FindUnit(H)!.Pos);
    }

    /// <summary>
    /// A record that pushes by itself leaves no other move: a pull cancels against it and a shift falls to it (W 7.2 rule 4), so
    /// nothing is asked, next to the hero or 2 squares away.
    /// </summary>
    [Theory]
    [InlineData(Longsword, 2)]
    [InlineData(Pike, 3)]
    public void A_records_own_push_leaves_nothing_to_choose(string weapon, int x)
    {
        GameState Shover(ulong seed)
        {
            var hero = Hero(Pivot, Press);
            return Scene(seed, hero with { Abilities = [.. hero.Abilities.Append(Shoving.Id).Order(StringComparer.Ordinal)] }, weapon, ToughFoe(2, x, 1));
        }

        static StepResult Shove(GameState s) => Engine.Apply(s, new UseAbilityCommand(H, Shoving.Id, new UnitsTarget([F]), null), R);
        var r = Taken(R, Shove(Shover(SeedWhere(Shover, Shove, PlainHit))));
        Assert.Null(r.State.Pending);
        Assert.Equal((ForcedKind.Push, 2), (Moved(r).Kind, Moved(r).Squares));
    }

    /// <summary>The Vanguard is Medium, and a pull and a shift have the push's size limit: Large moves, and on Huge Press is not offered.</summary>
    [Fact]
    public void The_size_limit_is_the_pushs()
    {
        var large = Asked(seed => Make(seed, foe: ToughFoe(2, 2, 1) with { Size = UnitSize.Large }));
        Assert.Equal(new GridPos(1, 0), FoeAt(Answer(R, large.State, To(1, 0))));

        var huge = Attack(Hitting(seed => Make(seed, foe: ToughFoe(2, 2, 1) with { Size = UnitSize.Huge })));
        Assert.Null(huge.State.Pending);
    }

    /// <summary>A hit that kills has nobody to move. The Technique stays spent, and there is no Momentum.</summary>
    [Fact]
    public void On_a_killing_hit_the_choice_moves_nobody()
    {
        var asked = Asked(seed => Make(seed, foe: ToughFoe(2, 2, 1) with { Hp = 1 }));
        var r = Answer(R, asked.State, To(2, 0));
        Assert.Null(r.State.FindUnit(F));
        Assert.Empty(r.Events.OfType<ForcedMoved>());
        Assert.Equal((1, null), (Left(r.State), Held(r.State)));
    }

    /// <summary>
    /// Momentum pays for Press as a Technique would (VG 6.7): the question comes after the cash-in, the pool is untouched, and the
    /// hit gives no Momentum of its own.
    /// </summary>
    [Fact]
    public void Press_taken_free_asks_too_and_gives_no_Momentum()
    {
        var hit = Attack(Hitting(seed => Holding(Make(seed), new Momentum(F, 1))));
        var asked = Taken(R, hit, Resolution.TakeFree);

        Assert.Equal((ChargePayer.Momentum, null, 2), (asked.State.Resolution!.Payer!.Value, Held(asked.State), Left(asked.State)));
        Assert.Equal(typeof(DecisionRequested), asked.Events[^1].GetType());
        var r = Answer(R, asked.State, To(2, 2));

        Assert.Equal([new MomentumCashedIn(H, F, Press)], Told(new StepResult(r.State, [.. asked.Events, .. r.Events], default)));
        Assert.Equal((new GridPos(2, 2), null, 2), (FoeAt(r), Held(r.State), Left(r.State)));
    }

    /// <summary>
    /// Only Press asks: not a Press declined, not Hew, not Empower, and not Press of a hero with another talent or none. Drive Through
    /// has a question of its own (<see cref="DriveThroughTests"/>).
    /// </summary>
    [Theory]
    [InlineData(Pivot, null)]
    [InlineData(Pivot, Hew)]
    [InlineData(Pivot, Empower)]
    [InlineData("talent.vanguard.grim_resolve", Press)]
    [InlineData(null, Press)]
    public void No_other_charge_and_no_other_talent_asks(string? talent, string? taken)
    {
        var s = Hitting(seed => Scene(seed, Hero(talent, Hew, Press, Empower), Warhammer));
        var r = taken is null ? Landed(R, Attack(s)) : Landed(R, Attack(s), taken);
        Assert.Null(r.State.Pending);
        Assert.Equal(taken is null ? 2 : 1, Left(r.State));
        Assert.All(r.Events.OfType<DecisionRequested>(), d => Assert.Equal(DecisionKind.OnHit, d.Decision.Kind));
        Assert.Equal(ForcedKind.Push, Moved(r).Kind);
    }

    /// <summary>The talent changes the ability of the option it names, not every push that is marked as a Technique's.</summary>
    [Fact]
    public void A_marked_push_of_another_ability_does_not_ask()
    {
        var marked = PushCharge with { Id = "test.onhit.marked", ForcedMovement = [new ForcedPart(ForcedKind.Push, 1, false, TechniquePush: true)] };
        var rules = RulesContext.Create(ItemFixtures.RepositoryWith(EffectsEdit([])), abilities: [marked], items: ItemFixtures.All);
        GameState Armed(ulong seed) =>
            InFight(Arm(rules, GameState.Create(ClassFixtures.Field, [Hero(Pivot, marked.Id), ToughFoe(2, 2, 1)], seed, hero: H), H, Longsword), H, F);
        StepResult Swing(GameState s) => Use(rules, s, H, F);
        var r = Landed(rules, Swing(Armed(SeedWhere(Armed, Swing, PlainHit))), marked.Id);
        Assert.Null(r.State.Pending);
        Assert.Equal((ForcedKind.Push, 1), (Moved(r).Kind, Left(r.State)));
    }

    /// <summary>A talent offers the moves its record names: with only the pull, or only the shift, the other is not asked about.</summary>
    [Theory]
    [InlineData("forcedMovement.shift", Longsword, 2, new int[0])]
    [InlineData("forcedMovement.shift", Pike, 3, new[] { 0, 1 })]
    [InlineData("forcedMovement.pull", Longsword, 2, new[] { 0, 3, 4, 8, 9 })]
    [InlineData("forcedMovement.pull", Pike, 3, new int[0])]
    public void The_record_says_which_moves_there_are(string gone, string weapon, int x, int[] options)
    {
        var rules = RulesContext.Create(ItemFixtures.RepositoryWith(
            (TalentsKind.File, text => text.Replace($", \"{gone}\"", "", StringComparison.Ordinal)), EffectsEdit([])));
        Assert.DoesNotContain(gone, rules.FindTalent(Pivot)!.EffectKinds);
        GameState Armed(ulong seed) =>
            InFight(Arm(rules, GameState.Create(ClassFixtures.Field, [Hero(Pivot, Press), ToughFoe(2, x, 1)], seed, hero: H), H, weapon), H, F);
        StepResult Swing(GameState s) => Use(rules, s, H, F);
        Assert.Equal(options, Options(Taken(rules, Swing(Armed(SeedWhere(Armed, Swing, PlainHit))))));
    }

    /// <summary>Off the hero's turn the policy takes Press and it pushes: there is no question to ask (VG 6.4 rule 5; "ask" is M1-25's).</summary>
    [Fact]
    public void Off_the_turn_Press_pushes()
    {
        static GameState Leaving(ulong seed) => InFight(Scene(seed, Hero(Pivot, Press) with { OffTurnOnHit = OnHitPolicy.Always }), F, H);
        static StepResult Leave(GameState s) => Step(R, s, F, Direction.E);
        var r = Leave(Leaving(SeedWhere(Leaving, Leave, PlainHit)));
        Assert.Equal([Press], Paid(r));
        Assert.Null(r.State.Pending);
        Assert.Equal((ForcedKind.Push, new GridPos(3, 1)), (Moved(r).Kind, FoeAt(r)));
    }

    /// <summary>
    /// The strike that opens a fight asks before round 1. That state loads, and the answer lands the hit and starts the round, whoever
    /// acts first.
    /// </summary>
    [Fact]
    public void The_openers_strike_asks_before_round_1()
    {
        static GameState Quiet(ulong seed) => Make(seed) with { Combat = null };
        var asked = Asked(Quiet);
        Assert.True(asked.State.Combat!.BeforeRound1);
        Assert.Equal(5, Options(asked).Length);
        var loaded = Snapshot.Load(Snapshot.Save(asked.State));

        var r = Answer(R, loaded, To(1, 0));

        Assert.False(r.State.Combat!.BeforeRound1);
        Assert.Equal((new GridPos(1, 0), 1), (FoeAt(r), Left(r.State)));
        Assert.Equal(Snapshot.Save(Answer(R, asked.State, To(1, 0)).State), Snapshot.Save(r.State));
    }

    /// <summary>A Push declined with the attack stays declined when the answer is Press's own push.</summary>
    [Fact]
    public void A_declined_weapon_push_stays_declined_with_the_push()
    {
        static StepResult Declining(GameState s) => Engine.Apply(s, Command(H, F) with { DeclineVerb = true }, R);
        static GameState Hammer(ulong seed) => Make(seed, Warhammer);
        var asked = Taken(R, Declining(Hammer(SeedWhere(Hammer, Declining, PlainHit))));
        var r = Answer(R, asked.State, PushChoice.Push);
        Assert.Equal(1, Moved(r).Squares);
        Assert.Empty(r.Events.OfType<VerbFired>());
    }

    /// <summary>A pull or a shift declines the weapon's Push and no other verb: Skewer goes on from the square the target was sent to.</summary>
    [Fact]
    public void Skewer_goes_from_where_the_shift_left_the_target()
    {
        static GameState Speared(ulong seed)
        {
            var s = On(Make(seed, "item.weapon.spear", third: ToughFoe(3, 6, 1)), ".......", ".......", ".......", ".......", ".......");
            var third = s.FindUnit(X)!;
            return s with { Units = s.Units.Replace(third, third with { Pos = new GridPos(1, 3) }) };
        }

        var asked = Asked(Speared);
        var fired = Assert.Single(Answer(R, asked.State, To(1, 2)).Events.OfType<VerbFired>());
        Assert.Equal((TurnKeys.Skewer, X), (fired.Verb, fired.Targets.Single()));
        Assert.Empty(Answer(R, asked.State, To(2, 2)).Events.OfType<VerbFired>());
    }

    /// <summary>Topple comes before the move (W 7.5 steps 9 and 10), a shift as well as a push.</summary>
    [Fact]
    public void Topple_fires_before_a_shift()
    {
        static GameState Maced(ulong seed) => Make(seed, "item.weapon.mace");
        static StepResult Shifted(GameState s)
        {
            var hit = Attack(s);
            return PlainHit(hit) ? Answer(R, Taken(R, hit).State, To(2, 0)) : hit;
        }

        var r = Shifted(Maced(SeedWhere(
            Maced, Shifted, r => r.Events.Any(e => e is VerbFired { Verb: VerbIds.Topple, Result: VerbResult.Applied }))));
        Assert.Equal(new GridPos(2, 0), FoeAt(r));
        var types = Types(r).ToList();
        Assert.InRange(types.IndexOf(typeof(SaveRolled)), 0, types.IndexOf(typeof(ForcedMoved)));
    }

    /// <summary>A bow pulls from afar. The shot's Aim and its Exploit go through both questions.</summary>
    [Fact]
    public void An_aimed_shot_asks_and_keeps_its_Aim_and_its_Exploit()
    {
        var asked = Asked(seed => Make(seed, "item.weapon.longbow", ToughFoe(2, 5, 1)));
        Assert.True(asked.State.Resolution!.Aim);
        Assert.Equal([0, 1], Options(asked));
        var r = Answer(R, asked.State, PushChoice.Pull);
        Assert.Equal(new GridPos(4, 1), FoeAt(r));
        Assert.Equal(VerbIds.Aim, Assert.Single(r.Events.OfType<VerbFired>()).Verb);
        Assert.Single(r.Events.OfType<ExploitApplied>());
    }

    /// <summary>A critical hit is one still when the second question is answered.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void A_critical_hit_stays_critical_through_both_questions(int option)
    {
        static GameState Plain(ulong seed) => Make(seed);
        var asked = Taken(R, Attack(Plain(SeedWhere(Plain, Attack, r => r.Ok && Rolled(r).Crit))));
        Assert.True(RollOn(Answer(R, asked.State, option)).Crit);
    }

    /// <summary>
    /// A crit guard on the target (Adamant; AR 8.1 rule 7) holds through both questions: the natural 20 doubles nothing, and the
    /// guard's charge is spent once, at the landing.
    /// </summary>
    [Fact]
    public void A_crit_guard_holds_through_both_questions()
    {
        // Round 2, so the vest's other property (Forewarned) is closed.
        static GameState Guarded(ulong seed)
        {
            var s = ItemFixtures.Seed(R, Make(seed), (ForewarnedTests.IronwoodVest, new ArmourSlot(F), 1)).State;
            return s with { Combat = s.Combat! with { Round = 2 } };
        }

        var asked = Taken(R, Attack(Guarded(SeedWhere(Guarded, Attack, r => r.Ok && Rolled(r).Roll.Kept == 20))));
        Assert.Equal(5, Options(asked).Length);
        Assert.Empty(asked.Events.OfType<ItemChargeSpent>());

        var r = Answer(R, asked.State, To(2, 0));

        Assert.False(RollOn(r).Crit);
        Assert.Equal(PropertyRules.AdamantId, Assert.Single(r.Events.OfType<ItemChargeSpent>()).Pool);
    }

    /// <summary>
    /// A save at the question goes on as without it, whatever the answer. What paid for Press is kept: the hit gives Momentum when
    /// a Technique did, and none when Momentum did.
    /// </summary>
    [Theory]
    [InlineData(Longsword, 2, ChargePayer.Paid)]
    [InlineData(Warhammer, 2, ChargePayer.Paid)]
    [InlineData(Pike, 3, ChargePayer.Paid)]
    [InlineData(Longsword, 2, ChargePayer.Momentum)]
    public void A_save_at_the_question_goes_on_the_same(string weapon, int x, ChargePayer payer)
    {
        bool free = payer == ChargePayer.Momentum;
        var hit = Attack(Hitting(seed => Holding(Make(seed, weapon, ToughFoe(2, x, 1)), free ? new Momentum(F, 1) : null)));
        var s = Taken(R, hit, free ? Resolution.TakeFree : Resolution.Take).State;
        string json = Snapshot.Save(s);
        var loaded = Snapshot.Load(json);
        Assert.Equal(json, Snapshot.Save(loaded));
        Assert.Equal(StateDigest.Of(s), StateDigest.Of(loaded));
        Assert.Equal(payer, loaded.Resolution!.Payer);
        Assert.True(s.Pending!.Options.Length >= 2);
        foreach (int option in s.Pending.Options)
        {
            var (kept, again) = (Answer(R, s, option), Answer(R, loaded, option));
            Assert.Equal(HeroReplayTests.Canon([.. kept.Events]), HeroReplayTests.Canon([.. again.Events]));
            Assert.Equal(Snapshot.Save(kept.State), Snapshot.Save(again.State));
            Assert.Equal(free ? null : new Momentum(F, Momentum.Fresh), Held(again.State));
            Assert.Equal(free ? 0 : 1, again.Events.OfType<MomentumGained>().Count());
        }
    }

    /// <summary>
    /// A saved question that a hand changed so that it still loads throws at the answer, whichever option is given: options the hit
    /// does not have, a target moved off, another talent of the hero's, or a charge that Pivot does not change.
    /// </summary>
    [Theory]
    [InlineData("an option more")]
    [InlineData("an option less")]
    [InlineData("another square")]
    [InlineData("a target elsewhere")]
    [InlineData("another talent")]
    [InlineData("another charge")]
    [InlineData("a charge that is no charge")]
    public void A_forged_question_throws_at_the_answer(string forged)
    {
        var s = Taken(R, Attack(Hitting(seed => Scene(seed, Hero(Pivot, Press, PushCharge.Id)))), Resolution.Take).State;
        var (frame, foe, hero) = (s.Resolution!, s.FindUnit(F)!, s.FindUnit(H)!);
        var bad = forged switch
        {
            "an option more" => s with { Pending = s.Pending! with { Options = [0, 1, 3, 4, 8, 9] } },
            "an option less" => s with { Pending = s.Pending! with { Options = [0, 3, 4, 8] } },
            "another square" => s with { Pending = s.Pending! with { Options = [0, 3, 4, 7, 9] } },
            "a target elsewhere" => s with { Units = s.Units.Replace(foe, foe with { Pos = new GridPos(2, 2) }) },
            "another talent" => s with
            {
                Units = s.Units.Replace(hero, hero with { Class = hero.Class! with { Talents = ["talent.vanguard.grim_resolve"] } }),
                Resolution = frame with { Candidate = "talent.vanguard.grim_resolve" },
            },
            "another charge" => s with { Resolution = frame with { Taken = PushCharge.Id } },
            "a charge that is no charge" => s with { Resolution = frame with { Taken = "act.attack" } },
            _ => throw new ArgumentException(forged),
        };

        var loaded = Snapshot.Load(Snapshot.Save(bad));
        Assert.True(Engine.Apply(Snapshot.Load(Snapshot.Save(s)), new AnswerDecisionCommand(s.Pending!.Id, 0), R).Ok);
        Assert.Throws<InvalidOperationException>(() => Engine.Apply(loaded, new AnswerDecisionCommand(s.Pending.Id, 0), R));
        Assert.Throws<InvalidOperationException>(() => Engine.Apply(loaded, new AnswerDecisionCommand(s.Pending.Id, 1), R));
    }

    /// <summary>The two questions have their own answers: the one's resume refuses the other's decision, and an option not listed.</summary>
    [Fact]
    public void Each_question_has_its_own_resume()
    {
        var first = Attack(Hitting(seed => Make(seed))).State;
        var second = Answer(R, first, Resolution.Take).State;
        Assert.Contains("pending OnHitTalent decision", Assert.Throws<InvalidOperationException>(() => Resolution.ContinueOnTalent(R, first, 0)).Message);
        Assert.Contains("pending OnHit decision", Assert.Throws<InvalidOperationException>(() => Resolution.ContinueOnHit(R, second, ChargePayer.Paid)).Message);
        Assert.Throws<InvalidOperationException>(() => Resolution.ContinueOnTalent(R, second, PushChoice.Pull));
        Assert.Equal(CommandError.InvalidOption, Engine.Apply(second, new AnswerDecisionCommand(second.Pending!.Id, 5), R).Error);
        Assert.Equal(CommandError.DecisionPending, Engine.Apply(second, new EndTurnCommand(H), R).Error);
    }
}
