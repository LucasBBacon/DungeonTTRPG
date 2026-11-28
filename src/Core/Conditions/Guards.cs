namespace Dungeon.Core.Conditions;

/// <summary>
/// The CO 6.6 / 7.2 / 12.3 guards (M1-12b plan call 14). Task 4 holds the one reading of "hard" that every reader shares;
/// the pipeline's step-2 guards arrive with Task 5.
/// </summary>
internal static class Guards
{
    /// <summary>
    /// True when <paramref name="c"/>, an instance of <paramref name="d"/>, counts as hard control: its definition is
    /// hard, or the instance is marked hard for its lifetime (a composite lockout; CO 6.6). The Steeled grant, the
    /// lost-turn check, owner ruling 2's end at Unyielding and the own-turn stamp all read this.
    /// </summary>
    internal static bool IsHardLike(ConditionDefinition d, ConditionState c) => d.IsHard || c.MarkedHard;
}
