using System;
using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;

namespace Dungeon.Core;

using CoreConditions = Dungeon.Core.Conditions.Conditions;

/// <summary>Read-only questions about a game state. Queries never change the state.</summary>
public static partial class Queries
{
    /// <summary>
    /// Who would make an opportunity attack on <paramref name="mover"/>'s own step <paramref name="dir"/> (M1-14b plan
    /// call 3; W 8): in unit id order, every unit of the other faction with HP above 0 that holds a legal
    /// <see cref="ReactionTrigger.LeaveZone"/> reaction (<see cref="Reactions.Legal"/>: reaction unused, no
    /// <c>noReaction</c>, pool spendable) and whose threatened zone (<see cref="Threat.InZone"/>) holds the mover's square
    /// but not the square the step reaches. With <paramref name="drag"/> set, the unit the mover drags
    /// (<see cref="ForcedMovement.Dragged"/>) is left out (owner Q1). Empty when the mover is exempt: it holds Hidden, its
    /// budget is <see cref="TurnBudget.Disengaged"/>, or <see cref="CoreConditions.FearExempt"/> holds (O4); and when the
    /// mover is not in the state.
    /// <para>
    /// The query does not check that the step is legal, reads no reaction policy, draws nothing and ignores party
    /// knowledge: it is the rules-true provoker set. A player-facing preview must filter it (DH 17.6).
    /// </para>
    /// </summary>
    public static ImmutableArray<UnitId> Provokers(RulesContext rules, GameState s, UnitId mover, Direction dir, bool drag)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        if (s.FindUnit(mover) is not { } unit || Threat.Exempt(rules, s, unit))
        {
            return ImmutableArray<UnitId>.Empty;
        }

        var from = unit.Pos;
        var to = from.Step(dir);
        UnitId? dragged = drag ? ForcedMovement.Dragged(s, mover)?.Id : null;
        var provokers = ImmutableArray.CreateBuilder<UnitId>();
        foreach (var holder in s.Units)
        {
            if (holder.Faction == unit.Faction || holder.Hp <= 0 || holder.Id == dragged)
            {
                continue;
            }

            if (Threat.InZone(s, holder, from) && !Threat.InZone(s, holder, to) && Threat.HoldsLegalOpportunity(rules, s, holder))
            {
                provokers.Add(holder.Id);
            }
        }

        return provokers.ToImmutable();
    }
}

/// <summary>The threatened zone (W 8; M1-14b plan call 3).</summary>
internal static class Threat
{
    /// <summary>The largest reach: 1 until M1-16d's weapons.</summary>
    internal const int Reach = 1;

    /// <summary>
    /// Whether <paramref name="square"/> is in <paramref name="holder"/>'s threatened zone (W 8): at Chebyshev distance 1
    /// up to <see cref="Reach"/> from the holder, and seen from the holder's square (<see cref="Sight.CanSee"/>,
    /// symmetric). At reach 1 a distance-1 square next to an in-zone square is always seen, as a sealed diagonal has
    /// both orthogonals walled; the sight term is kept to follow W 8.
    /// </summary>
    internal static bool InZone(GameState s, Unit holder, GridPos square)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(holder);
        int distance = GridPos.Distance(holder.Pos, square);
        return distance >= 1 && distance <= Reach && Sight.CanSee(s.Map, holder.Pos, square);
    }

    /// <summary>
    /// Whether <paramref name="mover"/>'s own steps provoke no opportunity attack from anyone: it holds Hidden (M1-13a
    /// ruling 4), its budget is <see cref="TurnBudget.Disengaged"/>, or <see cref="CoreConditions.FearExempt"/> holds (O4).
    /// </summary>
    internal static bool Exempt(RulesContext rules, GameState s, Unit mover) =>
        CoreConditions.HoldsHidden(s, mover.Id) || mover.Budget.Disengaged || CoreConditions.FearExempt(rules, s, mover.Id);

    /// <summary>
    /// Whether <paramref name="holder"/> holds a <see cref="ReactionTrigger.LeaveZone"/> reaction it may take now
    /// (<see cref="Reactions.Legal"/>), walking <see cref="Unit.Abilities"/> in their ordinal order. Reads no policy.
    /// </summary>
    internal static bool HoldsLegalOpportunity(RulesContext rules, GameState s, Unit holder)
    {
        foreach (var id in holder.Abilities)
        {
            if (rules.FindAbility(id) is { Reaction.Trigger: ReactionTrigger.LeaveZone } ability && Reactions.Legal(rules, s, holder, ability))
            {
                return true;
            }
        }

        return false;
    }
}
