using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using Dungeon.Sim.Tools;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-17f-1 Task 1 (lead's calls 1 and 2): the budget's <see cref="TurnBudget.Raised"/> bit, Raise's +2 in the shield part
/// until the holder's own next turn starts. It is saved (version 21), digested, cleared with the budget, and refused in an
/// opener charge and on a unit outside combat. Nothing reads it yet: the Raise hook is Task 3.
/// </summary>
public class RaisedBudgetTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId P2 = new(2);
    private static readonly UnitId E3 = new(3);

    private static readonly ContentSet Content =
        ContentLoader.Load(ContentDirectory.Read(Path.Combine(RepoRoot.Find(), "content")));

    private static readonly RulesContext R = RulesContext.Create(Content);

    private static readonly GridMap Open = GridMap.Parse(".........", ".........", ".........", ".........", ".........");

    // P1 and P2 (party) at (2,2) and (3,2), E3 (enemy) at (2,3); out of combat.
    private static GameState Calm() =>
        GameState.Create(
            Open,
            [
                Fixtures.U(1, 2, 2),
                Fixtures.U(2, 3, 2),
                new Unit(E3, new GridPos(2, 3), Faction.Enemy, [], Fixtures.EnemyStats, 12),
            ],
            7,
            hero: P1);

    // As Calm, in round 1 of a fight in the order P1, P2, E3, P1 holding the turn.
    private static GameState Fight() => AbilityFixtures.InCombat(Calm(), 1, 2, 3);

    // A hand-set bit goes on the state after the fight has started: FightReady and StartTurn rewrite budgets.
    private static GameState WithRaised(GameState s, UnitId unit, bool raised = true) =>
        s with { Units = [.. s.Units.Select(u => u.Id == unit ? u with { Budget = u.Budget with { Raised = raised } } : u)] };

    private static TurnBudget Budget(GameState s, UnitId unit) => s.FindUnit(unit)!.Budget;

    [Fact]
    public void A_raised_budget_round_trips_and_reaches_the_digest()
    {
        // pin: passes once it compiles; its control is the Raised = false digest twin.
        var plain = Fight();
        var raised = WithRaised(plain, P1);

        var json = Snapshot.Save(raised);
        Assert.Contains("\"lightAttackAction\":0,\"raised\":true,\"extraActions\":0,\"stopped\":false,\"stopGranted\":0,\"stopUsed\":0}", json);
        var loaded = Snapshot.Load(json);
        Assert.True(Budget(loaded, P1).Raised);
        Assert.Equal(json, Snapshot.Save(loaded));

        Assert.NotEqual(StateDigest.Of(plain), StateDigest.Of(raised));
        Assert.Equal(StateDigest.Of(plain), StateDigest.Of(WithRaised(raised, P1, raised: false)));
        Assert.NotEqual(StateDigest.Of(WithRaised(plain, P2)), StateDigest.Of(raised));
    }

    [Fact]
    public void A_save_missing_raised_is_a_format_error()
    {
        var json = Snapshot.Save(Calm());
        Assert.Contains(",\"raised\":false", json);

        // Type only: the JsonRequired path's message is System.Text.Json's.
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace(",\"raised\":false", "")));

        var nulled = Assert.Throws<SnapshotFormatException>(
            () => Snapshot.Load(json.Replace("\"raised\":false", "\"raised\":null")));
        Assert.Contains("budget raised is missing", nulled.Message);
    }

    [Fact]
    public void An_opener_charge_never_raises()
    {
        var held = Turns.BeginCombat(R, Calm()).Next;
        var action = new TurnBudget(0, 1, false, false, false, false);
        held = WithBudget(held, P1, action with { Raised = true });

        var ex = Assert.Throws<ArgumentException>(
            () => Turns.MarkOpener(held, P1, new OpenerCharge(action with { Raised = true }, [])));
        Assert.Contains("an opener never raises.", ex.Message);

        // The good mark loads; the same mark carrying the bit does not.
        var marked = Turns.MarkOpener(held, P1, new OpenerCharge(action, []));
        var later = marked with { Combat = new CombatState([P2, E3, P1], 0, 1) };
        var json = Snapshot.Save(later);
        const string Charged = "\"charged\":{\"movementUsed\":0,\"actionsUsed\":1,\"bonusUsed\":false,\"reactionUsed\":false,"
            + "\"freeUsed\":false,\"campSpent\":false,\"movementGranted\":0,\"disengaged\":false,\"attacksUsed\":0,\"attacksAllowed\":0,\"actionWeapon\":null,\"bonusWeapon\":null,\"squaresMoved\":0,\"attacksDeclared\":0,\"lightAttackAction\":0,\"raised\":false,\"extraActions\":0,\"stopped\":false,\"stopGranted\":0,\"stopUsed\":0}";
        Assert.Contains(Charged, json);
        Assert.Throws<SnapshotFormatException>(
            () => Snapshot.Load(json.Replace(Charged, Charged.Replace("\"raised\":false", "\"raised\":true"))));
    }

    [Fact]
    public void A_raised_unit_outside_combat_is_refused()
    {
        // GameState.Create does not run the load checks (CheckRunState does, on Load), so call the check on the built state.
        var raised = GameState.Create(
            GridMap.Parse("....."),
            [Fixtures.U(1, 0, 0) with { Budget = default(TurnBudget) with { Raised = true } }],
            7,
            hero: null);
        var ex = Assert.Throws<ArgumentException>(() => GameState.CheckRunState(
            raised.Units, raised.Hero, raised.Combat, raised.Ended, raised.NextEventSeq, raised.Pending, raised.Resolution,
            raised.Moving, raised.Items));
        Assert.Contains("is raised outside combat.", ex.Message);

        // A saved calm state edited to raise a unit is a format error carrying the same text.
        var json = Snapshot.Save(Calm());
        var edited = Assert.Throws<SnapshotFormatException>(
            () => Snapshot.Load(json.Replace("\"raised\":false", "\"raised\":true")));
        Assert.Contains("is raised outside combat.", edited.Message);
    }

    [Fact]
    public void A_fight_end_clears_Raised()
    {
        // pin: passes once it compiles; its control is the in-test Raised == true before the end.
        var won = WithRaised(WithRaised(Fight(), P1), P2);
        Assert.True(Budget(won, P1).Raised);

        var lethal = new DamageRoll([new PartRoll(new DamagePart(DamageType.Slashing, 0, 0, 30), [], 30)], false);
        var (_, killed) = Harm.Deal(R, won, E3, lethal);
        var (_, over) = CombatEnd.EndIfWon(R, killed);
        Assert.Null(over.Combat);
        Assert.All(over.Units, u => Assert.False(u.Budget.Raised));
    }

    private static GameState WithBudget(GameState s, UnitId unit, TurnBudget budget)
    {
        var u = s.FindUnit(unit)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), u with { Budget = budget }) };
    }
}
