using System;
using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;

namespace Dungeon.Core.Items;

/// <summary>
/// The item commands a unit gives for itself, in or out of combat (M1-15b plan calls 4 to 6; ITEMS 7.1, 7.2). Each
/// handler has <see cref="PartyView.Apply"/>'s shape: it decides legality, emits item events and folds them with
/// <see cref="InventoryFold"/>, the only writer of item state and <see cref="Unit.ActiveSet"/>. In combat a handler also
/// writes the unit's budget, as <c>Engine.ApplyStand</c> does, with no cost event. None takes a tick or draws from a
/// stream, and a refusal returns the state itself with no events.
/// </summary>
internal static class CombatItems
{
    /// <summary>
    /// <paramref name="command"/> on <paramref name="s"/> (plan call 4; ITEMS 7.1: "Bonus action (settled)" in combat,
    /// "Free" out of it). A refusal returns <paramref name="s"/> itself with no events and the first reason that applies,
    /// in this order: <see cref="CommandError.UnknownUnit"/>, <see cref="CommandError.InvalidTarget"/> (not a party
    /// unit), then in combat only <see cref="CommandError.NotYourTurn"/>, the bonus-action denial
    /// (<see cref="CommandError.BonusActionDenied"/>) and <see cref="CommandError.NoBonusActionLeft"/>. Otherwise it
    /// emits <see cref="WeaponSetsSwapped"/> and folds it, and in combat sets <see cref="TurnBudget.BonusUsed"/>.
    /// Swapping to an empty set is allowed.
    /// </summary>
    internal static StepResult Swap(GameState s, SwapWeaponSetsCommand command, RulesContext rules)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(rules);

        if (s.FindUnit(command.Unit) is not { } unit)
        {
            return Reject(s, CommandError.UnknownUnit);
        }

        if (unit.Faction != Faction.Party)
        {
            return Reject(s, CommandError.InvalidTarget);
        }

        if (s.Combat is { } combat)
        {
            var error = CheckBonus(s, rules, combat, unit);
            if (error != CommandError.None)
            {
                return Reject(s, error);
            }
        }

        ImmutableArray<GameEvent> events = [new WeaponSetsSwapped(unit.Id)];
        var next = InventoryFold.ApplyAll(s, events);
        if (s.Combat is not null)
        {
            next = SpendBonus(next, unit.Id);
        }

        return new StepResult(next, events, CommandError.None);
    }

    // In combat, a bonus-action command's turn checks, in order: the turn, a held condition's denial, then the spent bonus.
    private static CommandError CheckBonus(GameState s, RulesContext rules, CombatState combat, Unit unit)
    {
        if (!combat.HoldsTurn(unit.Id))
        {
            return CommandError.NotYourTurn;
        }

        if (AbilityUse.Denied(rules, s, unit.Id, CostKind.Bonus, unit.Budget) is { } denied)
        {
            return denied;
        }

        return unit.Budget.BonusUsed ? CommandError.NoBonusActionLeft : CommandError.None;
    }

    private static GameState SpendBonus(GameState s, UnitId id)
    {
        var unit = s.FindUnit(id)!;
        int index = s.Units.IndexOf(unit);
        return s with { Units = s.Units.SetItem(index, unit with { Budget = unit.Budget with { BonusUsed = true } }) };
    }

    private static StepResult Reject(GameState s, CommandError error) => new(s, ImmutableArray<GameEvent>.Empty, error);
}
