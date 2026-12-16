using System.Collections.Immutable;
using Dungeon.Core.Canonical;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Sim.Tools;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// The armour tuning, <c>items/armour.json</c> (M1-17a Task 2; AR 16.2, AR 6.2; lead's calls 4, 5 and 15): the values,
/// the load refusals, the pure queries and the rules-context default. Every refusal names its file and JSON path (MAIN 6.5).
/// Inert in M1-17a: nothing outside the loader and these tests reads the record until M1-17b.
/// </summary>
public class ArmourTuningTests
{
    // --- The file ---

    [Fact]
    public void The_repository_armour_file_loads_with_the_AR_16_2_values()
    {
        var t = ItemFixtures.Repository().Find<ArmourTuning>(ArmourTuning.RecordId)!;

        Assert.Equal((ArmourKind.File, "armour"), (t.File, t.Id));
        Assert.Equal(10, t.UnarmouredBase);
        Assert.Equal([12, 12, 12], t.LightValues.ToArray());
        Assert.Equal([13, 14, 15], t.MediumValues.ToArray());
        Assert.Equal([16, 17, 18], t.HeavyValues.ToArray());
        Assert.Equal(
            (DexMode.Full, DexMode.Full, DexMode.Capped, DexMode.None),
            (t.UnarmouredDex, t.LightDex, t.MediumDex, t.HeavyDex));
        Assert.Equal(2, t.MediumDexCap);
        Assert.Equal((1, 2), (t.StrengthHeavy, t.StrengthHeavyPlus));
        Assert.Equal((1, 2, 5), (t.HeavySpeedPenalty, t.StrainedSpeedPenalty, t.HeavyStealthPenalty));
        Assert.Equal([ArmourCategory.Medium, ArmourCategory.Heavy], t.StiffCategories.ToArray());
        Assert.Equal(2, t.ShieldAcShield);
        Assert.Equal((2, 1, 1), (t.CritDowngradeCapPerFight, t.ReactionAcBonusesPerAttack, t.GearRollModeEffectsPerAttack));
        Assert.Equal(
            [("family.chain_shirt", "family.chain_mail", "averb.ringed")],
            t.SharedVerbAllowlist.Select(p => (p.FamilyA, p.FamilyB, p.Verb)).ToArray());
        Assert.Equal(
            [("averb.ringed", 10), ("averb.supple", 20), ("averb.sure_footed", 15)],
            t.VerbDefencePermille.Select(r => (r.Verb, r.Permille)).ToArray());

        // The default holds the same values: the canonical bytes are equal.
        Assert.Equal(CanonicalWriter.Serialize(ArmourTuning.Default), CanonicalWriter.Serialize(t));
        Assert.Equal(CanonicalWriter.Serialize(t), CanonicalWriter.Serialize(ItemFixtures.Rules().Armour));

        // The kind alone (no armour-verb kind) loads the same file: Resolve has no verb table to check against.
        var alone = ContentLoader.Load([new ContentFile(ArmourKind.File, RepositoryText())], [new ArmourKind()])
            .Find<ArmourTuning>(ArmourTuning.RecordId)!;
        Assert.Equal(CanonicalWriter.Serialize(t), CanonicalWriter.Serialize(alone));
    }

    [Theory]
    [InlineData("\"unarmouredBase\": 10,", "", "$.unarmouredBase")]
    [InlineData("\"unarmouredBase\": 10,", "\"unarmouredBase\": 10, \"piercing\": 1,", "$.piercing")]
    [InlineData("\"medium\": [13, 14, 15]", "\"medium\": [13, 14]", "$.valueByCategory.medium")]
    [InlineData(", \"heavy\": [16, 17, 18]", "", "$.valueByCategory.heavy")]
    [InlineData("\"light\": [12, 12, 12]", "\"light\": [12, 0, 12]", "$.valueByCategory.light")]
    [InlineData("\"light\": [12, 12, 12]", "\"shield\": [2, 2, 2], \"light\": [12, 12, 12]", "$.valueByCategory.shield")]
    [InlineData("\"medium\": \"capped\"", "\"medium\": \"half\"", "$.dexMode.medium")]
    [InlineData("\"unarmoured\": \"full\", ", "", "$.dexMode.unarmoured")]
    [InlineData("\"mediumDexCap\": 2", "\"mediumDexCap\": -1", "$.mediumDexCap")]
    [InlineData("\"none\": null", "\"none\": 0", "$.strengthByClass.none")]
    [InlineData("\"heavyPlus\": 2", "\"heavyPlus\": null", "$.strengthByClass.heavyPlus")]
    [InlineData("\"heavyPlus\": 2", "\"heavyPlus\": 2, \"longbow\": 0", "$.strengthByClass.longbow")]
    [InlineData("\"heavySpeedPenalty\": 1", "\"heavySpeedPenalty\": -1", "$.heavySpeedPenalty")]
    [InlineData("\"stiffCategories\": [\"medium\", \"heavy\"]", "\"stiffCategories\": [\"medium\", \"medium\"]", "$.stiffCategories[1]")]
    [InlineData("\"stiffCategories\": [\"medium\", \"heavy\"]", "\"stiffCategories\": [\"medium\", \"shield\"]", "$.stiffCategories[1]")]
    [InlineData("\"shieldAc\": { \"shield\": 2 }", "\"shieldAc\": { \"shield\": 2, \"buckler\": 1 }", "$.shieldAc.buckler")]
    [InlineData("\"shieldAc\": { \"shield\": 2 }", "\"shieldAc\": {}", "$.shieldAc.shield")]
    [InlineData("\"critDowngradeCapPerFight\": 2", "\"critDowngradeCapPerFight\": -1", "$.critDowngradeCapPerFight")]
    [InlineData("\"family.chain_mail\", \"averb.ringed\"]", "\"averb.ringed\"]", "$.sharedVerbAllowlist[0]")]
    [InlineData("[\"family.chain_shirt\"", "[\"armour.chain_shirt\"", "$.sharedVerbAllowlist[0][0]")]
    [InlineData("\"family.chain_mail\", \"averb.ringed\"]", "\"family.chain_shirt\", \"averb.ringed\"]", "$.sharedVerbAllowlist[0][1]")]
    [InlineData("\"family.chain_mail\", \"averb.ringed\"]", "\"family.chain_mail\", \"verb.ringed\"]", "$.sharedVerbAllowlist[0][2]")]
    [InlineData("\"family.chain_mail\", \"averb.ringed\"]", "\"family.chain_mail\", \"averb.weave\"]", "$.sharedVerbAllowlist[0][2]")]
    [InlineData("\"averb.supple\": 20", "\"averb.supple\": 1001", "$.validation.verbDefencePermille.averb.supple")]
    [InlineData("\"averb.supple\": 20", "\"averb.supple\": \"20\"", "$.validation.verbDefencePermille.averb.supple")]
    [InlineData("\"averb.supple\": 20", "\"averb.supple\": 20, \"averb.weave\": 5", "$.validation.verbDefencePermille.averb.weave")]
    public void Armour_file_refusals(string from, string to, string field)
    {
        // Through the whole repository, so the Resolve rows (averb.weave) meet the armour-verb table.
        var files = ItemFixtures.EditedRepository((ArmourKind.File, text =>
        {
            Assert.Contains(from, text, StringComparison.Ordinal);
            return text.Replace(from, to, StringComparison.Ordinal);
        }));

        var ex = Assert.Throws<ContentLoadException>(() => ContentLoader.Load(files));

        Assert.Equal((ArmourKind.File, field), (ex.File, ex.Field));
    }

    [Fact]
    public void Keyed_objects_may_come_in_any_order()
    {
        var files = ItemFixtures.EditedRepository((ArmourKind.File, text =>
        {
            const string from = "{ \"none\": null, \"heavy\": 1, \"heavyPlus\": 2 }";
            Assert.Contains(from, text, StringComparison.Ordinal);
            return text.Replace(from, "{ \"heavyPlus\": 2, \"heavy\": 1, \"none\": null }", StringComparison.Ordinal);
        }));

        var t = ContentLoader.Load(files).Find<ArmourTuning>(ArmourTuning.RecordId)!;

        Assert.Equal(CanonicalWriter.Serialize(ArmourTuning.Default), CanonicalWriter.Serialize(t));
    }

    // --- The queries ---

    [Theory]
    [InlineData(ArmourCategory.Light, 0, 12)]
    [InlineData(ArmourCategory.Light, 9, 12)]
    [InlineData(ArmourCategory.Medium, 4, 13)]
    [InlineData(ArmourCategory.Medium, 5, 14)]
    [InlineData(ArmourCategory.Medium, 12, 15)]
    [InlineData(ArmourCategory.Heavy, 0, 16)]
    [InlineData(ArmourCategory.Heavy, 8, 17)]
    [InlineData(ArmourCategory.Heavy, 9, 18)]
    public void Value_by_category_and_level(ArmourCategory category, int level, int value) =>
        Assert.Equal(value, ArmourTuning.Default.Value(category, level));

    [Theory]
    [InlineData(-1)]
    [InlineData(13)]
    public void Value_refuses_a_level_outside_0_to_12(int level) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => ArmourTuning.Default.Value(ArmourCategory.Light, level));

    [Fact]
    public void Dex_mode_threshold_and_shield_ac()
    {
        var d = ArmourTuning.Default;

        Assert.Equal(DexMode.Full, d.DexModeOf(null));
        Assert.Equal(DexMode.Full, d.DexModeOf(ArmourCategory.Light));
        Assert.Equal(DexMode.Capped, d.DexModeOf(ArmourCategory.Medium));
        Assert.Equal(DexMode.None, d.DexModeOf(ArmourCategory.Heavy));

        Assert.Null(d.Threshold(ArmourStrengthClass.None));
        Assert.Equal(1, d.Threshold(ArmourStrengthClass.Heavy));
        Assert.Equal(2, d.Threshold(ArmourStrengthClass.HeavyPlus));

        Assert.Equal(2, d.ShieldAc(ShieldKind.Shield));
    }

    // --- The canonical bytes ---

    [Theory]
    [InlineData("unarmouredBase")]
    [InlineData("lightValues")]
    [InlineData("mediumValues")]
    [InlineData("heavyValues")]
    [InlineData("unarmouredDex")]
    [InlineData("lightDex")]
    [InlineData("mediumDex")]
    [InlineData("heavyDex")]
    [InlineData("mediumDexCap")]
    [InlineData("strengthHeavy")]
    [InlineData("strengthHeavyPlus")]
    [InlineData("heavySpeedPenalty")]
    [InlineData("strainedSpeedPenalty")]
    [InlineData("heavyStealthPenalty")]
    [InlineData("stiffCategories")]
    [InlineData("shieldAcShield")]
    [InlineData("critDowngradeCapPerFight")]
    [InlineData("reactionAcBonusesPerAttack")]
    [InlineData("gearRollModeEffectsPerAttack")]
    [InlineData("sharedVerbAllowlist")]
    [InlineData("verbDefencePermille")]
    public void Every_field_is_in_the_canonical_bytes(string field)
    {
        var d = ArmourTuning.Default;
        var changed = field switch
        {
            "unarmouredBase" => d with { UnarmouredBase = 11 },
            "lightValues" => d with { LightValues = [12, 12, 13] },
            "mediumValues" => d with { MediumValues = [13, 14, 16] },
            "heavyValues" => d with { HeavyValues = [16, 17, 19] },
            "unarmouredDex" => d with { UnarmouredDex = DexMode.Capped },
            "lightDex" => d with { LightDex = DexMode.Capped },
            "mediumDex" => d with { MediumDex = DexMode.Full },
            "heavyDex" => d with { HeavyDex = DexMode.Capped },
            "mediumDexCap" => d with { MediumDexCap = 3 },
            "strengthHeavy" => d with { StrengthHeavy = 2 },
            "strengthHeavyPlus" => d with { StrengthHeavyPlus = 3 },
            "heavySpeedPenalty" => d with { HeavySpeedPenalty = 2 },
            "strainedSpeedPenalty" => d with { StrainedSpeedPenalty = 3 },
            "heavyStealthPenalty" => d with { HeavyStealthPenalty = 4 },
            "stiffCategories" => d with { StiffCategories = [ArmourCategory.Heavy] },
            "shieldAcShield" => d with { ShieldAcShield = 3 },
            "critDowngradeCapPerFight" => d with { CritDowngradeCapPerFight = 3 },
            "reactionAcBonusesPerAttack" => d with { ReactionAcBonusesPerAttack = 2 },
            "gearRollModeEffectsPerAttack" => d with { GearRollModeEffectsPerAttack = 2 },
            "sharedVerbAllowlist" => d with { SharedVerbAllowlist = [new("family.chain_shirt", "family.chain_mail", "averb.supple")] },
            "verbDefencePermille" => d with
            {
                VerbDefencePermille = [new("averb.ringed", 11), new("averb.supple", 20), new("averb.sure_footed", 15)],
            },
            _ => throw new ArgumentOutOfRangeException(nameof(field)),
        };

        byte[] bytes = CanonicalWriter.Serialize(d);
        Assert.NotEqual(bytes, CanonicalWriter.Serialize(changed));

        // The file is not a rules field.
        Assert.Equal(bytes, CanonicalWriter.Serialize(d with { File = "elsewhere.json" }));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Each_allowlist_element_is_in_the_canonical_bytes(int element)
    {
        var pair = new SharedVerbPair("family.chain_shirt", "family.chain_mail", "averb.ringed");
        var changed = element switch
        {
            0 => pair with { FamilyA = "family.chain_shirz" },
            1 => pair with { FamilyB = "family.chain_maiz" },
            _ => pair with { Verb = "averb.ringez" },
        };

        Assert.NotEqual(CanonicalWriter.Serialize(pair), CanonicalWriter.Serialize(changed));
    }

    // --- The rules context and the kind ---

    [Fact]
    public void Without_an_armour_file_the_default_applies()
    {
        Assert.Same(ArmourTuning.Default, RulesContext.Empty.Armour);

        // The repository content without its armour file.
        var content = ContentLoader.Load(
            ContentDirectory.Read(Path.Combine(RepoRoot.Find(), "content")).Where(f => f.Name != ArmourKind.File));
        Assert.Null(content.Find<ArmourTuning>(ArmourTuning.RecordId));
        Assert.Same(ArmourTuning.Default, RulesContext.Create(content).Armour);
    }

    [Fact]
    public void The_kind_is_registered_in_ordinal_order()
    {
        var kind = new ArmourKind();

        Assert.Equal("items/armour.json", kind.FileName);
        Assert.Equal("armour", kind.ArrayName);
        Assert.False(kind.IdsAreContentIds);
        Assert.False(kind.ReadByGeneration);

        // After the effects kind, before the armour-verb kind.
        var all = ContentKinds.All;
        int at = all.IndexOf(all.Single(k => k is ArmourKind));
        Assert.IsType<EffectsKind>(all[at - 1]);
        Assert.IsType<ArmourVerbsKind>(all[at + 1]);

        var names = all.Select(k => k.FileName).ToArray();
        Assert.Equal(names.Order(StringComparer.Ordinal).ToArray(), names);
    }

    private static string RepositoryText() =>
        File.ReadAllText(Path.Combine(RepoRoot.Find(), "content", "items", "armour.json"));
}
