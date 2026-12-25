using Dungeon.Core.Combat;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-20c Task 1 (VG 7.4; plan calls 2 to 4): the budget's stopped marker and its two baselines. They are saved (version
/// 27), digested, cleared with the budget, bounded by the turn's counts, and refused in an opener charge and on a unit
/// outside combat.
/// </summary>
public class StoppedBudgetTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId P2 = new(2);
    private static readonly UnitId E3 = new(3);

    private static readonly RulesContext R = RulesContext.Create(Catalogue.Content);

    // P1 and P2 (party) at (2,2) and (3,2), E3 (enemy, 12 HP) at (2,3); out of combat.
    private static GameState Calm() =>
        GameState.Create(
            GridMap.Parse(".........", ".........", ".........", ".........", "........."),
            [
                Fixtures.U(1, 2, 2),
                Fixtures.U(2, 3, 2),
                new Unit(E3, new GridPos(2, 3), Faction.Enemy, [], Fixtures.EnemyStats, 12),
            ],
            7,
            hero: P1);

    // As Calm, in round 1 of a fight in the order P1, P2, E3, P1 holding the turn.
    private static GameState Fight() => AbilityFixtures.InCombat(Calm(), 1, 2, 3);

    private static TurnBudget Budget(GameState s, UnitId unit) => s.FindUnit(unit)!.Budget;

    private static GameState WithBudget(GameState s, UnitId unit, TurnBudget budget)
    {
        var u = s.FindUnit(unit)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), u with { Budget = budget }) };
    }

    // P1 stopped after 2 squares with 6 granted, then 3 granted and 1 used.
    private static readonly TurnBudget Held =
        new(3, 1, false, false, false, false, MovementGranted: 9, Stopped: true, StopGranted: 6, StopUsed: 2);

    [Fact]
    public void WithStop_takes_both_counts_and_keeps_the_rest()
    {
        var budget = new TurnBudget(2, 1, true, false, true, false, MovementGranted: 6);
        Assert.Equal(budget with { Stopped = true, StopGranted = 6, StopUsed = 2 }, budget.WithStop());
        Assert.Equal(Held with { StopGranted = 9, StopUsed = 3 }, Held.WithStop());
    }

    [Fact]
    public void A_stop_round_trips_and_reaches_the_digest()
    {
        var stopped = WithBudget(Fight(), P1, Held);

        var json = Snapshot.Save(stopped);
        Assert.Contains("\"extraActions\":0,\"stopped\":true,\"stopGranted\":6,\"stopUsed\":2}", json);
        var loaded = Snapshot.Load(json);
        Assert.Equal(Held, Budget(loaded, P1));
        Assert.Equal(json, Snapshot.Save(loaded));

        // Each of the three fields reaches the digest, on the unit that holds it.
        var digests = new[]
        {
            Held, Held with { StopGranted = 5 }, Held with { StopUsed = 1 }, Held with { StopGranted = 0, StopUsed = 0 },
            Held with { Stopped = false, StopGranted = 0, StopUsed = 0 },
        }.Select(b => StateDigest.Of(WithBudget(stopped, P1, b))).Append(StateDigest.Of(WithBudget(Fight(), P2, Held))).ToArray();
        Assert.Equal(digests.Length, digests.Distinct().Count());
        Assert.Equal(digests[0], StateDigest.Of(loaded));
    }

    [Theory]
    [InlineData("stopped", "false")]
    [InlineData("stopGranted", "0")]
    [InlineData("stopUsed", "0")]
    public void A_save_missing_a_stop_field_is_a_format_error(string field, string value)
    {
        var json = Snapshot.Save(Calm());
        Assert.Contains($",\"{field}\":{value}", json);

        // Type only: the JsonRequired path's message is System.Text.Json's.
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace($",\"{field}\":{value}", "")));

        var nulled = Assert.Throws<SnapshotFormatException>(
            () => Snapshot.Load(json.Replace($"\"{field}\":{value}", $"\"{field}\":null")));
        Assert.Contains($"budget {field} is missing", nulled.Message);
    }

    // A log names no rules version, so the save version alone refuses one made before the stop.
    [Fact]
    public void A_version_26_save_and_log_are_refused_by_version()
    {
        string v26 = Snapshot.Save(Calm())
            .Replace(SaveText.Version, "\"version\":26", StringComparison.Ordinal)
            .Replace(",\"stopped\":false,\"stopGranted\":0,\"stopUsed\":0", "", StringComparison.Ordinal);
        Assert.DoesNotContain("stopped", v26, StringComparison.Ordinal);
        Assert.Equal(26, Assert.Throws<SnapshotVersionException>(() => Snapshot.Load(v26)).Found);

        Assert.Equal(26, Assert.Throws<SnapshotVersionException>(
            () => CommandLog.Load("{\"version\":26,\"seed\":7,\"commands\":[{\"type\":\"endTurn\",\"unit\":1}]}")).Found);
    }

    // Held is 9 granted and 3 used, stopped at 6 and 2.
    [Theory]
    [InlineData("\"stopGranted\":6", "\"stopGranted\":-1", "was stopped at -1 granted and 2 used")]
    [InlineData("\"stopGranted\":6", "\"stopGranted\":10", "was stopped at 10 granted and 2 used")]
    [InlineData("\"stopUsed\":2", "\"stopUsed\":-1", "was stopped at 6 granted and -1 used")]
    [InlineData("\"stopUsed\":2", "\"stopUsed\":4", "was stopped at 6 granted and 4 used")]
    [InlineData("\"stopped\":true", "\"stopped\":false", "is not stopped but holds a stop at 6 granted and 2 used.")]
    [InlineData("\"stopped\":true,\"stopGranted\":6", "\"stopped\":false,\"stopGranted\":0", "is not stopped but holds a stop at 0 granted and 2 used.")]
    [InlineData("\"stopped\":true,\"stopGranted\":6,\"stopUsed\":2", "\"stopped\":false,\"stopGranted\":6,\"stopUsed\":0", "is not stopped but holds a stop at 6 granted and 0 used.")]
    public void A_stop_that_no_turn_can_make_is_refused(string from, string to, string message)
    {
        var json = Snapshot.Save(WithBudget(Fight(), P1, Held));
        Assert.Contains(from, json);
        var ex = Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace(from, to)));
        Assert.Contains(message, ex.Message);
    }

    // The bounds themselves load: a stop at the turn's full counts, and one at 0.
    [Fact]
    public void A_stop_at_0_and_at_the_full_counts_loads()
    {
        foreach (var held in new[] { Held with { StopGranted = 9, StopUsed = 3 }, Held with { StopGranted = 0, StopUsed = 0 } })
        {
            Assert.Equal(held, Budget(Snapshot.Load(Snapshot.Save(WithBudget(Fight(), P1, held))), P1));
        }
    }

    [Fact]
    public void An_opener_charge_never_holds_a_stop()
    {
        var action = new TurnBudget(0, 1, false, false, false, false);
        foreach (var bad in new[] { action with { Stopped = true }, action with { StopGranted = 1 }, action with { StopUsed = 1 } })
        {
            var held = WithBudget(Turns.BeginCombat(R, Calm()).Next, P1, bad);
            var ex = Assert.Throws<ArgumentException>(() => Turns.MarkOpener(held, P1, new OpenerCharge(bad, [])));
            Assert.Contains("has an opener charge that holds a stop; an opener is never stopped.", ex.Message);
        }

        // The control: the same mark without it is accepted.
        var clean = WithBudget(Turns.BeginCombat(R, Calm()).Next, P1, action);
        Assert.Equal(action, Turns.MarkOpener(clean, P1, new OpenerCharge(action, [])).FindUnit(P1)!.Opener!.Charged);
    }

    [Fact]
    public void A_stop_outside_combat_is_refused()
    {
        var json = Snapshot.Save(Calm());
        var edited = Assert.Throws<SnapshotFormatException>(
            () => Snapshot.Load(json.Replace("\"stopped\":false", "\"stopped\":true")));
        Assert.Contains("unit 1 is stopped outside combat.", edited.Message);
    }

    [Fact]
    public void The_holders_next_turn_starts_without_it()
    {
        // pin: a turn start makes the whole budget fresh. The control is the marker held through P2's turn.
        var s = WithBudget(Fight(), P1, Held);
        s = Engine.Apply(s, new EndTurnCommand(P1), R).State;
        Assert.True(s.Combat!.HoldsTurn(P2));
        Assert.Equal(Held, Budget(s, P1));

        s = Engine.Apply(s, new EndTurnCommand(P2), R).State;
        s = Engine.Apply(s, new EndTurnCommand(E3), R).State;
        Assert.True(s.Combat!.HoldsTurn(P1));
        Assert.Equal(default, Budget(s, P1));
    }

    [Fact]
    public void A_fight_end_clears_it()
    {
        // pin: a fight end makes every budget fresh.
        var won = WithBudget(Fight(), P1, Held);
        var lethal = new DamageRoll([new PartRoll(new DamagePart(DamageType.Slashing, 0, 0, 30), [], 30)], false);
        var (_, over) = CombatEnd.EndIfWon(R, Harm.Deal(R, won, E3, lethal).Next);
        Assert.Null(over.Combat);
        Assert.All(over.Units, u => Assert.Equal(default, u.Budget));
    }
}
