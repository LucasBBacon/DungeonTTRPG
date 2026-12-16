using System;
using Dungeon.Core.Effects;

namespace Dungeon.Core.Items;

/// <summary>
/// A unit's armour training (AR 7.2): the heaviest category it is trained in. Each step includes the ones below it, so
/// <c>(int)category + 1</c> is the step that covers an <see cref="ArmourCategory"/>.
/// </summary>
public enum ArmourTraining
{
    /// <summary>Trained in no armour.</summary>
    None,

    /// <summary>Trained in light armour.</summary>
    Light,

    /// <summary>Trained in light and medium armour.</summary>
    Medium,

    /// <summary>Trained in every armour category.</summary>
    Heavy,
}

/// <summary>
/// One entry of the armour training seam (M1-17b lead's call 5; AR 7.2): <paramref name="Unit"/>'s armour training and
/// whether it is trained in shields. A unit with no entry is <c>(Heavy, true)</c>.
/// </summary>
public sealed record UnitArmourTraining(UnitId Unit, ArmourTraining Armour, bool Shields);

/// <summary>
/// One entry of the monster and natural armour seam (M1-17b lead's call 10; AR 12.1): what <paramref name="Unit"/> wears
/// and holds for AC. <paramref name="Worn"/> is worn armour (an item with an <see cref="ItemDefinition.Armour"/>
/// sub-record), or <paramref name="NaturalOffset"/> is natural armour (medium value plus the offset, from
/// <see cref="Armour.NaturalOffsetMin"/> to <see cref="Armour.NaturalOffsetMax"/>), at most one of the two;
/// <paramref name="Shield"/> is a held shield (an item with a <see cref="ItemDefinition.Shield"/> sub-record). An entry
/// decides alone: the unit's inventory is not read. No <c>metal</c> until M1-22, which replaces the seam with data.
/// </summary>
public sealed record MonsterArmour(UnitId Unit, ItemDefinition? Worn, int? NaturalOffset, ItemDefinition? Shield);

/// <summary>
/// The armour queries (M1-17b). Training is derived, never stored on a unit, an item or the save: it is read from the
/// <see cref="RulesContext.ArmourTrainings"/> seam, which M1-19 (the class <c>armourTraining</c>) and M1-22 (loadouts)
/// replace with data. Never ask <see cref="Training.IsTrained"/> for armour or shields: it throws for a family with no
/// weapon training.
/// </summary>
public static class Armour
{
    /// <summary>The lowest natural armour offset (AR 12.1).</summary>
    public const int NaturalOffsetMin = -3;

    /// <summary>The highest natural armour offset (AR 12.1).</summary>
    public const int NaturalOffsetMax = 2;

    /// <summary>
    /// <paramref name="unit"/>'s armour training and shield training (AR 7.2): its <see cref="RulesContext.ArmourTrainings"/>
    /// entry, else <c>(Heavy, true)</c> for every unit, party or enemy, until M1-19 ("monsters are trained in their
    /// loadouts", settled). The weapon seam <see cref="RulesContext.UntrainedUnits"/> is not read. Throws
    /// <see cref="ArgumentException"/> for a unit not in the state.
    /// </summary>
    public static (ArmourTraining Armour, bool Shields) TrainingOf(RulesContext rules, GameState s, UnitId unit)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        _ = s.FindUnit(unit) ?? throw new ArgumentException($"Unit {unit.Value} is not in the state.", nameof(unit));
        foreach (var entry in rules.ArmourTrainings)
        {
            if (entry.Unit == unit)
            {
                return (entry.Armour, entry.Shields);
            }
        }

        return (ArmourTraining.Heavy, true);
    }

    /// <summary>Whether <paramref name="unit"/> is trained in armour of <paramref name="category"/> (AR 7.2).</summary>
    public static bool IsTrained(RulesContext rules, GameState s, UnitId unit, ArmourCategory category) =>
        (int)TrainingOf(rules, s, unit).Armour >= checked((int)category + 1);

    /// <summary>Whether <paramref name="unit"/> is trained in shields (AR 7.2's <c>shields</c> boolean).</summary>
    public static bool IsShieldTrained(RulesContext rules, GameState s, UnitId unit) => TrainingOf(rules, s, unit).Shields;

    /// <summary>
    /// The training half of AR 16.3's <c>CanWear</c> (AR-33): <see cref="CommandError.Untrained"/> for armour whose
    /// category <paramref name="unit"/> is not trained in, or a shield when it lacks shield training; otherwise, and for
    /// any item that is neither armour nor a shield, <see cref="CommandError.None"/>. No slot parameter until M2: the slot
    /// only feeds <see cref="CommandError.LocationOccupied"/> (worn pieces, M2; lead's call 8). Throws
    /// <see cref="ArgumentException"/> for a unit not in the state.
    /// </summary>
    public static CommandError CanWear(RulesContext rules, GameState s, UnitId unit, ItemDefinition item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var (armour, shields) = TrainingOf(rules, s, unit);
        if (item.Armour is { } worn)
        {
            return (int)armour >= checked((int)worn.Category + 1) ? CommandError.None : CommandError.Untrained;
        }

        if (item.Shield is not null)
        {
            return shields ? CommandError.None : CommandError.Untrained;
        }

        return CommandError.None;
    }
}
