using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Items;
using Xunit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// <see cref="OnHitPolicy.IfKills"/> (M1-20d Task 5; VG 6.4 rule 5): off its own turn the hero takes a charge only when the
/// charge's own damage could turn the hit into a kill: the hit might leave the target standing, and with the charge it might not.
/// The foe leaves the hero's reach; the hero's longsword, held in two hands, deals 1d10 + 3, so 4 to 13, and Hew 1 to 4 more.
/// </summary>
public class IfKillsTests
{
    private static StepResult Leave(GameState s) => Step(R, s, F, Direction.E);

    // The abilities paid on the first opportunity attack that hits as `crit` says, on a foe of `hp`.
    private static string[] PaidOn(int hp, bool crit, Unit hero, params string[] effects)
    {
        GameState Make(ulong seed) =>
            InFight(Scene(seed, hero with { OffTurnOnHit = OnHitPolicy.IfKills }, foe: ToughFoe(2, 2, 1) with { Hp = hp }, effects: effects), F, H);
        var r = Leave(Make(SeedWhere(Make, Leave, r => r.Ok && Rolled(r) is { Hit: true } a && a.Crit == crit)));
        Assert.Null(r.State.Pending);
        Assert.Equal(2 - Paid(r).Length, Left(r.State));
        return Paid(r);
    }

    /// <summary>
    /// The edges of the rule. A foe the hit kills on its lowest roll needs no charge, and one that the highest roll with Hew leaves
    /// standing gets none. A crit rolls both dice twice (5 to 23, and 2 to 8 more); a resistance halves both parts (2 to 6, and 1 to
    /// 2 more), and a crit against it both halves of the doubled dice (2 to 11, and 1 to 4 more); a weakness adds half to both
    /// parts (6 to 19, and 1 to 6 more).
    /// </summary>
    [Theory]
    [InlineData(4, false, false)]
    [InlineData(5, false, true)]
    [InlineData(17, false, true)]
    [InlineData(18, false, false)]
    [InlineData(5, true, false)]
    [InlineData(6, true, true)]
    [InlineData(31, true, true)]
    [InlineData(32, true, false)]
    [InlineData(2, false, false, "t.resistant.slashing")]
    [InlineData(3, false, true, "t.resistant.slashing")]
    [InlineData(8, false, true, "t.resistant.slashing")]
    [InlineData(9, false, false, "t.resistant.slashing")]
    [InlineData(2, true, false, "t.resistant.slashing")]
    [InlineData(3, true, true, "t.resistant.slashing")]
    [InlineData(15, true, true, "t.resistant.slashing")]
    [InlineData(16, true, false, "t.resistant.slashing")]
    [InlineData(6, false, false, "t.weak.slashing")]
    [InlineData(7, false, true, "t.weak.slashing")]
    [InlineData(25, false, true, "t.weak.slashing")]
    [InlineData(26, false, false, "t.weak.slashing")]
    [InlineData(5, false, false, "t.immune.slashing")]
    public void Hew_is_taken_when_it_could_make_the_kill(int hp, bool crit, bool taken, params string[] effects) =>
        Assert.Equal(taken ? [Hew] : [], PaidOn(hp, crit, Vanguard(Hew), effects));

    /// <summary>
    /// The other reaction attack the policy covers, a Receive: the foe steps from distance 3 into the reach of the hero's pike,
    /// which deals 1d10 + 3 too.
    /// </summary>
    [Theory]
    [InlineData(4, false)]
    [InlineData(5, true)]
    [InlineData(17, true)]
    [InlineData(18, false)]
    public void On_a_Receive_Hew_is_taken_by_the_same_rule(int hp, bool taken)
    {
        var hero = Vanguard(Hew) with { OffTurnOnHit = OnHitPolicy.IfKills };
        GameState Make(ulong seed) => InFight(Scene(seed, hero, "item.weapon.pike", ToughFoe(2, 4, 1) with { Hp = hp }), F, H);
        StepResult Enter(GameState s) => Step(R, s, F, Direction.W);
        var r = Enter(Make(SeedWhere(Make, Enter, PlainHit)));
        Assert.Contains(new ReactionTaken(H, VerbIds.Receive), r.Events);
        Assert.Equal(taken ? [Hew] : [], Paid(r));
    }

    /// <summary>A push deals nothing of its own, not even where the collision could kill, so <c>ifKills</c> passes it over.</summary>
    [Fact]
    public void A_charge_without_damage_is_never_taken()
    {
        Assert.Empty(PaidOn(5, false, Vanguard(Press)));
        Assert.Equal([FireCharge.Id], PaidOn(5, false, Vanguard(Press, FireCharge.Id)));

        // Damage the target is immune to is none; the push that comes with it changes nothing.
        Assert.Equal([FirePush.Id], PaidOn(5, false, Vanguard(FirePush.Id)));
        Assert.Empty(PaidOn(5, false, Vanguard(FirePush.Id), "t.immune.fire"));
    }

    /// <summary>Each charge is judged by itself: Hew cannot reach 18, the next charge can (up to 7 more).</summary>
    [Fact]
    public void The_first_charge_that_could_kill_is_taken()
    {
        Assert.Equal([MixedCharge.Id], PaidOn(18, false, Vanguard(Hew, MixedCharge.Id)));
        Assert.Equal([Hew], PaidOn(17, false, Vanguard(Hew, MixedCharge.Id)));
    }

    /// <summary>HP over a lowered maximum counts as the maximum, as the damage itself counts it: 60 HP of 10 is 10.</summary>
    [Fact]
    public void HP_over_the_maximum_counts_as_the_maximum() =>
        Assert.Equal([Hew], PaidOn(60, false, Vanguard(Hew), Withered));

    /// <summary>The policy is for other units' turns: on its own turn the hero is asked, whatever the foe's HP.</summary>
    [Fact]
    public void On_the_own_turn_the_hero_is_still_asked()
    {
        var hero = Vanguard(Hew) with { OffTurnOnHit = OnHitPolicy.IfKills };
        Assert.Equal(Hew, Attack(Hitting(seed => Scene(seed, hero))).State.Resolution!.Candidate);
    }
}
