using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>M1-17d-2 (AR 10.2, AR 10.5, AR 14.5): the shield bash.</summary>
public class ShieldBashTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);

    private const string Wicket = "item.shield.wicket_shield";
    private const string Hailstruck = "item.shield.hailstruck_shield";
    private const string Longsword = "item.weapon.longsword";

    private const string ActionId = "test.weapon_action";

    // An action-cost weapon attack (the WeaponResolutionTests fixture): it cannot replace one attack of the Attack action.
    private static readonly AbilityDefinition Action =
        WeaponFixtures.Rules().Ability(Attack) with { Id = ActionId, Cost = new AbilityCost(CostKind.Action) };

    // NaturalBite so a monster row's profile names a weaponAttack ability of R; RulesContext.WithMonsterProfiles throws
    // otherwise (RulesContext.cs:373-378). Action for A_bash_needs_an_attack_cost_ability.
    private static readonly RulesContext R = RulesWith([AbilityFixtures.Opportunity(), NaturalBite, Action]);

    private static readonly GridMap Open = GridMap.Parse(
        ".......",
        ".......",
        ".......");

    // H (1) at (0,0) (Strength 2 unless `hero` is given), armed as given, in a fight with the exposed foe F (2) at (1,0):
    // H holds the turn.
    private static GameState Scene(
        RulesContext rules, string? main, string? off, WeaponSetId set = WeaponSetId.A, Unit? hero = null, ulong seed = 1)
    {
        var s = GameState.Create(Open, [hero ?? Hero(1, 0, 0, str: 2), ToughFoe(2, 1, 0)], seed);
        s = Arm(rules, s, H, main, off, set);
        s = Give(s, new UnitId(2), AbilityFixtures.Exposed);
        return InFight(s, H, new UnitId(2));
    }

    [Theory]
    [InlineData("item.weapon.skullsplitter", DamageType.Slashing, DamageType.Bludgeoning)]
    [InlineData(ItemFixtures.Shield, DamageType.Bludgeoning, DamageType.Bludgeoning)]
    [InlineData(Hailstruck, DamageType.Bludgeoning, DamageType.Piercing)]
    [InlineData(Wicket, DamageType.Bludgeoning, DamageType.Bludgeoning)]
    public void TypeOf_reads_the_whole_type_change(string item, DamageType baseType, DamageType expected) =>
        Assert.Equal(expected, Properties.TypeOf(R, R.FindItem(item)!, baseType));

    [Theory]
    [InlineData(null, ItemFixtures.Shield, WeaponSetId.A, ItemFixtures.Shield)]
    [InlineData(Longsword, ItemFixtures.Shield, WeaponSetId.A, ItemFixtures.Shield)]
    [InlineData(null, Wicket, WeaponSetId.A, Wicket)]
    [InlineData(null, null, WeaponSetId.A, null)]
    [InlineData(Longsword, "item.weapon.dagger", WeaponSetId.A, null)]
    [InlineData(null, ItemFixtures.Shield, WeaponSetId.B, null)]
    public void BashShield_is_the_active_off_hand_shield(string? main, string? off, WeaponSetId set, string? expected)
    {
        var s = Scene(R, main, off, set);
        Assert.Equal(expected, Armour.BashShield(R, s, H)?.Id);
    }

    [Fact]
    public void BashShield_is_null_for_a_seam_unit()
    {
        var s = Scene(R, null, ItemFixtures.Shield);
        var shield = R.FindItem(ItemFixtures.Shield)!;

        // Positive control: the same state under R bashes with the inventory shield.
        Assert.Equal(shield.Id, Armour.BashShield(R, s, H)?.Id);

        var seam = R.WithMonsterArmour([new MonsterArmour(H, null, null, shield)]);
        Assert.Null(Armour.BashShield(seam, s, H));

        // A seam-only unit (no inventory shield): ActiveShieldOf returns the seam shield, which is why BashShield excludes it.
        var bare = Scene(R, null, null);
        Assert.Null(Armour.BashShield(seam, bare, H));
        Assert.Equal(shield.Id, Armour.ActiveShieldOf(seam, bare, bare.Units.Single(u => u.Id == H))?.Id);
    }

    // --- Task 2: the bash on the unit's own turn ---

    private static (CommandError Error, AttackSource? Source) SourceOf(RulesContext rules, GameState s, AttackMode mode, int distance) =>
        WeaponAttack.Source(rules, s, H, rules.Ability(Attack), mode, distance);

    private static CommandError Check(RulesContext rules, GameState s, string ability, AttackMode mode) =>
        AbilityUse.CheckTarget(rules, s, H, ability, new UnitsTarget([F]), mode);

    private static AttackPlan PlanOf(RulesContext rules, GameState s) =>
        WeaponAttack.Plan(rules, s, H, rules.Ability(Attack), AttackMode.Bash, F);

    [Fact]
    public void A_bash_sources_the_off_hand_shield()
    {
        var s = Scene(R, null, ItemFixtures.Shield);

        var (error, source) = SourceOf(R, s, AttackMode.Bash, 1);

        Assert.Equal(CommandError.None, error);
        Assert.Equal(
            (AttackKind.Bash, AttackMode.Bash, ItemFixtures.Shield, Hand.Off, new WeaponDice(1, 4), DamageType.Bludgeoning, 1, 1, false, false),
            (source!.Kind, source.Input, source.Item!.Id, source.Hand, source.Die, source.Type, source.MinRange, source.MaxRange,
                source.Haft, source.Natural));
        Assert.Equal(Inventory.At(s, new WeaponSetSlot(H, WeaponSetId.A, Hand.Off))!.Id, source.Instance);

        var (far, farSource) = SourceOf(R, s, AttackMode.Bash, 2);
        Assert.Equal(CommandError.OutOfRange, far);
        Assert.Equal(source, farSource);
    }

    [Fact]
    public void A_bash_rolls_Strength_plus_proficiency_and_deals_1d4_plus_Strength()
    {
        var s = Scene(R, null, ItemFixtures.Shield);

        var plan = PlanOf(R, s);
        Assert.Equal(Ability.Strength, plan.Spec.Ability);
        Assert.True(plan.Spec.Trained);
        Assert.False(plan.Strained);
        Assert.Equal(0, plan.ExploitDice);
        Assert.Equal(new DamagePart(DamageType.Bludgeoning, 1, 4, 2), plan.Parts[0]);
        Assert.Equal(VerbIds.Push, plan.Verb?.Id);

        var r = Engine.Apply(s, Command(H, F, AttackMode.Bash), R);
        Assert.True(r.Ok, r.Error.ToString());
        var declared = Assert.Single(r.Events.OfType<AttackDeclared>());
        Assert.Equal(
            (H, F, AttackKind.Bash, Ability.Strength, (string?)ItemFixtures.Shield, AttackRole.Primary),
            (declared.Source, declared.Target, declared.AttackMode, declared.Ability, declared.Weapon, declared.Role));
    }

    [Fact]
    public void A_keen_Dexterity_hero_takes_no_Exploit_on_a_bash()
    {
        GameState Make(ulong seed) =>
            Give(Scene(R, null, ItemFixtures.Shield, hero: Hero(1, 0, 0, str: 0, dex: 3), seed: seed), H, KeenId);
        var s = Make(SeedWhere(Make, x => Use(R, x, H, F, AttackMode.Bash), PlainHit));

        var r = Use(R, s, H, F, AttackMode.Bash);
        Assert.True(PlainHit(r));
        Assert.DoesNotContain(r.Events, e => e is ExploitApplied);
        var plan = PlanOf(R, s);
        Assert.Equal(0, plan.ExploitDice);
        Assert.Equal(Ability.Strength, plan.Spec.Ability);
    }

    [Fact]
    public void A_bash_pays_one_attack_as_a_primary_attack()
    {
        var s = Scene(R, "item.weapon.dagger", ItemFixtures.Shield);

        var r = Use(R, s, H, F, AttackMode.Bash);

        Assert.True(r.Ok, r.Error.ToString());
        var budget = r.State.FindUnit(H)!.Budget;
        Assert.Equal((1, 0, 1), (budget.AttacksDeclared, budget.LightAttackAction, budget.ActionsUsed));
        Assert.Equal(AttackRole.Primary, WeaponAttack.RoleOf(R.Ability(Attack)));
        Assert.Equal(AttackRole.Primary, Assert.Single(r.Events.OfType<AttackDeclared>()).Role);
        Assert.DoesNotContain(new TurnKeyUse(TurnKeys.OffHand, s.TurnId), r.State.FindUnit(H)!.LastUsed);
    }

    // Review Focus 1 (lead's call 3): a monster or a seam unit never bashes, and never throws.
    [Theory]
    [InlineData("monster", CommandError.InvalidOption)]
    [InlineData("seam", CommandError.InvalidOption)]
    [InlineData("control", CommandError.None)]
    public void A_monster_or_seam_unit_is_refused_the_bash(string row, CommandError expected)
    {
        var rules = row switch
        {
            "monster" => R.WithMonsterProfiles(
                [new MonsterAttackProfile(H, NaturalBite.Id, 0, null, false, new NaturalAttack(DamageType.Piercing, 2))]),
            "seam" => R.WithMonsterArmour([new MonsterArmour(H, null, null, R.FindItem(ItemFixtures.Shield))]),
            _ => R,
        };
        var s = Scene(rules, null, ItemFixtures.Shield);

        Assert.Equal(expected, Check(rules, s, Attack, AttackMode.Bash));
        Assert.Equal(expected, SourceOf(rules, s, AttackMode.Bash, 1).Error);
    }

    // Lead's call 4. The (null, null, A) and (null, Shield, B) rows pass at HEAD (NoWeapon at Weapons.Held); control: the
    // (Longsword, null, A) row, which threw at Source's switch before Bashed existed.
    [Theory]
    [InlineData(null, null, WeaponSetId.A)]
    [InlineData(Longsword, null, WeaponSetId.A)]
    [InlineData(null, ItemFixtures.Shield, WeaponSetId.B)]
    public void No_bashing_shield_is_NoWeapon(string? main, string? off, WeaponSetId set)
    {
        var s = Scene(R, main, off, set);

        Assert.Equal(CommandError.NoWeapon, Check(R, s, Attack, AttackMode.Bash));
        Assert.Equal((CommandError.NoWeapon, (AttackSource?)null), SourceOf(R, s, AttackMode.Bash, 1));
    }

    // Lead's call 2: the bash replaces one attack of the Attack action, so only an attack-cost ability may bash.
    [Fact]
    public void A_bash_needs_an_attack_cost_ability()
    {
        var plain = Hero(1, 0, 0, str: 2);
        var hero = plain with { Abilities = [.. plain.Abilities.Append(ActionId).Order(StringComparer.Ordinal)] };
        var s = Scene(R, Longsword, ItemFixtures.Shield, hero: hero);

        Assert.Equal(CommandError.InvalidOption, Check(R, s, ActionId, AttackMode.Bash));

        // The controls: act.attack bashes, and the action-cost ability attacks with the main-hand longsword.
        Assert.Equal(CommandError.None, Check(R, s, Attack, AttackMode.Bash));
        Assert.Equal(CommandError.None, Check(R, s, ActionId, AttackMode.Melee));
    }

    // Lead's call 6: an untrained bash is legal, with Strength and no proficiency, and its Push off.
    [Fact]
    public void An_untrained_bash_is_legal_without_proficiency_or_Push()
    {
        var rules = R.WithArmourTraining([new UnitArmourTraining(H, ArmourTraining.Heavy, Shields: false)]);
        var s = Scene(rules, null, ItemFixtures.Shield);

        Assert.Equal(CommandError.None, Check(rules, s, Attack, AttackMode.Bash));
        var trained = PlanOf(R, s);
        var untrained = PlanOf(rules, s);
        Assert.False(untrained.Spec.Trained);
        Assert.Null(untrained.Verb);
        Assert.Equal(Ability.Strength, untrained.Spec.Ability);
        long prof = Dungeon.Core.Effects.Effects.Number(R, s, H, "proficiency");
        Assert.True(prof > 0);
        Assert.Equal(trained.Setup.Bonus - prof, untrained.Setup.Bonus);
    }
}
