using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Items;
using Xunit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// Empower's Cleave and Skewer lines (M1-20e Task 4; VG 6.6): a second target the weapon would not reach. The Cleave may also
/// strike any hostile adjacent to the wielder; the Skewer's line passes over one ally. Each does what Wide Cleave or Long
/// Skewer does, so it adds nothing to a weapon that has it.
/// </summary>
public class EmpowerReachTests
{
    private const string Wolfcleaver = "item.weapon.wolfcleaver";
    private const string Spear = "item.weapon.spear";
    private const string Crossbow = "item.weapon.light_crossbow";
    private const string CorridorCrossbow = "item.weapon.corridor_crossbow";

    private static readonly UnitId A = new(4);

    // The hero at (1,1) with `weapon`, the foe at (2,1), and `others`, each foe of them exposed.
    private static GameState Scene(ulong seed, string weapon, Unit hero, Unit? foe, params Unit[] others)
    {
        Unit[] units = [hero, foe ?? ToughFoe(2, 2, 1), .. others];
        var s = Arm(R, GameState.Create(ClassFixtures.Field, [.. units], seed, hero: H), H, weapon);
        foreach (var unit in units.Where(u => u.Faction == Faction.Enemy))
        {
            s = Give(s, unit.Id, AbilityFixtures.Exposed);
        }

        return InFight(s, [.. units.Select(u => u.Id)]);
    }

    private static StepResult Hit(string weapon, params Unit[] others) =>
        Attack(Hitting(seed => Scene(seed, weapon, Vanguard(Empower), null, others), First));

    // Whether the first attack roll of `r`, the one on the foe, is a plain hit: a Cleave may have rolled after it.
    private static bool First(StepResult r) => r.Ok && r.Events.OfType<AttackRolled>().First().Result is { Hit: true, Crit: false };

    // Whether the hit on the foe asks about Empower; every other question of it is declined.
    private static bool Offers(StepResult r)
    {
        Assert.True(First(r));
        while (r.State.Pending is { Kind: DecisionKind.OnHit } asked && r.State.Resolution!.Secondary is null)
        {
            if (r.State.Resolution.Candidate == Empower)
            {
                return true;
            }

            r = Engine.Apply(r.State, new AnswerDecisionCommand(asked.Id, Resolution.Decline), R);
        }

        return false;
    }

    private static Unit Ally(int x) => Hero(4, x, 1);

    private static UnitId? Second(StepResult r, string verb) =>
        r.Events.OfType<VerbFired>().SingleOrDefault(v => v.Verb == verb)?.Targets.Single();

    /// <summary>Unit 3 at (0,1) is next to the hero and not to the foe: only the line's Cleave reaches it.</summary>
    [Fact]
    public void The_Cleave_line_strikes_a_hostile_next_to_the_wielder()
    {
        var asked = Hit(Greataxe, ToughFoe(3, 0, 1));
        Assert.Equal(Empower, Offered(asked));
        Assert.Null(Second(Landed(R, asked), TurnKeys.Cleave));

        var r = Landed(R, asked, Empower);

        Assert.Equal(X, Second(r, TurnKeys.Cleave));
        Assert.Equal([new EmpowerApplied(H, F, TurnKeys.Cleave)], r.Events.OfType<EmpowerApplied>());
        var types = Types(r);
        Assert.True(Array.IndexOf(types, typeof(EmpowerApplied)) < Array.LastIndexOf(types, typeof(AttackDeclared)));
        Assert.Equal(1, Left(r.State));
        Assert.True(WeaponAttack.Spent(r.State, H, TurnKeys.Cleave));
    }

    /// <summary>
    /// Offered only where the second target is one the weapon would not have: not on a Wide Cleave weapon, not beside a hostile
    /// that the Cleave reaches anyway, not with nobody there, not beside an ally, and not when the Cleave of the turn is spent.
    /// </summary>
    [Fact]
    public void The_Cleave_line_is_offered_for_a_target_the_weapon_would_not_reach()
    {
        Assert.True(Offers(Hit(Greataxe, ToughFoe(3, 0, 1))));
        Assert.False(Offers(Hit(Wolfcleaver, ToughFoe(3, 0, 1))));
        Assert.False(Offers(Hit(Greataxe, ToughFoe(3, 2, 0))));
        Assert.False(Offers(Hit(Greataxe, ToughFoe(3, 2, 0), ToughFoe(4, 0, 1))));
        Assert.False(Offers(Hit(Greataxe)));
        Assert.False(Offers(Hit(Greataxe, Ally(0))));
        Assert.False(Offers(Attack(Hitting(seed =>
        {
            var s = Scene(seed, Greataxe, Vanguard(Empower), null, ToughFoe(3, 0, 1));
            var hero = s.FindUnit(H)!;
            return s with { Units = s.Units.Replace(hero, hero with { LastUsed = [new TurnKeyUse(TurnKeys.Cleave, s.TurnId)] }) };
        }))));
    }

    /// <summary>An ally at (3,1) stands between the foe and unit 3 at (4,1): the line passes over it and it takes nothing.</summary>
    [Theory]
    [InlineData(Spear)]
    [InlineData(Crossbow)]
    public void The_Skewer_line_passes_over_an_ally(string weapon)
    {
        var asked = Hit(weapon, ToughFoe(3, 4, 1), Ally(3));
        Assert.Equal(Empower, Offered(asked));
        Assert.Null(Second(Landed(R, asked), TurnKeys.Skewer));

        var r = Landed(R, asked, Empower);

        Assert.Equal(X, Second(r, TurnKeys.Skewer));
        Assert.Equal([new EmpowerApplied(H, F, TurnKeys.Skewer)], r.Events.OfType<EmpowerApplied>());
        Assert.DoesNotContain(r.Events, e => e is DamageRolled d && d.Target == A);

        // Reported before the second unit is struck.
        Assert.True(r.Events.IndexOf(r.Events.OfType<EmpowerApplied>().Single()) < r.Events.IndexOf(r.Events.OfType<DamageRolled>().Single(d => d.Target == X)));
    }

    /// <summary>One ally and no more, with Long Skewer as well (never the sum); and no offer where the line ends the same.</summary>
    [Fact]
    public void The_Skewer_line_is_offered_for_a_target_the_weapon_would_not_reach()
    {
        Assert.True(Offers(Hit(Crossbow, ToughFoe(3, 4, 1), Ally(3))));
        Assert.False(Offers(Hit(CorridorCrossbow, ToughFoe(3, 4, 1), Ally(3))));
        Assert.False(Offers(Hit(CorridorCrossbow, ToughFoe(3, 5, 1), Ally(3), Hero(5, 4, 1))));
        Assert.False(Offers(Hit(Crossbow, ToughFoe(3, 5, 1), Ally(3), Hero(5, 4, 1))));
        Assert.False(Offers(Hit(Crossbow, ToughFoe(3, 3, 1))));
        Assert.False(Offers(Hit(Crossbow, Ally(3))));
    }

    /// <summary>Both lines act past a first target that the hit kills, from the square it fell on, and are reported.</summary>
    [Theory]
    [InlineData(Greataxe, TurnKeys.Cleave, 0)]
    [InlineData(Spear, TurnKeys.Skewer, 4)]
    public void A_line_acts_past_a_target_that_falls(string weapon, string verb, int x)
    {
        var r = Landed(R, Attack(Hitting(seed => Scene(
            seed, weapon, Vanguard(Empower), ToughFoe(2, 2, 1) with { Hp = 1 },
            verb == TurnKeys.Skewer ? [ToughFoe(3, x, 1), Ally(3)] : [ToughFoe(3, x, 1)]))), Empower);

        Assert.Null(r.State.FindUnit(F));
        Assert.Equal(X, Second(r, verb));
        Assert.Equal([new EmpowerApplied(H, F, verb)], r.Events.OfType<EmpowerApplied>());
    }

    /// <summary>The line starts where step 10 leaves the first target: pushed from (2,1) to (5,1), it leaves unit 3 behind.</summary>
    [Fact]
    public void The_line_is_judged_from_the_square_the_target_is_pushed_to()
    {
        // Unit 3 at (2,2) is adjacent to both the hero and the foe's square; after a push of 3 it is adjacent to the hero alone.
        StepResult Push(GameState s) => Engine.Apply(s, new UseAbilityCommand(H, Sweep.Id, new UnitsTarget([F])), R);
        var hero = Vanguard(Empower);
        hero = hero with { Abilities = [.. hero.Abilities.Append(Sweep.Id).Order(StringComparer.Ordinal)] };
        GameState Make(ulong seed) => Scene(seed, Greataxe, hero, null, ToughFoe(3, 2, 2));

        var asked = Push(Make(SeedWhere(Make, Push, PlainHit)));

        Assert.Equal(Empower, Offered(asked));
        Assert.Equal(X, Second(Landed(R, asked, Empower), TurnKeys.Cleave));
    }

    /// <summary>
    /// The Cleave's own hit asks a question of its own and has no verb, so Empower is not in it, and what Empower left was
    /// written before that question: a save cut there goes on to the same end (critic B1).
    /// </summary>
    [Fact]
    public void A_save_cut_at_the_Cleaves_own_question_keeps_what_Empower_did()
    {
        StepResult Act(GameState s)
        {
            var r = Attack(s);
            return r.State.Pending is { Kind: DecisionKind.OnHit } && r.State.Resolution!.Candidate == Empower
                ? Engine.Apply(r.State, new AnswerDecisionCommand(r.State.Pending.Id, Resolution.Take), R) : r;
        }

        GameState Make(ulong seed) => Scene(seed, Greataxe, Vanguard(Empower, Press), null, ToughFoe(3, 0, 1));
        var cut = Act(Make(SeedWhere(Make, Act, r => r.State.Resolution is { Secondary: not null, Candidate: Press })));

        Assert.Equal([new EmpowerApplied(H, F, TurnKeys.Cleave)], cut.Events.OfType<EmpowerApplied>());
        var answer = new AnswerDecisionCommand(cut.State.Pending!.Id, Resolution.Take);
        var (straight, loaded) = (Engine.Apply(cut.State, answer, R), Engine.Apply(Snapshot.Load(Snapshot.Save(cut.State)), answer, R));
        Assert.True(straight.Ok, straight.Error.ToString());
        Assert.Equal(StateDigest.Of(straight.State), StateDigest.Of(loaded.State));
        Assert.Equal(HeroReplayTests.Canon(straight.Events), HeroReplayTests.Canon(loaded.Events));
        Assert.Empty(straight.Events.OfType<EmpowerApplied>());
        Assert.Equal(X, straight.Events.OfType<VerbFired>().Single(v => v.Verb == TurnKeys.Cleave).Targets.Single());
        Assert.Equal(0, Left(straight.State));
    }

    /// <summary>A reaction attack cleaves, so off the hero's turn <c>always</c> pays for the line where it reaches somebody.</summary>
    [Fact]
    public void An_opportunity_attack_takes_the_Cleave_line_under_always()
    {
        GameState Make(ulong seed) => InFight(
            Scene(seed, Greataxe, Vanguard(Empower) with { OffTurnOnHit = OnHitPolicy.Always }, null, ToughFoe(3, 0, 1)), F, H, X);
        static StepResult Leave(GameState s) => Step(R, s, F, Direction.E);

        var r = Leave(Make(SeedWhere(Make, Leave, First)));

        Assert.Equal([Empower], Paid(r));
        Assert.Equal(X, Second(r, TurnKeys.Cleave));
    }
}
