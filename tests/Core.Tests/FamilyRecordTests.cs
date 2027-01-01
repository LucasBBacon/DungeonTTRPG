using System.Collections.Immutable;
using Dungeon.Core.Canonical;
using Dungeon.Core.Content;
using Dungeon.Core.Items;
using Dungeon.Sim.Tools;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// The family fields (M1-16a Task 4, plan call 3): <c>wave</c>, <c>training</c>, <c>strengthClass</c>, <c>verb</c>,
/// <c>improvised</c>, <c>focus</c>, <c>srd</c>, <c>srdSource</c> and <c>adapted</c> on <c>items/families.json</c>, their
/// canonical bytes and the load refusals. Every refusal names its file and JSON path (MAIN 6.5). M1-17a Task 3 adds the
/// armour and shield family facts (AR 16.1; lead's call 6): <c>armourCategory</c>, <c>strengthClass</c> and an armour
/// <c>verb</c> on an armour family, <c>strengthClass</c> on a shield family.
/// </summary>
public class FamilyRecordTests
{
    private const string Pike =
        """{"id": "family.pike", "category": "weapon", "tags": ["polearm", "spear"], "wave": "M1", "training": "martial", "strengthClass": "heavy", "verb": "verb.receive", "improvised": {"dice": ["1d6"], "haftStrike": true}, "srd": true, "srdSource": "SRD 5.2.1, Weapons table (p. 91): Pike"}""";

    private const string Potion = """{"id": "family.potion", "category": "consumable"}""";

    private const string Key = """{"id": "family.key", "category": "key"}""";

    private const string Orb =
        """{"id": "family.orb", "category": "focus", "tags": ["focus"], "wave": "M2", "focus": {"tradition": "arcane", "hands": "off"}, "improvised": {"dice": ["1d4"]}}""";

    // Task 5's leather and shield rows (M1-17a plan, the family table).
    private const string Leather =
        """{"id": "family.leather", "category": "armour", "wave": "M1", "armourCategory": "light", "strengthClass": "none", "verb": "averb.supple", "srd": true, "srdSource": "SRD 5.2.1, Armor table (p. 92): Leather Armor; adapted: AC banded by level (AR 6.2)", "adapted": true}""";

    private const string Shield =
        """{"id": "family.shield", "category": "shield", "wave": "M1", "strengthClass": "none", "srd": true, "srdSource": "SRD 5.2.1, Armor table (p. 92): Shield"}""";

    // M1-17d-1 Task 2: the repository's Unbowed property names family.hide in eligible.notFamilies, and the property loader
    // resolves it against the families file, so the fixture keeps the repository's hide row, last, so no path index moves.
    private const string Hide =
        """{"id": "family.hide", "category": "armour", "wave": "M1", "armourCategory": "medium", "strengthClass": "none", "verb": "averb.sure_footed", "srd": true, "srdSource": "SRD 5.2.1, Armor table (p. 92): Hide Armor; adapted: AC banded by level (AR 6.2), hard training for the untrained penalties (AR 7.2)", "adapted": true}""";

    // The pike at [0], the potion at [1], the key at [2], the orb at [3], the leather at [4], the shield at [5] and the
    // hide at [6]. The repository's weapon items name its own weapon families, which this fixture replaces, so Load pairs
    // it with Items: the repository's potion and key items only, which name families the fixture keeps. The rest of the
    // repository loads unchanged.
    private static readonly string Fixture =
        "{\"families\": [" + string.Join(", ", Pike, Potion, Key, Orb, Leather, Shield, Hide) + "]}";

    private const string Items =
        """{"items": [{"id": "item.key.floor", "family": "family.key", "category": "key", "rarity": "mundane", "size": 0, "equip": {"slot": "none"}, "beltable": false}, {"id": "item.potion.healing", "family": "family.potion", "category": "consumable", "kind": "potion", "rarity": "common", "size": 1, "equip": {"slot": "none"}, "beltable": true, "use": {"effect": {"kind": "healRecovery", "permille": "potionPermille"}, "targets": [{"mode": "self", "side": "self", "area": "unit", "cost": "bonus"}]}}]}""";

    private static readonly ImmutableArray<ContentFile> RepositoryFiles =
        [.. ContentDirectory.Read(Path.Combine(RepoRoot.Find(), "content"))];

    // --- The fields ---

    [Fact]
    public void A_weapon_family_loads_with_its_W_20_1_fields()
    {
        var pike = Load(Fixture).Find<FamilyDefinition>("family.pike")!;

        Assert.Equal(FamiliesKind.File, pike.File);
        Assert.Equal(ItemCategory.Weapon, pike.Category);
        Assert.Equal(["polearm", "spear"], pike.Tags.ToArray());
        Assert.Null(pike.BasePrice);
        Assert.Equal(Wave.M1, pike.Wave);
        Assert.Equal(WeaponTraining.Martial, pike.Training);
        Assert.Equal(WeaponStrengthClass.Heavy, pike.StrengthClass);
        Assert.Equal("verb.receive", pike.Verb);
        Assert.NotNull(pike.Improvised);
        Assert.Equal([new WeaponDice(1, 6)], pike.Improvised!.Dice.ToArray());
        Assert.True(pike.Improvised.HaftStrike);
        Assert.Null(pike.Focus);
        Assert.True(pike.Srd);
        Assert.Equal("SRD 5.2.1, Weapons table (p. 91): Pike", pike.SrdSource);
        Assert.False(pike.Adapted);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(10)]
    public void Each_new_field_is_in_the_canonical_bytes(int field)
    {
        var pike = Load(Fixture).Find<FamilyDefinition>("family.pike")!;
        var changed = field switch
        {
            0 => pike with { Wave = Wave.M2 },
            1 => pike with { Training = WeaponTraining.Simple },
            2 => pike with { StrengthClass = WeaponStrengthClass.None },
            3 => pike with { Verb = "verb.push" },
            4 => pike with { Improvised = pike.Improvised! with { Dice = [new WeaponDice(1, 8)] } },
            5 => pike with { Improvised = pike.Improvised! with { HaftStrike = false } },
            6 => pike with { Focus = new FocusFacts(FocusTradition.Arcane, FocusHands.Off) },
            7 => pike with { Srd = false },
            8 => pike with { SrdSource = "x" },
            9 => pike with { Adapted = true },
            _ => pike with { Improvised = null },
        };

        Assert.NotEqual(CanonicalWriter.Serialize(pike), CanonicalWriter.Serialize(changed));
    }

    [Fact]
    public void Focus_facts_are_in_the_canonical_bytes()
    {
        var orb = Load(Fixture).Find<FamilyDefinition>("family.orb")!;
        byte[] bytes = CanonicalWriter.Serialize(orb);

        Assert.NotEqual(bytes, CanonicalWriter.Serialize(orb with { Focus = new FocusFacts(FocusTradition.Divine, FocusHands.Off) }));
        Assert.NotEqual(bytes, CanonicalWriter.Serialize(orb with { Focus = new FocusFacts(FocusTradition.Arcane, FocusHands.Two) }));
        Assert.NotEqual(bytes, CanonicalWriter.Serialize(orb with { Focus = null }));
    }

    [Fact]
    public void A_focus_stub_loads_with_focus_and_bash()
    {
        var orb = Load(Fixture).Find<FamilyDefinition>("family.orb")!;

        Assert.Equal(ItemCategory.Focus, orb.Category);
        Assert.Equal(["focus"], orb.Tags.ToArray());
        Assert.Equal(Wave.M2, orb.Wave);
        Assert.Equal(new FocusFacts(FocusTradition.Arcane, FocusHands.Off), orb.Focus);
        Assert.Equal([new WeaponDice(1, 4)], orb.Improvised!.Dice.ToArray());
        Assert.False(orb.Improvised.HaftStrike);
        Assert.Null(orb.Training);
        Assert.Null(orb.StrengthClass);
        Assert.Null(orb.Verb);
        Assert.False(orb.Srd);
        Assert.Null(orb.SrdSource);
        Assert.False(orb.Adapted);
    }

    [Fact]
    public void The_potion_and_key_families_load_with_the_new_fields_absent()
    {
        var content = ItemFixtures.Repository();
        foreach (string id in new[] { "family.potion", "family.key" })
        {
            var f = content.Find<FamilyDefinition>(id)!;
            Assert.Null(f.Wave);
            Assert.Null(f.Training);
            Assert.Null(f.StrengthClass);
            Assert.Null(f.Verb);
            Assert.Null(f.Improvised);
            Assert.Null(f.Focus);
            Assert.False(f.Srd);
            Assert.Null(f.SrdSource);
            Assert.False(f.Adapted);
        }
    }

    // --- The armour and shield facts (M1-17a Task 3) ---

    [Fact]
    public void An_armour_family_loads_with_category_strength_class_and_an_armour_verb()
    {
        var leather = Load(Fixture).Find<FamilyDefinition>("family.leather")!;

        Assert.Equal(ItemCategory.Armour, leather.Category);
        Assert.Equal(new ArmourFamilyFacts(ArmourCategory.Light, ArmourStrengthClass.None, "averb.supple"), leather.Armour);
        Assert.Null(leather.Shield);
        Assert.Null(leather.Training);
        Assert.Null(leather.StrengthClass);
        Assert.Null(leather.Verb);
        Assert.Null(leather.Improvised);
        Assert.Null(leather.Focus);
        Assert.Empty(leather.Tags);
        Assert.Equal(Wave.M1, leather.Wave);
        Assert.True(leather.Srd);
        Assert.Equal("SRD 5.2.1, Armor table (p. 92): Leather Armor; adapted: AC banded by level (AR 6.2)", leather.SrdSource);
        Assert.True(leather.Adapted);
    }

    [Fact]
    public void A_shield_family_loads_with_its_strength_class_only()
    {
        var shield = Load(Fixture).Find<FamilyDefinition>("family.shield")!;

        Assert.Equal(ItemCategory.Shield, shield.Category);
        Assert.Equal(new ShieldFamilyFacts(ArmourStrengthClass.None), shield.Shield);
        Assert.Null(shield.Armour);
        Assert.Null(shield.Training);
        Assert.Null(shield.StrengthClass);
        Assert.Null(shield.Verb);
        Assert.Equal(Wave.M1, shield.Wave);
        Assert.True(shield.Srd);
        Assert.Equal("SRD 5.2.1, Armor table (p. 92): Shield", shield.SrdSource);
        Assert.False(shield.Adapted);
    }

    [Fact]
    public void An_armour_family_without_a_verb_loads()
    {
        // AR 17.1 rule 1 is a static check (content.AR171.OneVerb, Task 6), so its failing fixture must load.
        string bare = Leather.Replace(", \"verb\": \"averb.supple\"", "", StringComparison.Ordinal);
        Assert.NotEqual(Leather, bare);

        var leather = Load(Fixture.Replace(Leather, bare, StringComparison.Ordinal)).Find<FamilyDefinition>("family.leather")!;

        Assert.Equal(new ArmourFamilyFacts(ArmourCategory.Light, ArmourStrengthClass.None, null), leather.Armour);
    }

    [Fact]
    public void A_heavy_plus_armour_family_loads()
    {
        string heavier = Leather.Replace("\"strengthClass\": \"none\"", "\"strengthClass\": \"heavyPlus\"", StringComparison.Ordinal);
        Assert.NotEqual(Leather, heavier);

        var leather = Load(Fixture.Replace(Leather, heavier, StringComparison.Ordinal)).Find<FamilyDefinition>("family.leather")!;

        Assert.Equal(ArmourStrengthClass.HeavyPlus, leather.Armour!.StrengthClass);
    }

    [Theory]
    [InlineData(Leather, "\"armourCategory\": \"light\", ", "", "$.families[4].armourCategory")]
    [InlineData(Leather, "\"armourCategory\": \"light\"", "\"armourCategory\": \"robes\"", "$.families[4].armourCategory")]
    [InlineData(Leather, "\"wave\": \"M1\", ", "", "$.families[4].wave")]
    [InlineData(Leather, "\"strengthClass\": \"none\", ", "", "$.families[4].strengthClass")]
    [InlineData(Leather, "\"strengthClass\": \"none\"", "\"strengthClass\": \"longbow\"", "$.families[4].strengthClass")]
    [InlineData(Leather, "\"strengthClass\": \"none\"", "\"strengthClass\": \"none\", \"training\": \"light\"", "$.families[4].training")]
    [InlineData(Leather, "\"strengthClass\": \"none\"", "\"strengthClass\": \"none\", \"improvised\": {\"dice\": [\"1d4\"]}", "$.families[4].improvised")]
    [InlineData(Leather, "\"strengthClass\": \"none\"", "\"strengthClass\": \"none\", \"focus\": {\"tradition\": \"arcane\", \"hands\": \"off\"}", "$.families[4].focus")]
    [InlineData(Leather, "\"strengthClass\": \"none\"", "\"strengthClass\": \"none\", \"defaultMonsterProfile\": {\"passive\": true}", "$.families[4].defaultMonsterProfile")]
    [InlineData(Leather, "\"category\": \"armour\"", "\"category\": \"armour\", \"tags\": [\"blade\"]", "$.families[4].tags[0]")]
    [InlineData(Leather, "\"strengthClass\": \"none\"", "\"strengthClass\": \"none\", \"armourValue\": 12", "$.families[4].armourValue")]
    [InlineData(Leather, "\"strengthClass\": \"none\"", "\"strengthClass\": \"none\", \"strengthThreshold\": 1", "$.families[4].strengthThreshold")]
    [InlineData(Leather, "\"verb\": \"averb.supple\"", "\"verb\": \"verb.push\"", "$.families[4].verb")]
    [InlineData(Shield, "\"strengthClass\": \"none\"", "\"strengthClass\": \"none\", \"armourCategory\": \"light\"", "$.families[5].armourCategory")]
    [InlineData(Shield, "\"strengthClass\": \"none\"", "\"strengthClass\": \"none\", \"verb\": \"verb.push\"", "$.families[5].verb")]
    [InlineData(Shield, "\"strengthClass\": \"none\"", "\"strengthClass\": \"none\", \"training\": \"shield\"", "$.families[5].training")]
    // pin: passes at HEAD (strict JSON refuses the unknown key; after Task 3 WeaponOrFocus refuses it by name); positive
    // control A_weapon_family_loads_with_its_W_20_1_fields.
    [InlineData(Pike, "\"strengthClass\": \"heavy\"", "\"strengthClass\": \"heavy\", \"armourCategory\": \"heavy\"", "$.families[0].armourCategory")]
    // pin: passes against the 4-row fixture at base 41d5875 (WeaponStrengthClass has no heavyPlus); with the 6-row
    // fixture the base DTO refuses the leather row's armourCategory first. Positive control
    // A_weapon_family_loads_with_its_W_20_1_fields.
    [InlineData(Pike, "\"strengthClass\": \"heavy\"", "\"strengthClass\": \"heavyPlus\"", "$.families[0].strengthClass")]
    [InlineData(Pike, "\"verb\": \"verb.receive\"", "\"verb\": \"averb.supple\"", "$.families[0].verb")]
    // pin: passes at HEAD (as the pike row); positive control The_potion_and_key_families_load_with_the_new_fields_absent.
    [InlineData(Potion, "\"category\": \"consumable\"", "\"category\": \"consumable\", \"armourCategory\": \"light\"", "$.families[1].armourCategory")]
    // pin: passes at base 41d5875 (strict JSON refuses the unknown key; now Read refuses it by name for every category);
    // positive control A_weapon_family_loads_with_its_W_20_1_fields.
    [InlineData(Pike, "\"strengthClass\": \"heavy\"", "\"strengthClass\": \"heavy\", \"defaultMonsterProfile\": {\"passive\": true}", "$.families[0].defaultMonsterProfile")]
    // pin: passes at base 41d5875 (as the pike row); positive control The_potion_and_key_families_load_with_the_new_fields_absent.
    [InlineData(Potion, "\"category\": \"consumable\"", "\"category\": \"consumable\", \"defaultMonsterProfile\": {\"passive\": true}", "$.families[1].defaultMonsterProfile")]
    // An explicit null is still the key, refused (fix round 1, I1).
    [InlineData(Leather, "\"strengthClass\": \"none\"", "\"strengthClass\": \"none\", \"defaultMonsterProfile\": null", "$.families[4].defaultMonsterProfile")]
    [InlineData(Pike, "\"strengthClass\": \"heavy\"", "\"strengthClass\": \"heavy\", \"defaultMonsterProfile\": null", "$.families[0].defaultMonsterProfile")]
    public void Armour_and_shield_family_refusals(string record, string from, string to, string field)
    {
        string changed = record.Replace(from, to, StringComparison.Ordinal);
        Assert.NotEqual(record, changed);
        string text = Fixture.Replace(record, changed, StringComparison.Ordinal);

        var ex = Assert.Throws<ContentLoadException>(() => Load(text));

        Assert.Equal((FamiliesKind.File, field), (ex.File, ex.Field));
    }

    [Fact]
    public void An_armour_or_shield_refusal_names_the_category_in_lower_case()
    {
        string changed = Leather.Replace("\"strengthClass\": \"none\"", "\"strengthClass\": \"none\", \"training\": \"light\"", StringComparison.Ordinal);
        Assert.NotEqual(Leather, changed);

        var ex = Assert.Throws<ContentLoadException>(() => Load(Fixture.Replace(Leather, changed, StringComparison.Ordinal)));

        Assert.Contains("not an armour family", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_verb_on_an_armour_family_must_name_an_armour_verb()
    {
        string changed = Leather.Replace("\"verb\": \"averb.supple\"", "\"verb\": \"verb.push\"", StringComparison.Ordinal);
        Assert.NotEqual(Leather, changed);

        var ex = Assert.Throws<ContentLoadException>(() => Load(Fixture.Replace(Leather, changed, StringComparison.Ordinal)));

        Assert.Contains("names no armour verb", ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void Armour_and_shield_facts_are_in_the_canonical_bytes(int field)
    {
        var content = Load(Fixture);
        var leather = content.Find<FamilyDefinition>("family.leather")!;
        var shield = content.Find<FamilyDefinition>("family.shield")!;
        var (before, after) = field switch
        {
            0 => (leather, leather with { Armour = leather.Armour! with { Category = ArmourCategory.Medium } }),
            1 => (leather, leather with { Armour = leather.Armour! with { StrengthClass = ArmourStrengthClass.Heavy } }),
            2 => (leather, leather with { Armour = leather.Armour! with { Verb = "averb.ringed" } }),
            3 => (leather, leather with { Armour = null }),
            4 => (shield, shield with { Shield = new ShieldFamilyFacts(ArmourStrengthClass.HeavyPlus) }),
            _ => (shield, shield with { Shield = null }),
        };

        Assert.NotEqual(CanonicalWriter.Serialize(before), CanonicalWriter.Serialize(after));
    }

    [Fact]
    public void An_armour_verb_of_none_is_in_the_canonical_bytes()
    {
        var leather = Load(Fixture).Find<FamilyDefinition>("family.leather")!;

        Assert.NotEqual(
            CanonicalWriter.Serialize(leather),
            CanonicalWriter.Serialize(leather with { Armour = leather.Armour! with { Verb = null } }));
    }

    [Fact]
    public void Weapon_dice_print_as_NdS()
    {
        Assert.Equal("1d8", new WeaponDice(1, 8).ToString());
        Assert.Equal("2d6", new WeaponDice(2, 6).ToString());
    }

    [Fact]
    public void The_group_tags_are_the_W_10_2_list()
    {
        Assert.Equal(
            ["axe", "blade", "bow", "crossbow", "flexible", "focus", "impact", "launcher", "polearm", "spear", "thrown"],
            FamiliesKind.GroupTags.ToArray());
        Assert.Equal(
            ["axe", "blade", "flexible", "focus", "impact", "launcher", "polearm", "spear", "thrown"],
            FamiliesKind.TopLevelGroupTags.ToArray());
    }

    // --- The load refusals ---

    [Theory]
    [InlineData(Pike, "\"wave\": \"M1\", ", "", "$.families[0].wave")]
    [InlineData(Pike, "\"wave\": \"M1\"", "\"wave\": \"m2\"", "$.families[0].wave")]
    [InlineData(Pike, "\"training\": \"martial\", ", "", "$.families[0].training")]
    [InlineData(Pike, "\"training\": \"martial\"", "\"training\": \"expert\"", "$.families[0].training")]
    [InlineData(Pike, "\"strengthClass\": \"heavy\"", "\"strengthClass\": \"medium\"", "$.families[0].strengthClass")]
    [InlineData(Pike, "\"strengthClass\": \"heavy\"", "\"strengthClass\": \"heavy\", \"strengthThreshold\": 1", "$.families[0].strengthThreshold")]
    [InlineData(Pike, "\"strengthClass\": \"heavy\"", "\"strengthClass\": \"heavy\", \"ability\": \"strength\"", "$.families[0].ability")]
    [InlineData(Potion, "\"category\": \"consumable\"", "\"category\": \"consumable\", \"training\": \"simple\"", "$.families[1].training")]
    [InlineData(Potion, "\"category\": \"consumable\"", "\"category\": \"consumable\", \"srd\": true", "$.families[1].srd")]
    [InlineData(Pike, "\"strengthClass\": \"heavy\"", "\"strengthClass\": \"heavy\", \"focus\": {\"tradition\": \"arcane\", \"hands\": \"off\"}", "$.families[0].focus")]
    [InlineData(Pike, "[\"polearm\", \"spear\"]", "[\"polearm\", \"heavy\"]", "$.families[0].tags[1]")]
    [InlineData(Pike, "[\"polearm\", \"spear\"]", "[\"sword\", \"spear\"]", "$.families[0].tags[0]")]
    [InlineData(Pike, "[\"polearm\", \"spear\"]", "[\"polearm\", \"bow\"]", "$.families[0].tags")]
    [InlineData(Pike, "[\"1d6\"]", "[\"1d5\"]", "$.families[0].improvised.dice[0]")]
    [InlineData(Pike, "[\"1d6\"]", "[\"d6\"]", "$.families[0].improvised.dice[0]")]
    [InlineData(Pike, "[\"1d6\"]", "[]", "$.families[0].improvised.dice")]
    [InlineData(Pike, "[\"1d6\"]", "[\"21d6\"]", "$.families[0].improvised.dice[0]")]
    [InlineData(Pike, "[\"1d6\"]", "[\"1d6\", \"1d4\"]", "$.families[0].improvised.dice")]
    [InlineData(Pike, "\"haftStrike\": true", "\"haftStrike\": true, \"reach\": 1", "$.families[0].improvised.reach")]
    [InlineData(Orb, "\"tradition\": \"arcane\"", "\"tradition\": \"fire\"", "$.families[3].focus.tradition")]
    [InlineData(Orb, "\"tradition\": \"arcane\", ", "", "$.families[3].focus.tradition")]
    [InlineData(Orb, ", \"hands\": \"off\"", "", "$.families[3].focus.hands")]
    [InlineData(Orb, "\"wave\": \"M2\", ", "", "$.families[3].wave")]
    [InlineData(Pike, "\"verb\": \"verb.receive\"", "\"verb\": \"verb.none\"", "$.families[0].verb")]
    public void Family_field_refusals(string record, string from, string to, string field)
    {
        string changed = record.Replace(from, to, StringComparison.Ordinal);
        Assert.NotEqual(record, changed);
        string text = Fixture.Replace(record, changed, StringComparison.Ordinal);

        var ex = Assert.Throws<ContentLoadException>(() => Load(text));

        Assert.Equal((FamiliesKind.File, field), (ex.File, ex.Field));
    }

    [Fact]
    public void A_weapon_family_without_verb_strength_class_or_improvised_loads()
    {
        // Rules 1, 8 and 15 of W 21.1 are static checks (Task 7a), so their failing fixtures must load.
        string bare = Pike
            .Replace(", \"strengthClass\": \"heavy\"", "", StringComparison.Ordinal)
            .Replace(", \"verb\": \"verb.receive\"", "", StringComparison.Ordinal)
            .Replace(", \"improvised\": {\"dice\": [\"1d6\"], \"haftStrike\": true}", "", StringComparison.Ordinal);
        Assert.DoesNotContain("verb", bare, StringComparison.Ordinal);
        Assert.DoesNotContain("improvised", bare, StringComparison.Ordinal);
        Assert.DoesNotContain("strengthClass", bare, StringComparison.Ordinal);

        var pike = Load(Fixture.Replace(Pike, bare, StringComparison.Ordinal)).Find<FamilyDefinition>("family.pike")!;

        Assert.Equal((null, null, null), (pike.Verb, pike.StrengthClass, pike.Improvised));
    }

    [Fact]
    public void A_focus_family_without_focus_loads()
    {
        // Rule 9 (content.W211.FocusShape) owns it.
        string bare = Orb.Replace("\"focus\": {\"tradition\": \"arcane\", \"hands\": \"off\"}, ", "", StringComparison.Ordinal);
        Assert.NotEqual(Orb, bare);

        Assert.Null(Load(Fixture.Replace(Orb, bare, StringComparison.Ordinal)).Find<FamilyDefinition>("family.orb")!.Focus);
    }

    private static ContentSet Load(string families) =>
        ContentLoader.Load(RepositoryFiles.Where(f => f.Name is not (ClassModel.KitsKind.File or MonsterModel.MonstersKind.File)).Select(f => f.Name switch
        {
            FamiliesKind.File => f with { Text = families },
            ItemsKind.File => f with { Text = Items },
            _ => f,
        }));
}
