using System.Collections.Immutable;
using Dungeon.Core.Canonical;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// An item's fixed properties and its base (M1-16e-1 Task 3; lead's calls 1, 12, 13, 14 and 16; owner answer 18): the
/// notables load with their records and take their base's <c>weapon{}</c>, and the item loader's shape refusals (count,
/// names, the properties carried out of M1, wave, eligibility, budget, and the base rules). Every refusal names its file
/// and JSON path (MAIN 6.5); every loading row goes through <see cref="ItemFixtures.RepositoryWith"/>.
/// </summary>
public class ItemPropertiesTests
{
    private const string Items = ItemsKind.File;
    private const string Pike = "item.weapon.pike";
    private const string Longsword = "item.weapon.longsword";
    private const string Haft = "item.weapon.test_haft";
    private const string Test = "item.weapon.test_x";

    public static TheoryData<string> NotInM1 => [.. PropertyRules.NotInM1];

    // --- Loading ---

    [Fact]
    public void A_notable_loads_with_its_properties()
    {
        var content = ItemFixtures.RepositoryWith(PropertyFixtures.Notable(Haft, Pike, "uncommon", "prop.long_haft", "prop.quickdraw"));
        var item = content.Find<ItemDefinition>(Haft)!;

        Assert.Equal((Rarity.Uncommon, Pike), (item.Rarity, item.Base));
        Assert.Equal(["prop.long_haft", "prop.quickdraw"], item.Properties.ToArray());
        Assert.Equal(["prop.long_haft", "prop.quickdraw"], Properties.Of(content, item).Select(p => p.Id).ToArray());

        var rules = RulesContext.Create(content);
        Assert.Equal(["prop.long_haft", "prop.quickdraw"], Properties.Of(rules, rules.FindItem(Haft)!).Select(p => p.Id).ToArray());
    }

    [Fact]
    public void An_item_with_no_properties_reads_none()
    {
        var content = ItemFixtures.Repository();
        var pike = content.Find<ItemDefinition>(Pike)!;

        Assert.True(pike.Properties.IsEmpty);
        Assert.Null(pike.Base);
        Assert.Empty(Properties.Of(content, pike));
        Assert.Empty(Properties.Of(RulesContext.Create(content), pike));
    }

    [Fact]
    public void A_notable_takes_its_bases_weapon_block()
    {
        var content = ItemFixtures.RepositoryWith(PropertyFixtures.Notable(Haft, Pike, "uncommon", "prop.long_haft", "prop.quickdraw"));
        var notable = content.Find<ItemDefinition>(Haft)!;
        var pike = content.Find<ItemDefinition>(Pike)!;

        Assert.NotNull(notable.Weapon);
        Assert.Equal(CanonicalWriter.Serialize(pike.Weapon!), CanonicalWriter.Serialize(notable.Weapon!));

        // A base edit flows into the notable (Review Focus 1), and the notable still loads.
        var finesse = ItemFixtures.RepositoryWith(
            [On(Items, Pike, "\"reach\": 2,", "\"finesse\": true, \"reach\": 2,"),
            .. PropertyFixtures.Notable(Haft, Pike, "uncommon", "prop.long_haft", "prop.quickdraw")]);
        Assert.True(finesse.Find<ItemDefinition>(Haft)!.Weapon!.Finesse);
    }

    [Fact]
    public void Quickdraw_with_a_type_property_loads()
    {
        // Lead's call 8: rule 11 is a check, not a refusal, so its fixture loads.
        var content = ItemFixtures.RepositoryWith(PropertyFixtures.QuickdrawConverted);

        Assert.Equal(
            ["prop.converted_bludgeoning", PropertyRules.QuickdrawId],
            content.Find<ItemDefinition>("item.weapon.test_quick")!.Properties.ToArray());
    }

    [Fact]
    public void The_repository_potion_is_common_without_a_base_and_loads()
    {
        // pin: passes at HEAD. Only weapons, armour and shields take a base (M1-17d-1).
        var potion = ItemFixtures.Repository().Find<ItemDefinition>(ItemFixtures.HealingPotion)!;

        Assert.Equal(Rarity.Common, potion.Rarity);
        Assert.Null(potion.Base);
        Assert.True(potion.Properties.IsEmpty);
    }

    [Fact]
    public void A_fixture_item_naming_no_property_is_refused_by_the_rules_context()
    {
        var content = ItemFixtures.Repository();
        var weapon = ItemFixtures.All[0];

        Assert.NotNull(RulesContext.Create(content, items: [weapon with { Properties = [PropertyRules.QuickdrawId] }]));
        var ex = Assert.Throws<ArgumentException>(() => RulesContext.Create(content, items: [weapon with { Properties = ["prop.nope"] }]));
        Assert.Contains("prop.nope", ex.Message, StringComparison.Ordinal);
    }

    // --- The Resolve refusals ---

    [Fact]
    public void A_fourth_property_is_refused()
    {
        var ex = Refused(Haft, ".properties.fixed",
            PropertyFixtures.Notable(Haft, Pike, "veryRare", "prop.long_haft", "prop.quickdraw", "prop.forestroke", "prop.lunging"));
        Assert.Contains("at most 3", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_duplicate_property_is_refused()
    {
        var ex = Refused(Haft, ".properties.fixed[1]", PropertyFixtures.Notable(Haft, Pike, "uncommon", "prop.quickdraw", "prop.quickdraw"));
        Assert.Contains("twice", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_second_whole_type_change_is_refused()
    {
        // Sum 2 is the uncommon budget, so only the two-type refusal can fire (lead's call 19).
        const string Two = "item.weapon.test_two_types";
        var ex = Refused(Two, ".properties.fixed[1]",
            PropertyFixtures.Notable(Two, Longsword, "uncommon", "prop.converted_bludgeoning", "prop.converted_piercing"));
        Assert.Contains("prop.converted_piercing", ex.Message, StringComparison.Ordinal);
        Assert.Contains("prop.converted_bludgeoning", ex.Message, StringComparison.Ordinal);
        // M1-17d-1 Task 9: the message is item-neutral ("whole-item"), since a shield can now hold a type change.
        Assert.Contains("second whole-item type change", ex.Message, StringComparison.Ordinal);
    }

    private static readonly (string File, Func<string, string> Edit)[] TwoTypeNotable =
    [
        .. PropertyFixtures.Property(
            """{"id": "prop.test_two_types", "table": "weaponMinor", "value": 1, "wave": "M1", "test": ["type"], "effectKinds": ["typeChange"], "typeChange": {"mode": "whole", "damageTypes": ["bludgeoning", "piercing"]}}""",
            "Test Two Types"),
        .. PropertyFixtures.Notable("item.weapon.test_two_types", Longsword, "common", "prop.test_two_types"),
    ];

    [Fact]
    public void A_two_type_record_deals_its_first_type()
    {
        // pin: passes at HEAD. A single record naming two types is one change; the first type is dealt.
        var content = ItemFixtures.RepositoryWith(TwoTypeNotable);
        var rules = RulesContext.Create(content);

        Assert.Equal(DamageType.Bludgeoning, Weapons.DamageTypeOf(rules, rules.FindItem("item.weapon.test_two_types")!));
    }

    [Fact]
    public void A_single_two_type_record_still_loads()
    {
        // pin: passes at HEAD; the positive control is A_second_whole_type_change_is_refused.
        var content = ItemFixtures.RepositoryWith(TwoTypeNotable);

        Assert.Equal(["prop.test_two_types"], content.Find<ItemDefinition>("item.weapon.test_two_types")!.Properties.ToArray());
    }

    [Fact]
    public void An_unknown_property_is_refused()
    {
        var ex = Refused(Haft, ".properties.fixed[0]", PropertyFixtures.Notable(Haft, Pike, "common", "prop.nope"));
        Assert.Contains("names no property", ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(NotInM1))]
    public void Every_property_carried_out_of_M1_is_refused(string id)
    {
        var ex = Refused(Test, ".properties.fixed[0]", PropertyFixtures.Notable(Test, Longsword, "common", id));
        Assert.Contains("owner answer 18", ex.Message, StringComparison.Ordinal);
        Assert.Contains(id == "prop.reaping" ? "M3" : "M2", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_later_wave_property_is_refused()
    {
        var ex = Refused(Test, ".properties.fixed[0]",
            [.. PropertyFixtures.Property(
                """{"id": "prop.test_later", "table": "weaponMinor", "value": 1, "wave": "M2", "test": ["economy"], "effectKinds": []}""",
                "Test Later"),
            .. PropertyFixtures.Notable(Test, Longsword, "common", "prop.test_later")]);
        Assert.Contains("M2", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_later_wave_property_record_alone_loads()
    {
        // Positive control for the row above: the fixture property itself loads.
        var content = ItemFixtures.RepositoryWith(PropertyFixtures.Property(
            """{"id": "prop.test_later", "table": "weaponMinor", "value": 1, "wave": "M2", "test": ["economy"], "effectKinds": []}""",
            "Test Later"));
        Assert.Equal(Wave.M2, content.Find<PropertyDefinition>("prop.test_later")!.Wave);
    }

    [Fact]
    public void Long_Haft_on_a_launcher_is_refused()
    {
        var ex = Refused(Test, ".properties.fixed[0]", PropertyFixtures.Notable(Test, "item.weapon.light_crossbow", "common", "prop.long_haft"));
        Assert.Contains("polearm", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Lunging_on_a_launcher_is_refused()
    {
        var ex = Refused(Test, ".properties.fixed[0]", PropertyFixtures.Notable(Test, "item.weapon.light_crossbow", "common", "prop.lunging"));
        Assert.Contains("melee", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_signature_of_another_verb_is_refused()
    {
        var ex = Refused(Test, ".properties.fixed[0]", PropertyFixtures.Notable(Test, "item.weapon.rapier", "common", "prop.settled_aim"));
        Assert.Contains("verb.aim", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_budget_mismatch_is_refused()
    {
        var ex = Refused(Haft, ".properties", PropertyFixtures.Notable(Haft, Pike, "common", "prop.long_haft", "prop.quickdraw"));
        Assert.Contains("2", ex.Message, StringComparison.Ordinal);
        Assert.Contains("budget is 1", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_mundane_item_with_a_property_is_refused()
    {
        var ex = Refused(Pike, ".properties",
            On(Items, Pike, "\"verb\": \"verb.receive\"}}", "\"verb\": \"verb.receive\"}, \"properties\": {\"fixed\": [\"prop.long_haft\"]}}"));
        Assert.Contains("budget is 0", ex.Message, StringComparison.Ordinal);
    }

    // --- The Read refusals ---

    [Fact]
    public void A_non_mundane_weapon_without_a_base_is_refused()
    {
        // M1-16e-1 Task 6: the notables. A common pike is also no base for Doorwarden's Pike, which sorts first and is
        // refused at its base; the flail has no notable.
        const string Flail = "item.weapon.flail";
        Assert.DoesNotContain(Catalogue.Content.All<ItemDefinition>(), i => i.Base == Flail);
        Refused(Flail, ".rarity", On(Items, Flail, "\"rarity\": \"mundane\"", "\"rarity\": \"common\""));
    }

    [Fact]
    public void A_mundane_weapon_with_a_base_is_refused()
    {
        Refused(Test, ".base", PropertyFixtures.Notable(Test, Longsword, "mundane"));
    }

    [Fact]
    public void A_base_of_another_family_is_refused()
    {
        var ex = Refused(Test, ".base",
            [.. PropertyFixtures.Notable(Test, Longsword, "common", "prop.quickdraw"),
            On(Items, Test, "\"family.longsword\"", "\"family.rapier\"")]);
        Assert.Contains("family", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_base_that_is_itself_a_notable_is_refused()
    {
        Refused("item.weapon.test_b", ".base",
            [.. PropertyFixtures.Notable("item.weapon.test_a", Longsword, "common", "prop.quickdraw"),
            .. PropertyFixtures.Notable("item.weapon.test_b", "item.weapon.test_a", "common", "prop.quickdraw")]);
    }

    [Fact]
    public void A_base_naming_no_item_is_refused()
    {
        Refused(Test, ".base",
            [.. PropertyFixtures.Notable(Test, Longsword, "common", "prop.quickdraw"),
            On(Items, Test, "\"base\": \"item.weapon.longsword\"", "\"base\": \"item.weapon.nope\"")]);
    }

    [Fact]
    public void A_notable_that_writes_its_own_weapon_block_is_refused()
    {
        var ex = Refused(Test, ".weapon",
            [.. PropertyFixtures.Notable(Test, Longsword, "common", "prop.quickdraw"),
            On(Items, Test, "\"base\":", "\"weapon\": {\"dice\": [\"1d8\"], \"versatileDice\": \"1d10\", \"damageType\": \"slashing\", \"hands\": \"versatile\", \"reach\": 1, \"verb\": \"verb.parry\"}, \"base\":")]);
        Assert.Contains("takes its base's weapon block", ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("base", "\"base\": \"item.weapon.longsword\"")]
    [InlineData("properties", "\"properties\": {\"fixed\": []}")]
    public void Properties_on_a_non_weapon_are_refused(string key, string json)
    {
        var ex = Refused(ItemFixtures.HealingPotion, "." + key,
            On(Items, ItemFixtures.HealingPotion, "\"beltable\": true}", "\"beltable\": true, " + json + "}"));
        Assert.Contains("M1-17", ex.Message, StringComparison.Ordinal);
    }

    // --- Helpers ---

    // Loading the edited repository fails at $.items[<index of id>]<member> in the items file.
    private static ContentLoadException Refused(string id, string member, params (string File, Func<string, string> Edit)[] edits)
    {
        var files = ItemFixtures.EditedRepository(edits);
        var ex = Assert.Throws<ContentLoadException>(() => ContentLoader.Load(files));
        Assert.Equal((Items, $"$.items[{PropertyFixtures.ItemIndex(files, id)}]{member}"), (ex.File, ex.Field));
        return ex;
    }

    // Replaces `from` with `to` on the line of record `id`, asserting `from` is there.
    private static (string File, Func<string, string> Edit) On(string file, string id, string from, string to) =>
        (file, text =>
        {
            int start = text.IndexOf($"{{\"id\": \"{id}\"", StringComparison.Ordinal);
            Assert.True(start >= 0, $"no record \"{id}\" in {file}");
            int lineStart = text.LastIndexOf('\n', start) + 1;
            int end = text.IndexOf('\n', start) + 1;
            string line = text[lineStart..end];
            Assert.Contains(from, line, StringComparison.Ordinal);
            return text[..lineStart] + line.Replace(from, to, StringComparison.Ordinal) + text[end..];
        });
}
