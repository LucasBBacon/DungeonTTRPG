namespace Dungeon.Core.Items;

/// <summary>One of a unit's two weapon sets (owner ruling 1 of M1-15a); <see cref="Unit.ActiveSet"/> says which is active.</summary>
public enum WeaponSetId { A, B }

/// <summary>A hand of a weapon set (W 11.1). A two-hander sits at <see cref="Main"/>; its off hand is derived as blocked.</summary>
public enum Hand { Main, Off }

/// <summary>The kind of an <see cref="ItemLocation"/>.</summary>
public enum LocationKind { WeaponSet, Armour, Belt, Pack, PartyKeys, Ground, Claimed, Carried }

/// <summary>
/// Where an item instance is (ITEMS 18.1; M1-15a plan call 2). The kinds are a closed set of sealed records in this
/// file; later steps append kinds. <see cref="Holder"/> is the unit holding the place, null for
/// <see cref="PartyKeys"/> and <see cref="GroundSpot"/>. M1-15b (plan call 1) adds <see cref="GroundSpot"/>,
/// <see cref="ClaimedBy"/> and <see cref="CarriedBy"/>.
/// </summary>
public abstract record ItemLocation
{
    private protected ItemLocation()
    {
    }

    /// <summary>The kind of place this is.</summary>
    public abstract LocationKind Kind { get; }

    /// <summary>The unit whose place this is, or null for a place no unit holds.</summary>
    public abstract UnitId? Holder { get; }

    /// <summary>
    /// Whether <paramref name="a"/> and <paramref name="b"/> name the same unit slot, which no two items may share
    /// (ruling P1): the same kind and unit, and the same set and hand for a weapon set, or the same index for a belt or
    /// pack; armour is one slot per unit. <see cref="PartyKeys"/> collides with nothing.
    /// </summary>
    /// <remarks>
    /// <see cref="GroundSpot"/>, <see cref="ClaimedBy"/> and <see cref="CarriedBy"/> have no slots (M1-15b plan call 1):
    /// any number of items may share a square or a holder, so they fall to the <c>false</c> arm and collide with nothing.
    /// </remarks>
    internal static bool SameSlot(ItemLocation a, ItemLocation b) => (a, b) switch
    {
        (WeaponSetSlot x, WeaponSetSlot y) => x.Unit == y.Unit && x.Set == y.Set && x.Hand == y.Hand,
        (ArmourSlot x, ArmourSlot y) => x.Unit == y.Unit,
        (BeltSlot x, BeltSlot y) => x.Unit == y.Unit && x.Index == y.Index,
        (PackSlot x, PackSlot y) => x.Unit == y.Unit && x.Index == y.Index,
        _ => false,
    };
}

/// <summary>A hand of one of a unit's weapon sets.</summary>
public sealed record WeaponSetSlot(UnitId Unit, WeaponSetId Set, Hand Hand) : ItemLocation
{
    /// <inheritdoc/>
    public override LocationKind Kind => LocationKind.WeaponSet;

    /// <inheritdoc/>
    public override UnitId? Holder => Unit;
}

/// <summary>A unit's armour slot (one per unit).</summary>
public sealed record ArmourSlot(UnitId Unit) : ItemLocation
{
    /// <inheritdoc/>
    public override LocationKind Kind => LocationKind.Armour;

    /// <inheritdoc/>
    public override UnitId? Holder => Unit;
}

/// <summary>A unit's belt slot <see cref="Index"/>, one stack per slot (ITEMS 5.2).</summary>
public sealed record BeltSlot(UnitId Unit, int Index) : ItemLocation
{
    /// <inheritdoc/>
    public override LocationKind Kind => LocationKind.Belt;

    /// <inheritdoc/>
    public override UnitId? Holder => Unit;
}

/// <summary>
/// A unit's pack, at <see cref="Index"/>. The index is an ordering key only (ITEMS 18.1); occupancy is the sum of sizes.
/// </summary>
public sealed record PackSlot(UnitId Unit, int Index) : ItemLocation
{
    /// <inheritdoc/>
    public override LocationKind Kind => LocationKind.Pack;

    /// <inheritdoc/>
    public override UnitId? Holder => Unit;
}

/// <summary>The party's shared key ring: held by no unit, with no slots. Use <see cref="Instance"/>.</summary>
public sealed record PartyKeys : ItemLocation
{
    private PartyKeys()
    {
    }

    /// <summary>The one shared instance.</summary>
    public static PartyKeys Instance { get; } = new();

    /// <inheritdoc/>
    public override LocationKind Kind => LocationKind.PartyKeys;

    /// <inheritdoc/>
    public override UnitId? Holder => null;
}

/// <summary>
/// Items on the ground at <see cref="Square"/>, dropped in fight <see cref="FightId"/> (0 out of combat; M1-15b owner
/// rulings 1 and 8). Held by no unit, with no slots: any number of items may share a square.
/// </summary>
public sealed record GroundSpot(GridPos Square, int FightId) : ItemLocation
{
    /// <inheritdoc/>
    public override LocationKind Kind => LocationKind.Ground;

    /// <inheritdoc/>
    public override UnitId? Holder => null;
}

/// <summary>
/// An item <see cref="Unit"/> picked up in fight <see cref="FightId"/> and holds outside every capacity, unusable until the
/// summary resolves it (ITEMS 5.4, 7.1). No slots: a unit may claim any number of items.
/// </summary>
public sealed record ClaimedBy(UnitId Unit, int FightId) : ItemLocation
{
    /// <inheritdoc/>
    public override LocationKind Kind => LocationKind.Claimed;

    /// <inheritdoc/>
    public override UnitId? Holder => Unit;
}

/// <summary>An item an enemy <see cref="Monster"/> carries (ENM 15.6). No slots: a monster may carry any number of items.</summary>
public sealed record CarriedBy(UnitId Monster) : ItemLocation
{
    /// <inheritdoc/>
    public override LocationKind Kind => LocationKind.Carried;

    /// <inheritdoc/>
    public override UnitId? Holder => Monster;
}
