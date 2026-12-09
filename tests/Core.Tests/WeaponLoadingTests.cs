using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-16b-2 Task 14 (W 9.3; WA-38; lead's call 8; plan call 12): a <c>Loading</c> weapon shoots once per action. A
/// launcher shot writes the main-hand instance to the budget (<see cref="TurnBudget.ActionWeapon"/> while the Attack
/// action is open, <see cref="TurnBudget.BonusWeapon"/> for a bonus-cost shot), and a second shot with that instance in
/// the same action is refused <see cref="CommandError.LoadingSpent"/>. Loading limits shots, not blows: an improvised
/// blow with the crossbow writes nothing. The hero holds a light crossbow with the foe adjacent.
/// </summary>
public class WeaponLoadingTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);

    private const string Crossbow = "item.weapon.light_crossbow";

    private static readonly RulesContext R = Rules();

    private static readonly GridMap Open = GridMap.Parse(
        "........",
        "........");

    // The hero (1) at (0,0) with the crossbow in set A's main hand and a tough foe (2) adjacent, in a fight with the
    // hero's turn.
    private static GameState Scene(RulesContext rules, Unit? hero = null)
    {
        var s = GameState.Create(Open, [hero ?? Hero(1, 0, 0, dex: 2), ToughFoe(2, 1, 0)], 7);
        return InFight(Arm(rules, s, H, Crossbow), H, F);
    }

    private static int CrossbowInstance(GameState s) => Inventory.At(s, new WeaponSetSlot(H, WeaponSetId.A, Hand.Main))!.Id;

    private static TurnBudget Budget(GameState s) => s.FindUnit(H)!.Budget;

    private static StepResult Ok(RulesContext rules, GameState s, Command command)
    {
        var r = Engine.Apply(s, command, rules);
        Assert.Equal(CommandError.None, r.Error);
        return r;
    }

    [Fact]
    public void Loading_refuses_a_second_shot_in_one_action()
    {
        var rules = R.WithAttacksPerAction(2).WithActionsPerTurn(2);
        var s = Scene(rules);
        int crossbow = CrossbowInstance(s);

        // Shot 1 opens the action and records the crossbow.
        var shot = Ok(rules, s, Command(H, F));
        Assert.Equal(AttackKind.Launcher, shot.Events.OfType<AttackDeclared>().Single().AttackMode);
        var budget = Budget(shot.State);
        Assert.Equal(crossbow, budget.ActionWeapon);
        Assert.Equal((1, 2), (budget.AttacksUsed, budget.AttacksAllowed));

        // Shot 2 in the same action: refused.
        AssertRefused(rules, shot.State, Command(H, F), CommandError.LoadingSpent);

        // An unarmed attack is not a shot; it closes the action and clears the weapon id.
        var unarmed = Ok(rules, shot.State, Command(H, F, AttackMode.Unarmed));
        budget = Budget(unarmed.State);
        Assert.Equal((0, 0), (budget.AttacksUsed, budget.AttacksAllowed));
        Assert.Null(budget.ActionWeapon);

        // The second action shoots again.
        var again = Ok(rules, unarmed.State, Command(H, F));
        budget = Budget(again.State);
        Assert.Equal(crossbow, budget.ActionWeapon);
        Assert.Equal((1, 2, 2), (budget.AttacksUsed, budget.AttacksAllowed, budget.ActionsUsed));
    }

    [Fact]
    public void An_improvised_crossbow_blow_writes_no_weapon_id()
    {
        // Plan call 12: Loading limits shots, not blows made with the weapon.
        var rules = R.WithAttacksPerAction(2);
        var s = Scene(rules);

        var blow = Ok(rules, s, Command(H, F, AttackMode.Improvised));
        Assert.Equal(AttackKind.Improvised, blow.Events.OfType<AttackDeclared>().Single().AttackMode);
        var budget = Budget(blow.State);
        Assert.True(budget.IsAttackOpen);
        Assert.Null(budget.ActionWeapon);

        var shot = Ok(rules, blow.State, Command(H, F));
        Assert.Equal(AttackKind.Launcher, shot.Events.OfType<AttackDeclared>().Single().AttackMode);
    }

    [Fact]
    public void A_blow_after_a_shot_keeps_the_weapon_id()
    {
        // Three attacks: shot, improvised blow, shot. The blow writes nothing, so the shot's id stays and the third is refused.
        var rules = R.WithAttacksPerAction(3);
        var s = Scene(rules);
        int crossbow = CrossbowInstance(s);

        var shot = Ok(rules, s, Command(H, F));
        var blow = Ok(rules, shot.State, Command(H, F, AttackMode.Improvised));
        var budget = Budget(blow.State);
        Assert.Equal((2, 3), (budget.AttacksUsed, budget.AttacksAllowed));
        Assert.Equal(crossbow, budget.ActionWeapon);
        AssertRefused(rules, blow.State, Command(H, F), CommandError.LoadingSpent);
    }

    [Fact]
    public void A_bonus_cost_crossbow_shot_writes_BonusWeapon()
    {
        var bonus = R.Ability(Attack) with { Id = "test.weapon_bonus", Cost = new AbilityCost(CostKind.Bonus) };
        var rules = RulesWith([bonus]);
        var hero = Hero(1, 0, 0, dex: 2);
        hero = hero with { Abilities = [.. hero.Abilities, bonus.Id] };
        var s = Scene(rules, hero);
        int crossbow = CrossbowInstance(s);

        var r = Ok(rules, s, new UseAbilityCommand(H, bonus.Id, new UnitsTarget([F])));
        var budget = Budget(r.State);
        Assert.True(budget.BonusUsed);
        Assert.Equal(crossbow, budget.BonusWeapon);
        Assert.Null(budget.ActionWeapon);

        string json = Snapshot.Save(r.State);
        Assert.Contains($"\"bonusWeapon\":{crossbow}", json);
        var loaded = Snapshot.Load(json);
        Assert.Equal(crossbow, Budget(loaded).BonusWeapon);
        Assert.Equal(json, Snapshot.Save(loaded));
    }

    [Fact]
    public void The_preview_refuses_the_spent_shot()
    {
        var rules = R.WithAttacksPerAction(2);
        var shot = Ok(rules, Scene(rules), Command(H, F));

        var preview = AbilityUse.Preview(rules, shot.State, H, Attack, new UnitsTarget([F]));
        Assert.Equal(CommandError.LoadingSpent, preview.Error);
        Assert.Equal(preview.Error, Engine.Apply(shot.State, Command(H, F), rules).Error);
    }
}
