using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// The <c>onslaught</c> hook (M1-20b Task 2; VG 7.3, AB 6.4): one more action this turn, before or after the first, of any
/// kind; no turn part is charged; the turn's camp spend is used; refused while a condition denies the action, off turn,
/// outside combat and while a decision is open. A code-built <see cref="Surge"/> on the fixture camp pool of 3 uses, so
/// that a second use meets the camp rule and not an empty pool; the class's record and grant come after it.
/// </summary>
public class OnslaughtHookTests
{
    private const string SurgeId = "test.surge";
    private const string Dagger = "item.weapon.dagger";

    private static readonly AbilityDefinition Surge = new(
        AbilityFixtures.File, SurgeId, AbilityKind.Limited, new AbilityCost(CostKind.None),
        new PoolUse(AbilityFixtures.CampPool, 1), new TargetSpec(TargetShape.Self, 0, 0, 0, false), null, [], [], null,
        Hook: ActionHook.Onslaught, CombatOnly: true);

    private static readonly RulesContext R = RulesWith([Surge, OnHitFixture]);

    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);

    private static UseAbilityCommand Use => new(H, SurgeId, new SelfTarget());

    private static Unit With(Unit u, params string[] ids) =>
        u with { Abilities = [.. u.Abilities.Concat(ids).Order(StringComparer.Ordinal)] };

    // The hero at (0,0), a dagger in hand, holding Surge and `extra`; a tough foe at (1,0).
    private static GameState Calm(ulong seed = 7, params string[] extra) =>
        Arm(R, GameState.Create(GridMap.Parse("......", "......"), [With(Hero(1, 0, 0), [SurgeId, .. extra]), ToughFoe(2, 1, 0)], seed), H, Dagger);

    private static GameState Scene() => InFight(Calm(), H, F);

    private static GameState Ok(GameState s, Command c, RulesContext? rules = null)
    {
        var r = Engine.Apply(s, c, rules ?? R);
        Assert.True(r.Ok, r.Error.ToString());
        return r.State;
    }

    private static TurnBudget Budget(GameState s) => s.FindUnit(H)!.Budget;

    // The shipped effects, so that the real conditions act, with Surge and the fixture pools.
    private static readonly RulesContext Shipped =
        RulesContext.Create(Catalogue.Content, pools: AbilityFixtures.PoolTable, abilities: [Surge]);

    private static GameState WithBudget(GameState s, Func<TurnBudget, TurnBudget> edit)
    {
        var hero = s.FindUnit(H)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(hero), hero with { Budget = edit(hero.Budget) }) };
    }

    private static GameState Held(GameState s, string condition) =>
        Conditions.Conditions.Insert(Shipped, s, condition, H, new EffectSource(F), new ConditionInsert()).Next;

    [Fact]
    public void A_second_action_is_usable_after_it()
    {
        var s = Ok(Scene(), Command(H, F));
        AssertRefused(R, s, Command(H, F), CommandError.NoActionLeft);

        s = Ok(s, Use);
        s = Ok(s, Command(H, F));

        Assert.Equal(2, Budget(s).ActionsUsed);
        AssertRefused(R, s, Command(H, F), CommandError.NoActionLeft);
    }

    [Fact]
    public void It_may_be_used_before_the_first_action()
    {
        var s = Ok(Scene(), Use);

        s = Ok(Ok(s, Command(H, F)), new UseAbilityCommand(H, "act.dash", new SelfTarget()));

        Assert.Equal(2, Budget(s).ActionsUsed);
        AssertRefused(R, s, new UseAbilityCommand(H, "act.dodge", new SelfTarget()), CommandError.NoActionLeft);
    }

    // The commands that spend an action without being an ability read the same count (M1-20b final review, TESTS-1).
    [Theory]
    [InlineData("stand")]
    [InlineData("escape")]
    [InlineData("retrieve")]
    public void Stand_Escape_and_Retrieve_take_the_second_action(string row)
    {
        var s = ItemFixtures.Seed(Shipped, Calm(), (ItemFixtures.HealingPotion, new PackSlot(H, 0), 1)).State;
        s = InFight(s, H, F);
        Command command;
        switch (row)
        {
            case "stand":
                // No movement left, so the action pays (the stand gap, D-18).
                s = Held(s, Catalogue.Prone);
                int speed = checked((int)Turns.MovementLeft(Shipped, s, H));
                s = WithBudget(s, b => b with { MovementUsed = speed });
                command = new StandCommand(H);
                break;
            case "escape":
                s = Conditions.Conditions.Run(Shipped, s, new ConditionApplication(
                    Conditions.Conditions.GrappledId, H, new EffectSource(F), ConditionEntry.SkillAction)).Next;
                command = new EscapeCommand(H, Skill.Athletics);
                break;
            default:
                int potion = s.Items.Single(i => i.Record == ItemFixtures.HealingPotion).Id;
                command = new RetrieveCommand(potion, new ItemPlace(PlaceKind.Belt, H, Index: 0));
                break;
        }

        s = Ok(s, new UseAbilityCommand(H, "act.dodge", new SelfTarget()), Shipped);
        var refused = Engine.Apply(s, command, Shipped);
        Assert.Equal(CommandError.NoActionLeft, refused.Error);
        Assert.Same(s, refused.State);

        s = Ok(Ok(s, Use, Shipped), command, Shipped);

        Assert.Equal(2, Budget(s).ActionsUsed);
    }

    // AB 15.4: the bar greys and lights the same way the commands do.
    [Fact]
    public void The_action_bar_lights_again()
    {
        var s = Ok(Scene(), Command(H, F));
        Assert.Equal(CommandError.NoActionLeft, AbilityUse.CheckUsable(R, s, H, "act.dash"));

        Assert.Equal(CommandError.None, AbilityUse.CheckUsable(R, Ok(s, Use), H, "act.dash"));
    }

    [Fact]
    public void It_charges_the_camp_spend_and_no_turn_part()
    {
        var s = Scene();

        var r = Engine.Apply(s, Use, R);

        Assert.True(r.Ok, r.Error.ToString());
        Assert.Equal(new TurnBudget(0, 0, false, false, false, true, ExtraActions: 1), Budget(r.State));
        Assert.Equal([typeof(AbilityUsed), typeof(AbilityCostPaid), typeof(TargetsLocked), typeof(AbilityResolved)], Types(r));
        var paid = r.Events.OfType<AbilityCostPaid>().Single();
        Assert.Equal(new PoolSpend(AbilityFixtures.CampPool, 1), Assert.Single(paid.Pools));
        Assert.Equal(s.Rng, r.State.Rng);
    }

    // The seam is the base and the extra action is on top, never above the most a turn holds: under the seam of 2 that
    // stands for no M1 unit, Onslaught adds nothing (plan call 3).
    [Theory]
    [InlineData(1, 0, 1)]
    [InlineData(1, 1, 2)]
    [InlineData(2, 0, 2)]
    [InlineData(2, 1, 2)]
    public void The_count_is_the_seam_and_the_extra_action_up_to_two(int seam, int extra, int actions)
    {
        var s = Scene();
        var hero = s.FindUnit(H)!;
        s = s with { Units = s.Units.SetItem(s.Units.IndexOf(hero), hero with { Budget = hero.Budget with { ExtraActions = extra } }) };

        Assert.Equal(actions, Turns.ActionsPerTurn(R.WithActionsPerTurn(seam), s, H));
        Assert.Equal(seam, Turns.ActionsPerTurn(R.WithActionsPerTurn(seam), s, F));
        Assert.Throws<ArgumentException>(() => Turns.ActionsPerTurn(R, s, new UnitId(9)));
    }

    // Two attacks an action: the open Attack action goes on after Onslaught, and the extra action is a whole second one.
    [Fact]
    public void An_open_Attack_action_stays_open()
    {
        var rules = R.WithAttacksPerAction(2);
        var s = Ok(Scene(), Command(H, F), rules);
        Assert.True(Budget(s).IsAttackOpen);

        s = Ok(s, Use, rules);
        Assert.True(Budget(s).IsAttackOpen);

        s = Ok(s, Command(H, F), rules);
        Assert.Equal((1, false), (Budget(s).ActionsUsed, Budget(s).IsAttackOpen));
        s = Ok(Ok(s, Command(H, F), rules), Command(H, F), rules);
        Assert.Equal((2, 4), (Budget(s).ActionsUsed, Budget(s).AttacksDeclared));
        AssertRefused(rules, s, Command(H, F), CommandError.NoActionLeft);
    }

    [Fact]
    public void A_second_use_in_a_turn_is_refused_CampSpendUsed_and_the_next_turn_allows_it()
    {
        var s = Ok(Scene(), Use);
        AssertRefused(R, s, Use, CommandError.CampSpendUsed);

        s = Ok(Ok(s, new EndTurnCommand(H)), new EndTurnCommand(F));

        Assert.Equal(0, Budget(s).ExtraActions);
        Assert.Equal(1, Budget(Ok(s, Use)).ExtraActions);
    }

    // VG 7.3: "greyed while any condition denies your action (Stunned, Incapacitated, a Dazed that took your action)".
    // Incapacitated is a flag other conditions imply (CO 18.2), Stunned among them; no unit holds it alone.
    [Theory]
    [InlineData(Catalogue.Stunned, false, CommandError.ActionDenied)]
    [InlineData(Catalogue.Dazed, true, CommandError.ActionDenied)]
    [InlineData(Catalogue.Dazed, false, CommandError.None)]
    public void A_denied_action_greys_it(string condition, bool bonusUsed, CommandError expected)
    {
        var rules = RulesContext.Create(Catalogue.Content, pools: AbilityFixtures.PoolTable, abilities: [Surge]);
        var s = Conditions.Conditions.Insert(rules, Scene(), condition, H, new EffectSource(F), new ConditionInsert()).Next;
        var hero = s.FindUnit(H)!;
        s = s with { Units = s.Units.SetItem(s.Units.IndexOf(hero), hero with { Budget = hero.Budget with { BonusUsed = bonusUsed } }) };

        Assert.Equal(expected, AbilityUse.CheckUsable(rules, s, H, SurgeId));
        Assert.Equal(expected, Engine.Apply(s, Use, rules).Error);
    }

    // AB 14.3's order: the denial is named before the pool's reasons, which are the control here (final review, TESTS-3).
    [Theory]
    [InlineData(3, CommandError.NoUsesLeft)]
    [InlineData(1, CommandError.CampSpendUsed)]
    public void A_denied_action_is_named_before_the_pools_reasons(int spent, CommandError pool)
    {
        var s = Pools.Spend(Shipped, Scene(), H, AbilityFixtures.CampPool, spent).Next;
        AssertRefused(Shipped, s, Use, pool);

        s = Held(s, Catalogue.Stunned);

        Assert.Equal(CommandError.ActionDenied, AbilityUse.CheckUsable(Shipped, s, H, SurgeId));
        AssertRefused(Shipped, s, Use, CommandError.ActionDenied);
    }

    // Plan call 7: Dazed gives the action or the bonus action, and "the action" is every action the turn holds. So with
    // Onslaught a Dazed unit takes two, and its bonus action is gone from the first.
    [Fact]
    public void A_Dazed_unit_takes_two_actions_with_it_and_no_bonus_action()
    {
        var rules = RulesContext.Create(Catalogue.Content, pools: AbilityFixtures.PoolTable, abilities: [Surge]);
        var s = Conditions.Conditions.Insert(rules, Scene(), Catalogue.Dazed, H, new EffectSource(F), new ConditionInsert()).Next;

        s = Ok(Ok(s, Use, rules), new UseAbilityCommand(H, "act.dash", new SelfTarget()), rules);
        s = Ok(s, new UseAbilityCommand(H, "act.dodge", new SelfTarget()), rules);

        Assert.Equal((2, false), (Budget(s).ActionsUsed, Budget(s).BonusUsed));
        Assert.Equal(CommandError.BonusActionDenied, AbilityUse.Denied(rules, s, H, CostKind.Bonus, Budget(s)));
    }

    // Outside combat NotInCombat is the target stage's reason, as for every combatOnly ability: CheckUsable alone has none.
    [Fact]
    public void It_is_refused_off_turn_and_outside_combat()
    {
        AssertRefused(R, Ok(Scene(), new EndTurnCommand(H)), Use, CommandError.NotYourTurn);
        AssertRefused(R, Calm(), Use, CommandError.NotInCombat);
        Assert.Equal(CommandError.None, AbilityUse.CheckUsable(R, Calm(), H, SurgeId));
        Assert.Equal(CommandError.NotInCombat, AbilityUse.CheckTarget(R, Calm(), H, SurgeId, new SelfTarget()));
    }

    // VG 7.3: "when no ability is resolving". A hit that waits on its on-hit choice refuses it; the answer lets it through.
    [Fact]
    public void It_is_refused_while_a_decision_is_open()
    {
        GameState Make(ulong seed) => InFight(Give(Calm(seed, OnHitId), F, AbilityFixtures.Exposed), H, F);
        var s = Make(SeedWhere(Make, x => Engine.Apply(x, Command(H, F), R), r => PlainHit(r) && r.State.Pending is not null));
        s = Ok(s, Command(H, F));

        AssertRefused(R, s, Use, CommandError.DecisionPending);

        s = Ok(s, new AnswerDecisionCommand(s.Pending!.Id, Resolution.Decline));
        Assert.Equal(1, Budget(Ok(s, Use)).ExtraActions);
    }

    // An opener's action is charged to the striker's round-1 turn (M1-10 rulings 5, step 8), and Onslaught gives that turn
    // one back.
    [Fact]
    public void It_gives_an_action_to_the_turn_an_opener_paid_for()
    {
        var opener = Command(H, F);
        ulong seed = SeedWhere(x => Calm(x), x => Engine.Apply(x, opener, R), r => r.Ok && r.State.Combat?.HoldsTurn(H) == true);

        var s = Ok(Calm(seed), opener);
        AssertRefused(R, s, Command(H, F), CommandError.NoActionLeft);

        s = Ok(Ok(s, Use), Command(H, F));
        Assert.Equal(2, Budget(s).ActionsUsed);
    }

    // --- The loader's rules for the hook ---

    private const string NoTurnPart = "the onslaught hook costs no turn part; its price is its pool (VG 7.3).";
    private const string NoCampPool = "is no camp pool; an extra action is a camp spend (VG 7.3).";

    // The cost and the pool have a row for more than one wrong value: only "none" and only a camp pool will do.
    public static TheoryData<string, string, string> BrokenRecords => new()
    {
        { "target", ".hook", "the onslaught hook needs a self target." },
        { "bonus cost", ".hook", NoTurnPart },
        { "action cost", ".hook", NoTurnPart },
        { "free cost", ".hook", NoTurnPart },
        { "resolve", ".hook", "a hook runs in place of a resolve; an ability has one or the other." },
        { "combatOnly", ".hook", "the onslaught hook needs combatOnly; there is no turn to add an action to outside combat." },
        { "no pool", ".hook", "the onslaught hook needs a pool; an extra action is a camp spend (VG 7.3)." },
        { "fight pool", ".pool.id", $"\"pool.fight\" {NoCampPool}" },
        { "turn pool", ".pool.id", $"\"pool.turn\" {NoCampPool}" },
        { "rest pool", ".pool.id", $"\"pool.second_wind\" {NoCampPool}" },
        { "never pool", ".pool.id", $"\"pool.never\" {NoCampPool}" },
    };

    [Theory]
    [MemberData(nameof(BrokenRecords))]
    public void A_broken_onslaught_record_is_refused(string row, string field, string says)
    {
        var broken = row switch
        {
            "target" => Surge with { Target = new TargetSpec(TargetShape.Single, 1, 1, 0, false) },
            "bonus cost" => Surge with { Cost = new AbilityCost(CostKind.Bonus) },
            "action cost" => Surge with { Cost = new AbilityCost(CostKind.Action) },
            "free cost" => Surge with { Cost = new AbilityCost(CostKind.Free) },
            "resolve" => Surge with { Resolve = new SaveResolve(Stats.Save.Will) },
            "combatOnly" => Surge with { CombatOnly = false },
            "no pool" => Surge with { Pool = null },
            "fight pool" => Surge with { Pool = new PoolUse("pool.fight", 1) },
            "turn pool" => Surge with { Pool = new PoolUse("pool.turn", 1) },
            "rest pool" => Surge with { Pool = new PoolUse("pool.second_wind", 1) },
            "never pool" => Surge with { Pool = new PoolUse("pool.never", 1) },
            _ => throw new ArgumentOutOfRangeException(nameof(row), row, "unknown row"),
        };

        var ex = Assert.Throws<ContentLoadException>(() => RulesContext.Create(
            ItemFixtures.Repository(),
            pools: [.. AbilityFixtures.PoolTable, new("pool.never", RefillTag.Never, _ => 1)],
            abilities: [broken]));
        Assert.Equal($"$.abilities[{SurgeId}]{field}", ex.Field);
        Assert.Contains(says, ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_hook_loads_from_JSON() =>
        Assert.Equal(ActionHook.Onslaught, ContentLoader.Load(
            [new ContentFile("abilities/abilities.json", """
                {"abilities": [{"id": "test.a", "kind": "limited", "cost": "none", "pool": {"id": "pool.x", "count": 1},
                  "target": {"shape": "self"}, "hook": "onslaught", "combatOnly": true}]}
                """)],
            [new AbilitiesKind(), new EffectsKind()]).Find<AbilityDefinition>("test.a")!.Hook);
}
