using System.Collections.Immutable;
using Dungeon.Core.Canonical;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Sim.Tools;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// The weapon tuning, <c>items/weapons.json</c> (M1-16a Task 2, plan call 5): the W 20.2 values, the load refusals, the
/// three lookups and the rules-context default. Every refusal names its file and JSON path (MAIN 6.5).
/// </summary>
public class WeaponsTuningTests
{
    private const string WeaponsJson =
        """
        { "exploitDiceByBand": [1, 2, 3],
          "precisionLaunchers": { "enabled": false, "byBand": [1, 2, 3] },
          "monsterRowDie": { "0": "d4", "2": "d6", "4": "d8", "7": "d10", "10": "d12" },
          "strengthByClass": { "heavy": 1, "longbow": 0, "none": null },
          "forcedMoveCapPerHit": 3, "reachMax": 3, "hookShiftSteps": 2,
          "altDamageTypeFamiliesMax": 2, "notchedRepairDifficulty": 13,
          "validation": { "exploitAdvantageRatePermille": 250,
                          "exploitAdvantageRateSelfPermille": 1000,
                          "secondTargetRatePermille": { "verb.skewer": 300, "verb.cleave": 400 } } }
        """;

    // --- The file ---

    [Fact]
    public void The_repository_weapons_file_loads_with_the_W_20_2_values()
    {
        var t = ItemFixtures.Repository().Find<WeaponsTuning>(WeaponsTuning.RecordId)!;

        Assert.Equal((WeaponsKind.File, "weapons"), (t.File, t.Id));
        Assert.Equal([1, 2, 3], t.ExploitDiceByBand.ToArray());
        Assert.False(t.PrecisionEnabled);
        Assert.Equal([1, 2, 3], t.PrecisionByBand.ToArray());
        Assert.Equal(
            [(0, 4), (2, 6), (4, 8), (7, 10), (10, 12)],
            t.MonsterRowDie.Select(r => (r.FromLevel, r.Sides)).ToArray());
        Assert.Equal((1, 0), (t.StrengthHeavy, t.StrengthLongbow));
        Assert.Equal((3, 3, 2, 2, 13), (t.ForcedMoveCapPerHit, t.ReachMax, t.HookShiftSteps, t.AltDamageTypeFamiliesMax, t.NotchedRepairDifficulty));
        Assert.Equal((250, 1000), (t.ExploitAdvantageRatePermille, t.ExploitAdvantageRateSelfPermille));
        Assert.Equal(
            [("verb.cleave", 400), ("verb.skewer", 300)],
            t.SecondTargetRatePermille.Select(r => (r.Verb, r.Permille)).ToArray());

        // The default holds the same values: the canonical bytes are equal.
        Assert.Equal(CanonicalWriter.Serialize(WeaponsTuning.Default), CanonicalWriter.Serialize(t));
        Assert.Equal(CanonicalWriter.Serialize(t), CanonicalWriter.Serialize(Load(WeaponsJson)));
        Assert.Equal(CanonicalWriter.Serialize(t), CanonicalWriter.Serialize(ItemFixtures.Rules().Weapons));
    }

    [Theory]
    [InlineData("\"reachMax\": 3, ", "", "$.reachMax")]
    [InlineData("\"reachMax\": 3, ", "\"reachMax\": 3, \"extra\": 1, ", "$.extra")]
    [InlineData("\"exploitDiceByBand\": [1, 2, 3]", "\"exploitDiceByBand\": [1, 2]", "$.exploitDiceByBand")]
    [InlineData("\"exploitDiceByBand\": [1, 2, 3]", "\"exploitDiceByBand\": [1, 2, 21]", "$.exploitDiceByBand")]
    [InlineData("\"byBand\": [1, 2, 3]", "\"byBand\": [1, 2, 4]", "$.precisionLaunchers.byBand")]
    [InlineData("\"exploitDiceByBand\": [1, 2, 3]", "\"exploitDiceByBand\": [0, 2, 3]", "$.exploitDiceByBand")]
    [InlineData("\"byBand\": [1, 2, 3]", "\"byBand\": [1, 2, 3, 4]", "$.precisionLaunchers.byBand")]
    [InlineData("\"enabled\": false", "\"enabled\": true", "$.precisionLaunchers.enabled")]
    [InlineData("\"enabled\": false, ", "", "$.precisionLaunchers.enabled")]
    [InlineData("\"0\": \"d4\"", "\"1\": \"d4\"", "$.monsterRowDie")]
    [InlineData("\"0\": \"d4\"", "\"00\": \"d4\"", "$.monsterRowDie.00")]
    [InlineData("\"2\": \"d6\"", "\"2\": \"d7\"", "$.monsterRowDie.2")]
    [InlineData("\"2\": \"d6\"", "\"2\": 6", "$.monsterRowDie.2")]
    [InlineData("\"2\": \"d6\"", "\"x\": \"d6\"", "$.monsterRowDie.x")]
    [InlineData("\"4\": \"d8\"", "\"4\": \"d4\"", "$.monsterRowDie.4")]
    [InlineData("\"7\": \"d10\"", "\"3\": \"d10\"", "$.monsterRowDie.3")]
    [InlineData("\"none\": null", "\"none\": 0", "$.strengthByClass.none")]
    [InlineData("\"longbow\": 0, ", "", "$.strengthByClass.longbow")]
    [InlineData(", \"none\": null", "", "$.strengthByClass.none")]
    [InlineData("\"heavy\": 1", "\"heavy\": null", "$.strengthByClass.heavy")]
    [InlineData("\"none\": null", "\"none\": null, \"shield\": 2", "$.strengthByClass.shield")]
    [InlineData("\"reachMax\": 3", "\"reachMax\": 0", "$.reachMax")]
    [InlineData("\"forcedMoveCapPerHit\": 3", "\"forcedMoveCapPerHit\": 0", "$.forcedMoveCapPerHit")]
    [InlineData("\"hookShiftSteps\": 2", "\"hookShiftSteps\": 0", "$.hookShiftSteps")]
    [InlineData("\"notchedRepairDifficulty\": 13", "\"notchedRepairDifficulty\": 0", "$.notchedRepairDifficulty")]
    [InlineData("\"altDamageTypeFamiliesMax\": 2", "\"altDamageTypeFamiliesMax\": -1", "$.altDamageTypeFamiliesMax")]
    [InlineData("\"exploitAdvantageRatePermille\": 250", "\"exploitAdvantageRatePermille\": 1001", "$.validation.exploitAdvantageRatePermille")]
    [InlineData("\"exploitAdvantageRateSelfPermille\": 1000", "\"exploitAdvantageRateSelfPermille\": -1", "$.validation.exploitAdvantageRateSelfPermille")]
    [InlineData("\"verb.skewer\": 300", "\"verb.skewer\": 1001", "$.validation.secondTargetRatePermille.verb.skewer")]
    [InlineData("\"verb.skewer\": 300", "\"verb.skewer\": \"300\"", "$.validation.secondTargetRatePermille.verb.skewer")]
    public void Weapons_file_refusals(string from, string to, string field)
    {
        string text = WeaponsJson.Replace(from, to, StringComparison.Ordinal);
        Assert.NotEqual(WeaponsJson, text);

        var ex = Assert.Throws<ContentLoadException>(() => Load(text));

        Assert.Equal((WeaponsKind.File, field), (ex.File, ex.Field));
        if (field == "$.precisionLaunchers.enabled" && to.Contains("true", StringComparison.Ordinal))
        {
            Assert.Contains("changes only through the W 6.5 gate", ex.Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Exploit_band_above_20_is_refused()
    {
        var ex = Assert.Throws<ContentLoadException>(
            () => Load(WeaponsJson.Replace("\"exploitDiceByBand\": [1, 2, 3]", "\"exploitDiceByBand\": [1, 2, 21]", StringComparison.Ordinal)));

        Assert.Contains("at most 20", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Precision_band_above_the_cap_is_refused()
    {
        var ex = Assert.Throws<ContentLoadException>(
            () => Load(WeaponsJson.Replace("\"byBand\": [1, 2, 3]", "\"byBand\": [1, 2, 4]", StringComparison.Ordinal)));

        Assert.Contains("at most [1, 2, 3]", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Precision_bands_at_or_below_the_cap_load()
    {
        var t = Load(WeaponsJson.Replace("\"byBand\": [1, 2, 3]", "\"byBand\": [1, 1, 1]", StringComparison.Ordinal));

        Assert.Equal([1, 1, 1], t.PrecisionByBand.ToArray());
    }

    [Fact]
    public void Exploit_bands_of_20_load()
    {
        var t = Load(WeaponsJson.Replace("\"exploitDiceByBand\": [1, 2, 3]", "\"exploitDiceByBand\": [20, 20, 20]", StringComparison.Ordinal));

        Assert.Equal([20, 20, 20], t.ExploitDiceByBand.ToArray());
    }

    [Fact]
    public void Strength_by_class_keys_may_come_in_any_order()
    {
        string text = WeaponsJson.Replace(
            "{ \"heavy\": 1, \"longbow\": 0, \"none\": null }", "{ \"none\": null, \"longbow\": 0, \"heavy\": 1 }", StringComparison.Ordinal);
        Assert.NotEqual(WeaponsJson, text);

        Assert.Equal(CanonicalWriter.Serialize(WeaponsTuning.Default), CanonicalWriter.Serialize(Load(text)));
    }

    // --- The canonical bytes ---

    [Fact]
    public void Every_field_is_in_the_canonical_bytes()
    {
        var d = WeaponsTuning.Default;
        WeaponsTuning[] changed =
        [
            d with { ExploitDiceByBand = [1, 2, 4] },
            d with { PrecisionEnabled = true },
            d with { PrecisionByBand = [1, 2, 4] },
            d with { MonsterRowDie = [new(0, 4), new(2, 6), new(4, 8), new(7, 10), new(11, 12)] },
            d with { MonsterRowDie = [new(0, 4), new(2, 6), new(4, 8), new(7, 10), new(10, 10)] },
            d with { StrengthHeavy = 2 },
            d with { StrengthLongbow = 1 },
            d with { ForcedMoveCapPerHit = 4 },
            d with { ReachMax = 4 },
            d with { HookShiftSteps = 3 },
            d with { AltDamageTypeFamiliesMax = 3 },
            d with { NotchedRepairDifficulty = 14 },
            d with { ExploitAdvantageRatePermille = 251 },
            d with { ExploitAdvantageRateSelfPermille = 999 },
            d with { SecondTargetRatePermille = [new("verb.cleave", 401), new("verb.skewer", 300)] },
            d with { SecondTargetRatePermille = [new("verb.cleave", 400), new("verb.skewes", 300)] },
        ];

        byte[] bytes = CanonicalWriter.Serialize(d);
        Assert.All(changed, c => Assert.NotEqual(bytes, CanonicalWriter.Serialize(c)));
    }

    // --- The lookups ---

    [Fact]
    public void Threshold_by_class()
    {
        var d = WeaponsTuning.Default;

        Assert.Equal(1, d.Threshold(WeaponStrengthClass.Heavy));
        Assert.Equal(0, d.Threshold(WeaponStrengthClass.Longbow));
        Assert.Null(d.Threshold(WeaponStrengthClass.None));
    }

    [Theory]
    [InlineData(0, 4)]
    [InlineData(1, 4)]
    [InlineData(2, 6)]
    [InlineData(3, 6)]
    [InlineData(4, 8)]
    [InlineData(6, 8)]
    [InlineData(7, 10)]
    [InlineData(9, 10)]
    [InlineData(10, 12)]
    [InlineData(12, 12)]
    [InlineData(20, 12)]
    public void RowDieSides_by_level(int level, int sides) =>
        Assert.Equal(sides, WeaponsTuning.Default.RowDieSides(level));

    [Fact]
    public void RowDieSides_refuses_a_negative_level() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => WeaponsTuning.Default.RowDieSides(-1));

    [Theory]
    [InlineData(0, 1)]
    [InlineData(4, 1)]
    [InlineData(5, 2)]
    [InlineData(8, 2)]
    [InlineData(9, 3)]
    [InlineData(12, 3)]
    public void ExploitDiceAt_by_level(int level, int dice) =>
        Assert.Equal(dice, WeaponsTuning.Default.ExploitDiceAt(level));

    [Theory]
    [InlineData(-1)]
    [InlineData(13)]
    public void ExploitDiceAt_refuses_a_level_outside_0_to_12(int level) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => WeaponsTuning.Default.ExploitDiceAt(level));

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(12)]
    public void PrecisionAt_is_0_while_disabled(int level) =>
        Assert.Equal(0, WeaponsTuning.Default.PrecisionAt(level));

    [Theory]
    [InlineData(-1)]
    [InlineData(13)]
    public void PrecisionAt_refuses_a_level_outside_0_to_12_even_while_disabled(int level) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => WeaponsTuning.Default.PrecisionAt(level));

    [Theory]
    [InlineData(0, 1)]
    [InlineData(4, 1)]
    [InlineData(5, 2)]
    [InlineData(8, 2)]
    [InlineData(9, 3)]
    [InlineData(12, 3)]
    public void PrecisionAt_reads_the_band_when_enabled(int level, int expected)
    {
        var on = WeaponsTuning.Default with { PrecisionEnabled = true };

        Assert.Equal(expected, on.PrecisionAt(level));
    }

    // --- The rules context and the kind ---

    [Fact]
    public void Without_a_weapons_file_the_default_applies()
    {
        Assert.Same(WeaponsTuning.Default, RulesContext.Empty.Weapons);

        // The repository content without its weapons file.
        var content = ContentLoader.Load(
            ContentDirectory.Read(Path.Combine(RepoRoot.Find(), "content")).Where(f => f.Name != WeaponsKind.File));
        Assert.Null(content.Find<WeaponsTuning>(WeaponsTuning.RecordId));
        Assert.Same(WeaponsTuning.Default, RulesContext.Create(content).Weapons);
    }

    [Fact]
    public void The_weapons_kind_is_not_a_content_id_kind_and_not_read_by_generation()
    {
        var kind = new WeaponsKind();

        Assert.Equal("items/weapons.json", kind.FileName);
        Assert.False(kind.IdsAreContentIds);
        Assert.False(kind.ReadByGeneration);
        Assert.Contains(ContentKinds.All, k => k is WeaponsKind);

        // It sits after the items kind, keeping the ordinal file order.
        var names = ContentKinds.All.Select(k => k.FileName).ToArray();
        Assert.Equal(names.Order(StringComparer.Ordinal).ToArray(), names);
    }

    private static WeaponsTuning Load(string text) =>
        ContentLoader.Load([new ContentFile(WeaponsKind.File, text)], [new WeaponsKind()]).Find<WeaponsTuning>(WeaponsTuning.RecordId)!;
}
