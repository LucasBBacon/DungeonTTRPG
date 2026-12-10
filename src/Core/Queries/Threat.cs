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
    /// call 3; W 8): in unit id order, every unit for which <see cref="Threat.Provokes"/> holds (M1-16d-1 lead's call 1),
    /// that is every unit of the other faction with HP above 0 that holds a legal
    /// <see cref="ReactionTrigger.LeaveZone"/> reaction (<see cref="Reactions.Legal"/>: reaction unused, no
    /// <c>noReaction</c>, pool spendable) and whose threatened zone (<see cref="Threat.InZone"/>) holds the mover's square
    /// (per holder, M1-16d-1) but not the square the step reaches. With <paramref name="drag"/> set, the unit the mover drags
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
            if (Threat.Provokes(rules, s, unit, holder, from, to, dragged))
            {
                provokers.Add(holder.Id);
            }
        }

        return provokers.ToImmutable();
    }
}

/// <summary>The threatened zone (W 8; M1-14b plan call 3; M1-16d-1 per-holder reach).</summary>
internal static class Threat
{
    /// <summary>
    /// Whether <paramref name="square"/> is in <paramref name="holder"/>'s threatened zone (W 8; M1-16d-1 lead's call 5): at
    /// Chebyshev distance <c>d</c> of 1 up to <see cref="Items.WeaponsTuning.ReachMax"/> from the holder, seen from the
    /// holder's square (<see cref="Sight.CanSee"/>, symmetric), and struck by the holder's opportunity weapon at
    /// <c>d</c> (<see cref="WeaponAttack.OpportunityWeapon"/>): reach weapons threaten 2, the haft, an improvised blow and
    /// the unarmed strike threaten 1, so an itemless unit still threatens 1 (owner answer 9). With reach 2 a square can be
    /// in range but unseen, past a wall corner (the M1-14b "Reach 2+" carry); at distance 1 a square next to an in-zone
    /// square is always seen, as a sealed diagonal has both orthogonals walled.
    /// </summary>
    internal static bool InZone(RulesContext rules, GameState s, Unit holder, GridPos square)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(holder);
        int distance = GridPos.Distance(holder.Pos, square);
        return distance >= 1
            && distance <= rules.Weapons.ReachMax
            && Sight.CanSee(s.Map, holder.Pos, square)
            && WeaponAttack.OpportunityWeapon(rules, s, holder.Id, distance) is not null;
    }

    /// <summary>
    /// Whether <paramref name="holder"/> would make an opportunity attack on <paramref name="mover"/>'s own step from
    /// <paramref name="from"/> to <paramref name="to"/> (W 8; M1-16d-1 lead's call 1): the one predicate
    /// <see cref="Queries.Provokers"/>, the engine's walk before each provoker (<c>Engine.Provoke</c>) and a resumed move
    /// frame (<c>Engine.ResolveMoveReaction</c>) share. It holds when the holder is of another faction, is not
    /// <paramref name="dragged"/> (owner Q1), has HP above 0, has <paramref name="from"/> and not <paramref name="to"/> in
    /// its zone (<see cref="InZone"/>), the mover is not <see cref="Exempt"/>, and the holder holds a legal
    /// <see cref="ReactionTrigger.LeaveZone"/> reaction (<see cref="HoldsLegalOpportunity"/>). Each caller computes
    /// <paramref name="dragged"/> on the state it passes (<see cref="ForcedMovement.Dragged"/> when the step drags). Reads
    /// no policy and draws nothing.
    /// </summary>
    internal static bool Provokes(RulesContext rules, GameState s, Unit mover, Unit holder, GridPos from, GridPos to, UnitId? dragged)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(mover);
        ArgumentNullException.ThrowIfNull(holder);
        return holder.Faction != mover.Faction
            && holder.Id != dragged
            && holder.Hp > 0
            && InZone(rules, s, holder, from)
            && !InZone(rules, s, holder, to)
            && !Exempt(rules, s, mover)
            && HoldsLegalOpportunity(rules, s, holder);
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
