using Dungeon.Core.Content;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>Edits of the repository's <c>content/classes/</c> files for the class record tests (M1-19a).</summary>
internal static class ClassRecordKit
{
    /// <summary>
    /// The path of the first ability record that <see cref="Append"/> adds: one past the last of <c>abilities/abilities.json</c>.
    /// A step that adds an ability changes it here alone.
    /// </summary>
    public const string AppendedAbility = "$.abilities[29]";

    /// <summary>An edit of <paramref name="file"/> replacing the one occurrence of <paramref name="from"/>.</summary>
    public static (string File, Func<string, string> Edit) Swap(string file, string from, string to) =>
        (file, text =>
        {
            int at = text.IndexOf(from, StringComparison.Ordinal);
            Assert.True(at >= 0, $"{file} does not hold {from}");
            Assert.True(text.IndexOf(from, at + 1, StringComparison.Ordinal) < 0, $"{file} holds {from} more than once");
            return text[..at] + to + text[(at + from.Length)..];
        });

    /// <summary>An edit of <paramref name="file"/> adding <paramref name="records"/> (JSON objects) after its last record.</summary>
    public static (string File, Func<string, string> Edit) Append(string file, params string[] records) =>
        (file, text =>
        {
            int at = text.LastIndexOf(']');
            return text[..at].TrimEnd() + ",\n" + string.Join(",\n", records) + "\n" + text[at..];
        });

    /// <summary>An edit of the classes file that takes <paramref name="ability"/> out of the Vanguard's level-1 grants (M1-20b).</summary>
    public static (string File, Func<string, string> Edit) Ungranted(string ability) => Swap("classes/classes.json", $"\"{ability}\", ", "");

    /// <summary>
    /// An edit of the classes file after which Onslaught's feature links <paramref name="ability"/> and not its own (M1-20b).
    /// The class still grants Onslaught, which then lacks its link: give <see cref="Ungranted"/> too, unless the grants go.
    /// </summary>
    public static (string File, Func<string, string> Edit) OnslaughtLinks(string ability) =>
        Swap("classes/classes.json", "\"ability\": \"ability.vanguard.onslaught\"", $"\"ability\": \"{ability}\"");

    /// <summary>
    /// A second class, <c>class.test</c>: the Vanguard's record with <paramref name="edit"/> made to its text, its own features
    /// (<c>feature.test.*</c>) and their strings (M1-20a-2). It shares the Vanguard's pools, options, abilities and stance. Give
    /// it after any <see cref="Swap"/> of the classes file, whose texts it repeats.
    /// </summary>
    public static (string File, Func<string, string> Edit)[] SecondClass(Func<string, string>? edit = null)
    {
        string text = ItemFixtures.RepositoryFiles.Single(f => f.Name == "classes/classes.json").Text;
        int from = text.IndexOf("{\"id\": \"class.vanguard\"", StringComparison.Ordinal);
        string copy = text[from..text.LastIndexOf(']')].TrimEnd()
            .Replace("\"class.vanguard\"", "\"class.test\"", StringComparison.Ordinal)
            .Replace("feature.vanguard.", "feature.test.", StringComparison.Ordinal);
        string[] features = ["patch_up", "techniques", "onslaught", "momentum"];
        return
        [
            Append("classes/classes.json", edit is null ? copy : edit(copy)),
            Append(
                "strings/en.json",
                [
                    Row("class.test.name", "Fixture class", "name"),
                    .. features.Select(f => Row($"feature.test.{f}.name", "Fixture " + f, "name")),
                    .. features.Select(f => Row($"feature.test.{f}.text", "Fixture.", "line")),
                ]),
        ];
    }

    /// <summary>A row of <c>strings/en.json</c>.</summary>
    public static string Row(string key, string text, string field) =>
        $"{{\"key\": \"{key}\", \"text\": \"{text}\", \"field\": \"{field}\"}}";

    /// <summary>
    /// An option <c>option.<paramref name="name"/></c> of the pool <c>pool.techniques</c> that links
    /// <paramref name="ability"/>, with its strings: one rank, at <paramref name="level"/>, that names
    /// <paramref name="kinds"/>. No feature lists it (M1-20a-2).
    /// </summary>
    public static (string File, Func<string, string> Edit)[] Option(
        string name, string ability, int level = 1, string kinds = "\"save.disadvantage\"", string trigger = "onHit") =>
        [
            Append(
                "classes/options.json",
                $"  {{\"id\": \"option.{name}\", \"pool\": \"pool.techniques\", \"ability\": \"{ability}\", \"subject\": \"hitTarget\", \"trigger\": \"{trigger}\", \"rankCategory\": \"other\", \"tags\": [], \"ranks\": [{{\"rank\": 1, \"minClassLevel\": {level}, \"effectKinds\": [{kinds}]}}]}}"),
            Append("strings/en.json", Row($"option.{name}.name", "Fixture " + name, "name"), Row($"option.{name}.rank1.text", "Fixture.", "line")),
        ];

    /// <summary>Loading the edited repository is refused at <paramref name="field"/> of <paramref name="file"/>; returns the problem's text.</summary>
    public static string Refused(string file, string field, params (string File, Func<string, string> Edit)[] edits)
    {
        var ex = Assert.Throws<ContentLoadException>(() => ContentLoader.Load(ItemFixtures.EditedRepository(edits)));
        Assert.Equal((file, field), (ex.File, ex.Field));
        return ex.Message;
    }

    /// <summary>
    /// As <see cref="Refused"/>, and the problem contains <paramref name="says"/>, so another rule at the same field does not
    /// satisfy the row. An empty <paramref name="says"/> is for the shared JSON readers (a missing or unknown property or token).
    /// </summary>
    public static void RefusedSaying(string file, string field, string says, params (string File, Func<string, string> Edit)[] edits) =>
        Assert.Contains(says, Refused(file, field, edits), StringComparison.Ordinal);
}
