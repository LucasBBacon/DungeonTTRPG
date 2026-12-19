using System.Collections.Immutable;
using System.Reflection;
using Dungeon.Core.Items;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-17g-1 lead's call 11 (critic B4): every gear hook id is a declared binding label, and each label is one of three
/// bindings: by id (a runtime reader names the record's id constant), by descriptor (the record carries the data its
/// reader consumes), or pending (M1-17g-2). A pin: it passes once written. Its discriminating controls are the table
/// itself (a hook missing from it fails <see cref="Every_gear_hook_has_its_binding"/>'s equality) and the by-id scan
/// (a constant no other <c>src</c> file names fails it).
/// </summary>
public class GearHookBindingTests
{
    private const string Id = "id";
    private const string Descriptor = "descriptor";
    private const string Pending = "pending";

    private static readonly (string Hook, string Kind, string Name)[] Table =
    [
        ("hook.averb.ringed", Id, "ArmourVerbIds.Ringed"),
        ("hook.averb.supple", Id, "ArmourVerbIds.Supple"),
        ("hook.averb.sure_footed", Id, "ArmourVerbIds.SureFooted"),
        ("hook.prop.adamant", Pending, "M1-17g-2"),
        ("hook.prop.double_ring", Id, "PropertyRules.DoubleRingId"),
        ("hook.prop.fitted", Id, "PropertyRules.FittedId"),
        ("hook.prop.forewarned", Id, "PropertyRules.ForewarnedId"),
        ("hook.prop.ghost_step", Id, "PropertyRules.GhostStepId"),
        ("hook.prop.hailguard", Id, "PropertyRules.HailguardId"),
        ("hook.prop.low_stance", Id, "PropertyRules.LowStanceId"),
        ("hook.prop.muffled", Id, "PropertyRules.MuffledId"),
        ("hook.prop.proof", Descriptor, "resist"),
        ("hook.prop.raise", Descriptor, "grants"),
        ("hook.prop.shadowed", Descriptor, "grants"),
        ("hook.prop.spiked_boss", Descriptor, "typeChange"),
        ("hook.prop.unbowed", Id, "PropertyRules.UnbowedId"),
    ];

    [Fact]
    public void Every_gear_hook_has_its_binding()
    {
        var repo = ItemFixtures.Repository();
        var props = repo.All<PropertyDefinition>().Where(p => p.Hook is not null).ToArray();
        var verbs = repo.All<ArmourVerbDefinition>().Where(v => v.Hook is not null).ToArray();
        Assert.Equal(18, props.Length);
        Assert.Equal(3, verbs.Length);

        var known = ArmourVerbHooks.Known.Concat(PropertyHooks.Known).Order(StringComparer.Ordinal).ToArray();
        var table = Table.Select(t => t.Hook).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(known, table);

        var tabled = table.ToHashSet(StringComparer.Ordinal);
        Assert.All(props, p => Assert.Contains(p.Hook!, tabled));
        Assert.All(verbs, v => Assert.Contains(v.Hook!, tabled));

        var src = SrcFiles();
        foreach (var (hook, kind, name) in Table)
        {
            string record = hook["hook.".Length..];
            switch (kind)
            {
                case Id:
                    string[] parts = name.Split('.');
                    Type type = parts[0] == "PropertyRules" ? typeof(PropertyRules) : typeof(ArmourVerbIds);
                    var field = type.GetField(
                        parts[1], BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                    Assert.True(field is not null, $"{hook}: no field {name}");
                    Assert.True(field!.IsLiteral, $"{hook}: {name} is not a literal");
                    Assert.Equal(record, (string?)field.GetRawConstantValue());
                    string definer = parts[0] == "PropertyRules" ? "PropertyRules.cs" : "VerbIds.cs";
                    Assert.True(
                        src.Any(f => Path.GetFileName(f.Path) != definer && f.Text.Contains(name, StringComparison.Ordinal)),
                        $"{hook}: nothing in src outside {definer} reads {name}");
                    break;
                case Descriptor:
                    var owners = props.Where(p => p.Hook == hook).ToArray();
                    Assert.NotEmpty(owners);
                    Assert.All(owners, p => Assert.True(
                        name switch
                        {
                            "resist" => p.Resist is not null,
                            "grants" => p.Grants is not null,
                            "typeChange" => p.TypeChange is not null,
                            _ => false,
                        },
                        $"{hook}: {p.Id} lacks {name}"));
                    break;
                case Pending:
                    Assert.Equal("M1-17g-2", name);
                    string quoted = "\"" + record + "\"";
                    var quoters = src
                        .Where(f => f.Text.Contains(quoted, StringComparison.Ordinal))
                        .Select(f => Path.GetFileName(f.Path))
                        .Order(StringComparer.Ordinal)
                        .ToArray();
                    Assert.All(quoters, q => Assert.Contains(q, new[] { "PropertyRules.cs", "AR171Checks.cs" }));
                    break;
                default:
                    Assert.Fail($"{hook}: unknown binding kind {kind}");
                    break;
            }
        }
    }

    private static ImmutableArray<(string Path, string Text)> SrcFiles()
    {
        var root = Path.Combine(RepoRoot.Find(), "src");
        var sep = Path.DirectorySeparatorChar;
        return [.. Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{sep}obj{sep}", StringComparison.Ordinal)
                && !f.Contains($"{sep}bin{sep}", StringComparison.Ordinal))
            .Select(f => (f, File.ReadAllText(f)))];
    }
}
