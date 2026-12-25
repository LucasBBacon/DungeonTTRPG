using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

// The classes share their names with their namespaces, so name them explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// M1-20c Task 2 (VG 7.4; M1-10 rulings record 2.2 and 8 item 6; plan call 3): what a stopped unit may still move. The
/// stop is written by hand here (<see cref="TurnBudget.WithStop"/>). P1 (party, the hero) holds every action and the turn,
/// speed 6; E2 stands far away.
/// </summary>
public class StoppedMovementTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId E2 = new(2);

    private const string Quick = "test.stop.quick";
    private const string Slow = "test.stop.slow";

    private static readonly RulesContext R = RulesContext.Create(
        ItemFixtures.Repository(
            ContestKit.Def(Quick, "condition", ContestKit.Add("speed", 2)),
            ContestKit.Def(Slow, "condition", ContestKit.Add("speed", -4))),
        pools: AbilityFixtures.PoolTable,
        abilities: [.. AbilityFixtures.Definitions]);

    private static readonly GridMap Open = GridMap.Parse(
        "..............", "..............", "..............", "..............");

    private static GameState Fight() =>
        InFight(GameState.Create(Open, [Hero(1, 0, 1), ToughFoe(2, 13, 3)], 7, hero: P1), P1, E2);

    private static TurnBudget Budget(GameState s) => s.FindUnit(P1)!.Budget;

    private static GameState With(GameState s, Func<TurnBudget, TurnBudget> edit)
    {
        var u = s.FindUnit(P1)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), u with { Budget = edit(u.Budget) }) };
    }

    private static GameState Stopped(GameState s) => With(s, b => b.WithStop());

    private static long Left(GameState s) => Turns.MovementLeft(R, s, P1);

    private static GameState Ok(GameState s, Command c)
    {
        var r = Engine.Apply(s, c, R);
        Assert.True(r.Ok, r.Error.ToString());
        return r.State;
    }

    private static GameState Dash(GameState s) => Ok(s, new UseAbilityCommand(P1, "act.dash", new SelfTarget()));

    private static GameState East(GameState s, int steps)
    {
        for (int i = 0; i < steps; i++)
        {
            s = Ok(s, new MoveCommand(P1, Direction.E));
        }

        return s;
    }

    private static void Refused(GameState s, Command c, CommandError error)
    {
        var r = Engine.Apply(s, c, R);
        Assert.Equal(error, r.Error);
        Assert.Same(s, r.State);
        Assert.Empty(r.Events);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(6)]
    public void A_stop_takes_all_the_movement_left(int used)
    {
        var s = East(Fight(), used);
        Assert.Equal(6 - used, Left(s));

        s = Stopped(s);

        Assert.Equal(0, Left(s));
        Assert.Equal(6, Effects.Number(R, s, P1, "speed"));
        Assert.Equal(used, Budget(s).MovementUsed);
        Refused(s, new MoveCommand(P1, Direction.E), CommandError.NoMovementLeft);
    }

    /// <summary>
    /// The roadmap's box: a speed raise after the stop gives back no movement. The control is the same raise on a unit that is
    /// not stopped. A later Dash takes the raised speed, and a raise after the Dash adds nothing to it.
    /// </summary>
    [Fact]
    public void A_fixture_speed_raise_after_a_stop_gives_back_no_movement()
    {
        var walked = East(Fight(), 2);
        Assert.Equal(6, Left(Give(walked, P1, Quick)));

        var s = Give(Stopped(walked), P1, Quick);
        Assert.Equal(8, Effects.Number(R, s, P1, "speed"));
        Assert.Equal(0, Left(s));
        Refused(s, new MoveCommand(P1, Direction.E), CommandError.NoMovementLeft);

        Assert.Equal(8, Left(Dash(s)));
        Assert.Equal(6, Left(Give(Dash(Stopped(walked)), P1, Quick)));
    }

    // The raise from 0: a grapple that ends after the stop gives the speed back and no movement.
    [Fact]
    public void A_speed_that_returns_from_0_gives_back_no_movement()
    {
        var held = Conditions.Insert(R, Stopped(East(Fight(), 2)), Catalogue.Grappled, P1, new EffectSource(E2), ConditionInsert.None).Next;
        Assert.Equal(0, Effects.Number(R, held, P1, "speed"));

        var (_, freed) = Cures.Apply(R, held, P1, "escape");

        Assert.Equal(6, Effects.Number(R, freed, P1, "speed"));
        Assert.Equal(0, Left(freed));
    }

    // Movement granted after the stop adds; what was granted before it is gone with the rest.
    [Fact]
    public void A_Dash_after_the_stop_adds_and_one_before_it_does_not()
    {
        var s = Dash(Stopped(East(Fight(), 2)));
        Assert.Equal(6, Left(s));
        s = East(s, 6);
        Assert.Equal(0, Left(s));
        Refused(s, new MoveCommand(P1, Direction.E), CommandError.NoMovementLeft);

        var before = East(Dash(Fight()), 2);
        Assert.Equal(10, Left(before));
        Assert.Equal(0, Left(Stopped(before)));
    }

    // The grant is fixed at the Dash (D-18), and speed 0 still refuses it.
    [Fact]
    public void A_lower_speed_leaves_the_grant_and_speed_0_holds_it()
    {
        var s = Dash(Stopped(East(Fight(), 2)));
        Assert.Equal(6, Left(Give(s, P1, Slow)));
        Assert.Equal(2, Left(Dash(Give(Stopped(Fight()), P1, Slow))));

        var held = Conditions.Insert(R, s, Catalogue.Grappled, P1, new EffectSource(E2), ConditionInsert.None).Next;
        Assert.Equal(0, Left(held));
        Refused(held, new MoveCommand(P1, Direction.E), CommandError.NoMovementLeft);
    }

    // A second stop in one turn takes what was granted since the first (plan call 3).
    [Fact]
    public void A_second_stop_takes_the_movement_granted_since_the_first()
    {
        var s = Stopped(East(Dash(Stopped(East(Fight(), 2))), 1));

        Assert.Equal((3, 6, 3, 6), (Budget(s).MovementUsed, Budget(s).MovementGranted, Budget(s).StopUsed, Budget(s).StopGranted));
        Assert.Equal(0, Left(s));
        Assert.Equal(6, Left(With(s, b => b with { MovementGranted = 12 })));
    }

    // A save may say that more was used than granted since the stop (plan call 4); no turn makes it. It loads and reads as
    // none left, a later grant pays the difference first, and a second stop starts from the counts again.
    [Fact]
    public void More_used_than_granted_since_the_stop_loads_and_reads_as_0()
    {
        var s = With(Fight(), b => b with { MovementUsed = 6, MovementGranted = 9, Stopped = true, StopGranted = 9, StopUsed = 1 });
        var loaded = Snapshot.Load(Snapshot.Save(s));
        Assert.Equal(Budget(s), Budget(loaded));

        Assert.Equal(0, Left(loaded));
        Refused(loaded, new MoveCommand(P1, Direction.E), CommandError.NoMovementLeft);
        Assert.Equal(1, Left(Dash(loaded)));
        Assert.Equal(6, Left(Dash(Stopped(loaded))));
    }

    /// <summary>
    /// Pin of a known gap, not of a wanted rule (plan call 4; carried to M2-04). The stop counts from its own baselines (VG
    /// 7.4), so it forgives what the unit had used above a speed that dropped: after 5 squares and a slow to speed 2, a Dash
    /// gives the stopped unit 2 squares and its unstopped twin none. The same holds when the slow comes after the stop. No M1
    /// play reaches it: M1 stops only foes, and lowers a foe's speed only to 0.
    /// </summary>
    [Fact]
    public void A_debt_held_at_the_stop_is_forgiven_until_M2_04_rules_on_it()
    {
        var walked = East(Fight(), 5);
        var slowed = Give(walked, P1, Slow);
        Assert.Equal(2, Effects.Number(R, slowed, P1, "speed"));

        var twin = Dash(slowed);
        Assert.Equal(0, Left(twin));
        Refused(twin, new MoveCommand(P1, Direction.E), CommandError.NoMovementLeft);

        Assert.Equal(0, Left(Stopped(slowed)));
        foreach (var stopped in new[] { Dash(Stopped(slowed)), Dash(Give(Stopped(walked), P1, Slow)) })
        {
            Assert.Equal(2, Left(stopped));
            Assert.Equal(0, Left(East(stopped, 2)));
        }
    }

    // Standing and a move cost read the same number: a stopped unit stands by its action, or from a later grant.
    [Fact]
    public void A_stand_and_a_move_cost_read_the_stop()
    {
        var prone = Conditions.Insert(R, Fight(), Catalogue.Prone, P1, new EffectSource(P1), ConditionInsert.None).Next;
        Assert.Equal((0, 3), Paid(prone));
        Assert.Equal((1, 0), Paid(Stopped(prone)));
        Assert.Equal((1, 3), Paid(Dash(Stopped(prone))));
        Refused(With(Stopped(prone), b => b with { ActionsUsed = 1 }), new StandCommand(P1), CommandError.NoActionLeft);

        (int, int) Paid(GameState s)
        {
            var b = Budget(Ok(s, new StandCommand(P1)));
            return (b.ActionsUsed, b.MovementUsed);
        }

        var u = Fight().FindUnit(P1)!;
        var able = Fight() with { Units = Fight().Units.SetItem(0, u with { Abilities = [AbilityFixtures.Dash] }) };
        Assert.Equal(CommandError.None, AbilityUse.CheckUsable(R, able, P1, AbilityFixtures.Dash));
        Assert.Equal(CommandError.NoMovementLeft, AbilityUse.CheckUsable(R, Stopped(able), P1, AbilityFixtures.Dash));
    }
}
