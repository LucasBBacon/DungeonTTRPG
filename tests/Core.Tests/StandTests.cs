using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Sim.Tools;
using Xunit;
using static Dungeon.Core.Tests.Fixtures;

namespace Dungeon.Core.Tests;

// The classes share their names with their namespaces, so name them explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// M1-13b Task 4 (plan calls 4 and 11; D-18; CO 6.7; M1-10 rulings record 6.3; Review Focus 4): the Stand command. In
/// combat it costs half the current speed in movement, or the action when movement left is below that (the stand gap),
/// and is refused with the action spent; a denied action or a <c>noOwnMovement</c> flag refuses it; out of combat it is a
/// tick and costs nothing. <see cref="UnitStood"/> raises <c>unitStood</c>, whose firings run before Prone's
/// <c>trigger</c> term ends it. The held set stays closed: a held <see cref="UnitStood"/> or <see cref="GrappleEscaped"/>
/// is refused, since no use that can suspend raises either (a heal with Grim Resolve raises the first and never suspends;
/// M1-21b).
/// </summary>
public class StandTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId P2 = new(2);
    private static readonly UnitId E3 = new(3);

    private const string Watch = "test.stand.watch";
    private const string Mark = "test.stand.mark";
    private const string Slow = "test.stand.slow";

    // The repository content (so Prone, Grappled, Stunned, Surprised and Dazed are the real records), with three test
    // effects: a unitStood trigger on its holder that applies a mark, the mark, and a speed −2 modifier.
    private static readonly RulesContext R = RulesContext.Create(
        ContentLoader.Load(
            ContentDirectory.Read(Path.Combine(RepoRoot.Find(), "content"))
                .Select(f => f.Name == "effects/effects.json"
                    ? f with
                    {
                        Text = "{\"effects\": ["
                            + $$"""{"id": "{{Watch}}", "kind": "trait", "triggers": [{"on": "unitStood", "scope": "holder", "do": [{"applyEffect": "{{Mark}}", "to": "holder"}]}]}, """
                            + $$"""{"id": "{{Mark}}", "kind": "trait", "modifiers": []}, """
                            + $$"""{"id": "{{Slow}}", "kind": "condition", "modifiers": [{{ContestKit.Add("speed", -2)}}]}"""
                            + "]}",
                    }
                    : f)),
        pools: AbilityFixtures.PoolTable,
        abilities: [.. AbilityFixtures.Definitions, .. AbilityFixtures.Wards]);

    private static readonly GridMap Open = GridMap.Parse(".........", ".........", ".........");

    // P1 (0,1) and P2 (4,1), party; E3 (8,1), enemy; out of combat, seed 7.
    private static GameState Calm() =>
        GameState.Create(
            Open,
            [U(1, 0, 1), U(2, 4, 1), new Unit(E3, new GridPos(8, 1), Faction.Enemy, [], EnemyStats, 12)],
            7,
            hero: P1);

    // Calm() in combat, P1's turn, its Act phase.
    private static GameState Fight(GameState? s = null) =>
        (s ?? Calm()) with { Floor = 1, Combat = new CombatState([P1, P2, E3], 0, 1), Step = ClockStep.Act, Phase = 5 };

    private static GameState Insert(GameState s, string id, UnitId holder, UnitId? source = null) =>
        Conditions.Insert(R, s, id, holder, new EffectSource(source ?? holder), ConditionInsert.None).Next;

    private static GameState Prone(GameState s, UnitId unit) => Insert(s, Catalogue.Prone, unit);

    private static GameState WithBudget(GameState s, UnitId unit, TurnBudget budget)
    {
        var u = s.FindUnit(unit)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), u with { Budget = budget }) };
    }

    private static GameState Used(GameState s, UnitId unit, int movement, int actions = 0, bool bonus = false) =>
        WithBudget(s, unit, s.FindUnit(unit)!.Budget with { MovementUsed = movement, ActionsUsed = actions, BonusUsed = bonus });

    private static StepResult Stand(GameState s, UnitId unit) => Engine.Apply(s, new StandCommand(unit), R);

    private static StepResult Ok(GameState s, Command c)
    {
        var r = Engine.Apply(s, c, R);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    private static bool Holds(GameState s, string id, UnitId holder) => s.Effects.Any(e => e.EffectId == id && e.Holder == holder);

    private static void Refused(GameState s, UnitId unit, CommandError error)
    {
        var r = Stand(s, unit);
        Assert.Equal(error, r.Error);
        Assert.Same(s, r.State);
        Assert.Empty(r.Events);
    }

    // --- M1-10 record 6.3 ---

    [Fact]
    public void The_stand_cost_is_taken_from_the_current_speed()
    {
        // Speed 6: the stand costs 3 movement.
        var s = Prone(Fight(), P1);
        Assert.Equal(6, Effects.Number(R, s, P1, "speed"));
        var stood = Ok(s, new StandCommand(P1));
        Assert.Equal(3, stood.State.FindUnit(P1)!.Budget.MovementUsed);
        Assert.Equal(0, stood.State.FindUnit(P1)!.Budget.ActionsUsed);
        Assert.Contains(new UnitStood(P1, StandRoute.Movement), stood.Events);

        // A speed modifier changes it: speed 4, the stand costs 2.
        var slowed = Effects.Apply(s, Slow, P1, new EffectSource(P1));
        Assert.Equal(4, Effects.Number(R, slowed, P1, "speed"));
        var slow = Ok(slowed, new StandCommand(P1));
        Assert.Equal(2, slow.State.FindUnit(P1)!.Budget.MovementUsed);
        Assert.Equal(0, slow.State.FindUnit(P1)!.Budget.ActionsUsed);
    }

    [Fact]
    public void Stand_gap_spends_the_action_and_no_movement()
    {
        // 2 left, the stand costs 3: the action pays, and movement used stays 4.
        var s = Used(Prone(Fight(), P1), P1, movement: 4);
        Assert.Equal(2, Turns.MovementLeft(R, s, P1));
        Assert.Equal(3, Turns.StandCost(R, s, P1));
        var stood = Ok(s, new StandCommand(P1));
        var budget = stood.State.FindUnit(P1)!.Budget;
        Assert.Equal(1, budget.ActionsUsed);
        Assert.Equal(4, budget.MovementUsed);
        Assert.Contains(new UnitStood(P1, StandRoute.Action), stood.Events);
        Assert.False(Holds(stood.State, Catalogue.Prone, P1));

        // With exactly the cost left, the movement pays.
        var exact = Ok(Used(Prone(Fight(), P1), P1, movement: 3), new StandCommand(P1));
        Assert.Equal(6, exact.State.FindUnit(P1)!.Budget.MovementUsed);
        Assert.Equal(0, exact.State.FindUnit(P1)!.Budget.ActionsUsed);
    }

    [Fact]
    public void With_the_action_spent_the_stand_is_refused()
    {
        var s = Used(Prone(Fight(), P1), P1, movement: 4, actions: 1);
        Refused(s, P1, CommandError.NoActionLeft);

        // With the cost in movement left, the spent action does not matter.
        var ok = Ok(Used(Prone(Fight(), P1), P1, movement: 0, actions: 1), new StandCommand(P1));
        Assert.Equal(3, ok.State.FindUnit(P1)!.Budget.MovementUsed);
    }

    // --- The RR 2.3 worked example ---

    [Fact]
    public void A_prone_unit_that_crawled_two_squares_stands_by_the_action()
    {
        var s = Prone(Fight(), P1);
        s = Ok(s, new MoveCommand(P1, Direction.E)).State;
        s = Ok(s, new MoveCommand(P1, Direction.E)).State;
        Assert.Equal(new GridPos(2, 1), s.FindUnit(P1)!.Pos);
        Assert.Equal(4, s.FindUnit(P1)!.Budget.MovementUsed);
        Assert.Equal(2, Turns.MovementLeft(R, s, P1));
        Assert.Equal(3, Turns.StandCost(R, s, P1));

        var stood = Ok(s, new StandCommand(P1));
        Assert.Equal(1, stood.State.FindUnit(P1)!.Budget.ActionsUsed);
        Assert.Equal(4, stood.State.FindUnit(P1)!.Budget.MovementUsed);
        Assert.False(Holds(stood.State, Catalogue.Prone, P1));
    }

    // --- Routes and refusals ---

    [Fact]
    public void Grappled_and_prone_stands_by_the_action()
    {
        var s = Fight();
        var e3 = s.FindUnit(E3)!;
        s = s with { Units = s.Units.SetItem(s.Units.IndexOf(e3), e3 with { Pos = new GridPos(1, 1) }) };
        var (_, grappled, outcome, _) = Conditions.Run(
            R, s, new ConditionApplication(Catalogue.Grappled, P1, new EffectSource(E3), ConditionEntry.SkillAction));
        Assert.Equal(ConditionOutcomeKind.Applied, outcome.Kind);
        s = Prone(grappled, P1);
        Assert.Equal(0, Effects.Number(R, s, P1, "speed"));
        Assert.Equal(0, Turns.MovementLeft(R, s, P1));

        var stood = Ok(s, new StandCommand(P1));
        Assert.Equal(1, stood.State.FindUnit(P1)!.Budget.ActionsUsed);
        Assert.Equal(0, stood.State.FindUnit(P1)!.Budget.MovementUsed);
        Assert.Contains(new UnitStood(P1, StandRoute.Action), stood.Events);
        Assert.False(Holds(stood.State, Catalogue.Prone, P1));
        Assert.True(Holds(stood.State, Catalogue.Grappled, P1));
    }

    [Fact]
    public void Dazed_with_the_bonus_spent_cannot_take_the_action_route()
    {
        var s = Insert(Prone(Fight(), P1), Catalogue.Dazed, P1, E3);
        Refused(Used(s, P1, movement: 4, bonus: true), P1, CommandError.ActionDenied);

        // With the bonus unspent the action is open; with the cost in movement left, the denial is never read.
        Assert.Equal(1, Ok(Used(s, P1, movement: 4), new StandCommand(P1)).State.FindUnit(P1)!.Budget.ActionsUsed);
        Assert.Equal(3, Ok(Used(s, P1, movement: 0, bonus: true), new StandCommand(P1)).State.FindUnit(P1)!.Budget.MovementUsed);
    }

    [Fact]
    public void Stunned_or_Surprised_stand_is_MovementDenied()
    {
        foreach (var id in new[] { Catalogue.Stunned, Catalogue.Surprised })
        {
            var s = Insert(Prone(Fight(), P1), id, P1, E3);
            Assert.True(Conditions.HasFlag(R, s, P1, Conditions.NoOwnMovementFlag), id);

            // With the cost in movement left, and in the gap (where the action is also denied): MovementDenied both times.
            Refused(s, P1, CommandError.MovementDenied);
            Refused(Used(s, P1, movement: 4), P1, CommandError.MovementDenied);
        }
    }

    [Fact]
    public void Not_prone_is_refused_NotProne()
    {
        Refused(Fight(), P1, CommandError.NotProne);
        Refused(Calm(), P1, CommandError.NotProne);

        // Another unit's Prone does not count, and NotProne comes before MovementDenied.
        Refused(Prone(Fight(), P2), P1, CommandError.NotProne);
        Refused(Insert(Fight(), Catalogue.Stunned, P1, E3), P1, CommandError.NotProne);
    }

    [Fact]
    public void Not_your_turn_is_refused()
    {
        // P2 is prone, but it is P1's turn; NotYourTurn comes before NotProne.
        Refused(Prone(Fight(), P2), P2, CommandError.NotYourTurn);
        Refused(Fight(), P2, CommandError.NotYourTurn);
        Refused(Fight(), new UnitId(9), CommandError.UnknownUnit);

        // A vacated turn and the fight held before round 1 are held by no one.
        var s = Prone(Fight(), P1);
        Refused(s with { Combat = s.Combat! with { BeforeRound1 = true } }, P1, CommandError.NotYourTurn);
    }

    // --- Events ---

    [Fact]
    public void UnitStood_fires_unitStood_triggers_before_Prone_ends_Triggered()
    {
        var s = Effects.Apply(Prone(Fight(), P1), Watch, P1, new EffectSource(P1));
        long prone = s.Effects.Single(e => e.EffectId == Catalogue.Prone && e.Holder == P1).Seq;

        var events = Ok(s, new StandCommand(P1)).Events;
        int stood = events.IndexOf(new UnitStood(P1, StandRoute.Movement));
        int fired = events.ToList().FindIndex(e => e is EffectApplied { EffectId: Mark, Holder: var h } && h == P1);
        int ended = events.IndexOf(new ConditionEnded(prone, Catalogue.Prone, P1, ConditionEndReason.Triggered));
        Assert.Equal(0, stood);
        Assert.True(fired > stood, string.Join(", ", events));
        Assert.True(ended > fired, string.Join(", ", events));
    }

    // --- Out of combat ---

    [Fact]
    public void Out_of_combat_Stand_is_a_tick_and_ends_Prone()
    {
        var s = Prone(Calm(), P1);
        long prone = s.Effects.Single(e => e.EffectId == Catalogue.Prone && e.Holder == P1).Seq;

        var stood = Ok(s, new StandCommand(P1));
        Assert.Equal(s.Tick + 1, stood.State.Tick);
        Assert.Contains(new TickAdvanced(s.Tick + 1), stood.Events);
        Assert.Contains(new UnitStood(P1, StandRoute.Movement), stood.Events);
        Assert.Contains(new ConditionEnded(prone, Catalogue.Prone, P1, ConditionEndReason.Triggered), stood.Events);
        Assert.False(Holds(stood.State, Catalogue.Prone, P1));
        Assert.Equal(default, stood.State.FindUnit(P1)!.Budget);
        Assert.Equal(new GridPos(0, 1), stood.State.FindUnit(P1)!.Pos);

        // It costs nothing, so a spent budget does not matter (the tick resets it anyway).
        Assert.True(Stand(Used(s, P1, movement: 6, actions: 1), P1).Ok);

        // A denied stand out of combat is refused, not a wait: no tick passes.
        Refused(Insert(s, Catalogue.Stunned, P1, E3), P1, CommandError.MovementDenied);
    }

    [Fact]
    public void Out_of_combat_a_speed_0_prone_unit_stands_free_as_a_tick()
    {
        // Task 4 ruling: out of combat nothing spends budget, and standing is not moving, so speed 0 (Grappled) does not
        // refuse the stand; it is a tick, and the grapple stays.
        var (_, grappled, outcome, _) = Conditions.Run(
            R, Calm(), new ConditionApplication(Catalogue.Grappled, P1, new EffectSource(E3), ConditionEntry.SkillAction));
        Assert.Equal(ConditionOutcomeKind.Applied, outcome.Kind);
        var s = Prone(grappled, P1);
        Assert.Equal(0, Effects.Number(R, s, P1, "speed"));

        var stood = Ok(s, new StandCommand(P1));
        Assert.Equal(s.Tick + 1, stood.State.Tick);
        Assert.Contains(new UnitStood(P1, StandRoute.Movement), stood.Events);
        Assert.False(Holds(stood.State, Catalogue.Prone, P1));
        Assert.True(Holds(stood.State, Catalogue.Grappled, P1));
        Assert.Equal(default, stood.State.FindUnit(P1)!.Budget);
    }

    // --- The log and the held set ---

    [Fact]
    public void A_stand_command_round_trips_in_the_log()
    {
        var log = new CommandLog(7, [new MoveCommand(P1, Direction.E), new StandCommand(P1)]);
        var json = log.Save();
        Assert.Contains("{\"type\":\"stand\",\"unit\":1}", json);
        var loaded = CommandLog.Load(json);
        Assert.Equal(new StandCommand(P1), loaded.Commands[1]);
        Assert.Equal(json, loaded.Save());

        // A replay of the log ends where the live run does.
        var start = Prone(Calm(), P1);
        var live = Ok(Ok(start, log.Commands[0]).State, log.Commands[1]).State;
        Assert.Equal(Snapshot.Save(live), Snapshot.Save(Replay.Run(start, loaded.Commands, R)));

        // A stand carries only its unit.
        const string Stand = "{\"type\":\"stand\",\"unit\":1}";
        foreach (var bad in new[]
        {
            "{\"type\":\"stand\",\"unit\":1,\"dir\":\"E\"}",
            "{\"type\":\"stand\",\"unit\":1,\"decision\":1}",
            "{\"type\":\"stand\",\"unit\":1,\"option\":0}",
            "{\"type\":\"stand\",\"unit\":1,\"ability\":\"test.strike\"}",
            "{\"type\":\"stand\",\"unit\":1,\"mode\":\"Never\"}",
            "{\"type\":\"stand\"}",
        })
        {
            Assert.Throws<SnapshotFormatException>(() => CommandLog.Load(json.Replace(Stand, bad)));
        }
    }

    [Fact]
    public void The_held_set_refuses_UnitStood_and_GrappleEscaped_and_covers_every_use_raisable_rule_event()
    {
        var asked = Engine.Apply(HeldEventsTests.AskFight(), HeldEventsTests.StrikeBoth, AbilityFixtures.HeldRules).State;
        var frame = asked.Resolution!;

        void Check(GameState s) =>
            GameState.CheckRunState(s.Units, s.Hero, s.Combat, s.Ended, s.NextEventSeq, s.Pending, s.Resolution, s.Moving, s.Items);

        GameState Holding(GameEvent e) => asked with { Resolution = frame with { Held = [e] } };

        // Not held: GrappleEscaped comes from the Escape command alone (M1-14a plan call 7), and UnitStood from Stand, from
        // Escape and from a use that heals with Grim Resolve (M1-21b). A heal has no resolve and no damage
        // (AbilityRules.CheckHeal), so that use never suspends, and the carry closes. A step that lets a heal ask a question
        // must add UnitStood to the held set. Frame validation, the save and the digest all refuse them, and a save naming
        // them does not load.
        foreach (var e in new GameEvent[] { new UnitStood(P1, StandRoute.Movement), new GrappleEscaped(P1, E3) })
        {
            var s = Holding(e);
            Assert.Throws<ArgumentException>(() => Check(s));
            Assert.Throws<InvalidOperationException>(() => Snapshot.Save(s));
            Assert.Throws<ArgumentException>(() => StateDigest.Of(s));
        }

        var json = Snapshot.Save(asked);
        const string Held = "\"held\":[{\"type\":\"unitDied\",\"unit\":1,\"at\":{\"x\":1,\"y\":1}}]";
        Assert.Contains(Held, json);
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace(Held, "\"held\":[{\"type\":\"unitStood\",\"unit\":1}]")));
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace(Held, "\"held\":[{\"type\":\"grappleEscaped\",\"unit\":1}]")));

        // Every other core rule event can be raised by a use that suspends, so each is in the held set: validated, saved,
        // loaded and digested. A new rule event must join the held set or this exclusion list.
        var excluded = new[] { typeof(CombatStarted), typeof(TurnStarted), typeof(TurnEnded), typeof(UnitStood), typeof(GrappleEscaped) };
        var samples = new GameEvent[]
        {
            new AbilityResolved(P2, AbilityFixtures.TwoStrike),
            new ConditionApplied(4, "cond.prone", P1, new EffectSource(P2), 1, true),
            new ConditionEnded(4, "cond.prone", P1, ConditionEndReason.Triggered),
            new UnitDied(P1, new GridPos(0, 1)),
            new UnitMoved(P2, new GridPos(2, 1), new GridPos(3, 1)),
        };
        foreach (var rule in RuleEvents.Core.Where(r => !excluded.Contains(r.EventType)))
        {
            var sample = samples.SingleOrDefault(e => e.GetType() == rule.EventType);
            Assert.True(sample is not null, $"Rule event {rule.Id} ({rule.EventType.Name}) is neither held nor excluded.");
            var s = Holding(sample);
            Check(s);
            var saved = Snapshot.Save(s);
            Assert.Equal([sample], Snapshot.Load(saved).Resolution!.Held.ToArray());
            Assert.NotEqual(StateDigest.Of(asked), StateDigest.Of(s));
        }
    }
}
