using Dungeon.Core.AbilityModel;
using Xunit;
using static Dungeon.Core.Tests.Fixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-16d-2 Task 1 (save version 18; owner answer 13; lead's calls 15 and 16): each unit's off-turn onHit policy
/// (<see cref="Unit.OffTurnOnHit"/>): its default, save and load checks, digest and the party-only rule. Nothing writes it
/// at runtime yet (Task 2's command), so these tests build the states by hand.
/// </summary>
public class OffTurnOnHitStateTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId E3 = new(3);

    private static Unit Foe(OnHitPolicy policy) =>
        new(E3, new GridPos(4, 1), Faction.Enemy, [], EnemyStats, 12) { OffTurnOnHit = policy };

    // The hero P1 (on `policy`), its ally P2 and the foe E3, out of combat, seed 7.
    private static GameState Calm(OnHitPolicy policy = OnHitPolicy.Never) =>
        GameState.Create(
            GridMap.Parse(".....", ".....", "....."),
            [U(1, 0, 1) with { OffTurnOnHit = policy }, U(2, 1, 1), Foe(OnHitPolicy.Never)],
            7,
            hero: P1);

    [Fact]
    public void The_default_policy_is_never()
    {
        Assert.Equal(OnHitPolicy.Never, U(1, 0, 0).OffTurnOnHit);
        Assert.Equal(OnHitPolicy.Never, new Unit(E3, new GridPos(0, 0), Faction.Enemy, [], EnemyStats, 12).OffTurnOnHit);
        var s = Calm();
        Assert.All(s.Units, u => Assert.Equal(OnHitPolicy.Never, u.OffTurnOnHit));
        Assert.Contains("\"offTurnOnHit\":\"Never\",\"class\":null,\"empowerMarks\":[],\"momentum\":null,\"share\":null}", Snapshot.Save(s));
    }

    [Theory]
    [InlineData(OnHitPolicy.Always)]
    [InlineData(OnHitPolicy.IfKills)]
    public void The_policy_round_trips(OnHitPolicy policy)
    {
        var s = Calm(policy);
        var json = Snapshot.Save(s);
        Assert.Contains($"\"offTurnOnHit\":\"{policy}\",\"class\":null,\"empowerMarks\":[],\"momentum\":null,\"share\":null}}", json);

        var loaded = Snapshot.Load(json);
        Assert.Equal(policy, loaded.FindUnit(P1)!.OffTurnOnHit);
        Assert.Equal(s.Units.Select(u => u.OffTurnOnHit).ToArray(), loaded.Units.Select(u => u.OffTurnOnHit).ToArray());
        Assert.Equal(StateDigest.Of(s), StateDigest.Of(loaded));
        Assert.Equal(json, Snapshot.Save(loaded));

        // The policy reaches the digest.
        Assert.NotEqual(StateDigest.Of(Calm()), StateDigest.Of(s));
    }

    [Fact]
    public void A_save_missing_offTurnOnHit_is_a_format_error()
    {
        var json = Snapshot.Save(Calm());
        Assert.Contains(",\"offTurnOnHit\":\"Never\"", json);
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace(",\"offTurnOnHit\":\"Never\"", string.Empty)));
    }

    [Theory]
    [InlineData("Sometimes")]
    [InlineData("Ask")]
    [InlineData("AskMe")]
    public void Unknown_policy_names_are_format_errors(string name)
    {
        var json = Snapshot.Save(Calm(OnHitPolicy.Always));
        const string Good = "\"offTurnOnHit\":\"Always\"";
        Assert.Contains(Good, json);
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace(Good, $"\"offTurnOnHit\":\"{name}\"", StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData(OnHitPolicy.Always)]
    [InlineData(OnHitPolicy.IfKills)]
    public void A_foe_with_a_policy_other_than_never_is_an_invalid_state(OnHitPolicy policy)
    {
        var map = GridMap.Parse(".....", ".....", ".....");
        var ex = Assert.Throws<ArgumentException>(() => GameState.Create(map, [U(1, 0, 1), Foe(policy)], 7, hero: P1));
        Assert.Contains("unit 3", ex.Message);

        // An unknown policy is refused on any unit.
        Assert.Throws<ArgumentException>(() => GameState.Create(map, [U(1, 0, 1) with { OffTurnOnHit = (OnHitPolicy)99 }], 7, hero: P1));

        // The control: the foe on never, and the hero on the policy, are accepted.
        Assert.Equal(OnHitPolicy.Never, GameState.Create(map, [U(1, 0, 1), Foe(OnHitPolicy.Never)], 7, hero: P1).FindUnit(E3)!.OffTurnOnHit);
        Assert.Equal(policy, Calm(policy).FindUnit(P1)!.OffTurnOnHit);
    }
}
