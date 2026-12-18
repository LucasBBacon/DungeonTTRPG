namespace Dungeon.Core.Tests;

/// <summary>M1-17d-2: fixtures shared by the armour and shield tests.</summary>
internal static class ArmourFixtures
{
    /// <summary>
    /// The repository shield family at the heavy Strength class (threshold 1, <c>items/armour.json</c>
    /// <c>strengthByClass</c>), so Strength 0 strains a shield: no M1 shield is ever Strained.
    /// </summary>
    internal static (string File, Func<string, string> Edit) HeavyShieldEdit => (
        "items/families.json",
        t => t.Replace(
            "\"id\": \"family.shield\", \"category\": \"shield\", \"wave\": \"M1\", \"strengthClass\": \"none\"",
            "\"id\": \"family.shield\", \"category\": \"shield\", \"wave\": \"M1\", \"strengthClass\": \"heavy\"",
            StringComparison.Ordinal));
}
