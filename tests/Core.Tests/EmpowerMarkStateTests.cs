using Dungeon.Core.Combat;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;
using static Dungeon.Core.Tests.Fixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-20e Task 1 (save version 28; VG 6.6, 13.1): what a unit's Empower lines leave for its turn
/// (<see cref="Unit.EmpowerMarks"/>): the shape, the save and load checks, the digest and the clears. The states are built by
/// hand.
/// </summary>
public class EmpowerMarkStateTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId P2 = new(2);
    private static readonly UnitId E3 = new(3);
    private static readonly RulesContext Rules = ContestKit.Rules;

    // The hero P1 and its ally P2 (party) and E3 (enemy), out of combat.
    private static GameState Calm() =>
        GameState.Create(
            GridMap.Parse(".....", ".....", "....."),
            [U(1, 0, 1), U(2, 1, 1), new Unit(E3, new GridPos(4, 1), Faction.Enemy, [], EnemyStats, 12)],
            7,
            hero: P1);

    // In a fight in round 2, on P1's turn, the fifth turn of the run.
    private static GameState Fight() => Calm() with { Combat = new CombatState([P1, P2, E3], 0, 2), TurnId = 5 };

    private static GameState With(GameState s, UnitId id, params EmpowerMark[] marks)
    {
        var u = s.FindUnit(id)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), u with { EmpowerMarks = [.. marks] }) };
    }

    private static readonly EmpowerMark[] Two = [new(VerbIds.Lunge, E3, 5), new(VerbIds.Pry, E3, 5)];

    [Fact]
    public void The_verbs_that_leave_a_mark_are_the_lines_with_a_flag_and_parry()
    {
        Assert.Equal(["verb.lunge", "verb.nick", "verb.pry"], EmpowerMark.Verbs.ToArray());
        var flagged = ItemFixtures.Repository().All<ClassModel.EmpowerLine>().Where(l => l.Flag is not null).Select(l => l.VerbId);
        Assert.Equal(EmpowerMark.Verbs.Add(VerbIds.Parry).Order(StringComparer.Ordinal).ToArray(), flagged.ToArray()); // Parry's comes with M2-04
    }

    [Fact]
    public void Marks_round_trip_and_reach_the_digest()
    {
        var s = With(Fight(), P1, Two);
        string json = Snapshot.Save(s);
        Assert.Contains(
            "\"empowerMarks\":[{\"verb\":\"verb.lunge\",\"target\":3,\"turnId\":5},{\"verb\":\"verb.pry\",\"target\":3,\"turnId\":5}],\"momentum\":null,\"share\":null}", json);

        var loaded = Snapshot.Load(json);
        Assert.Equal(Two, loaded.FindUnit(P1)!.EmpowerMarks.ToArray());
        Assert.Equal(StateDigest.Of(s), StateDigest.Of(loaded));
        Assert.Equal(json, Snapshot.Save(loaded));

        EmpowerMark[] others = [new(VerbIds.Nick, E3, 5), new(VerbIds.Lunge, P2, 5), new(VerbIds.Lunge, E3, 4)];
        var digests = others.Select(m => StateDigest.Of(With(Fight(), P1, m)))
            .Append(StateDigest.Of(With(Fight(), P1, Two[0]))).Append(StateDigest.Of(Fight())).ToArray();
        Assert.Equal(digests.Length, digests.Distinct().Count());
    }

    [Fact]
    public void An_empty_list_is_written_and_a_missing_one_refused()
    {
        string json = Snapshot.Save(Calm());
        Assert.False((U(1, 0, 0) with { EmpowerMarks = default }).EmpowerMarks.IsDefault);
        Assert.Contains(",\"empowerMarks\":[],\"momentum\":null,\"share\":null}", json);
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace(",\"empowerMarks\":[]", "", StringComparison.Ordinal)));
        Assert.Throws<SnapshotFormatException>(
            () => Snapshot.Load(json.Replace("\"empowerMarks\":[]", "\"empowerMarks\":null", StringComparison.Ordinal)));

        // A log names no rules version, so the save version alone refuses a save and a log made before the marks.
        string v27 = json.Replace(SaveText.Version, "\"version\":27", StringComparison.Ordinal)
            .Replace(",\"empowerMarks\":[]", "", StringComparison.Ordinal);
        Assert.DoesNotContain("empowerMarks", v27, StringComparison.Ordinal);
        Assert.Equal(27, Assert.Throws<SnapshotVersionException>(() => Snapshot.Load(v27)).Found);
        Assert.Equal(27, Assert.Throws<SnapshotVersionException>(
            () => CommandLog.Load("{\"version\":27,\"seed\":7,\"commands\":[{\"type\":\"endTurn\",\"unit\":1}]}")).Found);
    }

    public static TheoryData<string, string> BadMarks => new()
    {
        { """[{"verb":"verb.push","target":3,"turnId":5}]""", "whose line leaves none" },
        { """[{"verb":"verb.parry","target":3,"turnId":5}]""", "whose line leaves none" },
        { """[{"verb":null,"target":3,"turnId":5}]""", "verb" },
        { """[{"verb":"verb.pry","target":1,"turnId":5}]""", "on itself" },
        { """[{"verb":"verb.pry","target":null,"turnId":5}]""", "target" },
        { """[{"verb":"verb.pry","target":3,"turnId":-1}]""", "not be negative" },
        { """[{"verb":"verb.pry","target":3,"turnId":6}]""", "after the current turn 5" },
        { """[{"verb":"verb.pry","target":3,"turnId":5},{"verb":"verb.lunge","target":3,"turnId":5}]""", "by verb, then target" },
        { """[{"verb":"verb.pry","target":3,"turnId":5},{"verb":"verb.pry","target":2,"turnId":5}]""", "by verb, then target" },
        { """[{"verb":"verb.pry","target":3,"turnId":5},{"verb":"verb.pry","target":3,"turnId":5}]""", "by verb, then target" },
        { """[{"verb":"verb.lunge","target":3,"turnId":4},{"verb":"verb.pry","target":3,"turnId":5}]""", "of one turn" },
        { "[null]", "entry" },
    };

    [Theory]
    [MemberData(nameof(BadMarks))]
    public void Bad_marks_are_refused(string marks, string message)
    {
        string json = Snapshot.Save(With(Fight(), P1, Two[1]));
        const string Good = """[{"verb":"verb.pry","target":3,"turnId":5}]""";
        Assert.Contains(Good, json);
        var ex = Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace(Good, marks, StringComparison.Ordinal)));
        Assert.Contains(message, ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// Review Focus: a live mark is the turn holder's. Another unit's, and one an opener is given before round 1, are refused;
    /// an old one loads, on any unit, and so does the last holder's between turns.
    /// </summary>
    [Fact]
    public void A_live_mark_belongs_to_the_unit_that_holds_the_turn()
    {
        void Refused(GameState s) =>
            Assert.Contains("not its own", Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(Snapshot.Save(s))).Message);
        void Loads(GameState s) => Assert.Equal(StateDigest.Of(s), StateDigest.Of(Snapshot.Load(Snapshot.Save(s))));

        Refused(With(Fight(), P2, Two));
        Refused(With(Fight(), E3, new EmpowerMark(VerbIds.Pry, P1, 5)));
        Loads(With(Fight(), P2, new EmpowerMark(VerbIds.Pry, E3, 4)));
        Loads(With(Fight() with { Combat = new CombatState([P1, P2, E3], 1, 2, TurnVacated: true) }, P1, Two));
        var held = CombatStartTests.Saved();
        var opener = held.Units.Single(u => u.Opener is not null).Id;
        Refused(With(held, opener, new EmpowerMark(VerbIds.Pry, new UnitId(99), held.TurnId)));
        Assert.NotEqual(opener, held.Combat!.Order[0]);
        Refused(With(held, held.Combat.Order[0], new EmpowerMark(VerbIds.Pry, opener, held.TurnId)));
    }

    /// <summary>A target may have left the state: a mark can outlive the unit that was hit.</summary>
    [Fact]
    public void A_mark_on_a_unit_that_is_gone_loads()
    {
        var s = With(Fight(), P1, new EmpowerMark(VerbIds.Nick, new UnitId(9), 5));
        Assert.Equal(StateDigest.Of(s), StateDigest.Of(Snapshot.Load(Snapshot.Save(s))));
    }

    [Fact]
    public void Marks_live_only_in_a_fight()
    {
        var calm = With(Calm(), P1, new EmpowerMark(VerbIds.Pry, E3, 0));
        Assert.Contains(
            "outside combat", Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(Snapshot.Save(calm))).Message, StringComparison.Ordinal);

        // Combat start drops what a hand-built state holds.
        Assert.All(Turns.StartCombat(Rules, calm).Next.Units, u => Assert.Empty(u.EmpowerMarks));

        // Combat end: the last enemy dies, and the won fight leaves no mark.
        var (_, killed) = Harm.Deal(
            Rules, With(Fight(), P1, Two), E3,
            new DamageRoll([new PartRoll(new DamagePart(DamageType.Slashing, 0, 0, 40), [], 40)], false));
        Assert.Equal(2, killed.FindUnit(P1)!.EmpowerMarks.Length);
        var (_, won) = CombatEnd.EndIfWon(Rules, killed);
        Assert.Null(won.Combat);
        Assert.All(won.Units, u => Assert.Empty(u.EmpowerMarks));
        Assert.Equal(StateDigest.Of(won), StateDigest.Of(Snapshot.Load(Snapshot.Save(won))));
    }
}
