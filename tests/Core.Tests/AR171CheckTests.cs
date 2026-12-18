using System.Text.RegularExpressions;
using Dungeon.Core.Content;
using Dungeon.Core.Items;
using Dungeon.Core.Validation;
using Dungeon.Core.Validation.Checks;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-17a Task 6 (lead's call 18; AR 17.1 on the M1 data): rules 1, 2, 12, 13 and 18 as <c>content.AR171.*</c> static
/// checks, each passing on the repository's <c>content/</c> and failing on a fixture that still loads; rule 10's AC half
/// as a load refusal; and the README table that maps all 19 rules.
/// </summary>
public class AR171CheckTests
{
    private const string Families = FamiliesKind.File;
    private const string Items = ItemsKind.File;
    private const string Averbs = ArmourVerbsKind.File;
    private const string Armour = ArmourKind.File;
    private const string Strings = "strings/en.json";
    private const string Properties = PropertiesKind.File;

    private static readonly string[] CheckIds =
        ["content.AR171.OneVerb", "content.AR171.VerbWave", "content.AR171.VerbPrice", "content.AR171.VerbName", "content.AR171.PropName", "content.AR171.SrdAdapted"];

    public static TheoryData<string> Checks => new(CheckIds);

    [Theory]
    [MemberData(nameof(Checks))]
    public void Each_check_is_registered_and_passes_on_the_repository_content(string id)
    {
        var check = Assert.Single(StaticChecks.All, c => c.Id.Value == id);
        Assert.NotNull(Catalogue.Content.Find<CheckRow>(id));
        Assert.Empty(check.Run(Catalogue.Content));
    }

    [Fact]
    public void The_M1_data_passes()
    {
        string[] ids = [.. CheckIds, "content.W211.SrdSource"];
        foreach (string id in ids)
        {
            var check = Assert.Single(StaticChecks.All, c => c.Id.Value == id);
            Assert.Empty(check.Run(Catalogue.Content));
        }
    }

    // --- Rule 1 ---

    [Fact]
    public void Rule_1_an_armour_family_without_a_verb_fails()
    {
        // Only the family loses its verb: the hide item keeps `armour.verb`, which Resolve skips for a verbless family.
        var set = ItemFixtures.RepositoryWith(On(Families, "family.hide", ", \"verb\": \"averb.sure_footed\"", ""));
        Assert.Equal("averb.sure_footed", set.Find<ItemDefinition>("item.armour.hide")!.Armour!.Verb);
        Fails(new ArmourOneVerbCheck(), set, Families, $"$.families[{Index(Families, "family.hide")}].verb");
    }

    [Fact]
    public void Rule_1_two_families_sharing_a_verb_fail_unless_allowlisted()
    {
        Assert.True(Index(Families, "family.hide") < Index(Families, "family.leather"));
        var set = ItemFixtures.RepositoryWith(
            On(Families, "family.leather", "\"averb.supple\"", "\"averb.sure_footed\""),
            On(Items, "item.armour.leather", "\"averb.supple\"", "\"averb.sure_footed\""),
            // M1-17d-1 Task 4: Tumbler's Leathers takes the leather item's armour block, so its Supple signature must follow
            // the verb (Low Stance is Sure-Footed's); the item still spends its budget.
            On(Items, "item.armour.tumblers_leathers", "\"prop.ghost_step\"", "\"prop.low_stance\""));
        Fails(new ArmourOneVerbCheck(), set, Families, $"$.families[{Index(Families, "family.leather")}].verb");
    }

    [Fact]
    public void Rule_1_the_allowlisted_pair_passes_in_either_order()
    {
        // pin: passes at HEAD; positive control Rule_1_a_stale_allowlist_id_fails_the_pair (the same pair, unmatched).
        var set = ItemFixtures.RepositoryWith(Replace(
            Armour,
            "[\"family.chain_shirt\", \"family.chain_mail\", \"averb.ringed\"]",
            "[\"family.chain_mail\", \"family.chain_shirt\", \"averb.ringed\"]"));
        Assert.Equal("family.chain_mail", set.Find<ArmourTuning>(ArmourTuning.RecordId)!.SharedVerbAllowlist[0].FamilyA);
        Assert.Empty(new ArmourOneVerbCheck().Run(set));
    }

    [Fact]
    public void Rule_1_a_stale_allowlist_id_fails_the_pair()
    {
        Assert.True(Index(Families, "family.chain_mail") < Index(Families, "family.chain_shirt"));
        var set = ItemFixtures.RepositoryWith(Replace(Armour, "\"family.chain_shirt\", \"family.chain_mail\"", "\"family.chainshirt\", \"family.chain_mail\""));
        Fails(new ArmourOneVerbCheck(), set, Families, $"$.families[{Index(Families, "family.chain_shirt")}].verb");
    }

    // --- Rule 2 ---

    [Fact]
    public void Rule_2_an_armour_verb_naming_an_unloaded_condition_fails()
    {
        var set = ItemFixtures.RepositoryWith(On(Averbs, "averb.ringed", "\"cond.bleeding\"", "\"cond.helped\""));
        Fails(new ArmourVerbWaveCheck(), set, Averbs, $"$.averbs[{Index(Averbs, "averb.ringed")}].conditionsUsed[0]");
    }

    [Fact]
    public void Rule_2_counts_core_conditions_as_loaded()
    {
        // pin: passes at HEAD; positive control Rule_2_an_armour_verb_naming_an_unloaded_condition_fails.
        var set = ItemFixtures.RepositoryWith(On(Averbs, "averb.ringed", "\"cond.bleeding\"", "\"cond.steeled\""));
        Assert.Empty(new ArmourVerbWaveCheck().Run(set));
    }

    // --- Rule 12 ---

    [Fact]
    public void Rule_12_an_armour_verb_without_a_price_fails()
    {
        var set = ItemFixtures.RepositoryWith(Replace(Armour, "\"averb.supple\": 20, ", ""));
        Fails(new ArmourVerbPriceCheck(), set, Averbs, $"$.averbs[{Index(Averbs, "averb.supple")}]");
    }

    // --- Rule 13 ---

    [Fact]
    public void Rule_13_an_armour_verb_named_like_a_condition_fails() =>
        NamedLike("prone"); // cond.prone ("Prone"), matched case-blind

    [Fact]
    public void Rule_13_an_armour_verb_named_like_a_universal_action_fails() =>
        NamedLike("Shove"); // ability.act.shove

    [Fact]
    public void Rule_13_an_armour_verb_named_like_a_weapon_verb_fails() =>
        NamedLike("Push"); // verb.push

    [Fact]
    public void Rule_13_a_property_named_like_a_condition_fails() =>
        PropertyNamedLike("prone"); // cond.prone ("Prone"), matched case-blind

    [Fact]
    public void Rule_13_a_property_named_like_a_universal_action_fails() =>
        PropertyNamedLike("Shove"); // ability.act.shove

    [Fact]
    public void Rule_13_a_property_named_like_a_weapon_verb_fails() =>
        PropertyNamedLike("Topple"); // verb.topple

    [Fact]
    public void Rule_13_two_properties_sharing_a_name_fail_at_the_later()
    {
        // prop.deflect ("Deflect") comes before prop.floorer in file order, so only the later record fails.
        Assert.True(Index(Properties, "prop.deflect") < Index(Properties, "prop.floorer"));
        PropertyNamedLike("deflect");
    }

    [Fact]
    public void Rule_13_a_property_named_like_an_armour_verb_fails_both_name_checks()
    {
        // The property half fails at the property; the armour verb half fails at Supple, through its prop.* source.
        var set = PropertyRenamed("Supple");
        Fails(new ArmourPropertyNameCheck(), set, Properties, $"$.properties[{Index(Properties, "prop.floorer")}]");
        Fails(new ArmourVerbNameCheck(), set, Averbs, $"$.averbs[{Index(Averbs, "averb.supple")}]");
    }

    // --- Rule 18 ---

    [Fact]
    public void Rule_18_an_adapted_armour_family_without_adapted_fails()
    {
        var set = ItemFixtures.RepositoryWith(On(Families, "family.hide", ", \"adapted\": true", ""));
        Fails(new ArmourSrdCheck(), set, Families, $"$.families[{Index(Families, "family.hide")}].adapted");
    }

    [Fact]
    public void Rule_18_an_SRD_armour_family_without_srd_fails()
    {
        var set = ItemFixtures.RepositoryWith(
            On(Families, "family.shield", ", \"srd\": true, \"srdSource\": \"SRD 5.2.1, Armor table (p. 92): Shield\"", ""));
        Assert.Empty(new SrdSourceCheck().Run(set));
        Fails(new ArmourSrdCheck(), set, Families, $"$.families[{Index(Families, "family.shield")}].srd");
    }

    [Fact]
    public void Rule_18_adapted_on_the_shield_fails()
    {
        var set = ItemFixtures.RepositoryWith(On(Families, "family.shield", "Armor table (p. 92): Shield\"", "Armor table (p. 92): Shield\", \"adapted\": true"));
        Assert.Empty(new SrdSourceCheck().Run(set));
        Fails(new ArmourSrdCheck(), set, Families, $"$.families[{Index(Families, "family.shield")}].adapted");
    }

    [Fact]
    public void Rule_18_an_armour_family_outside_the_lists_with_srd_or_adapted_fails()
    {
        // A fixture light family `family.test_padded` flagged srd and adapted, outside both AR 15.1 lists.
        var set = ItemFixtures.RepositoryWith(Insert(
            Families,
            "{\"id\": \"family.leather\"",
            "{\"id\": \"family.test_padded\", \"category\": \"armour\", \"wave\": \"M1\", \"armourCategory\": \"light\", \"strengthClass\": \"none\", \"verb\": \"averb.supple\", \"srd\": true, \"srdSource\": \"SRD 5.2.1\", \"adapted\": true},\n    "));
        int at = IndexIn(set, Families, "family.test_padded");
        FailsAt(new ArmourSrdCheck(), set, Families, $"$.families[{at}].adapted", $"$.families[{at}].srd");
    }

    [Fact]
    public void The_SRD_armour_family_lists_follow_AR_15_1()
    {
        Assert.Equal<string>(["family.chain_mail", "family.chain_shirt", "family.hide", "family.leather", "family.shield"], AR171Checks.SrdArmourFamilies);
        Assert.Equal<string>(["family.chain_mail", "family.chain_shirt", "family.hide", "family.leather"], AR171Checks.AdaptedArmourFamilies);
    }

    // --- Rule 10 ---

    [Fact]
    public void Rule_10_no_armour_record_can_write_AC()
    {
        // pin: passes at HEAD (strict JSON); positive control The_M1_data_passes (the unedited records load).
        Refused(
            Families,
            $"$.families[{Index(Families, "family.shield")}].armourClass",
            On(Families, "family.shield", "\"category\": \"shield\"", "\"category\": \"shield\", \"armourClass\": 2"));
        Refused(
            Items,
            $"$.items[{Index(Items, "item.shield.shield")}].shield.armourClass",
            On(Items, "item.shield.shield", "\"shield\": {\"kind\": \"shield\"", "\"shield\": {\"kind\": \"shield\", \"armourClass\": 2"));
        Refused(
            Averbs,
            $"$.averbs[{Index(Averbs, "averb.supple")}].armourClass",
            On(Averbs, "averb.supple", "\"wave\": \"M1\"", "\"wave\": \"M1\", \"armourClass\": 2"));
    }

    // --- The README table ---

    [Fact]
    public void Every_AR_17_1_rule_is_a_refusal_a_check_or_a_named_deferral()
    {
        var lines = File.ReadAllLines(Path.Combine(RepoRoot.Find(), "docs", "roadmap", "README.md"));
        int start = Array.FindIndex(lines, l => l.StartsWith("### AR 17.1 on the M1 data", StringComparison.Ordinal));
        Assert.True(start >= 0, "The README has no AR 17.1 table.");

        var rows = lines
            .Skip(start + 1)
            .TakeWhile(l => !l.StartsWith('#'))
            .Where(l => l.StartsWith("| ", StringComparison.Ordinal))
            .Skip(1)
            .Select(l => l.Trim().Trim('|').Split('|').Select(c => c.Trim()).ToArray())
            .ToArray();

        // Exactly 19 rows numbered 1 to 19 in order: a missing or repeated rule number fails.
        Assert.Equal(19, rows.Length);
        Assert.Equal(Enumerable.Range(1, 19).Select(n => n.ToString(System.Globalization.CultureInfo.InvariantCulture)), rows.Select(r => r[0]));

        string[] kinds = ["refusal", "check", "check + refusal", "refusal + deferral", "check + deferral", "deferral"];
        var checkIds = StaticChecks.All.Select(c => c.Id.Value).ToHashSet(StringComparer.Ordinal);
        var named = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            Assert.Equal(4, row.Length);
            Assert.All(row, cell => Assert.False(string.IsNullOrWhiteSpace(cell)));
            Assert.Contains(row[2], kinds);

            var ids = Regex.Matches(row[3], @"`(content\.(?:AR171|W211)\.[A-Za-z0-9]+)`").Select(m => m.Groups[1].Value).ToArray();
            Assert.All(ids, id => Assert.Contains(id, checkIds));
            named.UnionWith(ids);
            if (row[2].Contains("check", StringComparison.Ordinal))
            {
                Assert.NotEmpty(ids);
            }

            if (row[2].Contains("deferral", StringComparison.Ordinal))
            {
                Assert.Matches(@"M1-17[b-g]|M1-19|M1-22|M1-23|M1-35|M1-38|M2|Later", row[3]);
            }
        }

        Assert.Equal(
            checkIds.Where(id => id.StartsWith("content.AR171.", StringComparison.Ordinal)).Order(StringComparer.Ordinal),
            named.Where(id => id.StartsWith("content.AR171.", StringComparison.Ordinal)).Order(StringComparer.Ordinal));
        Assert.Equal(6, named.Count(id => id.StartsWith("content.AR171.", StringComparison.Ordinal)));
        foreach (int deferred in new[] { 4, 5, 6, 7, 8, 9, 11, 15, 16, 17, 19 })
        {
            Assert.Equal("deferral", rows[deferred - 1][2]);
        }

        Assert.Contains("M1-17d", rows[10][3], StringComparison.Ordinal);
    }

    // --- Helpers ---

    // Supple renamed <paramref name="name"/> fails rule 13 at its record.
    private static void NamedLike(string name)
    {
        var set = ItemFixtures.RepositoryWith(Replace(
            Strings,
            "{\"key\": \"averb.supple.name\", \"text\": \"Supple\"",
            $"{{\"key\": \"averb.supple.name\", \"text\": \"{name}\""));
        Fails(new ArmourVerbNameCheck(), set, Averbs, $"$.averbs[{Index(Averbs, "averb.supple")}]");
    }

    // Floorer renamed <paramref name="name"/> fails rule 13's property half at its record, and only there.
    private static void PropertyNamedLike(string name) =>
        Fails(new ArmourPropertyNameCheck(), PropertyRenamed(name), Properties, $"$.properties[{Index(Properties, "prop.floorer")}]");

    // The repository content with prop.floorer's display name set to <paramref name="name"/>.
    private static ContentSet PropertyRenamed(string name) =>
        ItemFixtures.RepositoryWith(Replace(
            Strings,
            "{\"key\": \"prop.floorer.name\", \"text\": \"Floorer\"",
            $"{{\"key\": \"prop.floorer.name\", \"text\": \"{name}\""));

    // Asserts the check reports exactly one failure, its own, at the file and field.
    private static void Fails(IStaticCheck check, ContentSet set, string file, string field)
    {
        var failure = Assert.Single(check.Run(set));
        Assert.Equal(check.Id, failure.Check);
        Assert.Equal((file, field), (failure.File, failure.Field));
    }

    // Asserts the check reports exactly the failures at <paramref name="fields"/> of <paramref name="file"/>, in order.
    private static void FailsAt(IStaticCheck check, ContentSet set, string file, params string[] fields)
    {
        var failures = check.Run(set);
        Assert.All(failures, f => Assert.Equal(check.Id, f.Check));
        Assert.Equal(fields.Select(f => (file, f)), failures.Select(f => (f.File, f.Field)));
    }

    // Asserts the edited repository content is refused at load, at the file and field.
    private static void Refused(string file, string field, params (string File, Func<string, string> Edit)[] edits)
    {
        var ex = Assert.Throws<ContentLoadException>(() => ContentLoader.Load(ItemFixtures.EditedRepository(edits)));
        Assert.Equal((file, field), (ex.File, ex.Field));
    }

    // The index of the record with id <paramref name="id"/> in the repository's <paramref name="file"/>.
    private static int Index(string file, string id) => IndexIn(Catalogue.Content, file, id);

    // The index of the record with id <paramref name="id"/> in <paramref name="file"/> of <paramref name="set"/>.
    private static int IndexIn(ContentSet set, string file, string id)
    {
        var records = set.RecordsIn(file);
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

    // An edit of <paramref name="file"/> replacing its one <paramref name="from"/> with <paramref name="to"/>.
    private static (string File, Func<string, string> Edit) Replace(string file, string from, string to) =>
        (file, text =>
        {
            int at = text.IndexOf(from, StringComparison.Ordinal);
            Assert.True(at >= 0, $"no \"{from}\" in {file}");
            Assert.Equal(-1, text.IndexOf(from, at + 1, StringComparison.Ordinal));
            return text[..at] + to + text[(at + from.Length)..];
        });

    // An edit of <paramref name="file"/> inserting <paramref name="inserted"/> before <paramref name="before"/>.
    private static (string File, Func<string, string> Edit) Insert(string file, string before, string inserted) =>
        (file, text =>
        {
            int at = text.IndexOf(before, StringComparison.Ordinal);
            Assert.True(at >= 0, $"no \"{before}\" in {file}");
            return text[..at] + inserted + text[at..];
        });
}
