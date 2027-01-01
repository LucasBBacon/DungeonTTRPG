using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.ExperienceKit;
using static Dungeon.Core.Tests.TechniqueKit;

namespace Dungeon.Core.Tests;

/// <summary>
/// The card of a level-up (M1-21f Task 7; AB 10.3) and the level table of the class document on the hero that a run starts and
/// levels (VG 5.5, rows 1 to 3).
/// </summary>
public class LevelUpCardTests
{
    private const string Pivot = "talent.vanguard.pivot";
    private const string DriveThrough = "talent.vanguard.drive_through";
    private const string GrimResolve = "talent.vanguard.grim_resolve";
    private const string Weaponmaster = "subclass.vanguard.weaponmaster";

    // Part by part, since the records' arrays compare by reference.
    private static void Same(LevelUpCard expected, LevelUpCard? card)
    {
        Assert.NotNull(card);
        Assert.Equal(expected with { Options = [] }, card with { Options = [] });
        Assert.Equal(expected.Options.Select(Line), card.Options.Select(Line));
    }

    private static string Line(LevelUpOption o) =>
        $"{o.Id}: {o.MaxHp}, {o.Hp}, {o.Recovery}; {string.Join(", ", o.Abilities)}; {string.Join(", ", o.Pools)}";

    /// <summary>
    /// Both cards of a hero hurt by 4 and topped up from 200: each pick with its numbers, and the turn pool it brings.
    /// </summary>
    [Fact]
    public void Each_option_shows_what_changes()
    {
        var made = ClassFixtures.Created(1, 1, 1);
        var s = Calm(7, 540, made with { Hp = 17 }) with { AntechamberCatchUpApplied = true };
        Assert.Null(LevelUps.Card(K, s));

        var first = Settled(s).State;
        Same(
            new LevelUpCard(2, LadderChoice.Talent, DriveThrough, 21, 8, 0,
            [
                new(DriveThrough, 31, 27, 10, [], [new("pool.drive_through", 0, 1)]),
                new(Pivot, 31, 27, 10, [], []),
                new(GrimResolve, 31, 27, 10, [], []),
            ]),
            LevelUps.Card(K, first));

        var second = Pick(first, Pivot).State;
        Same(
            new LevelUpCard(3, LadderChoice.Subclass, Weaponmaster, 31, 10, 0,
                [new(Weaponmaster, 41, 37, 12, [], [new("pool.practised_hand", 0, 1)])]),
            LevelUps.Card(K, second));
        Assert.Null(LevelUps.Card(K, Pick(second, Weaponmaster).State));
    }

    /// <summary>The overflow is told only once the Top-up has acted, and the card survives a save.</summary>
    [Theory]
    [InlineData(560, true, 20)]
    [InlineData(560, false, 0)]
    [InlineData(540, true, 0)]
    public void The_overflow_is_what_the_hero_has_past_the_top_up(int experience, bool toppedUp, int overflow)
    {
        var s = Settled(Calm(7, experience) with { AntechamberCatchUpApplied = toppedUp }).State;
        Assert.Equal(overflow, LevelUps.Card(K, s)!.Overflow);
        Assert.Equal(overflow, LevelUps.Card(K, Snapshot.Load(Snapshot.Save(s)))!.Overflow);
    }

    /// <summary>The recommended pick is the class's word, not the first option.</summary>
    [Fact]
    public void The_recommended_pick_is_the_records()
    {
        var rules = RulesContext.Create(ItemFixtures.RepositoryWith(
            ClassRecordKit.Swap("classes/classes.json", $"\"recommended\": \"{DriveThrough}\"", $"\"recommended\": \"{GrimResolve}\"")));
        Assert.Equal(GrimResolve, LevelUps.Card(rules, Settled(Calm(7, 270), rules).State)!.Recommended);
    }

    /// <summary>Another decision has no such card.</summary>
    [Fact]
    public void A_shrine_has_no_card()
    {
        var s = Do(Calm(7) with { Map = GridMap.Parse(".......", "..*....", ".......") }, new MoveCommand(H, Direction.E)).State;
        Assert.NotNull(s.Pending);
        Assert.Null(LevelUps.Card(K, s));
    }

    /// <summary>A save does not know how many picks the level has, so the card refuses a forged number, as the answer does.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    public void A_forged_number_of_options_has_no_card(int count)
    {
        var s = Settled(Calm(7, 270)).State;
        var forged = Snapshot.Load(Snapshot.Save(s with { Pending = s.Pending! with { Options = [.. Enumerable.Range(0, count)] } }));
        var ex = Assert.Throws<InvalidOperationException>(() => LevelUps.Card(K, forged));
        Assert.Contains($"asks about {count} options; \"class.vanguard\" has 3 at level 2", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// VG 5.5, rows 1 to 3, on the run's own hero in its kit, levelled by the real path: HP, Recovery, the AC of the two sets, the
    /// attack, the difficulty and the pools. No pool steps up and no spent use comes back; only the turn pools of the picks arrive.
    /// </summary>
    [Fact]
    public void The_level_table_holds_on_the_real_path()
    {
        var s = ClassFixtures.Started(others: WeaponFixtures.ToughFoe(2, 1, 0));
        var hero = s.FindUnit(H)!;
        ImmutableArray<PoolSpend> spent = [new("pool.second_wind", 1), new("pool.surge", 1), new("pool.techniques", 1)];
        s = s with { Units = s.Units.Replace(hero, hero with { Spent = spent }) };
        Row(s, 1, 21, 8, driveThrough: 0, practised: 0);

        s = Settled(s with { Experience = 540 }).State;
        Row(s, 1, 21, 8, driveThrough: 0, practised: 0);
        s = Pick(s, DriveThrough).State;
        Row(s, 2, 31, 10, driveThrough: 1, practised: 0);
        s = Pick(s, Weaponmaster).State;
        Row(s, 3, 41, 12, driveThrough: 1, practised: 1);
    }

    private static void Row(GameState s, int level, int hp, int recovery, int driveThrough, int practised)
    {
        var hero = s.FindUnit(H)!;
        Assert.Equal((level, hp, (long)hp, (long)recovery), (hero.Stats.Level, hero.Hp, HitPoints.Max(K, s, H), HitPoints.Recovery(K, s, H)));
        var other = s with { Units = s.Units.Replace(hero, hero with { ActiveSet = WeaponSetId.B }) };
        Assert.Equal((18L, 16L), (Armour.VisibleAC(K, s, H), Armour.VisibleAC(K, other, H)));
        Assert.Equal(
            [5L, 5L],
            new[] { s, other }.Select(set => (long)WeaponAttack.Plan(K, set, H, K.Ability("act.attack"), AttackMode.Melee, F).Setup.Bonus));
        Assert.Equal(13, Effects.Effects.Number(K, s, H, "abilityDifficulty"));
        Assert.Equal(
            [
                ("pool.second_wind", 1L, 0L), ("pool.surge", 1L, 0L), ("pool.techniques", 2L, 1L),
                ("pool.drive_through", driveThrough, driveThrough), ("pool.practised_hand", practised, practised),
            ],
            new[] { "pool.second_wind", "pool.surge", "pool.techniques", "pool.drive_through", "pool.practised_hand" }
                .Select(p => (p, Pools.Max(K, s, H, p), Pools.Current(K, s, H, p))));
    }
}
