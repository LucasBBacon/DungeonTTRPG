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
/// M1-16c-2 Task 14 (W 11.3 :1256-1259; ITEMS 7.1, 18.1; owner answer 7; lead's call 11): the hand swap,
/// <see cref="SwapHandsCommand"/>, which exchanges the main-hand and off-hand items of the active weapon set with two
/// <see cref="ItemMoved"/>. Free out of combat; the bonus action in combat; no tick, no draw, and it does not close an
/// open Attack action. Its refusals follow Retrieve's order, costs before <see cref="Inventory.CheckSet"/>, each costing
/// nothing. The hero (1) at (0,0), the ally (2) at (0,1), the tough foe (3) at (1,0); the hero holds a dagger in the main
/// hand (item 1) and a handaxe in the off hand (item 2) of set A unless a row says otherwise.
/// </summary>
public class HandSwapTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId A = new(2);
    private static readonly UnitId F = new(3);
    private static readonly UnitId Gone = new(9);

    private const string OffHand = "act.offhand";
    private const string Dagger = "item.weapon.dagger";
    private const string Handaxe = "item.weapon.handaxe";
    private const string Longsword = "item.weapon.longsword";

    private static readonly RulesContext R = Rules();

    private static readonly GridMap Open = GridMap.Parse(
        "........",
        "........",
        "........");

    private static readonly WeaponSetSlot MainSlot = new(H, WeaponSetId.A, Hand.Main);
    private static readonly WeaponSetSlot OffSlot = new(H, WeaponSetId.A, Hand.Off);

    private static GameState Calm(string? main = Dagger, string? off = Handaxe)
    {
        var s = GameState.Create(Open, [Hero(1, 0, 0), Hero(2, 0, 1), ToughFoe(3, 1, 0)], 7);
        return Arm(R, s, H, main, off);
    }

    private static GameState Fighting(string? main = Dagger, string? off = Handaxe) => InFight(Calm(main, off), H, A, F);

    private static TurnBudget Budget(GameState s) => s.FindUnit(H)!.Budget;

    private static GameState WithBudget(GameState s, UnitId unit, TurnBudget budget)
    {
        var u = s.FindUnit(unit)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), u with { Budget = budget }) };
    }

    private static StepResult Ok(GameState s, Command command)
    {
        var r = Engine.Apply(s, command, R);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    // The swap accepted: the two ItemMoved, off first (the PartyView exchange order), the hands exchanged, and no tick,
    // draw or event sequence; the fold of the events gives the state, budget aside.
    private static StepResult Swapped(GameState s)
    {
        var main = Inventory.At(s, MainSlot)!;
        var off = Inventory.At(s, OffSlot)!;
        var r = Engine.Apply(s, new SwapHandsCommand(H), R);
        Assert.Equal(CommandError.None, r.Error);
        Assert.Equal<GameEvent>([new ItemMoved(off.Id, OffSlot, MainSlot), new ItemMoved(main.Id, MainSlot, OffSlot)], r.Events);
        Assert.Equal(off.Id, Inventory.At(r.State, MainSlot)!.Id);
        Assert.Equal(main.Id, Inventory.At(r.State, OffSlot)!.Id);
        Assert.Equal(WeaponSetId.A, r.State.FindUnit(H)!.ActiveSet);

        Assert.Equal(s.Tick, r.State.Tick);
        Assert.Equal(s.Phase, r.State.Phase);
        Assert.Equal(s.Step, r.State.Step);
        Assert.Equal(s.NextEventSeq, r.State.NextEventSeq);
        Assert.Equal(s.Rng.Combat.Counter, r.State.Rng.Combat.Counter);
        Assert.Equal(s.Rng.Shrine.Counter, r.State.Rng.Shrine.Counter);
        return r;
    }

    [Fact]
    public void Out_of_combat_the_swap_is_free_and_takes_no_tick()
    {
        var s = Calm();
        var r = Swapped(s);
        Assert.Equal(Budget(s), Budget(r.State));
        Assert.Equal((Handaxe, Dagger), (Inventory.At(r.State, MainSlot)!.Record, Inventory.At(r.State, OffSlot)!.Record));

        // And back again.
        var back = Swapped(r.State);
        Assert.Equal(StateDigest.Of(s), StateDigest.Of(back.State));
    }

    [Fact]
    public void In_combat_the_swap_spends_the_bonus_action()
    {
        var s = Fighting();
        Assert.False(Budget(s).BonusUsed);

        var r = Swapped(s);

        // The cost is exactly the bonus action: no action, no attack, nothing else of the budget.
        Assert.Equal(Budget(s) with { BonusUsed = true }, Budget(r.State));
        Assert.Same(s.Combat, r.State.Combat);
    }

    [Fact]
    public void The_swap_does_not_close_an_open_Attack_action()
    {
        // Two attacks in the Attack action: the swap between them leaves the second one open.
        var rules = R.WithAttacksPerAction(2);
        var s = Fighting();
        var first = Engine.Apply(s, Command(H, F), rules);
        Assert.True(first.Ok, first.Error.ToString());
        var swap = Engine.Apply(first.State, new SwapHandsCommand(H), rules);
        Assert.True(swap.Ok, swap.Error.ToString());
        Assert.Equal(Budget(first.State) with { BonusUsed = true }, Budget(swap.State));

        var second = Engine.Apply(swap.State, Command(H, F), rules);
        Assert.True(second.Ok, second.Error.ToString());
        Assert.Equal(default, second.Events.OfType<AbilityCostPaid>().Single().Charged);
        Assert.Equal(Handaxe, second.Events.OfType<AttackDeclared>().Single().Weapon);
    }

    [Fact]
    public void A_swap_after_a_dagger_attack_lets_Nick_apply()
    {
        // Owner answer 7: the main-hand dagger's Attack-action attack unlocks the off hand; the swap puts the dagger in the
        // off hand and spends the bonus action, and the off-hand dagger attack is still Nick: part of the action, free.
        var main = Ok(Fighting(), Command(H, F));
        Assert.Equal(Dagger, main.Events.OfType<AttackDeclared>().Single().Weapon);
        Assert.Equal(1, Budget(main.State).LightAttackAction);
        Assert.False(WeaponAttack.NickApplies(R, main.State, H));

        var swap = Swapped(main.State);
        Assert.True(Budget(swap.State).BonusUsed);
        Assert.Equal(1, Budget(swap.State).LightAttackAction);
        Assert.True(WeaponAttack.NickApplies(R, swap.State, H));

        var nick = Ok(swap.State, new UseAbilityCommand(H, OffHand, new UnitsTarget([F])));
        Assert.Equal(default, nick.Events.OfType<AbilityCostPaid>().Single().Charged);
        var declared = nick.Events.OfType<AttackDeclared>().Single();
        Assert.Equal((Dagger, AttackRole.OffHand), (declared.Weapon, declared.Role));
        Assert.Equal(Budget(swap.State).ActionsUsed, Budget(nick.State).ActionsUsed);
        Assert.Contains(new TurnKeyUse(TurnKeys.OffHand, swap.State.TurnId), nick.State.FindUnit(H)!.LastUsed);
    }

    public static TheoryData<string, CommandError> RefusalCases => new()
    {
        { "unknown unit", CommandError.UnknownUnit },
        { "enemy", CommandError.InvalidTarget },
        { "weapon and shield", CommandError.WrongHand },
        { "one weapon", CommandError.InvalidTarget },
        { "empty main", CommandError.InvalidTarget },
        { "one weapon, out of turn", CommandError.InvalidTarget },
        { "another unit's turn", CommandError.NotYourTurn },
        { "dazed with the action used", CommandError.BonusActionDenied },
        { "bonus used", CommandError.NoBonusActionLeft },
        { "weapon and shield, bonus used", CommandError.NoBonusActionLeft },
    };

    [Theory]
    [MemberData(nameof(RefusalCases))]
    public void Refusals(string name, CommandError error)
    {
        var (s, unit) = name switch
        {
            "unknown unit" => (Fighting(), Gone),
            "enemy" => (Fighting(), F),
            // A shield in the main hand is WrongHand (W 11.1): the shield reaches CheckSet.
            "weapon and shield" => (Fighting(Longsword, ItemFixtures.Shield), H),
            "one weapon" => (Fighting(Dagger, null), H),
            "empty main" => (Fighting(null, Handaxe), H),
            // The empty hand is read before the turn.
            "one weapon, out of turn" => (InFight(Calm(Dagger, null), A, H, F), H),
            "another unit's turn" => (InFight(Calm(), A, H, F), H),
            // Dazed denies oneOf: with the action used, the bonus action is denied.
            "dazed with the action used" => (Dazed(), H),
            "bonus used" => (WithBudget(Fighting(), H, Budget(Fighting()) with { BonusUsed = true }), H),
            // The costs are read before CheckSet (the Retrieve order).
            "weapon and shield, bonus used" => (WithBudget(Fighting(Longsword, ItemFixtures.Shield), H, Budget(Fighting()) with { BonusUsed = true }), H),
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, null),
        };

        Refused(s, unit, error);
    }

    [Fact]
    public void Out_of_combat_a_shield_is_still_WrongHand()
    {
        Refused(Calm(Longsword, ItemFixtures.Shield), H, CommandError.WrongHand);
        Refused(Calm(Dagger, null), H, CommandError.InvalidTarget);
    }

    private static GameState Dazed()
    {
        var s = Conditions.Insert(R, Fighting(), "cond.dazed", H, new EffectSource(F), ConditionInsert.None).Next;
        return WithBudget(s, H, Budget(s) with { ActionsUsed = 1 });
    }

    [Fact]
    public void The_fold_equals_the_state()
    {
        // Out of combat the fold is the whole result.
        var calm = Calm();
        var r = Swapped(calm);
        Assert.Equal(StateDigest.Of(InventoryFold.ApplyAll(calm, r.Events)), StateDigest.Of(r.State));

        // In combat the fold needs the in-combat WeaponSet → WeaponSet row, and gives the state, budget aside.
        var fight = Fighting();
        var f = Swapped(fight);
        var folded = InventoryFold.ApplyAll(fight, f.Events);
        Assert.Equal(StateDigest.Of(WithBudget(folded, H, Budget(f.State))), StateDigest.Of(f.State));
    }

    /// <summary>A refusal costs nothing: the same state, no events, the same digest, counters, tick and phase.</summary>
    private static void Refused(GameState s, UnitId unit, CommandError error, RulesContext? rules = null)
    {
        var digest = StateDigest.Of(s);
        var r = Engine.Apply(s, new SwapHandsCommand(unit), rules ?? R);
        Assert.Equal(error, r.Error);
        Assert.Same(s, r.State);
        Assert.Empty(r.Events);
        Assert.Equal(digest, StateDigest.Of(r.State));
        Assert.Equal(s.Rng.Combat.Counter, r.State.Rng.Combat.Counter);
        Assert.Equal(s.Tick, r.State.Tick);
        Assert.Equal(s.NextEventSeq, r.State.NextEventSeq);
    }

    [Fact]
    public void An_untrained_shield_hand_swap_is_WrongHand_not_Untrained()
    {
        // pin: passes at HEAD. The hand swap has no training gate (OD-10): the shield in the main hand is WrongHand.
        var rules = R.WithArmourTraining([new UnitArmourTraining(H, ArmourTraining.Heavy, false)]);

        Refused(InFight(Calm(Longsword, ItemFixtures.Shield), H, A, F), H, CommandError.WrongHand, rules);
        Refused(Calm(Longsword, ItemFixtures.Shield), H, CommandError.WrongHand, rules);
    }
}
