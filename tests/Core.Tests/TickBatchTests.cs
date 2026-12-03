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

// The classes share their names with their namespaces, so name them explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;
using Damage = Dungeon.Core.Damage.Damage;
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// The tick batch (M1-13a Task 6; plan call 10; CO 6.8; Review Focus 2): at turn start a unit's harmful ticks resolve
/// as one multi-part damage event in seq order, each part through the ladder (an untyped part at Normal), capped at
/// max(a quarter of maximum HP, the largest post-ladder part) by reducing the later parts first; one
/// <see cref="DamageDealt"/> per batch, the out-of-combat floor after the cap, suppressed ticks left out, no rider and
/// no hit trigger.
/// </summary>
public class TickBatchTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId E3 = new(3);

    /// <summary>A fire tick, valued (cap 8).</summary>
    private const string Sear = "test.batch.sear";

    /// <summary>An acid tick, valued (cap 8).</summary>
    private const string Rot = "test.batch.rot";

    /// <summary>An untyped tick, valued (cap 8).</summary>
    private const string Bleed = "test.batch.bleed";

    private const string ResistFire = "test.batch.resist-fire";
    private const string ImmuneAll = "test.batch.immune";
    private const string WeakFire = "test.batch.weak-fire";

    private static readonly string[] Extra =
    [
        $$"""{"id": "{{Sear}}", "polarity": "harmful", "tier": "minor", "intensity": {"kind": "valued", "valueCap": 8}, "tick": {"damageType": "fire"}, "duration": [{"turns": 3}]}""",
        $$"""{"id": "{{Rot}}", "polarity": "harmful", "tier": "minor", "intensity": {"kind": "valued", "valueCap": 8}, "tick": {"damageType": "acid"}, "duration": [{"turns": 3}]}""",
        $$"""{"id": "{{Bleed}}", "polarity": "harmful", "tier": "minor", "intensity": {"kind": "valued", "valueCap": 8}, "tick": {"untyped": true}, "duration": [{"turns": 3}]}""",
    ];

    private static string Flag(string name) => $$"""{"target": "unit", "flag": "{{name}}"}""";

    private static string ImmuneToAll() =>
        $$"""{"id": "{{ImmuneAll}}", "kind": "trait", "modifiers": [{{string.Join(", ", DamageIds.LadderFlags.Where(f => f.StartsWith(DamageIds.ImmunePrefix, StringComparison.Ordinal)).Select(Flag))}}]}""";

    // Hit and hurt watchers: a trigger on abilityResolved (any unit's use, the only "hit" event M1 has) and one on every
    // DamageDealt.
    private static readonly string[] Watchers =
    [
        """{"id": "t.watch.hit", "kind": "trait", "triggers": [{"on": "abilityResolved", "scope": "any", "do": [{"hook": "test.hit"}]}]}""",
        """{"id": "t.watch.hurt", "kind": "trait", "triggers": [{"on": "test.damageDealt", "scope": "any", "do": [{"hook": "test.hurt"}]}]}""",
    ];

    private static readonly RulesContext R = RulesContext.Create(
        Load(
            [
                .. EffectRecords,
                .. Watchers,
                ImmuneToAll(),
                $$"""{"id": "{{ResistFire}}", "kind": "trait", "modifiers": [{{Flag(DamageIds.Resistant(DamageType.Fire))}}]}""",
                $$"""{"id": "{{WeakFire}}", "kind": "trait", "modifiers": [{{Flag(DamageIds.Weak(DamageType.Fire))}}]}""",
            ],
            [.. Records, .. Extra]),
        events: [.. RuleEvents.Core, RuleEvent.Of<DamageDealt>("test.damageDealt", e => e.Target)],
        hooks: HookRegistry.Core.With("test.hit", ctx => ctx.State).With("test.hurt", ctx => ctx.State));

    // P1 (party, the hero) at (0,1); E3 (an enemy of the given maximum and current HP) at (4,1). In combat, at E3's
    // turn-start step, unless calm: then no fight is on.
    private static GameState Start(int maxHp, int? hp = null, bool calm = false)
    {
        var s = GameState.Create(
            GridMap.Parse(".......", ".......", "......."),
            [
                new Unit(P1, new GridPos(0, 1), Faction.Party, [], Fixtures.Stats, FullHp),
                new Unit(E3, new GridPos(4, 1), Faction.Enemy, [], EnemyStats with { TableHp = maxHp }, hp ?? maxHp),
            ],
            7,
            hero: P1);
        return calm ? s : s with { Combat = new CombatState([P1, E3], 1, 1), Step = ClockStep.TurnStart, Phase = 4 };
    }

    private static GameState Insert(GameState s, string id, int value) =>
        Conditions.Insert(R, s, id, E3, new EffectSource(P1), new ConditionInsert(Value: value)).Next;

    private static GameState Give(GameState s, UnitId unit, string effect) => Effects.Apply(s, effect, unit, new EffectSource(unit));

    private static (ImmutableArray<GameEvent> Events, GameState Next) TurnStart(GameState s)
    {
        int firings = 0;
        return Clock.TurnStart(R, s, E3, ref firings);
    }

    private static long Cap(GameState s) => IntMath.FloorDiv(HitPoints.Max(R, s, E3), 4);

    // The batch as resolved against E3 with the clock's roll and cap.
    private static DamageOutcome Resolved(GameState s) => Damage.Resolve(R, s, E3, Clock.TickRoll(R, s, E3)!, tick: true, tickCap: Cap(s));

    [Fact]
    public void Ticks_resolve_in_seq_order_as_one_damage_event()
    {
        // Max 40 (cap 10): Rot 3, then Sear 2, then Bleed 1, inserted in that order.
        var s = Insert(Insert(Insert(Start(40), Rot, 3), Sear, 2), Bleed, 1);

        var roll = Clock.TickRoll(R, s, E3)!;
        Assert.Equal(
            [(DamageType.Acid, false, 3L), (DamageType.Fire, false, 2L), (default(DamageType), true, 1L)],
            roll.Parts.Select(p => (p.Part.Type, p.Part.Untyped, p.Raw)).ToArray());
        Assert.False(roll.Crit);

        var (events, next) = TurnStart(s);
        var dealt = Assert.Single(events.OfType<DamageDealt>());
        Assert.Equal((E3, 6L, 34), (dealt.Target, dealt.Total, dealt.HpAfter));
        Assert.Equal(34, next.FindUnit(E3)!.Hp);
    }

    [Fact]
    public void The_cap_reduces_later_ticks_first()
    {
        // Max 20: cap 5. Ticks 4 (fire) then 4 (acid): the later part gives way.
        var s = Insert(Insert(Start(20), Sear, 4), Rot, 4);

        var outcome = Resolved(s);
        Assert.Equal([4L, 1L], outcome.Parts.Select(p => p.Dealt).ToArray());
        Assert.Equal(5, outcome.Total);

        var (events, _) = TurnStart(s);
        Assert.Equal(new DamageDealt(s.NextEventSeq, E3, 5, 15), Assert.Single(events.OfType<DamageDealt>()));
    }

    [Fact]
    public void The_cap_is_at_least_the_largest_single_tick()
    {
        // Max 8: a quarter is 2, but the largest tick is 6, so the cap is 6. Ticks 6 then 2: the later 2 gives way.
        var s = Insert(Insert(Start(8, hp: 8), Sear, 6), Rot, 2);
        var outcome = Resolved(s);
        Assert.Equal([6L, 0L], outcome.Parts.Select(p => p.Dealt).ToArray());
        Assert.Equal(6, outcome.Total);

        var (events, _) = TurnStart(s);
        Assert.Equal(6, Assert.Single(events.OfType<DamageDealt>()).Total);

        // In the other order the largest is last: the later part is trimmed down to what the cap leaves after the first.
        var reversed = Insert(Insert(Start(8, hp: 8), Rot, 2), Sear, 6);
        Assert.Equal([2L, 4L], Resolved(reversed).Parts.Select(p => p.Dealt).ToArray());
    }

    [Fact]
    public void The_cap_reads_post_ladder_results()
    {
        // Max 20 (a quarter is 5), resistant to fire: Sear 8 deals 4 after the ladder, Rot 4 deals 4. The largest
        // post-ladder part is 4, so the cap is 5 (a pre-ladder read would make it 8 and let all 8 through).
        var s = Give(Insert(Insert(Start(20), Sear, 8), Rot, 4), E3, ResistFire);
        var outcome = Resolved(s);
        Assert.Equal([(LadderStep.Resistant, 8L, 4L), (LadderStep.Normal, 4L, 1L)], outcome.Parts.Select(p => (p.Step, p.Raw, p.Dealt)).ToArray());
        Assert.Equal(5, Assert.Single(TurnStart(s).Events.OfType<DamageDealt>()).Total);

        // Weak to fire: Sear 4 deals 6 after the ladder, above the quarter, so the cap rises to 6.
        var weak = Give(Insert(Insert(Start(20), Sear, 4), Rot, 4), E3, WeakFire);
        Assert.Equal([6L, 0L], Resolved(weak).Parts.Select(p => p.Dealt).ToArray());
        Assert.Equal(6, Assert.Single(TurnStart(weak).Events.OfType<DamageDealt>()).Total);
    }

    [Fact]
    public void An_untyped_tick_ignores_the_ladder_in_the_batch()
    {
        // Immune to every type: Sear 4 deals 0, Bleed 3 passes at Normal. Max 40, cap 10.
        var s = Give(Insert(Insert(Start(40), Sear, 4), Bleed, 3), E3, ImmuneAll);
        var outcome = Resolved(s);
        Assert.Equal(
            [(LadderStep.Immune, false, 0L), (LadderStep.Normal, true, 3L)],
            outcome.Parts.Select(p => (p.Step, p.Untyped, p.Dealt)).ToArray());
        Assert.Equal(3, Assert.Single(TurnStart(s).Events.OfType<DamageDealt>()).Total);
    }

    [Fact]
    public void A_lethal_batch_kills_once_and_skips_the_rest_of_the_step()
    {
        // E3 on 3 of 12 (cap max(3, 4) = 4) with Sear 4 and Rot 4, and a hostile Stun (the lost-turn check would
        // cost the turn start); P1 watches every DamageDealt.
        var s = Give(Insert(Insert(Start(12, hp: 3), Sear, 4), Rot, 4), P1, "t.watch.hurt");
        long hurt = s.Effects[^1].Seq;
        s = Conditions.Insert(R, s, Stun, E3, new EffectSource(P1), ConditionInsert.None).Next;
        var at = s.FindUnit(E3)!.Pos;

        var (events, next) = TurnStart(s);

        Assert.Equal(
            [
                new TurnStarted(E3, 1),
                new DamageDealt(s.NextEventSeq, E3, 4, 0),
                new UnitDied(E3, at),
                new HookFired("test.hurt", hurt),
            ],
            events.ToArray());
        Assert.Null(next.FindUnit(E3));
    }

    [Fact]
    public void A_batch_lethal_only_as_a_sum_kills_with_one_damage_event()
    {
        // Max 40 (cap 10), on 6 HP: Sear 4 and Rot 4, neither lethal alone, deal 8 as one event and kill.
        var s = Insert(Insert(Start(40, hp: 6), Sear, 4), Rot, 4);
        var at = s.FindUnit(E3)!.Pos;

        var (events, next) = TurnStart(s);

        Assert.Equal(
            [new TurnStarted(E3, 1), new DamageDealt(s.NextEventSeq, E3, 8, 0), new UnitDied(E3, at)],
            events.ToArray());
        Assert.Single(events.OfType<DamageDealt>());
        Assert.Null(next.FindUnit(E3));
    }

    [Fact]
    public void Out_of_combat_the_capped_batch_still_floors_at_1()
    {
        // Calm, max 20 (cap 5), on 3 HP: Sear 4 and Rot 4 are capped at 5, and the tick floor stops E3 on 1.
        var s = Insert(Insert(Start(20, hp: 3, calm: true), Sear, 4), Rot, 4);

        var (events, next) = TurnStart(s);

        Assert.Equal(
            [new DamageDealt(s.NextEventSeq, E3, 5, 1), new DamageClamped(s.NextEventSeq, E3, ClampReason.OutOfCombat)],
            events.ToArray());
        Assert.Equal(1, next.FindUnit(E3)!.Hp);
    }

    [Fact]
    public void A_suppressed_tick_is_neither_dealt_nor_counted_in_the_cap()
    {
        // Max 8 (a quarter is 2). Freeze suppresses Venom's tick. Venom 3 would raise the cap to 3; without it the cap
        // is max(2, 2) = 2, so Sear 2 and Rot 2 deal 2.
        var s = Insert(Insert(Insert(Start(8), Venom, 3), Sear, 2), Rot, 2);
        s = Conditions.Insert(R, s, Freeze, E3, new EffectSource(P1), ConditionInsert.None).Next;

        Assert.Equal([DamageType.Fire, DamageType.Acid], Clock.TickRoll(R, s, E3)!.Parts.Select(p => p.Part.Type).ToArray());
        Assert.Equal(2, Assert.Single(TurnStart(s).Events.OfType<DamageDealt>()).Total);

        // Every tick suppressed: no batch, and nothing is dealt (Review Focus 2).
        var only = Conditions.Insert(R, Insert(Start(8), Venom, 3), Freeze, E3, new EffectSource(P1), ConditionInsert.None).Next;
        Assert.Null(Clock.TickRoll(R, only, E3));
        var (events, next) = TurnStart(only);
        Assert.DoesNotContain(events, e => e is DamageDealt);
        Assert.Equal(8, next.FindUnit(E3)!.Hp);
    }

    [Fact]
    public void A_tick_batch_pays_no_rider_and_fires_no_hit_trigger()
    {
        // Weak to fire (the M2 rider's case) and watched by a hit trigger and a hurt trigger: the batch is one damage
        // event, fires the hurt trigger once and the hit trigger never, and applies nothing.
        var s = Give(Give(Give(Insert(Insert(Start(40), Sear, 2), Rot, 2), E3, WeakFire), P1, "t.watch.hit"), P1, "t.watch.hurt");

        var (events, _) = TurnStart(s);

        Assert.Single(events.OfType<DamageDealt>());
        Assert.Single(events, e => e is HookFired { HookId: "test.hurt" });
        Assert.DoesNotContain(events, e => e is HookFired { HookId: "test.hit" } or ConditionApplied or AbilityResolved);
    }
}
