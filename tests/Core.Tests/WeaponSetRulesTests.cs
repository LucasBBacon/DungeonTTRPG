using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>W 11.1 weapon-set legality and the armour gate (M1-15a Task 5, plan call 5; the gate since M1-18c).</summary>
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

    [Theory]
    [InlineData("no rest", false)]
    [InlineData("rested", true)]
    [InlineData("a tick later", false)]
    [InlineData("a fight later", false)]
    [InlineData("in a fight", false)]
    public void Armour_may_change_from_a_completed_rest_to_the_next_tick_or_fight(string name, bool allowed)
    {
        var rested = Fixtures.ShrineState() with { Tick = 20, FightCount = 2, Rested = new RestMark(20, 2) };
        var s = name switch
        {
            "no rest" => rested with { Rested = null },
            "rested" => rested,
            "a tick later" => rested with { Tick = 21 },
            "a fight later" => rested with { FightCount = 3 },
            "in a fight" => rested with { Combat = new CombatState([Fixtures.Hero], 0, 1) },
            _ => throw new ArgumentException(name, nameof(name)),
        };

        Assert.Equal(allowed, Inventory.ArmourChangeAllowed(s));
    }

    private static ItemDefinition? Def(string? id) => id is null ? null : Rules.FindItem(id)!;
}
