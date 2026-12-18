using System.Collections.Immutable;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// The monster and natural armour seam (M1-17b Task 2, lead's call 10; AR 12.1): keyed by unit, sorted by unit, each unit
/// once, at most one of worn armour and a natural offset, the offset within <see cref="Armour.NaturalOffsetMin"/> to
/// <see cref="Armour.NaturalOffsetMax"/>. M1-22 replaces it with monster data. Task 3 adds the AC rows (AR 12.3): an
/// entry decides alone, no training asked; natural armour is the medium value plus the offset with the medium Dexterity mode.
/// </summary>
public class MonsterArmourTests
{
    private static readonly UnitId Hero = Fixtures.Hero;
    private static readonly UnitId Enemy = new(3);

    private static readonly RulesContext Rules = ItemFixtures.Rules();

    private static ItemDefinition Item(string id) =>
        Rules.FindItem(id) ?? throw new ArgumentException($"No item {id}.", nameof(id));

    [Fact]
    public void The_offset_bounds_are_AR_12_1s()
    {
        Assert.Equal(-3, Armour.NaturalOffsetMin);
        Assert.Equal(2, Armour.NaturalOffsetMax);
    }

    [Fact]
    public void An_empty_or_default_array_reads_empty()
    {
        Assert.Empty(RulesContext.Empty.MonsterArmours);
        Assert.Empty(Rules.MonsterArmours);
        Assert.Empty(Rules.WithMonsterArmour(default).MonsterArmours);
        Assert.Empty(Rules.WithMonsterArmour([]).MonsterArmours);
        Assert.Null(Rules.MonsterArmourOf(Enemy));
    }

    [Fact]
    public void MonsterArmourOf_returns_the_entry_for_its_unit_only()
    {
        var entry = new MonsterArmour(Enemy, null, -1, Item(ItemFixtures.Shield));
        var rules = Rules.WithMonsterArmour([entry]);
        Assert.Same(entry, rules.MonsterArmourOf(Enemy));
        Assert.Null(rules.MonsterArmourOf(Hero));
    }

    [Fact]
    public void Every_valid_shape_is_accepted()
    {
        var rules = Rules.WithMonsterArmour(
        [
            new MonsterArmour(Hero, Item(ItemFixtures.ChainMail), null, Item(ItemFixtures.Shield)),
            new MonsterArmour(Enemy, null, Armour.NaturalOffsetMin, null),
            new MonsterArmour(new UnitId(4), null, Armour.NaturalOffsetMax, null),
            new MonsterArmour(new UnitId(5), null, null, null),
        ]);
        Assert.Equal(4, rules.MonsterArmours.Length);
    }

    [Fact]
    public void The_monster_seam_keeps_every_other_seam()
    {
        var rules = Rules.WithArmourTraining([new UnitArmourTraining(Hero, ArmourTraining.Light, false)])
            .WithMonsterArmour([new MonsterArmour(Enemy, null, 0, null)]);
        Assert.Single(rules.ArmourTrainings);
        Assert.Single(rules.MonsterArmours);
        Assert.Single(rules.WithArmourTraining(default).MonsterArmours);
    }

    public static TheoryData<string, string> BadEntries() => new()
    {
        { "unsorted", "Entry 1" },
        { "twice", "Entry 1" },
        { "null", "Entry 1" },
        { "worn and natural", "Entry 0" },
        { "worn not armour", "Entry 0" },
        { "shield not a shield", "Entry 0" },
        { "worn unknown family", "family.test.none" },
        { "shield unknown family", "family.test.none" },
        { "offset below", "Entry 0" },
        { "offset above", "Entry 0" },
    };

    [Theory]
    [MemberData(nameof(BadEntries))]
    public void The_seam_refuses_bad_entries(string bad, string named)
    {
        var mail = Item(ItemFixtures.ChainMail);
        var shield = Item(ItemFixtures.Shield);
        ImmutableArray<MonsterArmour> entries = bad switch
        {
            "unsorted" => [new(Enemy, null, 0, null), new(Hero, null, 0, null)],
            "twice" => [new(Enemy, null, 0, null), new(Enemy, null, 1, null)],
            "null" => [new(Enemy, null, 0, null), null!],
            "worn and natural" => [new(Enemy, mail, 0, null)],
            "worn not armour" => [new(Enemy, Item(ItemFixtures.Longsword), null, null)],
            "shield not a shield" => [new(Enemy, null, null, mail)],
            "worn unknown family" => [new(Enemy, mail with { Family = "family.test.none" }, null, null)],
            "shield unknown family" => [new(Enemy, null, null, shield with { Family = "family.test.none" })],
            "offset below" => [new(Enemy, null, Armour.NaturalOffsetMin - 1, null)],
            "offset above" => [new(Enemy, null, Armour.NaturalOffsetMax + 1, null)],
            _ => throw new ArgumentOutOfRangeException(nameof(bad)),
        };

        var ex = Assert.Throws<ArgumentException>(() => Rules.WithMonsterArmour(entries));
        Assert.Contains(named, ex.Message, StringComparison.Ordinal);
        Assert.Equal("entries", ex.ParamName);
    }
    // --- The AC rows (Task 3) ---

    // The hero at (0,0) and the enemy at (4,0) on the given level, Dex and Strength, the enemy holding items (each count 1).
    private static GameState Foe(int level, int dex, int strength, params (string Record, ItemLocation At)[] items)
    {
        var stats = Fixtures.EnemyStats with
        {
            Level = level,
            Abilities = Fixtures.EnemyStats.Abilities.With(Ability.Dexterity, dex).With(Ability.Strength, strength),
        };
        var s = GameState.Create(
            GridMap.Parse("....."),
            [
                new Unit(Hero, new GridPos(0, 0), Faction.Party, [], Fixtures.Stats, Fixtures.FullHp),
                new Unit(Enemy, new GridPos(4, 0), Faction.Enemy, [], stats, 12),
            ],
            7,
            hero: Hero);
        return ItemFixtures.Seed(Rules, s, [.. items.Select(i => (i.Record, i.At, 1))]).State;
    }

    private static long Ac(RulesContext rules, GameState s) => Armour.VisibleAC(rules, s, Enemy);

    private static RulesContext Entry(string? worn, int? offset, bool shield) =>
        Rules.WithMonsterArmour(
            [new MonsterArmour(Enemy, worn is null ? null : Item(worn), offset, shield ? Item(ItemFixtures.Shield) : null)]);

    [Theory]
    //          row               entry  worn                       offset shield dex level str speed AC
    [InlineData("claw brute",     true,  null,                      -2,    false, 0,  0,    0,  6,    11)]
    [InlineData("claw brute",     true,  null,                      -2,    false, 0,  4,    0,  6,    11)]

    // Medium: Stiff (M1-17c Task 5), not Weighty.
    [InlineData("soldier",        true,  "item.armour.chain_shirt", null,  true,  1,  1,    0,  6,    16)]
    [InlineData("soldier",        true,  "item.armour.chain_shirt", null,  true,  1,  4,    0,  6,    16)]

    // Heavy: Weighty at Str 2.
    [InlineData("pike",           true,  ItemFixtures.ChainMail,    null,  false, 2,  1,    2,  5,    16)]

    // The runtime derives what rule 19 will forbid (M1-22): Weighty and Strained.
    [InlineData("pike, Str 0",    true,  ItemFixtures.ChainMail,    null,  false, 2,  1,    0,  3,    16)]
    [InlineData("swarmer",        true,  "item.armour.leather",     null,  false, 1,  0,    0,  6,    13)]
    [InlineData("whelp",          true,  null,                      0,     false, 0,  0,    0,  6,    13)]
    [InlineData("whelp",          true,  null,                      0,     false, 0,  2,    0,  6,    13)]

    // pin: passes at HEAD (10 + Dex); positive control: the claw brute and whelp rows.
    [InlineData("sling marksman", false, null,                      null,  false, 2,  0,    0,  6,    12)]
    public void The_AR_12_3_rows(
        string row, bool entry, string? worn, int? offset, bool shield, int dex, int level, int strength, long speed, long expected)
    {
        var rules = entry ? Entry(worn, offset, shield) : Rules;
        Assert.Equal(expected, Ac(rules, Foe(level, dex, strength)));
        Assert.Equal(shield ? 2 : 0, Armour.ShieldPart(rules, Foe(level, dex, strength), Enemy));
        Assert.Equal(speed, Effects.Effects.Number(rules, Foe(level, dex, strength), Enemy, "speed"));
        Assert.NotNull(row);
    }

    [Theory]
    [InlineData(-2, 0, 5, 12)]
    [InlineData(-2, 0, 9, 13)]
    [InlineData(0, 0, 4, 13)]
    [InlineData(0, 0, 5, 14)]
    [InlineData(0, 0, 8, 14)]
    [InlineData(0, 0, 9, 15)]
    [InlineData(2, 4, 1, 17)] // 13 + 2 + the medium cap 2
    [InlineData(-3, -1, 1, 9)] // a negative applies under the medium mode
    public void Natural_armour_follows_the_medium_band(int offset, int dex, int level, long expected) =>
        Assert.Equal(expected, Ac(Entry(null, offset, false), Foe(level, dex, 0)));

    [Fact]
    public void The_seam_wins_over_the_inventory()
    {
        var s = Foe(1, 0, 0, (ItemFixtures.ChainMail, new ArmourSlot(Enemy)), (ItemFixtures.Shield, new WeaponSetSlot(Enemy, WeaponSetId.A, Hand.Off)));

        // Without an entry, the enemy's own mail and shield count (lead's call 10: any faction).
        Assert.Equal(18, Ac(Rules, s));

        Assert.Equal(12, Ac(Entry("item.armour.leather", null, false), s));

        // pin: passes at HEAD (10 + Dex); positive control: the leather entry above. An empty entry reads as unarmoured
        // with no shield (the Task 2 review's carry).
        Assert.Equal(10, Ac(Entry(null, null, false), s));
        Assert.Equal(0, Armour.ShieldPart(Entry(null, null, false), s, Enemy));
    }

    [Fact]
    public void A_seam_shield_needs_no_training()
    {
        var rules = Entry(null, null, true).WithArmourTraining([new UnitArmourTraining(Enemy, ArmourTraining.None, false)]);
        Assert.Equal(12, Ac(rules, Foe(1, 0, 0)));
    }
}
