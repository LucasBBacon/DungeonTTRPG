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
    /// the capacity rule: one location per instance and no shared slot (<see cref="GameState.CheckItems(GameState)"/>);
    /// <c>0 ≤ spent &lt; stackMax</c>; every belt holds only beltable items and no index at or past <c>beltSlotsMax</c>;
    /// every weapon set passes <see cref="Inventory.CheckSet"/>; for each pack and belt, if it was over capacity before
    /// the step its used count does not grow, and if it was not over before it is not over after; every key is in
    /// <see cref="PartyKeys"/>, on the ground or carried, never in another party place; every worn item is armour; and,
    /// from M1-15b plan call 8, no armour-slot item moved unless armour could change before the step
    /// (<see cref="Inventory.ArmourChangeAllowed"/>, M1-18c), in combat no pack's contents changed unless <paramref name="retrieve"/> (the step is a
    /// Retrieve, the one in-combat command that takes from a pack; ITEMS 7.2), and no item went to the ground but by a
    /// death drop (<see cref="DeathDropped"/>), which is the one legal way for armour and a pack's items to leave in
    /// combat. Every fight id is within its bounds through <see cref="GameState.CheckItems(GameState)"/>. The supply is
    /// at least 0 and at most the cap, or what it was before the step if that was above the cap (M1-18b).
    /// </summary>
    public static void Holds(RulesContext rules, GameState before, GameState after, bool retrieve = false)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);

        // One location per instance (the items are id-ordered, each once), no shared slot, well-formed stacks.
        GameState.CheckItems(after);
        Assert.True(0 <= after.Supply, $"The supply is {after.Supply}.");
        Assert.True(
            after.Supply <= Math.Max(rules.Inventory.SupplyCap, before.Supply),
            $"The supply went from {before.Supply} to {after.Supply}, above the cap {rules.Inventory.SupplyCap}.");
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
                case ArmourSlot:
                    Assert.True(record.Category == ItemCategory.Armour, $"Item {item.Id} ({item.Record}) is worn but is not armour.");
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

        // Nothing reaches the ground but a death drop.
        foreach (var item in after.Items)
        {
            if (Inventory.Find(before, item.Id) is { } was && was.Location != item.Location && item.Location is GroundSpot)
            {
                Assert.True(
                    DeathDropped(before, after, was, item),
                    $"Item {item.Id} went from {was.Location} to {item.Location}, which is not a death drop.");
            }
        }

        if (!Inventory.ArmourChangeAllowed(before))
        {
            Assert.Equal(Kept(before, after, Armour), Armour(after));
        }

        if (before.CombatActive && !retrieve)
        {
            Assert.Equal(Kept(before, after, Packs), Packs(after));
        }
    }

    /// <summary>
    /// Whether <paramref name="was"/> (an item of <paramref name="before"/>) left by a death drop, as <paramref name="now"/>
    /// in <paramref name="after"/> (M1-15b plan call 8): its holder before is absent from <paramref name="after"/>, and it is
    /// now on the ground with the fight id of <paramref name="before"/>'s fight, or 0 out of combat.
    /// </summary>
    public static bool DeathDropped(GameState before, GameState after, ItemInstance was, ItemInstance now) =>
        was.Location.Holder is { } holder
        && after.FindUnit(holder) is null
        && now.Location is GroundSpot spot
        && spot.FightId == (before.CombatActive ? before.FightCount : 0);

    // The entries of view(before) whose items did not leave by a death drop: what view(after) must equal.
    private static (int Id, ItemLocation Where, int Spent)[] Kept(
        GameState before, GameState after, Func<GameState, (int Id, ItemLocation Where, int Spent)[]> view) =>
        [.. view(before).Where(e => !(Inventory.Find(after, e.Id) is { } now && DeathDropped(before, after, Inventory.Find(before, e.Id)!, now)))];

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

    // The armour slots' items, by id: (id, slot, spent).
    private static (int Id, ItemLocation Where, int Spent)[] Armour(GameState s) =>
        [.. s.Items.Where(i => i.Location is ArmourSlot).Select(i => (i.Id, i.Location, i.Spent))];

    // Every pack's items, by id: (id, slot, spent). A change of id, slot or spent doses is a change of contents.
    private static (int Id, ItemLocation Where, int Spent)[] Packs(GameState s) =>
        [.. s.Items.Where(i => i.Location is PackSlot).Select(i => (i.Id, i.Location, i.Spent))];

    private static ItemDefinition Record(RulesContext rules, ItemInstance item) =>
        rules.FindItem(item.Record) ?? throw new InvalidOperationException($"Item {item.Id} has the unknown record \"{item.Record}\".");
}
