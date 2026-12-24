using System.Collections.Immutable;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// The training query, <see cref="Training.IsTrained"/> (M1-16b-1 Task 4, WA-17, ruling 2): a pure function of the family,
/// never stored, with a test-only seam for an untrained unit.
/// </summary>
public class TrainingTests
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

    private static FamilyDefinition Family(string id) =>
        Rules.FindFamily(id) ?? throw new ArgumentException($"No family {id}.", nameof(id));

    [Fact]
    public void A_unit_without_a_class_is_trained_in_simple_and_martial_families()
    {
        var s = State();
        foreach (var unit in new[] { Hero, Enemy })
        {
            Assert.True(Training.IsTrained(Rules, s, unit, Family("family.dagger")));
            Assert.True(Training.IsTrained(Rules, s, unit, Family("family.longsword")));
        }
    }

    [Fact]
    public void A_default_context_has_no_untrained_units()
    {
        Assert.Empty(RulesContext.Empty.UntrainedUnits);
        Assert.Empty(Rules.UntrainedUnits);
        Assert.True(Training.IsTrained(Rules, State(), Hero, Family("family.dagger")));
    }

    [Fact]
    public void An_exotic_family_is_untrained_by_default() =>
        Assert.False(Training.IsTrained(Rules, State(), Hero, Family("family.bolas")));

    [Fact]
    public void A_fixture_untrained_unit_is_untrained_in_every_family()
    {
        var rules = Rules.WithUntrainedUnits([Hero]);
        var s = State();
        Assert.False(Training.IsTrained(rules, s, Hero, Family("family.dagger")));
        Assert.False(Training.IsTrained(rules, s, Hero, Family("family.longsword")));
        Assert.True(Training.IsTrained(rules, s, Enemy, Family("family.dagger")));
    }

    [Fact]
    public void IsTrained_throws_for_an_unknown_unit() =>
        Assert.Throws<ArgumentException>(() =>
            Training.IsTrained(Rules, State(), new UnitId(99), Family("family.dagger")));

    [Fact]
    public void IsTrained_throws_for_a_family_with_no_training() =>
        Assert.Throws<ArgumentException>(() =>
            Training.IsTrained(Rules, State(), Hero, Family("family.holy_symbol")));

    [Fact]
    public void The_untrained_seam_keeps_every_table()
    {
        var a = Rules.WithStopShortSquares([P(1, 1)]).WithUntrainedUnits([Enemy]);
        Assert.Equal([P(1, 1)], a.StopShortSquares.ToArray());
        Assert.Equal([Enemy], a.UntrainedUnits.ToArray());

        var b = Rules.WithUntrainedUnits([Enemy]).WithStopShortSquares([P(1, 1)]);
        Assert.Equal([P(1, 1)], b.StopShortSquares.ToArray());
        Assert.Equal([Enemy], b.UntrainedUnits.ToArray());

        Assert.Same(Rules.Weapons, a.Weapons);
        Assert.Same(Rules.Inventory, a.Inventory);
        Assert.Same(Rules.FindFamily("family.dagger"), a.FindFamily("family.dagger"));
        Assert.Equal("act.dash", a.Ability("act.dash").Id);
    }

    [Fact]
    public void Every_seam_keeps_every_table_and_every_other_seam()
    {
        var on = WeaponsTuning.Default with { PrecisionEnabled = true };
        var rules = WeaponFixtures.RulesWith([WeaponFixtures.NaturalBite]);
        ImmutableArray<MonsterAttackProfile> profiles =
            [new(Enemy, WeaponFixtures.NaturalBite.Id, 1, null, false, new NaturalAttack(Damage.DamageType.Piercing, 2))];
        var forward = rules.WithStopShortSquares([P(1, 1)]).WithUntrainedUnits([Enemy])
            .WithAttacksPerAction(2).WithActionsPerTurn(2).WithWeaponsTuning(on).WithMonsterProfiles(profiles);
        var reverse = rules.WithMonsterProfiles(profiles).WithWeaponsTuning(on).WithActionsPerTurn(2).WithAttacksPerAction(2)
            .WithUntrainedUnits([Enemy]).WithStopShortSquares([P(1, 1)]);

        foreach (var r in new[] { forward, reverse })
        {
            Assert.Equal([P(1, 1)], r.StopShortSquares.ToArray());
            Assert.Equal([Enemy], r.UntrainedUnits.ToArray());
            Assert.Equal(2, r.AttacksPerActionSeam);
            Assert.Equal(2, r.ActionsPerTurnSeam);
            Assert.Same(on, r.Weapons);
            Assert.Equal(profiles.ToArray(), r.MonsterProfiles.ToArray());
            Assert.Same(rules.Inventory, r.Inventory);
            Assert.Same(rules.FindFamily("family.dagger"), r.FindFamily("family.dagger"));
            Assert.Same(rules.Ability("act.shove"), r.Ability("act.shove"));
            Assert.Same(rules.Ability(WeaponFixtures.NaturalBite.Id), r.Ability(WeaponFixtures.NaturalBite.Id));
        }
    }
}
