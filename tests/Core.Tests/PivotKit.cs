using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using static Dungeon.Core.Tests.TechniqueKit;

namespace Dungeon.Core.Tests;

/// <summary>What the Pivot tests share (M1-21c), on the scenes of <see cref="TechniqueKit"/>.</summary>
internal static class PivotKit
{
    public const string Pivot = "talent.vanguard.pivot";

    /// <summary>
    /// The level-2 Vanguard (unit 1, at (1,1)) with <paramref name="talent"/>, holding <paramref name="charges"/> and no other
    /// Technique.
    /// </summary>
    public static Unit Hero(string? talent, params string[] charges)
    {
        var made = ClassFixtures.Levelled(1, 1, 1, 2, talent);
        return made with
        {
            Abilities = [.. made.Abilities.Except([Hew, Press, Empower]).Concat(charges).Order(StringComparer.Ordinal)],
        };
    }
}
