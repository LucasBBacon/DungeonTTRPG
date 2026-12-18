using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>M1-17d-2 (AR 10.2, AR 10.5, AR 14.5): the shield bash.</summary>
public class ShieldBashTests
{
    private static readonly UnitId H = new(1);

    private const string Wicket = "item.shield.wicket_shield";
    private const string Hailstruck = "item.shield.hailstruck_shield";
    private const string Longsword = "item.weapon.longsword";

    // NaturalBite so a monster row's profile names a weaponAttack ability of R; RulesContext.WithMonsterProfiles throws
    // otherwise (RulesContext.cs:373-378).
    private static readonly RulesContext R = RulesWith([AbilityFixtures.Opportunity(), NaturalBite]);

    private static readonly GridMap Open = GridMap.Parse(
        ".......",
        ".......",
        ".......");

    // H (1) at (0,0), armed as given, in a fight with the exposed foe F (2) at (1,0): H holds the turn.
    private static GameState Scene(RulesContext rules, string? main, string? off, WeaponSetId set = WeaponSetId.A)
    {
        var s = GameState.Create(Open, [Hero(1, 0, 0), ToughFoe(2, 1, 0)], 1);
        s = Arm(rules, s, H, main, off, set);
        s = Give(s, new UnitId(2), AbilityFixtures.Exposed);
        return InFight(s, H, new UnitId(2));
    }

    [Theory]
    [InlineData("item.weapon.skullsplitter", DamageType.Slashing, DamageType.Bludgeoning)]
    [InlineData(ItemFixtures.Shield, DamageType.Bludgeoning, DamageType.Bludgeoning)]
    [InlineData(Hailstruck, DamageType.Bludgeoning, DamageType.Piercing)]
    [InlineData(Wicket, DamageType.Bludgeoning, DamageType.Bludgeoning)]
    public void TypeOf_reads_the_whole_type_change(string item, DamageType baseType, DamageType expected) =>
        Assert.Equal(expected, Properties.TypeOf(R, R.FindItem(item)!, baseType));

    [Theory]
    [InlineData(null, ItemFixtures.Shield, WeaponSetId.A, ItemFixtures.Shield)]
    [InlineData(Longsword, ItemFixtures.Shield, WeaponSetId.A, ItemFixtures.Shield)]
    [InlineData(null, Wicket, WeaponSetId.A, Wicket)]
    [InlineData(null, null, WeaponSetId.A, null)]
    [InlineData(Longsword, "item.weapon.dagger", WeaponSetId.A, null)]
    [InlineData(null, ItemFixtures.Shield, WeaponSetId.B, null)]
    public void BashShield_is_the_active_off_hand_shield(string? main, string? off, WeaponSetId set, string? expected)
    {
        var s = Scene(R, main, off, set);
        Assert.Equal(expected, Armour.BashShield(R, s, H)?.Id);
    }

    [Fact]
    public void BashShield_is_null_for_a_seam_unit()
    {
        var s = Scene(R, null, ItemFixtures.Shield);
        var shield = R.FindItem(ItemFixtures.Shield)!;

        // Positive control: the same state under R bashes with the inventory shield.
        Assert.Equal(shield.Id, Armour.BashShield(R, s, H)?.Id);

        var seam = R.WithMonsterArmour([new MonsterArmour(H, null, null, shield)]);
        Assert.Null(Armour.BashShield(seam, s, H));

        // A seam-only unit (no inventory shield): ActiveShieldOf returns the seam shield, which is why BashShield excludes it.
        var bare = Scene(R, null, null);
        Assert.Null(Armour.BashShield(seam, bare, H));
        Assert.Equal(shield.Id, Armour.ActiveShieldOf(seam, bare, bare.Units.Single(u => u.Id == H))?.Id);
    }
}
