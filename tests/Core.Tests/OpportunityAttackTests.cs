using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Damage;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Dungeon.Sim.Tools;
using Xunit;
using static Dungeon.Core.Tests.Fixtures;

namespace Dungeon.Core.Tests;

// The classes share their names with their namespaces, so name them explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// M1-14b Task 4 (plan calls 5 and 6; W 8, AB 7.3, CO 10.1): a mover's own step that leaves a hostile's threatened zone
/// provokes an automatic opportunity attack from each provoker, in unit id order, resolved before the step with the
/// mover on its old square (<see cref="Resolution.Opportunity"/>); a refused step, forced movement and out-of-combat
/// steps provoke nothing; triggers dispatch after the step. Unless a test says otherwise P1 (party, the hero) moves at
/// (2,2) on its turn, and the foes hold only the fixture opportunity attack, policy <c>always</c>.
/// </summary>
public class OpportunityAttackTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId P2 = new(2);
    private static readonly UnitId E3 = new(3);
    private static readonly UnitId E4 = new(4);
    private static readonly UnitId E5 = new(5);

    private const string Oa = AbilityFixtures.OpportunityAttack;
    private const string OaNever = "test.oa_never";
    private const string OaAsk = "test.oa_ask";
    private const string OaPool = "test.oa_pool";
    private const string Exposed = AbilityFixtures.Exposed;
    private const string Guarded = AbilityFixtures.Guarded;
    private const string Watch = "test.watch";
    private const string Mark = "test.mark";
    private const string Push = "test.oa.push";
    private const string Pull = "test.oa.pull";
    private const string Shift = "test.oa.shift";
    private const string Disengage = "act.disengage";

    private static AbilityDefinition Forced(string id, int range, ForcedPart part) =>
        new(AbilityFixtures.File, id, AbilityKind.AtWill, new AbilityCost(CostKind.Action), null,
            new TargetSpec(TargetShape.Single, range, 1, 0, false), null, [], [], null)
        {
            ForcedMovement = [part],
        };

    /// <summary>
    /// The repository content (Frightened, Hidden, Grappled, Prone, Dodging and the actions are the real records) with
    /// <see cref="Guarded"/>, <see cref="Exposed"/>, a <c>conditionEnded</c> watcher (scope any) that applies
    /// <see cref="Mark"/> to its holder, the fixture pools, the fixture abilities and wards, the opportunity attacks
    /// (always, never, ask me, and a pool one on whilePoolAtLeastHalf) and three forced moves.
    /// </summary>
    internal static readonly RulesContext R = RulesContext.Create(
        ContentLoader.Load(
            ContentDirectory.Read(Path.Combine(RepoRoot.Find(), "content"))
                .Select(f => f.Name == "effects/effects.json"
                    ? f with
                    {
                        Text = "{\"effects\": ["
                            + string.Join(
                                ", ",
                                ContestKit.Def(Guarded, "condition", ContestKit.Add("armourClass", 50)),
                                ContestKit.Def(Exposed, "condition", ContestKit.Add("armourClass", -50)),
                                ContestKit.Def(Mark, "trait"),
                                $$"""{"id": "{{Watch}}", "kind": "trait", "triggers": [{"on": "conditionEnded", "scope": "any", "do": [{"applyEffect": "{{Mark}}", "to": "holder"}]}]}""")
                            + "]}",
                    }
                    : f)),
        pools: AbilityFixtures.PoolTable,
        abilities:
        [
            .. AbilityFixtures.Definitions,
            .. AbilityFixtures.Wards,
            AbilityFixtures.Opportunity(),
            AbilityFixtures.Opportunity(OaNever, ReactionMode.Never),
            AbilityFixtures.Opportunity(OaAsk, ReactionMode.AskMe),
            AbilityFixtures.Opportunity(OaPool, ReactionMode.WhilePoolAtLeastHalf) with { Pool = new PoolUse(AbilityFixtures.CampPool, 1) },
            Forced(Push, 1, new ForcedPart(ForcedKind.Push, 2, false)),
            Forced(Pull, 3, new ForcedPart(ForcedKind.Pull, 2, false)),
            Forced(Shift, 1, new ForcedPart(ForcedKind.Shift, 2, false)),
        ]);

    private static readonly GridMap Open = GridMap.Parse(".........", ".........", ".........", ".........", ".........", ".........");

    private static GridPos P(int x, int y) => new(x, y);

    private static ImmutableArray<string> Sorted(string[] abilities) => [.. abilities.OrderBy(a => a, StringComparer.Ordinal)];

    private static Unit Hero(int id, int x, int y, int hp = FullHp, params string[] abilities) =>
        U(id, x, y) with { Hp = hp, Abilities = Sorted(abilities) };

    private static Unit Foe(int id, int x, int y, int hp = 12, params string[] abilities) =>
        new(new UnitId(id), P(x, y), Faction.Enemy, [], EnemyStats, hp) { Abilities = Sorted(abilities.Length == 0 ? [Oa] : abilities) };

    // The units in a fight in id order, P1's turn (unless `first` says otherwise), P1 the hero.
    private static GameState Fight(GridMap map, ulong seed, UnitId first, params Unit[] units)
    {
        var s = GameState.Create(map, [.. units], seed, hero: P1);
        var order = s.Units.Select(u => u.Id).ToImmutableArray();
        return s with { Combat = new CombatState(order, order.IndexOf(first), 1), Step = ClockStep.Act, Phase = 5 };
    }

    private static GameState Fight(params Unit[] units) => Fight(Open, 7, P1, units);

    private static GameState Edit(GameState s, UnitId unit, Func<Unit, Unit> edit)
    {
        var u = s.FindUnit(unit)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), edit(u)) };
    }

    private static GameState Insert(GameState s, string id, UnitId holder, UnitId? source) =>
        Conditions.Insert(R, s, id, holder, new EffectSource(source), ConditionInsert.None).Next;

    // `source` grapples `held`: Grappled on it, and the linked Grappling on the source.
    private static GameState Grapple(GameState s, UnitId held, UnitId source)
    {
        var (_, next, outcome, _) = Conditions.Run(
            R, s, new ConditionApplication(Catalogue.Grappled, held, new EffectSource(source), ConditionEntry.SkillAction));
        Assert.Equal(ConditionOutcomeKind.Applied, outcome.Kind);
        return next;
    }

    private static GameState With(GameState s, UnitId unit, string effect) =>
        Effects.Apply(s, effect, unit, new EffectSource(unit));

    private static StepResult Ok(GameState s, Command c)
    {
        var r = Engine.Apply(s, c, R);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    private static MoveCommand Move(Direction d, UnitId? unit = null) => new(unit ?? P1, d);

    private static ulong Counter(GameState s) => s.Rng.Combat.Counter;

    private static bool Used(GameState s, UnitId unit) => s.FindUnit(unit)!.Budget.ReactionUsed;

    private static UnitId[] Attackers(StepResult r) => [.. r.Events.OfType<OpportunityAttacked>().Select(e => e.Reactor)];

    private static Type[] Kinds(StepResult r) => [.. r.Events.Select(e => e.GetType())];

    private static void AssertRoundTrips(GameState s)
    {
        var json = Snapshot.Save(s);
        var loaded = Snapshot.Load(json);
        Assert.Equal(json, Snapshot.Save(loaded));
        Assert.Equal(StateDigest.Of(s), StateDigest.Of(loaded));
    }

    // --- The attack and the step (Review Focus 1) ---

    [Fact]
    public void An_OA_that_hits_resolves_with_the_mover_on_its_old_square_then_the_step()
    {
        var s = With(Fight(Hero(1, 2, 2), Foe(3, 3, 2)), P1, Exposed);
        var r = Ok(s, Move(Direction.W));

        // M1-16d-1: OAs are weapon attacks (unarmed strike, owner answer 9): AttackDeclared follows ReactionTaken, so the
        // later indexes move by one.
        Assert.Equal(
            [
                typeof(OpportunityAttacked), typeof(ReactionTaken), typeof(AttackDeclared), typeof(AttackRolled), typeof(DamageRolled),
                typeof(DamageDealt), typeof(UnitMoved),
            ],
            Kinds(r));
        Assert.Equal(new OpportunityAttacked(E3, P1, Oa), r.Events[0]);
        Assert.Equal(new ReactionTaken(E3, Oa), r.Events[1]);
        var attack = (AttackRolled)r.Events[3];
        Assert.Equal((E3, P1), (attack.Attacker, attack.Target));
        Assert.True(attack.Result.Hit);
        Assert.False(attack.Result.Crit);
        Assert.Equal(RollMode.Normal, attack.Result.Roll.Mode);
        Assert.Equal(new UnitMoved(P1, P(2, 2), P(1, 2)), r.Events[6]);

        // The damage landed on the mover, the step spent 1, the reaction is spent, and the d20 only was drawn.
        // M1-16d-1: OAs are weapon attacks (unarmed strike, owner answer 9): the itemless foe's strike deals 1 + Strength
        // (0) bludgeoning with no dice, where the record dealt 1d4 piercing.
        var part = Assert.Single(((DamageRolled)r.Events[4]).Roll.Parts);
        Assert.Equal(new DamagePart(DamageType.Bludgeoning, 0, 0, 1), part.Part);
        var dealt = (DamageDealt)r.Events[5];
        Assert.Equal(P1, dealt.Target);
        Assert.Equal(r.State.FindUnit(P1)!.Hp, dealt.HpAfter);
        Assert.Equal(FullHp - 1, dealt.HpAfter);
        Assert.Equal(1, r.State.FindUnit(P1)!.Budget.MovementUsed);
        Assert.True(Used(r.State, E3));
        Assert.Equal(1UL, Counter(r.State) - Counter(s));
    }

    [Fact]
    public void A_missed_OA_still_spends_the_reaction()
    {
        var s = With(Fight(Hero(1, 2, 2), Foe(3, 3, 2)), P1, Guarded);
        var r = Ok(s, Move(Direction.W));

        // M1-16d-1: OAs are weapon attacks (unarmed strike, owner answer 9).
        Assert.Equal([typeof(OpportunityAttacked), typeof(ReactionTaken), typeof(AttackDeclared), typeof(AttackRolled), typeof(UnitMoved)], Kinds(r));
        var attack = (AttackRolled)r.Events[3];
        Assert.False(attack.Result.Hit);
        Assert.NotEqual(20, attack.Result.Roll.Kept);
        Assert.True(Used(r.State, E3));
        Assert.Equal(FullHp, r.State.FindUnit(P1)!.Hp);
        Assert.Equal(P(1, 2), r.State.FindUnit(P1)!.Pos);
        Assert.Equal(1UL, Counter(r.State) - Counter(s));
    }

    [Fact]
    public void Two_provokers_attack_in_unit_id_order()
    {
        // Given out of id order; both are left by the step W.
        var s = With(Fight(Foe(4, 3, 3), Hero(1, 2, 2), Foe(3, 3, 1)), P1, Guarded);
        var r = Ok(s, Move(Direction.W));

        Assert.Equal([E3, E4], Attackers(r));
        Assert.Equal([E3, E4], r.Events.OfType<ReactionTaken>().Select(e => e.Reactor));
        Assert.Equal([E3, E4], r.Events.OfType<AttackRolled>().Select(e => e.Attacker));
        Assert.IsType<UnitMoved>(r.Events[^1]);
        Assert.True(Used(r.State, E3));
        Assert.True(Used(r.State, E4));
    }

    [Fact]
    public void An_OA_that_kills_the_mover_ends_the_command_with_no_second_OA_no_UnitMoved_and_no_movement_spent()
    {
        // P2 (not the hero) moves with 1 HP; E3 and E4 both provoke. E3's hit kills it.
        var s = With(Fight(Open, 7, P2, Hero(1, 6, 5), Hero(2, 2, 2, hp: 1), Foe(3, 3, 1), Foe(4, 3, 3)), P2, Exposed);
        var r = Ok(s, Move(Direction.W, P2));

        Assert.Equal([E3], Attackers(r));
        Assert.Single(r.Events.OfType<AttackRolled>());
        Assert.DoesNotContain(r.Events, e => e is UnitMoved);
        Assert.Contains(new UnitDied(P2, P(2, 2)), r.Events);
        Assert.Null(r.State.FindUnit(P2));
        Assert.Null(r.State.Ended);
        Assert.Equal(new ReactionTaken(E3, Oa), Assert.Single(r.Events.OfType<ReactionTaken>()));
        Assert.False(Used(r.State, E4));

        // The vacated turn resumed with E3's turn start (which refreshed its own budget).
        Assert.Equal(E3, r.State.Combat!.CurrentUnit);

        // No movement was spent by anyone left standing, and only E3's d20 was drawn.
        // M1-16d-1: OAs are weapon attacks (unarmed strike, owner answer 9): the unarmed strike's part has no dice.
        Assert.All(r.State.Units, u => Assert.Equal(0, u.Budget.MovementUsed));
        Assert.Equal(1UL, Counter(r.State) - Counter(s));
    }

    [Fact]
    public void An_OA_that_kills_the_hero_ends_with_RunEnded_last_and_does_not_throw()
    {
        var s = With(Fight(Hero(1, 2, 2, hp: 1), Foe(3, 3, 1), Foe(4, 3, 3)), P1, Exposed);
        var r = Ok(s, Move(Direction.W));

        Assert.IsType<RunEnded>(r.Events[^1]);
        Assert.NotNull(r.State.Ended);
        Assert.Equal([E3], Attackers(r));
        Assert.DoesNotContain(r.Events, e => e is UnitMoved);
        Assert.False(Used(r.State, E4));
        AssertRoundTrips(r.State);
    }

    [Fact]
    public void An_OA_from_a_Hidden_holder_that_kills_the_hero_ends_with_RunEnded_last()
    {
        var s = Insert(With(Fight(Hero(1, 2, 2, hp: 1), Foe(3, 3, 2)), P1, Exposed), Catalogue.Hidden, E3, E3);
        var r = Ok(s, Move(Direction.W));

        Assert.IsType<RunEnded>(r.Events[^1]);
        Assert.Equal(RollMode.Advantage, Assert.Single(r.Events.OfType<AttackRolled>()).Result.Roll.Mode);
        Assert.DoesNotContain(r.Events, e => e is ConditionEnded);
        Assert.True(Conditions.HoldsHidden(r.State, E3));
        AssertRoundTrips(r.State);
    }

    // --- Steps that do not provoke (Review Focus 3) ---

    [Fact]
    public void A_refused_step_provokes_nothing_and_draws_nothing()
    {
        // Each case has E3, a legal `always` holder, next to the mover's square and not next to the square the step reaches.
        void Refused(GameState s, MoveCommand move, CommandError error)
        {
            var r = Engine.Apply(s, move, R);
            Assert.Equal(error, r.Error);
            Assert.Empty(r.Events);
            Assert.False(Used(r.State, E3));
            Assert.Equal(Counter(s), Counter(r.State));
            Assert.Equal(StateDigest.Of(s), StateDigest.Of(r.State));
        }

        var s = Fight(Hero(1, 2, 2), Hero(2, 2, 1), Foe(3, 3, 2));
        Assert.Equal([E3], Queries.Provokers(R, s, P1, Direction.W, false).ToArray());

        // No movement left.
        long left = Turns.MovementLeft(R, s, P1);
        Refused(Edit(s, P1, u => u with { Budget = u.Budget with { MovementUsed = checked((int)left) } }), Move(Direction.W), CommandError.NoMovementLeft);

        // Grappled by E4 (1,3), which the step W does not leave: speed 0, so in combat no movement is left.
        var grappled = Grapple(Fight(Hero(1, 2, 2), Hero(2, 2, 1), Foe(3, 3, 2), Foe(4, 1, 3)), P1, E4);
        Assert.Equal([E3], Queries.Provokers(R, grappled, P1, Direction.W, false).ToArray());
        Refused(grappled, Move(Direction.W), CommandError.NoMovementLeft);

        // A held noOwnMovement flag (Surprised).
        Refused(Insert(s, Catalogue.Surprised, P1, E3), Move(Direction.W), CommandError.MovementDenied);

        // Occupied: P2 stands on (1,2).
        Refused(Fight(Hero(1, 2, 2), Hero(2, 1, 2), Foe(3, 3, 2)), Move(Direction.W), CommandError.Occupied);

        // Not P2's turn: P2 (2,1) is next to E3 (3,2), and its step NW would leave the zone.
        Assert.Equal([E3], Queries.Provokers(R, s, P2, Direction.NW, false).ToArray());
        Refused(s, Move(Direction.NW, P2), CommandError.NotYourTurn);

        // A corner-cut follow: P1 (2,2) drags E4 (3,3) W; E4's diagonal follow into (2,2) passes the wall at (2,3).
        var map = GridMap.Parse(".........", ".........", ".........", "..#......", ".........", ".........");
        var held = Grapple(Fight(map, 7, P1, Hero(1, 2, 2), Foe(3, 3, 1), Foe(4, 3, 3)), E4, P1);
        var dragMove = new MoveCommand(P1, Direction.W, Drag: true);
        Assert.Equal([E3], Queries.Provokers(R, held, P1, Direction.W, true).ToArray());
        Refused(held, dragMove, CommandError.DragBlocked);
    }

    [Fact]
    public void Push_pull_shift_drag_follow_Stand_and_Escape_never_provoke()
    {
        // In each case P2 (party, holding the OA) stands next to the moved unit's start square and not its end square.
        void NoOa(StepResult r, UnitId moved, GridPos start)
        {
            var end = r.State.FindUnit(moved)!.Pos;
            Assert.NotEqual(start, end);
            Assert.Equal(1, GridPos.Distance(r.State.FindUnit(P2)!.Pos, start));
            Assert.True(GridPos.Distance(r.State.FindUnit(P2)!.Pos, end) > 1);
            Assert.DoesNotContain(r.Events, e => e is OpportunityAttacked or ReactionTaken);
            Assert.False(Used(r.State, P2));
        }

        var forcer = Hero(1, 2, 2, FullHp, Push, Pull, Shift);
        var holder = Hero(2, 3, 3, FullHp, Oa);

        // Push 2: E3 from (3,2) to (5,2), away from P1.
        var pushed = Ok(Fight(forcer, holder, Foe(3, 3, 2)), new UseAbilityCommand(P1, Push, new UnitsTarget([E3])));
        Assert.Contains(pushed.Events, e => e is ForcedMoved { Kind: ForcedKind.Push });
        NoOa(pushed, E3, P(3, 2));

        // Pull 2: E3 from (5,2) to (3,2), toward P1; P2 at (6,2).
        var pulled = Ok(Fight(forcer, Hero(2, 6, 2, FullHp, Oa), Foe(3, 5, 2)), new UseAbilityCommand(P1, Pull, new UnitsTarget([E3])));
        Assert.Contains(pulled.Events, e => e is ForcedMoved { Kind: ForcedKind.Pull });
        NoOa(pulled, E3, P(5, 2));

        // Shift 2: E3 from (3,2).
        var shifted = Ok(Fight(forcer, Hero(2, 4, 1, FullHp, Oa), Foe(3, 3, 2)), new UseAbilityCommand(P1, Shift, new UnitsTarget([E3])));
        Assert.Contains(shifted.Events, e => e is ForcedMoved { Kind: ForcedKind.Shift });
        NoOa(shifted, E3, P(3, 2));

        // A drag's follow: P1 (2,2) drags E3 (3,2) W, so E3 follows into (2,2); P2 at (4,2) is next to (3,2) only. E3's own
        // OA on P1 is left out (owner Q1), and P2 is P1's ally.
        var dragging = Grapple(Fight(forcer, Hero(2, 4, 2, FullHp, Oa), Foe(3, 3, 2)), E3, P1);
        var dragged = Ok(dragging, new MoveCommand(P1, Direction.W, Drag: true));
        Assert.Contains(dragged.Events, e => e is ForcedMoved { Kind: ForcedKind.Drag });
        NoOa(dragged, E3, P(3, 2));
        Assert.False(Used(dragged.State, E3));

        // Stand and Escape move nothing: E3 next to P1 sees no own step.
        var prone = Insert(Fight(Hero(1, 2, 2), Foe(3, 3, 2)), Catalogue.Prone, P1, P1);
        var stood = Ok(prone, new StandCommand(P1));
        Assert.DoesNotContain(stood.Events, e => e is OpportunityAttacked or ReactionTaken);
        Assert.False(Used(stood.State, E3));

        var held = Grapple(Fight(Hero(1, 2, 2), Foe(3, 3, 2), Foe(4, 2, 3)), P1, E3);
        var escaped = Ok(held, new EscapeCommand(P1, Skill.Athletics));
        Assert.DoesNotContain(escaped.Events, e => e is OpportunityAttacked or ReactionTaken);
        Assert.False(Used(escaped.State, E3));
        Assert.False(Used(escaped.State, E4));
    }

    [Fact]
    public void Out_of_combat_a_step_leaving_a_hostile_holder_provokes_nothing()
    {
        var s = GameState.Create(Open, [Hero(1, 2, 2), Foe(3, 3, 2)], 7, hero: P1);
        var r = Ok(s, Move(Direction.W));

        // The tick's step phase raises the step alone; the tick then advances.
        Assert.Equal([typeof(UnitMoved), typeof(TickAdvanced)], Kinds(r));
        Assert.False(Used(r.State, E3));
        Assert.Null(r.State.Combat);
        Assert.Equal(P(1, 2), r.State.FindUnit(P1)!.Pos);
    }

    // --- The reaction budget (Review Focus 4) ---

    [Fact]
    public void Disengage_then_leaving_provokes_nothing_over_two_steps_and_provokes_again_next_turn()
    {
        // P1 (2,2) leaves E3 (3,2) stepping W to (1,2), then leaves E4 (0,3) stepping N to (1,1).
        var s = With(Fight(Hero(1, 2, 2, FullHp, Disengage), Foe(3, 3, 2), Foe(4, 0, 3)), P1, Guarded);
        long counter = (long)Counter(s);
        s = Ok(s, new UseAbilityCommand(P1, Disengage, new SelfTarget())).State;
        Assert.True(s.FindUnit(P1)!.Budget.Disengaged);

        foreach (var (dir, left) in new[] { (Direction.W, E3), (Direction.N, E4) })
        {
            // Without the bit the step would provoke the holder it leaves.
            Assert.Empty(Queries.Provokers(R, s, P1, dir, false));
            Assert.Equal([left], Queries.Provokers(R, Edit(s, P1, u => u with { Budget = u.Budget with { Disengaged = false } }), P1, dir, false).ToArray());
            var r = Ok(s, Move(dir));
            Assert.Equal([typeof(UnitMoved)], Kinds(r));
            Assert.False(Used(r.State, E3));
            Assert.False(Used(r.State, E4));
            s = r.State;
        }

        Assert.Equal(P(1, 1), s.FindUnit(P1)!.Pos);
        Assert.Equal(counter, (long)Counter(s));

        // Round 2: P1's own turn start clears Disengaged. It steps S to (1,2) (entering E4's zone), then E to (2,2),
        // leaving E4's zone: E4 attacks.
        s = Ok(s, new EndTurnCommand(P1)).State;
        s = Ok(s, new EndTurnCommand(E3)).State;
        s = Ok(s, new EndTurnCommand(E4)).State;
        Assert.Equal(P1, s.Combat!.CurrentUnit);
        Assert.False(s.FindUnit(P1)!.Budget.Disengaged);
        s = Ok(s, Move(Direction.S)).State;
        var again = Ok(s, Move(Direction.E));
        Assert.Equal([E4], Attackers(again));
        Assert.True(Used(again.State, E4));
    }

    public static TheoryData<string> Exempt => new() { "hidden", "o4", "dazed", "stunned", "used" };

    [Theory]
    [MemberData(nameof(Exempt))]
    public void Hidden_O4_Frightened_and_noReaction_cases_spend_no_reaction_through_Engine_Apply(string exempt)
    {
        // P1 (2,2) steps W, leaving E3 (3,2): the exempt mover (Hidden, or Frightened by E3 in sight: O4) or the barred
        // holder (noReaction from Dazed or Stunned, or its reaction already used) spends nothing and draws nothing.
        var s = Fight(Hero(1, 2, 2), Foe(3, 3, 2));
        s = exempt switch
        {
            "hidden" => Insert(s, Catalogue.Hidden, P1, P1),
            "o4" => Insert(s, Catalogue.Frightened, P1, E3),
            "dazed" => Insert(s, Catalogue.Dazed, E3, P1),
            "stunned" => Insert(s, Catalogue.Stunned, E3, P1),
            "used" => Edit(s, E3, u => u with { Budget = u.Budget with { ReactionUsed = true } }),
            _ => throw new ArgumentException(exempt),
        };
        bool usedBefore = Used(s, E3);

        var r = Ok(s, Move(Direction.W));
        Assert.DoesNotContain(r.Events, e => e is OpportunityAttacked or ReactionTaken or AttackRolled);
        Assert.Equal(usedBefore, Used(r.State, E3));
        Assert.Equal(Counter(s), Counter(r.State));
        Assert.Equal(P(1, 2), r.State.FindUnit(P1)!.Pos);

        // A second step W, still on the same turn, provokes nothing either.
        var second = Ok(r.State, Move(Direction.W));
        Assert.DoesNotContain(second.Events, e => e is OpportunityAttacked);
        Assert.Equal(Counter(s), Counter(second.State));
    }

    // --- The roll mode (plan call 5) ---

    private static AttackRolled OaRoll(GameState s, Direction dir = Direction.W) =>
        Assert.Single(Ok(s, Move(dir)).Events.OfType<AttackRolled>());

    [Fact]
    public void A_crawling_mover_is_attacked_with_advantage()
    {
        var s = Insert(Fight(Hero(1, 2, 2), Foe(3, 3, 2)), Catalogue.Prone, P1, P1);
        Assert.Equal(RollMode.Advantage, OaRoll(s).Result.Roll.Mode);
    }

    [Fact]
    public void A_Dodging_mover_with_disadvantage()
    {
        var s = Insert(Fight(Hero(1, 2, 2), Foe(3, 3, 2)), Catalogue.Dodging, P1, P1);
        Assert.Equal(RollMode.Disadvantage, OaRoll(s).Result.Roll.Mode);
    }

    [Fact]
    public void A_Hidden_holder_attacks_with_advantage_and_its_Hidden_ends()
    {
        var s = Insert(With(Fight(Hero(1, 2, 2), Foe(3, 3, 2)), P1, Guarded), Catalogue.Hidden, E3, E3);
        var r = Ok(s, Move(Direction.W));

        // M1-16d-1: OAs are weapon attacks (unarmed strike, owner answer 9).
        Assert.Equal(
            [typeof(OpportunityAttacked), typeof(ReactionTaken), typeof(AttackDeclared), typeof(AttackRolled), typeof(ConditionEnded), typeof(UnitMoved)],
            Kinds(r));
        Assert.Equal(RollMode.Advantage, ((AttackRolled)r.Events[3]).Result.Roll.Mode);
        var ended = (ConditionEnded)r.Events[4];
        Assert.Equal((Catalogue.Hidden, E3, ConditionEndReason.Ended), (ended.ConditionId, ended.Holder, ended.Reason));
        Assert.False(Conditions.HoldsHidden(r.State, E3));
    }

    [Fact]
    public void A_Frightened_holder_attacks_with_disadvantage_while_its_source_is_in_sight()
    {
        var s = Insert(Fight(Hero(1, 2, 2), Foe(3, 3, 2)), Catalogue.Frightened, E3, P1);
        Assert.Equal(RollMode.Disadvantage, OaRoll(s).Result.Roll.Mode);
    }

    [Fact]
    public void A_Frightened_holder_whose_source_is_out_of_sight_attacks_normally()
    {
        // E3's fear source P2 (7,2) is behind the wall column at x = 5.
        var walled = GridMap.Parse(".....#...", ".....#...", ".....#...", ".....#...", ".....#...", ".....#...");
        var s = Insert(Fight(walled, 7, P1, Hero(1, 2, 2), Hero(2, 7, 2), Foe(3, 3, 2)), Catalogue.Frightened, E3, P2);
        Assert.False(Sight.CanSee(walled, P(3, 2), P(7, 2)));
        Assert.Equal(RollMode.Normal, OaRoll(s).Result.Roll.Mode);
    }

    // --- Wards and triggers ---

    [Fact]
    public void An_OA_and_a_ward_share_one_reaction_both_ways()
    {
        // The ward first: P1 strikes E3, whose shield ward fires; P1 then steps away and E3 has no reaction left.
        var s = With(Fight(Hero(1, 2, 2, FullHp, AbilityFixtures.Strike), Foe(3, 3, 2, 12, Oa, AbilityFixtures.ShieldWard)), E3, Guarded);
        var struck = Ok(s, new UseAbilityCommand(P1, AbilityFixtures.Strike, new UnitsTarget([E3])));
        Assert.Contains(new ReactionTaken(E3, AbilityFixtures.ShieldWard), struck.Events);
        Assert.Empty(Queries.Provokers(R, struck.State, P1, Direction.W, false));
        var away = Ok(struck.State, Move(Direction.W));
        Assert.Equal([typeof(UnitMoved)], Kinds(away));

        // The OA first: P1 steps away from E3 and E3 attacks; then P2, on its turn, strikes E3, whose ward cannot fire.
        var t = With(
            Fight(Hero(1, 2, 2), Hero(2, 4, 2, FullHp, AbilityFixtures.Strike), Foe(3, 3, 2, 12, Oa, AbilityFixtures.ShieldWard)),
            P1,
            Guarded);
        var stepped = Ok(t, Move(Direction.W));
        Assert.Equal([E3], Attackers(stepped));
        var next = Ok(stepped.State, new EndTurnCommand(P1)).State;
        Assert.Equal(P2, next.Combat!.CurrentUnit);
        Assert.True(Used(next, E3));
        var strike = Ok(next, new UseAbilityCommand(P2, AbilityFixtures.Strike, new UnitsTarget([E3])));
        Assert.Contains(strike.Events, e => e is AttackRolled { Attacker: var a } && a == P2);
        Assert.DoesNotContain(strike.Events, e => e is ReactionTaken);
    }

    // M1-16d-1 Task 10: the units in a fight in id order, `first`'s turn, P1 holding a longsword (a Parry weapon).
    private static GameState ArmedFight(ulong seed, UnitId first, params Unit[] units)
    {
        var s = WeaponFixtures.Arm(R, GameState.Create(Open, [.. units], seed, hero: P1), P1, "item.weapon.longsword");
        var order = s.Units.Select(u => u.Id).ToImmutableArray();
        return s with { Combat = new CombatState(order, order.IndexOf(first), 1), Step = ClockStep.Act, Phase = 5 };
    }

    // Whether `r`'s one attack roll by `attacker` hits its target by 0 or 1 on a face that is neither 1 nor 20: a roll
    // Parry's +2 would change.
    private static bool ParryChangeable(StepResult r, UnitId attacker) =>
        r.Ok && r.Events.OfType<AttackRolled>().SingleOrDefault(a => a.Attacker == attacker)?.Result is { Roll.Kept: > 1 and < 20 } a
        && a.Total - a.Target is 0 or 1;

    [Fact]
    public void An_OA_and_a_Parry_share_the_movers_reaction()
    {
        // M1-16d-1 Task 10 (owner answer 11; AB 7.3), extending An_OA_and_a_ward_share_one_reaction_both_ways.
        // The Parry first: P1 (a longsword, holding the OA) steps W from (2,2) out of E3's zone and parries E3's OA; on E4's
        // turn E4 steps S out of P1's zone, and P1, its reaction spent this round, takes no OA.
        GameState Make(ulong seed, ReactionMode parry) => ArmedFight(
            seed, P1, Hero(1, 2, 2, FullHp, Oa) with { Reactions = [new ReactionSetting(VerbIds.Parry, parry)] }, Foe(3, 3, 2),
            Foe(4, 0, 3));
        var seed = Enumerable.Range(1, 2000).Select(i => (ulong)i)
            .First(x => ParryChangeable(Engine.Apply(Make(x, ReactionMode.Never), Move(Direction.W), R), E3));
        var stepped = Ok(Make(seed, ReactionMode.IfItChangesOutcome), Move(Direction.W));
        Assert.Equal(
            new[] { new ReactionTaken(E3, Oa), new ReactionTaken(P1, VerbIds.Parry) }, stepped.Events.OfType<ReactionTaken>());
        Assert.False(stepped.Events.OfType<AttackRolled>().Single().Result.Hit);
        Assert.True(Used(stepped.State, P1));

        var e3 = Ok(stepped.State, new EndTurnCommand(P1)).State;
        var e4 = Ok(e3, new EndTurnCommand(E3)).State;
        Assert.Equal(E4, e4.Combat!.CurrentUnit);
        Assert.True(Used(e4, P1));
        Assert.Empty(Queries.Provokers(R, e4, E4, Direction.S, false));
        var away = Ok(e4, Move(Direction.S, E4));
        Assert.Equal([typeof(UnitMoved)], Kinds(away));

        // The control: with P1's reaction unspent, E4's step provokes it.
        var fresh = Edit(e4, P1, u => u with { Budget = u.Budget with { ReactionUsed = false } });
        Assert.Equal([P1], Queries.Provokers(R, fresh, E4, Direction.S, false).ToArray());

        // The OA first: E3 (a tough foe, so P1's longsword OA never kills it) steps E out of P1's zone and P1 attacks;
        // then E4, on its turn, makes an unarmed strike on P1 that Parry would change, and P1 has no reaction left to
        // parry with. Pin: passes at HEAD (Task 8's Parry on own-turn attacks); the control is the same strike on P1 with
        // its reaction unspent.
        GameState Converse(ulong seed) =>
            ArmedFight(
                seed, E3, Hero(1, 2, 2, FullHp, Oa), Foe(3, 3, 2) with { Stats = EnemyStats with { TableHp = 60 }, Hp = 60 },
                Foe(4, 2, 3, 12, WeaponFixtures.Attack));
        StepResult Strike(GameState s) =>
            Engine.Apply(s, new UseAbilityCommand(E4, WeaponFixtures.Attack, new UnitsTarget([P1]), AttackMode.Unarmed), R);
        GameState Before(GameState s)
        {
            var oa = Ok(s, Move(Direction.E, E3));
            Assert.Equal([P1], Attackers(oa));
            return Ok(oa.State, new EndTurnCommand(E3)).State;
        }

        var cSeed = Enumerable.Range(1, 2000).Select(i => (ulong)i).First(x => ParryChangeable(Strike(Before(Converse(x))), E4));
        var turn = Before(Converse(cSeed));
        Assert.Equal(E4, turn.Combat!.CurrentUnit);
        Assert.True(Used(turn, P1));
        var struck = Strike(turn);
        Assert.True(struck.Ok);
        Assert.DoesNotContain(struck.Events, e => e is ReactionTaken);
        Assert.True(struck.Events.OfType<AttackRolled>().Single().Result.Hit);

        var unspent = Strike(Edit(turn, P1, u => u with { Budget = u.Budget with { ReactionUsed = false } }));
        Assert.True(unspent.Ok);
        Assert.Equal(new ReactionTaken(P1, VerbIds.Parry), Assert.Single(unspent.Events.OfType<ReactionTaken>()));
        Assert.False(unspent.Events.OfType<AttackRolled>().Single().Result.Hit);
    }

    [Fact]
    public void No_ward_window_opens_on_an_OA_roll()
    {
        // The mover holds test.ward (its own save) and an always shield ward on attack rolls against it.
        var s = Fight(Hero(1, 2, 2, FullHp, AbilityFixtures.Ward, AbilityFixtures.ShieldWard), Foe(3, 3, 2));
        var r = Ok(s, Move(Direction.W));

        Assert.Equal([E3], Attackers(r));
        Assert.Equal([E3], r.Events.OfType<ReactionTaken>().Select(e => e.Reactor));
        Assert.False(Used(r.State, P1));
    }

    [Fact]
    public void An_OA_raises_no_AbilityResolved_and_triggers_dispatch_after_the_step()
    {
        // E3, a Hidden always holder, attacks; its Hidden ends (ConditionEnded). P2 holds a conditionEnded watcher.
        var s = Insert(With(Fight(Hero(1, 2, 2), Hero(2, 6, 4), Foe(3, 3, 2)), P2, Watch), Catalogue.Hidden, E3, E3);
        var r = Ok(s, Move(Direction.W));

        Assert.DoesNotContain(r.Events, e => e is AbilityResolved or AbilityUsed or AbilityCostPaid or TargetsLocked);
        int moved = r.Events.IndexOf(Assert.Single(r.Events.OfType<UnitMoved>()));
        int ended = r.Events.IndexOf(Assert.Single(r.Events.OfType<ConditionEnded>()));
        var marked = Assert.Single(r.Events.OfType<EffectApplied>(), e => e.EffectId == Mark);
        Assert.Equal(P2, marked.Holder);
        Assert.True(ended < moved);
        Assert.True(r.Events.IndexOf(marked) > moved);
    }

    // --- Policies (plan call 6) ---

    [Fact]
    public void A_never_policy_provokes_nothing_and_spends_nothing()
    {
        var s = Fight(Hero(1, 2, 2), Foe(3, 3, 2, 12, OaNever));
        Assert.Equal([E3], Queries.Provokers(R, s, P1, Direction.W, false).ToArray());
        var r = Ok(s, Move(Direction.W));
        Assert.Equal([typeof(UnitMoved)], Kinds(r));
        Assert.False(Used(r.State, E3));
        Assert.Equal(Counter(s), Counter(r.State));

        // An override to never on the always record does the same.
        var set = Ok(Fight(Hero(1, 2, 2), Foe(3, 3, 2)), new SetReactionPolicyCommand(E3, Oa, ReactionMode.Never)).State;
        Assert.Equal([typeof(UnitMoved)], Kinds(Ok(set, Move(Direction.W))));

        // A never candidate passes to the holder's next one in ordinal order: test.oa (overridden to never), then
        // test.oa_never (overridden to always), which fires.
        var both = Fight(Hero(1, 2, 2), Foe(3, 3, 2, 12, Oa, OaNever));
        both = Ok(both, new SetReactionPolicyCommand(E3, Oa, ReactionMode.Never)).State;
        both = Ok(both, new SetReactionPolicyCommand(E3, OaNever, ReactionMode.Always)).State;
        var next = Ok(both, Move(Direction.W));
        Assert.Equal(new OpportunityAttacked(E3, P1, OaNever), next.Events[0]);
        Assert.Single(next.Events.OfType<OpportunityAttacked>());
    }

    [Fact]
    public void Other_modes_count_as_never()
    {
        // A foe's "ask me" record: monsters have no prompt, so it is not asked and does not attack.
        var s = Fight(Hero(1, 2, 2), Foe(3, 3, 2, 12, OaAsk));
        Assert.Equal(ReactionMode.AskMe, Reactions.Mode(R, s, E3, OaAsk));
        var r = Ok(s, Move(Direction.W));
        Assert.Equal([typeof(UnitMoved)], Kinds(r));
        Assert.Null(r.State.Pending);
        Assert.False(Used(r.State, E3));

        // A hand-built ifItChangesOutcome setting, which no command can store on a leaveZone record.
        var odd = Edit(Fight(Hero(1, 2, 2), Foe(3, 3, 2)), E3, u => u with { Reactions = [new ReactionSetting(Oa, ReactionMode.IfItChangesOutcome)] });
        Assert.Equal(CommandError.PolicyNeedsRoll, Engine.Apply(odd, new SetReactionPolicyCommand(E3, Oa, ReactionMode.IfItChangesOutcome), R).Error);
        var stepped = Ok(odd, Move(Direction.W));
        Assert.Equal([typeof(UnitMoved)], Kinds(stepped));
        Assert.False(Used(stepped.State, E3));
        Assert.Equal(Counter(odd), Counter(stepped.State));
    }

    [Fact]
    public void A_whilePoolAtLeastHalf_OA_fires_at_half_and_pays_its_pool_and_passes_below_half()
    {
        // The camp pool (3): 1 spent leaves 2, at least half (2); 2 spent leaves 1, below.
        var half = Fight(Hero(1, 2, 2), Foe(3, 3, 2, 12, OaPool) with { Spent = [new PoolSpend(AbilityFixtures.CampPool, 1)] });
        var fired = Ok(half, Move(Direction.W));
        Assert.Equal(new OpportunityAttacked(E3, P1, OaPool), fired.Events[0]);
        Assert.Equal(1, Pools.Current(R, fired.State, E3, AbilityFixtures.CampPool));

        var low = Fight(Hero(1, 2, 2), Foe(3, 3, 2, 12, OaPool) with { Spent = [new PoolSpend(AbilityFixtures.CampPool, 2)] });
        var passed = Ok(low, Move(Direction.W));
        Assert.Equal([typeof(UnitMoved)], Kinds(passed));
        Assert.False(Used(passed.State, E3));
    }

    // --- The segment end (M1-16d-1 Task 6; W 8 :1034-1046; lead's call 8; Review Focus 4) ---
    //
    // Weapon rows: the rules are the weapon fixtures' with the fixture OA. P1 (the party mover, exposed) at (2,1) steps SE
    // to (3,2); E3 (an enemy on the hero block, Strength 2, table HP 60, the fixture OA) at (1,1) holds the weapon; E4 (an
    // itemless foe holding the fixture OA) at (2,0) provokes on the same step, after E3.

    private static readonly RulesContext WR = WeaponFixtures.RulesWith([AbilityFixtures.Opportunity()]);

    private static Unit WeaponFoe(int id, int x, int y)
    {
        var hero = WeaponFixtures.Hero(id, x, y, str: 2);
        return WeaponFixtures.Reacting(
            hero with { Faction = Faction.Enemy, Stats = hero.Stats with { HpTier = HpTier.Table, TableHp = 60 }, Hp = 60 });
    }

    // P1, the `extra` units, E3 armed with `weapon` and E4, in a fight on P1's turn; P1 (and each `exposed` unit) exposed.
    private static GameState WeaponScene(ulong seed, string weapon, Unit[] extra, params UnitId[] exposed)
    {
        Unit[] units = [U(1, 2, 1), .. extra, WeaponFoe(3, 1, 1), Foe(4, 2, 0)];
        var s = GameState.Create(Open, units, seed, hero: P1);
        s = WeaponFixtures.Arm(WR, s, E3, weapon);
        foreach (var unit in exposed.Prepend(P1))
        {
            s = WeaponFixtures.Give(s, unit, Exposed);
        }

        return WeaponFixtures.InFight(s, [.. units.Select(u => u.Id)]);
    }

    [Fact]
    public void A_pushed_mover_provokes_no_later_provoker()
    {
        // E3's warhammer pushes P1 along (1,1) -> (2,1), to (3,1): the step's segment ends there, and E4 is not asked.
        GameState Make(ulong seed) => WeaponScene(seed, "item.weapon.warhammer", []);
        var move = new MoveCommand(P1, Direction.SE);
        // The first roll (E3's) a plain hit: the seed is judged on it alone, as before Task 6 E4 rolled too.
        static bool FirstHits(StepResult x) =>
            x.Ok && x.Events.OfType<AttackRolled>().First().Result is { Hit: true, Crit: false };
        var s = Make(WeaponFixtures.SeedWhere(Make, x => Engine.Apply(x, move, WR), FirstHits));
        Assert.Equal([E3, E4], Queries.Provokers(WR, s, P1, Direction.SE, false).ToArray());

        var r = Engine.Apply(s, move, WR);
        Assert.True(r.Ok, r.Error.ToString());
        Assert.Equal([E3], Attackers(r));
        Assert.Single(r.Events.OfType<VerbFired>(), v => v.Verb == Items.VerbIds.Push && v.Result == VerbResult.Applied);
        Assert.Equal(new UnitMoved(P1, P(2, 1), P(3, 1)), Assert.Single(r.Events.OfType<UnitMoved>()));
        Assert.Equal(P(3, 1), r.State.FindUnit(P1)!.Pos);
        Assert.True(Used(r.State, E3));
        Assert.False(Used(r.State, E4));
    }

    [Fact]
    public void An_OA_that_kills_the_dragged_unit_ends_the_step()
    {
        // P1 grapples its ally P2 (1 HP, exposed) at (3,1), behind it on E3's line (1,1) -> (2,1), and drags it on the step
        // SE. E3's spear hits P1 and its Skewer kills P2: the drag has nothing to drag (NothingToDrag), so the step can no
        // longer be taken. Before Task 6 the walk went on to E4 and Walked reached Step's throw; now the command ends,
        // accepted, with no step.
        var drag = new MoveCommand(P1, Direction.SE, Drag: true);
        GameState Make(ulong seed)
        {
            var s = WeaponScene(seed, "item.weapon.spear", [U(2, 3, 1) with { Hp = 1 }], P2);
            var (_, next, outcome, _) = Conditions.Run(
                WR, s, new ConditionApplication(Catalogue.Grappled, P2, new EffectSource(P1), ConditionEntry.SkillAction));
            Assert.Equal(ConditionOutcomeKind.Applied, outcome.Kind);
            return next;
        }

        // The seed is found on E3's OA alone (before Task 6 the whole step threw).
        var s = Make(WeaponFixtures.SeedWhere(
            Make,
            x =>
            {
                var (events, next) = Resolution.Opportunity(WR, x, E3, Oa, P1);
                return new StepResult(next, events, CommandError.None);
            },
            x => x.Events.Contains(new UnitDied(P2, P(3, 1))) && x.State.FindUnit(P1) is not null));
        Assert.Equal([E3, E4], Queries.Provokers(WR, s, P1, Direction.SE, true).ToArray());
        var before = s.FindUnit(P1)!.Budget;

        var r = Engine.Apply(s, drag, WR);
        Assert.True(r.Ok, r.Error.ToString());
        Assert.Equal([E3], Attackers(r));
        Assert.Single(r.Events.OfType<VerbFired>(), v => v.Verb == TurnKeys.Skewer && v.Result == VerbResult.Applied);
        Assert.Contains(new UnitDied(P2, P(3, 1)), r.Events);
        Assert.DoesNotContain(r.Events, e => e is UnitMoved or ForcedMoved);
        var after = r.State.FindUnit(P1)!;
        Assert.Equal(P(2, 1), after.Pos);
        Assert.Equal((before.MovementUsed, before.SquaresMoved), (after.Budget.MovementUsed, after.Budget.SquaresMoved));
        Assert.False(Used(r.State, E4));
        Assert.Null(r.State.Pending);
        Assert.Null(r.State.Ended);
    }

    // --- Preview equals resolution (Review Focus 5) ---

    public static TheoryData<string> Steps => new() { "orbit", "diagonal", "ally" };

    [Theory]
    [MemberData(nameof(Steps))]
    public void The_attackers_equal_Queries_Provokers_and_the_expected_set(string step)
    {
        // Every policy is always; the mover's 17 HP outlasts two unarmed strikes (1 each, a crit too: no dice).
        // M1-16d-1: OAs are weapon attacks (unarmed strike, owner answer 9).
        var (s, dir, expected) = step switch
        {
            // P1 (2,2) orbits E3 (3,2) stepping N to (2,1), and leaves E4 (1,3).
            "orbit" => (Fight(Hero(1, 2, 2), Foe(3, 3, 2), Foe(4, 1, 3)), Direction.N, new[] { E4 }),

            // P1 (2,2) steps NW to (1,1), leaving both E3 (3,2) and E4 (2,3); E5 (0,0) is entered.
            "diagonal" => (Fight(Hero(1, 2, 2), Foe(3, 3, 2), Foe(4, 2, 3), Foe(5, 0, 0)), Direction.NW, new[] { E3, E4 }),

            // P1 (2,2) steps SW to (1,3), leaving E3 (3,2) and its ally P2 (2,1), which holds the OA too.
            "ally" => (Fight(Hero(1, 2, 2), Hero(2, 2, 1, FullHp, Oa), Foe(3, 3, 2)), Direction.SW, new[] { E3 }),
            _ => throw new ArgumentException(step),
        };

        var provokers = Queries.Provokers(R, s, P1, dir, false).ToArray();
        var r = Ok(s, Move(dir));
        Assert.Equal(expected, provokers);
        Assert.Equal(expected, Attackers(r));
        Assert.IsType<UnitMoved>(r.Events[^1]);
    }

    // M1-19a: the content's own record, react.opportunity, attacks for the unit that holds it and for no other.
    [Fact]
    public void The_shipped_opportunity_attack_fires_for_its_holder_only()
    {
        var r = Ok(Fight(Hero(1, 2, 2), Foe(3, 3, 2, 12, "react.opportunity"), Foe(4, 3, 1, 12, Disengage)), Move(Direction.W));

        Assert.Equal([E3], Attackers(r));
        Assert.True(Used(r.State, E3));
        Assert.False(Used(r.State, E4));
    }
}
