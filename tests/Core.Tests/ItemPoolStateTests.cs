using System.Collections.Immutable;
using Dungeon.Core.Combat;
using Dungeon.Core.Items;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-16e-3 Task 1 (lead's calls 1, 2 and 25; save version 19): an item instance carries its property pools' spent
/// counts (<see cref="ItemInstance.Pools"/>), keyed by property id. They save, load, digest and compare equal, a default
/// array reads as empty, and a new item starts with every pool full.
/// </summary>
public class ItemPoolStateTests
{
    private static readonly UnitId P1 = new(1);

    private static ItemInstance Held(ImmutableArray<PoolSpend> pools = default) =>
        new(1, ItemFixtures.Longsword, new WeaponSetSlot(P1, WeaponSetId.A, Hand.Main), 1, 0, true,
            new ItemOrigin(ItemChannel.Kit, 0), pools);

    private static GameState Scene(ItemInstance item) =>
        GameState.Create(GridMap.Parse("..."), [Fixtures.U(1, 0, 0)], 7) with { Items = [item], NextItemId = 2 };

    [Fact]
    public void Item_pools_round_trip_and_compare_equal()
    {
        var s = Scene(Held([new PoolSpend("prop.forestroke", 1), new PoolSpend("prop.thunderous", 1)]));

        var json = Snapshot.Save(s);
        var loaded = Snapshot.Load(json);

        Assert.True(s.Items.SequenceEqual(loaded.Items));
        Assert.Equal(s.Items[0], loaded.Items[0]);
        Assert.Equal(StateDigest.Of(s), StateDigest.Of(loaded));
        Assert.Contains(
            "\"pools\":[{\"pool\":\"prop.forestroke\",\"spent\":1},{\"pool\":\"prop.thunderous\",\"spent\":1}]", json);

        // Equality reads the pools: a different spend is a different instance.
        var other = s.Items[0] with { Pools = [new PoolSpend("prop.forestroke", 1)] };
        Assert.NotEqual(s.Items[0], other);
        Assert.Equal(s.Items[0].GetHashCode(), loaded.Items[0].GetHashCode());
    }

    [Fact]
    public void A_default_pools_array_reads_as_empty()
    {
        var item = Held();

        Assert.False(item.Pools.IsDefault);
        Assert.Empty(item.Pools);

        var withDefault = item with { Pools = default };
        Assert.False(withDefault.Pools.IsDefault);
        Assert.Empty(withDefault.Pools);
        Assert.Equal(item, withDefault);
    }

    [Fact]
    public void ItemCreated_with_pool_spends_is_refused()
    {
        var s = GameState.Create(GridMap.Parse("..."), [Fixtures.U(1, 0, 0)], 7);
        var item = Held([new PoolSpend("prop.forestroke", 1)]);

        var ex = Assert.Throws<InvalidOperationException>(() => InventoryFold.Apply(s, new ItemCreated(item)));

        Assert.Contains("has pool spends", ex.Message, StringComparison.Ordinal);

        // Positive control: the same item with no spends is created.
        Assert.Single(InventoryFold.Apply(s, new ItemCreated(Held())).Items);
    }
}
