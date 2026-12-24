using Dungeon.Core.Content;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>Edits of the repository's <c>content/classes/</c> files for the class record tests (M1-19a).</summary>
internal static class ClassRecordKit
{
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
