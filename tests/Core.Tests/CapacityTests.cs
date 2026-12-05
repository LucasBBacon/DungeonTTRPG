using System.Collections.Immutable;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.ContestKit;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// Pack and belt capacity, used slots and the over-capacity flag, and the active and spare sets (M1-15a Task 5, plan call
/// 5). Capacity reads Strength excluding conditions (ITEMS 5.4).
/// </summary>
public class CapacityTests
{
    private const string ConditionStrength = "cond.test.strength.plus2";
    private const string GearStrength = "gear.test.strength.plus1";
    private const string GearPack = "gear.test.packslots.plus1";

    private static readonly UnitId Hero = Fixtures.Hero;

    private static readonly RulesContext Rules = ItemFixtures.Rules(
        Def(ConditionStrength, "condition", Add("strength", 2)),
        Def(GearStrength, "gear", Add("strength", 1)),
        Def(GearPack, "gear", Add("packSlots", 1)));

    private static GameState Calm(int strength = 0, params string[] effects) =>
        CalmOf(
            Block(Zero.With(Ability.Strength, strength)),
            Block(Zero),
            effects: effects.Select(e => (Hero, e)).ToArray());

    [Theory]
    [InlineData(-3, 2)]
    [InlineData(-1, 2)]
    [InlineData(0, 3)]
    [InlineData(1, 4)]
    [InlineData(3, 6)]
    [InlineData(5, 8)]
    public void Pack_capacity_is_max_2_and_3_plus_Strength(int strength, int capacity) =>
        Assert.Equal(capacity, Inventory.PackCapacity(Rules, Calm(strength), Hero));

    [Fact]
    public void Capacity_ignores_a_condition_that_raises_Strength()
    {
        var s = Calm(0, ConditionStrength);

        Assert.Equal(3, Inventory.PackCapacity(Rules, s, Hero));
        Assert.Equal(2, Effects.Number(Rules, s, Hero, "strength"));
        Assert.Equal(0, Effects.NumberExcludingConditions(Rules, s, Hero, "strength"));
    }

    [Fact]
    public void Capacity_counts_gear_that_raises_Strength() =>
        Assert.Equal(4, Inventory.PackCapacity(Rules, Calm(0, GearStrength), Hero));

    [Fact]
    public void A_gear_grant_on_packSlots_adds() =>
        Assert.Equal(4, Inventory.PackCapacity(Rules, Calm(0, GearPack), Hero));

    [Fact]
    public void Pack_used_is_the_sum_of_sizes()
    {
        var (s, _) = ItemFixtures.Seed(
            Rules,
            Calm(),
            (ItemFixtures.Longsword, new PackSlot(Hero, 0), 1),
            (ItemFixtures.Shield, new PackSlot(Hero, 1), 1),
            (ItemFixtures.HealingPotion, new PackSlot(Hero, 2), 3));

        Assert.Equal(4, Inventory.PackUsed(Rules, s, Hero));
        Assert.Equal(1, Inventory.PackCost(Rules, Inventory.Find(s, 1)!));
        Assert.Equal(2, Inventory.PackCost(Rules, Inventory.Find(s, 2)!));
        Assert.Equal(1, Inventory.PackCost(Rules, Inventory.Find(s, 3)!));
        Assert.True(Inventory.PackOver(Rules, s, Hero));
    }

    [Fact]
    public void A_key_is_never_in_the_pack_cost()
    {
        var (s, _) = ItemFixtures.Seed(
            Rules,
            Calm(),
            (ItemFixtures.FloorKey, PartyKeys.Instance, 1),
            (ItemFixtures.Longsword, new PackSlot(Hero, 0), 1));

        Assert.Equal(0, Inventory.PackCost(Rules, Inventory.Find(s, 1)!));
        Assert.Equal(1, Inventory.PackUsed(Rules, s, Hero));
    }

    [Fact]
    public void Belt_capacity_is_beltSlots_never_above_beltSlotsMax()
    {
        var s = Calm();
        Assert.Equal(2, Inventory.BeltCapacity(Rules, s, Hero));

        // The loader refuses beltSlots above beltSlotsMax, so the widest belt content can give is beltSlotsMax.
        var files = Sim.Tools.ContentDirectory.Read(Path.Combine(RepoRoot.Find(), "content"))
            .Select(f => f.Name == InventoryKind.File ? f with { Text = f.Text.Replace("\"beltSlots\": 2", "\"beltSlots\": 3") } : f);
        var wide = RulesContext.Create(Content.ContentLoader.Load(files), items: ItemFixtures.All);
        Assert.Equal(3, wide.Inventory.BeltSlots);
        Assert.Equal(3, Inventory.BeltCapacity(wide, s, Hero));

        var (seeded, _) = ItemFixtures.Seed(
            Rules,
            s,
            (ItemFixtures.HealingPotion, new BeltSlot(Hero, 0), 2),
            (ItemFixtures.HealingPotion, new BeltSlot(Hero, 1), 1));
        Assert.Equal(2, Inventory.BeltUsed(seeded, Hero));
        Assert.False(Inventory.BeltOver(Rules, seeded, Hero));
    }

    [Fact]
    public void Over_capacity_is_used_above_capacity()
    {
        var (full, _) = ItemFixtures.Seed(
            Rules,
            Calm(0, GearStrength),
            (ItemFixtures.Shield, new PackSlot(Hero, 0), 1),
            (ItemFixtures.Longsword, new PackSlot(Hero, 1), 1),
            (ItemFixtures.Dagger, new PackSlot(Hero, 2), 1));
        Assert.Equal(4, Inventory.PackCapacity(Rules, full, Hero));
        Assert.Equal(4, Inventory.PackUsed(Rules, full, Hero));
        Assert.False(Inventory.PackOver(Rules, full, Hero));

        var gearSeq = full.Effects.Single(e => e.EffectId == GearStrength).Seq;
        var lost = Effects.Remove(full, gearSeq);

        Assert.Equal(3, Inventory.PackCapacity(Rules, lost, Hero));
        Assert.Equal(4, Inventory.PackUsed(Rules, lost, Hero));
        Assert.True(Inventory.PackOver(Rules, lost, Hero));
        Assert.True(full.Items.SequenceEqual(lost.Items));
        Assert.Equal<int>([1, 2, 3], Inventory.In(lost, Hero, LocationKind.Pack).Select(i => i.Id).ToArray());
    }

    [Fact]
    public void In_lists_a_place_in_slot_order()
    {
        var (s, _) = ItemFixtures.Seed(
            Rules,
            Calm(),
            (ItemFixtures.Longsword, new PackSlot(Hero, 5), 1),
            (ItemFixtures.Dagger, new PackSlot(Hero, 1), 1),
            (ItemFixtures.HealingPotion, new BeltSlot(Hero, 1), 1),
            (ItemFixtures.HealingPotion, new BeltSlot(Hero, 0), 1),
            (ItemFixtures.Handaxe, new WeaponSetSlot(Hero, WeaponSetId.A, Hand.Main), 1));

        Assert.Equal<int>([2, 1], Inventory.In(s, Hero, LocationKind.Pack).Select(i => i.Id).ToArray());
        Assert.Equal<int>([4, 3], Inventory.In(s, Hero, LocationKind.Belt).Select(i => i.Id).ToArray());
        Assert.Equal<int>([5], Inventory.In(s, Hero, LocationKind.WeaponSet).Select(i => i.Id).ToArray());
        Assert.Equal(5, Inventory.At(s, new WeaponSetSlot(Hero, WeaponSetId.A, Hand.Main))!.Id);
        Assert.Null(Inventory.At(s, new WeaponSetSlot(Hero, WeaponSetId.A, Hand.Off)));
        Assert.Null(Inventory.Find(s, 6));
    }

    [Fact]
    public void Active_and_spare_follow_ActiveSet()
    {
        var s = Calm();
        Assert.Equal((WeaponSetId.A, WeaponSetId.B), (Inventory.Active(s, Hero), Inventory.Spare(s, Hero)));

        var swapped = s with
        {
            Units = s.Units.Select(u => u.Id == Hero ? u with { ActiveSet = WeaponSetId.B } : u).ToImmutableArray(),
        };
        Assert.Equal((WeaponSetId.B, WeaponSetId.A), (Inventory.Active(swapped, Hero), Inventory.Spare(swapped, Hero)));
    }
}
