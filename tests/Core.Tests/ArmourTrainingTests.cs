using System.Collections.Immutable;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// The armour and shield training seam and <see cref="Armour.CanWear"/> (M1-17b Task 1; AR 7.2, AR 16.3's
/// <c>Untrained</c> half, AR-33): a unit with no class is trained in heavy armour and shields, and the seam is separate
/// from the weapon <see cref="RulesContext.UntrainedUnits"/> (lead's call 5).
/// </summary>
public class ArmourTrainingTests
{
    private static readonly UnitId Hero = Fixtures.Hero;
    private static readonly UnitId Enemy = new(3);

    private static readonly RulesContext Rules = ItemFixtures.Rules();

    private static GridPos P(int x, int y) => new(x, y);

    private static GameState State() =>
        GameState.Create(
            GridMap.Parse("....."),
            [
                new Unit(Hero, P(0, 0), Faction.Party, [], Fixtures.Stats, Fixtures.FullHp),
                new Unit(Enemy, P(4, 0), Faction.Enemy, [], Fixtures.EnemyStats, 12),
            ],
            7,
            hero: Hero);

    private static ItemDefinition Item(string id) =>
        Rules.FindItem(id) ?? throw new ArgumentException($"No item {id}.", nameof(id));

    private static RulesContext With(ArmourTraining armour, bool shields) =>
        Rules.WithArmourTraining([new UnitArmourTraining(Hero, armour, shields)]);

    [Fact]
    public void A_unit_without_a_class_defaults_to_heavy_and_shields()
    {
        var s = State();
        foreach (var unit in new[] { Hero, Enemy })
        {
            Assert.Equal((ArmourTraining.Heavy, true), Armour.TrainingOf(Rules, s, unit));
            Assert.True(Armour.IsTrained(Rules, s, unit, ArmourCategory.Light));
            Assert.True(Armour.IsTrained(Rules, s, unit, ArmourCategory.Medium));
            Assert.True(Armour.IsTrained(Rules, s, unit, ArmourCategory.Heavy));
            Assert.True(Armour.IsShieldTrained(Rules, s, unit));
        }

        Assert.Empty(RulesContext.Empty.ArmourTrainings);
        Assert.Empty(Rules.ArmourTrainings);
    }

    [Theory]
    //          training                  Light  Medium Heavy
    [InlineData(ArmourTraining.None,     false, false, false)]
    [InlineData(ArmourTraining.Light,    true,  false, false)]
    [InlineData(ArmourTraining.Medium,   true,  true,  false)]
    [InlineData(ArmourTraining.Heavy,    true,  true,  true)]
    public void Each_step_includes_the_ones_below(ArmourTraining training, bool light, bool medium, bool heavy)
    {
        var rules = With(training, shields: true);
        var s = State();
        Assert.Equal((training, true), Armour.TrainingOf(rules, s, Hero));
        Assert.Equal(light, Armour.IsTrained(rules, s, Hero, ArmourCategory.Light));
        Assert.Equal(medium, Armour.IsTrained(rules, s, Hero, ArmourCategory.Medium));
        Assert.Equal(heavy, Armour.IsTrained(rules, s, Hero, ArmourCategory.Heavy));

        // The other unit keeps the default.
        Assert.Equal((ArmourTraining.Heavy, true), Armour.TrainingOf(rules, s, Enemy));
    }

    [Fact]
    public void The_shields_flag_is_read_from_the_entry()
    {
        var s = State();
        Assert.False(Armour.IsShieldTrained(With(ArmourTraining.Heavy, shields: false), s, Hero));
        Assert.True(Armour.IsShieldTrained(With(ArmourTraining.None, shields: true), s, Hero));
    }

    [Fact]
    public void Weapon_untraining_leaves_armour_and_shields_trained()
    {
        var rules = Rules.WithUntrainedUnits([Hero]);
        var s = State();
        Assert.Equal((ArmourTraining.Heavy, true), Armour.TrainingOf(rules, s, Hero));
        Assert.True(Armour.IsTrained(rules, s, Hero, ArmourCategory.Heavy));
        Assert.True(Armour.IsShieldTrained(rules, s, Hero));
    }

    [Fact]
    public void The_armour_seam_keeps_every_other_seam()
    {
        var rules = Rules.WithUntrainedUnits([Enemy]).WithArmourTraining([new UnitArmourTraining(Hero, ArmourTraining.Light, false)]);
        Assert.Equal([Enemy], rules.UntrainedUnits.ToArray());
        Assert.Single(rules.ArmourTrainings);
        Assert.Empty(rules.WithArmourTraining(default).ArmourTrainings);
    }

    public static TheoryData<string> BadEntries() => ["unsorted", "twice", "null", "undefined"];

    [Theory]
    [MemberData(nameof(BadEntries))]
    public void The_seam_refuses_bad_entries(string bad)
    {
        ImmutableArray<UnitArmourTraining> entries = bad switch
        {
            "unsorted" => [new(Enemy, ArmourTraining.Light, true), new(Hero, ArmourTraining.Light, true)],
            "twice" => [new(Hero, ArmourTraining.Light, true), new(Hero, ArmourTraining.Medium, true)],
            "null" => [new(Hero, ArmourTraining.Light, true), null!],
            "undefined" => [new(Hero, (ArmourTraining)9, true)],
            _ => throw new ArgumentOutOfRangeException(nameof(bad)),
        };

        Assert.Throws<ArgumentException>(() => Rules.WithArmourTraining(entries));
    }

    [Fact]
    public void A_unit_not_in_the_state_throws()
    {
        var s = State();
        var nobody = new UnitId(99);
        Assert.Throws<ArgumentException>(() => Armour.TrainingOf(Rules, s, nobody));
        Assert.Throws<ArgumentException>(() => Armour.IsTrained(Rules, s, nobody, ArmourCategory.Light));
        Assert.Throws<ArgumentException>(() => Armour.IsShieldTrained(Rules, s, nobody));
        Assert.Throws<ArgumentException>(() => Armour.CanWear(Rules, s, nobody, Item(ItemFixtures.ChainMail)));
    }

    [Fact]
    public void CanWear_refuses_untrained_armour_and_shields()
    {
        var s = State();

        var medium = With(ArmourTraining.Medium, shields: false);
        Assert.Equal(CommandError.Untrained, Armour.CanWear(medium, s, Hero, Item(ItemFixtures.ChainMail)));
        Assert.Equal(CommandError.None, Armour.CanWear(medium, s, Hero, Item("item.armour.hide")));
        Assert.Equal(CommandError.None, Armour.CanWear(medium, s, Hero, Item("item.armour.leather")));
        Assert.Equal(CommandError.Untrained, Armour.CanWear(medium, s, Hero, Item(ItemFixtures.Shield)));

        var none = With(ArmourTraining.None, shields: true);
        Assert.Equal(CommandError.Untrained, Armour.CanWear(none, s, Hero, Item("item.armour.leather")));
        Assert.Equal(CommandError.None, Armour.CanWear(none, s, Hero, Item(ItemFixtures.Shield)));
    }

    [Fact]
    public void CanWear_never_refuses_a_weapon() =>
        Assert.Equal(CommandError.None, Armour.CanWear(With(ArmourTraining.None, shields: false), State(), Hero, Item(ItemFixtures.Longsword)));
}
