using System;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Effects;

namespace Dungeon.Core.Items;

/// <summary>
/// The training query (M1-16b-1 plan, WA-17, ruling 2). Training is derived from the weapon family and never stored on a
/// unit, an item or the save. <c>WeaponAttack.Plan</c> reads it (M1-16b-2): an untrained attack drops proficiency.
/// </summary>
public static class Training
{
    /// <summary>
    /// Whether <paramref name="unit"/> is trained in <paramref name="family"/> (W 20.1; ruling 2, WA-15). A unit
    /// listed in <see cref="RulesContext.UntrainedUnits"/> (a test-only seam, which outranks the class) is untrained in
    /// every family. Otherwise its class record decides simple and martial families (M1-19b;
    /// <see cref="ClassDefinition.SimpleWeapons"/>, <see cref="ClassDefinition.MartialWeapons"/>), a unit without a class is
    /// trained in both until M1-22 brings the monsters' data, and no unit is trained in an exotic one (W 10.2).
    /// <c>natural.*</c> attacks have no family: <c>WeaponAttack.Plan</c> (M1-16b-2, ruling 1) answers them trained without
    /// calling this, even for a unit in that seam, while a monster profile's item attack asks it as any weapon does. Throws
    /// <see cref="ArgumentException"/> for a unit not in the state or a family with no training (a focus family), and
    /// <see cref="InvalidOperationException"/> for a class id that names no record (<see cref="Classes.Of"/>).
    /// <c>WeaponAttack.Plan</c> asks it for a weapon, reach, throw, launcher or haft attack; an improvised blow is never
    /// trained and an unarmed strike always is.
    /// </summary>
    public static bool IsTrained(RulesContext rules, GameState s, UnitId unit, FamilyDefinition family)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(family);
        var found = s.FindUnit(unit) ?? throw new ArgumentException($"Unit {unit.Value} is not in the state.", nameof(unit));
        if (rules.UntrainedUnits.Contains(unit))
        {
            return false;
        }

        var held = Classes.Of(rules, found);
        return family.Training switch
        {
            WeaponTraining.Simple => held is null || held.SimpleWeapons == WeaponTrainingScope.All,
            WeaponTraining.Martial => held is null || held.MartialWeapons == WeaponTrainingScope.All,
            WeaponTraining.Exotic => false,
            null => throw new ArgumentException($"Family {family.Id} has no training.", nameof(family)),
            _ => throw new ArgumentOutOfRangeException(nameof(family), family.Training, "Unknown weapon training."),
        };
    }
}
