using System;
using System.Collections.Immutable;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;

namespace Dungeon.Core.AbilityModel;

/// <summary>
/// Momentum (M1-20f; VG 6.7): what sets it, what it takes free, and what ends the one a unit holds
/// (<see cref="Unit.Momentum"/>) before it is cashed in. Each end that is neither a cash-in nor a replacement raises
/// <see cref="MomentumEnded"/> once. A holder that dies leaves the state with its Momentum and raises none. The fight's end is
/// <see cref="Combat.CombatEnd"/>'s.
/// </summary>
internal static class MomentumRules
{
    /// <summary>
    /// Whether <paramref name="user"/>'s Momentum may take <paramref name="charge"/> free on its hit on <paramref name="target"/>
    /// (VG 6.7, "Cash in"): it holds one against that very unit, its class has the feature
    /// (<see cref="ClassEffectKinds.MomentumFree"/>), and the charge is Press, or Empower on a weapon whose line is
    /// <see cref="EmpowerLine.Payable"/>. The caller has seen that it is the user's own turn and that the charge is not void.
    /// Pure.
    /// </summary>
    internal static bool Frees(RulesContext rules, GameState s, UnitId user, UnitId target, AttackPlan plan, AbilityDefinition charge)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(charge);
        return s.FindUnit(user) is { Momentum: { } momentum } unit && momentum.Target == target
            && rules.IsMomentumOption(charge.Id) && rules.HasFeatureKind(unit, ClassEffectKinds.MomentumFree)
            && (!rules.IsEmpower(charge.Id) || (plan.Verb is { } verb && rules.FindEmpowerLine(verb.Id) is { Payable: true }));
    }

    /// <summary>
    /// <paramref name="user"/> cashes its Momentum in for <paramref name="charge"/>, which <see cref="Frees"/> has allowed:
    /// nothing is paid, the Momentum is gone before the hit lands, and <see cref="MomentumCashedIn"/> says so.
    /// </summary>
    internal static GameState CashIn(GameState s, UnitId user, AbilityDefinition charge, ImmutableArray<GameEvent>.Builder events)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(charge);
        ArgumentNullException.ThrowIfNull(events);
        events.Add(new MomentumCashedIn(user, s.FindUnit(user)!.Momentum!.Target, charge.Id));
        return With(s, user, null);
    }

    /// <summary>
    /// <paramref name="user"/>'s hit on <paramref name="target"/> with <paramref name="charge"/>, which <paramref name="payer"/>
    /// took (both null without one; M1-21e), has resolved: when it was <see cref="ChargePayer.Paid"/>, on the user's own turn
    /// (the opener's strike is part of its own), Press or Empower (<see cref="RulesContext.IsMomentumOption"/>) gives a user
    /// whose class has the feature (<see cref="ClassEffectKinds.MomentumLoad"/>) Momentum against the target, with
    /// <see cref="Momentum.Fresh"/> turn ends left and <see cref="MomentumGained"/>. It replaces the one the user held.
    /// Nothing when no charge was taken or its own cost did not pay for it, no fight runs, the run has ended, or either unit
    /// is gone: a target that fell leaves nothing to hold Momentum against, and the one the user held on another unit stays.
    /// That a reaction attack is never made on the reactor's own turn is trusted, not checked: M2-04's Retort Strike re-reads
    /// this.
    /// </summary>
    internal static GameState Set(
        RulesContext rules, GameState s, UnitId user, UnitId target, AbilityDefinition? charge, ChargePayer? payer,
        ImmutableArray<GameEvent>.Builder events)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(events);
        if (charge is null || payer != ChargePayer.Paid || s.Ended is not null || s.Combat is null || s.FindUnit(target) is null
            || s.FindUnit(user) is not { } unit || !Turns.OwnTurn(s, user) || !rules.IsMomentumOption(charge.Id)
            || !rules.HasFeatureKind(unit, ClassEffectKinds.MomentumLoad))
        {
            return s;
        }

        events.Add(new MomentumGained(user, target));
        return With(s, user, new Momentum(target, Momentum.Fresh));
    }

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
