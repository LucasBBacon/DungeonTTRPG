using Dungeon.Core.Effects;

namespace Dungeon.Core.Combat;

/// <summary>Why a forced move stopped before a square (M1-13b plan call 9).</summary>
public enum StopShortReason
{
    /// <summary>A hazard square (CO 20.2); in M1-13b only the <see cref="RulesContext.StopShortSquares"/> test seam.</summary>
    Hazard,

    /// <summary>An F1 trap trigger square (M1-30).</summary>
    TrapTrigger,

    /// <summary>An arena square while the arena lock holds (M1-35).</summary>
    ArenaLock,
}

/// <summary>
/// The stop-short predicate (M1-13b plan call 9): whether a forced move (push, pull, shift or drag follow) stops before a
/// square. CO 10.1 and 18.4: "In M1, pushes and drags stop before hazard squares." The first source that applies names the
/// reason.
/// </summary>
internal static class StopShort
{
    /// <summary>
    /// The reason <paramref name="moved"/> stops before <paramref name="square"/>, or null if it does not. Pure: reads
    /// <paramref name="rules"/> and <paramref name="s"/>, draws nothing.
    /// </summary>
    internal static StopShortReason? Before(RulesContext rules, GameState s, UnitId moved, GridPos square)
    {
        // The M1-13b test seam: a data-only list on the rules context, reason Hazard.
        foreach (var p in rules.StopShortSquares)
        {
            if (p == square)
            {
                return StopShortReason.Hazard;
            }
        }

        // M1-30: the F1 trap trigger squares plug in here (TrapTrigger), read from s.
        // M1-35: the arena squares for moved's party units while the arena lock holds plug in here (ArenaLock), read
        // from s and moved's faction.
        _ = s;
        _ = moved;
        return null;
    }
}
