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
        var pools = ItemFixtures.Repository().All<PoolRecord>();

        Assert.Equal(["pool.second_wind", "pool.surge", "pool.techniques"], pools.Select(p => p.Id));
        Assert.Equal([RefillTag.Rest, RefillTag.Camp, RefillTag.Rest], pools.Select(p => p.Refill));
        Assert.All(pools, p => Assert.Equal(PoolKind.Named, p.Kind));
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

        Assert.Equal(["pool.rest", "pool.second_wind", "pool.surge", "pool.techniques"], rules.Pools.Select(p => p.Id));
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

        Assert.Equal(3, rules.Pools.Length);
        foreach (var pool in rules.Pools)
        {
            Assert.Equal(0, Pools.Max(rules, s, new UnitId(1), pool.Id));
            Assert.Equal(CommandError.NoUsesLeft, Pools.CheckSpend(rules, s, new UnitId(1), pool.Id, 1));
        }
    }

    [Fact]
    public void A_fixture_pool_repeating_a_content_id_is_refused()
    {
        var ex = Assert.Throws<ArgumentException>(
            () => RulesContext.Create(ItemFixtures.Repository(), pools: [new("pool.surge", RefillTag.Camp, _ => 1)]));
        Assert.Contains("\"pool.surge\" is registered twice", ex.Message, StringComparison.Ordinal);
    }

    // --- Turn allowances ---

    [Fact]
    public void A_turn_allowance_loads_with_the_turn_refill_and_a_maximum_of_one()
    {
        var pool = ItemFixtures.RepositoryWith(Append(File, Allowance)).Find<PoolRecord>("pool.test")!;

        Assert.Equal((PoolKind.TurnAllowance, RefillTag.Turn, 1), (pool.Kind, pool.Refill, pool.MaxAt(1)));
    }

    // --- The refusals ---

    [Fact]
    public void A_turn_allowance_with_another_refill_is_refused() =>
        RefusedSaying(File, "$.pools[3].refill", "and only one, has the refill", Append(File, Allowance.Replace("\"turn\"", "\"rest\"", StringComparison.Ordinal)));

    [Fact]
    public void A_turn_allowance_holding_two_is_refused() =>
        RefusedSaying(File, "$.pools[3].max.byLevel[2]", "holds exactly 1", Append(File, Allowance.Replace("[1, 1, 1]", "[1, 1, 2]", StringComparison.Ordinal)));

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
