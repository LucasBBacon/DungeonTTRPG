using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Dungeon.Core.Determinism;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;

namespace Dungeon.Core.Items;

/// <summary>
/// The inventory queries (M1-15a plan call 5): finding items, pack and belt capacity and use, the over-capacity flags,
/// the active and spare weapon sets, W 11.1's weapon-set legality and the armour gate. All are pure and derived: capacity,
/// used slots and the over-capacity flag are never stored (ITEMS 5.4).
/// </summary>
public static class Inventory
{
    /// <summary>The instance with id <paramref name="id"/>, or null.</summary>
    public static ItemInstance? Find(GameState s, int id)
    {
        ArgumentNullException.ThrowIfNull(s);
        foreach (var item in s.Items)
        {
            if (item.Id == id)
            {
                return item;
            }
        }

        return null;
    }

    /// <summary>
    /// The instance in the unit slot <paramref name="place"/> (<see cref="ItemLocation.SameSlot"/>), or null. A
    /// <see cref="PartyKeys"/> place has no slot, so it is always null.
    /// </summary>
    public static ItemInstance? At(GameState s, ItemLocation place)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(place);
        foreach (var item in s.Items)
        {
            if (ItemLocation.SameSlot(item.Location, place))
            {
                return item;
            }
        }

        return null;
    }

    /// <summary>
    /// <paramref name="unit"/>'s instances in places of kind <paramref name="kind"/>, in slot order (the index for a pack
    /// or belt; set then hand for weapon sets), ties by id.
    /// </summary>
    public static ImmutableArray<ItemInstance> In(GameState s, UnitId unit, LocationKind kind)
    {
        ArgumentNullException.ThrowIfNull(s);
        return s.Items
            .Where(i => i.Location.Kind == kind && i.Location.Holder == unit)
            .Order(SlotOrder.Instance)
            .ToImmutableArray();
    }

    /// <summary>The unit's pack capacity: its folded <c>packSlots</c> (ITEMS 5.4; Strength excluding conditions).</summary>
    public static int PackCapacity(RulesContext rules, GameState s, UnitId unit) =>
        checked((int)Effects.Effects.Number(rules, s, unit, StatNumbers.PackSlotsId));

    /// <summary>
    /// The pack slots <paramref name="item"/> takes: its record's size (<c>bulkySize</c> for a bulky item, 0 for a key).
    /// Throws <see cref="ArgumentException"/> if the record is not in the rules.
    /// </summary>
    public static int PackCost(RulesContext rules, ItemInstance item)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(item);
        var record = rules.FindItem(item.Record)
            ?? throw new ArgumentException($"Item {item.Id} has the unknown record \"{item.Record}\".", nameof(item));
        return ItemRules.PackCost(record);
    }

    /// <summary>The slots used in <paramref name="unit"/>'s pack: the sum of its items' sizes (ITEMS 5.2).</summary>
    public static int PackUsed(RulesContext rules, GameState s, UnitId unit)
    {
        int used = 0;
        foreach (var item in In(s, unit, LocationKind.Pack))
        {
            used = checked(used + PackCost(rules, item));
        }

        return used;
    }

    /// <summary>
    /// The unit's belt capacity: <c>beltSlots</c>, never above <c>beltSlotsMax</c> (ITEMS 5.4). Belt grants are M2's.
    /// </summary>
    public static int BeltCapacity(RulesContext rules, GameState s, UnitId unit)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        _ = s.FindUnit(unit) ?? throw new ArgumentException($"Unit {unit.Value} is not in the state.", nameof(unit));
        return Math.Min(rules.Inventory.BeltSlots, rules.Inventory.BeltSlotsMax);
    }

    /// <summary>The belt slots <paramref name="unit"/> uses: one per stack (ITEMS 5.2).</summary>
    public static int BeltUsed(GameState s, UnitId unit) => In(s, unit, LocationKind.Belt).Length;

    /// <summary>True if the unit's pack holds more than its capacity (after a capacity loss; nothing is ejected, ITEMS 5.4).</summary>
    public static bool PackOver(RulesContext rules, GameState s, UnitId unit) =>
        PackUsed(rules, s, unit) > PackCapacity(rules, s, unit);

    /// <summary>True if the unit's belt holds more stacks than its capacity.</summary>
    public static bool BeltOver(RulesContext rules, GameState s, UnitId unit) =>
        BeltUsed(s, unit) > BeltCapacity(rules, s, unit);

    /// <summary>The unit's active weapon set (<see cref="Unit.ActiveSet"/>).</summary>
    public static WeaponSetId Active(GameState s, UnitId unit) => UnitOf(s, unit).ActiveSet;

    /// <summary>The unit's spare weapon set: the one that is not active.</summary>
    public static WeaponSetId Spare(GameState s, UnitId unit) =>
        Active(s, unit) == WeaponSetId.A ? WeaponSetId.B : WeaponSetId.A;

    /// <summary>Whether both hands of the unit's spare set are empty (ITEMS 5.2: the set "is empty only when both hands are empty").</summary>
    public static bool IsSpareEmpty(GameState s, UnitId unit)
    {
        var spare = Spare(s, unit);
        return At(s, new WeaponSetSlot(unit, spare, Hand.Main)) is null && At(s, new WeaponSetSlot(unit, spare, Hand.Off)) is null;
    }

    /// <summary>
    /// Whether <paramref name="item"/> is in a party place (M1-15b plan call 1): a weapon set, armour, belt or pack place
    /// held by a party unit. Not the party key ring, and not a ground, claimed or carried place.
    /// </summary>
    internal static bool InPartyPlace(GameState s, ItemInstance item)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(item);
        return item.Location.Kind is LocationKind.WeaponSet or LocationKind.Armour or LocationKind.Belt or LocationKind.Pack
            && item.Location.Holder is { } holder
            && s.FindUnit(holder) is { Faction: Faction.Party };
    }

    /// <summary>
    /// W 11.1 on a weapon set's final contents, <paramref name="main"/> and <paramref name="off"/> (null for empty), as one
    /// reason, the first that applies: <c>main</c> cannot be held in the main hand (only a weapon, or a main-hand or
    /// two-handed focus) → <see cref="CommandError.WrongHand"/>; <c>off</c> cannot be held in the off hand (only a shield,
    /// an off-hand focus, or a light weapon that is not two-handed) → <see cref="CommandError.WrongHand"/>; <c>main</c> is
    /// two-handed and <c>off</c> is not empty → <see cref="CommandError.HandBlocked"/>; <c>off</c> is a weapon and
    /// <c>main</c> is not a light weapon → <see cref="CommandError.HandBlocked"/>; otherwise <see cref="CommandError.None"/>.
    /// </summary>
    public static CommandError CheckSet(RulesContext rules, ItemDefinition? main, ItemDefinition? off)
    {
        ArgumentNullException.ThrowIfNull(rules);
        if (main is not null && !FitsMain(main))
        {
            return CommandError.WrongHand;
        }

        if (off is not null && !FitsOff(off))
        {
            return CommandError.WrongHand;
        }

        if (main is { Slot: EquipSlot.TwoHand } && off is not null)
        {
            return CommandError.HandBlocked;
        }

        if (off is { Category: ItemCategory.Weapon } && (main is null || !ItemRules.IsLight(main)))
        {
            return CommandError.HandBlocked;
        }

        return CommandError.None;
    }

    /// <summary>
    /// Whether armour may be put on, taken off or exchanged now (M1-18c; ITEMS 7.1; owner answer OQ2 (a) of M1-18a): from a
    /// completed short rest until the next tick or fight. True out of combat while <see cref="GameState.Rested"/> matches
    /// the state's tick and fight count, so nothing has to close the window.
    /// </summary>
    public static bool ArmourChangeAllowed(GameState s)
    {
        ArgumentNullException.ThrowIfNull(s);
        return !s.CombatActive && s.Rested == new RestMark(s.Tick, s.FightCount);
    }

    // W 11.1 main: a weapon (any slot but offHand), or a main-hand or two-handed focus.
    private static bool FitsMain(ItemDefinition item) => item.Category switch
    {
        ItemCategory.Weapon => item.Slot != EquipSlot.OffHand,
        ItemCategory.Focus => item.Slot is EquipSlot.MainHand or EquipSlot.TwoHand,
        _ => false,
    };

    // W 11.1 off: a shield, an off-hand focus, or a light weapon that is not two-handed.
    private static bool FitsOff(ItemDefinition item) => item.Category switch
    {
        ItemCategory.Shield => true,
        ItemCategory.Focus => item.Slot == EquipSlot.OffHand,
        ItemCategory.Weapon => ItemRules.IsLight(item) && item.Slot != EquipSlot.TwoHand,
        _ => false,
    };

    private static Unit UnitOf(GameState s, UnitId unit)
    {
        ArgumentNullException.ThrowIfNull(s);
        return s.FindUnit(unit) ?? throw new ArgumentException($"Unit {unit.Value} is not in the state.", nameof(unit));
    }

    // Slot key (pack or belt index; set then hand for a weapon set; 0 otherwise), then id: total, since ids are unique.
    [TotalComparer]
    private sealed class SlotOrder : IComparer<ItemInstance>
    {
        public static readonly SlotOrder Instance = new();

        public int Compare(ItemInstance? x, ItemInstance? y)
        {
            ArgumentNullException.ThrowIfNull(x);
            ArgumentNullException.ThrowIfNull(y);
            int c = Key(x.Location).CompareTo(Key(y.Location));
            return c != 0 ? c : x.Id.CompareTo(y.Id);
        }

        private static int Key(ItemLocation place) => place switch
        {
            PackSlot p => p.Index,
            BeltSlot b => b.Index,
            WeaponSetSlot w => checked((2 * (int)w.Set) + (int)w.Hand),
            _ => 0,
        };
    }
}
