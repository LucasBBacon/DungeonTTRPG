using Dungeon.Core.ClassModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.Fixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// Level-up HP (M1-10 task 2, plan call 13; DH 7.3): the increase in the maximum arrives as current HP, and a level-up
/// never refills anything (AB 6.2).
/// </summary>
public class LevelUpTests
{
    private static readonly TurnBudget UsedBudget = new(2, 1, true, false, true, true);

    // The reference hero (DH 7.1): Slight, Constitution +1, so the maximum is 18 at level 1 and 25 at level 2.
    private static GameState Reference(int level, int hp, int byLevelSpent) =>
        GameState.Create(
            GridMap.Parse("..."),
            [
                U(1, 0, 0) with
                {
                    Stats = Fixtures.Stats with { Level = level, Abilities = new Abilities(0, 0, 1, 0, 0, 0) },
                    Hp = hp,
                    Budget = UsedBudget,
                    Spent = [new PoolSpend("pool.by_level", byLevelSpent)],
                },
            ],
            7);

    [Fact]
    public void A_level_up_adds_the_max_hp_increase_and_leaves_spent_counts_alone()
    {
        var rules = PoolTests.Rules;
        var s = Reference(level: 1, hp: 10, byLevelSpent: 1);
        Assert.Equal(18, HitPoints.Max(rules, s, Hero));

        var up = HitPoints.RaiseLevel(rules, s, Hero, 2);
        var hero = up.FindUnit(Hero)!;
        Assert.Equal(2, hero.Stats.Level);
        Assert.Equal(25, HitPoints.Max(rules, up, Hero));
        Assert.Equal(17, hero.Hp);
        Assert.Equal(1, Pools.Spent(up, Hero, "pool.by_level"));
        Assert.Equal(UsedBudget, hero.Budget);
        Assert.Equal(1, s.FindUnit(Hero)!.Stats.Level);

        // Level 4 -> 5 raises pool.by_level's maximum from 1 to 2: current rises from 0 to 1 with nothing refilled.
        var four = Reference(level: 4, hp: 10, byLevelSpent: 1);
        Assert.Equal(0, Pools.Current(rules, four, Hero, "pool.by_level"));
        var five = HitPoints.RaiseLevel(rules, four, Hero, 5);
        Assert.Equal(1, Pools.Spent(five, Hero, "pool.by_level"));
        Assert.Equal(1, Pools.Current(rules, five, Hero, "pool.by_level"));
        Assert.Equal(UsedBudget, five.FindUnit(Hero)!.Budget);
    }

    [Fact]
    public void A_level_up_over_several_levels_adds_the_whole_increase()
    {
        // Level 1 (18) to 3 (32): Δ 14.
        var up = HitPoints.RaiseLevel(PoolTests.Rules, Reference(level: 1, hp: 10, byLevelSpent: 1), Hero, 3);
        Assert.Equal(24, up.FindUnit(Hero)!.Hp);
    }

    [Fact]
    public void A_level_up_to_a_bad_level_or_an_unknown_unit_throws()
    {
        var rules = PoolTests.Rules;
        var s = Reference(level: 4, hp: 10, byLevelSpent: 1);
        Assert.Throws<ArgumentOutOfRangeException>(() => HitPoints.RaiseLevel(rules, s, Hero, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => HitPoints.RaiseLevel(rules, s, Hero, 13));
        Assert.Throws<ArgumentOutOfRangeException>(() => HitPoints.RaiseLevel(rules, s, Hero, -1));
        Assert.Throws<ArgumentException>(() => HitPoints.RaiseLevel(rules, s, new UnitId(9), 5));
        Assert.Equal(10, HitPoints.RaiseLevel(rules, s, Hero, 4).FindUnit(Hero)!.Hp);
    }

    /// <summary>A unit with a class stops at the built levels (M1-21f; M1-19b's carry), since a load refuses it above them.</summary>
    [Fact]
    public void A_unit_with_a_class_stays_within_the_built_levels()
    {
        var made = ClassFixtures.Created(1, 0, 0);
        var s = GameState.Create(GridMap.Parse("..."), [made], 7, hero: Hero);
        Assert.Equal(41, HitPoints.RaiseLevel(ClassFixtures.Rules, s, Hero, ClassLevels.Built).FindUnit(Hero)!.Hp);
        var ex = Assert.Throws<ArgumentOutOfRangeException>(
            () => HitPoints.RaiseLevel(ClassFixtures.Rules, s, Hero, ClassLevels.Built + 1));
        Assert.Contains("the built class levels end at 3", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// The HP of a level-up ends what a heal ends, and nothing else, and no heal is told of (M1-21f; DH 7.4): Bleeding and a second
    /// condition with the cure go, one without it stays, and so does another unit's Bleeding.
    /// </summary>
    [Fact]
    public void The_hp_of_a_level_up_ends_what_a_heal_ends()
    {
        var s = RestFixtures.Scene();
        foreach (string id in new[] { RestFixtures.Bleeding, RestFixtures.Three, RestFixtures.Sore })
        {
            s = RestFixtures.Hold(s, Hero, id);
        }

        s = RestFixtures.Hold(s, RestFixtures.Ally, RestFixtures.Bleeding);
        var (gained, events, next) = Healing.RaiseLevel(RestFixtures.Rules, s, Hero, 2);

        Assert.Equal((6, 11, 2), (gained, next.FindUnit(Hero)!.Hp, next.FindUnit(Hero)!.Stats.Level));
        Assert.Equal<GameEvent>(
            [
                new ConditionEnded(1, RestFixtures.Bleeding, Hero, ConditionEndReason.Cured),
                new ConditionEnded(3, RestFixtures.Sore, Hero, ConditionEndReason.Cured),
            ],
            events);
        Assert.Equal([(Hero, RestFixtures.Three), (RestFixtures.Ally, RestFixtures.Bleeding)], next.Effects.Select(e => (e.Holder, e.EffectId)));
    }

    /// <summary>A level that gives no HP cures nothing: here the level that the unit has.</summary>
    [Fact]
    public void Without_hp_nothing_is_cured()
    {
        var s = RestFixtures.Hold(RestFixtures.Scene(), Hero, RestFixtures.Bleeding);
        var (gained, events, next) = Healing.RaiseLevel(RestFixtures.Rules, s, Hero, 1);
        Assert.Equal((0, 0, 1), (gained, events.Length, next.Effects.Length));
    }
}
