using System;
using System.Collections.Immutable;
using Dungeon.Core.Effects;

namespace Dungeon.Core.Items;

/// <summary>
/// The party's supply (M1-18b; ITEMS 5.1): a counter a short rest spends. It changes only through
/// <see cref="SupplyChanged"/>, folded by <see cref="InventoryFold"/>.
/// </summary>
public static class Supply
{
    /// <summary>
    /// Adds up to <paramref name="amount"/> supply from <paramref name="source"/>, stopping at
    /// <see cref="InventoryTuning.SupplyCap"/>. <c>Excess</c> is the part not banked. A gain that banks nothing raises no
    /// event, and a supply already above the cap stays as it is. Throws <see cref="ArgumentOutOfRangeException"/> if
    /// <paramref name="amount"/> is negative.
    /// </summary>
    public static (GameState Next, ImmutableArray<GameEvent> Events, int Excess) Gain(
        RulesContext rules, GameState s, int amount, SupplySource source)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        int banked = Math.Min(amount, Math.Max(0, checked(rules.Inventory.SupplyCap - s.Supply)));
        int excess = checked(amount - banked);
        if (banked == 0)
        {
            return (s, [], excess);
        }

        var gained = new SupplyChanged(banked, source);
        return (InventoryFold.Apply(s, gained), [gained], excess);
    }
}
