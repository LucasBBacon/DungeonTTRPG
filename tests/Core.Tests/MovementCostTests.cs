using System.Collections.Immutable;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Xunit;
using static Dungeon.Core.Tests.Fixtures;

namespace Dungeon.Core.Tests;

// The classes share their names with their namespaces, so name them explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// M1-13b Task 1 (plan calls 1 and 12; D-18; M1-10 rulings record 6.3): granted movement, the one movement-left formula
/// (0 at speed 0, otherwise max(0, speed + granted − used)), its resets, and save version 11. Task 2 (plan calls 1 to
/// 3): the per-step cost (a crawl costs 2, never above 2), the move checks' order, and the stand cost.
/// </summary>
public class MovementCostTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId P2 = new(2);
    private static readonly UnitId E3 = new(3);

    // Three speed modifiers of different source kinds, for the order test.
    private static readonly RulesContext SpeedRules = RulesContext.Create(
        ContestKit.LoadEffects(
            ContestKit.Def("gear.plus2", "gear", ContestKit.Add("speed", 2)),
            ContestKit.Def("cond.minus1", "condition", ContestKit.Add("speed", -1)),
            ContestKit.Def("cond.halve", "condition", """{"target": "speed", "halve": true}""")),
        pools: PoolTests.FixturePools);

    private static readonly GridMap Open = GridMap.Parse(".........", ".........", ".........");

    // P1 (0,1) and P2 (4,1), party; E3 (8,1), enemy; out of combat, seed 7.
    private static GameState Calm() =>
        GameState.Create(
            Open,
            [U(1, 0, 1), U(2, 4, 1), new Unit(E3, new GridPos(8, 1), Faction.Enemy, [], EnemyStats, 12)],
            7,
            hero: P1);

    private static GameState WithBudget(GameState s, UnitId unit, TurnBudget budget)
    {
        var u = s.FindUnit(unit)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), u with { Budget = budget }) };
    }

    private static GameState Granted(GameState s, UnitId unit, int granted, int used = 0) =>
        WithBudget(s, unit, s.FindUnit(unit)!.Budget with { MovementGranted = granted, MovementUsed = used });

    // --- The formula ---

    [Fact]
    public void Grappled_speed_0_refuses_movement_even_with_granted_movement()
    {
        var r = Catalogue.Rules;
        var fight = Calm() with { Floor = 1, Combat = new CombatState([P1, P2, E3], 0, 1), Step = ClockStep.Act, Phase = 5 };
        var e3 = fight.FindUnit(E3)!;
        fight = fight with { Units = fight.Units.SetItem(fight.Units.IndexOf(e3), e3 with { Pos = new GridPos(1, 1) }) };
        long speed = Effects.Number(r, fight, P1, "speed");
        Assert.True(speed > 0);

        var (_, held, outcome, _) = Conditions.Run(
            r, fight, new ConditionApplication(Catalogue.Grappled, P1, new EffectSource(E3), ConditionEntry.SkillAction));
        Assert.Equal(ConditionOutcomeKind.Applied, outcome.Kind);
        held = Granted(held, P1, 3, used: 1);

        Assert.Equal(0, Effects.Number(r, held, P1, "speed"));
        Assert.Equal(0, Turns.MovementLeft(r, held, P1));

        // The Grappled ends (an escape): movement left is speed + 3 − used again.
        var (_, freed) = Cures.Apply(r, held, P1, "escape");
        Assert.DoesNotContain(freed.Effects, e => e.EffectId == Catalogue.Grappled);
        Assert.Equal(3, freed.FindUnit(P1)!.Budget.MovementGranted);
        Assert.Equal(speed + 3 - 1, Turns.MovementLeft(r, freed, P1));
    }

    [Fact]
    public void Movement_left_is_granted_plus_speed_minus_used_never_below_0()
    {
        var s = Calm();
        long speed = Effects.Number(SpeedRules, s, P1, "speed");
        Assert.Equal(speed, Turns.MovementLeft(SpeedRules, s, P1));
        Assert.Equal(speed + 2, Turns.MovementLeft(SpeedRules, Granted(s, P1, 2), P1));
        Assert.Equal(speed - 1, Turns.MovementLeft(SpeedRules, Granted(s, P1, 2, used: 3), P1));
        Assert.Equal(0, Turns.MovementLeft(SpeedRules, Granted(s, P1, 2, used: 99), P1));
    }

    [Fact]
    public void Movement_left_is_the_same_whatever_order_effects_were_applied_in()
    {
        string[] mods = ["gear.plus2", "cond.minus1", "cond.halve"];
        int[][] orders = [[0, 1, 2], [0, 2, 1], [1, 0, 2], [1, 2, 0], [2, 0, 1], [2, 1, 0]];
        var results = new List<long>();
        foreach (var order in orders)
        {
            var s = Calm();
            foreach (int i in order)
            {
                s = Effects.Apply(s, mods[i], P1, new EffectSource(P1));
            }

            results.Add(Turns.MovementLeft(SpeedRules, Granted(s, P1, 2, used: 1), P1));
        }

        // (6 + 2 − 1) / 2 = 3, + 2 granted − 1 used = 4, in every order.
        Assert.All(results, left => Assert.Equal(4, left));
    }

    // --- Resets ---

    [Fact]
    public void Granted_movement_resets_at_turn_start_combat_start_combat_end_and_each_tick()
    {
        // Each tick (out of combat): a move resets every budget.
        var calm = Granted(Granted(Calm(), P1, 3), P2, 2);
        var moved = Engine.Apply(calm, new MoveCommand(P1, Direction.E), SpeedRules);
        Assert.True(moved.Ok, moved.Error.ToString());
        Assert.All(moved.State.Units, u => Assert.Equal(0, u.Budget.MovementGranted));

        // Combat start.
        var (_, fight) = Turns.StartCombat(SpeedRules, calm);
        Assert.All(fight.Units, u => Assert.Equal(0, u.Budget.MovementGranted));

        // Turn start: the next unit's turn starts fresh.
        var order = fight.Combat!.Order;
        fight = Granted(fight, order[1], 4);
        var ended = Engine.Apply(fight, new EndTurnCommand(order[0]), SpeedRules);
        Assert.True(ended.Ok, ended.Error.ToString());
        Assert.Equal(order[1], ended.State.Combat!.CurrentUnit);
        Assert.Equal(default, ended.State.FindUnit(order[1])!.Budget);

        // Combat end: the last enemy dies and every budget is fresh.
        var won = Granted(Granted(fight, P1, 3), P2, 2);
        var lethal = new DamageRoll([new PartRoll(new DamagePart(DamageType.Slashing, 0, 0, 30), [], 30)], false);
        var (_, killed) = Harm.Deal(SpeedRules, won, E3, lethal);
        var (_, over) = CombatEnd.EndIfWon(SpeedRules, killed);
        Assert.Null(over.Combat);
        Assert.All(over.Units, u => Assert.Equal(0, u.Budget.MovementGranted));
    }

    // --- Per-step cost and the crawling flag (Task 2; plan calls 1 to 3) ---

    // Stand-cost speeds: the fixture's speed 6 lowered by 1, 5 and 6.
    private static readonly RulesContext StandRules = RulesContext.Create(
        ContestKit.LoadEffects(
            ContestKit.Def("cond.minus1", "condition", ContestKit.Add("speed", -1)),
            ContestKit.Def("cond.minus5", "condition", ContestKit.Add("speed", -5)),
            ContestKit.Def("cond.minus6", "condition", ContestKit.Add("speed", -6))),
        pools: PoolTests.FixturePools);

    // Calm() in combat, P1's turn, its Act phase.
    private static GameState Fight() =>
        Calm() with { Floor = 1, Combat = new CombatState([P1, P2, E3], 0, 1), Step = ClockStep.Act, Phase = 5 };

    private static GameState Prone(GameState s, UnitId unit) =>
        Effects.Apply(s, Catalogue.Prone, unit, new EffectSource(unit));

    // P1's budget with `left` movement left, at its real speed.
    private static GameState WithLeft(RulesContext r, GameState s, UnitId unit, long left)
    {
        long speed = Effects.Number(r, s, unit, "speed");
        return Granted(s, unit, 0, used: checked((int)(speed - left)));
    }

    [Fact]
    public void Crawling_costs_2_per_square_and_a_crawl_step_is_refused_with_1_left()
    {
        var r = Catalogue.Rules;
        var s = Prone(Fight(), P1);
        Assert.True(Conditions.HasFlag(r, s, P1, Conditions.CrawlingFlag));
        Assert.Equal(2, Turns.StepCost(r, s, P1, new GridPos(1, 1)));
        Assert.Equal(1, Turns.StepCost(r, s, P2, new GridPos(5, 1)));

        long before = Turns.MovementLeft(r, s, P1);
        var moved = Engine.Apply(s, new MoveCommand(P1, Direction.E), r);
        Assert.True(moved.Ok, moved.Error.ToString());
        Assert.Equal(2, moved.State.FindUnit(P1)!.Budget.MovementUsed);
        Assert.Equal(before - 2, Turns.MovementLeft(r, moved.State, P1));

        var one = WithLeft(r, s, P1, 1);
        var refused = Engine.Apply(one, new MoveCommand(P1, Direction.E), r);
        Assert.False(refused.Ok);
        Assert.Equal(CommandError.NoMovementLeft, refused.Error);
        Assert.Same(one, refused.State);

        // An unhindered step with 1 left still goes, for 1.
        var walk = Engine.Apply(WithLeft(r, Fight(), P1, 1), new MoveCommand(P1, Direction.E), r);
        Assert.True(walk.Ok, walk.Error.ToString());
        Assert.Equal(0, Turns.MovementLeft(r, walk.State, P1));
    }

    [Fact]
    public void A_crawl_with_exactly_2_left_is_allowed()
    {
        var r = Catalogue.Rules;
        var s = WithLeft(r, Prone(Fight(), P1), P1, 2);
        var moved = Engine.Apply(s, new MoveCommand(P1, Direction.E), r);
        Assert.True(moved.Ok, moved.Error.ToString());
        Assert.Equal(new GridPos(1, 1), moved.State.FindUnit(P1)!.Pos);
        Assert.Equal(0, Turns.MovementLeft(r, moved.State, P1));
    }

    [Fact]
    public void The_movement_check_runs_before_the_square_check()
    {
        var r = Catalogue.Rules;
        // P1 at (0,1) steps W, off the map, with nothing left: NoMovementLeft, not the square's error.
        var s = WithLeft(r, Fight(), P1, 0);
        var refused = Engine.Apply(s, new MoveCommand(P1, Direction.W), r);
        Assert.Equal(CommandError.NoMovementLeft, refused.Error);

        // With movement left, the same step is refused by the square.
        var blocked = Engine.Apply(Fight(), new MoveCommand(P1, Direction.W), r);
        Assert.False(blocked.Ok);
        Assert.NotEqual(CommandError.NoMovementLeft, blocked.Error);
    }

    [Fact]
    public void Denials_come_before_the_cost()
    {
        var r = Catalogue.Rules;
        var s = WithLeft(r, Prone(Fight(), P1), P1, 1);
        s = Effects.Apply(s, Catalogue.Incapacitated, P1, new EffectSource(P1));
        Assert.True(Conditions.HasFlag(r, s, P1, Conditions.NoOwnMovementFlag));
        Assert.Equal(CommandError.MovementDenied, Engine.Apply(s, new MoveCommand(P1, Direction.E), r).Error);
    }

    [Fact]
    public void StepCost_never_exceeds_2()
    {
        var r = Catalogue.Rules;
        var s = Prone(Fight(), P1);
        Assert.Equal(2, Turns.StepCost(r, s, P1, new GridPos(1, 1), drag: true));
        Assert.Equal(2, Turns.StepCost(r, s, P2, new GridPos(5, 1), drag: true));
        Assert.Equal(1, Turns.StepCost(r, s, P2, new GridPos(5, 1), drag: false));

        // `to` is not read: an off-map square does not throw.
        Assert.Equal(2, Turns.StepCost(r, s, P1, new GridPos(-5, -5)));
        Assert.Equal(1, Turns.StepCost(r, s, P2, new GridPos(99, 99)));
    }

    [Fact]
    public void Out_of_combat_a_crawl_costs_nothing()
    {
        var r = Catalogue.Rules;
        // Out of combat, prone, with its whole speed already used: the crawl still goes, and spends nothing.
        var s = WithLeft(r, Prone(Calm(), P1), P1, 0);
        Assert.True(Conditions.HasFlag(r, s, P1, Conditions.CrawlingFlag));
        var moved = Engine.Apply(s, new MoveCommand(P1, Direction.E), r);
        Assert.True(moved.Ok, moved.Error.ToString());
        Assert.Equal(new GridPos(1, 1), moved.State.FindUnit(P1)!.Pos);
        Assert.Equal(0, moved.State.FindUnit(P1)!.Budget.MovementUsed);
    }

    [Fact]
    public void StandCost_is_half_the_current_speed_rounded_down_minimum_1()
    {
        var s = Calm();
        Assert.Equal(6, Effects.Number(StandRules, s, P1, "speed"));
        Assert.Equal(3, Turns.StandCost(StandRules, s, P1));

        var five = Effects.Apply(s, "cond.minus1", P1, new EffectSource(P1));
        Assert.Equal(5, Effects.Number(StandRules, five, P1, "speed"));
        Assert.Equal(2, Turns.StandCost(StandRules, five, P1));

        var one = Effects.Apply(s, "cond.minus5", P1, new EffectSource(P1));
        Assert.Equal(1, Effects.Number(StandRules, one, P1, "speed"));
        Assert.Equal(1, Turns.StandCost(StandRules, one, P1));

        var zero = Effects.Apply(s, "cond.minus6", P1, new EffectSource(P1));
        Assert.Equal(0, Effects.Number(StandRules, zero, P1, "speed"));
        Assert.Equal(1, Turns.StandCost(StandRules, zero, P1));
    }

    // --- Out of combat, speed 0 (Task 3; plan call 3) ---

    [Fact]
    public void Out_of_combat_a_speed_0_unit_waits_a_tick_and_keeps_its_grapple()
    {
        var r = Catalogue.Rules;
        var (_, held, outcome, _) = Conditions.Run(
            r, Calm(), new ConditionApplication(Catalogue.Grappled, P1, new EffectSource(E3), ConditionEntry.SkillAction));
        Assert.Equal(ConditionOutcomeKind.Applied, outcome.Kind);
        Assert.Equal(0, Effects.Number(r, held, P1, "speed"));

        var waited = Engine.Apply(held, new MoveCommand(P1, Direction.E), r);
        Assert.True(waited.Ok, waited.Error.ToString());
        Assert.Equal(new GridPos(0, 1), waited.State.FindUnit(P1)!.Pos);
        Assert.Equal(new MoveDenied(P1, CommandError.NoMovementLeft), waited.Events[0]);
        Assert.Equal(held.Tick + 1, waited.State.Tick);
        Assert.Contains(waited.State.Effects, e => e.EffectId == Catalogue.Grappled && e.Holder == P1);
        Assert.Contains(waited.State.Effects, e => e.EffectId == Catalogue.Grappling && e.Holder == E3);

        // In combat the same refusal stays a refusal.
        var fight = held with { Floor = 1, Combat = new CombatState([P1, P2, E3], 0, 1), Step = ClockStep.Act, Phase = 5 };
        var refused = Engine.Apply(fight, new MoveCommand(P1, Direction.E), r);
        Assert.False(refused.Ok);
        Assert.Equal(CommandError.NoMovementLeft, refused.Error);
    }

    [Fact]
    public void Out_of_combat_a_speed_0_move_onto_a_blocked_square_is_refused_not_a_wait()
    {
        var r = Catalogue.Rules;
        var (_, held, _, _) = Conditions.Run(
            r, Calm(), new ConditionApplication(Catalogue.Grappled, P1, new EffectSource(E3), ConditionEntry.SkillAction));
        Assert.Equal(0, Effects.Number(r, held, P1, "speed"));

        // P1 stands on the west edge: the square west is off the map, so the speed-0 refusal is not a wait (IsWait).
        var refused = Engine.Apply(held, new MoveCommand(P1, Direction.W), r);
        Assert.False(refused.Ok);
        Assert.Equal(CommandError.NoMovementLeft, refused.Error);
        Assert.Empty(refused.Events);
        Assert.Same(held, refused.State);
    }

    [Fact]
    public void Out_of_combat_a_move_after_a_move_cost_ability_is_not_refused()
    {
        var r = Catalogue.Rules;
        // The first validation runs before the tick resets the budget, so it must not read MovementUsed.
        var spent = Granted(Calm(), P1, 0, used: 99);
        var moved = Engine.Apply(spent, new MoveCommand(P1, Direction.E), r);
        Assert.True(moved.Ok, moved.Error.ToString());
        Assert.Equal(new GridPos(1, 1), moved.State.FindUnit(P1)!.Pos);
    }

    // --- Save version 11 ---

    [Fact]
    public void MovementGranted_round_trips_and_reaches_the_digest()
    {
        var s = Granted(Calm(), P1, 3);
        var json = Snapshot.Save(s);
        Assert.StartsWith("{" + SaveText.Version + ",", json);
        Assert.Contains("\"movementGranted\":3", json);
        var loaded = Snapshot.Load(json);
        Assert.Equal(3, loaded.FindUnit(P1)!.Budget.MovementGranted);
        Assert.Equal(json, Snapshot.Save(loaded));

        Assert.NotEqual(StateDigest.Of(Calm()), StateDigest.Of(s));
        Assert.NotEqual(StateDigest.Of(Granted(Calm(), P1, 2)), StateDigest.Of(s));
    }

    [Fact]
    public void A_missing_movementGranted_is_refused()
    {
        var json = Snapshot.Save(Calm());
        Assert.Contains(",\"movementGranted\":0", json);
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace(",\"movementGranted\":0", "")));
    }

    [Fact]
    public void A_negative_movementGranted_is_refused()
    {
        var json = Snapshot.Save(Granted(Calm(), P1, 3));
        Assert.Contains("\"movementGranted\":3", json);
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace("\"movementGranted\":3", "\"movementGranted\":-1")));
        Assert.Throws<ArgumentException>(() => GameState.Create(Open, [U(1, 0, 1) with { Budget = default(TurnBudget) with { MovementGranted = -1 } }], 7));
    }

    [Fact]
    public void A_v10_save_is_refused()
    {
        var json = Snapshot.Save(Calm()).Replace("{" + SaveText.Version + ",", "{\"version\":10,");
        var ex = Assert.Throws<SnapshotVersionException>(() => Snapshot.Load(json));
        Assert.Equal(10, ex.Found);
        Assert.Contains($"it reads version {SaveText.Current}", ex.Message);
    }

    [Fact]
    public void An_opener_charge_with_granted_movement_is_refused()
    {
        // The fight held before round 1, the hero's action paid, and its budget granting 1 (so only the charge is wrong).
        var held = Turns.BeginCombat(SpeedRules, Calm()).Next;
        held = WithBudget(held, P1, new TurnBudget(0, 1, false, false, false, false, MovementGranted: 1));
        var action = new TurnBudget(0, 1, false, false, false, false);

        Assert.Throws<ArgumentException>(() => Turns.MarkOpener(held, P1, new OpenerCharge(action with { MovementGranted = 1 }, [])));
        Assert.Throws<ArgumentException>(() => Turns.MarkOpener(held, P1, new OpenerCharge(action with { MovementGranted = -1 }, [])));

        // The good mark loads (with the hero's slot later and the marker cleared); the same mark granting 1 does not.
        var marked = Turns.MarkOpener(held, P1, new OpenerCharge(action, []));
        var later = marked with { Combat = new CombatState([P2, E3, P1], 0, 1) };
        var json = Snapshot.Save(later);
        Assert.Equal(json, Snapshot.Save(Snapshot.Load(json)));
        const string Charged = "\"charged\":{\"movementUsed\":0,\"actionsUsed\":1,\"bonusUsed\":false,\"reactionUsed\":false,\"freeUsed\":false,\"campSpent\":false,\"movementGranted\":0,\"disengaged\":false,\"attacksUsed\":0,\"attacksAllowed\":0,\"actionWeapon\":null,\"bonusWeapon\":null,\"squaresMoved\":0,\"attacksDeclared\":0,\"lightAttackAction\":0,\"raised\":false,\"extraActions\":0,\"stopped\":false,\"stopGranted\":0,\"stopUsed\":0}";
        Assert.Contains(Charged, json);
        Assert.Throws<SnapshotFormatException>(
            () => Snapshot.Load(json.Replace(Charged, Charged.Replace("\"movementGranted\":0", "\"movementGranted\":1"))));
    }

    [Fact]
    public void A_budget_includes_a_charge_only_with_at_least_its_granted_movement()
    {
        var charged = new TurnBudget(0, 1, false, false, false, false, MovementGranted: 2);
        Assert.True(GameState.Includes(charged, charged));
        Assert.True(GameState.Includes(charged with { MovementGranted = 3 }, charged));
        Assert.False(GameState.Includes(charged with { MovementGranted = 1 }, charged));
    }
}
