using Dungeon.Core.Content;
using Dungeon.Core.Items;
using Dungeon.Core.Validation;
using Dungeon.Core.Validation.Checks;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-16a Task 7a (plan call 6; W 21.1 on the M1 data, first half): rules 1, 2, 3, 5, 8 and 15 as <c>content.W211.*</c>
/// static checks, each passing on the repository's <c>content/</c> and failing on a fixture that still loads; rules 4, 5
/// (the stored attack ability) and 8 (a written threshold or training) as load refusals.
/// </summary>
public class W211CheckTests
{
    private const string Families = FamiliesKind.File;
    private const string Items = ItemsKind.File;
    private const string Verbs = VerbsKind.File;
    private const string Strings = "strings/en.json";
    private const string Greyed = "naming/greyed_reasons.json";

    public static TheoryData<string> Checks => new()
    {
        "content.W211.OneVerb",
        "content.W211.VerbWave",
        "content.W211.Reach",
        "content.W211.LauncherRange",
        "content.W211.StrainedNamed",
        "content.W211.Improvised",
    };

    [Theory]
    [MemberData(nameof(Checks))]
    public void Each_check_is_registered_and_passes_on_the_repository_content(string id)
    {
        var check = Assert.Single(StaticChecks.All, c => c.Id.Value == id);
        Assert.NotNull(Catalogue.Content.Find<CheckRow>(id));
        Assert.Empty(check.Run(Catalogue.Content));
    }

    // --- Rule 1 ---

    [Fact]
    public void Rule_1_a_built_family_without_a_verb_fails()
    {
        var set = ItemFixtures.RepositoryWith(On(Families, "family.mace", ", \"verb\": \"verb.topple\"", ""));
        Fails(new OneVerbCheck(), set, Families, $"$.families[{Index(Families, "family.mace")}].verb");
    }

    [Fact]
    public void Rule_1_an_item_with_another_verb_than_its_family_fails()
    {
        var set = ItemFixtures.RepositoryWith(On(Items, "item.weapon.mace", "\"verb.topple\"", "\"verb.push\""));
        Fails(new OneVerbCheck(), set, Items, $"$.items[{Index(Items, "item.weapon.mace")}].weapon.verb");
    }

    [Fact]
    public void Rule_1_runs_over_stubs()
    {
        var set = ItemFixtures.RepositoryWith(On(Families, "family.battleaxe", ", \"verb\": \"verb.cleave\"", ""));
        Fails(new OneVerbCheck(), set, Families, $"$.families[{Index(Families, "family.battleaxe")}].verb");
    }

    // --- Rule 2 ---

    [Fact]
    public void Rule_2_a_family_earlier_than_its_verb_fails()
    {
        var set = ItemFixtures.RepositoryWith(
            [.. TestVerb("M2"),
            On(Families, "family.mace", "\"verb.topple\"", "\"verb.test\""),
            On(Items, "item.weapon.mace", "\"verb.topple\"", "\"verb.test\"")]);
        Fails(new VerbWaveCheck(), set, Families, $"$.families[{Index(Families, "family.mace")}].verb");
    }

    [Fact]
    public void Rule_2_a_verb_naming_an_unloaded_condition_fails()
    {
        var set = ItemFixtures.RepositoryWith(On(Verbs, "verb.topple", "\"cond.prone\"", "\"cond.helped\""));
        Fails(new VerbWaveCheck(), set, Verbs, $"$.verbs[{Index(Verbs, "verb.topple")}].conditionsUsed[0]");
    }

    [Fact]
    public void Rule_2_counts_core_conditions_as_loaded()
    {
        var set = ItemFixtures.RepositoryWith(On(Verbs, "verb.topple", "\"cond.prone\"", "\"cond.steeled\""));
        Assert.Empty(new VerbWaveCheck().Run(set));
    }

    [Fact]
    public void Rule_2_reads_stubs()
    {
        // The battleaxe stub (M2) names the M1 Cleave, and the whip stub (M2) the stub verb Hook (M2): both pass.
        Assert.Equal(Wave.M2, Catalogue.Content.Find<FamilyDefinition>("family.battleaxe")!.Wave);
        Assert.Equal("verb.cleave", Catalogue.Content.Find<FamilyDefinition>("family.battleaxe")!.Verb);
        Assert.Equal("verb.hook", Catalogue.Content.Find<FamilyDefinition>("family.whip")!.Verb);
        Assert.Equal(Wave.M2, Catalogue.Content.Find<VerbDefinition>("verb.hook")!.Wave);
        Assert.Empty(new VerbWaveCheck().Run(Catalogue.Content));

        // A stub of wave M2 naming a verb of wave Later fails.
        var set = ItemFixtures.RepositoryWith(
            [.. TestVerb("Later"), On(Families, "family.battleaxe", "\"verb.cleave\"", "\"verb.test\"")]);
        Fails(new VerbWaveCheck(), set, Families, $"$.families[{Index(Families, "family.battleaxe")}].verb");
    }

    // --- Rule 3 ---

    [Fact]
    public void Rule_3_reach_above_reachMax_fails()
    {
        var set = ItemFixtures.RepositoryWith(On(Items, "item.weapon.pike", "\"reach\": 2", "\"reach\": 4"));
        Fails(new ReachCheck(), set, Items, $"$.items[{Index(Items, "item.weapon.pike")}].weapon.reach");
    }

    [Fact]
    public void Rule_3_minReach_above_reach_fails()
    {
        var set = ItemFixtures.RepositoryWith(On(Items, "item.weapon.pike", "\"minReach\": 2", "\"minReach\": 3"));
        Fails(new ReachCheck(), set, Items, $"$.items[{Index(Items, "item.weapon.pike")}].weapon.minReach");
    }

    [Fact]
    public void Rule_3_minReach_2_without_an_improvised_close_attack_fails()
    {
        var set = ItemFixtures.RepositoryWith(
            On(Families, "family.pike", ", \"improvised\": {\"dice\": [\"1d6\"], \"haftStrike\": true}", ""));
        Fails(new ReachCheck(), set, Items, $"$.items[{Index(Items, "item.weapon.pike")}].weapon.minReach");
    }

    [Fact]
    public void Rule_3_reach_3_with_minReach_1_fails()
    {
        var set = ItemFixtures.RepositoryWith(
            On(Items, "item.weapon.pike", "\"reach\": 2, \"minReach\": 2", "\"reach\": 3, \"minReach\": 1"));
        Fails(new ReachCheck(), set, Items, $"$.items[{Index(Items, "item.weapon.pike")}].weapon.minReach");
    }

    // --- Rule 4 (load refusals) ---

    [Fact]
    public void Rule_4_a_two_hander_that_is_not_bulky_is_refused()
    {
        string at = $"$.items[{Index(Items, "item.weapon.greataxe")}]";
        Refused(Items, at + ".size", On(Items, "item.weapon.greataxe", "\"size\": 2", "\"size\": 1"));
        Refused(
            Items,
            at + ".equip.slot",
            On(Items, "item.weapon.greataxe", "\"size\": 2, \"equip\": {\"slot\": \"twoHand\"}", "\"size\": 1, \"equip\": {\"slot\": \"mainHand\"}"));
    }

    // --- Rule 5 ---

    [Fact]
    public void Rule_5_a_launcher_without_range_fails()
    {
        var set = ItemFixtures.RepositoryWith(On(Items, "item.weapon.sling", "\"range\": 8", "\"reach\": 1"));
        Fails(new LauncherRangeCheck(), set, Items, $"$.items[{Index(Items, "item.weapon.sling")}].weapon.range");
    }

    [Fact]
    public void Rule_5_range_without_the_launcher_tag_fails()
    {
        var set = ItemFixtures.RepositoryWith(On(Families, "family.sling", "\"tags\": [\"launcher\"]", "\"tags\": []"));
        Fails(new LauncherRangeCheck(), set, Items, $"$.items[{Index(Items, "item.weapon.sling")}].weapon.range");
    }

    [Fact]
    public void Rule_5_thrown_without_the_thrown_tag_fails()
    {
        var set = ItemFixtures.RepositoryWith(On(Families, "family.dagger", "\"tags\": [\"blade\", \"thrown\"]", "\"tags\": [\"blade\"]"));
        Fails(new LauncherRangeCheck(), set, Items, $"$.items[{Index(Items, "item.weapon.dagger")}].weapon.thrown");
    }

    [Fact]
    public void Rule_5_a_stored_attack_ability_is_refused()
    {
        Refused(
            Items,
            $"$.items[{Index(Items, "item.weapon.mace")}].weapon.ability",
            On(Items, "item.weapon.mace", "\"verb\": \"verb.topple\"", "\"verb\": \"verb.topple\", \"ability\": \"strength\""));
        Refused(
            Families,
            $"$.families[{Index(Families, "family.mace")}].ability",
            On(Families, "family.mace", "\"verb\": \"verb.topple\"", "\"verb\": \"verb.topple\", \"ability\": \"strength\""));
    }

    // --- Rule 8 ---

    [Fact]
    public void Rule_8_a_strength_class_with_no_Strained_row_fails()
    {
        // The row is the file's last, so the comma before it goes with it.
        var set = ItemFixtures.RepositoryWith((Greyed, text =>
        {
            int start = text.IndexOf("{\"id\": \"StrengthThreshold\"", StringComparison.Ordinal);
            Assert.True(start >= 0);
            return text[..text.LastIndexOf(',', start)] + text[(text.IndexOf('}', start) + 1)..];
        }));
        Fails(new StrainedNamedCheck(), set, Greyed, "$.reasons");
    }

    [Fact]
    public void Rule_8_a_built_family_without_a_strength_class_fails()
    {
        var set = ItemFixtures.RepositoryWith(On(Families, "family.greataxe", ", \"strengthClass\": \"heavy\"", ""));
        Fails(new StrainedNamedCheck(), set, Families, $"$.families[{Index(Families, "family.greataxe")}].strengthClass");
    }

    [Fact]
    public void Rule_8_a_threshold_or_training_written_on_a_record_is_refused()
    {
        string item = $"$.items[{Index(Items, "item.weapon.greataxe")}].weapon";
        Refused(
            Items,
            item + ".strengthThreshold",
            On(Items, "item.weapon.greataxe", "\"verb\": \"verb.cleave\"", "\"verb\": \"verb.cleave\", \"strengthThreshold\": 1"));
        Refused(
            Items,
            item + ".training",
            On(Items, "item.weapon.greataxe", "\"verb\": \"verb.cleave\"", "\"verb\": \"verb.cleave\", \"training\": \"martial\""));
        Refused(
            Families,
            $"$.families[{Index(Families, "family.greataxe")}].strengthThreshold",
            On(Families, "family.greataxe", "\"strengthClass\": \"heavy\"", "\"strengthClass\": \"heavy\", \"strengthThreshold\": 1"));
    }

    // --- Rule 15 ---

    [Theory]
    [InlineData("family.mace")]
    [InlineData("family.whip")]
    public void Rule_15_a_weapon_family_without_improvised_fails(string family)
    {
        var set = ItemFixtures.RepositoryWith(On(Families, family, ", \"improvised\": {\"dice\": [\"1d4\"]}", ""));
        Fails(new ImprovisedCheck(), set, Families, $"$.families[{Index(Families, family)}].improvised");
    }

    // --- Helpers ---

    // Asserts the check reports exactly one failure, its own, at the file and field.
    private static void Fails(IStaticCheck check, ContentSet set, string file, string field)
    {
        var failure = Assert.Single(check.Run(set));
        Assert.Equal(check.Id, failure.Check);
        Assert.Equal((file, field), (failure.File, failure.Field));
    }

    // Asserts the edited repository content is refused at load, at the file and field.
    private static void Refused(string file, string field, params (string File, Func<string, string> Edit)[] edits)
    {
        var ex = Assert.Throws<ContentLoadException>(() => ContentLoader.Load(ItemFixtures.EditedRepository(edits)));
        Assert.Equal((file, field), (ex.File, ex.Field));
    }

    // The index of the record with id <paramref name="id"/> in the repository's <paramref name="file"/>.
    private static int Index(string file, string id)
    {
        var records = Catalogue.Content.RecordsIn(file);
        for (int i = 0; i < records.Length; i++)
        {
            if (records[i].Id == id)
            {
                return i;
            }
        }

        throw new ArgumentException($"No record \"{id}\" in {file}.", nameof(id));
    }

    // An edit of <paramref name="file"/> replacing <paramref name="from"/> with <paramref name="to"/> on the one line
    // holding the record <paramref name="id"/>.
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

    // A fixture verb `verb.test` of <paramref name="wave"/>, with its name and text strings, placed before Topple.
    private static (string File, Func<string, string> Edit)[] TestVerb(string wave) =>
    [
        On(Verbs, "verb.topple", "{\"id\": \"verb.topple\"", $"{{\"id\": \"verb.test\", \"kind\": \"tempo\", \"wave\": \"{wave}\", \"trigger\": \"onHit\", \"modes\": [\"melee\"]}},\n    {{\"id\": \"verb.topple\""),
        (Strings, text => Insert(text, "{\"key\": \"verb.topple.name\"", "{\"key\": \"verb.test.name\", \"text\": \"Test\", \"field\": \"name\"},\n    {\"key\": \"verb.test.text\", \"text\": \"A test verb.\", \"field\": \"line\"},\n    ")),
    ];

    private static string Insert(string text, string before, string inserted)
    {
        int at = text.IndexOf(before, StringComparison.Ordinal);
        Assert.True(at >= 0, $"no \"{before}\"");
        return text[..at] + inserted + text[at..];
    }
}
