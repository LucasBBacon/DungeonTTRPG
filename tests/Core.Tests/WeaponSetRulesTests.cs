using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>W 11.1 weapon-set legality and the armour gate (M1-15a Task 5, plan call 5).</summary>
public class WeaponSetRulesTests
{
    private static readonly RulesContext Rules = ItemFixtures.Rules();

    [Theory]
    [InlineData(ItemFixtures.Longsword, null, CommandError.None)]
    [InlineData(ItemFixtures.Longsword, ItemFixtures.Shield, CommandError.None)]
    [InlineData(ItemFixtures.Dagger, ItemFixtures.Handaxe, CommandError.None)]
    [InlineData(ItemFixtures.Longsword, ItemFixtures.Dagger, CommandError.HandBlocked)]
    [InlineData(null, ItemFixtures.Dagger, CommandError.HandBlocked)]
    [InlineData(ItemFixtures.Greataxe, null, CommandError.None)]
    [InlineData(ItemFixtures.Greataxe, ItemFixtures.Shield, CommandError.HandBlocked)]
    [InlineData(ItemFixtures.Shield, null, CommandError.WrongHand)]
    [InlineData(null, ItemFixtures.Shield, CommandError.None)]
    [InlineData(ItemFixtures.Orb, null, CommandError.WrongHand)]
    [InlineData(ItemFixtures.Longsword, ItemFixtures.Orb, CommandError.None)]
    [InlineData(ItemFixtures.HealingPotion, null, CommandError.WrongHand)]
    [InlineData(ItemFixtures.ChainMail, null, CommandError.WrongHand)]
    [InlineData(null, ItemFixtures.Greataxe, CommandError.WrongHand)]
    [InlineData(null, ItemFixtures.Longsword, CommandError.WrongHand)]
    public void CheckSet(string? main, string? off, CommandError expected) =>
        Assert.Equal(expected, Inventory.CheckSet(Rules, Def(main), Def(off)));

    [Fact]
    public void Armour_change_is_never_allowed_in_15a() =>
        Assert.False(Inventory.ArmourChangeAllowed(Fixtures.ShrineState()));

    private static ItemDefinition? Def(string? id) => id is null ? null : Rules.FindItem(id)!;
}
