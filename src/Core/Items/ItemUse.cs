using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Canonical;

namespace Dungeon.Core.Items;

/// <summary>What using an item does (CN 18.3). Append-only. Written lower-camel in JSON (<c>"healRecovery"</c>).</summary>
public enum ItemEffectKind
{
    /// <summary>Heals a share of the target's Recovery (CN 7.2).</summary>
    HealRecovery,
}

/// <summary>How an item is used (CN 18.4). Append-only: M2 adds the other modes. Written lower-camel in JSON (<c>"self"</c>).</summary>
public enum ItemUseMode
{
    /// <summary>The user uses it on itself.</summary>
    Self,
}

/// <summary>
/// The effect of an item's use: its kind and <see cref="PermilleKey"/>, the tuning key of the share it applies, in
/// thousandths. The key is one of <see cref="InventoryTuning.ConsumableKeys"/> (<see cref="ItemRules"/> rule 12) and is
/// read with <see cref="InventoryTuning.Consumable"/> at use, so nothing depends on the order the files load in.
/// </summary>
public sealed record ItemUseEffect(ItemEffectKind Kind, string PermilleKey) : ICanonical
{
    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(2);
        w.Enum(0, Kind);
        w.String(1, PermilleKey);
        w.EndRecord();
    }
}

/// <summary>
/// One way to use an item: its mode and what it costs. The JSON's <c>side</c> and <c>area</c> are checked by
/// <see cref="ItemsKind"/> and not stored, as M1 allows one value of each.
/// </summary>
public sealed record ItemUseTarget(ItemUseMode Mode, CostKind Cost) : ICanonical
{
    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(2);
        w.Enum(0, Mode);
        w.Enum(1, Cost);
        w.EndRecord();
    }
}

/// <summary>
/// An item's <c>use</c> block (CN 18.3): the effect and the ways to use it, exactly one in M1. Two values compare
/// <see cref="Targets"/> by reference, not by content, so they are never compared whole: compare <see cref="Effect"/> and
/// the elements of <see cref="Targets"/>.
/// </summary>
public sealed record ItemUse(ItemUseEffect Effect, ImmutableArray<ItemUseTarget> Targets) : ICanonical
{
    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(2);
        w.Record(0, Effect);
        w.List(1, Targets, (iw, t) => iw.Record(0, t));
        w.EndRecord();
    }
}
