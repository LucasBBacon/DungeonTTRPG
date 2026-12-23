using System.Collections.Immutable;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Xunit;
using static Dungeon.Core.Tests.ConditionFixtures;
using static Dungeon.Core.Tests.Fixtures;

namespace Dungeon.Core.Tests;

// The classes share their names with their namespaces, so name them explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// The lockout state, the floor and unit rank (M1-12b Task 4; owner ruling 1; plan calls 14 and 24; CO 5.2, 5.7, 6.6,
/// 7.2, 12.3): <see cref="ConditionState.MarkedHard"/>, <see cref="GameState.Floor"/> and <see cref="Unit.Rank"/> are
/// saved (version 10), checked and digested, and a marked instance is read as hard wherever hard is read.
/// </summary>
public class LockoutStateTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId E3 = new(3);

    private const long Unbeatable = 1000;

    private static readonly ConditionInsert Marked = new(MarkedHard: true);

    // test.lockout.after_unyielding: on its holder's Unyielding, inserts Held (hard, save-ends cap 2) from unit 1 with an
    // unbeatable difficulty, then removes itself.
    private const string AfterUnyielding = "test.lockout.after_unyielding";

    private static readonly RulesContext LockoutRules = RulesContext.Create(
        Load(
            [
                .. EffectRecords,
                $$"""{"id": "t.after_unyielding", "kind": "trait", "triggers": [{"on": "conditionApplied", "scope": "holder", "do": [{"hook": "{{AfterUnyielding}}"}]}]}""",
            ],
            Records),
        hooks: HookRegistry.Core.With(AfterUnyielding, InsertHeldAfterUnyielding));

    // The hero P1 (party) and an enemy E3, the fight held before round 1 in the order [P1, E3], on a three-floor route.
    private static GameState Held(int floor = 1) =>
        GameState.Create(
            GridMap.Parse(".....", ".....", "....."),
            [
                new Unit(P1, new GridPos(0, 1), Faction.Party, [], Fixtures.Stats, FullHp),
                new Unit(E3, new GridPos(4, 1), Faction.Enemy, [], EnemyStats, 12, Rank: UnitRank.Elite),
            ],
            7,
            RunConfig.M1 with { RouteFloorCount = 3 },
            hero: P1) with
        {
            Combat = new CombatState([P1, E3], 0, 1, BeforeRound1: true),
            Floor = floor,
        };

    // As Held, out of combat (a state a save can hold).
    private static GameState Calm(int floor = 1) => Held(floor) with { Combat = null };

    // A fight being played: round 1 starts on construction (P1's turn); End ends the current turn through the engine.
    private sealed class Play
    {
        public Play(GameState held)
        {
            var (events, s) = Turns.BeginRound1(LockoutRules, held);
            S = s;
            Last = events;
        }

        public GameState S { get; private set; }

        public ImmutableArray<GameEvent> Last { get; private set; }

        public Play End()
        {
            var r = Engine.Apply(S, new EndTurnCommand(S.Combat!.CurrentUnit), LockoutRules);
            Assert.True(r.Ok, r.Error.ToString());
            S = r.State;
            Last = r.Events;
            return this;
        }

        public Play Insert(string id, UnitId holder, UnitId? source, ConditionInsert? options = null)
        {
            S = Conditions.Insert(LockoutRules, S, id, holder, new EffectSource(source), options ?? ConditionInsert.None).Next;
            return this;
        }

        public Play Do(Func<GameState, GameState> change)
        {
            S = change(S);
            return this;
        }

        public UnitId Current => S.Combat!.CurrentUnit;

        public long Seq(string id, UnitId holder) => Assert.Single(S.Effects, e => e.EffectId == id && e.Holder == holder).Seq;

        public ConditionState State(string id, UnitId holder) =>
            Assert.Single(S.Effects, e => e.EffectId == id && e.Holder == holder).Condition!;

        public bool Holds(string id, UnitId holder) => S.Effects.Any(e => e.EffectId == id && e.Holder == holder);
    }

    private static GameState Lost(GameState s, UnitId unit, int count)
    {
        var u = s.FindUnit(unit)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), u with { HardTurnsLostThisFight = count }) };
    }

    // --- Round trips and the digest ---

    [Fact]
    public void MarkedHard_floor_and_rank_round_trip_and_reach_the_digest()
    {
        var s = Conditions.Insert(Rules, Calm(floor: 2), Nausea, P1, new EffectSource(E3), Marked).Next;
        var json = Snapshot.Save(s);
        Assert.Contains("\"markedHard\":true", json);
        Assert.Contains("\"rank\":\"Elite\"", json);
        Assert.Contains("\"rank\":\"Standard\"", json);
        Assert.Contains("\"floor\":2", json);

        var loaded = Snapshot.Load(json);
        Assert.Equal(json, Snapshot.Save(loaded));
        Assert.Equal(StateDigest.Of(s), StateDigest.Of(loaded));
        Assert.Equal(2, loaded.Floor);
        Assert.Equal((UnitRank.Standard, UnitRank.Elite), (loaded.FindUnit(P1)!.Rank, loaded.FindUnit(E3)!.Rank));
        Assert.True(Assert.Single(loaded.Effects, e => e.EffectId == Nausea).Condition!.MarkedHard);

        // The defaults: floor 1, rank Standard, unmarked.
        Assert.Equal(1, GameState.Create(GridMap.Parse("."), [], 7).Floor);
        Assert.Equal(UnitRank.Standard, new Unit(P1, new GridPos(0, 0), Faction.Party, [], Fixtures.Stats, FullHp).Rank);
        Assert.False(Conditions.Insert(Rules, Held(), Nausea, P1, new EffectSource(E3), ConditionInsert.None).Next
            .Effects.Single(e => e.EffectId == Nausea).Condition!.MarkedHard);

        // Each reaches the digest.
        var d = StateDigest.Of(s);
        var nausea = Assert.Single(s.Effects, e => e.EffectId == Nausea);
        var e3 = s.FindUnit(E3)!;
        var variants = new[]
        {
            s with { Floor = 3 },
            s with { Units = s.Units.SetItem(s.Units.IndexOf(e3), e3 with { Rank = UnitRank.Boss }) },
            s with { Effects = s.Effects.SetItem(s.Effects.IndexOf(nausea), nausea with { Condition = nausea.Condition! with { MarkedHard = false } }) },
        };
        foreach (var v in variants)
        {
            Assert.NotEqual(d, StateDigest.Of(v));
        }

        // A rank is written by name: an unknown one, or a missing one, is a format error.
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace("\"rank\":\"Elite\"", "\"rank\":\"Champion\"")));
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace(",\"rank\":\"Elite\"", string.Empty)));
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace(",\"markedHard\":true", string.Empty)));
    }

    [Fact]
    public void A_v9_save_is_refused()
    {
        var json = Snapshot.Save(Calm());
        Assert.StartsWith("{" + SaveText.Version + ",", json);
        var v9 = json.Replace("{" + SaveText.Version + ",", "{\"version\":9,");
        Assert.Equal(9, Assert.Throws<SnapshotVersionException>(() => Snapshot.Load(v9)).Found);
    }

    // --- Format errors ---

    [Fact]
    public void A_floor_outside_the_route_is_a_format_error()
    {
        var json = Snapshot.Save(Calm(floor: 3));
        Assert.Equal(3, Snapshot.Load(json).Floor);
        foreach (string floor in new[] { "0", "-1", "4" })
        {
            var ex = Record.Exception(() => Snapshot.Load(json.Replace("\"floor\":3", "\"floor\":" + floor)));
            Assert.True(ex is SnapshotFormatException, $"floor {floor}: {ex?.GetType().Name ?? "loaded"}");
        }

        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace(",\"floor\":3", string.Empty)));

        // On the M1 route (one floor), floor 2 is outside it.
        var m1 = GameState.Create(GridMap.Parse("."), [], 7) with { Floor = 2 };
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(Snapshot.Save(m1)));
        Assert.Equal(1, Snapshot.Load(Snapshot.Save(m1 with { Floor = 1 })).Floor);
    }

    [Fact]
    public void Read_throws_on_MarkedHard_on_a_hard_or_non_harmful_instance()
    {
        // M1-12b Task 5 tightens this: only a lockout part (harmful, not hard, denying the action or the bonus) is marked.
        // A save carries the id, not the tier, so only Read (rules present) can check this, beside the OwnTurn assertion.
        var s = Calm();
        var stun = Assert.Single(Conditions.Insert(Rules, s, Stun, E3, new EffectSource(P1), ConditionInsert.None).Next.Effects);
        var blessed = Assert.Single(Conditions.Insert(Rules, s, Blessed, E3, new EffectSource(P1), ConditionInsert.None).Next.Effects);
        var token = Assert.Single(Conditions.Insert(Rules, s, Token, E3, new EffectSource(P1), ConditionInsert.None).Next.Effects);
        var slow = Assert.Single(Conditions.Insert(Rules, s, Slow, E3, new EffectSource(P1), ConditionInsert.None).Next.Effects);
        var daze = Assert.Single(Conditions.Insert(Rules, s, Daze, E3, new EffectSource(P1), ConditionInsert.None).Next.Effects);
        foreach (var instance in new[] { stun, blessed, token, slow, daze })
        {
            var marked = instance with { Condition = instance.Condition! with { MarkedHard = true } };
            Assert.Throws<InvalidOperationException>(() => Conditions.Read(Rules, marked));

            // The save loads (it cannot check), but the first rules read throws.
            var loaded = Snapshot.Load(Snapshot.Save(s with { Effects = [marked], NextEffectSeq = marked.Seq + 1 }));
            Assert.Throws<InvalidOperationException>(() => Conditions.Read(Rules, Assert.Single(loaded.Effects)));
        }

        // Insert refuses to make one.
        Assert.Throws<ArgumentException>(() => Conditions.Insert(Rules, s, Stun, E3, new EffectSource(P1), Marked));
        Assert.Throws<ArgumentException>(() => Conditions.Insert(Rules, s, Blessed, E3, new EffectSource(P1), Marked));
        Assert.Throws<ArgumentException>(() => Conditions.Insert(Rules, s, Slow, E3, new EffectSource(P1), Marked));
        Assert.Throws<ArgumentException>(() => Conditions.Insert(Rules, s, Daze, E3, new EffectSource(P1), Marked));

        // The two lockout parts: readable.
        foreach (string id in new[] { Nausea, Distract })
        {
            var ok = Assert.Single(Conditions.Insert(Rules, s, id, E3, new EffectSource(P1), Marked).Next.Effects);
            Assert.True(Conditions.Read(Rules, ok).State.MarkedHard);
        }
    }

    // --- MarkedHard behaves as hard ---

    [Fact]
    public void A_marked_instance_costs_a_turn_start_and_counts_toward_the_cap()
    {
        // Unmarked, the turn-part major costs nothing.
        var plain = new Play(Held()).Insert(Nausea, E3, P1).End();
        Assert.Equal([new TurnEnded(P1), new TurnStarted(E3, 1)], plain.Last.ToArray());

        // Marked, it costs E3's turn start.
        var play = new Play(Held()).Insert(Nausea, E3, P1, Marked).End();
        Assert.Equal([new TurnEnded(P1), new TurnStarted(E3, 1), new TurnStartLost(E3, 1)], play.Last.ToArray());
        Assert.Equal(1, play.S.FindUnit(E3)!.HardTurnsLostThisFight);

        // A second marked instance costs the next turn start, the second this fight: Unyielding.
        play.End();
        Assert.Equal(P1, play.Current);
        Assert.False(play.Holds(Nausea, E3));
        play.Insert(Nausea, E3, P1, Marked);
        long unyielding = play.S.NextEffectSeq;
        play.End();
        Assert.Equal(
            [
                new TurnEnded(P1),
                new TurnStarted(E3, 2),
                new TurnStartLost(E3, 2),
                new ConditionApplied(unyielding, Conditions.UnyieldingId, E3, new EffectSource(E3), 1, true),
            ],
            play.Last.ToArray());
    }

    [Fact]
    public void Steeled_follows_a_marked_instance_end()
    {
        // Unmarked: the end grants nothing.
        var plain = new Play(Held()).Insert(Nausea, E3, P1).End();
        long plainSeq = plain.Seq(Nausea, E3);
        plain.End();
        Assert.Equal(
            [new TurnEnded(E3), new ConditionEnded(plainSeq, Nausea, E3, ConditionEndReason.Expired), new TurnStarted(P1, 2)],
            plain.Last.ToArray());

        // Marked: Steeled follows.
        var play = new Play(Held()).Insert(Nausea, E3, P1, Marked).End();
        long nausea = play.Seq(Nausea, E3);
        long steeled = play.S.NextEffectSeq;
        play.End();
        Assert.Equal(
            [
                new TurnEnded(E3),
                new ConditionEnded(nausea, Nausea, E3, ConditionEndReason.Expired),
                new ConditionApplied(steeled, Conditions.SteeledId, E3, new EffectSource(E3), 1, true),
                new TurnStarted(P1, 2),
            ],
            play.Last.ToArray());
    }

    [Fact]
    public void A_marked_instance_inserted_in_the_own_turn_window_is_OwnTurn()
    {
        // In E3's own Act phase: marked is own-turn, unmarked is not.
        var play = new Play(Held()).End();
        Assert.Equal(E3, play.Current);
        play.Insert(Nausea, E3, P1, Marked).Insert(Distract, E3, P1);
        Assert.True(play.State(Nausea, E3).OwnTurn);
        Assert.False(play.State(Distract, E3).OwnTurn);
        long nausea = play.Seq(Nausea, E3);
        long steeled = play.S.NextEffectSeq;

        // It ends that turn (turns:1 would run to the next), Steeled follows, and it costs no turn start.
        play.End();
        Assert.Equal(
            [
                new TurnEnded(E3),
                new ConditionEnded(nausea, Nausea, E3, ConditionEndReason.Expired),
                new ConditionApplied(steeled, Conditions.SteeledId, E3, new EffectSource(E3), 1, true),
                new TurnStarted(P1, 2),
            ],
            play.Last.ToArray());
        Assert.True(play.Holds(Distract, E3));
        play.End();
        Assert.Equal(0, play.S.FindUnit(E3)!.HardTurnsLostThisFight);
    }

    [Fact]
    public void A_CO_6_3_replacement_keeps_the_mark()
    {
        // A marked Nausea on E3 (P1's Act), then an unmarked Nausea that ends later (turns:2) through the pipeline.
        var play = new Play(Held()).Insert(Nausea, E3, P1, Marked);
        long old = play.Seq(Nausea, E3);
        var app = new ConditionApplication(
            Nausea, E3, new EffectSource(P1), ConditionEntry.SkillAction, Duration: [new DurationTerm.Turns(2)]);
        Assert.False(app.MarkedHard);
        Assert.Equal(ConditionOutcomeKind.Replaced, Conditions.Would(LockoutRules, play.S, app).Kind);
        var (events, next) = Conditions.Apply(LockoutRules, play.S, app);
        play.Do(_ => next);

        var replaced = Assert.Single(play.S.Effects, e => e.EffectId == Nausea);
        Assert.NotEqual(old, replaced.Seq);
        Assert.Contains(new ConditionApplied(replaced.Seq, Nausea, E3, new EffectSource(P1), 1, false), events);
        Assert.True(replaced.Condition!.MarkedHard);
        Assert.Equal([new DurationTerm.Turns(2)], replaced.Condition.Terms.ToArray());

        // Still read as hard: it costs E3's turn start.
        play.End();
        Assert.Contains(new TurnStartLost(E3, 1), play.Last);
    }

    // --- The deferred owner-ruling-2 test ---

    [Fact]
    public void A_hard_instance_inserted_after_Unyielding_is_not_ended_early()
    {
        // E3 has lost one turn start; a hostile Stun costs its turn 1 start, the second: Unyielding. Its conditionApplied
        // trigger then inserts Held (hard, save-ends cap 2) inside the same turn-start step, after Unyielding.
        var play = new Play(Held())
            .Do(s => Lost(s, E3, 1))
            .Insert(Stun, E3, P1)
            .Do(s => Effects.Apply(s, "t.after_unyielding", E3, new EffectSource(E3)));
        long stun = play.Seq(Stun, E3);
        play.End();
        long unyielding = play.Seq(Conditions.UnyieldingId, E3);
        long held = play.Seq(ConditionFixtures.Held, E3);
        Assert.True(stun < unyielding && unyielding < held);
        Assert.False(play.State(ConditionFixtures.Held, E3).OwnTurn);

        // E3's turn end: the Stun held before Unyielding ends; Held, inserted after it, runs on (its save fails, its cap
        // is 2).
        play.End();
        Assert.Contains(new ConditionEnded(stun, Stun, E3, ConditionEndReason.Expired), play.Last);
        Assert.DoesNotContain(play.Last, e => e is ConditionEnded c && c.Seq == held);
        Assert.True(play.Holds(ConditionFixtures.Held, E3));
        Assert.True(play.Holds(Conditions.UnyieldingId, E3));
    }

    [Fact]
    public void A_marked_instance_held_before_Unyielding_ends_that_turn_and_Steeled_follows()
    {
        // E3 has lost one turn start; a marked Nausea (turns:2, so it would run on) costs the second: Unyielding.
        var play = new Play(Held())
            .Do(s => Lost(s, E3, 1))
            .Insert(Nausea, E3, P1, new ConditionInsert(Duration: [new DurationTerm.Turns(2)], MarkedHard: true));
        long nausea = play.Seq(Nausea, E3);
        play.End();
        long unyielding = play.Seq(Conditions.UnyieldingId, E3);
        Assert.True(nausea < unyielding);
        Assert.Contains(new TurnStartLost(E3, 2), play.Last);

        // E3's turn end: counted once of two, it ends anyway (owner ruling 2), and Steeled follows; then composure, since
        // a turn-part major ended on an Unyielding unit (M1-12b plan call 15).
        long steeled = play.S.NextEffectSeq;
        play.End();
        Assert.Equal(
            [
                new TurnEnded(E3),
                new ConditionEnded(nausea, Nausea, E3, ConditionEndReason.Expired),
                new ConditionApplied(steeled, Conditions.SteeledId, E3, new EffectSource(E3), 1, true),
                new ConditionApplied(steeled + 1, Conditions.ComposedId, E3, new EffectSource(E3), 1, true),
                new TurnStarted(P1, 2),
            ],
            play.Last.ToArray());
    }

    // The hook: only on the holder's Unyielding.
    private static GameState InsertHeldAfterUnyielding(HookContext ctx)
    {
        if (ctx.Event is not ConditionApplied { ConditionId: Conditions.UnyieldingId })
        {
            return ctx.State;
        }

        var s = Effects.Remove(ctx.State, ctx.Instance.Seq);
        var (events, next) = Conditions.Insert(
            ctx.Rules, s, ConditionFixtures.Held, ctx.Instance.Holder, new EffectSource(P1), new ConditionInsert(RecordedDifficulty: Unbeatable));
        foreach (var e in events)
        {
            ctx.Emit(e);
        }

        return next;
    }
}
