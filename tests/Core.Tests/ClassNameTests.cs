using Dungeon.Core.ClassModel;
using Dungeon.Core.Content;
using Dungeon.Core.Validation;
using Dungeon.Core.Validation.Checks;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;

namespace Dungeon.Core.Tests;

/// <summary>M1-19a Task 6: the class layer feeds the naming checks (CL 10, 12.2 <c>NameCollision</c>; V7, V24) and <c>content.CL10.ClassNames</c>.</summary>
public class ClassNameTests
{
    private const string Strings = "strings/en.json";
    private const string Classes = ClassesKind.File;

    [Fact]
    public void The_class_kinds_name_their_records()
    {
        var set = ItemFixtures.Repository();
        var names = ContentKinds.All.OfType<INamedRecordSource>().SelectMany(s => s.NamedRecords(set)).ToList();

        Assert.Equal(
            ["Vanguard", "Patch Up", "Techniques", "Onslaught", "Momentum", "Empower", "Hew", "Press", "Bar the Way", "Weaponmaster", "Practised Hand", "Drive Through", "Grim Resolve", "Pivot"],
            names.Select(n => n.DisplayName));
        Assert.Equal(["class", .. Enumerable.Repeat("ability", 8), "subclass", .. Enumerable.Repeat("ability", 4)], names.Select(n => n.Category));
        Assert.All(names, n => Assert.False(n.Internal));
        Assert.Equal((Classes, "$.classes[0].features[0].id", "feature.vanguard.patch_up.name"), (names[1].File, names[1].Field, names[1].DisplayKey));
    }

    // A result is cached by the digest of the files a check reads, and the names come from the strings file.
    [Fact]
    public void The_naming_checks_read_the_strings_file()
    {
        IStaticCheck[] checks = [new NameRegistryCheck(), new R1ExactEqualityCheck(), new R2RetiredReusedCheck(), new R6InternalByKeyCheck(), new ClassNamesCheck()];
        Assert.All(checks, c => Assert.Contains(Strings, c.Reads));
        Assert.All(checks, c => Assert.Contains(Classes, c.Reads));
    }

    [Theory]
    [InlineData("\"Hew\"", "\"Prone\"")] // a condition
    [InlineData("\"Hew\"", "\"cleave\"")] // a weapon verb, ignoring case
    [InlineData("\"Hew\"", "\"Dash\"")] // a universal action
    [InlineData("\"Hew\"", "\"Low Stance\"")] // a property
    [InlineData("\"Hew\"", "\" low  Stance \"")] // the same, whatever the spaces around and between the words
    public void A_class_name_equal_to_another_name_fails(string from, string to) =>
        Fails(new ClassNamesCheck(), OptionsKind.File, "$.options[1].id", Swap(Strings, from, to));

    // Every name string that is not the class layer's is another layer's: no list of key prefixes to keep up to date.
    [Fact]
    public void A_class_name_equal_to_a_name_under_an_unknown_key_prefix_fails() =>
        Fails(
            new ClassNamesCheck(),
            OptionsKind.File,
            "$.options[1].id",
            Append(Strings, "{\"key\": \"zzz.probe.name\", \"text\": \"Hew\", \"field\": \"name\"}"));

    [Fact]
    public void A_ladder_name_equal_to_a_feature_name_fails_at_the_ladder() =>
        Fails(new ClassNamesCheck(), Classes, "$.classes[0].ladder[1].options[1]", Swap(Strings, "\"Pivot\"", "\"Patch up\""));

    [Fact]
    public void A_retired_ability_name_on_a_feature_fails_V24() =>
        Fails(new R2RetiredReusedCheck(), Classes, "$.classes[0].features[0].id", Swap(Strings, "\"Patch Up\"", "\"Second Wind\""));

    [Fact]
    public void Two_class_records_with_one_display_name_fail_V24() =>
        Fails(new R1ExactEqualityCheck(), StancesKind.File, "$.stances[0].id", Swap(Strings, "\"Bar the Way\"", "\"Press\""));

    private static void Fails(IStaticCheck check, string file, string field, params (string File, Func<string, string> Edit)[] edits)
    {
        Assert.All(edits, e => Assert.Contains(e.File, check.Reads)); // an edit that changes the result is of a declared file
        var failure = Assert.Single(check.Run(ItemFixtures.RepositoryWith(edits)));
        Assert.Equal((check.Id, file, field), (failure.Check, failure.File, failure.Field));
    }
}
