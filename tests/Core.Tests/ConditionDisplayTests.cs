using System.Collections.Immutable;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Xunit;
using static Dungeon.Core.Tests.Fixtures;

namespace Dungeon.Core.Tests;

// The classes share their names with their namespaces, so name them explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// M1-13a Task 9 (plan call 15; owner ruling 3; CO 15.1): the held-conditions display query and the condition names.
/// </summary>
public class ConditionDisplayTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId E3 = new(3);

    private static readonly RulesContext R = Catalogue.Rules;

    private static GameState Fight() =>
        GameState.Create(
            GridMap.Parse(".......", ".......", "......."),
            [
                new Unit(P1, new GridPos(1, 1), Faction.Party, [], Fixtures.Stats, FullHp),
                new Unit(E3, new GridPos(2, 1), Faction.Enemy, [], EnemyStats, 12),
            ],
            7,
            RunConfig.M1 with { RouteFloorCount = 3 },
            hero: P1) with
        {
            Floor = 3,
            Combat = new CombatState([P1, E3], 0, 1),
            Step = ClockStep.Act,
            Phase = 5,
        };

    private static GameState Insert(GameState s, string id, UnitId holder, UnitId? source, int? value = null) =>
        Conditions.Insert(R, s, id, holder, new EffectSource(source), new ConditionInsert(Value: value)).Next;

    [Fact]
    public void HeldConditions_lists_the_units_instances_in_seq_order()
    {
        var s = Insert(Fight(), Catalogue.Bleeding, E3, P1, value: 4);
        s = Insert(s, Catalogue.Prone, P1, E3);
        s = Insert(s, Catalogue.Dodging, E3, E3);
        s = Insert(s, Catalogue.Frightened, E3, P1);

        var held = Queries.HeldConditions(R, s, E3);
        var effects = s.Effects.Where(e => e.Holder == E3).ToArray();
        Assert.Equal(
            [
                new HeldConditionView(effects[0].Seq, Catalogue.Bleeding, 4, new EffectSource(P1), ConditionShape.Square),
                new HeldConditionView(effects[1].Seq, Catalogue.Dodging, 1, new EffectSource(E3), ConditionShape.Round),
                new HeldConditionView(effects[2].Seq, Catalogue.Frightened, 1, new EffectSource(P1), ConditionShape.Square),
            ],
            held.ToArray());
        Assert.Equal([Catalogue.Prone], Queries.HeldConditions(R, s, P1).Select(v => v.ConditionId).ToArray());
        Assert.Empty(Queries.HeldConditions(R, Fight(), P1));
    }

    [Fact]
    public void Steeled_Unyielding_and_composure_are_rings()
    {
        var s = Insert(Fight(), Conditions.SteeledId, E3, E3);
        s = Insert(s, Conditions.UnyieldingId, E3, E3);
        s = Insert(s, Conditions.ComposedId, P1, P1);
        s = Insert(s, Catalogue.Hidden, P1, P1);

        Assert.Equal(
            [(Conditions.SteeledId, ConditionShape.Ring), (Conditions.UnyieldingId, ConditionShape.Ring)],
            Queries.HeldConditions(R, s, E3).Select(v => (v.ConditionId, v.Shape)).ToArray());
        Assert.Equal(
            [(Conditions.ComposedId, ConditionShape.Ring), (Catalogue.Hidden, ConditionShape.Round)],
            Queries.HeldConditions(R, s, P1).Select(v => (v.ConditionId, v.Shape)).ToArray());
    }

    [Fact]
    public void Implied_records_are_not_listed()
    {
        var s = Insert(Fight(), Catalogue.Stunned, E3, P1);
        Assert.True(Conditions.Has(R, s, E3, Catalogue.Incapacitated));

        var held = Assert.Single(Queries.HeldConditions(R, s, E3));
        Assert.Equal((Catalogue.Stunned, ConditionShape.Square), (held.ConditionId, held.Shape));
    }

    [Fact]
    public void Every_condition_id_has_a_name_string()
    {
        foreach (var condition in R.Conditions)
        {
            var name = Catalogue.Content.Find<StringEntry>(condition.Id + ".name");
            Assert.True(name is not null, $"{condition.Id} has no name string.");
            Assert.Equal(StringField.Name, name!.Field);
            Assert.False(string.IsNullOrWhiteSpace(name.Text));
        }

        Assert.Equal("Stunned", Catalogue.Content.Find<StringEntry>("cond.stunned.name")!.Text);
        Assert.Equal("Steeled", Catalogue.Content.Find<StringEntry>("cond.steeled.name")!.Text);
    }
}
