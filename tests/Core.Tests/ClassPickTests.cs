using Dungeon.Core.ClassModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-21b Task 2: what a unit's talents and subclass give it (CL 7.3, 7.4; VG 7.6, 7.9, 8.1): the effect kinds
/// (<see cref="RulesContext.HasFeatureKind"/>) and the pools (<see cref="Classes.PoolMax"/>), read from the records.
/// </summary>
public class ClassPickTests
{
    private const string Drive = "talent.vanguard.drive_through";
    private const string Grim = "talent.vanguard.grim_resolve";
    private const string Pivot = "talent.vanguard.pivot";
    private const string Master = "subclass.vanguard.weaponmaster";
    private const string DrivePool = "pool.drive_through";
    private const string HandPool = "pool.practised_hand";

    private static readonly UnitId H = new(1);
    private static readonly RulesContext R = ClassFixtures.Rules;

    private static Unit Hero(int level, string? talent = null, string? subclass = null) => ClassFixtures.Levelled(1, 1, 1, level, talent, subclass);

    private static long Max(RulesContext rules, Unit unit, string pool) =>
        Pools.Max(rules, GameState.Create(ClassFixtures.Field, [unit], ClassFixtures.FieldSeed), H, pool);

    [Theory]
    [InlineData(1, 21)]
    [InlineData(2, 31)]
    [InlineData(3, 41)]
    public void A_levelled_hero_is_the_created_one_at_full_HP(int level, int hp)
    {
        var s = GameState.Create(ClassFixtures.Field, [Hero(level)], ClassFixtures.FieldSeed);
        Assert.Equal((level, hp, hp), (s.Units[0].Stats.Level, s.Units[0].Hp, HitPoints.Max(R, s, H)));
    }

    [Fact]
    public void A_hero_has_the_kinds_of_its_picks_and_no_others()
    {
        string[] picked = [.. ClassEffectKinds.Allowed.Where(k => !R.HasFeatureKind(Hero(3), k) && R.HasFeatureKind(Hero(3, Grim, Master), k))];
        Assert.Equal(["condition.end", "cost.free.empower", "stand.free"], picked);
        Assert.True(R.HasFeatureKind(Hero(2, Pivot), "forcedMovement.pull"));
        Assert.False(R.HasFeatureKind(Hero(2, Pivot), "condition.end"));
    }

    /// <summary>The carry of M1-21a: a turn allowance is held through the pick, and by nobody else.</summary>
    [Fact]
    public void A_pick_brings_its_turn_allowance()
    {
        Assert.Equal((1, 0), (Max(R, Hero(2, Drive), DrivePool), Max(R, Hero(2, Drive), HandPool)));
        Assert.Equal((0, 1), (Max(R, Hero(3, Grim, Master), DrivePool), Max(R, Hero(3, Grim, Master), HandPool)));
        Assert.Equal((0, 0), (Max(R, Hero(3), DrivePool), Max(R, Hero(3), HandPool)));
        Assert.Equal((1, 1, 2), (Max(R, Hero(3, Drive, Master), "pool.second_wind"), Max(R, Hero(3, Drive, Master), "pool.surge"), Max(R, Hero(3, Drive, Master), "pool.techniques")));
    }

    /// <summary>
    /// A subclass's feature waits for its level. No loaded record has one above level 3, the highest level built, so this one is
    /// made by hand.
    /// </summary>
    [Fact]
    public void A_subclass_feature_waits_for_its_level()
    {
        var record = R.FindSubclass(Master)!;
        var first = Assert.Single(record.Features);
        var picks = new ClassPicks([], record with { Features = [first, first with { Id = "feature.a", Level = 6 }] });
        Assert.Equal([first.Id], picks.FeaturesBy(5).Select(f => f.Id));
        Assert.Equal([first.Id, "feature.a"], picks.FeaturesBy(6).Select(f => f.Id));
    }

    /// <summary>
    /// Every caller of <see cref="RulesContext.HasFeatureKind"/> asks for a kind of Momentum. No pick names one, so a hero with
    /// picks answers as one without, at each level; and with none the answer is the class's alone.
    /// </summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Picks_change_no_question_that_was_asked_before(int level)
    {
        string? talent = level > 1 ? Grim : null, subclass = level > 2 ? Master : null;
        Assert.All(
            new[] { ClassEffectKinds.MomentumFree, ClassEffectKinds.MomentumLoad },
            k => Assert.Equal((true, true), (R.HasFeatureKind(Hero(level), k), R.HasFeatureKind(Hero(level, talent, subclass), k))));
        var record = R.FindClass(ClassFixtures.VanguardId)!;
        Assert.All(ClassEffectKinds.Allowed, k => Assert.Equal(record.Features.Any(f => f.EffectKinds.Contains(k)), R.HasFeatureKind(Hero(level), k)));
    }

    /// <summary>A load has no rules, so these states load, and the first question about the picks fails, naming the pick.</summary>
    [Theory]
    [InlineData(ClassFixtures.VanguardId, 2, "talent.nothing", null, "Unit 1 has talent \"talent.nothing\", which \"class.vanguard\" does not offer by level 2.")]
    [InlineData(ClassFixtures.VanguardId, 3, null, "subclass.nothing", "Unit 1 has subclass \"subclass.nothing\", which \"class.vanguard\" does not offer by level 3.")]
    [InlineData(ClassFixtures.VanguardId, 3, Master, null, "Unit 1 has talent \"subclass.vanguard.weaponmaster\", which \"class.vanguard\" does not offer by level 3.")]
    [InlineData(ClassFixtures.OtherId, 2, Grim, null, "Unit 1 has talent \"talent.vanguard.grim_resolve\", which \"class.other\" does not offer by level 2.")]
    [InlineData(ClassFixtures.VanguardId, 3, Drive + "," + Grim, null, "Unit 1 has 2 talents; \"class.vanguard\" gives 1 by level 3.")]
    [InlineData("class.nobody", 2, Grim, null, "Unit 1 has class \"class.nobody\", which names no class record.")]
    public void A_pick_the_class_does_not_offer_fails_at_the_first_question(string held, int level, string? talents, string? subclass, string text)
    {
        var rules = RulesContext.Create(ItemFixtures.RepositoryWith(ClassFixtures.OtherClass()));
        var unit = Hero(level) with { Class = new UnitClass(held, [], [.. talents?.Split(',') ?? []], subclass) };
        var s = Snapshot.Load(Snapshot.Save(GameState.Create(ClassFixtures.Field, [unit], ClassFixtures.FieldSeed)));

        Assert.Equal(text, Assert.Throws<InvalidOperationException>(() => Classes.Picks(rules, s.Units[0])).Message);
        Assert.Equal(text, Assert.Throws<InvalidOperationException>(() => Pools.Max(rules, s, H, DrivePool)).Message);
    }

    /// <summary>The class's ladder says when: neither pick is offered a level early, though each names a record. No state holds such a unit.</summary>
    [Fact]
    public void A_pick_is_not_offered_before_its_row()
    {
        Assert.Contains("by level 1.", Assert.Throws<InvalidOperationException>(() => Classes.Picks(R, Hero(1, Grim))).Message, StringComparison.Ordinal);
        Assert.Contains("by level 2.", Assert.Throws<InvalidOperationException>(() => Classes.Picks(R, Hero(2, null, Master))).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_unit_without_picks_has_none()
    {
        Assert.Same(ClassPicks.None, Classes.Picks(R, Fixtures.U(1, 0, 0)));
        Assert.Same(ClassPicks.None, Classes.Picks(R, Hero(3)));
        // A class with no record: no kind, and no exception, as before the picks.
        Assert.False(R.HasFeatureKind(Hero(2) with { Class = new UnitClass("class.nobody") }, ClassEffectKinds.MomentumFree));
        var picks = Classes.Picks(R, Hero(3, Drive, Master));
        Assert.Equal((Drive, Master), (Assert.Single(picks.Talents).Id, picks.Subclass!.Id));
    }
}
