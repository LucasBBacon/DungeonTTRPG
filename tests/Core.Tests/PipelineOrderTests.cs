using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Xunit;
using static Dungeon.Core.Tests.ConditionFixtures;
using static Dungeon.Core.Tests.Fixtures;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// CO 20.2's pipeline-order cases (M1-12b Task 8; plan call 19), the non-pip ones: a transform's <c>into</c> that the
/// source may not apply takes the fallback, a second change in the re-check takes the fallback, and a <c>"none"</c>
/// fallback is resisted with the refusing guard's reason. "Freezing" is <see cref="ConditionFixtures.Chill"/> meeting
/// <see cref="ConditionFixtures.Soak"/> (into <see cref="ConditionFixtures.Freeze"/>, fallback Chill).
/// </summary>
public class PipelineOrderTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId E3 = new(3);
    private static readonly UnitId E4 = new(4);

    /// <summary>As <see cref="ConditionFixtures.Soak"/>'s transform, with fallback <c>"none"</c>.</summary>
    private const string Damp = "test.order.damp";

    private static readonly RulesContext R = RulesContext.Create(Load(
        EffectRecords,
        [
            .. Records,
            $$"""{"id": "{{Damp}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 2}], "relations": [{"kind": "transform", "by": {"condition": "{{Chill}}"}, "into": "{{Freeze}}", "fallback": "none"}]}""",
        ]));

    // The hero P1 (party), enemies E3 and E4, in round 1 with P1 holding the turn in its Act phase, on `floor`.
    private static GameState Fight(int floor) =>
        GameState.Create(
            GridMap.Parse(".......", ".......", "......."),
            [
                new Unit(P1, new GridPos(0, 1), Faction.Party, [], Fixtures.Stats, FullHp),
                new Unit(E3, new GridPos(4, 1), Faction.Enemy, [], EnemyStats, 12),
                new Unit(E4, new GridPos(6, 1), Faction.Enemy, [], EnemyStats, 12),
            ],
            7,
            RunConfig.M1 with { RouteFloorCount = 3 },
            hero: P1) with
        {
            Floor = floor,
            Combat = new CombatState([P1, E3, E4], 0, 1),
            Step = ClockStep.Act,
            Phase = 5,
        };

    private static GameState Insert(GameState s, string id, UnitId holder, UnitId source) =>
        Conditions.Insert(R, s, id, holder, new EffectSource(source), ConditionInsert.None).Next;

    private static ConditionApplication Freezing(UnitId target, UnitId source) =>
        new(Chill, target, new EffectSource(source), ConditionEntry.AbilityUse, DamageEvent: new DamageEvent(TransformUsed: false));

    private static bool Holds(GameState s, string id, UnitId holder) => s.Effects.Any(e => e.EffectId == id && e.Holder == holder);

    [Fact]
    public void Freezing_on_a_Soaked_Steeled_unit_gives_Chilled()
    {
        // Freeze is hard, and Steeled refuses it in the step-6 dry run: the fallback, Chill, lands. Soak stays.
        var s = Insert(Insert(Fight(3), Soak, E3, E4), Conditions.SteeledId, E3, E3);
        long chill = s.NextEffectSeq;
        var (events, next, outcome, ran) = Conditions.Run(R, s, Freezing(E3, P1));
        Assert.Equal<GameEvent>([new ConditionApplied(chill, Chill, E3, new EffectSource(P1), 1, true)], events.ToArray());
        Assert.Equal((ConditionOutcomeKind.Applied, Chill, true), (outcome.Kind, outcome.ConditionId, outcome.TransformUsed));
        Assert.Contains(PipelineStep.Recheck, ran);
        Assert.True(Holds(next, Soak, E3));
        Assert.False(Holds(next, Freeze, E3));
    }

    [Fact]
    public void A_floor_1_monsters_freezing_attack_on_a_Soaked_hero_gives_Chilled()
    {
        // The depth gate refuses a monster's Freeze on a party unit on floor 1: the fallback, Chill, lands.
        var s = Insert(Fight(1), Soak, P1, E4);
        long chill = s.NextEffectSeq;
        var (events, next, outcome, _) = Conditions.Run(R, s, Freezing(P1, E3));
        Assert.Equal<GameEvent>([new ConditionApplied(chill, Chill, P1, new EffectSource(E3), 1, true)], events.ToArray());
        Assert.Equal((ConditionOutcomeKind.Applied, Chill), (outcome.Kind, outcome.ConditionId));
        Assert.True(Holds(next, Soak, P1));
        Assert.False(Holds(next, Freeze, P1));

        // On floor 3 the gate is open: the Freeze lands and consumes the Soak.
        var open = Conditions.Run(R, Insert(Fight(3), Soak, P1, E4), Freezing(P1, E3));
        Assert.Equal(Freeze, open.Outcome.ConditionId);
        Assert.False(Holds(open.Next, Soak, P1));
    }

    [Fact]
    public void A_second_change_in_the_recheck_uses_the_fallback()
    {
        // Soak + Chill on an Unyielding unit: the transform gives Freeze (step 6), whose downgrade at the re-check's
        // step 5 is a second change. It is not re-checked: the fallback, Chill, lands, and Soak is still held.
        var s = Insert(Insert(Fight(3), Soak, E3, E4), Conditions.UnyieldingId, E3, E3);
        long chill = s.NextEffectSeq;
        var (events, next, outcome, ran) = Conditions.Run(R, s, Freezing(E3, P1));
        Assert.Equal<GameEvent>([new ConditionApplied(chill, Chill, E3, new EffectSource(P1), 1, true)], events.ToArray());
        Assert.Equal((ConditionOutcomeKind.Applied, Chill, true), (outcome.Kind, outcome.ConditionId, outcome.TransformUsed));
        Assert.Contains(PipelineStep.Recheck, ran);
        Assert.True(Holds(next, Soak, E3));
        Assert.False(Holds(next, Freeze, E3));
    }

    [Fact]
    public void A_fallback_none_is_resisted_with_the_refusing_guards_reason()
    {
        // Damp's transform has no fallback: Steeled refuses the Freeze, so the Chill is resisted Steeled. Damp stays.
        var s = Insert(Insert(Fight(3), Damp, E3, E4), Conditions.SteeledId, E3, E3);
        var (events, next, outcome, _) = Conditions.Run(R, s, Freezing(E3, P1));
        Assert.Equal<GameEvent>([new ConditionResisted(Chill, E3, new EffectSource(P1), ConditionResistReason.Steeled)], events.ToArray());
        Assert.Equal((ConditionOutcomeKind.Resisted, (ConditionResistReason?)ConditionResistReason.Steeled, true), (outcome.Kind, outcome.Reason, outcome.TransformUsed));
        Assert.True(Holds(next, Damp, E3));
        Assert.False(Holds(next, Chill, E3));

        // On floor 1, a monster's Freeze on a party unit: the depth gate's reason.
        var gated = Conditions.Run(R, Insert(Fight(1), Damp, P1, E4), Freezing(P1, E3));
        Assert.Equal(ConditionResistReason.DepthGate, gated.Outcome.Reason);
    }
}
