using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;
using Dungeon.Sim.Tools;
using Xunit;

namespace Dungeon.Core.Tests;

// The classes share their names with their namespaces, so name them explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// M1-14a Task 5 (plan calls 4 and 6; AB 7.2; owner ruling 5): Shove (push 1, or Prone) and grapple, read from the
/// repository's content; the size rule for every faction; one grapple per holder, refused
/// <see cref="CommandError.AlreadyGrappling"/> before any roll for the grapple action and resisted
/// <see cref="ConditionResistReason.AlreadyGrappling"/> for any other grab; and <see cref="CommandError.AlreadyGrappled"/>.
/// </summary>
public class ShoveGrappleTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId P2 = new(2);
    private static readonly UnitId E3 = new(3);
    private static readonly UnitId E4 = new(4);

    private const string Shove = "act.shove";
    private const string ShoveProne = "act.shove_prone";
    private const string Grapple = "act.grapple";

    /// <summary>A fixture attack (Strength, trained) dealing a flat 1 bludgeoning, with a <c>cond.grappled</c> rider.</summary>
    private const string GrabStrike = "test.sg.grab_strike";

    private static readonly ContentSet Content = ContentLoader.Load(ContentDirectory.Read(Path.Combine(RepoRoot.Find(), "content")));

    private static readonly RulesContext R = RulesContext.Create(
        Content,
        abilities:
        [
            new AbilityDefinition(
                AbilityFixtures.File, GrabStrike, AbilityKind.AtWill, new AbilityCost(CostKind.Action), null,
                new TargetSpec(TargetShape.Single, 1, 1, 0, false), new AttackResolve(new AttackSpec(Ability.Strength, true)),
                [new DamagePart(DamageType.Bludgeoning, 0, 0, 1)], [new AbilityEffect(Conditions.GrappledId, null, null, 0)], null),
        ]);

    private static readonly ImmutableArray<string> Held = [Grapple, Shove, ShoveProne, GrabStrike];

    private static GridPos P(int x, int y) => new(x, y);

    private static readonly GridMap Open = GridMap.Parse(".......", ".......", ".......", ".......", ".......");

    // P1 (party) at (2,2), P2 (party) at (3,2), E3 (enemy) at (2,3), E4 (enemy) at (1,3): each next to P1. Every unit
    // holds the actions. In a fight, in round 1, in the order given (P1 first by default).
    private static GameState Fight(ulong seed = 7, GridMap? map = null, int[]? order = null) =>
        AbilityFixtures.InCombat(
            GameState.Create(
                map ?? Open,
                [
                    Fixtures.U(1, 2, 2) with { Abilities = Held },
                    Fixtures.U(2, 3, 2) with { Abilities = Held },
                    new Unit(E3, P(2, 3), Faction.Enemy, [], Fixtures.EnemyStats, 12) { Abilities = Held },
                    new Unit(E4, P(1, 3), Faction.Enemy, [], Fixtures.EnemyStats, 12) { Abilities = Held },
                ],
                seed,
                hero: P1),
            order ?? [1, 2, 3, 4]);

    private static StepResult Apply(GameState s, Command c) => Engine.Apply(s, c, R);

    private static UseAbilityCommand On(UnitId user, string ability, UnitId target) => new(user, ability, new UnitsTarget([target]));

    private static void AssertRefused(GameState s, Command c, CommandError e)
    {
        var r = Apply(s, c);
        Assert.Equal(e, r.Error);
        Assert.Same(s, r.State);
        Assert.Empty(r.Events);
        if (c is UseAbilityCommand use)
        {
            Assert.Equal(e, AbilityUse.CheckTarget(R, s, use.User, use.AbilityId, use.Target));
        }
    }

    // The first seed (from `make`) whose command `c` is accepted and whose outcome meets `wanted`.
    private static (GameState Before, StepResult After) Seeded(Func<ulong, GameState> make, Command c, Func<StepResult, bool> wanted)
    {
        for (ulong seed = 1; seed < 2000; seed++)
        {
            var s = make(seed);
            var r = Apply(s, c);
            Assert.True(r.Ok, r.Error.ToString());
            if (wanted(r))
            {
                return (s, r);
            }
        }

        throw new InvalidOperationException("No seed gives the wanted outcome.");
    }

    private static bool Won(StepResult r) => r.Events.OfType<SkillContested>().Single().Success;

    private static bool Holds(GameState s, UnitId unit, string condition) =>
        s.Effects.Any(e => e.EffectId == condition && e.Holder == unit);

    private static GameState Grappling(GameState s, UnitId source, UnitId held)
    {
        var (_, next, outcome, _) = Conditions.Run(
            R, s, new ConditionApplication(Conditions.GrappledId, held, new EffectSource(source), ConditionEntry.SkillAction));
        Assert.Equal(ConditionOutcomeKind.Applied, outcome.Kind);
        return next;
    }

    private static GameState Edit(GameState s, UnitId id, Func<Unit, Unit> f)
    {
        var u = s.FindUnit(id)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), f(u)) };
    }

    // --- Shove ---

    [Fact]
    public void Shove_success_pushes_1_and_a_blocked_push_collides_for_2()
    {
        // AB 7.2: "A successful Shove: push 1". Away from P1 (2,2): E3 goes from (2,3) to (2,4).
        var (_, won) = Seeded(x => Fight(x), On(P1, Shove, E3), Won);
        Assert.Equal(P(2, 4), won.State.FindUnit(E3)!.Pos);
        Assert.Contains(new ForcedMoved(P1, E3, ForcedKind.Push, P(2, 3), P(2, 4), 1, ForcedStop.Full, null), won.Events);
        Assert.Equal(12, won.State.FindUnit(E3)!.Hp);
        Assert.Equal(1, won.State.FindUnit(P1)!.Budget.ActionsUsed);

        // A wall on (2,4): the push collides, a flat 2 bludgeoning (D-09), and E3 stays put.
        var walled = GridMap.Parse(".......", ".......", ".......", ".......", "..#....");
        var (_, blocked) = Seeded(x => Fight(x, walled), On(P1, Shove, E3), Won);
        Assert.Equal(P(2, 3), blocked.State.FindUnit(E3)!.Pos);
        Assert.Contains(new Collided(P1, E3, null, P(2, 3), 2), blocked.Events);
        Assert.Equal(10, blocked.State.FindUnit(E3)!.Hp);

        // A lost Shove moves nothing.
        var (_, lost) = Seeded(x => Fight(x), On(P1, Shove, E3), r => !Won(r));
        Assert.Equal(P(2, 3), lost.State.FindUnit(E3)!.Pos);
        Assert.DoesNotContain(lost.Events, e => e is ForcedMoved or Collided);
    }

    [Fact]
    public void Shove_prone_success_applies_Prone_and_failure_does_nothing()
    {
        var (_, won) = Seeded(x => Fight(x), On(P1, ShoveProne, E3), Won);
        var prone = Assert.Single(won.State.Effects, e => e.EffectId == Conditions.ProneId);
        Assert.Equal(E3, prone.Holder);
        Assert.Equal(P1, prone.Source.Unit);
        Assert.Equal(P(2, 3), won.State.FindUnit(E3)!.Pos);
        Assert.DoesNotContain(won.Events, e => e is ForcedMoved);

        var (before, lost) = Seeded(x => Fight(x), On(P1, ShoveProne, E3), r => !Won(r));
        Assert.Equal(before.Effects, lost.State.Effects);
        Assert.Equal(before.FindUnit(E3), lost.State.FindUnit(E3));
        Assert.Equal(1, lost.State.FindUnit(P1)!.Budget.ActionsUsed);
    }

    [Fact]
    public void Shove_on_an_ally_in_combat_is_allowed()
    {
        // Shove and grapple target any faction (plan call 5): P1 shoves P2, at (3,2), to (4,2).
        var (_, won) = Seeded(x => Fight(x), On(P1, Shove, P2), Won);
        Assert.Equal(P2, Assert.Single(won.Events.OfType<SkillContested>()).Against);
        Assert.Equal(P(4, 2), won.State.FindUnit(P2)!.Pos);
    }

    // --- Grapple ---

    [Fact]
    public void Grapple_success_links_Grappled_and_Grappling()
    {
        var (_, won) = Seeded(x => Fight(x), On(P1, Grapple, E3), Won);
        var grappled = Assert.Single(won.State.Effects, e => e.EffectId == Conditions.GrappledId);
        Assert.Equal(E3, grappled.Holder);
        Assert.Equal(P1, grappled.Source.Unit);
        var grappling = Assert.Single(won.State.Effects, e => e.EffectId == Conditions.GrapplingId);
        Assert.Equal(P1, grappling.Holder);

        // The link: ending the Grappled ends the Grappling.
        var (_, ended) = Conditions.End(R, won.State, grappled.Seq, ConditionEndReason.Ended);
        Assert.DoesNotContain(ended.Effects, e => e.EffectId == Conditions.GrapplingId);
    }

    [Fact]
    public void Grapple_failure_spends_the_action_only()
    {
        var (before, lost) = Seeded(x => Fight(x), On(P1, Grapple, E3), r => !Won(r));
        Assert.Equal(before.Effects, lost.State.Effects);
        Assert.Equal(before.FindUnit(E3), lost.State.FindUnit(E3));
        Assert.Equal(before.FindUnit(P1)!.Budget with { ActionsUsed = 1 }, lost.State.FindUnit(P1)!.Budget);
        Assert.Equal(1, Assert.Single(lost.Events.OfType<AbilityCostPaid>()).Charged.ActionsUsed);
        Assert.DoesNotContain(lost.Events, e => e is ConditionApplied or ConditionResisted);
    }

    // --- The size rule (Done when 1) ---

    [Fact]
    public void Shove_and_grapple_size_rule_refuses_two_sizes_larger_and_binds_every_faction()
    {
        // AB 7.2: "cannot target a unit more than one size larger than the user", whoever the user and target are.
        foreach (var id in new[] { Shove, ShoveProne, Grapple })
        {
            // A party user on an enemy and on an ally.
            foreach (var target in new[] { E3, P2 })
            {
                var large = Edit(Fight(), target, u => u with { Size = UnitSize.Large });
                Assert.Equal(CommandError.None, AbilityUse.CheckTarget(R, large, P1, id, new UnitsTarget([target])));
                Assert.True(Apply(large, On(P1, id, target)).Ok);
                var huge = Edit(Fight(), target, u => u with { Size = UnitSize.Huge });
                AssertRefused(huge, On(P1, id, target), CommandError.TargetTooLarge);
            }

            // An enemy user, on its turn, on a party unit; a Small enemy may not reach a Large one.
            var enemyTurn = Fight(order: [3, 1, 2, 4]);
            AssertRefused(Edit(enemyTurn, P1, u => u with { Size = UnitSize.Huge }), On(E3, id, P1), CommandError.TargetTooLarge);
            Assert.True(Apply(Edit(enemyTurn, P1, u => u with { Size = UnitSize.Large }), On(E3, id, P1)).Ok);
            var small = Edit(Edit(enemyTurn, E3, u => u with { Size = UnitSize.Small }), P1, u => u with { Size = UnitSize.Large });
            AssertRefused(small, On(E3, id, P1), CommandError.TargetTooLarge);
        }
    }

    // --- One grapple per holder (owner ruling 5) ---

    [Fact]
    public void A_second_grapple_by_a_grappler_is_AlreadyGrappling_before_any_roll()
    {
        // P1 already holds E3; a grapple on E4 is refused at no cost, with no draw.
        var s = Grappling(Fight(), P1, E3);
        AssertRefused(s, On(P1, Grapple, E4), CommandError.AlreadyGrappling);
        Assert.Equal(CommandError.AlreadyGrappling, AbilityUse.Preview(R, s, P1, Grapple, new UnitsTarget([E4])).Error);

        // Before AlreadyGrappled: a grapple on a unit someone else holds is still AlreadyGrappling for a grappler.
        var both = Grappling(s, P2, E4);
        AssertRefused(both, On(P1, Grapple, E4), CommandError.AlreadyGrappling);

        // Only the grapple action: the grappler's Shove still resolves.
        Assert.True(Apply(s, On(P1, Shove, E4)).Ok);
    }

    [Fact]
    public void Grappling_an_already_Grappled_unit_is_AlreadyGrappled()
    {
        // P2 holds E3; P1, who grapples nothing, may not grapple E3 too ("binary, one holder").
        var s = Grappling(Fight(), P2, E3);
        AssertRefused(s, On(P1, Grapple, E3), CommandError.AlreadyGrappled);
        Assert.Equal(CommandError.AlreadyGrappled, AbilityUse.Preview(R, s, P1, Grapple, new UnitsTarget([E3])).Error);

        // A Shove prone on the held unit is not refused.
        Assert.True(Apply(s, On(P1, ShoveProne, E3)).Ok);
    }

    [Fact]
    public void A_content_grab_by_a_grappler_is_resisted_AlreadyGrappling_and_the_first_link_survives()
    {
        // Plan call 6: a fixture attack with a cond.grappled rider is never refused; it rolls and deals damage, and only
        // its grab is resisted.
        Assert.Equal(CommandError.None, AbilityUse.CheckTarget(R, Grappling(Fight(), P1, E3), P1, GrabStrike, new UnitsTarget([E4])));
        var (before, hit) = Seeded(
            x => Grappling(Fight(x), P1, E3), On(P1, GrabStrike, E4), r => r.Events.Any(e => e is DamageDealt d && d.Target == E4));
        Assert.Contains(hit.Events, e => e is AttackRolled a && a.Target == E4);
        Assert.Equal(11, hit.State.FindUnit(E4)!.Hp);
        Assert.Contains(new ConditionResisted(Conditions.GrappledId, E4, new EffectSource(P1), ConditionResistReason.AlreadyGrappling), hit.Events);
        Assert.False(Holds(hit.State, E4, Conditions.GrappledId));

        // The first link survives: E3's Grappled and P1's one Grappling.
        Assert.Equal(before.Effects.Single(e => e.EffectId == Conditions.GrappledId), Assert.Single(hit.State.Effects, e => e.EffectId == Conditions.GrappledId));
        Assert.Single(hit.State.Effects, e => e.EffectId == Conditions.GrapplingId);

        // Without a grapple held, the same grab lands.
        var (_, landed) = Seeded(
            x => Fight(x), On(P1, GrabStrike, E4), r => r.Events.Any(e => e is DamageDealt d && d.Target == E4));
        Assert.True(Holds(landed.State, E4, Conditions.GrappledId));
    }
}
