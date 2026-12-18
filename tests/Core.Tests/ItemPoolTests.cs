using System.Collections.Immutable;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-16e-3 Task 4 (lead's calls 2, 5, 6, 7 and 26; Critic N2 and N4; Review Focus 5): <see cref="ItemPools"/> reads an
/// item's property pools (the declaration on the property record, the spent counts on the instance), the one folded
/// event <see cref="ItemChargeSpent"/> spends them, and <see cref="Turns.FightReady"/> silently refills every
/// <c>fight</c> pool at combat start, in the opener's view too. The heroes are party units with Strength 1, the low one
/// (1) at level 1 and the high one (2) at level 9, out of combat unless a row starts one.
/// </summary>
public class ItemPoolTests
{
    private static readonly UnitId Low = new(1);
    private static readonly UnitId High = new(2);

    private const string Thunderous = "prop.thunderous";
    private const string KeepBack = "prop.keep_back";

    private static readonly RulesContext R = ChargeFixtures.Rules();

    private static readonly GridMap Open = GridMap.Parse(
        "........",
        "........");

    private static GameState Heroes() =>
        GameState.Create(Open, [Hero(1, 0, 0, str: 1, level: 1), Hero(2, 3, 0, str: 1, level: 9)], 7);

    // The heroes with the given items seeded in order (ids 1, 2, ...); asserts once that the first is not Strained.
    private static GameState Scene(params (string Record, ItemLocation At)[] items)
    {
        var s = ItemFixtures.Seed(R, Heroes(), [.. items.Select(i => (i.Record, i.At, 1))]).State;
        if (items[0].At.Holder is { } holder)
        {
            Assert.False(Weapons.IsStrained(R, s, holder, R.FindItem(items[0].Record)!));
        }

        return s;
    }

    private static WeaponSetSlot MainHand(UnitId unit, WeaponSetId set = WeaponSetId.A) => new(unit, set, Hand.Main);

    private static ItemInstance Item(GameState s, int id) => s.Items.Single(i => i.Id == id);

    [Fact]
    public void Max_follows_the_holder_band()
    {
        var low = Scene((ChargeFixtures.ThunderousWarhammer, MainHand(Low)));
        var high = Scene((ChargeFixtures.ThunderousWarhammer, MainHand(High)));
        Assert.Equal(1, ItemPools.Max(R, low, Item(low, 1), Thunderous));
        Assert.Equal(2, ItemPools.Max(R, high, Item(high, 1), Thunderous));

        // Keep Back's flat 2 at both bands.
        var pikeLow = Scene((ChargeFixtures.KeepBackPike, MainHand(Low)));
        var pikeHigh = Scene((ChargeFixtures.KeepBackPike, MainHand(High)));
        Assert.Equal(2, ItemPools.Max(R, pikeLow, Item(pikeLow, 1), KeepBack));
        Assert.Equal(2, ItemPools.Max(R, pikeHigh, Item(pikeHigh, 1), KeepBack));

        // A band-scaled pool on the ground has no holder, so no maximum; a property the item lacks has none either.
        var ground = Scene((ChargeFixtures.ThunderousWarhammer, new GroundSpot(new GridPos(1, 1), 0)));
        Assert.Null(ItemPools.Max(R, ground, Item(ground, 1), Thunderous));
        Assert.Null(ItemPools.Max(R, pikeLow, Item(pikeLow, 1), Thunderous));
        Assert.Null(ItemPools.Current(R, ground, Item(ground, 1), Thunderous));
    }

    [Fact]
    public void Current_floors_at_zero_after_a_band_drop()
    {
        var s = ChargeFixtures.Spend(Scene((ChargeFixtures.ThunderousWarhammer, MainHand(High))), High, 1, Thunderous, times: 2);
        Assert.Equal(0, ItemPools.Current(R, s, Item(s, 1), Thunderous));

        var moved = InventoryFold.Apply(s, new ItemMoved(1, MainHand(High), new PackSlot(Low, 0)));

        Assert.Equal(2, ItemPools.Spent(Item(moved, 1), Thunderous));
        Assert.Equal(1, ItemPools.Max(R, moved, Item(moved, 1), Thunderous));
        Assert.Equal(0, ItemPools.Current(R, moved, Item(moved, 1), Thunderous));
    }

    [Fact]
    public void Spend_folds_and_the_fold_equals_the_state()
    {
        var before = Scene((ChargeFixtures.KeepBackPike, MainHand(Low)));
        Assert.Equal(CommandError.None, ItemPools.CheckSpend(R, before, Item(before, 1), KeepBack));

        var (once, first) = ItemPools.Spend(before, Low, 1, KeepBack);
        var (twice, second) = ItemPools.Spend(once, Low, 1, KeepBack);

        Assert.Equal(new ItemChargeSpent(Low, 1, KeepBack), first);
        Assert.Equal(new[] { new PoolSpend(KeepBack, 2) }, Item(twice, 1).Pools.ToArray());
        Assert.True(InventoryFold.ApplyAll(before, [first, second]).Items.SequenceEqual(twice.Items));
        Assert.Equal(0, ItemPools.Current(R, twice, Item(twice, 1), KeepBack));
        Assert.Equal(CommandError.NoUsesLeft, ItemPools.CheckSpend(R, twice, Item(twice, 1), KeepBack));

        // A property the item does not hold has no pool to spend.
        Assert.Equal(CommandError.NoUsesLeft, ItemPools.CheckSpend(R, before, Item(before, 1), Thunderous));
    }

    [Fact]
    public void Fight_pools_refill_at_combat_start_and_in_the_opener_view()
    {
        var s = Scene(
            (ChargeFixtures.ForestrokeDagger, MainHand(Low)),
            (ChargeFixtures.QuickdrawDagger, new WeaponSetSlot(Low, WeaponSetId.A, Hand.Off)),
            (ChargeFixtures.ThunderousWarhammer, MainHand(Low, WeaponSetId.B)));
        s = ChargeFixtures.Spend(s, Low, 1, PropertyRules.ForestrokeId);
        s = ChargeFixtures.Spend(s, Low, 2, PropertyRules.QuickdrawId);
        s = ChargeFixtures.Spend(s, Low, 3, Thunderous);

        var (_, fight) = Turns.BeginCombat(R, s);
        var view = Turns.CombatStartView(R, s);

        foreach (var state in new[] { fight, view })
        {
            Assert.Empty(Item(state, 1).Pools);
            Assert.Empty(Item(state, 2).Pools);
            Assert.Equal(new[] { new PoolSpend(Thunderous, 1) }, Item(state, 3).Pools.ToArray());
        }
    }

    [Fact]
    public void Rest_pools_are_not_refilled_at_fight_start()
    {
        var s = ChargeFixtures.Spend(Scene((ChargeFixtures.KeepBackPike, MainHand(Low))), Low, 1, KeepBack, times: 2);

        var (_, first) = Turns.BeginCombat(R, s);
        var (_, second) = Turns.BeginCombat(R, first with { Combat = null });

        Assert.Equal(new[] { new PoolSpend(KeepBack, 2) }, Item(first, 1).Pools.ToArray());
        Assert.Equal(new[] { new PoolSpend(KeepBack, 2) }, Item(second, 1).Pools.ToArray());
    }

    [Fact]
    public void Unknown_pool_ids_are_kept()
    {
        // prop.long_haft declares no pool: its entry is no fight pool's, so the refill keeps it beside the dropped one.
        var s = Scene((ChargeFixtures.ForestrokeDagger, MainHand(Low)));
        Assert.Null(R.FindProperty("prop.long_haft")!.Pool);
        var spends = ImmutableArray.Create(new PoolSpend(PropertyRules.ForestrokeId, 1), new PoolSpend("prop.long_haft", 1));
        s = s with { Items = [Item(s, 1) with { Pools = spends }] };

        var (_, fight) = Turns.BeginCombat(R, s);

        Assert.Equal(new[] { new PoolSpend("prop.long_haft", 1) }, Item(fight, 1).Pools.ToArray());
    }

    [Theory]
    [InlineData(RefillTag.Fight)]
    [InlineData(RefillTag.Rest)]
    [InlineData(RefillTag.Camp)]
    public void An_averb_fight_key_refills_at_fight_start_only(RefillTag tag)
    {
        // M1-17g-1 lead's call 7: Ringed's key (oncePer: fight) drops at Fight only; prop.long_haft (no pool) stays.
        var s = Scene((ChargeFixtures.ForestrokeDagger, MainHand(Low)));
        var spends = ImmutableArray.Create(new PoolSpend(ArmourVerbIds.Ringed, 1), new PoolSpend("prop.long_haft", 1));
        s = s with { Items = [Item(s, 1) with { Pools = spends }] };

        var pools = Item(ItemPools.Refilled(R, s, tag), 1).Pools;

        Assert.Contains(new PoolSpend("prop.long_haft", 1), pools);
        Assert.Equal(tag != RefillTag.Fight, pools.Contains(new PoolSpend(ArmourVerbIds.Ringed, 1)));
    }

    [Fact]
    public void Handing_over_keeps_spent()
    {
        var s = ChargeFixtures.Spend(Scene((ChargeFixtures.KeepBackPike, MainHand(Low))), Low, 1, KeepBack);

        var handed = InventoryFold.Apply(s, new ItemMoved(1, MainHand(Low), MainHand(High)));

        Assert.Equal(MainHand(High), Item(handed, 1).Location);
        Assert.Equal(new[] { new PoolSpend(KeepBack, 1) }, Item(handed, 1).Pools.ToArray());
    }

    // --- M1-16e-4 Task 2: Kiter's Step and Lunging pools (lead's call 2) and the held payer (lead's call 5) ---

    // A lone party hero (1) at level, holding record in its active main hand; asserts it is not Strained.
    private static GameState AtLevel(int level, string record)
    {
        var lone = GameState.Create(Open, [Hero(1, 0, 0, str: 1, level: level)], 7);
        var s = ItemFixtures.Seed(R, lone, [(record, MainHand(Low), 1)]).State;
        Assert.False(Weapons.IsStrained(R, s, Low, R.FindItem(record)!));
        return s;
    }

    [Fact]
    public void Kiters_step_max_is_1_1_2_by_band()
    {
        var max = new[] { 1, 5, 9 }.Select(level =>
        {
            var s = AtLevel(level, ChargeFixtures.KitersCrossbow);
            return ItemPools.Max(R, s, Item(s, 1), PropertyRules.KitersStepId);
        });

        Assert.Equal(new int?[] { 1, 1, 2 }, max.ToArray());
    }

    [Fact]
    public void Lunging_max_is_1_2_2_by_band()
    {
        var max = new[] { 1, 5, 9 }.Select(level =>
        {
            var s = AtLevel(level, "item.weapon.foragers_spear");
            return ItemPools.Max(R, s, Item(s, 1), PropertyRules.LungingId);
        });

        Assert.Equal(new int?[] { 1, 2, 2 }, max.ToArray());
    }

    [Fact]
    public void Held_payer_is_the_main_hand_then_the_off_hand()
    {
        var s = Scene(
            (ChargeFixtures.LungingDagger, MainHand(Low)),
            (ChargeFixtures.LungingDagger, new WeaponSetSlot(Low, WeaponSetId.A, Hand.Off)));
        Assert.Equal(1, ItemPools.HeldPayer(R, s, Low, WeaponSetId.A, PropertyRules.LungingId));

        s = ChargeFixtures.Spend(s, Low, 1, PropertyRules.LungingId);
        Assert.Equal(2, ItemPools.HeldPayer(R, s, Low, WeaponSetId.A, PropertyRules.LungingId));

        s = ChargeFixtures.Spend(s, Low, 2, PropertyRules.LungingId);
        Assert.Null(ItemPools.HeldPayer(R, s, Low, WeaponSetId.A, PropertyRules.LungingId));

        var fresh = Scene(
            (ChargeFixtures.LungingDagger, MainHand(Low)),
            (ChargeFixtures.LungingDagger, new WeaponSetSlot(Low, WeaponSetId.A, Hand.Off)));
        Assert.Null(ItemPools.HeldPayer(R, fresh, Low, WeaponSetId.B, PropertyRules.LungingId));
        Assert.Null(ItemPools.HeldPayer(R, fresh, Low, WeaponSetId.A, PropertyRules.KitersStepId));
        Assert.Null(ItemPools.HeldPayer(R, fresh, new UnitId(9), WeaponSetId.A, PropertyRules.LungingId));
    }

    // pin: passes once the type exists; the guard is that no future rule event names it (Critic N4).
    [Fact]
    public void ItemChargeSpent_raises_no_rule_event() =>
        Assert.True(R.EventsRaisedBy(new ItemChargeSpent(Low, 1, PropertyRules.ForestrokeId)).IsEmpty);

    [Fact]
    public void The_fold_refuses_a_spend_on_an_item_the_unit_does_not_hold()
    {
        var s = Scene((ChargeFixtures.ForestrokeDagger, new GroundSpot(new GridPos(1, 1), 0)));

        var ex = Assert.Throws<InvalidOperationException>(
            () => InventoryFold.Apply(s, new ItemChargeSpent(Low, 1, PropertyRules.ForestrokeId)));

        Assert.Contains("is not held", ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(1, 9, "prop.forestroke", "names no item")]
    [InlineData(2, 1, "prop.forestroke", "is not held by unit 2")]
    [InlineData(1, 1, "Prop.Forestroke", "pool 'Prop.Forestroke' is not a content id")]
    public void The_fold_refuses_a_malformed_spend(int unit, int item, string pool, string expected)
    {
        var s = Scene((ChargeFixtures.ForestrokeDagger, MainHand(Low)));

        var ex = Assert.Throws<InvalidOperationException>(
            () => InventoryFold.Apply(s, new ItemChargeSpent(new UnitId(unit), item, pool)));

        Assert.Contains(expected, ex.Message, StringComparison.Ordinal);

        // Positive control: the well-formed spend folds.
        Assert.Single(Item(InventoryFold.Apply(s, new ItemChargeSpent(Low, 1, PropertyRules.ForestrokeId)), 1).Pools);
    }
}
