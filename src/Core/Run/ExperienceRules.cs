using System;
using System.Collections.Immutable;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Stats;

namespace Dungeon.Core;

/// <summary>
/// What a foe is worth (M1-21f; ENM 16): <paramref name="Nominal"/>, its part of its group's experience before any scaling, 0
/// to <see cref="ExperienceRules.Boss"/>, and <paramref name="ExpectedTenths"/>, the level that its group's room expects, in
/// tenths, <see cref="ExperienceRules.MinTenths"/> to <see cref="ExperienceRules.MaxTenths"/>.
/// </summary>
public sealed record ExperienceShare(int Nominal, int ExpectedTenths);

/// <summary>
/// The <see cref="ExperienceShare"/> of a foe that has left the state and is not yet paid for (M1-21f):
/// <paramref name="Member"/> is the foe, and the other two are its share's.
/// </summary>
public readonly record struct BankedShare(UnitId Member, int Nominal, int ExpectedTenths);

/// <summary>
/// The numbers of experience (M1-21f; ENM 16, 3.1): how a group's experience is split into its members' shares, what a share
/// pays a hero of a level, and the level a total gives. Pure integer rules; no state and no content.
/// </summary>
public static class ExperienceRules
{
    /// <summary>What a patrol is worth (ENM 16).</summary>
    public const int Patrol = 70;

    /// <summary>What a guard post is worth (ENM 16).</summary>
    public const int GuardPost = 100;

    /// <summary>What a lair is worth (ENM 16).</summary>
    public const int Lair = 140;

    /// <summary>What an elite room is worth (ENM 16).</summary>
    public const int EliteRoom = 160;

    /// <summary>
    /// What a boss room is worth, its escort included (ENM 16): the most any group is in M1, and so the most a share can be. A
    /// trimmed floor 4 pays 300 (RT-7; M2-19).
    /// </summary>
    public const int Boss = 200;

    /// <summary>What each of the levels 2 to 9 costs (ENM 16). Level 10's price comes with levels past 3 (M2-04).</summary>
    public const int PerLevel = 270;

    /// <summary>The lowest level a room expects, in tenths.</summary>
    public const int MinTenths = 10;

    /// <summary>The highest level a room expects, in tenths.</summary>
    public const int MaxTenths = 10 * UnitStats.MaxLevel;

    /// <summary>The total that the Forecourt Top-up raises a hero to (RS 9.4): what level 3 takes.</summary>
    public const int ForecourtTotal = 540;

    /// <summary>
    /// Splits <paramref name="band"/>, the group's experience, over its members by <paramref name="costs"/>, their frozen costs
    /// in unit order (ENM 16): each gets <c>FloorDiv(band × cost, all costs)</c>, and the member with the highest cost, the
    /// first of them on a tie, gets the whole remainder too. The shares stand in the order of the costs and add up to
    /// <paramref name="band"/>. Throws <see cref="ArgumentException"/> for no members and
    /// <see cref="ArgumentOutOfRangeException"/> for a negative band or a cost below 1.
    /// </summary>
    public static ImmutableArray<int> Split(int band, ImmutableArray<int> costs)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(band);
        if (costs.IsDefaultOrEmpty)
        {
            throw new ArgumentException("A group has at least one member.", nameof(costs));
        }

        long total = 0;
        int highest = 0;
        for (int i = 0; i < costs.Length; i++)
        {
            if (costs[i] < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(costs), costs[i], "A member's cost is at least 1.");
            }

            total = checked(total + costs[i]);
            highest = costs[i] > costs[highest] ? i : highest;
        }

        var shares = ImmutableArray.CreateBuilder<int>(costs.Length);
        int given = 0;
        foreach (int cost in costs)
        {
            int share = (int)IntMath.FloorDiv(checked((long)band * cost), total);
            shares.Add(share);
            given += share;
        }

        shares[highest] += band - given;
        return shares.MoveToImmutable();
    }

    /// <summary>
    /// The percent of a share that a hero of <paramref name="heroLevel"/> is paid (ENM 3.1, 16):
    /// <c>100 − FloorDiv(25 × (10 × heroLevel − expectedTenths), 10)</c>, held to 50 to 150.
    /// <paramref name="expectedTenths"/> is the level that the group's room expects, in tenths.
    /// </summary>
    public static int Percent(int heroLevel, int expectedTenths) =>
        Math.Clamp(100 - IntMath.FloorDiv(checked(25 * (checked(10 * heroLevel) - expectedTenths)), 10), 50, 150);

    /// <summary>What a share of <paramref name="nominal"/> pays at <paramref name="percent"/>, rounded down (ENM 3.1).</summary>
    public static int Scaled(int nominal, int percent) => IntMath.FloorDiv(checked(nominal * percent), 100);

    /// <summary>
    /// The level that <paramref name="experience"/> gives: one more for each <see cref="PerLevel"/>, and no more than
    /// <see cref="ClassLevels.Built"/>. Experience past that is kept and gives no level until more are built. The total is 0 or
    /// more: nothing lowers one in play, and a load refuses a negative one (<see cref="GameState.CheckExperience"/>).
    /// </summary>
    public static int LevelFor(int experience) => Math.Min(ClassLevels.Built, 1 + IntMath.FloorDiv(experience, PerLevel));
}
