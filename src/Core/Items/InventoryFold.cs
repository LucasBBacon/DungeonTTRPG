using System;
using System.Collections.Generic;
using Dungeon.Core.Combat;
using Dungeon.Core.Content;

namespace Dungeon.Core.Items;

/// <summary>
/// The inventory fold (M1-15a plan call 4; owner ruling 2): the only writer of <see cref="GameState.Items"/>,
/// <see cref="GameState.NextItemId"/>, <see cref="GameState.Coin"/> and <see cref="GameState.Supply"/> (M1-18b), bar
/// two silent item refills (<see cref="ItemPools.Refilled"/>). It owns existence, location, stack and charge spends;
/// <see cref="Turns.FightReady"/> owns the fight refill (M1-16e-3 lead's call 5) and <see cref="Rests.Complete"/> the
/// rest refill (M1-18b), each as it does for unit pools. Handlers emit item events and fold them here. Folding the same
/// events rebuilds the inventory but for those two refills, which no event carries: a consumer applies them itself, at
/// the fight's start and at <see cref="RestCompleted"/>. <see cref="GameState.Items"/> stays sorted by id: a creation
/// appends (its id is the new maximum) and a merge or an <see cref="ItemDestroyed"/> deletes in place. Slot overlap is
/// checked on a final state by <see cref="GameState.CheckItems(GameState)"/>, not per event, since an exchange passes
/// through a state where two items name one slot; only a creation must land on a free slot. M1-15b (plan call 2) widens
/// the rule to <see cref="Unit.ActiveSet"/>, which only <see cref="WeaponSetsSwapped"/> writes, and has
/// <see cref="ApplyAll"/> track the phase across a stream.
/// <see cref="ItemChargeSpent"/> (M1-16e-3 lead's call 6) raises an item's spent count of one property pool by 1; the fold
/// has no rules, so legality is the emitter's (<see cref="ItemPools.CheckSpend"/>).
/// <see cref="ItemUsed"/> (M1-18a) takes one dose of a stack, and the <see cref="ItemDestroyed"/> after the last dose removes
/// it: a stack at count 0 exists only between those two events, and the checks
/// of <see cref="GameState.CheckItems(GameState)"/> refuse one at load.
/// </summary>
public static class InventoryFold
{
    /// <summary>
    /// <paramref name="s"/> after <paramref name="e"/>, checked against the transition table for the phase
    /// <see cref="GameState.CombatActive"/> gives. An event that is not an item event returns <paramref name="s"/> itself.
    /// Throws an <see cref="InvalidOperationException"/> naming the event when it does not fit the state.
    /// </summary>
    public static GameState Apply(GameState s, GameEvent e)
    {
        ArgumentNullException.ThrowIfNull(s);
        return Apply(s, e, s.CombatActive);
    }

    /// <summary>
    /// <paramref name="s"/> after <paramref name="e"/>, checked against the transition table for the phase
    /// <paramref name="inCombat"/> names (M1-15b owner ruling 2: a stream folded from one state crosses fight
    /// boundaries the state does not record). Otherwise as <see cref="Apply(GameState, GameEvent)"/>.
    /// </summary>
    internal static GameState Apply(GameState s, GameEvent e, bool inCombat)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(e);
        return e switch
        {
            ItemCreated created => Created(s, created),
            ItemMoved moved => Moved(s, moved, moved.Item, moved.From, moved.To, inCombat, TransitionEvent.Moved),
            ItemEquipped equipped => Moved(s, equipped, equipped.Item, equipped.From, equipped.To, inCombat, TransitionEvent.Equipped),
            ItemMerged merged => Merged(s, merged, inCombat),
            ItemDropped dropped => Dropped(s, dropped, inCombat),
            ItemClaimed claimed => Claimed(s, claimed, inCombat),
            WeaponSetsSwapped swapped => Swapped(s, swapped),
            ItemChargeSpent spent => ChargeSpent(s, spent),
            CoinChanged coin => CoinChange(s, coin),
            SupplyChanged supply => SupplyChange(s, supply),
            ItemUsed used => Used(s, used),
            ItemDestroyed destroyed => Destroyed(s, destroyed),
            _ => s,
        };
    }

    /// <summary>
    /// <paramref name="s"/> after each of <paramref name="events"/> in turn (see <see cref="Apply(GameState, GameEvent)"/>).
    /// The phase starts as <paramref name="s"/>'s, a <see cref="CombatStarted"/> enters combat and a
    /// <see cref="CombatEnded"/> leaves it (M1-15b owner ruling 2).
    /// </summary>
    public static GameState ApplyAll(GameState s, IEnumerable<GameEvent> events)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(events);
        var inCombat = s.CombatActive;
        foreach (var e in events)
        {
            inCombat = e switch
            {
                CombatStarted => true,
                CombatEnded => false,
                _ => inCombat,
            };
            s = Apply(s, e, inCombat);
        }

        return s;
    }

    private static GameState Created(GameState s, ItemCreated e)
    {
        var item = e.Item ?? throw Refuse(e, "has no item");
        if (item.Id != s.NextItemId)
        {
            throw Refuse(e, $"has id {item.Id}, but the next item id is {s.NextItemId}");
        }

        if (item.StackMax < 1 || item.Spent < 0 || item.Spent >= item.StackMax)
        {
            throw Refuse(e, $"has spent {item.Spent} outside a stack of {item.StackMax}");
        }

        if (!item.Pools.IsEmpty)
        {
            throw Refuse(e, "has pool spends; a new item starts with every pool full");
        }

        foreach (var other in s.Items)
        {
            if (ItemLocation.SameSlot(other.Location, item.Location))
            {
                throw Refuse(e, $"lands on {item.Location}, which item {other.Id} holds");
            }
        }

        return s with { Items = s.Items.Add(item), NextItemId = checked(s.NextItemId + 1) };
    }

    // ItemMoved and ItemEquipped: only the item's location changes, so its pool spends stay on it.
    private static GameState Moved(
        GameState s, GameEvent e, int id, ItemLocation from, ItemLocation to, bool inCombat, TransitionEvent kind)
    {
        var index = IndexOf(s, id) ?? throw Refuse(e, $"names item {id}, which does not exist");
        var item = s.Items[index];
        if (item.Location != from)
        {
            throw Refuse(e, $"moves item {id} from {from}, but it is at {item.Location}");
        }

        if (from == to)
        {
            throw Refuse(e, "moves an item to the place it is in");
        }

        if (!Transitions.Allows(from.Kind, to.Kind, inCombat, kind))
        {
            throw Refuse(e, $"moves {from.Kind} to {to.Kind}{Phase(inCombat)}, which the transition table forbids");
        }

        return s with { Items = s.Items.SetItem(index, item with { Location = to }) };
    }

    private static GameState Merged(GameState s, ItemMerged e, bool inCombat)
    {
        if (e.From == e.To)
        {
            throw Refuse(e, "merges a stack into itself");
        }

        var fromIndex = IndexOf(s, e.From) ?? throw Refuse(e, $"names item {e.From}, which does not exist");
        var toIndex = IndexOf(s, e.To) ?? throw Refuse(e, $"names item {e.To}, which does not exist");
        var source = s.Items[fromIndex];
        var target = s.Items[toIndex];
        if (!string.Equals(source.Record, target.Record, StringComparison.Ordinal))
        {
            throw Refuse(e, $"merges \"{source.Record}\" into \"{target.Record}\"");
        }

        if (source.StackMax != target.StackMax)
        {
            throw Refuse(e, $"merges a stack of {source.StackMax} into a stack of {target.StackMax}");
        }

        if (e.Doses < 1 || e.Doses > source.Count || e.Doses > target.Spent)
        {
            throw Refuse(e, $"moves {e.Doses} doses from a count of {source.Count} into room for {target.Spent}");
        }

        if (!Transitions.Allows(source.Location.Kind, target.Location.Kind, inCombat, TransitionEvent.Merged))
        {
            throw Refuse(e, $"merges {source.Location.Kind} into {target.Location.Kind}{Phase(inCombat)}, which the transition table forbids");
        }

        var items = s.Items.SetItem(toIndex, target with { Spent = checked(target.Spent - e.Doses) });
        var drained = source with { Spent = checked(source.Spent + e.Doses) };
        items = drained.Count == 0 ? items.RemoveAt(fromIndex) : items.SetItem(fromIndex, drained);
        return s with { Items = items };
    }

    private static GameState Dropped(GameState s, ItemDropped e, bool inCombat)
    {
        var (index, item) = Find(s, e, e.Item, e.From);
        if (e.From.Holder != e.Unit)
        {
            throw Refuse(e, $"has unit {e.Unit.Value} drop from {e.From}, which it does not hold");
        }

        if (e.To is null)
        {
            throw Refuse(e, "has no ground spot");
        }

        if (!Transitions.Allows(e.From.Kind, LocationKind.Ground, inCombat, TransitionEvent.Dropped))
        {
            throw Refuse(e, $"drops {e.From.Kind} to Ground{Phase(inCombat)}, which the transition table forbids");
        }

        return s with { Items = s.Items.SetItem(index, item with { Location = e.To }) };
    }

    private static GameState Claimed(GameState s, ItemClaimed e, bool inCombat)
    {
        var (index, item) = Find(s, e, e.Item, e.From);
        if (e.To is null)
        {
            throw Refuse(e, "has no claimant");
        }

        if (!Transitions.Allows(e.From.Kind, LocationKind.Claimed, inCombat, TransitionEvent.Claimed))
        {
            throw Refuse(e, $"claims {e.From.Kind}{Phase(inCombat)}, which the transition table forbids");
        }

        return s with { Items = s.Items.SetItem(index, item with { Location = e.To }) };
    }

    /// <summary>The fold's one write outside the items (M1-15b plan call 2, widening M1-15a ruling 2): the active set flips.</summary>
    private static GameState Swapped(GameState s, WeaponSetsSwapped e)
    {
        var unit = s.FindUnit(e.Unit) ?? throw Refuse(e, $"names unit {e.Unit.Value}, which does not exist");
        var flipped = unit with { ActiveSet = unit.ActiveSet == WeaponSetId.A ? WeaponSetId.B : WeaponSetId.A };
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(unit), flipped) };
    }

    /// <summary>
    /// One use of a property pool (M1-16e-3 lead's call 6; Critic N2): the item exists, <see cref="ItemChargeSpent.Unit"/>
    /// holds it and the pool id is a content id; its spent count rises by 1. Whether the item declares the pool and has a
    /// use left is <see cref="ItemPools.CheckSpend"/>'s, at emission: the fold has no rules.
    /// </summary>
    private static GameState ChargeSpent(GameState s, ItemChargeSpent e)
    {
        var index = IndexOf(s, e.Item) ?? throw Refuse(e, $"names no item {e.Item}");
        var item = s.Items[index];
        if (item.Location.Holder != e.Unit)
        {
            throw Refuse(e, $"spends item {e.Item} at {item.Location}, which is not held by unit {e.Unit.Value}");
        }

        if (e.Pool is null || !ContentId.IsValid(e.Pool))
        {
            throw Refuse(e, $"spends pool '{e.Pool}', but pool '{e.Pool}' is not a content id ([a-z0-9_.:-])");
        }

        var spent = Pools.WithSpent(item.Pools, e.Pool, checked(ItemPools.Spent(item, e.Pool) + 1));
        return s with { Items = s.Items.SetItem(index, item with { Pools = spent }) };
    }

    /// <summary>
    /// One dose used (M1-18a): <see cref="ItemUsed.Unit"/> holds the item, at a place the table allows a use from, with a
    /// dose left; its spent count rises by 1. A last dose leaves count 0, for the <see cref="ItemDestroyed"/> that follows.
    /// </summary>
    private static GameState Used(GameState s, ItemUsed e)
    {
        var index = IndexOf(s, e.Item) ?? throw Refuse(e, $"names item {e.Item}, which does not exist");
        var item = s.Items[index];
        if (item.Location.Holder != e.Unit)
        {
            throw Refuse(e, $"uses item {e.Item} at {item.Location}, which is not held by unit {e.Unit.Value}");
        }

        if (!Transitions.AllowsAt(item.Location.Kind, PlaceEvent.Used))
        {
            throw Refuse(e, $"uses an item at {item.Location.Kind}, which the transition table forbids");
        }

        if (item.Count < 1)
        {
            throw Refuse(e, $"uses item {e.Item}, which has no dose left");
        }

        return s with { Items = s.Items.SetItem(index, item with { Spent = checked(item.Spent + 1) }) };
    }

    /// <summary>
    /// The instance is removed (M1-18a), from a place the table allows; <see cref="DestroyReason.UsedUp"/> needs a stack at
    /// count 0. <see cref="GameState.NextItemId"/> stays, so the id is never given again.
    /// </summary>
    private static GameState Destroyed(GameState s, ItemDestroyed e)
    {
        var (index, item) = Find(s, e, e.Item, e.From);
        if (!Transitions.AllowsAt(e.From.Kind, PlaceEvent.Destroyed))
        {
            throw Refuse(e, $"destroys an item at {e.From.Kind}, which the transition table forbids");
        }

        if (e.Reason == DestroyReason.UsedUp && item.Count != 0)
        {
            throw Refuse(e, $"uses up item {e.Item}, which has {item.Count} left");
        }

        return s with { Items = s.Items.RemoveAt(index) };
    }

    private static (int Index, ItemInstance Item) Find(GameState s, GameEvent e, int id, ItemLocation? from)
    {
        var index = IndexOf(s, id) ?? throw Refuse(e, $"names item {id}, which does not exist");
        var item = s.Items[index];
        if (item.Location != from)
        {
            throw Refuse(e, $"names item {id} at {from}, but it is at {item.Location}");
        }

        return (index, item);
    }

    private static string Phase(bool inCombat) => inCombat ? " in combat" : "";

    private static GameState CoinChange(GameState s, CoinChanged e)
    {
        var coin = checked(s.Coin + e.Delta);
        if (coin < 0)
        {
            throw Refuse(e, $"takes the coin from {s.Coin} to {coin}");
        }

        return s with { Coin = coin };
    }

    // The cap is the emitter's (Supply.Gain): the fold has no rules.
    private static GameState SupplyChange(GameState s, SupplyChanged e)
    {
        if (e.Delta == 0)
        {
            throw Refuse(e, "changes the supply by 0");
        }

        var supply = checked(s.Supply + e.Delta);
        if (supply < 0)
        {
            throw Refuse(e, $"takes the supply from {s.Supply} to {supply}");
        }

        return s with { Supply = supply };
    }

    private static int? IndexOf(GameState s, int id)
    {
        for (var i = 0; i < s.Items.Length; i++)
        {
            if (s.Items[i].Id == id)
            {
                return i;
            }
        }

        return null;
    }

    private static InvalidOperationException Refuse(GameEvent e, string problem) => new($"{e} {problem}.");
}
