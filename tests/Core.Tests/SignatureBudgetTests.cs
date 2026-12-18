using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// The signature line (ITEMS 12.5; M1-17d-1 Task 3, lead's call 5; critic S5): an item flagged <c>"signature": true</c>
/// carries one value-1 <c>properties.authored</c> line outside <see cref="PropertyRules.Budget"/>. Every reader and every
/// gate sees the authored line, listed after the fixed ones; only the budget sum leaves it out (Review Focus 1).
/// <c>oncePerRun</c>, the echo check and the cache placement are M1-33's. Fixtures only.
/// </summary>
public class SignatureBudgetTests
{
    private const string Items = ItemsKind.File;
    private const string ChainMail = ItemFixtures.ChainMail;
    private const string Id = "item.armour.test_signature";

    [Fact]
    public void A_signature_loads_with_one_authored_line_outside_its_budget()
    {
        // Uncommon's budget is 2: Adamant and Forewarned spend it; Unbowed is the authored line.
        var item = ItemFixtures.RepositoryWith(
            PropertyFixtures.Signature(Id, ChainMail, "uncommon", "prop.unbowed", "prop.adamant", "prop.forewarned"))
            .Find<ItemDefinition>(Id)!;

        Assert.True(item.Signature);
        Assert.Equal("prop.unbowed", item.AuthoredProperty);
    }

    [Fact]
    public void Properties_lists_fixed_then_authored_and_every_gate_reads_it()
    {
        // Review Focus 1: the authored line is the third entry of Properties, so every reader sees it.
        var content = ItemFixtures.RepositoryWith(
            PropertyFixtures.Signature(Id, ChainMail, "uncommon", "prop.unbowed", "prop.adamant", "prop.forewarned"));
        var item = content.Find<ItemDefinition>(Id)!;

        Assert.Equal(["prop.adamant", "prop.forewarned", "prop.unbowed"], item.Properties.ToArray());
        var rules = RulesContext.Create(content);
        Assert.Equal(
            ["prop.adamant", "prop.forewarned", "prop.unbowed"],
            Properties.Of(rules, rules.FindItem(Id)!).Select(p => p.Id).ToArray());

        // Eligibility reads the authored line: Unbowed never sits on hide.
        var hide = Refused(Id, ".properties.authored",
            PropertyFixtures.Signature(Id, "item.armour.hide", "uncommon", "prop.unbowed", "prop.adamant", "prop.forewarned"));
        Assert.Contains("never sits on \"family.hide\"", hide.Message, StringComparison.Ordinal);

        // So does the M1 gate (owner answer 18).
        var reaping = Refused(Id, ".properties.authored",
            PropertyFixtures.Signature(Id, ChainMail, "uncommon", "prop.reaping", "prop.adamant", "prop.forewarned"));
        Assert.Contains("carried out of M1", reaping.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("authored without signature", ".properties.authored", "only a signature carries an authored line")]
    [InlineData("signature without authored", ".signature", "a signature carries one authored line")]
    [InlineData("signature on a mundane row", ".signature", "only a notable is a signature")]
    [InlineData("authored on a mundane row", ".properties.authored", "only a signature carries an authored line")]
    [InlineData("authored of value 2", ".properties.authored", "the authored line \"prop.muffled\" has value 2")]
    [InlineData("authored repeating a fixed line", ".properties.authored", "appears twice")]
    [InlineData("fixed short of the budget", ".properties", "an authored line is outside it")]
    [InlineData("three fixed lines plus authored", ".properties.fixed", "at most 3")]
    public void A_signature_refusal_is_refused(string row, string member, string fragment)
    {
        string id = row.Contains("mundane", StringComparison.Ordinal) ? ChainMail : Id;
        (string File, Func<string, string> Edit)[] edits = row switch
        {
            "authored without signature" =>
                [.. Standard, On(Items, Id, "\"signature\": true, ", "")],
            "signature without authored" =>
                [.. Standard, On(Items, Id, ", \"authored\": \"prop.unbowed\"", "")],
            "signature on a mundane row" =>
                [OnMundane("\"signature\": true, \"properties\": {\"fixed\": [], \"authored\": \"prop.unbowed\"}")],
            "authored on a mundane row" =>
                [OnMundane("\"properties\": {\"fixed\": [], \"authored\": \"prop.unbowed\"}")],
            "authored of value 2" =>
                PropertyFixtures.Signature(Id, ChainMail, "uncommon", "prop.muffled", "prop.adamant", "prop.forewarned"),
            "authored repeating a fixed line" =>
                PropertyFixtures.Signature(Id, ChainMail, "uncommon", "prop.adamant", "prop.adamant", "prop.forewarned"),
            "fixed short of the budget" =>
                PropertyFixtures.Signature(Id, ChainMail, "uncommon", "prop.unbowed", "prop.adamant"),
            "three fixed lines plus authored" =>
                PropertyFixtures.Signature(Id, ChainMail, "rare", "prop.unbowed", "prop.adamant", "prop.forewarned", "prop.fitted"),
            _ => throw new ArgumentOutOfRangeException(nameof(row), row, "Unknown row."),
        };

        var ex = Refused(id, member, edits);
        Assert.Contains(fragment, ex.Message, StringComparison.Ordinal);
    }

    // The loading signature of the first test.
    private static (string File, Func<string, string> Edit)[] Standard =>
        PropertyFixtures.Signature(Id, ChainMail, "uncommon", "prop.unbowed", "prop.adamant", "prop.forewarned");

    // Adds `json` to the mundane, base-less chain mail row.
    private static (string File, Func<string, string> Edit) OnMundane(string json) =>
        On(Items, ChainMail, "\"verb\": \"averb.ringed\"}}", "\"verb\": \"averb.ringed\"}, " + json + "}");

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
