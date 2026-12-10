using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using ConditionApplication = Dungeon.Core.Conditions.ConditionApplication;
using ConditionEntry = Dungeon.Core.Conditions.ConditionEntry;
using ConditionInsert = Dungeon.Core.Conditions.ConditionInsert;
using Conditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// M1-16d-2 Task 5 (lead's calls 10 and 11; W 7.1 :670, W 8): the Receive take <see cref="Reactions.TakeGuard"/> and the
/// Receive attack <see cref="Resolution.Receive"/>, called directly on a prepared post-step state (no engine hook yet).
/// The pike hero H (1, Strength 1: the pike is heavy, and Strength 0 is Strained) stands at (2,2); the mover M (2, a tough
/// foe holding nothing) has stepped to (4,2), distance 2, on its own turn. Every row is a distance-2 pike row: no legal M1
/// step reaches a distance-1 (haft) Receive (the Task 4 ruling), so no resolution row here depends on one.
/// Task 6a adds the engine-level split-drift guard <see cref="Step_matches_Walked_on_a_step_with_no_receiver"/>.
/// Task 6b (lead's calls 3, 4, 9 and 30; owner answers 10 and 12) adds the enter stage through
/// <see cref="Engine.Apply(GameState, Command, RulesContext)"/>: on the wider field, the pike hero H at (2,2) and the
/// enemy mover M at (5,2), which steps W to (4,2) on its turn, entering H's reach from distance 3. The engine rows are
/// distance-2 pike entries, every step one that <c>Engine.CheckStep</c> accepts (no corner cut).
/// </summary>
public class ReceiveTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId M = new(2);

    private const string Pike = "item.weapon.pike";
    private const string Receive = "verb.receive";

    private static readonly RulesContext R = RulesWith([AbilityFixtures.Opportunity(), TraitCharge, PushOne]);

    private static readonly GridMap Open = GridMap.Parse(".......", ".......", ".......", ".......", ".......");

    // H with a pike at (2,2), M at (4,2) after its step; a fight on M's turn.
    private static GameState Scene(ulong seed)
    {
        var s = GameState.Create(Open, [Hero(1, 2, 2, str: 1), ToughFoe(2, 4, 2)], seed);
        return InFight(Arm(R, s, H, Pike), M, H);
    }

    private static GameState Insert(GameState s, string condition, UnitId holder) =>
        Conditions.Insert(R, s, condition, holder, new EffectSource(holder), ConditionInsert.None).Next;

    private static GameState Edit(GameState s, UnitId unit, Func<Unit, Unit> edit)
    {
        var u = s.FindUnit(unit)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), edit(u)) };
    }

    private static (ImmutableArray<GameEvent> Events, GameState Next) Received(GameState s) => Resolution.Receive(R, s, H, M);

    private static AttackResult Roll((ImmutableArray<GameEvent> Events, GameState Next) r) =>
        r.Events.OfType<AttackRolled>().Single().Result;

    // The first state `make` builds from a seed whose Receive is `wanted`.
    private static GameState Seeded(Func<ulong, GameState> make, Func<(ImmutableArray<GameEvent> Events, GameState Next), bool> wanted)
    {
        for (ulong seed = 1; seed < 2000; seed++)
        {
            if (wanted(Received(make(seed))))
            {
                return make(seed);
            }
        }

        throw new InvalidOperationException("No seed gives the wanted Receive.");
    }

    [Fact]
    public void A_Receive_is_a_reaction_attack_with_the_pike()
    {
        var s = Scene(1);
        Assert.False(s.FindUnit(H)!.Budget.ReactionUsed);

        var r = Received(s);

        Assert.Equal(
            [typeof(ReactionTaken), typeof(AttackDeclared), typeof(AttackRolled)],
            r.Events.Take(3).Select(e => e.GetType()).ToArray());
        Assert.Equal(new ReactionTaken(H, Receive), r.Events[0]);
        var declared = (AttackDeclared)r.Events[1];
        Assert.Equal(
            (H, M, AttackRole.Receive, Pike, AttackKind.Reach),
            (declared.Source, declared.Target, declared.Role, declared.Weapon, declared.AttackMode));
        Assert.Single(r.Events.OfType<ReactionTaken>());
        Assert.True(r.Next.FindUnit(H)!.Budget.ReactionUsed);

        // No pool is spent and no ability is paid: a Receive is a verb, not an ability use.
        Assert.DoesNotContain(r.Events, e => e is AbilityCostPaid or AbilityUsed or AbilityResolved);
        Assert.Equal(s.FindUnit(H)!.Spent, r.Next.FindUnit(H)!.Spent);
        Assert.Null(r.Next.Resolution);
        Assert.Null(r.Next.Pending);
    }

    [Fact]
    public void A_Receive_raises_no_VerbFired_and_no_marker()
    {
        // Lead's call 10: on a hit, where LandWeapon would fire an own-turn verb, the Receive fires none.
        var s = Seeded(Scene, r => Roll(r).Hit);
        var r = Received(s);

        Assert.True(Roll(r).Hit);
        Assert.Contains(r.Events, e => e is DamageRolled);
        Assert.DoesNotContain(r.Events, e => e is OpportunityAttacked);
        Assert.DoesNotContain(r.Events, e => e is VerbFired);
    }

    [Fact]
    public void A_Receive_from_Hidden_ends_Hidden()
    {
        var s = Insert(Scene(1), Catalogue.Hidden, H);
        Assert.True(Conditions.HoldsHidden(s, H));

        var r = Received(s);

        Assert.Equal(RollMode.Advantage, r.Events.OfType<AttackDeclared>().Single().RollMode);
        var ended = Assert.IsType<ConditionEnded>(r.Events[^1]);
        Assert.Equal((Catalogue.Hidden, H), (ended.ConditionId, ended.Holder));
        Assert.False(Conditions.HoldsHidden(r.Next, H));
    }

    [Fact]
    public void A_crawling_mover_at_reach_2_is_received_at_disadvantage()
    {
        // Prone gives disadvantage to an attack that is not adjacent (notAdjacent): the Receive is at distance 2.
        var plain = Received(Scene(1));
        Assert.Equal(RollMode.Normal, plain.Events.OfType<AttackDeclared>().Single().RollMode);

        var r = Received(Insert(Scene(1), Conditions.ProneId, M));
        Assert.Equal(RollMode.Disadvantage, r.Events.OfType<AttackDeclared>().Single().RollMode);
    }

    public static TheoryData<string> DeadGuards => ["not in the state", "no pike", "reaction used", "noReaction"];

    // Task 6a (a split-drift guard; pin: passes at HEAD): with no receiver, the planner's direct step Engine.Step and the
    // engine's move (Engine.Apply, the leave walk, Moved and ShrineAfter) give equal events and equal saves, on a plain step
    // and on a step onto a shrine. H has no weapon and steps E from (4,2); the foe M stands far off at (0,0).
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Step_matches_Walked_on_a_step_with_no_receiver(bool shrine)
    {
        var map = GridMap.Parse(".......", ".......", shrine ? ".....*." : ".......", ".......", ".......");
        var s = InFight(GameState.Create(map, [Hero(1, 4, 2), ToughFoe(2, 0, 0)], 1), H, M);
        var move = new MoveCommand(H, Direction.E);

        var (events, stepped) = Engine.Step(R, s, move);
        var applied = Step(R, s, H, Direction.E);

        Assert.Equal(new GridPos(5, 2), stepped.FindUnit(H)!.Pos);
        Assert.Equal(shrine, events.Any(e => e is DecisionRequested { Decision.Kind: DecisionKind.ShrineBoon }));
        Assert.Equal(events.Length, applied.Events.Length);
        for (int i = 0; i < events.Length; i++)
        {
            if (events[i] is DecisionRequested { Decision: var mine } && applied.Events[i] is DecisionRequested { Decision: var theirs })
            {
                // PendingDecision compares Options by reference.
                Assert.Equal(mine.Options.ToArray(), theirs.Options.ToArray());
                Assert.Equal(mine, theirs with { Options = mine.Options });
            }
            else
            {
                Assert.Equal(events[i], applied.Events[i]);
            }
        }

        Assert.Equal(Snapshot.Save(applied.State), Snapshot.Save(stepped));
    }

    [Theory]
    [MemberData(nameof(DeadGuards))]
    public void TakeGuard_throws_when_the_guard_is_not_live(string row)
    {
        // The positive control: the live guard is taken, ReactionUsed set, nothing else changed.
        var s = Scene(1);
        var taken = Reactions.TakeGuard(R, s, H, Receive);
        Assert.Equal(s.FindUnit(H)!.Budget with { ReactionUsed = true }, taken.FindUnit(H)!.Budget);
        Assert.Equal(s.FindUnit(H)!.Spent, taken.FindUnit(H)!.Spent);
        Assert.Same(s.FindUnit(M), taken.FindUnit(M));
        Assert.Equal(s, taken with { Units = s.Units });

        var (dead, unit) = row switch
        {
            "not in the state" => (s, new UnitId(9)),
            "no pike" => (InFight(GameState.Create(Open, [Hero(1, 2, 2, str: 1), ToughFoe(2, 4, 2)], 1), M, H), H),
            "reaction used" => (Edit(s, H, u => u with { Budget = u.Budget with { ReactionUsed = true } }), H),
            "noReaction" => (Insert(s, Catalogue.Dazed, H), H),
            _ => throw new ArgumentOutOfRangeException(nameof(row)),
        };
        if (row == "noReaction")
        {
            Assert.True(Conditions.HasFlag(R, dead, H, Conditions.NoReactionFlag));
        }

        Assert.Throws<InvalidOperationException>(() => Reactions.TakeGuard(R, dead, unit, Receive));
        Assert.Throws<InvalidOperationException>(() => Resolution.Receive(R, dead, unit, M));
    }

    // --- Task 6b: the enter stage through the engine ---

    private static readonly UnitId P3 = new(3);
    private static readonly UnitId X4 = new(4);
    private static readonly UnitId E5 = new(5);

    private const string Longsword = "item.weapon.longsword";

    private static readonly GridMap Field = GridMap.Parse(".........", ".........", ".........", ".........", ".........", ".........", ".........");

    private static GridPos P(int x, int y) => new(x, y);

    // A profile-less enemy on the hero block (Strength 1) with table HP 60: it holds a pike as a hero does (lead's call 8).
    private static Unit EnemyPike(int id, int x, int y)
    {
        var block = Hero(id, x, y, str: 1);
        return block with { Faction = Faction.Enemy, Stats = block.Stats with { HpTier = HpTier.Table, TableHp = 60 }, Hp = 60 };
    }

    // H (pike, (2,2)), M (a tough foe at `from`), then `extra`, on `map`; a fight on M's turn, H next, then the extras.
    private static GameState Entering(ulong seed, GridMap? map = null, GridPos? from = null, params Unit[] extra)
    {
        var at = from ?? P(5, 2);
        var s = GameState.Create(map ?? Field, [Hero(1, 2, 2, str: 1), ToughFoe(2, at.X, at.Y), .. extra], seed);
        return InFight(Arm(R, s, H, Pike), [M, H, .. extra.Select(u => u.Id)]);
    }

    // The enemy pike E5 at (2,2) and the party mover X4 at (5,2) (the hero when `hero`, with `hp`), on `map`; X4's turn.
    private static GameState Reversed(ulong seed, GridMap map, int? hp = null, bool hero = false)
    {
        var mover = Hero(4, 5, 2);
        var s = GameState.Create(map, [mover with { Hp = hp ?? mover.Hp }, EnemyPike(5, 2, 2)], seed, hero: hero ? X4 : null);
        return InFight(Arm(R, s, E5, Pike), X4, E5);
    }

    private static StepResult West(GameState s, UnitId mover) => Step(R, s, mover, Direction.W);

    private static StepResult Moves(GameState s) => West(s, M);

    private static bool Received(StepResult r, UnitId holder) => r.Events.Contains(new ReactionTaken(holder, Receive));

    private static int IndexOf(StepResult r, Func<GameEvent, bool> match)
    {
        for (int i = 0; i < r.Events.Length; i++)
        {
            if (match(r.Events[i]))
            {
                return i;
            }
        }

        return -1;
    }

    private static bool Used(GameState s, UnitId unit) => s.FindUnit(unit)!.Budget.ReactionUsed;

    private static GameState Insert(GameState s, string condition, UnitId holder, UnitId source) =>
        Conditions.Insert(R, s, condition, holder, new EffectSource(source), ConditionInsert.None).Next;

    // `held` grappled by `holder`.
    private static GameState Grapple(GameState s, UnitId held, UnitId holder)
    {
        var (_, next, outcome, _) = Conditions.Run(
            R, s, new ConditionApplication(Catalogue.Grappled, held, new EffectSource(holder), ConditionEntry.SkillAction));
        Assert.Equal(Dungeon.Core.Conditions.ConditionOutcomeKind.Applied, outcome.Kind);
        return next;
    }

    // The control every exemption and policy row leans on: the plain entry is received.
    private static void AssertReceived(StepResult r, UnitId holder, UnitId mover)
    {
        Assert.True(Received(r, holder));
        var declared = Assert.Single(r.Events.OfType<AttackDeclared>(), d => d.Role == AttackRole.Receive);
        Assert.Equal((holder, mover), (declared.Source, declared.Target));
        Assert.True(Used(r.State, holder));
    }

    // No Receive, and the holder's reaction kept.
    private static void AssertNotReceived(StepResult r, UnitId holder)
    {
        Assert.DoesNotContain(r.Events, e => e is ReactionTaken { AbilityId: Receive } t && t.Reactor == holder);
        Assert.DoesNotContain(r.Events, e => e is AttackDeclared { Role: AttackRole.Receive } d && d.Source == holder);
        Assert.False(Used(r.State, holder));
    }

    [Fact]
    public void Entering_reach_2_is_received_after_the_step()
    {
        var s = Entering(1);
        var before = s.FindUnit(M)!.Budget;

        var r = Moves(s);

        Assert.Equal(new UnitMoved(M, P(5, 2), P(4, 2)), r.Events[0]);
        Assert.Equal(new ReactionTaken(H, Receive), r.Events[1]);
        Assert.IsType<AttackDeclared>(r.Events[2]);
        AssertReceived(r, H, M);
        Assert.Single(r.Events.OfType<UnitMoved>());
        var after = r.State.FindUnit(M)!;
        Assert.Equal(P(4, 2), after.Pos);
        Assert.Equal(before.MovementUsed + 1, after.Budget.MovementUsed);
        Assert.Equal(before.SquaresMoved + 1, after.Budget.SquaresMoved);
        Assert.Null(r.State.Pending);
        Assert.Null(r.State.Moving);
        Assert.Null(r.State.Resolution);
    }

    [Fact]
    public void Moving_2_to_1_inside_a_pike_zone_is_not_received()
    {
        // Positive control: Entering_reach_2_is_received_after_the_step.
        var r = Moves(Entering(1, from: P(4, 2)));

        Assert.Equal([typeof(UnitMoved)], Types(r));
        Assert.Equal(P(3, 2), r.State.FindUnit(M)!.Pos);
        AssertNotReceived(r, H);
    }

    [Fact]
    public void An_OA_and_a_Receive_on_one_step_fire_in_that_order()
    {
        // A (P3, unarmed, holding the fixture OA) at (6,2) is left; B (H, the pike) at (2,2) is entered.
        var s = Entering(1, extra: [Reacting(Hero(3, 6, 2))]);

        var r = Moves(s);

        int oa = IndexOf(r, e => e is OpportunityAttacked { Reactor: var a } && a == P3);
        int moved = IndexOf(r, e => e is UnitMoved);
        int receive = IndexOf(r, e => e == new ReactionTaken(H, Receive));
        Assert.True(oa >= 0);
        Assert.True(oa < moved);
        Assert.True(moved < receive);
        Assert.True(Used(r.State, P3));
        Assert.True(Used(r.State, H));
    }

    [Fact]
    public void Two_receivers_fire_in_id_order_each_spending_its_own_reaction()
    {
        // H (1) at (2,3) and P3 (3) at (6,3); M steps S from (4,0) to (4,1), entering both reach-2 zones from distance 3.
        var s = GameState.Create(Field, [Hero(1, 2, 3, str: 1), ToughFoe(2, 4, 0), Hero(3, 6, 3, str: 1)], 1);
        s = InFight(Arm(R, Arm(R, s, H, Pike), P3, Pike), M, H, P3);

        var r = Step(R, s, M, Direction.S);

        Assert.True(IndexOf(r, e => e == new ReactionTaken(H, Receive)) < IndexOf(r, e => e == new ReactionTaken(P3, Receive)));
        Assert.Equal(2, r.Events.Count(e => e is AttackDeclared { Role: AttackRole.Receive }));
        Assert.True(Used(r.State, H));
        Assert.True(Used(r.State, P3));
    }

    // --- Test 7: the one reaction shared by the OA and Receive ---

    [Fact]
    public void A_Receive_spent_on_entry_leaves_no_OA_on_leave()
    {
        // H holds the pike and the fixture OA. M enters at (4,2), is Received, then steps E back out to (5,2).
        var s = Reacting(Entering(1), H);
        var entered = Moves(s);
        AssertReceived(entered, H, M);

        // Positive control: with the reaction unused, the leaving step provokes H.
        var fresh = Edit(entered.State, H, u => u with { Budget = u.Budget with { ReactionUsed = false } });
        Assert.Equal([H], Queries.Provokers(R, fresh, M, Direction.E, false).ToArray());

        var left = Step(R, entered.State, M, Direction.E);

        Assert.Equal([typeof(UnitMoved)], Types(left));
        Assert.Equal(P(5, 2), left.State.FindUnit(M)!.Pos);
    }

    [Fact]
    public void An_OA_spent_on_leave_leaves_no_Receive_on_entry()
    {
        // Pin: passes at HEAD; positive control: Entering_reach_2_is_received_after_the_step. M at (4,2) leaves E to (5,2)
        // (H's OA), then steps W back in.
        var s = Reacting(Entering(1, from: P(4, 2)), H);
        var left = Step(R, s, M, Direction.E);
        Assert.Contains(left.Events, e => e is OpportunityAttacked { AbilityId: AbilityFixtures.OpportunityAttack });
        Assert.True(Used(left.State, H));

        var r = Moves(left.State);

        Assert.Equal([typeof(UnitMoved)], Types(r));
        Assert.DoesNotContain(r.Events, e => e is AttackDeclared { Role: AttackRole.Receive });
    }

    [Fact]
    public void A_reaction_spent_this_round_leaves_no_Receive_and_spends_nothing()
    {
        // Pin: passes at HEAD; positive control: Entering_reach_2_is_received_after_the_step.
        var s = Edit(Entering(1), H, u => u with { Budget = u.Budget with { ReactionUsed = true } });

        var r = Moves(s);

        Assert.Equal([typeof(UnitMoved)], Types(r));
        Assert.Equal(s.FindUnit(H), r.State.FindUnit(H));
    }

    // --- Ending the walk (lead's call 3) ---

    [Fact]
    public void A_Receive_that_kills_the_mover_keeps_the_step_and_stops_later_receivers()
    {
        // As the two-receiver row, M on 1 HP: H's Receive kills it, so P3 never reacts. A second foe (6) far off keeps the
        // fight going and takes the turn M's death passes on, so no turn start resets H's or P3's reaction.
        GameState Make(ulong seed)
        {
            var s = GameState.Create(
                Field, [Hero(1, 2, 3, str: 1), ToughFoe(2, 4, 0) with { Hp = 1 }, Hero(3, 6, 3, str: 1), ToughFoe(6, 8, 6)], seed);
            return InFight(Arm(R, Arm(R, s, H, Pike), P3, Pike), M, new UnitId(6), H, P3);
        }

        var r = Step(R, Make(SeedWhere(Make, x => Step(R, x, M, Direction.S), x => x.Events.Any(e => e is UnitDied))), M, Direction.S);

        Assert.Single(r.Events.OfType<UnitMoved>());
        Assert.True(IndexOf(r, e => e is UnitMoved) < IndexOf(r, e => e == new ReactionTaken(H, Receive)));
        Assert.Contains(r.Events, e => e is UnitDied { Unit: var dead } && dead == M);
        Assert.Null(r.State.FindUnit(M));
        Assert.Single(r.Events.OfType<ReactionTaken>());
        Assert.True(Used(r.State, H));
        Assert.False(Used(r.State, P3));
    }

    [Fact]
    public void A_Receive_that_kills_the_last_hero_ends_the_run_last()
    {
        // The enemy pike E5 Receives the hero X4 (1 HP) stepping onto a shrine at (4,2).
        var map = GridMap.Parse(".........", ".........", "....*....", ".........", ".........");
        var r = West(Reversed(SeedWhere(x => Reversed(x, map, 1, true), x => West(x, X4), x => x.State.Ended is not null), map, 1, true), X4);

        Assert.True(IndexOf(r, e => e is UnitMoved) < IndexOf(r, e => e == new ReactionTaken(E5, Receive)));
        Assert.IsType<RunEnded>(r.Events[^1]);
        Assert.NotNull(r.State.Ended);
        Assert.DoesNotContain(r.Events, e => e is DecisionRequested);
        Assert.Null(r.State.Pending);
    }

    [Fact]
    public void A_Receive_on_a_shrine_square_asks_the_shrine_after_the_walk()
    {
        // The hero X4 steps onto the shrine at (4,2), entering E5's reach; the Receive hits and the run goes on.
        var map = GridMap.Parse(".........", ".........", "....*....", ".........", ".........");
        var r = West(
            Reversed(SeedWhere(x => Reversed(x, map, hero: true), x => West(x, X4), x => x.State.Ended is null && PlainHit(x)), map, hero: true),
            X4);

        Assert.True(PlainHit(r));
        int moved = IndexOf(r, e => e is UnitMoved);
        int receive = IndexOf(r, e => e == new ReactionTaken(E5, Receive));
        int damage = IndexOf(r, e => e is DamageDealt);
        int shrine = IndexOf(r, e => e is DecisionRequested { Decision.Kind: DecisionKind.ShrineBoon });
        Assert.True(moved < receive);
        Assert.True(receive < damage);
        Assert.True(damage < shrine);
        Assert.Equal(DecisionKind.ShrineBoon, r.State.Pending?.Kind);
        Assert.Null(r.State.Moving);
    }

    [Fact]
    public void A_Receive_kill_on_a_shrine_raises_no_shrine_decision()
    {
        // X4 (a party unit, not the hero, 1 HP) steps onto the shrine and dies to E5's Receive: the run goes on, no shrine.
        var map = GridMap.Parse(".........", ".........", "....*....", ".........", ".........");
        var r = West(Reversed(SeedWhere(x => Reversed(x, map, 1), x => West(x, X4), x => x.Events.Any(e => e is UnitDied)), map, 1), X4);

        Assert.Contains(r.Events, e => e is UnitDied { Unit: var dead } && dead == X4);
        Assert.Null(r.State.Ended);
        Assert.Null(r.State.Pending);
        Assert.DoesNotContain(r.Events, e => e is DecisionRequested);
    }

    // --- Exemptions through the engine (owner answer 12; positive control: Entering_reach_2_is_received_after_the_step) ---

    [Fact]
    public void Disengage_frees_the_mover_from_Receive()
    {
        var s = Edit(Entering(1), M, u => u with { Budget = u.Budget with { Disengaged = true } });
        AssertNotReceived(Moves(s), H);
    }

    [Fact]
    public void A_Hidden_mover_is_not_received()
    {
        var s = Insert(Entering(1), Catalogue.Hidden, M, M);
        Assert.True(Conditions.HoldsHidden(s, M));
        AssertNotReceived(Moves(s), H);
    }

    [Fact]
    public void A_fleeing_frightened_mover_is_not_received()
    {
        // M is Frightened of P3 at (8,2), seen from (5,2): the step W is fleeing.
        var plain = Entering(1, extra: [Hero(3, 8, 2)]);
        AssertReceived(Moves(plain), H, M);

        var s = Insert(plain, Catalogue.Frightened, M, P3);
        Assert.True(Conditions.FearExempt(R, s, M, P(5, 2)));
        AssertNotReceived(Moves(s), H);
    }

    [Fact]
    public void A_minion_entering_is_not_received_and_the_reaction_is_kept()
    {
        // Owner answer 10. Pin: passes at HEAD; positive control: Entering_reach_2_is_received_after_the_step.
        var r = Moves(Edit(Entering(1), M, u => u with { Rank = UnitRank.Minion }));

        Assert.Equal([typeof(UnitMoved)], Types(r));
        AssertNotReceived(r, H);
    }

    // --- Movement that is not an own step into the zone (positive control: Entering_reach_2_is_received_after_the_step) ---

    [Fact]
    public void Forced_movement_into_a_zone_is_not_received()
    {
        // Pin: passes at HEAD. P3 (Str 2, a longsword) at (6,2) pushes M from (5,2) to (4,2) on P3's own turn.
        GameState Make(ulong seed)
        {
            var pusher = Hero(3, 6, 2, str: 2) with { Abilities = [.. Hero(3, 6, 2).Abilities.Append(PushOneId).Order(StringComparer.Ordinal)] };
            var s = GameState.Create(Field, [Hero(1, 2, 2, str: 1), ToughFoe(2, 5, 2), pusher], seed);
            s = Give(Arm(R, Arm(R, s, H, Pike), P3, Longsword), M, AbilityFixtures.Exposed);
            return InFight(s, P3, M, H);
        }

        var push = new UseAbilityCommand(P3, PushOneId, new UnitsTarget([M]));
        var r = Engine.Apply(Make(SeedWhere(Make, x => Engine.Apply(x, push, R), PlainHit)), push, R);

        Assert.Contains(r.Events, e => e is ForcedMoved { Kind: ForcedKind.Push });
        Assert.Equal(P(4, 2), r.State.FindUnit(M)!.Pos);
        AssertNotReceived(r, H);
    }

    [Fact]
    public void Stand_and_Escape_are_never_received()
    {
        // Pin: passes at HEAD. M stands and escapes at (4,2), inside H's reach; neither is a step.
        var prone = Insert(Entering(1, from: P(4, 2)), Catalogue.Prone, M, M);
        var stood = Engine.Apply(prone, new StandCommand(M), R);
        Assert.True(stood.Ok, stood.Error.ToString());
        AssertNotReceived(stood, H);

        var held = Grapple(Entering(1, from: P(4, 2), extra: [Hero(3, 5, 2)]), M, P3);
        var escaped = Engine.Apply(held, new EscapeCommand(M, Skill.Athletics), R);
        Assert.True(escaped.Ok, escaped.Error.ToString());
        AssertNotReceived(escaped, H);
    }

    [Fact]
    public void An_out_of_combat_step_is_never_received()
    {
        // Pin: passes at HEAD. The hero X4 steps W from (5,2) into E5's reach with no fight.
        var fight = Reversed(1, Field, hero: true);
        AssertReceived(West(fight, X4), E5, X4);

        var calm = fight with { Combat = null };
        var r = West(calm, X4);

        Assert.Equal(P(4, 2), r.State.FindUnit(X4)!.Pos);
        AssertNotReceived(r, E5);
    }

    [Fact]
    public void The_drag_holders_step_is_received_and_the_follow_is_not()
    {
        // M at (3,3) drags X4 (a hero it grapples, at (2,3)) E: M enters P3's reach ((6,3), from distance 3 to 2); X4
        // follows into (3,3), entering the enemy pike E5's reach ((5,5), from distance 3 to 2), by forced movement.
        var s = GameState.Create(Field, [ToughFoe(2, 3, 3), Hero(3, 6, 3, str: 1), Hero(4, 2, 3), EnemyPike(5, 5, 5)], 1);
        s = Grapple(InFight(Arm(R, Arm(R, s, P3, Pike), E5, Pike), M, P3, X4, E5), X4, M);

        var r = Engine.Apply(s, new MoveCommand(M, Direction.E, Drag: true), R);

        Assert.True(r.Ok, r.Error.ToString());
        Assert.Contains(r.Events, e => e is ForcedMoved { Kind: ForcedKind.Drag });
        Assert.Equal((P(4, 3), P(3, 3)), (r.State.FindUnit(M)!.Pos, r.State.FindUnit(X4)!.Pos));
        AssertReceived(r, P3, M);
        AssertNotReceived(r, E5);
    }

    // --- Policy (lead's call 9; positive control: Entering_reach_2_is_received_after_the_step) ---

    [Fact]
    public void A_Receive_kept_by_policy_never_spends_nothing()
    {
        // Pin: passes at HEAD.
        var set = Engine.Apply(Entering(1), new SetReactionPolicyCommand(H, Receive, ReactionMode.Never), R);
        Assert.True(set.Ok, set.Error.ToString());

        var r = Moves(set.State);

        Assert.Equal([typeof(UnitMoved)], Types(r));
        AssertNotReceived(r, H);
    }

    [Fact]
    public void A_non_party_ask_me_Receive_does_not_fire()
    {
        // Pin: passes at HEAD. A hand-made state: the enemy pike E5 on askMe (a command refuses it, AskMeIsPartyOnly).
        var plain = Reversed(1, Field);
        AssertReceived(West(plain, X4), E5, X4);

        var s = Edit(plain, E5, u => u with { Reactions = [new ReactionSetting(Receive, ReactionMode.AskMe)] });
        var r = West(s, X4);

        Assert.Equal([typeof(UnitMoved)], Types(r));
        AssertNotReceived(r, E5);
        Assert.Null(r.State.Pending);
        Assert.Null(r.State.Moving);
    }

    // --- The walk itself ---

    [Fact]
    public void A_displaced_mover_stops_the_enter_walk_and_skips_the_shrine()
    {
        // Lead's call 3: M entered (4,2), a shrine, from (5,2), but now stands on (4,3) (displaced). H at (2,2) would still
        // Receive it there, so only the walk's square check keeps it out.
        var map = GridMap.Parse(".........", ".........", "....*....", ".........", ".........");
        var s = Edit(Entering(1, map), M, u => u with { Pos = P(4, 3) });
        Assert.True(Threat.Receives(R, s, s.FindUnit(M)!, s.FindUnit(H)!, P(5, 3), null));
        var move = new MoveCommand(M, Direction.W);
        var events = ImmutableArray.CreateBuilder<GameEvent>();

        var walked = Engine.ReceiveWalk(R, s, move, P(5, 2), [H], events);
        var after = Engine.ShrineAfter(walked, M, P(4, 2), events);

        Assert.Same(s, walked);
        Assert.Same(s, after);
        Assert.Empty(events);
        Assert.False(Used(after, H));

        // Positive control: on the entered square the walk Receives, then the shrine asks.
        var on = Edit(s, M, u => u with { Pos = P(4, 2) });
        var received = Engine.ReceiveWalk(R, on, move, P(5, 2), [H], events);
        Assert.True(Used(received, H));
        Assert.NotNull(Engine.ShrineAfter(received, M, P(4, 2), events).Pending);
    }

    [Fact]
    public void A_Receive_never_leaves_a_resolution_frame()
    {
        // Lead's call 30: H on the off-turn policy always holds TraitCharge; a Receive hit pays it inline.
        GameState Make(ulong seed)
        {
            var s = Entering(seed);
            s = Edit(s, H, u => u with { Abilities = [.. u.Abilities.Append(TraitChargeId).Order(StringComparer.Ordinal)], OffTurnOnHit = OnHitPolicy.Always });
            return Give(s, M, AbilityFixtures.Exposed);
        }

        var r = Moves(Make(SeedWhere(Make, Moves, PlainHit)));

        AssertReceived(r, H, M);
        var paid = Assert.Single(r.Events.OfType<AbilityCostPaid>());
        Assert.Equal((H, TraitChargeId), (paid.User, paid.AbilityId));
        Assert.Equal(1, GameState.SpentCount(r.State.FindUnit(H)!.Spent, "pool.fight"));
        Assert.Null(r.State.Resolution);
        Assert.Null(r.State.Moving);
        Assert.Null(r.State.Pending);
    }
}
