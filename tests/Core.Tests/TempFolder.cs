namespace Dungeon.Core.Tests;

/// <summary>
/// A folder of its own under the system's temp folder, for a test that writes files. Dispose deletes it; a delete that
/// another program blocks (a virus scanner holding a new file) leaves the folder behind and fails no test.
/// </summary>
internal sealed class TempFolder : IDisposable
{
    public TempFolder(string prefix)
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), prefix + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }
}
