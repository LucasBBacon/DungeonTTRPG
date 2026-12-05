using System;
using System.Collections.Immutable;
using System.Linq;

namespace Dungeon.Core.Items;

/// <summary>
/// The rules an item record keeps (M1-15a plan call 1) and the queries read from a record: stack size, light, stacking and
/// pack cost.
/// </summary>
public static class ItemRules
{
    /// <summary>The tag that makes a weapon light (until M1-16 moves light into <c>weapon{}</c>).</summary>
    public const string LightTag = "light";

    /// <summary>
    /// The first rule <paramref name="item"/> breaks, as a message, or null if it keeps them all: (1) <c>kind</c> is present
    /// exactly for a consumable; (2) <c>equip.slot</c> fits the category; (3) <c>size</c> is 0 for a key,
    /// <see cref="InventoryTuning.BulkySize"/> for armour, a shield or a two-hander, and 1 otherwise; (4) <c>beltable</c> is
    /// true exactly for a consumable (not a remedy), a scroll, a wand and a talisman; (5) the tags are distinct, non-empty
    /// ASCII; (6) a <c>light</c> tag is only on a weapon whose slot is main hand or either.
    /// </summary>
    public static string? Check(ItemDefinition item, InventoryTuning tuning) => Problem(item, tuning)?.Message;

    /// <summary>The stack size of <paramref name="item"/>: its kind's or category's <c>stackMax</c>, and 1 for gear and keys.</summary>
    public static int StackMaxOf(ItemDefinition item, InventoryTuning tuning)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(tuning);
        return item.Category switch
        {
            ItemCategory.Consumable => tuning.StackMax(Lower(item.Kind ?? throw new ArgumentException($"Consumable \"{item.Id}\" has no kind.", nameof(item)))),
            ItemCategory.Scroll or ItemCategory.Wand or ItemCategory.Talisman => tuning.StackMax(Lower(item.Category)),
            _ => 1,
        };
    }

    /// <summary>True if <paramref name="item"/> is a light weapon: a weapon tagged <c>light</c>.</summary>
    public static bool IsLight(ItemDefinition item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return item.Category == ItemCategory.Weapon && item.Tags.Contains(LightTag, StringComparer.Ordinal);
    }

    /// <summary>True if <paramref name="item"/> stacks: a consumable, scroll, wand or talisman. Gear never stacks.</summary>
    public static bool Stackable(ItemDefinition item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return item.Category is ItemCategory.Consumable or ItemCategory.Scroll or ItemCategory.Wand or ItemCategory.Talisman;
    }

    /// <summary>The pack slots <paramref name="item"/> takes: its size (bulky items have size <c>bulkySize</c>; a key 0).</summary>
    public static int PackCost(ItemDefinition item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return item.Size;
    }

    /// <summary>As <see cref="Check"/>, with the record field that breaks the rule (<c>kind</c>, <c>equip.slot</c>, <c>size</c>, <c>beltable</c> or <c>tags</c>).</summary>
    internal static (string Field, string Message)? Problem(ItemDefinition item, InventoryTuning tuning)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(tuning);
        string category = Lower(item.Category);

        // 1. kind if and only if consumable.
        bool consumable = item.Category == ItemCategory.Consumable;
        if (consumable != item.Kind.HasValue)
        {
            return ("kind", consumable
                ? "a consumable has a kind."
                : $"only a consumable has a kind; this item is a {category}.");
        }

        // 2. equip.slot by category.
        if (!SlotFits(item.Category, item.Slot))
        {
            return ("equip.slot", $"a {category} cannot have the slot {Lower(item.Slot)}.");
        }

        // 3. size.
        int size = item.Category == ItemCategory.Key ? 0
            : item.Category is ItemCategory.Armour or ItemCategory.Shield || item.Slot == EquipSlot.TwoHand ? tuning.BulkySize
            : 1;
        if (item.Size != size)
        {
            return ("size", $"the size is {item.Size}; this item's size is {size}.");
        }

        // 4. beltable exactly for consumables (not remedy), scrolls, wands and talismans.
        bool beltable = (consumable && item.Kind != ConsumableKind.Remedy)
            || item.Category is ItemCategory.Scroll or ItemCategory.Wand or ItemCategory.Talisman;
        if (item.Beltable != beltable)
        {
            return ("beltable", beltable
                ? "this item is beltable (ITEMS 5.2)."
                : "only consumables (not a remedy), scrolls, wands and talismans are beltable (ITEMS 5.2).");
        }

        // 5. tags: distinct, non-empty ASCII.
        var tags = item.Tags.IsDefault ? ImmutableArray<string>.Empty : item.Tags;
        for (int i = 0; i < tags.Length; i++)
        {
            if (string.IsNullOrEmpty(tags[i]) || !IsAscii(tags[i]))
            {
                return ("tags", $"tag {i} is not a non-empty ASCII rules string.");
            }

            for (int j = 0; j < i; j++)
            {
                if (string.Equals(tags[i], tags[j], StringComparison.Ordinal))
                {
                    return ("tags", $"the tag \"{tags[i]}\" appears twice.");
                }
            }
        }

        // 6. light only on a one-handed weapon.
        if (tags.Contains(LightTag, StringComparer.Ordinal)
            && !(item.Category == ItemCategory.Weapon && item.Slot is EquipSlot.MainHand or EquipSlot.Either))
        {
            return ("tags", "light is only on a weapon whose slot is mainHand or either.");
        }

        return null;
    }

    private static bool SlotFits(ItemCategory category, EquipSlot slot) => category switch
    {
        ItemCategory.Weapon => slot is EquipSlot.MainHand or EquipSlot.Either or EquipSlot.TwoHand,
        ItemCategory.Focus => slot is EquipSlot.MainHand or EquipSlot.OffHand or EquipSlot.TwoHand,
        ItemCategory.Shield => slot == EquipSlot.OffHand,
        ItemCategory.Armour => slot == EquipSlot.Armour,
        ItemCategory.Trinket => slot == EquipSlot.Trinket,
        _ => slot == EquipSlot.None,
    };

    private static bool IsAscii(string s)
    {
        foreach (var c in s)
        {
            if (c > '\u007F')
            {
                return false;
            }
        }

        return true;
    }

    // An enum member as JSON writes it: the name with its first letter in lower case.
    private static string Lower<T>(T value)
        where T : struct, Enum
    {
        string name = value.ToString();
        return char.ToLowerInvariant(name[0]) + name.Substring(1);
    }
}
