using Dungeon.Core.Effects;

namespace Dungeon.Core.Conditions;

/// <summary>
/// The frame a condition is drawn in (CO 15.1; M1-13a plan call 15): square for harmful, round for beneficial, diamond
/// for tokens, and a ring for Steeled, Unyielding and composure.
/// </summary>
public enum ConditionShape
{
    /// <summary>A harmful condition.</summary>
    Square,

    /// <summary>A beneficial condition.</summary>
    Round,

    /// <summary>A token.</summary>
    Diamond,

    /// <summary>Steeled, Unyielding and composure.</summary>
    Ring,
}

/// <summary>
/// One condition instance a unit holds, as the display reads it (<see cref="Queries.HeldConditions"/>): its seq, its
/// condition id (whose name string is <c>&lt;id&gt;.name</c> in <c>strings/en.json</c>), its value, its source and its
/// frame.
/// </summary>
public sealed record HeldConditionView(long Seq, string ConditionId, int Value, EffectSource Source, ConditionShape Shape);
