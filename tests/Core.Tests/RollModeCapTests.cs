using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.ContestKit;

namespace Dungeon.Core.Tests;

/// <summary>
/// The roll-mode cap (M1-17f-2 Task 2; AR 8.1 rule 6, AR 17.2's "Roll-mode cap" row, the M1 half): at most one gear
/// effect changes a weapon attack's roll mode, the first by priority (Supple, Ghost Step, Forewarned; lead's call 5), and
/// only when it changes it (lead's call 3: no disadvantage source already in the fold, D-15). None applies while the
/// target's AC holds Raise's charged bonus (lead's call 7; Pry drops it). The cap is decided once per plan
/// (<c>WeaponAttack.GearOf</c>, shared by <c>Plan</c> and <c>ChoiceValue</c>; lead's call 4), so Exploit and the ability
/// choice read the post-gear mode. A Cleave second never has Supple and a Skewer second unit gets no gear (lead's call
/// 12).
/// <para>
/// The scene: H a party hero at Str 2 with a longsword at (0,0); F a tough foe at (1,0) holding <c>act.attack</c>.
/// <see cref="R"/> is <see cref="ChargeFixtures.Rules"/> with <see cref="Adv"/> and <see cref="Dis"/>: conditions giving
/// advantage and disadvantage on their holder's attack rolls. <c>ItemFixtures.Fight</c> opens Forewarned for every unit
/// outside slot 0; each scene with an Ironwood, Tumbler's or Hound-Collar wearer states its slot.
/// </para>
/// </summary>
public class RollModeCapTests
{
    internal const string Leather = "item.armour.leather";
    internal const string Adv = "test.cap.adv";
    internal const string Dis = "test.cap.dis";

    private const string Hide = "item.armour.hide";
    private const string Longsword = "item.weapon.longsword";
    private const string Flail = "item.weapon.flail";
    private const string Dagger = "item.weapon.dagger";
    private const string Rapier = "item.weapon.rapier";
    private const string Longbow = "item.weapon.longbow";
    private const string Spear = "item.weapon.spear";

    internal static readonly RulesContext R = ChargeFixtures.Rules(
        Def(Adv, "condition", Roll("attackRoll", "advantage")),
        Def(Dis, "condition", Roll("attackRoll", "disadvantage")));

    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);
    private static readonly UnitId U = new(3);

    // H (Str 2, Dex `dex`) at (0,0) with `weapon`; F a tough foe at (1,0) holding act.attack, wearing `armour` when given;
    // U a tough foe at (0,1), beside H (a Cleave second's reach), wearing `uArmour` when given. Out of combat.
    private static GameState Calm(string weapon = Longsword, string? armour = null, int dex = 0, string? uArmour = null)
    {
        var s = GameState.Create(
            GridMap.Parse("......", "......", "......"),
            [
                WeaponFixtures.Hero(1, 0, 0, str: 2, dex: dex),
                WeaponFixtures.ToughFoe(2, 1, 0) with { Abilities = [WeaponFixtures.Attack] },
                WeaponFixtures.ToughFoe(3, 0, 1),
            ],
            7);
        s = WeaponFixtures.Arm(R, s, H, weapon);
        if (armour is not null)
        {
            s = ItemFixtures.Seed(R, s, (armour, new ArmourSlot(F), 1)).State;
        }

        if (uArmour is not null)
        {
            s = ItemFixtures.Seed(R, s, (uArmour, new ArmourSlot(U), 1)).State;
        }

        return s;
    }

    private static AttackPlan Plan(GameState s, AttackRole role, UnitId? target = null) =>
        WeaponAttack.Plan(R, s, H, R.Ability(WeaponFixtures.Attack), AttackMode.Melee, target ?? F, role: role);

    private static GameState Give(GameState s, UnitId unit, params string[] effects) =>
        effects.Aggregate(s, (state, e) => WeaponFixtures.Give(state, unit, e));

    // Hand-set after the fight helper (17f-1 Global Constraints): F's budget is Raised.
    private static GameState Raised(GameState s) =>
        s with { Units = [.. s.Units.Select(u => u.Id == F ? u with { Budget = u.Budget with { Raised = true } } : u)] };

    private static GameState WithShield(GameState s) => WeaponFixtures.Arm(R, s, F, null, RaiseTests.TollTakers);

    // Lead's call 5: Supple outranks Forewarned in the body-armour tier.
    [Fact]
    public void An_OA_on_a_pending_Tumbler_wearer_is_attributed_to_Supple()
    {
        // F in Tumbler's Leathers in slot 1: its Forewarned is open, yet the OA is Supple's.
        var s = WeaponFixtures.InFight(Calm(armour: ForewarnedTests.TumblersLeathers), H, F);
        Assert.True(Turns.FirstTurnPending(s, F));

        var plan = Plan(s, AttackRole.Opportunity);
        Assert.Equal(RollMode.Disadvantage, plan.Setup.Mode);
        Assert.Equal(new GearMode(ArmourVerbIds.Supple, null, RollMode.Normal), plan.Gear);

        // The same unit on a primary attack: Forewarned's, so the slot's Forewarned is live.
        Assert.Equal(PropertyRules.ForewarnedId, Plan(s, AttackRole.Primary).Gear?.Id);
    }

    public static TheoryData<string, string[], RollMode, string?, RollMode?, bool> ChangeRows => new()
    {
        { "none", [], RollMode.Disadvantage, PropertyRules.ForewarnedId, RollMode.Normal, true },
        { "advantage", [Adv], RollMode.Normal, PropertyRules.ForewarnedId, RollMode.Advantage, false },
        { "disadvantage", [Dis], RollMode.Disadvantage, null, null, false },
        // Lead's call 3: a cancelled Normal (D-15) is not changed by one more disadvantage, so no gear qualifies.
        { "both", [Adv, Dis], RollMode.Normal, null, null, false },
    };

    [Theory]
    [MemberData(nameof(ChangeRows))]
    public void Gear_applies_only_when_it_changes_the_mode(
        string row, string[] onH, RollMode mode, string? gear, RollMode? from, bool shut)
    {
        _ = row;
        // F in the Ironwood Vest in slot 1 (Forewarned open).
        var s = Give(WeaponFixtures.InFight(Calm(armour: ForewarnedTests.IronwoodVest), H, F), H, onH);

        var plan = Plan(s, AttackRole.Primary);
        Assert.Equal((mode, gear, from, shut), (plan.Setup.Mode, plan.Gear?.Id, plan.Gear?.From, plan.WindowShut));
    }

    public static TheoryData<string> ChargedRows => new() { "supple", "ghost step", "forewarned (hand-set)" };

    // Lead's call 7: the charged exclusion reads the AC term. Each row's unraised twin is the discriminating control.
    [Theory]
    [MemberData(nameof(ChargedRows))]
    public void The_charged_exclusion_suppresses_gear(string row)
    {
        var (s, role) = row switch
        {
            // F in leather (no Forewarned), H first.
            "supple" => (WeaponFixtures.InFight(WithShield(Calm(armour: Leather)), H, F), AttackRole.Opportunity),
            // F in Tumbler's Leathers in slot 0 (F holds the turn, so Forewarned is closed).
            "ghost step" => (WeaponFixtures.InFight(WithShield(Calm(armour: ForewarnedTests.TumblersLeathers)), F, H), AttackRole.Receive),
            // F in the Ironwood Vest in slot 1. Hand-set: no legal play raises a unit before its first turn (lead's call 18).
            _ => (WeaponFixtures.InFight(WithShield(Calm(armour: ForewarnedTests.IronwoodVest)), H, F), AttackRole.Primary),
        };

        var control = Plan(s, role);
        Assert.Equal(RollMode.Disadvantage, control.Setup.Mode);
        Assert.NotNull(control.Gear);

        var plan = Plan(Raised(s), role);
        Assert.True(Armour.ChargedBonus(R, Raised(s), F, plan.Ac) > 0);
        Assert.Null(plan.Gear);
        Assert.Equal(RollMode.Normal, plan.Setup.Mode);
    }

    // Lead's call 7: Pry drops the shield part, Raise's +2 with it, so Supple applies under Raise.
    [Fact]
    public void Pry_lets_Supple_apply_under_Raise()
    {
        var s = Raised(WeaponFixtures.InFight(WithShield(Calm(weapon: Flail, armour: Leather)), H, F));
        var plan = Plan(s, AttackRole.Opportunity);
        Assert.True(plan.Ac.Pry);
        Assert.Equal(RollMode.Disadvantage, plan.Setup.Mode);
        Assert.Equal(ArmourVerbIds.Supple, plan.Gear?.Id);

        // The control: a longsword meets the raised AC, so Supple is suppressed.
        var sword = Raised(WeaponFixtures.InFight(WithShield(Calm(armour: Leather)), H, F));
        var swordPlan = Plan(sword, AttackRole.Opportunity);
        Assert.Equal(RollMode.Normal, swordPlan.Setup.Mode);
        Assert.Null(swordPlan.Gear);
    }

    // Review Focus 5: Exploit reads the post-gear mode.
    [Fact]
    public void Exploit_comes_back_under_Raise()
    {
        var s = Give(WeaponFixtures.InFight(WithShield(Calm(weapon: Dagger, armour: Leather, dex: 3)), H, F), H, Adv);

        // Supple cancels H's advantage, and with it the Exploit dice.
        var supple = Plan(s, AttackRole.Opportunity);
        Assert.Equal(RollMode.Normal, supple.Setup.Mode);
        Assert.Equal(ArmourVerbIds.Supple, supple.Gear?.Id);
        Assert.Equal(0, supple.ExploitDice);

        // F raised: the charged exclusion suppresses Supple, so the advantage and Exploit come back.
        var raised = Plan(Raised(s), AttackRole.Opportunity);
        Assert.Equal(RollMode.Advantage, raised.Setup.Mode);
        Assert.Null(raised.Gear);
        Assert.Equal(R.Weapons.ExploitDiceAt(s.FindUnit(H)!.Stats.Level), raised.ExploitDice);
        Assert.True(raised.ExploitDice > 0);
    }

    // Review Focus 5, lead's call 4: ChoiceValue sees Plan's gear.
    [Fact]
    public void ChoiceValue_reads_the_gear_Plan_reads()
    {
        long Value(GameState s) =>
            WeaponAttack.ChoiceValue(R, s, H, R.Ability(WeaponFixtures.Attack), AttackMode.Melee, F, Ability.Dexterity);

        // F in the Ironwood Vest in slot 1: H's advantage is cancelled by Forewarned.
        var vest = Give(WeaponFixtures.InFight(Calm(weapon: Rapier, armour: ForewarnedTests.IronwoodVest, dex: 3), H, F), H, Adv);
        // Re-pinned in M1-17g-2 Task 2 (lead's call 7): ChoiceValue now reads the crit guard; F's Adamant is spent so the twin still isolates Forewarned.
        vest = ItemPools.Spend(vest, F, Inventory.At(vest, new ArmourSlot(F))!.Id, PropertyRules.AdamantId).Next;
        // The twin: plain hide, H with no advantage: both Normal, no Exploit, the same AC.
        var hide = WeaponFixtures.InFight(Calm(weapon: Rapier, armour: Hide, dex: 3), H, F);
        Assert.Equal(Armour.AC(R, vest, F, AcAttack.Plain), Armour.AC(R, hide, F, AcAttack.Plain));
        Assert.Equal(RollMode.Normal, Plan(vest, AttackRole.Primary).Setup.Mode);
        Assert.Equal(RollMode.Normal, Plan(hide, AttackRole.Primary).Setup.Mode);

        Assert.Equal(Value(hide), Value(vest));

        // The control: the plain-hide twin with advantage (and its Exploit) is worth strictly more.
        Assert.True(Value(Give(hide, H, Adv)) > Value(hide));
    }

    // pin: passes once it compiles; positive control: A_Cleave_second_against_a_pending_Forewarned_unit_has_disadvantage
    // (the same Forewarned wearer gets gear on its own roll). Lead's call 12: a Skewer second unit shares the primary's
    // roll, so it gets no gear.
    [Fact]
    public void A_Skewer_second_unit_gets_no_gear()
    {
        // H (0,1) with a spear; F (1,1) plain; U (2,1) in the Ironwood Vest in slot 2, on Skewer's line behind F.
        GameState Make(ulong seed)
        {
            var s = GameState.Create(
                GridMap.Parse("......", "......", "......"),
                [WeaponFixtures.Hero(1, 0, 1, str: 2, dex: 3), WeaponFixtures.ToughFoe(2, 1, 1), WeaponFixtures.ToughFoe(3, 2, 1)],
                seed);
            s = WeaponFixtures.Arm(R, s, H, Spear);
            s = ItemFixtures.Seed(R, s, (ForewarnedTests.IronwoodVest, new ArmourSlot(U), 1)).State;
            return WeaponFixtures.InFight(s, H, F, U);
        }

        StepResult Strike(GameState s) => WeaponFixtures.Use(R, s, H, F);
        bool SkewerOnU(StepResult r) =>
            r.Ok && r.Events.OfType<VerbFired>().Any(v => v.Verb == TurnKeys.Skewer && v.Result == VerbResult.Applied && v.Targets.Contains(U));

        ulong seed = 0;
        for (ulong x = 1; x < 2000 && seed == 0; x++)
        {
            if (SkewerOnU(Strike(Make(x))))
            {
                seed = x;
            }
        }

        Assert.NotEqual(0UL, seed);
        var state = Make(seed);
        Assert.True(Turns.FirstTurnPending(state, U));
        var r = Strike(state);
        var declared = Assert.Single(r.Events.OfType<AttackDeclared>());
        Assert.Equal(F, declared.Target);
        Assert.Equal(RollMode.Normal, declared.RollMode);
        Assert.Contains(r.Events.OfType<VerbFired>(), v => v.Verb == TurnKeys.Skewer && v.Result == VerbResult.Applied && v.Targets.Contains(U));
    }

    [Fact]
    public void A_Cleave_second_against_a_pending_Forewarned_unit_has_disadvantage()
    {
        // U in the Ironwood Vest in slot 2.
        var s = WeaponFixtures.InFight(Calm(uArmour: ForewarnedTests.IronwoodVest), H, F, U);
        var plan = Plan(s, AttackRole.Cleave, U);
        Assert.Equal(RollMode.Disadvantage, plan.Setup.Mode);
        Assert.Equal(PropertyRules.ForewarnedId, plan.Gear?.Id);
    }

    // Lead's call 12: Supple is an opportunity attack's, never a Cleave second's.
    [Fact]
    public void A_Cleave_second_never_has_Supple()
    {
        var s = WeaponFixtures.InFight(Calm(uArmour: Leather), H, F, U);
        Assert.True(Armour.VerbOn(R, s, U, ArmourVerbIds.Supple));
        var plan = Plan(s, AttackRole.Cleave, U);
        Assert.Equal(RollMode.Normal, plan.Setup.Mode);
        Assert.Null(plan.Gear);
    }

    // Missed reader 1: ViaAim reads the post-gear mode.
    [Fact]
    public void ViaAim_reads_the_post_gear_mode()
    {
        // H (Dex 3) at (0,1) with a longbow, unmoved (so aiming), with Adv; F at (3,1) in `armour`, in slot 1.
        GameState Make(ulong seed, string armour)
        {
            var s = GameState.Create(
                GridMap.Parse("..........", "..........", ".........."),
                [WeaponFixtures.Hero(1, 0, 1, dex: 3), WeaponFixtures.ToughFoe(2, 3, 1)],
                seed);
            s = WeaponFixtures.Arm(R, s, H, Longbow);
            s = ItemFixtures.Seed(R, s, (armour, new ArmourSlot(F), 1)).State;
            return WeaponFixtures.Give(WeaponFixtures.InFight(s, H, F), H, Adv);
        }

        StepResult Shoot(GameState s) => WeaponFixtures.Use(R, s, H, F);

        (ulong Seed, StepResult Step) FirstHit(string armour)
        {
            for (ulong x = 1; x < 2000; x++)
            {
                var r = Shoot(Make(x, armour));
                if (r.Ok && r.Events.OfType<ExploitApplied>().Any())
                {
                    return (x, r);
                }
            }

            return (0, default!);
        }

        var (seed, vest) = FirstHit(ForewarnedTests.IronwoodVest);
        Assert.NotEqual(0UL, seed);
        Assert.True(Assert.Single(vest.Events.OfType<AttackDeclared>()).Aim);
        Assert.Equal(RollMode.Normal, Assert.Single(vest.Events.OfType<AttackDeclared>()).RollMode);
        Assert.True(Assert.Single(vest.Events.OfType<ExploitApplied>()).ViaAim);

        // The control: plain hide leaves H's advantage, so Exploit would have applied without Aim.
        var (hideSeed, hide) = FirstHit(Hide);
        Assert.NotEqual(0UL, hideSeed);
        Assert.Equal(RollMode.Advantage, Assert.Single(hide.Events.OfType<AttackDeclared>()).RollMode);
        Assert.False(Assert.Single(hide.Events.OfType<ExploitApplied>()).ViaAim);
    }
}
