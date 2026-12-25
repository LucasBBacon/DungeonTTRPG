using Dungeon.Core.Combat;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-20b Task 1 (VG 7.3; plan calls 2 to 4): the budget's <see cref="TurnBudget.ExtraActions"/>, the action Onslaught adds
/// to the turn. It is saved (version 26), digested, cleared with the budget, 0 or 1, and refused in an opener charge and on
/// a unit outside combat.
/// </summary>
public class ExtraActionsBudgetTests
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

    // Set by hand after the fight has started: a fight start and a turn start rewrite budgets.
    private static GameState WithExtra(GameState s, UnitId unit, int extra = 1) =>
        WithBudget(s, unit, Budget(s, unit) with { ExtraActions = extra });

    // Mid-turn: the action spent and the extra one still held.
    [Fact]
    public void An_extra_action_round_trips_and_reaches_the_digest()
    {
        var plain = WithBudget(Fight(), P1, new TurnBudget(0, 1, false, false, false, true));
        var extra = WithExtra(plain, P1);

        var json = Snapshot.Save(extra);
        Assert.Contains("\"raised\":false,\"extraActions\":1,\"stopped\":false,\"stopGranted\":0,\"stopUsed\":0}", json);
        var loaded = Snapshot.Load(json);
        Assert.Equal(Budget(extra, P1), Budget(loaded, P1));
        Assert.Equal(1, Budget(loaded, P1).ExtraActions);
        Assert.Equal(json, Snapshot.Save(loaded));

        Assert.NotEqual(StateDigest.Of(plain), StateDigest.Of(extra));
        Assert.Equal(StateDigest.Of(plain), StateDigest.Of(WithExtra(extra, P1, 0)));
        Assert.NotEqual(StateDigest.Of(WithExtra(plain, P2)), StateDigest.Of(extra));
    }

    [Fact]
    public void A_save_missing_extraActions_is_a_format_error()
    {
        var json = Snapshot.Save(Calm());
        Assert.Contains(",\"extraActions\":0", json);

        // Type only: the JsonRequired path's message is System.Text.Json's.
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace(",\"extraActions\":0", "")));

        var nulled = Assert.Throws<SnapshotFormatException>(
            () => Snapshot.Load(json.Replace("\"extraActions\":0", "\"extraActions\":null")));
        Assert.Contains("budget extraActions is missing", nulled.Message);
    }

    // A version 25 save has no extraActions, and a log of rules 37 names no rules version: the save version refuses both.
    [Fact]
    public void A_version_25_save_and_log_are_refused_by_version()
    {
        string v25 = Snapshot.Save(Calm())
            .Replace(SaveText.Version, "\"version\":25", StringComparison.Ordinal)
            .Replace(",\"extraActions\":0", "", StringComparison.Ordinal);
        Assert.DoesNotContain("extraActions", v25, StringComparison.Ordinal);
        Assert.Equal(25, Assert.Throws<SnapshotVersionException>(() => Snapshot.Load(v25)).Found);

        Assert.Equal(25, Assert.Throws<SnapshotVersionException>(
            () => CommandLog.Load("{\"version\":25,\"seed\":7,\"commands\":[{\"type\":\"endTurn\",\"unit\":1}]}")).Found);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    public void Extra_actions_run_0_to_1(int extra)
    {
        var json = Snapshot.Save(WithExtra(Fight(), P1));
        var ex = Assert.Throws<SnapshotFormatException>(
            () => Snapshot.Load(json.Replace("\"extraActions\":1", $"\"extraActions\":{extra}")));
        Assert.Contains($"has extra actions {extra}; it must be 0 to 1.", ex.Message);
    }

    [Fact]
    public void An_opener_charge_never_grants_an_action()
    {
        var action = new TurnBudget(0, 1, false, false, false, false);
        var bad = action with { ExtraActions = 1 };
        var held = WithBudget(Turns.BeginCombat(R, Calm()).Next, P1, bad);

        var ex = Assert.Throws<ArgumentException>(() => Turns.MarkOpener(held, P1, new OpenerCharge(bad, [])));
        Assert.Contains("has an opener charge granting 1 extra actions; an opener never grants.", ex.Message);

        // The control: the same mark without it is accepted.
        Assert.Equal(action, Turns.MarkOpener(held, P1, new OpenerCharge(action, [])).FindUnit(P1)!.Opener!.Charged);
    }

    [Fact]
    public void An_extra_action_outside_combat_is_refused()
    {
        var json = Snapshot.Save(Calm());
        var edited = Assert.Throws<SnapshotFormatException>(
            () => Snapshot.Load(json.Replace("\"extraActions\":0", "\"extraActions\":1")));
        Assert.Contains("unit 1 holds an extra action outside combat.", edited.Message);
    }

    [Fact]
    public void The_holders_next_turn_starts_without_it()
    {
        // pin: a turn start makes the whole budget fresh. The control is the 1 held through P2's turn.
        var s = WithExtra(Fight(), P1);
        s = Engine.Apply(s, new EndTurnCommand(P1), R).State;
        Assert.True(s.Combat!.HoldsTurn(P2));
        Assert.Equal(1, Budget(s, P1).ExtraActions);

        s = Engine.Apply(s, new EndTurnCommand(P2), R).State;
        s = Engine.Apply(s, new EndTurnCommand(E3), R).State;
        Assert.True(s.Combat!.HoldsTurn(P1));
        Assert.Equal(default, Budget(s, P1));
    }

    [Fact]
    public void A_fight_end_clears_it()
    {
        // pin: a fight end makes every budget fresh.
        var won = WithExtra(Fight(), P1);
        var lethal = new DamageRoll([new PartRoll(new DamagePart(DamageType.Slashing, 0, 0, 30), [], 30)], false);
        var (_, over) = CombatEnd.EndIfWon(R, Harm.Deal(R, won, E3, lethal).Next);
        Assert.Null(over.Combat);
        Assert.All(over.Units, u => Assert.Equal(0, u.Budget.ExtraActions));
    }
}
