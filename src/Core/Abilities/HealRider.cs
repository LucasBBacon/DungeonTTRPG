using System;
using System.Collections.Immutable;
using System.Linq;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;

namespace Dungeon.Core.AbilityModel;

using CoreConditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// What a unit's talents add to one of its heals (M1-21b; VG 7.6, Grim Resolve on Patch Up), read from their records:
/// after the heal, one condition of <paramref name="Ends"/> ends, the one the use names or else the first that the unit
/// still holds, and with <paramref name="Stands"/> the unit stands up from Prone. The record
/// compares <see cref="Ends"/> by reference; compare it with <c>SequenceEqual</c>.
/// </summary>
internal sealed record HealRider(ImmutableArray<string> Ends, bool Stands)
{
    /// <summary>Nothing is added.</summary>
    private static readonly HealRider None = new([], false);

    /// <summary>
    /// What <paramref name="unit"/>'s talents add to its use of <paramref name="abilityId"/>: those whose <c>modifies</c>
    /// names a feature its class has given it by its level and whose ability is that one. Throws as
    /// <see cref="Classes.Picks"/> does.
    /// </summary>
    internal static HealRider Of(RulesContext rules, Unit unit, string abilityId)
    {
        var talents = Classes.Picks(rules, unit).Talents;
        if (talents.IsEmpty)
        {
            return None;
        }

        var used = Classes.Of(rules, unit)!.Features
            .Where(f => f.Level <= unit.Stats.Level && string.Equals(f.Ability, abilityId, StringComparison.Ordinal))
            .Select(f => f.Id).ToImmutableArray();
        var on = talents.Where(t => t.Modifies is { } id && used.Contains(id, StringComparer.Ordinal)).ToImmutableArray();
        return new([.. on.SelectMany(t => t.Ends)], on.Any(t => t.EffectKinds.Contains(ClassEffectKinds.StandFree, StringComparer.Ordinal)));
    }

    /// <summary>
    /// Whether it would do anything for <paramref name="unit"/> on <paramref name="s"/>: the unit holds a condition of
    /// <see cref="Ends"/>, or is Prone and <see cref="Stands"/>.
    /// </summary>
    internal bool Acts(GameState s, UnitId unit) =>
        Ends.Any(id => CoreConditions.Held(s, id, unit) is not null) || (Stands && CoreConditions.HoldsProne(s, unit));

    /// <summary>
    /// Whether a use may name <paramref name="cure"/> as the condition to end (<see cref="UseAbilityCommand.Cure"/>): it is one
    /// of <see cref="Ends"/>, and <paramref name="unit"/> holds it on <paramref name="s"/>, the state before the heal.
    /// </summary>
    internal bool Allows(GameState s, UnitId unit, string cure) =>
        Ends.Contains(cure, StringComparer.Ordinal) && CoreConditions.Held(s, cure, unit) is not null;

    /// <summary>
    /// Acts on <paramref name="s"/>, the state the heal left: ends the first condition of <see cref="Ends"/> that
    /// <paramref name="unit"/> holds, or with <paramref name="cure"/> that one alone, so nothing if the heal has ended it
    /// (<see cref="ConditionEndReason.Cured"/>, with all that such an end brings), then, if the
    /// unit is Prone and <see cref="Stands"/>, raises <see cref="UnitStood"/> with <see cref="StandRoute.Free"/>, whose
    /// trigger ends Prone on dispatch. The stand uses no movement and no action, at speed 0 too. Returns the id of the
    /// condition ended, or null, whether the unit stood, and the events in order. It draws nothing.
    /// </summary>
    internal (string? Ended, bool Stood, ImmutableArray<GameEvent> Events, GameState Next) Apply(
        RulesContext rules, GameState s, UnitId unit, string? cure)
    {
        var events = ImmutableArray.CreateBuilder<GameEvent>();
        string? ended = Ends.FirstOrDefault(
            id => (cure is null || string.Equals(id, cure, StringComparison.Ordinal)) && CoreConditions.Held(s, id, unit) is not null);
        if (ended is not null)
        {
            (var more, s) = CoreConditions.End(rules, s, CoreConditions.Held(s, ended, unit)!.Seq, ConditionEndReason.Cured);
            events.AddRange(more);
        }

        bool stood = Stands && CoreConditions.HoldsProne(s, unit);
        if (stood)
        {
            events.Add(new UnitStood(unit, StandRoute.Free));
        }

        return (ended, stood, events.ToImmutable(), s);
    }
}
