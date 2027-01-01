using System;
using System.Collections.Immutable;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;

namespace Dungeon.Core.Combat;

using CoreConditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// Lunging (M1-16e-4 lead's calls 15 to 20; owner answers 22 and 31; W 18.2): a free command that spends one use of the
/// held Lunging item's pool and grants the turn holder <see cref="CombatState.Lunging"/>, a turn-scoped free move of
/// <see cref="PropertyRules.LungingSquares"/> squares naming a target. The grant is reset at the holder's next turn start
/// (<see cref="Turns.StartTurn(RulesContext, GameState)"/>). Nothing here takes a tick or draws.
/// </summary>
internal static class Lunging
{
    /// <summary>
    /// Why <paramref name="command"/> is refused on <paramref name="s"/>, or <see cref="CommandError.None"/> (lead's call 19),
    /// the first that applies, in this order:
    /// <list type="number">
    /// <item><see cref="CommandError.UnknownUnit"/>: no such user;</item>
    /// <item><see cref="CommandError.InvalidTarget"/>: the user is not of the party;</item>
    /// <item><see cref="CommandError.NotInCombat"/>;</item>
    /// <item><see cref="CommandError.NotYourTurn"/>: the user does not hold the turn (before round 1 and a vacated turn
    /// included);</item>
    /// <item><see cref="CommandError.LungingActive"/>: a grant is already live, checked before the pool as more
    /// informative;</item>
    /// <item><see cref="CommandError.NoUsesLeft"/>: no item in the active set's hands has a Lunging use left
    /// (<see cref="ItemPools.HeldPayer"/>);</item>
    /// <item><see cref="CommandError.MovementDenied"/>: a held <c>noOwnMovement</c> flag;</item>
    /// <item><see cref="CommandError.NoMovementLeft"/>: speed 0 (movement already used does not refuse: the grant is free
    /// movement);</item>
    /// <item>the target: <see cref="CommandError.UnknownUnit"/>; <see cref="CommandError.InvalidTarget"/> for the user
    /// itself, a unit of its faction or one at 0 HP; <see cref="CommandError.TargetHidden"/>.</item>
    /// </list>
    /// There is no range or sight check. Pure; draws nothing.
    /// </summary>
    internal static CommandError Check(RulesContext rules, GameState s, LungingCommand command)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(command);

        if (s.FindUnit(command.Unit) is not { } unit)
        {
            return CommandError.UnknownUnit;
        }

        if (unit.Faction != Faction.Party)
        {
            return CommandError.InvalidTarget;
        }

        if (s.Combat is not { } combat)
        {
            return CommandError.NotInCombat;
        }

        if (!combat.HoldsTurn(unit.Id))
        {
            return CommandError.NotYourTurn;
        }

        if (combat.Lunging is not null)
        {
            return CommandError.LungingActive;
        }

        if (ItemPools.HeldPayer(rules, s, unit.Id, unit.ActiveSet, PropertyRules.LungingId) is null)
        {
            return CommandError.NoUsesLeft;
        }

        if (CoreConditions.HasFlag(rules, s, unit.Id, CoreConditions.NoOwnMovementFlag))
        {
            return CommandError.MovementDenied;
        }

        if (Effects.Effects.Number(rules, s, unit.Id, "speed") == 0)
        {
            return CommandError.NoMovementLeft;
        }

        if (s.FindUnit(command.Target) is not { } target)
        {
            return CommandError.UnknownUnit;
        }

        if (target.Id == unit.Id || target.Faction == unit.Faction || target.Hp <= 0)
        {
            return CommandError.InvalidTarget;
        }

        return CoreConditions.HoldsHidden(s, target.Id) ? CommandError.TargetHidden : CommandError.None;
    }

    /// <summary>
    /// <paramref name="command"/> on <paramref name="s"/> (lead's call 20). A refusal (<see cref="Check"/>) returns
    /// <paramref name="s"/> itself with no events. Otherwise it emits <see cref="ItemChargeSpent"/> of the payer's
    /// <c>prop.lunging</c> pool, then <see cref="LungingGranted"/>, and folds them: the spend through
    /// <see cref="InventoryFold"/>, the grant here (<see cref="CombatState.Lunging"/> becomes the target with 0 squares
    /// used). The budget is untouched: no action, bonus action, free interaction or movement. An unused grant stays paid.
    /// </summary>
    internal static StepResult Apply(GameState s, LungingCommand command, RulesContext rules)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(rules);

        var error = Check(rules, s, command);
        if (error != CommandError.None)
        {
            return new StepResult(s, ImmutableArray<GameEvent>.Empty, error);
        }

        var unit = s.FindUnit(command.Unit)!;
        var payer = ItemPools.HeldPayer(rules, s, unit.Id, unit.ActiveSet, PropertyRules.LungingId)!.Value;
        ImmutableArray<GameEvent> events =
            [new ItemChargeSpent(unit.Id, payer, PropertyRules.LungingId), new LungingGranted(unit.Id, command.Target, payer)];
        var next = InventoryFold.ApplyAll(s, events);
        foreach (var e in events)
        {
            next = Fold(next, e);
        }

        return new StepResult(next, events, CommandError.None);
    }

    /// <summary>
    /// Whether <paramref name="unit"/>'s own step to <paramref name="to"/> (<paramref name="drag"/> set for a drag) is a
    /// granted step (lead's call 17; W 18.2), judged on the state before the step: the unit holds the turn, a grant is live
    /// (<see cref="CombatState.Lunging"/>), its speed is not 0, and the grant's squares left
    /// (<see cref="PropertyRules.LungingSquares"/> minus <see cref="LungingGrant.Used"/>) cover the step's whole cost
    /// (<see cref="Turns.StepCost"/>: 2 for a crawl or a drag). A step costing more than is left is not granted: it is
    /// paid from movement, with no split. <c>Engine.CheckMove</c> lets a granted step through with no movement left,
    /// <c>Engine.Moved</c> spends it, and <see cref="Threat.Provokes"/> exempts the grant's target from an opportunity
    /// attack on it. A stop leaves no square of a grant taken before it (<see cref="Stop"/>). Pure; draws nothing.
    /// </summary>
    internal static bool GrantedStep(RulesContext rules, GameState s, UnitId unit, GridPos to, bool drag)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        return s.Combat is { Lunging: { } grant } combat
            && combat.HoldsTurn(unit)
            && Effects.Effects.Number(rules, s, unit, "speed") != 0
            && checked(PropertyRules.LungingSquares - grant.Used) >= Turns.StepCost(rules, s, unit, to, drag);
    }

    /// <summary>
    /// Whether the Lunging grant locks <paramref name="user"/>'s weapon attack at <paramref name="target"/> (lead's call 22;
    /// owner answers 31 and 33): a grant is live with a granted square used (<see cref="LungingGrant.Used"/> above 0),
    /// <paramref name="user"/> holds the turn, <paramref name="target"/> is not the grant's target, and the grant's target
    /// is still in the state with HP above 0. A dead or departed target lifts the lock (answer 33a); a Hidden one does not
    /// (answer 33b), so the holder then has no legal weapon attack until the grant ends. False out of combat, and on a stale
    /// grant between turns (<see cref="CombatState.HoldsTurn"/>). <see cref="AbilityModel.AbilityUse"/>'s target check
    /// reads it for declared weapon attacks only; a Cleave second, a reaction, a Shove and a grapple are never checked.
    /// Pure.
    /// </summary>
    internal static bool LocksAttack(GameState s, UnitId user, UnitId target)
    {
        ArgumentNullException.ThrowIfNull(s);
        return s.Combat is { Lunging: { Used: > 0 } grant } combat
            && combat.HoldsTurn(user)
            && target != grant.Target
            && s.FindUnit(grant.Target) is { Hp: > 0 };
    }

    /// <summary>
    /// <paramref name="s"/> after <paramref name="mover"/> was stopped (Bar the Way, VG 7.4; M1-20c plan call 9): the
    /// squares its live grant still held are gone, as its movement is, since they were granted before the stop. A grant with
    /// none used ends, and its use stays paid; one with a square used is used up and keeps its lock on the target
    /// (<see cref="LocksAttack"/>). <see cref="GrantedStep"/> so needs no reading of the stop, and a grant taken after it is
    /// whole. Another unit's grant, and no grant, are left as they are.
    /// </summary>
    internal static GameState Stop(GameState s, UnitId mover)
    {
        ArgumentNullException.ThrowIfNull(s);
        return s.Combat is { Lunging: { } grant } combat && combat.HoldsTurn(mover)
            ? s with { Combat = combat with { Lunging = grant.Used == 0 ? null : grant with { Used = PropertyRules.LungingSquares } } }
            : s;
    }

    // The grant's fold: LungingGranted sets the fight's grant; every other event leaves the state as it is.
    private static GameState Fold(GameState s, GameEvent e) => e switch
    {
        LungingGranted granted when s.Combat is { } combat =>
            s with { Combat = combat with { Lunging = new LungingGrant(granted.Target, 0) } },
        LungingGranted granted => throw new InvalidOperationException($"{granted} folded out of combat."),
        _ => s,
    };
}
