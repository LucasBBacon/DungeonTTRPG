using System.Text;
using Dungeon.Core.Content;
using Dungeon.Sim.Tools;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// The three content hashes (SV 4.6, owner ruling 4): independent of file order and line endings,
/// split by field tag, and embedded in the build as <c>ContentHashes.g.cs</c>.
/// </summary>
public class ContentHashTests
{
    private const string Regenerate = "run `dotnet run --project src/Sim -- content-hashes`";

    // --- Review Focus 2: order independence ---

    [Fact]
    public void Reversed_file_order_and_crlf_give_equal_hashes()
    {
        var files = ReadRepositoryContent();
        var reversed = files
            .Reverse()
            .Select(f => f with { Text = f.Text.Replace("\r\n", "\n").Replace("\n", "\r\n") })
            .ToArray();

        Assert.Equal(ContentHashing.Compute(ContentLoader.Load(files)), ContentHashing.Compute(ContentLoader.Load(reversed)));
        Assert.Equal(ContentHashing.Compute(Fixture()), ContentHashing.Compute(Fixture(reversed: true, crlf: true)));
    }

    // --- Field tags ---

    [Fact]
    public void Editing_a_display_field_changes_only_the_display_hash()
    {
        var before = ContentHashing.Compute(Fixture());
        var after = ContentHashing.Compute(Fixture(text: "Hello there"));

        Assert.NotEqual(before.Display, after.Display);
        Assert.Equal(before.Manifest, after.Manifest);
        Assert.Equal(before.GenContent, after.GenContent);
    }

    [Fact]
    public void Editing_a_name_list_name_changes_only_the_display_hash()
    {
        // name_list.json is the largest display kind, and V7 and V24 read its names and categories, so a
        // name edit must leave manifestHash (the future M1-06 seed key) unchanged.
        var files = ReadRepositoryContent();
        const string first = "\"name\": \"run\",";
        var edited = files
            .Select(f => f.Name != "naming/name_list.json" ? f : f with { Text = ReplaceFirst(f.Text, first, "\"name\": \"Run\",") })
            .ToArray();
        Assert.NotEqual(files.Single(f => f.Name == "naming/name_list.json").Text, edited.Single(f => f.Name == "naming/name_list.json").Text);

        var before = ContentHashing.Compute(ContentLoader.Load(files));
        var after = ContentHashing.Compute(ContentLoader.Load(edited));

        Assert.NotEqual(before.Display, after.Display);
        Assert.Equal(before.Manifest, after.Manifest);
        Assert.Equal(before.GenContent, after.GenContent);
    }

    [Fact]
    public void Editing_a_rules_field_changes_only_the_manifest_hash()
    {
        var before = ContentHashing.Compute(Fixture());
        var after = ContentHashing.Compute(Fixture(owner: "RS"));

        Assert.NotEqual(before.Manifest, after.Manifest);
        Assert.Equal(before.Display, after.Display);
        Assert.Equal(before.GenContent, after.GenContent);
    }

    [Fact]
    public void Exactly_these_files_are_read_by_generation()
    {
        // Plan call 9 of M1-05: genContentHash covers what generation reads: the stream registry and, since M1-22a, the monster
        // records and their tuning (OD-26), which no generation stage reads before M1-31.
        Assert.Equal(["monsters/monsters.json", "monsters/tuning.json", "registry/streams.json"], ContentKinds.All.Where(k => k.ReadByGeneration).Select(k => k.FileName));

        // So a rules edit anywhere else leaves genContentHash unchanged...
        Assert.Equal(ContentHashing.Compute(Fixture()).GenContent, ContentHashing.Compute(Fixture(owner: "RS")).GenContent);

        // ...and a stream-row edit changes it.
        Assert.NotEqual(
            ContentHashing.Compute(ContentLoader.Load([Streams("MAIN")])).GenContent,
            ContentHashing.Compute(ContentLoader.Load([Streams("RS")])).GenContent);
    }

    /// <summary>OD-26, M1-22a: what a monster is and costs is part of <c>genContentHash</c>; its name is not.</summary>
    [Fact]
    public void Editing_a_monster_or_its_tuning_changes_the_generation_hash()
    {
        var files = ReadRepositoryContent();
        var before = ContentHashing.Compute(ContentLoader.Load(files));

        Assert.NotEqual(before.GenContent, Edited("monsters/monsters.json", "\"hp\": 14", "\"hp\": 15").GenContent);
        Assert.NotEqual(before.GenContent, Edited("monsters/tuning.json", "[4, 5, 7,", "[3, 5, 7,").GenContent);
        var renamed = Edited("strings/en.json", "\"Kennel Mastiff\"", "\"Kennel Dog\"");
        Assert.Equal((before.Manifest, before.GenContent), (renamed.Manifest, renamed.GenContent));
        Assert.NotEqual(before.Display, renamed.Display);

        ContentHashSet Edited(string file, string from, string to) => ContentHashing.Compute(ContentLoader.Load(
            files.Select(f => f.Name == file ? f with { Text = ReplaceFirst(f.Text, from, to) } : f).ToArray()));
    }

    // --- Drift guard ---

    [Fact]
    public void Embedded_hashes_match_content()
    {
        var hashes = ContentHashing.Compute(ContentLoader.Load(ReadRepositoryContent()));

        Assert.True(hashes.Manifest.ToHex() == ContentHashes.Manifest, $"content/ changed (manifestHash): {Regenerate}.");
        Assert.True(hashes.Display.ToHex() == ContentHashes.Display, $"content/ changed (displayHash): {Regenerate}.");
        Assert.True(hashes.GenContent.ToHex() == ContentHashes.GenContent, $"content/ changed (genContentHash): {Regenerate}.");
    }

    [Fact]
    public void Generator_output_matches_the_committed_file()
    {
        var hashes = ContentHashing.Compute(ContentLoader.Load(ReadRepositoryContent()));
        var committed = File.ReadAllBytes(Path.Combine(RepoRoot.Find(), "src", "Core", "Content", "ContentHashes.g.cs"));

        Assert.True(
            ContentHashesWriter.Write(hashes) == new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(committed),
            $"ContentHashes.g.cs is stale: {Regenerate}.");
    }

    [Fact]
    public void Generated_file_text_is_lf_with_a_trailing_newline()
    {
        string text = ContentHashesWriter.Write(ContentHashing.Compute(Fixture()));

        Assert.StartsWith("// <auto-generated/>\n", text, StringComparison.Ordinal);
        Assert.DoesNotContain("\r", text, StringComparison.Ordinal);
        Assert.EndsWith("}\n", text, StringComparison.Ordinal);
    }

    /// <summary>A check file and a strings file, with one rules field and one display field to edit.</summary>
    private static ContentSet Fixture(string owner = "MAIN", string text = "Hello", bool reversed = false, bool crlf = false)
    {
        string checks = $$"""
            {
              "checks": [
                {
                  "id": "V19.ClassDeclared",
                  "owner": "{{owner}}",
                  "phase": "s",
                  "deps": [],
                  "uses": [],
                  "class": "build",
                  "action": "fail the build",
                  "wave": "M1",
                  "ciTier": "pr"
                }
              ]
            }
            """;
        string strings = $$"""
            {
              "strings": [
                { "key": "naming.label.hello", "text": "{{text}}", "field": "label" }
              ]
            }
            """;
        var files = new[] { new ContentFile("registry/checks.json", checks), new ContentFile("strings/en.json", strings) };
        if (reversed)
        {
            Array.Reverse(files);
        }

        if (crlf)
        {
            files = files.Select(f => f with { Text = f.Text.Replace("\n", "\r\n") }).ToArray();
        }

        return ContentLoader.Load(files);
    }

    /// <summary>A one-row stream registry whose owner is <paramref name="owner"/>.</summary>
    private static ContentFile Streams(string owner) => new(
        "registry/streams.json",
        $$"""
        {"streams": [{"path": "dungeon", "alias": [], "parent": null, "label": "dungeon", "indices": [], "class": "node",
          "countFormula": "0", "stage": null, "readers": [], "consumers": [], "retryScope": "never", "rules": [],
          "keyType": "core", "owner": "{{owner}}", "source": [], "wave": "M1"}]}
        """);

    /// <summary>The repository's <c>content/</c>, read exactly as the content-hashes command reads it.</summary>
    private static ContentFile[] ReadRepositoryContent() => ContentDirectory.Read(Path.Combine(RepoRoot.Find(), "content"));

    private static string ReplaceFirst(string text, string old, string replacement)
    {
        int at = text.IndexOf(old, StringComparison.Ordinal);
        Assert.True(at >= 0, $"{old} not found.");
        return text.Substring(0, at) + replacement + text.Substring(at + old.Length);
    }
}
