using System;
using System.Collections.Immutable;

namespace Dungeon.Core.Items;

/// <summary>
/// The facts W 21.1 rules 10 and 11 read from a weapon property (W 18). Property records do not exist yet (open decision
/// D-28, the property-engine step), so these are fixture facts: the check over real records lands with that step.
/// </summary>
/// <param name="Id">The property's id.</param>
/// <param name="BareNumber">True if the property is a bare number (a flat bonus with no effect kind behind it).</param>
/// <param name="AlwaysOn">True if the property is always on (not a charge, trigger or choice).</param>
/// <param name="EffectKinds">The effect kinds the property declares.</param>
/// <param name="TypeProperty">True if the property is a <c>type</c> property (it changes or adds a damage type).</param>
/// <param name="Quickdraw">True if the property is Quickdraw.</param>
public sealed record PropertyFacts(
    string Id,
    bool BareNumber,
    bool AlwaysOn,
    ImmutableArray<EffectKind> EffectKinds,
    bool TypeProperty,
    bool Quickdraw);

/// <summary>
/// W 21.1 rules 10 and 11 on fixture properties (M1-16a plan call 6b). Each returns the problem, or null when the rule
/// holds. The focus-verb half of rule 10 waits for <c>focusVerb</c> (M2).
/// </summary>
public static class WeaponPropertyRules
{
    /// <summary>
    /// W 21.1 rule 10: <paramref name="property"/> fails when it is a bare number, or when it is always on and declares an
    /// effect kind that the item's verb <paramref name="itemVerb"/> also declares (the copy rule, W 18.1).
    /// </summary>
    public static string? Rule10(PropertyFacts property, VerbDefinition? itemVerb)
    {
        ArgumentNullException.ThrowIfNull(property);
        if (property.BareNumber)
        {
            return $"the property \"{property.Id}\" is a bare number (W 21.1 rule 10).";
        }

        if (property.AlwaysOn && itemVerb is not null)
        {
            foreach (var kind in property.EffectKinds)
            {
                if (itemVerb.EffectKinds.Contains(kind))
                {
                    return $"the always-on property \"{property.Id}\" declares {kind}, which the item's verb \"{itemVerb.Id}\" also declares (W 21.1 rule 10).";
                }
            }
        }

        return null;
    }

    /// <summary>
    /// W 21.1 rule 11: the properties <paramref name="itemProperties"/> of one item fail when Quickdraw shares the item with a
    /// <c>type</c> property (sets are checked at equip time, W 18.1).
    /// </summary>
    public static string? Rule11(ImmutableArray<PropertyFacts> itemProperties)
    {
        for (int q = 0; q < itemProperties.Length; q++)
        {
            if (!itemProperties[q].Quickdraw)
            {
                continue;
            }

            for (int t = 0; t < itemProperties.Length; t++)
            {
                if (t != q && itemProperties[t].TypeProperty)
                {
                    return $"Quickdraw (\"{itemProperties[q].Id}\") shares an item with the type property \"{itemProperties[t].Id}\" (W 21.1 rule 11).";
                }
            }
        }

        return null;
    }
}
