using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-17b Task 5 (W 7.1 :672, W 7.2 rule 3; AR 6.1; lead's call 11; Review Focus 4 and 6): Pry in the contest. A flail
/// attack meets <see cref="Armour.AC"/> with Pry, the visible AC less the defender's shield part, computed once from the
/// plan's verb (<see cref="AttackPlan.Ac"/>, <see cref="AttackPlan.Pried"/>). The fixture: H (1) is a party hero at L1,
/// Strength 2, at (0,0), with <c>item.weapon.flail</c> (or the longsword, the control) in set A's main hand; F (2) is a
/// tough enemy at L1, Dex 0, at (1,0), seeded through <see cref="ItemFixtures.Seed"/> with chain mail and the shield in
/// set A's off hand, so <c>VisibleAC(F) == 18</c> and <c>ShieldPart(F) == 2</c>. In a fight on H's turn.
/// </summary>
public class PryTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);

    private const string Flail = "item.weapon.flail";
    private const string Longsword = "item.weapon.longsword";
    private const string ChainMail = ItemFixtures.ChainMail;
    private const string Shield = ItemFixtures.Shield;

    // Fortified's stand-in: a condition-kind +2 on armourClass, which Pry keeps.
    private const string FortifiedId = "test.pry.fortified";
    private static readonly string Fortified = ContestKit.Def(FortifiedId, "condition", ContestKit.Add(Armour.NumberId, 2));

    private static readonly AbilityDefinition StrikeAbility =
        AbilityFixtures.Definitions.Single(a => a.Id == AbilityFixtures.Strike);

    private static readonly RulesContext R = RulesWith(
        [StrikeAbility, AbilityFixtures.Opportunity()], ItemFixtures.Repository([.. EffectRecords(Fortified)]));

    private static readonly GridMap Open = GridMap.Parse(
        "......",
        "......",
        "......");

    // F: a tough enemy at L1 at (1,0), Dex `dex`, holding act.attack.
    private static Unit Target(int dex = 0) =>
        ToughFoe(2, 1, 0) with
        {
            Stats = Fixtures.EnemyStats with { TableHp = 60, Abilities = Fixtures.Stats.Abilities.With(Ability.Dexterity, dex) },
            Abilities = [Attack],
        };

    // F's gear: chain mail, and the shield in `shieldSet`'s off hand (none when null).
    private static GameState Gear(RulesContext rules, GameState s, UnitId unit, WeaponSetId? shieldSet = WeaponSetId.A)
    {
        var items = new List<(string, ItemLocation, int)> { (ChainMail, new ArmourSlot(unit), 1) };
        if (shieldSet is { } set)
        {
            items.Add((Shield, new WeaponSetSlot(unit, set, Hand.Off), 1));
        }

        return ItemFixtures.Seed(rules, s, [.. items]).State;
    }

    // H with `weapon` against F (Dex `dex`, its shield in `shieldSet`), in a fight on H's turn.
    private static GameState Scene(
        RulesContext rules, string weapon = Flail, WeaponSetId? shieldSet = WeaponSetId.A, int dex = 0, ulong seed = 7, bool calm = false)
    {
        var s = GameState.Create(Open, [Hero(1, 0, 0, str: 2), Target(dex)], seed);
        s = Arm(rules, s, H, weapon);
        s = Gear(rules, s, F, shieldSet);
        return calm ? s : InFight(s, H, F);
    }

    private static AttackPlan PlanOf(RulesContext rules, GameState s, AttackRole? role = null) =>
        WeaponAttack.Plan(rules, s, H, rules.Ability(Attack), AttackMode.Melee, F, role: role);

    private static long Visible(RulesContext rules, GameState s, UnitId unit) => Armour.VisibleAC(rules, s, unit);

    // --- Armour.AC ---

    [Fact]
    public void Armour_AC_drops_the_shield_part_only_with_Pry()
    {
        var s = Scene(R);
        Assert.Equal(18, Armour.AC(R, s, F, AcAttack.Plain));
        Assert.Equal(16, Armour.AC(R, s, F, new AcAttack(true)));

        // No shield part: Pry changes nothing.
        var bare = Scene(R, shieldSet: null);
        Assert.Equal(Visible(R, bare, F), Armour.AC(R, bare, F, new AcAttack(true)));
        Assert.Equal(16, Armour.AC(R, bare, F, new AcAttack(true)));
    }

    // --- The plan ---

    [Fact]
    public void A_flail_meets_visible_AC_minus_the_shield_part()
    {
        var s = Scene(R);
        Assert.Equal(18, Visible(R, s, F));
        Assert.Equal(2, Armour.ShieldPart(R, s, F));

        var plan = PlanOf(R, s);
        Assert.Equal(VerbIds.Pry, plan.Verb?.Id);
        Assert.True(plan.Ac.Pry);
        Assert.Equal(2, plan.Pried);
        Assert.Equal(16, plan.Setup.Target);

        var r = Use(R, s, H, F);
        Assert.True(r.Ok, r.Error.ToString());
        Assert.Equal(16, Rolled(r).Target);

        // The control: the longsword is not Pry.
        var sword = Scene(R, Longsword);
        var swordPlan = PlanOf(R, sword);
        Assert.False(swordPlan.Ac.Pry);
        Assert.Equal(0, swordPlan.Pried);
        Assert.Equal(18, swordPlan.Setup.Target);
        Assert.Equal(18, Rolled(Use(R, sword, H, F)).Target);
    }

    public static TheoryData<string> NoShieldPartRows => ["no shield", "the shield in set B", "an untrained shield"];

    // Review Focus 4: Pry against a target with no shield part changes nothing.
    [Theory]
    [MemberData(nameof(NoShieldPartRows))]
    public void A_flail_against_no_shield_part_is_not_pried(string row)
    {
        var (rules, s) = row switch
        {
            "no shield" => (R, Scene(R, shieldSet: null)),
            "the shield in set B" => (R, Scene(R, shieldSet: WeaponSetId.B)),
            "an untrained shield" => (
                R.WithArmourTraining([new UnitArmourTraining(F, ArmourTraining.Heavy, false)]),
                Scene(R.WithArmourTraining([new UnitArmourTraining(F, ArmourTraining.Heavy, false)]))),
            _ => throw new ArgumentException($"No row {row}.", nameof(row)),
        };

        var plan = PlanOf(rules, s);
        Assert.True(plan.Ac.Pry);
        Assert.Equal(0, plan.Pried);
        Assert.Equal(16, Visible(rules, s, F));
        Assert.Equal(Visible(rules, s, F), plan.Setup.Target);
    }

    [Fact]
    public void Pry_drops_only_the_shield_part()
    {
        var s = Give(Scene(R, dex: 1), F, FortifiedId);

        // Heavy 16 (Dex ignored) + the shield's 2 + Fortified's stand-in 2.
        Assert.Equal(20, Visible(R, s, F));
        var plan = PlanOf(R, s);
        Assert.Equal(2, plan.Pried);
        Assert.Equal(2, Visible(R, s, F) - plan.Setup.Target);
    }

    // W 7.2 rule 3: Pry applies on reactions.
    [Fact]
    public void A_flail_opportunity_attack_is_pried()
    {
        // F's turn: it steps east out of H's flail zone, drawing H's OA.
        var s = InFight(Reacting(Scene(R, calm: true), H), F, H);
        var r = Step(R, s, F, Direction.E);
        Assert.Equal(AttackRole.Opportunity, Opportunity(r, H).Role);
        Assert.Equal(16, Rolled(r).Target);
        Assert.Equal(16, PlanOf(R, s, AttackRole.Opportunity).Setup.Target);
    }

    // pin: passes at HEAD (behaviourally: no verb, so the visible AC); positive control:
    // A_flail_meets_visible_AC_minus_the_shield_part.
    [Fact]
    public void An_untrained_flail_wielder_is_not_pried()
    {
        var rules = R.WithUntrainedUnits([H]);
        var s = Scene(rules);
        var plan = PlanOf(rules, s);
        Assert.Null(plan.Verb);
        Assert.False(plan.Ac.Pry);
        Assert.Equal(0, plan.Pried);
        Assert.Equal(18, plan.Setup.Target);
    }

    // pin: passes at HEAD (behaviourally: the visible AC); positive control: A_flail_meets_visible_AC_minus_the_shield_part.
    [Fact]
    public void A_non_weapon_attack_and_the_Cleave_plan_are_not_pried()
    {
        var s = Scene(R);

        // An AttackResolve ability (Resolution.Prepare) meets the visible AC.
        var setup = Resolution.Prepare(R, s, H, R.Ability(AbilityFixtures.Strike), F, 0);
        Assert.Equal(18, setup!.Value.Target);

        // The Cleave plan has no verb, so no Pry.
        var cleave = PlanOf(R, s, AttackRole.Cleave);
        Assert.False(cleave.Ac.Pry);
        Assert.Equal(0, cleave.Pried);
        Assert.Equal(18, cleave.Setup.Target);
    }

    // --- The enemy's flail against a Parrying hero ---

    // H: a party hero with chain mail, a longsword and the shield in set A, Parry `mode`; F: an enemy with the flail and
    // act.attack. In a fight on F's turn.
    private static GameState ParryScene(ReactionMode mode, ulong seed = 7)
    {
        var hero = Hero(1, 0, 0) with { Reactions = [new ReactionSetting(VerbIds.Parry, mode)] };
        var s = GameState.Create(Open, [hero, Target()], seed);
        s = Arm(R, s, H, Longsword);
        s = Gear(R, s, H);
        s = Arm(R, s, F, Flail);
        return InFight(s, F, H);
    }

    [Fact]
    public void Parry_folds_on_the_pried_target()
    {
        var s = ParryScene(ReactionMode.Always);
        Assert.Equal(18, Visible(R, s, H));
        var preview = AbilityUse.Preview(R, s, F, Attack, new UnitsTarget([H]), AttackMode.Melee);
        Assert.Equal(CommandError.None, preview.Error);
        var target = Assert.Single(preview.Targets);
        Assert.Equal(Visible(R, s, H) - 2 + WeaponAttack.ParryBonus, target.Setup!.Value.Target);
    }

    [Fact]
    public void An_ask_me_Parry_suspends_on_the_pried_target()
    {
        var s = ParryScene(ReactionMode.AskMe);
        var r = Engine.Apply(s, new UseAbilityCommand(F, Attack, new UnitsTarget([H]), AttackMode.Melee), R);
        Assert.True(r.Ok, r.Error.ToString());
        Assert.Equal(VerbIds.Parry, r.State.Resolution!.Candidate);
        Assert.Equal((DecisionKind.Reaction, H), (r.State.Pending!.Kind, r.State.Pending.Unit));
        Assert.Equal(Visible(R, s, H) - 2, r.State.Resolution.Setup.Target);
    }

    // --- Review Focus 6: one Pry source ---

    [Fact]
    public void ChoiceValue_reads_the_pried_AC()
    {
        // F: chain mail and the shield in set A (VisibleAC 18, pried 16). F2: chain mail, no shield (16). F3: chain mail,
        // the shield in set B and Fortified's stand-in (18, no shield part, so 18 pried too). Same Dex, place and fight.
        var f = Scene(R);
        var f2 = Scene(R, shieldSet: null);
        var f3 = Give(Scene(R, shieldSet: WeaponSetId.B), F, FortifiedId);
        Assert.Equal((18L, 16L, 18L), (Visible(R, f, F), Visible(R, f2, F), Visible(R, f3, F)));

        long Value(GameState s) =>
            WeaponAttack.ChoiceValue(R, s, H, R.Ability(Attack), AttackMode.Melee, F, Ability.Strength);

        Assert.Equal(Value(f2), Value(f));
        Assert.Equal(PlanOf(R, f2).Setup, PlanOf(R, f).Setup);
        Assert.True(Value(f3) < Value(f), $"{Value(f3)} < {Value(f)}");
    }
}
