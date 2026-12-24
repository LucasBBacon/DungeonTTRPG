using Dungeon.Core.ClassModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>M1-19b: the class queries (<see cref="Classes"/>).</summary>
public class ClassesTests
{
    private static readonly RulesContext Rules = ClassFixtures.Rules;

    private static GameState State(Unit unit) => GameState.Create(GridMap.Parse("..."), [unit], 7);

    private static Unit Nobody() => ClassFixtures.Vanguard(1, 0, 0) with { Class = new UnitClass("class.nobody") };

    [Fact]
    public void Of_finds_the_units_class_record()
    {
        Assert.Same(Rules.FindClass("class.vanguard"), Classes.Of(Rules, ClassFixtures.Vanguard(1, 0, 0)));
        Assert.NotNull(Classes.Of(Rules, ClassFixtures.Vanguard(1, 0, 0)));
    }

    [Fact]
    public void A_unit_without_a_class_has_none_under_any_rules()
    {
        Assert.Null(Classes.Of(Rules, Fixtures.U(1, 0, 0)));
        Assert.Null(Classes.Of(RulesContext.Empty, Fixtures.U(1, 0, 0)));
    }

    [Fact]
    public void An_unknown_class_id_throws_naming_the_unit_and_the_class()
    {
        const string Text = "Unit 1 has class \"class.nobody\", which names no class record.";
        Assert.Equal(Text, Assert.Throws<InvalidOperationException>(() => Classes.Of(Rules, Nobody())).Message);

        // Rules without content hold no class at all.
        Assert.Equal(
            Text.Replace("nobody", "vanguard", StringComparison.Ordinal),
            Assert.Throws<InvalidOperationException>(() => Classes.Of(RulesContext.Empty, ClassFixtures.Vanguard(1, 0, 0))).Message);
    }

    [Fact]
    public void An_unknown_class_id_throws_from_every_content_pool()
    {
        var s = State(Nobody());
        Assert.Equal(3, Rules.Pools.Length);
        foreach (var pool in Rules.Pools)
        {
            Assert.Contains("\"class.nobody\"", Assert.Throws<InvalidOperationException>(() => Pools.Max(Rules, s, Fixtures.Hero, pool.Id)).Message, StringComparison.Ordinal);
            Assert.Throws<InvalidOperationException>(() => Pools.CheckSpend(Rules, s, Fixtures.Hero, pool.Id, 1));
        }
    }

    /// <summary>A fixture pool answers with its own maximum and never asks for the class.</summary>
    [Fact]
    public void A_fixture_pool_does_not_ask_the_class()
    {
        var rules = RulesContext.Create(ItemFixtures.Repository(), pools: [new("pool.rest", RefillTag.Rest, _ => 2)]);
        Assert.Equal(2, Pools.Max(rules, State(Nobody()), Fixtures.Hero, "pool.rest"));
    }

    [Fact]
    public void GrantsThrough_merges_the_rows_up_to_the_level_in_ordinal_order()
    {
        var rules = RulesContext.Create(ItemFixtures.RepositoryWith(
            ClassRecordKit.Swap(ClassesKind.File, "\"react.opportunity\"]}]", "\"react.opportunity\"]}, {\"level\": 2, \"abilities\": [\"react.interpose\"]}]")));
        var held = rules.FindClass("class.vanguard")!;

        Assert.Empty(Classes.GrantsThrough(held, 0));
        Assert.Equal(held.Grants[0].Abilities.ToArray(), Classes.GrantsThrough(held, 1).ToArray());
        Assert.Equal([.. held.Grants[0].Abilities[..13], "react.interpose", "react.opportunity"], Classes.GrantsThrough(held, 2).ToArray());
        Assert.Equal(Classes.GrantsThrough(held, 2).ToArray(), Classes.GrantsThrough(held, 3).ToArray());

        // A hero is created with its level's rows only.
        var hero = HeroCreation.Build(rules, HeroCreation.Defaults(rules, "class.vanguard"), Fixtures.Hero, new GridPos(0, 0));
        Assert.DoesNotContain("react.interpose", hero.Abilities);
    }
}
