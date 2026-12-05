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
/// Pickup, <see cref="PickUpCommand"/> (M1-15b Task 6, plan call 6; ITEMS 7.1, 6.2, 5.4, 12.9): the free interaction in
/// combat, which always succeeds. A beltable item fills matching belt stacks then a free belt slot, a weapon goes to the
/// empty spare set's main hand, and anything else (or a remainder) is claimed for the fight. Its refusals come in call 6's
/// order, each costing nothing.
/// </summary>
public class PickUpTests
{
    private static readonly UnitId Hero = new(1);
    private static readonly UnitId Ally = new(2);
    private static readonly UnitId Foe = new(3);
    private static readonly UnitId Gone = new(9);

    private const string Wand = "item.test.wand";
    private const string Remedy = "item.test.remedy";
    private const string Sword = ItemFixtures.Longsword;
    private const string Dagger = ItemFixtures.Dagger;
    private const string Shield = ItemFixtures.Shield;
    private const string Potion = ItemFixtures.HealingPotion;
    private const string Key = ItemFixtures.FloorKey;

    // No wand content exists yet: a beltable wand fixture (ItemRules rule 4).
    private static readonly ItemDefinition WandRecord =
        new(ItemFixtures.File, Wand, "family.test.wand", ItemCategory.Wand, null, [], Rarity.Common, 1, EquipSlot.None, true);

    // A remedy is a consumable that is not beltable (ItemRules rule 4).
    private static readonly ItemDefinition RemedyRecord =
        new(ItemFixtures.File, Remedy, "family.test.remedy", ItemCategory.Consumable, ConsumableKind.Remedy, [], Rarity.Common, 1, EquipSlot.None, false);

    private static readonly RulesContext Rules =
        RulesContext.Create(ItemFixtures.Repository(), items: [.. ItemFixtures.All, WandRecord, RemedyRecord]);

    // The hero at (1, 1) with its square, (2, 2) diagonal and (3, 1) two squares away; the ally at (4, 2) and an enemy at
    // (4, 0). Strength 0: pack 3, belt 2. Two fights have been fought, so the next fight's id is 3.
    private static readonly GridPos Own = new(1, 1);
    private static readonly GridPos Diagonal = new(2, 2);
    private static readonly GridPos Far = new(3, 1);
    private const int FightId = 3;

    private static GameState Empty() =>
        GameState.Create(
            GridMap.Parse(".....", ".....", "....."),
            [Fixtures.U(1, 1, 1), Fixtures.U(2, 4, 2), new Unit(Foe, new GridPos(4, 0), Faction.Enemy, [], Fixtures.EnemyStats, 12)],
            7,
            hero: Hero) with { FightCount = 2 };

    // s in a fight (id 3), the hero holding the turn in round 1.
    private static GameState Fight(GameState s) => ItemFixtures.Fight(s, Hero, Ally, Foe);

    // A fight with items seeded once it has begun, so a ground item may carry the current fight's id.
    private static GameState InFight(params (string record, ItemLocation at, int count)[] items) =>
        ItemFixtures.Seed(Rules, Fight(Empty()), items).State;

    private static GroundSpot Ground(GridPos square, int fight = FightId) => new(square, fight);

    private static BeltSlot BeltAt(UnitId u, int i) => new(u, i);

    private static PackSlot PackAt(UnitId u, int i) => new(u, i);

    private static WeaponSetSlot HandAt(UnitId u, WeaponSetId set, Hand hand) => new(u, set, hand);

    private static ClaimedBy Claim(UnitId u) => new(u, FightId);

    private static PickUpCommand PickUp(int item, UnitId? unit = null) => new(unit ?? Hero, item);

    private static ItemInstance? Item(GameState s, int id) => Inventory.Find(s, id);

    private static TurnBudget Budget(GameState s, UnitId unit) => s.FindUnit(unit)!.Budget;

    private static GameState WithBudget(GameState s, UnitId unit, TurnBudget budget)
    {
        var u = s.FindUnit(unit)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), u with { Budget = budget }) };
    }

    /// <summary>
    /// Applies an accepted pickup and checks what every accepted one keeps: no tick, no draw, no event sequence; the item
    /// state is the fold of the events; nothing but items and the unit's budget changed; the free interaction is spent and
    /// nothing else; doses are conserved; nothing is left with a count of 0; and the state passes <c>CheckItems</c>.
    /// </summary>
    private static StepResult Accepted(GameState s, PickUpCommand command)
    {
        var r = Engine.Apply(s, command, Rules);
        Assert.Equal(CommandError.None, r.Error);
        Assert.NotEmpty(r.Events);
        Assert.All(r.Events, e => Assert.True(e is ItemMoved or ItemMerged or ItemClaimed, $"Unexpected event {e}."));

        Assert.Equal(s.Tick, r.State.Tick);
        Assert.Equal(s.Phase, r.State.Phase);
        Assert.Equal(s.Step, r.State.Step);
        Assert.Equal(s.NextEventSeq, r.State.NextEventSeq);
        Assert.Equal(s.Rng.Combat.Counter, r.State.Rng.Combat.Counter);
        Assert.Equal(s.Rng.Shrine.Counter, r.State.Rng.Shrine.Counter);
        Assert.Same(s.Combat, r.State.Combat);
        Assert.Equal(s.FightCount, r.State.FightCount);

        var unit = command.Unit;
        Assert.Equal(Budget(s, unit) with { FreeUsed = true }, Budget(r.State, unit));

        var folded = InventoryFold.ApplyAll(s, r.Events);
        Assert.True(folded.Items.SequenceEqual(r.State.Items));
        Assert.Equal(StateDigest.Of(WithBudget(folded, unit, Budget(r.State, unit))), StateDigest.Of(r.State));

        GameState.CheckItems(r.State.Map, r.State.Units, r.State.Items, r.State.NextItemId, r.State.Coin, r.State.FightCount);
        Assert.Equal(Doses(s), Doses(r.State));
        Assert.All(r.State.Items, i => Assert.True(i.Count > 0, $"Item {i.Id} is left with no doses."));

        // The picked item, or what is left of it, is off the ground.
        Assert.False(Item(r.State, command.Item) is { Location: GroundSpot });
        return r;
    }

    // Doses per record, in ordinal record order.
    private static (string Record, int Count)[] Doses(GameState s) =>
        [.. s.Items.GroupBy(i => i.Record, StringComparer.Ordinal).Select(g => (g.Key, g.Sum(i => i.Count))).OrderBy(x => x.Key, StringComparer.Ordinal)];

    /// <summary>A refusal costs nothing: the same state, no events, the same digest, budget, counters, tick and phase.</summary>
    private static void Refused(GameState s, Command command, CommandError error)
    {
        var digest = StateDigest.Of(s);
        var r = Engine.Apply(s, command, Rules);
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

    // --- Beltable items ---

    [Fact]
    public void A_potion_merges_into_matching_belt_stacks_lowest_index_first()
    {
        // Belt 1 and belt 0 each hold 2 of 3 doses; the ground potion (item 3) holds 2.
        var s = InFight((Potion, BeltAt(Hero, 1), 2), (Potion, BeltAt(Hero, 0), 2), (Potion, Ground(Own), 2));

        var r = Accepted(s, PickUp(3));

        Assert.Equal<GameEvent>([new ItemMerged(3, 2, 1), new ItemMerged(3, 1, 1)], r.Events);
        Assert.Equal(3, Item(r.State, 1)!.Count);
        Assert.Equal(3, Item(r.State, 2)!.Count);
        Assert.Null(Item(r.State, 3));
    }

    [Fact]
    public void A_potion_remainder_takes_the_lowest_free_belt_slot()
    {
        // Belt 1 holds 2 of 3; belt 0 is free. The ground potion's 3 doses: 1 merges, 2 move to belt 0.
        var s = InFight((Potion, BeltAt(Hero, 1), 2), (Potion, Ground(Own), 3));

        var r = Accepted(s, PickUp(2));

        Assert.Equal<GameEvent>([new ItemMerged(2, 1, 1), new ItemMoved(2, Ground(Own), BeltAt(Hero, 0))], r.Events);
        Assert.Equal(3, Item(r.State, 1)!.Count);
        Assert.Equal(BeltAt(Hero, 0), Item(r.State, 2)!.Location);
        Assert.Equal(2, Item(r.State, 2)!.Count);
    }

    [Fact]
    public void A_potion_with_no_room_is_claimed()
    {
        // A full stack at belt 0 and a non-matching wand at belt 1: no matching room and no free slot.
        var s = InFight((Potion, BeltAt(Hero, 0), 3), (Wand, BeltAt(Hero, 1), 1), (Potion, Ground(Own), 3));

        var r = Accepted(s, PickUp(3));

        Assert.Equal<GameEvent>([new ItemClaimed(3, Ground(Own), Claim(Hero))], r.Events);
        Assert.Equal(Claim(Hero), Item(r.State, 3)!.Location);
        Assert.Equal(3, Item(r.State, 3)!.Count);
        GameState.CheckItems(r.State.Map, r.State.Units, r.State.Items, r.State.NextItemId, r.State.Coin, r.State.FightCount);
    }

    [Fact]
    public void A_partial_merge_then_claim()
    {
        // Review Focus 2: one matching stack missing 1 dose and no free slot; a 3-dose ground potion. 1 dose merges and
        // the 2 left are claimed whole, with no split.
        var s = InFight((Potion, BeltAt(Hero, 0), 2), (Wand, BeltAt(Hero, 1), 1), (Potion, Ground(Own), 3));

        var r = Accepted(s, PickUp(3));

        Assert.Equal<GameEvent>([new ItemMerged(3, 1, 1), new ItemClaimed(3, Ground(Own), Claim(Hero))], r.Events);
        Assert.Equal(3, Item(r.State, 1)!.Count);
        Assert.Equal(Claim(Hero), Item(r.State, 3)!.Location);
        Assert.Equal(2, Item(r.State, 3)!.Count);
        Assert.Equal(5, r.State.Items.Where(i => i.Record == Potion).Sum(i => i.Count));
        Assert.DoesNotContain(r.State.Items, i => i.Location is GroundSpot);
    }

    [Fact]
    public void A_beltable_wand_goes_to_a_free_belt_slot()
    {
        var s = InFight((Potion, BeltAt(Hero, 0), 3), (Wand, Ground(Diagonal), 1));

        var r = Accepted(s, PickUp(2));

        Assert.Equal<GameEvent>([new ItemMoved(2, Ground(Diagonal), BeltAt(Hero, 1))], r.Events);
    }

    [Fact]
    public void A_pickup_on_an_over_capacity_belt_is_claimed()
    {
        // Three full stacks at belt 1 to 3 over a capacity of 2: belt 0 is free but the belt takes nothing (ITEMS 5.4).
        var s = InFight(
            (Potion, BeltAt(Hero, 1), 3), (Potion, BeltAt(Hero, 2), 3), (Potion, BeltAt(Hero, 3), 3), (Wand, Ground(Own), 1));
        Assert.True(Inventory.BeltOver(Rules, s, Hero));

        var r = Accepted(s, PickUp(4));

        Assert.Equal<GameEvent>([new ItemClaimed(4, Ground(Own), Claim(Hero))], r.Events);
    }

    [Fact]
    public void An_over_capacity_belt_still_takes_doses_into_matching_stacks()
    {
        // Merging adds no stack, so the over-capacity belt still fills; the remainder is claimed, not moved to belt 0.
        var s = InFight(
            (Potion, BeltAt(Hero, 1), 2), (Potion, BeltAt(Hero, 2), 3), (Potion, BeltAt(Hero, 3), 3), (Potion, Ground(Own), 3));

        var r = Accepted(s, PickUp(4));

        Assert.Equal<GameEvent>([new ItemMerged(4, 1, 1), new ItemClaimed(4, Ground(Own), Claim(Hero))], r.Events);
    }

    [Fact]
    public void A_remedy_is_claimed()
    {
        // Not beltable (ItemRules rule 4), with a free belt.
        var s = InFight((Remedy, Ground(Own), 1));

        var r = Accepted(s, PickUp(1));

        Assert.Equal<GameEvent>([new ItemClaimed(1, Ground(Own), Claim(Hero))], r.Events);
    }

    // --- Gear ---

    [Fact]
    public void A_weapon_goes_to_the_empty_spare_main_hand()
    {
        // The active set A holds a longsword; the spare set B is empty.
        var s = InFight((Sword, HandAt(Hero, WeaponSetId.A, Hand.Main), 1), (Dagger, Ground(Diagonal), 1));

        var r = Accepted(s, PickUp(2));

        Assert.Equal<GameEvent>([new ItemMoved(2, Ground(Diagonal), HandAt(Hero, WeaponSetId.B, Hand.Main))], r.Events);
    }

    [Fact]
    public void A_weapon_goes_to_the_spare_set_when_B_is_active()
    {
        var s = InFight((Dagger, Ground(Own), 1));
        s = InventoryFold.Apply(s, new WeaponSetsSwapped(Hero));
        Assert.Equal(WeaponSetId.B, Inventory.Active(s, Hero));

        var r = Accepted(s, PickUp(1));

        Assert.Equal<GameEvent>([new ItemMoved(1, Ground(Own), HandAt(Hero, WeaponSetId.A, Hand.Main))], r.Events);
    }

    [Fact]
    public void A_weapon_with_a_spare_set_in_use_is_claimed()
    {
        // Only the spare off hand is held: the set is empty only when both hands are (ITEMS 5.2).
        var s = InFight((ItemFixtures.Orb, HandAt(Hero, WeaponSetId.B, Hand.Off), 1), (Sword, Ground(Own), 1));

        var r = Accepted(s, PickUp(2));

        Assert.Equal<GameEvent>([new ItemClaimed(2, Ground(Own), Claim(Hero))], r.Events);
    }

    [Fact]
    public void A_shield_is_claimed_even_with_an_empty_spare_set()
    {
        // Owner ruling 4: a mid-fight pickup puts only weapons in the spare set.
        var s = InFight((Shield, Ground(Own), 1));
        Assert.True(Inventory.IsSpareEmpty(s, Hero));

        var r = Accepted(s, PickUp(1));

        Assert.Equal<GameEvent>([new ItemClaimed(1, Ground(Own), Claim(Hero))], r.Events);
    }

    [Fact]
    public void Armour_and_a_focus_are_claimed()
    {
        var s = InFight((ItemFixtures.ChainMail, Ground(Own), 1), (ItemFixtures.Orb, Ground(Own), 1));

        var armour = Accepted(s, PickUp(1));
        Assert.Equal<GameEvent>([new ItemClaimed(1, Ground(Own), Claim(Hero))], armour.Events);

        var focus = Accepted(s, PickUp(2));
        Assert.Equal<GameEvent>([new ItemClaimed(2, Ground(Own), Claim(Hero))], focus.Events);
    }

    // --- The turn and the place ---

    [Fact]
    public void A_stunned_unit_can_pick_up_in_M1()
    {
        // M1-15b plan call 6: pickup has no condition-denial step (AbilityUse.Denied returns null for CostKind.Free, and
        // Denies has no free-interaction field), so an Incapacitated unit can still pick up on its turn. This is flagged
        // for the conditions owner in the README "M1-15b notes for owners"; a ruling that denies it flips this test.
        var s = InFight((Potion, Ground(Own), 1));
        s = Conditions.Insert(Rules, s, Catalogue.Stunned, Hero, new EffectSource(Foe), ConditionInsert.None).Next;

        var r = Accepted(s, PickUp(1));

        Assert.Equal(BeltAt(Hero, 0), Item(r.State, 1)!.Location);
    }

    [Fact]
    public void A_pickup_spends_the_free_interaction_and_draws_nothing()
    {
        var s = InFight((Potion, Ground(Own), 1));
        var before = Budget(s, Hero);
        Assert.False(before.FreeUsed);

        var r = Accepted(s, PickUp(1));

        // Only the free interaction: the action, bonus action, movement and reaction are untouched.
        Assert.Equal(before with { FreeUsed = true }, Budget(r.State, Hero));

        // A second pickup this turn is refused.
        var again = ItemFixtures.Seed(Rules, r.State, (Potion, Ground(Own), 1)).State;
        Refused(again, PickUp(2), CommandError.NoFreeInteraction);
    }

    [Fact]
    public void An_item_in_the_units_own_square_can_be_picked_up()
    {
        var s = InFight((Sword, Ground(Own), 1));

        var r = Accepted(s, PickUp(1));

        Assert.Equal(HandAt(Hero, WeaponSetId.B, Hand.Main), Item(r.State, 1)!.Location);
    }

    [Fact]
    public void A_diagonal_neighbour_can_be_picked_up()
    {
        var s = InFight((Sword, Ground(Diagonal), 1));
        Assert.Equal(1, GridPos.Distance(Own, Diagonal));

        var r = Accepted(s, PickUp(1));

        Assert.Equal(HandAt(Hero, WeaponSetId.B, Hand.Main), Item(r.State, 1)!.Location);
    }

    [Fact]
    public void Items_from_an_earlier_fight_can_be_picked_up()
    {
        // Dropped in fight 1; the claim is this fight's (3).
        var s = InFight((Remedy, Ground(Own, 1), 1));

        var r = Accepted(s, PickUp(1));

        Assert.Equal<GameEvent>([new ItemClaimed(1, Ground(Own, 1), Claim(Hero))], r.Events);
    }

    [Fact]
    public void Requirements_never_refuse_a_pickup()
    {
        // ITEMS 12.9: Strength and training gate wearing, never carrying. A two-hander goes to the empty spare set.
        var s = InFight((ItemFixtures.Greataxe, Ground(Own), 1));

        var r = Accepted(s, PickUp(1));

        Assert.Equal(HandAt(Hero, WeaponSetId.B, Hand.Main), Item(r.State, 1)!.Location);
    }

    // --- Refusals ---

    public static TheoryData<string, CommandError> RefusalCases => new()
    {
        { "unknown item", CommandError.UnknownItem },
        { "unknown unit", CommandError.UnknownUnit },
        { "out of combat", CommandError.NotInCombat },
        { "another unit's turn", CommandError.NotYourTurn },
        { "enemy picks up", CommandError.InvalidTarget },
        { "item in a pack", CommandError.InvalidTarget },
        { "claimed item", CommandError.InvalidTarget },
        { "ground key", CommandError.InvalidTarget },
        { "distance 2", CommandError.NotAdjacent },
        { "free interaction used", CommandError.NoFreeInteraction },
    };

    /// <summary>
    /// Call 6's refusals, in order; each case also holds the later reasons where it can (a far item, a spent free
    /// interaction), so the first reason is the one returned.
    /// </summary>
    [Theory]
    [MemberData(nameof(RefusalCases))]
    public void Refusals(string name, CommandError error)
    {
        var (s, command) = RefusalCase(name);
        Refused(s, command, error);
    }

    private static (GameState, PickUpCommand) RefusalCase(string name)
    {
        static GameState Spent(GameState s, UnitId u) => WithBudget(s, u, Budget(s, u) with { FreeUsed = true });

        return name switch
        {
            "unknown item" => (InFight((Potion, Ground(Own), 1)), PickUp(99, Gone)),
            "unknown unit" => (InFight((Potion, Ground(Far), 1)), PickUp(1, Gone)),
            "out of combat" => (
                Spent(ItemFixtures.Seed(Rules, Empty(), (Potion, Ground(Far, 0), 1)).State, Hero),
                PickUp(1)),
            "another unit's turn" => (Spent(InFight((Potion, Ground(Far), 1)), Ally), PickUp(1, Ally)),
            // ENM:2901: enemies never pick up; the foe holds the turn so the faction is what refuses.
            "enemy picks up" => (
                Spent(ItemFixtures.Seed(Rules, ItemFixtures.Fight(Empty(), Foe, Hero, Ally), (Potion, Ground(new GridPos(4, 1)), 1)).State, Foe),
                PickUp(1, Foe)),
            "item in a pack" => (InFight((Potion, PackAt(Hero, 0), 1)), PickUp(1)),
            "claimed item" => (Claimed(), PickUp(1)),
            // Keys are M1-30's and D-06's.
            "ground key" => (InFight((Key, Ground(Own), 1)), PickUp(1)),
            "distance 2" => (Spent(InFight((Potion, Ground(Far), 1)), Hero), PickUp(1)),
            "free interaction used" => (Spent(InFight((Potion, Ground(Own), 1)), Hero), PickUp(1)),
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, null),
        };
    }

    // A longsword (item 1) the hero claimed this fight, from its own square.
    private static GameState Claimed()
    {
        var s = InFight((Sword, Ground(Own), 1));
        return InventoryFold.Apply(s, new ItemClaimed(1, Ground(Own), Claim(Hero)));
    }

    [Fact]
    public void A_claimed_item_cannot_be_picked_up_by_its_claimant_or_another()
    {
        var s = Claimed();
        Refused(s, PickUp(1), CommandError.InvalidTarget);

        // The ally holds the turn and stands far away: the place is read before the distance.
        var ally = ItemFixtures.Fight(Empty(), Ally, Hero, Foe);
        ally = ItemFixtures.Seed(Rules, ally, (Sword, Ground(Own), 1)).State;
        ally = InventoryFold.Apply(ally, new ItemClaimed(1, Ground(Own), Claim(Hero)));
        Refused(ally, PickUp(1, Ally), CommandError.InvalidTarget);
    }
}
