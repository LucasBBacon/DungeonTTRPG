using System.Collections.Immutable;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// M1-16d-2 Task 4 (lead's call 21; W 7.2 rule 7): the Receive ring, <see cref="Queries.ReceiveRing"/>: the squares, row
/// by row, where a hostile entering from outside the zone would be Received. The pike hero H (1, Strength 1) stands at
/// (4,4) on a 9 by 9 map.
/// </summary>
public class ReceiveRingTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId M = new(3);

    private const string Pike = "item.weapon.pike";
    private const string Longsword = "item.weapon.longsword";
    private const string DoorwardensPike = "item.weapon.doorwardens_pike";

    private static readonly RulesContext R = WeaponFixtures.RulesWith([AbilityFixtures.Opportunity()]);

    private static readonly GridPos Centre = new(4, 4);

    private static GridMap OpenMap() => GridMap.Parse(Enumerable.Repeat(".........", 9).ToArray());

    // The open map with walls at `walls`.
    private static GridMap Walled(params GridPos[] walls)
    {
        var map = OpenMap();
        foreach (var w in walls)
        {
            map = map.With(w, Tile.Wall);
        }

        return map;
    }

    // H with a pike (or `main`) at (4,4); `others` too.
    private static GameState Scene(GridMap map, string? main = Pike, params Unit[] others)
    {
        var s = GameState.Create(map, [WeaponFixtures.Hero(1, 4, 4, str: 1), .. others], 7, hero: H);
        return WeaponFixtures.Arm(R, s, H, main);
    }

    private static GameState Edit(GameState s, UnitId unit, Func<Unit, Unit> edit)
    {
        var u = s.FindUnit(unit)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), edit(u)) };
    }

    private static GridPos[] Ring(GameState s, RulesContext? rules = null) => Queries.ReceiveRing(rules ?? R, s, H).ToArray();

    // Every square at distance `min` to `max` of (4,4), row-major.
    private static GridPos[] Square(int min, int max) =>
        [.. from y in Enumerable.Range(0, 9)
            from x in Enumerable.Range(0, 9)
            let p = new GridPos(x, y)
            let d = GridPos.Distance(Centre, p)
            where d >= min && d <= max
            select p];

    [Fact]
    public void A_pike_rings_distance_1_and_2()
    {
        var ring = Ring(Scene(OpenMap()));
        Assert.Equal(24, ring.Length);
        Assert.Equal(Square(1, 2), ring);
    }

    [Fact]
    public void A_Long_Haft_pike_rings_distance_1_to_3()
    {
        // M1-16e-1 Task 7 (lead's call 17): Doorwarden's Pike Receives at 2 and 3 with its reach, at 1 with its haft.
        var ring = Ring(Scene(OpenMap(), DoorwardensPike));
        Assert.Equal(48, ring.Length);
        Assert.Equal(Square(1, 3), ring);
    }

    [Fact]
    public void The_ring_honours_sight()
    {
        // A wall at (5,5): the wall itself and (6,6), at distance 2 behind its corner, are not seen.
        var map = Walled(new GridPos(5, 5));
        Assert.False(Sight.CanSee(map, Centre, new GridPos(6, 6)));
        var expected = Square(1, 2).Where(p => p != new GridPos(5, 5) && Sight.CanSee(map, Centre, p)).ToArray();
        Assert.DoesNotContain(new GridPos(6, 6), expected);
        Assert.Equal(expected, Ring(Scene(map)));
    }

    [Theory]
    [InlineData("reaction used")]
    [InlineData("noReaction")]
    [InlineData("pike in the spare set")]
    [InlineData("untrained")]
    [InlineData("hp 0")]
    public void The_ring_is_empty_when_Receive_is_not_live(string row)
    {
        var s = Scene(OpenMap());
        Assert.NotEmpty(Ring(s));
        var (rules, dead) = row switch
        {
            "reaction used" => (R, Edit(s, H, u => u with { Budget = u.Budget with { ReactionUsed = true } })),
            "noReaction" => (R, Conditions.Insert(R, s, Catalogue.Dazed, H, new EffectSource(H), ConditionInsert.None).Next),
            "pike in the spare set" => (R, WeaponFixtures.Arm(R, Scene(OpenMap(), Longsword), H, Pike, set: WeaponSetId.B)),
            "untrained" => (R.WithUntrainedUnits([H]), s),
            "hp 0" => (R, Edit(s, H, u => u with { Hp = 0 })),
            _ => throw new ArgumentOutOfRangeException(nameof(row)),
        };
        Assert.Empty(Ring(dead, rules));
    }

    [Fact]
    public void The_ring_is_where_an_entering_hostile_is_received()
    {
        // The open map, and a wall-corner map: a wall next to H at (5,4) hides (6,4), whose neighbours (5,3) and (5,5) are
        // ring squares at distance 1, Received with the haft. Those distance-1 cases are query-level pins on states
        // Engine.CheckStep never produces: the step from (6,4) cuts the wall's corner, and no legal M1 own step enters
        // distance 1 from outside a pike's zone.
        Assert.Equal(0, Property(OpenMap(), Pike));
        Assert.True(Property(Walled(new GridPos(5, 4)), Pike) >= 1);
    }

    [Fact]
    public void The_Long_Haft_ring_is_where_an_entering_hostile_is_received()
    {
        // M1-16e-1 Task 7: the same property for Doorwarden's Pike, whose ring reaches distance 3. Pin: passes at HEAD (the
        // ring and the Receivers read one reach, so they agree either way); the positive control is
        // A_Long_Haft_pike_rings_distance_1_to_3.
        Assert.Equal(0, Property(OpenMap(), DoorwardensPike));
        Assert.True(Property(Walled(new GridPos(5, 4)), DoorwardensPike) >= 1);
    }

    // Checks the ring of H holding `main` against Receivers on `map` and returns the number of distance-1 cases.
    private static int Property(GridMap map, string main)
    {
        var s = Scene(map, main, WeaponFixtures.Foe(3, 0, 0));
        var ring = Queries.ReceiveRing(R, s, H);
        var holder = s.FindUnit(H)!;
        int adjacent = 0;
        int cases = 0;
        for (int y = 0; y < map.Height; y++)
        {
            for (int x = 0; x < map.Width; x++)
            {
                var p = new GridPos(x, y);
                if (!map.IsWalkable(p) || p == Centre)
                {
                    continue;
                }

                var placed = Edit(s, M, u => u with { Pos = p });
                foreach (var dir in DirectionExt.All)
                {
                    var q = p.Step(dir.Opposite());
                    if (!map.IsWalkable(q) || q == Centre)
                    {
                        continue;
                    }

                    bool received = Queries.Receivers(R, placed, M, dir, false).Contains(H);
                    if (!ring.Contains(p))
                    {
                        Assert.False(received, $"{p} is outside the ring but Received from {q}.");
                        continue;
                    }

                    if (Threat.InZone(R, s, holder, q))
                    {
                        continue;
                    }

                    Assert.True(received, $"{p} is in the ring but not Received from {q}.");
                    cases++;
                    if (GridPos.Distance(Centre, p) == 1)
                    {
                        adjacent++;
                    }
                }
            }
        }

        Assert.True(cases > 0);
        return adjacent;
    }
}
