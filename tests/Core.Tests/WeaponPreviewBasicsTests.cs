using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// M1-16b-2 Task 12 (RM:963-966): the preview's weapon branch. <see cref="AbilityUse.Preview"/> of <c>act.attack</c>
/// previews <see cref="WeaponAttack.Plan"/> on the paid state, with the attack odds of its setup, and carries the
/// Strained and untrained warnings in <see cref="WeaponAttackPreview.Warnings"/>: warnings, never refusals.
/// </summary>
public class WeaponPreviewBasicsTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);

    private const string Rapier = "item.weapon.rapier";
    private const string Dagger = "item.weapon.dagger";
    private const string Longbow = "item.weapon.longbow";
    private const string Longsword = "item.weapon.longsword";
    private const string Greataxe = "item.weapon.greataxe";
    private const string Pike = "item.weapon.pike";

    private static readonly GridMap Open = GridMap.Parse(
        "................",
        "................",
        "................");

    private static readonly RulesContext R = Rules();

    // The hero (1) at (0,0) and the foe (2) at (distance, 0) on the open map, armed (`off` in the off hand), in a fight.
    private static GameState Scene(RulesContext rules, Unit hero, int distance, string? main, string? off = null)
    {
        var s = GameState.Create(Open, [hero, Foe(2, distance, 0)], 7);
        s = Arm(rules, s, H, main, off);
        return InFight(s, H, F);
    }

    private static GameState Give(GameState s, UnitId unit, string effect) => Effects.Apply(s, effect, unit, new EffectSource(unit));

    private static AbilityPreview PreviewOf(RulesContext rules, GameState s, AttackMode? mode) =>
        AbilityUse.Preview(rules, s, H, Attack, new UnitsTarget([F]), mode);

    // The paid state the preview reads, built as the preview builds it.
    private static GameState Paid(RulesContext rules, GameState s)
    {
        var target = new UnitsTarget([F]);
        var view = AbilityUse.View(rules, s, H, Attack, target);
        var paid = Resolution.Pay(rules, view, H, rules.Ability(Attack)).Next;
        return view.CombatActive ? paid : Resolution.CloseAttack(paid, H);
    }

    private static TargetPreview Only(AbilityPreview preview)
    {
        Assert.Equal(CommandError.None, preview.Error);
        return Assert.Single(preview.Targets);
    }

    public static TheoryData<string?, AttackMode?, int, AttackKind, Ability, int> Kinds => new()
    {
        { Rapier, null, 1, AttackKind.Melee, Ability.Dexterity, 1 },
        { Pike, AttackMode.Melee, 2, AttackKind.Reach, Ability.Strength, 0 },
        { Pike, null, 1, AttackKind.Improvised, Ability.Strength, 0 },
        { Dagger, AttackMode.Throw, 3, AttackKind.Throw, Ability.Dexterity, 1 },
        { Longbow, AttackMode.Melee, 3, AttackKind.Launcher, Ability.Dexterity, 1 },
        { Longsword, AttackMode.Improvised, 1, AttackKind.Improvised, Ability.Strength, 0 },
        { null, AttackMode.Unarmed, 1, AttackKind.Unarmed, Ability.Strength, 0 },
    };

    [Theory]
    [MemberData(nameof(Kinds))]
    public void Each_kind_previews_its_ability_parts_and_Exploit(
        string? weapon, AttackMode? mode, int distance, AttackKind kind, Ability ability, int exploit)
    {
        // Strength 1 meets every M1 heavy threshold; the keen hero attacks at advantage, so a Dexterity attack takes Exploit.
        var s = Give(Scene(R, Hero(1, 0, 0, 1, 3), distance, weapon), H, KeenId);
        var t = Only(PreviewOf(R, s, mode));
        var plan = WeaponAttack.Plan(R, Paid(R, s), H, R.Ability(Attack), mode ?? AttackMode.Melee, F);

        var attack = Assert.IsType<WeaponAttackPreview>(t.Attack);
        Assert.Equal(kind, attack.Kind);
        Assert.Equal(kind, plan.Source.Kind);
        Assert.Equal(ability, attack.Ability);
        Assert.Equal(plan.Spec.Ability, attack.Ability);
        Assert.Equal(weapon, attack.Weapon);
        Assert.Equal(exploit, attack.ExploitDice);
        Assert.Equal(plan.ExploitDice, attack.ExploitDice);
        Assert.Equal(plan.Parts.ToArray(), t.Parts.ToArray());
        Assert.Equal(plan.Setup, t.Setup);
        Assert.Equal((plan.Strained, plan.Spec.Trained, plan.RangedInMelee), (attack.Strained, attack.Trained, attack.RangedInMelee));
        Assert.Empty(attack.Warnings);
    }

    // M1-17d-2 (AR 10.2; plan departure: not a Kinds row, whose weapon is the main-hand argument): the keen Dexterity
    // hero's bash previews Strength, the shield's parts and no Exploit, as its plan does.
    [Fact]
    public void A_bash_previews_Strength_parts_and_no_Exploit()
    {
        var s = Give(Scene(R, Hero(1, 0, 0, 1, 3), 1, null, off: ItemFixtures.Shield), H, KeenId);
        var t = Only(PreviewOf(R, s, AttackMode.Bash));
        var plan = WeaponAttack.Plan(R, Paid(R, s), H, R.Ability(Attack), AttackMode.Bash, F);

        var attack = Assert.IsType<WeaponAttackPreview>(t.Attack);
        Assert.Equal(AttackKind.Bash, attack.Kind);
        Assert.Equal(Ability.Strength, attack.Ability);
        Assert.Equal(ItemFixtures.Shield, attack.Weapon);
        Assert.Equal(0, attack.ExploitDice);
        Assert.Equal(0, plan.ExploitDice);
        Assert.Equal(plan.Parts.ToArray(), t.Parts.ToArray());
        Assert.Equal(plan.Setup, t.Setup);
        Assert.Empty(attack.Warnings);
    }

    // The shield family overlaid to a heavy Strength class (AR 7.1), keeping the effect records.
    private static readonly RulesContext HeavyShieldR = RulesWith(
        [],
        ItemFixtures.RepositoryWith(ArmourFixtures.HeavyShieldEdit, EffectsEdit([])));

    // M1-17d-2 (lead's call 11): a bash warns UntrainedShield for an untrained shield and StrengthThreshold for a strained
    // one, read from the attacker (the foe has Strength 0, so reading it would strain a heavy shield). Strained stays false.
    [Theory]
    [InlineData("trained", 1, "")]
    [InlineData("untrained", 1, "UntrainedShield")]
    [InlineData("strained", 0, "StrengthThreshold")]
    [InlineData("both", 0, "StrengthThreshold,UntrainedShield")]
    [InlineData("weapon-untrained only", 1, "")]
    [InlineData("heavy trained not strained", 1, "")]
    public void A_bash_warns_for_an_untrained_or_strained_shield(string row, int str, string expected)
    {
        var untrainedShield = new[] { new UnitArmourTraining(H, ArmourTraining.Heavy, false) };
        var rules = row switch
        {
            "untrained" => R.WithArmourTraining([.. untrainedShield]),
            "strained" => HeavyShieldR,
            "both" => HeavyShieldR.WithArmourTraining([.. untrainedShield]),
            "weapon-untrained only" => R.WithUntrainedUnits([H]),
            "heavy trained not strained" => HeavyShieldR,
            _ => R,
        };
        var s = Scene(rules, Hero(1, 0, 0, str), 1, null, off: ItemFixtures.Shield);
        var attack = Assert.IsType<WeaponAttackPreview>(Only(PreviewOf(rules, s, AttackMode.Bash)).Attack);

        Assert.Equal(AttackKind.Bash, attack.Kind);
        Assert.Equal(expected.Length == 0 ? [] : expected.Split(','), attack.Warnings.ToArray());
        Assert.False(attack.Strained);
    }

    [Fact]
    public void Strained_and_untrained_warn_but_do_not_refuse()
    {
        var untrained = R.WithUntrainedUnits([H]);

        // Strength 0 is below the greataxe's heavy threshold of 1.
        var strained = Scene(R, Hero(1, 0, 0), 1, Greataxe);
        var a = Only(PreviewOf(R, strained, null)).Attack!;
        Assert.True(a.Strained);
        Assert.Equal(["StrengthThreshold"], a.Warnings.ToArray());

        var rapier = Scene(untrained, Hero(1, 0, 0, 1, 3), 1, Rapier);
        var b = Only(PreviewOf(untrained, rapier, null)).Attack!;
        Assert.False(b.Trained);
        Assert.Equal(["UntrainedWeapon"], b.Warnings.ToArray());

        var both = Scene(untrained, Hero(1, 0, 0), 1, Greataxe);
        Assert.Equal(["StrengthThreshold", "UntrainedWeapon"], Only(PreviewOf(untrained, both, null)).Attack!.Warnings.ToArray());

        // The haft is a trained blow of the pike (ruling 3, WA-23): it warns when the unit is untrained in the pike.
        var haft = Scene(untrained, Hero(1, 0, 0, str: 1), 1, Pike);
        var c = Only(PreviewOf(untrained, haft, null)).Attack!;
        Assert.Equal(AttackKind.Improvised, c.Kind);
        Assert.False(c.Strained);
        Assert.Equal(["UntrainedWeapon"], c.Warnings.ToArray());
        Assert.Empty(Only(PreviewOf(R, Scene(R, Hero(1, 0, 0, str: 1), 1, Pike), null)).Attack!.Warnings);

        // An improvised blow is untrained by rule, not by the unit: no warning.
        var blow = Only(PreviewOf(R, Scene(R, Hero(1, 0, 0, 1, 3), 1, Longsword), AttackMode.Improvised)).Attack!;
        Assert.False(blow.Trained);
        Assert.Empty(blow.Warnings);
    }

    [Fact]
    public void Weapon_odds_are_attack_odds()
    {
        foreach (bool keen in new[] { false, true })
        {
            var s = Scene(R, Hero(1, 0, 0, 1, 3), 1, Rapier);
            if (keen)
            {
                s = Give(s, H, KeenId);
            }

            var t = Only(PreviewOf(R, s, null));
            Assert.Equal(ContestKind.Attack, t.Kind);
            var setup = Assert.NotNull(t.Setup);
            var (hits, _, faces) = AbilityUse.AttackFaces(setup);
            Assert.Equal(keen ? 400 : 20, faces);
            Assert.Equal(Rational.Of(hits, 1).Multiply(Rational.Of(1, faces)), t.Chance);
        }
    }
}
