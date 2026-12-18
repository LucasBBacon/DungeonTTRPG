using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-16b-2 Task 10 (WA-13, lead's call 10, plan calls 2 and 32): the weapon attack's targeting. Builder stage A
/// (<see cref="WeaponAttack.Ready"/>, <see cref="WeaponAttack.Source"/>) and the <c>Targetable</c> weapon branch: reach,
/// <c>minReach</c>, the haft strike, thrown and launcher range, <see cref="CommandError.NoWeapon"/>, and the refusal
/// order. Accepted cases go through <see cref="AbilityUse.CheckTarget"/> (<see cref="Ok"/>); from Task 13 the accepted
/// cases below the matrix also resolve through <see cref="Engine.Apply(GameState, Command, RulesContext)"/> (<see cref="Resolves"/>).
/// </summary>
public class WeaponTargetingTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);
    private static readonly UnitId A = new(3);

    private const string Pike = "item.weapon.pike";
    private const string Longbow = "item.weapon.longbow";
    private const string Longsword = "item.weapon.longsword";
    private const string Dagger = "item.weapon.dagger";
    private const string DoorwardensPike = "item.weapon.doorwardens_pike";

    private static readonly RulesContext R = Rules();

    private static readonly GridMap Open = GridMap.Parse(
        "................",
        "................",
        "................");

    // The hero (1) at (0,0) and the foe (2) at (distance, 0), on the open map, armed with main and off, in a fight
    // with the hero's turn unless calm.
    private static GameState Scene(
        RulesContext rules, int distance, string? main, string? off = null, bool calm = false, params Unit[] extra)
    {
        var s = GameState.Create(Open, [Hero(1, 0, 0), Foe(2, distance, 0), .. extra], 7);
        s = Arm(rules, s, H, main, off);
        return calm ? s : InFight(s, [H, F, .. extra.Select(u => u.Id)]);
    }

    // M1-16b-2 Task 13: the attack resolves through Engine.Apply.
    private static void Resolves(RulesContext rules, GameState s, UnitId target, AttackMode? mode = null) =>
        Assert.Equal(CommandError.None, Use(rules, s, H, target, mode).Error);

    private static AttackSource? SourceAt(RulesContext rules, GameState s, AttackMode mode, int distance, CommandError expected)
    {
        var (error, source) = WeaponAttack.Source(rules, s, H, rules.Ability(Attack), mode, distance);
        Assert.Equal(expected, error);
        return source;
    }

    [Fact]
    public void Reach_attacks_over_a_unit()
    {
        var s = Scene(R, 2, Pike, extra: Hero(3, 1, 0));

        Ok(R, s, H, F);
        Resolves(R, s, F);
        Assert.Equal(AttackKind.Reach, SourceAt(R, s, AttackMode.Melee, 2, CommandError.None)!.Kind);
    }

    [Fact]
    public void The_pike_hafts_at_1_reaches_at_2_and_is_out_of_range_at_3()
    {
        var s = Scene(R, 1, Pike);
        var instance = Inventory.At(s, new WeaponSetSlot(H, WeaponSetId.A, Hand.Main))!.Id;

        var haft = SourceAt(R, s, AttackMode.Melee, 1, CommandError.None)!;
        Assert.Equal(AttackKind.Improvised, haft.Kind);
        Assert.True(haft.Haft);
        Assert.Equal(AttackMode.Melee, haft.Input);
        Assert.Equal(new WeaponDice(1, 6), haft.Die);
        Assert.Equal(Damage.DamageType.Bludgeoning, haft.Type);
        Assert.Equal((1, 1), (haft.MinRange, haft.MaxRange));
        Assert.Equal(instance, haft.Instance);
        Assert.False(haft.Natural);
        Ok(R, s, H, F);

        var reach = SourceAt(R, s, AttackMode.Melee, 2, CommandError.None)!;
        Assert.Equal(AttackKind.Reach, reach.Kind);
        Assert.False(reach.Haft);
        Assert.Equal(new WeaponDice(1, 10), reach.Die);
        Assert.Equal(Damage.DamageType.Piercing, reach.Type);
        Assert.Equal((2, 2), (reach.MinRange, reach.MaxRange));
        Assert.Equal(instance, reach.Instance);
        Ok(R, Scene(R, 2, Pike), H, F);

        Assert.Equal(AttackKind.Reach, SourceAt(R, s, AttackMode.Melee, 3, CommandError.OutOfRange)!.Kind);
        var far = Scene(R, 3, Pike);
        AssertRefused(R, far, Command(H, F), CommandError.OutOfRange);

        var club = SourceAt(R, s, AttackMode.Improvised, 1, CommandError.None)!;
        Assert.Equal(AttackKind.Improvised, club.Kind);
        Assert.True(club.Haft);
        Assert.Equal(AttackMode.Improvised, club.Input);
        Ok(R, s, H, F, AttackMode.Improvised);

        Assert.True(SourceAt(R, s, AttackMode.Improvised, 2, CommandError.OutOfRange)!.Haft);
        AssertRefused(R, Scene(R, 2, Pike), Command(H, F, AttackMode.Improvised), CommandError.OutOfRange);
    }

    // M1-16e-1 Task 7: as Scene, with the hero at Strength 1 (the pike family is heavy, so no Long Haft holder is Strained).
    private static GameState StrongScene(RulesContext rules, int distance, string main, params Unit[] extra)
    {
        var s = GameState.Create(Open, [Hero(1, 0, 0, str: 1), Foe(2, distance, 0), .. extra], 7);
        return InFight(Arm(rules, s, H, main), [H, F, .. extra.Select(u => u.Id)]);
    }

    [Fact]
    public void A_Long_Haft_pike_hafts_at_1_and_reaches_at_2_and_3()
    {
        // M1-16e-1 Task 7 (lead's call 17): Doorwarden's Pike reaches 3 through Weapons.Reach(rules, item); inside its
        // minReach the haft is unchanged.
        var s = StrongScene(R, 1, DoorwardensPike);
        var haft = SourceAt(R, s, AttackMode.Melee, 1, CommandError.None)!;
        Assert.Equal((AttackKind.Improvised, true, 1, 1), (haft.Kind, haft.Haft, haft.MinRange, haft.MaxRange));
        Ok(R, s, H, F);

        foreach (int distance in new[] { 2, 3 })
        {
            var reach = SourceAt(R, s, AttackMode.Melee, distance, CommandError.None)!;
            Assert.Equal((AttackKind.Reach, false, 2, 3), (reach.Kind, reach.Haft, reach.MinRange, reach.MaxRange));
            var at = StrongScene(R, distance, DoorwardensPike);
            Ok(R, at, H, F);
            Resolves(R, at, F);
        }

        Assert.Equal(AttackKind.Reach, SourceAt(R, s, AttackMode.Melee, 4, CommandError.OutOfRange)!.Kind);
        AssertRefused(R, StrongScene(R, 4, DoorwardensPike), Command(H, F), CommandError.OutOfRange);
    }

    [Fact]
    public void A_Long_Haft_spear_reaches_2()
    {
        // M1-16e-1 Task 7: Long Haft on a minReach 1 spear raises its reach to 2 (cap 2), never 3.
        var rules = LongHaftSpearRules();
        var s = StrongScene(rules, 1, LongHaftSpear);
        var melee = SourceAt(rules, s, AttackMode.Melee, 1, CommandError.None)!;
        Assert.Equal((AttackKind.Melee, 1, 2), (melee.Kind, melee.MinRange, melee.MaxRange));
        Assert.Equal(AttackKind.Reach, SourceAt(rules, s, AttackMode.Melee, 2, CommandError.None)!.Kind);
        var at2 = StrongScene(rules, 2, LongHaftSpear);
        Ok(rules, at2, H, F);
        Resolves(rules, at2, F);

        SourceAt(rules, s, AttackMode.Melee, 3, CommandError.OutOfRange);
        AssertRefused(rules, StrongScene(rules, 3, LongHaftSpear), Command(H, F), CommandError.OutOfRange);
    }

    [Fact]
    public void A_Long_Haft_pike_reaches_3_over_two_units()
    {
        // M1-16e-1 Task 7 (W 12; W 8 :1005-1007): a reach attack ignores the units between, here two heroes on the line.
        var s = StrongScene(R, 3, DoorwardensPike, Hero(3, 1, 0), Hero(4, 2, 0));
        Ok(R, s, H, F);
        Resolves(R, s, F);
        Assert.Equal(AttackKind.Reach, SourceAt(R, s, AttackMode.Melee, 3, CommandError.None)!.Kind);
    }

    [Fact]
    public void A_haftless_minReach_2_weapon_is_TooClose_at_1()
    {
        var rules = HaftlessPikeRules();

        Assert.Null(SourceAt(rules, Scene(rules, 1, Pike), AttackMode.Melee, 1, CommandError.TooClose));
        AssertRefused(rules, Scene(rules, 1, Pike), Command(H, F), CommandError.TooClose);
        Ok(rules, Scene(rules, 2, Pike), H, F);
        Resolves(rules, Scene(rules, 2, Pike), F);
    }

    [Theory]
    [InlineData(null, null, AttackMode.Melee)]
    [InlineData(null, null, AttackMode.Throw)]
    [InlineData(null, null, AttackMode.Improvised)]
    [InlineData(null, ItemFixtures.Shield, AttackMode.Melee)]
    [InlineData(null, ItemFixtures.Shield, AttackMode.Throw)]
    [InlineData(null, ItemFixtures.Shield, AttackMode.Improvised)]
    [InlineData("item.test.wand", null, AttackMode.Melee)]
    [InlineData("item.test.wand", null, AttackMode.Throw)]
    [InlineData("item.test.wand", null, AttackMode.Improvised)]
    [InlineData(Longbow, null, AttackMode.Throw)]
    [InlineData(Longsword, null, AttackMode.Throw)]
    // M1-17d-2: the bash needs a shield with a bash in the active set's off hand (lead's call 4). The (null, null) and
    // (wand, null) rows pass at HEAD (NoWeapon at Weapons.Held); the (Longsword, null) and (Dagger, Dagger) rows are
    // their controls (they threw at Source's switch before Bashed existed).
    [InlineData(null, null, AttackMode.Bash)]
    [InlineData("item.test.wand", null, AttackMode.Bash)]
    [InlineData(Longsword, null, AttackMode.Bash)]
    [InlineData(Dagger, Dagger, AttackMode.Bash)]
    public void NoWeapon_matrix(string? main, string? off, AttackMode mode)
    {
        var s = Scene(R, 1, main, off);

        AssertRefused(R, s, Command(H, F, mode), CommandError.NoWeapon);
        Assert.Null(SourceAt(R, s, mode, 1, CommandError.NoWeapon));
    }

    // M1-17d-2: the accepted bash row of the matrix's shield scene (Ok's default mode is Melee, which is NoWeapon here).
    [Fact]
    public void A_shield_alone_bashes()
    {
        var s = Scene(R, 1, null, ItemFixtures.Shield);

        Ok(R, s, H, F, AttackMode.Bash);
        Resolves(R, s, F, AttackMode.Bash);
        Assert.Equal(AttackKind.Bash, SourceAt(R, s, AttackMode.Bash, 1, CommandError.None)!.Kind);
    }

    [Fact]
    public void Unarmed_with_an_empty_hand_is_ok()
    {
        var s = Scene(R, 1, null);

        Ok(R, s, H, F, AttackMode.Unarmed);
        Resolves(R, s, F, AttackMode.Unarmed);
        var fist = SourceAt(R, s, AttackMode.Unarmed, 1, CommandError.None)!;
        Assert.Equal(AttackKind.Unarmed, fist.Kind);
        Assert.Equal(new WeaponDice(0, 0), fist.Die);
        Assert.Equal(Damage.DamageType.Bludgeoning, fist.Type);
        Assert.Null(fist.Item);
        Assert.Null(fist.Instance);
        Assert.Equal((1, 1), (fist.MinRange, fist.MaxRange));

        AssertRefused(R, Scene(R, 2, null), Command(H, F, AttackMode.Unarmed), CommandError.OutOfRange);
    }

    [Fact]
    public void A_longbow_reaches_its_range()
    {
        Ok(R, Scene(R, 14, Longbow), H, F);
        Resolves(R, Scene(R, 14, Longbow), F);
        var shot = SourceAt(R, Scene(R, 14, Longbow), AttackMode.Melee, 14, CommandError.None)!;
        Assert.Equal(AttackKind.Launcher, shot.Kind);
        Assert.Equal((1, 14), (shot.MinRange, shot.MaxRange));

        AssertRefused(R, Scene(R, 15, Longbow), Command(H, F), CommandError.OutOfRange);
    }

    [Fact]
    public void A_dagger_throws_to_its_thrown_range()
    {
        Ok(R, Scene(R, 5, Dagger), H, F, AttackMode.Throw);
        Resolves(R, Scene(R, 5, Dagger), F, AttackMode.Throw);
        var thrown = SourceAt(R, Scene(R, 5, Dagger), AttackMode.Throw, 5, CommandError.None)!;
        Assert.Equal(AttackKind.Throw, thrown.Kind);
        Assert.Equal(new WeaponDice(1, 4), thrown.Die);
        Assert.Equal((1, 5), (thrown.MinRange, thrown.MaxRange));

        AssertRefused(R, Scene(R, 6, Dagger), Command(H, F, AttackMode.Throw), CommandError.OutOfRange);
        Assert.Equal(AttackKind.Throw, SourceAt(R, Scene(R, 6, Dagger), AttackMode.Throw, 6, CommandError.OutOfRange)!.Kind);
    }

    // M1-16e-1 Task 8 (lead's call 18): a common longbow notable holding Far-flight, which no M1 record is.
    private const string FarLongbow = "item.weapon.test_far_longbow";
    private const string MagpiesKnife = "item.weapon.magpies_knife";

    private static readonly RulesContext FarFlightRules = RulesWith(
        [], ItemFixtures.RepositoryWith(PropertyFixtures.Notable(FarLongbow, Longbow, "common", "prop.far_flight")));

    // 24 columns: room for a launcher raised to 20 and the square past it.
    private static readonly GridMap Wide = GridMap.Parse(
        "........................",
        "........................",
        "........................");

    // As Scene, with the hero at `level` on `map`, in a fight with the hero's turn. Every weapon here is light or under the
    // longbow class (threshold 0), so a Strength 0 hero is not Strained.
    private static GameState Scene(RulesContext rules, int distance, string? main, int level, GridMap map)
    {
        var s = GameState.Create(map, [Hero(1, 0, 0, level: level), Foe(2, distance, 0)], 7);
        return InFight(Arm(rules, s, H, main), [H, F]);
    }

    // The attack with `main` in `mode` at `level` reaches exactly `range`: accepted and resolved at it, OutOfRange past it.
    private static void ReachesExactly(RulesContext rules, string main, AttackMode mode, int level, int range)
    {
        var at = Scene(rules, range, main, level, Wide);
        Assert.False(Weapons.IsStrained(rules, at, H, rules.FindItem(main)!));
        Ok(rules, at, H, F, mode);
        Resolves(rules, at, F, mode);
        var source = SourceAt(rules, at, mode, range, CommandError.None)!;
        Assert.Equal((1, range), (source.MinRange, source.MaxRange));

        var past = Scene(rules, range + 1, main, level, Wide);
        SourceAt(rules, past, mode, range + 1, CommandError.OutOfRange);
        AssertRefused(rules, past, Command(H, F, mode), CommandError.OutOfRange);
    }

    [Fact]
    public void Far_flight_adds_4_to_a_launcher_at_b1() => ReachesExactly(FarFlightRules, FarLongbow, AttackMode.Melee, 1, 18);

    [Fact]
    public void Far_flight_adds_8_at_b3_and_caps_at_20() => ReachesExactly(FarFlightRules, FarLongbow, AttackMode.Melee, 9, 20);

    [Fact]
    public void Far_flight_thrown_adds_3_at_b1() => ReachesExactly(R, MagpiesKnife, AttackMode.Throw, 1, 8);

    [Theory]
    [InlineData(4, 8)]
    [InlineData(5, 9)]
    [InlineData(8, 9)]
    [InlineData(9, 10)]
    public void Far_flight_follows_the_wielders_band(int level, int range) =>
        ReachesExactly(R, MagpiesKnife, AttackMode.Throw, level, range);

    [Fact]
    public void Far_flight_leaves_the_melee_reach_alone()
    {
        // pin: passes at HEAD (Far-flight raises only range and thrown range); positive control
        // Far_flight_thrown_adds_3_at_b1.
        var melee = SourceAt(R, Scene(R, 1, MagpiesKnife), AttackMode.Melee, 1, CommandError.None)!;
        Assert.Equal((AttackKind.Melee, 1, 1), (melee.Kind, melee.MinRange, melee.MaxRange));
        SourceAt(R, Scene(R, 2, MagpiesKnife), AttackMode.Melee, 2, CommandError.OutOfRange);
        AssertRefused(R, Scene(R, 2, MagpiesKnife), Command(H, F), CommandError.OutOfRange);
    }

    // Each case breaks two rules at once and expects the first; the control fixes the first rule and expects the second,
    // so both rules are broken in the case.
    [Theory]
    [InlineData("no weapon, no target unit")]
    [InlineData("haftless pike behind a wall")]
    [InlineData("thrown out of range, out of combat")]
    public void The_refusal_order(string name)
    {
        switch (name)
        {
            case "no weapon, no target unit":
            {
                var ghost = new UseAbilityCommand(H, Attack, new UnitsTarget([new UnitId(99)]));
                AssertRefused(R, Scene(R, 1, null), ghost, CommandError.NoWeapon);
                AssertRefused(R, Scene(R, 1, Dagger), ghost, CommandError.InvalidTarget);
                break;
            }

            case "haftless pike behind a wall":
            {
                // The foe is diagonal at distance 1, the crack between the two walls blocking sight.
                var walled = GridMap.Parse(".#.", "#..", "...");
                GameState Walled(RulesContext rules) =>
                    InFight(Arm(rules, GameState.Create(walled, [Hero(1, 0, 0), Foe(2, 1, 1)], 7), H, Pike), H, F);

                var haftless = HaftlessPikeRules();
                AssertRefused(haftless, Walled(haftless), Command(H, F), CommandError.TooClose);
                AssertRefused(R, Walled(R), Command(H, F), CommandError.NoLineOfSight);
                break;
            }

            case "thrown out of range, out of combat":
            {
                // An ally target opens no fight, so the use is not an opener.
                var far = Scene(R, 1, Dagger, calm: true, extra: Hero(3, 6, 0));
                AssertRefused(R, far, Command(H, A, AttackMode.Throw), CommandError.OutOfRange);
                var near = Scene(R, 1, Dagger, calm: true, extra: Hero(3, 5, 0));
                AssertRefused(R, near, Command(H, A, AttackMode.Throw), CommandError.NotInCombat);
                break;
            }

            default:
                throw new ArgumentOutOfRangeException(nameof(name));
        }
    }

    [Fact]
    public void The_bar_never_greys_act_attack_for_a_weaponless_hero()
    {
        Assert.Equal(CommandError.None, AbilityUse.CheckUsable(R, Scene(R, 1, null), H, Attack));
        Assert.Equal(CommandError.None, AbilityUse.CheckUsable(R, Scene(R, 1, null, calm: true), H, Attack));
    }

    [Fact]
    public void Attack_on_an_ally_is_legal_in_combat_and_NotInCombat_outside()
    {
        Ok(R, Scene(R, 3, Dagger, extra: Hero(3, 1, 0)), H, A);
        Resolves(R, Scene(R, 3, Dagger, extra: Hero(3, 1, 0)), A);
        AssertRefused(R, Scene(R, 3, Dagger, calm: true, extra: Hero(3, 1, 0)), Command(H, A), CommandError.NotInCombat);
    }
}
