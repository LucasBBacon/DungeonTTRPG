using System;
using System.Collections.Immutable;
using System.Linq;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;

namespace Dungeon.Core.AbilityModel;

/// <summary>
/// How a taken Technique's push may move the target instead (M1-21c; VG 7.6, Pivot), read from the talent's record: the
/// options of a <see cref="DecisionKind.OnHitTalent"/> decision and the move each stands for. <see cref="Push"/> is the push
/// itself, <see cref="Pull"/> a pull as far as it, and from <see cref="FirstShift"/> on a shift to the square at that place
/// among the 8 around the user (<see cref="ForcedMovement.Neighbours"/>). Pure; draws nothing.
/// </summary>
internal static class PushChoice
{
    /// <summary>The option that leaves the push as it is; always listed.</summary>
    internal const int Push = 0;

    /// <summary>The option that pulls the target in place of the push.</summary>
    internal const int Pull = 1;

    /// <summary>The option that shifts the target to the first square around the user; the next squares follow it.</summary>
    internal const int FirstShift = 2;

    /// <summary>
    /// The first talent of <paramref name="unit"/> that changes how <paramref name="charge"/> moves the target, or null: it
    /// modifies the option whose ability is <paramref name="charge"/>, and its kinds name a pull or a shift. Throws as
    /// <see cref="Classes.Picks"/> does for a unit that has talents.
    /// </summary>
    internal static TalentDefinition? TalentOn(RulesContext rules, Unit unit, AbilityDefinition charge)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(unit);
        ArgumentNullException.ThrowIfNull(charge);
        if (unit.Class is not { Talents.IsEmpty: false })
        {
            return null;
        }

        return Classes.Picks(rules, unit).Talents.FirstOrDefault(
            t => t.Modifies is { } id && rules.FindOption(id) is { } option
                && string.Equals(option.Ability, charge.Id, StringComparison.Ordinal)
                && (Names(t, ForcedKind.Pull) || Names(t, ForcedKind.Shift)));
    }

    /// <summary>
    /// The options <paramref name="talent"/> gives the hit of <paramref name="user"/> on <paramref name="target"/> that has
    /// taken <paramref name="charge"/>, ascending: <see cref="Push"/>, then each move that the talent's kinds name and that acts.
    /// A move acts when the charge's marked part contributes to the step-10 plan that the landing would make with it on
    /// <paramref name="s"/> (<see cref="WeaponAttack.StepTenOf"/>, so without the weapon's own Push), and the target then
    /// moves or collides. <paramref name="ability"/> is the record the hit is made with: a Cleave's has no push of its own.
    /// </summary>
    internal static ImmutableArray<int> Options(
        RulesContext rules, GameState s, UnitId user, UnitId target, AbilityDefinition ability, AttackPlan plan,
        AbilityDefinition charge, TalentDefinition talent)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(talent);
        var source = s.FindUnit(user)!.Pos;
        int end = FirstShift + ForcedMovement.Neighbours(source).Length;
        var options = ImmutableArray.CreateBuilder<int>();
        options.Add(Push);
        for (int option = Pull; option < end; option++)
        {
            var move = MoveOf(source, option)!;
            if (Names(talent, move.Kind) && Acts(rules, s, user, target, ability, plan, charge, move))
            {
                options.Add(option);
            }
        }

        return options.ToImmutable();
    }

    /// <summary>
    /// The move that <paramref name="option"/> stands for, for a user at <paramref name="source"/>: null for
    /// <see cref="Push"/>, else the pull, or the shift with its end square.
    /// </summary>
    internal static TechniqueMove? MoveOf(GridPos source, int option) => option switch
    {
        Push => null,
        Pull => new TechniqueMove(ForcedKind.Pull),
        _ => new TechniqueMove(ForcedKind.Shift, ForcedMovement.Neighbours(source)[option - FirstShift]),
    };

    // Whether the talent's record names a move of `kind`, a pull or a shift.
    private static bool Names(TalentDefinition talent, ForcedKind kind) =>
        talent.EffectKinds.Contains(kind == ForcedKind.Pull ? ClassEffectKinds.Pull : ClassEffectKinds.Shift, StringComparer.Ordinal);

    // Whether `move` in the place of the charge's push would do anything: see Options.
    private static bool Acts(
        RulesContext rules, GameState s, UnitId user, UnitId target, AbilityDefinition ability, AttackPlan plan,
        AbilityDefinition charge, TechniqueMove move)
    {
        var parts = WeaponAttack.StepTenOf(rules, s, user, target, ability, plan, charge, move).Parts;
        return Resolution.ForcedPlanOf(rules, s, user, parts, target, move.End) is { } forced
            && forced.Contributing.Any(part => part.TechniquePush)
            && (!forced.Path.IsEmpty || forced.Collides);
    }
}
