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
/// M1-16c-1 Task 3 (W 7.2 rule 5, W 10.1, W 10.2, W 13, W 21.1 rule 7, W 15.2): whether a weapon attack's verb is on.
/// <see cref="AttackPlan.Verb"/> is the wielded weapon's verb, whatever its trigger, unless the attack is untrained,
/// Strained, an improvised blow (the haft included), unarmed or natural, delivered outside the verb's modes, or made by a
/// minion with a verb inert on a minion. The preview's <see cref="WeaponAttackPreview.Verb"/> carries the same id.
/// </summary>
public class VerbAvailabilityTests
{
    private static readonly UnitId A = new(1);
    private static readonly UnitId B = new(2);

    private static readonly GridMap Open = GridMap.Parse(
        "................",
        "................",
        "................");

    private static readonly RulesContext R = Rules();

    private static readonly RulesContext Monsters = RulesWith([MonsterStrike, NaturalBite]);

    /// <summary>The case name and the verb id expected on the plan and the preview.</summary>
    public static TheoryData<string, string?> Cases => new()
    {
        { "trained greataxe", "verb.cleave" },
        { "untrained greataxe", null },
        { "strained greataxe", null },
        { "pike haft", null },
        { "pike reach", "verb.receive" },
        { "improvised mace", null },
        { "unarmed", null },
        { "handaxe thrown", null },
        { "handaxe melee", "verb.cleave" },
        { "dagger melee", "verb.nick" },
        { "longsword melee", "verb.parry" },
        { "spear thrown", "verb.skewer" },
        { "light crossbow", "verb.skewer" },
        { "longbow", "verb.aim" },
        { "flail", "verb.pry" },
        { "natural bite", null },
        { "profile greatsword", "verb.graze" },
        { "minion mace", null },
        { "minion warhammer", "verb.push" },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void The_verb_is_on_or_off(string name, string? expected)
    {
        var (rules, s, ability, mode) = name switch
        {
            "trained greataxe" => HeroCase(R, 2, 1, "item.weapon.greataxe", null),
            "untrained greataxe" => HeroCase(R.WithUntrainedUnits([A]), 2, 1, "item.weapon.greataxe", null),
            "strained greataxe" => HeroCase(R, 0, 1, "item.weapon.greataxe", null),
            "pike haft" => HeroCase(R, 2, 1, "item.weapon.pike", null),
            "pike reach" => HeroCase(R, 2, 2, "item.weapon.pike", null),
            "improvised mace" => HeroCase(R, 2, 1, "item.weapon.mace", AttackMode.Improvised),
            "unarmed" => HeroCase(R, 2, 1, null, AttackMode.Unarmed),
            "handaxe thrown" => HeroCase(R, 0, 3, "item.weapon.handaxe", AttackMode.Throw),
            "handaxe melee" => HeroCase(R, 0, 1, "item.weapon.handaxe", null),
            "dagger melee" => HeroCase(R, 2, 1, "item.weapon.dagger", null),
            "longsword melee" => HeroCase(R, 2, 1, "item.weapon.longsword", null),
            "spear thrown" => HeroCase(R, 2, 3, "item.weapon.spear", AttackMode.Throw),
            "light crossbow" => HeroCase(R, 2, 3, "item.weapon.light_crossbow", null),
            "longbow" => HeroCase(R, 0, 3, "item.weapon.longbow", null),
            "flail" => HeroCase(R, 2, 1, "item.weapon.flail", null),
            "natural bite" => NaturalCase(),
            "profile greatsword" => ProfileCase("item.weapon.greatsword", UnitRank.Standard),
            "minion mace" => ProfileCase("item.weapon.mace", UnitRank.Minion),
            "minion warhammer" => ProfileCase("item.weapon.warhammer", UnitRank.Minion),
            _ => throw new ArgumentException($"No case {name}.", nameof(name)),
        };

        var plan = WeaponAttack.Plan(rules, Paid(rules, s, ability), A, rules.Ability(ability), mode ?? AttackMode.Melee, B);
        Assert.Equal(expected, plan.Verb?.Id);

        var preview = AbilityUse.Preview(rules, s, A, ability, new UnitsTarget([B]), mode);
        Assert.Equal(CommandError.None, preview.Error);
        var attack = Assert.Single(preview.Targets).Attack;
        Assert.NotNull(attack);
        Assert.Equal(expected, attack.Verb);
    }

    // The hero (1) of Strength `str` at (0,0) holding `main`, the foe (2) at (distance, 0), in a fight; act.attack.
    private static (RulesContext, GameState, string, AttackMode?) HeroCase(
        RulesContext rules, int str, int distance, string? main, AttackMode? mode)
    {
        var s = GameState.Create(Open, [Hero(1, 0, 0, str), Foe(2, distance, 0)], 7);
        s = Arm(rules, s, A, main);
        return (rules, InFight(s, A, B), Attack, mode);
    }

    // The monster (1) of `rank` and Strength 2 at (0,0) with MonsterStrike profiled on `item`, the hero (2) at (1,0).
    private static (RulesContext, GameState, string, AttackMode?) ProfileCase(string item, UnitRank rank)
    {
        var rules = Monsters.WithMonsterProfiles(
            [new MonsterAttackProfile(A, MonsterStrike.Id, 0, Monsters.FindItem(item), false, null)]);
        return (rules, MonsterScene(rank), MonsterStrike.Id, AttackMode.Melee);
    }

    // The standard monster (1) with NaturalBite profiled as a piercing bite of reach 1, the hero (2) at (1,0).
    private static (RulesContext, GameState, string, AttackMode?) NaturalCase()
    {
        var rules = Monsters.WithMonsterProfiles(
            [new MonsterAttackProfile(A, NaturalBite.Id, 0, null, false, new NaturalAttack(DamageType.Piercing, 1))]);
        return (rules, MonsterScene(UnitRank.Standard), NaturalBite.Id, AttackMode.Melee);
    }

    private static GameState MonsterScene(UnitRank rank)
    {
        var monster = Foe(1, 0, 0) with
        {
            Rank = rank,
            Stats = Fixtures.EnemyStats with { Abilities = new Abilities(2, 0, 0, 0, 0, 0) },
            Abilities = [.. new[] { MonsterStrike.Id, NaturalBite.Id }.Order(StringComparer.Ordinal)],
        };
        return InFight(GameState.Create(Open, [monster, Hero(2, 1, 0)], 7), A, B);
    }

    // The paid state the preview reads, built as the preview builds it.
    private static GameState Paid(RulesContext rules, GameState s, string ability)
    {
        var target = new UnitsTarget([B]);
        var view = AbilityUse.View(rules, s, A, ability, target);
        var paid = Resolution.Pay(rules, view, A, rules.Ability(ability)).Next;
        return view.CombatActive ? paid : Resolution.CloseAttack(paid, A);
    }
}
