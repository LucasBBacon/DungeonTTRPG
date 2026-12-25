using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Damage;
using Dungeon.Core.Items;
using Xunit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// Charge damage (M1-20d Task 1; W 7.5 steps 7 and 8, VG 6.4, VG 6.5): a taken <c>onHit</c> charge is paid for, then its damage
/// parts are rolled after the hit's own, in the same hit; Hew's part takes the type of the weapon that hit.
/// </summary>
public class HewTests
{
    // The hit asked about, and the same hit with every charge declined.
    private static (StepResult Taken, StepResult Declined) Both(GameState s, string take)
    {
        var asked = Attack(s);
        Assert.Equal(take, asked.State.Resolution!.Candidate);
        return (Landed(R, asked, take), Landed(R, asked));
    }

    [Theory]
    [InlineData(Longsword, DamageType.Slashing)]
    [InlineData("item.weapon.rapier", DamageType.Piercing)]
    [InlineData("item.weapon.warhammer", DamageType.Bludgeoning)]
    [InlineData(null, DamageType.Bludgeoning)]
    public void Hew_adds_1d4_of_the_weapons_type_after_the_hits_own_damage(string? weapon, DamageType type)
    {
        var s = Hitting(seed => Scene(seed, Vanguard(Hew), weapon));

        var (taken, declined) = Both(s, Hew);

        var (parts, own) = (RollOn(taken).Parts, RollOn(declined).Parts);
        var hew = parts[^1];
        Assert.Equal(new DamagePart(type, 1, 4, 0), hew.Part);
        Assert.InRange(Assert.Single(hew.Faces), 1, 4);

        // The hit's own parts come first, on the same draws.
        Assert.Equal(own.Length + 1, parts.Length);
        Assert.Equal(own.Select(p => (p.Part, p.Raw)), parts[..^1].Select(p => (p.Part, p.Raw)));
        Assert.Equal(declined.State.FindUnit(F)!.Hp - hew.Raw, taken.State.FindUnit(F)!.Hp);
        Assert.Equal((1, 2), (Left(taken.State), Left(declined.State)));
    }

    [Fact]
    public void A_critical_hit_doubles_Hews_die()
    {
        var s = Hitting(seed => Scene(seed, Vanguard(Hew)), r => r.Ok && Rolled(r).Crit);

        var roll = RollOn(Landed(R, Attack(s), Hew));

        Assert.True(roll.Crit);
        Assert.Equal((new DamagePart(DamageType.Slashing, 1, 4, 0), 2), (roll.Parts[^1].Part, roll.Parts[^1].Faces.Length));
    }

    [Fact]
    public void Hew_comes_after_Exploit()
    {
        // A finesse weapon at advantage, rolled with Dexterity.
        var nimble = Vanguard(Hew);
        nimble = nimble with { Stats = nimble.Stats with { Abilities = nimble.Stats.Abilities with { Strength = 0, Dexterity = 3 } } };
        var s = Hitting(seed => Give(Scene(seed, nimble, "item.weapon.rapier"), H, KeenId));

        var r = Landed(R, Attack(s), Hew);

        int dice = Assert.Single(r.Events.OfType<ExploitApplied>()).Dice;
        Assert.Equal([(1, 8), (dice, 8), (1, 4)], RollOn(r).Parts.Select(p => (p.Part.Dice, p.Part.Sides)));
        Assert.All(RollOn(r).Parts, p => Assert.Equal(DamageType.Piercing, p.Part.Type));
    }

    /// <summary>W 7.5 step 7 before step 8: the price is paid before the damage is rolled, and a hit that kills anyway keeps it.</summary>
    [Fact]
    public void The_charge_is_paid_before_the_roll_and_is_not_refunded()
    {
        var s = Hitting(seed => Scene(seed, Vanguard(Hew), foe: ToughFoe(2, 2, 1) with { Hp = 1 }));

        var (taken, declined) = Both(s, Hew);

        Assert.Single(declined.Events.OfType<UnitDied>());
        Assert.Single(taken.Events.OfType<UnitDied>());
        int paid = taken.Events.IndexOf(taken.Events.OfType<AbilityCostPaid>().Single(p => p.AbilityId == Hew));
        Assert.True(paid < taken.Events.IndexOf(taken.Events.OfType<DamageRolled>().Single()));
        Assert.Equal(1, Left(taken.State));
    }

    [Fact]
    public void A_part_with_its_own_type_keeps_it()
    {
        var s = Hitting(seed => Scene(seed, Vanguard(MixedCharge.Id)));

        var parts = RollOn(Landed(R, Attack(s), MixedCharge.Id)).Parts;

        Assert.Equal(
            [new DamagePart(DamageType.Slashing, 1, 4, 0), new DamagePart(DamageType.Fire, 0, 0, 3)], parts[^2..].Select(p => p.Part));
    }

    /// <summary>
    /// A charge that is damage alone is offered unless every part of it would deal nothing: the target is immune to all of its
    /// types. A resisted part still deals at least 1 (SM 8.3), so it is offered.
    /// </summary>
    [Theory]
    [InlineData(Hew, true)]
    [InlineData(Hew, false, "t.immune.slashing")]
    [InlineData(Hew, true, "t.immune.fire")]
    [InlineData(Hew, true, "t.resistant.slashing")]
    [InlineData("test.onhit.mixed", true, "t.immune.slashing")]
    [InlineData("test.onhit.mixed", true, "t.immune.fire")]
    [InlineData("test.onhit.mixed", false, "t.immune.slashing", "t.immune.fire")]
    public void A_damage_charge_is_offered_unless_the_target_is_immune_to_all_of_it(string charge, bool offered, params string[] traits)
    {
        var r = Attack(Hitting(seed => Scene(seed, Vanguard(charge), effects: traits)));

        Assert.Equal(offered ? charge : null, r.State.Resolution?.Candidate);
        Assert.Equal(offered, r.State.Pending is not null);
    }

    /// <summary>The resistance halves each part on its own, Hew's too (SM 9: parts go through the ladder one by one).</summary>
    [Fact]
    public void A_resistance_halves_Hew_apart_from_the_hit()
    {
        // Both parts odd and Hew's over 1, so half of each and half of their sum differ by 1.
        static GameState Make(ulong seed) => Scene(seed, Vanguard(Hew), effects: "t.resistant.slashing");
        static StepResult Act(GameState x) => Landed(R, Attack(x), Hew);
        static bool BothOdd(StepResult x) =>
            x.Events.OfType<DamageRolled>().SingleOrDefault()?.Roll is { Crit: false, Parts: [{ Raw: var a }, { Raw: 3 }] } && a % 2 == 1;
        var r = Act(Make(SeedWhere(Make, Act, BothOdd)));

        var dealt = Assert.Single(r.Events.OfType<DamageDealt>());
        long half = Math.Max(1, RollOn(r).Parts[0].Raw / 2) + Math.Max(1, RollOn(r).Parts[1].Raw / 2);
        Assert.Equal(half + 1, (RollOn(r).Parts[0].Raw + RollOn(r).Parts[1].Raw) / 2);
        Assert.Equal(60 - half, r.State.FindUnit(F)!.Hp);
        Assert.Equal(half, dealt.Total);
    }

    /// <summary>VG 6.4: a reaction attack takes one too, by the unit's policy. No question, and still paid before the roll.</summary>
    [Fact]
    public void An_opportunity_attack_under_always_adds_Hew()
    {
        var hero = Vanguard(Hew) with { OffTurnOnHit = OnHitPolicy.Always };
        GameState Make(ulong seed) => InFight(Scene(seed, hero), F, H);
        static StepResult Leave(GameState x) => Step(R, x, F, Direction.E);

        var r = Leave(Make(SeedWhere(Make, Leave, PlainHit)));

        Assert.Equal(AttackRole.Opportunity, Assert.Single(r.Events.OfType<AttackDeclared>()).Role);
        Assert.Equal(new DamagePart(DamageType.Slashing, 1, 4, 0), RollOn(r).Parts[^1].Part);
        Assert.Equal([Hew], Paid(r));
        Assert.Equal(1, Left(r.State));
        Assert.Null(r.State.Pending);
    }

    [Fact]
    public void A_miss_offers_nothing()
    {
        var s = Hitting(seed => Scene(seed, Vanguard(Hew)), Missed);
        var r = Attack(s);
        Assert.Null(r.State.Pending);
        Assert.Equal(2, Left(r.State));
    }
}
