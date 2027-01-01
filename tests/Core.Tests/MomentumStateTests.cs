using Dungeon.Core.Combat;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Xunit;
using static Dungeon.Core.Tests.Fixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-20f Task 1 (save version 29; VG 6.7, 13.1): the Momentum a unit holds (<see cref="Unit.Momentum"/>): the shape, the save
/// and load checks, the digest and the clears. The states are built by hand; what gives a unit one in
/// play is in <see cref="MomentumSetTests"/>.
/// </summary>
public class MomentumStateTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId P2 = new(2);
    private static readonly UnitId E3 = new(3);
    private static readonly RulesContext Rules = ContestKit.Rules;

    // The Vanguards P1 and P2 (party) and E3 (enemy), out of combat.
    private static GameState Calm() =>
        GameState.Create(
            GridMap.Parse(".....", ".....", "....."),
            [ClassFixtures.Vanguard(1, 0, 1), ClassFixtures.Vanguard(2, 1, 1), new Unit(E3, new GridPos(4, 1), Faction.Enemy, [], EnemyStats, 12)],
            7,
            hero: P1);

    // In a fight in `round`, on the turn of the slot `current` of P1, P2, E3, or between turns.
    private static GameState Fight(int current = 0, int round = 2, bool vacated = false) =>
        Calm() with { Combat = new CombatState([P1, P2, E3], current, round, TurnVacated: vacated), TurnId = 5 };

    private static GameState With(GameState s, UnitId id, Momentum? momentum)
    {
        var u = s.FindUnit(id)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), u with { Momentum = momentum }) };
    }

    private static string Refusal(GameState s) =>
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(Snapshot.Save(s))).Message;

    private static void Loads(GameState s) => Assert.Equal(StateDigest.Of(s), StateDigest.Of(Snapshot.Load(Snapshot.Save(s))));

    [Fact]
    public void Momentum_round_trips_and_reaches_the_digest()
    {
        var s = With(Fight(), P1, new Momentum(E3, 2));
        string json = Snapshot.Save(s);
        Assert.Contains("\"empowerMarks\":[],\"momentum\":{\"target\":3,\"turnEndsLeft\":2},\"share\":null}", json);

        var loaded = Snapshot.Load(json);
        Assert.Equal(new Momentum(E3, 2), loaded.FindUnit(P1)!.Momentum);
        Assert.Null(loaded.FindUnit(P2)!.Momentum);
        Assert.Equal(StateDigest.Of(s), StateDigest.Of(loaded));
        Assert.Equal(json, Snapshot.Save(loaded));

        Momentum?[] others = [null, new(E3, 2), new(E3, 1), new(P2, 2)];
        var digests = others.Select(m => StateDigest.Of(With(Fight(), P1, m))).ToArray();
        Assert.Equal(digests.Length, digests.Distinct().Count());
    }

    [Fact]
    public void No_momentum_is_written_as_null_and_a_missing_key_refused()
    {
        string json = Snapshot.Save(Calm());
        Assert.Contains(",\"momentum\":null,\"share\":null}", json);
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace(",\"momentum\":null", "", StringComparison.Ordinal)));

        // A log names no rules version, so the save version alone refuses a save and a log made before Momentum.
        string v28 = json.Replace(SaveText.Version, "\"version\":28", StringComparison.Ordinal)
            .Replace(",\"momentum\":null", "", StringComparison.Ordinal);
        Assert.DoesNotContain("momentum", v28, StringComparison.Ordinal);
        Assert.Equal(28, Assert.Throws<SnapshotVersionException>(() => Snapshot.Load(v28)).Found);
        Assert.Equal(28, Assert.Throws<SnapshotVersionException>(
            () => CommandLog.Load("{\"version\":28,\"seed\":7,\"commands\":[{\"type\":\"endTurn\",\"unit\":1}]}")).Found);
    }

    [Theory]
    [InlineData("""{"target":1,"turnEndsLeft":2}""", "on itself")]
    [InlineData("""{"target":9,"turnEndsLeft":2}""", "is not in the state")]
    [InlineData("""{"target":3,"turnEndsLeft":0}""", "1 or 2")]
    [InlineData("""{"target":3,"turnEndsLeft":3}""", "1 or 2")]
    [InlineData("""{"target":null,"turnEndsLeft":2}""", "momentum target")]
    [InlineData("""{"target":3,"turnEndsLeft":null}""", "momentum turnEndsLeft")]
    [InlineData("""{"target":3}""", "turnEndsLeft")]
    [InlineData("""{"target":3,"turnEndsLeft":2,"free":true}""", "free")]
    public void Bad_momentum_is_refused(string momentum, string message)
    {
        string json = Snapshot.Save(With(Fight(), P1, new Momentum(E3, 2)));
        const string Good = """{"target":3,"turnEndsLeft":2}""";
        Assert.Contains(Good, json);
        Assert.Equal(StateDigest.Of(Snapshot.Load(json)), StateDigest.Of(With(Fight(), P1, new Momentum(E3, 2))));
        var ex = Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace(Good, momentum, StringComparison.Ordinal)));
        Assert.Contains(message, ex.Message, StringComparison.Ordinal);
    }

    /// <summary>Only a party unit with a class pays for a Technique, so no other unit holds Momentum. An ally may be its target.</summary>
    [Fact]
    public void Only_a_party_unit_with_a_class_holds_one()
    {
        Assert.Contains("only a party unit with a class", Refusal(With(Fight(2), E3, new Momentum(P1, 2))));
        var classless = Fight();
        var u = classless.FindUnit(P1)!;
        classless = classless with { Units = classless.Units.Replace(u, u with { Class = null }) };
        Loads(classless);
        Assert.Contains("only a party unit with a class", Refusal(With(classless, P1, new Momentum(E3, 2))));
        Loads(With(Fight(), P1, new Momentum(P2, 2)));
    }

    /// <summary>
    /// Both of a new Momentum's turn ends are left exactly while the turn that set it runs: 2 on another unit's turn, or between
    /// turns, is refused, and 1 loads everywhere from the holder's first turn end on. Between turns that holds for the unit whose
    /// slot comes next too: its turn has not started.
    /// </summary>
    [Fact]
    public void Two_turn_ends_are_left_only_on_the_holders_own_turn()
    {
        Loads(With(Fight(), P1, new Momentum(E3, 2)));
        Loads(With(Fight(), P1, new Momentum(E3, 1)));
        Loads(With(Fight(1), P1, new Momentum(E3, 1)));
        Loads(With(Fight(1, vacated: true), P1, new Momentum(E3, 1)));
        Assert.Contains("2 turn ends left", Refusal(With(Fight(1), P1, new Momentum(E3, 2))));
        Assert.Contains("2 turn ends left", Refusal(With(Fight(1, vacated: true), P1, new Momentum(E3, 2))));
        Assert.Contains("2 turn ends left", Refusal(With(Fight(0, vacated: true), P1, new Momentum(E3, 2))));
    }

    /// <summary>In round 1, one turn end is left only once the holder's turn is over.</summary>
    [Fact]
    public void One_turn_end_is_left_only_after_the_holders_first_turn()
    {
        Loads(With(Fight(1, round: 1), P1, new Momentum(E3, 1)));
        Loads(With(Fight(1, round: 1, vacated: true), P1, new Momentum(E3, 1)));
        Loads(With(Fight(0, round: 1), P1, new Momentum(E3, 2)));
        Assert.Contains("before its first turn end", Refusal(With(Fight(0, round: 1), P1, new Momentum(E3, 1))));
        Assert.Contains("before its first turn end", Refusal(With(Fight(1, round: 1), P2, new Momentum(E3, 1))));
        Assert.Contains("before its first turn end", Refusal(With(Fight(0, round: 1), P2, new Momentum(E3, 1))));
    }

    /// <summary>The opener's strike is part of its round-1 turn, so what it sets keeps both turn ends until that turn is over.</summary>
    [Fact]
    public void An_opener_holds_two_turn_ends_until_its_round_one_turn()
    {
        var waiting = Fight(0, round: 1);
        var p2 = waiting.FindUnit(P2)!;
        waiting = waiting with { Units = waiting.Units.Replace(p2, p2 with { Opener = new OpenerCharge(default, []) }) };
        Loads(waiting);
        Loads(With(waiting, P2, new Momentum(E3, 2)));
        Assert.Contains("before its first turn end", Refusal(With(waiting, P2, new Momentum(E3, 1))));
        Assert.Contains("2 turn ends left", Refusal(With(Fight(0, round: 1), P2, new Momentum(E3, 2))));
    }

    [Fact]
    public void Momentum_lives_only_in_a_fight()
    {
        var calm = With(Calm(), P1, new Momentum(E3, 1));
        Assert.Contains("outside combat", Refusal(calm));

        // Combat start drops what a hand-built state holds.
        Assert.All(Turns.StartCombat(Rules, calm).Next.Units, u => Assert.Null(u.Momentum));

        // Combat end: the last enemy dies, and the won fight leaves none, not even one on an ally.
        var (_, killed) = Harm.Deal(
            Rules, With(Fight(1), P1, new Momentum(P2, 1)), E3,
            new DamageRoll([new PartRoll(new DamagePart(DamageType.Slashing, 0, 0, 40), [], 40)], false));
        Assert.NotNull(killed.FindUnit(P1)!.Momentum);
        var (_, won) = CombatEnd.EndIfWon(Rules, killed);
        Assert.Null(won.Combat);
        Assert.All(won.Units, u => Assert.Null(u.Momentum));
        Loads(won);
    }
}
