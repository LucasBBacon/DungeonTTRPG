using System.Collections.Immutable;
using Dungeon.Core.Canonical;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using Dungeon.Core.Items;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// The item sub-records <c>armour{armourCategory, verb}</c> and <c>shield{kind, bash?}</c> (M1-17a Task 4; AR 16.1,
/// AR 10.1–10.2; lead's calls 7, 8 and 9). The fixture records carry ids that never ship (<c>family.test.*</c>,
/// <c>item.armour.test_leather</c>, <c>item.shield.test_shield</c>), so these tests pass unedited once Task 5's content
/// is in: a repeated id would be refused by <c>ContentLoader.RejectDuplicateIds</c>. Each record is inserted in ordinal
/// place among its kin, as <see cref="PropertyFixtures.Notable"/> does.
/// </summary>
public class ArmourItemTests
{
    private const string Strings = "strings/en.json";

    private const string LeatherId = "item.armour.test_leather";
    private const string ShieldId = "item.shield.test_shield";

    private const string LeatherFamily =
        """{"id": "family.test.leather", "category": "armour", "wave": "M1", "armourCategory": "light", "strengthClass": "none", "verb": "averb.supple"}""";

    private const string ShieldFamily =
        """{"id": "family.test.shield", "category": "shield", "wave": "M1", "strengthClass": "none"}""";

    private const string LeatherArmour = """, "armour": {"armourCategory": "light", "verb": "averb.supple"}""";

    private const string Leather =
        """{"id": "item.armour.test_leather", "family": "family.test.leather", "category": "armour", "rarity": "mundane", "size": 2, "equip": {"slot": "armour"}, "beltable": false"""
        + LeatherArmour + "}";

    private const string Bash = """, "bash": {"dice": ["1d4"], "damageType": "bludgeoning", "verb": "verb.push"}""";

    private const string ShieldBlock = ", \"shield\": {\"kind\": \"shield\"" + Bash + "}";

    private const string Shield =
        """{"id": "item.shield.test_shield", "family": "family.test.shield", "category": "shield", "rarity": "mundane", "size": 2, "equip": {"slot": "offHand"}, "beltable": false"""
        + ShieldBlock + "}";

    // --- Loading ---

    [Fact]
    public void An_armour_item_loads_with_its_block()
    {
        var item = ItemFixtures.RepositoryWith(Edits()).Find<ItemDefinition>(LeatherId)!;

        Assert.Equal(new ArmourItem(ArmourCategory.Light, "averb.supple"), item.Armour);
        Assert.Null(item.Shield);
        Assert.Null(item.Weapon);
    }

    [Fact]
    public void A_shield_item_loads_with_kind_and_bash()
    {
        var item = ItemFixtures.RepositoryWith(Edits()).Find<ItemDefinition>(ShieldId)!;

        Assert.Equal(ShieldKind.Shield, item.Shield!.Kind);
        Assert.Equal([new WeaponDice(1, 4)], item.Shield.Bash!.Dice.ToArray());
        Assert.Equal(DamageType.Bludgeoning, item.Shield.Bash.DamageType);
        Assert.Equal("verb.push", item.Shield.Bash.Verb);
        Assert.Null(item.Armour);
        Assert.Null(item.Weapon);
    }

    [Fact]
    public void An_item_of_a_family_without_a_verb_loads()
    {
        // Review Focus 6: a family with no verb is AR 17.1 rule 1's check (content.AR171.OneVerb), so the item-equals-family
        // refusal leaves it alone and rule 1's failing fixture loads.
        string noVerb = LeatherFamily.Replace(""", "verb": "averb.supple"}""", "}", StringComparison.Ordinal);
        Assert.NotEqual(LeatherFamily, noVerb);

        var content = ItemFixtures.RepositoryWith(Edits(leatherFamily: noVerb));

        Assert.Null(content.Find<FamilyDefinition>("family.test.leather")!.Armour!.Verb);
        Assert.Equal("averb.supple", content.Find<ItemDefinition>(LeatherId)!.Armour!.Verb);
    }

    // --- Refusals ---

    [Theory]
    [InlineData("leather", LeatherArmour, "", "armour", "an armour block")]
    [InlineData("shield", ShieldBlock, "", "shield", "a shield block")]
    [InlineData("shield", ShieldBlock, ShieldBlock + LeatherArmour, "armour", "only armour has an armour block")]
    [InlineData("leather", "\"armourCategory\": \"light\"", "\"armourCategory\": \"heavy\"", "armour.armourCategory", "must equal")]
    [InlineData("leather", "\"verb\": \"averb.supple\"", "\"verb\": \"averb.ringed\"", "armour.verb", "must equal")]
    [InlineData("leather", "\"verb\": \"averb.supple\"", "\"verb\": \"averb.none\"", "armour.verb", "names no armour verb")]
    [InlineData("leather", "\"verb\": \"averb.supple\"", "\"verb\": \"averb.supple\", \"armourValue\": 12", "armour.armourValue", "armourValue")]
    [InlineData("leather", "\"verb\": \"averb.supple\"", "\"verb\": \"averb.supple\", \"stealth\": -5", "armour.stealth", "stealth")]
    [InlineData("shield", "\"kind\": \"shield\"", "\"kind\": \"buckler\"", "shield.kind", "M2")]
    [InlineData("shield", "\"kind\": \"shield\"", "\"kind\": \"tower\"", "shield.kind", "Later")]
    [InlineData("shield", Bash, "", "shield.bash", "bash")]
    [InlineData("shield", "\"verb\": \"verb.push\"", "\"verb\": \"verb.push\", \"riderFlag\": true", "shield.bash.riderFlag", "riderFlag")]
    [InlineData("shield", "[\"1d4\"]", "[\"1d5\"]", "shield.bash.dice[0]", "5")]
    [InlineData("shield", "\"verb\": \"verb.push\"", "\"verb\": \"verb.none\"", "shield.bash.verb", "names no verb")]
    [InlineData("shield", "\"verb\": \"verb.push\"", "\"verb\": \"averb.supple\"", "shield.bash.verb", "names no verb")]
    [InlineData("shield", "\"kind\": \"shield\"", "\"kind\": \"shield\", \"grants\": {}", "shield.grants", "grants")]
    [InlineData("shield", "\"kind\": \"shield\"", "\"kind\": \"shield\", \"strengthClass\": \"none\"", "shield.strengthClass", "strengthClass")]
    public void Item_sub_record_refusals(string record, string from, string to, string field, string fragment)
    {
        string line = record == "leather" ? Leather : Shield;
        string id = record == "leather" ? LeatherId : ShieldId;
        Assert.Contains(from, line, StringComparison.Ordinal);
        string changed = line.Replace(from, to, StringComparison.Ordinal);
        Assert.NotEqual(line, changed);

        var files = ItemFixtures.EditedRepository(Edits(
            leather: record == "leather" ? changed : Leather,
            shield: record == "shield" ? changed : Shield));
        var ex = Assert.Throws<ContentLoadException>(() => ContentLoader.Load(files));

        Assert.Equal((ItemsKind.File, $"$.items[{PropertyFixtures.ItemIndex(files, id)}].{field}"), (ex.File, ex.Field));
        Assert.Contains(fragment, ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("leather")]
    [InlineData("shield")]
    public void An_item_of_a_later_wave_armour_or_shield_family_is_refused(string record)
    {
        // Final review RL-2: the weapon stub refusal (WeaponRecordTests.An_item_of_a_later_wave_stub_family_is_refused)
        // covers armour and shield families too, so an M2 family's item cannot load before its step.
        string family = record == "leather" ? LeatherFamily : ShieldFamily;
        string later = family.Replace("\"wave\": \"M1\"", "\"wave\": \"M2\"", StringComparison.Ordinal);
        Assert.NotEqual(family, later);
        string id = record == "leather" ? LeatherId : ShieldId;

        var files = ItemFixtures.EditedRepository(record == "leather" ? Edits(leatherFamily: later) : Edits(shieldFamily: later));
        var ex = Assert.Throws<ContentLoadException>(() => ContentLoader.Load(files));

        Assert.Equal((ItemsKind.File, $"$.items[{PropertyFixtures.ItemIndex(files, id)}].family"), (ex.File, ex.Field));
        Assert.Contains("is a M2 stub; its step fills it", ex.Message, StringComparison.Ordinal);
    }

    // --- The canonical bytes ---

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
    public void Each_sub_record_field_is_in_the_canonical_bytes(int field)
    {
        var content = ItemFixtures.RepositoryWith(Edits());
        var leather = content.Find<ItemDefinition>(LeatherId)!;
        var shield = content.Find<ItemDefinition>(ShieldId)!;
        var bash = shield.Shield!.Bash!;
        var (before, after) = field switch
        {
            0 => (leather, leather with { Armour = leather.Armour! with { Category = ArmourCategory.Medium } }),
            1 => (leather, leather with { Armour = leather.Armour! with { Verb = "averb.ringed" } }),
            2 => (shield, shield with { Shield = shield.Shield with { Bash = null } }),
            3 => (shield, shield with { Shield = shield.Shield with { Bash = bash with { Dice = [new WeaponDice(1, 6)] } } }),
            4 => (shield, shield with { Shield = shield.Shield with { Bash = bash with { DamageType = DamageType.Piercing } } }),
            5 => (shield, shield with { Shield = shield.Shield with { Bash = bash with { Verb = "verb.topple" } } }),
            6 => (leather, leather with { Armour = null }),
            7 => (shield, shield with { Shield = null }),
            _ => (leather, leather with { Shield = shield.Shield }),
        };

        Assert.NotEqual(CanonicalWriter.Serialize(before), CanonicalWriter.Serialize(after));
    }

    [Fact]
    public void The_shield_kind_is_written_to_the_canonical_bytes()
    {
        // ShieldKind has one member in M1 (lead's call 8), so no other defined kind can show a byte change. An undefined
        // kind throws from CanonicalWriter.Enum, which shows the writer writes the field.
        var shield = ItemFixtures.RepositoryWith(Edits()).Find<ItemDefinition>(ShieldId)!;

        Assert.Throws<ArgumentException>(() =>
            CanonicalWriter.Serialize(shield with { Shield = shield.Shield! with { Kind = (ShieldKind)1 } }));
    }

    // The fixture families, items and name strings, each in ordinal place.
    private static (string File, Func<string, string> Edit)[] Edits(
        string leatherFamily = LeatherFamily, string leather = Leather, string shield = Shield, string shieldFamily = ShieldFamily) =>
    [
        (FamiliesKind.File, text => PropertyFixtures.InsertOrdinal(
            PropertyFixtures.InsertOrdinal(text, "id", "family.test.leather", leatherFamily), "id", "family.test.shield", shieldFamily)),
        (ItemsKind.File, text => PropertyFixtures.InsertOrdinal(
            PropertyFixtures.InsertOrdinal(text, "id", LeatherId, leather), "id", ShieldId, shield)),
        (Strings, text => PropertyFixtures.InsertOrdinal(
            PropertyFixtures.InsertOrdinal(text, "key", LeatherId + ".name", PropertyFixtures.StringLine(LeatherId + ".name", "Test Leather", "name")),
            "key",
            ShieldId + ".name",
            PropertyFixtures.StringLine(ShieldId + ".name", "Test Shield", "name"))),
    ];
}
