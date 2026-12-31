using Dungeon.Core.Combat;

namespace Dungeon.Core.AbilityModel;

/// <summary>
/// The move chosen in place of a Technique's push (M1-21c; VG 7.6, Pivot): <paramref name="Kind"/> is
/// <see cref="ForcedKind.Pull"/> or <see cref="ForcedKind.Shift"/>, and <paramref name="End"/> is the square a shift ends
/// on, null for a pull. <see cref="WeaponAttack.StepTenOf"/> puts it in the place of the part marked
/// <see cref="ForcedPart.TechniquePush"/>; <see cref="ForcedMovement.Plan"/> reads the end. No move at all is the push.
/// </summary>
internal sealed record TechniqueMove(ForcedKind Kind, GridPos? End = null)
{
    /// <summary>The squares a shift goes (VG 7.6): 1. A pull goes as far as the push would.</summary>
    internal const int ShiftSquares = 1;
}
