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

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// <see cref="DrinkCommand"/> through <see cref="Engine.Apply(GameState, Command, RulesContext)"/> (M1-18a Task 6; CN 7.2;
/// AB 7.1): the bonus action in combat, one tick out of it, and refusals that cost nothing.
/// </summary>
public class DrinkCommandTests
{
    private static readonly UnitId Hero = new(1);
    private static readonly UnitId Ally = new(2);
    private static readonly UnitId Foe = new(3);
    private static readonly UnitId Foe2 = new(4);
    private static readonly UnitId Gone = new(9);
    private static readonly RulesContext Rules = ItemFixtures.Rules();
    private static readonly DrinkCommand Drink = new(Hero, Potion);

    private const int Potion = 1;
    private const int NoItem = 99;
    private const string Shove = "act.shove";

    // Out of combat: the hero at `hp` in the middle, the ally west of it and a foe north and south of it, all in sight;
    // item 1 is a potion of `doses` at `at` (the hero's belt unless given).
    private static GameState Calm(int hp, int doses = 3, ItemLocation? at = null) =>
        ItemFixtures.Seed(
            Rules,
            GameState.Create(
                GridMap.Parse(".....", ".....", ".....", ".....", "....."),
                [
                    Fixtures.U(1, 2, 2) with { Hp = hp, Abilities = [Shove] },
                    Fixtures.U(2, 1, 2),
                    new Unit(Foe, new GridPos(2, 1), Faction.Enemy, [], Fixtures.EnemyStats, 12),
                    new Unit(Foe2, new GridPos(2, 3), Faction.Enemy, [], Fixtures.EnemyStats, 12),
                ],
                7,
                hero: Hero),
            (ItemFixtures.HealingPotion, at ?? new BeltSlot(Hero, 0), doses)).State;

    // `s` in a fight, in round 1, the hero's turn unless the ally goes first.
    private static GameState Fighting(GameState s, bool allyFirst = false) =>
        allyFirst ? ItemFixtures.Fight(s, Ally, Hero, Foe, Foe2) : ItemFixtures.Fight(s, Hero, Ally, Foe, Foe2);

    private static GameState With(GameState s, string condition, int? value = null) =>
        Conditions.Insert(Rules, s, condition, Hero, new EffectSource(Foe), new ConditionInsert(Value: value)).Next;

    private static GameState WithBudget(GameState s, Func<TurnBudget, TurnBudget> edit)
    {
        var u = s.FindUnit(Hero)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), u with { Budget = edit(u.Budget) }) };
    }

    private static GameState Pending(GameState s) => s with
    {
        Pending = new PendingDecision(new DecisionId(1), Hero, DecisionKind.ShrineBoon, [0, 1, 2], new GridPos(0, 0)),
    };

    private static GameState Ended(GameState s) => s with { Ended = new RunEnd(RunEndCause.Victory, null) };

    private static StepResult Ok(GameState s, Command command, RulesContext? rules = null)
    {
        var r = Engine.Apply(s, command, rules ?? Rules);
        Assert.True(r.Ok, $"{command} was refused with {r.Error}.");
        return r;
    }

    private static void AssertRefused(GameState s, Command command, CommandError error, RulesContext? rules = null)
    {
        var digest = StateDigest.Of(s);
        var r = Engine.Apply(s, command, rules ?? Rules);
        Assert.Equal(error, r.Error);
        Assert.Same(s, r.State);
        Assert.Empty(r.Events);
        Assert.Equal(digest, StateDigest.Of(s));
    }

    private static Unit HeroOf(GameState s) => s.FindUnit(Hero)!;

    private static int Doses(GameState s) => Inventory.Find(s, Potion)!.Count;

    [Fact]
    public void In_combat_it_costs_the_bonus_action()
    {
        var s = Fighting(Calm(5));

        var r = Ok(s, Drink);

        Assert.Equal<GameEvent>(
            [
                new ItemUsed(Potion, Hero, Hero, ItemUseMode.Self),
                new HealApplied(Hero, HealSource.Potion, 6, 6, 0, 11),
            ],
            r.Events);
        Assert.Equal(11, HeroOf(r.State).Hp);
        Assert.Equal(HeroOf(s).Budget with { BonusUsed = true }, HeroOf(r.State).Budget);
        Assert.Equal(2, Doses(r.State));
        Assert.Equal(s.Tick, r.State.Tick);
        Assert.Equal(s.Phase, r.State.Phase);
    }

    /// <summary>
    /// A companion drinks from its own belt and on its own numbers (M1-18a final review T1): the hero's Recovery (6),
    /// maximum HP (17, below the ally's 20 HP), denial, dose and bonus action play no part.
    /// </summary>
    [Theory]
    [InlineData(false, "hurt")]
    [InlineData(false, "Stunned")]
    [InlineData(false, "at full HP")]
    [InlineData(true, "hurt")]
    [InlineData(true, "Stunned")]
    [InlineData(true, "at full HP")]
    public void An_ally_drinks_from_its_own_belt(bool inCombat, string hero)
    {
        const int heroPotion = 2;
        var s = Calm(hero == "at full HP" ? Fixtures.FullHp : 5, at: new BeltSlot(Ally, 0));
        s = ItemFixtures.Seed(Rules, s, (ItemFixtures.HealingPotion, new BeltSlot(Hero, 0), 2)).State;

        // Level 3 with Constitution 2: Recovery 12, maximum HP 35.
        var u = s.FindUnit(Ally)!;
        var stats = Fixtures.Stats with { Level = 3, Abilities = new Abilities(0, 0, 2, 0, 0, 0) };
        s = s with { Units = s.Units.Replace(u, u with { Stats = stats, Hp = 20 }) };
        s = hero == "Stunned" ? With(s, Catalogue.Stunned) : s;
        s = inCombat ? Fighting(s, allyFirst: true) : s;
        Assert.Equal((12L, 35L), (HitPoints.Recovery(Rules, s, Ally), HitPoints.Max(Rules, s, Ally)));
        Assert.Equal((6L, 17L), (HitPoints.Recovery(Rules, s, Hero), HitPoints.Max(Rules, s, Hero)));

        var r = Ok(s, new DrinkCommand(Ally, Potion));

        Assert.Equal<GameEvent>(
            [
                new ItemUsed(Potion, Ally, Ally, ItemUseMode.Self),
                new HealApplied(Ally, HealSource.Potion, 12, 12, 0, 32),
            ],
            r.Events.Take(2));
        Assert.Single(r.Events.OfType<ItemUsed>());
        Assert.Single(r.Events.OfType<HealApplied>());
        var ally = r.State.FindUnit(Ally)!;
        Assert.Equal(32, ally.Hp);
        Assert.Equal(inCombat, ally.Budget.BonusUsed);
        var stack = Inventory.Find(r.State, Potion)!;
        Assert.Equal((2, new BeltSlot(Ally, 0)), (stack.Count, stack.Location));

        Assert.Equal(HeroOf(s), HeroOf(r.State));
        Assert.Equal(Inventory.Find(s, heroPotion), Inventory.Find(r.State, heroPotion));
    }

    [Theory]
    [InlineData("a drink")]
    [InlineData("a set swap")]
    public void A_second_bonus_action_is_refused(string first)
    {
        var s = Ok(Fighting(Calm(5)), first == "a drink" ? Drink : new SwapWeaponSetsCommand(Hero)).State;

        AssertRefused(s, Drink, CommandError.NoBonusActionLeft);
    }

    [Fact]
    public void An_open_Attack_action_continues()
    {
        var rules = Rules.WithAttacksPerAction(2);
        static UseAbilityCommand On(UnitId target) => new(Hero, Shove, new UnitsTarget([target]));

        var s = Ok(Fighting(Calm(5)), On(Foe), rules).State;
        Assert.True(HeroOf(s).Budget.IsAttackOpen);

        s = Ok(s, Drink, rules).State;
        Assert.True(HeroOf(s).Budget.IsAttackOpen);
        Assert.True(HeroOf(s).Budget.BonusUsed);

        s = Ok(s, On(Foe2), rules).State;
        Assert.False(HeroOf(s).Budget.IsAttackOpen);
        Assert.Equal(1, HeroOf(s).Budget.ActionsUsed);
    }

    [Fact]
    public void Out_of_combat_it_takes_one_tick()
    {
        var s = Calm(5);

        var r = Ok(s, Drink);

        Assert.Equal<GameEvent>(
            [
                new ItemUsed(Potion, Hero, Hero, ItemUseMode.Self),
                new HealApplied(Hero, HealSource.Potion, 6, 6, 0, 11),
                new TickAdvanced(s.Tick + 1),
            ],
            r.Events);
        Assert.Equal(11, HeroOf(r.State).Hp);
        Assert.False(HeroOf(r.State).Budget.BonusUsed);
        Assert.Equal(2, Doses(r.State));
        Assert.Equal(s.Tick + 1, r.State.Tick);
        Assert.Equal(s.Phase + 3, r.State.Phase);
    }

    [Fact]
    public void Bleeding_ticks_before_the_heal()
    {
        var s = With(Calm(5), Catalogue.Bleeding, 2);
        long bleeding = Assert.Single(s.Effects).Seq;

        var r = Ok(s, Drink);

        Assert.Equal<GameEvent>(
            [
                new DamageDealt(s.NextEventSeq, Hero, 2, 3),
                new ItemUsed(Potion, Hero, Hero, ItemUseMode.Self),
                new HealApplied(Hero, HealSource.Potion, 6, 6, 0, 9),
                new ConditionEnded(bleeding, Catalogue.Bleeding, Hero, ConditionEndReason.Cured),
                new TickAdvanced(s.Tick + 1),
            ],
            r.Events);
        Assert.Equal(9, HeroOf(r.State).Hp);
        Assert.Empty(r.State.Effects);
    }

    /// <summary>
    /// The cure is dispatched once on each route (M1-18a final review RE-1): a trait listening for
    /// <c>conditionEnded</c> fires exactly once.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_drinks_cure_fires_a_conditionEnded_trigger_once(bool inCombat)
    {
        const string trait = "test.on_cure";
        const string hook = "test.mark";
        var rules = RulesContext.Create(
            ItemFixtures.Repository(
                $$"""{"id": "{{trait}}", "kind": "trait", "triggers": [{"on": "conditionEnded", "scope": "holder", "do": [{"hook": "{{hook}}"}]}]}"""),
            hooks: HookRegistry.Core.With(hook, ctx => ctx.State),
            items: ItemFixtures.All);
        var s = With(Calm(5), Catalogue.Bleeding, 2);
        s = Effects.Effects.Apply(s, trait, Hero, new EffectSource(Hero));
        s = inCombat ? Fighting(s) : s;
        long bleeding = Assert.Single(s.Effects, e => e.EffectId == Catalogue.Bleeding).Seq;
        long listener = Assert.Single(s.Effects, e => e.EffectId == trait).Seq;

        var r = Ok(s, Drink, rules);

        Assert.Equal(new HookFired(hook, listener), Assert.Single(r.Events.OfType<HookFired>()));
        Assert.Equal(
            new ConditionEnded(bleeding, Catalogue.Bleeding, Hero, ConditionEndReason.Cured),
            Assert.Single(r.Events.OfType<ConditionEnded>()));
        Assert.Single(r.Events.OfType<HealApplied>());
    }

    [Fact]
    public void At_1_HP_Bleeding_does_not_kill_the_drinker()
    {
        var s = With(Calm(1, doses: 2), Catalogue.Bleeding, 2);
        long bleeding = Assert.Single(s.Effects).Seq;

        var r = Ok(s, Drink);

        Assert.Equal<GameEvent>(
            [
                new DamageDealt(s.NextEventSeq, Hero, 2, 1),
                new DamageClamped(s.NextEventSeq, Hero, ClampReason.OutOfCombat),
                new ItemUsed(Potion, Hero, Hero, ItemUseMode.Self),
                new HealApplied(Hero, HealSource.Potion, 6, 6, 0, 7),
                new ConditionEnded(bleeding, Catalogue.Bleeding, Hero, ConditionEndReason.Cured),
                new TickAdvanced(s.Tick + 1),
            ],
            r.Events);
        Assert.Null(r.State.Ended);
        Assert.Equal(1, Doses(r.State));
    }

    [Fact]
    public void A_third_drink_frees_the_belt_slot()
    {
        const int other = 2;
        var slot = new BeltSlot(Hero, 0);
        var pack = new PackSlot(Hero, 0);
        var s = ItemFixtures.Seed(Rules, Calm(1), (ItemFixtures.HealingPotion, pack, 1)).State;

        s = Ok(s, Drink).State;
        Assert.Equal((7, 2), (HeroOf(s).Hp, Doses(s)));
        s = Ok(s, Drink).State;
        Assert.Equal((13, 1), (HeroOf(s).Hp, Doses(s)));
        s = Ok(s, Drink).State;
        Assert.Equal(17, HeroOf(s).Hp);
        Assert.Null(Inventory.Find(s, Potion));

        // Into the empty slot it moves; onto a stack it would merge.
        var r = Ok(s, new MoveItemCommand(other, new ItemPlace(PlaceKind.Belt, Hero, Index: 0)));
        Assert.Equal<GameEvent>([new ItemMoved(other, pack, slot)], r.Events);
        Assert.Equal(slot, Inventory.Find(r.State, other)!.Location);
    }

    // The tick checks the drink again after its turn-start steps. Here Dodging ends in them, and a fixture trait answers
    // by stunning its holder: the whole tick is discarded.
    [Fact]
    public void A_drink_the_turn_start_steps_make_invalid_is_refused_and_costs_nothing()
    {
        const string trait = "test.stunned_after_dodging";
        var rules = ItemFixtures.Rules(
            $$"""{"id": "{{trait}}", "kind": "trait", "triggers": [{"on": "conditionEnded", "scope": "holder", "do": [{"applyEffect": "{{Catalogue.Stunned}}", "to": "holder"}]}]}""");
        var dodging = Conditions.Insert(
            rules, Calm(5), Catalogue.Dodging, Hero, new EffectSource(Hero), new ConditionInsert()).Next;

        // The control: without the trait the same drink is accepted, and Dodging ends in its tick.
        Assert.Single(Ok(dodging, Drink, rules).Events.OfType<ConditionEnded>());

        var s = Effects.Effects.Apply(dodging, trait, Hero, new EffectSource(Hero));
        Assert.Equal(CommandError.None, Drinking.Check(rules, s, Hero, Potion));
        AssertRefused(s, Drink, CommandError.BonusActionDenied, rules);
        Assert.Equal(3, Doses(s));
    }

    // Last tick's action, still in the stored budget, does not count against Dazed's "one of": the tick starts fresh.
    [Fact]
    public void A_Dazed_unit_drinks_out_of_combat()
    {
        var s = WithBudget(With(Calm(5), Catalogue.Dazed), b => b with { ActionsUsed = 1 });

        Assert.Equal(11, HeroOf(Ok(s, Drink).State).Hp);
    }

    [Fact]
    public void A_drink_opens_no_fight()
    {
        var s = Calm(5);

        // The control: a shove at the same foe opens one.
        Assert.NotNull(Ok(s, new UseAbilityCommand(Hero, Shove, new UnitsTarget([Foe]))).State.Combat);

        var r = Ok(s, Drink);
        Assert.Null(r.State.Combat);
        Assert.Empty(r.Events.OfType<CombatStarted>());
    }

    /// <summary>A refused drink costs nothing: no dose, tick, budget or draw.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Refusals_return_the_same_state(bool inCombat)
    {
        GameState At(GameState s) => inCombat ? Fighting(s) : s;
        var ready = At(Calm(5));

        // The control: the shared state itself allows the drink.
        Ok(ready, Drink);

        AssertRefused(Ended(Pending(ready)), Drink, CommandError.RunEnded);
        AssertRefused(Pending(ready), Drink, CommandError.DecisionPending);
        AssertRefused(ready, new DrinkCommand(Hero, NoItem), CommandError.UnknownItem);
        AssertRefused(ready, new DrinkCommand(Gone, Potion), CommandError.UnknownUnit);
        AssertRefused(ready, new DrinkCommand(Foe, Potion), CommandError.InvalidTarget);
        AssertRefused(At(Calm(5, at: new PackSlot(Hero, 0))), Drink, CommandError.NotOnBelt);
        AssertRefused(At(With(Calm(5), Catalogue.Stunned)), Drink, CommandError.BonusActionDenied);
        AssertRefused(At(Calm(Fixtures.FullHp)), Drink, CommandError.FullHealth);
        if (inCombat)
        {
            AssertRefused(Fighting(Calm(5), allyFirst: true), Drink, CommandError.NotYourTurn);
            AssertRefused(WithBudget(ready, b => b with { BonusUsed = true }), Drink, CommandError.NoBonusActionLeft);
        }
    }
}
