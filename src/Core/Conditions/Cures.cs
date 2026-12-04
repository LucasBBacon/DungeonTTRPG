using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Dungeon.Core.Effects;

namespace Dungeon.Core.Conditions;

/// <summary>
/// Cures (CO 8; M1-13a plan call 11): a cure id from the cure vocabulary (<see cref="Conditions.CureIds"/>, or
/// <c>damageType:&lt;type&gt;</c>) ends the instances whose record lists it.
/// </summary>
public static class Cures
{
    /// <summary>
    /// Ends every condition instance <paramref name="unit"/> holds whose definition's <c>cures</c> list
    /// <paramref name="cureId"/> (matched ordinally), in seq order, with <see cref="ConditionEndReason.Cured"/>, through
    /// <c>Conditions.End</c>: a cured hard instance grants Steeled. An instance already gone when its turn comes (ended
    /// by an earlier one's cascade) is skipped. None listed: no events, the same state. It does not dispatch.
    /// </summary>
    public static (ImmutableArray<GameEvent> Events, GameState Next) Apply(
        RulesContext rules, GameState s, UnitId unit, string cureId)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(cureId);

        // s.Effects is kept sorted by seq, so this walk is in seq order.
        var due = new List<long>();
        foreach (var e in s.Effects)
        {
            if (Selects(rules, e, unit, cureId))
            {
                due.Add(e.Seq);
            }
        }

        return Conditions.EndEach(rules, s, due, ConditionEndReason.Cured);
    }

    /// <summary>
    /// Whether <paramref name="unit"/> holds a condition instance whose definition's <c>cures</c> list
    /// <paramref name="cureId"/>: what <see cref="Apply"/> would end (M1-14a plan call 4: Rally's
    /// <c>NothingToCure</c>). Pure.
    /// </summary>
    internal static bool Curable(RulesContext rules, GameState s, UnitId unit, string cureId)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(cureId);
        foreach (var e in s.Effects)
        {
            if (Selects(rules, e, unit, cureId))
            {
                return true;
            }
        }

        return false;
    }

    // The one selection shared by Apply and Curable: a condition instance held by `unit` whose record lists `cureId`.
    private static bool Selects(RulesContext rules, EffectInstance e, UnitId unit, string cureId) =>
        e.Holder == unit && e.Condition is not null && Lists(Conditions.Read(rules, e).Definition, cureId);

    private static bool Lists(ConditionDefinition definition, string cureId)
    {
        foreach (string cure in definition.Cures)
        {
            if (string.Equals(cure, cureId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
