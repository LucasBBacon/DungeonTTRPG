using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-16e-2 Task 9 (lead's calls 14 and 17; owner answer 25; W 18.4 Short Grip): a reach weapon with Short Grip attacks
/// at distance 1 with its own die and type, at one extra disadvantage (<see cref="AttackSource.ShortGrip"/>), when
/// <see cref="WeaponAttack.ShortGripFor"/> (the Receive hand of <see cref="WeaponAttack.GuardHand"/>, so trained and not
/// Strained). The haft stays one input away (<see cref="AttackMode.Improvised"/>). <c>Weapons.Reach</c> and
/// <c>minReach</c> never change. The hero (1, Strength 1: the pike is heavy) at (0,0) and the tough foe F (2) at
/// (<c>distance</c>,0), in a fight on the hero's turn.
/// </summary>
public class ShortGripTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);

    private const string Pike = "item.weapon.pike";

    private static readonly RulesContext R = SignatureFixtures.Rules();

    private static readonly GridMap Open = GridMap.Parse("......", "......", "......");

    // The hero with Strength `str` holding `main`, and F at distance `distance`.
    private static GameState Scene(RulesContext rules, string main, int distance = 1, int str = 1)
    {
        var s = GameState.Create(Open, [Hero(1, 0, 0, str: str), ToughFoe(2, distance, 0)], 7);
        return InFight(Arm(rules, s, H, main), H, F);
    }

    private static AttackSource SourceAt(RulesContext rules, GameState s, int distance, AttackMode mode = AttackMode.Melee)
    {
        var (error, source) = WeaponAttack.Source(rules, s, H, rules.Ability(Attack), mode, distance, loading: false);
        Assert.Equal(CommandError.None, error);
        return source!;
    }

    private static void AssertUnstrained(RulesContext rules, GameState s) =>
        Assert.False(Weapons.IsStrained(rules, s, H, Weapons.Held(rules, s, H, Hand.Main)!));

    private static void AssertHaft(AttackSource source)
    {
        Assert.Equal((AttackKind.Improvised, true, false), (source.Kind, source.Haft, source.ShortGrip));
        Assert.Equal((1, 6, DamageType.Bludgeoning), (source.Die.Count, source.Die.Sides, source.Type));
    }

    [Fact]
    public void A_Short_Grip_pike_thrusts_at_1_with_disadvantage()
    {
        var s = Scene(R, SignatureFixtures.ShortGripPike);
        AssertUnstrained(R, s);
        Assert.True(WeaponAttack.ShortGripFor(R, s, H, R.FindItem(SignatureFixtures.ShortGripPike)!, Hand.Main));

        // The pike's own source: kind Melee, 1d10 piercing, from 1 to its reach 2.
        var thrust = SourceAt(R, s, 1);
        Assert.Equal((AttackKind.Melee, false, true), (thrust.Kind, thrust.Haft, thrust.ShortGrip));
        Assert.Equal((1, 10, DamageType.Piercing), (thrust.Die.Count, thrust.Die.Sides, thrust.Type));
        Assert.Equal((1, 2), (thrust.MinRange, thrust.MaxRange));

        // The plan carries verb.receive (VerbOf reads a Melee source) and rolls at disadvantage, with nothing else that
        // would: not Strained, not ranged in melee.
        var plan = WeaponAttack.Plan(R, s, H, R.Ability(Attack), AttackMode.Melee, F);
        Assert.Equal(VerbIds.Receive, plan.Verb?.Id);
        Assert.Equal((false, false, RollMode.Disadvantage), (plan.Strained, plan.RangedInMelee, plan.Setup.Mode));

        var r = Use(R, s, H, F, AttackMode.Melee);
        Assert.True(r.Ok, r.Error.ToString());
        var declared = r.Events.OfType<AttackDeclared>().Single();
        Assert.Equal((AttackKind.Melee, RollMode.Disadvantage), (declared.AttackMode, declared.RollMode));
        Assert.Equal(RollMode.Disadvantage, Rolled(r).Roll.Mode);

        // The control: at its reach 2 the same pike rolls a normal reach attack.
        var far = Scene(R, SignatureFixtures.ShortGripPike, distance: 2);
        var reach = SourceAt(R, far, 2);
        Assert.Equal((AttackKind.Reach, false, 2), (reach.Kind, reach.ShortGrip, reach.MinRange));
        Assert.Equal(RollMode.Normal, WeaponAttack.Plan(R, far, H, R.Ability(Attack), AttackMode.Melee, F).Setup.Mode);
    }

    [Fact]
    public void Improvised_still_gives_the_haft()
    {
        // Owner answer 25: on the holder's own turn the haft is one input away. Pin: passes at HEAD.
        var s = Scene(R, SignatureFixtures.ShortGripPike);
        AssertUnstrained(R, s);
        AssertHaft(SourceAt(R, s, 1, AttackMode.Improvised));

        var r = Use(R, s, H, F, AttackMode.Improvised);
        Assert.True(r.Ok, r.Error.ToString());
        var declared = r.Events.OfType<AttackDeclared>().Single();
        Assert.Equal((AttackKind.Improvised, RollMode.Normal), (declared.AttackMode, declared.RollMode));
    }

    [Theory]
    [InlineData("untrained")]
    [InlineData("strained")]
    public void Untrained_or_Strained_falls_back_to_the_haft(string row)
    {
        // GuardHand gives no Receive hand, so ShortGripFor is false and the melee input at 1 is the haft, as for a plain
        // pike. Pin: passes at HEAD.
        var (rules, s) = row switch
        {
            "untrained" => (R.WithUntrainedUnits([H]), Scene(R, SignatureFixtures.ShortGripPike)),
            "strained" => (R, Scene(R, SignatureFixtures.ShortGripPike, str: 0)),
            _ => throw new ArgumentOutOfRangeException(nameof(row)),
        };
        Assert.Equal(row == "strained", Weapons.IsStrained(rules, s, H, rules.FindItem(SignatureFixtures.ShortGripPike)!));
        Assert.False(WeaponAttack.ShortGripFor(rules, s, H, rules.FindItem(SignatureFixtures.ShortGripPike)!, Hand.Main));
        AssertHaft(SourceAt(rules, s, 1));
    }

    [Fact]
    public void A_plain_pike_is_unchanged()
    {
        // Pin: passes at HEAD. The positive control is A_Short_Grip_pike_thrusts_at_1_with_disadvantage.
        var s = Scene(R, Pike);
        AssertUnstrained(R, s);
        Assert.False(WeaponAttack.ShortGripFor(R, s, H, R.FindItem(Pike)!, Hand.Main));
        AssertHaft(SourceAt(R, s, 1));
        Assert.Equal(RollMode.Normal, WeaponAttack.Plan(R, s, H, R.Ability(Attack), AttackMode.Melee, F).Setup.Mode);

        var far = Scene(R, Pike, distance: 2);
        Assert.Equal((AttackKind.Reach, false, 2, 2), SourceAt(R, far, 2) is var reach
            ? (reach.Kind, reach.ShortGrip, reach.MinRange, reach.MaxRange)
            : default);
    }

    [Fact]
    public void Short_Grip_never_lowers_minReach()
    {
        // Review Focus 5: Long Haft's cap reads minReach 2 (capMinReach2 3), so a Short Grip that lowered minReach would
        // cap the pike's reach at 2. It reaches 3, keeps minReach 2 at 2 and 3, and thrusts at 1.
        var item = R.FindItem(SignatureFixtures.LongHaftShortGripPike)!;
        Assert.Equal((2, 3), Weapons.Reach(R, item)!.Value);

        var s = Scene(R, SignatureFixtures.LongHaftShortGripPike);
        AssertUnstrained(R, s);
        Assert.Equal(
            (CommandError.None, AttackKind.Reach, 2, 3, false),
            WeaponAttack.Source(R, s, H, R.Ability(Attack), AttackMode.Melee, 3, loading: false) is (var error, { } at3)
                ? (error, at3.Kind, at3.MinRange, at3.MaxRange, at3.ShortGrip)
                : default);
        Assert.Equal((AttackKind.Reach, 2, false), SourceAt(R, s, 2) is var at2 ? (at2.Kind, at2.MinRange, at2.ShortGrip) : default);

        var thrust = SourceAt(R, s, 1);
        Assert.Equal((AttackKind.Melee, 1, 3, true), (thrust.Kind, thrust.MinRange, thrust.MaxRange, thrust.ShortGrip));
    }
}
