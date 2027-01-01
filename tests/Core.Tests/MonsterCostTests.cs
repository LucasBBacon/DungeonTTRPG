using System.Collections.Immutable;
using Dungeon.Core.Effects;
using Dungeon.Core.MonsterModel;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-22a Task 7: what a monster costs (ENM 7.1, 10.1), and how the Kennel Wood's groups split their experience by it (ENM 16).
/// </summary>
public class MonsterCostTests
{
    private static readonly RulesContext Rules = RulesContext.Create(ItemFixtures.Repository());
    private static readonly MonsterTuning Tuning = Rules.MonsterTuning!;

    [Theory]
    [InlineData(-3, 4, 2)]
    [InlineData(-2, 5, 2)]
    [InlineData(-1, 7, 2)]
    [InlineData(0, 10, 3)]
    [InlineData(1, 14, 4)]
    [InlineData(2, 20, 6)]
    [InlineData(3, 28, 9)]
    public void The_cost_follows_the_level_against_the_rooms(int difference, int standard, int minion)
    {
        foreach (int room in new[] { 3, 6 })
        {
            Assert.Equal(
                (standard, minion),
                (Cost(UnitRank.Standard), Cost(UnitRank.Minion)));

            int Cost(UnitRank rank) => MonsterCost.Of(Tuning, room + difference, rank, room);
        }
    }

    [Theory]
    [InlineData(4, UnitRank.Standard, 0)]
    [InlineData(0, UnitRank.Standard, 4)]
    [InlineData(4, UnitRank.Minion, 0)]
    public void A_level_more_than_3_from_the_rooms_has_no_cost(int level, UnitRank rank, int room)
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => MonsterCost.Of(Tuning, level, rank, room));
        Assert.Equal("level", ex.ParamName);
        Assert.Contains($"at most 3 from its room's, which is {room}.", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A number that is no level is refused by its own name, also where the two are close, or where their difference wraps.
    /// </summary>
    [Theory]
    [InlineData(-1, 0, "level")]
    [InlineData(13, 12, "level")]
    [InlineData(-5, -5, "level")]
    [InlineData(0, -1, "roomLevel")]
    [InlineData(12, 13, "roomLevel")]
    [InlineData(int.MinValue, int.MaxValue, "level")]
    [InlineData(0, int.MinValue, "roomLevel")]
    public void A_number_that_is_no_level_has_no_cost(int level, int room, string names)
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => MonsterCost.Of(Tuning, level, UnitRank.Standard, room));
        Assert.Equal(names, ex.ParamName);
        Assert.Contains("A level is 0 to 12.", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>The rank is looked at first: no level gives an elite or a boss a cost.</summary>
    [Theory]
    [InlineData(UnitRank.Elite, 1)]
    [InlineData(UnitRank.Boss, 1)]
    [InlineData(UnitRank.Elite, 9)]
    public void A_rank_without_a_cost_by_level_throws(UnitRank rank, int level)
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => MonsterCost.Of(Tuning, level, rank, 1));
        Assert.Equal("rank", ex.ParamName);
    }

    /// <summary>A tuning built in code skips the loader, which asks for 7 costs.</summary>
    [Fact]
    public void A_cost_row_of_another_length_throws()
    {
        foreach (var costs in new[] { default, [], Tuning.LevelCost.RemoveAt(6), Tuning.LevelCost.Add(40) })
        {
            var ex = Assert.Throws<ArgumentException>(() => MonsterCost.Of(Tuning with { LevelCost = costs }, 1, UnitRank.Standard, 1));
            Assert.Equal("tuning", ex.ParamName);
            Assert.Contains("there are 7", ex.Message, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// The Kennel Wood's groups (EP 6.17, 7.3; open decisions ruling 3): a patrol, a level 0 Mastiff; the first guard post, a
    /// Huntsman and a Whelp; K1, a Huntsman and a Poacher at room level 2; and the lair, a Mastiff and two Whelps, which costs 16 at
    /// room level 2 and 13 at room level 1, where the Mastiff is level 0.
    /// </summary>
    [Theory]
    [InlineData(ExperienceRules.Patrol, 1, "monster.kennel_mastiff 0", "7", "70")]
    [InlineData(ExperienceRules.GuardPost, 1, "monster.huntsman 1, monster.whelp 0", "10, 2", "84, 16")]
    [InlineData(ExperienceRules.GuardPost, 2, "monster.huntsman 1, monster.poacher 0", "7, 5", "59, 41")]
    [InlineData(ExperienceRules.Lair, 1, "monster.kennel_mastiff 0, monster.whelp 1, monster.whelp 1", "7, 3, 3", "76, 32, 32")]
    [InlineData(ExperienceRules.Lair, 2, "monster.kennel_mastiff 2, monster.whelp 2, monster.whelp 2", "10, 3, 3", "88, 26, 26")]
    public void A_groups_experience_is_split_by_its_costs(int band, int room, string members, string costs, string shares)
    {
        ImmutableArray<int> cost =
        [
            .. members.Split(", ").Select(member =>
            {
                string[] parts = member.Split(' ');
                var monster = Rules.FindMonster(parts[0])!;
                int level = Monsters.At(Rules, monster, int.Parse(parts[1])).Stats.Level; // a level of its shift
                return MonsterCost.Of(Tuning, level, monster.Rank, room);
            }),
        ];
        Assert.Equal(costs, string.Join(", ", cost));
        Assert.Equal(shares, string.Join(", ", ExperienceRules.Split(band, cost)));
    }
}
