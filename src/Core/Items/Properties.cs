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
