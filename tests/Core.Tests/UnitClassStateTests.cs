using Dungeon.Core.ClassModel;
using Xunit;
using static Dungeon.Core.Tests.Fixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-19b Task 2 (save version 25): a unit's class (<see cref="Unit.Class"/>): its default, save and load, digest and the
/// checks of <see cref="GameState.Create"/>, which a load shares. M1-21b Task 1 (save version 30): the same of its picks.
/// </summary>
public class UnitClassStateTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitClass Vanguard = new("class.vanguard", ["stance.bar_the_way"]);
    private static readonly UnitClass Picked = Vanguard with { Talents = ["talent.a", "talent.b"], Subclass = "subclass.a" };

    private const string VanguardJson = "\"class\":{\"id\":\"class.vanguard\",\"stances\":[\"stance.bar_the_way\"],\"talents\":[],\"subclass\":null},\"empowerMarks\":[],\"momentum\":null,\"share\":null}";

    private static Unit Classed(UnitClass? held, int level = 1) =>
        U(1, 0, 0) with { Stats = Fixtures.Stats with { Level = level }, Class = held };

    // The unit beside a classless ally, out of combat, seed 7.
    private static GameState State(Unit unit) => GameState.Create(GridMap.Parse("..."), [unit, U(2, 1, 0)], 7, hero: P1);

    private static string CreateRefuses(Unit unit) => Assert.Throws<ArgumentException>(() => State(unit)).Message;

    // A save of a classed level-1 hero with `from` replaced by `to` is refused; returns the refusal's text.
    private static string LoadRefuses(string from, string to) => LoadRefuses(Classed(Vanguard), from, to);

    private static string LoadRefuses(Unit unit, string from, string to)
    {
        string json = Snapshot.Save(State(unit));
        Assert.Contains(from, json, StringComparison.Ordinal);
        return Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace(from, to, StringComparison.Ordinal))).ToString();
    }

    [Fact]
    public void A_unit_has_no_class_by_default()
    {
        Assert.Null(U(1, 0, 0).Class);
        Assert.EndsWith("\"offTurnOnHit\":\"Never\",\"class\":null,\"empowerMarks\":[],\"momentum\":null,\"share\":null}", UnitJson(Snapshot.Save(State(U(1, 0, 0)))), StringComparison.Ordinal);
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
    public void The_class_id_each_stance_each_talent_and_the_subclass_reach_the_digest()
    {
        UnitClass?[] held =
        [
            null, new("class.a"), new("class.b"), new("class.a", ["stance.a"]), new("class.a", ["stance.b"]),
            new("class.a", ["stance.a", "stance.b"]),
            new("class.a", [], ["stance.a"]), new("class.a", [], ["talent.a"]), new("class.a", [], ["talent.a", "talent.b"]),
            new("class.a", [], [], "talent.a"), new("class.a", [], [], "subclass.a"),
        ];
        var digests = held.Select(c => StateDigest.Of(State(Classed(c, level: 3)))).ToArray();
        Assert.Equal(digests.Length, digests.Distinct().Count());
    }

    [Fact]
    public void An_uninitialised_stance_or_talent_list_reads_as_empty()
    {
        var bare = new UnitClass("class.vanguard");
        Assert.False(bare.Stances.IsDefault || bare.Talents.IsDefault);
        Assert.False((Vanguard with { Stances = default }).Stances.IsDefault);
        Assert.False((Picked with { Talents = default }).Talents.IsDefault);

        string json = Snapshot.Save(State(Classed(bare)));
        Assert.Contains("\"class\":{\"id\":\"class.vanguard\",\"stances\":[],\"talents\":[],\"subclass\":null},\"empowerMarks\":[],\"momentum\":null,\"share\":null}", json, StringComparison.Ordinal);
        Assert.Empty(Snapshot.Load(json).FindUnit(P1)!.Class!.Stances);
    }

    [Theory]
    [InlineData("," + VanguardJson, "}")]
    [InlineData("{\"id\":\"class.vanguard\",", "{")]
    [InlineData(",\"stances\":[\"stance.bar_the_way\"]", "")]
    [InlineData(",\"talents\":[]", "")]
    [InlineData("\"talents\":[]", "\"talents\":null")]
    [InlineData("\"talents\":[]", "\"talents\":[null]")]
    [InlineData(",\"subclass\":null", "")]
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
    public void The_picks_round_trip()
    {
        var s = State(Classed(Picked, level: 3));
        string json = Snapshot.Save(s);
        Assert.Contains(
            "\"stances\":[\"stance.bar_the_way\"],\"talents\":[\"talent.a\",\"talent.b\"],\"subclass\":\"subclass.a\"},", json, StringComparison.Ordinal);

        var loaded = Snapshot.Load(json);
        var held = loaded.FindUnit(P1)!.Class!;
        Assert.Equal("talent.a,talent.b subclass.a", $"{string.Join(',', held.Talents)} {held.Subclass}");
        Assert.Equal(StateDigest.Of(s), StateDigest.Of(loaded));
        Assert.Equal(json, Snapshot.Save(loaded));
    }

    [Theory]
    [InlineData("[\"talent.a\",\"talent.b\"]", "[\"talent.b\",\"talent.a\"]", "unit 1 must list its talents in ordinal order, each once ('talent.b' then 'talent.a').")]
    [InlineData("[\"talent.a\",\"talent.b\"]", "[\"talent.a\",\"talent.a\"]", "unit 1 must list its talents in ordinal order, each once ('talent.a' then 'talent.a').")]
    [InlineData("\"talent.b\"", "\"Talent B\"", "unit 1 has talent 'Talent B', which is not a content id ([a-z0-9_.:-]).")]
    [InlineData("\"subclass.a\"", "\"Subclass A\"", "unit 1 has subclass 'Subclass A', which is not a content id ([a-z0-9_.:-]).")]
    [InlineData("\"subclass.a\"", "\"\"", "unit 1 has subclass '', which is not a content id ([a-z0-9_.:-]).")]
    [InlineData("\"level\":3", "\"level\":2", "unit 1 has a subclass at level 2; it is chosen at level 3.")]
    [InlineData("\"level\":3", "\"level\":1", "unit 1 has a talent at level 1; the first is chosen at level 2.")]
    public void A_pick_that_no_unit_could_hold_is_refused(string from, string to, string text) =>
        Assert.Contains(text, LoadRefuses(Classed(Picked, level: 3), from, to), StringComparison.Ordinal);

    /// <summary>A pick may come at its level and not before, a unit may lack the picks of its level, and Create refuses as a load does.</summary>
    [Fact]
    public void The_first_talent_is_of_level_2_and_a_subclass_of_level_3()
    {
        UnitClass talent = Vanguard with { Talents = ["talent.a"] }, subclass = Vanguard with { Subclass = "subclass.a" };
        Assert.Contains("has a talent at level 1", CreateRefuses(Classed(talent, level: 1)), StringComparison.Ordinal);
        Assert.Contains("has a subclass at level 1", CreateRefuses(Classed(subclass, level: 1)), StringComparison.Ordinal);
        Assert.Contains("has a subclass at level 2", CreateRefuses(Classed(subclass, level: 2)), StringComparison.Ordinal);
        Assert.NotNull(State(Classed(talent, level: 2)));
        Assert.NotNull(State(Classed(subclass, level: 3)));
    }

    [Fact]
    public void Every_neighbour_of_a_list_is_compared() =>
        Assert.Contains(
            "('talent.c' then 'talent.b')", CreateRefuses(Classed(Vanguard with { Talents = ["talent.a", "talent.c", "talent.b"] }, level: 3)), StringComparison.Ordinal);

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
        int last = json.LastIndexOf("\"class\":null,\"empowerMarks\":[],\"momentum\":null,\"share\":null", StringComparison.Ordinal);
        string edited = json[..last] + VanguardJson[..^1] + json[(last + "\"class\":null,\"empowerMarks\":[],\"momentum\":null,\"share\":null".Length)..];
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
    public void A_class_or_pick_id_that_names_no_record_still_loads()
    {
        string json = Snapshot.Save(State(Classed(new UnitClass("class.nobody", ["stance.nothing"], ["talent.nothing"], "subclass.nothing"), level: 3)));
        var held = Snapshot.Load(json).FindUnit(P1)!.Class!;
        Assert.Equal(("class.nobody", "talent.nothing", "subclass.nothing"), (held.Id, Assert.Single(held.Talents), held.Subclass));
    }

    // The first unit's object in the save.
    private static string UnitJson(string json)
    {
        int end = json.IndexOf("},{\"id\":2,", StringComparison.Ordinal);
        Assert.True(end > 0);
        return json[..(end + 1)];
    }
}
