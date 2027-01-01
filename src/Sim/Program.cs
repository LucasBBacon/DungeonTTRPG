using System.Text;
using Dungeon.Core.Content;
using Dungeon.Sim.Tools;

// Commands: `name-list` exports the naming-pass appendix to content/naming (owner ruling 2);
// `content-hashes` writes src/Core/Content/ContentHashes.g.cs from content/ (owner ruling 4);
// `stream-handles` writes src/Core/Random/StreamHandles.g.cs from content/registry/streams.json (M1-05 owner ruling).
if (args.Length == 1 && args[0] == "name-list")
{
    string root = FindRepoRoot();
    var utf8 = new UTF8Encoding(false, throwOnInvalidBytes: true);
    string appendix = utf8.GetString(File.ReadAllBytes(
        Path.Combine(root, "docs", "superpowers", "specs", "2026-11-24-naming-pass-name-list.md")));
    var entries = NameListExporter.Parse(appendix);

    string naming = Path.Combine(root, "content", "naming");
    Directory.CreateDirectory(naming);
    bool names = GeneratedFile.Write(
        Path.Combine(naming, "name_list.json"), utf8.GetBytes(NameListExporter.ToNameListJson(entries)));
    bool retired = GeneratedFile.Write(
        Path.Combine(naming, "retired_names.json"), utf8.GetBytes(NameListExporter.ToRetiredNamesJson(entries)));
    Console.WriteLine(
        $"{Verb(names)} content/naming/name_list.json ({entries.Length} entries); "
        + $"{Verb(retired)} content/naming/retired_names.json ({NameListExporter.Retired(entries).Length} names).");
    return 0;
}

if (args.Length == 1 && args[0] == "content-hashes")
{
    string root = FindRepoRoot();
    string content = Path.Combine(root, "content");
    var files = ContentDirectory.Read(content);
    var hashes = ContentHashing.Compute(ContentLoader.Load(files));
    var utf8 = new UTF8Encoding(false, throwOnInvalidBytes: true);
    bool wrote = GeneratedFile.Write(
        Path.Combine(root, "src", "Core", "Content", "ContentHashes.g.cs"), utf8.GetBytes(ContentHashesWriter.Write(hashes)));
    Console.WriteLine(
        $"{Verb(wrote)} ContentHashes.g.cs: manifest {hashes.Manifest}, display {hashes.Display}, genContent {hashes.GenContent}.");
    return 0;
}

if (args.Length == 1 && args[0] == "stream-handles")
{
    string root = FindRepoRoot();
    var set = ContentLoader.Load(ContentDirectory.Read(Path.Combine(root, "content")));
    var utf8 = new UTF8Encoding(false, throwOnInvalidBytes: true);
    bool wrote = GeneratedFile.Write(
        Path.Combine(root, "src", "Core", "Random", "StreamHandles.g.cs"), utf8.GetBytes(StreamHandlesWriter.Write(set)));
    Console.WriteLine($"{Verb(wrote)} StreamHandles.g.cs from {set.All<Dungeon.Core.StreamRow>().Length} stream rows.");
    return 0;
}

if (args.Length > 0)
{
    Console.Error.WriteLine($"Unknown command: {string.Join(' ', args)}. Commands: name-list, content-hashes, stream-handles.");
    return 1;
}

Console.WriteLine("Dungeon.Sim: no simulations yet (M1-38).");
return 0;

// A file whose bytes would not change is left alone (GeneratedFile).
static string Verb(bool wrote) => wrote ? "Wrote" : "Unchanged:";

// The folder above the current one that holds Dungeon.sln.
static string FindRepoRoot()
{
    for (var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir is not null; dir = dir.Parent)
    {
        if (File.Exists(Path.Combine(dir.FullName, "Dungeon.sln")))
        {
            return dir.FullName;
        }
    }

    throw new InvalidOperationException("Dungeon.sln not found above " + Directory.GetCurrentDirectory());
}
