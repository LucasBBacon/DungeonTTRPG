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
