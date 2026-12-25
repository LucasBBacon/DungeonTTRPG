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
/// M1-16e-4 Task 7 (lead's calls 15, 16, 19 and 20; owner answer 31): the Lunging command. A free command spends one use
/// of the held Lunging item's <c>rest</c> pool (<see cref="ItemPools.HeldPayer"/> on the active set) and grants the turn
/// holder <see cref="CombatState.Lunging"/> naming its target, with 0 squares used. The grant ends at the holder's turn
/// end (<c>Turns.StartTurn</c> resets it). The party hero H (1, level 1, Strength 1) at (0,1) holds Forager's Spear in
/// its active main hand; the ally A (2) at (0,0); the enemies T (3) at (3,1) and U (4) at (5,1); turn order H, T, U, A,
/// H holding the turn in round 1, on an open 7×3 map. Task 8 (lead's calls 17, 18, 21 and 24; owner answer 32): granted
/// steps spend the grant, not movement; the target makes no OA on one but still Receives; the next own-turn weapon attack
/// ends the grant. Its rows use the walking scene (<c>Walking</c>, below). Task 9 (lead's call 22; owner answers 31 and 33):
/// once a granted square is used, the holder's own-turn declared weapon attacks must name the grant's target
/// (<see cref="CommandError.LungingTargetOnly"/>) until the grant ends; a dead or departed target lifts the lock, a Hidden
/// one does not; a Cleave second, a Shove and a stale grant between turns are never locked.
/// </summary>
public class LungingTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId A = new(2);
    private static readonly UnitId T = new(3);
    private static readonly UnitId U = new(4);

    private const string Spear = "item.weapon.foragers_spear";
    private const string NoMoveId = "test.lunging.no_own_movement";

    // Task 8 adds the fixture opportunity attack record (AbilityFixtures.Opportunity, policy always) for its OA rows.
    private static readonly RulesContext R = ChargeFixtures.RulesWith(
        [AbilityFixtures.Opportunity()],
        ContestKit.Def(NoMoveId, "trait", """{"target": "unit", "flag": "noOwnMovement"}"""));

    private static readonly GridMap Open = GridMap.Parse(".......", ".......", ".......");

    // The spear is item 1, at `at` (H's active main hand by default).
    private static GameState Calm(int level = 1, ItemLocation? at = null, bool armed = true)
    {
        var s = GameState.Create(Open, [Hero(1, 0, 1, str: 1, level: level), Hero(2, 0, 0), Foe(3, 3, 1), Foe(4, 5, 1)], 7, hero: H);
        if (armed)
        {
            s = ItemFixtures.Seed(R, s, [(Spear, at ?? new WeaponSetSlot(H, WeaponSetId.A, Hand.Main), 1)]).State;
            Assert.False(Weapons.IsStrained(R, s, H, R.FindItem(Spear)!));
        }

        return s;
    }

    private static GameState Fighting(int level = 1, ItemLocation? at = null, bool armed = true) =>
        InFight(Calm(level, at, armed), H, T, U, A);

    private static GameState Edit(GameState s, UnitId unit, Func<Unit, Unit> edit)
    {
        var u = s.FindUnit(unit)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), edit(u)) };
    }

    private static GameState Insert(GameState s, string id, UnitId holder) =>
        Conditions.Insert(R, s, id, holder, new EffectSource(holder), ConditionInsert.None).Next;

    private static GameState Give(GameState s, UnitId unit, string effect) => Effects.Effects.Apply(s, effect, unit, new EffectSource(unit));

    // `held` grappled by `holder`.
    private static GameState Grappled(GameState s, UnitId held, UnitId holder)
    {
        var (_, next, outcome, _) = Conditions.Run(
            R, s, new ConditionApplication(Catalogue.Grappled, held, new EffectSource(holder), ConditionEntry.SkillAction));
        Assert.Equal(ConditionOutcomeKind.Applied, outcome.Kind);
        return next;
    }

    private static int? Current(GameState s) => ItemPools.Current(R, s, s.Items.Single(i => i.Id == 1), PropertyRules.LungingId);

    private static StepResult Take(GameState s, UnitId user, UnitId target) => Engine.Apply(s, new LungingCommand(user, target), R);

    private static StepResult Taken(GameState s, UnitId target)
    {
        var r = Take(s, H, target);
        Assert.Equal(CommandError.None, r.Error);
        return r;
    }

    [Fact]
    public void Taking_spends_one_charge_and_grants_2()
    {
        var s = Fighting();
        Assert.Equal(1, Current(s));
        var budget = s.FindUnit(H)!.Budget;

        var r = Taken(s, T);

        Assert.Equal<GameEvent>([new ItemChargeSpent(H, 1, PropertyRules.LungingId), new LungingGranted(H, T, 1)], r.Events);
        Assert.Equal(new LungingGrant(T, 0), r.State.Combat!.Lunging);
        Assert.Equal(0, Current(r.State));

        // A free command: no action, bonus action or free interaction, and no movement.
        Assert.Equal(budget, r.State.FindUnit(H)!.Budget);
        Assert.Equal(0, r.State.FindUnit(H)!.Budget.MovementUsed);
        Assert.Equal(s.Tick, r.State.Tick);
        Assert.Equal(s.Phase, r.State.Phase);

        // The state is a legal save.
        Assert.Equal(StateDigest.Of(r.State), StateDigest.Of(Snapshot.Load(Snapshot.Save(r.State))));
    }

    // Bar the Way stops the holder (M1-20c plan call 9; no M1 play reaches it: only foes are stopped, and only the party
    // takes a grant). An unused grant is over, so a second charge may buy another, whole; a used one still counts as the turn's.
    [Fact]
    public void After_a_stop_an_unused_grant_may_be_taken_anew_and_a_used_one_may_not()
    {
        var s = Taken(Fighting(level: 5), T).State;
        Assert.Equal(CommandError.LungingActive, Take(s, H, T).Error);

        Assert.Equal(new LungingGrant(T, 0), Taken(Lunging.Stop(s, H), T).State.Combat!.Lunging);

        var used = s with { Combat = s.Combat! with { Lunging = new LungingGrant(T, 1) } };
        Assert.Equal(CommandError.LungingActive, Take(Lunging.Stop(used, H), H, T).Error);
    }

    [Fact]
    public void LungingGranted_raises_no_rule_event() =>
        Assert.True(R.EventsRaisedBy(new LungingGranted(H, T, 1)).IsEmpty);

    public static TheoryData<string, CommandError> RefusalRows => new()
    {
        { "unknown unit", CommandError.UnknownUnit },
        { "a monster user", CommandError.InvalidTarget },
        { "out of combat", CommandError.NotInCombat },
        { "not its turn", CommandError.NotYourTurn },
        { "before round 1", CommandError.NotYourTurn },
        { "a vacated turn", CommandError.NotYourTurn },
        { "a grant live with a charge left (H level 5)", CommandError.LungingActive },
        { "a grant live with no charge left (H level 1)", CommandError.LungingActive },
        { "no Lunging item", CommandError.NoUsesLeft },
        { "spent", CommandError.NoUsesLeft },
        { "the spear in set B", CommandError.NoUsesLeft },
        { "the spear in the pack", CommandError.NoUsesLeft },
        { "noOwnMovement", CommandError.MovementDenied },
        { "Grappled (speed 0)", CommandError.NoMovementLeft },
        { "an unknown target", CommandError.UnknownUnit },
        { "itself", CommandError.InvalidTarget },
        { "an ally", CommandError.InvalidTarget },
        { "a target at 0 HP", CommandError.InvalidTarget },
        { "a Hidden target", CommandError.TargetHidden },
    };

    [Theory]
    [MemberData(nameof(RefusalRows))]
    public void Refusals(string row, CommandError expected)
    {
        // The positive control: the unedited scene takes it.
        Taken(Fighting(), T);

        var combat = Fighting().Combat!;
        var (s, user, target) = row switch
        {
            "unknown unit" => (Fighting(), new UnitId(9), T),
            "a monster user" => (Fighting(), T, H),
            "out of combat" => (Calm(), H, T),
            "not its turn" => (Fighting() with { Combat = combat with { Current = 1 } }, H, T),
            "before round 1" => (Fighting() with { Combat = combat with { BeforeRound1 = true, Current = 0, Round = 1 }, Pending = null }, H, T),
            "a vacated turn" => (Fighting() with { Combat = combat with { TurnVacated = true } }, H, T),
            "a grant live with a charge left (H level 5)" => (Taken(Fighting(level: 5), U).State, H, T),
            "a grant live with no charge left (H level 1)" => (Taken(Fighting(), U).State, H, T),
            "no Lunging item" => (Fighting(armed: false), H, T),
            "spent" => (ChargeFixtures.Spend(Fighting(), H, 1, PropertyRules.LungingId), H, T),
            "the spear in set B" => (Fighting(at: new WeaponSetSlot(H, WeaponSetId.B, Hand.Main)), H, T),
            "the spear in the pack" => (Fighting(at: new PackSlot(H, 0)), H, T),
            "noOwnMovement" => (Give(Fighting(), H, NoMoveId), H, T),
            "Grappled (speed 0)" => (Grappled(Fighting(), H, U), H, T),
            "an unknown target" => (Fighting(), H, new UnitId(9)),
            "itself" => (Fighting(), H, H),
            "an ally" => (Fighting(), H, A),
            "a target at 0 HP" => (Edit(Fighting(), T, u => u with { Hp = 0 }), H, T),
            "a Hidden target" => (Insert(Fighting(), Catalogue.Hidden, T), H, T),
            _ => throw new ArgumentOutOfRangeException(nameof(row)),
        };

        // Each row's premise holds.
        switch (row)
        {
            case "a grant live with a charge left (H level 5)":
                Assert.Equal(1, Current(s));
                Assert.NotNull(s.Combat!.Lunging);
                break;
            case "a grant live with no charge left (H level 1)":
                Assert.Equal(0, Current(s));
                Assert.NotNull(s.Combat!.Lunging);
                break;
            case "the spear in set B":
                Assert.Equal(WeaponSetId.A, s.FindUnit(H)!.ActiveSet);
                Assert.Equal(1, Current(s));
                break;
            case "the spear in the pack":
                Assert.Equal(1, Current(s));
                break;
            case "noOwnMovement":
                Assert.True(Conditions.HasFlag(R, s, H, Conditions.NoOwnMovementFlag));
                break;
            case "Grappled (speed 0)":
                Assert.Equal(0, Effects.Effects.Number(R, s, H, "speed"));
                break;
            case "a Hidden target":
                Assert.True(Conditions.HoldsHidden(s, T));
                break;
        }

        var r = Take(s, user, target);

        Assert.Equal(expected, r.Error);
        Assert.Same(s, r.State);
        Assert.Empty(r.Events);
    }

    [Fact]
    public void A_unit_with_no_movement_left_may_take_it()
    {
        var s = Fighting();
        var speed = Effects.Effects.Number(R, s, H, "speed");
        Assert.True(speed > 0);
        s = Edit(s, H, u => u with { Budget = u.Budget with { MovementUsed = checked((int)speed) } });
        Assert.Equal(0, Turns.MovementLeft(R, s, H));

        var r = Taken(s, T);

        Assert.Equal(new LungingGrant(T, 0), r.State.Combat!.Lunging);
    }

    [Fact]
    public void A_Prone_holder_may_take_it()
    {
        var s = Insert(Fighting(), Catalogue.Prone, H);
        Assert.True(Conditions.HasFlag(R, s, H, Conditions.CrawlingFlag));

        var r = Taken(s, T);

        Assert.Equal(new LungingGrant(T, 0), r.State.Combat!.Lunging);
    }

    [Fact]
    public void The_grant_ends_at_turn_end()
    {
        var s = Taken(Fighting(), T).State;
        Assert.NotNull(s.Combat!.Lunging);

        var r = Engine.Apply(s, new EndTurnCommand(H), R);

        Assert.Equal(CommandError.None, r.Error);
        Assert.True(r.State.Combat!.HoldsTurn(T));
        Assert.Null(r.State.Combat.Lunging);

        // The grant's target now holds the turn, and the state is still a legal save (CheckCombat refuses a grant naming
        // the turn holder).
        Assert.Equal(StateDigest.Of(r.State), StateDigest.Of(Snapshot.Load(Snapshot.Save(r.State))));
    }

    [Fact]
    public void Taking_it_again_after_the_grant_ends_is_allowed()
    {
        // b2: two uses at level 5. The first grant ends at H's turn end; on H's next turn it may take a second.
        var s = Taken(Fighting(level: 5), T).State;
        foreach (var unit in new[] { H, T, U, A })
        {
            s = Engine.Apply(s, new EndTurnCommand(unit), R).State;
        }

        Assert.True(s.Combat!.HoldsTurn(H));
        Assert.Null(s.Combat.Lunging);
        Assert.Equal(1, Current(s));

        var r = Taken(s, U);

        Assert.Equal(new LungingGrant(U, 0), r.State.Combat!.Lunging);
        Assert.Equal(0, Current(r.State));
    }

    // --- M1-16e-4 Task 8 (lead's calls 17, 18, 21, 23 and 24; owner answer 32; Review Focus 3) ---
    //
    // The walking scene, on an open 7×5 map: H (1, level `level`, Strength 1) at `h` with the spear (item 1) in its active
    // main hand; the ally A (2) at (0,4); T (3) at `t`, an enemy hero block (60 HP, Strength 1) holding `tWeapon` (a
    // longsword by default; a pike for the reach-2 rows), reacting (the fixture OA, policy always) when `tReacts`; U (4)
    // at `u`, an enemy hero block with empty hands, reacting when `uReacts`. Turn order H, T, U, A, H holding the turn.

    private const string Longsword = "item.weapon.longsword";
    private const string Pike = "item.weapon.pike";

    private static readonly GridMap Wide = GridMap.Parse(".......", ".......", ".......", ".......", ".......");

    private static GridPos P(int x, int y) => new(x, y);

    // A hero block on the enemy side (so it takes OAs and Receives as a hero does), 60 HP.
    private static Unit EnemyHero(int id, GridPos at, bool reacts)
    {
        var u = Hero(id, at.X, at.Y, str: 1);
        u = u with { Faction = Faction.Enemy, Stats = u.Stats with { HpTier = HpTier.Table, TableHp = 60 }, Hp = 60 };
        return reacts ? Reacting(u) : u;
    }

    private static GameState Walking(
        GridPos h, GridPos t, GridPos? u = null, string tWeapon = Longsword, bool tReacts = true, bool uReacts = false,
        int level = 1, string main = Spear, string? off = null, ulong seed = 7)
    {
        var s = GameState.Create(
            Wide,
            [Hero(1, h.X, h.Y, str: 1, level: level), Hero(2, 0, 4), EnemyHero(3, t, tReacts), EnemyHero(4, u ?? P(6, 0), uReacts)],
            seed,
            hero: H);

        // Task 9: H's main hand (item 1) is the spear unless named, and its off hand empty unless named.
        s = Arm(R, s, H, main, off);
        s = Arm(R, s, T, tWeapon);
        Assert.False(Weapons.IsStrained(R, s, H, R.FindItem(main)!));
        if (off is not null)
        {
            // M1-17d-2: an off-hand shield (the bash row) is read through its own strain query; Weapons.IsStrained
            // takes only a weapon.
            var item = R.FindItem(off)!;
            Assert.False(item.Weapon is not null ? Weapons.IsStrained(R, s, H, item) : Armour.IsStrainedBy(R, s, H, item));
        }

        Assert.False(Weapons.IsStrained(R, s, T, R.FindItem(tWeapon)!));
        s = InFight(s, H, T, U, A);
        Assert.Equal(6, Effects.Effects.Number(R, s, H, "speed"));
        return s;
    }

    private static StepResult Move(GameState s, Direction dir, bool drag = false) =>
        Engine.Apply(s, new MoveCommand(H, dir, drag), R);

    private static GameState Moved(GameState s, Direction dir, bool drag = false)
    {
        var r = Move(s, dir, drag);
        Assert.True(r.Ok, r.Error.ToString());
        return r.State;
    }

    private static TurnBudget BudgetOf(GameState s, UnitId unit) => s.FindUnit(unit)!.Budget;

    private static bool Provoked(StepResult r, UnitId reactor) =>
        r.Events.Any(e => e is OpportunityAttacked { Reactor: var x } && x == reactor)
        || r.Events.Any(e => e is ReactionTaken { Reactor: var y } && y == reactor);

    [Fact]
    public void Two_granted_steps_spend_no_movement_and_count_as_moved()
    {
        // H (2,2) next to T (3,2) steps W twice, out of T's zone; the third step is paid.
        var s = Taken(Walking(P(2, 2), P(3, 2)), T).State;

        s = Moved(s, Direction.W);
        s = Moved(s, Direction.W);

        Assert.Equal((0, 2), (BudgetOf(s, H).MovementUsed, BudgetOf(s, H).SquaresMoved));
        Assert.Equal(new LungingGrant(T, 2), s.Combat!.Lunging);
        Assert.Equal(6, Turns.MovementLeft(R, s, H));

        s = Moved(s, Direction.N);

        Assert.Equal((1, 3), (BudgetOf(s, H).MovementUsed, BudgetOf(s, H).SquaresMoved));
        Assert.Equal(new LungingGrant(T, 2), s.Combat!.Lunging);
    }

    [Fact]
    public void A_crawl_step_costs_2_granted()
    {
        var s = Insert(Walking(P(2, 2), P(6, 4)), Catalogue.Prone, H);
        Assert.True(Conditions.HasFlag(R, s, H, Conditions.CrawlingFlag));
        s = Taken(s, T).State;

        s = Moved(s, Direction.W);
        Assert.Equal(new LungingGrant(T, 2), s.Combat!.Lunging);
        Assert.Equal((0, 1), (BudgetOf(s, H).MovementUsed, BudgetOf(s, H).SquaresMoved));

        s = Moved(s, Direction.W);
        Assert.Equal(new LungingGrant(T, 2), s.Combat!.Lunging);
        Assert.Equal((2, 2), (BudgetOf(s, H).MovementUsed, BudgetOf(s, H).SquaresMoved));
    }

    [Fact]
    public void A_step_costing_more_than_is_left_is_paid_from_movement()
    {
        // H at (2,2) holds U at (3,2) (U Grappled by H). One granted step N to (2,1) keeps U at distance 1, so the grapple
        // holds. The drag step W then costs 2 with 1 granted square left: it is paid from movement, with no split.
        var s = Grappled(Walking(P(2, 2), P(6, 4), u: P(3, 2)), U, H);
        s = Taken(s, T).State;

        s = Moved(s, Direction.N);
        Assert.Equal(new LungingGrant(T, 1), s.Combat!.Lunging);
        Assert.Equal(0, BudgetOf(s, H).MovementUsed);
        Assert.Equal(U, ForcedMovement.Dragged(s, H)?.Id);

        s = Moved(s, Direction.W, drag: true);
        Assert.Equal(new LungingGrant(T, 1), s.Combat!.Lunging);
        Assert.Equal((2, 2), (BudgetOf(s, H).MovementUsed, BudgetOf(s, H).SquaresMoved));
        Assert.Equal(P(1, 1), s.FindUnit(H)!.Pos);
        Assert.Equal(P(2, 1), s.FindUnit(U)!.Pos);
    }

    [Fact]
    public void Speed_0_gives_no_granted_step()
    {
        // U beside H grapples it after the take: speed 0, so no granted step.
        GameState Scene() => Taken(Walking(P(2, 2), P(6, 4), u: P(3, 2)), T).State;

        // Positive control: with no grapple the same step is granted.
        var control = Moved(Scene(), Direction.W);
        Assert.Equal(new LungingGrant(T, 1), control.Combat!.Lunging);

        var s = Grappled(Scene(), H, U);
        Assert.Equal(0, Effects.Effects.Number(R, s, H, "speed"));

        var r = Move(s, Direction.W);

        Assert.Equal(CommandError.NoMovementLeft, r.Error);
        Assert.Same(s, r.State);
        Assert.Empty(r.Events);
        Assert.Equal(new LungingGrant(T, 0), r.State.Combat!.Lunging);
    }

    [Fact]
    public void Granted_steps_go_on_with_no_movement_left()
    {
        var s = Edit(Walking(P(2, 2), P(6, 4)), H, u => u with { Budget = u.Budget with { MovementUsed = 6 } });
        Assert.Equal(0, Turns.MovementLeft(R, s, H));
        s = Taken(s, T).State;

        s = Moved(s, Direction.W);
        s = Moved(s, Direction.W);
        Assert.Equal(new LungingGrant(T, 2), s.Combat!.Lunging);
        Assert.Equal(6, BudgetOf(s, H).MovementUsed);

        var r = Move(s, Direction.N);

        Assert.Equal(CommandError.NoMovementLeft, r.Error);
        Assert.Same(s, r.State);
    }

    [Fact]
    public void Stand_never_spends_the_grant()
    {
        // The stand is paid from movement as at HEAD (half speed, 3); the grant is untouched, so the next step is granted.
        var s = Insert(Walking(P(2, 2), P(6, 4)), Catalogue.Prone, H);
        s = Taken(s, T).State;
        long stand = Turns.StandCost(R, s, H);

        var stood = Engine.Apply(s, new StandCommand(H), R);
        Assert.Equal(CommandError.None, stood.Error);
        s = stood.State;
        Assert.Equal(new LungingGrant(T, 0), s.Combat!.Lunging);
        Assert.Equal(stand, BudgetOf(s, H).MovementUsed);

        s = Moved(s, Direction.W);
        Assert.Equal(new LungingGrant(T, 1), s.Combat!.Lunging);
        Assert.Equal(stand, BudgetOf(s, H).MovementUsed);
    }

    [Fact]
    public void The_target_makes_no_OA_on_a_granted_step()
    {
        var s = Taken(Walking(P(2, 2), P(3, 2)), T).State;
        Assert.Equal(ReactionMode.Always, Reactions.Mode(R, s, T, AbilityFixtures.OpportunityAttack));

        var r = Move(s, Direction.W);

        Assert.True(r.Ok, r.Error.ToString());
        Assert.Contains(new UnitMoved(H, P(2, 2), P(1, 2)), r.Events);
        Assert.False(Provoked(r, T));
        Assert.False(r.State.FindUnit(T)!.Budget.ReactionUsed);
        Assert.Equal(new LungingGrant(T, 1), r.State.Combat!.Lunging);
    }

    [Fact]
    public void Without_the_grant_the_same_step_provokes_the_target()
    {
        // pin: passes at HEAD. It is the scene control of The_target_makes_no_OA_on_a_granted_step, which fails without
        // the change (T's OA fires).
        var r = Move(Walking(P(2, 2), P(3, 2)), Direction.W);

        Assert.True(r.Ok, r.Error.ToString());
        Assert.Equal(T, Opportunity(r, T).Source);
        Assert.True(r.State.FindUnit(T)!.Budget.ReactionUsed);
    }

    [Fact]
    public void Another_hostile_still_provokes()
    {
        // U (3,1) and T (3,2) are both next to H (2,2); the step W to (1,2) leaves both zones.
        var s = Taken(Walking(P(2, 2), P(3, 2), u: P(3, 1), uReacts: true), T).State;

        var r = Move(s, Direction.W);

        Assert.True(r.Ok, r.Error.ToString());
        Assert.Contains(new ReactionTaken(U, AbilityFixtures.OpportunityAttack), r.Events);
        Assert.False(Provoked(r, T));
    }

    [Fact]
    public void A_paid_step_with_the_grant_live_still_provokes_the_target()
    {
        // The pikeman T at (4,2): its reach-2 zone holds (2,2), (2,1) and (2,0), not (1,0). Two granted steps stay in it;
        // the paid step out of it draws T's OA.
        var s = Taken(Walking(P(2, 2), P(4, 2), tWeapon: Pike), T).State;

        s = Moved(s, Direction.N);
        s = Moved(s, Direction.N);
        Assert.Equal(new LungingGrant(T, 2), s.Combat!.Lunging);
        Assert.False(s.FindUnit(T)!.Budget.ReactionUsed);

        var r = Move(s, Direction.W);

        Assert.True(r.Ok, r.Error.ToString());
        Assert.Equal(T, Opportunity(r, T).Source);
        Assert.Equal(1, BudgetOf(r.State, H).MovementUsed);
    }

    [Fact]
    public void Queries_Provokers_shows_the_exemption()
    {
        var scene = Walking(P(2, 2), P(3, 2), u: P(3, 1), uReacts: true);
        Assert.Equal([T, U], Queries.Provokers(R, scene, H, Direction.W, false).ToArray());

        var s = Taken(scene, T).State;
        Assert.Equal([U], Queries.Provokers(R, s, H, Direction.W, false).ToArray());

        var spent = s with { Combat = s.Combat! with { Lunging = new LungingGrant(T, 2) } };
        Assert.Equal([T, U], Queries.Provokers(R, spent, H, Direction.W, false).ToArray());
    }

    [Fact]
    public void The_target_still_Receives()
    {
        // Owner answer 32: the pikeman T at (5,2); H steps E from (2,2) into (3,2), in T's reach-2 ring, on a granted step.
        var s = Taken(Walking(P(2, 2), P(5, 2), tWeapon: Pike, tReacts: false), T).State;

        var r = Move(s, Direction.E);

        Assert.True(r.Ok, r.Error.ToString());
        Assert.Contains(new ReactionTaken(T, VerbIds.Receive), r.Events);
        Assert.Equal(new LungingGrant(T, 1), r.State.Combat!.Lunging);
        Assert.Equal(0, BudgetOf(r.State, H).MovementUsed);
    }

    [Fact]
    public void The_next_weapon_attack_ends_the_grant()
    {
        // H (2,2) next to T (3,2) steps N to (2,1), still next to T (the spear has reach 1), and attacks it.
        var s = Taken(Walking(P(2, 2), P(3, 2), tReacts: false), T).State;
        s = Moved(s, Direction.N);
        Assert.Equal(new LungingGrant(T, 1), s.Combat!.Lunging);

        var r = Use(R, s, H, T);

        Assert.True(r.Ok, r.Error.ToString());
        Assert.Null(r.State.Combat!.Lunging);

        s = Moved(r.State, Direction.N);
        Assert.Equal(1, BudgetOf(s, H).MovementUsed);
        Assert.Null(s.Combat!.Lunging);
    }

    [Fact]
    public void An_attack_before_any_granted_square_ends_it_too()
    {
        // U at (2,1) next to H (2,2); the grant names T far off, with no square used.
        var s = Taken(Walking(P(2, 2), P(6, 4), u: P(2, 1)), T).State;

        var r = Use(R, s, H, U);

        Assert.True(r.Ok, r.Error.ToString());
        Assert.Null(r.State.Combat!.Lunging);
    }

    [Fact]
    public void A_Shove_does_not_end_it()
    {
        // H (2,3) steps N to (2,2), next to T (3,2), and shoves it: a skill contest, not a weapon attack.
        var s = Taken(Walking(P(2, 3), P(3, 2), tReacts: false), T).State;
        s = Moved(s, Direction.N);

        var r = Engine.Apply(s, new UseAbilityCommand(H, "act.shove", new UnitsTarget([T])), R);

        Assert.True(r.Ok, r.Error.ToString());
        Assert.Equal(new LungingGrant(T, 1), r.State.Combat!.Lunging);
    }

    [Theory]
    [InlineData(5, CommandError.None)]
    [InlineData(1, CommandError.NoUsesLeft)]
    public void Taking_it_again_after_an_attack_is_allowed_from_b2(int level, CommandError second)
    {
        // H (2,2) next to T (3,2): take, attack T (no square used, so not locked), take again. Level 5 is b2 (two uses);
        // at level 1 (b1, one use) the second take is refused for its pool.
        var first = Taken(Walking(P(2, 2), P(3, 2), tReacts: false, level: level), T);
        var attacked = Use(R, first.State, H, T);
        Assert.True(attacked.Ok, attacked.Error.ToString());
        Assert.Null(attacked.State.Combat!.Lunging);

        var r = Take(attacked.State, H, T);

        Assert.Equal(second, r.Error);
        Assert.Equal(0, Current(r.State));
        if (second == CommandError.None)
        {
            Assert.Equal(new LungingGrant(T, 0), r.State.Combat!.Lunging);
            Assert.Equal(2, first.Events.Concat(r.Events).OfType<ItemChargeSpent>().Count());
        }
        else
        {
            Assert.Same(attacked.State, r.State);
        }
    }

    // ---- Task 9: the target lock (lead's call 22; owner answers 31 and 33) ----

    private const string Dagger = "item.weapon.dagger";
    private const string OffHand = "act.offhand";

    // H (2,3) steps N to (2,2), next to both T (3,2) and U (3,1); from (2,3) U is 2 squares off. Neither reacts.
    private static GameState Lock(string main = Spear, string? off = null, ulong seed = 7) =>
        Walking(P(2, 3), P(3, 2), u: P(3, 1), tReacts: false, main: main, off: off, seed: seed);

    // The grant naming T taken on `s`, then one granted step N.
    private static GameState Stepped(GameState s)
    {
        s = Moved(Taken(s, T).State, Direction.N);
        Assert.Equal(new LungingGrant(T, 1), s.Combat!.Lunging);
        Assert.Equal(0, BudgetOf(s, H).MovementUsed);
        return s;
    }

    private static UseAbilityCommand AttackOn(UnitId target, string ability = Attack) => new(H, ability, new UnitsTarget([target]));

    [Fact]
    public void After_a_granted_square_an_attack_on_another_unit_is_refused()
    {
        var s = Stepped(Lock());

        AssertRefused(R, s, AttackOn(U), CommandError.LungingTargetOnly);
        Assert.Equal(CommandError.LungingTargetOnly, AbilityUse.CheckTarget(R, s, H, Attack, new UnitsTarget([U])));
        Assert.Equal(CommandError.LungingTargetOnly, AbilityUse.Preview(R, s, H, Attack, new UnitsTarget([U])).Error);

        var r = Engine.Apply(s, AttackOn(T), R);

        Assert.True(r.Ok, r.Error.ToString());
        Assert.Null(r.State.Combat!.Lunging);
    }

    // M1-17d-2 lead's call 17: the bash is a declared weapon attack, so the lock binds it and it ends the grant (unlike
    // Shove, A_Shove_at_another_unit_is_not_locked). Control: After_a_granted_square_an_attack_on_another_unit_is_refused,
    // the melee attack on the same scene.
    [Fact]
    public void A_bash_obeys_the_lock_and_ends_the_grant()
    {
        var s = Stepped(Lock(off: ItemFixtures.Shield));

        AssertRefused(R, s, new UseAbilityCommand(H, Attack, new UnitsTarget([U]), AttackMode.Bash), CommandError.LungingTargetOnly);

        var r = Engine.Apply(s, new UseAbilityCommand(H, Attack, new UnitsTarget([T]), AttackMode.Bash), R);

        Assert.True(r.Ok, r.Error.ToString());
        Assert.Null(r.State.Combat!.Lunging);
    }

    [Fact]
    public void Before_any_granted_square_there_is_no_lock()
    {
        // pin: passes before Task 9. Its positive control is After_a_granted_square_an_attack_on_another_unit_is_refused,
        // which fails without the change. H (2,2) is next to T (3,2) and U (3,1) from the start.
        var s = Taken(Walking(P(2, 2), P(3, 2), u: P(3, 1), tReacts: false), T).State;
        Assert.Equal(new LungingGrant(T, 0), s.Combat!.Lunging);
        Assert.False(Lunging.LocksAttack(s, H, U));

        var r = Engine.Apply(s, AttackOn(U), R);

        Assert.True(r.Ok, r.Error.ToString());
        Assert.Null(r.State.Combat!.Lunging);
    }

    [Fact]
    public void The_lock_holds_with_both_squares_used()
    {
        // H (1,3) steps E to (2,3), then N to (2,2): two granted squares.
        var s = Taken(Walking(P(1, 3), P(3, 2), u: P(3, 1), tReacts: false), T).State;
        s = Moved(Moved(s, Direction.E), Direction.N);
        Assert.Equal(new LungingGrant(T, 2), s.Combat!.Lunging);

        AssertRefused(R, s, AttackOn(U), CommandError.LungingTargetOnly);
        Assert.True(Engine.Apply(s, AttackOn(T), R).Ok);
    }

    [Fact]
    public void The_off_hand_attack_is_locked_too()
    {
        // Two light weapons: a plain dagger in the main hand, the Lunging dagger in the off hand (the payer). H attacks T
        // with the main hand before any grant (the off-hand trigger), then takes Lunging naming T and steps once.
        var s = Lock(main: Dagger, off: ChargeFixtures.LungingDagger);
        var main = Engine.Apply(s, AttackOn(T), R);
        Assert.True(main.Ok, main.Error.ToString());
        var payer = Assert.Single(Taken(main.State, T).Events.OfType<ItemChargeSpent>()).Item;
        Assert.Equal(Inventory.At(main.State, new WeaponSetSlot(H, WeaponSetId.A, Hand.Off))!.Id, payer);
        s = Stepped(main.State);

        // The main-hand dagger's Nick is on, so this off-hand attack is Nick's (a command, locked as any declared attack).
        Assert.True(WeaponAttack.NickApplies(R, s, H));
        AssertRefused(R, s, AttackOn(U, OffHand), CommandError.LungingTargetOnly);
        Assert.Equal(CommandError.LungingTargetOnly, AbilityUse.CheckTarget(R, s, H, OffHand, new UnitsTarget([U])));

        var r = Engine.Apply(s, AttackOn(T, OffHand), R);

        Assert.True(r.Ok, r.Error.ToString());
        Assert.Null(r.State.Combat!.Lunging);
    }

    [Fact]
    public void A_Cleave_second_at_another_unit_is_not_refused()
    {
        // pin: passes before Task 9. Its positive control is After_a_granted_square_an_attack_on_another_unit_is_refused.
        // The Lunging handaxe (verb Cleave); after the step H (2,2) hits T (3,2), and the first candidate around T's square
        // in row-major order is U (3,1), next to H.
        static bool Hit(StepResult r) => r.Ok && r.Events.OfType<AttackRolled>().FirstOrDefault(a => a.Target == T)?.Result is { Hit: true };
        GameState Make(ulong seed) => Stepped(Lock(main: ChargeFixtures.LungingHandaxe, seed: seed));
        var s = Make(SeedWhere(Make, x => Engine.Apply(x, AttackOn(T), R), Hit));

        var r = Engine.Apply(s, AttackOn(T), R);

        Assert.True(Hit(r));
        var cleave = Assert.Single(r.Events.OfType<AttackDeclared>(), d => d.Role == AttackRole.Cleave);
        Assert.Equal(U, cleave.Target);
        Assert.Null(r.State.Combat!.Lunging);
    }

    [Fact]
    public void A_Shove_at_another_unit_is_not_locked()
    {
        // pin: passes before Task 9. Its positive control is After_a_granted_square_an_attack_on_another_unit_is_refused, on
        // the same scene, where an attack on U is refused.
        var s = Stepped(Lock());

        var r = Engine.Apply(s, new UseAbilityCommand(H, "act.shove", new UnitsTarget([U])), R);

        Assert.True(r.Ok, r.Error.ToString());
        Assert.Equal(new LungingGrant(T, 1), r.State.Combat!.Lunging);
    }

    [Fact]
    public void A_stale_grant_between_turns_locks_nothing()
    {
        var s = Stepped(Lock());
        var combat = s.Combat!;

        Assert.True(Lunging.LocksAttack(s, H, U));
        Assert.False(Lunging.LocksAttack(s with { Combat = combat with { TurnVacated = true } }, H, U));
        Assert.False(Lunging.LocksAttack(s with { Combat = combat with { Current = 1 } }, H, U));
    }

    [Fact]
    public void The_target_itself_is_never_locked()
    {
        var s = Stepped(Lock());

        Assert.True(Lunging.LocksAttack(s, H, U));
        Assert.False(Lunging.LocksAttack(s, H, T));
    }

    [Fact]
    public void No_fight_locks_nothing()
    {
        var s = Calm();
        Assert.Null(s.Combat);

        Assert.False(Lunging.LocksAttack(s, H, U));
    }

    [Fact]
    public void A_target_gone_lifts_the_lock()
    {
        // Owner answer 33a: a target removed from the state, or at 0 HP, no longer locks.
        var s = Stepped(Lock());
        Assert.True(Lunging.LocksAttack(s, H, U));

        var departed = s with { Units = s.Units.Remove(s.FindUnit(T)!) };
        Assert.False(Lunging.LocksAttack(departed, H, U));

        var dead = Edit(s, T, u => u with { Hp = 0 });
        Assert.False(Lunging.LocksAttack(dead, H, U));

        var r = Engine.Apply(dead, AttackOn(U), R);

        Assert.True(r.Ok, r.Error.ToString());
        Assert.Null(r.State.Combat!.Lunging);
    }

    [Fact]
    public void A_Hidden_target_keeps_the_lock()
    {
        // Owner answer 33b: T turns Hidden; the lock holds, so H has no legal weapon attack until the grant ends.
        var s = Insert(Stepped(Lock()), Catalogue.Hidden, T);
        Assert.True(Conditions.HoldsHidden(s, T));

        AssertRefused(R, s, AttackOn(U), CommandError.LungingTargetOnly);
        AssertRefused(R, s, AttackOn(T), CommandError.TargetHidden);
    }
}
