using System.Globalization;

namespace Dungeon.Core.Tests;

/// <summary>The save version in test text, so a version bump edits one pin.</summary>
internal static class SaveText
{
    /// <summary>The save version this build writes and reads.</summary>
    public const int Current = Snapshot.CurrentVersion;

    /// <summary>A save version this build has not reached.</summary>
    public const int Newer = Current + 1;

    /// <summary>The JSON <c>version</c> member at <see cref="Current"/>.</summary>
    public static readonly string Version = Fill("\"version\":<v>");

    /// <summary>The JSON <c>version</c> member at <see cref="Newer"/>.</summary>
    public static readonly string NewerVersion = Fill("\"version\":<v+1>");

    /// <summary>
    /// <paramref name="text"/> with the token <c>&lt;v&gt;</c> as <see cref="Current"/> and <c>&lt;v+1&gt;</c> as
    /// <see cref="Newer"/>, for <c>[InlineData]</c> rows, whose constants cannot hold an int. Text without a token is
    /// unchanged.
    /// </summary>
    public static string Fill(string text) => text
        .Replace("<v>", Current.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
        .Replace("<v+1>", Newer.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);

    /// <summary>A current-version command log, seed 7, holding the command JSON <paramref name="command"/> ("" for none).</summary>
    public static string Log(string command) => Fill("{\"version\":<v>,\"seed\":7,\"commands\":[") + command + "]}";
}
