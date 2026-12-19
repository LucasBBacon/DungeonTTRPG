using System.Reflection;
using System.Text.RegularExpressions;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-17g-2 Task 6 (lead's call 15; AR 17.2 on the M1 data): the README table that maps every AR 17.2 row clause by
/// clause, once. Each clause is a built test, a built test plus a named deferral, or a named M2 or Later deferral; every
/// test the table names resolves to a public, unskipped <c>[Fact]</c> or <c>[Theory]</c> in this assembly, and the row
/// names match AR 17.2's bold rows in order. Mirrors
/// <see cref="AR171CheckTests.Every_AR_17_1_rule_is_a_refusal_a_check_or_a_named_deferral"/>.
/// </summary>
public class AR172TableTests
{
    [Fact]
    public void Every_AR_17_2_row_is_tested_or_a_named_deferral()
    {
        string root = RepoRoot.Find();
        var lines = File.ReadAllLines(Path.Combine(root, "docs", "roadmap", "README.md"));
        int start = Array.FindIndex(lines, l => l.StartsWith("### AR 17.2 on the M1 data", StringComparison.Ordinal));
        Assert.True(start >= 0, "The README has no AR 17.2 table.");

        var rows = lines
            .Skip(start + 1)
            .TakeWhile(l => !l.StartsWith('#'))
            .Where(l => l.StartsWith("| ", StringComparison.Ordinal))
            .Skip(1)
            .Select(l => l.Trim().Trim('|').Split('|').Select(c => c.Trim()).ToArray())
            .ToArray();

        // Exactly 48 clause rows, numbered major.minor in order: majors ascend, minors start at 1 and rise by 1.
        Assert.Equal(48, rows.Length);
        int major = 0;
        int minor = 0;
        foreach (var row in rows)
        {
            Assert.Equal(5, row.Length);
            Assert.All(row, cell => Assert.False(string.IsNullOrWhiteSpace(cell)));
            Assert.Matches(@"^\d+\.\d+$", row[0]);
            var parts = row[0].Split('.');
            int ma = int.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture);
            int mi = int.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture);
            if (ma == major)
            {
                Assert.Equal(checked(minor + 1), mi);
            }
            else
            {
                Assert.True(ma > major, $"Row {row[0]} is out of order.");
                Assert.Equal(1, mi);
            }

            major = ma;
            minor = mi;
        }

        // The row names are AR 17.2's bold rows, in the spec's order.
        var spec = File.ReadAllLines(Path.Combine(root, "docs", "superpowers", "specs", "2026-11-17-armour-design.md"));
        int specStart = Array.FindIndex(spec, l => l.StartsWith("### 17.2 Tests", StringComparison.Ordinal));
        Assert.True(specStart >= 0, "The AR spec has no 17.2 section.");
        var specNames = spec
            .Skip(specStart + 1)
            .TakeWhile(l => !l.StartsWith("### 17.3", StringComparison.Ordinal))
            .Select(l => Regex.Match(l, @"^- \*\*(.+?):\*\*"))
            .Where(m => m.Success)
            .Select(m => m.Groups[1].Value)
            .ToArray();
        Assert.Equal(
            ["AC query", "Buckler grip", "Piercing", "Reaction AC rule", "Roll-mode cap", "Crit cap", "Gear prevention", "Requirements", "Location rule", "Replay determinism"],
            specNames);
        Assert.Equal(specNames, rows.Select(r => r[1]).Distinct(StringComparer.Ordinal).ToArray());

        string[] kinds = ["test", "test + deferral", "deferral"];
        foreach (var row in rows)
        {
            string kind = row[3];
            string where = row[4];
            Assert.Contains(kind, kinds);

            var tokens = Regex.Matches(where, @"`([A-Z][A-Za-z0-9]*Tests)(?:\.([A-Za-z_][A-Za-z0-9_]*))?`")
                .Select(m => m.Groups[0].Value.Trim('`'))
                .ToArray();
            Assert.All(tokens, t => Assert.True(Resolves(t), $"Row {row[0]}: `{t}` names no unskipped test."));

            if (kind.Contains("test", StringComparison.Ordinal))
            {
                Assert.True(tokens.Length > 0, $"Row {row[0]} is a test row that names no test.");
            }

            if (kind.Contains("deferral", StringComparison.Ordinal))
            {
                Assert.Matches(@"\bM2\b|M2-\d\d|\bLater\b", where);
            }

            if (kind == "deferral")
            {
                Assert.DoesNotMatch(@"M1-\d", where);
            }
        }

        Assert.Equal(
            ["1.5", "1.7", "2.1", "3.1", "4.5", "4.8", "5.2", "5.4", "6.1", "7.4", "8.5", "9.1", "10.2"],
            rows.Where(r => r[3] == "deferral").Select(r => r[0]).ToArray());
    }

    // The positive control: the guard's resolver refuses a name that is not a test.
    [Fact]
    public void A_missing_test_name_does_not_resolve()
    {
        Assert.False(Resolves("AR172TableTests.No_such_test"));
        Assert.False(Resolves("NoSuchTests"));
        Assert.True(Resolves("AR172TableTests.Every_AR_17_2_row_is_tested_or_a_named_deferral"));
        Assert.True(Resolves("AR172TableTests"));
    }

    // `Class.Method` names a public, unskipped [Fact] or [Theory] (Theory inherits Fact); a bare `XTests` names a class
    // declaring at least one. The class is found by simple name, exactly once, in this assembly.
    private static bool Resolves(string token)
    {
        var parts = token.Split('.');
        var types = typeof(AR172TableTests).Assembly.GetTypes()
            .Where(t => string.Equals(t.Name, parts[0], StringComparison.Ordinal))
            .ToArray();
        if (types.Length != 1)
        {
            return false;
        }

        var facts = types[0].GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(m => m.GetCustomAttribute<FactAttribute>(inherit: true) is { Skip: null });
        return parts.Length == 1
            ? facts.Any()
            : facts.Any(m => string.Equals(m.Name, parts[1], StringComparison.Ordinal));
    }
}
