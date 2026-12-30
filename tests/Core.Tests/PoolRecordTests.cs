using Dungeon.Core.AbilityModel;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;
using static Dungeon.Core.Tests.Fixtures;

namespace Dungeon.Core.Tests;

/// <summary>M1-19a Task 2: the class pool records (<c>classes/pools.json</c>; AB 6.2, VG 7.8, 7.9) and the pool table they feed.</summary>
public class PoolRecordTests
{
    private const string File = PoolsKind.File;
    private const string Allowance =
        "  {\"id\": \"pool.test\", \"kind\": \"turnAllowance\", \"refill\": \"turn\", \"max\": {\"byLevel\": [1, 1, 1]}}";

    [Fact]
    public void The_three_Vanguard_pools_load_with_their_refill_tags_and_maximums()
    {
        var pools = ItemFixtures.Repository().All<PoolRecord>().Where(p => p.Kind == PoolKind.Named).ToList();

        Assert.Equal(["pool.second_wind", "pool.surge", "pool.techniques"], pools.Select(p => p.Id));
        Assert.Equal([RefillTag.Rest, RefillTag.Camp, RefillTag.Rest], pools.Select(p => p.Refill));
        Assert.Equal([1, 1, 1], pools[0].MaxByLevel.ToArray());
        Assert.Equal([1, 1, 1], pools[1].MaxByLevel.ToArray());
        Assert.Equal([2, 2, 2], pools[2].MaxByLevel.ToArray());
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(3, 4)]
    public void A_pool_maximum_is_its_entry_for_the_class_level(int level, int max) =>
        Assert.Equal(max, new PoolRecord(File, "pool.test", PoolKind.Named, RefillTag.Rest, [2, 3, 4]).MaxAt(level));

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    public void A_level_the_record_does_not_cover_throws_naming_the_pool_and_the_level(int level)
    {
        var pool = new PoolRecord(File, "pool.test", PoolKind.Named, RefillTag.Rest, [2, 3, 4]);

        var ex = Assert.Throws<InvalidOperationException>(() => pool.MaxAt(level));
        Assert.Contains("\"pool.test\"", ex.Message, StringComparison.Ordinal);
        Assert.Contains($"class level {level}", ex.Message, StringComparison.Ordinal);
    }

    // --- The pool table ---

    [Fact]
    public void The_content_pools_join_the_fixture_pools_in_the_rules_table()
    {
        var rules = RulesContext.Create(ItemFixtures.Repository(), pools: [new("pool.rest", RefillTag.Rest, _ => 2)]);

        Assert.Equal(["pool.drive_through", "pool.practised_hand", "pool.rest", "pool.second_wind", "pool.surge", "pool.techniques"], rules.Pools.Select(p => p.Id));
        Assert.Equal(RefillTag.Camp, rules.Pool("pool.surge").Refill);
        var s = GameState.Create(GridMap.Parse("..."), [U(1, 0, 0)], 7);
        Assert.Equal(2, Pools.Max(rules, s, new UnitId(1), "pool.rest")); // a fixture pool keeps its own maximum
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(12)]
    public void A_content_pool_holds_nothing_for_a_unit_without_a_class_at_any_level(int level)
    {
        var rules = RulesContext.Create(ItemFixtures.Repository());
        var s = GameState.Create(GridMap.Parse("..."), [U(1, 0, 0) with { Stats = Fixtures.Stats with { Level = level } }], 7);

        Assert.Equal(5, rules.Pools.Length);
        foreach (var pool in rules.Pools)
        {
            Assert.Equal(0, Pools.Max(rules, s, new UnitId(1), pool.Id));
            Assert.Equal(CommandError.NoUsesLeft, Pools.CheckSpend(rules, s, new UnitId(1), pool.Id, 1));
        }
    }

    [Fact]
    public void A_Vanguard_holds_its_three_pools_at_each_built_level()
    {
        var rules = ClassFixtures.Rules;
        for (int level = 1; level <= ClassLevels.Built; level++)
        {
            var s = GameState.Create(GridMap.Parse("..."), [ClassFixtures.Vanguard(1, 0, 0, level)], 7);
            foreach (var (pool, max) in new[] { ("pool.second_wind", 1), ("pool.surge", 1), ("pool.techniques", 2) })
            {
                Assert.Equal(max, Pools.Max(rules, s, Hero, pool));
                Assert.Equal(max, Pools.Current(rules, s, Hero, pool));
                Assert.Equal(CommandError.None, Pools.CheckSpend(rules, s, Hero, pool, max));
                Assert.Equal(CommandError.NoUsesLeft, Pools.CheckSpend(rules, s, Hero, pool, max + 1));

                var (ok, spent) = Pools.Spend(rules, s, Hero, pool, max);
                Assert.True(ok);
                Assert.Equal(CommandError.NoUsesLeft, Pools.CheckSpend(rules, spent, Hero, pool, 1));
            }
        }
    }

    /// <summary>The class, not the presence of one, decides: a second class that does not list Patch Up's pool.</summary>
    [Fact]
    public void A_unit_without_the_class_has_no_Patch_Up()
    {
        var rules = RulesContext.Create(ItemFixtures.RepositoryWith(ClassFixtures.OtherClass()));
        var s = GameState.Create(
            GridMap.Parse("..."),
            [ClassFixtures.Vanguard(1, 0, 0), ClassFixtures.Vanguard(2, 1, 0) with { Class = new UnitClass(ClassFixtures.OtherId) }, U(3, 2, 0)],
            7);

        Assert.Equal([1L, 0L, 0L], s.Units.Select(u => Pools.Max(rules, s, u.Id, "pool.second_wind")));
        Assert.Equal([1L, 1L, 0L], s.Units.Select(u => Pools.Max(rules, s, u.Id, "pool.surge")));
        Assert.Equal(CommandError.None, Pools.CheckSpend(rules, s, new UnitId(1), "pool.second_wind", 1));
        Assert.Equal(CommandError.NoUsesLeft, Pools.CheckSpend(rules, s, new UnitId(2), "pool.second_wind", 1));
        Assert.Equal(CommandError.NoUsesLeft, Pools.CheckSpend(rules, s, new UnitId(3), "pool.second_wind", 1));
    }

    /// <summary>The maximum is the record's entry for the unit's own level. Every shipped record is flat, so one is edited.</summary>
    [Fact]
    public void A_class_pool_maximum_is_read_at_the_units_level()
    {
        var rules = RulesContext.Create(ItemFixtures.RepositoryWith(Swap(File, "\"byLevel\": [2, 2, 2]", "\"byLevel\": [2, 3, 4]")));
        var s = GameState.Create(
            GridMap.Parse("..."),
            [ClassFixtures.Vanguard(1, 0, 0, 1), ClassFixtures.Vanguard(2, 1, 0, 2), ClassFixtures.Vanguard(3, 2, 0, 3)],
            7);

        Assert.Equal([2L, 3L, 4L], s.Units.Select(u => Pools.Max(rules, s, u.Id, "pool.techniques")));
    }

    [Fact]
    public void A_rest_refill_fills_a_Vanguards_rest_pools_and_not_its_camp_pool()
    {
        var rules = ClassFixtures.Rules;
        var s = GameState.Create(
            GridMap.Parse("..."),
            [ClassFixtures.Vanguard(1, 0, 0) with { Spent = [new("pool.second_wind", 1), new("pool.surge", 1), new("pool.techniques", 2)] }],
            7);

        var rested = Pools.RefillAll(rules, s, RefillTag.Rest);
        Assert.Equal((1L, 0L, 2L), (
            Pools.Current(rules, rested, Hero, "pool.second_wind"),
            Pools.Current(rules, rested, Hero, "pool.surge"),
            Pools.Current(rules, rested, Hero, "pool.techniques")));
    }

    /// <summary>
    /// The content abilities that spend a unit's pool: the Vanguard's own, and no other. A level-1 Vanguard holds
    /// all of them (<see cref="ClassLinkTests"/>).
    /// </summary>
    [Fact]
    public void Only_the_Vanguards_abilities_spend_a_unit_pool() =>
        Assert.Equal(
            [
                ("ability.vanguard.empower", "pool.techniques"), ("ability.vanguard.hew", "pool.techniques"),
                ("ability.vanguard.onslaught", "pool.surge"), ("ability.vanguard.patch_up", "pool.second_wind"),
                ("ability.vanguard.press", "pool.techniques"),
            ],
            ItemFixtures.Repository().All<AbilityDefinition>().Where(a => a.Pool is not null).Select(a => (a.Id, a.Pool!.PoolId)));

    [Fact]
    public void A_fixture_pool_repeating_a_content_id_names_the_content_file()
    {
        var ex = Assert.Throws<ArgumentException>(
            () => RulesContext.Create(ItemFixtures.Repository(), pools: [new("pool.surge", RefillTag.Camp, _ => 1)]));
        Assert.Contains("Fixture pool \"pool.surge\" repeats a content pool of classes/pools.json.", ex.Message, StringComparison.Ordinal);
        Assert.Equal("pools", ex.ParamName);
    }

    // --- Turn allowances ---

    /// <summary>
    /// VG 7.9: each per-round pick has its own, of 1. The class does not hold it, so a Vanguard without the pick has none; with
    /// it, see <see cref="ClassPickTests"/> (M1-21b).
    /// </summary>
    [Fact]
    public void The_turn_allowances_of_the_picks_hold_one_and_no_Vanguard_has_a_use_yet()
    {
        var pools = ItemFixtures.Repository().All<PoolRecord>().Where(p => p.Kind == PoolKind.TurnAllowance).ToList();
        Assert.Equal(["pool.drive_through", "pool.practised_hand"], pools.Select(p => p.Id));
        Assert.All(pools, p => Assert.Equal((RefillTag.Turn, "1,1,1"), (p.Refill, string.Join(',', p.MaxByLevel))));

        for (int level = 1; level <= ClassLevels.Built; level++)
        {
            var s = GameState.Create(GridMap.Parse("..."), [ClassFixtures.Vanguard(1, 0, 0, level)], 7);
            Assert.All(pools, p => Assert.Equal(0, Pools.Max(ClassFixtures.Rules, s, Hero, p.Id)));
        }
    }

    [Fact]
    public void A_turn_allowance_loads_with_the_turn_refill_and_a_maximum_of_one()
    {
        var pool = ItemFixtures.RepositoryWith(Append(File, Allowance)).Find<PoolRecord>("pool.test")!;

        Assert.Equal((PoolKind.TurnAllowance, RefillTag.Turn, 1), (pool.Kind, pool.Refill, pool.MaxAt(1)));
    }

    // --- The refusals ---

    [Fact]
    public void A_turn_allowance_with_another_refill_is_refused() =>
        RefusedSaying(File, "$.pools[5].refill", "and only one, has the refill", Append(File, Allowance.Replace("\"turn\"", "\"rest\"", StringComparison.Ordinal)));

    [Fact]
    public void A_turn_allowance_holding_two_is_refused() =>
        RefusedSaying(File, "$.pools[5].max.byLevel[2]", "holds exactly 1", Append(File, Allowance.Replace("[1, 1, 1]", "[1, 1, 2]", StringComparison.Ordinal)));

    [Theory]
    [InlineData("\"refill\": \"camp\"", "\"refill\": \"turn\"", "refill", "and only one, has the refill")]
    [InlineData("\"refill\": \"camp\"", "\"refill\": \"never\"", "refill", "\"never\" is not one of its tags")]
    [InlineData("\"refill\": \"camp\"", "\"refill\": \"dawn\"", "refill", "")]
    [InlineData("\"id\": \"pool.surge\", \"kind\": \"named\"", "\"id\": \"pool.surge\", \"kind\": \"subLimit\"", "kind", "")]
    [InlineData("\"pool.surge\"", "\"pool.Surge\"", "id", "is not a content id")]
    [InlineData("\"pool.surge\"", "\"surge\"", "id", "does not start with \"pool.\"")]
    [InlineData("\"camp\", \"max\": {\"byLevel\": [1, 1, 1]}", "\"camp\", \"max\": {\"byLevel\": [1, 1]}", "max.byLevel", "one for each level 1 to 3")]
    [InlineData("\"camp\", \"max\": {\"byLevel\": [1, 1, 1]}", "\"camp\", \"max\": {\"byLevel\": [1, 1, 1, 1]}", "max.byLevel", "one for each level 1 to 3")]
    [InlineData("\"camp\", \"max\": {\"byLevel\": [1, 1, 1]}", "\"camp\", \"max\": {\"byLevel\": [1, -1, 1]}", "max.byLevel[1]", "it is at least 0")]
    [InlineData("\"camp\", \"max\": {\"byLevel\": [1, 1, 1]}", "\"camp\"", "max", "")]
    public void Pool_record_refusals(string from, string to, string field, string says) =>
        RefusedSaying(File, "$.pools[1]." + field, says, Swap(File, from, to));

    [Fact]
    public void Every_field_of_a_pool_record_is_in_the_canonical_bytes()
    {
        var pool = new PoolRecord(File, "pool.test", PoolKind.Named, RefillTag.Rest, [1, 1, 1]);
        PoolRecord[] others =
        [
            pool with { Id = "pool.other" }, pool with { Kind = PoolKind.TurnAllowance },
            pool with { Refill = RefillTag.Camp }, pool with { MaxByLevel = [1, 1, 2] },
        ];
        Assert.All(others, o => Assert.NotEqual(Canonical.Digest.Of(pool), Canonical.Digest.Of(o)));
    }

    [Fact]
    public void The_pools_kind_is_a_content_id_kind_not_read_by_generation()
    {
        var kind = Assert.Single(ContentKinds.All, k => k is PoolsKind);
        Assert.Equal(("classes/pools.json", "pools"), (kind.FileName, kind.ArrayName));
        Assert.True(kind.IdsAreContentIds);
        Assert.False(kind.ReadByGeneration);
    }
}
