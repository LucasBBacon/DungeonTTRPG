using Dungeon.Core.Combat;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// The roll-mode cap's three queries (M1-17f-2 Task 1; AR 8.1 rule 6, AR 16.3): <see cref="Turns.FirstTurnPending"/>
/// (AR 16.3 <c>forewarnedOpen</c>, derived; lead's calls 8 and 9), <see cref="Armour.ChargedBonus"/> (the charged
/// exclusion reads the AC term; lead's call 7) and <see cref="Contests.AttackRollMode"/> (the one owner of a weapon
/// attack's fold pairs; lead's call 4). Repository content.
/// </summary>
public class GearCapQueryTests
{
    private static readonly RulesContext R = RulesContext.Create(Catalogue.Content);

    private static readonly UnitId A = new(3);
    private static readonly UnitId B = new(4);
    private static readonly UnitId C = new(5);
    private static readonly UnitId Outsider = new(9);

    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);

    private static readonly DamageRoll Lethal =
        new([new PartRoll(new DamagePart(DamageType.Slashing, 0, 0, 40), [], 40)], false);

    // --- FirstTurnPending ---

    // Three foes A (3), B (4), C (5) in a fight in that order; unit 9 is in the state but not in the order.
    private static GameState Foes() =>
        ItemFixtures.Fight(
            GameState.Create(
                GridMap.Parse("..........", ".........."),
                [WeaponFixtures.Foe(3, 0, 0), WeaponFixtures.Foe(4, 2, 0), WeaponFixtures.Foe(5, 4, 0), WeaponFixtures.Foe(9, 8, 1)],
                7),
            A, B, C);

    private static GameState Turn(GameState s, int current, long round, bool vacated, bool before) =>
        s with { Combat = s.Combat! with { Current = current, Round = round, TurnVacated = vacated, BeforeRound1 = before } };

    // Hand-set: the striker's budget carries the opener's one action, then it is marked as CombatStartTests marks it.
    private static GameState Opened(GameState s, UnitId striker)
    {
        var charge = new OpenerCharge(new TurnBudget(0, 1, false, false, false, false), []);
        s = s with
        {
            Units = [.. s.Units.Select(u => u.Id == striker ? u with { Budget = u.Budget with { ActionsUsed = 1 } } : u)],
        };
        return Turns.MarkOpener(s, striker, charge);
    }

    public static TheoryData<string, bool, bool, int, long, bool, bool, int, bool> FirstTurnRows => new()
    {
        { "before round 1", true, false, 0, 1, false, true, 3, true },
        { "the holder", true, false, 1, 1, false, false, 4, false },
        { "a later slot", true, false, 1, 1, false, false, 5, true },
        { "an earlier slot", true, false, 1, 1, false, false, 3, false },
        { "vacated onto the next", true, false, 1, 1, true, false, 4, true },
        { "round 2", true, false, 1, 2, false, false, 5, false },
        { "not in the order", true, false, 1, 1, false, false, 9, false },
        { "no combat", false, false, 0, 1, false, false, 3, true },
        // Lead's call 9 (owner answer 2): the opener is the striker's own turn, so the mark closes the window.
        { "the opener", true, true, 0, 1, false, true, 3, false },
    };

    [Theory]
    [MemberData(nameof(FirstTurnRows))]
    public void FirstTurnPending_rows(
        string row, bool fight, bool opener, int current, long round, bool vacated, bool before, int unit, bool expected)
    {
        _ = row;
        var s = Turn(Foes(), current, round, vacated, before);
        var id = new UnitId(unit);
        if (opener)
        {
            s = Opened(s, id);
        }

        if (!fight)
        {
            s = s with { Combat = null };
        }

        Assert.Equal(expected, Turns.FirstTurnPending(s, id));
    }

    public static TheoryData<string> HarmRows => new() { "a death before the holder", "the holder's death", "a death before round 1" };

    // Harm is one of Order's two writers: the index test stays exact after a removal.
    [Theory]
    [MemberData(nameof(HarmRows))]
    public void FirstTurnPending_stays_exact_when_Harm_removes_a_unit(string row)
    {
        switch (row)
        {
            case "a death before the holder":
            {
                var (_, s) = Harm.Deal(R, Turn(Foes(), 1, 1, false, false), A, Lethal);
                Assert.Null(s.FindUnit(A));
                Assert.False(Turns.FirstTurnPending(s, B));
                Assert.True(Turns.FirstTurnPending(s, C));
                break;
            }

            case "the holder's death":
            {
                var (_, s) = Harm.Deal(R, Turn(Foes(), 1, 1, false, false), B, Lethal);
                Assert.Null(s.FindUnit(B));
                Assert.True(s.Combat!.TurnVacated);
                Assert.Equal(1, s.Combat.Current);
                Assert.True(Turns.FirstTurnPending(s, C));
                break;
            }

            case "a death before round 1":
            {
                var (_, s) = Harm.Deal(R, Turn(Foes(), 0, 1, false, true), A, Lethal);
                Assert.Null(s.FindUnit(A));
                Assert.True(Turns.FirstTurnPending(s, B));
                Assert.True(Turns.FirstTurnPending(s, C));
                break;
            }

            default:
                throw new ArgumentException(row, nameof(row));
        }
    }

    // --- ChargedBonus ---

    // H a party hero at (0,0), F a tough foe at (1,0), in a fight; H's off hand as the row arms it.
    private static GameState Scene(Func<GameState, GameState> arm) =>
        WeaponFixtures.InFight(
            arm(GameState.Create(GridMap.Parse("......", "......"), [WeaponFixtures.Hero(1, 0, 0), WeaponFixtures.ToughFoe(2, 1, 0)], 7)),
            H,
            F);

    // Hand-set after the fight helper returns (17f-1 Global Constraints).
    private static GameState Raised(GameState s) =>
        s with { Units = [.. s.Units.Select(u => u.Id == H ? u with { Budget = u.Budget with { Raised = true } } : u)] };

    private static GameState TollTakers(GameState s) => WeaponFixtures.Arm(R, s, H, null, RaiseTests.TollTakers);

    public static TheoryData<string, int> ChargedRows => new()
    {
        { "not raised", 0 },
        { "raised, no shield", 0 },
        { "raised, the shield in set B", 0 },
        { "raised, an untrained shield", 0 },
        { "raised, under Pry", 0 },
        { "raised, trained, active", Armour.RaiseBonus },
        { "a seam unit, not raised", 0 },
        // Hand-set: a seam unit gets no gear grant, so no legal play raises it.
        { "a seam unit, hand-raised", Armour.RaiseBonus },
    };

    [Theory]
    [MemberData(nameof(ChargedRows))]
    public void ChargedBonus_rows(string row, int expected)
    {
        var rules = R;
        var ac = AcAttack.Plain;
        var seam = R.WithMonsterArmour([new MonsterArmour(H, null, null, R.FindItem(ItemFixtures.Shield))]);
        var s = row switch
        {
            "not raised" => Scene(TollTakers),
            "raised, no shield" => Raised(Scene(st => st)),
            "raised, the shield in set B" => Raised(Scene(st => WeaponFixtures.Arm(R, st, H, null, RaiseTests.TollTakers, WeaponSetId.B))),
            "raised, an untrained shield" => Raised(Scene(TollTakers)),
            "raised, under Pry" => Raised(Scene(TollTakers)),
            "raised, trained, active" => Raised(Scene(TollTakers)),
            "a seam unit, not raised" => Scene(st => st),
            "a seam unit, hand-raised" => Raised(Scene(st => st)),
            _ => throw new ArgumentException(row, nameof(row)),
        };
        if (row == "raised, an untrained shield")
        {
            rules = R.WithArmourTraining([new UnitArmourTraining(H, ArmourTraining.Heavy, false)]);
        }
        else if (row == "raised, under Pry")
        {
            ac = new AcAttack(true);
        }
        else if (row.StartsWith("a seam unit", StringComparison.Ordinal))
        {
            rules = seam;
        }

        Assert.Equal(expected, Armour.ChargedBonus(rules, s, H, ac));
    }

    // --- AttackRollMode ---

    // Pin: passes once it compiles. Control: the four expected modes differ, so a fold that ignored either extra source
    // would fail a row.
    [Fact]
    public void AttackRollMode_is_PrepareAttacks_mode()
    {
        var s = Scene(st => st);
        var spec = new AttackSpec(Ability.Strength, true);
        (bool Dis, bool Adv, RollMode Mode)[] rows =
        [
            (false, false, RollMode.Normal),
            (true, false, RollMode.Disadvantage),
            (false, true, RollMode.Advantage),
            (true, true, RollMode.Normal),
        ];

        foreach (var (dis, adv, mode) in rows)
        {
            var folded = Contests.AttackRollMode(R, s, H, F, dis, adv);
            Assert.Equal(Contests.PrepareAttack(R, s, H, F, spec, dis, adv).Mode, folded);
            Assert.Equal(mode, folded);
        }
    }
}
