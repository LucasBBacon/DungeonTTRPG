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
using ConditionInsert = Dungeon.Core.Conditions.ConditionInsert;
using Conditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// M1-16d-2 Task 5 (lead's calls 10 and 11; W 7.1 :670, W 8): the Receive take <see cref="Reactions.TakeGuard"/> and the
/// Receive attack <see cref="Resolution.Receive"/>, called directly on a prepared post-step state (no engine hook yet).
/// The pike hero H (1, Strength 1: the pike is heavy, and Strength 0 is Strained) stands at (2,2); the mover M (2, a tough
/// foe holding nothing) has stepped to (4,2), distance 2, on its own turn. Every row is a distance-2 pike row: no legal M1
/// step reaches a distance-1 (haft) Receive (the Task 4 ruling), so no resolution row here depends on one.
/// Task 6a adds the engine-level split-drift guard <see cref="Step_matches_Walked_on_a_step_with_no_receiver"/>.
/// </summary>
public class ReceiveTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId M = new(2);

    private const string Pike = "item.weapon.pike";
    private const string Receive = "verb.receive";

    private static readonly RulesContext R = Rules();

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
}
