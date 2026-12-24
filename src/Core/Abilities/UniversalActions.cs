using System;
using System.Collections.Immutable;

namespace Dungeon.Core.AbilityModel;

/// <summary>
/// The closed list of the abilities that every class may grant without a link (CL 12.1): the <c>act.*</c> records and the
/// opportunity attack. Any other ability a class grants is one of its features' or options', and
/// <c>content.CL122.UnlinkedClassGrant</c> asks for the link.
/// </summary>
public static class UniversalActions
{
    /// <summary>The ids, ordinal.</summary>
    public static ImmutableArray<string> Ids { get; } =
        [
            "act.attack",
            "act.dash",
            "act.disengage",
            "act.dodge",
            "act.drop_prone",
            "act.frighten",
            "act.grapple",
            "act.hide",
            "act.offhand",
            "act.rally",
            "act.search",
            "act.shove",
            "act.shove_prone",
            "react.opportunity",
        ];

    /// <summary>True if <paramref name="id"/> is a universal action.</summary>
    public static bool Contains(string id) => ImmutableArray.BinarySearch(Ids, id, StringComparer.Ordinal) >= 0;
}
