using System.Collections.Immutable;
using Dungeon.Core.Combat;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Xunit;
using static Dungeon.Core.Tests.Fixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-16c-2 Task 1 (save version 17; W 20.3; lead's calls 2 and 3): each unit's round marks
/// (<see cref="Unit.RoundMarks"/>) and the turn holder's own-turn id lists (<see cref="CombatState.TurnStartAdjacent"/>,
/// <see cref="CombatState.LungeUsed"/>): their shape, save and load checks, digest and clears. Nothing writes them at
/// runtime yet (Tasks 5 and 9), so these tests build the states by hand.
/// </summary>
public class RoundMarkStateTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId P2 = new(2);
    private static readonly UnitId E3 = new(3);
    private static readonly RulesContext Rules = ContestKit.Rules;

    // The hero P1 and its ally P2 (party) and E3 (enemy), out of combat, seed 7.
    private static GameState Calm() =>
        GameState.Create(
            GridMap.Parse(".....", ".....", "....."),
            [U(1, 0, 1), U(2, 1, 1), new Unit(E3, new GridPos(4, 1), Faction.Enemy, [], EnemyStats, 12)],
            7,
            hero: P1);

    // Calm in a fight in round 2, on P1's turn.
    private static GameState Fight() => Calm() with { Combat = new CombatState([P1, P2, E3], 0, 2) };

    private static GameState With(GameState s, UnitId id, Func<Unit, Unit> change)
    {
        var u = s.FindUnit(id)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), change(u)) };
    }

    private static GameState Marked(GameState s, params RoundKeyUse[] marks) => With(s, P2, u => u with { RoundMarks = [.. marks] });

    private static ImmutableArray<UnitId> Ids(params int[] ids) => [.. ids.Select(id => new UnitId(id))];

    // --- Round marks ---

    [Fact]
    public void Round_marks_round_trip_and_reach_the_digest()
    {
        var s = Marked(Fight(), new RoundKeyUse("topple", 2), new RoundKeyUse("verbMoved", 1));
        var json = Snapshot.Save(s);
        Assert.Contains("\"lastUsed\":[],\"roundMarks\":[{\"key\":\"topple\",\"round\":2},{\"key\":\"verbMoved\",\"round\":1}],\"offTurnOnHit\":\"Never\",\"class\":null,\"empowerMarks\":[],\"momentum\":null,\"share\":null}", json);

        var loaded = Snapshot.Load(json);
        Assert.Equal(s.FindUnit(P2)!.RoundMarks.ToArray(), loaded.FindUnit(P2)!.RoundMarks.ToArray());
        Assert.Equal(StateDigest.Of(s), StateDigest.Of(loaded));
        Assert.Equal(json, Snapshot.Save(loaded));

        var changed = Marked(Fight(), new RoundKeyUse("topple", 1), new RoundKeyUse("verbMoved", 1));
        Assert.NotEqual(StateDigest.Of(s), StateDigest.Of(changed));
        Assert.NotEqual(StateDigest.Of(Fight()), StateDigest.Of(Marked(Fight(), new RoundKeyUse("topple", 2))));
    }

    [Fact]
    public void An_empty_round_mark_list_is_written()
    {
        var s = Calm();
        Assert.All(s.Units, u => Assert.False(u.RoundMarks.IsDefault));
        Assert.False((U(1, 0, 0) with { RoundMarks = default }).RoundMarks.IsDefault);
        Assert.Contains("\"lastUsed\":[],\"roundMarks\":[],\"offTurnOnHit\":\"Never\",\"class\":null,\"empowerMarks\":[],\"momentum\":null,\"share\":null}", Snapshot.Save(s));
    }

    // P2 holds [verbMoved 1] in the save (in the round-2 fight, or out of combat when !inFight); the row's list replaces it.
    public static TheoryData<bool, string> BadMarks => new()
    {
        { true, "[{\"key\":\"graze\",\"round\":1}]" },
        { true, "[{\"key\":\"verbMoved\",\"round\":1},{\"key\":\"topple\",\"round\":1}]" },
        { true, "[{\"key\":\"topple\",\"round\":1},{\"key\":\"topple\",\"round\":2}]" },
        { true, "[{\"key\":\"topple\",\"round\":0}]" },
        { true, "[{\"key\":\"topple\",\"round\":3}]" },
        { false, "[{\"key\":\"verbMoved\",\"round\":1}]" },
    };

    [Theory]
    [MemberData(nameof(BadMarks))]
    public void Bad_round_marks_are_refused(bool inFight, string marks)
    {
        var json = Snapshot.Save(Marked(inFight ? Fight() : Calm(), new RoundKeyUse("verbMoved", 1)));
        const string Good = "\"roundMarks\":[{\"key\":\"verbMoved\",\"round\":1}]";
        Assert.Contains(Good, json);
        var ex = Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace(Good, "\"roundMarks\":" + marks, StringComparison.Ordinal)));
        Assert.Contains("unit 2", ex.Message);
    }

    public static TheoryData<string, long, string, long> BadMarksAtCreate => new()
    {
        { "graze", 1, "", 0 },
        { "verbMoved", 1, "topple", 1 },
        { "topple", 1, "topple", 2 },
        { "topple", 0, "", 0 },
    };

    [Theory]
    [MemberData(nameof(BadMarksAtCreate))]
    public void Bad_round_marks_are_refused_at_create(string key, long round, string second, long secondRound)
    {
        RoundKeyUse[] marks = second.Length == 0
            ? [new RoundKeyUse(key, round)]
            : [new RoundKeyUse(key, round), new RoundKeyUse(second, secondRound)];
        var ex = Assert.Throws<ArgumentException>(() => GameState.Create(
            GridMap.Parse("....."), [U(1, 0, 0), U(2, 1, 0) with { RoundMarks = [.. marks] }], 7, hero: null));
        Assert.Contains("unit 2", ex.Message);
    }

    [Fact]
    public void A_save_missing_round_marks_is_a_format_error()
    {
        var json = Snapshot.Save(Calm());
        Assert.Contains(",\"roundMarks\":[]", json);
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace(",\"roundMarks\":[]", "")));
    }

    [Fact]
    public void Combat_start_and_end_clear_round_marks()
    {
        // Combat start: marks held before the fight (a hand-built state) are gone once it starts.
        var marked = Marked(Calm(), new RoundKeyUse("topple", 1));
        marked = With(marked, P1, u => u with { RoundMarks = [new RoundKeyUse("verbMoved", 4)] });
        var (_, started) = Turns.StartCombat(Rules, marked);
        Assert.NotNull(started.Combat);
        Assert.All(started.Units, u => Assert.Empty(u.RoundMarks));
        Assert.All(started.Units, u => Assert.False(u.RoundMarks.IsDefault));

        // Combat end: the last enemy dies, and the won fight leaves no mark.
        var s = Marked(Fight(), new RoundKeyUse("topple", 2), new RoundKeyUse("verbMoved", 1));
        s = With(s, E3, u => u with { RoundMarks = [new RoundKeyUse("topple", 2)] });
        var (_, killed) = Harm.Deal(Rules, s, E3, new DamageRoll([new PartRoll(new DamagePart(DamageType.Slashing, 0, 0, 40), [], 40)], false));
        var (events, next) = CombatEnd.EndIfWon(Rules, killed);
        Assert.Contains(events, e => e is CombatEnded);
        Assert.Null(next.Combat);
        Assert.All(next.Units, u => Assert.Empty(u.RoundMarks));

        // The won state saves and loads.
        Assert.Equal(StateDigest.Of(next), StateDigest.Of(Snapshot.Load(Snapshot.Save(next))));
    }

    [Fact]
    public void Round_one_starts_with_no_round_marks()
    {
        // Owner answer 6: marks set during the opener (under BeforeRound1, round 1) are gone when round 1 starts. P2 and
        // E3 are not in slot 0, whose budget and opener StartTurn rewrites.
        var s = Calm() with { Combat = new CombatState([P1, P2, E3], 0, 1, BeforeRound1: true) };
        s = With(s, P2, u => u with { RoundMarks = [new RoundKeyUse(RoundKeys.Topple, 1), new RoundKeyUse(RoundKeys.VerbMoved, 1)] });
        s = With(s, E3, u => u with { RoundMarks = [new RoundKeyUse(RoundKeys.VerbMoved, 1)] });
        var (_, next) = Turns.BeginRound1(Rules, s);
        Assert.False(next.Combat!.BeforeRound1);
        Assert.Equal(s.FindUnit(P2)! with { RoundMarks = [] }, next.FindUnit(P2));
        Assert.Equal(s.FindUnit(E3)! with { RoundMarks = [] }, next.FindUnit(E3));
        Assert.Empty(next.FindUnit(P2)!.RoundMarks);
        Assert.Empty(next.FindUnit(E3)!.RoundMarks);
    }

    // --- The own-turn id lists ---

    // Fight, with P2 and E3 adjacent at P1's turn start and E3 lunged at.
    private static GameState Listed() =>
        Fight() with { Combat = Fight().Combat! with { TurnStartAdjacent = Ids(2, 3), LungeUsed = Ids(3) } };

    [Fact]
    public void The_own_turn_lists_round_trip_and_reach_the_digest()
    {
        var s = Listed();
        var json = Snapshot.Save(s);
        Assert.Contains("\"turnVacated\":false,\"beforeRound1\":false,\"turnStartAdjacent\":[2,3],\"lungeUsed\":[3],\"lunging\":null}", json);

        var loaded = Snapshot.Load(json);
        Assert.Equal(Ids(2, 3).ToArray(), loaded.Combat!.TurnStartAdjacent.ToArray());
        Assert.Equal(Ids(3).ToArray(), loaded.Combat.LungeUsed.ToArray());
        Assert.Equal(StateDigest.Of(s), StateDigest.Of(loaded));
        Assert.Equal(json, Snapshot.Save(loaded));

        var combat = s.Combat!;
        Assert.NotEqual(StateDigest.Of(s), StateDigest.Of(s with { Combat = combat with { TurnStartAdjacent = Ids(2) } }));
        Assert.NotEqual(StateDigest.Of(s), StateDigest.Of(s with { Combat = combat with { LungeUsed = Ids(2) } }));
        Assert.Contains("\"turnStartAdjacent\":[],\"lungeUsed\":[],\"lunging\":null}", Snapshot.Save(Fight()));
        Assert.False(new CombatState([P1], 0, 1).TurnStartAdjacent.IsDefault);
        Assert.False(new CombatState([P1], 0, 1).LungeUsed.IsDefault);
    }

    // Each row edits Listed's save (or CombatStartTests' held opener, `held`), expecting the message to name `name` and,
    // for the holder rows, to say the unit holds the turn.
    public static TheoryData<bool, string, string, string, bool> BadLists => new()
    {
        { false, "\"turnStartAdjacent\":[2,3]", "\"turnStartAdjacent\":[3,2]", "turnStartAdjacent", false },
        { false, "\"lungeUsed\":[3]", "\"lungeUsed\":[3,3]", "lungeUsed", false },
        { false, "\"turnStartAdjacent\":[2,3]", "\"turnStartAdjacent\":[1,2,3]", "turnStartAdjacent", true },
        { false, "\"lungeUsed\":[3]", "\"lungeUsed\":[1,3]", "lungeUsed", true },
        { true, "\"turnStartAdjacent\":[]", "\"turnStartAdjacent\":[2]", "turnStartAdjacent", false },
        { false, ",\"turnStartAdjacent\":[2,3]", "", "turnStartAdjacent", false },
    };

    [Theory]
    [MemberData(nameof(BadLists))]
    public void Bad_own_turn_lists_are_refused(bool held, string find, string replace, string name, bool holder)
    {
        var s = held ? CombatStartTests.Saved() : Listed();
        var json = Snapshot.Save(s);
        Assert.Equal(json, Snapshot.Save(Snapshot.Load(json)));
        Assert.Contains(find, json);
        var ex = Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace(find, replace, StringComparison.Ordinal)));
        Assert.Contains(name, ex.Message);
        if (holder)
        {
            Assert.Contains("holds the turn", ex.Message);
        }
    }

    [Fact]
    public void A_save_between_turns_loads_with_the_next_unit_in_the_lists()
    {
        // Critic 1: P1's turn has ended and P2's has not started; P2 may sit in the lists P1 left behind.
        var s = Fight() with { Combat = new CombatState([P1, P2, E3], 1, 2, TurnVacated: true, TurnStartAdjacent: Ids(2), LungeUsed: Ids(2)) };
        var json = Snapshot.Save(s);
        var loaded = Snapshot.Load(json);
        Assert.Equal(StateDigest.Of(s), StateDigest.Of(loaded));
        Assert.Equal(json, Snapshot.Save(loaded));
    }

    // --- The Lunging grant (M1-16e-4 Task 1; lead's call 16) ---

    // Listed, with P1 holding a Lunging grant at E3 that has used 1 square.
    private static GameState Granted() =>
        Listed() with { Combat = Listed().Combat! with { Lunging = new LungingGrant(new UnitId(3), 1) } };

    [Fact]
    public void The_grant_round_trips_and_reaches_the_digest()
    {
        var s = Granted();
        var json = Snapshot.Save(s);
        Assert.Contains("\"lungeUsed\":[3],\"lunging\":{\"target\":3,\"used\":1}}", json);

        var loaded = Snapshot.Load(json);
        Assert.Equal(new LungingGrant(E3, 1), loaded.Combat!.Lunging);
        Assert.Equal(StateDigest.Of(s), StateDigest.Of(loaded));
        Assert.Equal(json, Snapshot.Save(loaded));

        var combat = s.Combat!;
        Assert.NotEqual(StateDigest.Of(s), StateDigest.Of(s with { Combat = combat with { Lunging = null } }));
        Assert.NotEqual(StateDigest.Of(s), StateDigest.Of(s with { Combat = combat with { Lunging = new LungingGrant(new UnitId(2), 1) } }));
        Assert.NotEqual(StateDigest.Of(s), StateDigest.Of(s with { Combat = combat with { Lunging = new LungingGrant(new UnitId(3), 2) } }));
        Assert.Null(new CombatState([P1], 0, 1).Lunging);
    }

    // Each row edits Granted's save (or CombatStartTests' held opener, `held`, whose save holds "lunging":null), expecting
    // the message to name lunging and, for the holder row, to say the unit holds the turn.
    public static TheoryData<bool, string, string, bool> BadGrants => new()
    {
        { false, ",\"lunging\":{\"target\":3,\"used\":1}", "", false },
        { false, "\"lunging\":{\"target\":3,\"used\":1}", "\"lunging\":{\"target\":3,\"used\":-1}", false },
        { false, "\"lunging\":{\"target\":3,\"used\":1}", "\"lunging\":{\"target\":3,\"used\":3}", false },
        { false, "\"lunging\":{\"target\":3,\"used\":1}", "\"lunging\":{\"target\":1,\"used\":1}", true },
        { true, "\"lunging\":null", "\"lunging\":{\"target\":3,\"used\":0}", false },
    };

    [Theory]
    [MemberData(nameof(BadGrants))]
    public void Bad_grants_are_refused(bool held, string find, string replace, bool holder)
    {
        var s = held ? CombatStartTests.Saved() : Granted();
        var json = Snapshot.Save(s);
        Assert.Equal(json, Snapshot.Save(Snapshot.Load(json)));
        Assert.Contains(find, json);
        var ex = Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace(find, replace, StringComparison.Ordinal)));
        Assert.Contains("lunging", ex.Message);
        if (holder)
        {
            Assert.Contains("holds the turn", ex.Message);
        }
    }

    [Fact]
    public void A_stale_grant_between_turns_loads()
    {
        // Critic S4: P1's turn has ended and P2's has not started; P2 may be the target of the grant P1 left behind.
        var s = Fight() with { Combat = new CombatState([P1, P2, E3], 1, 2, TurnVacated: true, Lunging: new LungingGrant(P2, 2)) };
        var json = Snapshot.Save(s);
        var loaded = Snapshot.Load(json);
        Assert.Equal(StateDigest.Of(s), StateDigest.Of(loaded));
        Assert.Equal(json, Snapshot.Save(loaded));
    }

    [Fact]
    public void A_save_past_the_order_end_loads()
    {
        // Critic 1: the last turn of the round has ended (Current == Order.Length), so no unit holds the turn.
        var s = Fight() with { Combat = new CombatState([P1, P2, E3], 3, 2, TurnVacated: true, TurnStartAdjacent: Ids(1, 3), LungeUsed: Ids(1)) };
        var json = Snapshot.Save(s);
        var loaded = Snapshot.Load(json);
        Assert.Equal(StateDigest.Of(s), StateDigest.Of(loaded));
        Assert.Equal(json, Snapshot.Save(loaded));
    }
}
