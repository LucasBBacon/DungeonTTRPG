using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// Raise (M1-17f-1 Task 3; AR 14.5, AR 6.1, AR 16.3; lead's calls 7, 8 and 10): the Toll-Taker's Shield's <c>prop.raise</c>
/// grants <see cref="Raise"/>, a bonus action paid from the shield's rest pool (1 / 1 / 2 by band) that sets the budget's
/// <see cref="TurnBudget.Raised"/> bit. While it holds, the shield part of AC is 2 more (<see cref="Armour.RaiseBonus"/>),
/// so Pry drops it with the part, and a set swap or an untrained shield gives no +2. It ends when the holder's own next turn
/// starts (the budget's reset). Repository content. The scene: H a party hero at (0,0) with <see cref="TollTakers"/> in
/// set A's off hand; F a tough enemy at (1,0) with a longsword and <c>act.attack</c>; in a fight on H's turn.
/// </summary>
public class RaiseTests
{
    internal const string Raise = "ability.item.raise";
    internal const string TollTakers = "item.shield.toll_takers_shield";
    private const string RaiseProperty = "prop.raise";
    private const string Longsword = "item.weapon.longsword";
    private const string Flail = "item.weapon.flail";

    private static readonly RulesContext R = RulesContext.Create(Catalogue.Content);

    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);

    private static GameState Calm(int level = 1, string fMain = Longsword, Func<GameState, GameState>? arm = null)
    {
        var s = GameState.Create(
            GridMap.Parse("......", "......"),
            [WeaponFixtures.Hero(1, 0, 0, level: level), WeaponFixtures.ToughFoe(2, 1, 0) with { Abilities = [WeaponFixtures.Attack] }],
            7);
        s = WeaponFixtures.Arm(R, s, F, fMain);
        return arm is null ? WeaponFixtures.Arm(R, s, H, null, TollTakers) : arm(s);
    }

    private static GameState Scene(int level = 1, string fMain = Longsword, Func<GameState, GameState>? arm = null) =>
        WeaponFixtures.InFight(Calm(level, fMain, arm), H, F);

    private static UseAbilityCommand Use => new(H, Raise, new SelfTarget());

    private static int Shield(GameState s) => s.Items.Single(i => i.Record == TollTakers).Id;

    private static int? Current(GameState s) => ItemPools.Current(R, s, Inventory.Find(s, Shield(s))!, RaiseProperty);

    private static GameState Ok(GameState s, Command c)
    {
        var r = Engine.Apply(s, c, R);
        Assert.True(r.Ok, r.Error.ToString());
        return r.State;
    }

    private static GameState Edit(GameState s, UnitId id, Func<Unit, Unit> edit) =>
        s with { Units = [.. s.Units.Select(u => u.Id == id ? edit(u) : u)] };

    // Refused at no cost: the same state and no events.
    private static void AssertRefused(RulesContext rules, GameState s, Command c, CommandError e)
    {
        var digest = StateDigest.Of(s);
        var r = Engine.Apply(s, c, rules);
        Assert.Equal(e, r.Error);
        Assert.Same(s, r.State);
        Assert.Empty(r.Events);
        Assert.Equal(digest, StateDigest.Of(r.State));
    }

    [Fact]
    public void Raise_adds_2_in_the_shield_part()
    {
        var s = Scene();
        Assert.Equal(2, Armour.ShieldPart(R, s, H));
        long visible = Armour.VisibleAC(R, s, H);
        long plain = Armour.AC(R, s, H, AcAttack.Plain);

        var raised = Ok(s, Use);

        Assert.Equal(4, Armour.ShieldPart(R, raised, H));
        Assert.Equal(visible + 2, Armour.VisibleAC(R, raised, H));
        Assert.Equal(plain + 2, Armour.AC(R, raised, H, AcAttack.Plain));
        Assert.True(raised.FindUnit(H)!.Budget.Raised);
    }

    // Critic B2: the bonus action and one charge, both.
    [Fact]
    public void Raise_pays_a_bonus_action_and_one_charge()
    {
        var s = Scene();
        Assert.Equal(1, Current(s));

        var r = Engine.Apply(s, Use, R);

        Assert.True(r.Ok, r.Error.ToString());
        var paid = Assert.Single(r.Events.OfType<AbilityCostPaid>());
        Assert.True(paid.Charged.BonusUsed);
        Assert.Equal(new ItemChargeSpent(H, Shield(s), RaiseProperty), Assert.Single(r.Events.OfType<ItemChargeSpent>()));
        Assert.Equal(0, Current(r.State));
    }

    // Review Focus 2: the bonus holds through the foe's turn and is gone once the holder's own next turn has started.
    [Fact]
    public void Raise_lasts_until_the_holders_next_turn_starts()
    {
        var s = Scene();
        long before = Armour.AC(R, s, H, AcAttack.Plain);

        s = Ok(Ok(s, Use), new EndTurnCommand(H));
        Assert.True(s.Combat!.HoldsTurn(F));
        Assert.True(s.FindUnit(H)!.Budget.Raised);
        Assert.Equal(before + 2, Armour.AC(R, s, H, AcAttack.Plain));

        s = Ok(s, new EndTurnCommand(F));
        Assert.True(s.Combat!.HoldsTurn(H));
        Assert.False(s.FindUnit(H)!.Budget.Raised);
        Assert.Equal(before, Armour.AC(R, s, H, AcAttack.Plain));
    }

    // Lead's call 8: no "already raised" refusal; the bonus action is the limit. Level 9 (band b3) holds 2 uses, so the
    // pool is not the cause.
    [Fact]
    public void A_second_Raise_in_a_turn_is_refused_NoBonusActionLeft()
    {
        var s = Ok(Scene(level: 9), Use);
        Assert.Equal(1, Current(s));

        AssertRefused(R, s, Use, CommandError.NoBonusActionLeft);
    }

    // Review Focus 1: a spent Raise is refused, never free.
    [Fact]
    public void A_spent_Raise_is_refused_NoUsesLeft()
    {
        var s = Ok(Scene(), Use);
        s = Ok(Ok(s, new EndTurnCommand(H)), new EndTurnCommand(F));
        Assert.True(s.Combat!.HoldsTurn(H));
        Assert.False(s.FindUnit(H)!.Budget.BonusUsed);
        Assert.Equal(0, Current(s));

        AssertRefused(R, s, Use, CommandError.NoUsesLeft);
    }

    public static TheoryData<string> NoGrantRows => new() { "plain shield", "spare set", "no shield" };

    // Critic S2: the grant is derived, so a shield that grants nothing, a Toll-Taker's in the spare set, or no shield gives
    // UnknownAbility.
    [Theory]
    [MemberData(nameof(NoGrantRows))]
    public void Raise_is_refused_UnknownAbility_without_a_granting_active_shield(string row)
    {
        Func<GameState, GameState> arm = row switch
        {
            "plain shield" => st => WeaponFixtures.Arm(R, st, H, null, ItemFixtures.Shield),
            "spare set" => st => WeaponFixtures.Arm(R, st, H, null, TollTakers, WeaponSetId.B),
            "no shield" => st => st,
            _ => throw new ArgumentException(row, nameof(row)),
        };
        var s = Scene(arm: arm);

        AssertRefused(R, s, Use, CommandError.UnknownAbility);
    }

    // Lead's call 7: the refusal is keyed on the raise hook, among Targetable's action refusals.
    [Fact]
    public void An_untrained_shield_refuses_Raise_Untrained()
    {
        var rules = R.WithArmourTraining([new UnitArmourTraining(H, ArmourTraining.Heavy, false)]);
        var s = Scene();

        AssertRefused(rules, s, Use, CommandError.Untrained);

        // The control: trained, the same state is Ok.
        Assert.True(Engine.Apply(s, Use, R).Ok);
    }

    [Fact]
    public void Raise_out_of_combat_is_refused_NotInCombat() =>
        AssertRefused(R, Calm(), Use, CommandError.NotInCombat);

    // Review Focus 3 (AR 14.5): Raise is part of the shield part, so Pry ignores it.
    [Fact]
    public void Pry_ignores_Raise()
    {
        var s = Scene(fMain: Flail);
        long unraisedPry = Armour.AC(R, s, H, new AcAttack(true));
        var raised = Ok(s, Use);

        var plan = WeaponAttack.Plan(R, raised, F, R.Ability(WeaponFixtures.Attack), AttackMode.Melee, H);
        Assert.Equal(4, plan.Pried);
        Assert.Equal(unraisedPry, Armour.AC(R, raised, H, new AcAttack(true)));
    }

    // Critique grants-raise/F1: the +2 is gated on an active trained shield, so a set swap drops it with the shield part.
    [Fact]
    public void A_set_swap_drops_the_Raise_bonus()
    {
        var s = Scene();
        long visible = Armour.VisibleAC(R, s, H);
        s = Ok(s, Use);
        Assert.Equal(4, Armour.ShieldPart(R, s, H));

        s = Edit(s, H, u => u with { Budget = u.Budget with { BonusUsed = false } });
        s = Ok(s, new SwapWeaponSetsCommand(H));
        Assert.True(s.FindUnit(H)!.Budget.Raised);
        Assert.Equal(0, Armour.ShieldPart(R, s, H));
        Assert.Equal(visible - 2, Armour.VisibleAC(R, s, H));

        s = Edit(s, H, u => u with { ActiveSet = WeaponSetId.A });
        Assert.Equal(4, Armour.ShieldPart(R, s, H));
    }

    // Why a live swap cannot drop the Raise in the same turn: the swap costs the bonus action Raise has spent.
    [Fact]
    public void A_set_swap_after_Raise_is_refused_NoBonusActionLeft()
    {
        var s = Ok(Scene(), Use);

        AssertRefused(R, s, new SwapWeaponSetsCommand(H), CommandError.NoBonusActionLeft);
    }

    // Review Focus 4 (critique spec-exec/F16): the preview equals resolution against a raised target.
    [Fact]
    public void The_preview_reads_the_raised_AC()
    {
        var s = Scene();
        long unraised = Armour.AC(R, s, H, AcAttack.Plain);
        s = Ok(Ok(s, Use), new EndTurnCommand(H));
        Assert.True(s.Combat!.HoldsTurn(F));
        long raised = Armour.AC(R, s, H, AcAttack.Plain);
        Assert.Equal(unraised + 2, raised);

        var preview = AbilityUse.Preview(R, s, F, WeaponFixtures.Attack, new UnitsTarget([H]), AttackMode.Melee);
        Assert.Equal(CommandError.None, preview.Error);
        Assert.Equal(raised, Assert.Single(preview.Targets).Setup!.Value.Target);

        var r = Engine.Apply(s, WeaponFixtures.Command(F, H, AttackMode.Melee), R);
        Assert.True(r.Ok, r.Error.ToString());
        Assert.Equal(raised, Assert.Single(r.Events.OfType<AttackRolled>()).Result.Target);
    }

    // S8: a camp refills a rest pool (ItemPools maps Camp to Rest); no engine source passes Camp.
    [Fact]
    public void A_camp_refills_Raise()
    {
        var s = Scene();
        s = ChargeFixtures.Spend(s, H, Shield(s), RaiseProperty);
        Assert.Equal(0, Current(s));

        Assert.Equal(1, Current(ItemPools.Refilled(R, s, RefillTag.Camp)));
    }
}
