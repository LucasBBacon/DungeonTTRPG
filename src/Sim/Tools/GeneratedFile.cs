namespace Dungeon.Sim.Tools;

/// <summary>
/// Writes a generated file only when its content changes. A test that scans <c>src/</c> or reads <c>content/</c> while a
/// generator runs beside it then never meets a file that is being written again with the same bytes.
/// </summary>
public static class GeneratedFile
{
    /// <summary>
    /// Writes <paramref name="bytes"/> to <paramref name="path"/> unless the file already holds exactly them, and returns
    /// whether it wrote. An unchanged file is only read: it keeps its write time.
    /// </summary>
    public static bool Write(string path, byte[] bytes)
    {
        if (File.Exists(path) && File.ReadAllBytes(path).AsSpan().SequenceEqual(bytes))
        {
            return false;
        }

        File.WriteAllBytes(path, bytes);
        return true;
    }
}
