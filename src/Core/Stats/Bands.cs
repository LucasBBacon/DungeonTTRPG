using System;

namespace Dungeon.Core.Stats;

/// <summary>
/// The level bands band-scaled numbers read (ITEMS 12.4): b1 is levels 0-4, b2 is 5-8, b3 is 9-12.
/// </summary>
public static class Bands
{
    /// <summary>The band index of <paramref name="level"/>: 0 for levels 0-4, 1 for 5-8, 2 for 9-12. Throws outside 0..<see cref="UnitStats.MaxLevel"/>.</summary>
    public static int Of(int level)
    {
        if (level < 0 || level > UnitStats.MaxLevel)
        {
            throw new ArgumentOutOfRangeException(nameof(level), level, "The bands cover levels 0 to 12 (ITEMS 12.4).");
        }

        return level <= 4 ? 0 : level <= 8 ? 1 : 2;
    }
}
