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
    /// (<see cref="CommandError.BonusActionDenied"/>) and <see cref="CommandError.NoBonusActionLeft"/>, the last only when
    /// no Quickdraw pays (<see cref="SwapCost"/>; M1-16e-3 owner answer 27, lead's call 22). Otherwise it emits
    /// <see cref="WeaponSetsSwapped"/> and folds it. In combat, when a Quickdraw item of the destination set pays, it then
    /// emits <see cref="ItemChargeSpent"/> of that item's Quickdraw pool and folds it, leaving
    /// <see cref="TurnBudget.BonusUsed"/> as it was (so two swaps in one turn are possible); else it sets
    /// <see cref="TurnBudget.BonusUsed"/>. Out of combat nothing is spent. Swapping to an empty set is allowed.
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

        int? quickdraw = null;
        if (s.Combat is { } combat)
        {
            quickdraw = SwapCost(rules, s, unit.Id).Quickdraw;
            var error = CheckBonus(s, rules, combat, unit, free: quickdraw is not null);
            if (error != CommandError.None)
            {
                return Reject(s, error);
            }
        }

        ImmutableArray<GameEvent> events = quickdraw is { } paying
            ? [new WeaponSetsSwapped(unit.Id), new ItemChargeSpent(unit.Id, paying, PropertyRules.QuickdrawId)]
            : [new WeaponSetsSwapped(unit.Id)];
        var next = InventoryFold.ApplyAll(s, events);
        if (s.Combat is not null && quickdraw is null)
        {
            next = SpendBonus(next, unit.Id);
        }

        return new StepResult(next, events, CommandError.None);
    }

    /// <summary>
    /// What a weapon-set swap by <paramref name="unit"/> on <paramref name="s"/> would use instead of the bonus action
    /// (M1-16e-3 owner answer 27, lead's calls 7, 22 and 23; W 18.1, 18.2). Out of combat, or for an unknown unit,
    /// <c>(null, null)</c>: the swap is already free. In combat, the destination set (the one that is not active) is read:
    /// when its two hands' property facts together fail <see cref="WeaponPropertyRules.Rule11"/> (Quickdraw beside a
    /// <c>type</c> property), Quickdraw is suppressed, <c>(null, </c><see cref="Weapons.QuickdrawConflictReason"/><c>)</c>, a
    /// warning and never a refusal; otherwise the id of the first Quickdraw item with a use left
    /// (<see cref="ItemPools.HeldPayer"/> on the destination set: the main hand first, then the off hand), and no reason; else
    /// <c>(null, null)</c>. The hand swap never reads it: it swaps no set. Pure; draws nothing.
    /// </summary>
    internal static (int? Quickdraw, string? Suppressed) SwapCost(RulesContext rules, GameState s, UnitId unit)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        if (s.Combat is null || s.FindUnit(unit) is not { } holder)
        {
            return (null, null);
        }

        var destination = holder.ActiveSet == WeaponSetId.A ? WeaponSetId.B : WeaponSetId.A;
        var main = Inventory.At(s, new WeaponSetSlot(unit, destination, Hand.Main));
        var off = Inventory.At(s, new WeaponSetSlot(unit, destination, Hand.Off));

        var facts = ImmutableArray.CreateBuilder<PropertyFacts>();
        AddFacts(rules, main, facts);
        AddFacts(rules, off, facts);
        if (WeaponPropertyRules.Rule11(facts.ToImmutable()) is not null)
        {
            return (null, Weapons.QuickdrawConflictReason);
        }

        return (ItemPools.HeldPayer(rules, s, unit, destination, PropertyRules.QuickdrawId), null);
    }

    private static void AddFacts(RulesContext rules, ItemInstance? item, ImmutableArray<PropertyFacts>.Builder facts)
    {
        if (item is null || rules.FindItem(item.Record) is not { } record)
        {
            return;
        }

        foreach (var property in Properties.Of(rules, record))
        {
            facts.Add(PropertyFacts.From(property));
        }
    }

    /// <summary>
    /// <paramref name="command"/> on <paramref name="s"/> (M1-16c-2 lead's call 11; W 11.3 :1256-1259; ITEMS 7.1, 18.1):
    /// the main-hand and off-hand items of the unit's active set exchange places. A refusal returns <paramref name="s"/>
    /// itself with no events and the first reason that applies, in Retrieve's order (costs before the set check):
    /// <see cref="CommandError.UnknownUnit"/>; <see cref="CommandError.InvalidTarget"/> (not a party unit, or either hand
    /// of the active set empty); in combat only <see cref="CommandError.NotYourTurn"/>, the bonus-action denial
    /// (<see cref="CommandError.BonusActionDenied"/>) and <see cref="CommandError.NoBonusActionLeft"/>; then
    /// <see cref="Inventory.CheckSet"/> on the exchanged set, read from the item records so a shield or focus is checked
    /// too (<see cref="CommandError.WrongHand"/>, <see cref="CommandError.HandBlocked"/>). Otherwise it emits
    /// <see cref="ItemMoved"/> of the off-hand item to the main hand, then of the main-hand item to the off hand (the
    /// party view's exchange order), folds them, and in combat sets <see cref="TurnBudget.BonusUsed"/>. It does not close
    /// an open Attack action and leaves the turn's attack facts alone, so an earlier unlock of the off hand survives it
    /// (owner answer 7).
    /// </summary>
    internal static StepResult SwapHands(GameState s, SwapHandsCommand command, RulesContext rules)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(rules);

        if (s.FindUnit(command.Unit) is not { } unit)
        {
            return Reject(s, CommandError.UnknownUnit);
        }

        var set = Inventory.Active(s, unit.Id);
        var mainSlot = new WeaponSetSlot(unit.Id, set, Hand.Main);
        var offSlot = new WeaponSetSlot(unit.Id, set, Hand.Off);
        if (unit.Faction != Faction.Party
            || Inventory.At(s, mainSlot) is not { } main
            || Inventory.At(s, offSlot) is not { } off)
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

        // The exchanged set: the off-hand item in the main hand, the main-hand item in the off hand.
        var setError = Inventory.CheckSet(rules, PartyView.Record(rules, off), PartyView.Record(rules, main));
        if (setError != CommandError.None)
        {
            return Reject(s, setError);
        }

        ImmutableArray<GameEvent> events = [new ItemMoved(off.Id, offSlot, mainSlot), new ItemMoved(main.Id, mainSlot, offSlot)];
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
    /// <see cref="CommandError.NoActionLeft"/>; <see cref="CommandError.NotBeltable"/>; <see cref="CommandError.Untrained"/>
    /// (a shield entering the spare set of a unit without shield training, OD-9), then <see cref="Inventory.CheckSet"/>
    /// on the spare set's final contents; then, for a belt, <see cref="CommandError.OverCapacity"/> (the belt is over
    /// before the command) and <see cref="CommandError.BeltFull"/> (an index at or past the capacity, or a slot holding a
    /// non-matching item or a full matching stack, into which no dose would move). Otherwise a belt slot holding a
    /// matching stack takes <see cref="ItemMerged"/> of as many doses as it has room for, the rest staying in the pack;
    /// anything else moves whole with <see cref="ItemMoved"/>. In combat it spends an action (<see cref="TurnBudget.WithActionSpent"/>,
    /// which closes an open Attack action; M1-16b-2 ruling 5), a partial merge included. Throws <see cref="ArgumentOutOfRangeException"/> for an undefined place kind, set or hand.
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

        var record = PartyView.Record(rules, item);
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
            // PartyView.CheckSet reads Untrained (OD-9) before the hand verdicts.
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

    /// <summary>
    /// <paramref name="command"/> on <paramref name="s"/> (plan call 6; ITEMS 7.1: "Free interaction (settled); it always
    /// succeeds"). A refusal returns <paramref name="s"/> itself with no events and the first reason that applies, in this
    /// order: <see cref="CommandError.UnknownItem"/>; <see cref="CommandError.UnknownUnit"/>;
    /// <see cref="CommandError.NotInCombat"/>; <see cref="CommandError.NotYourTurn"/>; <see cref="CommandError.InvalidTarget"/>
    /// (the unit is not of the party, ENM:2901; the item is not on the ground; or it is a key, M1-30's and D-06's);
    /// <see cref="CommandError.NotAdjacent"/> (a Chebyshev distance over 1, with no line-of-sight test); then
    /// <see cref="CommandError.NoFreeInteraction"/>. There is no condition-denial step: <see cref="AbilityUse.Denied"/> reads
    /// no free interaction. Room and requirements never refuse (ITEMS 7.1, 12.9). Otherwise it emits the events of
    /// <see cref="Destination"/>, folds them and sets <see cref="TurnBudget.FreeUsed"/>.
    /// </summary>
    internal static StepResult PickUp(GameState s, PickUpCommand command, RulesContext rules)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(rules);

        if (Inventory.Find(s, command.Item) is not { } item)
        {
            return Reject(s, CommandError.UnknownItem);
        }

        if (s.FindUnit(command.Unit) is not { } unit)
        {
            return Reject(s, CommandError.UnknownUnit);
        }

        // ITEMS 7.1: out of combat a pickup is "n/a".
        if (s.Combat is not { } combat)
        {
            return Reject(s, CommandError.NotInCombat);
        }

        if (!combat.HoldsTurn(unit.Id))
        {
            return Reject(s, CommandError.NotYourTurn);
        }

        var record = PartyView.Record(rules, item);
        if (unit.Faction != Faction.Party || item.Location is not GroundSpot ground || record.Category == ItemCategory.Key)
        {
            return Reject(s, CommandError.InvalidTarget);
        }

        // "In or next to your square" (ITEMS 7.1).
        if (GridPos.Distance(unit.Pos, ground.Square) > 1)
        {
            return Reject(s, CommandError.NotAdjacent);
        }

        if (unit.Budget.FreeUsed)
        {
            return Reject(s, CommandError.NoFreeInteraction);
        }

        var events = Destination(s, rules, record, item, unit.Id);
        return new StepResult(SpendFree(InventoryFold.ApplyAll(s, events), unit.Id), events, CommandError.None);
    }

    // Plan call 6's automatic destination (ITEMS 6.2, 7.1; owner rulings 4 and 5). A beltable item first fills the unit's
    // matching belt stacks, lowest index first, ties by id, each with ItemMerged; what is left then takes the lowest free
    // belt index below the capacity with ItemMoved, unless the belt is over capacity. A weapon takes the empty spare set's
    // main hand. Whatever is still on the ground is claimed for this fight (the current fight's id is FightCount), whole:
    // merged doses leave the ground instance, so no split is needed.
    private static ImmutableArray<GameEvent> Destination(
        GameState s, RulesContext rules, ItemDefinition record, ItemInstance item, UnitId unit)
    {
        var events = ImmutableArray.CreateBuilder<GameEvent>();
        if (record.Beltable)
        {
            int left = item.Count;
            foreach (var stack in Inventory.In(s, unit, LocationKind.Belt))
            {
                if (stack.Spent > 0 && PartyView.Matches(s, record, item, stack))
                {
                    int doses = Math.Min(left, stack.Spent);
                    events.Add(new ItemMerged(item.Id, stack.Id, doses));
                    left = checked(left - doses);
                    if (left == 0)
                    {
                        return events.ToImmutable();
                    }
                }
            }

            if (!Inventory.BeltOver(rules, s, unit) && FreeBeltIndex(rules, s, unit) is { } free)
            {
                events.Add(new ItemMoved(item.Id, item.Location, new BeltSlot(unit, free)));
                return events.ToImmutable();
            }
        }
        else if (record.Category == ItemCategory.Weapon && Inventory.IsSpareEmpty(s, unit))
        {
            events.Add(new ItemMoved(item.Id, item.Location, new WeaponSetSlot(unit, Inventory.Spare(s, unit), Hand.Main)));
            return events.ToImmutable();
        }

        events.Add(new ItemClaimed(item.Id, item.Location, new ClaimedBy(unit, s.FightCount)));
        return events.ToImmutable();
    }

    // The lowest belt index below the unit's capacity that holds nothing, or null.
    private static int? FreeBeltIndex(RulesContext rules, GameState s, UnitId unit)
    {
        int capacity = Inventory.BeltCapacity(rules, s, unit);
        for (int i = 0; i < capacity; i++)
        {
            if (Inventory.At(s, new BeltSlot(unit, i)) is null)
            {
                return i;
            }
        }

        return null;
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

        return unit.Budget.ActionsUsed >= Turns.ActionsPerTurn(rules, s, unit.Id) ? CommandError.NoActionLeft : CommandError.None;
    }

    private static GameState SpendAction(GameState s, UnitId id)
    {
        var unit = s.FindUnit(id)!;
        int index = s.Units.IndexOf(unit);
        return s with
        {
            Units = s.Units.SetItem(index, unit with { Budget = unit.Budget.WithActionSpent() }),
        };
    }

    // In combat, a bonus-action command's turn checks, in order: the turn, a held condition's denial, then the spent bonus,
    // unless the command is free (a set swap Quickdraw pays for: the denial is kept, M1-16e-3 lead's call 22).
    internal static CommandError CheckBonus(GameState s, RulesContext rules, CombatState combat, Unit unit, bool free = false)
    {
        if (!combat.HoldsTurn(unit.Id))
        {
            return CommandError.NotYourTurn;
        }

        if (AbilityUse.Denied(rules, s, unit.Id, CostKind.Bonus, unit.Budget) is { } denied)
        {
            return denied;
        }

        return unit.Budget.BonusUsed && !free ? CommandError.NoBonusActionLeft : CommandError.None;
    }

    internal static GameState SpendBonus(GameState s, UnitId id)
    {
        var unit = s.FindUnit(id)!;
        int index = s.Units.IndexOf(unit);
        return s with { Units = s.Units.SetItem(index, unit with { Budget = unit.Budget with { BonusUsed = true } }) };
    }

    private static GameState SpendFree(GameState s, UnitId id)
    {
        var unit = s.FindUnit(id)!;
        int index = s.Units.IndexOf(unit);
        return s with { Units = s.Units.SetItem(index, unit with { Budget = unit.Budget with { FreeUsed = true } }) };
    }

    private static StepResult Reject(GameState s, CommandError error) => new(s, ImmutableArray<GameEvent>.Empty, error);
}
