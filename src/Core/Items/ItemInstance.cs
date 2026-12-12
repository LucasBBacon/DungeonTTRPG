using System;
using System.Collections.Immutable;
using System.Linq;
using Dungeon.Core.Combat;

namespace Dungeon.Core.Items;

/// <summary>The channel an item instance came through (ITEMS 18.1).</summary>
public enum ItemChannel { Container, Carried, Boss, Camp, CampReward, Vendor, Kit, Boon }

/// <summary>Where and on which floor an item instance came into the run.</summary>
public readonly record struct ItemOrigin(ItemChannel Channel, int Floor);

/// <summary>
/// One item in the run (ITEMS 12.8, 18.1; M1-15a plan call 2). <see cref="Id"/> is the run-state counter's value at its
/// creation, never an RNG draw; <see cref="Record"/> its item record's content id. A stack is one instance:
/// <see cref="StackMax"/> is the stack size in force at its creation, <see cref="Spent"/> the stack pool's spent count,
/// and <see cref="Count"/> what is left. <see cref="Spent"/> is the stack pool; <see cref="Pools"/> holds the property
/// pools, keyed by property id (M1-16e-3). <see cref="EverHeld"/> is whether the party has ever held it (ITEMS 18.1).
/// </summary>
public sealed record ItemInstance(
    int Id,
    string Record,
    ItemLocation Location,
    int StackMax,
    int Spent,
    bool EverHeld,
    ItemOrigin Origin,
    ImmutableArray<PoolSpend> Pools = default)
{
    private readonly ImmutableArray<PoolSpend> _pools = Pools.IsDefault ? [] : Pools;

    /// <summary>
    /// The property pools' spent counts (M1-16e-3 lead's calls 1 and 2), keyed by property id, as <see cref="Unit.Spent"/>
    /// is: sorted by pool id in ordinal order, each count at least 1, a zero dropped; empty for none, never an
    /// uninitialised array.
    /// </summary>
    public ImmutableArray<PoolSpend> Pools
    {
        get => _pools;
        init => _pools = value.IsDefault ? [] : value;
    }

    /// <summary>The doses or charges left: <see cref="StackMax"/> − <see cref="Spent"/>.</summary>
    public int Count => checked(StackMax - Spent);

    /// <summary>Field-by-field equality, <see cref="Pools"/> by sequence (M1-16e-3 lead's call 25).</summary>
    public bool Equals(ItemInstance? other)
    {
        if (other is null)
        {
            return false;
        }

        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return Id == other.Id
            && string.Equals(Record, other.Record, StringComparison.Ordinal)
            && Location == other.Location
            && StackMax == other.StackMax
            && Spent == other.Spent
            && EverHeld == other.EverHeld
            && Origin == other.Origin
            && Pools.SequenceEqual(other.Pools);
    }

    /// <summary>The id: equal instances have equal ids (M1-16e-3 lead's call 25; DUN004 bans <c>HashCode</c> in Core).</summary>
    public override int GetHashCode() => Id;
}
