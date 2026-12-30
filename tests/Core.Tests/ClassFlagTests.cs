using Dungeon.Core.Canonical;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Conditions;
using Dungeon.Core.Content;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-20a-1 Task 4: the <c>flag</c> block of a class state flag and the condition equivalence table, the two halves of
/// <c>FlagNotCondition</c> (VG 9.2, VG-11). The check is tested in <see cref="VanguardCheckTests"/>.
/// </summary>
public class ClassFlagTests
{
    private const string Classes = ClassesKind.File;
    private const string Stances = StancesKind.File;
    private const string Equiv = ConditionEquivalenceKind.File;
    private const string MomentumKinds = "\"effectKinds\": [\"momentum.load\", \"cost.free.momentum\"]";
    private const string MomentumFlag = ",\n      \"flag\": {\"heldBy\": \"source\", \"display\": \"glint\"}";

    // --- The flag block ---

    [Fact]
    public void Momentum_and_Bar_the_Way_declare_their_flags()
    {
        var set = ItemFixtures.Repository();
        Assert.Equal(
            [null, null, null, new ClassFlag(FlagHolder.Source, FlagDisplay.Glint)],
            set.Find<ClassDefinition>("class.vanguard")!.Features.Select(f => f.Flag));
        Assert.Equal(new ClassFlag(FlagHolder.TurnPipeline, FlagDisplay.Row), set.Find<StanceDefinition>("stance.bar_the_way")!.Flag);
    }

    // VG 9.2 criterion 2: a flag has no save, tier or cure, so the block has no field for one.
    [Theory]
    [InlineData("\"heldBy\": \"source\"", "\"heldBy\": \"target\"", "flag.heldBy", "unknown FlagHolder")]
    [InlineData("\"heldBy\": \"source\", ", "", "flag.heldBy", "missing")]
    [InlineData("\"display\": \"glint\"", "\"display\": \"text\"", "flag.display", "unknown FlagDisplay")]
    [InlineData(", \"display\": \"glint\"", "", "flag.display", "missing")]
    [InlineData("\"display\": \"glint\"", "\"display\": \"glint\", \"save\": \"fortitude\"", "flag.save", "")]
    [InlineData("\"display\": \"glint\"", "\"display\": \"glint\", \"tier\": \"minor\"", "flag.tier", "")]
    [InlineData("\"display\": \"glint\"", "\"display\": \"glint\", \"cures\": []", "flag.cures", "")]
    public void Flag_refusals(string from, string to, string field, string says) =>
        RefusedSaying(Classes, "$.classes[0].features[3]." + field, says, Swap(Classes, from, to));

    [Fact]
    public void A_feature_with_options_has_no_flag() =>
        RefusedSaying(
            Classes, "$.classes[0].features[1].flag", "a feature with options has none",
            Swap(Classes, "\"option.vanguard.empower\"]", "\"option.vanguard.empower\"], \"flag\": {\"heldBy\": \"source\", \"display\": \"row\"}"));

    /// <summary>
    /// A condition's kind loads beside a flag block, so that a static check can report it (the failing fixture
    /// <c>FlagNotCondition</c> needs), and nowhere else in a class record.
    /// </summary>
    [Fact]
    public void A_conditions_kind_is_named_only_beside_a_flag_block()
    {
        var speedZero = Swap(Classes, MomentumKinds, "\"effectKinds\": [\"movement.speedZero\"]");
        Assert.Equal(
            ["movement.speedZero"],
            ItemFixtures.RepositoryWith(speedZero).Find<ClassDefinition>("class.vanguard")!.Features[3].EffectKinds.ToArray());
        RefusedSaying(
            Classes, "$.classes[0].features[3].effectKinds[0]", "only beside a flag block", speedZero, Swap(Classes, MomentumFlag, ""));

        var stance = Swap(Stances, "movement.remainingZero", "movement.speedZero");
        Assert.NotNull(ItemFixtures.RepositoryWith(stance).Find<StanceDefinition>("stance.bar_the_way"));
        RefusedSaying(
            Stances, "$.stances[0].effectKinds[0]", "only beside a flag block", stance,
            Swap(Stances, ",\n   \"flag\": {\"heldBy\": \"turnPipeline\", \"display\": \"row\"}", ""));
        RefusedSaying(
            OptionsKind.File, "$.options[1].ranks[0].effectKinds[0]", "only beside a flag block",
            Swap(OptionsKind.File, "\"damage.extraDice\"", "\"movement.speedZero\""));
    }

    [Fact]
    public void The_flag_is_in_the_canonical_bytes()
    {
        var set = ItemFixtures.Repository();
        var momentum = set.Find<ClassDefinition>("class.vanguard")!.Features[3];
        var stance = set.Find<StanceDefinition>("stance.bar_the_way")!;
        ClassFlag[] flags = [new(FlagHolder.Source, FlagDisplay.Row), new(FlagHolder.TurnPipeline, FlagDisplay.Glint)];
        Assert.All(flags, f => Assert.NotEqual(Digest.Of(momentum), Digest.Of(momentum with { Flag = f })));
        Assert.All(flags, f => Assert.NotEqual(Digest.Of(stance), Digest.Of(stance with { Flag = f })));
        Assert.NotEqual(Digest.Of(momentum), Digest.Of(momentum with { Flag = null }));
    }

    [Fact]
    public void A_null_flag_reads_as_no_flag() =>
        Assert.Null(
            ItemFixtures.RepositoryWith(Swap(Classes, MomentumFlag, ",\n      \"flag\": null"))
                .Find<ClassDefinition>("class.vanguard")!.Features[3].Flag);

    // --- The equivalence table ---

    [Fact]
    public void The_table_has_one_row_for_each_loaded_condition()
    {
        var set = ItemFixtures.Repository();
        var rows = set.All<ConditionEquivalence>();
        Assert.Equal(11, rows.Length);
        Assert.Equal(set.All<ConditionDefinition>().Select(c => c.Id), rows.Select(r => r.Id));
        Assert.All(rows, r => Assert.NotEmpty(r.EffectKinds));
    }

    /// <summary>
    /// Critic S1: Grappled's speed 0 and Bar the Way's stop are two kinds. A speed of 0 lasts and is cured; the stop is spent
    /// movement of one turn, and speed is untouched (VG 7.4).
    /// </summary>
    [Fact]
    public void A_speed_of_zero_is_not_the_stop()
    {
        var set = ItemFixtures.Repository();
        Assert.Equal(["movement.speedZero", "attack.disadvantageVsOthers"], set.Find<ConditionEquivalence>("cond.grappled")!.EffectKinds.ToArray());
        string[] flags = ["momentum.load", "cost.free.momentum", "movement.remainingZero"];
        Assert.Empty(set.All<ConditionEquivalence>().SelectMany(r => r.EffectKinds).Intersect(flags));
    }

    // Every condition kind is some condition's: the list holds nothing that the table and the rows in code do not use.
    [Fact]
    public void The_table_and_the_rows_in_code_use_every_condition_kind() =>
        Assert.Equal(
            ClassEffectKinds.Conditions,
            ItemFixtures.Repository().All<ConditionEquivalence>().AddRange(ConditionEquivalence.Core).SelectMany(r => r.EffectKinds).Distinct().Order(StringComparer.Ordinal));

    [Theory]
    [InlineData("  {\"condition\": \"cond.grappling\", \"effectKinds\": [\"grapple.hold\"]},\n", "", "$.equiv", "\"cond.grappling\" of conditions/conditions.json has no row")]
    [InlineData("\"cond.surprised\"", "\"cond.surprising\"", "$.equiv[10].condition", "names no record of conditions/conditions.json")]
    [InlineData("\"cond.bleeding\"", "\"cond.zero\"", "$.equiv[1].condition", "out of ordinal order")]
    [InlineData("\"cond.dazed\"", "\"cond.bleeding\"", "$.equiv[1].condition", "")] // the loader's repeated id
    [InlineData("[\"grapple.hold\"]", "[]", "$.equiv[5].effectKinds", "equivalent to something")]
    [InlineData("[\"grapple.hold\"]", "[\"grapple.holds\"]", "$.equiv[5].effectKinds[0]", "unknown class effect kind")]
    [InlineData("[\"grapple.hold\"]", "[\"grapple.hold\", \"grapple.hold\"]", "$.equiv[5].effectKinds[1]", "appears twice")]
    public void Table_refusals(string from, string to, string field, string says) => RefusedSaying(Equiv, field, says, Swap(Equiv, from, to));

    /// <summary>
    /// A table that is there and empty still owes its rows: only an absent file is optional. <c>FlagNotCondition</c>
    /// fails when the table is absent.
    /// </summary>
    [Fact]
    public void An_empty_table_is_refused() =>
        RefusedSaying(
            Equiv, "$.equiv", "\"cond.bleeding\" of conditions/conditions.json has no row", (Equiv, _ => "{\"equiv\": []}"));

    [Fact]
    public void A_table_without_the_conditions_file_is_refused()
    {
        var ex = Assert.Throws<ContentLoadException>(
            () => ContentLoader.Load(ItemFixtures.EditedRepository(EndsNothing).Where(f => f.Name != "conditions/conditions.json")));
        Assert.Equal((Equiv, "$.equiv[0].condition"), (ex.File, ex.Field));
        Assert.Contains("\"cond.bleeding\" names no record of conditions/conditions.json", ex.Message, StringComparison.Ordinal);
    }

    // Grim Resolve names conditions, and its file resolves first.
    private static readonly (string File, Func<string, string> Edit)[] EndsNothing =
    [
        Swap(TalentsKind.File, "\"condition.end\", ", ""),
        Swap(TalentsKind.File, ", \"ends\": [\"cond.dazed\", \"cond.frightened\", \"cond.bleeding\"]", ""),
    ];

    // One vocabulary: the table may name a class's kind, which is what makes a failing flag possible.
    [Fact]
    public void The_table_may_name_a_class_kind() =>
        Assert.Equal(
            ["movement.remainingZero"],
            ItemFixtures.RepositoryWith(Swap(Equiv, "\"grapple.hold\"", "\"movement.remainingZero\""))
                .Find<ConditionEquivalence>("cond.grappling")!.EffectKinds.ToArray());

    [Fact]
    public void The_table_is_optional_and_sorts_before_the_conditions()
    {
        var files = ContentKinds.All.Select(k => k.FileName).ToArray();
        Assert.Equal(files.Order(StringComparer.Ordinal), files);
        int at = Array.IndexOf(files, Equiv);
        Assert.Equal("conditions/conditions.json", files[at + 1]);
        var kind = ContentKinds.All[at];
        Assert.Equal(("equiv", "condition", false, false), (kind.ArrayName, kind.IdField, kind.IdsAreContentIds, kind.ReadByGeneration));
        Assert.Empty(ContentLoader.Load(ItemFixtures.EditedRepository().Where(f => f.Name != Equiv)).All<ConditionEquivalence>());
    }

    [Fact]
    public void Every_field_of_a_row_is_in_the_canonical_bytes()
    {
        var row = new ConditionEquivalence(Equiv, "cond.a", ["grapple.hold"]);
        Assert.NotEqual(Digest.Of(row), Digest.Of(row with { Id = "cond.b" }));
        Assert.NotEqual(Digest.Of(row), Digest.Of(row with { EffectKinds = ["damage.overTime"] }));
    }
}
