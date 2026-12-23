using System.Collections.Immutable;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// The item events, the transition table and the inventory fold, the only writer of item state (M1-15a Task 4, plan
/// call 4).
/// </summary>
public class InventoryFoldTests
{
    private static readonly UnitId Hero = new(1);
    private static readonly UnitId Ally = new(2);
    private static readonly RulesContext Rules = ItemFixtures.Rules();
    private static readonly ItemOrigin Found = new(ItemChannel.Container, 1);

    private static GameState Empty() =>
        GameState.Create(GridMap.Parse("..."), [Fixtures.U(1, 0, 0), Fixtures.U(2, 1, 0)], 7);

    private static GameState InCombat(GameState s) => s with { Combat = new CombatState([Hero, Ally], 0, 1) };

    private static GameState Seed(params (string record, ItemLocation at, int count)[] items) =>
        ItemFixtures.Seed(Rules, Empty(), items).State;

    private static ItemInstance Item(GameState s, int id) => s.Items.Single(i => i.Id == id);

    private static ItemInstance New(int id, string record, ItemLocation at, int stackMax = 1, int spent = 0) =>
        new(id, record, at, stackMax, spent, true, Found);

    private static void Refused<TEvent>(GameState s, TEvent e, string because = "")
        where TEvent : GameEvent
    {
        var ex = Assert.Throws<InvalidOperationException>(() => InventoryFold.Apply(s, e));
        Assert.StartsWith(typeof(TEvent).Name, ex.Message, StringComparison.Ordinal);
        Assert.Contains(because, ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ItemCreated_adds_the_instance_and_advances_the_counter()
    {
        var s = Empty();
        var potion = New(1, ItemFixtures.HealingPotion, new BeltSlot(Hero, 0), stackMax: 3, spent: 1);

        var after = InventoryFold.Apply(s, new ItemCreated(potion));

        Assert.Equal<ItemInstance>([potion], after.Items);
        Assert.Equal(2, after.NextItemId);
        Assert.Equal(0, after.Coin);
        Assert.Empty(s.Items);
        Assert.Equal(1, s.NextItemId);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void ItemCreated_with_the_wrong_id_throws(int id) =>
        Refused(Empty(), new ItemCreated(New(id, ItemFixtures.Longsword, new PackSlot(Hero, 0))));

    [Theory]
    [InlineData(0, -1)]
    [InlineData(0, 0)]
    [InlineData(3, 3)]
    [InlineData(3, 4)]
    public void ItemCreated_with_spent_outside_the_stack_throws(int stackMax, int spent) =>
        Refused(Empty(), new ItemCreated(New(1, ItemFixtures.HealingPotion, new BeltSlot(Hero, 0), stackMax, spent)));

    [Theory]
    [InlineData("weaponSet")]
    [InlineData("armour")]
    [InlineData("belt")]
    [InlineData("pack")]
    public void ItemCreated_into_an_occupied_slot_throws(string kind)
    {
        ItemLocation at = kind switch
        {
            "weaponSet" => new WeaponSetSlot(Hero, WeaponSetId.B, Hand.Off),
            "armour" => new ArmourSlot(Hero),
            "belt" => new BeltSlot(Hero, 1),
            _ => new PackSlot(Hero, 2),
        };
        var record = kind == "belt" ? ItemFixtures.HealingPotion : ItemFixtures.Dagger;
        var s = Seed((record, at, 1));

        Refused(s, new ItemCreated(New(s.NextItemId, ItemFixtures.Handaxe, at)));
    }

    [Fact]
    public void ItemCreated_beside_occupied_slots_and_on_the_key_ring_succeeds()
    {
        var s = Seed(
            (ItemFixtures.Dagger, new PackSlot(Hero, 0), 1),
            (ItemFixtures.FloorKey, PartyKeys.Instance, 1));

        var after = InventoryFold.ApplyAll(s,
        [
            new ItemCreated(New(3, ItemFixtures.Dagger, new PackSlot(Ally, 0))),
            new ItemCreated(New(4, ItemFixtures.Dagger, new PackSlot(Hero, 1))),
            new ItemCreated(New(5, ItemFixtures.FloorKey, PartyKeys.Instance)),
        ]);

        Assert.Equal([1, 2, 3, 4, 5], after.Items.Select(i => i.Id));
        Assert.Equal(6, after.NextItemId);
    }

    [Fact]
    public void ItemMoved_changes_only_the_location()
    {
        var s = Seed((ItemFixtures.HealingPotion, new BeltSlot(Hero, 0), 2));
        var before = Item(s, 1);
        var to = new PackSlot(Hero, 4);

        var after = InventoryFold.Apply(s, new ItemMoved(1, before.Location, to));

        Assert.Equal(before with { Location = to }, Item(after, 1));
        Assert.Equal(s.NextItemId, after.NextItemId);
        Assert.Equal(s.Coin, after.Coin);
        Assert.Equal(before, Item(s, 1));
    }

    [Fact]
    public void ItemMoved_with_a_stale_from_throws()
    {
        var s = Seed((ItemFixtures.HealingPotion, new BeltSlot(Hero, 0), 2));

        Refused(s, new ItemMoved(1, new BeltSlot(Hero, 1), new PackSlot(Hero, 0)));
    }

    [Fact]
    public void ItemMoved_of_a_missing_item_or_to_its_own_place_throws()
    {
        var s = Seed((ItemFixtures.HealingPotion, new BeltSlot(Hero, 0), 2));

        Refused(s, new ItemMoved(2, new BeltSlot(Hero, 0), new PackSlot(Hero, 0)));
        Refused(s, new ItemMoved(1, new BeltSlot(Hero, 0), new BeltSlot(Hero, 0)));
    }

    [Theory]
    [InlineData("beltToArmour", "moves Belt to Armour, which")]
    [InlineData("packToPartyKeys", "moves Pack to PartyKeys, which")]
    [InlineData("inCombat", "moves Belt to Pack in combat")]
    public void ItemMoved_outside_the_table_throws(string row, string because)
    {
        var s = Seed((ItemFixtures.HealingPotion, new BeltSlot(Hero, 0), 1));
        var from = new BeltSlot(Hero, 0);
        switch (row)
        {
            case "beltToArmour":
                Refused(s, new ItemMoved(1, from, new ArmourSlot(Hero)), because);
                break;
            case "packToPartyKeys":
                var inPack = Seed((ItemFixtures.FloorKey, new PackSlot(Hero, 0), 1));
                Refused(inPack, new ItemMoved(1, new PackSlot(Hero, 0), PartyKeys.Instance), because);
                break;
            default:
                Refused(InCombat(s), new ItemMoved(1, from, new PackSlot(Hero, 0)), because);
                break;
        }
    }

    [Theory]
    [InlineData("don")]
    [InlineData("doff")]
    [InlineData("unitToUnit")]
    public void ItemEquipped_changes_only_the_location(string row)
    {
        var (from, to) = row switch
        {
            "don" => ((ItemLocation)new PackSlot(Ally, 0), (ItemLocation)new ArmourSlot(Hero)),
            "doff" => (new ArmourSlot(Ally), new PackSlot(Hero, 0)),
            "unitToUnit" => (new ArmourSlot(Ally), new ArmourSlot(Hero)),
            _ => throw new ArgumentOutOfRangeException(nameof(row), row, null),
        };
        var s = InventoryFold.ApplyAll(
            Seed((ItemFixtures.ChainMail, from, 1), (ItemFixtures.HealingPotion, new BeltSlot(Hero, 0), 2)),
            [new ItemChargeSpent(Ally, 1, "averb.ringed"), new ItemChargeSpent(Ally, 1, "prop.test")]);
        var before = Item(s, 1);
        Assert.Equal(2, before.Pools.Length);

        var after = InventoryFold.Apply(s, new ItemEquipped(1, from, to));

        Assert.Equal<ItemInstance>([before with { Location = to }, Item(s, 2)], after.Items);
        Assert.Equal(before.Pools.ToArray(), Item(after, 1).Pools.ToArray());
        Assert.Equal(StateDigest.Of(s), StateDigest.Of(after with { Items = s.Items }));
    }

    [Theory]
    [InlineData("missing", "names item 2, which does not exist")]
    [InlineData("staleFrom", "but it is at")]
    [InlineData("ownPlace", "moves an item to the place it is in")]
    [InlineData("packToPack", "moves Pack to Pack, which the transition table forbids")]
    [InlineData("armourToBelt", "moves Armour to Belt, which the transition table forbids")]
    [InlineData("armourToHand", "moves Armour to WeaponSet, which the transition table forbids")]
    [InlineData("armourToGround", "moves Armour to Ground, which the transition table forbids")]
    [InlineData("onInCombat", "moves Pack to Armour in combat, which the transition table forbids")]
    [InlineData("offInCombat", "moves Armour to Pack in combat, which the transition table forbids")]
    public void ItemEquipped_outside_its_rows_throws(string row, string because)
    {
        var worn = new ArmourSlot(Hero);
        var pack = new PackSlot(Hero, 0);
        var wearing = Seed((ItemFixtures.ChainMail, worn, 1));
        var packed = Seed((ItemFixtures.ChainMail, pack, 1));
        var (s, e) = row switch
        {
            "missing" => (packed, new ItemEquipped(2, pack, worn)),
            "staleFrom" => (packed, new ItemEquipped(1, new PackSlot(Hero, 1), worn)),
            "ownPlace" => (wearing, new ItemEquipped(1, worn, worn)),
            "packToPack" => (packed, new ItemEquipped(1, pack, new PackSlot(Ally, 0))),
            "armourToBelt" => (wearing, new ItemEquipped(1, worn, new BeltSlot(Hero, 0))),
            "armourToHand" => (wearing, new ItemEquipped(1, worn, new WeaponSetSlot(Hero, WeaponSetId.A, Hand.Main))),
            "armourToGround" => (wearing, new ItemEquipped(1, worn, new GroundSpot(new GridPos(1, 0), 0))),
            "onInCombat" => (InCombat(packed), new ItemEquipped(1, pack, worn)),
            "offInCombat" => (InCombat(wearing), new ItemEquipped(1, worn, pack)),
            _ => throw new ArgumentOutOfRangeException(nameof(row), row, null),
        };

        Refused(s, e, because);
    }

    [Fact]
    public void ItemMerged_moves_doses()
    {
        var s = Seed(
            (ItemFixtures.HealingPotion, new BeltSlot(Hero, 0), 1),
            (ItemFixtures.HealingPotion, new BeltSlot(Hero, 1), 1));

        var after = InventoryFold.Apply(s, new ItemMerged(2, 1, 1));

        var target = Assert.Single(after.Items);
        Assert.Equal(1, target.Id);
        Assert.Equal(2, target.Count);
        Assert.Equal(new BeltSlot(Hero, 0), target.Location);
        Assert.Equal(3, after.NextItemId);
    }

    [Fact]
    public void A_partial_merge_keeps_both()
    {
        var s = Seed(
            (ItemFixtures.HealingPotion, new PackSlot(Hero, 0), 2),
            (ItemFixtures.HealingPotion, new BeltSlot(Hero, 0), 2));

        var after = InventoryFold.Apply(s, new ItemMerged(1, 2, 1));

        Assert.Equal([1, 2], after.Items.Select(i => i.Id));
        Assert.Equal(1, Item(after, 1).Count);
        Assert.Equal(3, Item(after, 2).Count);
        Assert.Equal(new PackSlot(Hero, 0), Item(after, 1).Location);
        Assert.Equal(new BeltSlot(Hero, 0), Item(after, 2).Location);
    }

    [Theory]
    [InlineData("differentRecords", "into \"item.test.other.potion\"")]
    [InlineData("differentStackMax", "a stack of 3 into a stack of 4")]
    [InlineData("zeroDoses", "moves 0 doses")]
    [InlineData("aboveTargetRoom", "moves 3 doses from a count of 3 into room for 2")]
    [InlineData("aboveSourceCount", "moves 2 doses from a count of 1 into room for 2")]
    [InlineData("itself", "into itself")]
    [InlineData("missing", "names item 3")]
    [InlineData("outsideTheTable", "merges Pack into WeaponSet, which")]
    [InlineData("inCombat", "merges Belt into Pack in combat")]
    public void ItemMerged_refusals_throw(string refusal, string because)
    {
        var source = New(1, ItemFixtures.HealingPotion, new PackSlot(Hero, 0), stackMax: 3, spent: 1);
        var target = New(2, ItemFixtures.HealingPotion, new BeltSlot(Hero, 0), stackMax: 3, spent: 2);
        var doses = 1;
        var from = 1;
        var to = 2;
        switch (refusal)
        {
            case "differentRecords":
                target = target with { Record = "item.test.other.potion" };
                break;
            case "differentStackMax":
                target = target with { StackMax = 4, Spent = 3 };
                break;
            case "zeroDoses":
                doses = 0;
                break;
            case "aboveTargetRoom":
                // The target holds 1 of 3 (room 2); the source holds 3.
                source = source with { Spent = 0 };
                doses = 3;
                break;
            case "aboveSourceCount":
                // The source holds 1; the target holds 1 of 3 (room 2).
                source = source with { Spent = 2 };
                doses = 2;
                break;
            case "itself":
                to = 1;
                break;
            case "missing":
                to = 3;
                break;
            case "outsideTheTable":
                target = target with { Location = new WeaponSetSlot(Hero, WeaponSetId.A, Hand.Main) };
                break;
            case "inCombat":
                // Pack into Belt is Retrieve's in-combat row (M1-15b ruling 5); Belt into Pack has none.
                source = source with { Location = new BeltSlot(Hero, 1) };
                target = target with { Location = new PackSlot(Hero, 0) };
                break;
        }

        var s = InventoryFold.ApplyAll(Empty(), [new ItemCreated(source), new ItemCreated(target)]);
        if (refusal == "inCombat")
        {
            s = InCombat(s);
        }

        Refused(s, new ItemMerged(from, to, doses), because);
    }

    [Fact]
    public void Items_stay_in_increasing_id_order()
    {
        var s = Seed(
            (ItemFixtures.HealingPotion, new BeltSlot(Hero, 0), 1),
            (ItemFixtures.Longsword, new PackSlot(Hero, 0), 1),
            (ItemFixtures.HealingPotion, new PackSlot(Hero, 1), 1));

        var after = InventoryFold.ApplyAll(s,
        [
            new ItemCreated(New(4, ItemFixtures.Dagger, new WeaponSetSlot(Hero, WeaponSetId.A, Hand.Main))),
            new ItemMoved(2, new PackSlot(Hero, 0), new WeaponSetSlot(Hero, WeaponSetId.B, Hand.Main)),
            new ItemMerged(1, 3, 1),
            new ItemCreated(New(5, ItemFixtures.HealingPotion, new BeltSlot(Hero, 0), stackMax: 3, spent: 2)),
        ]);

        Assert.Equal([2, 3, 4, 5], after.Items.Select(i => i.Id));
        for (var i = 1; i < after.Items.Length; i++)
        {
            Assert.True(after.Items[i - 1].Id < after.Items[i].Id);
        }

        Assert.Equal(6, after.NextItemId);
    }

    [Fact]
    public void CoinChanged_adds_and_never_goes_below_zero()
    {
        var s = InventoryFold.Apply(Empty(), new CoinChanged(12, CoinSource.Found));
        Assert.Equal(12, s.Coin);

        s = InventoryFold.Apply(s, new CoinChanged(-12, CoinSource.Buy));
        Assert.Equal(0, s.Coin);

        Refused(s, new CoinChanged(-1, CoinSource.Buy));
    }

    [Fact]
    public void SupplyChanged_adds_and_never_goes_below_zero()
    {
        var s = InventoryFold.Apply(Empty(), new SupplyChanged(2, SupplySource.Start));
        Assert.Equal(2, s.Supply);
        Refused(s, new SupplyChanged(0, SupplySource.Rest), "by 0");

        s = InventoryFold.Apply(s, new SupplyChanged(-2, SupplySource.Rest));
        Assert.Equal(0, s.Supply);

        Refused(s, new SupplyChanged(-1, SupplySource.Rest), "from 0 to -1");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Using_a_dose_raises_spent(bool inCombat)
    {
        var s = Seed(
            (ItemFixtures.HealingPotion, new BeltSlot(Hero, 0), 2),
            (ItemFixtures.HealingPotion, new BeltSlot(Hero, 1), 2));
        s = inCombat ? InCombat(s) : s;
        var before = Item(s, 1);

        var after = InventoryFold.Apply(s, new ItemUsed(1, Hero, Hero, ItemUseMode.Self));

        Assert.Equal(1, Item(after, 1).Count);
        Assert.Equal<ItemInstance>([before with { Spent = before.Spent + 1 }, Item(s, 2)], after.Items);
        Assert.Equal(s, after with { Items = s.Items });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_last_dose_is_destroyed(bool inCombat)
    {
        var at = new BeltSlot(Hero, 0);
        var s = Seed((ItemFixtures.HealingPotion, at, 1), (ItemFixtures.HealingPotion, new BeltSlot(Hero, 1), 2));
        s = inCombat ? InCombat(s) : s;

        var after = InventoryFold.ApplyAll(s,
            [new ItemUsed(1, Hero, Hero, ItemUseMode.Self), new ItemDestroyed(1, at, DestroyReason.UsedUp)]);

        Assert.Equal<ItemInstance>([Item(s, 2)], after.Items);
        Assert.Equal(3, after.NextItemId);
        Assert.Equal(s, after with { Items = s.Items });
    }

    [Theory]
    [InlineData("usedUnknown", "names item 2, which does not exist")]
    [InlineData("usedByAnother", "which is not held by unit 2")]
    [InlineData("usedInThePack", "uses an item at Pack, which the transition table forbids")]
    [InlineData("usedAtCountZero", "which has no dose left")]
    [InlineData("destroyedUnknown", "names item 2, which does not exist")]
    [InlineData("destroyedWithADoseLeft", "which has 1 left")]
    [InlineData("destroyedFromTheWrongPlace", "but it is at")]
    [InlineData("destroyedInThePack", "destroys an item at Pack, which the transition table forbids")]
    public void Used_and_destroyed_refusals(string refusal, string because)
    {
        var belt = new BeltSlot(Hero, 0);
        var pack = new PackSlot(Hero, 0);
        var s = Seed((ItemFixtures.HealingPotion, belt, 1));
        var inPack = Seed((ItemFixtures.HealingPotion, pack, 1));
        var used = new ItemUsed(1, Hero, Hero, ItemUseMode.Self);
        var destroyed = new ItemDestroyed(1, belt, DestroyReason.UsedUp);
        switch (refusal)
        {
            case "usedUnknown":
                Refused(s, used with { Item = 2 }, because);
                break;
            case "usedByAnother":
                Refused(s, used with { Unit = Ally }, because);
                break;
            case "usedInThePack":
                Refused(inPack, used, because);
                break;
            case "usedAtCountZero":
                Refused(Emptied(s), used, because);
                break;
            case "destroyedUnknown":
                Refused(s, destroyed with { Item = 2 }, because);
                break;
            case "destroyedWithADoseLeft":
                Refused(s, destroyed, because);
                break;
            case "destroyedFromTheWrongPlace":
                Refused(Emptied(s), destroyed with { From = new BeltSlot(Hero, 1) }, because);
                break;
            case "destroyedInThePack":
                Refused(Emptied(inPack), destroyed with { From = pack }, because);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(refusal), refusal, null);
        }

        // Item 1 with no dose left, as it is between an ItemUsed and its ItemDestroyed.
        static GameState Emptied(GameState s) =>
            s with { Items = [Item(s, 1) with { Spent = Item(s, 1).StackMax }] };
    }

    [Fact]
    public void Other_events_leave_the_state_unchanged()
    {
        var s = Seed((ItemFixtures.HealingPotion, new BeltSlot(Hero, 0), 2));

        Assert.Same(s, InventoryFold.Apply(s, new TickAdvanced(5)));
    }

    [Fact]
    public void None_of_the_item_events_is_a_rule_event()
    {
        Type[] item =
        [
            typeof(ItemCreated), typeof(ItemMoved), typeof(ItemMerged), typeof(CoinChanged), typeof(ItemUsed),
            typeof(ItemDestroyed), typeof(SupplyChanged), typeof(ItemEquipped),
        ];

        Assert.DoesNotContain(RuleEvents.Core, r => item.Contains(r.EventType));
    }

    [Fact]
    public void Seed_builds_created_events_from_the_records()
    {
        var (state, events) = ItemFixtures.Seed(Rules, Empty(),
            (ItemFixtures.HealingPotion, new BeltSlot(Hero, 0), 2),
            (ItemFixtures.Longsword, new PackSlot(Hero, 0), 1));

        Assert.Equal(2, events.Length);
        var potion = Assert.IsType<ItemCreated>(events[0]).Item;
        Assert.Equal((1, 3, 1, Found), (potion.Id, potion.StackMax, potion.Spent, potion.Origin));
        var sword = Assert.IsType<ItemCreated>(events[1]).Item;
        Assert.Equal((2, 1, 0), (sword.Id, sword.StackMax, sword.Spent));
        Assert.Equal<ItemInstance>([potion, sword], state.Items);
        Assert.Equal(3, state.NextItemId);
    }

    [Theory]
    [InlineData(LocationKind.WeaponSet, LocationKind.Belt, true, false)]
    [InlineData(LocationKind.Belt, LocationKind.Pack, true, false)]
    [InlineData(LocationKind.Pack, LocationKind.WeaponSet, true, true)]
    [InlineData(LocationKind.Pack, LocationKind.Pack, true, false)]
    [InlineData(LocationKind.WeaponSet, LocationKind.WeaponSet, true, true)]
    [InlineData(LocationKind.Belt, LocationKind.Belt, true, false)]
    [InlineData(LocationKind.Pack, LocationKind.Belt, true, true)]
    [InlineData(LocationKind.Armour, LocationKind.Pack, false, false)]
    [InlineData(LocationKind.Pack, LocationKind.Armour, false, false)]
    [InlineData(LocationKind.PartyKeys, LocationKind.Pack, false, false)]
    [InlineData(LocationKind.Belt, LocationKind.PartyKeys, false, false)]
    public void Moved_rows_out_of_combat(LocationKind from, LocationKind to, bool allowed, bool inCombatAllowed)
    {
        Assert.Equal(allowed, Transitions.Allows(from, to, false, TransitionEvent.Moved));
        Assert.Equal(inCombatAllowed, Transitions.Allows(from, to, true, TransitionEvent.Moved));
    }

    [Theory]
    [InlineData(LocationKind.Belt, LocationKind.Pack, true, false)]
    [InlineData(LocationKind.Pack, LocationKind.Belt, true, true)]
    [InlineData(LocationKind.Belt, LocationKind.Belt, true, false)]
    [InlineData(LocationKind.Pack, LocationKind.Pack, true, false)]
    [InlineData(LocationKind.WeaponSet, LocationKind.Pack, false, false)]
    [InlineData(LocationKind.Belt, LocationKind.WeaponSet, false, false)]
    [InlineData(LocationKind.Armour, LocationKind.Belt, false, false)]
    [InlineData(LocationKind.PartyKeys, LocationKind.PartyKeys, false, false)]
    public void Merged_rows_out_of_combat(LocationKind from, LocationKind to, bool allowed, bool inCombatAllowed)
    {
        Assert.Equal(allowed, Transitions.Allows(from, to, false, TransitionEvent.Merged));
        Assert.Equal(inCombatAllowed, Transitions.Allows(from, to, true, TransitionEvent.Merged));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ItemDropped_moves_a_carried_item_to_the_ground(bool inCombat)
    {
        var s = Seed((ItemFixtures.Longsword, new CarriedBy(Ally), 1));
        if (inCombat)
        {
            s = ItemFixtures.Fight(s, Hero, Ally);
        }

        var spot = new GroundSpot(new GridPos(1, 0), s.FightCount);
        var after = InventoryFold.Apply(s, new ItemDropped(1, Ally, new CarriedBy(Ally), spot, DropReason.Death));

        Assert.Equal(spot, Item(after, 1).Location);
        Assert.Equal(Item(s, 1) with { Location = spot }, Item(after, 1));
        Assert.Equal(s.NextItemId, after.NextItemId);
    }

    [Theory]
    [InlineData("staleFrom", "but it is at")]
    [InlineData("wrongUnit", "which it does not hold")]
    [InlineData("missing", "names item 2")]
    [InlineData("fromTheGround", "which it does not hold")]
    public void ItemDropped_refuses_a_wrong_from_or_unit(string refusal, string because)
    {
        var s = Seed((ItemFixtures.Longsword, new PackSlot(Ally, 0), 1));
        var spot = new GroundSpot(new GridPos(1, 0), 0);
        switch (refusal)
        {
            case "staleFrom":
                Refused(s, new ItemDropped(1, Ally, new PackSlot(Ally, 1), spot, DropReason.Death), because);
                break;
            case "wrongUnit":
                Refused(s, new ItemDropped(1, Hero, new PackSlot(Ally, 0), spot, DropReason.Death), because);
                break;
            case "missing":
                Refused(s, new ItemDropped(2, Ally, new PackSlot(Ally, 0), spot, DropReason.Death), because);
                break;
            default:
                // A place no unit holds (the ground, the key ring) is never a dropping unit's.
                var onGround = InventoryFold.ApplyAll(Empty(), [new ItemCreated(New(1, ItemFixtures.Longsword, spot))]);
                Refused(onGround, new ItemDropped(1, Ally, spot, new GroundSpot(new GridPos(2, 0), 0), DropReason.Death), because);
                break;
        }
    }

    [Fact]
    public void ItemClaimed_moves_a_ground_item_to_claimed_in_combat_only()
    {
        var ground = new GroundSpot(new GridPos(1, 0), 1);
        var outOfCombat = InventoryFold.ApplyAll(Empty(), [new ItemCreated(New(1, ItemFixtures.Longsword, ground))]);
        var claim = new ItemClaimed(1, ground, new ClaimedBy(Hero, 1));

        Refused(outOfCombat, claim, "claims Ground, which the transition table forbids");

        var fight = ItemFixtures.Fight(outOfCombat, Hero, Ally);
        var after = InventoryFold.Apply(fight, claim);
        Assert.Equal(new ClaimedBy(Hero, 1), Item(after, 1).Location);

        // Only a ground item may be claimed, and only from where it is.
        var inPack = ItemFixtures.Fight(Seed((ItemFixtures.Longsword, new PackSlot(Hero, 0), 1)), Hero, Ally);
        Refused(inPack, new ItemClaimed(1, new PackSlot(Hero, 0), new ClaimedBy(Hero, 1)), "claims Pack in combat");
        Refused(fight, new ItemClaimed(1, new GroundSpot(new GridPos(2, 0), 1), new ClaimedBy(Hero, 1)), "but it is at");
    }

    [Fact]
    public void WeaponSetsSwapped_flips_the_active_set()
    {
        var s = Empty();
        Assert.Equal(WeaponSetId.A, Inventory.Active(s, Hero));

        var once = InventoryFold.Apply(s, new WeaponSetsSwapped(Hero));
        Assert.Equal(WeaponSetId.B, Inventory.Active(once, Hero));
        Assert.Equal(WeaponSetId.A, Inventory.Active(once, Ally));

        var twice = InventoryFold.Apply(once, new WeaponSetsSwapped(Hero));
        Assert.Equal(WeaponSetId.A, Inventory.Active(twice, Hero));
        Assert.Equal(s.Items, twice.Items);
    }

    [Fact]
    public void WeaponSetsSwapped_for_an_unknown_unit_throws() =>
        Refused(Empty(), new WeaponSetsSwapped(new UnitId(9)), "names unit 9, which does not exist");

    [Fact]
    public void ApplyAll_tracks_combat_across_the_stream()
    {
        var ground = new GroundSpot(new GridPos(1, 0), 1);
        var s = InventoryFold.ApplyAll(Empty(),
            [new ItemCreated(New(1, ItemFixtures.HealingPotion, ground, stackMax: 3))]);
        Assert.False(s.CombatActive);

        var pickUp = new ItemMoved(1, ground, new BeltSlot(Hero, 0));
        var after = InventoryFold.ApplyAll(s,
        [
            new CombatStarted([]),
            pickUp,
            new CombatEnded(CombatEndReason.Win),
            new ItemMoved(1, new BeltSlot(Hero, 0), new PackSlot(Hero, 0)),
        ]);
        Assert.Equal(new PackSlot(Hero, 0), Item(after, 1).Location);

        var ex = Assert.Throws<InvalidOperationException>(() => InventoryFold.ApplyAll(s, [pickUp]));
        Assert.Contains("moves Ground to Belt, which the transition table forbids", ex.Message, StringComparison.Ordinal);
    }
}
