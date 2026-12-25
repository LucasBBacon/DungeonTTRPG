using Dungeon.Core.Combat;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-16b-2 Task 3 (WA-38): the TurnBudget attack counters and weapon ids: their shape, save and load checks. Nothing
/// writes them at runtime yet (Task 4), so these tests build the states by hand.
/// </summary>
public class TurnBudgetStateTests
{
    private static GameState WithBudget(TurnBudget budget) =>
        GameState.Create(GridMap.Parse("....."), [Fixtures.U(1, 0, 0) with { Budget = budget }], 7, hero: null);

    [Fact]
    public void A_budget_with_attack_fields_round_trips()
    {
        var budget = new TurnBudget(0, 1, false, false, false, false, AttacksUsed: 1, AttacksAllowed: 2, ActionWeapon: 7);
        var s = WithBudget(budget);
        var json = Snapshot.Save(s);
        Assert.Contains("\"attacksUsed\":1,\"attacksAllowed\":2,\"actionWeapon\":7,\"bonusWeapon\":null,\"squaresMoved\":0,\"attacksDeclared\":0,\"lightAttackAction\":0,\"raised\":false,\"extraActions\":0,\"stopped\":false,\"stopGranted\":0,\"stopUsed\":0}", json);

        var loaded = Snapshot.Load(json);
        Assert.Equal(budget, loaded.Units[0].Budget);
        Assert.Equal(json, Snapshot.Save(loaded));
    }

    [Fact]
    public void A_budget_with_a_bonus_weapon_round_trips()
    {
        var budget = new TurnBudget(0, 0, true, false, false, false, BonusWeapon: 5);
        var json = Snapshot.Save(WithBudget(budget));
        Assert.Contains("\"actionWeapon\":null,\"bonusWeapon\":5,\"squaresMoved\":0,\"attacksDeclared\":0,\"lightAttackAction\":0,\"raised\":false,\"extraActions\":0,\"stopped\":false,\"stopGranted\":0,\"stopUsed\":0}", json);
        Assert.Equal(budget, Snapshot.Load(json).Units[0].Budget);
    }

    [Theory]
    [InlineData("\"attacksUsed\":0", "\"attacksUsed\":-1")]
    [InlineData("\"attacksAllowed\":0", "\"attacksAllowed\":5")]
    [InlineData("\"squaresMoved\":0", "\"squaresMoved\":-1")]
    [InlineData("\"attacksDeclared\":0", "\"attacksDeclared\":-1")]
    [InlineData("\"lightAttackAction\":0", "\"lightAttackAction\":-1")]
    [InlineData("\"lightAttackAction\":0", "\"lightAttackAction\":1")]
    public void A_hand_edited_budget_is_refused(string from, string to)
    {
        var json = Snapshot.Save(WithBudget(new TurnBudget(0, 0, false, false, false, false)));
        Assert.Contains(from, json);
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace(from, to)));
    }

    [Fact]
    public void A_save_missing_an_attack_field_is_a_format_error()
    {
        var json = Snapshot.Save(WithBudget(new TurnBudget(0, 0, false, false, false, false)));
        Assert.Contains(",\"bonusWeapon\":null", json);
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace(",\"bonusWeapon\":null", "")));
        Assert.Contains(",\"actionWeapon\":null", json);
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace(",\"actionWeapon\":null", "")));
    }

    [Fact]
    public void Closed_and_default_counters_are_equal()
    {
        var plain = new TurnBudget(0, 1, false, false, false, false);
        var open = new TurnBudget(0, 1, false, false, false, false, AttacksUsed: 1, AttacksAllowed: 2, ActionWeapon: 3);
        Assert.Equal(plain, open.Closed());
        Assert.True(open.IsAttackOpen);
        Assert.False(plain.IsAttackOpen);

        var spent = open.WithActionSpent();
        Assert.Equal(2, spent.ActionsUsed);
        Assert.Equal(0, spent.AttacksUsed);
        Assert.Equal(0, spent.AttacksAllowed);
        Assert.Null(spent.ActionWeapon);

        // M1-16c-2: the movement fact and the attack record are the turn's, not the action's; both keep them.
        var facts = open with { SquaresMoved = 3, AttacksDeclared = 2, LightAttackAction = 1 };
        Assert.Equal((3, 2, 1), (facts.Closed().SquaresMoved, facts.Closed().AttacksDeclared, facts.Closed().LightAttackAction));
        var spentFacts = facts.WithActionSpent();
        Assert.Equal((3, 2, 1), (spentFacts.SquaresMoved, spentFacts.AttacksDeclared, spentFacts.LightAttackAction));
    }

    [Fact]
    public void A_budget_with_the_new_facts_round_trips_and_reaches_the_digest()
    {
        var budget = new TurnBudget(0, 1, false, false, false, false, SquaresMoved: 2, AttacksDeclared: 3, LightAttackAction: 1);
        var s = WithBudget(budget);
        var json = Snapshot.Save(s);
        Assert.Contains("\"bonusWeapon\":null,\"squaresMoved\":2,\"attacksDeclared\":3,\"lightAttackAction\":1,\"raised\":false,\"extraActions\":0,\"stopped\":false,\"stopGranted\":0,\"stopUsed\":0}", json);

        var loaded = Snapshot.Load(json);
        Assert.Equal(budget, loaded.Units[0].Budget);
        Assert.Equal(StateDigest.Of(s), StateDigest.Of(loaded));
        Assert.Equal(json, Snapshot.Save(loaded));
    }

    [Fact]
    public void A_save_missing_a_new_fact_is_a_format_error()
    {
        var json = Snapshot.Save(WithBudget(new TurnBudget(0, 0, false, false, false, false)));
        foreach (var field in new[] { ",\"squaresMoved\":0", ",\"attacksDeclared\":0", ",\"lightAttackAction\":0" })
        {
            Assert.Contains(field, json);
            Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace(field, "", StringComparison.Ordinal)));
        }
    }

    // M1-16c-2 (owner answer 5): an opener charge holds no movement fact or attack record. The unit's own budget holds the
    // same value, so only the charge is wrong.
    [Theory]
    [InlineData(1, 0, 0)]
    [InlineData(0, 1, 0)]
    [InlineData(0, 0, 1)]
    public void An_opener_charge_holding_a_new_fact_is_refused(int squaresMoved, int attacksDeclared, int lightAttackAction)
    {
        var bad = new TurnBudget(0, 1, false, false, false, false,
            SquaresMoved: squaresMoved, AttacksDeclared: attacksDeclared, LightAttackAction: lightAttackAction);
        var ex = Assert.Throws<ArgumentException>(() => GameState.Create(
            GridMap.Parse("....."), [Fixtures.U(1, 0, 0) with { Budget = bad, Opener = new OpenerCharge(bad, []) }], 7, hero: null));
        Assert.Contains("an opener charge holds no movement fact or attack record", ex.Message);

        var good = bad with { SquaresMoved = 0, AttacksDeclared = 0, LightAttackAction = 0 };
        GameState.Create(GridMap.Parse("....."), [Fixtures.U(1, 0, 0) with { Budget = bad, Opener = new OpenerCharge(good, []) }], 7, hero: null);
    }
}
