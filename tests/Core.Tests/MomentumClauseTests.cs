using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.MomentumKit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-20f Task 5: the clauses of VG 6.7 and of its rule box, one test each, played with commands by the Vanguard its class makes,
/// or by one that holds Press alone where the scene needs a single question.
/// Clauses that M1 has no content for are not here: Ram, the signature option, Sure Form's miss, a line that is not payable, a
/// target or a holder that is Downed, and a target that flees come with M2; Practised Hand's, since M1-21e, are in
/// <see cref="PractisedHandTests"/>. That an incapacitated holder loses it is <see cref="MomentumEndTests.It_ends_when_its_holder_is_incapacitated"/>, since nothing on
/// floor 1 stuns the hero.
/// </summary>
public class MomentumClauseTests
{
    private const string Spear = "item.weapon.spear";

    private static readonly (string, int) PayPress = (Press, Resolution.Take);
    private static readonly (string, int) FreePress = (Press, Resolution.TakeFree);
    private static readonly (string, int) NoPress = (Press, Resolution.Decline);
    private static readonly (string, int) NoHew = (Hew, Resolution.Decline);

    // The Vanguard with a longsword, which has no Empower line that acts, and Onslaught for a second attack in a turn, so its
    // hit asks about Hew and then Press; the foe at (2,1), and unit 3 where a test wants it.
    private static GameState Start(ulong seed, GridPos? third = null, string weapon = Longsword) =>
        Scene(seed, ClassFixtures.Created(1, 1, 1), weapon, third: third is { } at ? ToughFoe(3, at.X, at.Y) : null);

    // What `play` gives on the first seed on which each of its attacks is a plain hit; it is null where one is not.
    private static StepResult Played(Func<ulong, GameState> make, Func<GameState, StepResult?> play)
    {
        for (ulong seed = 1; seed < 2000; seed++)
        {
            if (play(make(seed)) is { } r)
            {
                return r;
            }
        }

        throw new InvalidOperationException("No seed plays the scene.");
    }

    // The hero's hit on `target`, its questions answered as given, in order; null when an attack roll is no plain hit.
    private static StepResult? Strike(GameState? s, UnitId target, params (string Candidate, int Option)[] answers)
    {
        if (s is null)
        {
            return null;
        }

        var r = Use(R, s, H, target);
        Assert.True(r.Ok, r.Error.ToString());
        return r.Events.OfType<AttackRolled>().All(a => a.Result is { Hit: true, Crit: false }) ? Answered(R, r, answers) : null;
    }

    private static GameState? Surge(GameState? s) => s is null ? null : Done(s, new UseAbilityCommand(H, "ability.vanguard.onslaught", new SelfTarget()));

    private static GameState Done(GameState s, Command command)
    {
        var r = Engine.Apply(s, command, R);
        Assert.True(r.Ok, r.Error.ToString());
        return r.State;
    }

    // Every unit's turn ends, the hero's first, up to the hero's next.
    private static GameState? Next(GameState? s)
    {
        if (s is null)
        {
            return null;
        }

        do
        {
            s = Done(s, new EndTurnCommand(s.Combat!.CurrentUnit));
        }
        while (s.Combat!.CurrentUnit != H);
        return s;
    }

    /// <summary>"Your next hit on that target, before the end of your next turn, may take Press or Empower at no cost."</summary>
    [Fact]
    public void The_next_hit_on_the_target_takes_Press_free()
    {
        GameState? paid = null;
        var r = Played(seed => Start(seed), s =>
        {
            paid = Strike(s, F, NoHew, PayPress)?.State;
            return Strike(StepUp(Next(paid)), F, NoHew, FreePress);
        });
        Assert.Equal((1, 1), (Left(paid!), Left(r.State)));
        Assert.Equal([new MomentumCashedIn(H, F, Press)], Told(r));
        Assert.Null(Held(r.State));
    }

    // The pushed foe is at (3,1): the hero steps after it.
    private static GameState? StepUp(GameState? s) => s is null ? null : Done(s, new MoveCommand(H, Direction.E));

    /// <summary>"You hold at most one; a new one replaces the old."</summary>
    [Fact]
    public void A_new_Momentum_replaces_the_old()
    {
        var r = Played(seed => Start(seed, new(1, 2)), s => Strike(Surge(Strike(s, F, NoHew, PayPress)?.State), X, NoHew, PayPress));
        Assert.Equal(new Momentum(X, Momentum.Fresh), Held(r.State));
    }

    /// <summary>"This is that hit's free effect": with it the hit has taken its one charge, so nothing more is asked.</summary>
    [Fact]
    public void The_cash_in_is_the_hits_one_charge()
    {
        // The hammer asks about Empower first; taken free, neither Hew nor Press is asked, though two Techniques are left.
        var r = Played(
            seed => Holding(Start(seed, weapon: Warhammer), new Momentum(F, Momentum.Fresh)), s => Strike(s, F, (Empower, Resolution.TakeFree)));
        Assert.Equal(2, Left(r.State));
        Assert.Single(r.Events.OfType<DecisionRequested>());
        Assert.Equal(2, Assert.Single(r.Events.OfType<ForcedMoved>()).Squares);
    }

    /// <summary>"A cash-in never grants Momentum": with no Technique left, the hit after it asks nothing.</summary>
    [Fact]
    public void A_cash_in_never_grants_Momentum()
    {
        var r = Played(
            seed => Holding(Spent(Start(seed), 2), new Momentum(F, Momentum.Fresh)),
            s => Strike(StepUp(Surge(Strike(s, F, FreePress)?.State)), F));
        Assert.DoesNotContain(r.Events, e => e is DecisionRequested);
        Assert.Null(Held(r.State));
    }

    /// <summary>"What a cash-in takes" and "M1 scope": the menu is Press and the weapon's Empower line, and never Hew.</summary>
    [Fact]
    public void The_menu_is_Press_and_Empower_and_never_Hew()
    {
        var r = Use(
            R, Hitting(seed => Holding(Start(seed, weapon: Warhammer), new Momentum(F, Momentum.Fresh))), H, F);
        var menu = new List<(string, string)>();
        while (r.State.Pending is { } pending)
        {
            menu.Add((r.State.Resolution!.Candidate, string.Join(",", pending.Options)));
            r = Answer(R, r.State, Resolution.Decline);
        }

        Assert.Equal([(Empower, "0,1,2"), (Hew, "0,1"), (Press, "0,1,2")], menu);
    }

    /// <summary>
    /// "Own turn only", and hits on other units' turns neither spend nor end it: the opportunity attack on the Momentum target pays
    /// a Technique by the policy, with none left takes nothing, and leaves the Momentum as it was.
    /// </summary>
    [Theory]
    [InlineData(0, true)]
    [InlineData(2, false)]
    public void A_hit_off_the_heros_turn_neither_spends_nor_ends_it(int spent, bool pays)
    {
        var held = new Momentum(F, 1);
        GameState Make(ulong seed)
        {
            var s = Spent(Scene(seed, Vanguard(Press) with { OffTurnOnHit = OnHitPolicy.Always }), spent);
            return Holding(InFight(s, F, H) is var fight ? fight with { Combat = fight.Combat! with { Round = 2 } } : s, held);
        }

        static StepResult Leave(GameState s) => Step(R, s, F, Direction.E);
        var r = Leave(Make(SeedWhere(Make, Leave, PlainHit)));
        Assert.Contains(r.Events, e => e is OpportunityAttacked);
        Assert.Equal(pays ? [Press] : [], Paid(r));
        Assert.Equal(held, Held(r.State));
        Assert.Empty(Told(r));
    }

    /// <summary>
    /// "Cash-in window": a hit that declines, one that pays for Hew and one that takes the weapon's own charge leave it for a later
    /// hit, and so does a miss.
    /// </summary>
    [Fact]
    public void A_hit_that_does_not_cash_it_in_leaves_it()
    {
        const string Thunderous = "ability.item.thunderous";
        const string Greatclub = "item.weapon.thudding_greatclub";
        var held = new Momentum(F, Momentum.Fresh);
        foreach (var (weapon, answers) in new (string, (string, int)[])[]
        {
            (Longsword, [NoHew, NoPress]), (Longsword, [(Hew, Resolution.Take)]), (Greatclub, [(Thunderous, Resolution.Take)]),
        })
        {
            var r = Played(seed => Holding(Start(seed, weapon: weapon), held), s => Strike(s, F, answers));
            Assert.Equal(held, Held(r.State));
            Assert.Empty(Told(r));
        }

        var after = Played(seed => Holding(Start(seed), held), s => Strike(Surge(Strike(s, F, NoHew, NoPress)?.State), F, NoHew, FreePress));
        Assert.Null(Held(after.State));

        var miss = Attack(Holding(Start(SeedWhere(seed => Start(seed), Attack, Missed)), held));
        Assert.True(Missed(miss));
        Assert.Equal(held, Held(miss.State));
        Assert.Empty(Told(miss));
    }

    /// <summary>"Paying again": a paid Press on the target, in place of the cash-in, gives a fresh expiry.</summary>
    [Fact]
    public void Paying_again_lasts_a_turn_longer()
    {
        GameState? renewed = null;
        var r = Played(seed => Start(seed), s =>
        {
            renewed = Strike(StepUp(Next(Strike(s, F, NoHew, PayPress)?.State)), F, NoHew, PayPress)?.State;
            return Strike(StepUp(Next(renewed)), F, FreePress);
        });
        Assert.Equal(new Momentum(F, Momentum.Fresh), Held(renewed!));
        Assert.Equal(0, Left(renewed!));
        Assert.Equal(3, r.State.Combat!.Round);
        Assert.Equal([new MomentumCashedIn(H, F, Press)], Told(r));
    }

    /// <summary>
    /// "Which hits count": the second unit of a Skewer is not hit. Its Momentum gives the spear's hit on the first unit no free
    /// take, no question is asked about it, and it stays.
    /// </summary>
    [Fact]
    public void The_second_unit_of_a_Skewer_is_not_hit()
    {
        var held = new Momentum(X, Momentum.Fresh);
        var r = Use(R, Hitting(seed => Holding(Start(seed, new(3, 1), Spear), held)), H, F);
        var offers = new List<int>();
        while (r.State.Pending is { } pending)
        {
            offers.AddRange(pending.Options);
            Assert.Null(r.State.Resolution!.Secondary);
            var next = Answer(R, r.State, Resolution.Decline);
            r = new StepResult(next.State, [.. r.Events, .. next.Events], next.Error);
        }

        Assert.NotEmpty(offers);
        Assert.DoesNotContain(Resolution.TakeFree, offers);
        Assert.Contains(r.Events, e => e is DamageRolled d && d.Target == X); // skewered
        Assert.Equal(held, Held(r.State));

        // Nor does a Press paid on that hit give Momentum against it: the new one is against the unit that was hit.
        var paid = Landed(R, Use(R, Hitting(seed => Start(seed, new(3, 1), Spear)), H, F), Press);
        Assert.Contains(Press, Paid(paid));
        Assert.Contains(paid.Events, e => e is DamageRolled d && d.Target == X);
        Assert.Equal([new MomentumGained(H, F)], Told(paid));
        Assert.Equal(new Momentum(F, Momentum.Fresh), Held(paid.State));

        // It is given before the Skewer's damage, which is the last that unit 3 takes (the push may drive the first unit into it).
        var told = paid.Events.ToList();
        Assert.True(told.FindIndex(e => e is MomentumGained) < told.FindLastIndex(e => e is DamageRolled d && d.Target == X));
    }

    /// <summary>"Which hits count": a Cleave's hit on the target does, by its own question.</summary>
    [Fact]
    public void A_Cleaves_hit_on_the_target_cashes_it_in()
    {
        var r = Played(
            seed => Holding(Scene(seed, Vanguard(Press), Greataxe, ToughFoe(2, 2, 0), ToughFoe(3, 2, 1)), new Momentum(X, Momentum.Fresh)),
            s => Attack(s) is { State.Resolution: not null } hit && Answer(R, hit.State, Resolution.Decline) is { State.Resolution.Secondary: not null } cleave
                ? Answer(R, cleave.State, Resolution.TakeFree) : null);
        Assert.Equal([new MomentumCashedIn(H, X, Press)], Told(r));
        Assert.Equal(2, Left(r.State));
    }

    /// <summary>
    /// A collision is not a hit (VG-23): the foe that Press drives into the Momentum target hurts it, and that asks nothing, takes
    /// nothing and gives no Momentum against it. The new one is against the unit that was hit.
    /// </summary>
    [Fact]
    public void A_collision_is_not_a_hit()
    {
        static GameState Make(ulong seed) => Holding(Start(seed, new(3, 1)), new Momentum(X, Momentum.Fresh));
        var r = Played(Make, s => Strike(s, F, NoHew, PayPress));
        Assert.Contains(r.Events, e => e is Collided);
        Assert.True(r.State.FindUnit(X)!.Hp < 60);
        Assert.Equal([new MomentumGained(H, F)], Told(r));

        // The same push by a charge that gives no Momentum: the collision leaves the one against unit 3 as it was.
        var other = Played(
            seed => Holding(Scene(seed, Vanguard(PushCharge.Id), third: ToughFoe(3, 3, 1)), new Momentum(X, Momentum.Fresh)),
            s => Strike(s, F, (PushCharge.Id, Resolution.Take)));
        Assert.Contains(other.Events, e => e is Collided);
        Assert.True(other.State.FindUnit(X)!.Hp < 60);
        Assert.Empty(Told(other));
        Assert.Equal(new Momentum(X, Momentum.Fresh), Held(other.State));
    }

    /// <summary>"Expiry": it is there to the end of the hero's following turn, and gone with that turn's end.</summary>
    [Fact]
    public void It_is_gone_at_the_end_of_the_next_turn()
    {
        var paid = Played(seed => Start(seed), s => Strike(s, F, NoHew, PayPress));
        var following = Next(paid.State)!;
        Assert.Equal(new Momentum(F, 1), Held(following));
        var end = Engine.Apply(following, new EndTurnCommand(H), R);
        Assert.Contains(new MomentumEnded(H, F, MomentumEndReason.Expired), end.Events);
        Assert.Null(Held(end.State));
    }

    /// <summary>"The target leaves": its death ends it, even at the hands of the hero that pays for Hew instead of cashing in.</summary>
    [Fact]
    public void It_ends_when_the_target_dies()
    {
        var r = Played(
            seed => Holding(
                Scene(seed, ClassFixtures.Created(1, 1, 1), foe: ToughFoe(2, 2, 1) with { Hp = 1 }, third: ToughFoe(3, 6, 2)),
                new Momentum(F, Momentum.Fresh)),
            s => Strike(s, F, (Hew, Resolution.Take)));
        Assert.Null(r.State.FindUnit(F));
        Assert.Equal([new MomentumEnded(H, F, MomentumEndReason.TargetGone)], Told(r));
        Assert.Null(Held(r.State));
    }

    /// <summary>
    /// "Or when combat ends": the last enemy falls while the hero has Momentum against an ally, the one target a won fight leaves.
    /// </summary>
    [Fact]
    public void It_ends_with_the_fight()
    {
        var r = Played(
            seed => Scene(
                seed, ClassFixtures.Created(1, 1, 1), foe: ToughFoe(2, 2, 1) with { Hp = 1 }, third: Hero(3, 1, 2) with { Hp = Fixtures.FullHp }),
            s => Strike(Surge(Strike(s, X, NoHew, PayPress)?.State), F, NoHew, NoPress));
        Assert.Null(r.State.Combat);
        Assert.Equal([new MomentumEnded(H, X, MomentumEndReason.CombatEnded)], Told(r));
        Assert.Null(Held(r.State));
    }

    /// <summary>"It changes nothing about the target": the foe holds no effect of it, and an attack on it shows what it did.</summary>
    [Fact]
    public void It_changes_nothing_about_the_target()
    {
        var paid = Played(seed => Start(seed), s => Strike(s, F, NoHew, PayPress)).State;
        Assert.Equal([AbilityFixtures.Exposed], paid.Effects.Where(e => e.Holder == F).Select(e => e.EffectId));
        static string Shown(GameState s) => System.Text.Json.JsonSerializer.Serialize(
            AbilityUse.Preview(R, s, H, "act.attack", new UnitsTarget([F])));
        var next = StepUp(Next(paid))!;
        Assert.NotNull(Held(next));
        Assert.Equal(Shown(Holding(next, null)), Shown(next));
    }
}
