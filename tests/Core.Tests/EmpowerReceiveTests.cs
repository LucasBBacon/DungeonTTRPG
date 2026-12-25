using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// Empower's Receive line (M1-20e Task 5; VG 6.6): the Receive's hit pushes the entrant 1 square, away from the wielder and so
/// out of the zone it entered. A Receive is off the wielder's turn, so only the policy <c>always</c> pays (VG 6.4 rule 5).
/// </summary>
public class EmpowerReceiveTests
{
    private const string Pike = "item.weapon.pike";
    private const string KeepBackPike = "item.weapon.test_keep_back_pike";

    // The Vanguard (Strength 3) with a pike at (1,1), the foe exposed at (4,1), or as given, on the foe's turn.
    private static GameState Scene(ulong seed, OnHitPolicy policy, Unit? foe = null, Unit? third = null) =>
        InFight(TechniqueKit.Scene(seed, Vanguard(Empower) with { OffTurnOnHit = policy }, Pike, foe ?? ToughFoe(2, 4, 1), third), F, H);

    private static StepResult Enter(GameState s) => Step(R, s, F, Direction.W);

    private static StepResult Received(Func<ulong, GameState> make)
    {
        var r = Enter(make(SeedWhere(make, Enter, x => x.Events.OfType<AttackRolled>().Any() && PlainHit(x))));
        Assert.Equal(AttackRole.Receive, r.Events.OfType<AttackDeclared>().Single().Role);
        return r;
    }

    [Fact]
    public void A_Receive_under_always_pushes_the_entrant_out_of_the_zone()
    {
        var r = Received(seed => Scene(seed, OnHitPolicy.Always));

        Assert.Equal([Empower], Paid(r));
        Assert.Equal(1, Left(r.State));
        var push = Assert.Single(r.Events.OfType<ForcedMoved>());
        Assert.Equal((H, F, ForcedKind.Push, 1, new GridPos(4, 1)), (push.Causer, push.Moved, push.Kind, push.Squares, push.To));
        Assert.Equal(new GridPos(4, 1), r.State.FindUnit(F)!.Pos);
        Assert.Equal([new EmpowerApplied(H, F, "verb.receive")], r.Events.OfType<EmpowerApplied>());
        Assert.Empty(r.Events.OfType<VerbFired>());
        Assert.True(GameState.RoundMarked(r.State, F, RoundKeys.VerbMoved));
    }

    /// <summary>The policy alone withholds it: the same Receive, from the same seed, pays for the line under <c>always</c>.</summary>
    [Theory]
    [InlineData(OnHitPolicy.Never)]
    [InlineData(OnHitPolicy.IfKills)]
    public void No_other_policy_pays_for_it(OnHitPolicy policy)
    {
        ulong seed = SeedWhere(x => Scene(x, policy), Enter, x => x.Events.OfType<AttackRolled>().Any() && PlainHit(x));
        var r = Received(_ => Scene(seed, policy));
        Assert.Empty(Paid(r));
        Assert.Empty(r.Events.OfType<ForcedMoved>());

        var always = Received(_ => Scene(seed, OnHitPolicy.Always));
        Assert.Equal([Empower], Paid(always));
        Assert.Single(always.Events.OfType<ForcedMoved>());
    }

    /// <summary>
    /// A weapon's own charge comes before Empower in the walk: under <c>always</c> a Keep Back pike pays its own charge, which is
    /// the hit's one, and the Technique stays. Once its two uses are spent, the same Receive pays for Empower.
    /// </summary>
    [Fact]
    public void A_weapons_own_charge_is_taken_before_Empower()
    {
        var rules = RulesContext.Create(
            ItemFixtures.RepositoryWith([EffectsEdit([]), .. PropertyFixtures.Notable(KeepBackPike, Pike, "common", "prop.keep_back")]),
            items: ItemFixtures.All);
        StepResult In(GameState s) => Step(rules, s, F, Direction.W);
        StepResult Hit(int spent)
        {
            GameState Make(ulong seed)
            {
                var hero = Vanguard(Empower) with { OffTurnOnHit = OnHitPolicy.Always };
                var s = Arm(rules, GameState.Create(ClassFixtures.Field, [hero, ToughFoe(2, 4, 1)], seed, hero: H), H, KeepBackPike);
                for (int i = 0; i < spent; i++)
                {
                    s = ItemPools.Spend(s, H, s.Items.Single().Id, "prop.keep_back").Next;
                }

                return InFight(Give(s, F, AbilityFixtures.Exposed), F, H);
            }

            return In(Make(SeedWhere(Make, In, x => x.Events.OfType<AttackRolled>().Any() && PlainHit(x))));
        }

        var gear = Hit(spent: 0);
        Assert.Equal(["ability.item.keep_back"], Paid(gear));
        Assert.Single(gear.Events.OfType<ItemChargeSpent>());
        Assert.Empty(gear.Events.OfType<EmpowerApplied>());
        Assert.Equal(2, Pools.Current(rules, gear.State, H, Pool));

        var empower = Hit(spent: 2);
        Assert.Equal([Empower], Paid(empower));
        Assert.Equal([new EmpowerApplied(H, F, VerbIds.Receive)], empower.Events.OfType<EmpowerApplied>());
        Assert.Equal(1, Pools.Current(rules, empower.State, H, Pool));
    }

    /// <summary>An entrant that falls is pushed nowhere: no event, and the Technique stays spent (lead's call 14).</summary>
    [Fact]
    public void An_entrant_that_falls_is_not_pushed()
    {
        var r = Received(seed => Scene(seed, OnHitPolicy.Always, ToughFoe(2, 4, 1) with { Hp = 1 }));
        Assert.Null(r.State.FindUnit(F));
        Assert.Equal([Empower], Paid(r));
        Assert.Empty(r.Events.OfType<ForcedMoved>());
        Assert.Empty(r.Events.OfType<EmpowerApplied>());
        Assert.Equal(1, Left(r.State));
    }

    /// <summary>The text states no size, so there is none, as for Keep Back; a square that is taken or already moved to is a bar.</summary>
    [Fact]
    public void The_line_moves_any_size_and_is_not_paid_for_where_nobody_moves()
    {
        static Unit Huge() => ToughFoe(2, 4, 1) with { Size = UnitSize.Huge };
        var huge = Assert.Single(Received(seed => Scene(seed, OnHitPolicy.Always, Huge())).Events.OfType<ForcedMoved>());
        Assert.Equal((1, new GridPos(4, 1)), (huge.Squares, huge.To));

        Assert.Empty(Paid(Received(seed => GameState.MarkRound(Scene(seed, OnHitPolicy.Always), F, RoundKeys.VerbMoved))));

        // The foe enters at (3,1) from (4,0), so unit 3 may hold (4,1), the square the push goes to.
        StepResult Diagonal(Unit? third)
        {
            GameState Make(ulong seed) => Scene(seed, OnHitPolicy.Always, ToughFoe(2, 4, 0), third);
            StepResult In(GameState s) => Step(R, s, F, Direction.SW);
            var r = In(Make(SeedWhere(Make, In, x => x.Events.OfType<AttackRolled>().Any() && PlainHit(x))));
            Assert.Equal(AttackRole.Receive, r.Events.OfType<AttackDeclared>().Single().Role);
            return r;
        }

        Assert.Equal(new GridPos(4, 1), Diagonal(null).Events.OfType<ForcedMoved>().Single().To);
        Assert.Empty(Paid(Diagonal(ToughFoe(3, 4, 1))));
    }

    /// <summary>An attack with a pike on the wielder's own turn is no Receive: the line has nobody to push, and none is offered.</summary>
    [Fact]
    public void The_line_acts_on_a_Receive_alone()
    {
        var asked = Attack(Hitting(seed => TechniqueKit.Scene(seed, Vanguard(Empower), Pike, ToughFoe(2, 3, 1))));
        Assert.Null(Offered(asked));
    }
}
