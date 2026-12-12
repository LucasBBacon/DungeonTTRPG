using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;

namespace Dungeon.Core.Tests;

/// <summary>
/// The M1-16e-2 signature fixture items (Task 8 onward): content edits that add a common weapon notable for each
/// signature no shipped record holds (Paired Throw, Short Grip, Driving; lead's call 18). <see cref="Edits"/> adds every
/// fixture item, so <see cref="Rules"/>, <see cref="RulesWith"/> and <c>WeaponPreviewTests.Base</c> all hold them.
/// </summary>
internal static class SignatureFixtures
{
    /// <summary>A common dagger notable holding Paired Throw (<see cref="PropertyRules.PairedThrowId"/>).</summary>
    public const string PairedDagger = "item.weapon.test_paired_dagger";

    /// <summary>A common pike notable holding Short Grip (<see cref="PropertyRules.ShortGripId"/>; M1-16e-2 Task 9).</summary>
    public const string ShortGripPike = "item.weapon.test_short_grip_pike";

    /// <summary>
    /// An uncommon pike notable holding Long Haft and Short Grip (M1-16e-2 Task 9; Review Focus 5): it reaches 2 to 3 and
    /// thrusts at 1.
    /// </summary>
    public const string LongHaftShortGripPike = "item.weapon.test_long_short_pike";

    /// <summary>
    /// The edits that add every signature fixture item to <c>items/items.json</c>, each with its name string. Later tasks
    /// append to it.
    /// </summary>
    public static (string File, Func<string, string> Edit)[] Edits =>
    [
        .. PropertyFixtures.Notable(PairedDagger, "item.weapon.dagger", "common", PropertyRules.PairedThrowId),
        .. PropertyFixtures.Notable(ShortGripPike, "item.weapon.pike", "common", PropertyRules.ShortGripId),
        .. PropertyFixtures.Notable(LongHaftShortGripPike, "item.weapon.pike", "uncommon", "prop.long_haft", PropertyRules.ShortGripId),
    ];

    /// <summary>
    /// As <see cref="WeaponFixtures.Rules"/>, with <see cref="Edits"/>: the repository content, the fixture items, and
    /// <see cref="WeaponFixtures.EffectRecords"/> with <paramref name="effects"/> as the effects file.
    /// </summary>
    public static RulesContext Rules(params string[] effects) =>
        RulesContext.Create(
            ItemFixtures.RepositoryWith([.. Edits, WeaponFixtures.EffectsEdit(effects)]),
            pools: AbilityFixtures.PoolTable,
            items: [.. ItemFixtures.All, WeaponFixtures.Wand]);

    /// <summary>As <see cref="Rules"/>, with <paramref name="extra"/> abilities (as <see cref="WeaponFixtures.RulesWith"/>).</summary>
    public static RulesContext RulesWith(ImmutableArray<AbilityDefinition> extra, params string[] effects) =>
        RulesContext.Create(
            ItemFixtures.RepositoryWith([.. Edits, WeaponFixtures.EffectsEdit(effects)]),
            pools: AbilityFixtures.PoolTable,
            abilities: extra,
            items: [.. ItemFixtures.All, WeaponFixtures.Wand]);
}
