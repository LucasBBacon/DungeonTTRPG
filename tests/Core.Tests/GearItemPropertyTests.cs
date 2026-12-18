using Dungeon.Core.Canonical;
using Dungeon.Core.Content;
using Dungeon.Core.Items;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// Armour and shield items carry a base and properties (M1-17d-1 Task 3; lead's calls 1, 6 and 9; critic S10, S11): the
/// non-weapon refusal is lifted for armour and shields, a notable takes its base's <c>armour{}</c> or <c>shield{}</c>,
/// <see cref="PropertyRules.Carries"/> maps each table to the categories that hold it, gear eligibility is read at load,
/// and <c>notWith</c> is refused in either order. Fixtures only: the real notables are Task 4's.
/// </summary>
public class GearItemPropertyTests
{
    private const string Items = ItemsKind.File;
    private const string Shield = ItemFixtures.Shield;
    private const string ChainMail = ItemFixtures.ChainMail;

    // --- Loading ---

    [Theory]
    [InlineData("item.armour.test_fitted_mail", ChainMail, "common", new[] { "prop.fitted" })]
    [InlineData("item.shield.test_wicket", Shield, "common", new[] { "prop.heavy_push" })]
    [InlineData("item.shield.test_quickdraw_shield", Shield, "common", new[] { "prop.quickdraw" })]
    [InlineData("item.armour.test_ghost", "item.armour.leather", "common", new[] { "prop.ghost_step" })]
    [InlineData("item.shield.test_spiked_quick", Shield, "uncommon", new[] { "prop.spiked_boss", "prop.quickdraw" })]
    public void An_armour_and_a_shield_notable_load(string id, string baseId, string rarity, string[] properties)
    {
        // The Spiked Boss + Quickdraw row loads: W 21.1 rule 11 is Task 5's static check, not a refusal.
        var content = ItemFixtures.RepositoryWith(PropertyFixtures.Notable(id, baseId, rarity, properties));
        var item = content.Find<ItemDefinition>(id)!;
        var b = content.Find<ItemDefinition>(baseId)!;

        Assert.Equal(b.Category, item.Category);
        Assert.Equal(baseId, item.Base);
        Assert.Equal(properties, item.Properties.ToArray());
        Assert.Null(item.Weapon);
        if (b.Category == ItemCategory.Armour)
        {
            Assert.NotNull(item.Armour);
            Assert.Equal(CanonicalWriter.Serialize(b.Armour!), CanonicalWriter.Serialize(item.Armour!));
            Assert.Null(item.Shield);
        }
        else
        {
            Assert.Equal(ItemCategory.Shield, item.Category);
            Assert.NotNull(item.Shield);
            Assert.Equal(CanonicalWriter.Serialize(b.Shield!), CanonicalWriter.Serialize(item.Shield!));
            Assert.Null(item.Armour);
        }
    }

    // --- The Resolve refusals ---

    [Theory]
    [InlineData("item.weapon.test_x", "item.weapon.longsword", "common", "prop.fitted", "armourMinor table; a weapon takes")]
    [InlineData("item.shield.test_x", Shield, "common", "prop.lunging", "not eligible on a shield")]
    [InlineData("item.armour.test_x", ChainMail, "common", "prop.spiked_boss", "shieldMinor table; armour takes")]
    [InlineData("item.shield.test_x", Shield, "uncommon", "prop.proof_fire", "armourMajor table; a shield takes")]
    [InlineData("item.armour.test_x", "item.armour.hide", "common", "prop.ghost_step", "this armour's verb is averb.sure_footed")]
    [InlineData("item.shield.test_x", Shield, "common", "prop.floorer", "this shield's bash verb is verb.push")]
    [InlineData("item.armour.test_x", "item.armour.hide", "common", "prop.fitted", "needs heavy armour; \"family.hide\" is medium")]
    [InlineData("item.armour.test_x", "item.armour.hide", "common", "prop.unbowed", "never sits on \"family.hide\"")]
    [InlineData("item.armour.test_x", "item.armour.chain_shirt", "common", "prop.shadowed", "needs light armour")]
    public void A_property_on_the_wrong_carrier_is_refused(string id, string baseId, string rarity, string property, string fragment)
    {
        var ex = Refused(id, ".properties.fixed[0]", PropertyFixtures.Notable(id, baseId, rarity, property));
        Assert.Contains($"\"{property}\" ", ex.Message, StringComparison.Ordinal);
        Assert.Contains(fragment, ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Fitted_and_Muffled_never_share_an_item_in_either_order()
    {
        // Review Focus 2 (critic S10): Muffled names Fitted in notWith; the refusal lands on the later line either way.
        const string Id = "item.armour.test_quiet_fitted";
        var muffledFirst = Refused(Id, ".properties.fixed[1]", PropertyFixtures.Notable(Id, ChainMail, "rare", "prop.muffled", "prop.fitted"));
        Assert.Contains("\"prop.fitted\" never shares an item with \"prop.muffled\"", muffledFirst.Message, StringComparison.Ordinal);

        var fittedFirst = Refused(Id, ".properties.fixed[1]", PropertyFixtures.Notable(Id, ChainMail, "rare", "prop.fitted", "prop.muffled"));
        Assert.Contains("\"prop.muffled\" never shares an item with \"prop.fitted\"", fittedFirst.Message, StringComparison.Ordinal);
    }

    // --- The Read refusals ---

    [Theory]
    [InlineData("base", "\"base\": \"item.potion.healing\"")]
    [InlineData("properties", "\"properties\": {\"fixed\": []}")]
    [InlineData("signature", "\"signature\": true")]
    public void A_non_gear_item_with_a_base_properties_or_signature_is_refused(string key, string json)
    {
        var ex = Refused(ItemFixtures.HealingPotion, "." + key,
            On(Items, ItemFixtures.HealingPotion, "\"beltable\": true}", "\"beltable\": true, " + json + "}"));
        Assert.Contains("weapon, armour or shield item (M1-17d-1)", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_armour_notable_writing_its_armour_block_is_refused()
    {
        const string Id = "item.armour.test_x";
        var ex = Refused(Id, ".armour",
            [.. PropertyFixtures.Notable(Id, ChainMail, "common", "prop.fitted"),
            On(Items, Id, "\"base\":", "\"armour\": {\"armourCategory\": \"heavy\", \"verb\": \"averb.ringed\"}, \"base\":")]);
        Assert.Contains("takes its base's armour block", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_base_of_another_category_is_refused()
    {
        const string Id = "item.armour.test_bad_base";
        var ex = Refused(Id, ".base",
            [.. PropertyFixtures.Notable(Id, ChainMail, "common", "prop.fitted"),
            On(Items, Id, "\"base\": \"item.armour.chain_mail\"", "\"base\": \"item.shield.shield\"")]);
        Assert.Contains("is a shield", ex.Message, StringComparison.Ordinal);
    }

    // --- Helpers (as ItemPropertiesTests') ---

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
