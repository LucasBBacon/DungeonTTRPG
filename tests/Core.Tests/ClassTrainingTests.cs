using Dungeon.Core.AbilityModel;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-19b Task 4: weapon, armour and shield training read from the unit's class. The shipped Vanguard's training equals the
/// classless default, so the tests that prove the read use <see cref="ClassFixtures.OtherClass"/>: light armour, no
/// shields, simple weapons only. Unit 1 is a Vanguard, unit 2 of the other class, unit 3 has none.
/// </summary>
public class ClassTrainingTests
{
    private static readonly UnitId Vanguard = new(1);
    private static readonly UnitId Other = new(2);
    private static readonly UnitId Classless = new(3);
    private static readonly UnitId Foe = new(4);

    private static readonly RulesContext R = RulesContext.Create(ItemFixtures.RepositoryWith(ClassFixtures.OtherClass()));

    private static GameState State() =>
        GameState.Create(
            GridMap.Parse("....", "...."),
            [
                ClassFixtures.Vanguard(1, 0, 0), ClassFixtures.Vanguard(2, 1, 0) with { Class = new UnitClass(ClassFixtures.OtherId) },
                Fixtures.U(3, 2, 0), WeaponFixtures.ToughFoe(4, 1, 1),
            ],
            7);

    private static bool Trained(RulesContext rules, GameState s, UnitId unit, string family) =>
        Training.IsTrained(rules, s, unit, rules.FindFamily(family)!);

    [Fact]
    public void Weapon_training_is_the_class_records()
    {
        var s = State();
        Assert.Equal((true, true), (Trained(R, s, Vanguard, "family.dagger"), Trained(R, s, Vanguard, "family.longsword")));
        Assert.Equal((true, false), (Trained(R, s, Other, "family.dagger"), Trained(R, s, Other, "family.longsword")));
        Assert.Equal((true, true), (Trained(R, s, Classless, "family.dagger"), Trained(R, s, Classless, "family.longsword")));

        // The other half of the record: martial and not simple.
        var martial = RulesContext.Create(ItemFixtures.RepositoryWith(
            ClassRecordKit.Swap(ClassesKind.File, "\"simple\": \"all\"", "\"simple\": \"none\"")));
        var one = GameState.Create(GridMap.Parse("."), [ClassFixtures.Vanguard(1, 0, 0)], 7);
        Assert.Equal((false, true), (Trained(martial, one, Vanguard, "family.dagger"), Trained(martial, one, Vanguard, "family.longsword")));
    }

    [Fact]
    public void An_exotic_family_is_untrained_for_every_class()
    {
        var s = State();
        Assert.All(s.Units, u => Assert.False(Trained(R, s, u.Id, "family.bolas")));
    }

    [Fact]
    public void An_attack_with_a_weapon_the_class_does_not_train_drops_proficiency()
    {
        var s = WeaponFixtures.Arm(R, State(), Other, "item.weapon.longsword");
        s = WeaponFixtures.InFight(WeaponFixtures.Arm(R, s, Classless, "item.weapon.longsword"), Other, Foe, Classless);

        var untrained = WeaponAttack.Plan(R, s, Other, R.Ability(WeaponFixtures.Attack), AttackMode.Melee, Foe);
        var trained = WeaponAttack.Plan(R, s, Classless, R.Ability(WeaponFixtures.Attack), AttackMode.Melee, Foe);
        Assert.Equal((false, true), (untrained.Spec.Trained, trained.Spec.Trained));
        Assert.Equal(2, trained.Setup.Bonus - untrained.Setup.Bonus);
    }

    [Fact]
    public void Armour_and_shield_training_are_what_the_class_starts_with()
    {
        var s = State();
        Assert.Equal((ArmourTraining.Heavy, true), Armour.TrainingOf(R, s, Vanguard));
        Assert.Equal((ArmourTraining.Light, false), Armour.TrainingOf(R, s, Other)); // not its ceilings: medium, and shields allowed
        Assert.Equal((ArmourTraining.Heavy, true), Armour.TrainingOf(R, s, Classless));

        CommandError Wear(UnitId unit, string item) => Armour.CanWear(R, s, unit, R.FindItem(item)!);
        Assert.Equal(CommandError.None, Wear(Vanguard, ItemFixtures.ChainMail));
        Assert.Equal(CommandError.None, Wear(Vanguard, ItemFixtures.Shield));
        Assert.Equal(CommandError.None, Wear(Other, "item.armour.leather"));
        Assert.Equal(CommandError.Untrained, Wear(Other, "item.armour.hide"));
        Assert.Equal(CommandError.Untrained, Wear(Other, ItemFixtures.ChainMail));
        Assert.Equal(CommandError.Untrained, Wear(Other, ItemFixtures.Shield));
    }

    [Fact]
    public void A_shield_the_class_does_not_train_gives_no_AC_and_cannot_be_moved_into_a_set()
    {
        var s = WeaponFixtures.Arm(R, WeaponFixtures.Arm(R, State(), Vanguard, null, ItemFixtures.Shield), Other, null, ItemFixtures.Shield);
        Assert.Equal((2, 0), (Armour.ShieldPart(R, s, Vanguard), Armour.ShieldPart(R, s, Other)));

        var packed = ItemFixtures.Seed(R, State(), (ItemFixtures.Shield, new PackSlot(Other, 0), 1)).State;
        StepResult Move(UnitId to) =>
            Engine.Apply(packed, new MoveItemCommand(1, new ItemPlace(PlaceKind.WeaponSet, to, WeaponSetId.A, Hand.Off)), R);
        Assert.Equal(CommandError.Untrained, Move(Other).Error);
        Assert.Equal(CommandError.None, Move(Vanguard).Error);
    }

    [Fact]
    public void The_test_seams_outrank_the_class()
    {
        var s = State();
        Assert.False(Trained(R.WithUntrainedUnits([Vanguard]), s, Vanguard, "family.dagger"));

        var seam = R.WithArmourTraining([new UnitArmourTraining(Vanguard, ArmourTraining.None, false), new UnitArmourTraining(Other, ArmourTraining.Heavy, true)]);
        Assert.Equal((ArmourTraining.None, false), Armour.TrainingOf(seam, s, Vanguard));
        Assert.Equal((ArmourTraining.Heavy, true), Armour.TrainingOf(seam, s, Other));
    }

    [Fact]
    public void An_unknown_class_id_throws_from_both_training_queries()
    {
        var s = GameState.Create(GridMap.Parse("."), [ClassFixtures.Vanguard(1, 0, 0) with { Class = new UnitClass("class.nobody") }], 7);
        Assert.Contains(
            "\"class.nobody\"", Assert.Throws<InvalidOperationException>(() => Armour.TrainingOf(R, s, Vanguard)).Message, StringComparison.Ordinal);
        Assert.Throws<InvalidOperationException>(() => Trained(R, s, Vanguard, "family.dagger"));

        // Rules without content hold no class: a visible AC asks for the training only with a shield in hand.
        Assert.Throws<InvalidOperationException>(() => Armour.TrainingOf(RulesContext.Empty, s, Vanguard));
    }
}
