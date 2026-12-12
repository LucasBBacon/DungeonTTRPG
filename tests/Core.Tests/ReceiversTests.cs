using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// M1-16d-2 Task 4 (lead's calls 5, 6, 7, 8 and 12; owner answers 10, 12 and 16): the Receive predicate
/// <see cref="Threat.Receives"/> through the public query <see cref="Queries.Receivers"/>. Every row builds the state
/// <b>after</b> the step: the mover already stands on the square it entered, and the step began on
/// <c>mover.Pos.Step(dir.Opposite())</c>. The pike hero H (1) has Strength 1 (the pike is heavy; Strength 0 is Strained);
/// the mover M (3) is an enemy, on its turn.
/// </summary>
public class ReceiversTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId P2 = new(2);
    private static readonly UnitId M = new(3);
    private static readonly UnitId X4 = new(4);

    private const string Pike = "item.weapon.pike";

    private static readonly RulesContext R = WeaponFixtures.RulesWith([AbilityFixtures.Opportunity()]);

    private static readonly GridMap Open = GridMap.Parse(".........", ".........", ".........", ".........", ".........", ".........", ".........");

    private static GridPos P(int x, int y) => new(x, y);

    private static Unit PikeHero(int id, int x, int y) => WeaponFixtures.Hero(id, x, y, str: 1);

    private static Unit Mover(int x, int y) => WeaponFixtures.Foe(3, x, y);

    // The units in a fight in id order, M's turn; each of `pikes` armed with a pike in its main hand.
    private static GameState Scene(GridMap map, Unit[] units, params UnitId[] pikes)
    {
        var s = GameState.Create(map, [.. units], 7, hero: H);
        foreach (var pike in pikes)
        {
            s = WeaponFixtures.Arm(R, s, pike, Pike);
        }

        var order = s.Units.Select(u => u.Id).ToImmutableArray();
        return s with { Combat = new CombatState(order, order.IndexOf(M), 1), Step = ClockStep.Act, Phase = 5 };
    }

    // H with a pike at (2,3), M at `to` (after its step), on the open map.
    private static GameState After(GridPos to, GridMap? map = null) =>
        Scene(map ?? Open, [PikeHero(1, 2, 3), Mover(to.X, to.Y)], H);

    private static GameState Edit(GameState s, UnitId unit, Func<Unit, Unit> edit)
    {
        var u = s.FindUnit(unit)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), edit(u)) };
    }

    private static GameState Insert(GameState s, string id, UnitId holder, UnitId? source) =>
        Conditions.Insert(R, s, id, holder, new EffectSource(source), ConditionInsert.None).Next;

    // As an array, so Assert.Equal compares the elements.
    private static UnitId[] Receivers(GameState s, Direction dir, bool drag = false, RulesContext? rules = null) =>
        Queries.Receivers(rules ?? R, s, M, dir, drag).ToArray();

    private static bool InZone(GameState s, UnitId holder, GridPos square) => Threat.InZone(R, s, s.FindUnit(holder)!, square);

    // --- Entering from outside ---

    [Fact]
    public void Entering_reach_2_from_3_receives()
    {
        // M stepped W from (5,3) (distance 3) to (4,3) (distance 2).
        var s = After(P(4, 3));
        Assert.False(InZone(s, H, P(5, 3)));
        Assert.True(InZone(s, H, P(4, 3)));
        Assert.Equal([H], Receivers(s, Direction.W));
    }

    [Fact]
    public void A_step_from_2_to_1_does_not_receive()
    {
        // M stepped W from (4,3) to (3,3): both in the zone, so it did not enter from outside.
        var s = After(P(3, 3));
        Assert.True(InZone(s, H, P(4, 3)));
        Assert.True(InZone(s, H, P(3, 3)));
        Assert.Empty(Receivers(s, Direction.W));
    }

    [Fact]
    public void Leaving_the_zone_does_not_receive()
    {
        // Before: M at (4,3) (distance 2) about to step E to (5,3) (distance 3). H holds the fixture OA, so it provokes.
        var before = Edit(After(P(4, 3)), H, WeaponFixtures.Reacting);
        Assert.Equal([H], Queries.Provokers(R, before, M, Direction.E, false).ToArray());

        // After: M at (5,3). Leaving is the OA's, never a Receive.
        var after = Edit(before, M, u => u with { Pos = P(5, 3) });
        Assert.Empty(Receivers(after, Direction.E));
    }

    [Fact]
    public void Entering_from_an_unseen_square_at_2_receives()
    {
        // H at (2,2), a wall at (3,3): (4,4) is at distance 2 behind the wall's corner, so unseen and out of the zone. M
        // stepped W from (4,4) to (3,4), seen at distance 2.
        var map = GridMap.Parse(".......", ".......", ".......", "...#...", ".......");
        var s = Scene(map, [PikeHero(1, 2, 2), Mover(3, 4)], H);
        Assert.False(Sight.CanSee(map, P(2, 2), P(4, 4)));
        Assert.False(InZone(s, H, P(4, 4)));
        Assert.True(InZone(s, H, P(3, 4)));
        Assert.Equal([H], Receivers(s, Direction.W));
    }

    [Fact]
    public void Entering_at_1_past_a_wall_corner_receives_with_the_haft()
    {
        // A query-level pin on a state Engine.CheckStep never produces: H at (2,2), a wall at (3,2); (4,2) is at distance 2
        // straight behind it, unseen, and M "stepped" NW from (4,2) to (3,1), adjacent to H. That step cuts the wall's
        // corner, so the engine refuses it; no legal M1 own step enters distance 1 from outside a pike's zone, so a haft
        // Receive at 1 is unreachable in play. The haft branch matches the OA pick and is pinned here at the query.
        var map = GridMap.Parse(".......", ".......", "...#...", ".......", ".......");
        var s = Scene(map, [PikeHero(1, 2, 2), Mover(3, 1)], H);
        Assert.False(Sight.CanSee(map, P(2, 2), P(4, 2)));
        Assert.False(InZone(s, H, P(4, 2)));
        Assert.True(InZone(s, H, P(3, 1)));
        Assert.Equal([H], Receivers(s, Direction.NW));

        // The Receive weapon at 1 is the haft.
        var w = WeaponAttack.ReceiveWeapon(R, s, H, 1)!.Value;
        var source = WeaponAttack.Source(R, s, H, w.Ability, w.Mode, 1, loading: false).Source!;
        Assert.Equal((AttackKind.Improvised, true), (source.Kind, source.Haft));
    }

    [Fact]
    public void Two_receivers_in_id_order()
    {
        // Given out of id order: H (1) at (2,3) and P2 (2) at (6,3), M stepped S from (4,0) to (4,1), entering both
        // reach-2 zones from distance 3. A third pike hero (5) at (4,6) is not entered.
        var s = Scene(Open, [PikeHero(5, 4, 6), PikeHero(2, 6, 3), Mover(4, 1), PikeHero(1, 2, 3)], H, P2, new UnitId(5));
        Assert.Equal([H, P2], Receivers(s, Direction.S));

        // The query draws nothing and changes nothing.
        var digest = StateDigest.Of(s);
        var rng = s.Rng;
        Receivers(s, Direction.S);
        Assert.Same(rng, s.Rng);
        Assert.Equal(digest, StateDigest.Of(s));
    }

    // --- Exempt movers (owner answer 12; judged at `from`, owner answer 16) ---

    [Theory]
    [InlineData("hidden")]
    [InlineData("disengaged")]
    [InlineData("frightened")]
    public void Exempt_movers_are_not_received(string exemption)
    {
        // P2 (an itemless hero) at (8,6), in sight of every square here, is the fear source.
        var s = Scene(Open, [PikeHero(1, 2, 3), WeaponFixtures.Hero(2, 8, 6), Mover(4, 3)], H);

        // Positive control: the same mover without the exemption is received.
        Assert.Equal([H], Receivers(s, Direction.W));

        var exempt = exemption switch
        {
            "hidden" => Insert(s, Catalogue.Hidden, M, M),
            "disengaged" => Edit(s, M, u => u with { Budget = u.Budget with { Disengaged = true } }),
            "frightened" => Insert(s, Catalogue.Frightened, M, P2),
            _ => throw new ArgumentOutOfRangeException(nameof(exemption)),
        };
        if (exemption == "frightened")
        {
            Assert.True(Conditions.FearExempt(R, exempt, M, P(5, 3)));
        }

        Assert.Empty(Receivers(exempt, Direction.W));
    }

    [Fact]
    public void Fear_exemption_is_judged_where_the_step_began()
    {
        // H at (2,3); M stepped W from (5,3) to (4,3); M is Frightened of P2.
        // Seen from `from` only: walls at x = 4, rows 0-2, and P2 at (5,0). From (5,3) the column x = 5 is open; from
        // (4,3) the wall column hides it. The step is fleeing: not received.
        var left = GridMap.Parse("....#..", "....#..", "....#..", ".......", ".......");
        var fled = Insert(Scene(left, [PikeHero(1, 2, 3), WeaponFixtures.Hero(2, 5, 0), Mover(4, 3)], H), Catalogue.Frightened, M, P2);
        Assert.True(Conditions.FearExempt(R, fled, M, P(5, 3)));
        Assert.False(Conditions.FearExempt(R, fled, M));
        Assert.Empty(Receivers(fled, Direction.W));

        // Its control: without the fear, the same step is received.
        Assert.Equal([H], Receivers(Scene(left, [PikeHero(1, 2, 3), WeaponFixtures.Hero(2, 5, 0), Mover(4, 3)], H), Direction.W));

        // Seen from the entered square only: walls at x = 5, rows 0-2, and P2 at (4,0). Not fleeing where the step began:
        // received, though the mover now sees its source.
        var right = GridMap.Parse(".....#.", ".....#.", ".....#.", ".......", ".......");
        var turned = Insert(Scene(right, [PikeHero(1, 2, 3), WeaponFixtures.Hero(2, 4, 0), Mover(4, 3)], H), Catalogue.Frightened, M, P2);
        Assert.False(Conditions.FearExempt(R, turned, M, P(5, 3)));
        Assert.True(Conditions.FearExempt(R, turned, M));
        Assert.Equal([H], Receivers(turned, Direction.W));
    }

    // --- The offer (owner answer 10; lead's call 5) ---

    [Fact]
    public void A_minion_mover_is_not_received()
    {
        var s = After(P(4, 3));
        Assert.Equal([H], Receivers(s, Direction.W));
        var minion = Edit(s, M, u => u with { Rank = UnitRank.Minion });
        Assert.Empty(Receivers(minion, Direction.W));
        Assert.False(minion.FindUnit(H)!.Budget.ReactionUsed);
    }

    [Theory]
    [InlineData("reaction used")]
    [InlineData("dazed")]
    [InlineData("hp 0")]
    [InlineData("same faction")]
    public void An_unready_holder_does_not_receive(string row)
    {
        var s = After(P(4, 3));
        Assert.Equal([H], Receivers(s, Direction.W));
        var unready = row switch
        {
            "reaction used" => Edit(s, H, u => u with { Budget = u.Budget with { ReactionUsed = true } }),
            "dazed" => Insert(s, Catalogue.Dazed, H, M),
            "hp 0" => Edit(s, H, u => u with { Hp = 0 }),
            "same faction" => Edit(s, M, u => u with { Faction = Faction.Party }),
            _ => throw new ArgumentOutOfRangeException(nameof(row)),
        };
        if (row == "dazed")
        {
            Assert.True(Conditions.HasFlag(R, unready, H, Conditions.NoReactionFlag));
        }

        Assert.Empty(Receivers(unready, Direction.W));
    }

    // --- The drag (lead's call 5; Review Focus 1) ---

    // M at (4,3) after a drag step E from (3,3); the unit it holds, `held`, followed into (3,3).
    private static GameState Dragging(GameState s, UnitId held)
    {
        var (_, next, outcome, _) = Conditions.Run(
            R, s, new ConditionApplication(Catalogue.Grappled, held, new EffectSource(M), ConditionEntry.SkillAction));
        Assert.Equal(ConditionOutcomeKind.Applied, outcome.Kind);
        return next;
    }

    [Fact]
    public void A_dragged_pike_holder_never_receives_its_dragger()
    {
        var s = Dragging(Scene(Open, [PikeHero(1, 3, 3), Mover(4, 3)], H), H);
        Assert.Equal(H, ForcedMovement.Dragged(s, M)!.Id);
        Assert.Equal(P(3, 3), P(4, 3).Step(Direction.E.Opposite()));
        Assert.Empty(Receivers(s, Direction.E, drag: true));

        // Positive control: without the drag flag H stands on `from` (its own square, out of its zone) with M adjacent,
        // so only the dragged test keeps it out.
        Assert.Equal([H], Receivers(s, Direction.E));
    }

    [Fact]
    public void A_dragger_entering_a_third_units_zone_is_received()
    {
        // M drags X4 (an itemless hero) E from (3,3) to (4,3); X4 follows into (3,3). P2's pike at (6,3) is entered from
        // distance 3.
        var s = Dragging(Scene(Open, [PikeHero(1, 0, 6), PikeHero(2, 6, 3), Mover(4, 3), WeaponFixtures.Hero(4, 3, 3)], H, P2), X4);
        Assert.Equal(X4, ForcedMovement.Dragged(s, M)!.Id);
        Assert.Equal([P2], Receivers(s, Direction.E, drag: true));
    }

    // --- Lead's call 8 ---

    [Fact]
    public void A_profile_less_enemy_with_a_pike_receives_a_hero()
    {
        // E3 (a profile-less enemy on the hero block, Strength 1) holds a pike at (2,3); the hero P1 is the mover, on its
        // turn, having stepped W from (5,3) to (4,3).
        var block = WeaponFixtures.Hero(3, 2, 3, str: 1);
        var foe = block with { Faction = Faction.Enemy, Stats = block.Stats with { HpTier = HpTier.Table, TableHp = 60 }, Hp = 60 };
        var s = GameState.Create(Open, [WeaponFixtures.Hero(1, 4, 3), foe], 7, hero: H);
        s = WeaponFixtures.Arm(R, s, M, Pike);
        s = s with { Combat = new CombatState([H, M], 0, 1), Step = ClockStep.Act, Phase = 5 };
        Assert.False(WeaponAttack.IsMonster(R, M));
        Assert.Equal([M], Queries.Receivers(R, s, H, Direction.W, false).ToArray());
    }

    [Fact]
    public void A_gone_mover_has_no_receivers()
    {
        var s = After(P(4, 3));
        var gone = s with { Units = s.Units.RemoveAll(u => u.Id == M) };
        Assert.Empty(Receivers(gone, Direction.W));
    }
}
