using System.Collections.Immutable;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// The monster and natural armour seam (M1-17b Task 2, lead's call 10; AR 12.1): keyed by unit, sorted by unit, each unit
/// once, at most one of worn armour and a natural offset, the offset within <see cref="Armour.NaturalOffsetMin"/> to
/// <see cref="Armour.NaturalOffsetMax"/>. M1-22 replaces it with monster data. Task 3 adds the AC rows.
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
}
