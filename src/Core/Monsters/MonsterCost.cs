using System;

namespace Dungeon.Core.MonsterModel;

/// <summary>What a monster costs of its room's budget (ENM 10.1).</summary>
public static class MonsterCost
{
    // ENM 7.1: a minion costs a third of its level cost, rounded down, and at least 2.
    private const int MinionDivisor = 3;
    private const int MinionLeast = 2;

    /// <summary>
    /// What a monster of <paramref name="level"/> and <paramref name="rank"/> costs in a room of <paramref name="roomLevel"/>:
    /// the level cost of <paramref name="tuning"/> at the one level less the other, and for a minion a third of that, rounded
    /// down, but at least 2 (ENM 7.1, 10.1). Throws <see cref="ArgumentOutOfRangeException"/> for levels more than
    /// <see cref="MonsterTuning.MaxCostSpan"/> apart, and for an elite (M2-10) or a boss (M1-24), which have no cost here yet.
    /// </summary>
    public static int Of(MonsterTuning tuning, int level, UnitRank rank, int roomLevel)
    {
        ArgumentNullException.ThrowIfNull(tuning);
        long difference = (long)level - roomLevel;
        if (difference < -MonsterTuning.MaxCostSpan || difference > MonsterTuning.MaxCostSpan)
        {
            throw new ArgumentOutOfRangeException(
                nameof(level),
                level,
                $"A monster's level is at most {MonsterTuning.MaxCostSpan} from its room's, which is {roomLevel}.");
        }

        int cost = tuning.LevelCost[(int)difference + MonsterTuning.MaxCostSpan];
        return rank switch
        {
            UnitRank.Minion => Math.Max(MinionLeast, IntMath.FloorDiv(cost, MinionDivisor)),
            UnitRank.Standard => cost,
            _ => throw new ArgumentOutOfRangeException(nameof(rank), rank, "Only a minion and a standard monster have a cost by level."),
        };
    }
}
