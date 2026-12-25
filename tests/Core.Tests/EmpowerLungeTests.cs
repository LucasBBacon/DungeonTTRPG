using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// Empower's Lunge line (M1-20e Task 7; VG 6.6): "the target makes no opportunity attack against you this turn", a mark on the
/// wielder (<see cref="EmpowerMark"/>) that <see cref="Threat.Provokes"/> reads. The verb being on is enough: the hit need not
/// have lunged.
/// </summary>
public class EmpowerLungeTests
{
    private const string Rapier = "item.weapon.rapier";
    private const string Pike = "item.weapon.pike";

    private static Unit Watcher(int id, int x, int y) => Reacting(ToughFoe(id, x, y));

    // The hero at (1,1) with a rapier; the foe at (2,1), which makes opportunity attacks, unless `foe`.
    private static GameState Scene(ulong seed, Unit? hero = null, Unit? foe = null, Unit? third = null) =>
        TechniqueKit.Scene(seed, hero ?? Vanguard(Empower), Rapier, foe ?? Watcher(2, 2, 1), third);

    private static StepResult Taken(Unit? foe = null, Unit? third = null) =>
        Landed(R, Attack(Hitting(seed => Scene(seed, foe: foe, third: third))), Empower);

    [Fact]
    public void The_target_makes_no_opportunity_attack_this_turn()
    {
        var asked = Attack(Hitting(seed => Scene(seed)));
        Assert.Equal(Empower, Offered(asked));
        Assert.Equal([F], Queries.Provokers(R, Landed(R, asked).State, H, Direction.W, drag: false).ToArray());
        Assert.Single(Step(R, Landed(R, asked).State, H, Direction.W).Events.OfType<OpportunityAttacked>());

        var r = Landed(R, asked, Empower);

        Assert.Equal([new EmpowerMark(VerbIds.Lunge, F, r.State.TurnId)], r.State.FindUnit(H)!.EmpowerMarks.ToArray());
        Assert.Equal([new EmpowerApplied(H, F, VerbIds.Lunge)], r.Events.OfType<EmpowerApplied>());
        Assert.DoesNotContain(r.Events, e => e is VerbFired);
        Assert.Empty(Queries.Provokers(R, r.State, H, Direction.W, drag: false));

        // On every step of the turn, not the first alone.
        var gone = Step(R, r.State, H, Direction.W);
        Assert.Empty(gone.Events.OfType<OpportunityAttacked>());
        var back = Step(R, gone.State, H, Direction.E).State;
        Assert.Empty(Step(R, back, H, Direction.W).Events.OfType<OpportunityAttacked>());

        // And of no other: the mark is dead on the hero's next turn.
        var next = Engine.Apply(back, new EndTurnCommand(H), R).State;
        next = Engine.Apply(next, new EndTurnCommand(F), R).State;
        Assert.True(next.Combat!.HoldsTurn(H));
        Assert.Equal([F], Queries.Provokers(R, next, H, Direction.W, drag: false).ToArray());
    }

    /// <summary>The target alone, and the wielder alone: another foe beside the wielder still attacks it.</summary>
    [Fact]
    public void Another_hostile_still_attacks()
    {
        var s = Taken(third: Watcher(3, 2, 2)).State;
        Assert.Equal([X], Queries.Provokers(R, s, H, Direction.W, drag: false).ToArray());
    }

    /// <summary>A Receive is no opportunity attack: a marked target with a pike still takes the wielder that enters its zone.</summary>
    [Fact]
    public void The_target_still_Receives()
    {
        // The hero at (3,1) hits the pikeman at (2,1), walks out of its reach of 2 and comes back.
        var pikeman = Watcher(2, 2, 1);
        pikeman = pikeman with { Stats = pikeman.Stats with { Abilities = pikeman.Stats.Abilities.With(Ability.Strength, 3) } };
        GameState Make(ulong seed)
        {
            var s = Scene(seed, Vanguard(Empower) with { Pos = new GridPos(3, 1) }, pikeman);
            return InFight(Arm(R, s with { Combat = null }, F, Pike), H, F);
        }

        var away = Step(R, Step(R, Landed(R, Attack(Hitting(Make)), Empower).State, H, Direction.E).State, H, Direction.E);
        Assert.Empty(away.Events.OfType<OpportunityAttacked>());

        var back = Step(R, away.State, H, Direction.W);

        Assert.Contains(new ReactionTaken(F, VerbIds.Receive), back.Events);
    }

    /// <summary>
    /// Not offered where the target would make none anyway: it holds no such reaction, has spent its own, or the wielder has
    /// Disengaged; nor on a target the mark is on.
    /// </summary>
    [Fact]
    public void The_line_is_offered_where_the_target_could_attack()
    {
        Assert.Null(Offered(Attack(Hitting(seed => Scene(seed, foe: ToughFoe(2, 2, 1))))));

        string? With(UnitId unit, Func<TurnBudget, TurnBudget> edit) => Offered(Attack(Hitting(seed =>
        {
            var s = Scene(seed);
            var u = s.FindUnit(unit)!;
            return s with { Units = s.Units.Replace(u, u with { Budget = edit(u.Budget) }) };
        })));
        Assert.Equal(Empower, With(F, b => b));
        Assert.Null(With(F, b => b with { ReactionUsed = true }));
        Assert.Null(With(H, b => b with { Disengaged = true }));

        Assert.Null(Offered(Attack(Hitting(seed => GameState.MarkEmpower(Scene(seed), H, VerbIds.Lunge, F)))));
        Assert.Equal(Empower, Offered(Attack(Hitting(seed => GameState.MarkEmpower(Scene(seed, third: ToughFoe(3, 2, 2)), H, VerbIds.Lunge, X)))));
    }
}
