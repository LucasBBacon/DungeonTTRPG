using System;
using System.Collections.Immutable;
using Dungeon.Core.Effects;

namespace Dungeon.Core.Items;

/// <summary>
/// Armour <paramref name="Item"/> would strain <paramref name="Unit"/>, which would wear it (AR 7.1): a warning, never a
/// refusal. <paramref name="Reason"/> is the greyed-reason id <see cref="Weapons.StrainedReason"/>.
/// </summary>
public sealed record MoveWarning(UnitId Unit, int Item, string Reason);

/// <summary>
/// What a <see cref="MoveItemCommand"/> would do (<see cref="PartyView.PreviewMove"/>): why it is refused, with no
/// warning, or <see cref="CommandError.None"/> with a warning for each piece of armour that would strain the unit it goes
/// onto, in the order the pieces move. The record's equality compares the array of <see cref="Warnings"/> by reference, not
/// by its elements.
/// </summary>
public sealed record MovePreview(CommandError Error, ImmutableArray<MoveWarning> Warnings);

/// <summary>
/// The out-of-combat party view's one command, <see cref="MoveItemCommand"/> (M1-15a plan call 6; ITEMS 7.1, 18.1 row
/// 19), and its public preview, <see cref="PreviewMove"/> (M1-18c), which runs the same plan. The command decides legality
/// with the <see cref="Inventory"/> queries, emits item events and folds them with <see cref="InventoryFold"/>, the only
/// writer of item state. It has no actor and takes no tick, so nothing but item state changes, and no stream is drawn.
/// </summary>
public static class PartyView
{
    /// <summary>
    /// Whether <paramref name="command"/> would be refused on <paramref name="s"/>, and whom the armour it moves would
    /// strain (M1-18c; AR 7.1). The error is the one the engine would give: <see cref="CommandError.RunEnded"/>, then
    /// <see cref="CommandError.DecisionPending"/>, then the command's own. Every piece that goes onto a body is asked about,
    /// the displaced piece of an exchange included; a shield or weapon that enters a hand is not. Throws
    /// <see cref="ArgumentOutOfRangeException"/> where the command does. Pure.
    /// </summary>
    public static MovePreview PreviewMove(RulesContext rules, GameState s, MoveItemCommand command)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(command);
        if (s.Ended is not null)
        {
            return new MovePreview(CommandError.RunEnded, []);
        }

        if (s.Pending is not null)
        {
            return new MovePreview(CommandError.DecisionPending, []);
        }

        var (error, events) = Plan(rules, s, command);
        var after = InventoryFold.ApplyAll(s, events);
        var warnings = ImmutableArray.CreateBuilder<MoveWarning>();
        foreach (var e in events)
        {
            if (e is ItemEquipped { To: ArmourSlot worn } equipped
                && Armour.StrengthWarning(rules, after, worn.Unit, Record(rules, Inventory.Find(after, equipped.Item)!)) is { } reason)
            {
                warnings.Add(new MoveWarning(worn.Unit, equipped.Item, reason));
            }
        }

        return new MovePreview(error, warnings.ToImmutable());
    }

    /// <summary>
    /// <paramref name="command"/> on <paramref name="s"/>. A refusal returns <paramref name="s"/> itself with no events and
    /// the first reason that applies, in this order: <see cref="CommandError.UnknownItem"/>,
    /// <see cref="CommandError.UnknownUnit"/>, <see cref="CommandError.InCombat"/>, <see cref="CommandError.InvalidTarget"/>
    /// (which covers anything but armour from a pack or a body entering an armour slot), <see cref="CommandError.Untrained"/>
    /// (armour entering the armour slot of a unit not trained in its category, the displaced piece of an exchange included;
    /// AR 16.3), <see cref="CommandError.RestOnly"/> (armour going on or off while
    /// <see cref="Inventory.ArmourChangeAllowed"/> is false), the legality reasons
    /// (<see cref="CommandError.NotBeltable"/>, then, per weapon set the command changes, the destination set first:
    /// <see cref="CommandError.Untrained"/> (a shield entering the set of a unit without shield training, OD-9), then
    /// <see cref="Inventory.CheckSet"/>'s <see cref="CommandError.WrongHand"/> and <see cref="CommandError.HandBlocked"/>) and the room
    /// reasons (<see cref="CommandError.OverCapacity"/>, <see cref="CommandError.BeltFull"/>,
    /// <see cref="CommandError.PackFull"/>). Throws <see cref="ArgumentOutOfRangeException"/> for an undefined place kind,
    /// set or hand.
    /// </summary>
    internal static StepResult Apply(GameState s, MoveItemCommand command, RulesContext rules)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(rules);
        var (error, events) = Plan(rules, s, command);
        return new StepResult(error == CommandError.None ? InventoryFold.ApplyAll(s, events) : s, events, error);
    }

    // The first reason that refuses the command, with no events, or None with the events that carry it out.
    private static (CommandError Error, ImmutableArray<GameEvent> Events) Plan(RulesContext rules, GameState s, MoveItemCommand command)
    {
        var to = command.To;
        if (!Enum.IsDefined(to.Kind) || !Enum.IsDefined(to.Set) || !Enum.IsDefined(to.Hand))
        {
            throw new ArgumentOutOfRangeException(nameof(command), to, "Unknown place kind, weapon set or hand.");
        }

        // 1 to 3.
        if (Inventory.Find(s, command.Item) is not { } item)
        {
            return Refuse(CommandError.UnknownItem);
        }

        if (s.FindUnit(to.Owner) is not { } owner)
        {
            return Refuse(CommandError.UnknownUnit);
        }

        if (s.CombatActive)
        {
            return Refuse(CommandError.InCombat);
        }

        var record = Record(rules, item);

        // The one-slot destination (a hand, the armour slot or a belt slot); null for a pack, whose index is the next free.
        ItemLocation? dest = to.Kind switch
        {
            PlaceKind.WeaponSet => new WeaponSetSlot(owner.Id, to.Set, to.Hand),
            PlaceKind.Armour => new ArmourSlot(owner.Id),
            PlaceKind.Belt => new BeltSlot(owner.Id, to.Index),
            _ => null,
        };

        // 4.
        if (!Inventory.InPartyPlace(s, item)
            || owner.Faction != Faction.Party
            || (to.Kind != PlaceKind.WeaponSet && (to.Set != WeaponSetId.A || to.Hand != Hand.Main))
            || (to.Kind != PlaceKind.Belt && to.Index != 0)
            || (to.Kind == PlaceKind.Belt && to.Index < 0)
            || record.Category == ItemCategory.Key
            || (to.Kind == PlaceKind.Armour && !Wearable(record, item))
            || (dest is null ? item.Location is PackSlot p && p.Unit == owner.Id : item.Location == dest))
        {
            return Refuse(CommandError.InvalidTarget);
        }

        // A one-slot destination's occupant: merged into when it is a matching stack with room and the merge row allows
        // both kinds (Belt and Pack only, so a stackable leaving or entering a hand moves whole); otherwise exchanged.
        var occupant = dest is null ? null : Inventory.At(s, dest);

        // 5. Each piece that goes onto a body: the item, and the occupant when it lands in another unit's armour slot.
        if (dest is ArmourSlot
            && (CannotWear(s, rules, owner.Id, item)
                || (occupant is not null && item.Location is ArmourSlot other && CannotWear(s, rules, other.Unit, occupant))))
        {
            return Refuse(CommandError.Untrained);
        }

        // 6. An exchange can only move an armour-slot item when the destination is the armour slot, so the two tests
        // cover it.
        if (!Inventory.ArmourChangeAllowed(s) && (item.Location is ArmourSlot || dest is ArmourSlot))
        {
            return Refuse(CommandError.RestOnly);
        }

        bool merge = occupant is not null && occupant.Spent > 0 && Matches(s, record, item, occupant);
        var exchanged = merge ? null : occupant;

        // 7. Legality: NotBeltable, then W 11.1 on the destination set and the source set.
        if ((to.Kind == PlaceKind.Belt && !record.Beltable)
            || (exchanged is not null && item.Location.Kind == LocationKind.Belt && !Record(rules, exchanged).Beltable))
        {
            return Refuse(CommandError.NotBeltable);
        }

        var setError = CheckSets(s, rules, item, dest, exchanged);
        if (setError != CommandError.None)
        {
            return Refuse(setError);
        }

        // 8. Room, against the state before the command.
        var roomError = CheckRoom(s, rules, item, to, exchanged);
        if (roomError != CommandError.None)
        {
            return Refuse(roomError);
        }

        ImmutableArray<GameEvent> events;
        if (dest is null)
        {
            events = IntoPack(s, rules, record, item, owner.Id);
            if (events.IsEmpty)
            {
                return Refuse(CommandError.PackFull);
            }
        }
        else if (merge)
        {
            events = [new ItemMerged(item.Id, occupant!.Id, Math.Min(item.Count, occupant.Spent))];
        }
        else if (exchanged is not null)
        {
            events = [Move(exchanged.Id, dest, item.Location), Move(item.Id, item.Location, dest)];
        }
        else
        {
            events = [Move(item.Id, item.Location, dest)];
        }

        return (CommandError.None, events);
    }

    // The event for an item that changes place whole: ItemEquipped if either end is an armour slot, else ItemMoved. The
    // fold refuses armour sent as the other, so every move of this command comes from here.
    private static GameEvent Move(int item, ItemLocation from, ItemLocation to) =>
        from is ArmourSlot || to is ArmourSlot ? new ItemEquipped(item, from, to) : new ItemMoved(item, from, to);

    // Whether item may enter an armour slot at all: it is armour, in a pack or an armour slot. No command puts armour on a
    // belt or in a hand, but a save can; the transition table has no row from there, so it goes through a pack.
    private static bool Wearable(ItemDefinition record, ItemInstance item) =>
        record.Category == ItemCategory.Armour && item.Location is (PackSlot or ArmourSlot);

    // Whether unit lacks the training for armour (AR 16.3's CanWear).
    private static bool CannotWear(GameState s, RulesContext rules, UnitId unit, ItemInstance armour) =>
        Armour.CanWear(rules, s, unit, Record(rules, armour)) != CommandError.None;

    // Into a pack: fill matching stacks there, lowest index first (ties by id), each with ItemMerged; any remainder takes
    // the next pack index with Move's event if it fits, and otherwise stays at its source. Empty if not one dose can move.
    private static ImmutableArray<GameEvent> IntoPack(GameState s, RulesContext rules, ItemDefinition record, ItemInstance item, UnitId owner)
    {
        var events = ImmutableArray.CreateBuilder<GameEvent>();
        var pack = Inventory.In(s, owner, LocationKind.Pack);
        int remaining = item.Count;
        foreach (var stack in pack)
        {
            if (remaining == 0)
            {
                break;
            }

            if (stack.Spent > 0 && Matches(s, record, item, stack))
            {
                int doses = Math.Min(remaining, stack.Spent);
                events.Add(new ItemMerged(item.Id, stack.Id, doses));
                remaining = checked(remaining - doses);
            }
        }

        int used = Inventory.PackUsed(rules, s, owner);
        if (remaining > 0 && checked(used + Inventory.PackCost(rules, item)) <= Inventory.PackCapacity(rules, s, owner))
        {
            int next = pack.IsEmpty ? 0 : checked(((PackSlot)pack[^1].Location).Index + 1);
            events.Add(Move(item.Id, item.Location, new PackSlot(owner, next)));
        }

        return events.ToImmutable();
    }

    // W 11.1 on the final contents of each weapon set the command changes: the destination set (dest a hand), then the
    // source set (the item leaves a hand, exchange or not), once if they are the same set.
    private static CommandError CheckSets(
        GameState s, RulesContext rules, ItemInstance item, ItemLocation? dest, ItemInstance? exchanged)
    {
        if (dest is WeaponSetSlot d)
        {
            var error = CheckSet(s, rules, item, dest, exchanged, d.Unit, d.Set);
            if (error != CommandError.None)
            {
                return error;
            }
        }

        if (item.Location is WeaponSetSlot from && !(dest is WeaponSetSlot same && same.Unit == from.Unit && same.Set == from.Set))
        {
            return CheckSet(s, rules, item, dest, exchanged, from.Unit, from.Set);
        }

        return CommandError.None;
    }

    // W 11.1 on the final contents of unit's weapon set: shared with Retrieve (M1-15b plan call 5). First OD-9 (M1-17b
    // lead's call 9; AR 10.1, AR 16.3's priority): Untrained for a shield entering the set of a unit without shield
    // training. Entering is exact: the item when dest is a hand of (unit, set) and its current place is not; the exchanged
    // occupant when the item's current place is a hand of (unit, set) and dest is not. An exchange within one set enters
    // nothing, and armour is never gated here (it stays WrongHand; Plan gates the armour slot). Inventory.CheckSet stays pure.
    internal static CommandError CheckSet(
        GameState s, RulesContext rules, ItemInstance item, ItemLocation? dest, ItemInstance? exchanged, UnitId unit, WeaponSetId set)
    {
        bool destIn = InSet(dest, unit, set);
        bool sourceIn = InSet(item.Location, unit, set);
        if ((destIn && !sourceIn && Untrained(s, rules, unit, item))
            || (sourceIn && !destIn && exchanged is not null && Untrained(s, rules, unit, exchanged)))
        {
            return CommandError.Untrained;
        }

        var main = FinalAt(s, item, dest, exchanged, new WeaponSetSlot(unit, set, Hand.Main));
        var off = FinalAt(s, item, dest, exchanged, new WeaponSetSlot(unit, set, Hand.Off));
        return Inventory.CheckSet(
            rules,
            main is null ? null : Record(rules, main),
            off is null ? null : Record(rules, off));
    }

    // Whether place is a hand of unit's weapon set.
    private static bool InSet(ItemLocation? place, UnitId unit, WeaponSetId set) =>
        place is WeaponSetSlot w && w.Unit == unit && w.Set == set;

    // Whether entering is a shield that unit lacks the training for (AR 16.3's CanWear; shields only, lead's call 9).
    private static bool Untrained(GameState s, RulesContext rules, UnitId unit, ItemInstance entering)
    {
        var record = Record(rules, entering);
        return record.Shield is not null && Armour.CanWear(rules, s, unit, record) != CommandError.None;
    }

    // What holds a weapon-set slot after the command: the item at its destination, the exchanged occupant (or nothing) at
    // the item's old place, otherwise what holds it now. Items enter and leave hands whole, so this is exact for hands.
    private static ItemInstance? FinalAt(GameState s, ItemInstance item, ItemLocation? dest, ItemInstance? exchanged, ItemLocation slot)
    {
        if (dest is not null && ItemLocation.SameSlot(slot, dest))
        {
            return item;
        }

        if (ItemLocation.SameSlot(slot, item.Location))
        {
            return exchanged;
        }

        return Inventory.At(s, slot);
    }

    // The receiving places are the destination pack or belt and, in an exchange, the pack or belt the occupant lands in.
    // OverCapacity if the destination is over before the command, or if an exchange would grow an over-capacity source
    // pack; BeltFull for a belt index at or past the capacity; PackFull if the
    // pack the occupant lands in cannot take it once the item has left. A pack destination's own PackFull (not one dose
    // placeable) comes from IntoPack.
    private static CommandError CheckRoom(GameState s, RulesContext rules, ItemInstance item, ItemPlace to, ItemInstance? exchanged)
    {
        bool over = to.Kind switch
        {
            PlaceKind.Pack => Inventory.PackOver(rules, s, to.Owner),
            PlaceKind.Belt => Inventory.BeltOver(rules, s, to.Owner),
            _ => false,
        };
        // The source place in an exchange (owner ruling, 2026-12-05): an over-capacity pack refuses only an exchange
        // that grows its use (the occupant costs more than the item); an equal or lighter one is allowed. A belt's use
        // is its slot count, which an exchange never grows.
        if (exchanged is not null && item.Location is PackSlot p && Inventory.PackOver(rules, s, p.Unit))
        {
            over |= Inventory.PackCost(rules, exchanged) > Inventory.PackCost(rules, item);
        }

        if (over)
        {
            return CommandError.OverCapacity;
        }

        if (to.Kind == PlaceKind.Belt && to.Index >= Inventory.BeltCapacity(rules, s, to.Owner))
        {
            return CommandError.BeltFull;
        }

        if (exchanged is not null && item.Location is PackSlot pack)
        {
            int before = Inventory.PackUsed(rules, s, pack.Unit);
            int used = checked(before - Inventory.PackCost(rules, item) + Inventory.PackCost(rules, exchanged));
            // Past capacity and growing: a pack under capacity before cannot be pushed over; an over pack that does
            // not grow was allowed above.
            if (used > Inventory.PackCapacity(rules, s, pack.Unit) && used > before)
            {
                return CommandError.PackFull;
            }
        }

        return CommandError.None;
    }

    // A stack that item's doses may merge into (ITEMS 12.8): stackable, the same record and stored stackMax, and the merge
    // row of the transition table allows the two kinds of place. Shared with Retrieve (M1-15b plan call 5).
    internal static bool Matches(GameState s, ItemDefinition record, ItemInstance item, ItemInstance stack) =>
        ItemRules.Stackable(record)
        && string.Equals(stack.Record, item.Record, StringComparison.Ordinal)
        && stack.StackMax == item.StackMax
        && Transitions.Allows(item.Location.Kind, stack.Location.Kind, s.CombatActive, TransitionEvent.Merged);

    // An item's record, which the rules must hold. Shared with CombatItems (M1-15b).
    internal static ItemDefinition Record(RulesContext rules, ItemInstance item) =>
        rules.FindItem(item.Record)
        ?? throw new InvalidOperationException($"Item {item.Id} has the record \"{item.Record}\", which the rules do not hold.");

    private static (CommandError Error, ImmutableArray<GameEvent> Events) Refuse(CommandError error) => (error, []);
}
