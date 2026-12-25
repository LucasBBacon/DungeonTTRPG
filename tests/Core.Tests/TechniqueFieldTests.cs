using Dungeon.Core.AbilityModel;
using Dungeon.Core.Canonical;
using Dungeon.Core.Combat;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;
using Xunit;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Damage = Dungeon.Core.Damage.Damage;

/// <summary>
/// M1-20a-1 Task 1: the ability fields the Vanguard's records need: <c>heal</c> (VG 7.2), a damage part of type
/// <c>weapon</c> (VG 6.5, Hew) and <c>techniquePush</c> (VG 3.3 D1, 8.3, 11). What they do in play is in
/// <see cref="PatchUpTests"/>, <see cref="HewTests"/> and <see cref="PressTests"/>.
/// </summary>
public class TechniqueFieldTests
{
    private const string AbilitiesFile = "abilities/abilities.json";

    private const string Heals =
        """{"id": "test.a", "kind": "limited", "cost": "bonus", "pool": {"id": "pool.a", "count": 1}, "target": {"shape": "self"}, "heal": {"kind": "healRecovery", "permille": 1000}}""";

    private const string Hews =
        """{"id": "test.a", "kind": "limited", "cost": "onHit", "pool": {"id": "pool.a", "count": 1}, "damage": [{"type": "weapon", "dice": "1d4"}]}""";

    private const string Presses =
        """{"id": "test.a", "kind": "limited", "cost": "onHit", "pool": {"id": "pool.a", "count": 1}, "forcedMovement": [{"kind": "push", "squares": 1, "verbSourced": false, "techniquePush": true}]}""";

    [Fact]
    public void A_heal_loads()
    {
        Assert.Equal(new HealSpec(HealKind.HealRecovery, 1000), Load(Heals).Heal);
        Assert.Null(Load(Hews).Heal);
    }

    [Theory]
    [InlineData("\"permille\": 1000", "\"permille\": 0", "heal.permille", "1 to 1000")]
    [InlineData("\"permille\": 1000", "\"permille\": 1001", "heal.permille", "1 to 1000")]
    [InlineData(", \"permille\": 1000", "", "heal.permille", "missing")]
    [InlineData("\"healRecovery\"", "\"heal\"", "heal.kind", "unknown HealKind")]
    [InlineData("{\"shape\": \"self\"}", "{\"shape\": \"single\", \"range\": 1}", "heal", "self target")]
    [InlineData("\"heal\":", "\"damage\": [{\"type\": \"fire\", \"flat\": 1}], \"heal\":", "heal", "no damage and no resolve")]
    [InlineData("\"heal\":", "\"resolve\": {\"save\": \"fortitude\", \"onSuccess\": \"none\"}, \"heal\":", "heal", "no damage and no resolve")]
    public void A_bad_heal_is_refused(string from, string to, string field, string says) => Refused(Heals, from, to, field, says);

    // A code-built definition can carry a kind that no token names; the loader's own parse never reaches the rule.
    [Fact]
    public void A_heal_of_an_undefined_kind_is_refused()
    {
        var ex = Assert.Throws<ContentLoadException>(() => RulesContext.Create(
            ContestKit.LoadEffects(), abilities: [Load(Heals) with { Heal = new HealSpec((HealKind)9, 1000) }]));
        Assert.EndsWith(".heal.kind", ex.Field, StringComparison.Ordinal);
        Assert.Contains("unknown heal kind 9", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_damage_part_of_the_weapons_type_loads() =>
        Assert.Equal<DamagePart>([new DamagePart(default, 1, 4, 0, FromWeapon: true)], Load(Hews).Damage.ToArray());

    // The word means "the weapon that hit": an ability that is no onHit charge has no such weapon.
    [Theory]
    [InlineData("\"cost\": \"onHit\"", "\"cost\": \"action\", \"target\": {\"shape\": \"single\", \"range\": 1}", "damage[0].type", "only an onHit ability")]
    [InlineData("\"weapon\"", "\"weapons\"", "damage[0].type", "unknown DamageType")]
    [InlineData(", \"dice\": \"1d4\"", "", "damage[0]", "has dice, a flat amount, or both")]
    public void A_bad_weapon_part_is_refused(string from, string to, string field, string says) => Refused(Hews, from, to, field, says);

    [Fact]
    public void An_unresolved_weapon_part_is_never_rolled()
    {
        var s = GameState.Create(GridMap.Parse("..."), [Fixtures.U(1, 0, 0)], 1);
        var ex = Assert.Throws<ArgumentException>(
            () => Damage.Roll(s, [new DamagePart(DamageType.Fire, 1, 4, 0), new DamagePart(default, 1, 4, 0, FromWeapon: true)], crit: false));
        Assert.Contains("index 1", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_Technique_push_loads()
    {
        Assert.Equal<ForcedPart>([new ForcedPart(ForcedKind.Push, 1, false, TechniquePush: true)], Load(Presses).ForcedMovement.ToArray());
        Assert.False(Assert.Single(Load(Presses.Replace(", \"techniquePush\": true", "", StringComparison.Ordinal)).ForcedMovement).TechniquePush);
    }

    [Theory]
    [InlineData("\"verbSourced\": false", "\"verbSourced\": true")]
    [InlineData("\"kind\": \"push\"", "\"kind\": \"pull\"")]
    [InlineData("\"cost\": \"onHit\"", "\"cost\": \"action\", \"target\": {\"shape\": \"single\", \"range\": 1}")]
    public void A_bad_Technique_push_is_refused(string from, string to) =>
        Refused(Presses, from, to, "forcedMovement[0].techniquePush", "a Technique's push");

    [Fact]
    public void Each_new_field_is_in_the_canonical_bytes()
    {
        var heals = Load(Heals);
        var hews = Load(Hews);
        var presses = Load(Presses);
        Assert.NotEqual(Digest.Of(heals), Digest.Of(heals with { Heal = null }));
        Assert.NotEqual(Digest.Of(heals), Digest.Of(heals with { Heal = new HealSpec(HealKind.HealRecovery, 500) }));
        Assert.NotEqual(Digest.Of(hews), Digest.Of(hews with { Damage = [new DamagePart(default, 1, 4, 0)] }));
        Assert.NotEqual(Digest.Of(presses), Digest.Of(presses with { ForcedMovement = [new ForcedPart(ForcedKind.Push, 1, false)] }));
    }

    private static AbilityDefinition Load(string record) =>
        ContentLoader.Load([new ContentFile(AbilitiesFile, "{\"abilities\": [" + record + "]}")], [new AbilitiesKind()])
            .Find<AbilityDefinition>("test.a")!;

    private static void Refused(string record, string from, string to, string field, string says)
    {
        Assert.Contains(from, record, StringComparison.Ordinal);
        var ex = Assert.Throws<ContentLoadException>(() => Load(record.Replace(from, to, StringComparison.Ordinal)));
        Assert.Equal("$.abilities[0]." + field, ex.Field);
        Assert.Contains(says, ex.Message, StringComparison.Ordinal);
    }
}
