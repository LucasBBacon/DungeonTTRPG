using System.Collections.Immutable;
using Dungeon.Core.Combat;
using Dungeon.Core.Items;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// The M1-15b location kinds (plan call 1): <see cref="GroundSpot"/>, <see cref="ClaimedBy"/> and
/// <see cref="CarriedBy"/>, the fight count <see cref="GameState.FightCount"/> that <see cref="Turns.BeginCombat"/>
/// raises, the load checks <see cref="GameState.CheckItems(GridMap, ImmutableArray{Unit}, ImmutableArray{ItemInstance}, int, int, int)"/>
/// gains for them, and <see cref="Inventory.IsSpareEmpty"/>.
/// </summary>
public class ItemLocationTests
{
    private static readonly UnitId Hero = new(1);
    private static readonly UnitId Ally = new(2);
    private static readonly UnitId Foe = new(3);
    private static readonly UnitId Foe2 = new(4);

    // Row 0 is open; (1, 1) is a wall.
    private static readonly GridMap Map = GridMap.Parse("....", ".#..");

    private static readonly ImmutableArray<Unit> Units =
    [
        Fixtures.U(1, 0, 0),
        Fixtures.U(2, 1, 0),
        new(Foe, new(2, 0), Faction.Enemy, [], Fixtures.EnemyStats, 12),
        new(Foe2, new(3, 0), Faction.Enemy, [], Fixtures.EnemyStats, 12),
    ];

    private static readonly ItemOrigin Kit = new(ItemChannel.Kit, 0);

    private static ItemInstance Item(int id, string record, ItemLocation at, int stackMax = 1, int spent = 0) =>
        new(id, record, at, stackMax, spent, true, Kit);

    private static GameState Empty() => GameState.Create(Map, Units, 7);

    [Fact]
    public void New_kinds_report_kind_and_holder()
    {
        var ground = new GroundSpot(new GridPos(2, 1), 3);
        var claimed = new ClaimedBy(Ally, 3);
        var carried = new CarriedBy(Foe);

        Assert.Equal(LocationKind.Ground, ground.Kind);
        Assert.Null(ground.Holder);
        Assert.Equal(LocationKind.Claimed, claimed.Kind);
        Assert.Equal(Ally, claimed.Holder);
        Assert.Equal(LocationKind.Carried, carried.Kind);
        Assert.Equal(Foe, carried.Holder);
    }

    [Fact]
    public void Slotless_kinds_share_places()
    {
        var spot = new GroundSpot(new GridPos(2, 1), 1);
        ImmutableArray<ItemInstance> items =
        [
            Item(1, ItemFixtures.Longsword, spot),
            Item(2, ItemFixtures.Dagger, spot),
            Item(3, ItemFixtures.Shield, new ClaimedBy(Hero, 1)),
            Item(4, ItemFixtures.Orb, new ClaimedBy(Hero, 1)),
            Item(5, ItemFixtures.Handaxe, new CarriedBy(Foe)),
            Item(6, ItemFixtures.HealingPotion, new CarriedBy(Foe), stackMax: 3),
        ];

        Assert.False(ItemLocation.SameSlot(spot, spot));
        Assert.False(ItemLocation.SameSlot(new ClaimedBy(Hero, 1), new ClaimedBy(Hero, 1)));
        Assert.False(ItemLocation.SameSlot(new CarriedBy(Foe), new CarriedBy(Foe)));
        GameState.CheckItems(Map, Units, items, 7, 0, 1);
    }

    [Fact]
    public void BeginCombat_raises_the_fight_count_and_draws_nothing()
    {
        var rules = ItemFixtures.Rules();
        var s = Empty();
        Assert.Equal(0, s.FightCount);

        var first = Turns.BeginCombat(rules, s).Next;
        Assert.Equal(1, first.FightCount);

        var second = Turns.BeginCombat(rules, first with { Combat = null }).Next;
        Assert.Equal(2, second.FightCount);

        // The increment draws nothing: the draws are initiative's one d20 per unit, the same at any fight count.
        var elsewhere = Turns.BeginCombat(rules, s with { FightCount = 5 }).Next;
        Assert.Equal(6, elsewhere.FightCount);
        Assert.Equal(s.Rng.Combat.Counter + (ulong)Units.Length, first.Rng.Combat.Counter);
        Assert.Equal(first.Rng.Combat.Counter, elsewhere.Rng.Combat.Counter);
        Assert.Equal(s.Rng.Shrine.Counter, first.Rng.Shrine.Counter);
        Assert.Equal(s.Rng.Shrine.Counter, elsewhere.Rng.Shrine.Counter);
        Assert.Equal(first.Rng.Combat.Counter + (ulong)Units.Length, second.Rng.Combat.Counter);
    }

    [Theory]
    [InlineData("ground off the map", "items")]
    [InlineData("ground on a wall", "items")]
    [InlineData("ground fight id -1", "items")]
    [InlineData("ground fight id above the count", "items")]
    [InlineData("claimed fight id 0", "items")]
    [InlineData("claimed fight id above the count", "items")]
    [InlineData("carried by a party unit", "items")]
    [InlineData("carried by an unknown unit", "items")]
    [InlineData("belt held by an enemy", "items")]
    [InlineData("fight count -1", "fightCount")]
    public void CheckItems_refusals_for_the_new_kinds(string problem, string param)
    {
        const int count = 2;
        int fightCount = count;
        ItemLocation at = problem switch
        {
            "ground off the map" => new GroundSpot(new GridPos(4, 0), 1),
            "ground on a wall" => new GroundSpot(new GridPos(1, 1), 1),
            "ground fight id -1" => new GroundSpot(new GridPos(2, 1), -1),
            "ground fight id above the count" => new GroundSpot(new GridPos(2, 1), count + 1),
            "claimed fight id 0" => new ClaimedBy(Hero, 0),
            "claimed fight id above the count" => new ClaimedBy(Hero, count + 1),
            "carried by a party unit" => new CarriedBy(Ally),
            "carried by an unknown unit" => new CarriedBy(new UnitId(9)),
            "belt held by an enemy" => new BeltSlot(Foe, 0),
            "fight count -1" => new GroundSpot(new GridPos(2, 1), 0),
            _ => throw new ArgumentOutOfRangeException(nameof(problem), problem, null),
        };
        if (problem == "fight count -1")
        {
            fightCount = -1;
        }

        ImmutableArray<ItemInstance> items = [Item(1, ItemFixtures.HealingPotion, at, stackMax: 3)];

        var refused = Assert.Throws<ArgumentException>(() => GameState.CheckItems(Map, Units, items, 2, 0, fightCount));
        Assert.Equal(param, refused.ParamName);
    }

    [Fact]
    public void A_ground_item_with_fight_id_0_passes_CheckItems_at_fight_count_0()
    {
        ImmutableArray<ItemInstance> ground = [Item(1, ItemFixtures.Longsword, new GroundSpot(new GridPos(2, 1), 0))];
        GameState.CheckItems(Map, Units, ground, 2, 0, 0);

        // A claim is made only in a fight, so its fight id is never 0.
        ImmutableArray<ItemInstance> claimed = [Item(1, ItemFixtures.Longsword, new ClaimedBy(Hero, 0))];
        var refused = Assert.Throws<ArgumentException>(() => GameState.CheckItems(Map, Units, claimed, 2, 0, 0));
        Assert.Equal("items", refused.ParamName);
    }

    [Fact]
    public void CheckItems_of_a_state_forwards_its_fields()
    {
        var s = Empty() with
        {
            Items = [Item(1, ItemFixtures.Longsword, new ClaimedBy(Hero, 2))],
            NextItemId = 2,
            FightCount = 2,
        };
        GameState.CheckItems(s);

        var refused = Assert.Throws<ArgumentException>(() => GameState.CheckItems(s with { FightCount = 1 }));
        Assert.Equal("items", refused.ParamName);
    }

    [Fact]
    public void Fight_raises_the_fight_count_as_BeginCombat_does()
    {
        var s = Empty() with { FightCount = 2 };

        var fought = ItemFixtures.Fight(s, Hero, Foe);

        Assert.Equal(3, fought.FightCount);
        Assert.Equal(Turns.BeginCombat(ItemFixtures.Rules(), s).Next.FightCount, fought.FightCount);
        Assert.NotNull(fought.Combat);
        Assert.Equal<UnitId>([Hero, Foe], fought.Combat!.Order);
        Assert.Equal(0, fought.Combat.Current);
        Assert.Equal(1, fought.Combat.Round);
    }

    [Fact]
    public void IsSpareEmpty_is_true_only_with_both_spare_hands_empty()
    {
        var rules = ItemFixtures.Rules();
        var s = Empty();

        // The hero's active set is A, so the spare set is B; items in set A do not count.
        var armed = ItemFixtures.Seed(rules, s, (ItemFixtures.Longsword, new WeaponSetSlot(Hero, WeaponSetId.A, Hand.Main), 1)).State;
        Assert.True(Inventory.IsSpareEmpty(armed, Hero));

        var main = ItemFixtures.Seed(rules, s, (ItemFixtures.Longsword, new WeaponSetSlot(Hero, WeaponSetId.B, Hand.Main), 1)).State;
        Assert.False(Inventory.IsSpareEmpty(main, Hero));

        var off = ItemFixtures.Seed(rules, s, (ItemFixtures.Shield, new WeaponSetSlot(Hero, WeaponSetId.B, Hand.Off), 1)).State;
        Assert.False(Inventory.IsSpareEmpty(off, Hero));

        // After a swap to B, set A is the spare set.
        var swapped = armed with { Units = armed.Units.SetItem(0, armed.Units[0] with { ActiveSet = WeaponSetId.B }) };
        Assert.False(Inventory.IsSpareEmpty(swapped, Hero));
    }
}
