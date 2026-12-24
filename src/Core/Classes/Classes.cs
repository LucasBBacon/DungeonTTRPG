using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;

namespace Dungeon.Core.ClassModel;

/// <summary>What a unit's class gives it, read from the class record and never stored (M1-19b; CL 7.3, 12.1).</summary>
public static class Classes
{
    /// <summary>
    /// The class record of <paramref name="unit"/>, or null for a unit without a class. Loading a state does not check the
    /// class id against the rules, so an id that names no class record throws <see cref="InvalidOperationException"/> here,
    /// naming the unit and the class.
    /// </summary>
    public static ClassDefinition? Of(RulesContext rules, Unit unit)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(unit);
        return unit.Class is { } held
            ? rules.FindClass(held.Id) ?? throw new InvalidOperationException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Unit {unit.Id.Value} has class \"{held.Id}\", which names no class record."))
            : null;
    }

    /// <summary>
    /// The ids of the abilities <paramref name="held"/> grants up to and including <paramref name="level"/>, ordinal-sorted;
    /// distinct, since a class record may not grant an ability twice.
    /// </summary>
    public static ImmutableArray<string> GrantsThrough(ClassDefinition held, int level)
    {
        ArgumentNullException.ThrowIfNull(held);
        return
        [
            .. held.Grants
                .Where(row => row.Level <= level)
                .SelectMany(row => row.Abilities)
                .Order(StringComparer.Ordinal),
        ];
    }

    /// <summary>
    /// The maximum of the content pool <paramref name="pool"/> for <paramref name="unit"/>: the record's entry for the
    /// unit's level when its class lists the pool, and 0 when it does not or the unit has no class.
    /// </summary>
    internal static long PoolMax(RulesContext rules, Unit unit, PoolRecord pool) =>
        Of(rules, unit) is { } held && held.Pools.Contains(pool.Id, StringComparer.Ordinal)
            ? pool.MaxAt(unit.Stats.Level)
            : 0;
}
