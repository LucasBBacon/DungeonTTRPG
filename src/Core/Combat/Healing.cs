using System;
using System.Collections.Immutable;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;

namespace Dungeon.Core.Combat;

/// <summary>
/// What <see cref="Healing.Gain"/> did: the heal's outcome and the events it emitted, in order
/// (<see cref="HealApplied"/>, then the <c>heal</c> cure's ends). The record compares <see cref="Events"/> by reference;
/// compare it with <c>SequenceEqual</c>.
/// </summary>
public sealed record HealResult(HealOutcome Outcome, ImmutableArray<GameEvent> Events);

/// <summary>
/// HP gain with its consequences (M1-13a plan call 11), mirroring <see cref="Harm"/>: every heal goes through
/// <see cref="Gain"/>, so that it is reported and the <c>heal</c> cures (Bleeding's in-fight end, CO 18) follow. A
/// level-up's HP gets the same cure without <see cref="Gain"/>, because it is not a heal (DH 7.4; M1-21).
/// <see cref="HitPoints.Heal"/> stays a library call with none.
/// </summary>
public static class Healing
{
    /// <summary>The cure id every HP gain applies (CO 8).</summary>
    public const string HealCure = "heal";

    /// <summary>
    /// Heals <paramref name="unit"/> by <paramref name="amount"/> (<see cref="HitPoints.Heal"/>) and emits
    /// <see cref="HealApplied"/> with <paramref name="source"/>, also for a heal that gains nothing; when it gained HP
    /// (<see cref="HealOutcome.Healed"/> &gt; 0; an overheal gains nothing), then ends its <c>heal</c>-cured instances
    /// (<see cref="Cures.Apply"/>). Throws <see cref="InvalidOperationException"/> on an ended run,
    /// <see cref="ArgumentException"/> for an unknown unit and <see cref="ArgumentOutOfRangeException"/> for a negative
    /// amount.
    /// </summary>
    public static (HealResult Result, GameState Next) Gain(
        RulesContext rules, GameState s, UnitId unit, long amount, HealSource source)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        if (s.Ended is not null)
        {
            throw new InvalidOperationException("Cannot heal: the run has ended.");
        }

        var (outcome, next) = HitPoints.Heal(rules, s, unit, amount);
        GameEvent applied = new HealApplied(
            unit, source, outcome.Amount, outcome.Healed, outcome.Overheal, outcome.HpAfter);
        if (outcome.Healed <= 0)
        {
            return (new HealResult(outcome, [applied]), next);
        }

        var (events, cured) = Cures.Apply(rules, next, unit, HealCure);
        return (new HealResult(outcome, [applied, .. events]), cured);
    }
}
