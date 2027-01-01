using System;
using System.Collections.Immutable;
using System.Linq;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;

namespace Dungeon.Core.AbilityModel;

/// <summary>
/// Practised Hand (M1-21e; VG 8.1): once per round, a hit takes Empower with the feature's turn allowance in place of a
/// Technique. The feature is found by its kind (<see cref="ClassEffectKinds.EmpowerFree"/>), and what it spends is the pool
/// its record names.
/// </summary>
internal static class PractisedHand
{
    /// <summary>
    /// Whether <paramref name="user"/> holds the feature and has its use left. False for a unit that is not in the state. Throws
    /// as <see cref="RulesContext.FeaturesOf"/> does.
    /// </summary>
    internal static bool Ready(RulesContext rules, GameState s, UnitId user)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        return s.FindUnit(user) is { } unit && PoolOf(rules, unit) is { } pool
            && Pools.CheckSpend(rules, s, user, pool, 1) == CommandError.None;
    }

    /// <summary>
    /// Whether <paramref name="user"/> may take <paramref name="charge"/> with it on the hit that <paramref name="plan"/> makes:
    /// the charge is Empower (<see cref="RulesContext.IsEmpower"/>), the line of the plan's verb is
    /// <see cref="EmpowerLine.Payable"/>, and the feature is <see cref="Ready"/>. Whether the line would act is the caller's to
    /// ask (<see cref="WeaponAttack.ChargeVoid"/>). Pure.
    /// </summary>
    internal static bool Pays(RulesContext rules, GameState s, UnitId user, AttackPlan plan, AbilityDefinition charge)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(charge);
        return rules.IsEmpower(charge.Id) && plan.Verb is { } verb && rules.FindEmpowerLine(verb.Id) is { Payable: true }
            && Ready(rules, s, user);
    }

    /// <summary>
    /// <paramref name="user"/> spends the feature's allowance (<see cref="Allowances.Spend"/>), told by
    /// <see cref="TurnAllowanceSpent"/>. The caller has seen that it is <see cref="Ready"/>; throws
    /// <see cref="InvalidOperationException"/> when it is not.
    /// </summary>
    internal static GameState Spend(RulesContext rules, GameState s, UnitId user, ImmutableArray<GameEvent>.Builder events)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        string pool = (s.FindUnit(user) is { } unit ? PoolOf(rules, unit) : null)
            ?? throw new InvalidOperationException($"Unit {user.Value} has no Practised Hand to spend.");
        return Allowances.Spend(rules, s, user, pool, events);
    }

    // The pool of the unit's first feature with the kind, or null without one. A talent with the kind gives nothing.
    private static string? PoolOf(RulesContext rules, Unit unit) =>
        rules.FeaturesOf(unit).FirstOrDefault(f => f.EffectKinds.Contains(ClassEffectKinds.EmpowerFree, StringComparer.Ordinal))?.Pool;
}
