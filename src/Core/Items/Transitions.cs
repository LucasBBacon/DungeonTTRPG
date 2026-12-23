using System.Collections.Immutable;

namespace Dungeon.Core.Items;

/// <summary>The item events the transition table governs.</summary>
internal enum TransitionEvent { Moved, Merged, Dropped, Claimed, Equipped }

/// <summary>The item events that happen at one place and take the item to no other (M1-18a).</summary>
internal enum PlaceEvent { Used, Destroyed }

/// <summary>
/// The item transition table (ITEMS 18.1; M1-15a plan call 4, restructured as rows by M1-15b plan call 2): which events
/// may take an item from one kind of place to another, in which phase. Every combination no row names is forbidden;
/// <see cref="LocationKind.PartyKeys"/> is in no row, and armour enters and leaves its slot only with
/// <see cref="ItemEquipped"/>, out of combat (M1-18c), or leaves it by a death drop. The table knows the phase, not the
/// rest: that an armour change needs a completed rest is the party view's rule. In combat a weapon-set item moves to
/// another weapon-set place only by the hand swap (<see cref="SwapHandsCommand"/>; M1-16c-2 lead's call 11).
/// </summary>
internal static class Transitions
{
    /// <summary>The phase a row holds in.</summary>
    private enum Phase { OutOfCombat, InCombat, Any }

    /// <summary>One row: <see cref="Event"/> may take an item from any of <see cref="From"/> to any of <see cref="To"/>.</summary>
    private sealed record Row(ImmutableArray<LocationKind> From, ImmutableArray<LocationKind> To, Phase Phase, TransitionEvent Event);

    private static readonly ImmutableArray<Row> Table =
    [
        // 15a, ITEMS 18.1 row 19: rearranging the party view.
        new([LocationKind.WeaponSet, LocationKind.Belt, LocationKind.Pack], [LocationKind.WeaponSet, LocationKind.Belt, LocationKind.Pack], Phase.OutOfCombat, TransitionEvent.Moved),
        new([LocationKind.Belt, LocationKind.Pack], [LocationKind.Belt, LocationKind.Pack], Phase.OutOfCombat, TransitionEvent.Merged),

        // M1-18c, ITEMS 18.1: armour on, from a pack or another unit, and off, to a pack.
        new([LocationKind.Pack, LocationKind.Armour], [LocationKind.Armour], Phase.OutOfCombat, TransitionEvent.Equipped),
        new([LocationKind.Armour], [LocationKind.Pack], Phase.OutOfCombat, TransitionEvent.Equipped),

        // Retrieve (ITEMS 7.1, ITEMS:1914), and its belt top-up (owner ruling 5).
        new([LocationKind.Pack], [LocationKind.Belt, LocationKind.WeaponSet], Phase.InCombat, TransitionEvent.Moved),
        new([LocationKind.Pack], [LocationKind.Belt], Phase.InCombat, TransitionEvent.Merged),

        // Pick up or seize (ITEMS 7.1, ITEMS:1910), its belt top-up (owner ruling 5), and the claimed remainder.
        new([LocationKind.Ground], [LocationKind.Belt, LocationKind.WeaponSet], Phase.InCombat, TransitionEvent.Moved),
        new([LocationKind.Ground], [LocationKind.Belt], Phase.InCombat, TransitionEvent.Merged),
        new([LocationKind.Ground], [LocationKind.Claimed], Phase.InCombat, TransitionEvent.Claimed),

        // The hand swap (W 11.3, ITEMS 18.1): the active set's main-hand and off-hand items exchange places in combat.
        new([LocationKind.WeaponSet], [LocationKind.WeaponSet], Phase.InCombat, TransitionEvent.Moved),

        // The death drop (ITEMS:1901; owner ruling 3): everything a dying holder holds falls to the ground.
        new(
            [LocationKind.Carried, LocationKind.WeaponSet, LocationKind.Armour, LocationKind.Belt, LocationKind.Pack, LocationKind.Claimed],
            [LocationKind.Ground],
            Phase.Any,
            TransitionEvent.Dropped),
    ];

    /// <summary>
    /// The from-only rows (M1-18a lead's call 7): "deleted" is not a location, so a use and a destruction name only the
    /// place they happen at. Each holds in any phase.
    /// </summary>
    private static readonly ImmutableArray<(LocationKind From, PlaceEvent Event)> PlaceTable =
    [
        // Using up a stack (ITEMS 18.1): a dose is used at the belt, and the empty stack is destroyed there.
        (LocationKind.Belt, PlaceEvent.Used),
        (LocationKind.Belt, PlaceEvent.Destroyed),
    ];

    /// <summary>True if <paramref name="e"/> may take an item from a <paramref name="from"/> place to a <paramref name="to"/> place.</summary>
    internal static bool Allows(LocationKind from, LocationKind to, bool inCombat, TransitionEvent e)
    {
        foreach (var row in Table)
        {
            if (row.Event == e && InPhase(row.Phase, inCombat) && row.From.Contains(from) && row.To.Contains(to))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True if <paramref name="e"/> may happen to an item at a <paramref name="from"/> place, in any phase.</summary>
    internal static bool AllowsAt(LocationKind from, PlaceEvent e)
    {
        foreach (var row in PlaceTable)
        {
            if (row.Event == e && row.From == from)
            {
                return true;
            }
        }

        return false;
    }

    private static bool InPhase(Phase phase, bool inCombat) => phase switch
    {
        Phase.OutOfCombat => !inCombat,
        Phase.InCombat => inCombat,
        _ => true,
    };
}
