using System.Collections.Immutable;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// Retrieve, <see cref="RetrieveCommand"/> (M1-15b Task 5, plan call 5; ITEMS 7.1, 7.2): pack to belt or to the empty
/// spare set, the action in combat and free out of it, merging only into the named belt slot's occupant, and its
/// refusals in order, each costing nothing.
/// </summary>
public class RetrieveTests
{
    private static readonly UnitId Hero = new(1);
    private static readonly UnitId Ally = new(2);
    private static readonly UnitId Foe = new(3);
    private static readonly UnitId Gone = new(9);

    private const string Talisman = "item.test.talisman";
    private const string Sword = ItemFixtures.Longsword;
    private const string Greataxe = ItemFixtures.Greataxe;
    private const string Shield = ItemFixtures.Shield;
    private const string Potion = ItemFixtures.HealingPotion;

    // A failsafe (ITEMS 7.1: "Never a failsafe in combat"): a beltable talisman.
    private static readonly ItemDefinition TalismanRecord =
        new(ItemFixtures.File, Talisman, "family.test.talisman", ItemCategory.Talisman, null, [], Rarity.Common, 1, EquipSlot.None, true);

    private static readonly RulesContext Rules =
        RulesContext.Create(ItemFixtures.Repository(), items: [.. ItemFixtures.All, TalismanRecord]);

    // Two party units (Strength 0: pack 3, belt 2) and an enemy; out of combat.
    private static GameState Empty() =>
        GameState.Create(
            GridMap.Parse("...."),
            [Fixtures.U(1, 0, 0), Fixtures.U(2, 1, 0), new Unit(Foe, new GridPos(3, 0), Faction.Enemy, [], Fixtures.EnemyStats, 12)],
            7,
            hero: Hero);

    private static GameState Seed(params (string record, ItemLocation at, int count)[] items) => Seed(Empty(), items);

    private static GameState Seed(GameState s, params (string record, ItemLocation at, int count)[] items) =>
        ItemFixtures.Seed(Rules, s, items).State;

    // s in a fight, the hero holding the turn in round 1.
    private static GameState Fight(GameState s) => ItemFixtures.Fight(s, Hero, Ally, Foe);

    private static PackSlot PackAt(UnitId u, int i) => new(u, i);

    private static BeltSlot BeltAt(UnitId u, int i) => new(u, i);

    private static WeaponSetSlot HandAt(UnitId u, WeaponSetId set, Hand hand) => new(u, set, hand);

    private static ItemPlace ToBelt(UnitId u, int i) => new(PlaceKind.Belt, u, Index: i);

    private static ItemPlace ToHand(UnitId u, WeaponSetId set, Hand hand) => new(PlaceKind.WeaponSet, u, set, hand);

    private static RetrieveCommand Retrieve(int item, ItemPlace to) => new(item, to);

    private static ItemInstance Item(GameState s, int id) => Inventory.Find(s, id)!;

    private static TurnBudget Budget(GameState s, UnitId unit) => s.FindUnit(unit)!.Budget;

    private static GameState WithBudget(GameState s, UnitId unit, TurnBudget budget)
    {
        var u = s.FindUnit(unit)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), u with { Budget = budget }) };
    }

    /// <summary>
    /// Applies an accepted Retrieve and checks what every accepted one keeps: no tick, no draw, no event sequence; the
    /// item state is the fold of the events; nothing but items and the owner's budget changed; doses are conserved; and
    /// the budget is spent by one action in combat and untouched out of it.
    /// </summary>
    private static StepResult Accepted(GameState s, RetrieveCommand command)
    {
        var r = Engine.Apply(s, command, Rules);
        Assert.Equal(CommandError.None, r.Error);
        Assert.NotEmpty(r.Events);
        Assert.All(r.Events, e => Assert.True(e is ItemMoved or ItemMerged, $"Unexpected event {e}."));

        Assert.Equal(s.Tick, r.State.Tick);
        Assert.Equal(s.Phase, r.State.Phase);
        Assert.Equal(s.Step, r.State.Step);
        Assert.Equal(s.NextEventSeq, r.State.NextEventSeq);
        Assert.Equal(s.Rng.Combat.Counter, r.State.Rng.Combat.Counter);
        Assert.Equal(s.Rng.Shrine.Counter, r.State.Rng.Shrine.Counter);
        Assert.Same(s.Combat, r.State.Combat);

        var owner = command.To.Owner;
        var expected = s.CombatActive ? Budget(s, owner) with { ActionsUsed = Budget(s, owner).ActionsUsed + 1 } : Budget(s, owner);
        Assert.Equal(expected, Budget(r.State, owner));

        // The fold is the only writer of items: the result is the events folded onto the state before, budget aside.
        var folded = InventoryFold.ApplyAll(s, r.Events);
        Assert.True(folded.Items.SequenceEqual(r.State.Items));
        Assert.Equal(StateDigest.Of(WithBudget(folded, owner, Budget(r.State, owner))), StateDigest.Of(r.State));

        GameState.CheckItems(r.State.Map, r.State.Units, r.State.Items, r.State.NextItemId, r.State.Coin, r.State.FightCount);
        Assert.Equal(Doses(s), Doses(r.State));
        return r;
    }

    // Doses per record, in ordinal record order.
    private static (string Record, int Count)[] Doses(GameState s) =>
        [.. s.Items.GroupBy(i => i.Record, StringComparer.Ordinal).Select(g => (g.Key, g.Sum(i => i.Count))).OrderBy(x => x.Key, StringComparer.Ordinal)];

    /// <summary>A refusal costs nothing: the same state, no events, the same digest, budget, counters, tick and phase.</summary>
    private static void Refused(GameState s, Command command, CommandError error, RulesContext? rules = null)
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

    // --- Accepted ---

    [Fact]
    public void In_combat_a_retrieve_to_an_empty_belt_slot_moves_the_stack_and_spends_the_action()
    {
        var s = Fight(Seed((Potion, PackAt(Hero, 0), 2)));

        var r = Accepted(s, Retrieve(1, ToBelt(Hero, 1)));

        Assert.Equal<GameEvent>([new ItemMoved(1, PackAt(Hero, 0), BeltAt(Hero, 1))], r.Events);
        Assert.Equal(BeltAt(Hero, 1), Item(r.State, 1).Location);
        Assert.Equal(2, Item(r.State, 1).Count);
        Assert.Equal(1, Budget(r.State, Hero).ActionsUsed);
    }

    [Fact]
    public void A_retrieve_onto_a_matching_belt_stack_merges_and_leaves_the_remainder_in_the_pack()
    {
        // Item 1: a belt potion missing 1 dose; item 2: a full 3-dose pack potion.
        var s = Fight(Seed((Potion, BeltAt(Hero, 0), 2), (Potion, PackAt(Hero, 0), 3)));

        var r = Accepted(s, Retrieve(2, ToBelt(Hero, 0)));

        Assert.Equal<GameEvent>([new ItemMerged(2, 1, 1)], r.Events);
        Assert.Equal(3, Item(r.State, 1).Count);
        Assert.Equal(0, Item(r.State, 1).Spent);
        Assert.Equal(PackAt(Hero, 0), Item(r.State, 2).Location);
        Assert.Equal(2, Item(r.State, 2).Count);

        // A partial retrieve still costs the action (ruling 5).
        Assert.Equal(1, Budget(r.State, Hero).ActionsUsed);
    }

    [Fact]
    public void A_retrieve_of_a_weapon_to_the_empty_spare_set()
    {
        // The hero's active set is A, so B is the spare.
        var s = Fight(Seed((Sword, PackAt(Hero, 0), 1), (Shield, PackAt(Hero, 1), 1)));

        var sword = Accepted(s, Retrieve(1, ToHand(Hero, WeaponSetId.B, Hand.Main)));
        Assert.Equal<GameEvent>([new ItemMoved(1, PackAt(Hero, 0), HandAt(Hero, WeaponSetId.B, Hand.Main))], sword.Events);

        var shield = Accepted(s, Retrieve(2, ToHand(Hero, WeaponSetId.B, Hand.Off)));
        Assert.Equal<GameEvent>([new ItemMoved(2, PackAt(Hero, 1), HandAt(Hero, WeaponSetId.B, Hand.Off))], shield.Events);

        // With set B active, A is the spare.
        var swapped = InventoryFold.Apply(s, new WeaponSetsSwapped(Hero));
        var toA = Accepted(swapped, Retrieve(1, ToHand(Hero, WeaponSetId.A, Hand.Main)));
        Assert.Equal(HandAt(Hero, WeaponSetId.A, Hand.Main), Item(toA.State, 1).Location);
    }

    [Fact]
    public void A_retrieve_of_a_two_hander_to_spare_main()
    {
        var s = Fight(Seed((Greataxe, PackAt(Hero, 0), 1)));

        var r = Accepted(s, Retrieve(1, ToHand(Hero, WeaponSetId.B, Hand.Main)));

        Assert.Equal(HandAt(Hero, WeaponSetId.B, Hand.Main), Item(r.State, 1).Location);
    }

    [Fact]
    public void Out_of_combat_retrieve_is_free_and_takes_no_tick()
    {
        var s = Seed((Potion, PackAt(Hero, 0), 2), (Sword, PackAt(Hero, 1), 1));

        var belt = Accepted(s, Retrieve(1, ToBelt(Hero, 0)));
        Assert.Equal(BeltAt(Hero, 0), Item(belt.State, 1).Location);
        Assert.Equal(Budget(s, Hero), Budget(belt.State, Hero));

        var hand = Accepted(belt.State, Retrieve(2, ToHand(Hero, WeaponSetId.B, Hand.Main)));
        Assert.Equal(HandAt(Hero, WeaponSetId.B, Hand.Main), Item(hand.State, 2).Location);
        Assert.Equal(Budget(s, Hero), Budget(hand.State, Hero));

        // The ally retrieves from its own pack, out of turn order and with its action spent: none of it is read.
        var ally = WithBudget(Seed((Potion, PackAt(Ally, 0), 1)), Ally, Budget(s, Ally) with { ActionsUsed = 1 });
        Accepted(ally, Retrieve(1, ToBelt(Ally, 0)));
    }

    [Fact]
    public void A_weapon_retrieve_ignores_an_over_capacity_belt()
    {
        // Three belt stacks over a capacity of 2.
        var s = Fight(Seed(
            (Potion, BeltAt(Hero, 0), 1), (Potion, BeltAt(Hero, 1), 1), (Potion, BeltAt(Hero, 2), 1), (Sword, PackAt(Hero, 0), 1)));
        Assert.True(Inventory.BeltOver(Rules, s, Hero));

        var r = Accepted(s, Retrieve(4, ToHand(Hero, WeaponSetId.B, Hand.Main)));

        Assert.Equal(HandAt(Hero, WeaponSetId.B, Hand.Main), Item(r.State, 4).Location);
        Assert.Equal(1, Budget(r.State, Hero).ActionsUsed);
    }

    [Fact]
    public void Out_of_combat_a_talisman_retrieve_is_free()
    {
        var s = Seed((Talisman, PackAt(Hero, 0), 1));

        var r = Accepted(s, Retrieve(1, ToBelt(Hero, 0)));

        Assert.Equal(BeltAt(Hero, 0), Item(r.State, 1).Location);
        Assert.Equal(Budget(s, Hero), Budget(r.State, Hero));
    }

    // --- Refusals, in call 5's order ---

    public static TheoryData<string, CommandError> RefusalCases => new()
    {
        { "unknown item", CommandError.UnknownItem },
        { "unknown owner", CommandError.UnknownUnit },
        { "enemy owner", CommandError.InvalidTarget },
        { "item on the belt", CommandError.InvalidTarget },
        { "item in another unit's pack", CommandError.InvalidTarget },
        { "claimed item in combat", CommandError.InvalidTarget },
        { "claimed item after the fight", CommandError.InvalidTarget },
        { "to the pack", CommandError.InvalidTarget },
        { "to armour", CommandError.InvalidTarget },
        { "index on a weapon set", CommandError.InvalidTarget },
        { "set on the belt", CommandError.InvalidTarget },
        { "hand on the belt", CommandError.InvalidTarget },
        { "the active set", CommandError.InvalidTarget },
        { "spare off hand occupied", CommandError.InvalidTarget },
        { "negative belt index", CommandError.InvalidTarget },
        { "talisman in combat", CommandError.InCombat },
        { "another unit's turn", CommandError.NotYourTurn },
        { "action denied", CommandError.ActionDenied },
        { "action used", CommandError.NoActionLeft },
        { "longsword to the belt", CommandError.NotBeltable },
        { "shield to spare main", CommandError.WrongHand },
        { "belt over capacity", CommandError.OverCapacity },
        { "index past capacity", CommandError.BeltFull },
        { "slot holds another item", CommandError.BeltFull },
        { "slot holds a full matching stack", CommandError.BeltFull },
    };

    [Theory]
    [MemberData(nameof(RefusalCases))]
    public void Refusals(string name, CommandError error)
    {
        var (s, command) = Case(name);
        Refused(s, command, error);
    }

    private static (GameState State, RetrieveCommand Command) Case(string name)
    {
        // Item 1: a pack potion of the hero's (count 2); item 2: a longsword in the hero's pack.
        var basic = Fight(Seed((Potion, PackAt(Hero, 0), 2), (Sword, PackAt(Hero, 1), 1)));
        var spareMain = ToHand(Hero, WeaponSetId.B, Hand.Main);
        return name switch
        {
            "unknown item" => (basic, Retrieve(99, ToBelt(Hero, 0))),
            // The owner is read before the item's place: item 1 is not in unit 9's pack.
            "unknown owner" => (basic, Retrieve(1, ToBelt(Gone, 0))),
            "enemy owner" => (basic, Retrieve(1, ToBelt(Foe, 0))),
            "item on the belt" => (Fight(Seed((Potion, BeltAt(Hero, 0), 2))), Retrieve(1, ToBelt(Hero, 1))),
            "item in another unit's pack" => (Fight(Seed((Potion, PackAt(Ally, 0), 2))), Retrieve(1, ToBelt(Hero, 0))),
            "claimed item in combat" => (Claimed(), Retrieve(1, spareMain)),
            // CombatEnded leaves the claimed item where it is (its summary rows are M1-33's).
            "claimed item after the fight" => (AfterTheFight(Claimed()), Retrieve(1, spareMain)),
            "to the pack" => (basic, Retrieve(1, new ItemPlace(PlaceKind.Pack, Hero))),
            "to armour" => (basic, Retrieve(1, new ItemPlace(PlaceKind.Armour, Hero))),
            "index on a weapon set" => (basic, Retrieve(2, spareMain with { Index = 1 })),
            "set on the belt" => (basic, Retrieve(1, ToBelt(Hero, 0) with { Set = WeaponSetId.B })),
            "hand on the belt" => (basic, Retrieve(1, ToBelt(Hero, 0) with { Hand = Hand.Off })),
            "the active set" => (basic, Retrieve(2, ToHand(Hero, WeaponSetId.A, Hand.Main))),
            // ITEMS 5.2: the set is empty only when both hands are; Retrieve never exchanges.
            "spare off hand occupied" => (
                Fight(Seed((Sword, PackAt(Hero, 0), 1), (Shield, HandAt(Hero, WeaponSetId.B, Hand.Off), 1))),
                Retrieve(1, spareMain)),
            "negative belt index" => (basic, Retrieve(1, ToBelt(Hero, -1))),
            // The failsafe is refused before the turn: the ally does not hold it.
            "talisman in combat" => (Fight(Seed((Talisman, PackAt(Ally, 0), 1))), Retrieve(1, ToBelt(Ally, 0))),
            "another unit's turn" => (Fight(Seed((Potion, PackAt(Ally, 0), 2))), Retrieve(1, ToBelt(Ally, 0))),
            // The denial is read before the spent action: both hold here.
            "action denied" => (WithBudget(Stunned(basic), Hero, Budget(basic, Hero) with { ActionsUsed = 1 }), Retrieve(1, ToBelt(Hero, 0))),
            "action used" => (WithBudget(basic, Hero, Budget(basic, Hero) with { ActionsUsed = 1 }), Retrieve(1, ToBelt(Hero, 0))),
            "longsword to the belt" => (basic, Retrieve(2, ToBelt(Hero, 0))),
            "shield to spare main" => (Fight(Seed((Shield, PackAt(Hero, 0), 1))), Retrieve(1, spareMain)),
            "belt over capacity" => (
                Fight(Seed((Potion, BeltAt(Hero, 0), 1), (Potion, BeltAt(Hero, 1), 1), (Potion, BeltAt(Hero, 2), 1), (Potion, PackAt(Hero, 0), 1))),
                Retrieve(4, ToBelt(Hero, 3))),
            "index past capacity" => (basic, Retrieve(1, ToBelt(Hero, 2))),
            "slot holds another item" => (Fight(Seed((Talisman, BeltAt(Hero, 0), 1), (Potion, PackAt(Hero, 0), 2))), Retrieve(2, ToBelt(Hero, 0))),
            "slot holds a full matching stack" => (
                Fight(Seed((Potion, BeltAt(Hero, 0), 3), (Potion, PackAt(Hero, 0), 2))),
                Retrieve(2, ToBelt(Hero, 0))),
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, null),
        };
    }

    // A longsword the hero claimed this fight (item 1), picked up from the ground.
    private static GameState Claimed()
    {
        var fight = Fight(Empty());
        var ground = new GroundSpot(new GridPos(0, 0), fight.FightCount);
        var s = Seed(fight, (Sword, ground, 1));
        s = InventoryFold.Apply(s, new ItemClaimed(1, ground, new ClaimedBy(Hero, fight.FightCount)));
        Assert.Equal(new ClaimedBy(Hero, fight.FightCount), Item(s, 1).Location);
        return s;
    }

    // s after a win: CombatEnded folded (it moves no item) and the fight cleared, the claimed item still claimed.
    private static GameState AfterTheFight(GameState s)
    {
        var after = InventoryFold.ApplyAll(s, [new CombatEnded(CombatEndReason.Win)]) with { Combat = null };
        Assert.Equal(Item(s, 1).Location, Item(after, 1).Location);
        Assert.IsType<ClaimedBy>(Item(after, 1).Location);
        return after;
    }

    private static GameState Stunned(GameState s) =>
        Conditions.Insert(Rules, s, Catalogue.Stunned, Hero, new EffectSource(Foe), ConditionInsert.None).Next;

    [Fact]
    public void An_undefined_place_kind_set_or_hand_throws()
    {
        var s = Fight(Seed((Potion, PackAt(Hero, 0), 2)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Engine.Apply(s, Retrieve(1, new ItemPlace((PlaceKind)9, Hero)), Rules));
        Assert.Throws<ArgumentOutOfRangeException>(() => Engine.Apply(s, Retrieve(1, new ItemPlace(PlaceKind.WeaponSet, Hero, (WeaponSetId)9)), Rules));
        Assert.Throws<ArgumentOutOfRangeException>(() => Engine.Apply(s, Retrieve(1, new ItemPlace(PlaceKind.WeaponSet, Hero, Hand: (Hand)9)), Rules));
    }

    [Fact]
    public void No_in_combat_command_but_retrieve_moves_a_pack_item()
    {
        // ITEMS 7.2: "No in-combat command moves an item between a pack and any other place except Retrieve."
        var s = Fight(Seed((Potion, PackAt(Hero, 0), 2), (Sword, PackAt(Hero, 1), 1)));

        Refused(s, new MoveItemCommand(1, ToBelt(Hero, 0)), CommandError.InCombat);
        Refused(s, new MoveItemCommand(2, ToHand(Hero, WeaponSetId.B, Hand.Main)), CommandError.InCombat);

        Accepted(s, Retrieve(1, ToBelt(Hero, 0)));
        Accepted(s, Retrieve(2, ToHand(Hero, WeaponSetId.B, Hand.Main)));
    }

    [Fact]
    public void An_untrained_Retrieve_of_a_shield_is_refused_and_keeps_its_action()
    {
        // OD-9 (M1-17b Task 4): a shield entering the spare set needs shield training; the check precedes the spend.
        var rules = Rules.WithArmourTraining([new UnitArmourTraining(Hero, ArmourTraining.Heavy, false)]);
        var s = Fight(Seed((Shield, PackAt(Hero, 0), 1)));

        Refused(s, Retrieve(1, ToHand(Hero, WeaponSetId.B, Hand.Off)), CommandError.Untrained, rules);
        Assert.Equal(0, Budget(s, Hero).ActionsUsed);
    }
}
