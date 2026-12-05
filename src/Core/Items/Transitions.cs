namespace Dungeon.Core.Items;

/// <summary>The item events the transition table governs.</summary>
internal enum TransitionEvent { Moved, Merged }

/// <summary>
/// The item transition table (ITEMS 18.1; M1-15a plan call 4): which events may take an item from one kind of place to
/// another. 15a's rows (ITEMS 18.1 row 19, plus the merge row): out of combat, <see cref="TransitionEvent.Moved"/> between
/// any two of <see cref="LocationKind.WeaponSet"/>, <see cref="LocationKind.Belt"/> and <see cref="LocationKind.Pack"/>;
/// out of combat, <see cref="TransitionEvent.Merged"/> between any two of <see cref="LocationKind.Belt"/> and
/// <see cref="LocationKind.Pack"/>. Nothing in combat; nothing touches <see cref="LocationKind.Armour"/> (armour moves are
/// <c>ItemEquipped</c>, M1-18) or <see cref="LocationKind.PartyKeys"/>. 15b adds its rows here.
/// </summary>
internal static class Transitions
{
    /// <summary>True if <paramref name="e"/> may take an item from a <paramref name="from"/> place to a <paramref name="to"/> place.</summary>
    internal static bool Allows(LocationKind from, LocationKind to, bool inCombat, TransitionEvent e) =>
        !inCombat && e switch
        {
            TransitionEvent.Moved => Rearrangeable(from) && Rearrangeable(to),
            TransitionEvent.Merged => Stackable(from) && Stackable(to),
            _ => false,
        };

    private static bool Rearrangeable(LocationKind kind) =>
        kind is LocationKind.WeaponSet or LocationKind.Belt or LocationKind.Pack;

    private static bool Stackable(LocationKind kind) => kind is LocationKind.Belt or LocationKind.Pack;
}
