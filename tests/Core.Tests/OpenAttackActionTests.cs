using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;

namespace Dungeon.Core.Tests;

// The classes share their names with their namespaces, so name them explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// M1-16b-2 Task 4 (ruling 5, WA-38; lead's calls 15 and 16; plan call 11): the open Attack action. An <c>attack</c>-cost
/// use opens one Attack action that later <c>attack</c>-cost uses continue, up to <c>Turns.AttacksPerAction</c>; movement,
/// a bonus action and the free interaction keep it open; another action (Dodge, the Stand action route, Escape,
/// Retrieve) closes it; the turn end lapses it; an <c>action</c>-cost use never opens it; <c>oneOf</c> refuses a
/// continuing attack after a bonus action; and an opener closes it.
/// </summary>
public class OpenAttackActionTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId P2 = new(2);
    private static readonly UnitId E3 = new(3);
    private static readonly UnitId E4 = new(4);

    private const string Dodge = "act.dodge";
    private const string Grapple = "act.grapple";
    private const string Shove = "act.shove";
    private const string ShoveProne = "act.shove_prone";
    private const string Dazed = "cond.dazed";

    /// <summary>A fixture free interaction: cost <c>free</c>, single, range 1, a flat 1 bludgeoning.</summary>
    private const string FreePoke = "test.free_poke";

    private static readonly AbilityDefinition FreePokeRecord =
        new(AbilityFixtures.File, FreePoke, AbilityKind.AtWill, new AbilityCost(CostKind.Free), null,
            new TargetSpec(TargetShape.Single, 1, 1, 0, false), null, [new DamagePart(DamageType.Bludgeoning, 0, 0, 1)], [], null);

    // The repository content (the content actions, Prone, Grappled, the oneOf-denying Dazed and the Healing Potion), the
    // fixture abilities (AbilityFixtures.Jab is the bonus action) and the free poke.
    private static readonly RulesContext R = RulesContext.Create(
        ItemFixtures.Repository(),
        pools: AbilityFixtures.PoolTable,
        abilities: [.. AbilityFixtures.Definitions, FreePokeRecord]);

    private static readonly ImmutableArray<string> Held = [Dodge, Grapple, Shove, ShoveProne, FreePoke, AbilityFixtures.Jab];

    private static GridPos P(int x, int y) => new(x, y);

    private static readonly GridMap Open = GridMap.Parse(".......", ".......", ".......", ".......", ".......");

    // P1 (party) at (2,2), P2 (party) at (3,2), E3 (enemy) at (2,3), E4 (enemy) at (1,3): each next to P1. Out of combat.
    private static GameState Calm(ulong seed = 7) =>
        GameState.Create(
            Open,
            [
                Fixtures.U(1, 2, 2) with { Abilities = Held },
                Fixtures.U(2, 3, 2) with { Abilities = Held },
                new Unit(E3, P(2, 3), Faction.Enemy, [], Fixtures.EnemyStats, 12) { Abilities = Held },
                new Unit(E4, P(1, 3), Faction.Enemy, [], Fixtures.EnemyStats, 12) { Abilities = Held },
            ],
            seed,
            hero: P1);

    // Calm() in a fight, in round 1, P1's turn first.
    private static GameState Fight(GameState? s = null) => ItemFixtures.Fight(s ?? Calm(), P1, P2, E3, E4);

    private static StepResult Apply(RulesContext rules, GameState s, Command c) => Engine.Apply(s, c, rules);

    private static StepResult Ok(RulesContext rules, GameState s, Command c)
    {
        var r = Apply(rules, s, c);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    private static UseAbilityCommand On(UnitId user, string ability, UnitId target) => new(user, ability, new UnitsTarget([target]));

    private static UseAbilityCommand Self(UnitId user, string ability) => new(user, ability, new SelfTarget());

    private static void AssertRefused(RulesContext rules, GameState s, Command c, CommandError e)
    {
        var r = Apply(rules, s, c);
        Assert.Equal(e, r.Error);
        Assert.Same(s, r.State);
        Assert.Empty(r.Events);
    }

    private static TurnBudget Budget(GameState s, UnitId unit) => s.FindUnit(unit)!.Budget;

    private static GameState WithBudget(GameState s, UnitId unit, Func<TurnBudget, TurnBudget> f)
    {
        var u = s.FindUnit(unit)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), u with { Budget = f(u.Budget) }) };
    }

    private static void AssertAction(GameState s, int actionsUsed, int attacksUsed, int attacksAllowed)
    {
        var b = Budget(s, P1);
        Assert.Equal(actionsUsed, b.ActionsUsed);
        Assert.Equal(attacksUsed, b.AttacksUsed);
        Assert.Equal(attacksAllowed, b.AttacksAllowed);
        Assert.Null(b.ActionWeapon);
    }

    private static TurnBudget ChargedOf(StepResult r) => Assert.Single(r.Events.OfType<AbilityCostPaid>()).Charged;

    private static GameState Daze(GameState s) =>
        Conditions.Insert(R, s, Dazed, P1, new EffectSource(E3), ConditionInsert.None).Next;

    // --- One attack per action: M1 play unchanged ---

    [Fact]
    public void At_one_attack_per_action_a_shove_spends_the_action_as_today()
    {
        var r = Ok(R, Fight(), On(P1, Shove, E3));
        AssertAction(r.State, 1, 0, 0);
        Assert.Equal(new TurnBudget(0, 1, false, false, false, false), ChargedOf(r));
        AssertRefused(R, r.State, On(P1, Shove, E4), CommandError.NoActionLeft);
    }

    // --- Two attacks per action ---

    [Fact]
    public void Two_attacks_share_one_action()
    {
        var rules = R.WithAttacksPerAction(2);

        var first = Ok(rules, Fight(), On(P1, Shove, E3));
        AssertAction(first.State, 1, 1, 2);
        Assert.Equal(1, ChargedOf(first).ActionsUsed);
        Assert.Equal(new TurnBudget(0, 1, false, false, false, false), ChargedOf(first));

        var second = Ok(rules, first.State, On(P1, Shove, E4));
        AssertAction(second.State, 1, 0, 0);
        Assert.Equal(default, ChargedOf(second));

        AssertRefused(rules, second.State, On(P1, Shove, E4), CommandError.NoActionLeft);
    }

    [Fact]
    public void Movement_a_bonus_action_and_a_free_interaction_keep_it_open()
    {
        var rules = R.WithAttacksPerAction(2);

        var s = Ok(rules, Fight(), On(P1, Shove, E3)).State;
        AssertAction(s, 1, 1, 2);

        // P1 steps west to (1,2), still beside E4 (1,3).
        s = Ok(rules, s, new MoveCommand(P1, Direction.W)).State;
        AssertAction(s, 1, 1, 2);
        Assert.Equal(1, Budget(s, P1).MovementUsed);

        s = Ok(rules, s, On(P1, AbilityFixtures.Jab, E4)).State;
        AssertAction(s, 1, 1, 2);
        Assert.True(Budget(s, P1).BonusUsed);

        s = Ok(rules, s, On(P1, FreePoke, E4)).State;
        AssertAction(s, 1, 1, 2);
        Assert.True(Budget(s, P1).FreeUsed);

        var last = Ok(rules, s, On(P1, Shove, E4));
        AssertAction(last.State, 1, 0, 0);
        Assert.Equal(default, ChargedOf(last));
        AssertRefused(rules, last.State, On(P1, Shove, E4), CommandError.NoActionLeft);
    }

    [Fact]
    public void The_turn_end_lapses_it()
    {
        var rules = R.WithAttacksPerAction(2);

        var s = Ok(rules, Fight(), On(P1, Shove, E3)).State;
        AssertAction(s, 1, 1, 2);

        s = Ok(rules, s, new EndTurnCommand(P1)).State;
        s = Ok(rules, s, new EndTurnCommand(P2)).State;
        s = Ok(rules, s, new EndTurnCommand(E3)).State;
        s = Ok(rules, s, new EndTurnCommand(E4)).State;
        Assert.True(s.Combat!.HoldsTurn(P1));
        Assert.Equal(default, Budget(s, P1));
        Assert.Equal(0, Budget(s, P1).ActionsUsed);
    }

    // --- Another action closes it ---

    public static TheoryData<string> OtherActions => new() { "dodge", "stand", "escape", "retrieve" };

    [Theory]
    [MemberData(nameof(OtherActions))]
    public void Another_action_closes_it(string other)
    {
        var rules = R.WithAttacksPerAction(2).WithActionsPerTurn(2);

        // Each action's setup, made before the shove: the stand gap (Prone, 4 of 6 used: 2 left, the stand costs 3);
        // held by E3; a Healing Potion in the pack.
        var s = Fight(other == "retrieve"
            ? ItemFixtures.Seed(R, Calm(), (ItemFixtures.HealingPotion, new PackSlot(P1, 0), 1)).State
            : null);
        Command command;
        switch (other)
        {
            case "dodge":
                command = Self(P1, Dodge);
                break;
            case "stand":
                s = Conditions.Insert(R, s, Catalogue.Prone, P1, new EffectSource(P1), ConditionInsert.None).Next;
                s = WithBudget(s, P1, b => b with { MovementUsed = 4 });
                command = new StandCommand(P1);
                break;
            case "escape":
                var (_, held, outcome, _) = Conditions.Run(
                    R, s, new ConditionApplication(Conditions.GrappledId, P1, new EffectSource(E3), ConditionEntry.SkillAction));
                Assert.Equal(ConditionOutcomeKind.Applied, outcome.Kind);
                s = held;
                command = new EscapeCommand(P1, Skill.Athletics);
                break;
            case "retrieve":
                command = new RetrieveCommand(1, new ItemPlace(PlaceKind.Belt, P1, Index: 1));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(other));
        }

        // E4 is shoved, so a push never breaks E3's grapple.
        s = Ok(rules, s, On(P1, Shove, E4)).State;
        AssertAction(s, 1, 1, 2);

        var r = Ok(rules, s, command);
        if (other == "stand")
        {
            Assert.Contains(new UnitStood(P1, StandRoute.Action), r.Events);
        }

        AssertAction(r.State, 2, 0, 0);
        AssertRefused(rules, r.State, On(P1, Shove, E3), CommandError.NoActionLeft);
    }

    [Fact]
    public void An_action_cost_use_never_opens_it()
    {
        var rules = R.WithAttacksPerAction(2).WithActionsPerTurn(2);

        var r = Ok(rules, Fight(), Self(P1, Dodge));
        AssertAction(r.State, 1, 0, 0);
        Assert.Equal(new TurnBudget(0, 1, false, false, false, false), ChargedOf(r));
    }

    // --- oneOf (B9) ---

    [Fact]
    public void OneOf_refuses_a_continuing_attack_after_a_bonus_action()
    {
        var rules = R.WithAttacksPerAction(2);

        // No condition held: the shove opens the action, then the jab spends the bonus action.
        var s = Ok(rules, Fight(), On(P1, Shove, E3)).State;
        AssertAction(s, 1, 1, 2);
        s = Ok(rules, s, On(P1, AbilityFixtures.Jab, E4)).State;
        Assert.True(Budget(s, P1).BonusUsed);

        // Dazed (oneOf) now: the continuing attack is refused, the action stays open.
        var dazed = Daze(s);
        AssertRefused(rules, dazed, On(P1, Shove, E4), CommandError.ActionDenied);
        AssertAction(dazed, 1, 1, 2);

        // Control: dazed with no bonus spent, the continuing shove goes ahead.
        var opened = Ok(rules, Fight(), On(P1, Shove, E3)).State;
        var control = Ok(rules, Daze(opened), On(P1, Shove, E4));
        AssertAction(control.State, 1, 0, 0);

        // Converse: dazed from the start, the shove opens and the jab is then refused.
        var first = Ok(rules, Daze(Fight()), On(P1, Shove, E3)).State;
        AssertAction(first, 1, 1, 2);
        AssertRefused(rules, first, On(P1, AbilityFixtures.Jab, E4), CommandError.BonusActionDenied);
    }

    // --- The opener ---

    [Fact]
    public void An_opener_closes_the_action()
    {
        var rules = R.WithAttacksPerAction(2);

        // A seed whose initiative puts P1 after another unit, so the opener's charge waits on Unit.Opener.
        ulong seed = 1;
        while (Turns.BeginCombat(rules, Calm(seed)).Next.Combat!.Order[0] == P1)
        {
            seed = checked(seed + 1);
            Assert.True(seed < 1000, "No seed puts P1 later.");
        }

        var r = Ok(rules, Calm(seed), On(P1, Shove, E3));
        Assert.IsType<CombatStarted>(r.Events[0]);
        var opener = r.State.FindUnit(P1)!.Opener!;
        Assert.Equal(new TurnBudget(0, 1, false, false, false, false), opener.Charged);
        Assert.Equal(0, opener.Charged.AttacksUsed);
        Assert.Equal(0, opener.Charged.AttacksAllowed);
        Assert.False(Budget(r.State, P1).IsAttackOpen);
        AssertAction(r.State, 1, 0, 0);

        var s = r.State;
        while (!s.Combat!.HoldsTurn(P1))
        {
            s = Ok(rules, s, new EndTurnCommand(s.Combat.CurrentUnit)).State;
        }

        AssertAction(s, 1, 0, 0);
        AssertRefused(rules, s, On(P1, Shove, E4), CommandError.NoActionLeft);
        AssertRefused(rules, s, Self(P1, Dodge), CommandError.NoActionLeft);
    }
}
