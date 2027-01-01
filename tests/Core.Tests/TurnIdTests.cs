using System.Collections.Immutable;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.ConditionFixtures;
using static Dungeon.Core.Tests.Fixtures;

namespace Dungeon.Core.Tests;

using Conditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// <see cref="GameState.TurnId"/> (M1-16b-2 Task 2; lead's call 5; WA-51): it rises by 1 at each turn start (a lost
/// turn included) and once at combat declaration, draws nothing, and is saved (version 16) and digested.
/// </summary>
public class TurnIdTests
{
    private static readonly RulesContext Rules = RulesContext.Create(
        ContestKit.LoadEffects(),
        pools: PoolTests.FixturePools);

    private static readonly RulesContext ConditionRules = RulesContext.Create(Load(EffectRecords, Records));

    private static readonly DamageRoll Lethal =
        new([new PartRoll(new DamagePart(DamageType.Slashing, 0, 0, 1000), [], 1000)], false);

    // Two party units and an enemy (unit 3) on an open 9x3 map, seed 7, out of combat.
    private static GameState Open() =>
        GameState.Create(
            GridMap.Parse(".........", ".........", "........."),
            [U(1, 0, 1), U(2, 4, 1), new Unit(new UnitId(3), new GridPos(8, 1), Faction.Enemy, [], EnemyStats, 12)],
            7);

    [Fact]
    public void Each_turn_start_raises_the_turn_id_by_one()
    {
        var s = Turns.StartCombat(Rules, Open()).Next;
        long before = s.TurnId;

        var (_, next) = Turns.Advance(Rules, s);
        Assert.Equal(before + 1, next.TurnId);

        var viaEngine = Engine.Apply(s, new EndTurnCommand(s.Combat!.CurrentUnit), Rules);
        Assert.True(viaEngine.Ok);
        Assert.Equal(before + 1, viaEngine.State.TurnId);

        // EndTurn alone vacates the turn without starting the next, so it raises nothing.
        Assert.Equal(before, Turns.EndTurn(Rules, s).Next.TurnId);
    }

    [Fact]
    public void A_lost_turn_still_raises_it_by_one()
    {
        var P1 = new UnitId(1);
        var E3 = new UnitId(3);
        var held = GameState.Create(
            GridMap.Parse(".....", ".....", "....."),
            [
                new Unit(P1, new GridPos(0, 1), Faction.Party, [], Fixtures.Stats, FullHp),
                new Unit(E3, new GridPos(4, 1), Faction.Enemy, [], EnemyStats, 12),
            ],
            7,
            hero: P1) with
        {
            Combat = new CombatState([P1, E3], 0, 1, BeforeRound1: true),
        };
        held = Conditions.Insert(ConditionRules, held, Stun, E3, new EffectSource(P1), ConditionInsert.None).Next;
        var (_, s) = Turns.BeginRound1(ConditionRules, held);
        long before = s.TurnId;

        var r = Engine.Apply(s, new EndTurnCommand(P1), ConditionRules);

        Assert.True(r.Ok);
        Assert.Contains(new TurnStartLost(E3, 1), r.Events);
        Assert.Equal(before + 1, r.State.TurnId);
    }

    [Fact]
    public void Starting_combat_raises_it_at_declaration_and_at_the_first_turn()
    {
        var s = Open() with { TurnId = 5 };

        Assert.Equal(s.TurnId + 2, Turns.StartCombat(Rules, s).Next.TurnId);
    }

    [Fact]
    public void The_opener_view_and_the_fight_see_one_id()
    {
        var s = Open() with { TurnId = 5 };

        var view = Turns.CombatStartView(Rules, s);

        Assert.Equal(s.TurnId + 1, view.TurnId);
        Assert.Equal(view.TurnId, Turns.BeginCombat(Rules, s).Next.TurnId);
    }

    [Fact]
    public void It_rises_across_two_fights()
    {
        var first = Turns.StartCombat(Rules, Open()).Next;
        first = Turns.Advance(Rules, first).Next;
        first = Turns.Advance(Rules, first).Next;

        var second = Turns.StartCombat(Rules, first with { Combat = null }).Next;

        Assert.True(second.TurnId > first.TurnId);
    }

    [Fact]
    public void Ticks_and_combat_end_leave_it()
    {
        var calm = Open() with { TurnId = 9 };
        var ticked = Engine.Apply(calm, new MoveCommand(new UnitId(1), Direction.E), Rules);
        Assert.True(ticked.Ok);
        Assert.Equal(9, ticked.State.TurnId);

        var fight = Turns.StartCombat(Rules, calm).Next;
        var (_, killed) = Harm.Deal(Rules, fight, new UnitId(3), Lethal);
        var (_, ended) = CombatEnd.EndIfWon(Rules, killed);
        Assert.Null(ended.Combat);
        Assert.Equal(fight.TurnId, ended.TurnId);
    }

    [Fact]
    public void TurnId_round_trips_and_reaches_the_digest()
    {
        var s = Open();
        var changed = s with { TurnId = 7 };

        Assert.NotEqual(StateDigest.Of(s), StateDigest.Of(changed));

        var json = Snapshot.Save(changed);
        Assert.EndsWith(",\"turnId\":7,\"supply\":0,\"rested\":null,\"experience\":0,\"banked\":[],\"antechamberCatchUpApplied\":false}", json);
        var loaded = Snapshot.Load(json);
        Assert.Equal(7, loaded.TurnId);
        Assert.Equal(StateDigest.Of(changed), StateDigest.Of(loaded));
        Assert.Equal(json, Snapshot.Save(loaded));
    }

    [Fact]
    public void A_negative_turn_id_is_refused()
    {
        var json = Snapshot.Save(Open());
        Assert.Contains("\"turnId\":0", json);

        var bad = json.Replace("\"turnId\":0", "\"turnId\":-1");

        Assert.NotEqual(json, bad);
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(bad));
    }

    [Fact]
    public void A_save_without_turnId_is_refused()
    {
        var json = Snapshot.Save(Open());
        Assert.Contains(",\"turnId\":0", json);

        var bad = json.Replace(",\"turnId\":0", string.Empty);

        Assert.NotEqual(json, bad);
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(bad));
    }

    [Fact]
    public void A_version_15_save_is_refused()
    {
        var json = Snapshot.Save(Open());
        Assert.StartsWith("{" + SaveText.Version + ",", json);

        var v15 = json.Replace("{" + SaveText.Version + ",", "{\"version\":15,");

        Assert.Equal(15, Assert.Throws<SnapshotVersionException>(() => Snapshot.Load(v15)).Found);
    }

    [Fact]
    public void A_version_16_save_is_refused()
    {
        var json = Snapshot.Save(Open());
        Assert.StartsWith("{" + SaveText.Version + ",", json);

        var v16 = json.Replace("{" + SaveText.Version + ",", "{\"version\":16,");

        Assert.Equal(16, Assert.Throws<SnapshotVersionException>(() => Snapshot.Load(v16)).Found);
    }

    [Fact]
    public void A_version_17_save_is_refused()
    {
        var json = Snapshot.Save(Open());
        Assert.StartsWith("{" + SaveText.Version + ",", json);

        var v17 = json.Replace("{" + SaveText.Version + ",", "{\"version\":17,");

        Assert.Equal(17, Assert.Throws<SnapshotVersionException>(() => Snapshot.Load(v17)).Found);
    }

    [Fact]
    public void A_version_18_save_is_refused()
    {
        var json = Snapshot.Save(Open());
        Assert.StartsWith("{" + SaveText.Version + ",", json);

        var v18 = json.Replace("{" + SaveText.Version + ",", "{\"version\":18,");

        Assert.Equal(18, Assert.Throws<SnapshotVersionException>(() => Snapshot.Load(v18)).Found);
    }

    [Fact]
    public void A_version_19_save_is_refused()
    {
        var json = Snapshot.Save(Open());
        Assert.StartsWith("{" + SaveText.Version + ",", json);

        var v19 = json.Replace("{" + SaveText.Version + ",", "{\"version\":19,");

        Assert.Equal(19, Assert.Throws<SnapshotVersionException>(() => Snapshot.Load(v19)).Found);
    }
}
