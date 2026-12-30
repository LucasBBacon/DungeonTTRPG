using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;

namespace Dungeon.Core.ClassModel;

/// <summary>
/// The records of a unit's picks (M1-21b; CL 7.3, 7.4): its talents, in the order the unit holds them, and its subclass, or null.
/// <see cref="Classes.Picks"/> reads them.
/// </summary>
public sealed record ClassPicks(ImmutableArray<TalentDefinition> Talents, SubclassDefinition? Subclass)
{
    /// <summary>No talent and no subclass.</summary>
    public static ClassPicks None { get; } = new([], null);

    /// <summary>The subclass's features of a level up to and including <paramref name="level"/>, in record order; none without a subclass.</summary>
    public IEnumerable<ClassFeature> FeaturesBy(int level) => Subclass is null ? [] : Subclass.Features.Where(f => f.Level <= level);
}

/// <summary>
/// What a unit's class and its picks give it, read from their records and never stored (M1-19b, M1-21b; CL 7.3, 7.4, 12.1).
/// </summary>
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
    /// The records of the talents and the subclass <paramref name="unit"/> holds; <see cref="ClassPicks.None"/> for a unit
    /// without a class or without picks. Loading a state does not check a pick against the rules, so this does: it throws
    /// <see cref="InvalidOperationException"/>, naming the unit, for a class with no record (<see cref="Of"/>), for a talent
    /// or a subclass that no row of the class's ladder offers by the unit's level, and for more talents than those rows give.
    /// </summary>
    public static ClassPicks Picks(RulesContext rules, Unit unit)
    {
        if (Of(rules, unit) is not { } record || unit.Class is not { } held || (held.Talents.IsEmpty && held.Subclass is null))
        {
            return ClassPicks.None;
        }

        int level = unit.Stats.Level;
        var talentRows = RowsBy(record, level, LadderChoice.Talent);
        foreach (string id in held.Talents)
        {
            NeedOffered(unit, record, talentRows, "talent", id);
        }

        if (held.Talents.Length > talentRows.Length)
        {
            throw new InvalidOperationException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Unit {unit.Id.Value} has {held.Talents.Length} talents; \"{record.Id}\" gives {talentRows.Length} by level {level}."));
        }

        if (held.Subclass is { } subclass)
        {
            NeedOffered(unit, record, RowsBy(record, level, LadderChoice.Subclass), "subclass", subclass);
        }

        // The loader has resolved every option of a ladder, so an offered id names a record.
        return new ClassPicks(
            [.. held.Talents.Select(id => rules.FindTalent(id)!)],
            held.Subclass is { } picked ? rules.FindSubclass(picked)! : null);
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
    /// unit's level when its class lists the pool, or when one of its talents or a feature its subclass has given it by that
    /// level spends it (M1-21b; VG 7.9); otherwise, and for a unit without a class, 0. Throws as <see cref="Picks"/> does.
    /// </summary>
    internal static long PoolMax(RulesContext rules, Unit unit, PoolRecord pool)
    {
        if (Of(rules, unit) is not { } held)
        {
            return 0;
        }

        int level = unit.Stats.Level;
        var picks = Picks(rules, unit);
        return held.Pools.Contains(pool.Id, StringComparer.Ordinal)
            || picks.Talents.Any(t => string.Equals(t.Pool, pool.Id, StringComparison.Ordinal))
            || picks.FeaturesBy(level).Any(f => string.Equals(f.Pool, pool.Id, StringComparison.Ordinal))
            ? pool.MaxAt(level)
            : 0;
    }

    private static ImmutableArray<LadderRow> RowsBy(ClassDefinition record, int level, LadderChoice choice) =>
        [.. record.Ladder.Where(row => row.Level <= level && row.Choice == choice)];

    private static void NeedOffered(Unit unit, ClassDefinition record, ImmutableArray<LadderRow> rows, string kind, string id)
    {
        if (!rows.Any(row => row.Options.Contains(id, StringComparer.Ordinal)))
        {
            throw new InvalidOperationException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Unit {unit.Id.Value} has {kind} \"{id}\", which \"{record.Id}\" does not offer by level {unit.Stats.Level}."));
        }
    }
}
