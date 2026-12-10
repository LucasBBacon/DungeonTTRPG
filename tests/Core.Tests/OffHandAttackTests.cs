using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-16c-2 Task 12 (W 11.3 :1263-1273; W 21.2 test 28; lead's call 10): the off-hand attack <c>act.offhand</c> is made
/// with the off hand's weapon and adds no positive ability modifier to its damage: part 0's flat is min(0, Strength)
/// whichever ability rolls (0 for a launcher). It still takes Exploit, through the key the main attack spends. The hero
/// holds a rapier in the main hand and a dagger in the off hand. The off-hand trigger is Task 13's, so each scene sets it
/// by hand: the first action is used and was the light Attack action (<c>ActionsUsed</c> 1, <c>LightAttackAction</c> 1).
/// </summary>
public class OffHandAttackTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);

    private const string OffHand = "act.offhand";
    private const string Rapier = "item.weapon.rapier";
    private const string Dagger = "item.weapon.dagger";

    private static readonly RulesContext R = Rules();

    private static readonly GridMap Open = GridMap.Parse(
        "................",
        "................",
        "................");

    // The hero (1, Strength str, Dexterity dex) at (0,0) with a rapier in the main hand and a dagger in the off hand, a
    // tough foe (2) at (distance, 0); in a fight on the hero's turn, the trigger set by hand.
    private static GameState Scene(ulong seed, int str, int dex, int distance = 1)
    {
        var s = GameState.Create(Open, [Hero(1, 0, 0, str, dex), ToughFoe(2, distance, 0)], seed);
        s = InFight(Arm(R, s, H, Rapier, Dagger), H, F);
        return Triggered(s);
    }

    // The off-hand trigger, set by hand (Task 13 builds the rule): one action used, and it was the light Attack action.
    private static GameState Triggered(GameState s) =>
        s with
        {
            Units = [.. s.Units.Select(u => u.Id == H ? u with { Budget = u.Budget with { ActionsUsed = 1, LightAttackAction = 1 } } : u)],
        };

    private static GameState SpendExploit(GameState s) =>
        s with { Units = [.. s.Units.Select(u => u.Id == H ? u with { LastUsed = [new TurnKeyUse(TurnKeys.Exploit, s.TurnId)] } : u)] };

    private static int OffInstance(GameState s) => Inventory.At(s, new WeaponSetSlot(H, WeaponSetId.A, Hand.Off))!.Id;

    private static AttackPlan PlanOf(GameState s, AttackMode mode = AttackMode.Melee, string ability = OffHand) =>
        WeaponAttack.Plan(R, s, H, R.Ability(ability), mode, F);

    private static UseAbilityCommand OffHandCommand(AttackMode? mode = null) => new(H, OffHand, new UnitsTarget([F]), mode);

    private static StepResult OffHandUse(GameState s, AttackMode? mode = null) => Engine.Apply(s, OffHandCommand(mode), R);

    private static void AssertPlan(AttackPlan plan, Ability ability, int exploit, params DamagePart[] parts)
    {
        Assert.Equal(ability, plan.Spec.Ability);
        Assert.Equal(exploit, plan.ExploitDice);
        Assert.Equal(parts, plan.Parts.ToArray());
    }

    [Theory]
    [InlineData(-1, 3, AttackMode.Melee, Ability.Dexterity, -1)]
    [InlineData(-1, 3, AttackMode.Throw, Ability.Dexterity, -1)]
    [InlineData(3, 0, AttackMode.Melee, Ability.Strength, 0)]
    [InlineData(0, 3, AttackMode.Melee, Ability.Dexterity, 0)]
    public void The_off_hand_adds_no_positive_modifier(int str, int dex, AttackMode mode, Ability rolled, int flat)
    {
        var s = Scene(7, str, dex, mode == AttackMode.Throw ? 3 : 1);
        var plan = PlanOf(s, mode);

        Assert.Equal(Hand.Off, plan.Source.Hand);
        Assert.Equal(Dagger, plan.Source.Item!.Id);
        Assert.Equal(OffInstance(s), plan.Source.Instance);
        Assert.Equal(mode == AttackMode.Throw ? AttackKind.Throw : AttackKind.Melee, plan.Source.Kind);
        AssertPlan(plan, rolled, 0, new DamagePart(DamageType.Piercing, 1, 4, flat));

        // The main attack of the same hero is unchanged: the rapier, its flat the full Strength for a Strength roll.
        if (mode == AttackMode.Melee)
        {
            var main = PlanOf(s, ability: Attack);
            Assert.Equal(Hand.Main, main.Source.Hand);
            Assert.Equal(Rapier, main.Source.Item!.Id);
            Assert.Equal(main.Spec.Ability == Ability.Strength ? str : Math.Min(0, str), main.Parts[0].Flat);
        }
    }

    [Fact]
    public void A_low_off_hand_roll_still_deals_1_per_part()
    {
        GameState Make(ulong seed) => Give(Scene(seed, -1, 3), F, AbilityFixtures.Exposed);
        static bool One(StepResult r) =>
            PlainHit(r) && r.Events.OfType<DamageRolled>().Single().Roll.Parts[0].Faces.SequenceEqual([1]);
        var s = Make(SeedWhere(Make, x => OffHandUse(x), One));
        var r = OffHandUse(s);

        Assert.True(One(r));
        var declared = r.Events.OfType<AttackDeclared>().Single();
        Assert.Equal(AttackRole.OffHand, declared.Role);
        Assert.Equal(Dagger, declared.Weapon);
        var part = Assert.Single(r.Events.OfType<DamageRolled>().Single().Roll.Parts);
        Assert.Equal(new DamagePart(DamageType.Piercing, 1, 4, -1), part.Part);
        Assert.Equal(1, r.Events.OfType<DamageDealt>().Single().Total);
    }

    [Fact]
    public void An_off_hand_attack_may_exploit()
    {
        // Dexterity at advantage takes Exploit on the off hand too: the dagger's die, part 0's flat min(0, Strength).
        var s = Give(Scene(7, 0, 3), H, KeenId);
        AssertPlan(
            PlanOf(s), Ability.Dexterity, 1, new DamagePart(DamageType.Piercing, 1, 4, 0), new DamagePart(DamageType.Piercing, 1, 4, 0));

        // The key is the main attack's: spent by either, it is gone for both.
        AssertPlan(PlanOf(SpendExploit(s)), Ability.Dexterity, 0, new DamagePart(DamageType.Piercing, 1, 4, 0));

        GameState Make(ulong seed) => Give(Give(Scene(seed, 0, 3), H, KeenId), F, AbilityFixtures.Exposed);
        var hit = Make(SeedWhere(Make, x => OffHandUse(x), PlainHit));
        var r = OffHandUse(hit);
        Assert.True(PlainHit(r));
        Assert.Equal(new ExploitApplied(H, 1, 4, false), r.Events.OfType<ExploitApplied>().Single());
        Assert.Contains(new TurnKeyUse(TurnKeys.Exploit, hit.TurnId), r.State.FindUnit(H)!.LastUsed);
        Assert.Equal(0, PlanOf(r.State, ability: Attack).ExploitDice);
    }
}
