using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-16c-2 Task 9 (W 7.1 :666-668, W 7.2 rule 3, W 7.5 step 2, W 7.6 :987-992, W 21.2 test 32; owner answer 5; lead's
/// calls 4, 8 and 14): Lunge. On the wielder's own turn (never the opener), after it has moved at least 2 squares by its
/// own movement, its first weapon attack on an adjacent target that was not adjacent at turn start has one more
/// advantage, folded at step 2 with every other source. It raises <c>VerbFired("verb.lunge")</c> (Applied: Lunge
/// qualified, even when a disadvantage cancels it) at the attack's tail. The hero (1, Dexterity 3) at (0,1) with a
/// rapier; the exposed tough foe (2) at (3,1) unless named. In a fight on the hero's turn unless calm.
/// </summary>
public class LungeTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);
    private static readonly UnitId G = new(3);

    private const string Rapier = "item.weapon.rapier";
    private const string CourtiersRapier = "item.weapon.courtiers_rapier";
    private const string Shove = "act.shove";

    private static readonly RulesContext R = Rules();

    private static readonly GridMap Open = GridMap.Parse(
        "..........",
        "..........",
        "..........");

    // The hero (at `hero` when given) with `weapon` (a rapier by default), the foe (or `foe`) and `others` exposed. In a fight in `order` (the
    // id order by default) unless calm.
    private static GameState Scene(
        RulesContext rules, ulong seed = 7, GridPos? hero = null, Unit? foe = null, bool calm = false, UnitId[]? order = null,
        string weapon = Rapier, params Unit[] others)
    {
        var at = hero ?? new GridPos(0, 1);
        var s = GameState.Create(Open, [Hero(1, at.X, at.Y, dex: 3), foe ?? ToughFoe(2, 3, 1), .. others], seed);
        s = Arm(rules, s, H, weapon);
        foreach (var u in s.Units.Where(u => u.Id != H))
        {
            s = Give(s, u.Id, AbilityFixtures.Exposed);
        }

        return calm ? s : InFight(s, order ?? [.. s.Units.Select(u => u.Id)]);
    }

    private static StepResult Ok(RulesContext rules, GameState s, Command command)
    {
        var r = Engine.Apply(s, command, rules);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    private static GameState Moved(RulesContext rules, GameState s, params Direction[] steps)
    {
        foreach (var step in steps)
        {
            s = Ok(rules, s, new MoveCommand(H, step)).State;
        }

        return s;
    }

    // Two steps east: from (0,1) to (2,1), beside the foe at (3,1).
    private static GameState TwoEast(RulesContext rules, GameState s) => Moved(rules, s, Direction.E, Direction.E);

    private static AttackDeclared Declared(StepResult r) => Assert.Single(r.Events.OfType<AttackDeclared>());

    private static RollMode ModeOf(StepResult r) => Declared(r).RollMode;

    // Lunge's one VerbFired on `target`: Applied, from the hero.
    private static void AssertLunged(StepResult r, UnitId target)
    {
        var v = Assert.Single(r.Events.OfType<VerbFired>());
        Assert.Equal((VerbIds.Lunge, H, VerbResult.Applied), (v.Verb, v.Source, v.Result));
        Assert.Equal([target], v.Targets.ToArray());
    }

    private static void AssertNoLunge(StepResult r) => Assert.DoesNotContain(r.Events, e => e is VerbFired);

    private static AttackPlan PlanOf(RulesContext rules, GameState s, UnitId target) =>
        WeaponAttack.Plan(rules, s, H, rules.Ability(Attack), AttackMode.Melee, target);

    [Fact]
    public void Moving_two_squares_to_a_new_foe_lunges()
    {
        var s = TwoEast(R, Scene(R));
        Assert.Equal(2, s.FindUnit(H)!.Budget.SquaresMoved);
        var plan = PlanOf(R, s, F);
        Assert.True(plan.Lunge);
        Assert.Equal(RollMode.Advantage, plan.Setup.Mode);

        var attack = AbilityUse.Preview(R, s, H, Attack, new UnitsTarget([F])).Targets[0].Attack!;
        var line = attack.Verbs[0];
        Assert.Equal((VerbIds.Lunge, (UnitId?)null, Rational.Of(1, 1), Rational.Of(0, 1)), (line.Verb, line.Second, line.Chance, line.ExpectedDamage));
        Assert.Empty(line.Parts);

        var r = Ok(R, s, Command(H, F));
        Assert.Equal(RollMode.Advantage, ModeOf(r));
        Assert.False(Declared(r).Aim);
        AssertLunged(r, F);
        Assert.Equal([F], r.State.Combat!.LungeUsed.ToArray());
    }

    [Fact]
    public void Moving_one_square_does_not_lunge()
    {
        var s = Moved(R, Scene(R, foe: ToughFoe(2, 2, 1)), Direction.E);
        Assert.False(PlanOf(R, s, F).Lunge);
        var r = Ok(R, s, Command(H, F));
        Assert.Equal(RollMode.Normal, ModeOf(r));
        AssertNoLunge(r);
    }

    // M1-16e-1 Task 10 (lead's call 20; W 18.4 Quick Lunge): Courtier's Rapier lunges after 1 square. The rapier has
    // Strength class none, so the hero is not Strained.
    [Fact]
    public void Quick_Lunge_lunges_after_1_square()
    {
        var s = Moved(R, Scene(R, foe: ToughFoe(2, 2, 1), weapon: CourtiersRapier), Direction.E);
        Assert.Equal(1, s.FindUnit(H)!.Budget.SquaresMoved);
        var plan = PlanOf(R, s, F);
        Assert.False(plan.Strained);
        Assert.True(plan.Lunge);
        Assert.Equal(RollMode.Advantage, plan.Setup.Mode);
        Assert.Equal(VerbIds.Lunge, AbilityUse.Preview(R, s, H, Attack, new UnitsTarget([F])).Targets[0].Attack!.Verbs[0].Verb);

        var r = Ok(R, s, Command(H, F));
        Assert.Equal(RollMode.Advantage, ModeOf(r));
        AssertLunged(r, F);
        Assert.Equal([F], r.State.Combat!.LungeUsed.ToArray());
    }

    // Pin: passes at HEAD; its positive control is Quick_Lunge_lunges_after_1_square. The hero at (1,1) beside the foe
    // at (2,1) at its turn start steps 1 north, still beside it.
    [Fact]
    public void Quick_Lunge_still_needs_a_new_foe()
    {
        var s = Scene(R, hero: new GridPos(1, 1), foe: ToughFoe(2, 2, 1), order: [F, H], weapon: CourtiersRapier);
        s = Ok(R, s, new EndTurnCommand(F)).State;
        Assert.Equal([F], s.Combat!.TurnStartAdjacent.ToArray());

        s = Moved(R, s, Direction.N);
        Assert.Equal(1, s.FindUnit(H)!.Budget.SquaresMoved);
        var plan = PlanOf(R, s, F);
        Assert.False(plan.Strained);
        Assert.False(plan.Lunge);
        var r = Ok(R, s, Command(H, F));
        Assert.Equal(RollMode.Normal, ModeOf(r));
        AssertNoLunge(r);
    }

    // Lead's call 20 (W 18.4 :1872-1873): a signature is off when its verb is off. Untrained, Courtier's Rapier keeps
    // Lunge's 2 squares, so after 1 square nothing lunges and the target is not marked.
    [Fact]
    public void An_untrained_Courtiers_Rapier_does_not_lunge_after_1_square()
    {
        var rules = R.WithUntrainedUnits([H]);
        var s = Moved(rules, Scene(rules, foe: ToughFoe(2, 2, 1), weapon: CourtiersRapier), Direction.E);
        Assert.Equal(1, s.FindUnit(H)!.Budget.SquaresMoved);
        var plan = PlanOf(rules, s, F);
        Assert.Null(plan.Verb);
        Assert.False(plan.Lunge);
        var r = Ok(rules, s, Command(H, F));
        Assert.Equal(RollMode.Normal, ModeOf(r));
        AssertNoLunge(r);
        Assert.Empty(r.State.Combat!.LungeUsed);
    }

    [Fact]
    public void A_foe_adjacent_at_turn_start_is_not_lunged()
    {
        // The hero at (1,1) beside the foe at (2,1). The foe holds the turn first; ending it starts the hero's turn (a
        // real StartTurn). The hero steps west and back east: 2 squares moved, beside the foe again.
        var s = Scene(R, hero: new GridPos(1, 1), foe: ToughFoe(2, 2, 1), order: [F, H]);
        s = Ok(R, s, new EndTurnCommand(F)).State;
        Assert.True(s.Combat!.HoldsTurn(H));
        Assert.Equal([F], s.Combat.TurnStartAdjacent.ToArray());

        s = Moved(R, s, Direction.W, Direction.E);
        Assert.Equal(2, s.FindUnit(H)!.Budget.SquaresMoved);
        Assert.False(PlanOf(R, s, F).Lunge);
        var r = Ok(R, s, Command(H, F));
        Assert.Equal(RollMode.Normal, ModeOf(r));
        AssertNoLunge(r);
    }

    [Fact]
    public void A_second_attack_on_the_same_foe_does_not_lunge()
    {
        var rules = R.WithAttacksPerAction(2);
        var s = TwoEast(rules, Scene(rules));
        var first = Ok(rules, s, Command(H, F));
        Assert.Equal(RollMode.Advantage, ModeOf(first));

        var second = Ok(rules, first.State, Command(H, F));
        Assert.Equal(RollMode.Normal, ModeOf(second));
        AssertNoLunge(second);
    }

    [Fact]
    public void A_shove_does_not_use_up_the_lunge()
    {
        // Lead's call 8: a shove (an attack-cost skill contest) is no attack. The sturdy foe resists it.
        var rules = R.WithAttacksPerAction(2);
        var s = TwoEast(rules, Give(Scene(rules), F, SturdyId));
        var shoved = Ok(rules, s, new UseAbilityCommand(H, Shove, new UnitsTarget([F])));
        Assert.Equal(new GridPos(3, 1), shoved.State.FindUnit(F)!.Pos);
        Assert.Empty(shoved.State.Combat!.LungeUsed);

        var r = Ok(rules, shoved.State, Command(H, F));
        Assert.Equal(RollMode.Advantage, ModeOf(r));
        AssertLunged(r, F);
    }

    [Fact]
    public void A_different_new_foe_is_lunged()
    {
        // G at (2,2): 2 away at turn start, beside the hero after the two steps.
        var rules = R.WithAttacksPerAction(2);
        var s = TwoEast(rules, Scene(rules, others: [ToughFoe(3, 2, 2)]));
        var first = Ok(rules, s, Command(H, F));
        AssertLunged(first, F);

        var r = Ok(rules, first.State, Command(H, G));
        Assert.Equal(RollMode.Advantage, ModeOf(r));
        AssertLunged(r, G);
        Assert.Equal([F, G], r.State.Combat!.LungeUsed.ToArray());
    }

    [Fact]
    public void An_attack_before_moving_does_not_stop_a_later_lunge()
    {
        // G at (0,0), beside the hero at turn start: attacked before the hero moves. Then two steps east and F.
        var rules = R.WithAttacksPerAction(2);
        var s = Scene(rules, others: [ToughFoe(3, 0, 0)]);
        var before = Ok(rules, s, Command(H, G));
        Assert.Equal(RollMode.Normal, ModeOf(before));
        AssertNoLunge(before);

        var r = Ok(rules, TwoEast(rules, before.State), Command(H, F));
        Assert.Equal(RollMode.Advantage, ModeOf(r));
        AssertLunged(r, F);
    }

    [Fact]
    public void Being_pushed_two_squares_does_not_lunge()
    {
        // The hero at (1,1) holds the turn; P (3) at (0,1) pushes it 2 squares east, beside the foe at (4,1). No M1 command
        // moves the turn holder by force on its own turn before M1-16d's reactions, so the push is resolved directly.
        var s = Scene(R, hero: new GridPos(1, 1), foe: ToughFoe(2, 4, 1), others: [ToughFoe(3, 0, 1)]);
        var p = new UnitId(3);
        var plan = ForcedMovement.Plan(R, s, p, new GridPos(0, 1), H, [new ForcedPart(ForcedKind.Push, 2, VerbSourced: false)]);
        s = ForcedMovement.Resolve(R, s, plan).Next;
        Assert.Equal(new GridPos(3, 1), s.FindUnit(H)!.Pos);
        Assert.Equal(0, s.FindUnit(H)!.Budget.SquaresMoved);

        Assert.False(PlanOf(R, s, F).Lunge);
        var r = Ok(R, s, Command(H, F));
        Assert.Equal(RollMode.Normal, ModeOf(r));
        AssertNoLunge(r);
    }

    [Fact]
    public void An_opener_never_lunges()
    {
        // Owner answer 5: the opener counts as an own turn, but Lunge needs the turn held. Even a budget that says the
        // hero moved 2 squares does not lunge with no fight (the preview's opener state).
        var calm = Scene(R, foe: ToughFoe(2, 1, 1), calm: true);
        var moved = calm with
        {
            Units = [.. calm.Units.Select(u => u.Id == H ? u with { Budget = u.Budget with { SquaresMoved = 2 } } : u)],
        };
        Assert.Null(moved.Combat);
        Assert.False(PlanOf(R, moved, F).Lunge);

        var preview = AbilityUse.Preview(R, calm, H, Attack, new UnitsTarget([F])).Targets[0];
        Assert.Equal(RollMode.Normal, preview.Setup!.Value.Mode);
        Assert.Empty(preview.Attack!.Verbs);

        var r = Ok(R, calm, Command(H, F));
        Assert.Equal(RollMode.Normal, ModeOf(r));
        AssertNoLunge(r);
    }

    [Fact]
    public void Lunge_and_disadvantage_cancel()
    {
        var s = TwoEast(R, Give(Scene(R), H, ShakyId));
        Assert.True(PlanOf(R, s, F).Lunge);
        var r = Ok(R, s, Command(H, F));
        Assert.Equal(RollMode.Normal, ModeOf(r));
        AssertLunged(r, F);
    }
}
