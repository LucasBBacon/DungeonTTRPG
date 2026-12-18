using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// The weapon-set swap, <see cref="SwapWeaponSetsCommand"/> (M1-15b Task 4, plan call 4; ITEMS 7.1): free out of combat,
/// the bonus action in combat, allowed onto an empty set, and its refusals in order, each costing nothing.
/// </summary>
public class SwapWeaponSetsTests
{
    private static readonly UnitId Hero = new(1);
    private static readonly UnitId Ally = new(2);
    private static readonly UnitId Foe = new(3);
    private static readonly UnitId Gone = new(9);
    private static readonly RulesContext Rules = ItemFixtures.Rules();

    // Two party units, the hero holding a longsword in set A, and an enemy; out of combat.
    private static GameState Calm() =>
        ItemFixtures.Seed(
            Rules,
            GameState.Create(
                GridMap.Parse("...."),
                [Fixtures.U(1, 0, 0), Fixtures.U(2, 1, 0), new Unit(Foe, new GridPos(3, 0), Faction.Enemy, [], Fixtures.EnemyStats, 12)],
                7,
                hero: Hero),
            (ItemFixtures.Longsword, new WeaponSetSlot(Hero, WeaponSetId.A, Hand.Main), 1)).State;

    // Calm() in a fight, the hero holding the turn in round 1.
    private static GameState Fighting() => ItemFixtures.Fight(Calm(), Hero, Ally, Foe);

    private static TurnBudget Budget(GameState s, UnitId unit) => s.FindUnit(unit)!.Budget;

    private static GameState WithBudget(GameState s, UnitId unit, TurnBudget budget)
    {
        var u = s.FindUnit(unit)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), u with { Budget = budget }) };
    }

    private static StepResult Accepted(GameState s, UnitId unit)
    {
        var before = s.FindUnit(unit)!.ActiveSet;
        var r = Engine.Apply(s, new SwapWeaponSetsCommand(unit), Rules);
        Assert.Equal(CommandError.None, r.Error);
        Assert.Equal<GameEvent>([new WeaponSetsSwapped(unit)], r.Events);
        Assert.Equal(before == WeaponSetId.A ? WeaponSetId.B : WeaponSetId.A, r.State.FindUnit(unit)!.ActiveSet);

        // No tick, no draw, no event sequence; no item moves.
        Assert.Equal(s.Tick, r.State.Tick);
        Assert.Equal(s.Phase, r.State.Phase);
        Assert.Equal(s.Step, r.State.Step);
        Assert.Equal(s.NextEventSeq, r.State.NextEventSeq);
        Assert.Equal(s.Rng.Combat.Counter, r.State.Rng.Combat.Counter);
        Assert.Equal(s.Rng.Shrine.Counter, r.State.Rng.Shrine.Counter);
        Assert.True(s.Items.SequenceEqual(r.State.Items));

        // The fold of the event gives the same state, budget aside.
        var folded = InventoryFold.ApplyAll(s, r.Events);
        Assert.Equal(StateDigest.Of(WithBudget(folded, unit, Budget(r.State, unit))), StateDigest.Of(r.State));
        return r;
    }

    [Fact]
    public void Out_of_combat_the_swap_is_free_and_takes_no_tick()
    {
        var s = Calm();
        var r = Accepted(s, Hero);
        Assert.Equal(Budget(s, Hero), Budget(r.State, Hero));

        // And back again.
        var back = Accepted(r.State, Hero);
        Assert.Equal(WeaponSetId.A, back.State.FindUnit(Hero)!.ActiveSet);
        Assert.Equal(Budget(s, Hero), Budget(back.State, Hero));
    }

    [Fact]
    public void In_combat_the_swap_spends_the_bonus_action()
    {
        var s = Fighting();
        Assert.False(Budget(s, Hero).BonusUsed);

        var r = Accepted(s, Hero);
        Assert.Equal(Budget(s, Hero) with { BonusUsed = true }, Budget(r.State, Hero));

        // Nothing else of the fight changed.
        Assert.Same(s.Combat, r.State.Combat);
    }

    [Fact]
    public void Swapping_to_an_empty_set_is_allowed()
    {
        var s = Calm();
        Assert.True(Inventory.In(s, Hero, LocationKind.WeaponSet).All(i => ((WeaponSetSlot)i.Location).Set == WeaponSetId.A));

        Accepted(s, Hero);
        Accepted(Fighting(), Hero);

        // The ally holds nothing at all.
        Accepted(Calm(), Ally);
    }

    public static TheoryData<string, CommandError> RefusalCases => new()
    {
        { "unknown unit", CommandError.UnknownUnit },
        { "enemy", CommandError.InvalidTarget },
        { "another unit's turn", CommandError.NotYourTurn },
        { "before round 1", CommandError.NotYourTurn },
        { "bonus denied", CommandError.BonusActionDenied },
        { "bonus used", CommandError.NoBonusActionLeft },
    };

    [Theory]
    [MemberData(nameof(RefusalCases))]
    public void Refusals(string name, CommandError error)
    {
        var (s, unit) = name switch
        {
            "unknown unit" => (Fighting(), Gone),
            // An enemy is refused before the turn is read: it does not hold the turn here.
            "enemy" => (Fighting(), Foe),
            "another unit's turn" => (Fighting(), Ally),
            "before round 1" => (Calm() with
            {
                Combat = new CombatState([Hero, Ally, Foe], 0, 1, BeforeRound1: true),
                FightCount = Calm().FightCount + 1,
            }, Hero),
            // The denial is read before the spent bonus: both hold here.
            "bonus denied" => (WithBudget(Stunned(), Hero, Budget(Stunned(), Hero) with { BonusUsed = true }), Hero),
            "bonus used" => (WithBudget(Fighting(), Hero, Budget(Fighting(), Hero) with { BonusUsed = true }), Hero),
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, null),
        };

        Refused(s, unit, error);

        // The enemy is refused out of combat too, and so is an unknown unit.
        if (name is "unknown unit" or "enemy")
        {
            Refused(Calm(), unit, error);
        }
    }

    private static GameState Stunned() =>
        Conditions.Insert(Rules, Fighting(), Catalogue.Stunned, Hero, new EffectSource(Foe), ConditionInsert.None).Next;

    /// <summary>A refusal costs nothing: the same state, no events, the same digest, budget, counters, tick and phase.</summary>
    private static void Refused(GameState s, UnitId unit, CommandError error)
    {
        var digest = StateDigest.Of(s);
        var r = Engine.Apply(s, new SwapWeaponSetsCommand(unit), Rules);
        Assert.Equal(error, r.Error);
        Assert.Same(s, r.State);
        Assert.Empty(r.Events);
        Assert.Equal(digest, StateDigest.Of(r.State));
        Assert.Equal(s.Rng.Combat.Counter, r.State.Rng.Combat.Counter);
        Assert.Equal(s.Rng.Shrine.Counter, r.State.Rng.Shrine.Counter);
        Assert.Equal(s.Tick, r.State.Tick);
        Assert.Equal(s.Phase, r.State.Phase);
        Assert.Equal(s.NextEventSeq, r.State.NextEventSeq);
    }

    [Fact]
    public void An_untrained_shield_in_the_spare_set_swaps_in()
    {
        // pin: passes at HEAD for the swap; positive control RetrieveTests.An_untrained_Retrieve_of_a_shield_is_refused_and_keeps_its_action.
        // OD-10 parks the swap gate for M2, so an untrained shield swaps in; it gives no AC (AR 10.1).
        var rules = Rules.WithArmourTraining([new UnitArmourTraining(Hero, ArmourTraining.Heavy, false)]);
        var s = ItemFixtures.Seed(rules, Calm(), (ItemFixtures.Shield, new WeaponSetSlot(Hero, WeaponSetId.B, Hand.Off), 1)).State;
        Assert.Equal(10, Armour.VisibleAC(rules, s, Hero));

        var r = Engine.Apply(s, new SwapWeaponSetsCommand(Hero), rules);

        Assert.Equal(CommandError.None, r.Error);
        Assert.Equal<GameEvent>([new WeaponSetsSwapped(Hero)], r.Events);
        Assert.Equal(WeaponSetId.B, r.State.FindUnit(Hero)!.ActiveSet);
        Assert.Equal(10, Armour.VisibleAC(rules, r.State, Hero));
    }
}
