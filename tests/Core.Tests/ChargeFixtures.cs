using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;

namespace Dungeon.Core.Tests;

/// <summary>
/// The M1-16e-3 charge fixture items (Task 3 onward): content edits that add a weapon notable for each charge property
/// no shipped record holds where a test needs it (Thunderous on a warhammer, Keep Back, Forestroke, Quickdraw), a
/// converted dagger for <c>QuickdrawTypeConflict</c>, the M1-16e-4 movement notables (Kiter's Step on a light crossbow;
/// Lunging on a dagger, a rapier and a handaxe), and a fixture charge property, <see cref="MarkProperty"/>, whose
/// granted ability <see cref="MarkAbility"/> applies <see cref="WeaponFixtures.TraitMarkId"/>. <see cref="Edits"/> adds
/// all of them, so <see cref="Rules"/> and <see cref="RulesWith"/> hold them, with <see cref="SignatureFixtures.Edits"/>.
/// </summary>
internal static class ChargeFixtures
{
    /// <summary>An uncommon warhammer notable holding Thunderous.</summary>
    public const string ThunderousWarhammer = "item.weapon.test_thunderous_warhammer";

    /// <summary>A rare warhammer notable holding Heavy Push and Thunderous (M1-16e-3 Task 7: value 3).</summary>
    public const string HeavyThunderousWarhammer = "item.weapon.test_heavy_thunderous_warhammer";

    /// <summary>
    /// A rare warhammer notable holding Driving and Thunderous (M1-16e-3 Task 7, Review Focus 2: a declined Push with a
    /// taken Thunderous raises no Driving step).
    /// </summary>
    public const string DrivingThunderousWarhammer = "item.weapon.test_driving_thunderous_warhammer";

    /// <summary>A common pike notable holding Keep Back.</summary>
    public const string KeepBackPike = "item.weapon.test_keep_back_pike";

    /// <summary>An uncommon pike notable holding Short Grip and Keep Back.</summary>
    public const string KeepBackShortGripPike = "item.weapon.test_keep_back_short_pike";

    /// <summary>A common dagger notable holding Forestroke (<see cref="PropertyRules.ForestrokeId"/>).</summary>
    public const string ForestrokeDagger = "item.weapon.test_forestroke_dagger";

    /// <summary>A common pike notable holding Forestroke.</summary>
    public const string ForestrokePike = "item.weapon.test_forestroke_pike";

    /// <summary>A common dagger notable holding Quickdraw (<see cref="PropertyRules.QuickdrawId"/>).</summary>
    public const string QuickdrawDagger = "item.weapon.test_quickdraw_dagger";

    /// <summary>A common dagger notable holding Converted (bludgeoning), a <c>type</c> property.</summary>
    public const string ConvertedDagger = "item.weapon.test_converted_dagger";

    /// <summary>
    /// The fixture charge property: <c>weaponMinor</c>, value 1, test <c>[charge]</c>, no effect kinds, a <c>rest</c>
    /// pool of 2 uses, granting <see cref="MarkAbility"/>.
    /// </summary>
    public const string MarkProperty = "prop.test_mark_charge";

    /// <summary>The fixture granted ability: <c>limited</c>, <c>onHit</c>, applying <see cref="WeaponFixtures.TraitMarkId"/>.</summary>
    public const string MarkAbility = "ability.item.test_mark";

    /// <summary>A common dagger notable holding <see cref="MarkProperty"/>.</summary>
    public const string MarkDagger = "item.weapon.test_mark_dagger";

    /// <summary>A common handaxe notable holding <see cref="MarkProperty"/> (the handaxe's verb is Cleave).</summary>
    public const string MarkHandaxe = "item.weapon.test_mark_handaxe";

    /// <summary>A common light crossbow notable holding Kiter's Step (<see cref="PropertyRules.KitersStepId"/>; M1-16e-4).</summary>
    public const string KitersCrossbow = "item.weapon.test_kiters_crossbow";

    /// <summary>A common dagger notable holding Lunging (<see cref="PropertyRules.LungingId"/>; M1-16e-4).</summary>
    public const string LungingDagger = "item.weapon.test_lunging_dagger";

    /// <summary>A common rapier notable holding Lunging (the rapier's verb is Lunge; M1-16e-4).</summary>
    public const string LungingRapier = "item.weapon.test_lunging_rapier";

    /// <summary>A common handaxe notable holding Lunging (the handaxe's verb is Cleave; M1-16e-4).</summary>
    public const string LungingHandaxe = "item.weapon.test_lunging_handaxe";

    private const string Abilities = "abilities/abilities.json";

    /// <summary>
    /// The edits that add <see cref="MarkProperty"/> (with its strings), <see cref="MarkAbility"/> (one line, in ordinal
    /// place in <c>abilities/abilities.json</c>) and every charge fixture item (each with its name string).
    /// </summary>
    public static (string File, Func<string, string> Edit)[] Edits =>
    [
        .. PropertyFixtures.Property(
            $"{{\"id\": \"{MarkProperty}\", \"table\": \"weaponMinor\", \"value\": 1, \"wave\": \"M1\", \"test\": [\"charge\"], "
            + $"\"effectKinds\": [], \"pool\": {{\"refill\": \"rest\", \"uses\": 2}}, \"grants\": {{\"ability\": \"{MarkAbility}\"}}}}",
            "Test Mark Charge"),
        (Abilities, text => PropertyFixtures.InsertOrdinal(
            text,
            "id",
            MarkAbility,
            $"{{\"id\": \"{MarkAbility}\", \"kind\": \"limited\", \"cost\": \"onHit\", \"effects\": [\"{WeaponFixtures.TraitMarkId}\"]}}")),
        .. PropertyFixtures.Notable(ThunderousWarhammer, "item.weapon.warhammer", "uncommon", "prop.thunderous"),
        .. PropertyFixtures.Notable(HeavyThunderousWarhammer, "item.weapon.warhammer", "rare", "prop.heavy_push", "prop.thunderous"),
        .. PropertyFixtures.Notable(
            DrivingThunderousWarhammer, "item.weapon.warhammer", "rare", PropertyRules.DrivingId, "prop.thunderous"),
        .. PropertyFixtures.Notable(KeepBackPike, "item.weapon.pike", "common", "prop.keep_back"),
        .. PropertyFixtures.Notable(KeepBackShortGripPike, "item.weapon.pike", "uncommon", PropertyRules.ShortGripId, "prop.keep_back"),
        .. PropertyFixtures.Notable(ForestrokeDagger, "item.weapon.dagger", "common", PropertyRules.ForestrokeId),
        .. PropertyFixtures.Notable(ForestrokePike, "item.weapon.pike", "common", PropertyRules.ForestrokeId),
        .. PropertyFixtures.Notable(QuickdrawDagger, "item.weapon.dagger", "common", PropertyRules.QuickdrawId),
        .. PropertyFixtures.Notable(ConvertedDagger, "item.weapon.dagger", "common", "prop.converted_bludgeoning"),
        .. PropertyFixtures.Notable(MarkDagger, "item.weapon.dagger", "common", MarkProperty),
        .. PropertyFixtures.Notable(MarkHandaxe, "item.weapon.handaxe", "common", MarkProperty),
        .. PropertyFixtures.Notable(KitersCrossbow, "item.weapon.light_crossbow", "common", PropertyRules.KitersStepId),
        .. PropertyFixtures.Notable(LungingDagger, "item.weapon.dagger", "common", PropertyRules.LungingId),
        .. PropertyFixtures.Notable(LungingRapier, "item.weapon.rapier", "common", PropertyRules.LungingId),
        .. PropertyFixtures.Notable(LungingHandaxe, "item.weapon.handaxe", "common", PropertyRules.LungingId),
    ];

    /// <summary>
    /// As <see cref="SignatureFixtures.Rules"/>, with <see cref="Edits"/>: the repository content, the signature and charge
    /// fixture items, and <see cref="WeaponFixtures.EffectRecords"/> with <paramref name="effects"/> as the effects file.
    /// </summary>
    public static RulesContext Rules(params string[] effects) =>
        RulesContext.Create(
            ItemFixtures.RepositoryWith([.. SignatureFixtures.Edits, .. Edits, WeaponFixtures.EffectsEdit(effects)]),
            pools: AbilityFixtures.PoolTable,
            items: [.. ItemFixtures.All, WeaponFixtures.Wand]);

    /// <summary>
    /// <paramref name="s"/> after <paramref name="times"/> spends of <paramref name="propertyId"/>'s pool on item
    /// <paramref name="item"/>, held by <paramref name="unit"/> (<see cref="ItemPools.Spend"/>, folded): a scene's
    /// starting spends, so it checks no legality (<see cref="ItemPools.CheckSpend"/> is the emitter's).
    /// </summary>
    public static GameState Spend(GameState s, UnitId unit, int item, string propertyId, int times = 1)
    {
        for (var i = 0; i < times; i++)
        {
            s = ItemPools.Spend(s, unit, item, propertyId).Next;
        }

        return s;
    }

    /// <summary>As <see cref="Rules"/>, with <paramref name="extra"/> abilities (as <see cref="SignatureFixtures.RulesWith"/>).</summary>
    public static RulesContext RulesWith(ImmutableArray<AbilityDefinition> extra, params string[] effects) =>
        RulesContext.Create(
            ItemFixtures.RepositoryWith([.. SignatureFixtures.Edits, .. Edits, WeaponFixtures.EffectsEdit(effects)]),
            pools: AbilityFixtures.PoolTable,
            abilities: extra,
            items: [.. ItemFixtures.All, WeaponFixtures.Wand]);
}
