using System.Collections.Immutable;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Dungeon.Sim.Tools;
using Xunit;
using static Dungeon.Core.Tests.ContestKit;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// The weapon queries, <see cref="Weapons"/> (M1-16a Task 8, plan call 7): the attack abilities, versatile and thrown
/// dice, reach, the Strained warning, the improvised and unarmed profiles, the active-set holder and the minion-inert
/// verbs. The rules are the repository content (the real weapons) plus the fixture items (the shield) and two Strength
/// effect records, as in <see cref="CapacityTests"/>.
/// </summary>
public class WeaponQueryTests
{
    private const string ConditionStrength = "cond.test.strength.plus2";
    private const string GearStrength = "gear.test.strength.plus1";

    private static readonly UnitId Hero = Fixtures.Hero;
    private static readonly UnitId Enemy = new(3);

    private static readonly RulesContext Rules = ItemFixtures.Rules(
        Def(ConditionStrength, "condition", Add("strength", 2)),
        Def(GearStrength, "gear", Add("strength", 1)));

    private static string Item(string family) => "item.weapon." + family;

    private static ItemDefinition Record(string family) =>
        Rules.FindItem(Item(family)) ?? throw new ArgumentException($"No item for {family}.", nameof(family));

    // The hero (1, Strength as given, the effects on it), a party ally (2) and an enemy with no items (3); out of combat.
    private static GameState Calm(int strength = 0, params string[] effects)
    {
        var s = GameState.Create(
            GridMap.Parse("....."),
            [
                new Unit(Hero, new GridPos(0, 0), Faction.Party, [], Block(Zero.With(Ability.Strength, strength)), Fixtures.FullHp),
                Fixtures.U(2, 1, 0),
                new Unit(Enemy, new GridPos(4, 0), Faction.Enemy, [], Fixtures.EnemyStats, 12),
            ],
            7,
            hero: Hero);
        foreach (var effect in effects)
        {
            s = Effects.Apply(s, effect, Hero, new EffectSource(Hero));
        }

        return s;
    }

    private static WeaponSetSlot SetA(Hand hand) => new(Hero, WeaponSetId.A, hand);

    private static GameState Holding(string? main, string? off = null)
    {
        var items = new List<(string, ItemLocation, int)>();
        if (main is not null)
        {
            items.Add((main, SetA(Hand.Main), 1));
        }

        if (off is not null)
        {
            items.Add((off, SetA(Hand.Off), 1));
        }

        return ItemFixtures.Seed(Rules, Calm(), [.. items]).State;
    }

    private static string[] Show(ImmutableArray<WeaponDice>? dice) =>
        dice is { } d ? [.. d.Select(x => x.ToString())] : [];

    [Theory]
    [InlineData("dagger", new[] { Ability.Strength, Ability.Dexterity })]
    [InlineData("rapier", new[] { Ability.Strength, Ability.Dexterity })]
    [InlineData("handaxe", new[] { Ability.Strength, Ability.Dexterity })]
    [InlineData("longsword", new[] { Ability.Strength })]
    [InlineData("greatsword", new[] { Ability.Strength })]
    [InlineData("spear", new[] { Ability.Strength })]
    [InlineData("pike", new[] { Ability.Strength })]
    [InlineData("mace", new[] { Ability.Strength })]
    [InlineData("longbow", new[] { Ability.Dexterity })]
    [InlineData("light_crossbow", new[] { Ability.Dexterity })]
    [InlineData("sling", new[] { Ability.Dexterity })]
    public void Attack_abilities_follow_W_20_1(string family, Ability[] abilities) =>
        Assert.Equal(abilities, Weapons.AttackAbilities(Record(family), AttackMode.Melee).ToArray());

    private static readonly Ability[] Str = [Ability.Strength];
    private static readonly Ability[] StrDex = [Ability.Strength, Ability.Dexterity];
    private static readonly Ability[] Dex = [Ability.Dexterity];

    private static ItemDefinition ThrownRapier()
    {
        var r = Record("rapier");
        return r with { Weapon = r.Weapon! with { ThrownRange = 5 } };
    }

    public static TheoryData<string, AttackMode, Ability[]> ModeRows => new()
    {
        { "sling", AttackMode.Melee, Dex },
        { "dagger", AttackMode.Melee, StrDex },
        { "rapier", AttackMode.Melee, StrDex },
        { "longsword", AttackMode.Melee, Str },
        { "dagger", AttackMode.Throw, StrDex },
        { "spear", AttackMode.Throw, Str },
        { "thrown_rapier", AttackMode.Throw, Str },
        { "thrown_rapier", AttackMode.Melee, StrDex },
        { "longsword", AttackMode.Improvised, Str },
        { "", AttackMode.Unarmed, Str },
        { "longsword", AttackMode.Unarmed, Str },
        // M1-17d-2 (AR 10.2): the shield bash is Strength and ignores the held weapon, as the unarmed pair does.
        { "", AttackMode.Bash, Str },
        { "longsword", AttackMode.Bash, Str },
    };

    [Theory]
    [MemberData(nameof(ModeRows))]
    public void Attack_abilities_by_mode(string family, AttackMode mode, Ability[] abilities)
    {
        ItemDefinition? weapon = family switch
        {
            "" => null,
            "thrown_rapier" => ThrownRapier(),
            _ => Record(family),
        };
        Assert.Equal(abilities, Weapons.AttackAbilities(weapon, mode).ToArray());
    }

    [Fact]
    public void AttackAbilities_throws_for_a_throw_with_no_thrown_range() =>
        Assert.Throws<ArgumentException>(() => Weapons.AttackAbilities(Record("longsword"), AttackMode.Throw));

    [Theory]
    [InlineData(AttackMode.Melee)]
    [InlineData(AttackMode.Throw)]
    [InlineData(AttackMode.Improvised)]
    public void AttackAbilities_throws_for_a_melee_throw_or_improvised_with_no_weapon(AttackMode mode) =>
        Assert.Throws<ArgumentException>(() => Weapons.AttackAbilities(null, mode));

    [Theory]
    [InlineData(AttackMode.Melee)]
    [InlineData(AttackMode.Improvised)]
    public void AttackAbilities_throws_for_a_non_weapon(AttackMode mode) =>
        Assert.Throws<ArgumentException>(() =>
            Weapons.AttackAbilities(Rules.FindItem(ItemFixtures.Shield), mode));

    [Theory]
    [InlineData("longsword", null, new[] { "1d10" })]
    [InlineData("longsword", ItemFixtures.Shield, new[] { "1d8" })]
    [InlineData("warhammer", null, new[] { "1d10" })]
    [InlineData("spear", null, new[] { "1d8" })]
    [InlineData("greatsword", null, new[] { "2d6" })]
    [InlineData("dagger", "item.weapon.handaxe", new[] { "1d4" })]
    public void Versatile_is_derived_from_the_off_hand(string main, string? off, string[] dice) =>
        Assert.Equal(dice, Show(Weapons.DamageDice(Rules, Holding(Item(main), off), Hero, Hand.Main)));

    [Fact]
    public void An_off_hand_weapon_is_never_versatile_and_an_empty_main_gives_null()
    {
        var s = Holding(Item("dagger"), Item("handaxe"));
        Assert.Equal(["1d6"], Show(Weapons.DamageDice(Rules, s, Hero, Hand.Off)));
        Assert.Null(Weapons.DamageDice(Rules, Holding(null, ItemFixtures.Shield), Hero, Hand.Main));
        Assert.Null(Weapons.DamageDice(Rules, Holding(null), Hero, Hand.Main));
    }

    [Theory]
    [InlineData("dagger", new[] { "1d4" })]
    [InlineData("handaxe", new[] { "1d6" })]
    [InlineData("spear", new[] { "1d6" })]
    [InlineData("longsword", null)]
    [InlineData("longbow", null)]
    public void Thrown_dice_are_the_one_handed_dice(string family, string[]? dice)
    {
        var thrown = Weapons.ThrownDice(Record(family));
        if (dice is null)
        {
            Assert.Null(thrown);
        }
        else
        {
            Assert.Equal(dice, Show(thrown));
        }
    }

    [Fact]
    public void Reach_and_minimum_reach()
    {
        // M1-16e-1: base reach (lead's call 17: the one-argument form reads the weapon block alone).
        Assert.Equal((2, 2), Weapons.BaseReach(Record("pike")));
        Assert.Equal((1, 1), Weapons.BaseReach(Record("longsword")));
        Assert.Null(Weapons.BaseReach(Record("longbow")));
    }

    [Fact]
    public void Long_Haft_raises_the_effective_reach()
    {
        // M1-16e-1 Task 7 (lead's call 17): Doorwarden's Pike (Long Haft on a minReach 2 pike) reaches 3; Forager's Spear
        // has no Long Haft; a Long Haft spear (minReach 1) reaches 2. The mundane rows pin: passes at HEAD.
        Assert.Equal((2, 3), Weapons.Reach(Rules, Record("doorwardens_pike")));
        Assert.Equal((2, 2), Weapons.BaseReach(Record("doorwardens_pike")));
        Assert.Equal((1, 1), Weapons.Reach(Rules, Record("foragers_spear")));
        Assert.Equal((2, 2), Weapons.Reach(Rules, Record("pike")));
        Assert.Null(Weapons.Reach(Rules, Record("longbow")));

        var spearRules = WeaponFixtures.LongHaftSpearRules();
        Assert.Equal((1, 2), Weapons.Reach(spearRules, spearRules.FindItem(WeaponFixtures.LongHaftSpear)!));
    }

    [Theory]
    [InlineData("strength_0", 0, null, true)]
    [InlineData("strength_0_with_a_plus_2_condition", 0, ConditionStrength, true)]
    [InlineData("strength_1", 1, null, false)]

    // Gear counts (open questions ruling 1, W 10.1 read literally, as pack capacity counts it).
    [InlineData("strength_0_with_plus_1_gear", 0, GearStrength, false)]
    public void Strained_reads_Strength_excluding_conditions(string name, int strength, string? effect, bool strained)
    {
        _ = name;
        var s = Calm(strength, effect is null ? [] : [effect]);
        int lift = effect switch { ConditionStrength => 2, GearStrength => 1, _ => 0 };
        Assert.Equal(strength + lift, Effects.Number(Rules, s, Hero, StatIds.Number(Ability.Strength)));
        Assert.Equal(strained, Weapons.IsStrained(Rules, s, Hero, Record("greatsword")));
    }

    [Theory]
    [InlineData("greatsword", 1, false)]
    [InlineData("greatsword", 0, true)]
    [InlineData("longbow", 0, false)]
    [InlineData("longbow", -1, true)]
    [InlineData("longsword", -3, false)]
    public void Strength_thresholds_by_class(string family, int strength, bool strained) =>
        Assert.Equal(strained, Weapons.IsStrained(Rules, Calm(strength), Hero, Record(family)));

    [Fact]
    public void Thresholds_come_from_the_tuning_by_the_family_class()
    {
        Assert.Equal(1, Weapons.Threshold(Rules, Record("greatsword")));
        Assert.Equal(0, Weapons.Threshold(Rules, Record("longbow")));
        Assert.Null(Weapons.Threshold(Rules, Record("longsword")));
    }

    [Fact]
    public void The_Strained_warning_is_StrengthThreshold_and_never_a_CommandError()
    {
        Assert.Equal("StrengthThreshold", Weapons.StrainedReason);
        Assert.Equal(Weapons.StrainedReason, Weapons.StrengthWarning(Rules, Calm(0), Hero, Record("greatsword")));
        Assert.Null(Weapons.StrengthWarning(Rules, Calm(1), Hero, Record("greatsword")));
        Assert.False(Enum.IsDefined(typeof(CommandError), "StrengthThreshold"));

        string path = Path.Combine(RepoRoot.Find(), "content", "naming", "greyed_reasons.json");
        using var rows = System.Text.Json.JsonDocument.Parse(File.ReadAllText(path));
        Assert.Single(
            rows.RootElement.GetProperty("reasons").EnumerateArray(),
            r => r.GetProperty("id").GetString() == Weapons.StrainedReason);
    }

    [Theory]
    [InlineData("greatsword", new[] { "2d4" }, false)]
    [InlineData("pike", new[] { "1d6" }, true)]
    [InlineData("longbow", new[] { "1d4" }, false)]
    [InlineData("longsword", new[] { "1d6" }, false)]
    public void Improvised_profiles(string family, string[] dice, bool haftStrike)
    {
        var improvised = Weapons.Improvised(Rules, Record(family));
        Assert.Equal(dice, Show(improvised.Dice));
        Assert.Equal(haftStrike, improvised.HaftStrike);
    }

    [Fact]
    public void The_unarmed_profile_is_one_plus_Strength_bludgeoning_at_reach_1() =>
        Assert.Equal(new Weapons.UnarmedStrike(1, DamageType.Bludgeoning, 1), Weapons.Unarmed);

    [Fact]
    public void Family_of_refuses_a_non_weapon_and_a_missing_family()
    {
        Assert.Equal("family.longsword", Weapons.FamilyOf(Rules, Record("longsword")).Id);
        Assert.Throws<ArgumentException>(() => Weapons.FamilyOf(Rules, Rules.FindItem(ItemFixtures.Shield)!));
        Assert.Throws<ArgumentException>(() => Weapons.FamilyOf(Rules, Rules.FindItem(ItemFixtures.Longsword)!));
    }

    [Fact]
    public void Held_reads_the_active_set()
    {
        var (s, _) = ItemFixtures.Seed(
            Rules,
            Calm(),
            (Item("dagger"), SetA(Hand.Main), 1),
            (Item("handaxe"), SetA(Hand.Off), 1),
            (Item("greatsword"), new WeaponSetSlot(Hero, WeaponSetId.B, Hand.Main), 1));

        Assert.Equal(Item("dagger"), Weapons.Held(Rules, s, Hero, Hand.Main)?.Id);
        Assert.Equal(Item("handaxe"), Weapons.Held(Rules, s, Hero, Hand.Off)?.Id);

        var swapped = InventoryFold.Apply(s, new WeaponSetsSwapped(Hero));
        Assert.Equal(Item("greatsword"), Weapons.Held(Rules, swapped, Hero, Hand.Main)?.Id);
        Assert.Null(Weapons.Held(Rules, swapped, Hero, Hand.Off));
    }

    [Fact]
    public void Held_is_null_for_an_empty_hand_a_shield_and_an_itemless_enemy_and_throws_for_an_unknown_unit()
    {
        var s = Holding(Item("longsword"), ItemFixtures.Shield);
        Assert.Null(Weapons.Held(Rules, s, Hero, Hand.Off));
        Assert.Null(Weapons.Held(Rules, Holding(null), Hero, Hand.Main));
        Assert.Null(Weapons.Held(Rules, s, Enemy, Hand.Main));
        Assert.Null(Weapons.Held(Rules, s, Enemy, Hand.Off));
        Assert.Throws<ArgumentException>(() => Weapons.Held(Rules, s, new UnitId(9), Hand.Main));
    }

    [Theory]
    [InlineData("verb.topple", true)]
    [InlineData("verb.parry", true)]
    [InlineData("verb.receive", true)]
    [InlineData("verb.push", false)]
    [InlineData("verb.cleave", false)]
    [InlineData("verb.skewer", false)]
    [InlineData("verb.nick", false)]
    [InlineData("verb.lunge", false)]
    [InlineData("verb.aim", false)]
    [InlineData("verb.graze", false)]
    [InlineData("verb.pry", false)]
    public void Condition_and_guard_verbs_are_inert_on_minions(string verb, bool inert) =>
        Assert.Equal(inert, Weapons.InertOnMinion(Rules.FindVerb(verb)!));
}
