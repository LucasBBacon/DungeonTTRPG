using System.Collections.Immutable;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Xunit;
using static Dungeon.Core.Tests.Fixtures;

namespace Dungeon.Core.Tests;

// The classes share their names with their namespaces, so name them explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// M1-13b Task 9 (plan call 5; CO 18.4, 10.1, 20.2, 6.7): a grappler drags its held unit. A drag costs 2 per square
/// (never more, crawling or not); the held unit follows into the square the holder left, its budget untouched; a follow
/// stopped short of a hazard leaves it behind and separation ends the grapple; a corner-cut follow refuses the drag
/// (<see cref="CommandError.DragBlocked"/>); a drag with nothing held is <see cref="CommandError.NothingToDrag"/>; out of
/// combat a drag drags, and a denied one waits; the log keeps the flag.
/// </summary>
public class DragTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId P2 = new(2);
    private static readonly UnitId E3 = new(3);
    private static readonly UnitId E4 = new(4);

    private static readonly RulesContext R = Catalogue.Rules;

    private static GridPos P(int x, int y) => new(x, y);

    // P1 (party) at (1,1), the grappler; E3 (enemy) at `e3`, next to it; P2 at (6,0) and E4 at (6,2). Out of combat.
    private static GameState Calm(GridMap? map = null, GridPos? e3 = null) =>
        GameState.Create(
            map ?? GridMap.Parse(".......", ".......", "......."),
            [
                new Unit(P1, P(1, 1), Faction.Party, [], Fixtures.Stats, FullHp),
                new Unit(P2, P(6, 0), Faction.Party, [], Fixtures.Stats, FullHp),
                new Unit(E3, e3 ?? P(2, 1), Faction.Enemy, [], EnemyStats, 12),
                new Unit(E4, P(6, 2), Faction.Enemy, [], EnemyStats, 12),
            ],
            7,
            hero: P1);

    private static GameState InCombat(GameState s) =>
        s with { Floor = 1, Combat = new CombatState([P1, P2, E3, E4], 0, 1), Step = ClockStep.Act, Phase = 5 };

    // P1 grapples E3: Grappled on E3 (source P1), its linked Grappling on P1.
    private static GameState Grappled(GameState s)
    {
        var (_, next, outcome, _) = Conditions.Run(
            R, s, new ConditionApplication(Catalogue.Grappled, E3, new EffectSource(P1), ConditionEntry.SkillAction));
        Assert.Equal(ConditionOutcomeKind.Applied, outcome.Kind);
        return next;
    }

    private static GameState Fight(GridMap? map = null, GridPos? e3 = null) => Grappled(InCombat(Calm(map, e3)));

    private static GameState WithLeft(GameState s, UnitId unit, long left)
    {
        long speed = Effects.Number(R, s, unit, "speed");
        var u = s.FindUnit(unit)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), u with { Budget = u.Budget with { MovementUsed = checked((int)(speed - left)) } }) };
    }

    private static bool Holds(GameState s, string id, UnitId holder) => s.Effects.Any(e => e.EffectId == id && e.Holder == holder);

    private static MoveCommand Drag(Direction d) => new(P1, d, Drag: true);

    // --- CO 20.2 ---

    [Fact]
    public void M1_drags_stop_before_hazard_squares()
    {
        // P1 steps W from (1,1); E3's follow square (1,1) is a hazard, so E3 stays at (2,1), 2 from P1: separated.
        var rules = R.WithStopShortSquares([P(1, 1)]);
        var s = Fight();
        long grappled = s.Effects.Single(e => e.EffectId == Catalogue.Grappled).Seq;
        long grappling = s.Effects.Single(e => e.EffectId == Catalogue.Grappling).Seq;

        var dragged = Engine.Apply(s, Drag(Direction.W), rules);
        Assert.True(dragged.Ok, dragged.Error.ToString());
        Assert.Equal<GameEvent>(
            [
                new UnitMoved(P1, P(1, 1), P(0, 1)),
                new ForcedMoved(P1, E3, ForcedKind.Drag, P(2, 1), P(2, 1), 0, ForcedStop.StopShort, StopShortReason.Hazard),
                new ConditionEnded(grappled, Catalogue.Grappled, E3, ConditionEndReason.Separated),
                new ConditionEnded(grappling, Catalogue.Grappling, P1, ConditionEndReason.Ended),
            ],
            dragged.Events.ToArray());
        Assert.Equal(P(2, 1), dragged.State.FindUnit(E3)!.Pos);
        Assert.False(Holds(dragged.State, Catalogue.Grappled, E3));
        Assert.Equal(2, dragged.State.FindUnit(P1)!.Budget.MovementUsed);
    }

    // --- Cost ---

    [Fact]
    public void A_drag_costs_2_and_with_1_left_is_refused()
    {
        var s = Fight();
        long before = Turns.MovementLeft(R, s, P1);
        var dragged = Engine.Apply(s, Drag(Direction.W), R);
        Assert.True(dragged.Ok, dragged.Error.ToString());
        Assert.Equal(2, dragged.State.FindUnit(P1)!.Budget.MovementUsed);
        Assert.Equal(before - 2, Turns.MovementLeft(R, dragged.State, P1));

        var one = WithLeft(s, P1, 1);
        var refused = Engine.Apply(one, Drag(Direction.W), R);
        Assert.Equal(CommandError.NoMovementLeft, refused.Error);
        Assert.Same(one, refused.State);
        Assert.Empty(refused.Events);

        // Exactly 2 left goes.
        Assert.True(Engine.Apply(WithLeft(s, P1, 2), Drag(Direction.W), R).Ok);
    }

    [Fact]
    public void Drag_plus_crawl_still_costs_2()
    {
        var s = Effects.Apply(Fight(), Catalogue.Prone, P1, new EffectSource(P1));
        Assert.True(Conditions.HasFlag(R, s, P1, Conditions.CrawlingFlag));
        var dragged = Engine.Apply(s, Drag(Direction.W), R);
        Assert.True(dragged.Ok, dragged.Error.ToString());
        Assert.Equal(2, dragged.State.FindUnit(P1)!.Budget.MovementUsed);
        Assert.Equal(P(1, 1), dragged.State.FindUnit(E3)!.Pos);
    }

    [Fact]
    public void The_held_units_budget_is_unchanged()
    {
        var s = Fight();
        var budget = s.FindUnit(E3)!.Budget;
        var dragged = Engine.Apply(s, Drag(Direction.W), R);
        Assert.True(dragged.Ok, dragged.Error.ToString());
        Assert.Equal(P(1, 1), dragged.State.FindUnit(E3)!.Pos);
        Assert.Equal(budget, dragged.State.FindUnit(E3)!.Budget);
    }

    // --- The follow ---

    [Fact]
    public void The_held_unit_follows_into_the_vacated_square_and_the_grapple_holds()
    {
        var s = Fight();
        var dragged = Engine.Apply(s, Drag(Direction.W), R);
        Assert.True(dragged.Ok, dragged.Error.ToString());
        Assert.Equal<GameEvent>(
            [
                new UnitMoved(P1, P(1, 1), P(0, 1)),
                new UnitMoved(E3, P(2, 1), P(1, 1)),
                new ForcedMoved(P1, E3, ForcedKind.Drag, P(2, 1), P(1, 1), 1, ForcedStop.Full, null),
            ],
            dragged.Events.Take(3).ToArray());
        Assert.DoesNotContain(dragged.Events, e => e is ConditionEnded);
        Assert.Equal(P(0, 1), dragged.State.FindUnit(P1)!.Pos);
        Assert.True(Holds(dragged.State, Catalogue.Grappled, E3));
        Assert.True(Holds(dragged.State, Catalogue.Grappling, P1));

        // A diagonal follow: E3 at (2,2) follows P1's step W into (1,1).
        var diagonal = Engine.Apply(Fight(e3: P(2, 2)), Drag(Direction.W), R);
        Assert.True(diagonal.Ok, diagonal.Error.ToString());
        Assert.Equal(P(1, 1), diagonal.State.FindUnit(E3)!.Pos);
        Assert.True(Holds(diagonal.State, Catalogue.Grappled, E3));
    }

    [Fact]
    public void A_step_without_Drag_still_separates()
    {
        var s = Fight();
        var stepped = Engine.Apply(s, new MoveCommand(P1, Direction.W), R);
        Assert.True(stepped.Ok, stepped.Error.ToString());
        Assert.Equal(P(2, 1), stepped.State.FindUnit(E3)!.Pos);
        Assert.Equal(1, stepped.State.FindUnit(P1)!.Budget.MovementUsed);
        Assert.Contains(stepped.Events, e => e is ConditionEnded { Reason: ConditionEndReason.Separated });
        Assert.False(Holds(stepped.State, Catalogue.Grappled, E3));
        Assert.DoesNotContain(stepped.Events, e => e is ForcedMoved);
    }

    [Fact]
    public void A_corner_cut_follow_is_refused_DragBlocked()
    {
        // A wall at (2,1): E3 at (2,2) cannot follow diagonally into (1,1).
        var map = GridMap.Parse(".......", "..#....", ".......");
        var s = Fight(map, P(2, 2));
        var refused = Engine.Apply(s, Drag(Direction.W), R);
        Assert.Equal(CommandError.DragBlocked, refused.Error);
        Assert.Same(s, refused.State);
        Assert.Empty(refused.Events);

        // The movement check comes before the follow check: with 1 left, the same drag is NoMovementLeft.
        var one = WithLeft(s, P1, 1);
        var short1 = Engine.Apply(one, Drag(Direction.W), R);
        Assert.Equal(CommandError.NoMovementLeft, short1.Error);
        Assert.Same(one, short1.State);
        Assert.Empty(short1.Events);

        // The holder's own square check comes first: a drag into the wall is Blocked.
        Assert.Equal(CommandError.Blocked, Engine.Apply(s, Drag(Direction.E), R).Error);

        // The same step without the drag goes (and separates).
        Assert.True(Engine.Apply(s, new MoveCommand(P1, Direction.W), R).Ok);
    }

    // --- Refusals ---

    [Fact]
    public void Drag_without_a_grapple_is_NothingToDrag_before_the_movement_check()
    {
        var free = InCombat(Calm());
        Assert.Equal(CommandError.NothingToDrag, Engine.Apply(free, Drag(Direction.W), R).Error);

        // Before the movement check: with nothing left, still NothingToDrag.
        var spent = WithLeft(free, P1, 0);
        Assert.Equal(CommandError.NothingToDrag, Engine.Apply(spent, Drag(Direction.W), R).Error);

        // A unit held, not holding, has nothing to drag: E3 on its own turn.
        var held = Fight() with { Combat = new CombatState([E3, P1, P2, E4], 0, 1) };
        Assert.Equal(CommandError.NothingToDrag, Engine.Apply(held, new MoveCommand(E3, Direction.E, Drag: true), R).Error);

        // Out of combat too: refused, not a wait.
        var calm = Engine.Apply(Calm(), Drag(Direction.W), R);
        Assert.Equal(CommandError.NothingToDrag, calm.Error);
        Assert.Empty(calm.Events);
    }

    [Fact]
    public void A_drag_whose_held_unit_is_not_adjacent_is_NothingToDrag()
    {
        // Grappled applied with the pair 2 apart (E3 at (3,1)): no separation check has run, so the grapple stands.
        var apart = Fight(e3: P(3, 1));
        Assert.True(Holds(apart, Catalogue.Grappled, E3));
        var refused = Engine.Apply(apart, Drag(Direction.W), R);
        Assert.Equal(CommandError.NothingToDrag, refused.Error);
        Assert.Same(apart, refused.State);
        Assert.Empty(refused.Events);

        // A self-grapple: P1 holds a Grappled whose source is P1, 0 squares away.
        var (_, self, outcome, _) = Conditions.Run(
            R, InCombat(Calm()), new ConditionApplication(Catalogue.Grappled, P1, new EffectSource(P1), ConditionEntry.SkillAction));
        Assert.Equal(ConditionOutcomeKind.Applied, outcome.Kind);
        var selfRefused = Engine.Apply(self, Drag(Direction.W), R);
        Assert.Equal(CommandError.NothingToDrag, selfRefused.Error);
        Assert.Same(self, selfRefused.State);
        Assert.Empty(selfRefused.Events);
    }

    [Fact]
    public void A_denied_drag_out_of_combat_waits()
    {
        // P1 holds E3 (0,1) and is frightened of E4 at (6,2); a drag E, toward E4, is denied, and the tick runs as a wait.
        var s = Grappled(Calm(e3: P(0, 1)));
        s = Conditions.Insert(R, s, Catalogue.Frightened, P1, new EffectSource(E4), ConditionInsert.None).Next;
        var waited = Engine.Apply(s, Drag(Direction.E), R);
        Assert.True(waited.Ok, waited.Error.ToString());
        Assert.Equal(new MoveDenied(P1, CommandError.MovingTowardFear), waited.Events[0]);
        Assert.DoesNotContain(waited.Events, e => e is UnitMoved or ForcedMoved);
        Assert.Equal(P(1, 1), waited.State.FindUnit(P1)!.Pos);
        Assert.Equal(P(0, 1), waited.State.FindUnit(E3)!.Pos);
        Assert.Equal(s.Tick + 1, waited.State.Tick);
        Assert.True(Holds(waited.State, Catalogue.Grappled, E3));
    }

    // --- Out of combat (Review Focus 5) ---

    [Fact]
    public void Out_of_combat_a_drag_drags()
    {
        var s = Grappled(Calm());
        var dragged = Engine.Apply(s, Drag(Direction.W), R);
        Assert.True(dragged.Ok, dragged.Error.ToString());
        Assert.Equal<GameEvent>(
            [
                new UnitMoved(P1, P(1, 1), P(0, 1)),
                new UnitMoved(E3, P(2, 1), P(1, 1)),
                new ForcedMoved(P1, E3, ForcedKind.Drag, P(2, 1), P(1, 1), 1, ForcedStop.Full, null),
            ],
            dragged.Events.SkipWhile(e => e is not UnitMoved).Take(3).ToArray());
        Assert.Equal(P(0, 1), dragged.State.FindUnit(P1)!.Pos);
        Assert.Equal(P(1, 1), dragged.State.FindUnit(E3)!.Pos);
        Assert.True(Holds(dragged.State, Catalogue.Grappled, E3));
        Assert.Equal(s.Tick + 1, dragged.State.Tick);
        Assert.Equal(0, dragged.State.FindUnit(P1)!.Budget.MovementUsed);

        // Without the flag, the same step out of combat separates.
        var stepped = Engine.Apply(s, new MoveCommand(P1, Direction.W), R);
        Assert.True(stepped.Ok, stepped.Error.ToString());
        Assert.False(Holds(stepped.State, Catalogue.Grappled, E3));
    }

    [Fact]
    public void A_dragged_unit_entering_a_shrine_raises_no_decision()
    {
        // The shrine is the square P1 leaves, (1,1), and E3 follows into it: a forced entry, so no boon.
        var s = Fight(GridMap.Parse(".......", ".*.....", "......."));
        var dragged = Engine.Apply(s, Drag(Direction.W), R);
        Assert.True(dragged.Ok, dragged.Error.ToString());
        Assert.Equal(P(1, 1), dragged.State.FindUnit(E3)!.Pos);
        Assert.Equal(Tile.Shrine, dragged.State.Map[P(1, 1)]);
        Assert.DoesNotContain(dragged.Events, e => e is DecisionRequested);
        Assert.Null(dragged.State.Pending);
        Assert.Equal(s.Rng, dragged.State.Rng);
    }

    [Fact]
    public void A_second_grab_by_the_grappler_is_resisted_and_the_first_held_unit_is_dragged()
    {
        // M1-14a plan call 6 (owner ruling 5): one grapple per holder. P1 holds E3 (2,1); a grab of E4 (2,2) is resisted
        // AlreadyGrappling and changes nothing, so the drag rule's "first in seq order" has only one to take.
        var s = Fight();
        var e4 = s.FindUnit(E4)!;
        s = s with { Units = s.Units.SetItem(s.Units.IndexOf(e4), e4 with { Pos = P(2, 2) }) };
        var (events, next, outcome, _) = Conditions.Run(
            R, s, new ConditionApplication(Catalogue.Grappled, E4, new EffectSource(P1), ConditionEntry.SkillAction));
        Assert.Equal(ConditionOutcomeKind.Resisted, outcome.Kind);
        Assert.Equal(ConditionResistReason.AlreadyGrappling, outcome.Reason);
        Assert.Equal([new ConditionResisted(Catalogue.Grappled, E4, new EffectSource(P1), ConditionResistReason.AlreadyGrappling)], events.ToArray());
        Assert.Equal(s.Effects, next.Effects);

        var dragged = Engine.Apply(next, Drag(Direction.W), R);
        Assert.True(dragged.Ok, dragged.Error.ToString());
        Assert.Equal(P(1, 1), dragged.State.FindUnit(E3)!.Pos);
        Assert.Contains(new ForcedMoved(P1, E3, ForcedKind.Drag, P(2, 1), P(1, 1), 1, ForcedStop.Full, null), dragged.Events);
        Assert.DoesNotContain(dragged.Events, e => e is ForcedMoved f && f.Moved == E4);
        Assert.True(Holds(dragged.State, Catalogue.Grappled, E3));
        Assert.False(Holds(dragged.State, Catalogue.Grappled, E4));
    }

    // --- Log ---

    [Fact]
    public void A_drag_round_trips_in_the_log()
    {
        var log = new CommandLog(7, [new MoveCommand(P1, Direction.W, Drag: true), new MoveCommand(P1, Direction.E)]);
        string json = log.Save();
        Assert.Contains("{\"type\":\"move\",\"unit\":1,\"dir\":\"W\",\"drag\":true}", json);
        Assert.Contains("{\"type\":\"move\",\"unit\":1,\"dir\":\"E\"}", json);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(json, "\"drag\""));

        var loaded = CommandLog.Load(json);
        Assert.Equal([new MoveCommand(P1, Direction.W, Drag: true), new MoveCommand(P1, Direction.E)], loaded.Commands.ToArray());
        Assert.Equal(json, loaded.Save());

        // The flag belongs to a move only.
        Assert.Throws<SnapshotFormatException>(
            () => CommandLog.Load(json.Replace("{\"type\":\"move\",\"unit\":1,\"dir\":\"E\"}", "{\"type\":\"endTurn\",\"unit\":1,\"drag\":true}")));
    }
}
