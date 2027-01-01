using System.Collections.Immutable;
using Dungeon.Core.Items;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// Item instances, their locations and the inventory fields of the run state (M1-15a Task 2, plan call 2), and the
/// structural check a save load applies to them
/// (<see cref="GameState.CheckItems(GridMap, ImmutableArray{Unit}, ImmutableArray{ItemInstance}, int, int, int)"/>).
/// </summary>
public class ItemModelTests
{
    private static readonly UnitId Hero = new(1);
    private static readonly UnitId Ally = new(2);
    private static readonly UnitId Foe = new(3);

    private static readonly ImmutableArray<Unit> Units =
    [
        Fixtures.U(1, 0, 0),
        Fixtures.U(2, 1, 0),
        new(Foe, new(2, 0), Faction.Enemy, [], Fixtures.EnemyStats, 12),
    ];

    // A map holding the units' squares; the inventories here have no ground items.
    private static readonly GridMap Map = GridMap.Parse("...");

    private static readonly ItemOrigin Kit = new(ItemChannel.Kit, 0);

    private static ItemInstance Item(int id, string record, ItemLocation at, int stackMax = 1, int spent = 0) =>
        new(id, record, at, stackMax, spent, true, Kit);

    /// <summary>
    /// A legal inventory: the hero's set A main and off, set B main, armour, two belt slots and three pack items, the
    /// ally's pack slot 0 (the same index as the hero's, on another unit), and two keys.
    /// </summary>
    private static readonly ImmutableArray<ItemInstance> Legal =
    [
        Item(1, ItemFixtures.Longsword, new WeaponSetSlot(Hero, WeaponSetId.A, Hand.Main)),
        Item(2, ItemFixtures.Dagger, new WeaponSetSlot(Hero, WeaponSetId.A, Hand.Off)),
        Item(3, ItemFixtures.Greataxe, new WeaponSetSlot(Hero, WeaponSetId.B, Hand.Main)),
        Item(4, ItemFixtures.ChainMail, new ArmourSlot(Hero)),
        Item(5, ItemFixtures.HealingPotion, new BeltSlot(Hero, 0), stackMax: 3, spent: 1),
        Item(6, ItemFixtures.HealingPotion, new BeltSlot(Hero, 1), stackMax: 3),
        Item(7, ItemFixtures.Handaxe, new PackSlot(Hero, 0)),
        Item(8, ItemFixtures.Shield, new PackSlot(Hero, 1)),
        Item(9, ItemFixtures.HealingPotion, new PackSlot(Hero, 2), stackMax: 3, spent: 2),
        Item(10, ItemFixtures.Orb, new PackSlot(Ally, 0)),
        Item(11, ItemFixtures.FloorKey, PartyKeys.Instance),
        Item(12, ItemFixtures.FloorKey, PartyKeys.Instance),
    ];

    private const int LegalNext = 13;

    [Fact]
    public void A_new_state_has_no_items_next_id_1_coin_0_supply_0_no_rest_mark_and_every_unit_on_set_A()
    {
        var s = GameState.Create(GridMap.Parse("..."), [Fixtures.U(1, 0, 0), Fixtures.U(2, 1, 0)], 7);

        Assert.False(s.Items.IsDefault);
        Assert.Empty(s.Items);
        Assert.Equal(1, s.NextItemId);
        Assert.Equal(0, s.Coin);
        Assert.Equal(0, s.Supply);
        Assert.Null(s.Rested);
        Assert.All(s.Units, u => Assert.Equal(WeaponSetId.A, u.ActiveSet));
    }

    [Fact]
    public void Items_default_array_normalises_to_empty()
    {
        var s = GameState.Create(GridMap.Parse("."), [Fixtures.U(1, 0, 0)], 7);

        var with = s with { Items = default };

        Assert.False(with.Items.IsDefault);
        Assert.Empty(with.Items);
    }

    [Fact]
    public void Count_is_stackMax_minus_spent()
    {
        var potion = Item(1, ItemFixtures.HealingPotion, new BeltSlot(Hero, 0), stackMax: 3, spent: 1);

        Assert.Equal(2, potion.Count);
        Assert.Equal(3, (potion with { Spent = 0 }).Count);
    }

    [Fact]
    public void Location_kind_and_holder()
    {
        Assert.Equal(LocationKind.WeaponSet, new WeaponSetSlot(Hero, WeaponSetId.B, Hand.Off).Kind);
        Assert.Equal(Hero, new WeaponSetSlot(Hero, WeaponSetId.B, Hand.Off).Holder);
        Assert.Equal(LocationKind.Armour, new ArmourSlot(Ally).Kind);
        Assert.Equal(Ally, new ArmourSlot(Ally).Holder);
        Assert.Equal(LocationKind.Belt, new BeltSlot(Hero, 1).Kind);
        Assert.Equal(Hero, new BeltSlot(Hero, 1).Holder);
        Assert.Equal(LocationKind.Pack, new PackSlot(Ally, 4).Kind);
        Assert.Equal(Ally, new PackSlot(Ally, 4).Holder);
        Assert.Equal(LocationKind.PartyKeys, PartyKeys.Instance.Kind);
        Assert.Null(PartyKeys.Instance.Holder);
    }

    [Fact]
    public void Same_slot_names_one_unit_slot_and_party_keys_never_collide()
    {
        Assert.True(ItemLocation.SameSlot(new WeaponSetSlot(Hero, WeaponSetId.A, Hand.Main), new WeaponSetSlot(Hero, WeaponSetId.A, Hand.Main)));
        Assert.False(ItemLocation.SameSlot(new WeaponSetSlot(Hero, WeaponSetId.A, Hand.Main), new WeaponSetSlot(Hero, WeaponSetId.A, Hand.Off)));
        Assert.False(ItemLocation.SameSlot(new WeaponSetSlot(Hero, WeaponSetId.A, Hand.Main), new WeaponSetSlot(Hero, WeaponSetId.B, Hand.Main)));
        Assert.False(ItemLocation.SameSlot(new WeaponSetSlot(Hero, WeaponSetId.A, Hand.Main), new WeaponSetSlot(Ally, WeaponSetId.A, Hand.Main)));
        Assert.True(ItemLocation.SameSlot(new ArmourSlot(Hero), new ArmourSlot(Hero)));
        Assert.False(ItemLocation.SameSlot(new ArmourSlot(Hero), new ArmourSlot(Ally)));
        Assert.True(ItemLocation.SameSlot(new BeltSlot(Hero, 1), new BeltSlot(Hero, 1)));
        Assert.False(ItemLocation.SameSlot(new BeltSlot(Hero, 1), new BeltSlot(Hero, 0)));
        Assert.False(ItemLocation.SameSlot(new BeltSlot(Hero, 0), new PackSlot(Hero, 0)));
        Assert.True(ItemLocation.SameSlot(new PackSlot(Ally, 2), new PackSlot(Ally, 2)));
        Assert.False(ItemLocation.SameSlot(new PackSlot(Ally, 2), new PackSlot(Hero, 2)));
        Assert.False(ItemLocation.SameSlot(PartyKeys.Instance, PartyKeys.Instance));
    }

    [Fact]
    public void CheckItems_accepts_a_legal_inventory()
    {
        GameState.CheckItems(Map, Units, Legal, LegalNext, 5, fightCount: 0);
        GameState.CheckItems(Map, Units, [], 1, 0, fightCount: 0);
    }

    [Theory]
    [InlineData("next id 0", "nextItemId")]
    [InlineData("ids out of order", "items")]
    [InlineData("id repeated", "items")]
    [InlineData("id at next id", "items")]
    [InlineData("id 0", "items")]
    [InlineData("empty record id", "items")]
    [InlineData("stackMax 0", "items")]
    [InlineData("spent -1", "items")]
    [InlineData("spent at stackMax", "items")]
    [InlineData("origin floor -1", "items")]
    [InlineData("unknown unit", "items")]
    [InlineData("enemy holder", "items")]
    [InlineData("negative belt index", "items")]
    [InlineData("negative pack index", "items")]
    [InlineData("shared set hand", "items")]
    [InlineData("shared armour slot", "items")]
    [InlineData("shared belt index", "items")]
    [InlineData("shared pack index", "items")]
    [InlineData("coin -1", "coin")]
    public void CheckItems_refusals(string problem, string param)
    {
        var items = Legal;
        int next = LegalNext;
        int coin = 5;
        switch (problem)
        {
            case "next id 0": items = []; next = 0; break;
            case "ids out of order": items = items.SetItem(0, items[1]).SetItem(1, items[0]); break;
            case "id repeated": items = items.SetItem(1, items[1] with { Id = 1 }); break;
            case "id at next id": items = items.Add(Item(LegalNext, ItemFixtures.FloorKey, PartyKeys.Instance)); break;
            case "id 0": items = items.Insert(0, Item(0, ItemFixtures.FloorKey, PartyKeys.Instance)); break;
            case "empty record id": items = items.SetItem(0, items[0] with { Record = "" }); break;
            case "stackMax 0": items = items.SetItem(0, items[0] with { StackMax = 0 }); break;
            case "spent -1": items = items.SetItem(4, items[4] with { Spent = -1 }); break;
            case "spent at stackMax": items = items.SetItem(4, items[4] with { Spent = 3 }); break;
            case "origin floor -1": items = items.SetItem(0, items[0] with { Origin = new(ItemChannel.Container, -1) }); break;
            case "unknown unit": items = items.SetItem(6, items[6] with { Location = new PackSlot(new UnitId(9), 0) }); break;
            case "enemy holder": items = items.SetItem(6, items[6] with { Location = new PackSlot(Foe, 0) }); break;
            case "negative belt index": items = items.SetItem(5, items[5] with { Location = new BeltSlot(Hero, -1) }); break;
            case "negative pack index": items = items.SetItem(6, items[6] with { Location = new PackSlot(Hero, -1) }); break;
            case "shared set hand": items = items.SetItem(2, items[2] with { Location = new WeaponSetSlot(Hero, WeaponSetId.A, Hand.Off) }); break;
            case "shared armour slot": items = items.SetItem(7, items[7] with { Location = new ArmourSlot(Hero) }); break;
            case "shared belt index": items = items.SetItem(5, items[5] with { Location = new BeltSlot(Hero, 0) }); break;
            case "shared pack index": items = items.SetItem(7, items[7] with { Location = new PackSlot(Hero, 0) }); break;
            case "coin -1": coin = -1; break;
            default: throw new ArgumentOutOfRangeException(nameof(problem), problem, null);
        }

        var refused = Assert.Throws<ArgumentException>(() => GameState.CheckItems(Map, Units, items, next, coin, fightCount: 0));
        Assert.Equal(param, refused.ParamName);
    }

    [Fact]
    public void An_unknown_active_set_is_refused()
    {
        var unit = Fixtures.U(1, 0, 0) with { ActiveSet = (WeaponSetId)2 };

        var refused = Assert.Throws<ArgumentException>(() => GameState.Create(GridMap.Parse("."), [unit], 7));
        Assert.Equal("units", refused.ParamName);
    }
}
