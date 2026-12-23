using System.Collections.Immutable;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;
using static Dungeon.Core.Tests.ContestKit;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// The out-of-combat party-view command, <see cref="MoveItemCommand"/> (M1-15a Task 6, plan call 6): moves, merges and
/// exchanges, the refusals in their order, and that the command takes no tick and draws nothing.
/// </summary>
public class PartyViewTests
{
    private const string GearStrength = "gear.test.strength.plus1";

    private static readonly UnitId Hero = new(1);
    private static readonly UnitId Ally = new(2);
    private static readonly UnitId Foe = new(3);
    private static readonly RulesContext Rules = ItemFixtures.Rules(Def(GearStrength, "gear", Add("strength", 1)));

    private const string Sword = ItemFixtures.Longsword;
    private const string Dagger = ItemFixtures.Dagger;
    private const string Handaxe = ItemFixtures.Handaxe;
    private const string Greataxe = ItemFixtures.Greataxe;
    private const string Shield = ItemFixtures.Shield;
    private const string Mail = ItemFixtures.ChainMail;
    private const string Potion = ItemFixtures.HealingPotion;
    private const string Key = ItemFixtures.FloorKey;

    // Two party units (Strength 0: pack 3, belt 2) and an enemy.
    private static GameState Empty() =>
        GameState.Create(
            GridMap.Parse("...."),
            [Fixtures.U(1, 0, 0), Fixtures.U(2, 1, 0), new Unit(Foe, new GridPos(3, 0), Faction.Enemy, [], Fixtures.EnemyStats, 12)],
            7);

    private static GameState Seed(params (string record, ItemLocation at, int count)[] items) => Seed(Empty(), items);

    private static GameState Seed(GameState s, params (string record, ItemLocation at, int count)[] items) =>
        ItemFixtures.Seed(Rules, s, items).State;

    // An instance created with a stored stackMax other than the record's.
    private static GameState AddStack(GameState s, string record, ItemLocation at, int stackMax, int count) =>
        InventoryFold.Apply(s, new ItemCreated(new ItemInstance(
            s.NextItemId, record, at, stackMax, stackMax - count, true, new ItemOrigin(ItemChannel.Container, 1))));

    private static GameState Fighting(GameState s) => s with { Combat = new CombatState([Hero, Ally], 0, 1) };

    private static PackSlot PackAt(UnitId u, int i) => new(u, i);

    private static BeltSlot BeltAt(UnitId u, int i) => new(u, i);

    private static WeaponSetSlot HandAt(UnitId u, WeaponSetId set, Hand hand) => new(u, set, hand);

    private static ItemPlace ToPack(UnitId u) => new(PlaceKind.Pack, u);

    private static ItemPlace ToBelt(UnitId u, int i) => new(PlaceKind.Belt, u, Index: i);

    private static ItemPlace ToHand(UnitId u, WeaponSetId set, Hand hand) => new(PlaceKind.WeaponSet, u, set, hand);

    private static ItemPlace ToArmour(UnitId u) => new(PlaceKind.Armour, u);

    private static MoveItemCommand Move(int item, ItemPlace to) => new(item, to);

    private static ItemInstance Item(GameState s, int id) => Inventory.Find(s, id)!;

    private static int PackFree(GameState s, UnitId u) => Inventory.PackCapacity(Rules, s, u) - Inventory.PackUsed(Rules, s, u);

    /// <summary>
    /// Applies an accepted move and checks what every accepted move keeps: no tick, no draw, no event sequence; the item
    /// state is the fold of the events; nothing else changed; the final items are well formed; and doses are conserved
    /// per record (nothing duplicated or lost).
    /// </summary>
    private static StepResult Accepted(GameState s, MoveItemCommand command, RulesContext? rules = null)
    {
        var r = Engine.Apply(s, command, rules ?? Rules);
        Assert.Equal(CommandError.None, r.Error);
        Assert.NotEmpty(r.Events);
        Assert.All(r.Events, e => Assert.True(e is ItemMoved or ItemMerged, $"Unexpected event {e}."));

        Assert.Equal(s.Tick, r.State.Tick);
        Assert.Equal(s.Phase, r.State.Phase);
        Assert.Equal(s.Step, r.State.Step);
        Assert.Equal(s.NextEventSeq, r.State.NextEventSeq);
        Assert.Equal(s.Rng.Combat.Counter, r.State.Rng.Combat.Counter);
        Assert.Equal(s.Rng.Shrine.Counter, r.State.Rng.Shrine.Counter);

        // The fold is the only writer: the result's items are exactly the events folded onto the state before.
        var folded = InventoryFold.ApplyAll(s, r.Events);
        Assert.True(folded.Items.SequenceEqual(r.State.Items));
        Assert.Equal(StateDigest.Of(folded), StateDigest.Of(r.State));

        // Nothing but item state changed (held-frame handling, trigger dispatch and the settle loop included).
        Assert.Equal(StateDigest.Of(s), StateDigest.Of(r.State with { Items = s.Items, NextItemId = s.NextItemId, Coin = s.Coin }));
        Assert.Equal(s.NextItemId, r.State.NextItemId);
        Assert.Equal(s.Coin, r.State.Coin);

        GameState.CheckItems(r.State.Map, r.State.Units, r.State.Items, r.State.NextItemId, r.State.Coin, r.State.FightCount);
        Assert.Equal(Doses(s), Doses(r.State));
        return r;
    }

    // Doses per record, in ordinal record order.
    private static (string Record, int Count)[] Doses(GameState s) =>
        [.. s.Items.GroupBy(i => i.Record, StringComparer.Ordinal).Select(g => (g.Key, g.Sum(i => i.Count))).OrderBy(x => x.Key, StringComparer.Ordinal)];

    /// <summary>A refusal costs nothing: the same state, no events, the same digest, counters, tick, phase and event seq.</summary>
    private static void Refused(GameState s, MoveItemCommand command, CommandError error, RulesContext? rules = null)
    {
        var digest = StateDigest.Of(s);
        var r = Engine.Apply(s, command, rules ?? Rules);
        Assert.Equal(error, r.Error);
        Assert.Same(s, r.State);
        Assert.Empty(r.Events);
        Assert.Equal(digest, StateDigest.Of(r.State));
        Assert.Equal(s.Rng.Combat.Counter, r.State.Rng.Combat.Counter);
        Assert.Equal(s.Rng.Shrine.Counter, r.State.Rng.Shrine.Counter);
        Assert.Equal(s.Tick, r.State.Tick);
        Assert.Equal(s.Phase, r.State.Phase);
        Assert.Equal(s.NextEventSeq, r.State.NextEventSeq);
    }

    // --- Moves ---

    [Fact]
    public void A_longsword_moves_from_the_pack_to_set_B_main()
    {
        var s = Seed((Sword, PackAt(Hero, 0), 1), (Potion, PackAt(Hero, 1), 2));
        Assert.Equal(1, PackFree(s, Hero));

        var r = Accepted(s, Move(1, ToHand(Hero, WeaponSetId.B, Hand.Main)));

        Assert.Equal<GameEvent>([new ItemMoved(1, PackAt(Hero, 0), HandAt(Hero, WeaponSetId.B, Hand.Main))], r.Events);
        Assert.Equal(HandAt(Hero, WeaponSetId.B, Hand.Main), Item(r.State, 1).Location);
        Assert.Equal(2, PackFree(r.State, Hero));
    }

    [Fact]
    public void A_potion_moves_from_the_pack_to_an_empty_belt_slot()
    {
        var s = Seed((Potion, PackAt(Hero, 0), 2));

        var r = Accepted(s, Move(1, ToBelt(Hero, 1)));

        Assert.Equal<GameEvent>([new ItemMoved(1, PackAt(Hero, 0), BeltAt(Hero, 1))], r.Events);
        Assert.Equal(2, Item(r.State, 1).Count);
    }

    [Fact]
    public void Moving_into_the_pack_takes_the_next_index()
    {
        var s = Seed(
            (Dagger, PackAt(Hero, 4), 1),
            (Sword, PackAt(Hero, 1), 1),
            (Handaxe, HandAt(Hero, WeaponSetId.A, Hand.Main), 1));

        var r = Accepted(s, Move(3, ToPack(Hero)));
        Assert.Equal<GameEvent>([new ItemMoved(3, HandAt(Hero, WeaponSetId.A, Hand.Main), PackAt(Hero, 5))], r.Events);

        // An empty pack starts at 0.
        var other = Accepted(r.State, Move(2, ToPack(Ally)));
        Assert.Equal<GameEvent>([new ItemMoved(2, PackAt(Hero, 1), PackAt(Ally, 0))], other.Events);
    }

    [Fact]
    public void Weapon_sets_rearrange_between_units()
    {
        var s = Seed((Sword, HandAt(Hero, WeaponSetId.A, Hand.Main), 1), (Shield, HandAt(Ally, WeaponSetId.B, Hand.Off), 1));

        var r = Accepted(s, Move(1, ToHand(Ally, WeaponSetId.B, Hand.Main)));
        Assert.Equal<GameEvent>([new ItemMoved(1, HandAt(Hero, WeaponSetId.A, Hand.Main), HandAt(Ally, WeaponSetId.B, Hand.Main))], r.Events);

        var back = Accepted(r.State, Move(2, ToHand(Hero, WeaponSetId.A, Hand.Off)));
        Assert.Equal<GameEvent>([new ItemMoved(2, HandAt(Ally, WeaponSetId.B, Hand.Off), HandAt(Hero, WeaponSetId.A, Hand.Off))], back.Events);
    }

    // --- Stacks ---

    [Fact]
    public void A_potion_moved_onto_a_matching_belt_stack_merges_and_the_source_is_deleted()
    {
        var s = Seed((Potion, BeltAt(Hero, 0), 1), (Potion, PackAt(Hero, 0), 2));

        var r = Accepted(s, Move(2, ToBelt(Hero, 0)));

        Assert.Equal<GameEvent>([new ItemMerged(2, 1, 2)], r.Events);
        Assert.Null(Inventory.Find(r.State, 2));
        Assert.Equal(3, Item(r.State, 1).Count);
        Assert.Equal(0, Inventory.PackUsed(Rules, r.State, Hero));
    }

    [Fact]
    public void A_partial_merge_leaves_the_remainder_at_the_source()
    {
        var s = Seed((Potion, BeltAt(Hero, 0), 2), (Potion, BeltAt(Hero, 1), 3));

        var r = Accepted(s, Move(2, ToBelt(Hero, 0)));

        Assert.Equal<GameEvent>([new ItemMerged(2, 1, 1)], r.Events);
        Assert.Equal(3, Item(r.State, 1).Count);
        Assert.Equal(2, Item(r.State, 2).Count);
        Assert.Equal(BeltAt(Hero, 1), Item(r.State, 2).Location);
    }

    [Fact]
    public void Moving_a_stack_to_the_pack_fills_matching_pack_stacks_lowest_index_first_then_a_new_slot()
    {
        var s = Seed((Potion, PackAt(Hero, 2), 2), (Potion, PackAt(Hero, 0), 2), (Potion, BeltAt(Hero, 0), 3));

        var r = Accepted(s, Move(3, ToPack(Hero)));

        Assert.Equal<GameEvent>(
            [new ItemMerged(3, 2, 1), new ItemMerged(3, 1, 1), new ItemMoved(3, BeltAt(Hero, 0), PackAt(Hero, 3))],
            r.Events);
        Assert.Equal(3, Item(r.State, 1).Count);
        Assert.Equal(3, Item(r.State, 2).Count);
        Assert.Equal(1, Item(r.State, 3).Count);
        Assert.Equal(3, Inventory.PackUsed(Rules, r.State, Hero));
    }

    [Fact]
    public void A_remainder_that_does_not_fit_the_pack_stays_at_the_source()
    {
        // Pack 3/3: a shield and a potion stack with room for one.
        var s = Seed((Shield, PackAt(Hero, 0), 1), (Potion, PackAt(Hero, 1), 2), (Potion, BeltAt(Hero, 0), 3));

        var r = Accepted(s, Move(3, ToPack(Hero)));

        Assert.Equal<GameEvent>([new ItemMerged(3, 2, 1)], r.Events);
        Assert.Equal(3, Item(r.State, 2).Count);
        Assert.Equal(2, Item(r.State, 3).Count);
        Assert.Equal(BeltAt(Hero, 0), Item(r.State, 3).Location);
    }

    [Fact]
    public void Stacks_with_different_stored_stackMax_do_not_merge()
    {
        var s = AddStack(Empty(), Potion, BeltAt(Hero, 0), stackMax: 2, count: 1);
        s = Seed(s, (Potion, BeltAt(Hero, 1), 1));

        var r = Accepted(s, Move(2, ToBelt(Hero, 0)));

        Assert.Equal<GameEvent>([new ItemMoved(1, BeltAt(Hero, 0), BeltAt(Hero, 1)), new ItemMoved(2, BeltAt(Hero, 1), BeltAt(Hero, 0))], r.Events);

        // Into a pack: no merge either, so the stack takes a new slot.
        var p = AddStack(Empty(), Potion, PackAt(Hero, 0), stackMax: 2, count: 1);
        p = Seed(p, (Potion, BeltAt(Hero, 0), 1));
        var q = Accepted(p, Move(2, ToPack(Hero)));
        Assert.Equal<GameEvent>([new ItemMoved(2, BeltAt(Hero, 0), PackAt(Hero, 1))], q.Events);
    }

    // --- Exchange ---

    [Fact]
    public void Moving_onto_an_occupied_hand_exchanges_the_two()
    {
        var s = Seed((Sword, HandAt(Hero, WeaponSetId.A, Hand.Main), 1), (Handaxe, PackAt(Hero, 0), 1));

        var r = Accepted(s, Move(2, ToHand(Hero, WeaponSetId.A, Hand.Main)));

        Assert.Equal<GameEvent>(
            [
                new ItemMoved(1, HandAt(Hero, WeaponSetId.A, Hand.Main), PackAt(Hero, 0)),
                new ItemMoved(2, PackAt(Hero, 0), HandAt(Hero, WeaponSetId.A, Hand.Main)),
            ],
            r.Events);
    }

    [Fact]
    public void A_same_set_main_and_off_exchange_is_allowed_out_of_combat()
    {
        // The party view's form of the hand swap (M1-16c-2 Task 14): the main hand moved onto the off hand gives the swap's two ItemMoved, in its order.
        var s = Seed((Dagger, HandAt(Hero, WeaponSetId.A, Hand.Main), 1), (Handaxe, HandAt(Hero, WeaponSetId.A, Hand.Off), 1));

        var r = Accepted(s, Move(1, ToHand(Hero, WeaponSetId.A, Hand.Off)));

        Assert.Equal<GameEvent>(
            [
                new ItemMoved(2, HandAt(Hero, WeaponSetId.A, Hand.Off), HandAt(Hero, WeaponSetId.A, Hand.Main)),
                new ItemMoved(1, HandAt(Hero, WeaponSetId.A, Hand.Main), HandAt(Hero, WeaponSetId.A, Hand.Off)),
            ],
            r.Events);
        Assert.Equal(HandAt(Hero, WeaponSetId.A, Hand.Off), Item(r.State, 1).Location);
        Assert.Equal(HandAt(Hero, WeaponSetId.A, Hand.Main), Item(r.State, 2).Location);
    }

    [Theory]
    [InlineData("pack")]
    [InlineData("setB")]
    public void Moving_the_light_main_of_a_light_pair_to_the_pack_or_set_B_is_HandBlocked(string to)
    {
        var s = Seed((Dagger, HandAt(Hero, WeaponSetId.A, Hand.Main), 1), (Handaxe, HandAt(Hero, WeaponSetId.A, Hand.Off), 1));

        Refused(s, Move(1, to == "pack" ? ToPack(Hero) : ToHand(Hero, WeaponSetId.B, Hand.Main)), CommandError.HandBlocked);
    }

    [Fact]
    public void A_pack_item_sent_to_its_own_pack_is_InvalidTarget()
    {
        var s = Seed((Sword, PackAt(Hero, 0), 1), (Potion, PackAt(Hero, 1), 1), (Potion, PackAt(Hero, 2), 1));

        Refused(s, Move(1, ToPack(Hero)), CommandError.InvalidTarget);

        // The command never consolidates stacks inside one pack.
        Refused(s, Move(3, ToPack(Hero)), CommandError.InvalidTarget);
    }

    [Fact]
    public void A_pack_to_pack_move_between_two_units_is_accepted()
    {
        var s = Seed((Sword, PackAt(Hero, 0), 1), (Dagger, PackAt(Ally, 3), 1));

        var r = Accepted(s, Move(1, ToPack(Ally)));

        Assert.Equal<GameEvent>([new ItemMoved(1, PackAt(Hero, 0), PackAt(Ally, 4))], r.Events);
    }

    [Fact]
    public void Moving_onto_a_full_matching_stack_exchanges()
    {
        var s = Seed((Potion, BeltAt(Hero, 0), 3), (Potion, BeltAt(Hero, 1), 2));

        var r = Accepted(s, Move(2, ToBelt(Hero, 0)));

        Assert.Equal<GameEvent>([new ItemMoved(1, BeltAt(Hero, 0), BeltAt(Hero, 1)), new ItemMoved(2, BeltAt(Hero, 1), BeltAt(Hero, 0))], r.Events);
    }

    [Fact]
    public void An_exchange_whose_occupant_overfills_the_source_pack_is_PackFull()
    {
        var s = Seed((Sword, PackAt(Hero, 0), 1), (Shield, PackAt(Hero, 1), 1), (Greataxe, HandAt(Hero, WeaponSetId.A, Hand.Main), 1));
        Assert.Equal(0, PackFree(s, Hero));

        Refused(s, Move(1, ToHand(Hero, WeaponSetId.A, Hand.Main)), CommandError.PackFull);
    }

    [Fact]
    public void An_exchange_fits_because_the_item_left_the_pack()
    {
        var s = Seed((Sword, PackAt(Hero, 0), 1), (Shield, PackAt(Hero, 1), 1), (Dagger, HandAt(Hero, WeaponSetId.A, Hand.Main), 1));

        var r = Accepted(s, Move(1, ToHand(Hero, WeaponSetId.A, Hand.Main)));

        Assert.Equal<GameEvent>(
            [
                new ItemMoved(3, HandAt(Hero, WeaponSetId.A, Hand.Main), PackAt(Hero, 0)),
                new ItemMoved(1, PackAt(Hero, 0), HandAt(Hero, WeaponSetId.A, Hand.Main)),
            ],
            r.Events);
        Assert.Equal(3, Inventory.PackUsed(Rules, r.State, Hero));
        Assert.Equal(3, Inventory.PackCapacity(Rules, r.State, Hero));
    }

    [Fact]
    public void A_belt_to_belt_move_at_capacity_is_accepted()
    {
        var s = Seed((Potion, BeltAt(Hero, 1), 2));
        Assert.Equal(2, Inventory.BeltCapacity(Rules, s, Hero));

        var r = Accepted(s, Move(1, ToBelt(Hero, 0)));

        Assert.Equal<GameEvent>([new ItemMoved(1, BeltAt(Hero, 1), BeltAt(Hero, 0))], r.Events);

        // And back to the last slot the capacity allows.
        Accepted(r.State, Move(1, ToBelt(Hero, 1)));
    }

    [Fact]
    public void A_potion_in_a_hand_moves_whole_to_a_pack_holding_a_matching_stack()
    {
        var s = Seed((Potion, HandAt(Hero, WeaponSetId.A, Hand.Main), 2), (Potion, PackAt(Hero, 0), 1));

        var r = Accepted(s, Move(1, ToPack(Hero)));

        Assert.Equal<GameEvent>([new ItemMoved(1, HandAt(Hero, WeaponSetId.A, Hand.Main), PackAt(Hero, 1))], r.Events);
        Assert.Equal(2, Item(r.State, 1).Count);
        Assert.Equal(1, Item(r.State, 2).Count);
    }

    // --- Refusals, one each ---

    [Fact]
    public void UnknownItem() =>
        Refused(Seed((Sword, PackAt(Hero, 0), 1)), Move(2, ToHand(Hero, WeaponSetId.A, Hand.Main)), CommandError.UnknownItem);

    [Fact]
    public void UnknownUnit() =>
        Refused(Seed((Sword, PackAt(Hero, 0), 1)), Move(1, ToPack(new UnitId(99))), CommandError.UnknownUnit);

    [Fact]
    public void InCombat()
    {
        var s = Fighting(Seed((Sword, PackAt(Hero, 0), 1)));

        Refused(s, Move(1, ToHand(Hero, WeaponSetId.A, Hand.Main)), CommandError.InCombat);
    }

    [Theory]
    [InlineData("key")]
    [InlineData("keyInPack")]
    [InlineData("enemyOwner")]
    [InlineData("indexOnPack")]
    [InlineData("indexOnHand")]
    [InlineData("setBOnBelt")]
    [InlineData("handOffOnArmour")]
    [InlineData("swordOntoTheBody")]
    [InlineData("potionOntoTheBody")]
    [InlineData("ownHand")]
    [InlineData("ownBeltSlot")]
    [InlineData("negativeBeltIndex")]
    public void InvalidTarget(string name)
    {
        var s = Seed(
            (Sword, HandAt(Hero, WeaponSetId.A, Hand.Main), 1),
            (Potion, BeltAt(Hero, 0), 1),
            (Key, PartyKeys.Instance, 1),
            (Key, PackAt(Hero, 0), 1),
            (Mail, PackAt(Ally, 0), 1));
        var command = name switch
        {
            "key" => Move(3, ToPack(Hero)),
            "keyInPack" => Move(4, ToPack(Ally)),
            "enemyOwner" => Move(1, ToHand(Foe, WeaponSetId.A, Hand.Main)),
            "indexOnPack" => Move(1, new ItemPlace(PlaceKind.Pack, Hero, Index: 1)),
            "indexOnHand" => Move(1, new ItemPlace(PlaceKind.WeaponSet, Hero, WeaponSetId.B, Hand.Main, 1)),
            "setBOnBelt" => Move(2, new ItemPlace(PlaceKind.Belt, Hero, WeaponSetId.B, Hand.Main, 1)),
            "handOffOnArmour" => Move(5, new ItemPlace(PlaceKind.Armour, Hero, Hand: Hand.Off)),
            "swordOntoTheBody" => Move(1, ToArmour(Hero)),
            "potionOntoTheBody" => Move(2, ToArmour(Hero)),
            "ownHand" => Move(1, ToHand(Hero, WeaponSetId.A, Hand.Main)),
            "ownBeltSlot" => Move(2, ToBelt(Hero, 0)),
            _ => Move(2, ToBelt(Hero, -1)),
        };

        Refused(s, command, CommandError.InvalidTarget);
    }

    [Theory]
    [InlineData("armourOut")]
    [InlineData("armourIn")]
    [InlineData("mailToTheBelt")]
    public void RestOnly(string name)
    {
        var s = Seed((Mail, new ArmourSlot(Hero), 1), (Mail, PackAt(Ally, 0), 1));
        var command = name switch
        {
            "armourOut" => Move(1, ToPack(Hero)),
            "armourIn" => Move(2, ToArmour(Ally)),
            _ => Move(1, ToBelt(Hero, 0)),
        };

        Refused(s, command, CommandError.RestOnly);
    }

    [Theory]
    [InlineData("swordToTheBelt")]
    [InlineData("packSwordOntoABeltPotion")]
    [InlineData("beltPotionOntoAHeldSword")]
    public void NotBeltable(string name)
    {
        var s = Seed((Sword, PackAt(Hero, 0), 1), (Potion, BeltAt(Hero, 0), 1), (Sword, HandAt(Hero, WeaponSetId.A, Hand.Main), 1));
        var command = name switch
        {
            "swordToTheBelt" => Move(1, ToBelt(Hero, 1)),
            "packSwordOntoABeltPotion" => Move(1, ToBelt(Hero, 0)),
            _ => Move(2, ToHand(Hero, WeaponSetId.A, Hand.Main)),
        };

        Refused(s, command, CommandError.NotBeltable);
    }

    [Theory]
    [InlineData("nonLightMainOfALightPair", CommandError.HandBlocked)]
    [InlineData("lightMainOutWhileALightOffStays", CommandError.HandBlocked)]
    [InlineData("twoHanderWithTheOffOccupied", CommandError.HandBlocked)]
    [InlineData("shieldInTheMain", CommandError.WrongHand)]
    [InlineData("potionInTheOff", CommandError.WrongHand)]
    public void WrongHand_and_HandBlocked(string name, CommandError error)
    {
        var s = Seed(
            (Dagger, HandAt(Hero, WeaponSetId.A, Hand.Main), 1),
            (Handaxe, HandAt(Hero, WeaponSetId.A, Hand.Off), 1),
            (Shield, HandAt(Ally, WeaponSetId.A, Hand.Off), 1),
            (Sword, PackAt(Hero, 0), 1),
            (Greataxe, PackAt(Ally, 0), 1),
            (Potion, BeltAt(Ally, 0), 1));
        var command = name switch
        {
            // Swapping the main of a light + light set for a non-light weapon.
            "nonLightMainOfALightPair" => Move(4, ToHand(Hero, WeaponSetId.A, Hand.Main)),

            // Moving the light main out while a light off stays.
            "lightMainOutWhileALightOffStays" => Move(1, ToPack(Ally)),

            // A two-hander in a main whose off is occupied.
            "twoHanderWithTheOffOccupied" => Move(5, ToHand(Ally, WeaponSetId.A, Hand.Main)),
            "shieldInTheMain" => Move(3, ToHand(Ally, WeaponSetId.B, Hand.Main)),
            _ => Move(6, ToHand(Ally, WeaponSetId.B, Hand.Off)),
        };

        Refused(s, command, error);
    }

    [Fact]
    public void Exchanging_a_belt_potion_with_a_pack_longsword_is_NotBeltable()
    {
        var s = Seed((Potion, BeltAt(Hero, 0), 1), (Sword, PackAt(Hero, 0), 1));

        Refused(s, Move(2, ToBelt(Hero, 0)), CommandError.NotBeltable);
    }

    [Fact]
    public void An_exchange_out_of_an_over_capacity_pack_is_refused_only_when_it_grows_the_pack()
    {
        // Owner ruling (2026-12-05): an exchange whose source is an over-capacity pack is allowed when the pack's
        // use does not grow (equal or lighter), and refused OverCapacity when it would.
        var full = Seed(
            Effects.Apply(Empty(), GearStrength, Hero, new EffectSource(Hero)),
            (Shield, PackAt(Hero, 0), 1),
            (Sword, PackAt(Hero, 1), 1),
            (Dagger, PackAt(Hero, 2), 1),
            (Handaxe, HandAt(Hero, WeaponSetId.A, Hand.Main), 1),
            (ItemFixtures.Orb, HandAt(Hero, WeaponSetId.A, Hand.Off), 1),
            (ItemFixtures.Greataxe, HandAt(Hero, WeaponSetId.B, Hand.Main), 1));
        var s = Effects.Remove(full, full.Effects.Single(e => e.EffectId == GearStrength).Seq);
        Assert.Equal(4, Inventory.PackUsed(Rules, s, Hero));
        Assert.True(Inventory.PackOver(Rules, s, Hero));

        // Heavier: the dagger (1) out, the greataxe (2) in, 4 -> 5.
        Refused(s, Move(3, ToHand(Hero, WeaponSetId.B, Hand.Main)), CommandError.OverCapacity);

        // Equal: the longsword (1) out, the handaxe (1) in; the pack stays 4/3.
        var equal = Accepted(s, Move(2, ToHand(Hero, WeaponSetId.A, Hand.Main))).State;
        Assert.Equal((WeaponSetId.A, Hand.Main), WeaponSetSlotOf(equal, 2));
        Assert.Equal(4, Inventory.PackUsed(Rules, equal, Hero));
        Assert.True(Inventory.PackOver(Rules, equal, Hero));

        // Lighter: the shield (2) out, the orb (1) in, 4 -> 3, and the pack is no longer over.
        var lighter = Accepted(s, Move(1, ToHand(Hero, WeaponSetId.A, Hand.Off))).State;
        Assert.Equal(3, Inventory.PackUsed(Rules, lighter, Hero));
        Assert.False(Inventory.PackOver(Rules, lighter, Hero));
    }

    private static (WeaponSetId, Hand) WeaponSetSlotOf(GameState s, int item) =>
        Inventory.Find(s, item)!.Location is WeaponSetSlot w ? (w.Set, w.Hand) : throw new InvalidOperationException("not in a hand");

    [Fact]
    public void OverCapacity()
    {
        // Strength 1 from gear: pack 4, filled; then the gear effect goes and the pack is 4/3.
        var full = Seed(
            Effects.Apply(Empty(), GearStrength, Hero, new EffectSource(Hero)),
            (Shield, PackAt(Hero, 0), 1),
            (Sword, PackAt(Hero, 1), 1),
            (Dagger, PackAt(Hero, 2), 1),
            (Potion, BeltAt(Hero, 0), 1),
            (Handaxe, HandAt(Hero, WeaponSetId.A, Hand.Main), 1));
        Assert.False(Inventory.PackOver(Rules, full, Hero));
        var s = Effects.Remove(full, full.Effects.Single(e => e.EffectId == GearStrength).Seq);
        Assert.True(Inventory.PackOver(Rules, s, Hero));

        // Nothing is ejected, and nothing moves in (an exchange that would grow the pack is pinned by
        // An_exchange_out_of_an_over_capacity_pack_is_refused_only_when_it_grows_the_pack).
        Assert.True(full.Items.SequenceEqual(s.Items));
        Refused(s, Move(4, ToPack(Hero)), CommandError.OverCapacity);
        Refused(s, Move(5, ToPack(Hero)), CommandError.OverCapacity);

        // Moving out still works, and once back under the pack takes items again.
        var r = Accepted(s, Move(3, ToHand(Hero, WeaponSetId.B, Hand.Main))).State;
        Assert.False(Inventory.PackOver(Rules, r, Hero));
        Refused(r, Move(4, ToPack(Hero)), CommandError.PackFull);
        r = Accepted(r, Move(2, ToPack(Ally))).State;
        r = Accepted(r, Move(4, ToPack(Hero))).State;
        Assert.Equal(3, Inventory.PackUsed(Rules, r, Hero));
    }

    [Fact]
    public void BeltFull() =>
        Refused(Seed((Potion, PackAt(Hero, 0), 1)), Move(1, ToBelt(Hero, 2)), CommandError.BeltFull);

    [Fact]
    public void PackFull()
    {
        // A shield into a pack with 1 free slot.
        var s = Seed((Sword, PackAt(Hero, 0), 1), (Dagger, PackAt(Hero, 1), 1), (Shield, HandAt(Hero, WeaponSetId.A, Hand.Off), 1));
        Assert.Equal(1, PackFree(s, Hero));

        Refused(s, Move(3, ToPack(Hero)), CommandError.PackFull);

        // A stack that can neither merge a dose nor take a slot.
        var stacked = Seed((Shield, PackAt(Hero, 0), 1), (Potion, PackAt(Hero, 1), 3), (Potion, BeltAt(Hero, 0), 2));
        Refused(stacked, Move(3, ToPack(Hero)), CommandError.PackFull);
    }

    [Theory]
    [InlineData("InCombatOverNotBeltable", CommandError.InCombat)]
    [InlineData("RestOnlyOverWrongHand", CommandError.RestOnly)]
    [InlineData("NotBeltableOverBeltFull", CommandError.NotBeltable)]
    [InlineData("NotBeltableOverHandBlocked", CommandError.NotBeltable)]
    [InlineData("HandBlockedOverPackFull", CommandError.HandBlocked)]
    [InlineData("InvalidTargetOverRestOnly", CommandError.InvalidTarget)]
    public void Precedence_names_the_first_reason(string name, CommandError error)
    {
        var s = Seed(
            (Dagger, HandAt(Hero, WeaponSetId.A, Hand.Main), 1),
            (Handaxe, HandAt(Hero, WeaponSetId.A, Hand.Off), 1),
            (Shield, PackAt(Hero, 0), 1),
            (Sword, PackAt(Hero, 1), 1),
            (Mail, new ArmourSlot(Ally), 1),
            (Key, PartyKeys.Instance, 1));
        Assert.Equal(0, PackFree(s, Hero));
        var (state, command) = name switch
        {
            "InCombatOverNotBeltable" => (Fighting(s), Move(4, ToBelt(Hero, 0))),
            "RestOnlyOverWrongHand" => (s, Move(5, ToHand(Ally, WeaponSetId.A, Hand.Main))),
            "NotBeltableOverBeltFull" => (s, Move(4, ToBelt(Hero, 2))),
            "NotBeltableOverHandBlocked" => (s, Move(1, ToBelt(Hero, 0))),
            "HandBlockedOverPackFull" => (s, Move(1, ToPack(Hero))),
            _ => (s, Move(6, ToArmour(Hero))),
        };

        Refused(state, command, error);
    }

    // --- Cost and the engine's gates ---

    [Fact]
    public void MoveItem_draws_nothing_and_takes_no_tick()
    {
        var s = Seed((Sword, PackAt(Hero, 0), 1), (Potion, PackAt(Hero, 1), 2)) with { Tick = 5, Phase = 3, NextEventSeq = 9 };

        var r = Accepted(s, Move(1, ToHand(Hero, WeaponSetId.A, Hand.Main)));
        r = Accepted(r.State, Move(2, ToBelt(Hero, 0)));

        Assert.Equal(5, r.State.Tick);
        Assert.Equal(3, r.State.Phase);
        Assert.Equal(s.Step, r.State.Step);
        Assert.Equal(9, r.State.NextEventSeq);
        Assert.Equal(s.Rng.Combat.Counter, r.State.Rng.Combat.Counter);
        Assert.Equal(s.Rng.Shrine.Counter, r.State.Rng.Shrine.Counter);
    }

    [Fact]
    public void A_pending_decision_refuses_MoveItem_DecisionPending()
    {
        var s = Seed((Sword, PackAt(Hero, 0), 1)) with
        {
            Pending = new PendingDecision(new DecisionId(1), Hero, DecisionKind.ShrineBoon, [0, 1, 2], new GridPos(1, 0)),
        };

        Refused(s, Move(1, ToHand(Hero, WeaponSetId.A, Hand.Main)), CommandError.DecisionPending);
    }

    [Fact]
    public void An_undefined_place_kind_set_or_hand_throws()
    {
        var s = Seed((Sword, PackAt(Hero, 0), 1));

        Assert.Throws<ArgumentOutOfRangeException>(() => Engine.Apply(s, Move(1, new ItemPlace((PlaceKind)9, Hero)), Rules));
        Assert.Throws<ArgumentOutOfRangeException>(() => Engine.Apply(s, Move(1, new ItemPlace(PlaceKind.WeaponSet, Hero, (WeaponSetId)9)), Rules));
        Assert.Throws<ArgumentOutOfRangeException>(() => Engine.Apply(s, Move(1, new ItemPlace(PlaceKind.WeaponSet, Hero, Hand: (Hand)9)), Rules));
    }

    [Fact]
    public void An_ended_run_refuses_it_RunEnded()
    {
        var s = Seed((Sword, PackAt(Hero, 0), 1)) with { Ended = new RunEnd(RunEndCause.Victory, null) };

        Refused(s, Move(1, ToHand(Hero, WeaponSetId.A, Hand.Main)), CommandError.RunEnded);
    }

    // --- M1-15b plan call 1: the party view cannot reach ground, claimed or carried items ---

    [Theory]
    [InlineData("ground")]
    [InlineData("claimed")]
    [InlineData("carried")]
    public void MoveItem_refuses_ground_claimed_and_carried_items(string kind)
    {
        ItemLocation at = kind switch
        {
            "ground" => new GroundSpot(new GridPos(2, 0), 1),
            "claimed" => new ClaimedBy(Hero, 1),
            "carried" => new CarriedBy(Foe),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
        };
        var s = Seed(Empty() with { FightCount = 1 }, (Sword, at, 1));
        GameState.CheckItems(s);

        // Refused at step 4 (InvalidTarget), never thrown; the state digest cannot name these kinds before Task 3, so
        // the no-cost check here is the same instance, no events and unchanged counters.
        foreach (var to in new[] { ToHand(Hero, WeaponSetId.B, Hand.Main), ToPack(Hero), ToBelt(Hero, 0) })
        {
            var r = Engine.Apply(s, Move(1, to), Rules);
            Assert.Equal(CommandError.InvalidTarget, r.Error);
            Assert.Same(s, r.State);
            Assert.Empty(r.Events);
            Assert.Equal(s.Rng.Combat.Counter, r.State.Rng.Combat.Counter);
            Assert.Equal(s.Rng.Shrine.Counter, r.State.Rng.Shrine.Counter);
            Assert.Equal(s.Tick, r.State.Tick);
        }
    }

    // --- OD-9: a shield entering a set needs shield training (M1-17b Task 4; AR 10.1, AR 16.3, lead's call 9) ---

    private static RulesContext Training(ArmourTraining armour, bool shields) =>
        Rules.WithArmourTraining([new UnitArmourTraining(Hero, armour, shields)]);

    private static readonly RulesContext NoShields = Training(ArmourTraining.Heavy, false);

    [Theory]
    [InlineData(WeaponSetId.A)]
    [InlineData(WeaponSetId.B)]
    public void An_untrained_unit_cannot_move_a_shield_into_a_set(WeaponSetId set)
    {
        var s = Seed((Shield, PackAt(Hero, 0), 1));

        Refused(s, Move(1, ToHand(Hero, set, Hand.Off)), CommandError.Untrained, NoShields);
    }

    [Fact]
    public void An_exchange_that_lands_a_shield_in_an_untrained_units_set_is_refused()
    {
        // The ally's set (dagger + dagger after the exchange) is checked first and passes; the hero's set is the source
        // set, and the shield enters it as the exchanged occupant.
        var s = Seed(
            (Dagger, HandAt(Ally, WeaponSetId.A, Hand.Main), 1),
            (Shield, HandAt(Ally, WeaponSetId.A, Hand.Off), 1),
            (Dagger, HandAt(Hero, WeaponSetId.A, Hand.Main), 1),
            (Dagger, HandAt(Hero, WeaponSetId.A, Hand.Off), 1));
        var command = Move(4, ToHand(Ally, WeaponSetId.A, Hand.Off));

        Refused(s, command, CommandError.Untrained, NoShields);

        // Positive control: trained, the same exchange is accepted with two ItemMoved.
        var r = Accepted(s, command);
        Assert.Equal<GameEvent>(
            [
                new ItemMoved(2, HandAt(Ally, WeaponSetId.A, Hand.Off), HandAt(Hero, WeaponSetId.A, Hand.Off)),
                new ItemMoved(4, HandAt(Hero, WeaponSetId.A, Hand.Off), HandAt(Ally, WeaponSetId.A, Hand.Off)),
            ],
            r.Events);
    }

    [Fact]
    public void Untrained_comes_before_WrongHand()
    {
        var s = Seed((Shield, PackAt(Hero, 0), 1));

        Refused(s, Move(1, ToHand(Hero, WeaponSetId.A, Hand.Main)), CommandError.Untrained, NoShields);
    }

    [Fact]
    public void An_exchange_within_one_set_is_not_entering()
    {
        // pin: passes at HEAD; positive control Untrained_comes_before_WrongHand. The shield is already in set A, so the
        // exchange does not make it enter: the set's own verdict (the shield in the main hand) applies.
        var s = Seed((Shield, HandAt(Hero, WeaponSetId.A, Hand.Off), 1), (Dagger, HandAt(Hero, WeaponSetId.A, Hand.Main), 1));

        Refused(s, Move(2, ToHand(Hero, WeaponSetId.A, Hand.Off)), CommandError.WrongHand, NoShields);
    }

    [Fact]
    public void Armour_into_a_hand_is_WrongHand_even_untrained()
    {
        // pin: passes at HEAD; positive control Untrained_comes_before_WrongHand. Armour is never gated by the set check.
        var s = Seed((Mail, PackAt(Hero, 0), 1));

        Refused(s, Move(1, ToHand(Hero, WeaponSetId.A, Hand.Off)), CommandError.WrongHand, Training(ArmourTraining.None, false));
    }

    [Fact]
    public void A_trained_unit_moves_a_shield_as_before()
    {
        // pin: passes at HEAD; positive control An_untrained_unit_cannot_move_a_shield_into_a_set.
        var s = Seed((Shield, PackAt(Hero, 0), 1));

        var r = Accepted(s, Move(1, ToHand(Hero, WeaponSetId.A, Hand.Off)));

        Assert.Equal<GameEvent>([new ItemMoved(1, PackAt(Hero, 0), HandAt(Hero, WeaponSetId.A, Hand.Off))], r.Events);
    }
}
