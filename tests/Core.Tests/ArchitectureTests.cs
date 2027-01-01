using System.Reflection;
using System.Text.RegularExpressions;
using Xunit;

namespace Dungeon.Core.Tests;

public class ArchitectureTests
{
    private const BindingFlags Everything =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    [Fact]
    public void Core_does_not_reference_Godot()
    {
        var refs = typeof(Dungeon.Core.CoreAssembly).Assembly.GetReferencedAssemblies();
        Assert.DoesNotContain(refs, r => r.Name!.Contains("Godot", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// DS11: <c>CheckForOverflowUnderflow</c> is on in Debug and CI. Tests run in Debug locally and in CI,
    /// so this fails if <c>build/Determinism.props</c> stops applying it to Core.
    /// </summary>
    [Fact]
    public void Core_is_built_with_checked_arithmetic()
    {
        Assert.Throws<OverflowException>(() => Dungeon.Core.IntMath.CheckedProbe(int.MaxValue, 1));
    }

    /// <summary>
    /// The determinism analyzer holds in Core without exceptions: no file switches a DUN rule off
    /// or suppresses a Determinism diagnostic (plan call 6; the last one went with PCG32).
    /// </summary>
    [Fact]
    public void Core_has_no_analyzer_suppressions()
    {
        var core = Path.Combine(RepoRoot.Find(), "src", "Core");
        var sep = Path.DirectorySeparatorChar;
        var offenders = Directory.EnumerateFiles(core, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{sep}obj{sep}", StringComparison.Ordinal)
                && !f.Contains($"{sep}bin{sep}", StringComparison.Ordinal))
            .Where(f =>
            {
                var text = File.ReadAllText(f);
                return text.Contains("#pragma warning disable DUN", StringComparison.Ordinal)
                    || text.Contains("SuppressMessage(\"Determinism\"", StringComparison.Ordinal);
            })
            .Select(f => Path.GetRelativePath(core, f))
            .ToList();
        Assert.Empty(offenders);
    }

    /// <summary>
    /// M1-17b lead's call 17: the quoted literal <c>"armourClass"</c> is named in <c>src</c> only by
    /// <c>Armour.NumberId</c>; every other reader goes through <c>Armour</c> (or names its const). It scans <c>*.cs</c>
    /// only and skips <c>bin</c> and <c>obj</c>, as <see cref="Core_has_no_analyzer_suppressions"/> does. Tests are not
    /// scanned.
    /// </summary>
    [Fact]
    public void Only_Armour_names_the_armourClass_literal()
    {
        var root = Path.Combine(RepoRoot.Find(), "src");
        var sep = Path.DirectorySeparatorChar;
        var literal = "\"armourClass\"";
        Assert.Equal(13, literal.Length);
        var namers = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{sep}obj{sep}", StringComparison.Ordinal)
                && !f.Contains($"{sep}bin{sep}", StringComparison.Ordinal))
            .Where(f => File.ReadAllText(f).Contains(literal, StringComparison.Ordinal))
            .Select(f => Path.GetRelativePath(root, f).Replace('\\', '/'))
            .Order(StringComparer.Ordinal)
            .ToList();
        Assert.Equal(["Core/Items/Armour.cs"], namers);
    }

    /// <summary>
    /// M1-17c critic S5 (AR 14.1): an item's armour verb is read in <c>src</c> only by <c>Armour.VerbStatus</c>, so every
    /// reader gates on <c>Armour.VerbOn</c>. It scans <c>*.cs</c> only and skips <c>bin</c> and <c>obj</c>, as
    /// <see cref="Only_Armour_names_the_armourClass_literal"/> does. A text scan: an alias such as
    /// <c>var a = item.Armour; a.Verb</c> escapes it. It also matches a family's <c>ArmourFamilyFacts.Verb</c>
    /// (<c>family.Armour?.Verb</c>, <c>ItemsKind.cs:109</c>; <c>AR171Checks.cs:162</c>, :171), which is why those two files
    /// are listed. <c>VerbStatus</c> spells its read <c>worn.Armour!.Verb</c>, so Armour.cs is in the set. ItemsKind.cs
    /// makes two reads: the family's verb above, and, since M1-17d-1 Task 3, the item's own armour verb as the carrier verb
    /// its properties are checked against (<c>item.Armour?.Verb</c> in <c>Resolve</c>; a load-time read, never a runtime
    /// one). M1-17d-1: <c>Armour.DeclaredVerb</c> reads it too, for the static copy rule (<c>content.W211.PropertyCopy</c>,
    /// AR 8.1 rule 8) only; no runtime reader calls <c>DeclaredVerb</c>.
    /// </summary>
    [Fact]
    public void Only_Armour_reads_an_armour_verb_off_an_item()
    {
        var root = Path.Combine(RepoRoot.Find(), "src");
        var sep = Path.DirectorySeparatorChar;
        var read = new Regex(@"\.Armour[?!]?\.Verb\b", RegexOptions.CultureInvariant);
        var readers = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{sep}obj{sep}", StringComparison.Ordinal)
                && !f.Contains($"{sep}bin{sep}", StringComparison.Ordinal))
            .Where(f => read.IsMatch(File.ReadAllText(f)))
            .Select(f => Path.GetRelativePath(root, f).Replace('\\', '/'))
            .Order(StringComparer.Ordinal)
            .ToList();
        Assert.Equal(["Core/Items/Armour.cs", "Core/Items/ItemsKind.cs", "Core/Validation/Checks/AR171Checks.cs"], readers);
    }

    /// <summary>
    /// M1-17f-1 lead's call 16 (AR 14.1): <c>Armour.SignatureOn</c> is the one reader of an armour-verb signature, so every
    /// such reader gates on <c>Armour.VerbOn</c>. (1) Each <c>averb</c> property id is quoted in <c>src</c> only by
    /// PropertyRules.cs and the static AR 17.1 checks. (2) Each <see cref="Items.PropertyRules"/> constant whose value is
    /// an <c>averb</c> id (found by reflection; none in Task 6, <c>LowStanceId</c> from Task 7, <c>GhostStepId</c> from
    /// M1-17f-2, <c>DoubleRingId</c> from M1-17g-1) is named outside PropertyRules.cs only in Armour.cs, on a line that
    /// calls <c>SignatureOn(</c>. (3) The positive control: the same regex shape
    /// over Armour.cs finds <c>PropertyRules.FittedId</c>, so the scan sees reads. A text scan of <c>*.cs</c>, skipping
    /// <c>bin</c> and <c>obj</c>; tests are not scanned.
    /// </summary>
    // pin: passes once written; positive control (3).
    [Fact]
    public void Only_SignatureOn_reads_an_averb_signature()
    {
        var root = Path.Combine(RepoRoot.Find(), "src");
        var sep = Path.DirectorySeparatorChar;
        var files = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{sep}obj{sep}", StringComparison.Ordinal)
                && !f.Contains($"{sep}bin{sep}", StringComparison.Ordinal))
            .Select(f => (Path: Path.GetRelativePath(root, f).Replace('\\', '/'), Text: File.ReadAllText(f)))
            .OrderBy(f => f.Path, StringComparer.Ordinal)
            .ToList();

        var averb = ItemFixtures.Repository().All<Items.PropertyDefinition>()
            .Where(p => p.Table == Items.PropertyTable.Averb)
            .Select(p => p.Id)
            .Order(StringComparer.Ordinal)
            .ToList();
        Assert.Equal(["prop.double_ring", "prop.ghost_step", "prop.low_stance"], averb);

        // (1) The quoted ids.
        string[] quoters = ["Core/Items/PropertyRules.cs", "Core/Validation/Checks/AR171Checks.cs"];
        foreach (var id in averb)
        {
            var namers = files.Where(f => f.Text.Contains($"\"{id}\"", StringComparison.Ordinal)).Select(f => f.Path);
            Assert.All(namers, n => Assert.Contains(n, quoters));
        }

        // (2) The guarded constants, by value.
        var guarded = typeof(Items.PropertyRules).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.IsLiteral && f.GetRawConstantValue() is string v && averb.Contains(v))
            .Select(f => f.Name)
            .Order(StringComparer.Ordinal)
            .ToList();

        // M1-17f-1 Task 7: Low Stance's id is guarded, so the loop below runs. Re-pinned in M1-17f-2 Task 2: Ghost Step's
        // id lands, read only through Armour.GhostStepOn (lead's call 6). Re-pinned in M1-17g-1 Task 3: Double Ring's id
        // lands, read only on Armour.GearPreventionOf's key line (lead's call 7).
        Assert.Equal(["DoubleRingId", "GhostStepId", "LowStanceId"], guarded);
        var reads = new List<(string Path, string Name, string Line)>();
        foreach (var name in guarded)
        {
            var read = new Regex($@"PropertyRules\.{name}\b", RegexOptions.CultureInvariant);
            foreach (var (path, text) in files.Where(f => f.Path != "Core/Items/PropertyRules.cs"))
            {
                foreach (var line in text.Split('\n').Where(l => read.IsMatch(l)))
                {
                    reads.Add((path, name, line));
                    Assert.Equal("Core/Items/Armour.cs", path);
                    Assert.Contains("SignatureOn(", line, StringComparison.Ordinal);
                }
            }
        }

        // Low Stance has exactly one read: Armour.LowStanceOn's call to SignatureOn.
        var lowStance = Assert.Single(reads, r => r.Name == "LowStanceId");
        Assert.Equal("Core/Items/Armour.cs", lowStance.Path);
        Assert.Contains("LowStanceOn", lowStance.Line, StringComparison.Ordinal);

        // Ghost Step has exactly one read: Armour.GhostStepOn's call to SignatureOn (M1-17f-2 lead's call 6).
        var ghostStep = Assert.Single(reads, r => r.Name == "GhostStepId");
        Assert.Equal("Core/Items/Armour.cs", ghostStep.Path);
        Assert.Contains("GhostStepOn", ghostStep.Line, StringComparison.Ordinal);

        // Double Ring has exactly one read: Armour.GearPreventionOf's Ringed key line (M1-17g-1 lead's call 7).
        var doubleRing = Assert.Single(reads, r => r.Name == "DoubleRingId");
        Assert.Equal("Core/Items/Armour.cs", doubleRing.Path);
        Assert.Contains("ArmourVerbIds.Ringed", doubleRing.Line, StringComparison.Ordinal);

        // (3) The positive control: the scan's regex shape sees a read in Armour.cs.
        var armour = files.Single(f => f.Path == "Core/Items/Armour.cs").Text;
        Assert.Matches(new Regex(@"PropertyRules\.FittedId\b", RegexOptions.CultureInvariant), armour);
    }

    /// <summary>
    /// The M1-19a carry: a check reports what <see cref="ClassModel.Kits.Problems"/> says and never issues a kit or starts a run,
    /// which throw on a bad one. A text scan of the code's lines; comment lines are left out.
    /// </summary>
    [Fact]
    public void No_static_check_calls_Kits_Issue()
    {
        string validation = Path.Combine(RepoRoot.Find(), "src", "Core", "Validation");
        var hits = Directory.EnumerateFiles(validation, "*.cs", SearchOption.AllDirectories)
            .SelectMany(path => File.ReadAllLines(path).Select(line => (File: Path.GetFileName(path), Line: line.Trim())))
            .Where(l => !l.Line.StartsWith("//", StringComparison.Ordinal))
            .Where(l => Regex.IsMatch(l.Line, @"\b(?:Kits\.Issue|RunStart\.\w+)\s*\(", RegexOptions.CultureInvariant));
        Assert.Empty(hits);
    }

    /// <summary>
    /// M1-19c: <see cref="Effects.RulesContext.ContentFiles"/> is the read set of the checks that build the rules, so it names the
    /// file of every record type <c>RulesContext</c> asks the content for. A missing file would let a cached result outlive a
    /// change to it. A text scan of <c>content.All&lt;T&gt;</c> and <c>content.Find&lt;T&gt;</c>.
    /// </summary>
    [Fact]
    public void ContentFiles_names_every_file_the_rules_are_built_from()
    {
        var content = ItemFixtures.Repository(WeaponFixtures.TraitMark); // the shipped effects file has no record
        string text = File.ReadAllText(Path.Combine(RepoRoot.Find(), "src", "Core", "Effects", "RulesContext.cs"));
        var files = Regex.Matches(text, @"content\.(?:All|Find)<(\w+)>", RegexOptions.CultureInvariant)
            .Select(m => m.Groups[1].Value)
            .Distinct(StringComparer.Ordinal)
            .Select(type => Assert.Single(content.KindFiles, f => content.RecordsIn(f).Any(r => r.GetType().Name == type)))
            .Order(StringComparer.Ordinal)
            .ToList();
        Assert.Equal(20, files.Count);
        Assert.Equal(files, Effects.RulesContext.ContentFiles);
    }

    /// <summary>
    /// SK 4.1: "origin <c>{kit, 0}</c>" is how a report tells the hero's kit from what the run found, so one file writes the kit's
    /// channel and its coin source. A text scan of the code's lines; comment lines are left out.
    /// </summary>
    [Fact]
    public void Only_Kits_names_the_kit_channel_and_the_kit_coin()
    {
        string src = Path.Combine(RepoRoot.Find(), "src");
        var hits = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Select(path => (Path: Path.GetRelativePath(src, path).Replace('\\', '/'), Full: path))
            .Where(f => !f.Path.Contains("/obj/", StringComparison.Ordinal)) // before the read: a build writes there
            .SelectMany(f => File.ReadAllLines(f.Full)
                .Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal))
                .SelectMany(l => Regex.Matches(l, @"\b(?:ItemChannel|CoinSource)\.Kit\b", RegexOptions.CultureInvariant))
                .Select(m => $"{f.Path} {m.Value}"))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal);
        Assert.Equal(["Core/Classes/Kits.cs CoinSource.Kit", "Core/Classes/Kits.cs ItemChannel.Kit"], hits);
    }

    /// <summary>
    /// Global Constraints: integer rules only, the core's own random source, no unordered
    /// collections. Looks at every field, property, method signature and local variable in Core.
    /// </summary>
    [Fact]
    public void Core_uses_no_floating_point_no_system_random_and_no_unordered_collections()
    {
        var offenders = new List<string>();
        foreach (var type in typeof(Dungeon.Core.CoreAssembly).Assembly.GetTypes())
        {
            void Check(Type used, string where)
            {
                if (IsForbidden(used))
                {
                    offenders.Add($"{type.FullName}: {where} uses {used}");
                }
            }

            foreach (var f in type.GetFields(Everything))
            {
                Check(f.FieldType, $"field {f.Name}");
            }

            foreach (var p in type.GetProperties(Everything))
            {
                Check(p.PropertyType, $"property {p.Name}");
            }

            foreach (var m in type.GetMethods(Everything).Cast<MethodBase>().Concat(type.GetConstructors(Everything)))
            {
                if (m is MethodInfo info)
                {
                    Check(info.ReturnType, $"method {m.Name}");
                }

                foreach (var parameter in m.GetParameters())
                {
                    Check(parameter.ParameterType, $"method {m.Name}");
                }

                foreach (var local in m.GetMethodBody()?.LocalVariables ?? [])
                {
                    Check(local.LocalType, $"a local in {m.Name}");
                }
            }
        }

        Assert.Empty(offenders);
    }

    private static bool IsForbidden(Type t)
    {
        if (t.HasElementType)
        {
            return IsForbidden(t.GetElementType()!);
        }

        if (t == typeof(float) || t == typeof(double) || t == typeof(Random))
        {
            return true;
        }

        if (t.IsGenericType)
        {
            var open = t.GetGenericTypeDefinition();
            return open == typeof(Dictionary<,>) || open == typeof(HashSet<>)
                || t.GetGenericArguments().Any(IsForbidden);
        }

        return false;
    }
}
