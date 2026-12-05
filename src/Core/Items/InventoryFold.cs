using System;
using System.Collections.Generic;

namespace Dungeon.Core.Items;

/// <summary>
/// The inventory fold (M1-15a plan call 4; owner ruling 2): the only writer of <see cref="GameState.Items"/>,
/// <see cref="GameState.NextItemId"/> and <see cref="GameState.Coin"/>. Handlers emit item events and fold them here, and
/// a replay rebuilds the inventory by folding the same events. <see cref="GameState.Items"/> stays sorted by id: a
/// creation appends (its id is the new maximum) and a merge deletes in place. Slot overlap is checked on a final state by
/// <see cref="GameState.CheckItems"/>, not per event, since an exchange passes through a state where two items name one
/// slot; only a creation must land on a free slot.
/// </summary>
public static class InventoryFold
{
    /// <summary>
    /// <paramref name="s"/> after <paramref name="e"/>. An event that is not an item event returns <paramref name="s"/>
    /// itself. Throws an <see cref="InvalidOperationException"/> naming the event when it does not fit the state.
    /// </summary>
    public static GameState Apply(GameState s, GameEvent e)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(e);
        return e switch
        {
            ItemCreated created => Created(s, created),
            ItemMoved moved => Moved(s, moved),
            ItemMerged merged => Merged(s, merged),
            CoinChanged coin => CoinChange(s, coin),
            _ => s,
        };
    }

    /// <summary><paramref name="s"/> after each of <paramref name="events"/> in turn (see <see cref="Apply"/>).</summary>
    public static GameState ApplyAll(GameState s, IEnumerable<GameEvent> events)
    {
        ArgumentNullException.ThrowIfNull(events);
        foreach (var e in events)
        {
            s = Apply(s, e);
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

        foreach (var other in s.Items)
        {
            if (ItemLocation.SameSlot(other.Location, item.Location))
            {
                throw Refuse(e, $"lands on {item.Location}, which item {other.Id} holds");
            }
        }

        return s with { Items = s.Items.Add(item), NextItemId = checked(s.NextItemId + 1) };
    }

    private static GameState Moved(GameState s, ItemMoved e)
    {
        var index = IndexOf(s, e.Item) ?? throw Refuse(e, $"names item {e.Item}, which does not exist");
        var item = s.Items[index];
        if (item.Location != e.From)
        {
            throw Refuse(e, $"moves item {e.Item} from {e.From}, but it is at {item.Location}");
        }

        if (e.From == e.To)
        {
            throw Refuse(e, "moves an item to the place it is in");
        }

        if (!Transitions.Allows(e.From.Kind, e.To.Kind, s.CombatActive, TransitionEvent.Moved))
        {
            throw Refuse(e, $"moves {e.From.Kind} to {e.To.Kind}{(s.CombatActive ? " in combat" : "")}, which the transition table forbids");
        }

        return s with { Items = s.Items.SetItem(index, item with { Location = e.To }) };
    }

    private static GameState Merged(GameState s, ItemMerged e)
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

        if (!Transitions.Allows(source.Location.Kind, target.Location.Kind, s.CombatActive, TransitionEvent.Merged))
        {
            throw Refuse(e, $"merges {source.Location.Kind} into {target.Location.Kind}{(s.CombatActive ? " in combat" : "")}, which the transition table forbids");
        }

        var items = s.Items.SetItem(toIndex, target with { Spent = checked(target.Spent - e.Doses) });
        var drained = source with { Spent = checked(source.Spent + e.Doses) };
        items = drained.Count == 0 ? items.RemoveAt(fromIndex) : items.SetItem(fromIndex, drained);
        return s with { Items = items };
    }

    private static GameState CoinChange(GameState s, CoinChanged e)
    {
        var coin = checked(s.Coin + e.Delta);
        if (coin < 0)
        {
            throw Refuse(e, $"takes the coin from {s.Coin} to {coin}");
        }

        return s with { Coin = coin };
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
