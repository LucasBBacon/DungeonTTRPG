using System;
using System.Collections.Immutable;

namespace Dungeon.Core.AbilityModel;

/// <summary>
/// Momentum (M1-20f; VG 6.7): what ends the one a unit holds (<see cref="Unit.Momentum"/>) before it is cashed in. Each end
/// that is neither a cash-in nor a replacement raises <see cref="MomentumEnded"/> once. A holder that dies leaves the state with
/// its Momentum and raises none. The fight's end is <see cref="Combat.CombatEnd"/>'s.
/// </summary>
internal static class MomentumRules
{
    /// <summary>
    /// <paramref name="unit"/>'s own turn has ended: its Momentum has one turn end fewer left, and with none it expires (VG 6.7:
    /// "before the end of your next turn"). No other unit's changes.
    /// </summary>
    internal static GameState TurnEnded(GameState s, UnitId unit, ImmutableArray<GameEvent>.Builder events)
    {
        ArgumentNullException.ThrowIfNull(s);
        if (s.FindUnit(unit)?.Momentum is not { } momentum)
        {
            return s;
        }

        return momentum.TurnEndsLeft > 1
            ? With(s, unit, momentum with { TurnEndsLeft = momentum.TurnEndsLeft - 1 })
            : Ended(s, unit, MomentumEndReason.Expired, events);
    }

    /// <summary>
    /// <paramref name="gone"/> has left the state: every Momentum against it ends, in unit order, so that none points at nothing
    /// (VG 6.7, "The target leaves").
    /// </summary>
    internal static GameState TargetGone(GameState s, UnitId gone, ImmutableArray<GameEvent>.Builder events)
    {
        ArgumentNullException.ThrowIfNull(s);
        foreach (var unit in s.Units)
        {
            if (unit.Momentum?.Target == gone)
            {
                s = Ended(s, unit.Id, MomentumEndReason.TargetGone, events);
            }
        }

        return s;
    }

    /// <summary>Ends the Momentum <paramref name="holder"/> holds, if any, for <paramref name="reason"/>.</summary>
    internal static GameState Ended(GameState s, UnitId holder, MomentumEndReason reason, ImmutableArray<GameEvent>.Builder events)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(events);
        if (s.FindUnit(holder)?.Momentum is not { } momentum)
        {
            return s;
        }

        events.Add(new MomentumEnded(holder, momentum.Target, reason));
        return With(s, holder, null);
    }

    private static GameState With(GameState s, UnitId holder, Momentum? momentum)
    {
        var unit = s.FindUnit(holder)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(unit), unit with { Momentum = momentum }) };
    }
}
