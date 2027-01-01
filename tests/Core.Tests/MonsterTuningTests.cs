using Dungeon.Core.Canonical;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Core.MonsterModel;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;

namespace Dungeon.Core.Tests;

/// <summary>M1-22a Task 1: the monster tuning (<c>monsters/tuning.json</c>; ENM 5.3, 6.2, 10.1, 13.3).</summary>
public class MonsterTuningTests
{
    private const string File = MonsterTuningKind.File;

    private static MonsterTuning Tuning => Assert.Single(ItemFixtures.Repository().All<MonsterTuning>());

    // ENM 6.2's HP and damage columns and 5.3's spread, a level a row.
    [Fact]
    public void The_rows_are_the_target_table()
    {
        Assert.Equal(Enumerable.Range(0, 13), Tuning.Rows.Select(r => r.Level));
        Assert.Equal([9, 12, 15, 18, 22, 32, 36, 40, 46, 50, 54, 58, 62], Tuning.Rows.Select(r => r.Hp));
        Assert.Equal([35, 45, 55, 75, 85, 105, 125, 135, 155, 175, 185, 205, 225], Tuning.Rows.Select(r => r.DamageTenths));
        Assert.Equal([2, 2, 2, 3, 3, 3, 4, 4, 4, 5, 5, 5, 5], Tuning.Rows.Select(r => r.Main));
        Assert.Equal([1, 1, 1, 2, 2, 2, 3, 3, 3, 4, 4, 4, 4], Tuning.Rows.Select(r => r.Secondary));
    }

    [Fact]
    public void The_roles_and_the_costs_are_the_specs()
    {
        Assert.Equal(
            [(MonsterRole.Brute, -2), (MonsterRole.Soldier, 0), (MonsterRole.Marksman, 0), (MonsterRole.Swarmer, -2)],
            Tuning.Roles.Select(r => (r.Role, r.Guile)));
        Assert.Equal(Enum.GetValues<MonsterRole>(), Tuning.Roles.Select(r => r.Role)); // a role is its row's index
        Assert.Equal<int>([4, 5, 7, 10, 14, 20, 28], Tuning.LevelCost);
    }

    private const string Row1 = "{\"level\": 1, \"hp\": 12, \"damageTenths\": 45, \"main\": 2, \"secondary\": 1}";
    private const string Row3 = "{\"level\": 3, \"hp\": 18, \"damageTenths\": 75, \"main\": 3, \"secondary\": 2}";
    private const string Row12 = "{\"level\": 12, \"hp\": 62, \"damageTenths\": 225, \"main\": 5, \"secondary\": 4}";

    [Theory]
    [InlineData(Row1 + ",", "", "rows", "there are 12 rows")]
    [InlineData(Row12, Row12 + ", {\"level\": 13, \"hp\": 63, \"damageTenths\": 226, \"main\": 5, \"secondary\": 4}", "rows", "there are 14 rows")]
    [InlineData(Row1, "null", "rows[1]", "missing")]
    [InlineData("{\"level\": 1,", "{", "rows[1].level", "missing")]
    [InlineData("{\"level\": 1,", "{\"level\": 2,", "rows[1].level", "this is 1")]
    [InlineData("\"hp\": 12, ", "", "rows[1].hp", "missing")]
    [InlineData("\"hp\": 12,", "\"hp\": 9,", "rows[1].hp", "above 9 here")]
    [InlineData("\"hp\": 9,", "\"hp\": 0,", "rows[0].hp", "above 0 here")]
    [InlineData("\"hp\": 62", "\"hp\": 10001", "rows[12].hp", "at most 10000")]
    [InlineData("\"damageTenths\": 225", "\"damageTenths\": 10001", "rows[12].damageTenths", "at most 10000")]
    [InlineData("\"damageTenths\": 45", "\"damageTenths\": 35", "rows[1].damageTenths", "above 35 here")]
    [InlineData("\"damageTenths\": 35", "\"damageTenths\": 0", "rows[0].damageTenths", "above 0 here")]
    [InlineData("\"damageTenths\": 35", "\"damageTenths\": 3.5", "rows[0].damageTenths", "")]
    [InlineData(Row3, "{\"level\": 3, \"hp\": 18, \"damageTenths\": 75, \"main\": 1, \"secondary\": 0}", "rows[3].main", "it is 2 to 5 here")]
    [InlineData(Row3, "{\"level\": 3, \"hp\": 18, \"damageTenths\": 75, \"main\": 6, \"secondary\": 2}", "rows[3].main", "it is 2 to 5 here")]
    [InlineData(Row3, "{\"level\": 3, \"hp\": 18, \"damageTenths\": 75, \"main\": 3, \"secondary\": 3}", "rows[3].secondary", "below the main one")]
    [InlineData(Row3, "{\"level\": 3, \"hp\": 18, \"damageTenths\": 75, \"main\": 3, \"secondary\": 0}", "rows[3].secondary", "at least 1")]
    [InlineData(Row1, "{\"level\": 1, \"hp\": 12, \"damageTenths\": 45, \"main\": 2, \"secondary\": 1, \"ac\": 13}", "rows[1].ac", "")] // M1-22b adds it
    [InlineData("\"damageTenths\": 35, \"main\": 2, \"secondary\": 1", "\"damageTenths\": 35, \"main\": 2, \"secondary\": -1", "rows[0].secondary", "at least 0")]
    [InlineData(", \"swarmer\": {\"guile\": -2}", "", "roles.swarmer", "missing")]
    [InlineData("\"swarmer\": {\"guile\": -2}", "\"swarmer\": {}", "roles.swarmer.guile", "missing")]
    [InlineData("\"soldier\": {\"guile\": 0}", "\"soldier\": {\"guile\": 3}", "roles.soldier.guile", "it is -2 to 2")]
    [InlineData("\"soldier\": {\"guile\": 0}", "\"soldier\": {\"guile\": -3}", "roles.soldier.guile", "it is -2 to 2")]
    [InlineData("\"roles\": {", "\"roles\": {\"leader\": {\"guile\": 2}, ", "roles.leader", "")]
    [InlineData("[4, 5, 7, 10, 14, 20, 28]", "[4, 5, 7, 10, 14, 20]", "levelCost", "there are 7, from -3 to +3")]
    [InlineData("[4, 5, 7, 10, 14, 20, 28]", "[4, 5, 7, 10, 14, 20, 28, 40]", "levelCost", "there are 8 costs")]
    [InlineData("[4, 5, 7, 10, 14, 20, 28]", "[4, 5, 5, 10, 14, 20, 28]", "levelCost[2]", "above 5 here")]
    [InlineData("[4, 5, 7, 10, 14, 20, 28]", "[0, 5, 7, 10, 14, 20, 28]", "levelCost[0]", "above 0 here")]
    [InlineData("[4, 5, 7, 10, 14, 20, 28]", "[4, 5, 7, 10, 14, 20, 10001]", "levelCost[6]", "at most 10000")]
    [InlineData("[4, 5, 7, 10, 14, 20, 28]", "[4, null, 7, 10, 14, 20, 28]", "levelCost[1]", "missing")]
    public void Tuning_refusals(string from, string to, string field, string says) =>
        RefusedSaying(File, "$." + field, says, Swap(File, from, to));

    /// <summary>The highest value of each bound loads: 10000 for the HP, the damage and a cost, and 2 for a role's guile.</summary>
    [Fact]
    public void The_highest_legal_values_load()
    {
        var t = ItemFixtures.RepositoryWith(
            Swap(File, "\"hp\": 62", "\"hp\": 10000"),
            Swap(File, "\"damageTenths\": 225", "\"damageTenths\": 10000"),
            Swap(File, "20, 28]", "20, 10000]"),
            Swap(File, "\"soldier\": {\"guile\": 0}", "\"soldier\": {\"guile\": 2}")).Find<MonsterTuning>(MonsterTuning.RecordId)!;
        Assert.Equal(
            (10_000, 10_000, 10_000, 2),
            (t.Rows[12].Hp, t.Rows[12].DamageTenths, t.LevelCost[6], t.Roles[(int)MonsterRole.Soldier].Guile));
    }

    [Theory]
    [InlineData("{}", "rows")]
    [InlineData("{\"rows\": null}", "rows")]
    public void A_tuning_without_a_block_is_refused(string text, string field) =>
        RefusedSaying(File, "$." + field, "missing", (File, _ => text));

    [Theory]
    [InlineData("\"roles\": {\"brute\"", "roles")]
    [InlineData("\"levelCost\": [", "levelCost")]
    public void A_null_block_is_refused(string starts, string field) =>
        RefusedSaying(File, "$." + field, "missing", (File, text =>
        {
            int at = text.IndexOf(starts, StringComparison.Ordinal);
            int end = text.IndexOf('\n', at);
            return text[..at] + $"\"{field}\": null" + (text[end - 1] == ',' ? "," : "") + text[end..];
        }));

    [Fact]
    public void Every_field_of_the_tuning_is_in_the_canonical_bytes()
    {
        var t = Tuning;
        var row = t.Rows[0];
        MonsterTuning[] others =
        [
            .. new[] { row with { Level = 9 }, row with { Hp = 1 }, row with { DamageTenths = 1 }, row with { Main = 1 }, row with { Secondary = 0 } }
                .Select(r => t with { Rows = t.Rows.SetItem(0, r) }),
            t with { Roles = t.Roles.SetItem(0, new MonsterRoleTuning(MonsterRole.Soldier, -2)) },
            t with { Roles = t.Roles.SetItem(0, new MonsterRoleTuning(MonsterRole.Brute, -1)) },
            t with { LevelCost = t.LevelCost.SetItem(0, 3) },
        ];
        Assert.Equal(others.Length + 1, others.Append(t).Select(o => Digest.Of(o)).Distinct().Count());
    }

    [Fact]
    public void The_tuning_kind_is_one_object_that_generation_reads()
    {
        var kind = Assert.Single(ContentKinds.All, k => k is MonsterTuningKind);
        Assert.Equal((File, false, true), (kind.FileName, kind.IdsAreContentIds, kind.ReadByGeneration));
    }

    [Fact]
    public void The_rules_hold_the_tuning_and_none_without_its_file()
    {
        var rules = RulesContext.Create(ItemFixtures.Repository());
        Assert.NotNull(rules.MonsterTuning);
        Assert.Same(rules.MonsterTuning, rules.WithActionsPerTurn(2).MonsterTuning); // the copy constructor carries it
        Assert.Contains(File, RulesContext.ContentFiles);
        Assert.Null(RulesContext.Empty.MonsterTuning);
    }
}
