using Dungeon.Core.ClassModel;
using Xunit;
using static Dungeon.Core.Tests.Fixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-19b Task 2 (save version 25): a unit's class (<see cref="Unit.Class"/>): its default, save and load, digest and the
/// checks of <see cref="GameState.Create"/>, which a load shares. Nothing reads the class yet.
/// </summary>
public class UnitClassStateTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitClass Vanguard = new("class.vanguard", ["stance.bar_the_way"]);

    private const string VanguardJson = "\"class\":{\"id\":\"class.vanguard\",\"stances\":[\"stance.bar_the_way\"]},\"empowerMarks\":[],\"momentum\":null}";

    private static Unit Classed(UnitClass? held, int level = 1) =>
        U(1, 0, 0) with { Stats = Fixtures.Stats with { Level = level }, Class = held };

    // The unit beside a classless ally, out of combat, seed 7.
    private static GameState State(Unit unit) => GameState.Create(GridMap.Parse("..."), [unit, U(2, 1, 0)], 7, hero: P1);

    private static string CreateRefuses(Unit unit) => Assert.Throws<ArgumentException>(() => State(unit)).Message;

    // A save of a classed level-1 hero with `from` replaced by `to` is refused; returns the refusal's text.
    private static string LoadRefuses(string from, string to)
    {
        string json = Snapshot.Save(State(Classed(Vanguard)));
        Assert.Contains(from, json, StringComparison.Ordinal);
        return Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace(from, to, StringComparison.Ordinal))).ToString();
    }

    [Fact]
    public void A_unit_has_no_class_by_default()
    {
        Assert.Null(U(1, 0, 0).Class);
        Assert.EndsWith("\"offTurnOnHit\":\"Never\",\"class\":null,\"empowerMarks\":[],\"momentum\":null}", UnitJson(Snapshot.Save(State(U(1, 0, 0)))), StringComparison.Ordinal);
    }

    [Fact]
    public void A_classed_unit_round_trips()
    {
        var s = State(Classed(Vanguard));
        string json = Snapshot.Save(s);
        Assert.Contains("\"offTurnOnHit\":\"Never\"," + VanguardJson, json, StringComparison.Ordinal);

        var loaded = Snapshot.Load(json);
        var held = loaded.FindUnit(P1)!.Class!;
        Assert.Equal("class.vanguard", held.Id);
        Assert.Equal(["stance.bar_the_way"], held.Stances.ToArray());
        Assert.Null(loaded.FindUnit(new UnitId(2))!.Class);
        Assert.Equal(StateDigest.Of(s), StateDigest.Of(loaded));
        Assert.Equal(json, Snapshot.Save(loaded));
    }

    [Fact]
    public void The_class_id_and_each_stance_reach_the_digest()
    {
        UnitClass?[] held =
        [
            null, new("class.a"), new("class.b"), new("class.a", ["stance.a"]), new("class.a", ["stance.b"]),
            new("class.a", ["stance.a", "stance.b"]),
        ];
        var digests = held.Select(c => StateDigest.Of(State(Classed(c)))).ToArray();
        Assert.Equal(digests.Length, digests.Distinct().Count());
    }

    [Fact]
    public void An_uninitialised_stance_list_reads_as_empty()
    {
        var bare = new UnitClass("class.vanguard");
        Assert.False(bare.Stances.IsDefault);
        Assert.False((Vanguard with { Stances = default }).Stances.IsDefault);

        string json = Snapshot.Save(State(Classed(bare)));
        Assert.Contains("\"class\":{\"id\":\"class.vanguard\",\"stances\":[]},\"empowerMarks\":[],\"momentum\":null}", json, StringComparison.Ordinal);
        Assert.Empty(Snapshot.Load(json).FindUnit(P1)!.Class!.Stances);
    }

    [Theory]
    [InlineData("," + VanguardJson, "}")]
    [InlineData("{\"id\":\"class.vanguard\",", "{")]
    [InlineData(",\"stances\":[\"stance.bar_the_way\"]", "")]
    [InlineData("\"id\":\"class.vanguard\"", "\"id\":null")]
    [InlineData("[\"stance.bar_the_way\"]", "null")]
    [InlineData("[\"stance.bar_the_way\"]", "[null]")]
    public void A_save_without_a_class_member_is_a_format_error(string from, string to) => LoadRefuses(from, to);

    [Theory]
    [InlineData("Class.Vanguard")]
    [InlineData("")]
    public void A_class_id_that_is_not_a_content_id_is_refused(string id)
    {
        string text = $"unit 1 has class '{id}', which is not a content id ([a-z0-9_.:-]).";
        Assert.Contains(text, CreateRefuses(Classed(new UnitClass(id))), StringComparison.Ordinal);
        Assert.Contains(text, LoadRefuses("\"class.vanguard\"", $"\"{id}\""), StringComparison.Ordinal);
    }

    [Fact]
    public void A_stance_that_is_not_a_content_id_is_refused()
    {
        const string Text = "unit 1 has stance 'Bar the Way', which is not a content id ([a-z0-9_.:-]).";
        Assert.Contains(Text, CreateRefuses(Classed(new UnitClass("class.a", ["Bar the Way"]))), StringComparison.Ordinal);
        Assert.Contains(Text, LoadRefuses("\"stance.bar_the_way\"", "\"Bar the Way\""), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("stance.b", "stance.a")]
    [InlineData("stance.a", "stance.a")]
    public void Stances_out_of_order_or_repeated_are_refused(string first, string second)
    {
        string text = $"unit 1 must list its stances in ordinal order, each once ('{first}' then '{second}').";
        Assert.Contains(text, CreateRefuses(Classed(new UnitClass("class.a", [first, second]))), StringComparison.Ordinal);
        Assert.Contains(text, LoadRefuses("[\"stance.bar_the_way\"]", $"[\"{first}\",\"{second}\"]"), StringComparison.Ordinal);
    }

    [Fact]
    public void An_enemy_with_a_class_is_refused()
    {
        const string Text = "unit 3 has a class; only a party unit has one.";
        var foe = new Unit(new UnitId(3), new GridPos(2, 0), Faction.Enemy, [], EnemyStats, 12);
        Assert.Contains(
            Text,
            Assert.Throws<ArgumentException>(() => GameState.Create(GridMap.Parse("..."), [U(1, 0, 0), foe with { Class = Vanguard }], 7, hero: P1)).Message,
            StringComparison.Ordinal);

        string json = Snapshot.Save(GameState.Create(GridMap.Parse("..."), [U(1, 0, 0), foe], 7, hero: P1));
        int last = json.LastIndexOf("\"class\":null,\"empowerMarks\":[],\"momentum\":null", StringComparison.Ordinal);
        string edited = json[..last] + VanguardJson[..^1] + json[(last + "\"class\":null,\"empowerMarks\":[],\"momentum\":null".Length)..];
        Assert.Contains(Text, Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(edited)).ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    public void A_classed_unit_outside_the_built_levels_is_refused(int level)
    {
        string text = $"unit 1 has a class at level {level}; the built class levels are 1 to 3.";
        Assert.Contains(text, CreateRefuses(Classed(Vanguard, level)), StringComparison.Ordinal);
        Assert.Contains(text, LoadRefuses("\"level\":1", $"\"level\":{level}"), StringComparison.Ordinal);

        // The controls: a unit with no class at that level, and a classed one at each built level.
        Assert.Equal(level, State(Classed(null, level)).FindUnit(P1)!.Stats.Level);
        Assert.All(Enumerable.Range(1, ClassLevels.Built), n => Assert.NotNull(State(Classed(Vanguard, n)).FindUnit(P1)!.Class));
    }

    /// <summary>The house rule: a rules-aware check is a query, not a load check. <c>Classes.Of</c> throws for this unit.</summary>
    [Fact]
    public void A_class_id_that_names_no_record_still_loads()
    {
        string json = Snapshot.Save(State(Classed(new UnitClass("class.nobody", ["stance.nothing"]))));
        Assert.Equal("class.nobody", Snapshot.Load(json).FindUnit(P1)!.Class!.Id);
    }

    // The first unit's object in the save.
    private static string UnitJson(string json)
    {
        int end = json.IndexOf("},{\"id\":2,", StringComparison.Ordinal);
        Assert.True(end > 0);
        return json[..(end + 1)];
    }
}
