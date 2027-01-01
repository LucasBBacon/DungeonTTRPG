using System;
using System.Collections.Immutable;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;

namespace Dungeon.Core.AbilityModel;

/// <summary>
/// The turn allowances (VG 7.9; M1-21d): pools that hold exactly 1 and come back at their owner's turn start
/// (<see cref="ClassModel.PoolKind.TurnAllowance"/>), each spent by a feature or a talent. The spender chooses the
/// moment: Drive Through's goes as the Shove is made (<see cref="FreeShove.Make"/>), Practised Hand's at the take, before the damage
/// (<see cref="PractisedHand.Spend"/>).
/// </summary>
internal static class Allowances
{
    /// <summary>
    /// <paramref name="unit"/> spends its allowance <paramref name="poolId"/>, told by <see cref="TurnAllowanceSpent"/>. On the
    /// strike that opens a fight the spend joins the opener's charge (<see cref="Resolution.ChargeOpener"/>), so the unit's first
    /// turn does not give it back. Throws <see cref="InvalidOperationException"/> when nothing is left: the caller has seen that
    /// there is. Throws as <see cref="Pools.Spend"/> does for an unknown pool or unit.
    /// </summary>
    internal static GameState Spend(
        RulesContext rules, GameState s, UnitId unit, string poolId, ImmutableArray<GameEvent>.Builder events)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(events);
        var (ok, next) = Pools.Spend(rules, s, unit, poolId, 1);
        if (!ok)
        {
            throw new InvalidOperationException($"Unit {unit.Value} has nothing left of the allowance \"{poolId}\".");
        }

        events.Add(new TurnAllowanceSpent(unit, poolId));
        return Resolution.ChargeOpener(rules, next, unit, [new PoolSpend(poolId, 1)]);
    }
}
