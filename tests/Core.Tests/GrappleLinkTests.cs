using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Xunit;
using static Dungeon.Core.Tests.ConditionFixtures;
using static Dungeon.Core.Tests.Fixtures;

namespace Dungeon.Core.Tests;

// The classes share their names with their namespaces, so name them explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// M1-13a Task 3 (plan call 7; Review Focus 4): the grapple link. Grappled gives its source a linked Grappling;
/// separation by a move ends the pair; a killed grappler ends Grappled <c>SourceGone</c>, Grappling going with its dead
/// holder; <c>cond.grappling</c> is named only by Grappled's <c>onApply</c>; and an <c>onApply</c> to the source does not
/// inherit the target's pending Steeled.
/// </summary>
public class GrappleLinkTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId E3 = new(3);
    private static readonly UnitId E4 = new(4);

    private static readonly RulesContext R = DenialFixtures.Rules;

    private const string Grappled = Conditions.GrappledId;
    private const string Grappling = Conditions.GrapplingId;

    // P1 (party) at (1,1) and its grappler E3 at (2,1), E4 at (5,1); in combat, round 1, with `first` holding the turn.
    private static GameState Fight(UnitId? first = null, int e3Hp = 12)
    {
        var order = first == E3 ? ImmutableArray.Create(E3, P1, E4) : ImmutableArray.Create(P1, E3, E4);
        return GameState.Create(
            GridMap.Parse(".......", ".......", "......."),
            [
                new Unit(P1, new GridPos(1, 1), Faction.Party, [], Fixtures.Stats, FullHp),
                new Unit(E3, new GridPos(2, 1), Faction.Enemy, [], EnemyStats, e3Hp),
                new Unit(E4, new GridPos(5, 1), Faction.Enemy, [], EnemyStats, 12),
            ],
            7,
            RunConfig.M1 with { RouteFloorCount = 3 },
            hero: P1) with
        {
            Floor = 3,
            Combat = new CombatState(order, 0, 1),
            Step = ClockStep.Act,
            Phase = 5,
        };
    }

    private static (ImmutableArray<GameEvent> Events, GameState Next, ConditionOutcome Outcome) Grapple(GameState s, UnitId victim, UnitId grappler)
    {
        var (events, next, outcome, _) = Conditions.Run(R, s, new ConditionApplication(Grappled, victim, new EffectSource(grappler), ConditionEntry.SkillAction));
        return (events, next, outcome);
    }

    private static EffectInstance Instance(GameState s, string id, UnitId holder) => Assert.Single(s.Effects, e => e.EffectId == id && e.Holder == holder);

    [Fact]
    public void Grappled_puts_Grappling_on_the_source_linked()
    {
        var s = Fight();
        long grappledSeq = s.NextEffectSeq;
        var (events, next, outcome) = Grapple(s, P1, E3);
        Assert.Equal(ConditionOutcomeKind.Applied, outcome.Kind);
        Assert.Equal(
            [
                new ConditionApplied(grappledSeq, Grappled, P1, new EffectSource(E3), 1, true),
                new ConditionApplied(grappledSeq + 1, Grappling, E3, new EffectSource(E3), 1, true),
            ],
            events.ToArray());
        Assert.Equal(grappledSeq, Instance(next, Grappling, E3).Condition!.SustainedBy);

        // A second grapple is resisted, and the link is untouched. Since M1-14a plan call 6 (owner ruling 5: one grapple
        // per holder) the source's own grapple resists it at step 2, AlreadyGrappling, before stacking's noRefresh.
        var (again, after, second) = Grapple(next, P1, E3);
        Assert.Equal(ConditionResistReason.AlreadyGrappling, second.Reason);
        Assert.IsType<ConditionResisted>(Assert.Single(again));
        Assert.Equal(next.Effects, after.Effects);
    }

    [Fact]
    public void A_move_that_separates_the_pair_ends_Separated_and_Grappling_follows()
    {
        // E3, the grappler, holds the turn.
        var s = Grapple(Fight(first: E3), P1, E3).Next;
        long grappled = Instance(s, Grappled, P1).Seq;
        long grappling = Instance(s, Grappling, E3).Seq;

        // A step that keeps the pair adjacent (to (2,0), still 1 from P1) ends nothing.
        var close = Engine.Apply(s, new MoveCommand(E3, Direction.N), R);
        Assert.True(close.Ok, close.Error.ToString());
        Assert.DoesNotContain(close.Events, e => e is ConditionEnded);
        Assert.Contains(close.State.Effects, e => e.EffectId == Grappled);

        // A step away (to (3,0), 2 from P1) separates them: Grappled ends Separated, Grappling follows through the link.
        var away = Engine.Apply(close.State, new MoveCommand(E3, Direction.E), R);
        Assert.True(away.Ok, away.Error.ToString());
        Assert.Equal(
            [
                new UnitMoved(E3, new GridPos(2, 0), new GridPos(3, 0)),
                new ConditionEnded(grappled, Grappled, P1, ConditionEndReason.Separated),
                new ConditionEnded(grappling, Grappling, E3, ConditionEndReason.Ended),
            ],
            away.Events.ToArray());
        Assert.DoesNotContain(away.State.Effects, e => e.EffectId is Grappled or Grappling);

        // The check itself: nothing to end on a state with no separated pair.
        var (none, same) = Conditions.CheckSeparation(R, s);
        Assert.Empty(none);
        Assert.Same(s, same);
    }

    [Fact]
    public void A_grappler_killed_ends_Grappled_sourceGone()
    {
        var s = Grapple(Fight(), P1, E3).Next;
        long grappled = Instance(s, Grappled, P1).Seq;
        var lethal = new DamageRoll([new PartRoll(new DamagePart(DamageType.Slashing, 0, 0, 1000), [], 1000)], false);

        var (result, next) = Harm.Deal(R, s, E3, lethal);
        int died = result.Events.IndexOf(result.Events.OfType<UnitDied>().Single());
        var ended = Assert.Single(result.Events.OfType<ConditionEnded>());
        Assert.Equal(new ConditionEnded(grappled, Grappled, P1, ConditionEndReason.SourceGone), ended);
        Assert.True(result.Events.IndexOf(ended) > died);

        // Grappling went with its dead holder, with no ConditionEnded of its own.
        Assert.DoesNotContain(next.Effects, e => e.EffectId is Grappled or Grappling);
    }

    [Fact]
    public void cond_grappling_may_be_named_only_by_Grappleds_onApply()
    {
        ImmutableArray<string> conditions = [.. Records, .. DenialFixtures.Extra];

        // Another record's onApply.
        string other = $$$"""{"id": "test.grab.other", "polarity": "harmful", "tier": "minor", "intensity": {"kind": "binary", "noRefresh": true}, "duration": [{"turns": 2}], "relations": [{"kind": "onApply", "apply": "{{{Grappling}}}", "to": "source", "linked": true}]}""";
        Assert.Equal("$.conditions[0].relations[0].apply", Assert.Throws<ContentLoadException>(() => DenialFixtures.Create([], [other, .. conditions])).Field);

        // A blocks selector.
        string blocks = $$$"""{"id": "test.grab.blocks", "polarity": "beneficial", "duration": [{"turns": 2}], "relations": [{"kind": "blocks", "target": {"condition": "{{{Grappling}}}"}}]}""";
        Assert.Equal("$.conditions[0].relations[0].target.condition", Assert.Throws<ContentLoadException>(() => DenialFixtures.Create([], [blocks, .. conditions])).Field);

        // An ability's effects.
        var ability = new AbilityDefinition(AbilityFixtures.File, "test.grab.zap", AbilityKind.AtWill, new AbilityCost(CostKind.Action), null,
            new TargetSpec(TargetShape.Single, 6, 1, 0, false), null, [], [new(Grappling)], null);
        Assert.Equal("$.abilities[test.grab.zap].effects[0]", Assert.Throws<ContentLoadException>(() => DenialFixtures.Create([], conditions, ability)).Field);

        // A trigger's applyEffect.
        string trait = $$$"""{"id": "test.grab.trap", "kind": "trait", "triggers": [{"on": "unitMoved", "scope": "any", "do": [{"applyEffect": "{{{Grappling}}}", "to": "subject"}]}]}""";
        Assert.Equal("$.effects[2].triggers[0].do[0].applyEffect", Assert.Throws<ContentLoadException>(() => DenialFixtures.Create([trait], conditions)).Field);

        // Grappled's own onApply loads (the fixture rules).
        Assert.NotNull(R.Condition(Grappled));
    }

    // --- The PendingSteeled fix (plan call 7) ---

    private const string Hold = "test.grab.hold";
    private const string After = "test.grab.after";

    [Fact]
    public void An_onApply_to_the_source_does_not_inherit_the_targets_pending_Steeled()
    {
        // Hold (hard) on E3 from E4 ends; its onEnd gives E3 After (a Steeled is pending on E3), whose onApply gives its
        // source E4 Nausea. E4 holds Distract, so that Nausea completes a lockout: hard-like. The pending Steeled is E3's,
        // not E4's, so it lands.
        string[] extra =
        [
            $$$"""{"id": "{{{Hold}}}", "polarity": "harmful", "tier": "hard", "duration": [{"turns": 1}], "relations": [{"kind": "onEnd", "except": ["cancelled"], "apply": "{{{After}}}"}], "boss": {"downgrade": "{{{Daze}}}"}}""",
            $$$"""{"id": "{{{After}}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 1}], "relations": [{"kind": "onApply", "apply": "{{{Nausea}}}", "to": "source"}]}""",
        ];
        var rules = DenialFixtures.Create([], [.. Records, .. DenialFixtures.Extra, .. extra]);
        var s = Fight();
        s = Conditions.Insert(rules, s, Hold, E3, new EffectSource(E4), ConditionInsert.None).Next;
        s = Conditions.Insert(rules, s, Distract, E4, new EffectSource(P1), ConditionInsert.None).Next;
        long hold = Instance(s, Hold, E3).Seq;

        var (events, next) = Conditions.End(rules, s, hold, ConditionEndReason.Expired);
        Assert.DoesNotContain(events, e => e is ConditionResisted);
        Assert.Contains(events, e => e is ConditionApplied { ConditionId: Nausea, Holder.Value: 4, New: true });
        Assert.True(Instance(next, Nausea, E4).Condition!.MarkedHard);

        // E3 still gets its Steeled, after the onEnd.
        Assert.Contains(next.Effects, e => e.EffectId == Conditions.SteeledId && e.Holder == E3);
        Assert.IsType<ConditionApplied>(events[^1]);
        Assert.Equal(Conditions.SteeledId, ((ConditionApplied)events[^1]).ConditionId);
    }
}
