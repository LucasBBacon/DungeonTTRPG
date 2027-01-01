using System.Collections.Immutable;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>The numbers of experience (M1-21f Task 1; ENM 16, 3.1): the split, the level scaling and the thresholds.</summary>
public class ExperienceRulesTests
{
    [Fact]
    public void The_bands_are_those_of_ENM_16() =>
        Assert.Equal(
            [70, 100, 140, 160, 200],
            new[]
            {
                ExperienceRules.Patrol, ExperienceRules.GuardPost, ExperienceRules.Lair, ExperienceRules.EliteRoom, ExperienceRules.Boss,
            });

    /// <summary>The whole remainder goes to one member: the highest cost, and on a tie the first in unit order.</summary>
    [Theory]
    [InlineData(70, new[] { 30 }, new[] { 70 })]
    [InlineData(100, new[] { 21, 4 }, new[] { 84, 16 })]
    [InlineData(70, new[] { 10, 10, 10 }, new[] { 24, 23, 23 })]
    [InlineData(100, new[] { 7, 7, 7, 7, 7, 7, 7 }, new[] { 16, 14, 14, 14, 14, 14, 14 })]
    [InlineData(100, new[] { 10, 20, 20, 10 }, new[] { 16, 35, 33, 16 })]
    [InlineData(140, new[] { 4, 30, 21 }, new[] { 10, 77, 53 })]
    [InlineData(200, new[] { 1, 1, 1000 }, new[] { 0, 0, 200 })]
    [InlineData(200, new[] { int.MaxValue, int.MaxValue }, new[] { 100, 100 })]
    [InlineData(0, new[] { 3, 5 }, new[] { 0, 0 })]
    public void A_group_is_split_by_cost(int band, int[] costs, int[] shares) =>
        Assert.Equal(shares, ExperienceRules.Split(band, [.. costs]));

    [Fact]
    public void A_split_needs_members_and_costs()
    {
        Assert.Throws<ArgumentException>(() => ExperienceRules.Split(70, []));
        Assert.Throws<ArgumentException>(() => ExperienceRules.Split(70, default));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExperienceRules.Split(70, [5, 0]));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExperienceRules.Split(-1, [5]));
    }

    /// <summary>
    /// Box 1 of M1-21: hero levels 1 to 3 against the levels that floor 1's rooms expect, in tenths (10 at its entry, 27 at its boss:
    /// ENM 6.3). The rooms expect 10, 12, 14, 17, 19, 22, 24 and 27 (n = 8); the row at 20 is none of them and holds the 100%. The
    /// percent is rounded before the share is, and a negative difference rounds toward more.
    /// </summary>
    [Theory]
    [InlineData(1, 10, 84, 100, 84)]
    [InlineData(1, 12, 84, 105, 88)]
    [InlineData(1, 12, 16, 105, 16)]
    [InlineData(1, 17, 84, 118, 99)]
    [InlineData(1, 27, 200, 143, 286)]
    [InlineData(2, 12, 84, 80, 67)]
    [InlineData(2, 17, 70, 93, 65)]
    [InlineData(2, 20, 84, 100, 84)]
    [InlineData(2, 22, 84, 105, 88)]
    [InlineData(2, 22, 16, 105, 16)]
    [InlineData(2, 27, 200, 118, 236)]
    [InlineData(3, 10, 84, 50, 42)]
    [InlineData(3, 12, 84, 55, 46)]
    [InlineData(3, 22, 84, 80, 67)]
    [InlineData(3, 27, 200, 93, 186)]
    public void A_share_is_scaled_by_the_heros_level(int level, int tenths, int nominal, int percent, int paid)
    {
        Assert.Equal(percent, ExperienceRules.Percent(level, tenths));
        Assert.Equal(paid, ExperienceRules.Scaled(nominal, percent));
    }

    /// <summary>The clamp never acts at levels 1 to 3 on floor 1, so rows from elsewhere hold it.</summary>
    [Theory]
    [InlineData(4, 10, 50)]
    [InlineData(12, 10, 50)]
    [InlineData(1, 29, 148)]
    [InlineData(1, 30, 150)]
    [InlineData(1, 31, 150)]
    [InlineData(1, 120, 150)]
    public void The_percent_is_50_to_150(int level, int tenths, int percent) =>
        Assert.Equal(percent, ExperienceRules.Percent(level, tenths));

    [Theory]
    [InlineData(0, 1)]
    [InlineData(269, 1)]
    [InlineData(270, 2)]
    [InlineData(539, 2)]
    [InlineData(540, 3)]
    [InlineData(809, 3)]
    [InlineData(810, 3)]
    [InlineData(int.MaxValue, 3)]
    public void A_level_costs_270_and_the_built_levels_end_it(int experience, int level) =>
        Assert.Equal(level, ExperienceRules.LevelFor(experience));
}
