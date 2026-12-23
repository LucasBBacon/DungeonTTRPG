using System.Collections.Immutable;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;

namespace Dungeon.Core.Tests;

// The classes share their names with their namespaces, so name them explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// Drinking a potion, <see cref="Drinking"/> (M1-18a Task 5; CN 7.2; DH 8): the check's reasons in order, the heal of
/// exactly Recovery, the dose spent, and a preview that equals the resolution.
/// </summary>
public class DrinkingTests
{
    private static readonly UnitId Hero = new(1);
    private static readonly UnitId Ally = new(2);
    private static readonly UnitId Foe = new(3);
    private static readonly UnitId Gone = new(9);
    private static readonly RulesContext Rules = ItemFixtures.Rules();

    private const int Potion = 1;
    private const int NoItem = 99;

    // The hero on `stats` at `hp`, an ally and an enemy, out of combat; item 1 is a potion of `doses` at `at` (the hero's
    // belt unless given).
    private static GameState Calm(
        int hp, int doses = 3, ItemLocation? at = null, UnitStats? stats = null, RulesContext? rules = null,
        string record = ItemFixtures.HealingPotion) =>
        ItemFixtures.Seed(
            rules ?? Rules,
            GameState.Create(
                GridMap.Parse("...."),
                [
                    new Unit(Hero, new GridPos(0, 0), Faction.Party, [], stats ?? Fixtures.Stats, hp),
                    Fixtures.U(2, 1, 0),
                    new Unit(Foe, new GridPos(3, 0), Faction.Enemy, [], Fixtures.EnemyStats, 12),
                ],
                7,
                hero: Hero),
            (record, at ?? new BeltSlot(Hero, 0), doses)).State;

    // `s` in a fight, `first` holding the turn in round 1.
    private static GameState Fighting(GameState s, UnitId? first = null) =>
        first == Ally ? ItemFixtures.Fight(s, Ally, Hero, Foe) : ItemFixtures.Fight(s, Hero, Ally, Foe);

    private static GameState With(GameState s, string condition, int? value = null) =>
        Conditions.Insert(Rules, s, condition, Hero, new EffectSource(Foe), new ConditionInsert(Value: value)).Next;

    private static GameState WithBudget(GameState s, TurnBudget budget)
    {
        var u = s.FindUnit(Hero)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), u with { Budget = budget }) };
    }

    private static GameState BonusUsed(GameState s) => WithBudget(s, s.FindUnit(Hero)!.Budget with { BonusUsed = true });

    private static GameState ActionUsed(GameState s) => WithBudget(s, s.FindUnit(Hero)!.Budget with { ActionsUsed = 1 });

    private static HealApplied HealOf(ImmutableArray<GameEvent> events) => Assert.Single(events.OfType<HealApplied>());

    // The preview's fields one by one: ImmutableArray compares by reference.
    private static void AssertPreview(
        DrinkPreview actual, CommandError error, long amount, long healed, long overheal, int hpAfter, params string[] cures)
    {
        Assert.Equal(error, actual.Error);
        Assert.Equal(amount, actual.Amount);
        Assert.Equal(healed, actual.Healed);
        Assert.Equal(overheal, actual.Overheal);
        Assert.Equal(hpAfter, actual.HpAfter);
        Assert.Equal<string>(cures, actual.Cures);
    }

    /// <summary>
    /// Box 1 (CN 7.2): a potion heals exactly Recovery. The Medicine rest bonus is a rest's only: with it, a trained hero
    /// would heal 10, 14, 19 and 30.
    /// </summary>
    [Theory]
    [InlineData(1, true, 6, 4, 17)]
    [InlineData(3, true, 10, 4, 29)]
    [InlineData(5, true, 14, 5, 41)]
    [InlineData(10, true, 24, 6, 71)]
    [InlineData(1, false, 6, 0, 17)]
    [InlineData(3, false, 10, 0, 29)]
    [InlineData(5, false, 14, 0, 41)]
    [InlineData(10, false, 24, 0, 71)]
    public void A_potion_heals_exactly_Recovery(int level, bool medicine, long recovery, long restBonus, long maxHp)
    {
        var stats = Fixtures.Stats with
        {
            Level = level,
            Abilities = new Abilities(0, 0, 0, 0, 2, 0),
            TrainedSkills = medicine ? [Skill.Medicine] : [],
        };
        var s = Calm(1, stats: stats);
        Assert.Equal(2, Effects.Number(Rules, s, Hero, "wisdom"));
        Assert.Equal(maxHp, HitPoints.Max(Rules, s, Hero));
        Assert.Equal(recovery, HitPoints.Recovery(Rules, s, Hero));
        Assert.Equal(restBonus, Effects.Number(Rules, s, Hero, "medicineRestBonus"));

        var (events, next) = Drinking.Resolve(Rules, s, Hero, Potion);

        Assert.Equal<GameEvent>(
            [
                new ItemUsed(Potion, Hero, Hero, ItemUseMode.Self),
                new HealApplied(Hero, HealSource.Potion, recovery, recovery, 0, 1 + (int)recovery),
            ],
            events);
        Assert.Equal(1 + recovery, next.FindUnit(Hero)!.Hp);
    }

    [Fact]
    public void Level_1_with_Constitution_1_heals_7()
    {
        var s = Calm(1, stats: Fixtures.Stats with { Abilities = new Abilities(0, 0, 1, 0, 0, 0) });

        var heal = HealOf(Drinking.Resolve(Rules, s, Hero, Potion).Events);

        Assert.Equal(7, heal.Amount);
        Assert.Equal(7, heal.Healed);
    }

    [Theory]
    [InlineData(500, 3)]
    [InlineData(1, 1)]
    public void The_amount_follows_potionPermille_and_is_at_least_1(int permille, long amount)
    {
        var rules = RulesContext.Create(ItemFixtures.RepositoryWith(
            (InventoryKind.File, t => t.Replace("\"potionPermille\": 1000", $"\"potionPermille\": {permille}", StringComparison.Ordinal))));

        var heal = HealOf(Drinking.Resolve(rules, Calm(1, rules: rules), Hero, Potion).Events);

        Assert.Equal(amount, heal.Amount);
        Assert.Equal(amount, heal.Healed);
    }

    [Fact]
    public void Overheal_is_clamped_and_reported()
    {
        var (events, next) = Drinking.Resolve(Rules, Calm(16), Hero, Potion);

        Assert.Equal(new HealApplied(Hero, HealSource.Potion, 6, 1, 5, 17), HealOf(events));
        Assert.Equal(17, next.FindUnit(Hero)!.Hp);
    }

    [Fact]
    public void A_drink_ends_Bleeding()
    {
        var s = With(Calm(5), Catalogue.Bleeding, 2);
        long seq = Assert.Single(s.Effects).Seq;

        var (events, next) = Drinking.Resolve(Rules, s, Hero, Potion);

        Assert.Equal<GameEvent>(
            [
                new ItemUsed(Potion, Hero, Hero, ItemUseMode.Self),
                new HealApplied(Hero, HealSource.Potion, 6, 6, 0, 11),
                new ConditionEnded(seq, Catalogue.Bleeding, Hero, ConditionEndReason.Cured),
            ],
            events);
        Assert.Empty(next.Effects);
        Assert.Equal<string>(["cond.bleeding"], Drinking.Preview(Rules, s, Hero, Potion).Cures);
    }

    [Fact]
    public void The_last_dose_raises_ItemDestroyed_before_the_heal()
    {
        var at = new BeltSlot(Hero, 1);

        var (events, next) = Drinking.Resolve(Rules, Calm(5, doses: 1, at: at), Hero, Potion);

        Assert.Equal<GameEvent>(
            [
                new ItemUsed(Potion, Hero, Hero, ItemUseMode.Self),
                new ItemDestroyed(Potion, at, DestroyReason.UsedUp),
                new HealApplied(Hero, HealSource.Potion, 6, 6, 0, 11),
            ],
            events);
        Assert.Empty(next.Items);
    }

    [Fact]
    public void An_earlier_dose_leaves_the_stack_one_lower_on_the_belt()
    {
        var s = Calm(5, doses: 2);

        var (events, next) = Drinking.Resolve(Rules, s, Hero, Potion);

        Assert.Empty(events.OfType<ItemDestroyed>());
        var stack = Assert.Single(next.Items);
        Assert.Equal(1, stack.Count);
        Assert.Equal(new BeltSlot(Hero, 0), stack.Location);
    }

    public static TheoryData<string, CommandError> RefusalCases => new()
    {
        { "unknown item", CommandError.UnknownItem },
        { "unknown unit", CommandError.UnknownUnit },
        { "enemy", CommandError.InvalidTarget },
        { "0 HP", CommandError.InvalidTarget },
        { "no use block", CommandError.InvalidTarget },
        { "in the pack", CommandError.NotOnBelt },
        { "in a hand", CommandError.NotOnBelt },
        { "on the ground", CommandError.NotOnBelt },
        { "on an ally's belt", CommandError.NotOnBelt },
        { "another unit's turn", CommandError.NotYourTurn },
        { "bonus denied in combat", CommandError.BonusActionDenied },
        { "bonus used", CommandError.NoBonusActionLeft },
        { "bonus denied out of combat", CommandError.BonusActionDenied },
        { "full HP in combat", CommandError.FullHealth },
        { "full HP out of combat", CommandError.FullHealth },
        { "above a lowered maximum", CommandError.FullHealth },
    };

    // Each state also fails every later check it can: full HP throughout, and before the turn checks a Stunned hero with
    // its bonus action spent in the ally's turn.
    [Theory]
    [MemberData(nameof(RefusalCases))]
    public void Check_refusals_in_order(string name, CommandError error)
    {
        static GameState Late(ItemLocation? at = null, int hp = Fixtures.FullHp, string record = ItemFixtures.HealingPotion) =>
            BonusUsed(With(Fighting(Calm(hp, doses: 1, at: at, record: record), Ally), Catalogue.Stunned));

        var pack = new PackSlot(Hero, 0);
        var (s, unit, item) = name switch
        {
            "unknown item" => (Late(pack), Gone, NoItem),
            "unknown unit" => (Late(pack, record: ItemFixtures.FloorKey), Gone, Potion),
            "enemy" => (Late(pack), Foe, Potion),
            "0 HP" => (Late(pack, hp: 0), Hero, Potion),
            "no use block" => (Late(pack, record: ItemFixtures.FloorKey), Hero, Potion),
            "in the pack" => (Late(pack), Hero, Potion),
            "in a hand" => (Late(new WeaponSetSlot(Hero, WeaponSetId.A, Hand.Main)), Hero, Potion),
            "on the ground" => (Late(new GroundSpot(new GridPos(0, 0), 0)), Hero, Potion),
            "on an ally's belt" => (Late(new BeltSlot(Ally, 0)), Hero, Potion),
            "another unit's turn" => (Late(), Hero, Potion),
            "bonus denied in combat" => (BonusUsed(With(Fighting(Calm(Fixtures.FullHp)), Catalogue.Stunned)), Hero, Potion),
            "bonus used" => (BonusUsed(Fighting(Calm(Fixtures.FullHp))), Hero, Potion),
            "bonus denied out of combat" => (With(Calm(Fixtures.FullHp), Catalogue.Stunned), Hero, Potion),
            "full HP in combat" => (Fighting(Calm(Fixtures.FullHp)), Hero, Potion),
            "full HP out of combat" => (Calm(Fixtures.FullHp), Hero, Potion),
            "above a lowered maximum" => (Calm(Fixtures.FullHp + 1), Hero, Potion),
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, null),
        };

        Assert.Equal(error, Drinking.Check(Rules, s, unit, item));
        AssertPreview(Drinking.Preview(Rules, s, unit, item), error, 0, 0, 0, 0);
    }

    // Out of combat the drink is a tick of its own, with a fresh budget, so last tick's action does not count against
    // Dazed's "one of": reading the stored budget would refuse this.
    [Fact]
    public void A_Dazed_unit_may_drink_out_of_combat_after_last_ticks_action()
    {
        var s = ActionUsed(With(Calm(5), Catalogue.Dazed));
        Assert.Equal(1, s.FindUnit(Hero)!.Budget.ActionsUsed);

        Assert.Equal(CommandError.None, Drinking.Check(Rules, s, Hero, Potion));
    }

    [Fact]
    public void A_Dazed_unit_that_has_acted_is_refused_in_combat()
    {
        var dazed = With(Fighting(Calm(5)), Catalogue.Dazed);
        Assert.Equal(CommandError.None, Drinking.Check(Rules, dazed, Hero, Potion));

        Assert.Equal(CommandError.BonusActionDenied, Drinking.Check(Rules, ActionUsed(dazed), Hero, Potion));
    }

    // Owner answer 1: the check reads the stored HP, although Bleeding would hurt the hero at the start of that tick.
    [Fact]
    public void A_Bleeding_unit_at_full_HP_out_of_combat_is_refused_FullHealth()
    {
        var s = With(Calm(Fixtures.FullHp), Catalogue.Bleeding, 2);

        Assert.Equal(CommandError.FullHealth, Drinking.Check(Rules, s, Hero, Potion));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Preview_equals_resolution(bool inCombat)
    {
        var s = With(Calm(13, doses: 1), Catalogue.Bleeding, 2);
        s = inCombat ? Fighting(s) : s;
        var digest = StateDigest.Of(s);

        var preview = Drinking.Preview(Rules, s, Hero, Potion);
        var (events, next) = Drinking.Resolve(Rules, s, Hero, Potion);

        AssertPreview(preview, CommandError.None, 6, 4, 2, 17, "cond.bleeding");
        var heal = HealOf(events);
        AssertPreview(
            preview, CommandError.None, heal.Amount, heal.Healed, heal.Overheal, next.FindUnit(Hero)!.Hp,
            [.. events.OfType<ConditionEnded>().Select(e => e.ConditionId)]);
        Assert.Equal(digest, StateDigest.Of(s));
    }

    /// <summary>
    /// The preview of a companion's drink reads the companion (M1-18a final review T1): the hero is Stunned, at its full
    /// 17 HP and heals 6, while the ally, at 30 of 35 HP, heals 12.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Preview_of_an_allys_drink_reads_the_ally(bool inCombat)
    {
        var s = With(Calm(Fixtures.FullHp, at: new BeltSlot(Ally, 0)), Catalogue.Stunned);
        s = Conditions.Insert(Rules, s, Catalogue.Bleeding, Ally, new EffectSource(Foe), new ConditionInsert(Value: 2)).Next;
        var u = s.FindUnit(Ally)!;
        var stats = Fixtures.Stats with { Level = 3, Abilities = new Abilities(0, 0, 2, 0, 0, 0) };
        s = s with { Units = s.Units.Replace(u, u with { Stats = stats, Hp = 30 }) };
        s = inCombat ? Fighting(s, Ally) : s;

        AssertPreview(Drinking.Preview(Rules, s, Ally, Potion), CommandError.None, 12, 5, 7, 35, "cond.bleeding");
    }

    [Fact]
    public void Preview_refuses_an_ended_run_then_a_pending_decision_before_any_check()
    {
        var pending = Calm(5) with
        {
            Pending = new PendingDecision(new DecisionId(1), Hero, DecisionKind.ShrineBoon, [0, 1, 2], new GridPos(0, 0)),
        };
        var ended = pending with { Ended = new RunEnd(RunEndCause.Victory, null) };

        AssertPreview(Drinking.Preview(Rules, ended, Hero, NoItem), CommandError.RunEnded, 0, 0, 0, 0);
        AssertPreview(Drinking.Preview(Rules, pending, Hero, NoItem), CommandError.DecisionPending, 0, 0, 0, 0);
        AssertPreview(Drinking.Preview(Rules, ended, Hero, Potion), CommandError.RunEnded, 0, 0, 0, 0);
        AssertPreview(Drinking.Preview(Rules, pending, Hero, Potion), CommandError.DecisionPending, 0, 0, 0, 0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_drink_draws_nothing_and_spends_no_budget(bool inCombat)
    {
        var s = inCombat ? Fighting(Calm(5)) : Calm(5);

        var (events, next) = Drinking.Resolve(Rules, s, Hero, Potion);

        Assert.NotEmpty(events);
        Assert.Equal(s.Rng.Combat.Counter, next.Rng.Combat.Counter);
        Assert.Equal(s.Rng.Shrine.Counter, next.Rng.Shrine.Counter);
        Assert.Equal(s.FindUnit(Hero)!.Budget, next.FindUnit(Hero)!.Budget);
    }
}
