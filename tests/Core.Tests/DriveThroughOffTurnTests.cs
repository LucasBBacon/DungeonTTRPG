using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.DriveKit;
using static Dungeon.Core.Tests.MomentumKit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// Drive Through off the hero's turn (M1-21d Task 5; VG 7.6, 6.4 rule 5): a hit that the policy gives a push Shoves for one square more
/// by itself, and never for Prone. The hero (unit 1) stands at (1,1); the foe (unit 2) walks east out of its zone, from (2,1).
/// </summary>
public class DriveThroughOffTurnTests
{
    private const string Pike = "item.weapon.pike";

    private static GameState Leaving(
        ulong seed, OnHitPolicy policy = OnHitPolicy.Always, string weapon = Longsword, string charge = Press, Unit? foe = null, Unit? third = null) =>
        InFight(Scene(seed, Driver(charge) with { OffTurnOnHit = policy }, weapon, foe, third), third is null ? [F, H] : [F, H, X]);

    private static StepResult Leave(GameState s) => Step(D, s, F, Direction.E);

    private static bool Struck(StepResult r) => r.Events.OfType<AttackRolled>().Any() && PlainHit(r);

    // The first step that draws a plain hit of which `wanted` holds.
    private static StepResult Left(Func<ulong, GameState> make, Func<StepResult, bool> wanted) =>
        Leave(make(SeedWhere(make, Leave, r => Struck(r) && wanted(r))));

    private static bool Shoves(StepResult r, bool won) => r.Events.OfType<SkillContested>().Any(c => c.Success == won);

    /// <summary>The Shove is made with no question, after the damage and before the push. Bar the Way then stops the foe where it lands.</summary>
    [Fact]
    public void Under_always_the_push_goes_a_square_farther()
    {
        var r = Left(seed => Leaving(seed), r => Shoves(r, won: true));

        Assert.Null(r.State.Pending);
        Assert.Equal(
            [
                typeof(OpportunityAttacked), typeof(ReactionTaken), typeof(AttackDeclared), typeof(AttackRolled), typeof(AbilityCostPaid),
                typeof(DamageRolled), typeof(DamageDealt), typeof(TurnAllowanceSpent), typeof(SkillContested), typeof(UnitMoved), typeof(UnitMoved),
                typeof(ForcedMoved), typeof(MovementStopped),
            ],
            Types(r));
        Assert.Equal((2, new GridPos(4, 1)), (Moved(r).Squares, r.State.FindUnit(F)!.Pos));
        Assert.Equal((0, null), (Allowance(r.State), Held(r.State)));
    }

    /// <summary>A lost one leaves the push of 1, and the allowance is spent.</summary>
    [Fact]
    public void A_lost_Shove_leaves_the_push()
    {
        var r = Left(seed => Leaving(seed), r => Shoves(r, won: false));
        Assert.Equal((1, new GridPos(3, 1), 0), (Moved(r).Squares, r.State.FindUnit(F)!.Pos, Allowance(r.State)));
        Assert.Single(r.Events.OfType<MovementStopped>());
    }

    /// <summary>A critical hit Shoves as any other does.</summary>
    [Fact]
    public void A_critical_hit_Shoves_too()
    {
        static bool Crit(StepResult r) => r.Events.OfType<AttackRolled>().Any(a => a.Result.Crit);
        static GameState Scened(ulong seed) => Leaving(seed);
        var r = Leave(Scened(SeedWhere(Scened, Leave, r => Crit(r) && Paid(r).Contains(Press))));
        Assert.Equal((H, 0), (Contest(r).User, Allowance(r.State)));
    }

    /// <summary>
    /// VG 6.4 rule 5, "condition-applying options never fire on reaction attacks": over 200 seeds nobody falls, not even where one
    /// square more would do nothing and Prone alone could be had; the allowance then stays.
    /// </summary>
    [Fact]
    public void No_reaction_fells_anybody()
    {
        int free = 0, blocked = 0;
        for (ulong seed = 1; seed <= 200; seed++)
        {
            var open = Leave(Leaving(seed));
            var shut = Step(D, Leaving(seed, third: ToughFoe(3, 3, 1)), F, Direction.NE);
            Assert.False(Prone(open.State, F) || Prone(shut.State, F));
            free += open.Events.OfType<SkillContested>().Count();
            Assert.Empty(shut.Events.OfType<SkillContested>());
            blocked += shut.Events.OfType<Collided>().Any() ? 1 : 0;
            Assert.Equal(1, Allowance(shut.State));
        }

        var off = Leaving(1);
        var plan = WeaponAttack.Plan(D, off, H, D.Ability("act.attack"), AttackMode.Melee, F);
        Assert.Equal([0, 2], FreeShove.Options(D, off, H, F, D.Ability("act.attack"), plan, D.Ability(Press), D.FindTalent(Drive)!).ToArray());
        Assert.True(free >= 50 && blocked >= 50, $"{free} Shoves, {blocked} blocked pushes");
    }

    /// <summary>With no charge taken there is no push to add to, and none is taken by default (VG 7.12) nor for a kill (VG 6.4 rule 5).</summary>
    [Theory]
    [InlineData(OnHitPolicy.Never)]
    [InlineData(OnHitPolicy.IfKills)]
    public void Another_policy_makes_no_Shove(OnHitPolicy policy)
    {
        var r = Left(seed => Leaving(seed, policy), _ => true);
        Assert.DoesNotContain(r.Events, e => e is SkillContested or TurnAllowanceSpent or ForcedMoved);
        Assert.Equal((1, 2), (Allowance(r.State), Pools.Current(D, r.State, H, Pool)));
    }

    /// <summary>Empower's push line opens it too: the warhammer's 2 and the Shove's 1.</summary>
    [Fact]
    public void Empower_on_Push_goes_three_squares()
    {
        var r = Left(seed => Leaving(seed, weapon: Warhammer, charge: Empower), r => Shoves(r, won: true));
        Assert.Equal((3, new GridPos(5, 1)), (Moved(r).Squares, r.State.FindUnit(F)!.Pos));
    }

    /// <summary>
    /// Once per round, whoever's turn it is (CL 3.4): spent on the hero's own turn it is not there for a reaction, and spent on a
    /// reaction it is back at the hero's next turn start.
    /// </summary>
    [Fact]
    public void The_allowance_is_one_for_both()
    {
        var r = Left(seed => Pools.Spend(D, Leaving(seed), H, DrivePool, 1).Next, _ => true);
        Assert.Equal([Press], Paid(r));
        Assert.Empty(r.Events.OfType<SkillContested>());
        Assert.Equal(1, Moved(r).Squares);

        var spent = Left(seed => Leaving(seed), r => Shoves(r, won: true)).State;
        Assert.Equal((0, 1), (Allowance(spent), Allowance(Engine.Apply(spent, new EndTurnCommand(F), D).State)));
    }

    /// <summary>
    /// Between the opener's strike and the striker's first turn the opener's mark is still there, but a reaction is no part of it: the
    /// allowance it spends is back at that first turn.
    /// </summary>
    [Fact]
    public void A_reaction_before_the_openers_first_turn_is_not_charged_to_it()
    {
        static GameState Marked(ulong seed)
        {
            var s = Leaving(seed);
            var hero = s.FindUnit(H)!;
            return s with { Units = s.Units.Replace(hero, hero with { Opener = new OpenerCharge(default, []) }) };
        }

        var spent = Left(Marked, r => Shoves(r, won: true)).State;
        Assert.Empty(spent.FindUnit(H)!.Opener!.TurnPools);
        Assert.Equal((0, 1), (Allowance(spent), Allowance(Engine.Apply(spent, new EndTurnCommand(F), D).State)));
    }

    /// <summary>
    /// The limits of the own turn hold: a pike strikes at 2 squares, past the Shove, whether the foe leaves its zone or enters it (so
    /// Receive's Empower line, which pushes, opens none); Low Stance is not pushed by a Shove; and a foe that falls is not Shoved.
    /// </summary>
    [Fact]
    public void The_Shoves_own_limits_hold()
    {
        void None(StepResult r, int allowance = 1)
        {
            Assert.DoesNotContain(r.Events, e => e is SkillContested or TurnAllowanceSpent);
            Assert.Equal(allowance, Allowance(r.State));
        }

        var far = Left(seed => Leaving(seed, weapon: Pike, foe: ToughFoe(2, 3, 1)), _ => true);
        Assert.Equal(1, Moved(far).Squares);
        None(far);

        GameState Entering(ulong seed) => Leaving(seed, weapon: Pike, charge: Empower, foe: ToughFoe(2, 4, 1));
        static StepResult Enter(GameState s) => Step(D, s, F, Direction.W);
        var received = Enter(Entering(SeedWhere(Entering, Enter, Struck)));
        Assert.Equal(VerbIds.Receive, Assert.Single(received.Events.OfType<EmpowerApplied>()).VerbId);
        Assert.Equal(1, Moved(received).Squares);
        None(received);

        var low = Left(seed => Wearing(Leaving(seed), "item.armour.boar_hide_coat"), _ => true);
        Assert.Equal(1, Moved(low).Squares);
        None(low);

        var dead = Left(seed => Leaving(seed, foe: ToughFoe(2, 2, 1) with { Hp = 1 }), _ => true);
        Assert.Null(dead.State.FindUnit(F));
        None(dead);
    }
}
