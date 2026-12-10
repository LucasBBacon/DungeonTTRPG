using System.Collections.Immutable;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Xunit;
using static Dungeon.Core.Tests.ConditionFixtures;
using static Dungeon.Core.Tests.Fixtures;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// CO 9.2's entry table (M1-12b Task 9; plan calls 1 and 2): each entry point runs exactly the steps it does not skip,
/// read from the driver's <c>Ran</c> trace. The rows with no production caller yet (skill action, aura pulse, terrain,
/// Burning's spread, talisman) are driven directly. The ward, gear and resolve skips are proven by the trace alone until
/// those steps exist (M2, M1-17, M1-24).
/// </summary>
public class EntrySkipTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId E3 = new(3);

    // The hero P1 (party) and an enemy E3, round 1, P1 holding the turn in its Act phase, on floor 3.
    private static GameState Fight() =>
        GameState.Create(
            GridMap.Parse(".....", ".....", "....."),
            [
                new Unit(P1, new GridPos(0, 1), Faction.Party, [], Fixtures.Stats, FullHp),
                new Unit(E3, new GridPos(4, 1), Faction.Enemy, [], EnemyStats, 12),
            ],
            7,
            RunConfig.M1 with { RouteFloorCount = 3 },
            hero: P1) with
        {
            Floor = 3,
            Combat = new CombatState([P1, E3], 0, 1),
            Step = ClockStep.Act,
            Phase = 2,
        };

    public static TheoryData<ConditionEntry> Entries()
    {
        var data = new TheoryData<ConditionEntry>();
        foreach (var entry in Enum.GetValues<ConditionEntry>())
        {
            data.Add(entry);
        }

        return data;
    }

    // The steps an entry runs on an application nothing changes: from where it enters, every step it does not skip, but
    // the re-check (which runs only after a change).
    private static ImmutableArray<PipelineStep> Expected(ConditionEntry entry)
    {
        var (entersAt, skips) = EntryTable.Of(entry);
        return [.. Enum.GetValues<PipelineStep>().Where(step => step >= entersAt && !skips.Contains(step) && step != PipelineStep.Recheck)];
    }

    [Theory]
    [MemberData(nameof(Entries))]
    public void Each_entry_runs_exactly_its_steps(ConditionEntry entry)
    {
        // A Slow from P1 on E3: no guard, contest, transform or relation stops or changes it.
        var app = new ConditionApplication(Slow, E3, new EffectSource(P1), entry, RecordedDifficulty: 10);
        var (events, next, outcome, ran) = Conditions.Run(Rules, Fight(), app);

        Assert.Equal(ConditionOutcomeKind.Applied, outcome.Kind);
        Assert.Equal(Expected(entry).ToArray(), ran.ToArray());
        Assert.Single(events.OfType<ConditionApplied>(), a => a.ConditionId == Slow && a.Holder == E3);
        Assert.Contains(next.Effects, e => e.EffectId == Slow && e.Holder == E3);
        if (entry == ConditionEntry.Talisman)
        {
            Assert.Empty(ran);
        }
    }

    [Fact]
    public void The_expected_traces_by_entry()
    {
        // The table read out, so a change to it shows here.
        PipelineStep[] fromBlocks =
            [PipelineStep.Blocks, PipelineStep.Contest, PipelineStep.Gear, PipelineStep.Ward, PipelineStep.Resolve, PipelineStep.Transform, PipelineStep.CancelOverride, PipelineStep.Stacking];
        Assert.Equal([PipelineStep.RiderGate, .. fromBlocks], Expected(ConditionEntry.AbilityUse).ToArray());
        foreach (var entry in new[] { ConditionEntry.SkillAction, ConditionEntry.AuraPulse, ConditionEntry.Terrain, ConditionEntry.BurningSpread })
        {
            Assert.Equal(fromBlocks, Expected(entry).ToArray());
        }

        Assert.Equal(fromBlocks.Where(s => s != PipelineStep.Contest), Expected(ConditionEntry.TriggerAction));
        foreach (var entry in new[] { ConditionEntry.Relation, ConditionEntry.StagedLastStage })
        {
            Assert.Equal(
                fromBlocks.Where(s => s is not (PipelineStep.Contest or PipelineStep.Gear or PipelineStep.Ward)),
                Expected(entry));
        }

        Assert.Equal([PipelineStep.Stacking], Expected(ConditionEntry.EngineGrant).ToArray());
        Assert.Empty(Expected(ConditionEntry.Talisman));
    }

    [Fact]
    public void A_verb_enters_at_the_blocks_and_skips_nothing()
    {
        var (entersAt, skips) = EntryTable.Of(ConditionEntry.Verb);
        Assert.Equal(PipelineStep.Blocks, entersAt);
        Assert.Empty(skips);
    }

    [Fact]
    public void A_trigger_action_skips_the_contest()
    {
        // A contest that went the target's way: a skill action is resisted SavePassed; a trigger action never reads it.
        var skill = new ConditionApplication(Slow, E3, new EffectSource(P1), ConditionEntry.SkillAction, ContestPassed: false);
        var (events, _, outcome, ran) = Conditions.Run(Rules, Fight(), skill);
        Assert.Equal((ConditionOutcomeKind.Resisted, (ConditionResistReason?)ConditionResistReason.SavePassed), (outcome.Kind, outcome.Reason));
        Assert.Equal<GameEvent>([new ConditionResisted(Slow, E3, new EffectSource(P1), ConditionResistReason.SavePassed)], events.ToArray());
        Assert.Equal(PipelineStep.Contest, ran[^1]);

        var trigger = skill with { Entry = ConditionEntry.TriggerAction };
        var fired = Conditions.Run(Rules, Fight(), trigger);
        Assert.Equal(ConditionOutcomeKind.Applied, fired.Outcome.Kind);
        Assert.DoesNotContain(PipelineStep.Contest, fired.Ran);
    }

    [Theory]
    [MemberData(nameof(Entries))]
    public void Step_2_runs_for_every_entry_but_EngineGrant_and_Talisman(ConditionEntry entry)
    {
        // A Stun on a Steeled E3: every entry that runs step 2 is resisted Steeled there; the two that enter after it
        // insert the Stun.
        var steeled = Conditions.Insert(Rules, Fight(), Conditions.SteeledId, E3, new EffectSource(E3), ConditionInsert.None).Next;
        var app = new ConditionApplication(Stun, E3, new EffectSource(P1), entry, RecordedDifficulty: 10);
        var (events, next, outcome, ran) = Conditions.Run(Rules, steeled, app);

        if (entry is ConditionEntry.EngineGrant or ConditionEntry.Talisman)
        {
            Assert.Equal(ConditionOutcomeKind.Applied, outcome.Kind);
            Assert.DoesNotContain(PipelineStep.Blocks, ran);
            Assert.Contains(next.Effects, e => e.EffectId == Stun && e.Holder == E3);
            return;
        }

        Assert.Equal((ConditionOutcomeKind.Resisted, (ConditionResistReason?)ConditionResistReason.Steeled), (outcome.Kind, outcome.Reason));
        Assert.Equal(PipelineStep.Blocks, ran[^1]);
        Assert.Equal<GameEvent>([new ConditionResisted(Stun, E3, new EffectSource(P1), ConditionResistReason.Steeled)], events.ToArray());
        Assert.Equal(steeled.Effects.ToArray(), next.Effects.ToArray());
    }
}
