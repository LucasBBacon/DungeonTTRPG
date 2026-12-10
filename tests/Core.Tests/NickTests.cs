using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;
using ConditionInsert = Dungeon.Core.Conditions.ConditionInsert;

/// <summary>
/// M1-16c-2 Task 13 (W 7.1 :664, W 11.3 :1263-1276; REC ruling 5; owner answer 2; lead's calls 5 and 10): Nick. When the
/// off hand's weapon has <c>verb.nick</c>, on (trained, not Strained), and the off-hand attack comes in the same action as
/// the light Attack-action attack that unlocked it (<see cref="TurnBudget.LightAttackAction"/> equal to
/// <see cref="TurnBudget.ActionsUsed"/>), the off-hand attack is part of the Attack action: it costs nothing
/// (<see cref="AbilityCostPaid.Charged"/> default), is denied as the action, never closes the open Attack action, and
/// leaves the bonus action free. It is still once per turn (<see cref="TurnKeys.OffHand"/>) and raises no
/// <see cref="VerbFired"/>. The hero (1) at (0,0) holds a handaxe in the main hand and a dagger in the off hand; the
/// tough foe (2) at (1,0). In a fight on the hero's turn.
/// </summary>
public class NickTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);

    private const string OffHand = "act.offhand";
    private const string Rally = "act.rally";
    private const string Dodge = "act.dodge";
    private const string Dagger = "item.weapon.dagger";
    private const string Handaxe = "item.weapon.handaxe";

    private const string DaggerFamily =
        "\"id\": \"family.dagger\", \"category\": \"weapon\", \"tags\": [\"blade\", \"thrown\"], \"wave\": \"M1\", \"training\": \"simple\", \"strengthClass\": \"none\"";

    private static readonly RulesContext R = Rules();

    // The dagger's family given the heavy Strength class (threshold 1): the hero (Strength 0) is Strained with the dagger.
    private static readonly RulesContext StrainedDagger = RulesContext.Create(
        ItemFixtures.RepositoryWith(("items/families.json", t =>
        {
            Assert.Contains(DaggerFamily, t, StringComparison.Ordinal);
            return t.Replace(DaggerFamily, DaggerFamily.Replace("\"none\"", "\"heavy\"", StringComparison.Ordinal), StringComparison.Ordinal);
        })),
        pools: AbilityFixtures.PoolTable,
        items: [.. ItemFixtures.All, Wand]);

    private static readonly GridMap Open = GridMap.Parse(
        "........",
        "........",
        "........");

    private static GameState Scene(RulesContext rules, string main = Handaxe, string off = Dagger, ulong seed = 7)
    {
        var s = GameState.Create(Open, [Hero(1, 0, 0), ToughFoe(2, 1, 0)], seed);
        return InFight(Arm(rules, s, H, main, off), H, F);
    }

    private static UseAbilityCommand OffHandCommand(AttackMode? mode = null) => new(H, OffHand, new UnitsTarget([F]), mode);

    private static StepResult Ok(RulesContext rules, GameState s, Command command)
    {
        var r = Engine.Apply(s, command, rules);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    private static TurnBudget Budget(GameState s) => s.FindUnit(H)!.Budget;

    private static TurnBudget Charged(StepResult r) => r.Events.OfType<AbilityCostPaid>().Single().Charged;

    private static GameState Holding(RulesContext rules, GameState s, string condition) =>
        Conditions.Insert(rules, s, condition, H, new EffectSource(F), ConditionInsert.None).Next;

    [Fact]
    public void Nick_frees_the_bonus_action()
    {
        var main = Ok(R, Scene(R), Command(H, F));
        var nick = Ok(R, main.State, OffHandCommand());
        Assert.Equal(default, Charged(nick));
        Assert.False(Budget(nick.State).BonusUsed);
        Assert.Equal(2, Budget(nick.State).AttacksDeclared);
        Assert.DoesNotContain(nick.Events, e => e is VerbFired);

        // Two branches from the same state: a bonus-cost ability, then the weapon-set swap, each spends the bonus action.
        Assert.Contains(Rally, nick.State.FindUnit(H)!.Abilities);
        Assert.Equal(CostKind.Bonus, R.Ability(Rally).Cost.Kind);
        var scared = Holding(R, nick.State, Conditions.FrightenedId);
        var rally = Ok(R, scared, new UseAbilityCommand(H, Rally, new UnitsTarget([H])));
        Assert.True(Budget(rally.State).BonusUsed);

        var swap = Ok(R, nick.State, new SwapWeaponSetsCommand(H));
        Assert.True(Budget(swap.State).BonusUsed);
    }

    [Fact]
    public void Nick_is_once_per_turn()
    {
        var main = Ok(R, Scene(R), Command(H, F));
        var nick = Ok(R, main.State, OffHandCommand());
        Assert.Contains(new TurnKeyUse(TurnKeys.OffHand, main.State.TurnId), nick.State.FindUnit(H)!.LastUsed);
        AssertRefused(R, nick.State, OffHandCommand(), CommandError.OffHandUsed);
    }

    [Theory]
    [InlineData("untrained")]
    [InlineData("strained")]
    public void An_off_Nick_costs_the_bonus(string row)
    {
        var rules = row == "untrained" ? R.WithUntrainedUnits([H]) : StrainedDagger;
        var s = Scene(rules);
        var dagger = Weapons.Held(rules, s, H, Hand.Off)!;
        Assert.Equal(row == "strained", Weapons.IsStrained(rules, s, H, dagger));
        Assert.False(WeaponAttack.NickApplies(rules, Ok(rules, s, Command(H, F)).State, H));

        var main = Ok(rules, s, Command(H, F));
        Assert.Equal(1, Budget(main.State).LightAttackAction);
        var off = Ok(rules, main.State, OffHandCommand());
        Assert.True(Charged(off).BonusUsed);
        Assert.True(Budget(off.State).BonusUsed);
    }

    [Fact]
    public void Nick_lapses_after_another_action()
    {
        // REC ruling 5: Nick belongs to the action that unlocked it; once another action starts, the off-hand costs the bonus.
        var rules = R.WithActionsPerTurn(2);
        var main = Ok(rules, Scene(rules), Command(H, F));
        Assert.True(WeaponAttack.NickApplies(rules, main.State, H));
        var dodge = Ok(rules, main.State, new UseAbilityCommand(H, Dodge, new SelfTarget()));
        Assert.Equal((2, 1), (Budget(dodge.State).ActionsUsed, Budget(dodge.State).LightAttackAction));
        Assert.False(WeaponAttack.NickApplies(rules, dodge.State, H));

        var off = Ok(rules, dodge.State, OffHandCommand());
        Assert.True(Charged(off).BonusUsed);
        Assert.True(Budget(off.State).BonusUsed);
    }

    [Fact]
    public void Dazed_allows_Nick_but_not_the_bonus_off_hand()
    {
        // Dazed denies oneOf: Nick is denied as the action (the bonus is unspent), the bonus off-hand as the bonus action
        // (an action is spent).
        var nickScene = Holding(R, Scene(R), "cond.dazed");
        var main = Ok(R, nickScene, Command(H, F));
        var nick = Ok(R, main.State, OffHandCommand());
        Assert.Equal(default, Charged(nick));

        var bonusScene = Holding(R, Scene(R, Dagger, Handaxe), "cond.dazed");
        var first = Ok(R, bonusScene, Command(H, F));
        Assert.False(WeaponAttack.NickApplies(R, first.State, H));
        Assert.Equal(CommandError.BonusActionDenied, AbilityUse.CheckTarget(R, first.State, H, OffHand, new UnitsTarget([F])));
        AssertRefused(R, first.State, OffHandCommand(), CommandError.BonusActionDenied);
    }

    [Fact]
    public void A_Nick_throw_keeps_ranged_in_melee_disadvantage()
    {
        var main = Ok(R, Scene(R), Command(H, F));
        var nick = Ok(R, main.State, OffHandCommand(AttackMode.Throw));
        Assert.Equal(default, Charged(nick));
        var declared = nick.Events.OfType<AttackDeclared>().Single();
        Assert.Equal((AttackKind.Throw, RollMode.Disadvantage, Dagger, AttackRole.OffHand),
            (declared.AttackMode, declared.RollMode, declared.Weapon, declared.Role));
    }

    [Fact]
    public void Nick_keeps_the_Attack_action_open()
    {
        var rules = R.WithAttacksPerAction(2);
        var first = Ok(rules, Scene(rules), Command(H, F));
        var opened = Budget(first.State);
        Assert.Equal((1, 1, 2), (opened.ActionsUsed, opened.AttacksUsed, opened.AttacksAllowed));

        var nick = Ok(rules, first.State, OffHandCommand());
        Assert.Equal(default, Charged(nick));
        var after = Budget(nick.State);
        Assert.Equal((1, 1, 2, opened.ActionWeapon), (after.ActionsUsed, after.AttacksUsed, after.AttacksAllowed, after.ActionWeapon));
        Assert.True(after.IsAttackOpen);

        var second = Ok(rules, nick.State, Command(H, F));
        Assert.Equal(default, Charged(second));
        Assert.Equal(1, Budget(second.State).ActionsUsed);
    }

    [Fact]
    public void A_refused_off_hand_spends_no_key()
    {
        var s = Scene(R);
        var r = Engine.Apply(s, OffHandCommand(), R);
        Assert.Equal(CommandError.OffHandNotReady, r.Error);
        Assert.DoesNotContain(r.State.FindUnit(H)!.LastUsed, u => u.Key == TurnKeys.OffHand);
        Assert.Same(s, r.State);
    }
}
