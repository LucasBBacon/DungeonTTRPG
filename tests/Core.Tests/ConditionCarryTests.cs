using System.Collections.Immutable;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.ConditionFixtures;
using static Dungeon.Core.Tests.Fixtures;

namespace Dungeon.Core.Tests;

// The classes share their names with their namespaces, so name them explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// The difficulty carry (M1-12b Task 1; plan call 7, the M1-12a carry): an instance placed on its record's out-of-combat
/// terms switches to the in-combat duration at combat start, so when that duration rolls a repeat save the difficulty is
/// recorded at insert, checked by <see cref="Conditions.Insert"/>, asserted by the combat-start step and by
/// <c>Conditions.Read</c>, and rolled against after the switch.
/// </summary>
public class ConditionCarryTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId E3 = new(3);

    private const long Unbeatable = 1000;

    // Out of combat: the hero P1 and the monster E3, seed 7.
    private static GameState Calm() =>
        GameState.Create(
            GridMap.Parse(".......", ".......", "......."),
            [
                new Unit(P1, new GridPos(0, 1), Faction.Party, [], Fixtures.Stats, FullHp),
                new Unit(E3, new GridPos(4, 1), Faction.Enemy, [], EnemyStats, 12),
            ],
            7,
            hero: P1);

    [Fact]
    public void Insert_on_out_of_combat_terms_needs_a_difficulty_for_the_combat_duration()
    {
        var refused = Assert.Throws<ArgumentException>(
            () => Conditions.Insert(Rules, Calm(), Switch, E3, new EffectSource(P1), ConditionInsert.None));
        Assert.Equal("options", refused.ParamName);

        // With one, it lands on the out-of-combat list, the difficulty kept for the switch.
        var (_, placed) = Conditions.Insert(Rules, Calm(), Switch, E3, new EffectSource(P1), new ConditionInsert(RecordedDifficulty: Unbeatable));
        var state = Assert.Single(placed.Effects).Condition!;
        Assert.True(state.OnOutOfCombatTerms);
        Assert.Equal([new DurationTerm.Turns(10)], state.Terms.ToArray());
        Assert.Equal(Unbeatable, state.RecordedDifficulty);
    }

    [Fact]
    public void The_switched_repeat_save_rolls_against_the_recorded_difficulty()
    {
        var (_, placed) = Conditions.Insert(Rules, Calm(), Switch, E3, new EffectSource(P1), new ConditionInsert(RecordedDifficulty: Unbeatable));
        var (_, s) = Turns.StartCombat(Rules, placed);
        var switched = Assert.Single(s.Effects).Condition!;
        Assert.False(switched.OnOutOfCombatTerms);
        Assert.Equal([new DurationTerm.SaveEnds(Save.Will, 2, 0)], switched.Terms.ToArray());

        SaveRolled? rolled = null;
        for (int i = 0; i < 4 && rolled is null; i++)
        {
            var r = Engine.Apply(s, new EndTurnCommand(s.Combat!.CurrentUnit), Rules);
            Assert.True(r.Ok, r.Error.ToString());
            s = r.State;
            rolled = r.Events.OfType<SaveRolled>().FirstOrDefault();
        }

        Assert.NotNull(rolled);
        Assert.Equal((E3, Unbeatable, false), (rolled.Target, rolled.Result.Target, rolled.Result.Success));
    }

    [Fact]
    public void CombatStart_throws_on_a_switch_target_with_no_difficulty()
    {
        // Hand-built: on the out-of-combat list, with no difficulty for the in-combat repeat save.
        var state = new ConditionState(1, 0, 0, [new DurationTerm.Turns(10)], null, null, Faction.Party, null, false, true);
        var s = Effects.Apply(Calm(), Switch, E3, new EffectSource(P1), state);

        Assert.Throws<InvalidOperationException>(() => Conditions.CombatStart(Rules, s));
        Assert.Throws<InvalidOperationException>(() => Conditions.Read(Rules, Assert.Single(s.Effects)));
    }
}
