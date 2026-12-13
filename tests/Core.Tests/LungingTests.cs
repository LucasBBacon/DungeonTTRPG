using System.Collections.Immutable;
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
/// M1-16e-4 Task 7 (lead's calls 15, 16, 19 and 20; owner answer 31): the Lunging command. A free command spends one use
/// of the held Lunging item's <c>rest</c> pool (<see cref="ItemPools.HeldPayer"/> on the active set) and grants the turn
/// holder <see cref="CombatState.Lunging"/> naming its target, with 0 squares used. The grant ends at the holder's turn
/// end (<c>Turns.StartTurn</c> resets it). The party hero H (1, level 1, Strength 1) at (0,1) holds Forager's Spear in
/// its active main hand; the ally A (2) at (0,0); the enemies T (3) at (3,1) and U (4) at (5,1); turn order H, T, U, A,
/// H holding the turn in round 1, on an open 7×3 map.
/// </summary>
public class LungingTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId A = new(2);
    private static readonly UnitId T = new(3);
    private static readonly UnitId U = new(4);

    private const string Spear = "item.weapon.foragers_spear";
    private const string NoMoveId = "test.lunging.no_own_movement";

    private static readonly RulesContext R = ChargeFixtures.Rules(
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
}
