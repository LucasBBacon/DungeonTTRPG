using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// Press (M1-20d Task 2; VG 6.5, VG 6.4 rule 6, W 7.2 rule 4): a push of 1 at step 10 that no verb makes, so it collides and
/// comes before a verb's push, with the normal size limit: a target no more than one size larger than the user.
/// </summary>
public class PressTests
{
    private const string Warhammer = "item.weapon.warhammer";

    private static ForcedMoved Moved(StepResult r) => Assert.Single(r.Events.OfType<ForcedMoved>());

    [Fact]
    public void Press_pushes_the_target_one_square_for_one_Technique()
    {
        var s = Hitting(seed => Scene(seed, Vanguard(Press)));
        var asked = Attack(s);
        Assert.Equal(Press, asked.State.Resolution!.Candidate);

        var r = Landed(R, asked, Press);

        Assert.Equal((ForcedKind.Push, 1, ForcedStop.Full), (Moved(r).Kind, Moved(r).Squares, Moved(r).Stop));
        Assert.Equal(new GridPos(3, 1), r.State.FindUnit(F)!.Pos);
        Assert.Equal((1, 2), (Left(r.State), Left(Landed(R, asked).State)));
        Assert.DoesNotContain(r.Events, e => e is Collided or VerbFired);

        // Paid before the damage, moved after it (W 7.5 steps 7, 8 and 10).
        var types = Types(r);
        int damage = Array.IndexOf(types, typeof(DamageRolled));
        Assert.True(Array.LastIndexOf(types, typeof(AbilityCostPaid)) < damage && damage < Array.IndexOf(types, typeof(UnitMoved)));
    }

    /// <summary>The Vanguard is Medium: a Large target is pushed; a Huge one is not, so Press is not offered on it.</summary>
    [Theory]
    [InlineData(UnitSize.Small, true)]
    [InlineData(UnitSize.Medium, true)]
    [InlineData(UnitSize.Large, true)]
    [InlineData(UnitSize.Huge, false)]
    public void Press_is_offered_on_a_target_at_most_one_size_larger(UnitSize size, bool offered)
    {
        var s = Hitting(seed => Scene(seed, Vanguard(Press), foe: ToughFoe(2, 2, 1) with { Size = size }));

        var r = Attack(s);

        Assert.Equal(offered ? Press : null, r.State.Resolution?.Candidate);
        Assert.Equal(offered ? 1 : 0, Landed(R, r, Press).Events.OfType<ForcedMoved>().Count());
    }

    /// <summary>The limit is a Technique's, read off its mark: the same push without the mark, as gear has, moves a Huge target.</summary>
    [Fact]
    public void An_unmarked_push_has_no_size_limit()
    {
        Assert.Equal(PushCharge.ForcedMovement[0] with { TechniquePush = true }, R.Ability(Press).ForcedMovement.Single());
        var s = Hitting(seed => Scene(seed, Vanguard(Press, PushCharge.Id), foe: ToughFoe(2, 2, 1) with { Size = UnitSize.Huge }));

        var asked = Attack(s);

        Assert.Equal(PushCharge.Id, asked.State.Resolution!.Candidate);
        Assert.Equal(1, Moved(Landed(R, asked, PushCharge.Id)).Squares);
    }

    /// <summary>A push cut short by the map's edge or a unit is a collision: 2 bludgeoning to the moved unit and to the one it hits.</summary>
    [Fact]
    public void Press_collides()
    {
        // The foe stands on the west edge; then a third unit stands behind the foe.
        var edge = Landed(R, Attack(Hitting(seed => Scene(seed, Vanguard(Press), foe: ToughFoe(2, 0, 1)))), Press);
        Assert.Equal((0, ForcedStop.Edge), (Moved(edge).Squares, Moved(edge).Stop));
        Assert.Equal(new Collided(H, F, null, new GridPos(0, 1), 2), Assert.Single(edge.Events.OfType<Collided>()));
        Assert.Equal(60 - RollOn(edge).Parts.Sum(p => p.Raw) - 2, edge.State.FindUnit(F)!.Hp);

        var struck = Landed(R, Attack(Hitting(seed => Scene(seed, Vanguard(Press), third: ToughFoe(3, 3, 1)))), Press);
        Assert.Equal((F, (UnitId?)X), (struck.Events.OfType<Collided>().Single().Moved, struck.Events.OfType<Collided>().Single().Struck));
        Assert.Equal(58, struck.State.FindUnit(X)!.Hp);
    }

    /// <summary>
    /// With a warhammer the verb's push and Press move the target together, 2 squares, and the whole move collides. The verb's push
    /// alone never does (W 7.2 rule 4).
    /// </summary>
    [Fact]
    public void Press_joins_the_weapons_push_and_lets_it_collide()
    {
        var open = Attack(Hitting(seed => Scene(seed, Vanguard(Press), Warhammer)));
        Assert.Equal((2, 1), (Moved(Landed(R, open, Press)).Squares, Moved(Landed(R, open)).Squares));

        var blocked = Attack(Hitting(seed => Scene(seed, Vanguard(Press), Warhammer, third: ToughFoe(3, 4, 1))));
        Assert.Equal(X, Assert.Single(Landed(R, blocked, Press).Events.OfType<Collided>()).Struck);
        Assert.Empty(Landed(R, blocked).Events.OfType<Collided>());
        Assert.Empty(Landed(R, Attack(Hitting(seed => Scene(seed, Vanguard(Press), Warhammer, third: ToughFoe(3, 3, 1))))).Events.OfType<Collided>());
    }

    /// <summary>A target too large for Press is too large for the weapon's push as well, so neither moves it.</summary>
    [Fact]
    public void Both_pushes_share_the_size_limit()
    {
        var s = Hitting(seed => Scene(seed, Vanguard(Press), Warhammer, foe: ToughFoe(2, 2, 1) with { Size = UnitSize.Huge }));
        var r = Attack(s);
        Assert.Null(r.State.Pending);
        Assert.Empty(r.Events.OfType<ForcedMoved>());
    }

    /// <summary>A hit that kills has nobody to push; the Technique stays spent (VG 6.4: paid at step 7).</summary>
    [Fact]
    public void Press_on_a_killing_hit_is_spent_and_moves_nobody()
    {
        var s = Hitting(seed => Scene(seed, Vanguard(Press), foe: ToughFoe(2, 2, 1) with { Hp = 1 }));
        var r = Landed(R, Attack(s), Press);
        Assert.Single(r.Events.OfType<UnitDied>());
        Assert.Empty(r.Events.OfType<ForcedMoved>());
        Assert.Equal(1, Left(r.State));
    }

    /// <summary>
    /// On an opportunity attack Press moves the leaver before its step. Bar the Way stops it too, so it ends on the pushed square with
    /// no step of its own.
    /// </summary>
    [Fact]
    public void Press_on_an_opportunity_attack_moves_the_leaver_and_its_step_is_lost()
    {
        var hero = Vanguard(Press) with { OffTurnOnHit = OnHitPolicy.Always };
        GameState Make(ulong seed) => InFight(Scene(seed, hero), F, H);
        static StepResult Leave(GameState x) => Step(R, x, F, Direction.E);

        var r = Leave(Make(SeedWhere(Make, Leave, PlainHit)));

        Assert.Equal([Press], Paid(r));
        Assert.Equal(1, Moved(r).Squares);
        Assert.Equal(new GridPos(3, 1), r.State.FindUnit(F)!.Pos);
        Assert.Single(r.Events.OfType<UnitMoved>());
        Assert.Single(r.Events.OfType<MovementStopped>());
        Assert.Equal(0, r.State.FindUnit(F)!.Budget.MovementUsed);
    }

    /// <summary>A part cut to fit the 3 squares of one hit keeps its mark (T1-M4 of M1-20a-1).</summary>
    [Fact]
    public void A_part_that_is_cut_keeps_its_mark()
    {
        var press = new ForcedPart(ForcedKind.Push, 2, false, TechniquePush: true);
        var plan = ForcedMovement.Plan(R, Scene(1, Vanguard()), H, new GridPos(1, 1), F, [new ForcedPart(ForcedKind.Push, 2, false), press]);
        Assert.Equal([new ForcedPart(ForcedKind.Push, 2, false), press with { Squares = 1 }], plan.Contributing.ToArray());
    }
}
