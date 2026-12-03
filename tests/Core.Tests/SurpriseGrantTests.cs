using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Xunit;
using static Dungeon.Core.Tests.ConditionFixtures;

namespace Dungeon.Core.Tests;

// The classes share their names with their namespaces, so name them explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// M1-13a Task 8 (plan call 12; M1-10 rulings record 5 step 3 and 6.3): the Surprised grant at combat start's step 3,
/// after the combat-start condition step and before step 4 and initiative. Its messages are held after
/// <see cref="CombatStarted"/>, it draws nothing, a unit already under control is resisted, it ends at its holder's first
/// turn end with Steeled, and an empty set changes nothing (Review Focus 5).
/// </summary>
public class SurpriseGrantTests
{
    private static readonly UnitId U1 = new(1);
    private static readonly UnitId U2 = new(2);
    private static readonly UnitId U3 = new(3);
    private static readonly UnitId U4 = new(4);

    /// <summary>A trait whose <c>combatStarted</c> trigger (scope any) gives its holder <see cref="Slow"/> (a minor).</summary>
    private const string Rally = "test.sg.rally";

    /// <summary>Plan call 12's record, verbatim (Task 9 ships it in <c>conditions.json</c>).</summary>
    private static readonly string SurprisedRecord =
        $$$"""{"id": "{{{Conditions.SurprisedId}}}", "polarity": "harmful", "tier": "hard", "tags": ["engineState"], "denies": {"action": true, "bonus": true}, "flags": {"combatOnly": true, "combatStartEnds": true}, "duration": [{"turns": 1}], "modifiers": [{"target": "unit", "flag": "noReaction"}, {"target": "unit", "flag": "noOwnMovement"}]}""";

    private static readonly RulesContext R = RulesContext.Create(
        Load(
            [.. EffectRecords, $$"""{"id": "{{Rally}}", "kind": "trait", "triggers": [{"on": "combatStarted", "scope": "any", "do": [{"applyEffect": "{{Slow}}", "to": "holder"}]}]}"""],
            [.. Records, SurprisedRecord]),
        pools: AbilityFixtures.PoolTable,
        abilities: [.. AbilityFixtures.Definitions, .. AbilityFixtures.Wards]);

    private static readonly GridMap Open = GridMap.Parse(".......", ".......", ".......");

    // Out of combat, all on row 1: party U1 (the hero) at (1,1) and U2 at (0,1), enemies U3 at (2,1) and U4 at (5,1).
    private static GameState Calm(ulong seed = 7, int u3Hp = 12) =>
        GameState.Create(
            Open,
            [AbilityFixtures.Party(1, 1, 1), AbilityFixtures.Party(2, 0, 1), AbilityFixtures.Foe(3, 2, 1, u3Hp), AbilityFixtures.Foe(4, 5, 1)],
            seed,
            hero: U1);

    private static GameState Insert(GameState s, string id, UnitId holder, UnitId? source) =>
        Conditions.Insert(R, s, id, holder, new EffectSource(source), ConditionInsert.None).Next;

    private static bool Holds(GameState s, string id, UnitId holder) => s.Effects.Any(e => e.EffectId == id && e.Holder == holder);

    private static long Seq(GameState s, string id, UnitId holder) =>
        Assert.Single(s.Effects, e => e.EffectId == id && e.Holder == holder).Seq;

    private static ImmutableArray<UnitId> All => [U1, U2, U3, U4];

    // Combat start with `surprised`, then round 1's first turn.
    private static (ImmutableArray<GameEvent> Events, GameState Next) Start(GameState s, ImmutableArray<UnitId> surprised)
    {
        var (begun, held) = Turns.BeginCombat(R, s, surprised);
        var (round1, next) = Turns.BeginRound1(R, held);
        return ([.. begun, .. round1], next);
    }

    // The hard-like instances (hard, marked hard, or engineState) of a state, as (seq, id, holder).
    private static (long, string, int)[] HardLike(GameState s) =>
        [.. s.Effects
            .Where(e => e.Condition is not null)
            .Where(e =>
            {
                var (d, c) = Conditions.Read(R, e);
                return Guards.IsHardLike(d, c) || d.HasTag(Conditions.EngineStateTag);
            })
            .Select(e => (e.Seq, e.EffectId, e.Holder.Value))];

    // An event as text: a CombatStarted by its order (the record compares its array by reference).
    private static string Show(GameEvent e) => e is CombatStarted c ? "CombatStarted " + string.Join(", ", c.Order) : e.ToString()!;

    // The condition instances as text (their terms compared by content).
    private static string[] Instances(GameState s) =>
        [.. s.Effects.Select(e => $"{e} {string.Join(", ", e.Condition?.Terms ?? [])}")];

    [Fact]
    public void Surprised_is_granted_before_initiative_and_draws_nothing_extra()
    {
        var plain = Turns.BeginCombat(R, Calm());
        var (events, next) = Turns.BeginCombat(R, Calm(), [U3, U4]);

        Assert.True(Holds(next, Conditions.SurprisedId, U3));
        Assert.True(Holds(next, Conditions.SurprisedId, U4));
        Assert.False(Holds(next, Conditions.SurprisedId, U1));

        // The same initiative roll and dice: the grant draws nothing and advances no phase.
        Assert.Equal(Show(plain.Events[0]), Show(events[0]));
        Assert.Equal(plain.Next.Rng, next.Rng);
        Assert.Equal(plain.Next.Phase, next.Phase);
        Assert.Equal(plain.Next.Combat!.Order.AsEnumerable(), next.Combat!.Order);
        Assert.Equal(Calm().Rng, Turns.CombatStartView(R, Calm(), [U3, U4]).Rng);

        // Granted on the step-4 state before round 1: applied at combat start's phase, from itself, not own-turn.
        var state = Assert.Single(next.Effects, e => e.EffectId == Conditions.SurprisedId && e.Holder == U3);
        Assert.Equal(new EffectSource(U3), state.Source);
        Assert.Equal(Calm().Phase, state.Condition!.AppliedPhase);
        Assert.False(state.Condition.OwnTurn);
        Assert.True(next.Combat!.BeforeRound1);
    }

    [Fact]
    public void A_grant_inside_an_Act_step_is_still_not_own_turn()
    {
        // BeginCombat leaves the clock's step as given; even from an Act step the grant is outside any own-turn window.
        var s = Calm() with { Step = ClockStep.Act };
        var (_, next) = Turns.BeginCombat(R, s, [U1]);

        Assert.False(Assert.Single(next.Effects, e => e.EffectId == Conditions.SurprisedId).Condition!.OwnTurn);
        Assert.Equal(ClockStep.Act, next.Step);
    }

    [Fact]
    public void Its_messages_are_held_and_follow_CombatStarted()
    {
        // One unit: its step-2 end, then its grant, then round 1's TurnStarted.
        var one = Insert(Calm(), Asleep, U3, U1);
        long asleep = Seq(one, Asleep, U3);
        var (events, next) = Start(one, [U3]);
        long surprised = Seq(next, Conditions.SurprisedId, U3);
        Assert.Equal<GameEvent>(
            [
                new ConditionEnded(asleep, Asleep, U3, ConditionEndReason.CombatStart),
                new ConditionApplied(surprised, Conditions.SurprisedId, U3, new EffectSource(U3), 1, true),
            ],
            events.Skip(1).Take(2).ToArray());
        Assert.Equal([typeof(CombatStarted), typeof(ConditionEnded), typeof(ConditionApplied), typeof(TurnStarted)], events.Select(e => e.GetType()).ToArray());

        // Across units: by holder, then seq; a resist sorts where its grant would have (U2 holds a hard Stun).
        var s = Insert(Calm(), Asleep, U4, U1);
        long a4 = Seq(s, Asleep, U4);
        s = Insert(s, Asleep, U1, U3);
        long a1 = Seq(s, Asleep, U1);
        s = Insert(s, Stun, U2, U3);
        s = Insert(s, Asleep, U2, U3);
        long a2 = Seq(s, Asleep, U2);
        var (begun, after) = Turns.BeginCombat(R, s, [U4, U2, U1]);

        Assert.Equal<GameEvent>(
            [
                new ConditionEnded(a1, Asleep, U1, ConditionEndReason.CombatStart),
                new ConditionApplied(Seq(after, Conditions.SurprisedId, U1), Conditions.SurprisedId, U1, new EffectSource(U1), 1, true),
                new ConditionEnded(a2, Asleep, U2, ConditionEndReason.CombatStart),
                new ConditionResisted(Conditions.SurprisedId, U2, new EffectSource(U2), ConditionResistReason.AlreadyControlled),
                new ConditionEnded(a4, Asleep, U4, ConditionEndReason.CombatStart),
                new ConditionApplied(Seq(after, Conditions.SurprisedId, U4), Conditions.SurprisedId, U4, new EffectSource(U4), 1, true),
            ],
            begun.Skip(1).ToArray());
        Assert.IsType<CombatStarted>(begun[0]);
    }

    [Fact]
    public void SortHeld_keys_a_resist_by_its_holder_and_seq()
    {
        var applied = new ConditionApplied(3, Slow, U1, new EffectSource(U3), 1, true);
        var resisted = new ConditionResisted(Conditions.SurprisedId, U1, new EffectSource(U1), ConditionResistReason.AlreadyControlled);
        var ended = new ConditionEnded(7, Slow, U1, ConditionEndReason.CombatStart);
        var other = new ConditionEnded(1, Slow, U2, ConditionEndReason.CombatStart);

        Assert.Equal<GameEvent>(
            [applied, resisted, ended, other],
            Conditions.SortHeld(ImmutableArray.Create(new Conditions.HeldEntry(other), new Conditions.HeldEntry(ended), new Conditions.HeldEntry(resisted, 5), new Conditions.HeldEntry(applied))).ToArray());

        // A resist needs its key; any other message is refused, as before.
        Assert.Throws<ArgumentException>(() => Conditions.SortHeld(ImmutableArray.Create(new Conditions.HeldEntry(resisted))));
        Assert.Throws<ArgumentException>(() => Conditions.SortHeld(ImmutableArray.Create<GameEvent>(resisted)));
        Assert.Throws<ArgumentException>(() => Conditions.SortHeld(ImmutableArray.Create<GameEvent>(new TurnStarted(U1, 1))));
    }

    [Fact]
    public void Nothing_after_step_3_adds_a_hard_condition()
    {
        // M1-10 record 6.3: "nothing later in combat start adds a hard condition". U1's combatStarted trigger gives it a
        // minor (a hard one is refused at load, M1-12a ruling 4); U4 already holds a hard Stun.
        var s = Effects.Apply(Calm(), Rally, U1, new EffectSource(U1));
        s = Insert(s, Stun, U4, U1);
        var view = Turns.CombatStartView(R, s, [U3]);

        // Combat start with the set, dispatched as an opener's is.
        int firings = 0;
        var (begun, started) = Turns.BeginCombat(R, s, [U3]);
        var (dispatched, _) = TriggerDispatch.Run(R, started, begun, ref firings);
        Assert.True(Holds(dispatched, Slow, U1));
        Assert.Equal(HardLike(view), HardLike(started));
        Assert.Equal(HardLike(view), HardLike(dispatched));
        Assert.Equal(2, HardLike(view).Length);

        // The opener path itself (no surprised set until M1-35).
        var r = Engine.Apply(s, new UseAbilityCommand(U1, AbilityFixtures.Sure, new UnitsTarget([U3])), R);
        Assert.True(r.Ok, r.Error.ToString());
        Assert.True(Holds(r.State, Slow, U1));
        Assert.Equal(HardLike(Turns.CombatStartView(R, s)), HardLike(r.State));
    }

    [Fact]
    public void Surprised_denies_action_bonus_movement_and_reactions()
    {
        var (events, s) = Start(Calm(), All);
        var current = s.Combat!.CurrentUnit;
        Assert.IsType<TurnStarted>(events[^1]);

        var other = current == U1 ? U2 : U1;
        Assert.Equal(CommandError.MovementDenied, Engine.Apply(s, new MoveCommand(current, Direction.N), R).Error);
        Assert.Equal(CommandError.ActionDenied, Engine.Apply(s, new UseAbilityCommand(current, AbilityFixtures.Sure, new UnitsTarget([other])), R).Error);
        Assert.Equal(CommandError.BonusActionDenied, Engine.Apply(s, new UseAbilityCommand(current, AbilityFixtures.Jab, new UnitsTarget([other])), R).Error);
        Assert.All(All, u => Assert.True(Conditions.HasFlag(R, s, u, Conditions.NoReactionFlag)));
        Assert.All(All, u => Assert.True(Conditions.HasFlag(R, s, u, Conditions.NoOwnMovementFlag)));
    }

    [Fact]
    public void It_ends_at_its_first_turn_end_and_grants_Steeled()
    {
        var (_, s) = Start(Calm(), All);
        var current = s.Combat!.CurrentUnit;
        long seq = Seq(s, Conditions.SurprisedId, current);

        var r = Engine.Apply(s, new EndTurnCommand(current), R);
        Assert.True(r.Ok, r.Error.ToString());

        var ended = Assert.Single(r.Events.OfType<ConditionEnded>(), e => e.ConditionId == Conditions.SurprisedId);
        Assert.Equal(new ConditionEnded(seq, Conditions.SurprisedId, current, ConditionEndReason.Expired), ended);
        var steeled = Assert.Single(r.Events.OfType<ConditionApplied>(), e => e.ConditionId == Conditions.SteeledId);
        Assert.Equal(current, steeled.Holder);
        Assert.True(r.Events.IndexOf(ended) < r.Events.IndexOf(steeled));
        Assert.True(Holds(r.State, Conditions.SteeledId, current));
        Assert.False(Holds(r.State, Conditions.SurprisedId, current));

        // The others keep theirs until their own first turn ends.
        Assert.All(All.Where(u => u != current), u => Assert.True(Holds(r.State, Conditions.SurprisedId, u)));
    }

    [Fact]
    public void It_never_costs_a_turn_start()
    {
        // CO 20.2: Surprised (engineState) is skipped by the lost-turn check, so no turn start is lost and the per-fight
        // count stays 0 through each unit's first turn.
        var (events, s) = Start(Calm(), All);
        var all = events.ToList();
        for (int i = 0; i < All.Length; i++)
        {
            var r = Engine.Apply(s, new EndTurnCommand(s.Combat!.CurrentUnit), R);
            Assert.True(r.Ok, r.Error.ToString());
            all.AddRange(r.Events);
            s = r.State;
        }

        Assert.DoesNotContain(all, e => e is TurnStartLost);
        Assert.Equal(All.Length + 1, all.Count(e => e is TurnStarted));
        Assert.All(s.Units, u => Assert.Equal(0, u.HardTurnsLostThisFight));
        Assert.DoesNotContain(s.Effects, e => e.EffectId == Conditions.SurprisedId);
    }

    [Fact]
    public void A_stun_on_a_Surprised_unit_is_resisted_AlreadyControlled()
    {
        var (_, s) = Turns.BeginCombat(R, Calm(), [U3]);
        var (events, next, outcome, _) = Conditions.Run(R, s, new ConditionApplication(Stun, U3, new EffectSource(U1), ConditionEntry.SkillAction));

        Assert.Equal(ConditionOutcomeKind.Resisted, outcome.Kind);
        Assert.Equal(ConditionResistReason.AlreadyControlled, outcome.Reason);
        Assert.Equal([new ConditionResisted(Stun, U3, new EffectSource(U1), ConditionResistReason.AlreadyControlled)], events.ToArray());
        Assert.False(Holds(next, Stun, U3));
    }

    [Fact]
    public void A_unit_already_under_hard_control_is_resisted_and_not_granted()
    {
        var s = Insert(Calm(), Stun, U3, U1);
        var (events, next) = Turns.BeginCombat(R, s, [U3, U3, new UnitId(9)]);

        Assert.Equal<GameEvent>(
            [new ConditionResisted(Conditions.SurprisedId, U3, new EffectSource(U3), ConditionResistReason.AlreadyControlled)],
            events.Skip(1).ToArray());
        Assert.False(Holds(next, Conditions.SurprisedId, U3));
        Assert.True(Holds(next, Stun, U3));
    }

    [Fact]
    public void Duplicates_and_absent_units_are_skipped_and_a_missing_record_is_a_content_error()
    {
        var (events, next) = Turns.BeginCombat(R, Calm(), [U4, new UnitId(9), U4]);
        Assert.Single(events.OfType<ConditionApplied>());
        Assert.Single(next.Effects, e => e.EffectId == Conditions.SurprisedId && e.Holder == U4);

        // ConditionFixtures.Rules holds no cond.surprised: a non-empty set throws, an empty one does not.
        Assert.Throws<InvalidOperationException>(() => Turns.BeginCombat(ConditionFixtures.Rules, Calm(), [U1]));
        Assert.Throws<InvalidOperationException>(() => Turns.CombatStartView(ConditionFixtures.Rules, Calm(), [U1]));
        Turns.BeginCombat(ConditionFixtures.Rules, Calm(), []);
    }

    [Fact]
    public void The_opener_view_holds_Surprised()
    {
        var s = Insert(Calm(), Asleep, U3, U1);
        var view = Turns.CombatStartView(R, s, [U3]);
        var (_, begun) = Turns.BeginCombat(R, s, [U3]);

        Assert.Null(view.Combat);
        Assert.True(Holds(view, Conditions.SurprisedId, U3));
        Assert.False(Holds(view, Asleep, U3));
        Assert.Equal(Instances(begun), Instances(view));
        Assert.Equal(s.Rng, view.Rng);
        Assert.True(Conditions.HasFlag(R, view, U3, Conditions.NoReactionFlag));
    }

    [Fact]
    public void An_opener_that_wins_ends_it_CombatEnd()
    {
        // U2 is surprised; with U4 gone, U3 is the only enemy, and U1's opener kills it. The steps are driven by hand
        // because no command passes a surprised set until M1-35, which should replace this with an Engine.Apply version.
        var s = Calm(u3Hp: 1);
        s = s with { Units = s.Units.RemoveAll(u => u.Id == U4) };
        int firings = 0;
        var (begun, started) = Turns.BeginCombat(R, s, [U2]);
        var (dispatched, _) = TriggerDispatch.Run(R, started, begun, ref firings);
        long seq = Seq(dispatched, Conditions.SurprisedId, U2);
        var (_, used) = Resolution.Use(R, dispatched, U1, R.Ability(AbilityFixtures.Sure), new UnitsTarget([U3]), opener: true);
        Assert.Null(used.FindUnit(U3));

        var (events, next) = CombatEnd.EndIfWon(R, used);

        var steeled = Assert.Single(events.OfType<ConditionApplied>()).Seq;
        Assert.Equal<GameEvent>(
            [
                new ConditionEnded(seq, Conditions.SurprisedId, U2, ConditionEndReason.CombatEnd),
                new ConditionApplied(steeled, Conditions.SteeledId, U2, new EffectSource(U2), 1, true),
                new ConditionEnded(steeled, Conditions.SteeledId, U2, ConditionEndReason.CombatEnd),
                new CombatEnded(CombatEndReason.Win),
            ],
            events.ToArray());
        Assert.DoesNotContain(next.Effects, e => e.Holder == U2);
    }

    [Fact]
    public void An_empty_set_changes_nothing()
    {
        // Review Focus 5: no set, the default and an empty one give the same events and state as before.
        var s = Insert(Insert(Calm(), Asleep, U3, U1), Stun, U4, U1);
        var plain = Turns.BeginCombat(R, s);
        var empty = Turns.BeginCombat(R, s, []);
        var dflt = Turns.BeginCombat(R, s, default);

        Assert.Equal(plain.Events.Select(Show), empty.Events.Select(Show));
        Assert.Equal(plain.Events.Select(Show), dflt.Events.Select(Show));
        Assert.Equal(StateDigest.Of(plain.Next), StateDigest.Of(empty.Next));
        Assert.Equal(StateDigest.Of(Turns.CombatStartView(R, s)), StateDigest.Of(Turns.CombatStartView(R, s, [])));
        Assert.Equal(StateDigest.Of(Turns.StartCombat(R, s).Next), StateDigest.Of(Start(s, []).Next));
    }
}
