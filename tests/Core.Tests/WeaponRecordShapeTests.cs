using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-16b-2 Task 7 (plan call 6, lead's calls 1 and 4): the <c>weaponAttack</c> record shape. Its range comes from the
/// weapon, its declared ability is Strength or Dexterity, it may carry stored effects, it always draws, and
/// <see cref="Resolution.Prepare"/> refuses it (plan call 24).
/// </summary>
public class WeaponRecordShapeTests
{
    private const string AbilitiesFile = "abilities/abilities.json";

    private const string Plain =
        """{"id": "test.a", "kind": "atWill", "cost": "attack", "target": {"shape": "single"}, "weaponAttack": true}""";

    [Fact]
    public void Range_under_weaponAttack_is_refused()
    {
        var ex = LoadFails(Abilities(
            """{"id": "test.a", "kind": "atWill", "cost": "attack", "target": {"shape": "single", "range": 1}, "weaponAttack": true}"""));
        Assert.Equal(AbilitiesFile, ex.File);
        Assert.Equal("$.abilities[0].target.range", ex.Field);

        Assert.Equal(new TargetSpec(TargetShape.Single, 0, 1, 0, false), LoadOne(Plain).Target);
    }

    [Fact]
    public void Ability_without_weaponAttack_is_refused()
    {
        var ex = LoadFails(Abilities(
            """{"id": "test.a", "kind": "atWill", "cost": "attack", "target": {"shape": "single", "range": 1}, "ability": "strength"}"""));
        Assert.Equal("$.abilities[0].ability", ex.Field);
        Assert.Equal("$.abilities[0].ability", LoadFails(Abilities(Plain.Replace("true", "false, \"ability\": \"strength\"", StringComparison.Ordinal))).Field);
    }

    [Fact]
    public void A_presence_ability_is_refused()
    {
        var ex = LoadFails(Abilities(Plain.Replace("true", "true, \"ability\": \"presence\"", StringComparison.Ordinal)));
        Assert.Equal("$.abilities[0].ability", ex.Field);
    }

    [Fact]
    public void A_weapon_attack_with_a_stored_effect_loads()
    {
        var set = Load(
            Abilities(Plain.Replace("true", "true, \"effects\": [\"test.fx\"]", StringComparison.Ordinal)),
            Effects("""{"id": "test.fx", "kind": "ability"}"""));
        var a = set.Find<AbilityDefinition>("test.a")!;
        Assert.True(a.WeaponAttack);
        Assert.Equal<AbilityEffect>([new("test.fx")], a.Effects.ToArray());
        Assert.NotNull(RulesContext.Create(set));
    }

    [Fact]
    public void A_dexterity_declaring_weapon_attack_loads()
    {
        var a = LoadOne(Plain.Replace("true", "true, \"ability\": \"dexterity\"", StringComparison.Ordinal));
        Assert.True(a.WeaponAttack);
        Assert.Equal(Ability.Dexterity, a.DeclaredAbility);
        Assert.Null(LoadOne(Plain).DeclaredAbility);
    }

    [Fact]
    public void Prepare_throws_for_a_weapon_attack()
    {
        var set = Load(Abilities(Plain));
        var rules = RulesContext.Create(set);
        var s = GameState.Create(
            GridMap.Parse("...", "..."),
            [Fixtures.U(1, 0, 0), new Unit(new UnitId(2), new GridPos(1, 0), Faction.Enemy, [], Fixtures.EnemyStats, 12)],
            7,
            hero: new UnitId(1));

        var ex = Assert.Throws<InvalidOperationException>(
            () => Resolution.Prepare(rules, s, new UnitId(1), rules.Ability("test.a"), new UnitId(2), 0));
        Assert.Contains("test.a", ex.Message, StringComparison.Ordinal);
        Assert.Contains("WeaponAttack.Plan", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Draws_is_true_for_a_weapon_attack()
    {
        // No resolve and no damage: a plain record would not draw, a weapon attack always rolls.
        var a = LoadOne(Plain);
        Assert.Null(a.Resolve);
        Assert.True(a.Damage.IsEmpty);
        Assert.True(AbilityUse.Draws(a));
        Assert.False(AbilityUse.Draws(a with { WeaponAttack = false }));
    }

    private static AbilityDefinition LoadOne(string record) => Load(Abilities(record)).Find<AbilityDefinition>("test.a")!;

    private static ContentFile Abilities(params string[] records) =>
        new(AbilitiesFile, "{\"abilities\": [" + string.Join(", ", records) + "]}");

    private static ContentFile Effects(params string[] records) =>
        new("effects/effects.json", "{\"effects\": [" + string.Join(", ", records) + "]}");

    private static ContentSet Load(params ContentFile[] files) =>
        ContentLoader.Load(files, [new AbilitiesKind(), new EffectsKind()]);

    private static ContentLoadException LoadFails(params ContentFile[] files) =>
        Assert.Throws<ContentLoadException>(() => Load(files));
}
