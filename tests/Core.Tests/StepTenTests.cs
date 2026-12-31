using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-16e-3 Task 5 (lead's call 13; Critic S10): <see cref="WeaponAttack.StepTenOf"/> returns the step-10 parts with
/// Push's part index and the charge's part indices, and <see cref="WeaponAttack.PushContributes"/> reads the index, not
/// "the last part". No attack is resolved: the plans are read from a scene.
/// </summary>
public class StepTenTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);
    private const string Warhammer = "item.weapon.warhammer";

    private static readonly RulesContext R = RulesWith([PushTwo], ItemFixtures.Repository([.. EffectRecords()]));

    private static readonly GridMap Open = GridMap.Parse(
        "..........",
        "..........",
        "..........");

    private static GameState Scene(Unit? foe = null)
    {
        var s = GameState.Create(Open, [Hero(1, 0, 0, str: 2), foe ?? ToughFoe(2, 1, 0)], 7UL);
        s = Arm(R, s, H, Warhammer);
        s = Give(s, F, AbilityFixtures.Exposed);
        return InFight(s, H, F);
    }

    private static AttackPlan PlanOf(GameState s, AbilityDefinition ability, bool declineVerb = false) =>
        WeaponAttack.Plan(R, s, H, ability, AttackMode.Melee, F, declineVerb: declineVerb);

    private static AbilityDefinition Charge(params ForcedPart[] parts) => PushTwo with { ForcedMovement = [.. parts] };

    private static readonly ForcedPart PushTwoNv = new(ForcedKind.Push, 2, false);
    private static readonly ForcedPart PushOneV = new(ForcedKind.Push, 1, true);

    [Fact]
    public void The_push_part_index_is_returned_not_assumed_last()
    {
        var s = Scene();
        var attack = R.Ability(Attack);

        var plain = WeaponAttack.StepTenOf(R, s, H, F, attack, PlanOf(s, attack));
        Assert.Equal(new[] { PushOneV }, plain.Parts.ToArray());
        Assert.Equal(0, plain.PushPart);
        Assert.Empty(plain.ChargeParts);

        var record = R.Ability(PushTwoId);
        var withRecord = WeaponAttack.StepTenOf(R, s, H, F, record, PlanOf(s, record));
        Assert.Equal(new[] { PushTwoNv, PushOneV }, withRecord.Parts.ToArray());
        Assert.Equal(1, withRecord.PushPart);

        var declined = WeaponAttack.StepTenOf(R, s, H, F, record, PlanOf(s, record, declineVerb: true));
        Assert.Equal(new[] { PushTwoNv }, declined.Parts.ToArray());
        Assert.Null(declined.PushPart);

        var huge = Scene(ToughFoe(2, 1, 0) with { Size = UnitSize.Huge });
        var tooLarge = WeaponAttack.StepTenOf(R, huge, H, F, attack, PlanOf(huge, attack));
        Assert.Null(tooLarge.PushPart);
        Assert.Equal(WeaponAttack.StepTenParts(R, huge, H, F, attack, PlanOf(huge, attack)), tooLarge.Parts);
    }

    [Fact]
    public void A_charge_part_comes_before_the_push_part()
    {
        var s = Scene();
        var attack = R.Ability(Attack);
        var plan = PlanOf(s, attack);

        var nonVerb = WeaponAttack.StepTenOf(R, s, H, F, attack, plan, Charge(PushTwoNv));
        Assert.Equal(new[] { PushTwoNv, PushOneV }, nonVerb.Parts.ToArray());
        Assert.Equal(1, nonVerb.PushPart);
        Assert.Equal(new[] { 0 }, nonVerb.ChargeParts.ToArray());

        var record = R.Ability(PushTwoId);
        var recordPlan = PlanOf(s, record);
        var verbCharge = WeaponAttack.StepTenOf(R, s, H, F, record, recordPlan, Charge(PushOneV));
        Assert.Equal(new[] { PushTwoNv, PushOneV, PushOneV }, verbCharge.Parts.ToArray());
        Assert.Equal(2, verbCharge.PushPart);
        Assert.Equal(new[] { 1 }, verbCharge.ChargeParts.ToArray());

        var declinedPlan = PlanOf(s, record, declineVerb: true);
        var declined = WeaponAttack.StepTenOf(R, s, H, F, record, declinedPlan, Charge(PushOneV));
        Assert.Null(declined.PushPart);
        Assert.Equal(new[] { 1 }, declined.ChargeParts.ToArray());

        // Whatever the plan, a missing Push part never contributes (the old "last part" test would take the charge's).
        var forced = Resolution.ForcedPlanOf(R, s, H, declined.Parts, F);
        Assert.NotNull(forced);
        Assert.False(WeaponAttack.PushContributes(declined, forced));
        Assert.False(WeaponAttack.PushContributes(declined, null));
    }

    /// <summary>
    /// M1-21d: the square a free Shove adds comes after the last part that is no verb's and before every verb part, with a charge's
    /// parts and without, and the two indices still name Push's part and the charge's own.
    /// </summary>
    [Fact]
    public void The_extra_square_comes_before_the_verb_parts()
    {
        var one = new ForcedPart(ForcedKind.Push, 1, false);
        var (s, attack, record) = (Scene(), R.Ability(Attack), R.Ability(PushTwoId));

        // No charge's part, as with Empower: the attack's own parts, then the weapon's Push.
        var bare = WeaponAttack.StepTenOf(R, s, H, F, attack, PlanOf(s, attack), farther: true);
        Assert.Equal(new[] { one, PushOneV }, bare.Parts.ToArray());
        Assert.Equal(1, bare.PushPart);
        Assert.Empty(bare.ChargeParts);
        var own = WeaponAttack.StepTenOf(R, s, H, F, record, PlanOf(s, record), farther: true);
        Assert.Equal(new[] { PushTwoNv, one, PushOneV }, own.Parts.ToArray());
        Assert.Equal(2, own.PushPart);

        // A charge with a part of either kind, on a record with one of either kind.
        var mixed = record with { ForcedMovement = [PushOneV, PushTwoNv] };
        var both = WeaponAttack.StepTenOf(R, s, H, F, mixed, PlanOf(s, record), Charge(PushOneV, PushTwoNv), farther: true);
        Assert.Equal(new[] { PushTwoNv, PushTwoNv, one, PushOneV, PushOneV, PushOneV }, both.Parts.ToArray());
        Assert.Equal(5, both.PushPart);
        Assert.Equal(new[] { 1, 4 }, both.ChargeParts.ToArray());
    }

    /// <summary>
    /// The sums of VG 6.4 rule 6 with the extra square: the weapon's Push alone goes 2 and now collides; two squares of a charge leave
    /// the Push none, so it does not fire.
    /// </summary>
    [Fact]
    public void The_extra_square_collides_and_is_not_the_part_cut()
    {
        var (s, attack) = (Scene(), R.Ability(Attack));
        var plan = PlanOf(s, attack);
        ForcedPlan Forced(WeaponAttack.StepTen ten, GameState at) => Resolution.ForcedPlanOf(R, at, H, ten.Parts, F)!;

        var bare = WeaponAttack.StepTenOf(R, s, H, F, attack, plan, farther: true);
        Assert.Equal(2, Forced(bare, s).Path.Length);
        Assert.True(WeaponAttack.PushContributes(bare, Forced(bare, s)));
        var walled = s with { Map = GridMap.Parse("..#.......", "..........", "..........") };
        Assert.True(Forced(bare, walled).Collides);
        Assert.False(Forced(WeaponAttack.StepTenOf(R, walled, H, F, attack, plan), walled).Collides);

        var full = WeaponAttack.StepTenOf(R, s, H, F, attack, plan, Charge(PushTwoNv), farther: true);
        Assert.Equal(3, Forced(full, s).Path.Length);
        Assert.False(WeaponAttack.PushContributes(full, Forced(full, s)));
        Assert.True(ForcedMovement.Contributes(Forced(full, s), full.Parts, 1));
    }

    /// <summary>
    /// M1-21c: a chosen move is made of the Technique's part alone, with its mark, and takes the weapon's push off the hit. A pull goes
    /// as far as the push would, a shift 1. The record's part and a charge's unmarked one stay what they are, and a target too
    /// large for the push is too large for either.
    /// </summary>
    [Theory]
    [InlineData(ForcedKind.Pull, 2)]
    [InlineData(ForcedKind.Shift, 1)]
    public void A_chosen_move_replaces_the_marked_part_and_the_weapons_push(ForcedKind kind, int squares)
    {
        var marked = new ForcedPart(ForcedKind.Push, 2, false, TechniquePush: true);
        var (s, record) = (Scene(), R.Ability(PushTwoId));
        var plan = PlanOf(s, record);

        var pushed = WeaponAttack.StepTenOf(R, s, H, F, record, plan, Charge(marked, PushTwoNv));
        Assert.Equal(new[] { PushTwoNv, marked, PushTwoNv, PushOneV }, pushed.Parts.ToArray());

        var moved = WeaponAttack.StepTenOf(R, s, H, F, record, plan, Charge(marked, PushTwoNv), new TechniqueMove(kind, new GridPos(0, 1)));
        Assert.Equal(new[] { PushTwoNv, new ForcedPart(kind, squares, false, TechniquePush: true), PushTwoNv }, moved.Parts.ToArray());
        Assert.Null(moved.PushPart);
        Assert.Equal(new[] { 1, 2 }, moved.ChargeParts.ToArray());

        var huge = Scene(ToughFoe(2, 1, 0) with { Size = UnitSize.Huge });
        Assert.Equal(
            new[] { PushTwoNv, PushTwoNv },
            WeaponAttack.StepTenOf(R, huge, H, F, record, PlanOf(huge, record), Charge(marked, PushTwoNv), new TechniqueMove(kind)).Parts.ToArray());
    }
}
