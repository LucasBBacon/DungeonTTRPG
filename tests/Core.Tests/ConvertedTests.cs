using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-16e-1 Task 9 (lead's calls 11 and 19; W 18.2 Converted): a <c>typeChange</c> property of mode <c>whole</c> changes
/// the weapon's own damage type, through <see cref="Weapons.DamageTypeOf"/> at the weapon sources. The Exploit part and
/// the verb parts follow the weapon part; an improvised blow or a haft strike stays bludgeoning (W 13). The hero (1) at
/// (0,1); the tough foe (2) at (1,1), or at (3,1) for the longbow. In a fight on the hero's turn.
/// </summary>
public class ConvertedTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);

    private const string Skullsplitter = "item.weapon.skullsplitter";
    private const string Longsword = "item.weapon.longsword";
    private const string SlashingLongbow = "item.weapon.test_slashing_longbow";

    private static readonly RulesContext R = RulesWith([]);

    // A common longbow notable holding Converted (slashing): a launcher, so its first unmoved attack aims (Exploit).
    private static readonly RulesContext SlashingLongbowRules = RulesWith(
        [], ItemFixtures.RepositoryWith(PropertyFixtures.Notable(SlashingLongbow, "item.weapon.longbow", "common", "prop.converted_slashing")));

    private static readonly GridMap Open = GridMap.Parse(
        "..........",
        "..........",
        "..........");

    // The hero armed with `weapon`, the foe at distance `distance`; in a fight in id order.
    private static GameState Scene(RulesContext rules, ulong seed, string weapon, int distance = 1, int dex = 0)
    {
        var s = GameState.Create(Open, [Hero(1, 0, 1, dex: dex), ToughFoe(2, distance, 1)], seed);
        s = Arm(rules, s, H, weapon);
        Assert.False(Weapons.IsStrained(rules, s, H, rules.FindItem(weapon)!));
        return InFight(s, H, F);
    }

    // The first seeded plain hit of `mode` with `weapon`, and that step.
    private static StepResult Hit(RulesContext rules, string weapon, AttackMode? mode = null, int distance = 1, int dex = 0)
    {
        GameState Make(ulong seed) => Scene(rules, seed, weapon, distance, dex);
        StepResult Act(GameState s) => Use(rules, s, H, F, mode);
        var r = Act(Make(SeedWhere(Make, Act, PlainHit)));
        Assert.True(PlainHit(r));
        return r;
    }

    private static DamageType[] PartTypes(StepResult r) =>
        [.. Assert.Single(r.Events.OfType<DamageRolled>()).Roll.Parts.Select(p => p.Part.Type)];

    private static AttackSource SourceOf(RulesContext rules, string weapon, AttackMode mode)
    {
        var s = Scene(rules, 1, weapon);
        var (error, source) = WeaponAttack.Source(rules, s, H, rules.Ability(Attack), mode, 1);
        Assert.Equal(CommandError.None, error);
        return source!;
    }

    [Fact]
    public void Skullsplitter_deals_bludgeoning()
    {
        // Its base, the longsword, is slashing.
        Assert.Equal(DamageType.Slashing, R.FindItem(Longsword)!.Weapon!.DamageType);
        Assert.Equal(DamageType.Bludgeoning, Weapons.DamageTypeOf(R, R.FindItem(Skullsplitter)!));
        Assert.Equal(DamageType.Bludgeoning, SourceOf(R, Skullsplitter, AttackMode.Melee).Type);

        var types = PartTypes(Hit(R, Skullsplitter));
        Assert.NotEmpty(types);
        Assert.All(types, t => Assert.Equal(DamageType.Bludgeoning, t));
    }

    [Fact]
    public void Converted_changes_the_Exploit_part_too()
    {
        Assert.Equal(DamageType.Piercing, R.FindItem("item.weapon.longbow")!.Weapon!.DamageType);
        var r = Hit(SlashingLongbowRules, SlashingLongbow, distance: 3, dex: 3);

        // The first unmoved attack aims, so the hit has an Exploit part: the weapon part and the Exploit part.
        Assert.Single(r.Events.OfType<ExploitApplied>());
        var types = PartTypes(r);
        Assert.Equal([DamageType.Slashing, DamageType.Slashing], types);
    }

    // pin: passes at HEAD; its positive control is Skullsplitter_deals_bludgeoning.
    [Fact]
    public void An_improvised_blow_with_Skullsplitter_stays_bludgeoning()
    {
        var source = SourceOf(R, Skullsplitter, AttackMode.Improvised);
        Assert.Equal((AttackKind.Improvised, DamageType.Bludgeoning), (source.Kind, source.Type));

        var types = PartTypes(Hit(R, Skullsplitter, AttackMode.Improvised));
        Assert.NotEmpty(types);
        Assert.All(types, t => Assert.Equal(DamageType.Bludgeoning, t));
    }

    // pin: passes at HEAD.
    [Fact]
    public void A_plain_longsword_stays_slashing()
    {
        Assert.Equal(DamageType.Slashing, Weapons.DamageTypeOf(R, R.FindItem(Longsword)!));
        Assert.Equal(DamageType.Slashing, SourceOf(R, Longsword, AttackMode.Melee).Type);

        var types = PartTypes(Hit(R, Longsword));
        Assert.NotEmpty(types);
        Assert.All(types, t => Assert.Equal(DamageType.Slashing, t));
    }
}
