using Dungeon.Core.Items;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// W-17 and the band value, <see cref="MonsterWeapons"/> (M1-16a Task 9, plan call 8): the one-die rule on the real
/// weapons, the minion step down, the W 15.1 worked checks, the second-target, Graze and self-advantage terms, rule 6's
/// flat check and band membership with the level 0 waiver. The band bounds are fixtures (ENM 6.2 has no tuning in Core;
/// M1-22 supplies the table).
/// </summary>
public class MonsterWeaponTests
{
    private const int Hit = 650;

    private static readonly WeaponsTuning Tuning = WeaponsTuning.Default;

    private static WeaponDefinition Weapon(string family) =>
        Catalogue.Rules.FindItem("item.weapon." + family)?.Weapon
        ?? throw new ArgumentException($"No weapon for {family}.", nameof(family));

    private static long Ev(
        int level,
        int sides,
        int flat,
        string? verb = null,
        bool dex = false,
        bool launcher = false,
        bool self = false,
        int strength = 0,
        int hit = Hit,
        WeaponsTuning? tuning = null) =>
        MonsterWeapons.BandEvPermille(
            tuning ?? Tuning, level, sides, flat, verb, dexterityRolled: dex, launcher: launcher, selfAdvantage: self, strength, hit);

    [Fact]
    public void Precision_off_leaves_every_band_value_unchanged() =>
        Assert.Equal(5125, Ev(1, 4, 2, Weapon("sling").Verb, dex: true, launcher: true));

    [Fact]
    public void Precision_on_adds_a_flat_per_band()
    {
        var on = WeaponsTuning.Default with { PrecisionEnabled = true };
        string sling = Weapon("sling").Verb;

        Assert.Equal(6125, Ev(1, 4, 2, sling, dex: true, launcher: true, tuning: on));

        // Level 5: die 2500, Exploit 2 x 625, Precision 2000.
        Assert.Equal(5750, Ev(5, 4, 0, sling, dex: true, launcher: true, tuning: on));

        // Strength-rolled launcher, or a Dexterity non-launcher: no Precision term.
        Assert.Equal(Ev(1, 4, 2, sling, launcher: true), Ev(1, 4, 2, sling, launcher: true, tuning: on));
        Assert.Equal(Ev(1, 4, 2, sling, dex: true), Ev(1, 4, 2, sling, dex: true, tuning: on));
    }

    [Theory]
    [InlineData("pike", 1, false, 4)]
    [InlineData("warhammer", 4, false, 8)]
    [InlineData("greataxe", 10, false, 12)]
    [InlineData("greatsword", 10, false, 6)] // one die, the largest of 2d6
    [InlineData("longsword", 7, false, 8)] // with a shield (W 17.1)
    [InlineData("longsword", 7, true, 10)] // two-handed (W 17.1)
    [InlineData("longsword", 4, true, 8)] // two-handed, row-capped
    [InlineData("dagger", 12, false, 4)]
    [InlineData("sling", 0, false, 4)]
    public void One_die_is_the_smaller_of_weapon_and_row(string family, int level, bool offHandEmpty, int expected) =>
        Assert.Equal(expected, MonsterWeapons.Die(Tuning, Weapon(family), level, minion: false, offHandEmpty));

    [Theory]
    [InlineData("longsword", 2, 4)] // W:1365-1368
    [InlineData("dagger", 0, 4)]
    [InlineData("greataxe", 4, 6)]
    [InlineData("spear", 1, 4)]
    public void Minions_roll_one_size_smaller_with_a_d4_floor(string family, int level, int expected) =>
        Assert.Equal(expected, MonsterWeapons.Die(Tuning, Weapon(family), level, minion: true, offHandEmpty: false));

    [Theory]
    [InlineData(12, 10)]
    [InlineData(10, 8)]
    [InlineData(8, 6)]
    [InlineData(6, 4)]
    [InlineData(4, 4)]
    public void The_smaller_die_steps_down_to_a_d4_floor(int sides, int expected) =>
        Assert.Equal(expected, MonsterWeapons.SmallerDie(sides));

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(20)]
    public void The_smaller_die_refuses_a_non_weapon_die(int sides) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => MonsterWeapons.SmallerDie(sides));

    [Theory]
    [InlineData(0, true, 4)]
    [InlineData(1, true, 4)]
    [InlineData(2, true, 4)]
    [InlineData(5, true, 6)]
    [InlineData(8, true, 8)]
    [InlineData(11, true, 10)]
    [InlineData(0, false, 4)]
    [InlineData(5, false, 8)]
    [InlineData(10, false, 12)]
    public void Natural_attacks_take_the_row_die_stepped_down_for_minions(int level, bool minion, int expected) =>
        Assert.Equal(expected, MonsterWeapons.NaturalDie(Tuning, level, minion));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_negative_level_throws_from_NaturalDie(bool minion) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => MonsterWeapons.NaturalDie(Tuning, -1, minion));

    [Fact]
    public void Band_EV_matches_the_W_15_1_worked_checks()
    {
        // W:1341-1364.
        Assert.Equal(4500, Ev(1, 4, 2, Weapon("pike").Verb));
        Assert.Equal(5125, Ev(1, 4, 2, Weapon("sling").Verb, dex: true));
        Assert.Equal(4125, Ev(0, 4, 1, Weapon("sling").Verb, dex: true));

        // The light crossbow carries Skewer (second target 300 permille × 2.5 = 750), so it needs one less flat than the
        // sling: level 1 flat 2 is 5875, above the 5690 ceiling, and flat 1 is 4875, in band (4200-5690); level 0 flat 1
        // is 4875, above the 4430 ceiling, and flat 0 is 3875, in band (3270-4430). W 15.1, amended by M1-16a.
        string crossbow = Weapon("light_crossbow").Verb;
        Assert.Equal("verb.skewer", crossbow);
        Assert.Equal(5875, Ev(1, 4, 2, crossbow, dex: true));
        Assert.Equal(4875, Ev(1, 4, 1, crossbow, dex: true));
        Assert.Equal(4875, Ev(0, 4, 1, crossbow, dex: true));
        Assert.Equal(3875, Ev(0, 4, 0, crossbow, dex: true));
        Assert.False(MonsterWeapons.InBand(5875, 4200, 5690, 1, minion: false, 4, 2));
        Assert.True(MonsterWeapons.InBand(4875, 4200, 5690, 1, minion: false, 4, 1));
        Assert.False(MonsterWeapons.InBand(4875, 3270, 4430, 0, minion: false, 4, 1));
        Assert.True(MonsterWeapons.InBand(3875, 3270, 4430, 0, minion: false, 4, 0));
        Assert.Equal(2500, Ev(1, 4, 0, Weapon("dagger").Verb));
        Assert.Equal(3125, Ev(1, 4, 0, Weapon("dagger").Verb, dex: true));
    }

    [Fact]
    public void Band_EV_prices_second_targets_Graze_and_self_advantage()
    {
        Assert.Equal(3250, Ev(1, 4, 0, "verb.skewer"));
        Assert.Equal(4900, Ev(3, 6, 0, "verb.cleave"));

        // 3500 + 1000 + FloorDiv(3 × 350 × 1000, 650) = 1615.
        Assert.Equal(6115, Ev(3, 6, 1, "verb.graze", strength: 3, hit: 650));
        Assert.Equal(4500, Ev(3, 6, 1, "verb.graze", strength: 0));
        Assert.Equal(4500 + 875, Ev(3, 6, 1, "verb.graze", dex: true, strength: 3)); // Exploit only, no Graze

        Assert.Equal(5000, Ev(1, 4, 0, dex: true, self: true));

        Assert.Equal(2500 + (2 * 625), Ev(5, 4, 0, dex: true));
        Assert.Equal(2500 + (3 * 625), Ev(9, 4, 0, dex: true));

        Assert.Throws<ArgumentOutOfRangeException>(() => Ev(1, 4, 0, hit: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Ev(1, 4, 0, hit: 1001));
    }

    [Fact]
    public void A_negative_flat_fails_rule_6()
    {
        Assert.False(MonsterWeapons.FlatOk(-1));
        Assert.True(MonsterWeapons.FlatOk(0));
    }

    [Fact]
    public void Band_membership_and_the_level_0_waiver()
    {
        // L0 minion band 1487-2013 (W 15.1: target ±15%).
        Assert.True(MonsterWeapons.InBand(Ev(0, 4, 0), 1487, 2013, 0, minion: true, 4, 0)); // the waiver
        Assert.False(MonsterWeapons.InBand(Ev(0, 4, 0, dex: true), 1487, 2013, 0, minion: true, 4, 0)); // Exploit: no waiver
        Assert.False(MonsterWeapons.InBand(Ev(0, 4, 1), 1487, 2013, 0, minion: true, 4, 1));

        // L1 minion band 1912-2588.
        Assert.True(MonsterWeapons.InBand(Ev(1, 4, 0), 1912, 2588, 1, minion: true, 4, 0));
        Assert.False(MonsterWeapons.InBand(Ev(1, 4, 0, dex: true), 1912, 2588, 1, minion: true, 4, 0));

        // L1 soldier band 3442-4658.
        Assert.True(MonsterWeapons.InBand(Ev(1, 4, 2, Weapon("pike").Verb), 3442, 4658, 1, minion: false, 4, 2));
    }

    [Fact]
    public void A_level_0_Strength_spear_minion_at_d4_flat_0_is_not_waived_pending_owner_question_h()
    {
        // The waiver covers only the bare die (plan call 8): a level 0 minion's Skewer second target makes its d4 flat 0
        // worth 3250, outside its band, and nothing waives it. README owner question (h) asks whether the waiver covers
        // verb terms (Cleave or Skewer second target, Graze); M1-22 consumes the answer, and this pin moves with it.
        string spear = Weapon("spear").Verb;
        int die = MonsterWeapons.Die(Tuning, Weapon("spear"), 0, minion: true, offHandEmpty: false);
        Assert.Equal(4, die);
        long ev = Ev(0, die, 0, spear);
        Assert.Equal(3250, ev);
        Assert.False(MonsterWeapons.InBand(ev, 1487, 2013, 0, minion: true, die, 0));
    }
}
