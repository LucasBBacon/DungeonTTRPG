using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Canonical;
using Dungeon.Core.Combat;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>The ability <c>forcedMovement</c> data (M1-13b Task 6, plan call 6): its loading, its refusals and its bytes.</summary>
public class ForcedDataTests
{
    private const string AbilitiesFile = "abilities/abilities.json";

    private static string Record(string forced) =>
        $$"""{"id": "test.a", "kind": "atWill", "cost": "action", "target": {"shape": "single", "range": 1}, "forcedMovement": {{forced}}}""";

    [Fact]
    public void A_forcedMovement_list_loads_in_order()
    {
        var a = Load(Record("""[{"kind": "push", "squares": 1, "verbSourced": false}, {"kind": "pull", "squares": 2, "verbSourced": true}]"""))
            .Find<AbilityDefinition>("test.a")!;
        Assert.Equal<ForcedPart>([new(ForcedKind.Push, 1, false), new(ForcedKind.Pull, 2, true)], a.ForcedMovement.ToArray());
        Assert.Equal<ForcedPart>([new(ForcedKind.Shift, 3, true)],
            Load(Record("""[{"kind": "shift", "squares": 3, "verbSourced": true}]""")).Find<AbilityDefinition>("test.a")!.ForcedMovement.ToArray());
    }

    [Theory]
    [InlineData("[]", "$.abilities[0].forcedMovement")]
    [InlineData("""[{"kind": "bounce", "squares": 1, "verbSourced": false}]""", "$.abilities[0].forcedMovement[0].kind")]
    [InlineData("""[{"kind": "drag", "squares": 1, "verbSourced": false}]""", "$.abilities[0].forcedMovement[0].kind")]
    [InlineData("""[{"kind": "push", "squares": 0, "verbSourced": false}]""", "$.abilities[0].forcedMovement[0].squares")]
    [InlineData("""[{"kind": "push", "squares": 4, "verbSourced": false}]""", "$.abilities[0].forcedMovement[0].squares")]
    [InlineData("""[{"kind": "push", "squares": 1}]""", "$.abilities[0].forcedMovement[0].verbSourced")]
    [InlineData("""[{"kind": "push", "squares": 1, "verbSourced": true}, {"kind": "pull", "squares": 1, "verbSourced": false}]""", "$.abilities[0].forcedMovement[1].verbSourced")]
    [InlineData("""[{"kind": "shift", "squares": 1, "verbSourced": false}, {"kind": "push", "squares": 1, "verbSourced": false}]""", "$.abilities[0].forcedMovement[1].kind")]
    [InlineData("""[{"kind": "push", "squares": 1, "verbSourced": false}, {"kind": "shift", "squares": 1, "verbSourced": false}]""", "$.abilities[0].forcedMovement[1].kind")]
    [InlineData("""[{"kind": "push", "squares": 2, "verbSourced": false}, {"kind": "pull", "squares": 2, "verbSourced": false}]""", "$.abilities[0].forcedMovement[1].squares")]
    public void A_bad_forcedMovement_is_refused_at_its_path(string forced, string path)
    {
        var ex = Assert.Throws<ContentLoadException>(() => Load(Record(forced)));
        Assert.Equal(AbilitiesFile, ex.File);
        Assert.Equal(path, ex.Field);
    }

    [Fact]
    public void The_field_is_refused_on_a_reaction()
    {
        var ex = Assert.Throws<ContentLoadException>(() => Load(
            """{"id": "test.r", "kind": "reaction", "cost": "reaction", "reaction": {"trigger": "attackRoll", "bonus": 2}, "forcedMovement": [{"kind": "push", "squares": 1, "verbSourced": false}]}"""));
        Assert.Equal("$.abilities[0].forcedMovement", ex.Field);
    }

    [Fact]
    public void A_code_built_definition_meets_the_same_rules()
    {
        var built = new AbilityDefinition(
            "code", "test.built", AbilityKind.AtWill, new AbilityCost(CostKind.Action), null,
            new TargetSpec(TargetShape.Single, 1, 1, 0, false), null, [], [], null);
        Assert.NotNull(RulesContext.Create(Load(), abilities: [built with { ForcedMovement = [new(ForcedKind.Push, 3, false)] }]));

        ImmutableArray<ForcedPart>[] broken =
        [
            [new(ForcedKind.Drag, 1, false)],
            [new(ForcedKind.Push, 0, false)],
            [new(ForcedKind.Push, 1, true), new(ForcedKind.Pull, 1, false)],
            [new(ForcedKind.Shift, 1, false), new(ForcedKind.Pull, 1, false)],
            [new(ForcedKind.Push, 2, false), new(ForcedKind.Pull, 2, false)],
            [new((ForcedKind)99, 1, false)],
        ];
        foreach (var parts in broken)
        {
            var ex = Assert.Throws<ContentLoadException>(() => RulesContext.Create(Load(), abilities: [built with { ForcedMovement = parts }]));
            Assert.StartsWith("$.abilities[test.built].forcedMovement", ex.Field, StringComparison.Ordinal);
        }

        var reaction = new AbilityDefinition(
            "code", "test.r", AbilityKind.Reaction, new AbilityCost(CostKind.Reaction), null, null, null, [], [],
            new ReactionSpec(ReactionTrigger.AttackRoll, 2, ReactionMode.Always)) { ForcedMovement = [new(ForcedKind.Push, 1, false)] };
        Assert.Equal("$.abilities[test.r].forcedMovement", Assert.Throws<ContentLoadException>(() => RulesContext.Create(Load(), abilities: [reaction])).Field);
    }

    [Fact]
    public void A_default_forcedMovement_reads_as_empty()
    {
        var a = new AbilityDefinition(
            "code", "test.built", AbilityKind.AtWill, new AbilityCost(CostKind.Action), null,
            new TargetSpec(TargetShape.Single, 1, 1, 0, false), null, [], [], null, default);
        Assert.False(a.ForcedMovement.IsDefault);
        Assert.Empty(a.ForcedMovement);
        Assert.False((a with { ForcedMovement = default }).ForcedMovement.IsDefault);
        Assert.Empty(Load(Record("""[{"kind": "push", "squares": 1, "verbSourced": false}]""").Replace(", \"forcedMovement\"", ", \"x\"", StringComparison.Ordinal).Replace("\"x\": [{\"kind\": \"push\", \"squares\": 1, \"verbSourced\": false}]", "\"effects\": []", StringComparison.Ordinal))
            .Find<AbilityDefinition>("test.a")!.ForcedMovement);
        Assert.Equal(CanonicalWriter.Serialize(a), CanonicalWriter.Serialize(a with { ForcedMovement = ImmutableArray<ForcedPart>.Empty }));
    }

    [Fact]
    public void The_bytes_change_only_when_forcedMovement_changes()
    {
        byte[] Bytes(string forced) => CanonicalWriter.Serialize(Load(Record(forced)).Find<AbilityDefinition>("test.a")!);
        string push = """[{"kind": "push", "squares": 1, "verbSourced": false}]""";
        byte[] reference = Bytes(push);

        Assert.Equal(reference, Bytes(push));
        Assert.NotEqual(reference, Bytes("""[{"kind": "pull", "squares": 1, "verbSourced": false}]"""));
        Assert.NotEqual(reference, Bytes("""[{"kind": "push", "squares": 2, "verbSourced": false}]"""));
        Assert.NotEqual(reference, Bytes("""[{"kind": "push", "squares": 1, "verbSourced": true}]"""));

        // Differing elsewhere leaves the field's own contribution (field 9, before the tail) equal. The tail is fields
        // 10 and 11 (M1-14a): the hook's name ("None": a 4-byte length and 4 characters) and the combatOnly byte.
        const int tail = 4 + 4 + 1;
        var a = Load(Record(push)).Find<AbilityDefinition>("test.a")!;
        byte[] withParts = CanonicalWriter.Serialize(a);
        byte[] other = CanonicalWriter.Serialize(a with { Id = "test.bb" });
        byte[] empty = CanonicalWriter.Serialize(a with { ForcedMovement = [] });
        Assert.NotEqual(withParts, other);
        Assert.Equal(withParts[^tail..], empty[^tail..]);
        int grown = withParts.Length - empty.Length;
        Assert.True(grown > 0);
        Assert.Equal(withParts[^(grown + tail)..^tail], other[^(grown + tail)..^tail]);
        Assert.NotEqual(withParts[^(grown + tail)..^tail], empty[^(grown + tail)..^tail]);
    }

    private static ContentSet Load(params string[] records) =>
        ContentLoader.Load([new ContentFile(AbilitiesFile, "{\"abilities\": [" + string.Join(", ", records) + "]}")], [new AbilitiesKind()]);
}
