using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// ITEMS 19.2's inventory invariants across one step (M1-15a plan call 7), for any command test to call on the state
/// before and after a step, accepted or refused. 15b reuses it for every in-combat command.
/// </summary>
internal static class InventoryAssert
{
    /// <summary>
    /// Asserts that <paramref name="after"/> keeps the invariants, and that the step from <paramref name="before"/> kept
    /// the capacity rule: one location per instance and no shared slot (<see cref="GameState.CheckItems"/>);
    /// <c>0 ≤ spent &lt; stackMax</c>; every belt holds only beltable items and no index at or past <c>beltSlotsMax</c>;
    /// every weapon set passes <see cref="Inventory.CheckSet"/>; for each pack and belt, if it was over capacity before
    /// the step its used count does not grow, and if it was not over before it is not over after; no armour-slot item
    /// moved (the armour slots hold the same items before and after); and every key is in <see cref="PartyKeys"/>, on the
    /// ground or carried, never in another party place (M1-15b plan call 8).
    /// </summary>
    public static void Holds(RulesContext rules, GameState before, GameState after)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);

        // One location per instance (the items are id-ordered, each once), no shared slot, well-formed stacks.
        GameState.CheckItems(after);
        foreach (var item in after.Items)
        {
            Assert.True(item.Spent >= 0 && item.Spent < item.StackMax, $"Item {item.Id} has spent {item.Spent} of {item.StackMax}.");
            var record = Record(rules, item);
            switch (item.Location)
            {
                case BeltSlot belt:
                    Assert.True(record.Beltable, $"Item {item.Id} ({item.Record}) is on a belt but is not beltable.");
                    Assert.True(
                        belt.Index < rules.Inventory.BeltSlotsMax,
                        $"Item {item.Id} is at belt index {belt.Index}, at or past beltSlotsMax {rules.Inventory.BeltSlotsMax}.");
                    break;
                case PartyKeys:
                    Assert.True(record.Category == ItemCategory.Key, $"Item {item.Id} ({item.Record}) is on the key ring but is not a key.");
                    break;
            }

            if (record.Category == ItemCategory.Key)
            {
                Assert.True(
                    item.Location is PartyKeys or GroundSpot or CarriedBy,
                    $"Key {item.Id} is at {item.Location}, outside the party keys, the ground and a monster's carried items.");
            }
        }

        foreach (var unit in after.Units.Where(u => u.Faction == Faction.Party))
        {
            foreach (var set in new[] { WeaponSetId.A, WeaponSetId.B })
            {
                var main = Inventory.At(after, new WeaponSetSlot(unit.Id, set, Hand.Main));
                var off = Inventory.At(after, new WeaponSetSlot(unit.Id, set, Hand.Off));
                var error = Inventory.CheckSet(
                    rules, main is null ? null : Record(rules, main), off is null ? null : Record(rules, off));
                Assert.True(error == CommandError.None, $"Unit {unit.Id.Value}'s set {set} fails W 11.1: {error}.");
            }

            if (before.FindUnit(unit.Id) is null)
            {
                continue;
            }

            Room(
                $"Unit {unit.Id.Value}'s pack",
                Inventory.PackOver(rules, before, unit.Id),
                Inventory.PackUsed(rules, before, unit.Id),
                Inventory.PackOver(rules, after, unit.Id),
                Inventory.PackUsed(rules, after, unit.Id));
            Room(
                $"Unit {unit.Id.Value}'s belt",
                Inventory.BeltOver(rules, before, unit.Id),
                Inventory.BeltUsed(before, unit.Id),
                Inventory.BeltOver(rules, after, unit.Id),
                Inventory.BeltUsed(after, unit.Id));
        }

        Assert.Equal(Armour(before), Armour(after));
    }

    // Over capacity only from a capacity loss (ITEMS 5.4): an over place never grows, and a step never takes a place over.
    private static void Room(string place, bool overBefore, int usedBefore, bool overAfter, int usedAfter)
    {
        if (overBefore)
        {
            Assert.True(usedAfter <= usedBefore, $"{place} was over capacity and grew from {usedBefore} to {usedAfter}.");
        }
        else
        {
            Assert.False(overAfter, $"{place} went over capacity ({usedBefore} to {usedAfter}).");
        }
    }

    // The armour slots' items, by id: (id, holder).
    private static (int Id, int Unit)[] Armour(GameState s) =>
        [.. s.Items.Where(i => i.Location is ArmourSlot).Select(i => (i.Id, ((ArmourSlot)i.Location).Unit.Value))];

    private static ItemDefinition Record(RulesContext rules, ItemInstance item) =>
        rules.FindItem(item.Record) ?? throw new InvalidOperationException($"Item {item.Id} has the unknown record \"{item.Record}\".");
}
