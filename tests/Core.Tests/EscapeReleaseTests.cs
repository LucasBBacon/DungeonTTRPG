using System.Collections.Immutable;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;
using Dungeon.Sim.Tools;
using Xunit;

namespace Dungeon.Core.Tests;

// The classes share their names with their namespaces, so name them explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// M1-14a Task 6 (plan call 7; CO 18.4; RR10 2.1 item 3 and 6.3; Review Focus 2): the Escape and Release commands, on
/// the repository's content. Escape spends the action and contests Athletics or Acrobatics against 10 + the holder's
/// Fortitude; a success raises <see cref="GrappleEscaped"/>, which ends Grappled through its trigger (Grappling follows
/// through the link), and stands a Prone unit for free. Release ends the holder's grapple at no cost.
/// </summary>
public class EscapeReleaseTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId P2 = new(2);
    private static readonly UnitId E3 = new(3);
    private static readonly UnitId E4 = new(4);

    private static readonly RulesContext R =
        RulesContext.Create(ContentLoader.Load(ContentDirectory.Read(Path.Combine(RepoRoot.Find(), "content"))));

    private static GridPos P(int x, int y) => new(x, y);

    private static readonly GridMap Open = GridMap.Parse(".......", ".......", ".......", ".......", ".......");

    // P1 (party) at (2,2), P2 (party) at (3,2), E3 (enemy) at (2,3), E4 (enemy) at (3,3). Out of combat.
    private static GameState Calm(ulong seed = 7) =>
        GameState.Create(
            Open,
            [
                Fixtures.U(1, 2, 2),
                Fixtures.U(2, 3, 2),
                new Unit(E3, P(2, 3), Faction.Enemy, [], Fixtures.EnemyStats, 12),
                new Unit(E4, P(3, 3), Faction.Enemy, [], Fixtures.EnemyStats, 12),
            ],
            seed,
            hero: P1);

    // Calm() in a fight, in round 1, P1's turn first.
    private static GameState Fight(ulong seed = 7) => AbilityFixtures.InCombat(Calm(seed), 1, 2, 3, 4);

    // Fight() with P1 held by E3.
    private static GameState Held(ulong seed = 7) => Grapple(Fight(seed), E3, P1);

    private static GameState Grapple(GameState s, UnitId source, UnitId held)
    {
        var (_, next, outcome, _) = Conditions.Run(
            R, s, new ConditionApplication(Conditions.GrappledId, held, new EffectSource(source), ConditionEntry.SkillAction));
        Assert.Equal(ConditionOutcomeKind.Applied, outcome.Kind);
        return next;
    }

    private static GameState Insert(GameState s, string id, UnitId holder) =>
        Conditions.Insert(R, s, id, holder, new EffectSource(holder), ConditionInsert.None).Next;

    private static GameState Edit(GameState s, UnitId id, Func<Unit, Unit> f)
    {
        var u = s.FindUnit(id)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), f(u)) };
    }

    private static GameState Budget(GameState s, UnitId id, Func<TurnBudget, TurnBudget> f) =>
        Edit(s, id, u => u with { Budget = f(u.Budget) });

    private static StepResult Apply(GameState s, Command c) => Engine.Apply(s, c, R);

    private static GameState Ok(GameState s, Command c)
    {
        var r = Apply(s, c);
        Assert.True(r.Ok, r.Error.ToString());
        return r.State;
    }

    private static void AssertRefused(GameState s, Command c, CommandError e)
    {
        var r = Apply(s, c);
        Assert.Equal(e, r.Error);
        Assert.Same(s, r.State);
        Assert.Empty(r.Events);
    }

    // The first seed whose Escape is accepted and whose contest goes `success`'s way.
    private static (GameState Before, StepResult After) Seeded(Func<ulong, GameState> make, Command c, bool success)
    {
        for (ulong seed = 1; seed < 2000; seed++)
        {
            var s = make(seed);
            var r = Apply(s, c);
            Assert.True(r.Ok, r.Error.ToString());
            if (r.Events.OfType<SkillContested>().Single().Success == success)
            {
                return (s, r);
            }
        }

        throw new InvalidOperationException("No seed gives the wanted outcome.");
    }

    private static bool Holds(GameState s, UnitId unit, string condition) =>
        s.Effects.Any(e => e.EffectId == condition && e.Holder == unit);

    private static long Seq(GameState s, UnitId holder, string condition) =>
        s.Effects.Single(e => e.EffectId == condition && e.Holder == holder).Seq;

    private static long Left(GameState s, UnitId unit) => Turns.MovementLeft(R, s, unit);

    private static readonly EscapeCommand Athletics = new(P1, Skill.Athletics);

    // --- Escape ---

    [Fact]
    public void Escape_in_the_same_turn_gives_back_speed_minus_movement_used()
    {
        // RR10 6.3: "Escape in the same turn gives back speed minus movement used." A speed-6 unit moves 2 and is
        // Grappled (movement left 0); Escape succeeds; movement left is 4.
        GameState Make(ulong seed)
        {
            var s = Ok(Ok(Fight(seed), new MoveCommand(P1, Direction.N)), new MoveCommand(P1, Direction.S));
            Assert.Equal(6, Effects.Number(R, s, P1, "speed"));
            Assert.Equal(2, s.FindUnit(P1)!.Budget.MovementUsed);
            s = Grapple(s, E3, P1);
            Assert.Equal(0, Left(s, P1));
            return s;
        }

        var (_, won) = Seeded(Make, Athletics, success: true);
        Assert.False(Holds(won.State, P1, Conditions.GrappledId));
        Assert.Equal(2, won.State.FindUnit(P1)!.Budget.MovementUsed);
        Assert.Equal(4, Left(won.State, P1));
    }

    [Fact]
    public void The_grant_counts_again_after_Escape()
    {
        // RR10 2.1 item 3: speed 0 overrides granted movement, which counts again if speed returns in the same turn; RR10
        // 6.3: movement left is speed + granted − used. A Dash while Grappled grants 0 (D-18: the speed at the Dash), and
        // Escape needs the action the Dash spends, so the grant here is one made before the grab: 6 granted, 2 used.
        GameState Make(ulong seed)
        {
            var s = Budget(Held(seed), P1, b => b with { MovementGranted = 6, MovementUsed = 2 });
            Assert.Equal(0, Left(s, P1));
            return s;
        }

        var (_, won) = Seeded(Make, Athletics, success: true);
        var budget = won.State.FindUnit(P1)!.Budget;
        Assert.Equal(6, budget.MovementGranted);
        Assert.Equal(2, budget.MovementUsed);
        Assert.Equal(6 + 6 - 2, Left(won.State, P1));
    }

    [Fact]
    public void Escape_success_while_Prone_stands_free()
    {
        // Review Focus 2: the command's events SkillContested, GrappleEscaped, UnitStood(Free); then the dispatcher's ends,
        // which join the queue after the command's events (TriggerDispatch), each after the event that triggers it: one
        // Grappled (Triggered), one Grappling (through its link, Ended), one Prone (Triggered).
        var (before, won) = Seeded(x => Insert(Held(x), Conditions.ProneId, P1), Athletics, success: true);
        long grappled = Seq(before, P1, Conditions.GrappledId);
        long grappling = Seq(before, E3, Conditions.GrapplingId);
        long prone = Seq(before, P1, Conditions.ProneId);

        var contest = Assert.IsType<SkillContested>(won.Events[0]);
        var setup = Contests.PrepareSkillVsUnit(R, before, P1, Skill.Athletics, E3, Defence.Fortitude);
        Assert.Equal(
            new SkillContested(P1, E3, AbilityModel.SkillScope.Target, Skill.Athletics, Defence.Fortitude, contest.Natural,
                contest.Natural + setup.Bonus, setup.Target, setup.Mode, true),
            contest);
        Assert.Equal(10 + Effects.Number(R, before, E3, StatIds.Number(Save.Fortitude)), contest.Target);
        Assert.Equal(
            new GameEvent[]
            {
                contest,
                new GrappleEscaped(P1, E3),
                new UnitStood(P1, StandRoute.Free),
                new ConditionEnded(grappled, Conditions.GrappledId, P1, ConditionEndReason.Triggered),
                new ConditionEnded(grappling, Conditions.GrapplingId, E3, ConditionEndReason.Ended),
                new ConditionEnded(prone, Conditions.ProneId, P1, ConditionEndReason.Triggered),
            },
            won.Events.ToArray());

        Assert.False(Holds(won.State, P1, Conditions.GrappledId));
        Assert.False(Holds(won.State, E3, Conditions.GrapplingId));
        Assert.False(Holds(won.State, P1, Conditions.ProneId));
        var budget = won.State.FindUnit(P1)!.Budget;
        Assert.Equal(1, budget.ActionsUsed);
        Assert.Equal(0, budget.MovementUsed);
        Assert.Equal(6, Left(won.State, P1));

        // The escape cure is never applied: Escape ends Grappled through its trigger.
        Assert.DoesNotContain(won.Events, e => e is ConditionEnded { Reason: ConditionEndReason.Cured });
    }

    [Fact]
    public void Escape_failure_spends_the_action_and_keeps_the_grapple()
    {
        var (before, lost) = Seeded(x => Insert(Held(x), Conditions.ProneId, P1), Athletics, success: false);
        var contest = Assert.IsType<SkillContested>(Assert.Single(lost.Events));
        Assert.False(contest.Success);
        Assert.Equal(E3, contest.Against);

        // Only the action and the combat stream move; Grappled, Grappling and Prone all stay.
        Assert.Equal(before.Effects, lost.State.Effects);
        Assert.Equal(1, lost.State.FindUnit(P1)!.Budget.ActionsUsed);
        Assert.Equal(before.FindUnit(P1)!.Budget with { ActionsUsed = 1 }, lost.State.FindUnit(P1)!.Budget);
        Assert.NotEqual(before.Rng.Combat, lost.State.Rng.Combat);
        Assert.Equal(0, Left(lost.State, P1));
    }

    [Fact]
    public void Escape_refusals()
    {
        // Plan call 7's order: UnknownUnit, NotInCombat, NotYourTurn, InvalidOption, NotGrappled, ActionDenied,
        // NoActionLeft. Each refusal is free: the same state and no events.
        AssertRefused(Held(), new EscapeCommand(new UnitId(9), Skill.Athletics), CommandError.UnknownUnit);

        // Out of combat (Grappled is combatOnly, so there is nothing to escape): no tick, no draw.
        AssertRefused(Calm(), Athletics, CommandError.NotInCombat);
        AssertRefused(Calm(), new EscapeCommand(P1, Skill.Stealth), CommandError.NotInCombat);

        AssertRefused(Grapple(Held(), E4, P2), new EscapeCommand(P2, Skill.Athletics), CommandError.NotYourTurn);

        AssertRefused(Held(), new EscapeCommand(P1, Skill.Stealth), CommandError.InvalidOption);
        AssertRefused(Fight(), new EscapeCommand(P1, Skill.Perception), CommandError.InvalidOption);

        AssertRefused(Fight(), Athletics, CommandError.NotGrappled);
        AssertRefused(Grapple(Fight(), P1, E3), Athletics, CommandError.NotGrappled);

        var stunned = Insert(Held(), "cond.stunned", P1);
        Assert.True(Holds(stunned, P1, Conditions.GrappledId));
        AssertRefused(stunned, Athletics, CommandError.ActionDenied);

        AssertRefused(Budget(Held(), P1, b => b with { ActionsUsed = 1 }), Athletics, CommandError.NoActionLeft);
    }

    [Fact]
    public void Escape_with_Acrobatics_rolls_Acrobatics()
    {
        // Dexterity 3, Strength 0: Acrobatics adds 3, Athletics 0.
        GameState Nimble(ulong seed) =>
            Edit(Held(seed), P1, u => u with { Stats = u.Stats with { Abilities = new Abilities(0, 3, 0, 0, 0, 0) } });

        var acrobatics = Apply(Nimble(7), new EscapeCommand(P1, Skill.Acrobatics));
        Assert.True(acrobatics.Ok, acrobatics.Error.ToString());
        var contest = acrobatics.Events.OfType<SkillContested>().Single();
        Assert.Equal(Skill.Acrobatics, contest.Skill);
        Assert.Equal(Defence.Fortitude, contest.Defence);
        Assert.Equal(3, contest.Total - contest.Natural);

        var athletics = Apply(Nimble(7), Athletics).Events.OfType<SkillContested>().Single();
        Assert.Equal(Skill.Athletics, athletics.Skill);
        Assert.Equal(0, athletics.Total - athletics.Natural);
    }

    // --- Release ---

    [Fact]
    public void Release_ends_both_halves_at_no_cost()
    {
        // CO 18.4: "Release is free." It works with the action spent, and spends nothing.
        var s = Budget(Grapple(Fight(), P1, E3), P1, b => b with { ActionsUsed = 1, MovementUsed = 6 });
        long grappled = Seq(s, E3, Conditions.GrappledId);
        long grappling = Seq(s, P1, Conditions.GrapplingId);

        var r = Apply(s, new ReleaseCommand(P1));
        Assert.True(r.Ok, r.Error.ToString());
        Assert.Equal(
            new GameEvent[]
            {
                new ConditionEnded(grappled, Conditions.GrappledId, E3, ConditionEndReason.Ended),
                new ConditionEnded(grappling, Conditions.GrapplingId, P1, ConditionEndReason.Ended),
            },
            r.Events.ToArray());
        Assert.False(Holds(r.State, E3, Conditions.GrappledId));
        Assert.False(Holds(r.State, P1, Conditions.GrapplingId));
        Assert.Equal(s.FindUnit(P1)!.Budget, r.State.FindUnit(P1)!.Budget);
        Assert.Equal(s.Rng, r.State.Rng);
        Assert.Equal(s.Tick, r.State.Tick);
    }

    [Fact]
    public void Release_without_a_grapple_is_NotGrappling()
    {
        AssertRefused(Fight(), new ReleaseCommand(P1), CommandError.NotGrappling);

        // The held unit is not the grappler.
        AssertRefused(Held(), new ReleaseCommand(P1), CommandError.NotGrappling);

        // The order: UnknownUnit, NotInCombat, NotYourTurn, NotGrappling.
        AssertRefused(Fight(), new ReleaseCommand(new UnitId(9)), CommandError.UnknownUnit);
        AssertRefused(Calm(), new ReleaseCommand(P1), CommandError.NotInCombat);
        AssertRefused(Held(), new ReleaseCommand(E3), CommandError.NotYourTurn);
    }

    // --- The log ---

    [Fact]
    public void Escape_and_Release_round_trip_through_the_command_log()
    {
        var log = new CommandLog(7, [new ReleaseCommand(P1), new EndTurnCommand(P1), new EscapeCommand(P2, Skill.Acrobatics)]);
        var json = log.Save();
        const string Release = "{\"type\":\"release\",\"unit\":1}";
        const string Escape = "{\"type\":\"escape\",\"unit\":2,\"skill\":\"Acrobatics\"}";
        Assert.Contains(Release, json);
        Assert.Contains(Escape, json);
        var loaded = CommandLog.Load(json);
        Assert.Equal(log.Commands.ToArray(), loaded.Commands.ToArray());
        Assert.Equal(json, loaded.Save());

        // A replay of the log ends where the live run does.
        var start = Grapple(Grapple(Fight(), P1, E3), E4, P2);
        var live = start;
        foreach (var c in log.Commands)
        {
            live = Ok(live, c);
        }

        Assert.False(Holds(live, E3, Conditions.GrappledId));
        Assert.Equal(Snapshot.Save(live), Snapshot.Save(Replay.Run(start, loaded.Commands, R)));

        // The skill is written only for an escape, which needs one; a release carries only its unit.
        foreach (var (line, bad) in new[]
        {
            (Escape, "{\"type\":\"escape\",\"unit\":2}"),
            (Escape, "{\"type\":\"escape\",\"unit\":2,\"skill\":\"Juggling\"}"),
            (Escape, "{\"type\":\"escape\",\"skill\":\"Acrobatics\"}"),
            (Escape, "{\"type\":\"escape\",\"unit\":2,\"dir\":\"E\",\"skill\":\"Acrobatics\"}"),
            (Escape, "{\"type\":\"escape\",\"unit\":2,\"decision\":1,\"skill\":\"Acrobatics\"}"),
            (Escape, "{\"type\":\"escape\",\"unit\":2,\"ability\":\"act.dash\",\"skill\":\"Acrobatics\"}"),
            (Release, "{\"type\":\"release\",\"unit\":1,\"skill\":\"Athletics\"}"),
            (Release, "{\"type\":\"release\",\"unit\":1,\"dir\":\"E\"}"),
            (Release, "{\"type\":\"release\",\"unit\":1,\"option\":0}"),
            (Release, "{\"type\":\"release\"}"),
            (Release, "{\"type\":\"endTurn\",\"unit\":1,\"skill\":\"Athletics\"}"),
            (Release, "{\"type\":\"move\",\"unit\":1,\"dir\":\"E\",\"skill\":\"Athletics\"}"),
            (Release, "{\"type\":\"stand\",\"unit\":1,\"skill\":\"Athletics\"}"),
        })
        {
            Assert.Throws<SnapshotFormatException>(() => CommandLog.Load(json.Replace(line, bad)));
        }

        // An undefined skill cannot be saved.
        Assert.Throws<InvalidOperationException>(() => new CommandLog(7, [new EscapeCommand(P1, (Skill)99)]).Save());
    }
}
