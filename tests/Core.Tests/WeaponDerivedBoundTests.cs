using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-16b-2 final review RC-1 (plan call 8, lead's call 4, WA-53): the load-time derived-part bound is a true worst case,
/// so <c>WeaponAttack.Plan</c> never throws "builds unpreviewable parts" on an ability the rules hold. The stored parts are
/// checked behind every part 0 this context's weapons, improvised dice, unarmed strike and monster profiles can build, at
/// either extreme flat, with every Exploit die count the tuning gives. The two counter-examples below loaded at bf40f74
/// (behind the old <c>[20d12 + 9999, 20d12]</c> stand-ins) and then threw at build.
/// </summary>
public class WeaponDerivedBoundTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);

    private const string Id = "test.rc1";
    private const string Rapier = "item.weapon.rapier";
    private const string RecordField = "$.abilities[" + Id + "].damage";

    private static readonly GridMap Open = GridMap.Parse(
        "........",
        "........");

    // Counter-example 1: behind a Dexterity 1d8 finesse wielder with Strength -1 at advantage, Exploit unspent, the plan is
    // [1d8-1, 1d8, 3d20-1, 4d5-1].
    private static readonly AbilityDefinition Example1 =
        Record(Id, null, new DamagePart(DamageType.Fire, 3, 20, -1), new DamagePart(DamageType.Fire, 4, 5, -1));

    // Counter-example 2: behind a 1d12-1 wielder with a 1-die Exploit, the plan is [1d12-1, 1d12, 1d8-1, 1d12-1, 1d12-1].
    private static readonly AbilityDefinition Example2 = Record(
        Id, null, new DamagePart(DamageType.Fire, 1, 8, -1), new DamagePart(DamageType.Fire, 1, 12, -1), new DamagePart(DamageType.Fire, 1, 12, -1));

    // A realistic record: small stored riders.
    private static readonly AbilityDefinition Realistic =
        Record(Id, null, new DamagePart(DamageType.Fire, 1, 6, 0), new DamagePart(DamageType.Cold, 1, 4, 2));

    // The repository with the rapier made a 1d12 finesse weapon: the 1d12-1 Dexterity wielder of counter-example 2,
    // which no M1 record is.
    private static ContentSet FinesseD12() =>
        ItemFixtures.RepositoryWith(
            ("items/items.json", t => t.Replace(
                "\"dice\": [\"1d8\"], \"damageType\": \"piercing\", \"hands\": \"oneHanded\", \"finesse\": true",
                "\"dice\": [\"1d12\"], \"damageType\": \"piercing\", \"hands\": \"oneHanded\", \"finesse\": true")),
            ("effects/effects.json", _ => "{\"effects\": [" + string.Join(", ", EffectRecords()) + "]}"));

    // Content with no items and no families: the derived part 0 is the unarmed strike's, unless a profile adds dice.
    private static ContentSet Bare() => ContentLoader.Load([], [new AbilitiesKind(), new EffectsKind()]);

    private static AbilityDefinition Record(string id, Ability? declared, params DamagePart[] stored) =>
        new(AbilityFixtures.File, id, AbilityKind.AtWill, new AbilityCost(CostKind.Attack), null,
            new TargetSpec(TargetShape.Single, 0, 1, 0, false), null, [.. stored], [], null,
            CombatOnly: true, WeaponAttack: true, DeclaredAbility: declared);

    // The hero (Strength str, Dexterity dex, level) holding the record, with the rapier or item, Keen (advantage), in a
    // fight with the foe at distance; Exploit unspent.
    private static GameState Scene(RulesContext rules, string? item, int str, int dex, int level, int distance)
    {
        var hero = Hero(1, 0, 0, str, dex, level);
        hero = hero with { Abilities = [.. hero.Abilities.Append(Id).Order(StringComparer.Ordinal)] };
        var s = GameState.Create(Open, [hero, ToughFoe(2, distance, 0)], 1);
        s = item is null ? s : Arm(rules, s, H, item);
        return InFight(Give(s, H, KeenId), H, F);
    }

    [Fact]
    public void Counter_example_1_is_refused_at_load()
    {
        var ex = Assert.Throws<ContentLoadException>(() => RulesWith([Example1]));
        Assert.Equal(AbilityFixtures.File, ex.File);
        Assert.Equal(RecordField, ex.Field);
    }

    [Fact]
    public void Counter_example_2_is_refused_at_load()
    {
        var ex = Assert.Throws<ContentLoadException>(() => RulesWith([Example2], FinesseD12()));
        Assert.Equal(AbilityFixtures.File, ex.File);
        Assert.Equal(RecordField, ex.Field);
    }

    [Fact]
    public void The_counter_examples_plans_are_unpreviewable()
    {
        // Regression pin (green at bf40f74): the parts Plan built for each counter-example, which it then refused.
        Assert.NotNull(AbilityUse.CheckPreviewable(
            [new DamagePart(DamageType.Piercing, 1, 8, -1), new DamagePart(DamageType.Piercing, 1, 8, 0), .. Example1.Damage]));
        Assert.NotNull(AbilityUse.CheckPreviewable(
            [new DamagePart(DamageType.Piercing, 1, 12, -1), new DamagePart(DamageType.Piercing, 1, 12, 0), .. Example2.Damage]));
    }

    [Fact]
    public void A_realistic_record_loads_and_builds_for_every_shipped_weapon_at_its_worst()
    {
        var weapons = ItemFixtures.Repository().All<ItemDefinition>().Select(i => i.Id)
            .Where(id => id.StartsWith("item.weapon.", StringComparison.Ordinal)).Order(StringComparer.Ordinal).ToArray();

        // M1-16e-1 Task 6: the notables. 15 mundane weapons and 12 notables.
        Assert.Equal(27, weapons.Length);

        int built = 0;
        int exploited = 0;
        foreach (var record in new[] { Realistic, Realistic with { DeclaredAbility = Ability.Dexterity }, Realistic with { DeclaredAbility = Ability.Strength } })
        {
            var rules = RulesWith([record]);
            foreach (string? item in weapons.Append(null))
            {
                foreach (var mode in Enum.GetValues<AttackMode>())
                {
                    foreach (int level in new[] { 1, 5, 9 })
                    {
                        foreach (int distance in new[] { 1, 2, 3 })
                        {
                            // Strength -3 gives part 0 its lowest flat; Dexterity +5 makes Dexterity the choice.
                            var s = Scene(rules, item, -3, 5, level, distance);
                            var preview = AbilityUse.Preview(rules, s, H, Id, new UnitsTarget([F]), mode);
                            if (preview.Error != CommandError.None)
                            {
                                continue;
                            }

                            built++;
                            var attack = preview.Targets[0].Attack!;
                            exploited += attack.ExploitDice > 0 ? 1 : 0;
                            Assert.Null(AbilityUse.CheckPreviewable(preview.Targets[0].Parts));
                        }
                    }
                }
            }
        }

        Assert.True(built > 0);
        Assert.True(exploited > 0);
    }

    [Fact]
    public void A_monster_profile_adds_its_row_dice_to_the_bound()
    {
        // Behind the unarmed strike alone the stored parts fit; behind a natural attack's 1d12 they do not.
        var natural = Record("natural.test_rc1", null, new DamagePart(DamageType.Fire, 4, 5, -1), new DamagePart(DamageType.Fire, 1, 3, 0));
        var rules = RulesContext.Create(Bare(), abilities: [natural]);
        var profile = new MonsterAttackProfile(H, natural.Id, 0, null, false, new NaturalAttack(DamageType.Piercing, 1));

        var ex = Assert.Throws<ArgumentException>(() => rules.WithMonsterProfiles([profile]));
        Assert.Contains(natural.Id, ex.Message);

        // With the row die capped at d4 the profile fits.
        var small = rules.WithWeaponsTuning(rules.Weapons with { MonsterRowDie = [new RowDie(0, 4)] });
        Assert.NotNull(small.WithMonsterProfiles([profile]));
    }

    [Fact]
    public void A_tuning_change_rechecks_the_bound()
    {
        var natural = Record("natural.test_rc1", null, new DamagePart(DamageType.Fire, 4, 5, -1), new DamagePart(DamageType.Fire, 1, 3, 0));
        var profile = new MonsterAttackProfile(H, natural.Id, 0, null, false, new NaturalAttack(DamageType.Piercing, 1));
        var small = RulesContext.Create(Bare(), abilities: [natural])
            .WithWeaponsTuning(WeaponsTuning.Default with { MonsterRowDie = [new RowDie(0, 4)] })
            .WithMonsterProfiles([profile]);

        var ex = Assert.Throws<ArgumentException>(() => small.WithWeaponsTuning(WeaponsTuning.Default));
        Assert.Contains(natural.Id, ex.Message);
    }
}
