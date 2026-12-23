using System.Collections.Immutable;
using Dungeon.Core.Combat;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Xunit;
using static Dungeon.Core.Tests.Fixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// The unit state of M1-14a Task 1 (plan call 1; save version 12): <see cref="Unit.Size"/>, the Frighten repeat set
/// <see cref="Unit.FrightenedBy"/> and the Rally record <see cref="Unit.Rallied"/> are saved, checked and digested, and
/// both sets clear at combat start and combat end.
/// </summary>
public class UnitStateTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId E2 = new(2);
    private static readonly UnitId E3 = new(3);
    private static readonly UnitId E4 = new(4);
    private static readonly RulesContext Rules = ContestKit.Rules;

    // The hero P1 (party), E2 and E3 (enemies), out of combat, seed 7.
    private static GameState Calm() =>
        GameState.Create(
            GridMap.Parse(".....", ".....", "....."),
            [
                new Unit(P1, new GridPos(0, 1), Faction.Party, [], Fixtures.Stats, FullHp),
                new Unit(E2, new GridPos(3, 1), Faction.Enemy, [], EnemyStats, 12, Size: UnitSize.Large),
                new Unit(E3, new GridPos(4, 1), Faction.Enemy, [], EnemyStats, 12),
            ],
            7,
            hero: P1);

    private static GameState Fight() => Calm() with { Combat = new CombatState([P1, E2, E3], 0, 2) };

    private static GameState With(GameState s, UnitId id, Func<Unit, Unit> change)
    {
        var u = s.FindUnit(id)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), change(u)) };
    }

    private static ImmutableArray<UnitId> Ids(params int[] ids) => [.. ids.Select(i => new UnitId(i))];

    [Fact]
    public void A_unit_is_Medium_by_default_and_its_size_round_trips_and_reaches_the_digest()
    {
        Assert.Equal(UnitSize.Medium, new Unit(P1, new GridPos(0, 0), Faction.Party, [], Fixtures.Stats, FullHp).Size);

        var s = Calm();
        var json = Snapshot.Save(s);
        Assert.Contains("\"size\":\"Large\"", json);
        Assert.Contains("\"size\":\"Medium\"", json);

        var loaded = Snapshot.Load(json);
        Assert.Equal(json, Snapshot.Save(loaded));
        Assert.Equal(StateDigest.Of(s), StateDigest.Of(loaded));
        Assert.Equal((UnitSize.Medium, UnitSize.Large), (loaded.FindUnit(P1)!.Size, loaded.FindUnit(E2)!.Size));
        Assert.NotEqual(StateDigest.Of(s), StateDigest.Of(With(s, E2, u => u with { Size = UnitSize.Huge })));

        // A size is written by name: an unknown or a missing one is a format error; an undefined value cannot be created.
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace("\"size\":\"Large\"", "\"size\":\"Colossal\"")));
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace(",\"size\":\"Large\"", string.Empty)));
        Assert.Throws<ArgumentException>(() => GameState.Create(s.Map, With(s, E3, u => u with { Size = (UnitSize)99 }).Units, 7));
    }

    [Fact]
    public void FrightenedBy_and_Rallied_round_trip_and_reach_the_digest()
    {
        var s = With(Fight(), E3, u => u with { FrightenedBy = Ids(1, 2), Rallied = Ids(2) });
        var json = Snapshot.Save(s);
        Assert.Contains("\"frightenedBy\":[1,2]", json);
        Assert.Contains("\"rallied\":[2]", json);
        Assert.Contains("\"frightenedBy\":[]", json);

        var loaded = Snapshot.Load(json);
        Assert.Equal(json, Snapshot.Save(loaded));
        Assert.Equal(StateDigest.Of(s), StateDigest.Of(loaded));
        Assert.True(Ids(1, 2).SequenceEqual(loaded.FindUnit(E3)!.FrightenedBy));
        Assert.True(Ids(2).SequenceEqual(loaded.FindUnit(E3)!.Rallied));

        // The defaults are empty, never an uninitialised array.
        var plain = new Unit(P1, new GridPos(0, 0), Faction.Party, [], Fixtures.Stats, FullHp);
        Assert.False(plain.FrightenedBy.IsDefault);
        Assert.False(plain.Rallied.IsDefault);
        Assert.Empty(plain.FrightenedBy);
        Assert.Empty(plain.Rallied);

        var d = StateDigest.Of(s);
        Assert.NotEqual(d, StateDigest.Of(With(s, E3, u => u with { FrightenedBy = Ids(1) })));
        Assert.NotEqual(d, StateDigest.Of(With(s, E3, u => u with { Rallied = [] })));

        // Both are required in a save.
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace(",\"frightenedBy\":[1,2]", string.Empty)));
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace(",\"rallied\":[2]", string.Empty)));
    }

    [Fact]
    public void An_unsorted_or_duplicated_set_is_refused_on_load()
    {
        var json = Snapshot.Save(With(Fight(), E3, u => u with { FrightenedBy = Ids(1, 2), Rallied = Ids(1, 2) }));
        Assert.Equal(json, Snapshot.Save(Snapshot.Load(json)));

        foreach (string bad in new[] { "[2,1]", "[1,1]", "[1,2,2]" })
        {
            Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace("\"frightenedBy\":[1,2]", "\"frightenedBy\":" + bad)));
            Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace("\"rallied\":[1,2]", "\"rallied\":" + bad)));
        }

        // The same rule holds for a state built in code.
        Assert.Throws<ArgumentException>(() => GameState.Create(Calm().Map, With(Calm(), E3, u => u with { FrightenedBy = Ids(2, 1) }).Units, 7));
        Assert.Throws<ArgumentException>(() => GameState.Create(Calm().Map, With(Calm(), E3, u => u with { Rallied = Ids(1, 1) }).Units, 7));
    }

    [Fact]
    public void A_non_empty_set_outside_combat_is_refused()
    {
        foreach (var change in new Func<Unit, Unit>[] { u => u with { FrightenedBy = Ids(1) }, u => u with { Rallied = Ids(1) } })
        {
            var calm = With(Calm(), E3, change);
            Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(Snapshot.Save(calm)));

            // The same sets are fine in a fight.
            var fight = With(Fight(), E3, change);
            Assert.Equal(StateDigest.Of(fight), StateDigest.Of(Snapshot.Load(Snapshot.Save(fight))));
        }
    }

    [Fact]
    public void Both_sets_clear_at_combat_start_and_combat_end()
    {
        // Combat start.
        var marked = With(Calm(), E3, u => u with { FrightenedBy = Ids(1), Rallied = Ids(2) });
        marked = With(marked, P1, u => u with { Rallied = Ids(3) });
        var (_, started) = Turns.StartCombat(Rules, marked);
        Assert.All(started.Units, u => Assert.Empty(u.FrightenedBy));
        Assert.All(started.Units, u => Assert.Empty(u.Rallied));
        Assert.All(started.Units, u => Assert.False(u.FrightenedBy.IsDefault || u.Rallied.IsDefault));

        // Combat end: the last enemy dies, and the won fight leaves both sets empty.
        var s = With(Fight(), P1, u => u with { Rallied = Ids(1), FrightenedBy = Ids(2) });
        s = With(s, E2, u => u with { FrightenedBy = Ids(1) });
        s = s with { Units = s.Units.Remove(s.FindUnit(E3)!), Combat = new CombatState([P1, E2], 0, 2) };
        var (_, killed) = Harm.Deal(Rules, s, E2, new DamageRoll([new PartRoll(new DamagePart(DamageType.Slashing, 0, 0, 40), [], 40)], false));
        var (events, next) = CombatEnd.EndIfWon(Rules, killed);
        Assert.Contains(events, e => e is CombatEnded);
        Assert.Null(next.Combat);
        Assert.All(next.Units, u => Assert.Empty(u.FrightenedBy));
        Assert.All(next.Units, u => Assert.Empty(u.Rallied));

        // The won state saves and loads.
        Assert.Equal(StateDigest.Of(next), StateDigest.Of(Snapshot.Load(Snapshot.Save(next))));
    }

    [Fact]
    public void SortedInsert_keeps_ids_sorted_without_duplicates()
    {
        var set = GameState.SortedInsert(default, E3);
        set = GameState.SortedInsert(set, P1);
        set = GameState.SortedInsert(set, E4);
        set = GameState.SortedInsert(set, E2);
        set = GameState.SortedInsert(set, E3);
        Assert.True(Ids(1, 2, 3, 4).SequenceEqual(set));
    }

    [Fact]
    public void A_v11_save_is_refused()
    {
        var json = Snapshot.Save(Calm());
        Assert.StartsWith("{" + SaveText.Version + ",", json);
        var v11 = json.Replace("{" + SaveText.Version + ",", "{\"version\":11,");
        Assert.Equal(11, Assert.Throws<SnapshotVersionException>(() => Snapshot.Load(v11)).Found);
    }
}
