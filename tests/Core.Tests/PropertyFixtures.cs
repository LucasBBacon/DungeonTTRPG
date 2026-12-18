using System.Collections.Immutable;
using System.Text.Json;
using Dungeon.Core.Content;
using Dungeon.Core.Items;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// Shared content edits for the property tests (M1-16e-1 Task 3), for <see cref="ItemFixtures.RepositoryWith"/> and
/// <see cref="ItemFixtures.EditedRepository"/>: a fixture property record and a fixture notable, each with its strings,
/// placed in ordinal order among the records of its file.
/// </summary>
internal static class PropertyFixtures
{
    private const string Strings = "strings/en.json";

    /// <summary>
    /// Rule 11's fixture (lead's call 8): an uncommon longsword notable holding Converted (bludgeoning), a <c>type</c>
    /// property, and Quickdraw. It loads; <c>content.W211.QuickdrawType</c> fails on it.
    /// </summary>
    public static (string File, Func<string, string> Edit)[] QuickdrawConverted =>
        Notable("item.weapon.test_quick", "item.weapon.longsword", "uncommon", "prop.converted_bludgeoning", PropertyRules.QuickdrawId);

    /// <summary>
    /// Adds the property record <paramref name="json"/> (one line) to <c>items/properties.json</c> in ordinal place, with
    /// its name string <paramref name="name"/> and a text string.
    /// </summary>
    public static (string File, Func<string, string> Edit)[] Property(string json, string name)
    {
        string id;
        using (var doc = JsonDocument.Parse(json))
        {
            id = doc.RootElement.GetProperty("id").GetString()!;
        }

        return
        [
            (PropertiesKind.File, text => InsertOrdinal(text, "id", id, json)),
            (Strings, text => InsertOrdinal(
                InsertOrdinal(text, "key", id + ".name", StringLine(id + ".name", name, "name")),
                "key",
                id + ".text",
                StringLine(id + ".text", "A test property.", "line"))),
        ];
    }

    /// <summary>
    /// Adds the notable <paramref name="id"/> to <c>items/items.json</c> in ordinal place: an item with the family,
    /// category, size, equip slot and beltable flag of <paramref name="baseId"/> (read from the file as edited so far; M1-17d-1
    /// critic S11), <c>base</c>, <paramref name="rarity"/> (its JSON spelling, such as <c>"veryRare"</c>) and
    /// <c>properties.fixed</c>, and no <c>weapon</c>, <c>armour</c> or <c>shield</c> key (lead's call 14); and its name string.
    /// </summary>
    public static (string File, Func<string, string> Edit)[] Notable(string id, string baseId, string rarity, params string[] properties) =>
        NotableWith(id, baseId, rarity, "", $"{{\"fixed\": [{Quoted(properties)}]}}");

    /// <summary>
    /// Adds the signature <paramref name="id"/> (ITEMS 12.5; M1-17d-1 lead's call 5): the line <see cref="Notable"/> writes,
    /// plus <c>"signature": true</c>, with <c>"properties": {"fixed": [<paramref name="fixedIds"/>], "authored":
    /// <paramref name="authored"/>}</c>.
    /// </summary>
    public static (string File, Func<string, string> Edit)[] Signature(
        string id, string baseId, string rarity, string authored, params string[] fixedIds) =>
        NotableWith(id, baseId, rarity, "\"signature\": true, ", $"{{\"fixed\": [{Quoted(fixedIds)}], \"authored\": \"{authored}\"}}");

    // The notable line: the base's family, category, size, slot and beltable flag, then base, `extra` and the properties.
    private static (string File, Func<string, string> Edit)[] NotableWith(string id, string baseId, string rarity, string extra, string properties) =>
    [
        (ItemsKind.File, text =>
        {
            string baseLine = LineOf(text, "id", baseId).Trim().TrimEnd(',');
            using var doc = JsonDocument.Parse(baseLine);
            var b = doc.RootElement;
            string family = b.GetProperty("family").GetString()!;
            string category = b.GetProperty("category").GetString()!;
            int size = b.GetProperty("size").GetInt32();
            string slot = b.GetProperty("equip").GetProperty("slot").GetString()!;
            string beltable = b.GetProperty("beltable").GetBoolean() ? "true" : "false";
            string line =
                $"{{\"id\": \"{id}\", \"family\": \"{family}\", \"category\": \"{category}\", \"rarity\": \"{rarity}\", \"size\": {size}, "
                + $"\"equip\": {{\"slot\": \"{slot}\"}}, \"beltable\": {beltable}, \"base\": \"{baseId}\", {extra}\"properties\": {properties}}}";
            return InsertOrdinal(text, "id", id, line);
        }),
        (Strings, text => InsertOrdinal(text, "key", id + ".name", StringLine(id + ".name", "Test Notable", "name"))),
    ];

    private static string Quoted(string[] ids) => string.Join(", ", ids.Select(p => "\"" + p + "\""));

    /// <summary>The index of the item <paramref name="id"/> in the items file of <paramref name="files"/>.</summary>
    public static int ItemIndex(ImmutableArray<ContentFile> files, string id)
    {
        string text = files.Single(f => f.Name == ItemsKind.File).Text;
        var lines = text.Split('\n').Where(l => l.TrimStart().StartsWith("{\"id\": \"", StringComparison.Ordinal)).ToArray();
        int index = Array.FindIndex(lines, l => l.Contains($"{{\"id\": \"{id}\"", StringComparison.Ordinal));
        Assert.True(index >= 0, $"no item \"{id}\"");
        return index;
    }

    /// <summary>
    /// The index of the property <paramref name="id"/> among the record lines of <c>items/properties.json</c> in
    /// <paramref name="files"/>, as <see cref="ItemIndex"/> does for items.
    /// </summary>
    public static int PropertyIndex(ImmutableArray<ContentFile> files, string id)
    {
        string text = files.Single(f => f.Name == PropertiesKind.File).Text;
        var lines = text.Split('\n').Where(l => l.TrimStart().StartsWith("{\"id\": \"", StringComparison.Ordinal)).ToArray();
        int index = Array.FindIndex(lines, l => l.Contains($"{{\"id\": \"{id}\"", StringComparison.Ordinal));
        Assert.True(index >= 0, $"no property \"{id}\"");
        return index;
    }

    internal static string StringLine(string key, string text, string field) =>
        $"{{\"key\": \"{key}\", \"text\": \"{text}\", \"field\": \"{field}\"}}";

    // The line holding the record whose `name` is `value`.
    private static string LineOf(string text, string name, string value)
    {
        int start = text.IndexOf($"{{\"{name}\": \"{value}\"", StringComparison.Ordinal);
        Assert.True(start >= 0, $"no record \"{value}\"");
        int lineStart = text.LastIndexOf('\n', start) + 1;
        return text[lineStart..text.IndexOf('\n', start)];
    }

    // Inserts `line` (a record with `"name": value` first) before the first record line whose `name` shares value's first
    // segment and is ordinally greater, so the record sits in ordinal place among its kin.
    internal static string InsertOrdinal(string text, string name, string value, string line)
    {
        string prefix = $"{{\"{name}\": \"";
        string segment = value[..(value.IndexOf('.', StringComparison.Ordinal) + 1)];
        int at = 0;
        while (at < text.Length)
        {
            int end = text.IndexOf('\n', at);
            end = end < 0 ? text.Length : end + 1;
            string current = text[at..end].TrimStart();
            if (current.StartsWith(prefix + segment, StringComparison.Ordinal))
            {
                string key = current[prefix.Length..current.IndexOf('"', prefix.Length)];
                Assert.NotEqual(value, key);
                if (string.CompareOrdinal(key, value) > 0)
                {
                    int indent = text[at..end].Length - text[at..end].TrimStart().Length;
                    return text[..at] + new string(' ', indent) + line + ",\n" + text[at..];
                }
            }

            at = end;
        }

        Assert.Fail($"no record after \"{value}\" to insert before");
        return text;
    }
}
