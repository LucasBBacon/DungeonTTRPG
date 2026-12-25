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
/// Task 5 (lead's calls 6, 10, 11 and 12; Review Focus 2 and 5; Critic S2) adds the Kiter walk through
/// <see cref="Engine.Apply(GameState, Command, RulesContext)"/>, in a fight on E's turn: the rows from
/// <see cref="A_hostile_stepping_adjacent_is_stepped_away_from"/> on. Rows marked <b>pin</b> pass at HEAD and name their
/// positive control.
/// </summary>
public class KitersStepTests
{
    private static readonly UnitId K = new(1);
    private static readonly UnitId E = new(2);
    private static readonly UnitId G = new(3);
    private static readonly UnitId Ally = new(4);

    private const string NoReactId = "test.kiter.no_reaction";
    private const string NoMoveId = "test.kiter.no_own_movement";

    private static readonly RulesContext R = ChargeFixtures.RulesWith(
        [AbilityFixtures.Opportunity()],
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
    // --- Task 5: the Kiter walk (lead's calls 6, 10, 11 and 12; Review Focus 2 and 5) ---
    //
    // Unless a row says otherwise: K (1, the archer) at (3,2) with the crossbow, the tough enemy E (2) at (1,2), in a fight
    // on E's turn (E, K, then the others), E stepping E by MoveCommand to (2,2): adjacent to K from distance 2. K's square
    // is (4,2) (on the E-K line). K is on the data default policy, always (owner answer 30).

    private static readonly UnitId X = new(3);

    private const string Pike = "item.weapon.pike";
    private const string Longsword = "item.weapon.longsword";
    private const string Warhammer = "item.weapon.warhammer";

    private static readonly GridMap Shrine22 = GridMap.Parse(".......", ".......", "..*....", ".......", ".......");

    // A hero block on the enemy side (so it Receives and takes OAs as a hero does), 60 HP.
    private static Unit EnemyHero(int id, int x, int y, int str = 0)
    {
        var u = Hero(id, x, y, str: str);
        return u with { Faction = Faction.Enemy, Stats = u.Stats with { HpTier = HpTier.Table, TableHp = 60 }, Hp = 60 };
    }

    // `holder` holding the crossbow in its active main hand.
    private static GameState Bow(GameState s, UnitId holder)
    {
        s = ItemFixtures.Seed(R, s, [(ChargeFixtures.KitersCrossbow, new WeaponSetSlot(holder, WeaponSetId.A, Hand.Main), 1)]).State;
        Assert.False(Weapons.IsStrained(R, s, holder, R.FindItem(ChargeFixtures.KitersCrossbow)!));
        return s;
    }

    // K (or `kiter`) with the crossbow, the tough E at `e` (or `mover`), then `others`, on `map`; in a fight in
    // E, K, others order (`first` moves to the front), or calm.
    private static GameState Walk(
        ulong seed = 7, GridMap? map = null, GridPos? e = null, Unit? kiter = null, Unit? mover = null, bool calm = false,
        UnitId? first = null, params Unit[] others)
    {
        var at = e ?? P(1, 2);
        var k = kiter ?? Hero(1, 3, 2, str: 1);
        var s = GameState.Create(
            map ?? Open, [k, mover ?? ToughFoe(2, at.X, at.Y), .. others], seed, hero: k.Faction == Faction.Party ? K : E);
        s = Bow(s, K);
        if (calm)
        {
            return s;
        }

        UnitId[] order = [E, K, .. others.Select(o => o.Id)];
        if (first is { } f)
        {
            order = [f, .. order.Where(u => u != f)];
        }

        return InFight(s, order);
    }

    private static StepResult Go(GameState s, UnitId unit = default, Direction dir = Direction.E)
    {
        var r = Engine.Apply(s, new MoveCommand(unit == default ? E : unit, dir), R);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    private static ItemInstance BowOf(GameState s, UnitId holder) =>
        Inventory.At(s, new WeaponSetSlot(holder, WeaponSetId.A, Hand.Main))!;

    private static int? Uses(GameState s, UnitId holder) => ItemPools.Current(R, s, BowOf(s, holder), PropertyRules.KitersStepId);

    private static bool Kited(StepResult r, UnitId holder) =>
        r.Events.Contains(new ReactionTaken(holder, PropertyRules.KitersStepId));

    // The step happened: holder's ReactionTaken and its UnitMoved from `from` to `to`.
    private static void AssertKited(StepResult r, UnitId holder, GridPos from, GridPos to)
    {
        Assert.True(Kited(r, holder));
        Assert.Contains(new UnitMoved(holder, from, to), r.Events);
        Assert.Equal(to, r.State.FindUnit(holder)!.Pos);
    }

    // No Kiter event of `holder`, nothing spent, its reaction kept and its square kept.
    private static void AssertNotKited(StepResult r, GameState before, UnitId holder)
    {
        Assert.False(Kited(r, holder));
        Assert.DoesNotContain(r.Events, e => e is ItemChargeSpent { Unit: var u } && u == holder);
        Assert.DoesNotContain(r.Events, e => e is UnitMoved { Unit: var u } && u == holder);
        Assert.Equal(before.FindUnit(holder)!.Pos, r.State.FindUnit(holder)!.Pos);
        Assert.False(r.State.FindUnit(holder)!.Budget.ReactionUsed);
        Assert.Equal(1, Uses(r.State, holder));
    }

    private static bool HitBy(StepResult r, UnitId attacker) =>
        r.Events.OfType<AttackRolled>().FirstOrDefault(a => a.Attacker == attacker)?.Result is { Hit: true, Crit: false };

    private static int IndexOf(ImmutableArray<GameEvent> events, GameEvent wanted) => events.IndexOf(wanted);

    [Fact]
    public void A_hostile_stepping_adjacent_is_stepped_away_from()
    {
        var s = Walk(e: P(0, 2));
        Assert.Equal(ReactionMode.Always, Reactions.Mode(R, s, K, PropertyRules.KitersStepId));
        int bow = BowOf(s, K).Id;
        var kBefore = s.FindUnit(K)!.Budget;

        // The first step ends at distance 2: no trigger.
        var first = Go(s);
        Assert.False(Kited(first, K));

        var r = Go(first.State);

        int moved = IndexOf(r.Events, new UnitMoved(E, P(1, 2), P(2, 2)));
        Assert.True(moved >= 0);
        Assert.Equal(
            new GameEvent[]
            {
                new ReactionTaken(K, PropertyRules.KitersStepId),
                new ItemChargeSpent(K, bow, PropertyRules.KitersStepId),
                new UnitMoved(K, P(3, 2), P(4, 2)),
            },
            r.Events.Skip(moved + 1).ToArray());

        var k = r.State.FindUnit(K)!;
        Assert.Equal(P(4, 2), k.Pos);
        Assert.True(k.Budget.ReactionUsed);
        Assert.Equal(0, Uses(r.State, K));
        Assert.Equal((kBefore.MovementUsed, kBefore.SquaresMoved), (k.Budget.MovementUsed, k.Budget.SquaresMoved));

        // E's own two steps, and nothing for K's.
        var mover = r.State.FindUnit(E)!;
        Assert.Equal(P(2, 2), mover.Pos);
        Assert.Equal(2, mover.Budget.MovementUsed);
    }

    // Kiter's Step is a reaction and reads no movement left: a holder that was stopped on its own turn still takes it.
    // Pin; no M1 play stops a holder.
    [Fact]
    public void A_stopped_holder_still_steps()
    {
        var s = Edit(Walk(), K, u => u with { Budget = u.Budget.WithStop() });
        Assert.Equal(0, Turns.MovementLeft(R, s, K));

        var r = Go(s);

        Assert.True(Kited(r, K));
        Assert.Equal(P(4, 2), r.State.FindUnit(K)!.Pos);
    }

    public static TheoryData<string> ReactionFreeRows => ["oa", "receive", "shrine"];

    [Theory]
    [MemberData(nameof(ReactionFreeRows))]
    public void The_step_provokes_no_OA_no_Receive_no_shrine(string row)
    {
        // Lead's call 10 (W:1060-1065): oa: the reacting enemy swordsman X (3) at (2,1) is next to (3,2) and not to (4,2).
        // receive: the enemy pikeman X (3, Strength 1: the pike is heavy) at (6,2), whose reach-2 ring holds (4,2) and not
        // (3,2). shrine: a shrine on (4,2). Each control is K walking (3,2) to (4,2) by MoveCommand on its own turn.
        var map = row == "shrine" ? GridMap.Parse(".......", ".......", "....*..", ".......", ".......") : Open;
        Unit[] others = row switch
        {
            "oa" => [Reacting(EnemyHero(3, 2, 1))],
            "receive" => [EnemyHero(3, 6, 2, str: 1)],
            _ => [],
        };

        GameState Make(UnitId? first)
        {
            var s = Walk(map: map, first: first, others: others);
            return row switch
            {
                "oa" => Arm(R, s, X, Longsword),
                "receive" => Arm(R, s, X, Pike),
                _ => s,
            };
        }

        var s = Make(null);
        if (row == "receive")
        {
            Assert.False(Weapons.IsStrained(R, s, X, R.FindItem(Pike)!));
        }

        var r = Go(s);

        AssertKited(r, K, P(3, 2), P(4, 2));
        Assert.DoesNotContain(r.Events, e => e is ReactionTaken { Reactor: var u } && u == X);
        Assert.DoesNotContain(r.Events, e => e is OpportunityAttacked or AttackDeclared);
        Assert.DoesNotContain(r.Events, e => e is DecisionRequested);
        Assert.Null(r.State.Pending);

        // Control: K's own step (3,2) to (4,2) draws the OA, the Receive or the shrine decision.
        var walk = Go(Make(K), K);
        Assert.Contains(new UnitMoved(K, P(3, 2), P(4, 2)), walk.Events);
        switch (row)
        {
            case "oa":
                Assert.Contains(walk.Events, e => e is OpportunityAttacked { Reactor: var u } && u == X);
                break;
            case "receive":
                Assert.Contains(new ReactionTaken(X, VerbIds.Receive), walk.Events);
                break;
            default:
                Assert.Contains(walk.Events, e => e is DecisionRequested { Decision.Kind: DecisionKind.ShrineBoon });
                break;
        }
    }

    [Fact]
    public void The_step_does_not_count_as_moved()
    {
        // W 7.6 :981-985: Kiter's Step steps are not "moved".
        var r = Go(Walk());

        AssertKited(r, K, P(3, 2), P(4, 2));
        var k = r.State.FindUnit(K)!.Budget;
        Assert.Equal((0, 0), (k.MovementUsed, k.SquaresMoved));
    }

    public static TheoryData<ReactionMode, bool> PolicyRows => new()
    {
        { ReactionMode.Never, false },
        { ReactionMode.IfItChangesOutcome, false },
        { ReactionMode.WhilePoolAtLeastHalf, true },
    };

    [Theory]
    [MemberData(nameof(PolicyRows))]
    public void A_policy_other_than_always_or_half_skips(ReactionMode mode, bool fires)
    {
        // Lead's call 12: never and a hand-made ifItChangesOutcome skip, spending nothing; whilePoolAtLeastHalf fires as
        // always at b1 (max 1, current 1). The setting is set by hand (CheckSetting refuses ifItChangesOutcome).
        var s = Edit(Walk(), K, u => u with { Reactions = [new ReactionSetting(PropertyRules.KitersStepId, mode)] });
        Assert.Equal(mode, Reactions.Mode(R, s, K, PropertyRules.KitersStepId));

        var r = Go(s);

        if (fires)
        {
            AssertKited(r, K, P(3, 2), P(4, 2));
            Assert.Equal(0, Uses(r.State, K));
        }
        else
        {
            AssertNotKited(r, s, K);
        }
    }

    // The party pikeman P (3, Strength 1) at (4,4): its reach-2 ring holds (2,2) and not (1,2).
    private static Unit Pikeman(OnHitPolicy policy = OnHitPolicy.Never) => Hero(3, 4, 4, str: 1) with { OffTurnOnHit = policy };

    private static GameState WithPike(GameState s, string pike = Pike)
    {
        s = Arm(R, s, X, pike);
        Assert.False(Weapons.IsStrained(R, s, X, R.FindItem(pike)!));
        return s;
    }

    [Fact]
    public void Receive_resolves_before_Kiters_Step()
    {
        // Lead's call 11: the Receive walk, then the Kiter walk.
        var s = WithPike(Walk(others: [Pikeman()]));
        Assert.Equal(ReactionMode.Always, Reactions.Mode(R, s, X, VerbIds.Receive));

        var r = Go(s);

        int received = IndexOf(r.Events, new ReactionTaken(X, VerbIds.Receive));
        int kited = IndexOf(r.Events, new ReactionTaken(K, PropertyRules.KitersStepId));
        Assert.True(received >= 0 && received < kited, $"{received} {kited}");
        AssertKited(r, K, P(3, 2), P(4, 2));
    }

    [Fact]
    public void A_Keep_Back_push_skips_Kiters_Step_and_the_shrine()
    {
        // pin: passes at HEAD; positive control: A_blocked_Keep_Back_still_lets_Kiters_Step_fire. P's Keep Back Receive
        // pushes E off the shrine on (2,2): the segment ends, so neither Kiter's Step nor the shrine fires (Review Focus 2).
        GameState Make(ulong seed) =>
            WithPike(Walk(seed, Shrine22, others: [Pikeman(OnHitPolicy.Always)]), ChargeFixtures.KeepBackPike);
        var s = Make(SeedWhere(Make, x => Go(x), x => HitBy(x, X)));

        var r = Go(s);

        Assert.Contains(r.Events, e => e is ForcedMoved { Moved: var m } && m == E);
        Assert.NotEqual(P(2, 2), r.State.FindUnit(E)!.Pos);
        AssertNotKited(r, s, K);
        Assert.DoesNotContain(r.Events, e => e is DecisionRequested);
        Assert.Null(r.State.Pending);
    }

    [Fact]
    public void A_blocked_Keep_Back_still_lets_Kiters_Step_fire()
    {
        // KeepBackTests.A_blocked_Keep_Back_spends_and_the_walk_goes_on's scene plus the archer: the Keep Back pike H (1)
        // at (2,3), the tough foe F (2) stepping S from (4,0) to (4,1), the wall at (5,0) blocking the push, the plain pike
        // P3 (3) at (6,3), and the archer K4 (4) at (4,2), at distance 2 from (4,0) and 1 from (4,1). Its square is (4,3).
        var h = new UnitId(1);
        var f = new UnitId(2);
        var p3 = new UnitId(3);
        var k4 = new UnitId(4);
        var map = GridMap.Parse(".....#...", ".........", ".........", ".........", ".........", ".........", ".........");
        GameState Make(ulong seed)
        {
            var holder = Reacting(Hero(1, 2, 3, str: 1)) with { OffTurnOnHit = OnHitPolicy.Always };
            var s = GameState.Create(map, [holder, ToughFoe(2, 4, 0), Hero(3, 6, 3, str: 1), Hero(4, 4, 2, str: 1)], seed);
            s = Arm(R, Arm(R, s, h, ChargeFixtures.KeepBackPike), p3, Pike);
            s = ItemFixtures.Seed(R, s, [(ChargeFixtures.KitersCrossbow, new WeaponSetSlot(k4, WeaponSetId.A, Hand.Main), 1)]).State;
            return InFight(Give(s, f, AbilityFixtures.Exposed), f, h, p3, k4);
        }

        StepResult South(GameState s) => Step(R, s, f, Direction.S);
        var s = Make(SeedWhere(Make, South, x => HitBy(x, h)));
        Assert.False(Weapons.IsStrained(R, s, h, R.FindItem(ChargeFixtures.KeepBackPike)!));

        var r = South(s);

        var push = Assert.Single(r.Events.OfType<ForcedMoved>());
        Assert.Equal((h, f, 0), (push.Causer, push.Moved, push.Squares));
        Assert.Equal(P(4, 1), r.State.FindUnit(f)!.Pos);
        AssertKited(r, k4, P(4, 2), P(4, 3));
    }

    [Fact]
    public void A_Receive_kill_skips_it()
    {
        // pin: passes at HEAD; positive control: A_hostile_stepping_adjacent_is_stepped_away_from. P's Receive kills E
        // (HP 1), so the walk stops (the mover is gone).
        GameState Make(ulong seed) => Edit(WithPike(Walk(seed, others: [Pikeman()])), E, u => u with { Hp = 1 });
        var s = Make(SeedWhere(Make, x => Go(x), x => HitBy(x, X)));

        var r = Go(s);

        Assert.True(r.State.FindUnit(E) is null or { Hp: 0 });
        AssertNotKited(r, s, K);
    }

    [Fact]
    public void A_displacing_OA_cancels_the_step_so_no_trigger()
    {
        // pin: passes at HEAD; positive control: A_hostile_stepping_adjacent_is_stepped_away_from. On a 9×5 map the
        // archer K is at (5,2) and E steps E from (3,2) to (4,2); the Keep Back pike X (3, holding the fixture OA, off-turn
        // onHit always) at (1,2) makes an OA as E leaves its reach-2 zone, whose push carries E onto (4,2) itself: forced
        // movement, so no trigger, and the step is not taken.
        var map = GridMap.Parse(".........", ".........", ".........", ".........", ".........");
        GameState Make(ulong seed)
        {
            var pike = Reacting(Hero(3, 1, 2, str: 1)) with { OffTurnOnHit = OnHitPolicy.Always };
            var s = Walk(seed, map, P(3, 2), kiter: Hero(1, 5, 2, str: 1), others: [pike]);
            return WithPike(s, ChargeFixtures.KeepBackPike);
        }

        var s = Make(SeedWhere(Make, x => Go(x), x => HitBy(x, X)));
        var before = s.FindUnit(E)!.Budget;

        var r = Go(s);

        Assert.Single(r.Events.OfType<OpportunityAttacked>());
        var push = Assert.Single(r.Events.OfType<ForcedMoved>());
        Assert.Equal((X, E, P(3, 2), P(4, 2)), (push.Causer, push.Moved, push.From, push.To));

        // The push's own UnitMoved is E's only one (it carries E over the step's squares): the step is not taken.
        Assert.Single(r.Events.OfType<UnitMoved>(), m => m.Unit == E);
        Assert.Equal(before.MovementUsed, r.State.FindUnit(E)!.Budget.MovementUsed);
        Assert.Equal(1, GridPos.Distance(r.State.FindUnit(E)!.Pos, r.State.FindUnit(K)!.Pos));
        AssertNotKited(r, s, K);
    }

    [Fact]
    public void An_earlier_kiter_can_take_a_later_kiters_only_square()
    {
        // Review Focus 2: before each holder the walk re-runs the offer, square included. K1 (1) at (3,1) and K2 (3) at
        // (3,3) both have only (4,2): walls on (2,0), (3,0), (4,0), (2,4), (3,4), (4,4), and itemless party fillers (4, 5)
        // on (4,1) and (4,3) (units, so the diagonals into (4,2) stay legal: the corner rule reads only the map).
        var k2 = new UnitId(3);
        var map = GridMap.Parse("..###..", ".......", ".......", ".......", "..###..");

        // With K1: K1 at (3,1) holds a crossbow. Without: K1 is an itemless hero far off at (0,4).
        GameState Make(bool withK1, GridPos e)
        {
            var k1 = withK1 ? Hero(1, 3, 1, str: 1) : Hero(1, 0, 4);
            var s = GameState.Create(map, [k1, ToughFoe(2, e.X, e.Y), Hero(3, 3, 3, str: 1), Hero(4, 4, 1), Hero(5, 4, 3)], 7, hero: K);
            s = Bow(s, k2);
            return InFight(withK1 ? Bow(s, K) : s, E, K, k2, new UnitId(4), new UnitId(5));
        }

        Assert.Equal(P(4, 2), Queries.KiterSquare(R, Make(true, P(2, 2)), k2, E));
        Assert.Equal(P(4, 2), Queries.KiterSquare(R, Make(true, P(2, 2)), K, E));

        var s = Make(true, P(1, 2));
        var r = Go(s);

        AssertKited(r, K, P(3, 1), P(4, 2));
        Assert.Null(Queries.KiterSquare(R, r.State, k2, E));
        AssertNotKited(r, s, k2);

        // Control: without K1, K2 steps to (4,2).
        var alone = Go(Make(false, P(1, 2)));
        AssertKited(alone, k2, P(3, 3), P(4, 2));
    }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void An_ask_me_Receive_resume_reaches_Kiters_Step(bool take)
    {
        // Lead's call 11, the second site: P on askMe for verb.receive suspends the step after it; K (default) is walked
        // only on the answer (ResolveMoveReceive), and before the shrine on (2,2) asks E.
        var s = WithPike(Walk(map: Shrine22, others: [Pikeman()]));
        s = Edit(s, X, u => u with { Reactions = [new ReactionSetting(VerbIds.Receive, ReactionMode.AskMe)] });

        var asked = Go(s);
        Assert.Equal((DecisionKind.Reaction, X), (asked.State.Pending!.Kind, asked.State.Pending.Unit));
        Assert.NotNull(asked.State.Moving);
        Assert.False(Kited(asked, K));

        var r = Engine.Apply(asked.State, new AnswerDecisionCommand(asked.State.Pending.Id, take ? Resolution.Take : Resolution.Decline), R);
        Assert.True(r.Ok, r.Error.ToString());

        int bow = BowOf(s, K).Id;
        int kited = IndexOf(r.Events, new ReactionTaken(K, PropertyRules.KitersStepId));
        Assert.True(kited >= 0);
        Assert.Equal(new ItemChargeSpent(K, bow, PropertyRules.KitersStepId), r.Events[kited + 1]);
        Assert.Equal(new UnitMoved(K, P(3, 2), P(4, 2)), r.Events[kited + 2]);
        int shrine = r.Events.IndexOf(r.Events.OfType<DecisionRequested>().Single());
        Assert.Equal(DecisionKind.ShrineBoon, ((DecisionRequested)r.Events[shrine]).Decision.Kind);
        Assert.True(kited + 2 < shrine, $"{kited} {shrine}");
        Assert.Equal((DecisionKind.ShrineBoon, E), (r.State.Pending!.Kind, r.State.Pending.Unit));
    }

    [Fact]
    public void Monsters_never_step()
    {
        // pin: the party gate (Threat.KiterOffered, Task 4); control: A_hostile_stepping_adjacent_is_stepped_away_from,
        // the same scene with the factions the other way round. Here the crossbow holder is on the enemy side and the
        // party hero E (2) steps next to it.
        var s = Walk(kiter: EnemyHero(1, 3, 2, str: 1), mover: Hero(2, 1, 2));

        var r = Go(s);

        Assert.Contains(new UnitMoved(E, P(1, 2), P(2, 2)), r.Events);
        AssertNotKited(r, s, K);
    }

    [Fact]
    public void An_allys_push_never_triggers()
    {
        // pin: passes at HEAD (no walk runs off a push); control: A_hostile_stepping_adjacent_is_stepped_away_from, E
        // reaching (2,2) by its own MoveCommand. Lead's call 6: the ally A (3, Strength 2) at (0,2) hits E with a warhammer
        // on A's turn and pushes it from (1,2) onto (2,2), next to K: forced movement, not E's own.
        GameState Make(ulong seed)
        {
            var s = Walk(seed, first: X, others: [Hero(3, 0, 2, str: 2)]);
            return Give(Arm(R, s, X, Warhammer), E, AbilityFixtures.Exposed);
        }

        var s = Make(SeedWhere(Make, x => Use(R, x, X, E), PlainHit));
        Assert.False(Weapons.IsStrained(R, s, X, R.FindItem(Warhammer)!));

        var r = Use(R, s, X, E);

        Assert.True(r.Ok, r.Error.ToString());
        var push = Assert.Single(r.Events.OfType<ForcedMoved>());
        Assert.Equal((X, E, P(1, 2), P(2, 2)), (push.Causer, push.Moved, push.From, push.To));
        Assert.Equal(1, GridPos.Distance(r.State.FindUnit(E)!.Pos, r.State.FindUnit(K)!.Pos));
        AssertNotKited(r, s, K);
    }

    [Fact]
    public void Out_of_combat_a_move_never_triggers()
    {
        // pin: passes at HEAD; control: A_hostile_stepping_adjacent_is_stepped_away_from. Out of combat E's move is a tick.
        var s = Walk(calm: true);
        Assert.Null(s.Combat);

        var r = Go(s);

        Assert.Equal(P(2, 2), r.State.FindUnit(E)!.Pos);
        AssertNotKited(r, s, K);
    }
}
