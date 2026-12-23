using System.Collections.Immutable;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.ConditionFixtures;
using static Dungeon.Core.Tests.Fixtures;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// Cures and the HP-gain path (M1-13a Task 7; plan call 11; CO 8): <see cref="Cures.Apply"/> ends the unit's instances
/// whose <c>cures</c> list the id, in seq order, with <see cref="ConditionEndReason.Cured"/> (a hard one grants Steeled
/// through <c>Conditions.End</c>); <see cref="Healing.Gain"/> heals, reports
/// <see cref="HealApplied"/> and, when HP was gained, applies the <c>heal</c> cure.
/// </summary>
public class CureTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId E3 = new(3);

    /// <summary>Bleeding-like: harmful minor, an untyped valued tick, cured by <c>heal</c>.</summary>
    private const string Bleed = "test.cure.bleed";

    /// <summary>A second harmful minor cured by <c>heal</c> (and <c>treat</c>).</summary>
    private const string Gash = "test.cure.gash";

    /// <summary>A harmful minor cured only by <c>treat</c>.</summary>
    private const string Ache = "test.cure.ache";

    /// <summary>A hard condition cured by <c>heal</c>.</summary>
    private const string Swoon = "test.cure.swoon";

    private static readonly RulesContext R = RulesContext.Create(
        Load(
            EffectRecords,
            [
                .. Records,
                $$"""{"id": "{{Bleed}}", "polarity": "harmful", "tier": "minor", "intensity": {"kind": "valued", "valueCap": 6}, "tick": {"untyped": true}, "cures": ["heal"], "duration": [{"turns": 3}]}""",
                $$"""{"id": "{{Gash}}", "polarity": "harmful", "tier": "minor", "cures": ["treat", "heal"], "duration": [{"turns": 3}]}""",
                $$"""{"id": "{{Ache}}", "polarity": "harmful", "tier": "minor", "cures": ["treat"], "duration": [{"turns": 3}]}""",
                $$$"""{"id": "{{{Swoon}}}", "polarity": "harmful", "tier": "hard", "cures": ["heal"], "duration": [{"turns": 1}], "boss": {"downgrade": "none"}}""",
            ]));

    // P1 (party, the hero, at `hp` of FullHp) at (0,1); E3 (an enemy) at (4,1); in combat, mid-turn.
    private static GameState Fight(int hp = 10)
    {
        var s = GameState.Create(
            GridMap.Parse(".......", ".......", "......."),
            [
                new Unit(P1, new GridPos(0, 1), Faction.Party, [], Fixtures.Stats, hp),
                new Unit(E3, new GridPos(4, 1), Faction.Enemy, [], EnemyStats, 12),
            ],
            7,
            hero: P1);
        return s with { Combat = new CombatState([P1, E3], 0, 1), Step = ClockStep.Act, Phase = 5 };
    }

    private static (GameState S, long Seq) Give(GameState s, string id, UnitId holder, int? value = null)
    {
        long seq = s.NextEffectSeq;
        var (_, next) = Conditions.Insert(R, s, id, holder, new EffectSource(E3), new ConditionInsert(Value: value));
        return (next, seq);
    }

    private static bool Holds(GameState s, string id, UnitId holder) =>
        s.Effects.Any(e => e.Holder == holder && e.Condition is not null && e.EffectId == id);

    [Fact]
    public void Any_HP_gain_ends_heal_cured_instances_Cured()
    {
        var (s, bleed) = Give(Fight(hp: 10), Bleed, P1, value: 4);

        var (result, next) = Healing.Gain(R, s, P1, 1, HealSource.Potion);

        Assert.Equal(new HealOutcome(P1, 1, 1, 0, 11), result.Outcome);
        Assert.Equal(11, next.FindUnit(P1)!.Hp);
        Assert.Equal<GameEvent>(
            [
                new HealApplied(P1, HealSource.Potion, 1, 1, 0, 11),
                new ConditionEnded(bleed, Bleed, P1, ConditionEndReason.Cured),
            ],
            result.Events.ToArray());
        Assert.False(Holds(next, Bleed, P1));
        // A minor end grants no Steeled.
        Assert.False(Holds(next, Conditions.SteeledId, P1));
    }

    [Fact]
    public void A_heal_that_gains_nothing_leaves_them()
    {
        var (s, _) = Give(Fight(hp: FullHp), Bleed, P1, value: 4);

        var (result, next) = Healing.Gain(R, s, P1, 5, HealSource.Potion);

        Assert.Equal(new HealOutcome(P1, 5, 0, 5, FullHp), result.Outcome);
        Assert.Equal<GameEvent>([new HealApplied(P1, HealSource.Potion, 5, 0, 5, FullHp)], result.Events.ToArray());
        Assert.True(Holds(next, Bleed, P1));

        // A zero heal gains nothing either.
        var (zero, after) = Healing.Gain(R, Give(Fight(hp: 10), Bleed, P1, value: 4).S, P1, 0, HealSource.Potion);
        Assert.Equal<GameEvent>([new HealApplied(P1, HealSource.Potion, 0, 0, 0, 10)], zero.Events.ToArray());
        Assert.True(Holds(after, Bleed, P1));
    }

    [Fact]
    public void A_heal_raises_HealApplied_before_its_cures()
    {
        var (s, bleed) = Give(Fight(hp: 10), Bleed, P1, value: 4);

        var (result, _) = Healing.Gain(R, s, P1, 1, HealSource.Potion);

        Assert.Equal<GameEvent>(
            [
                new HealApplied(P1, HealSource.Potion, 1, 1, 0, 11),
                new ConditionEnded(bleed, Bleed, P1, ConditionEndReason.Cured),
            ],
            result.Events.ToArray());
    }

    [Fact]
    public void A_heal_that_gains_nothing_still_reports()
    {
        var (full, _) = Give(Fight(hp: 17), Bleed, P1, value: 4);
        var (over, afterOver) = Healing.Gain(R, full, P1, 5, HealSource.Potion);
        Assert.Equal<GameEvent>([new HealApplied(P1, HealSource.Potion, 5, 0, 5, 17)], over.Events.ToArray());
        Assert.True(Holds(afterOver, Bleed, P1));

        var (hurt, _) = Give(Fight(hp: 10), Bleed, P1, value: 4);
        var (zero, afterZero) = Healing.Gain(R, hurt, P1, 0, HealSource.Potion);
        Assert.Equal<GameEvent>([new HealApplied(P1, HealSource.Potion, 0, 0, 0, 10)], zero.Events.ToArray());
        Assert.True(Holds(afterZero, Bleed, P1));
    }

    [Fact]
    public void Cures_Apply_ends_only_matching_instances_in_seq_order()
    {
        var s = Fight();
        (s, long gash) = Give(s, Gash, P1);
        (s, _) = Give(s, Ache, P1);
        (s, _) = Give(s, Bleed, E3, value: 2);
        (s, long bleed) = Give(s, Bleed, P1, value: 2);
        (s, _) = Give(s, Burn, P1, value: 2);

        var (events, next) = Cures.Apply(R, s, P1, "heal");

        Assert.Equal<GameEvent>(
            [
                new ConditionEnded(gash, Gash, P1, ConditionEndReason.Cured),
                new ConditionEnded(bleed, Bleed, P1, ConditionEndReason.Cured),
            ],
            events.ToArray());
        Assert.True(Holds(next, Ache, P1));
        Assert.True(Holds(next, Burn, P1));
        Assert.True(Holds(next, Bleed, E3));

        // A cure nothing lists: no events, the same state.
        var (none, same) = Cures.Apply(R, s, P1, "rally");
        Assert.Empty(none);
        Assert.Same(s, same);
    }

    [Fact]
    public void A_cure_on_a_hard_instance_grants_Steeled()
    {
        var (s, swoon) = Give(Fight(), Swoon, P1);
        long steeled = s.NextEffectSeq;

        var (events, next) = Cures.Apply(R, s, P1, "heal");

        Assert.Equal<GameEvent>(
            [
                new ConditionEnded(swoon, Swoon, P1, ConditionEndReason.Cured),
                new ConditionApplied(steeled, Conditions.SteeledId, P1, new EffectSource(P1), 1, true),
            ],
            events.ToArray());
        Assert.True(Holds(next, Conditions.SteeledId, P1));
    }

    [Fact]
    public void Healing_on_an_ended_run_throws()
    {
        var ended = Fight() with { Ended = new RunEnd(RunEndCause.HeroDeath, 1), NextEventSeq = 2 };

        var ex = Assert.Throws<InvalidOperationException>(() => Healing.Gain(R, ended, P1, 1, HealSource.Potion));

        Assert.Equal("Cannot heal: the run has ended.", ex.Message);
    }

    [Fact]
    public void Gain_throws_for_a_gone_unit()
    {
        Assert.Throws<ArgumentException>(() => Healing.Gain(R, Fight(), new UnitId(9), 3, HealSource.Potion));
    }
}
