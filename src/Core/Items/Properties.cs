using System;
using System.Collections.Immutable;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;

namespace Dungeon.Core.Items;

/// <summary>
/// An item's property records (M1-16e-1 lead's call 1): <see cref="ItemDefinition.Properties"/> read as
/// <see cref="PropertyDefinition"/>s, in the item's listed order, empty for none. Pure; draws nothing. The loader
/// (<see cref="ItemsKind"/>) and <see cref="RulesContext.Create"/> refuse an id naming no record, so every id resolves.
/// </summary>
public static class Properties
{
    /// <summary>The property records of <paramref name="item"/> in <paramref name="rules"/>.</summary>
    public static ImmutableArray<PropertyDefinition> Of(RulesContext rules, ItemDefinition item)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return Of(item, rules.FindProperty);
    }

    /// <summary>The property records of <paramref name="item"/> in <paramref name="content"/>.</summary>
    public static ImmutableArray<PropertyDefinition> Of(ContentSet content, ItemDefinition item)
    {
        ArgumentNullException.ThrowIfNull(content);
        return Of(item, content.Find<PropertyDefinition>);
    }

    /// <summary>
    /// The reach after one <c>reachUp</c> record (M1-16e-1 lead's call 10): <paramref name="reach"/> + 1, at most
    /// <see cref="ReachUp.CapMinReach2"/> on a <paramref name="minReach"/> 2 or more weapon and <see cref="ReachUp.Cap"/>
    /// otherwise, and never below <paramref name="reach"/>.
    /// </summary>
    public static int RaiseReach(int minReach, int reach, ReachUp up)
    {
        ArgumentNullException.ThrowIfNull(up);
        return Math.Max(reach, Math.Min(checked(reach + 1), minReach >= 2 ? up.CapMinReach2 : up.Cap));
    }

    /// <summary>
    /// The effective <c>(minReach, reach)</c> of <paramref name="weapon"/> holding <paramref name="properties"/>: null for
    /// a weapon with no reach (a launcher); else the base <c>(minReach ?? 1, reach)</c> raised by each
    /// <see cref="PropertyDefinition.ReachUp"/> in listed order (<see cref="RaiseReach"/>).
    /// </summary>
    public static (int Min, int Max)? Reach(WeaponDefinition weapon, ImmutableArray<PropertyDefinition> properties)
    {
        ArgumentNullException.ThrowIfNull(weapon);
        if (weapon.Reach is not { } reach)
        {
            return null;
        }

        int minReach = weapon.MinReach ?? 1;
        foreach (var property in properties)
        {
            if (property.ReachUp is { } up)
            {
                reach = RaiseReach(minReach, reach, up);
            }
        }

        return (minReach, reach);
    }

    private static ImmutableArray<PropertyDefinition> Of(ItemDefinition item, Func<string, PropertyDefinition?> find)
    {
        ArgumentNullException.ThrowIfNull(item);
        var ids = item.Properties;
        var result = ImmutableArray.CreateBuilder<PropertyDefinition>(ids.Length);
        foreach (string id in ids)
        {
            result.Add(find(id) ?? throw new InvalidOperationException($"Item \"{item.Id}\" names the unknown property \"{id}\"."));
        }

        return result.MoveToImmutable();
    }
}
