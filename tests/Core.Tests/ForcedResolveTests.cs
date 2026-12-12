using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.AbilityFixtures;

namespace Dungeon.Core.Tests;

// The classes share their names with their namespaces, so name them explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// M1-13b Task 8 (plan call 8; CO 10.1, 20.2; D-09; Review Focus 2 and 3): forced movement resolves in
/// <c>Resolution.Land</c> after the damage and before the effects. Events: <see cref="UnitMoved"/> per square, the
/// separation check once, <see cref="ForcedMoved"/>, and on a collision <see cref="Collided"/> then a flat 2 bludgeoning
/// to the moved unit, then to the struck unit while the run goes on. Forced movement leaves movement used unchanged, raises
/// no shrine boon, and a push of a foe is harmful for Hidden.
/// </summary>
public class ForcedResolveTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId P2 = new(2);
    private static readonly UnitId E3 = new(3);
    private static readonly UnitId E4 = new(4);

    /// <summary>Push 3 (not verb-sourced): single, range 1, no roll, no damage.</summary>
    private const string Shove = "test.forced.shove";

    /// <summary>Push 2 (not verb-sourced): single, range 1, no roll, no damage.</summary>
    private const string ShoveTwo = "test.forced.shove_two";

    /// <summary>Push 3, verb-sourced: single, range 1, no roll, no damage.</summary>
    private const string VerbShove = "test.forced.verb_shove";

    /// <summary>Shift 2: single, range 1, no roll, no damage.</summary>
    private const string ShiftIt = "test.forced.shift";

    /// <summary>Push 2 on a failed reflex save: single, range 1, no damage.</summary>
    private const string SaveShove = "test.forced.save_shove";

    /// <summary>Push 3 then the condition <c>Slow</c>: single, range 1, no roll, no damage.</summary>
    private const string ShoveSlow = "test.forced.shove_slow";

    /// <summary>Push 1 then the <c>unitMoved</c> charge token: single, range 1, no roll, no damage.</summary>
    private const string ShoveToken = "test.forced.shove_token";

    /// <summary>A two-target strike that pushes 1: single, range 1, up to 2 units, a Strength attack, a flat 1 bludgeoning.</summary>
    private const string TwoShove = "test.forced.two_shove";

    /// <summary>Armour class +50: every attack misses but a natural 20.</summary>
    private const string Armoured = "test.forced.armoured";

    private static readonly ImmutableArray<string> Mine = [Shove, ShoveTwo, VerbShove, ShiftIt, SaveShove, ShoveSlow, ShoveToken, TwoShove];

    private static AbilityDefinition Forced(string id, ResolveSpec? resolve, ImmutableArray<AbilityEffect> effects, int count, params ForcedPart[] parts) =>
        new(AbilityFixtures.File, id, AbilityKind.AtWill, new AbilityCost(CostKind.Action), null,
            new TargetSpec(TargetShape.Single, 1, count, 0, false), resolve,
            resolve is AttackResolve ? ImmutableArray.Create(new DamagePart(DamageType.Bludgeoning, 0, 0, 1)) : ImmutableArray<DamagePart>.Empty,
            effects, null)
        {
            ForcedMovement = [.. parts],
        };

    private static readonly RulesContext R = DenialFixtures.Create(
        [
            ContestKit.Def(Exposed, "condition", ContestKit.Add("armourClass", -50)),
            ContestKit.Def(Nimble, "condition", ContestKit.Add("reflex", 50)),
            ContestKit.Def(Clumsy, "condition", ContestKit.Add("reflex", -50)),
            ContestKit.Def(Armoured, "condition", ContestKit.Add("armourClass", 50)),
        ],
        [.. ConditionFixtures.Records, .. DenialFixtures.Extra],
        Reaction(AskWard, ReactionTrigger.AttackRoll, null),
        Forced(Shove, null, [], 1, new ForcedPart(ForcedKind.Push, 3, false)),
        Forced(ShoveTwo, null, [], 1, new ForcedPart(ForcedKind.Push, 2, false)),
        Forced(VerbShove, null, [], 1, new ForcedPart(ForcedKind.Push, 3, true)),
        Forced(ShiftIt, null, [], 1, new ForcedPart(ForcedKind.Shift, 2, false)),
        Forced(SaveShove, new SaveResolve(Save.Reflex), [], 1, new ForcedPart(ForcedKind.Push, 2, false)),
        Forced(ShoveSlow, null, [new AbilityEffect(ConditionFixtures.Slow)], 1, new ForcedPart(ForcedKind.Push, 3, false)),
        Forced(ShoveToken, null, [new AbilityEffect(ConditionFixtures.Token)], 1, new ForcedPart(ForcedKind.Push, 1, false)),
        Forced(TwoShove, new AttackResolve(new AttackSpec(Ability.Strength, true)), [], 2, new ForcedPart(ForcedKind.Push, 1, false)));

    private static readonly ImmutableArray<string> Holding = [.. AllIds.Concat(Mine).OrderBy(id => id, StringComparer.Ordinal)];

    private static GridPos P(int x, int y) => new(x, y);

    private static GridMap Open(int w, int h) => GridMap.Parse([.. Enumerable.Repeat(new string('.', w), h)]);

    private static Unit PartyAt(int id, GridPos at, int hp = Fixtures.FullHp) => Party(id, at.X, at.Y, hp) with { Abilities = Holding };

    private static Unit FoeAt(int id, GridPos at, int hp = 12) => Foe(id, at.X, at.Y, hp) with { Abilities = Holding };

    // In round 1 of a fight, units in the given order, `first` holding the turn; P1 is the hero.
    private static GameState Fight(GridMap map, IEnumerable<Unit> units, UnitId first, ulong seed = 7)
    {
        var list = units.ToImmutableArray();
        var s = GameState.Create(map, list, seed, hero: P1);
        var order = list.Select(u => u.Id).ToImmutableArray();
        return s with { Combat = new CombatState(order, order.IndexOf(first), 1), Step = ClockStep.Act, Phase = 5 };
    }

    // P1 (party, hero) at (1,1) holding the turn, E3 (foe) at (2,1), E4 (foe) at `e4`, on `map` (7 by 3 open by default).
    private static GameState Line(GridPos e4, GridMap? map = null, int e3Hp = 12) =>
        Fight(map ?? Open(7, 3), [PartyAt(1, P(1, 1)), FoeAt(3, P(2, 1), e3Hp), FoeAt(4, e4)], P1);

    private static StepResult Ok(GameState s, Command c, RulesContext? rules = null)
    {
        var r = Engine.Apply(s, c, rules ?? R);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    private static UseAbilityCommand Use(UnitId user, string ability, params UnitId[] targets) => new(user, ability, new UnitsTarget([.. targets]));

    // The use's events from the first UnitMoved (or ForcedMoved) on.
    private static GameEvent[] FromMove(StepResult r) =>
        [.. r.Events.SkipWhile(e => e is not (UnitMoved or ForcedMoved))];

    private static GameState WithUnit(GameState s, UnitId id, Func<Unit, Unit> change)
    {
        var u = s.FindUnit(id)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), change(u)) };
    }

    // --- Stop-short and the collision values ---

    [Fact]
    public void M1_pushes_stop_before_hazard_squares()
    {
        // CO 20.2: the hazard at (4,1) stops the push of 3 after one square; a stop short is not stopped early.
        var rules = R.WithStopShortSquares([P(4, 1)]);
        var r = Ok(Line(P(6, 2)), Use(P1, Shove, E3), rules);
        Assert.Equal(
            [
                new UnitMoved(E3, P(2, 1), P(3, 1)),
                new ForcedMoved(P1, E3, ForcedKind.Push, P(2, 1), P(3, 1), 1, ForcedStop.StopShort, StopShortReason.Hazard),
                new AbilityResolved(P1, Shove),
            ],
            FromMove(r));
        Assert.Equal(P(3, 1), r.State.FindUnit(E3)!.Pos);
    }

    [Fact]
    public void A_collision_deals_exactly_the_D09_value()
    {
        // E3 pushed 3 east from (2,1) meets E4 on (4,1) after one square: both take a flat 2 (D-09).
        var s = Line(P(4, 1));
        long seq = s.NextEventSeq;
        var r = Ok(s, Use(P1, Shove, E3));
        Assert.Equal(
            [
                typeof(AbilityUsed), typeof(AbilityCostPaid), typeof(TargetsLocked), typeof(UnitMoved), typeof(ForcedMoved),
                typeof(Collided), typeof(DamageDealt), typeof(DamageDealt), typeof(AbilityResolved),
            ],
            r.Events.Select(e => e.GetType()).ToArray());
        Assert.Equal(
            [
                new UnitMoved(E3, P(2, 1), P(3, 1)),
                new ForcedMoved(P1, E3, ForcedKind.Push, P(2, 1), P(3, 1), 1, ForcedStop.Unit, null),
                new Collided(P1, E3, E4, P(3, 1), CollisionNumbers.Flat),
                new DamageDealt(seq, E3, 2, 10),
                new DamageDealt(seq + 1, E4, 2, 10),
                new AbilityResolved(P1, Shove),
            ],
            FromMove(r));
        Assert.Equal(2, CollisionNumbers.Flat);

        // A push of 0 squares into a wall collides too, with no struck unit: one damage event.
        var wall = Line(P(6, 2), GridMap.Parse(".......", "...#...", "......."));
        long wallSeq = wall.NextEventSeq;
        var w = Ok(wall, Use(P1, Shove, E3));
        Assert.Equal(
            [
                new ForcedMoved(P1, E3, ForcedKind.Push, P(2, 1), P(2, 1), 0, ForcedStop.Wall, null),
                new Collided(P1, E3, null, P(2, 1), 2),
                new DamageDealt(wallSeq, E3, 2, 10),
                new AbilityResolved(P1, Shove),
            ],
            FromMove(w));
    }

    [Fact]
    public void A_verb_only_push_and_a_shift_never_collide()
    {
        // A verb-only push into a wall stops early but deals nothing.
        var wall = Line(P(6, 2), GridMap.Parse(".......", "...#...", "......."));
        var verb = Ok(wall, Use(P1, VerbShove, E3));
        Assert.Equal(
            [
                new ForcedMoved(P1, E3, ForcedKind.Push, P(2, 1), P(2, 1), 0, ForcedStop.Wall, null),
                new AbilityResolved(P1, VerbShove),
            ],
            FromMove(verb));

        // A shift whose ring is crowded by units and walls never collides either.
        var crowded = Fight(
            GridMap.Parse(".....", ".#...", "....."),
            [PartyAt(1, P(1, 0)), FoeAt(3, P(2, 0)), FoeAt(4, P(2, 1))],
            P1);
        var shift = Ok(crowded, Use(P1, ShiftIt, E3));
        Assert.DoesNotContain(shift.Events, e => e is Collided or DamageDealt);
        Assert.Equal(ForcedKind.Shift, Assert.Single(shift.Events.OfType<ForcedMoved>()).Kind);
    }

    [Fact]
    public void A_collision_draws_nothing_and_is_not_a_hit()
    {
        var s = Line(P(4, 1));
        var r = Ok(s, Use(P1, Shove, E3));
        Assert.Contains(r.Events, e => e is Collided);
        Assert.Equal(s.Rng, r.State.Rng);
        Assert.DoesNotContain(r.Events, e => e is DamageRolled or AttackRolled);

        // The roll itself: one bludgeoning part, flat 2, no dice, no crit.
        var roll = ForcedMovement.CollisionRoll();
        var part = Assert.Single(roll.Parts);
        Assert.Equal(new DamagePart(DamageType.Bludgeoning, 0, 0, 2), part.Part);
        Assert.Empty(part.Faces);
        Assert.Equal(2, part.Raw);
        Assert.False(roll.Crit);
    }

    // --- The opener rule (final review F1; CO's opener: a use that affects a unit of another faction) ---

    // Out of combat: P1 (hero) at (1,1), its ally P2 at (2,1), and `third` placed by the caller.
    private static GameState Peace(Unit third, GridMap? map = null) =>
        GameState.Create(map ?? Open(7, 3), [PartyAt(1, P(1, 1)), PartyAt(2, P(2, 1)), third], 7, hero: P1);

    [Fact]
    public void An_out_of_combat_push_of_an_ally_into_a_foe_opens_combat()
    {
        // P2 pushed 3 east meets E3 on (4,1) after one square: the collision affects E3, so the use is an opener.
        var s = Peace(FoeAt(3, P(4, 1)));
        Assert.True(AbilityUse.Opens(R, s, P1, Shove, new UnitsTarget([P2])));
        var r = Ok(s, Use(P1, Shove, P2));
        Assert.True(r.State.CombatActive);
        int started = r.Events.IndexOf(r.Events.OfType<CombatStarted>().Single());
        int collided = r.Events.IndexOf(r.Events.OfType<Collided>().Single());
        Assert.True(started >= 0 && started < collided);
        Assert.Equal(new Collided(P1, P2, E3, P(3, 1), CollisionNumbers.Flat), r.Events[collided]);
        Assert.Equal(10, r.State.FindUnit(E3)!.Hp);

        // It resolves as the first act, before any turn, and charges the user's round-1 action like any opener.
        int firstTurn = r.Events.ToList().FindIndex(e => e is TurnStarted);
        Assert.True(firstTurn < 0 || firstTurn > r.Events.IndexOf(r.Events.OfType<AbilityResolved>().Single()));
        Assert.Equal(1, r.State.FindUnit(P1)!.Budget.ActionsUsed);
    }

    [Fact]
    public void An_out_of_combat_verb_only_push_of_an_ally_into_a_foe_opens_nothing()
    {
        // A verb-only push stops at the foe (Struck is set) but does not collide, so the foe is not affected.
        var s = Peace(FoeAt(3, P(4, 1)));
        Assert.False(AbilityUse.Opens(R, s, P1, VerbShove, new UnitsTarget([P2])));
        var r = Ok(s, Use(P1, VerbShove, P2));
        Assert.False(r.State.CombatActive);
        Assert.DoesNotContain(r.Events, e => e is CombatStarted or Collided);
        Assert.Equal(12, r.State.FindUnit(E3)!.Hp);
    }

    [Fact]
    public void An_out_of_combat_verb_shove_marks_nothing()
    {
        // M1-16c-2 Task 5: the verb-moved mark is a combat mark; out of combat the push moves and stamps nothing.
        var r = Ok(Peace(FoeAt(3, P(6, 2))), Use(P1, VerbShove, P2));
        Assert.False(r.State.CombatActive);
        Assert.Equal(P(5, 1), r.State.FindUnit(P2)!.Pos);
        Assert.All(r.State.Units, u => Assert.Empty(u.RoundMarks));
    }

    [Fact]
    public void An_out_of_combat_push_of_an_ally_into_an_ally_or_a_wall_opens_nothing()
    {
        // Into another ally: both take the collision damage, but no fight starts.
        var ally = Peace(PartyAt(4, P(4, 1)));
        Assert.False(AbilityUse.Opens(R, ally, P1, Shove, new UnitsTarget([P2])));
        var a = Ok(ally, Use(P1, Shove, P2));
        Assert.False(a.State.CombatActive);
        Assert.DoesNotContain(a.Events, e => e is CombatStarted);
        Assert.Equal(new Collided(P1, P2, new UnitId(4), P(3, 1), CollisionNumbers.Flat), a.Events.OfType<Collided>().Single());

        // Into a wall, with a foe standing off the line: no fight either.
        var wall = Peace(FoeAt(3, P(6, 2)), GridMap.Parse(".......", "....#..", "......."));
        Assert.False(AbilityUse.Opens(R, wall, P1, Shove, new UnitsTarget([P2])));
        var w = Ok(wall, Use(P1, Shove, P2));
        Assert.False(w.State.CombatActive);
        Assert.DoesNotContain(w.Events, e => e is CombatStarted);
        Assert.Equal(new Collided(P1, P2, null, P(3, 1), CollisionNumbers.Flat), w.Events.OfType<Collided>().Single());
        Assert.Equal(12, w.State.FindUnit(E3)!.Hp);
    }

    // --- The `Opens` carry (M1-16e-3 Task 12; lead's call 24; RMR:1350) ---

    private static readonly UnitId OpenH = new(1);
    private static readonly UnitId OpenA = new(2);
    private static readonly UnitId OpenG = new(4);

    // Out of combat: hero H at (0,1) armed with the Thunderous warhammer (reach 1), ally A at (1,1), a foe F at (2,1) behind
    // A on the push line, and a foe G at (1,2) when `withG`, diagonally adjacent to H and off A's line.
    private static (RulesContext Rules, GameState State) OpenScene(bool withG)
    {
        var rules = ChargeFixtures.Rules();
        var units = new List<Unit> { WeaponFixtures.Hero(1, 0, 1), WeaponFixtures.Hero(2, 1, 1), WeaponFixtures.Foe(3, 2, 1) };
        if (withG)
        {
            units.Add(WeaponFixtures.Foe(4, 1, 2));
        }

        var s = WeaponFixtures.Arm(rules, GameState.Create(Open(5, 3), [.. units], 7, hero: OpenH), OpenH, ChargeFixtures.ThunderousWarhammer);
        var item = Inventory.At(s, new WeaponSetSlot(OpenH, WeaponSetId.A, Hand.Main))!;
        Assert.Equal(ChargeFixtures.ThunderousWarhammer, item.Record);
        Assert.False(Weapons.IsStrained(rules, s, OpenH, rules.FindItem(item.Record)!));
        Assert.False(s.CombatActive);
        return (rules, s);
    }

    [Fact]
    public void An_out_of_combat_Thunderous_attack_on_an_ally_is_NotInCombat()
    {
        // Pin: passes without Task 12 code changes. act.attack is single-target and combatOnly, and an attack on an ally
        // affects no unit of another faction, so it opens nothing: the step-7 choice (after the roll) never needs planning.
        var (rules, s) = OpenScene(withG: false);
        Assert.False(AbilityUse.Opens(rules, s, OpenH, WeaponFixtures.Attack, new UnitsTarget([OpenA])));
        var r = Engine.Apply(s, WeaponFixtures.Command(OpenH, OpenA), rules);
        Assert.False(r.Ok);
        Assert.Equal(CommandError.NotInCombat, r.Error);
        Assert.False(r.State.CombatActive);
    }

    [Fact]
    public void The_same_attack_on_a_foe_opens_by_its_target()
    {
        // Pin: passes without Task 12 code changes; the positive control of the row above. G, adjacent to H, is the only
        // target (F, two squares off, would be OutOfRange first), and it is a foe, so the attack opens the fight.
        var (rules, s) = OpenScene(withG: true);
        Assert.True(AbilityUse.Opens(rules, s, OpenH, WeaponFixtures.Attack, new UnitsTarget([OpenG])));
        var r = Engine.Apply(s, WeaponFixtures.Command(OpenH, OpenG), rules);
        Assert.True(r.Ok, r.Error.ToString());
        Assert.Contains(r.Events, e => e is CombatStarted);
        Assert.True(r.State.CombatActive);
    }

    // --- Movement and saves ---

    [Fact]
    public void Forced_movement_leaves_movement_used_unchanged()
    {
        // M1-10 record 6.3: "Forced movement leaves movement used unchanged." Both units.
        var s = WithUnit(WithUnit(Line(P(6, 2)), P1, u => u with { Budget = u.Budget with { MovementUsed = 2 } }), E3, u => u with { Budget = u.Budget with { MovementUsed = 1 } });
        var r = Ok(s, Use(P1, Shove, E3));
        Assert.Equal(P(5, 1), r.State.FindUnit(E3)!.Pos);
        Assert.Equal(2, r.State.FindUnit(P1)!.Budget.MovementUsed);
        Assert.Equal(1, r.State.FindUnit(E3)!.Budget.MovementUsed);
    }

    [Fact]
    public void A_passed_save_moves_nothing()
    {
        var nimble = With(Line(P(6, 2)), 3, Nimble);
        var saved = Ok(nimble, Use(P1, SaveShove, E3));
        Assert.True(Assert.Single(saved.Events.OfType<SaveRolled>()).Result.Success);
        Assert.DoesNotContain(saved.Events, e => e is UnitMoved or ForcedMoved);
        Assert.Equal(P(2, 1), saved.State.FindUnit(E3)!.Pos);

        // A failed save moves it.
        var clumsy = With(Line(P(6, 2)), 3, Clumsy);
        var failed = Ok(clumsy, Use(P1, SaveShove, E3));
        Assert.False(Assert.Single(failed.Events.OfType<SaveRolled>()).Result.Success);
        Assert.Equal(P(4, 1), failed.State.FindUnit(E3)!.Pos);
    }

    [Fact]
    public void A_miss_moves_nothing()
    {
        var armoured = With(Line(P(6, 2)), 3, Armoured);
        var missed = Ok(armoured, Use(P1, TwoShove, E3));
        Assert.False(Assert.Single(missed.Events.OfType<AttackRolled>()).Result.Hit);
        Assert.DoesNotContain(missed.Events, e => e is UnitMoved or ForcedMoved or Collided);
        Assert.Equal(P(2, 1), missed.State.FindUnit(E3)!.Pos);

        // A hit moves it.
        var exposed = With(Line(P(6, 2)), 3, Exposed);
        var hit = Ok(exposed, Use(P1, TwoShove, E3));
        Assert.True(Assert.Single(hit.Events.OfType<AttackRolled>()).Result.Hit);
        Assert.Equal(P(3, 1), hit.State.FindUnit(E3)!.Pos);
    }

    // --- Death ---

    [Fact]
    public void A_lethal_collision_kills_once_and_the_struck_unit_is_skipped_if_the_run_ended()
    {
        // E3 shoves the hero P1 (2 HP) into P2: the hero dies on its collision damage, the run ends, P2 takes nothing.
        var s = Fight(Open(7, 3), [PartyAt(1, P(2, 1), hp: 2), PartyAt(2, P(3, 1)), FoeAt(3, P(1, 1))], E3);
        long seq = s.NextEventSeq;
        var r = Ok(s, Use(E3, Shove, P1));
        Assert.Equal(
            [
                new ForcedMoved(E3, P1, ForcedKind.Push, P(2, 1), P(2, 1), 0, ForcedStop.Unit, null),
                new Collided(E3, P1, P2, P(2, 1), 2),
                new DamageDealt(seq, P1, 2, 0),
                new RunEnded(RunEndCause.HeroDeath, seq),
            ],
            FromMove(r));
        Assert.Equal(Fixtures.FullHp, r.State.FindUnit(P2)!.Hp);

        // A foe killed by its collision dies once, and the struck unit still takes its 2.
        var foe = Line(P(3, 1), e3Hp: 2);
        long foeSeq = foe.NextEventSeq;
        var k = Ok(foe, Use(P1, Shove, E3));
        Assert.Equal(
            [
                new ForcedMoved(P1, E3, ForcedKind.Push, P(2, 1), P(2, 1), 0, ForcedStop.Unit, null),
                new Collided(P1, E3, E4, P(2, 1), 2),
                new DamageDealt(foeSeq, E3, 2, 0),
                new UnitDied(E3, P(2, 1)),
                new DamageDealt(foeSeq + 1, E4, 2, 10),
                new AbilityResolved(P1, Shove),
            ],
            FromMove(k));
    }

    [Fact]
    public void A_target_killed_by_its_collision_gets_none_of_the_uses_effects()
    {
        var s = Line(P(6, 2), GridMap.Parse(".......", "...#...", "......."), e3Hp: 2);
        var r = Ok(s, Use(P1, ShoveSlow, E3));
        Assert.Contains(new UnitDied(E3, P(2, 1)), r.Events);
        Assert.DoesNotContain(r.Events, e => e is ConditionApplied or ConditionResisted or EffectApplied);
        Assert.DoesNotContain(r.State.Effects, e => e.EffectId == ConditionFixtures.Slow);
        Assert.Contains(r.Events, e => e is AbilityResolved);

        // Standing, the same use applies Slow after the push.
        var standing = Ok(Line(P(6, 2), GridMap.Parse(".......", "...#...", ".......")), Use(P1, ShoveSlow, E3));
        Assert.Contains(standing.State.Effects, e => e.EffectId == ConditionFixtures.Slow && e.Holder == E3);
    }

    // --- Grapples (Review Focus 3) ---

    // P1 (the grappler) at (2,2) holds E3 at (1,1); P2 at (0,1) holds the turn and pushes E3 east along row 1.
    private static GameState Grappled()
    {
        var s = Fight(Open(7, 4), [PartyAt(1, P(2, 2)), PartyAt(2, P(0, 1)), FoeAt(3, P(1, 1))], P2);
        return Conditions.Run(R, s, new ConditionApplication(Conditions.GrappledId, E3, new EffectSource(P1), ConditionEntry.SkillAction)).Next;
    }

    private static long Seq(GameState s, string id) => Assert.Single(s.Effects, e => e.EffectId == id).Seq;

    [Fact]
    public void A_push_that_separates_a_grapple_ends_it_Separated_after_the_move()
    {
        // Through (2,1) and (3,1), both beside P1, to (4,1), 2 away: one check after the whole move.
        var s = Grappled();
        long grappled = Seq(s, Conditions.GrappledId);
        long grappling = Seq(s, Conditions.GrapplingId);
        var r = Ok(s, Use(P2, Shove, E3));
        Assert.Equal(
            [
                new UnitMoved(E3, P(1, 1), P(2, 1)),
                new UnitMoved(E3, P(2, 1), P(3, 1)),
                new UnitMoved(E3, P(3, 1), P(4, 1)),
                new ConditionEnded(grappled, Conditions.GrappledId, E3, ConditionEndReason.Separated),
                new ConditionEnded(grappling, Conditions.GrapplingId, P1, ConditionEndReason.Ended),
                new ForcedMoved(P2, E3, ForcedKind.Push, P(1, 1), P(4, 1), 3, ForcedStop.Full, null),
                new AbilityResolved(P2, Shove),
            ],
            FromMove(r));
        Assert.DoesNotContain(r.State.Effects, e => e.EffectId is Conditions.GrappledId or Conditions.GrapplingId);
    }

    [Fact]
    public void A_push_that_ends_adjacent_keeps_the_grapple()
    {
        var s = Grappled();
        var r = Ok(s, Use(P2, ShoveTwo, E3));
        Assert.Equal(P(3, 1), r.State.FindUnit(E3)!.Pos);
        Assert.DoesNotContain(r.Events, e => e is ConditionEnded);
        Assert.Contains(r.State.Effects, e => e.EffectId == Conditions.GrappledId && e.Holder == E3);
    }

    // --- Event order ---

    [Fact]
    public void The_birth_rule_a_condition_applied_by_the_pushing_use_does_not_answer_its_push()
    {
        // The token (charges 1 on unitMoved) is born after the push's UnitMoved, so the push does not spend it.
        var r = Ok(Line(P(6, 2)), Use(P1, ShoveToken, E3));
        int moved = r.Events.IndexOf(new UnitMoved(E3, P(2, 1), P(3, 1)));
        int born = r.Events.IndexOf(r.Events.OfType<ConditionApplied>().Single(c => c.ConditionId == ConditionFixtures.Token));
        Assert.True(moved >= 0 && moved < born);
        var token = Assert.Single(r.State.Effects, e => e.EffectId == ConditionFixtures.Token && e.Holder == E3);
        Assert.Equal(1, token.Condition!.Charges);
    }

    // E3 (foe) at (2,2) strikes P2 at (3,2), which is pushed to (4,2), then P4 at (2,3), which asks on its ward (only a
    // party unit may be asked). Both exposed; the hero P1 stands far off.
    private static readonly UnitId P4 = new(4);

    private static GameState AskFight(ulong seed)
    {
        var s = Fight(
            Open(7, 5),
            [
                PartyAt(1, P(6, 4)),
                PartyAt(2, P(3, 2)),
                FoeAt(3, P(2, 2)),
                PartyAt(4, P(2, 3)) with { Abilities = [.. Holding.Append(AskWard).OrderBy(id => id, StringComparer.Ordinal)], Reactions = [new ReactionSetting(AskWard, ReactionMode.AskMe)] },
            ],
            E3,
            seed);
        return With(With(s, 2, Exposed), 4, Exposed);
    }

    private static UseAbilityCommand StrikeBoth => Use(E3, TwoShove, P2, P4);

    [Fact]
    public void A_suspended_use_holds_the_push_events_and_round_trips()
    {
        StepResult? asked = null;
        for (ulong seed = 1; seed < 500 && asked is null; seed++)
        {
            var r = Ok(AskFight(seed), StrikeBoth);
            if (r.State.Pending is not null && r.Events.Contains(new UnitMoved(P2, P(3, 2), P(4, 2))))
            {
                asked = r;
            }
        }

        Assert.NotNull(asked);
        var state = asked!.State;
        var frame = state.Resolution!;
        Assert.Contains(new UnitMoved(P2, P(3, 2), P(4, 2)), frame.Held);
        Assert.DoesNotContain(frame.Held, e => e is ForcedMoved or Collided);
        Assert.Contains(asked.Events, e => e is ForcedMoved { Moved.Value: 2 });
        Assert.True(frame.Harmful);

        var json = Snapshot.Save(state);
        var loaded = Snapshot.Load(json);
        Assert.Equal(json, Snapshot.Save(loaded));
        Assert.Equal(frame.Held.ToArray(), loaded.Resolution!.Held.ToArray());
        Assert.Equal(StateDigest.Of(state), StateDigest.Of(loaded));

        var answer = new AnswerDecisionCommand(state.Pending!.Id, Resolution.Decline);
        var live = Ok(state, answer);
        var resumed = Ok(loaded, answer);
        Assert.Equal(Snapshot.Save(live.State), Snapshot.Save(resumed.State));
        // DamageRolled holds an array compared by reference: compare the types, then everything else by value.
        Assert.Equal(live.Events.Select(e => e.GetType()), resumed.Events.Select(e => e.GetType()));
        Assert.Equal(live.Events.Where(e => e is not DamageRolled), resumed.Events.Where(e => e is not DamageRolled));
        Assert.Equal(P(4, 2), live.State.FindUnit(P2)!.Pos);
    }

    // --- Smaller rules ---

    [Fact]
    public void Forced_entry_onto_a_shrine_raises_no_boon()
    {
        var s = Line(P(6, 2), GridMap.Parse(".......", ".....*.", "......."));
        var r = Ok(s, Use(P1, Shove, E3));
        Assert.Equal(P(5, 1), r.State.FindUnit(E3)!.Pos);
        Assert.Equal(Tile.Shrine, r.State.Map[P(5, 1)]);
        Assert.DoesNotContain(r.Events, e => e is DecisionRequested);
        Assert.Null(r.State.Pending);
        Assert.Equal(s.Rng, r.State.Rng);
    }

    [Fact]
    public void A_bare_push_of_a_foe_is_harmful_for_Hidden()
    {
        var s = Conditions.Insert(R, Line(P(6, 2)), Conditions.HiddenId, P1, new EffectSource(P1), ConditionInsert.None).Next;
        var r = Ok(s, Use(P1, Shove, E3));
        Assert.DoesNotContain(r.Events, e => e is DamageDealt or ConditionApplied);
        int resolved = r.Events.IndexOf(r.Events.OfType<AbilityResolved>().Single());
        Assert.Equal(
            new ConditionEnded(Seq(s, Conditions.HiddenId), Conditions.HiddenId, P1, ConditionEndReason.Ended),
            r.Events[resolved + 1]);

        // The rule itself: a ForcedMoved the user caused against another faction; not against an ally, nor caused by another.
        var before = Fight(Open(7, 3), [PartyAt(1, P(1, 1)), PartyAt(2, P(1, 2)), FoeAt(3, P(2, 1))], P1);
        ForcedMoved Pushed(UnitId causer, UnitId moved) => new(causer, moved, ForcedKind.Push, P(2, 1), P(3, 1), 1, ForcedStop.Full, null);
        Assert.True(Resolution.IsHarmful(R, before, P1, [Pushed(P1, E3)]));
        Assert.False(Resolution.IsHarmful(R, before, P1, [Pushed(P1, P2)]));
        Assert.False(Resolution.IsHarmful(R, before, P1, [Pushed(E3, P2)]));
    }

    // --- The verb-moved mark (M1-16c-2 Task 5; W 7.2 rule 4, W 20.3; lead's call 13) ---

    private static readonly RoundKeyUse[] MarkedRound1 = [new(RoundKeys.VerbMoved, 1)];

    // `s` with P1's action back and E3 standing on (2,1) again, its marks kept: ready for another shove.
    private static GameState Again(GameState s) =>
        WithUnit(WithUnit(s, P1, u => u with { Budget = u.Budget with { ActionsUsed = 0 } }), E3, u => u with { Pos = P(2, 1) });

    [Fact]
    public void A_verb_part_marks_the_target_in_combat()
    {
        var r = Ok(Line(P(6, 2)), Use(P1, VerbShove, E3));
        Assert.Equal(P(5, 1), r.State.FindUnit(E3)!.Pos);
        Assert.Equal(MarkedRound1, r.State.FindUnit(E3)!.RoundMarks.ToArray());
        Assert.Empty(r.State.FindUnit(P1)!.RoundMarks);
        Assert.Empty(r.State.FindUnit(E4)!.RoundMarks);
    }

    [Fact]
    public void A_non_verb_push_does_not_mark()
    {
        var r = Ok(Line(P(6, 2)), Use(P1, Shove, E3));
        Assert.Equal(P(5, 1), r.State.FindUnit(E3)!.Pos);
        Assert.Empty(r.State.FindUnit(E3)!.RoundMarks);
    }

    [Fact]
    public void A_second_verb_shove_in_the_same_round_does_not_move()
    {
        var first = Ok(Line(P(6, 2)), Use(P1, VerbShove, E3));
        var r = Ok(Again(first.State), Use(P1, VerbShove, E3));
        Assert.DoesNotContain(r.Events, e => e is ForcedMoved or UnitMoved);
        Assert.Equal(new AbilityResolved(P1, VerbShove), r.Events[^1]);
        Assert.Equal(P(2, 1), r.State.FindUnit(E3)!.Pos);
        Assert.Equal(MarkedRound1, r.State.FindUnit(E3)!.RoundMarks.ToArray());
    }

    [Fact]
    public void Another_target_is_unaffected()
    {
        // E3 is verb-moved; E4, beside P1 on (1,2), is still pushed by the same verb this round.
        var first = Ok(Line(P(1, 2), Open(7, 5)), Use(P1, VerbShove, E3));
        var r = Ok(WithUnit(first.State, P1, u => u with { Budget = u.Budget with { ActionsUsed = 0 } }), Use(P1, VerbShove, E4));
        Assert.Equal(2, r.Events.OfType<ForcedMoved>().Single().Squares);
        Assert.Equal(P(1, 4), r.State.FindUnit(E4)!.Pos);
        Assert.Equal(MarkedRound1, r.State.FindUnit(E4)!.RoundMarks.ToArray());
        Assert.Equal(MarkedRound1, r.State.FindUnit(E3)!.RoundMarks.ToArray());
    }

    [Fact]
    public void The_next_round_moves_again()
    {
        var first = Ok(Line(P(6, 2)), Use(P1, VerbShove, E3));
        var round2 = Again(first.State) with { Combat = first.State.Combat! with { Round = 2 } };
        Assert.False(GameState.RoundMarked(round2, E3, RoundKeys.VerbMoved));
        var r = Ok(round2, Use(P1, VerbShove, E3));
        Assert.Equal(3, r.Events.OfType<ForcedMoved>().Single().Squares);
        Assert.Equal(P(5, 1), r.State.FindUnit(E3)!.Pos);
        Assert.Equal([new RoundKeyUse(RoundKeys.VerbMoved, 2)], r.State.FindUnit(E3)!.RoundMarks.ToArray());
    }

    [Fact]
    public void A_blocked_contributing_verb_part_marks()
    {
        // A wall beside E3: the verb part contributes but moves 0 squares, and still marks (W 7.2 rule 4).
        var wall = Line(P(6, 2), GridMap.Parse(".......", "...#...", "......."));
        var r = Ok(wall, Use(P1, VerbShove, E3));
        Assert.Equal(
            new ForcedMoved(P1, E3, ForcedKind.Push, P(2, 1), P(2, 1), 0, ForcedStop.Wall, null),
            r.Events.OfType<ForcedMoved>().Single());
        Assert.Equal(MarkedRound1, r.State.FindUnit(E3)!.RoundMarks.ToArray());
    }

    [Fact]
    public void Combat_end_clears_the_mark()
    {
        // P1 verb-shoves its ally P2 in the fight; the last foe falls, and the won fight leaves no mark.
        var s = Fight(Open(7, 3), [PartyAt(1, P(1, 1)), PartyAt(2, P(2, 1)), FoeAt(3, P(6, 2))], P1);
        var r = Ok(s, Use(P1, VerbShove, P2));
        Assert.Equal(MarkedRound1, r.State.FindUnit(P2)!.RoundMarks.ToArray());

        var (_, killed) = Harm.Deal(R, r.State, E3, new DamageRoll([new PartRoll(new DamagePart(DamageType.Slashing, 0, 0, 40), [], 40)], false));
        var (events, next) = CombatEnd.EndIfWon(R, killed);
        Assert.Contains(events, e => e is CombatEnded);
        Assert.Null(next.Combat);
        Assert.All(next.Units, u => Assert.Empty(u.RoundMarks));
    }
}
