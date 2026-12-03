using System;
using System.Collections.Immutable;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;

namespace Dungeon.Core.Combat;

/// <summary>
/// What <see cref="Healing.Gain"/> did: the heal's outcome and the events it emitted, in order (the <c>heal</c> cure's
/// ends). The record compares <see cref="Events"/> by reference; compare it with <c>SequenceEqual</c>.
/// </summary>
public sealed record HealResult(HealOutcome Outcome, ImmutableArray<GameEvent> Events);

/// <summary>
/// HP gain with its consequences (M1-13a plan call 11), mirroring <see cref="Harm"/>: every HP gain goes through here so
/// the <c>heal</c> cures (Bleeding's in-fight end, CO 18) follow. <see cref="HitPoints.Heal"/> stays a library call
/// with none.
/// </summary>
public static class Healing
{
    /// <summary>The cure id every HP gain applies (CO 8).</summary>
    public const string HealCure = "heal";

    /// <summary>
    /// Heals <paramref name="unit"/> by <paramref name="amount"/> (<see cref="HitPoints.Heal"/>); when it gained HP
    /// (<see cref="HealOutcome.Healed"/> &gt; 0; an overheal gains nothing), ends its <c>heal</c>-cured instances
    /// (<see cref="Cures.Apply"/>). It raises no event of its own. Throws <see cref="ArgumentException"/> for an unknown
    /// unit and <see cref="ArgumentOutOfRangeException"/> for a negative amount.
    /// </summary>
    public static (HealResult Result, GameState Next) Gain(RulesContext rules, GameState s, UnitId unit, long amount)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        var (outcome, next) = HitPoints.Heal(rules, s, unit, amount);
        if (outcome.Healed <= 0)
        {
            return (new HealResult(outcome, ImmutableArray<GameEvent>.Empty), next);
        }

        var (events, cured) = Cures.Apply(rules, next, unit, HealCure);
        return (new HealResult(outcome, events), cured);
    }
}
