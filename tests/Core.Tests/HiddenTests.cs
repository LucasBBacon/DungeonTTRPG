using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.AbilityFixtures;

namespace Dungeon.Core.Tests;

// The classes share their names with their namespaces, so name them explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// M1-13a Task 5 (plan call 9; owner ruling 4): Hidden is whole-unit. A harmful use ends the user's Hidden after
/// <see cref="AbilityResolved"/> (the resumed "ask me" path too); an enemy's single-target use against a Hidden unit is
/// refused <see cref="CommandError.TargetHidden"/>, while areas and allies still reach it; at its turn end an enemy
/// within 3 squares that can see it ends it; its attacks have advantage through the record's own modifier.
/// </summary>
public class HiddenTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId P2 = new(2);
    private static readonly UnitId E3 = new(3);

    /// <summary>Shaped like <c>cond.hidden</c>: beneficial, no duration terms, an unconditional attack-roll advantage.</summary>
    private static readonly string HiddenRecord =
        $$"""{"id": "{{Conditions.HiddenId}}", "polarity": "beneficial", "modifiers": [{"target": "attackRoll", "rollMode": "advantage"}]}""";

    /// <summary>A ranged bolt: single, range 6, a Dexterity attack, a flat 1 fire.</summary>
    private const string Bolt = "test.hidden.bolt";

    private static readonly RulesContext R = DenialFixtures.Create(
        [ContestKit.Def(Exposed, "condition", ContestKit.Add("armourClass", -50))],
        [HiddenRecord],
        Reaction(AskWard, ReactionTrigger.AttackRoll, null),
        new AbilityDefinition(
            AbilityFixtures.File, Bolt, AbilityKind.AtWill, new AbilityCost(CostKind.Action), null,
            new TargetSpec(TargetShape.Single, 6, 1, 0, false), new AttackResolve(new AttackSpec(Ability.Dexterity, false)),
            [new DamagePart(DamageType.Fire, 0, 0, 1)], [], null));

    private static readonly GridMap Open = GridMap.Parse(".........", ".........", ".........", ".........", ".........");

    // P1 (party) at `p1`, P2 (party) at (1,2), E3 (enemy) at `e3`; in combat (round 1, `first` holding the turn).
    private static GameState Fight(GridPos? p1 = null, GridPos? e3 = null, GridMap? map = null, int first = 1)
    {
        var s = GameState.Create(
            map ?? Open,
            [Party(1, (p1 ?? new GridPos(1, 1)).X, (p1 ?? new GridPos(1, 1)).Y), Party(2, 1, 2), Foe(3, (e3 ?? new GridPos(2, 1)).X, (e3 ?? new GridPos(2, 1)).Y)],
            7,
            hero: P1);
        var order = ImmutableArray.Create(P1, P2, E3);
        return s with { Combat = new CombatState(order, order.IndexOf(new UnitId(first)), 1), Step = ClockStep.Act, Phase = 5 };
    }

    private static GameState Hide(GameState s, UnitId unit) =>
        Conditions.Insert(R, s, Conditions.HiddenId, unit, new EffectSource(unit), ConditionInsert.None).Next;

    private static StepResult Apply(GameState s, Command c) => Engine.Apply(s, c, R);

    private static StepResult Ok(GameState s, Command c)
    {
        var r = Apply(s, c);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    private static UseAbilityCommand Use(UnitId user, string ability, AbilityTarget target) => new(user, ability, target);

    private static UnitsTarget Units(params UnitId[] units) => new([.. units]);

    private static bool IsHidden(GameState s, UnitId unit) => s.Effects.Any(e => e.EffectId == Conditions.HiddenId && e.Holder == unit);

    private static long SeqOf(GameState s, UnitId unit) => Assert.Single(s.Effects, e => e.EffectId == Conditions.HiddenId && e.Holder == unit).Seq;

    [Fact]
    public void The_Hidden_record_has_no_duration_terms_and_loads()
    {
        var hidden = R.FindCondition(Conditions.HiddenId)!;
        Assert.Equal(ConditionPolarity.Beneficial, hidden.Polarity);
        Assert.Empty(hidden.Duration);
    }

    [Fact]
    public void A_harmful_use_ends_the_users_Hidden_after_it_resolves()
    {
        var s = Hide(With(Fight(), 3, Exposed), P1);
        long seq = SeqOf(s, P1);
        var r = Ok(s, Use(P1, Strike, Units(E3)));

        // The hit lands with Hidden's advantage: the end comes after resolution.
        var attack = Assert.Single(r.Events.OfType<AttackRolled>());
        Assert.Equal(RollMode.Advantage, attack.Result.Roll.Mode);
        Assert.True(attack.Result.Hit);

        int resolved = r.Events.IndexOf(r.Events.OfType<AbilityResolved>().Single());
        Assert.Equal(new ConditionEnded(seq, Conditions.HiddenId, P1, ConditionEndReason.Ended), r.Events[resolved + 1]);
        Assert.False(IsHidden(r.State, P1));
    }

    [Fact]
    public void A_harmless_use_keeps_Hidden()
    {
        // A poke on an ally: damage against its own faction is not harmful.
        var s = Hide(Fight(), P1);
        var r = Ok(s, Use(P1, Poke, Units(P2)));
        Assert.Contains(r.Events, e => e is AbilityResolved);
        Assert.DoesNotContain(r.Events, e => e is ConditionEnded);
        Assert.True(IsHidden(r.State, P1));
    }

    [Fact]
    public void A_resumed_ask_me_use_ends_the_users_Hidden_after_it_resolves()
    {
        // E3, hidden, strikes P1, who asks on its ward: the use suspends; on the answer it resolves, then Hidden ends.
        var s = Fight(first: 3);
        var hero = s.FindUnit(P1)!;
        s = s with
        {
            Units = s.Units.SetItem(
                s.Units.IndexOf(hero),
                hero with { Abilities = [.. hero.Abilities.Append(AskWard).OrderBy(id => id, StringComparer.Ordinal)], Reactions = [new ReactionSetting(AskWard, ReactionMode.AskMe)] }),
        };
        s = Hide(s, E3);
        long seq = SeqOf(s, E3);

        var asked = Ok(s, Use(E3, Strike, Units(P1)));
        Assert.NotNull(asked.State.Pending);
        Assert.DoesNotContain(asked.Events, e => e is ConditionEnded);
        Assert.True(IsHidden(asked.State, E3));

        var r = Ok(asked.State, new AnswerDecisionCommand(asked.State.Pending!.Id, Resolution.Decline));
        int resolved = r.Events.IndexOf(r.Events.OfType<AbilityResolved>().Single());
        Assert.Equal(new ConditionEnded(seq, Conditions.HiddenId, E3, ConditionEndReason.Ended), r.Events[resolved + 1]);
        Assert.Equal(RollMode.Advantage, Assert.Single(r.Events.OfType<AttackRolled>()).Result.Roll.Mode);
        Assert.False(IsHidden(r.State, E3));
    }

    [Fact]
    public void An_enemy_single_target_use_against_a_Hidden_unit_is_refused_TargetHidden()
    {
        var s = Hide(Fight(first: 3), P1);
        var use = Use(E3, Strike, Units(P1));
        Assert.Equal(CommandError.TargetHidden, AbilityUse.CheckTarget(R, s, E3, Strike, Units(P1)));
        var r = Apply(s, use);
        Assert.Equal(CommandError.TargetHidden, r.Error);
        Assert.Empty(r.Events);
        Assert.Same(s, r.State);

        // Not hidden: accepted.
        Assert.Equal(CommandError.None, AbilityUse.CheckTarget(R, Fight(first: 3), E3, Strike, Units(P1)));

        // After NoLineOfSight: a hidden target out of sight reports the sight.
        var map = GridMap.Parse("..#......", "..#......", "..#......", "..#......", "..#......");
        var walled = Hide(Fight(e3: new GridPos(3, 1), map: map, first: 3), P1);
        var foe = walled.FindUnit(E3)!;
        walled = walled with { Units = walled.Units.SetItem(walled.Units.IndexOf(foe), foe with { Abilities = [Bolt] }) };
        Assert.Equal(CommandError.NoLineOfSight, AbilityUse.CheckTarget(R, walled, E3, Bolt, Units(P1)));
    }

    [Fact]
    public void An_area_still_hits_it()
    {
        var s = Hide(Fight(first: 3), P1);
        var r = Ok(s, Use(E3, SaveBurst, new PointTarget(new GridPos(1, 1))));
        Assert.Contains(P1, Assert.Single(r.Events.OfType<TargetsLocked>()).Targets);
        Assert.Contains(r.Events, e => e is SaveRolled { Target.Value: 1 });
    }

    [Fact]
    public void An_ally_may_target_it()
    {
        var s = Hide(Fight(first: 2), P1);
        Assert.Equal(CommandError.None, AbilityUse.CheckTarget(R, s, P2, Poke, Units(P1)));
        var r = Ok(s, Use(P2, Poke, Units(P1)));
        Assert.Contains(r.Events, e => e is AbilityResolved);
        Assert.True(IsHidden(r.State, P1));
    }

    [Fact]
    public void Ending_the_turn_within_3_of_a_seeing_enemy_ends_Hidden()
    {
        // E3 at (4,1), 3 squares from P1 (1,1), in sight.
        var s = Hide(Fight(e3: new GridPos(4, 1)), P1);
        long seq = SeqOf(s, P1);
        var r = Ok(s, new EndTurnCommand(P1));
        int ended = r.Events.IndexOf(r.Events.OfType<TurnEnded>().Single());
        Assert.Equal(new ConditionEnded(seq, Conditions.HiddenId, P1, ConditionEndReason.Ended), r.Events[ended + 1]);
        Assert.False(IsHidden(r.State, P1));

        // The clock step alone, likewise.
        var (events, next) = Clock.TurnEnd(R, s with { Phase = 6, Step = ClockStep.TurnEnd }, P1);
        Assert.Equal([new ConditionEnded(seq, Conditions.HiddenId, P1, ConditionEndReason.Ended)], events.ToArray());
        Assert.False(IsHidden(next, P1));
    }

    [Fact]
    public void At_4_squares_or_behind_a_wall_it_stays()
    {
        // 4 squares: it stays.
        var far = Hide(Fight(e3: new GridPos(5, 1)), P1);
        var r = Ok(far, new EndTurnCommand(P1));
        Assert.DoesNotContain(r.Events, e => e is ConditionEnded);
        Assert.True(IsHidden(r.State, P1));

        // 2 squares behind a wall: out of sight, it stays.
        var map = GridMap.Parse("..#......", "..#......", "..#......", "..#......", "..#......");
        var walled = Hide(Fight(e3: new GridPos(3, 1), map: map), P1);
        Assert.False(Sight.CanSee(map, new GridPos(3, 1), new GridPos(1, 1)));
        r = Ok(walled, new EndTurnCommand(P1));
        Assert.DoesNotContain(r.Events, e => e is ConditionEnded);
        Assert.True(IsHidden(r.State, P1));

        // An ally beside it sees nothing that matters.
        var ally = Hide(Fight(e3: new GridPos(6, 1)), P1);
        Assert.True(IsHidden(Ok(ally, new EndTurnCommand(P1)).State, P1));
    }

    [Fact]
    public void Out_of_combat_the_turn_end_check_is_skipped()
    {
        var calm = Hide(Fight(e3: new GridPos(2, 1)) with { Combat = null, Step = ClockStep.TurnEnd, Phase = 6 }, P1);
        var (events, next) = Clock.TurnEnd(R, calm, P1);
        Assert.Empty(events);
        Assert.True(IsHidden(next, P1));
    }
}
