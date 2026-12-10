using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

// The classes share their names with their namespaces, so name them explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// M1-16b-2 Task 11 (W 6.2-6.6, 9.2; lead's calls 2, 3, 9, 12 and 14): builder stage B, <see cref="WeaponAttack.Plan"/>.
/// The ability choice, the parts, the Exploit gate, Precision, Strained and a ranged attack made in melee. Pure on the
/// plan: no engine, no draw. Every target has armour class 15 through <see cref="Ac15"/>; the hero is level 1
/// (proficiency 2, attack number 0) unless a test says otherwise.
/// </summary>
public class WeaponAttackTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);
    private static readonly UnitId X = new(3);

    private const string Rapier = "item.weapon.rapier";
    private const string Dagger = "item.weapon.dagger";
    private const string Sling = "item.weapon.sling";
    private const string Longbow = "item.weapon.longbow";
    private const string LightCrossbow = "item.weapon.light_crossbow";
    private const string Longsword = "item.weapon.longsword";
    private const string Greatsword = "item.weapon.greatsword";
    private const string Greataxe = "item.weapon.greataxe";
    private const string Pike = "item.weapon.pike";
    private const string Spear = "item.weapon.spear";

    private const string Ac15Id = "test.ac15";
    private const string ResistPiercingId = "test.resist-piercing";

    private static readonly GridMap Open = GridMap.Parse(
        "................",
        "................",
        "................");

    // The target's armour class with no effects on it, read once on the default fixture rules.
    private static readonly long BaseAc = Effects.Number(
        Rules(), GameState.Create(Open, [Hero(1, 0, 0), Foe(2, 1, 0)], 7), F, "armourClass");

    /// <summary>Armour class 15 on its holder (the base plus the difference).</summary>
    private static readonly string Ac15 = ContestKit.Def(Ac15Id, "condition", ContestKit.Add("armourClass", checked((int)(15 - BaseAc))));

    private static readonly string ResistPiercing =
        ContestKit.Def(ResistPiercingId, "trait", """{"target": "unit", "flag": "resistant.piercing"}""");

    private static readonly RulesContext R = Rules(Ac15, ResistPiercing);

    // The hero (1) at (0,0) and the target foe (2) at (distance, 0) with Ac15, on the open map, armed, in a fight.
    private static GameState Scene(RulesContext rules, Unit hero, int distance, string? main, string? off = null, params Unit[] extra)
    {
        var s = GameState.Create(Open, [hero, Foe(2, distance, 0), .. extra], 7);
        s = Arm(rules, s, H, main, off);
        s = InFight(s, [H, F, .. extra.Select(u => u.Id)]);
        return Give(s, F, Ac15Id);
    }

    private static GameState Give(GameState s, UnitId unit, string effect) => Effects.Apply(s, effect, unit, new EffectSource(unit));

    private static GameState Insert(RulesContext rules, GameState s, string id, UnitId holder) =>
        Conditions.Insert(rules, s, id, holder, new EffectSource(holder), ConditionInsert.None).Next;

    private static GameState SpendExploit(GameState s) =>
        s with { Units = [.. s.Units.Select(u => u.Id == H ? u with { LastUsed = [new TurnKeyUse(TurnKeys.Exploit, s.TurnId)] } : u)] };

    // The plan of the hero's act.attack on the foe, after asserting the foe's armour class is 15.
    private static AttackPlan PlanOf(RulesContext rules, GameState s, AttackMode mode = AttackMode.Melee)
    {
        Assert.Equal(15, Effects.Number(rules, s, F, "armourClass"));
        return WeaponAttack.Plan(rules, s, H, rules.Ability(Attack), mode, F);
    }

    private static long Choice(RulesContext rules, GameState s, Ability candidate, AttackMode mode = AttackMode.Melee) =>
        WeaponAttack.ChoiceValue(rules, s, H, rules.Ability(Attack), mode, F, candidate);

    private static void AssertPlan(AttackPlan plan, Ability ability, int exploit, params DamagePart[] parts)
    {
        Assert.Equal(ability, plan.Spec.Ability);
        Assert.Equal(exploit, plan.ExploitDice);
        Assert.Equal(parts, plan.Parts.ToArray());
    }

    private static DamagePart Part(DamageType type, int dice, int sides, int flat) => new(type, dice, sides, flat);

    [Theory]
    [InlineData(1, 3, false, false, 2160, 2160, Ability.Dexterity)]
    [InlineData(2, 3, false, false, 2780, 2160, Ability.Strength)]
    [InlineData(-1, 3, false, false, 1160, 1720, Ability.Dexterity)]
    [InlineData(1, 3, true, false, 3420, 6444, Ability.Dexterity)]
    [InlineData(1, 3, true, true, 3420, 3222, Ability.Strength)]
    public void The_ability_choice(int str, int dex, bool keen, bool spent, long eStr, long eDex, Ability chosen)
    {
        var s = Scene(R, Hero(1, 0, 0, str, dex), 1, Rapier);
        if (keen)
        {
            s = Give(s, H, KeenId);
        }

        if (spent)
        {
            s = SpendExploit(s);
        }

        Assert.Equal(eStr, Choice(R, s, Ability.Strength));
        Assert.Equal(eDex, Choice(R, s, Ability.Dexterity));

        var plan = PlanOf(R, s);
        int exploit = chosen == Ability.Dexterity && keen && !spent ? 1 : 0;
        int flat = chosen == Ability.Strength ? str : Math.Min(0, str);
        var part0 = Part(DamageType.Piercing, 1, 8, flat);
        if (exploit > 0)
        {
            AssertPlan(plan, chosen, exploit, part0, Part(DamageType.Piercing, 1, 8, 0));
        }
        else
        {
            AssertPlan(plan, chosen, exploit, part0);
        }
    }

    [Fact]
    public void A_resistant_target_gives_identical_choice_values()
    {
        var s = Give(Scene(R, Hero(1, 0, 0, 1, 3), 1, Rapier), H, KeenId);
        var resistant = Give(s, F, ResistPiercingId);
        Assert.Equal(Choice(R, s, Ability.Strength), Choice(R, resistant, Ability.Strength));
        Assert.Equal(Choice(R, s, Ability.Dexterity), Choice(R, resistant, Ability.Dexterity));
        Assert.Equal(3420, Choice(R, resistant, Ability.Strength));
        Assert.Equal(6444, Choice(R, resistant, Ability.Dexterity));

        AssertPlan(PlanOf(R, resistant), Ability.Dexterity, 1, Part(DamageType.Piercing, 1, 8, 0), Part(DamageType.Piercing, 1, 8, 0));
    }

    [Fact]
    public void Dexterity_damage_with_negative_Strength()
    {
        var hero = Hero(1, 0, 0, -2, 3);
        AssertPlan(PlanOf(R, Scene(R, hero, 1, Rapier)), Ability.Dexterity, 0, Part(DamageType.Piercing, 1, 8, -2));
        AssertPlan(PlanOf(R, Scene(R, hero, 3, Sling)), Ability.Dexterity, 0, Part(DamageType.Bludgeoning, 1, 4, 0));
    }

    [Fact]
    public void Precision_off_and_on()
    {
        var on = R.WithWeaponsTuning(R.Weapons with { PrecisionEnabled = true });
        foreach (var (level, precision) in new[] { (1, 1), (5, 2), (9, 3) })
        {
            var hero = Hero(1, 0, 0, 0, 3, level);

            // M1-16c-2: Aim (W 7.1). The unmoved first shot aims, so Exploit is spent first to keep part 0 alone.
            AssertPlan(PlanOf(R, SpendExploit(Scene(R, hero, 3, Longbow))), Ability.Dexterity, 0, Part(DamageType.Piercing, 1, 8, 0));
            AssertPlan(
                PlanOf(on, SpendExploit(Scene(on, hero, 3, Longbow))), Ability.Dexterity, 0, Part(DamageType.Piercing, 1, 8, precision));
        }

        // Precision is for a Dexterity-rolled launcher shot only: not a thrown dagger, not a blow with the longbow.
        var lone = Hero(1, 0, 0, 0, 3);
        AssertPlan(PlanOf(on, Scene(on, lone, 3, Dagger), AttackMode.Throw), Ability.Dexterity, 0, Part(DamageType.Piercing, 1, 4, 0));
        AssertPlan(
            PlanOf(on, Scene(on, lone, 1, Longbow), AttackMode.Improvised), Ability.Strength, 0, Part(DamageType.Bludgeoning, 1, 4, 0));
    }

    [Fact]
    public void Strained_is_one_disadvantage()
    {
        // Strength 0 is below the greataxe's heavy threshold of 1.
        var s = Scene(R, Hero(1, 0, 0), 1, Greataxe);
        var plan = PlanOf(R, s);
        Assert.True(plan.Strained);
        Assert.Equal(RollMode.Disadvantage, plan.Setup.Mode);
        AssertPlan(plan, Ability.Strength, 0, Part(DamageType.Slashing, 1, 12, 0));

        var keen = PlanOf(R, Give(s, H, KeenId));
        Assert.True(keen.Strained);
        Assert.Equal(RollMode.Normal, keen.Setup.Mode);
        AssertPlan(keen, Ability.Strength, 0, Part(DamageType.Slashing, 1, 12, 0));

        var unarmed = PlanOf(R, s, AttackMode.Unarmed);
        Assert.False(unarmed.Strained);
        Assert.Equal(RollMode.Normal, unarmed.Setup.Mode);
        AssertPlan(unarmed, Ability.Strength, 0, Part(DamageType.Bludgeoning, 0, 0, 1));

        var haft = PlanOf(R, Scene(R, Hero(1, 0, 0), 1, Pike));
        Assert.True(haft.Source.Haft);
        Assert.True(haft.Strained);
        Assert.Equal(RollMode.Disadvantage, haft.Setup.Mode);
        AssertPlan(haft, Ability.Strength, 0, Part(DamageType.Bludgeoning, 1, 6, 0));
    }

    [Fact]
    public void Versatile_follows_the_off_hand()
    {
        var hero = Hero(1, 0, 0);
        AssertPlan(PlanOf(R, Scene(R, hero, 1, Longsword)), Ability.Strength, 0, Part(DamageType.Slashing, 1, 10, 0));

        // An item in the off hand (here a shield) keeps the versatile weapon on its one-handed die.
        AssertPlan(PlanOf(R, Scene(R, hero, 1, Longsword, ItemFixtures.Shield)), Ability.Strength, 0, Part(DamageType.Slashing, 1, 8, 0));

        // A throw rolls the one-handed die even with the off hand empty.
        AssertPlan(PlanOf(R, Scene(R, hero, 3, Spear), AttackMode.Throw), Ability.Strength, 0, Part(DamageType.Piercing, 1, 6, 0));
    }

    [Fact]
    public void Improvised_and_unarmed()
    {
        var hero = Hero(1, 0, 0, 1, 3);
        var untrained = R.WithUntrainedUnits([H]);
        foreach (bool keen in new[] { false, true })
        {
            GameState With(GameState s) => keen ? Give(s, H, KeenId) : s;

            var blow = PlanOf(R, With(Scene(R, hero, 1, Longsword)), AttackMode.Improvised);
            AssertPlan(blow, Ability.Strength, 0, Part(DamageType.Bludgeoning, 1, 6, 1));
            Assert.False(blow.Spec.Trained);

            var great = PlanOf(R, With(Scene(R, hero, 1, Greatsword)), AttackMode.Improvised);
            AssertPlan(great, Ability.Strength, 0, Part(DamageType.Bludgeoning, 2, 4, 1));

            var pike = With(Scene(R, hero, 1, Pike));
            var haft = PlanOf(R, pike);
            Assert.True(haft.Source.Haft);
            AssertPlan(haft, Ability.Strength, 0, Part(DamageType.Bludgeoning, 1, 6, 1));
            Assert.True(haft.Spec.Trained);
            Assert.False(PlanOf(untrained, pike).Spec.Trained);

            var unarmed = PlanOf(R, With(Scene(R, hero, 1, null)), AttackMode.Unarmed);
            AssertPlan(unarmed, Ability.Strength, 0, Part(DamageType.Bludgeoning, 0, 0, 2));
            Assert.True(unarmed.Spec.Trained);
            Assert.True(PlanOf(untrained, With(Scene(R, hero, 1, null)), AttackMode.Unarmed).Spec.Trained);
        }
    }

    [Theory]
    [InlineData("an adjacent foe", true, true)]
    [InlineData("an adjacent ally", false, false)]
    [InlineData("a foe at Hp 0", false, false)]
    [InlineData("a Stunned foe", false, false)]
    [InlineData("a Surprised foe", true, true)]
    [InlineData("a Hidden attacker", true, true)]
    [InlineData("a diagonal crack", false, false)]
    [InlineData("one corner wall east", true, true)]
    [InlineData("one corner wall north", true, true)]
    [InlineData("a foe at distance 2", false, false)]
    [InlineData("a point-blank launcher", true, false)]
    public void The_hostile_test_for_shooting_in_melee(string row, bool hostile, bool rangedInMelee)
    {
        var rules = row == "a point-blank launcher" ? PointBlankRules() : R;
        string weapon = row == "a point-blank launcher" ? LightCrossbow : Sling;
        GameState s;
        switch (row)
        {
            case "a diagonal crack":
            case "one corner wall east":
            case "one corner wall north":
            {
                var map = row switch
                {
                    "a diagonal crack" => SightTests.Room((1, 0), (0, -1)),
                    "one corner wall east" => SightTests.Room((1, 0)),
                    _ => SightTests.Room((0, -1)),
                };
                s = GameState.Create(map, [Hero(1, 6, 6), Foe(2, 6, 10), Foe(3, 7, 5)], 7);
                s = Give(InFight(Arm(rules, s, H, weapon), H, F, X), F, Ac15Id);
                break;
            }

            default:
            {
                var extra = row switch
                {
                    "an adjacent ally" => Hero(3, 1, 0),
                    "a foe at Hp 0" => Foe(3, 1, 0) with { Hp = 0 },
                    "a foe at distance 2" => Foe(3, 2, 0),
                    _ => Foe(3, 1, 0),
                };
                s = Scene(rules, Hero(1, 0, 0), 4, weapon, null, extra);
                s = row switch
                {
                    "a Stunned foe" => Insert(rules, s, "cond.stunned", X),
                    "a Surprised foe" => Insert(rules, s, Conditions.SurprisedId, X),
                    "a Hidden attacker" => Insert(rules, s, Conditions.HiddenId, H),
                    _ => s,
                };
                break;
            }
        }

        Assert.Equal(hostile, WeaponAttack.HostileAdjacent(rules, s, H));
        var plan = PlanOf(rules, s);
        Assert.Equal(rangedInMelee, plan.RangedInMelee);
        Assert.False(plan.Strained);
        var part0 = weapon == Sling ? Part(DamageType.Bludgeoning, 1, 4, 0) : Part(DamageType.Piercing, 1, 8, 0);
        AssertPlan(plan, Ability.Dexterity, 0, part0);

        // Shooting in melee is one disadvantage; a Hidden attacker's advantage cancels it.
        var expected = row == "a Hidden attacker"
            ? RollMode.Normal
            : rangedInMelee ? RollMode.Disadvantage : RollMode.Normal;
        Assert.Equal(expected, plan.Setup.Mode);
    }

    [Fact]
    public void Exploit_by_band()
    {
        foreach (var (level, dice) in new[] { (1, 1), (5, 2), (9, 3) })
        {
            var s = Give(Scene(R, Hero(1, 0, 0, 0, 3, level), 1, Rapier), H, KeenId);
            var plan = PlanOf(R, s);
            Assert.Equal(RollMode.Advantage, plan.Setup.Mode);
            AssertPlan(plan, Ability.Dexterity, dice, Part(DamageType.Piercing, 1, 8, 0), Part(DamageType.Piercing, dice, 8, 0));
        }

        // Exploit's sides always equal part 0's.
        var dagger = Give(Scene(R, Hero(1, 0, 0, 0, 3), 1, Dagger), H, KeenId);
        AssertPlan(PlanOf(R, dagger), Ability.Dexterity, 1, Part(DamageType.Piercing, 1, 4, 0), Part(DamageType.Piercing, 1, 4, 0));
    }

    [Fact]
    public void Improvised_and_unarmed_never_take_Exploit_even_pinned_to_Dexterity()
    {
        // Their candidate lists are Strength only, so the kind gate is reached only through a pinned Dexterity (a resume):
        // Dexterity at advantage with Exploit unspent, which a melee rapier takes Exploit on.
        var s = Give(Scene(R, Hero(1, 0, 0, 0, 3), 1, Rapier), H, KeenId);
        var ability = R.Ability(Attack);

        var control = WeaponAttack.Plan(R, s, H, ability, AttackMode.Melee, F, Ability.Dexterity);
        Assert.Equal(RollMode.Advantage, control.Setup.Mode);
        AssertPlan(control, Ability.Dexterity, 1, Part(DamageType.Piercing, 1, 8, 0), Part(DamageType.Piercing, 1, 8, 0));

        var blow = WeaponAttack.Plan(R, s, H, ability, AttackMode.Improvised, F, Ability.Dexterity);
        Assert.Equal(AttackKind.Improvised, blow.Source.Kind);
        Assert.Equal(RollMode.Advantage, blow.Setup.Mode);
        AssertPlan(blow, Ability.Dexterity, 0, Part(DamageType.Bludgeoning, 1, 6, 0));

        var unarmed = WeaponAttack.Plan(R, s, H, ability, AttackMode.Unarmed, F, Ability.Dexterity);
        Assert.Equal(AttackKind.Unarmed, unarmed.Source.Kind);
        Assert.Equal(RollMode.Advantage, unarmed.Setup.Mode);
        AssertPlan(unarmed, Ability.Dexterity, 0, Part(DamageType.Bludgeoning, 0, 0, 1));
    }

    [Fact]
    public void Advantage_and_disadvantage_cancel_Exploit()
    {
        var s = Give(Give(Scene(R, Hero(1, 0, 0, 0, 3), 1, Rapier), H, KeenId), H, ShakyId);
        var plan = PlanOf(R, s);
        Assert.Equal(RollMode.Normal, plan.Setup.Mode);
        AssertPlan(plan, Ability.Dexterity, 0, Part(DamageType.Piercing, 1, 8, 0));
    }

    [Fact]
    public void Untrained_drops_proficiency()
    {
        var s = Scene(R, Hero(1, 0, 0, 0, 3), 1, Rapier);
        var trained = PlanOf(R, s);
        var untrained = PlanOf(R.WithUntrainedUnits([H]), s);
        Assert.True(trained.Spec.Trained);
        Assert.False(untrained.Spec.Trained);
        Assert.Equal(2, trained.Setup.Bonus - untrained.Setup.Bonus);
        AssertPlan(trained, Ability.Dexterity, 0, Part(DamageType.Piercing, 1, 8, 0));
        AssertPlan(untrained, Ability.Dexterity, 0, Part(DamageType.Piercing, 1, 8, 0));
    }

    [Fact]
    public void A_thrown_rapier_rolls_Strength()
    {
        var rules = ThrownRapierRules(Ac15, ResistPiercing);
        var s = Scene(rules, Hero(1, 0, 0, 0, 3), 3, Rapier);
        AssertPlan(PlanOf(rules, s, AttackMode.Throw), Ability.Strength, 0, Part(DamageType.Piercing, 1, 8, 0));
        Assert.Equal(new[] { Ability.Strength }, Weapons.AttackAbilities(rules.FindItem(Rapier), AttackMode.Throw).ToArray());
    }

    [Fact]
    public void Reach_against_a_Prone_target_has_disadvantage()
    {
        // Strength 1 meets the pike's heavy threshold, so the control is not Strained.
        var s = Scene(R, Hero(1, 0, 0, str: 1), 2, Pike);
        var control = PlanOf(R, s);
        Assert.False(control.Strained);
        Assert.Equal(AttackKind.Reach, control.Source.Kind);
        Assert.Equal(RollMode.Normal, control.Setup.Mode);
        AssertPlan(control, Ability.Strength, 0, Part(DamageType.Piercing, 1, 10, 1));

        var prone = PlanOf(R, Insert(R, s, Conditions.ProneId, F));
        Assert.Equal(RollMode.Disadvantage, prone.Setup.Mode);
        AssertPlan(prone, Ability.Strength, 0, Part(DamageType.Piercing, 1, 10, 1));
    }

    // As ThrownRapierRules: the light crossbow made pointBlank (no M1 launcher is), with the fixture effects.
    private static RulesContext PointBlankRules()
    {
        const string find = "\"loading\": true, \"verb\": \"verb.skewer\"";
        return RulesContext.Create(
            ItemFixtures.RepositoryWith(
                ("items/items.json", t =>
                {
                    Assert.Contains(find, t);
                    return t.Replace(find, "\"loading\": true, \"pointBlank\": true, \"verb\": \"verb.skewer\"");
                }),
                ("effects/effects.json", _ => "{\"effects\": [" + string.Join(", ", EffectRecords(Ac15, ResistPiercing)) + "]}")),
            pools: AbilityFixtures.PoolTable,
            items: [.. ItemFixtures.All, Wand]);
    }
}
