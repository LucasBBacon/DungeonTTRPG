using System;
using System.Collections.Immutable;
using System.Linq;
using Dungeon.Core.AbilityModel;

namespace Dungeon.Core.Items;

/// <summary>
/// The rules an item record keeps (M1-15a plan call 1; rules 6–9 M1-16a plan call 2; rules 10 and 11 M1-17a Task 4; rule 12 M1-18a) and the queries read from a record:
/// stack size, light, stacking and pack cost.
/// </summary>
public static class ItemRules
{
    // W 10.2: chassis facts are fields of weapon{}, never tags of a weapon or focus item.
    private static readonly ImmutableArray<string> ChassisTags = ["finesse", "heavy", "light", "reach"];

    /// <summary>
    /// The first rule <paramref name="item"/> breaks, as a message, or null if it keeps them all: (1) <c>kind</c> is present
    /// exactly for a consumable; (2) <c>equip.slot</c> fits the category (a weapon's is <c>mainHand</c> or <c>twoHand</c>:
    /// <c>either</c> is retired for weapons, owner ruling 8); (3) <c>size</c> is 0 for a key,
    /// <see cref="InventoryTuning.BulkySize"/> for armour, a shield or a two-hander, and 1 otherwise; (4) <c>beltable</c> is
    /// true exactly for a consumable (not a remedy), a scroll, a wand and a talisman; (5) the tags are distinct, non-empty
    /// ASCII; (6) <c>weapon{}</c> is present exactly on a weapon; (7) no weapon or focus item has a chassis-fact tag
    /// (<c>light</c>, <c>heavy</c>, <c>finesse</c> or <c>reach</c>; W 10.2); (8) a weapon's slot is <c>twoHand</c> exactly
    /// when its <c>weapon.hands</c> is <c>twoHanded</c>, and <c>mainHand</c> otherwise; (9) <c>weapon.light</c> is never set
    /// on a two-handed weapon; (10) <c>armour{}</c> is present exactly on armour; (11) <c>shield{}</c> is present exactly on a
    /// shield (AR 16.1); (12) <c>use{}</c> is present exactly on a potion, its <c>effect.permille</c> is one of
    /// <see cref="InventoryTuning.ConsumableKeys"/>, and it has exactly one target, of cost <c>bonus</c> (CN 18.3).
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

    /// <summary>True if <paramref name="item"/> is a light weapon: a weapon whose <c>weapon.light</c> is set.</summary>
    public static bool IsLight(ItemDefinition item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return item.Category == ItemCategory.Weapon && item.Weapon?.Light == true;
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

    /// <summary>As <see cref="Check"/>, with the record field that breaks the rule (<c>kind</c>, <c>equip.slot</c>, <c>size</c>, <c>beltable</c>, <c>tags</c>, <c>weapon</c>, <c>weapon.light</c>, <c>armour</c>, <c>shield</c>, <c>use</c>, <c>use.effect.permille</c>, <c>use.targets</c> or <c>use.targets[0].cost</c>).</summary>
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

        // 6. weapon{} if and only if a weapon.
        bool weapon = item.Category == ItemCategory.Weapon;
        if (weapon != item.Weapon is not null)
        {
            return ("weapon", weapon
                ? "a weapon has a weapon block."
                : $"only a weapon has a weapon block; this item is a {category}.");
        }

        // 7. no chassis-fact tag on a weapon or focus item (W 10.2).
        if (item.Category is ItemCategory.Weapon or ItemCategory.Focus)
        {
            foreach (var tag in tags)
            {
                if (ChassisTags.Contains(tag, StringComparer.Ordinal))
                {
                    return ("tags", $"\"{tag}\" is a chassis fact, a field of the weapon block, never a tag (W 10.2).");
                }
            }
        }

        if (item.Weapon is { } w)
        {
            // 8. twoHand if and only if twoHanded; mainHand otherwise.
            var slot = w.Hands == WeaponHands.TwoHanded ? EquipSlot.TwoHand : EquipSlot.MainHand;
            if (item.Slot != slot)
            {
                return ("equip.slot", $"a {Lower(w.Hands)} weapon has the slot {Lower(slot)}, not {Lower(item.Slot)}.");
            }

            // 9. never light and two-handed.
            if (w.Light && w.Hands == WeaponHands.TwoHanded)
            {
                return ("weapon.light", "a two-handed weapon is never light.");
            }
        }

        // 10. armour{} if and only if armour.
        bool armour = item.Category == ItemCategory.Armour;
        if (armour != item.Armour is not null)
        {
            return ("armour", armour
                ? "armour has an armour block."
                : $"only armour has an armour block; this item is a {category}.");
        }

        // 11. shield{} if and only if a shield.
        bool shield = item.Category == ItemCategory.Shield;
        if (shield != item.Shield is not null)
        {
            return ("shield", shield
                ? "a shield has a shield block."
                : $"only a shield has a shield block; this item is a {category}.");
        }

        // 12. use{} if and only if a potion. Last, so that no rule above changes the field it refuses at.
        return UseProblem(item);
    }

    private static (string Field, string Message)? UseProblem(ItemDefinition item)
    {
        bool potion = item.Kind == ConsumableKind.Potion;
        if (potion != item.Use is not null)
        {
            return ("use", potion ? "a potion has a use block." : "only a potion has a use block.");
        }

        if (item.Use is not { } use)
        {
            return null;
        }

        if (!InventoryTuning.ConsumableKeys.Contains(use.Effect.PermilleKey, StringComparer.Ordinal))
        {
            return ("use.effect.permille", $"\"{use.Effect.PermilleKey}\" is not a consumables key of {InventoryKind.File}.");
        }

        if (use.Targets.IsDefault || use.Targets.Length != 1)
        {
            return ("use.targets", "a use has exactly one target.");
        }

        // The engine charges the bonus action, so no other cost may be written.
        if (use.Targets[0].Cost != CostKind.Bonus)
        {
            return ("use.targets[0].cost", $"a potion costs the bonus action, not {Lower(use.Targets[0].Cost)}.");
        }

        return null;
    }

    private static bool SlotFits(ItemCategory category, EquipSlot slot) => category switch
    {
        ItemCategory.Weapon => slot is EquipSlot.MainHand or EquipSlot.TwoHand,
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
