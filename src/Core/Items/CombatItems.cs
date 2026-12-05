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

    /// <summary>
    /// <paramref name="command"/> on <paramref name="s"/> (plan call 5; ITEMS 7.1: pack to belt or to an empty spare set,
    /// the action in combat (<c>packInCombat: action</c>), "Free" out of it). A refusal returns <paramref name="s"/> itself
    /// with no events and the first reason that applies, in this order: <see cref="CommandError.UnknownItem"/>;
    /// <see cref="CommandError.UnknownUnit"/> (the owner); <see cref="CommandError.InvalidTarget"/> (the owner is not of
    /// the party, the item is not in its pack, the place is not a belt or weapon set, a field the kind does not read is
    /// non-default, the belt index is negative, the set is not the spare, or the spare is not empty: Retrieve never
    /// exchanges); <see cref="CommandError.InCombat"/> for a failsafe (a talisman) in combat; in combat only,
    /// <see cref="CommandError.NotYourTurn"/>, the action denial (<see cref="CommandError.ActionDenied"/>) and
    /// <see cref="CommandError.NoActionLeft"/>; <see cref="CommandError.NotBeltable"/>; <see cref="Inventory.CheckSet"/>
    /// on the spare set's final contents; then, for a belt, <see cref="CommandError.OverCapacity"/> (the belt is over
    /// before the command) and <see cref="CommandError.BeltFull"/> (an index at or past the capacity, or a slot holding a
    /// non-matching item or a full matching stack, into which no dose would move). Otherwise a belt slot holding a
    /// matching stack takes <see cref="ItemMerged"/> of as many doses as it has room for, the rest staying in the pack;
    /// anything else moves whole with <see cref="ItemMoved"/>. In combat it sets <see cref="TurnBudget.ActionsUsed"/> + 1,
    /// a partial merge included. Throws <see cref="ArgumentOutOfRangeException"/> for an undefined place kind, set or hand.
    /// </summary>
    internal static StepResult Retrieve(GameState s, RetrieveCommand command, RulesContext rules)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(rules);
        var to = command.To;
        if (!Enum.IsDefined(to.Kind) || !Enum.IsDefined(to.Set) || !Enum.IsDefined(to.Hand))
        {
            throw new ArgumentOutOfRangeException(nameof(command), to, "Unknown place kind, weapon set or hand.");
        }

        // 1 and 2.
        if (Inventory.Find(s, command.Item) is not { } item)
        {
            return Reject(s, CommandError.UnknownItem);
        }

        if (s.FindUnit(to.Owner) is not { } owner)
        {
            return Reject(s, CommandError.UnknownUnit);
        }

        // 3. Only the owner's own pack is a source, so a claimed, ground, carried or belt item is refused here.
        if (owner.Faction != Faction.Party
            || item.Location is not PackSlot source
            || source.Unit != owner.Id
            || InvalidPlace(s, to))
        {
            return Reject(s, CommandError.InvalidTarget);
        }

        var record = Record(rules, item);
        if (s.Combat is { } combat)
        {
            // 4. A failsafe is never retrieved in combat (ITEMS 7.1): a property of the item, read before the turn.
            if (record.Category == ItemCategory.Talisman)
            {
                return Reject(s, CommandError.InCombat);
            }

            // 5.
            var error = CheckAction(s, rules, combat, owner);
            if (error != CommandError.None)
            {
                return Reject(s, error);
            }
        }

        ImmutableArray<GameEvent> events;
        if (to.Kind == PlaceKind.Belt)
        {
            // 6, then 8 (a belt has no set to check).
            if (!record.Beltable)
            {
                return Reject(s, CommandError.NotBeltable);
            }

            if (Inventory.BeltOver(rules, s, owner.Id))
            {
                return Reject(s, CommandError.OverCapacity);
            }

            if (to.Index >= Inventory.BeltCapacity(rules, s, owner.Id))
            {
                return Reject(s, CommandError.BeltFull);
            }

            // Only the named slot's occupant is merged into (MoveItem's one-slot rule), and a Retrieve that would move no
            // dose is refused (ruling 5).
            var dest = new BeltSlot(owner.Id, to.Index);
            if (Inventory.At(s, dest) is { } occupant)
            {
                if (occupant.Spent == 0 || !PartyView.Matches(s, record, item, occupant))
                {
                    return Reject(s, CommandError.BeltFull);
                }

                events = [new ItemMerged(item.Id, occupant.Id, Math.Min(item.Count, occupant.Spent))];
            }
            else
            {
                events = [new ItemMoved(item.Id, item.Location, dest)];
            }
        }
        else
        {
            // 7. The spare set is empty (step 3), so its final contents are the item alone; it has no room check.
            var dest = new WeaponSetSlot(owner.Id, to.Set, to.Hand);
            var setError = PartyView.CheckSet(s, rules, item, dest, null, owner.Id, to.Set);
            if (setError != CommandError.None)
            {
                return Reject(s, setError);
            }

            events = [new ItemMoved(item.Id, item.Location, dest)];
        }

        var next = InventoryFold.ApplyAll(s, events);
        if (s.Combat is not null)
        {
            next = SpendAction(next, owner.Id);
        }

        return new StepResult(next, events, CommandError.None);
    }

    // Step 3's place tests: a belt or weapon-set kind, no non-default field the kind does not read, a belt index of 0 or
    // more, and for a weapon set the owner's spare set, empty (ITEMS 5.2: both hands empty).
    private static bool InvalidPlace(GameState s, ItemPlace to) => to.Kind switch
    {
        PlaceKind.Belt => to.Set != WeaponSetId.A || to.Hand != Hand.Main || to.Index < 0,
        PlaceKind.WeaponSet => to.Index != 0 || to.Set != Inventory.Spare(s, to.Owner) || !Inventory.IsSpareEmpty(s, to.Owner),
        _ => true,
    };

    // In combat, Retrieve's turn checks, in order: the turn, a held condition's denial of the packInCombat cost, then the
    // spent action.
    private static CommandError CheckAction(GameState s, RulesContext rules, CombatState combat, Unit unit)
    {
        if (!combat.HoldsTurn(unit.Id))
        {
            return CommandError.NotYourTurn;
        }

        var cost = rules.Inventory.PackInCombat switch
        {
            PackInCombat.Action => CostKind.Action,
            var other => throw new InvalidOperationException($"Unknown packInCombat {other}."),
        };
        if (AbilityUse.Denied(rules, s, unit.Id, cost, unit.Budget) is { } denied)
        {
            return denied;
        }

        return unit.Budget.ActionsUsed >= AbilityUse.ActionsPerTurn ? CommandError.NoActionLeft : CommandError.None;
    }

    private static GameState SpendAction(GameState s, UnitId id)
    {
        var unit = s.FindUnit(id)!;
        int index = s.Units.IndexOf(unit);
        return s with
        {
            Units = s.Units.SetItem(index, unit with { Budget = unit.Budget with { ActionsUsed = checked(unit.Budget.ActionsUsed + 1) } }),
        };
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

    private static ItemDefinition Record(RulesContext rules, ItemInstance item) =>
        rules.FindItem(item.Record)
        ?? throw new InvalidOperationException($"Item {item.Id} has the record \"{item.Record}\", which the rules do not hold.");

    private static StepResult Reject(GameState s, CommandError error) => new(s, ImmutableArray<GameEvent>.Empty, error);
}
