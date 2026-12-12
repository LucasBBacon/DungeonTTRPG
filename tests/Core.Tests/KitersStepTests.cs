using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using ConditionApplication = Dungeon.Core.Conditions.ConditionApplication;
using ConditionEntry = Dungeon.Core.Conditions.ConditionEntry;
using ConditionInsert = Dungeon.Core.Conditions.ConditionInsert;
using ConditionOutcomeKind = Dungeon.Core.Conditions.ConditionOutcomeKind;
using Conditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// M1-16e-4 Task 4 (lead's calls 6-9): Kiter's Step's pure queries. <see cref="Threat.KiterOffered"/> is the trigger
/// predicate with the holder gates, <see cref="Queries.KiterSteppers"/> reads it for every unit in id order, and
/// <see cref="Queries.KiterSquare"/> picks the holder's square by a fixed order (null: the step is not offered). As in
/// <see cref="ReceiversTests"/>, every row builds the state <b>after</b> the enemy E's step: E already stands on the
/// square it entered, and the step began on <c>E.Pos.Step(dir.Opposite())</c>. No row runs a <c>MoveCommand</c>, and
/// every scene is out of combat. The party archer K (1, Strength 1) at (3,2) holds
/// <see cref="ChargeFixtures.KitersCrossbow"/> in its active main hand; E (2) stepped east from (1,2) to (2,2) on an open
/// 7×5 map. The positive control of every "not offered" row is the unedited scene, asserted first.
/// </summary>
public class KitersStepTests
{
    private static readonly UnitId K = new(1);
    private static readonly UnitId E = new(2);
    private static readonly UnitId G = new(3);
    private static readonly UnitId Ally = new(4);

    private const string NoReactId = "test.kiter.no_reaction";
    private const string NoMoveId = "test.kiter.no_own_movement";

    private static readonly RulesContext R = ChargeFixtures.Rules(
        ContestKit.Def(NoReactId, "trait", """{"target": "unit", "flag": "noReaction"}"""),
        ContestKit.Def(NoMoveId, "trait", """{"target": "unit", "flag": "noOwnMovement"}"""));

    private static readonly GridMap Open = GridMap.Parse(".......", ".......", ".......", ".......", ".......");

    private static GridPos P(int x, int y) => new(x, y);

    // K at (3,2) with the crossbow at `at` (the active main hand by default), E at `e`, and `others`, out of combat.
    private static GameState Scene(GridMap? map = null, GridPos? e = null, ItemLocation? at = null, params Unit[] others)
    {
        var mover = e ?? P(2, 2);
        var units = new List<Unit> { Hero(1, 3, 2, str: 1), Foe(2, mover.X, mover.Y) };
        units.AddRange(others);
        var s = GameState.Create(map ?? Open, units, 7, hero: K);
        s = ItemFixtures.Seed(R, s, [(ChargeFixtures.KitersCrossbow, at ?? new WeaponSetSlot(K, WeaponSetId.A, Hand.Main), 1)]).State;
        Assert.False(Weapons.IsStrained(R, s, K, R.FindItem(ChargeFixtures.KitersCrossbow)!));
        return s;
    }

    private static GameState Edit(GameState s, UnitId unit, Func<Unit, Unit> edit)
    {
        var u = s.FindUnit(unit)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), edit(u)) };
    }

    private static GameState Insert(GameState s, string id, UnitId holder, UnitId source) =>
        Conditions.Insert(R, s, id, holder, new EffectSource(source), ConditionInsert.None).Next;

    // `held` grappled by `holder`.
    private static GameState Grappled(GameState s, UnitId held, UnitId holder)
    {
        var (_, next, outcome, _) = Conditions.Run(
            R, s, new ConditionApplication(Catalogue.Grappled, held, new EffectSource(holder), ConditionEntry.SkillAction));
        Assert.Equal(ConditionOutcomeKind.Applied, outcome.Kind);
        return next;
    }

    // As an array, so Assert.Equal compares the elements.
    private static UnitId[] Steppers(GameState s, Direction dir = Direction.E) => Queries.KiterSteppers(R, s, E, dir, false).ToArray();

    // --- The trigger (lead's calls 6 and 7) ---

    [Fact]
    public void Stepping_adjacent_from_outside_triggers()
    {
        var s = Scene();
        Assert.Equal([K], Steppers(s));
        Assert.True(Threat.KiterOffered(R, s, s.FindUnit(E)!, s.FindUnit(K)!, P(1, 2), null));

        // The query draws nothing and changes nothing.
        var digest = StateDigest.Of(s);
        var rng = s.Rng;
        Steppers(s);
        Queries.KiterSquare(R, s, K, E);
        Assert.Same(rng, s.Rng);
        Assert.Equal(digest, StateDigest.Of(s));
    }

    [Fact]
    public void Adjacent_to_adjacent_does_not()
    {
        // E stepped S from (2,1), already at distance 1 from K, to (2,2).
        var s = Scene();
        Assert.Equal(1, GridPos.Distance(P(2, 1), P(3, 2)));
        Assert.Empty(Steppers(s, Direction.S));

        // Control: the same state read as an east step from (1,2) triggers.
        Assert.Equal([K], Steppers(s));
    }

    [Fact]
    public void A_Hidden_mover_does_not()
    {
        var s = Scene();
        Assert.Equal([K], Steppers(s));
        Assert.Empty(Steppers(Insert(s, Catalogue.Hidden, E, E)));
    }

    [Fact]
    public void A_Disengaged_mover_does()
    {
        // pin: passes at HEAD once the query exists (no Disengage term). Its control is A_Hidden_mover_does_not: the
        // strike exemptions are not the trigger's, only Hidden is (lead's call 7).
        var s = Edit(Scene(), E, u => u with { Budget = u.Budget with { Disengaged = true } });
        Assert.True(s.FindUnit(E)!.Budget.Disengaged);
        Assert.Equal([K], Steppers(s));
    }

    // --- The holder gates (lead's call 8) ---

    public static TheoryData<string> CannotStepRows =>
    [
        "reaction used", "noReaction", "prone", "grappled", "holding", "noOwnMovement", "pool spent", "set B",
        "pack", "hp 0", "enemy holder",
    ];

    [Theory]
    [MemberData(nameof(CannotStepRows))]
    public void A_holder_that_cannot_step_is_not_offered(string row)
    {
        Assert.Equal([K], Steppers(Scene()));

        var s = row switch
        {
            "reaction used" => Edit(Scene(), K, u => u with { Budget = u.Budget with { ReactionUsed = true } }),
            "noReaction" => Give(Scene(), K, NoReactId),
            "prone" => Insert(Scene(), Catalogue.Prone, K, K),
            "grappled" => Grappled(Scene(), K, E),
            "holding" => Grappled(Scene(), E, K),
            "noOwnMovement" => Give(Scene(), K, NoMoveId),
            "pool spent" => ChargeFixtures.Spend(Scene(), K, 1, PropertyRules.KitersStepId),
            "set B" => Scene(at: new WeaponSetSlot(K, WeaponSetId.B, Hand.Main)),
            "pack" => Scene(at: new PackSlot(K, 0)),
            "hp 0" => Edit(Scene(), K, u => u with { Hp = 0 }),
            "enemy holder" => Edit(Edit(Scene(), K, u => u with { Faction = Faction.Enemy }), E, u => u with { Faction = Faction.Party }),
            _ => throw new ArgumentOutOfRangeException(nameof(row)),
        };

        switch (row)
        {
            case "noReaction":
                Assert.True(Conditions.HasFlag(R, s, K, Conditions.NoReactionFlag));
                break;
            case "prone":
                Assert.True(Conditions.HasFlag(R, s, K, Conditions.CrawlingFlag));
                break;
            case "grappled":
                Assert.Equal(0, Effects.Effects.Number(R, s, K, "speed"));
                break;
            case "holding":
                Assert.Equal(E, ForcedMovement.Dragged(s, K)?.Id);
                break;
            case "noOwnMovement":
                Assert.True(Conditions.HasFlag(R, s, K, Conditions.NoOwnMovementFlag));
                break;
            case "set B":
                Assert.Equal(WeaponSetId.A, s.FindUnit(K)!.ActiveSet);
                break;
        }

        // The square is still there: only the gate refuses.
        Assert.NotNull(Queries.KiterSquare(R, s, K, E));
        Assert.Empty(Steppers(s));
    }

    // --- The square (lead's call 9) ---

    public static TheoryData<string> SquareRows => ["on the line", "clear of other hostiles", "row-major on a tie", "none"];

    private static GameState SquareScene(string row) => row switch
    {
        "on the line" => Scene(),
        "clear of other hostiles" => Scene(others: [Foe(3, 5, 1)]),
        "row-major on a tie" => Scene(others: [Hero(4, 4, 2)]),
        "none" => Scene(GridMap.Parse(".......", "....#..", "....#..", "....#..", ".......")),
        _ => throw new ArgumentOutOfRangeException(nameof(row)),
    };

    [Theory]
    [MemberData(nameof(SquareRows))]
    public void The_square_pick_is_deterministic(string row)
    {
        GridPos? expected = row switch
        {
            // Score 0 on the E-K line beats row-major (4,1), which scores 1.
            "on the line" => P(4, 2),

            // G at (5,1) is next to both (4,1) and (4,2); (4,3) is clear.
            "clear of other hostiles" => P(4, 3),

            // The ally takes (4,2); (4,1) and (4,3) both score 1, so row-major gives (4,1).
            "row-major on a tie" => P(4, 1),

            // Every square at distance 2 or more from E is a wall.
            "none" => null,
            _ => throw new ArgumentOutOfRangeException(nameof(row)),
        };

        Assert.Equal(expected, Queries.KiterSquare(R, SquareScene(row), K, E));
    }

    [Fact]
    public void No_legal_square_is_not_offered()
    {
        var s = SquareScene("none");
        Assert.Null(Queries.KiterSquare(R, s, K, E));
        Assert.False(Threat.KiterOffered(R, s, s.FindUnit(E)!, s.FindUnit(K)!, P(1, 2), null));
        Assert.Empty(Steppers(s));

        // Control: the open map offers it.
        var open = Scene();
        Assert.True(Threat.KiterOffered(R, open, open.FindUnit(E)!, open.FindUnit(K)!, P(1, 2), null));
    }

    [Fact]
    public void A_unit_not_in_the_state_has_no_square()
    {
        var s = Scene();
        Assert.Null(Queries.KiterSquare(R, s, new UnitId(9), E));
        Assert.Null(Queries.KiterSquare(R, s, K, new UnitId(9)));
        Assert.Empty(Queries.KiterSteppers(R, s, new UnitId(9), Direction.E, false));
    }
}
