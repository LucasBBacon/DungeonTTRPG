using Dungeon.Sim.Tools;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary><see cref="GeneratedFile.Write"/> leaves a file alone when its bytes would not change.</summary>
public sealed class GeneratedFileTests : IDisposable
{
    private readonly TempFolder _folder = new("dungeon-generated-");

    private string FilePath => Path.Combine(_folder.Path, "Generated.g.cs");

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void A_missing_file_is_written()
    {
        Assert.True(GeneratedFile.Write(FilePath, "a"u8.ToArray()));

        Assert.Equal("a"u8.ToArray(), File.ReadAllBytes(FilePath));
    }

    [Theory]
    [InlineData("old text", "new text")] // one length, other bytes
    [InlineData("old text", "old")]
    [InlineData("old", "old text")]
    public void Changed_bytes_replace_the_file(string before, string after)
    {
        File.WriteAllText(FilePath, before);

        Assert.True(GeneratedFile.Write(FilePath, System.Text.Encoding.UTF8.GetBytes(after)));

        Assert.Equal(after, File.ReadAllText(FilePath));
    }

    [Fact]
    public void Equal_bytes_are_never_written_again_even_while_a_reader_holds_the_file()
    {
        File.WriteAllText(FilePath, "same");
        var stamp = new DateTime(2020, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(FilePath, stamp);

        // As File.ReadAllText opens it: others may read the file, not write it.
        using (new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.False(GeneratedFile.Write(FilePath, "same"u8.ToArray()));
        }

        Assert.Equal(stamp, File.GetLastWriteTimeUtc(FilePath));
    }
}
