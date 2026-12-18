using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.ConditionFixtures;
using static Dungeon.Core.Tests.Fixtures;

namespace Dungeon.Core.Tests;

// The classes share their names with their namespaces, so name them explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// The M1-13a Task 3 fixtures, shaped like the M1 records (CO 18): an Incapacitated stand-in and a Stun implying it, the
/// fixed engine ids (<c>cond.hidden</c>, <c>cond.dodging</c>, <c>cond.grappled</c>, <c>cond.grappling</c>) the sweep and
/// the grapple link key on, a Surprised stand-in, the denial flags and Frightened's <c>fearMovement</c>.
/// </summary>
public static class DenialFixtures
{
    /// <summary>Minor, <c>turns:1</c>: flags <c>incapacitated</c>, <c>noReaction</c>, <c>noOwnMovement</c>; implied only.</summary>
    public const string Incapacitated = "test.deny.incapacitated";

    /// <summary>Hard, <c>turns:1</c>, denies both parts, implies <see cref="Incapacitated"/>, <c>autoFail.reflex</c>; valued to 2.</summary>
    public const string Stun = "test.deny.stun";

    /// <summary>Hard, <c>turns:1</c>, <c>engineState</c>, denies both parts, <c>noReaction</c> and <c>noOwnMovement</c>: implies nothing.</summary>
    public const string Surprised = "test.deny.surprised";

    /// <summary>Minor, <c>turns:3</c>, <c>noOwnMovement</c>.</summary>
    public const string Rooted = "test.deny.rooted";

    /// <summary>Minor, <c>turns:3</c>, <c>noReaction</c>.</summary>
    public const string Unready = "test.deny.unready";

    /// <summary>Minor, <c>turns:3</c>, <c>autoFail.reflex</c>.</summary>
    public const string Fumbling = "test.deny.fumbling";

    /// <summary>Minor, <c>turns:3</c>, <c>autoFail.will</c>.</summary>
    public const string Dull = "test.deny.dull";

    /// <summary>Minor, <c>turns:2</c>, <c>fearMovement</c>, <c>sourceTied</c>: Frightened's movement rule.</summary>
    public const string Fear = "test.deny.fear";

    /// <summary>An at-will curse: single, range 6, a reflex save, a flat 2 fire; effects <c>[Slow]</c>.</summary>
    public const string Curse = "test.deny.curse";

    /// <summary>The fixture records, as JSON objects.</summary>
    public static readonly ImmutableArray<string> Extra =
    [
        $$$"""{"id": "{{{Incapacitated}}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 1}], "modifiers": [{"target": "unit", "flag": "incapacitated"}, {"target": "unit", "flag": "noReaction"}, {"target": "unit", "flag": "noOwnMovement"}]}""",
        $$$"""{"id": "{{{Stun}}}", "polarity": "harmful", "tier": "hard", "denies": {"action": true, "bonus": true}, "intensity": {"kind": "valued", "valueCap": 2}, "duration": [{"turns": 1}], "implies": ["{{{Incapacitated}}}"], "modifiers": [{"target": "unit", "flag": "autoFail.reflex"}], "boss": {"downgrade": "{{{Daze}}}"}}""",
        $$$"""{"id": "{{{Surprised}}}", "polarity": "harmful", "tier": "hard", "tags": ["engineState"], "denies": {"action": true, "bonus": true}, "duration": [{"turns": 1}], "modifiers": [{"target": "unit", "flag": "noReaction"}, {"target": "unit", "flag": "noOwnMovement"}]}""",
        $$$"""{"id": "{{{Conditions.HiddenId}}}", "polarity": "beneficial", "duration": [{"turns": 3}]}""",
        $$$"""{"id": "{{{Conditions.DodgingId}}}", "polarity": "beneficial", "duration": [{"turns": 1}]}""",
        $$$"""{"id": "{{{Conditions.GrappledId}}}", "polarity": "harmful", "tier": "minor", "intensity": {"kind": "binary", "noRefresh": true}, "flags": {"combatOnly": true, "sourceTied": true}, "duration": [{"turns": 3}], "relations": [{"kind": "onApply", "apply": "{{{Conditions.GrapplingId}}}", "to": "source", "linked": true}]}""",
        $$$"""{"id": "{{{Conditions.GrapplingId}}}", "polarity": "beneficial"}""",
        $$$"""{"id": "{{{Rooted}}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 3}], "modifiers": [{"target": "unit", "flag": "noOwnMovement"}]}""",
        $$$"""{"id": "{{{Unready}}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 3}], "modifiers": [{"target": "unit", "flag": "noReaction"}]}""",
        $$$"""{"id": "{{{Fumbling}}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 3}], "modifiers": [{"target": "unit", "flag": "autoFail.reflex"}]}""",
        $$$"""{"id": "{{{Dull}}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 3}], "modifiers": [{"target": "unit", "flag": "autoFail.will"}]}""",
        $$$"""{"id": "{{{Fear}}}", "polarity": "harmful", "tier": "minor", "flags": {"sourceTied": true, "fearMovement": true}, "duration": [{"turns": 2}]}""",
    ];

    /// <summary>The fixture abilities: <see cref="Curse"/>.</summary>
    public static readonly ImmutableArray<AbilityDefinition> Abilities =
    [
        new(AbilityFixtures.File, Curse, AbilityKind.AtWill, new AbilityCost(CostKind.Action), null,
            new TargetSpec(TargetShape.Single, 6, 1, 0, false), new SaveResolve(Save.Reflex), [new DamagePart(DamageType.Fire, 0, 0, 2)], [new(Slow)], null),
    ];

    /// <summary>The rules: the condition fixtures and <see cref="Extra"/>, the ability fixtures, the wards and <see cref="Abilities"/>.</summary>
    public static readonly RulesContext Rules = RulesContext.Create(
        Load(EffectRecords, [.. Records, .. Extra]),
        pools: AbilityFixtures.PoolTable,
        abilities: [.. AbilityFixtures.Definitions, .. AbilityFixtures.Wards, .. Abilities]);

    /// <summary>The rules for <paramref name="conditions"/> (beside the fixtures), with <paramref name="abilities"/> and the ability fixtures.</summary>
    public static RulesContext Create(IEnumerable<string> effects, IEnumerable<string> conditions, params AbilityDefinition[] abilities) =>
        RulesContext.Create(
            Load([.. EffectRecords, .. effects], conditions),
            pools: AbilityFixtures.PoolTable,
            abilities: [.. AbilityFixtures.Definitions, .. AbilityFixtures.Wards, .. abilities]);
}

/// <summary>
/// M1-13a Task 3 (plan calls 5 and 6): the denial readers (<c>noReaction</c>, <c>noOwnMovement</c>,
/// <c>autoFail.&lt;save&gt;</c>, Frightened's movement rule), the Incapacitated sweep on gain (Review Focus 1) and the
/// load rules for incapacitating and implied-only records.
/// </summary>
public class IncapacitationTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId E3 = new(3);
    private static readonly UnitId E4 = new(4);

    private static readonly RulesContext R = DenialFixtures.Rules;

    private static readonly GridMap Open = GridMap.Parse(".......", ".......", ".......");

    // P1 (party) at `p1`, E3 at (6,2), E4 at `e4`; in combat (round 1, P1's Act phase) unless `combat` is false.
    private static GameState Fight(bool combat = true, GridMap? map = null, GridPos? p1 = null, GridPos? e4 = null)
    {
        var s = GameState.Create(
            map ?? Open,
            [
                new Unit(P1, p1 ?? new GridPos(2, 1), Faction.Party, [], Fixtures.Stats, FullHp),
                new Unit(E3, new GridPos(6, 2), Faction.Enemy, [], EnemyStats, 12),
                new Unit(E4, e4 ?? new GridPos(5, 1), Faction.Enemy, [], EnemyStats, 12),
            ],
            7,
            RunConfig.M1 with { RouteFloorCount = 3 },
            hero: P1);
        return combat ? s with { Floor = 3, Combat = new CombatState([P1, E3, E4], 0, 1), Step = ClockStep.Act, Phase = 5 } : s with { Floor = 3 };
    }

    private static GameState Insert(GameState s, string id, UnitId holder, UnitId? source, ConditionInsert? options = null) =>
        Conditions.Insert(R, s, id, holder, new EffectSource(source), options ?? ConditionInsert.None).Next;

    private static StepResult Move(GameState s, UnitId unit, Direction dir) => Engine.Apply(s, new MoveCommand(unit, dir), R);

    private static (ImmutableArray<GameEvent> Events, GameState Next, ConditionOutcome Outcome) Run(
        GameState s, string id, UnitId target, UnitId source, ConditionEntry entry = ConditionEntry.SkillAction, int? value = null)
    {
        var (events, next, outcome, _) = Conditions.Run(R, s, new ConditionApplication(id, target, new EffectSource(source), entry, Value: value));
        return (events, next, outcome);
    }

    private static long SeqOf(GameState s, string id, UnitId holder) => Assert.Single(s.Effects, e => e.EffectId == id && e.Holder == holder).Seq;

    // --- Denials (plan call 5) ---

    [Fact]
    public void noReaction_skips_the_unit_in_a_reaction_window()
    {
        var s = Fight();
        s = s with { Units = s.Units.SetItem(s.Units.IndexOf(s.FindUnit(E3)!), s.FindUnit(E3)! with { Abilities = [AbilityFixtures.SaveWard] }) };
        var setup = new ContestSetup(0, 10, RollMode.Normal);
        var roll = new D20Roll(RollMode.Normal, 5, null);

        // Without the flag the ward fires.
        Assert.Equal(AbilityFixtures.SaveWard, Reactions.Window(R, s, E3, ReactionTrigger.OwnSave, setup, roll, default).Fired.Id);

        // With it the window skips the unit: nothing fires, nothing is asked, nothing changes.
        var denied = Insert(s, DenialFixtures.Unready, E3, P1);
        var (fired, ask, after, next) = Reactions.Window(R, denied, E3, ReactionTrigger.OwnSave, setup, roll, default);
        Assert.Null(fired.Id);
        Assert.Null(ask);
        Assert.Equal(setup, after);
        Assert.Same(denied, next);
    }

    [Fact]
    public void noOwnMovement_refuses_a_move_MovementDenied_in_and_out_of_combat()
    {
        // In combat, on its own turn.
        var s = Insert(Fight(), DenialFixtures.Rooted, P1, E3);
        Assert.Equal(CommandError.MovementDenied, Move(s, P1, Direction.W).Error);

        // After NotYourTurn: E3 rooted, moving on P1's turn.
        Assert.Equal(CommandError.NotYourTurn, Move(Insert(Fight(), DenialFixtures.Rooted, E3, P1), E3, Direction.W).Error);

        // Before NoMovementLeft: the movement spent, still MovementDenied.
        var spent = s with { Units = s.Units.SetItem(0, s.Units[0] with { Budget = s.Units[0].Budget with { MovementUsed = 99 } }) };
        Assert.Equal(CommandError.MovementDenied, Move(spent, P1, Direction.W).Error);
        Assert.Equal(CommandError.NoMovementLeft, Move(spent with { Effects = [] }, P1, Direction.W).Error);

        // Out of combat the tick runs as a wait (final-review ruling F1; Out_of_combat_a_denied_move_waits_the_tick_out).
        var calm = Insert(Fight(combat: false), DenialFixtures.Rooted, P1, E3);
        var waited = Move(calm, P1, Direction.W);
        Assert.True(waited.Ok, waited.Error.ToString());
        Assert.Equal(new MoveDenied(P1, CommandError.MovementDenied), waited.Events[0]);
        Assert.True(Move(Fight(combat: false), P1, Direction.W).Ok);

        // A Surprised stand-in denies movement by its own flag too.
        Assert.Equal(CommandError.MovementDenied, Move(Run(Fight(), DenialFixtures.Surprised, P1, P1, ConditionEntry.EngineGrant).Next, P1, Direction.W).Error);
    }

    [Fact]
    public void An_ability_reflex_save_auto_fails_without_a_draw()
    {
        // The hero (1,1) curses E3 (2,1), which holds an always-on own-save ward.
        var s = AbilityFixtures.InCombat(
            GameState.Create(
                Open,
                [
                    AbilityFixtures.Party(1, 1, 1) with { Abilities = [DenialFixtures.Curse] },
                    AbilityFixtures.Foe(3, 2, 1) with { Abilities = [AbilityFixtures.SaveWard] },
                ],
                7,
                hero: P1),
            1, 3);
        var use = new UseAbilityCommand(P1, DenialFixtures.Curse, new UnitsTarget([E3]));

        // Without the flag: a d20 is drawn and the ward fires.
        var plain = Engine.Apply(s, use, R);
        Assert.True(plain.Ok, plain.Error.ToString());
        Assert.Single(plain.Events.OfType<SaveRolled>());
        Assert.Single(plain.Events.OfType<ReactionTaken>());
        Assert.NotEqual(s.Rng.Combat, plain.State.Rng.Combat);

        // With autoFail.reflex: no draw, no window, SaveAutoFailed, and the damage and effects land.
        var fumbling = Insert(s, DenialFixtures.Fumbling, E3, P1);
        var r = Engine.Apply(fumbling, use, R);
        Assert.True(r.Ok, r.Error.ToString());
        Assert.Equal(fumbling.Rng.Combat, r.State.Rng.Combat);
        Assert.Equal(new SaveAutoFailed(E3, Save.Reflex), Assert.Single(r.Events.OfType<SaveAutoFailed>()));
        Assert.DoesNotContain(r.Events, e => e is SaveRolled or ReactionTaken or DecisionRequested);
        Assert.False(r.State.FindUnit(E3)!.Budget.ReactionUsed);
        Assert.Equal(2, Assert.Single(r.Events.OfType<DamageDealt>()).Total);
        Assert.Contains(r.Events, e => e is ConditionApplied { ConditionId: Slow, Holder.Value: 3 });
        Assert.Contains(r.State.Effects, e => e.EffectId == Slow && e.Holder == E3);

        // The event order: the auto-fail stands where the roll would.
        int failed = r.Events.IndexOf(r.Events.OfType<SaveAutoFailed>().Single());
        Assert.IsType<TargetsLocked>(r.Events[failed - 1]);
        Assert.IsType<DamageRolled>(r.Events[failed + 1]);
    }

    [Fact]
    public void A_repeat_save_auto_fails_without_a_draw()
    {
        // E3 holds Held (saveEnds will, grace 1) and autoFail.will: at its turn end the repeat save fails undrawn.
        var s = Insert(Fight(), Held, E3, P1, new ConditionInsert(RecordedDifficulty: -1000));
        s = Insert(s, DenialFixtures.Dull, E3, P1);
        var end = s with { Phase = s.Phase + 2, Step = ClockStep.TurnEnd };
        var (events, next) = Clock.TurnEnd(R, end, E3);
        Assert.Equal(new SaveAutoFailed(E3, Save.Will), Assert.Single(events.OfType<SaveAutoFailed>()));
        Assert.DoesNotContain(events, e => e is SaveRolled);
        Assert.Equal(end.Rng.Combat, next.Rng.Combat);
        Assert.Contains(next.Effects, e => e.EffectId == Held && e.Holder == E3);

        // Without the flag the trivial save is drawn and passes.
        var drawn = Clock.TurnEnd(R, Insert(Fight(), Held, E3, P1, new ConditionInsert(RecordedDifficulty: -1000)) with { Phase = 7, Step = ClockStep.TurnEnd }, E3);
        Assert.True(Assert.Single(drawn.Events.OfType<SaveRolled>()).Result.Success);
    }

    [Fact]
    public void The_preview_shows_no_chance_to_save_an_auto_failed_save()
    {
        var s = AbilityFixtures.InCombat(
            GameState.Create(
                Open,
                [AbilityFixtures.Party(1, 1, 1) with { Abilities = [DenialFixtures.Curse] }, AbilityFixtures.Foe(3, 2, 1) with { Abilities = [] }],
                7,
                hero: P1),
            1, 3);
        var target = new UnitsTarget([E3]);
        var plain = Assert.Single(AbilityUse.Preview(R, s, P1, DenialFixtures.Curse, target).Targets);
        Assert.NotEqual(Rational.Of(1, 1), plain.Chance);

        var auto = Assert.Single(AbilityUse.Preview(R, Insert(s, DenialFixtures.Fumbling, E3, P1), P1, DenialFixtures.Curse, target).Targets);
        Assert.Equal(ContestKind.Save, auto.Kind);
        Assert.Equal(Rational.Of(1, 1), auto.Chance);
        Assert.Equal(Rational.Of(2, 1), auto.ExpectedDamage);
    }

    [Fact]
    public void A_step_closer_to_a_seen_fear_source_is_refused_and_away_or_unseen_is_allowed()
    {
        // P1 (2,1) frightened by E4 (5,1), in sight.
        var s = Insert(Fight(), DenialFixtures.Fear, P1, E4);
        Assert.Equal(CommandError.MovingTowardFear, Move(s, P1, Direction.E).Error);
        Assert.Equal(CommandError.MovingTowardFear, Move(s, P1, Direction.NE).Error);
        Assert.True(Move(s, P1, Direction.W).Ok);

        // Sideways keeps the distance (3): allowed.
        Assert.True(Move(s, P1, Direction.N).Ok);

        // A wall between them: out of sight, closer is allowed.
        var walled = Insert(Fight(map: GridMap.Parse("....#..", "....#..", "....#..")), DenialFixtures.Fear, P1, E4);
        Assert.False(Sight.CanSee(walled.Map, new GridPos(2, 1), new GridPos(5, 1)));
        Assert.True(Move(walled, P1, Direction.E).Ok);

        // Out of combat the rule holds as well: the step is not taken, and the tick runs as a wait (final-review ruling F1).
        var calm = Move(Insert(Fight(combat: false), DenialFixtures.Fear, P1, E4), P1, Direction.E);
        Assert.True(calm.Ok, calm.Error.ToString());
        Assert.Equal(new MoveDenied(P1, CommandError.MovingTowardFear), calm.Events[0]);
        Assert.Equal(new GridPos(2, 1), calm.State.FindUnit(P1)!.Pos);

        // After MovementDenied.
        Assert.Equal(CommandError.MovementDenied, Move(Insert(s, DenialFixtures.Rooted, P1, E3), P1, Direction.E).Error);
    }

    [Fact]
    public void Out_of_combat_a_denied_move_waits_the_tick_out()
    {
        // Final-review ruling F1. P1 (2,1) frightened by E4 (5,1), in sight: a step toward it waits a tick where it stands.
        var s = Insert(Fight(combat: false), DenialFixtures.Fear, P1, E4);
        var r = Move(s, P1, Direction.E);
        Assert.True(r.Ok, r.Error.ToString());
        Assert.Equal<GameEvent>([new MoveDenied(P1, CommandError.MovingTowardFear), new TickAdvanced(s.Tick + 1)], r.Events.ToArray());
        Assert.Equal(new GridPos(2, 1), r.State.FindUnit(P1)!.Pos);
        Assert.Equal(s.Tick + 1, r.State.Tick);
        Assert.Equal(ClockStep.None, r.State.Step);
        Assert.Equal(s.Phase + 3, r.State.Phase);
        Assert.DoesNotContain(r.Events, e => e is UnitMoved);

        // The fear's clock ran: its two turns pass over two waits, then the step is taken.
        var second = Move(r.State, P1, Direction.E);
        Assert.Equal(new MoveDenied(P1, CommandError.MovingTowardFear), second.Events[0]);
        Assert.Contains(second.Events, e => e is ConditionEnded { ConditionId: DenialFixtures.Fear, Reason: ConditionEndReason.Expired });
        Assert.Equal(new UnitMoved(P1, new GridPos(2, 1), new GridPos(3, 1)), Move(second.State, P1, Direction.E).Events[0]);

        // A move that would be refused anyway (out of bounds) is still refused, the state returned as it was.
        var edge = Insert(Fight(combat: false, p1: new GridPos(0, 1)), DenialFixtures.Rooted, P1, E3);
        var refused = Move(edge, P1, Direction.W);
        Assert.Equal(CommandError.MovementDenied, refused.Error);
        Assert.Same(edge, refused.State);
        Assert.Empty(refused.Events);

        // In combat both stay refused, the state returned as it was.
        var fight = Insert(Fight(), DenialFixtures.Fear, P1, E4);
        var feared = Move(fight, P1, Direction.E);
        Assert.Equal(CommandError.MovingTowardFear, feared.Error);
        Assert.Same(fight, feared.State);
        var rooted = Insert(Fight(), DenialFixtures.Rooted, P1, E3);
        var denied = Move(rooted, P1, Direction.W);
        Assert.Equal(CommandError.MovementDenied, denied.Error);
        Assert.Same(rooted, denied.State);
    }

    // --- The Incapacitated sweep (plan call 6; Review Focus 1) ---

    [Fact]
    public void A_stun_ends_Hidden_Dodging_and_the_held_grapple_in_seq_order()
    {
        // E4 at (3,1) beside P1 (2,1): Hidden, then Dodging, then it grapples P1 (Grappling linked on E4).
        var s = Fight(e4: new GridPos(3, 1));
        s = Insert(s, Conditions.HiddenId, E4, E4);
        s = Insert(s, Conditions.DodgingId, E4, E4);
        s = Run(s, Conditions.GrappledId, P1, E4).Next;
        long hidden = SeqOf(s, Conditions.HiddenId, E4);
        long dodging = SeqOf(s, Conditions.DodgingId, E4);
        long grappled = SeqOf(s, Conditions.GrappledId, P1);
        long grappling = SeqOf(s, Conditions.GrapplingId, E4);
        long stun = s.NextEffectSeq;

        var (events, next, outcome) = Run(s, DenialFixtures.Stun, E4, P1);
        Assert.Equal(ConditionOutcomeKind.Applied, outcome.Kind);
        Assert.Equal(
            [
                new ConditionApplied(stun, DenialFixtures.Stun, E4, new EffectSource(P1), 1, true),
                new ConditionEnded(hidden, Conditions.HiddenId, E4, ConditionEndReason.Ended),
                new ConditionEnded(dodging, Conditions.DodgingId, E4, ConditionEndReason.Ended),
                new ConditionEnded(grappled, Conditions.GrappledId, P1, ConditionEndReason.Ended),
                new ConditionEnded(grappling, Conditions.GrapplingId, E4, ConditionEndReason.Ended),
            ],
            events.ToArray());
        Assert.Equal([DenialFixtures.Stun], next.Effects.Where(e => e.Holder == E4).Select(e => e.EffectId).ToArray());
        Assert.DoesNotContain(next.Effects, e => e.Holder == P1);
        Assert.True(Conditions.Incapacitated(R, next, E4));

        // A Stun on a Surprised unit is resisted AlreadyControlled, and its Hidden stays.
        var surprised = Run(Insert(Fight(), Conditions.HiddenId, E4, E4), DenialFixtures.Surprised, E4, E4, ConditionEntry.EngineGrant).Next;
        var (resisted, after, stopped) = Run(surprised, DenialFixtures.Stun, E4, P1);
        Assert.Equal(ConditionResistReason.AlreadyControlled, stopped.Reason);
        Assert.DoesNotContain(resisted, e => e is ConditionEnded);
        Assert.Contains(after.Effects, e => e.EffectId == Conditions.HiddenId);
    }

    [Fact]
    public void A_refreshed_stun_is_not_a_gain()
    {
        // E4 is stunned, then Hidden (inserted, not through the pipeline); a higher Stun replaces the held one (CO 6.3,
        // entering at stacking): the unit was already incapacitated, so Hidden stays.
        var s = Insert(Fight(), DenialFixtures.Stun, E4, P1);
        s = Insert(s, Conditions.HiddenId, E4, E4);
        var (events, next, outcome) = Run(s, DenialFixtures.Stun, E4, P1, ConditionEntry.EngineGrant, value: 2);
        Assert.Equal(ConditionOutcomeKind.Replaced, outcome.Kind);
        Assert.DoesNotContain(events, e => e is ConditionEnded);
        Assert.Contains(next.Effects, e => e.EffectId == Conditions.HiddenId && e.Holder == E4);
    }

    [Fact]
    public void Surprised_does_not_end_Hidden()
    {
        var s = Insert(Fight(), Conditions.HiddenId, E4, E4);
        s = Insert(s, Conditions.DodgingId, E4, E4);
        var (events, next, outcome) = Run(s, DenialFixtures.Surprised, E4, E4, ConditionEntry.EngineGrant);
        Assert.Equal(ConditionOutcomeKind.Applied, outcome.Kind);
        Assert.IsType<ConditionApplied>(Assert.Single(events));
        Assert.Contains(next.Effects, e => e.EffectId == Conditions.HiddenId);
        Assert.Contains(next.Effects, e => e.EffectId == Conditions.DodgingId);
        Assert.False(Conditions.Incapacitated(R, next, E4));
    }

    // --- Load rules (plan call 5) ---

    private static string StunLike(string denies) =>
        $$$"""{"id": "test.deny.bad", "polarity": "harmful", "tier": "hard"{{{denies}}}, "duration": [{"turns": 1}], "implies": ["{{{DenialFixtures.Incapacitated}}}"], "boss": {"downgrade": "{{{Daze}}}"}}""";

    [Fact]
    public void A_record_implying_incapacitated_must_deny_action_and_bonus()
    {
        var none = Assert.Throws<ContentLoadException>(() => DenialFixtures.Create([], [StunLike(""), .. Records, .. DenialFixtures.Extra]));
        Assert.Equal("$.conditions[0].denies", none.Field);
        var one = Assert.Throws<ContentLoadException>(() => DenialFixtures.Create([], [StunLike(""", "denies": {"action": true}"""), .. Records, .. DenialFixtures.Extra]));
        Assert.Equal("$.conditions[0].denies", one.Field);

        // Implying a record without the flag asks nothing (Freeze implies Incap), and the good shape loads.
        _ = DenialFixtures.Create([], [StunLike(""", "denies": {"action": true, "bonus": true}"""), .. Records, .. DenialFixtures.Extra]);
    }

    [Fact]
    public void An_implied_only_record_cannot_be_applied_by_an_ability_or_trigger()
    {
        string incap = DenialFixtures.Incapacitated;

        // An ability's effects.
        var ability = new AbilityDefinition(AbilityFixtures.File, "test.deny.zap", AbilityKind.AtWill, new AbilityCost(CostKind.Action), null,
            new TargetSpec(TargetShape.Single, 6, 1, 0, false), null, [], [new(incap)], null);
        var byAbility = Assert.Throws<ContentLoadException>(() => DenialFixtures.Create([], [.. Records, .. DenialFixtures.Extra], ability));
        Assert.Equal("$.abilities[test.deny.zap].effects[0]", byAbility.Field);

        // A trigger's applyEffect, on a plain effect and on a condition.
        string trait = $$$"""{"id": "test.deny.trap", "kind": "trait", "triggers": [{"on": "unitMoved", "scope": "any", "do": [{"applyEffect": "{{{incap}}}", "to": "subject"}]}]}""";
        var byTrait = Assert.Throws<ContentLoadException>(() => DenialFixtures.Create([trait], [.. Records, .. DenialFixtures.Extra]));
        Assert.Equal("$.effects[2].triggers[0].do[0].applyEffect", byTrait.Field);
        string watch = $$$"""{"id": "test.deny.watch", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 3}], "triggers": [{"on": "unitMoved", "scope": "any", "do": [{"applyEffect": "{{{incap}}}", "to": "holder"}]}]}""";
        Assert.Equal("$.conditions[0].triggers[0].do[0].applyEffect", Assert.Throws<ContentLoadException>(() => DenialFixtures.Create([], [watch, .. Records, .. DenialFixtures.Extra])).Field);

        // A relation: onApply and onEnd.
        string onApply = $$$"""{"id": "test.deny.rel", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 3}], "relations": [{"kind": "onApply", "apply": "{{{incap}}}"}]}""";
        Assert.Equal("$.conditions[0].relations[0].apply", Assert.Throws<ContentLoadException>(() => DenialFixtures.Create([], [onApply, .. Records, .. DenialFixtures.Extra])).Field);
        string onEnd = $$$"""{"id": "test.deny.rel", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 3}], "relations": [{"kind": "onEnd", "except": ["cancelled"], "apply": "{{{incap}}}"}]}""";
        Assert.Equal("$.conditions[0].relations[0].apply", Assert.Throws<ContentLoadException>(() => DenialFixtures.Create([], [onEnd, .. Records, .. DenialFixtures.Extra])).Field);

        // A when gate on an implied record's modifier is refused (first-implier dedupe would decide it).
        string gated = $$$"""{"id": "{{{incap}}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 1}], "modifiers": [{"target": "attackRoll", "rollMode": "disadvantage", "when": "adjacent"}, {"target": "unit", "flag": "incapacitated"}]}""";
        Assert.Equal(
            "$.conditions[0].modifiers[0].when",
            Assert.Throws<ContentLoadException>(() => DenialFixtures.Create([], [gated, .. Records, .. DenialFixtures.Extra.Skip(1)])).Field);
    }
}
