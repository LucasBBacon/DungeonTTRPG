using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;
using ConditionInsert = Dungeon.Core.Conditions.ConditionInsert;

/// <summary>
/// M1-16e-3 Task 11 (owner answer 27; lead's calls 7, 22 and 23; W 18.1, 18.2; ITEMS 7.1): Quickdraw. The first in-combat
/// swap into the set holding a Quickdraw item with a use left is free (no bonus action) and spends the item's
/// <c>fight</c> pool, the main hand paying first. A bonus-action denial still refuses; the hand swap never uses it; out of
/// combat nothing is spent; a set that also holds a <c>type</c> property suppresses it (<c>QuickdrawTypeConflict</c>, a
/// warning). The hero (1) at (0,0), the ally (2) at (0,1), the tough foe (3) at (1,0); the hero holds a plain longsword in
/// set A and the Vowkeeper (Binding Parry, Quickdraw) in set B unless a row says otherwise.
/// </summary>
public class QuickdrawTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId A = new(2);
    private static readonly UnitId F = new(3);

    private const string Longsword = "item.weapon.longsword";
    private const string Vowkeeper = "item.weapon.vowkeeper";
    private const string Dagger = "item.weapon.dagger";
    private const string Quickdraw = PropertyRules.QuickdrawId;

    // M1-17d-1 Task 8 (lead's call 9; W 18.2's eligible column, AR-50): a common shield holding Quickdraw.
    private const string ShieldQuick = "item.shield.test_quickdraw_shield";
    private const string Hailstruck = "item.shield.hailstruck_shield";

    // Both conflict fixtures (the set pair and the single item) and the Quickdraw shield load in one context.
    private static readonly RulesContext R = RulesContext.Create(
        ItemFixtures.RepositoryWith(
            [
                .. SignatureFixtures.Edits, .. ChargeFixtures.Edits, .. PropertyFixtures.QuickdrawConverted,
                .. PropertyFixtures.Notable(ShieldQuick, ItemFixtures.Shield, "common", Quickdraw), WeaponFixtures.EffectsEdit([]),
            ]),
        pools: AbilityFixtures.PoolTable,
        items: [.. ItemFixtures.All]);

    private static readonly GridMap Open = GridMap.Parse(
        "........",
        "........",
        "........");

    // Set A: a plain longsword (item 1). Set B: bMain (item 2) and bOff (item 3, if any).
    private static GameState Calm(string bMain = Vowkeeper, string? bOff = null)
    {
        var s = GameState.Create(Open, [Hero(1, 0, 0, str: 1), Hero(2, 0, 1), ToughFoe(3, 1, 0)], 7);
        s = Arm(R, s, H, Longsword);
        s = Arm(R, s, H, bMain, bOff, WeaponSetId.B);
        Assert.False(Weapons.IsStrained(R, s, H, R.FindItem(bMain)!));
        return s;
    }

    private static GameState Fighting(string bMain = Vowkeeper, string? bOff = null) => InFight(Calm(bMain, bOff), H, A, F);

    private static TurnBudget Budget(GameState s) => s.FindUnit(H)!.Budget;

    private static GameState WithBudget(GameState s, TurnBudget budget)
    {
        var u = s.FindUnit(H)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), u with { Budget = budget }) };
    }

    private static ItemInstance Item(GameState s, int id) => s.Items.Single(i => i.Id == id);

    private static StepResult Swap(GameState s) => Swap(s, R);

    private static StepResult Swap(GameState s, RulesContext rules) => Engine.Apply(s, new SwapWeaponSetsCommand(H), rules);

    private static StepResult Swapped(GameState s, RulesContext? rules = null)
    {
        var r = Swap(s, rules ?? R);
        Assert.Equal(CommandError.None, r.Error);
        return r;
    }

    private static bool SpendsAny(StepResult r) => r.Events.Any(e => e is ItemChargeSpent);

    [Fact]
    public void A_swap_to_a_Quickdraw_set_is_free_and_spends()
    {
        var s = Fighting();
        Assert.Equal(1, ItemPools.Current(R, s, Item(s, 2), Quickdraw));

        var r = Swapped(s);

        Assert.False(Budget(r.State).BonusUsed);
        Assert.Equal(Budget(s), Budget(r.State));
        Assert.Equal<GameEvent>([new WeaponSetsSwapped(H), new ItemChargeSpent(H, 2, Quickdraw)], r.Events);
        Assert.Equal(WeaponSetId.B, r.State.FindUnit(H)!.ActiveSet);
        Assert.Equal(new[] { new PoolSpend(Quickdraw, 1) }, Item(r.State, 2).Pools.ToArray());
        Assert.Equal(0, ItemPools.Current(R, r.State, Item(r.State, 2), Quickdraw));
    }

    [Fact]
    public void The_second_swap_into_it_costs_the_bonus()
    {
        var s = Fighting();
        var first = Swapped(s);

        // B → A: swapping away is not Quickdraw's.
        var away = Swapped(first.State);
        Assert.True(Budget(away.State).BonusUsed);
        Assert.False(SpendsAny(away));

        // The hero's next turn, as a fresh budget: A → B again costs the bonus, and the spent pool is not touched.
        var next = WithBudget(away.State, Budget(s));
        var again = Swapped(next);
        Assert.True(Budget(again.State).BonusUsed);
        Assert.Equal<GameEvent>([new WeaponSetsSwapped(H)], again.Events);
        Assert.Equal(new[] { new PoolSpend(Quickdraw, 1) }, Item(again.State, 2).Pools.ToArray());
    }

    [Fact]
    public void With_the_bonus_used_it_still_swaps()
    {
        var s = WithBudget(Fighting(), Budget(Fighting()) with { BonusUsed = true });

        var r = Swapped(s);

        Assert.Equal<GameEvent>([new WeaponSetsSwapped(H), new ItemChargeSpent(H, 2, Quickdraw)], r.Events);
        Assert.True(Budget(r.State).BonusUsed);

        // A free swap leaves the bonus unset, so two swaps in one turn are possible: the second costs it.
        var fresh = Swapped(Fighting());
        var back = Swapped(fresh.State);
        Assert.True(Budget(back.State).BonusUsed);
    }

    [Fact]
    public void Swapping_away_costs_the_bonus()
    {
        // The hero starts on set B (the Quickdraw set); swapping to set A, which holds none, costs the bonus.
        var s = Fighting();
        var u = s.FindUnit(H)!;
        s = s with { Units = s.Units.SetItem(s.Units.IndexOf(u), u with { ActiveSet = WeaponSetId.B }) };

        var r = Swapped(s);

        Assert.Equal(WeaponSetId.A, r.State.FindUnit(H)!.ActiveSet);
        Assert.True(Budget(r.State).BonusUsed);
        Assert.Equal<GameEvent>([new WeaponSetsSwapped(H)], r.Events);
        Assert.Empty(Item(r.State, 2).Pools);
    }

    [Fact]
    public void Out_of_combat_spends_nothing()
    {
        // pin: passes at HEAD. The swap is already free out of combat (ITEMS 7.1), so Quickdraw is not spent.
        var s = Calm();
        var r = Swapped(s);

        Assert.Equal<GameEvent>([new WeaponSetsSwapped(H)], r.Events);
        Assert.Equal(Budget(s), Budget(r.State));
        Assert.Empty(Item(r.State, 2).Pools);
        Assert.Equal((null, null), CombatItems.SwapCost(R, s, H));
    }

    public static TheoryData<string> Denials => new() { "dazed", "stunned", "surprised" };

    [Theory]
    [MemberData(nameof(Denials))]
    public void A_bonus_denial_still_refuses_and_spends_nothing(string denial)
    {
        var fight = Fighting();
        var s = denial switch
        {
            // Dazed denies the bonus once the action is spent (its oneOf denial).
            "dazed" => WithBudget(Insert(fight, "cond.dazed"), Budget(fight) with { ActionsUsed = 1 }),
            "stunned" => Insert(fight, "cond.stunned"),
            // Surprised denies {action, bonus} on the unit's round-1 turn.
            "surprised" => Insert(fight, Conditions.SurprisedId),
            _ => throw new ArgumentOutOfRangeException(nameof(denial), denial, null),
        };

        // Quickdraw would pay here: the denial wins anyway.
        Assert.Equal(2, CombatItems.SwapCost(R, s, H).Quickdraw);
        Refused(s, CommandError.BonusActionDenied);
    }

    [Fact]
    public void NotYourTurn_still_refuses()
    {
        // pin: passes at HEAD. The ally holds the turn.
        var s = InFight(Calm(), A, H, F);
        Refused(s, CommandError.NotYourTurn);
    }

    [Fact]
    public void The_hand_swap_never_uses_it()
    {
        // Set B: the Quickdraw dagger (item 2) in the main hand, a plain dagger (item 3) in the off hand.
        var calm = Calm(ChargeFixtures.QuickdrawDagger, Dagger);
        var u = calm.FindUnit(H)!;
        var onB = InFight(calm with { Units = calm.Units.SetItem(calm.Units.IndexOf(u), u with { ActiveSet = WeaponSetId.B }) }, H, A, F);

        var r = Engine.Apply(onB, new SwapHandsCommand(H), R);

        Assert.Equal(CommandError.None, r.Error);
        Assert.True(Budget(r.State).BonusUsed);
        Assert.False(SpendsAny(r));
        Assert.Empty(Item(r.State, 2).Pools);

        // Positive control: the set swap from A into the same set is free and spends.
        var set = Swapped(InFight(calm, H, A, F));
        Assert.False(Budget(set.State).BonusUsed);
        Assert.Contains(new ItemChargeSpent(H, 2, Quickdraw), set.Events);
    }

    [Fact]
    public void The_next_fight_refills_it()
    {
        var spent = Swapped(Fighting()).State;
        Assert.Equal(0, ItemPools.Current(R, spent, Item(spent, 2), Quickdraw));

        // The fight ends; the swap back out of combat is free and spends nothing.
        var calm = Swapped(spent with { Combat = null }).State;
        Assert.Equal(WeaponSetId.A, calm.FindUnit(H)!.ActiveSet);
        Assert.Equal(new[] { new PoolSpend(Quickdraw, 1) }, Item(calm, 2).Pools.ToArray());

        // A new fight refills it at combat start; with the hero holding the turn, the swap is free and spends again.
        var (_, begun) = Turns.BeginCombat(R, calm);
        Assert.Empty(Item(begun, 2).Pools);
        var second = Swapped(begun with { Combat = new CombatState([H, A, F], 0, 1) });
        Assert.False(Budget(second.State).BonusUsed);
        Assert.Equal<GameEvent>([new WeaponSetsSwapped(H), new ItemChargeSpent(H, 2, Quickdraw)], second.Events);

        // An opener fight refills it too: the hero opens on the foe with set A's longsword.
        var opened = Engine.Apply(calm, Command(H, F), R);
        Assert.Equal(CommandError.None, opened.Error);
        Assert.NotNull(opened.State.Combat);
        Assert.Empty(Item(opened.State, 2).Pools);
        Assert.Equal(1, ItemPools.Current(R, opened.State, Item(opened.State, 2), Quickdraw));
    }

    public static TheoryData<string> Conflicts => new() { "set", "item" };

    [Theory]
    [MemberData(nameof(Conflicts))]
    public void A_type_conflict_set_costs_the_bonus_and_reports_QuickdrawTypeConflict(string conflict)
    {
        var s = conflict switch
        {
            // The Quickdraw dagger in the main hand, the converted dagger (a type property) in the off hand.
            "set" => Fighting(ChargeFixtures.QuickdrawDagger, ChargeFixtures.ConvertedDagger),
            // One item holding both Converted and Quickdraw.
            "item" => Fighting("item.weapon.test_quick"),
            _ => throw new ArgumentOutOfRangeException(nameof(conflict), conflict, null),
        };
        Assert.Equal(1, ItemPools.Current(R, s, Item(s, 2), Quickdraw));

        Assert.Equal((null, "QuickdrawTypeConflict"), CombatItems.SwapCost(R, s, H));
        var r = Swapped(s);

        Assert.True(Budget(r.State).BonusUsed);
        Assert.Equal<GameEvent>([new WeaponSetsSwapped(H)], r.Events);
        Assert.Empty(Item(r.State, 2).Pools);
        Assert.Equal(Weapons.QuickdrawConflictReason, CombatItems.SwapCost(R, s, H).Suppressed);
    }

    [Fact]
    public void Main_hand_Quickdraw_pays_first()
    {
        // Set B holds two Quickdraw daggers; the off-hand one is seeded first, so it has the lower id (2) and the
        // main-hand one id 3: the main hand still pays first.
        var s = GameState.Create(Open, [Hero(1, 0, 0, str: 1), Hero(2, 0, 1), ToughFoe(3, 1, 0)], 7);
        s = Arm(R, s, H, Longsword);
        s = ItemFixtures.Seed(
            R,
            s,
            (ChargeFixtures.QuickdrawDagger, new WeaponSetSlot(H, WeaponSetId.B, Hand.Off), 1),
            (ChargeFixtures.QuickdrawDagger, new WeaponSetSlot(H, WeaponSetId.B, Hand.Main), 1)).State;
        Assert.False(Weapons.IsStrained(R, s, H, R.FindItem(ChargeFixtures.QuickdrawDagger)!));
        s = InFight(s, H, A, F);

        var r = Swapped(s);
        Assert.Equal<GameEvent>([new WeaponSetsSwapped(H), new ItemChargeSpent(H, 3, Quickdraw)], r.Events);
        Assert.Empty(Item(r.State, 2).Pools);

        // With the main hand's spent, the off hand's pays.
        var mainSpent = ChargeFixtures.Spend(s, H, 3, Quickdraw);
        Assert.Equal((2, null), CombatItems.SwapCost(R, mainSpent, H));
        var off = Swapped(mainSpent);
        Assert.Equal<GameEvent>([new WeaponSetsSwapped(H), new ItemChargeSpent(H, 2, Quickdraw)], off.Events);
        Assert.False(Budget(off.State).BonusUsed);
    }

    [Fact]
    public void The_fold_equals_the_state()
    {
        // A free swap writes no budget, so the fold of its events is the whole result.
        var s = Fighting();
        var r = Swapped(s);
        Assert.Equal(StateDigest.Of(InventoryFold.ApplyAll(s, r.Events)), StateDigest.Of(r.State));
        Assert.True(InventoryFold.ApplyAll(s, r.Events).Items.SequenceEqual(r.State.Items));
    }

    // --- A Quickdraw shield (M1-17d-1 Task 8; lead's calls 9, 12 and 16; AR-50) ---
    // pin: passes at HEAD of this branch (Tasks 2-4 made the records load; SwapCost, AddFacts and ItemPools read both hands
    // of the destination set with no category filter); positive control: A_swap_to_a_Quickdraw_set_is_free_and_spends,
    // the same reader on a weapon.

    [Fact]
    public void A_swap_to_a_set_with_a_Quickdraw_shield_is_free_and_spends_the_shield()
    {
        // Set B: a plain longsword (item 2) and the Quickdraw shield (item 3) in the off hand.
        var s = Fighting(Longsword, ShieldQuick);
        Assert.Equal(ItemCategory.Shield, R.FindItem(Item(s, 3).Record)!.Category);
        Assert.Equal(1, ItemPools.Current(R, s, Item(s, 3), Quickdraw));
        Assert.Equal((3, null), CombatItems.SwapCost(R, s, H));

        var r = Swapped(s);

        Assert.Equal<GameEvent>([new WeaponSetsSwapped(H), new ItemChargeSpent(H, 3, Quickdraw)], r.Events);
        Assert.False(Budget(r.State).BonusUsed);
        Assert.Equal(Budget(s), Budget(r.State));
        Assert.Equal(new[] { new PoolSpend(Quickdraw, 1) }, Item(r.State, 3).Pools.ToArray());
        Assert.Equal(0, ItemPools.Current(R, r.State, Item(r.State, 3), Quickdraw));
        Assert.Empty(Item(r.State, 2).Pools);
    }

    [Fact]
    public void Main_hand_Quickdraw_pays_before_the_shield()
    {
        // Set B: the Vowkeeper (item 2, Quickdraw) in the main hand, the Quickdraw shield (item 3) in the off hand.
        var s = Fighting(Vowkeeper, ShieldQuick);
        Assert.Equal((2, null), CombatItems.SwapCost(R, s, H));

        var r = Swapped(s);

        Assert.Equal<GameEvent>([new WeaponSetsSwapped(H), new ItemChargeSpent(H, 2, Quickdraw)], r.Events);
        Assert.False(Budget(r.State).BonusUsed);
        Assert.Empty(Item(r.State, 3).Pools);
        Assert.Equal(1, ItemPools.Current(R, r.State, Item(r.State, 3), Quickdraw));
    }

    [Fact]
    public void The_next_fight_refills_the_shield()
    {
        var spent = Swapped(Fighting(Longsword, ShieldQuick)).State;
        Assert.Equal(0, ItemPools.Current(R, spent, Item(spent, 3), Quickdraw));

        // The fight ends; the swap back out of combat is free and spends nothing.
        var calm = Swapped(spent with { Combat = null }).State;
        Assert.Equal(WeaponSetId.A, calm.FindUnit(H)!.ActiveSet);
        Assert.Equal(new[] { new PoolSpend(Quickdraw, 1) }, Item(calm, 3).Pools.ToArray());

        // A new fight refills it at combat start; with the hero holding the turn, the swap is free and spends again.
        var (_, begun) = Turns.BeginCombat(R, calm);
        Assert.Empty(Item(begun, 3).Pools);
        var second = Swapped(begun with { Combat = new CombatState([H, A, F], 0, 1) });
        Assert.False(Budget(second.State).BonusUsed);
        Assert.Equal<GameEvent>([new WeaponSetsSwapped(H), new ItemChargeSpent(H, 3, Quickdraw)], second.Events);
    }

    [Fact]
    public void An_untrained_shield_still_pays_Quickdraw()
    {
        // Lead's call 12 (critic S7; W 10.2, AR 7.1): properties keep working without training; only signatures go off
        // with the verb. OD-9 keeps an untrained hero from equipping a shield in play (PartyView); the seam reaches it.
        var untrained = R.WithArmourTraining([new UnitArmourTraining(H, ArmourTraining.Heavy, Shields: false)]);
        var s = Fighting(Longsword, ShieldQuick);
        Assert.Equal((3, null), CombatItems.SwapCost(untrained, s, H));

        var r = Swapped(s, untrained);

        Assert.Equal<GameEvent>([new WeaponSetsSwapped(H), new ItemChargeSpent(H, 3, Quickdraw)], r.Events);
        Assert.False(Budget(r.State).BonusUsed);
        Assert.Equal(0, ItemPools.Current(untrained, r.State, Item(r.State, 3), Quickdraw));
    }

    [Fact]
    public void Vowkeeper_beside_Hailstruck_Shield_reports_QuickdrawTypeConflict()
    {
        // Real content (lead's calls 15 and 16): Hailstruck's Spiked Boss is a `type` property (whole, piercing), so the
        // set fails W 21.1 rule 11 and Quickdraw is suppressed: a warning, never a refusal.
        var s = Fighting(Vowkeeper, Hailstruck);
        Assert.Equal(1, ItemPools.Current(R, s, Item(s, 2), Quickdraw));

        Assert.Equal((null, "QuickdrawTypeConflict"), CombatItems.SwapCost(R, s, H));
        var r = Swapped(s);

        Assert.True(Budget(r.State).BonusUsed);
        Assert.Equal<GameEvent>([new WeaponSetsSwapped(H)], r.Events);
        Assert.Empty(Item(r.State, 2).Pools);
        Assert.Equal(1, ItemPools.Current(R, r.State, Item(r.State, 2), Quickdraw));
    }

    private static GameState Insert(GameState s, string condition) =>
        Conditions.Insert(R, s, condition, H, new EffectSource(F), ConditionInsert.None).Next;

    /// <summary>A refusal costs nothing: the same state, no events, the same digest, counters and tick.</summary>
    private static void Refused(GameState s, CommandError error)
    {
        var digest = StateDigest.Of(s);
        var r = Swap(s);
        Assert.Equal(error, r.Error);
        Assert.Same(s, r.State);
        Assert.Empty(r.Events);
        Assert.Equal(digest, StateDigest.Of(r.State));
        Assert.Equal(s.Tick, r.State.Tick);
        Assert.Equal(s.NextEventSeq, r.State.NextEventSeq);
    }
}
