using System;
using System.Collections.Immutable;

namespace Dungeon.Core.Items;

/// <summary>
/// The facts W 21.1 rules 10 and 11 read from a weapon property (W 18), taken from its record by <see cref="From"/>
/// (M1-16e-1 Task 4). A bare number has no fact: the strict property record has no to-hit, damage or AC key, so it cannot
/// be written (M1-16e-1 lead's call 4).
/// </summary>
/// <param name="Id">The property's id.</param>
/// <param name="AlwaysOn">
/// True if the property is always on: it has no <c>charge</c> test tag (M1-16e-1 lead's call 6) and no window (M1-17d-1
/// owner answer Q-W). A window is refused on every weapon table, so for a weapon property this is "no charge tag".
/// </param>
/// <param name="EffectKinds">The effect kinds the property declares.</param>
/// <param name="TypeProperty">True if the property is a <c>type</c> property (it changes or adds a damage type).</param>
/// <param name="Quickdraw">True if the property is Quickdraw.</param>
public sealed record PropertyFacts(
    string Id,
    bool AlwaysOn,
    ImmutableArray<EffectKind> EffectKinds,
    bool TypeProperty,
    bool Quickdraw)
{
    /// <summary>The facts of the property record <paramref name="p"/>.</summary>
    public static PropertyFacts From(PropertyDefinition p)
    {
        ArgumentNullException.ThrowIfNull(p);
        return new PropertyFacts(
            p.Id,
            !p.Test.Contains(PropertyTest.Charge) && p.Window is null,
            p.EffectKinds,
            p.Test.Contains(PropertyTest.Type),
            string.Equals(p.Id, PropertyRules.QuickdrawId, StringComparison.Ordinal));
    }
}

/// <summary>
/// W 21.1 rules 10 and 11 on <see cref="PropertyFacts"/> (M1-16a plan call 6b), run on the property records by
/// <c>content.W211.PropertyCopy</c> and <c>content.W211.QuickdrawType</c> (M1-16e-1 Task 4). Each returns the problem, or
/// null when the rule holds. The focus-verb half of rule 10 waits for <c>focusVerb</c> (M2).
/// </summary>
public static class WeaponPropertyRules
{
    /// <summary>
    /// W 21.1 rule 10, the copy half: <paramref name="property"/> fails when it is always on and declares an effect kind that
    /// the item's verb <paramref name="itemVerb"/> also declares (W 18.1). The bare-number half is a load refusal. A null
    /// verb passes.
    /// </summary>
    public static string? Rule10(PropertyFacts property, VerbDefinition? itemVerb)
    {
        ArgumentNullException.ThrowIfNull(property);
        return itemVerb is null ? null : Rule10(property, itemVerb.Id, itemVerb.EffectKinds, "W 21.1 rule 10");
    }

    /// <summary>
    /// The copy rule over any carrier verb (W 18.1; AR 8.1 rule 8 extends it to the armour verbs, M1-17d-1 lead's call 8):
    /// <paramref name="property"/> fails when it is always on and declares one of <paramref name="verbKinds"/>, the
    /// effect kinds of the item's verb <paramref name="verbId"/>. The problem cites <paramref name="rule"/>.
    /// </summary>
    public static string? Rule10(PropertyFacts property, string verbId, ImmutableArray<EffectKind> verbKinds, string rule)
    {
        ArgumentNullException.ThrowIfNull(property);
        if (property.AlwaysOn)
        {
            foreach (var kind in property.EffectKinds)
            {
                if (verbKinds.Contains(kind))
                {
                    return $"the always-on property \"{property.Id}\" declares {kind}, which the item's verb \"{verbId}\" also declares ({rule}).";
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
