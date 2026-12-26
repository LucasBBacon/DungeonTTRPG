using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// M1-20f Task 2 (VG 6.7, "Expiry", "The target leaves", the last limit of the rule box): what ends a Momentum nobody cashed in,
/// each with its <see cref="MomentumEnded"/>. The Momentum is put on by hand; the shipped conditions are used.
/// </summary>
public class MomentumEndTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId P2 = new(2);
    private static readonly UnitId E3 = new(3);
    private static readonly UnitId E4 = new(4);
    private static readonly RulesContext R = ClassFixtures.Rules;

    // The Vanguards P1 (the hero) and P2 against E3 and E4, in that order, on P1's turn of round 2.
    private static GameState Fight()
    {
        var s = GameState.Create(
            ClassFixtures.Field, [ClassFixtures.Vanguard(1, 1, 1), ClassFixtures.Vanguard(2, 1, 2), ToughFoe(3, 2, 1), ToughFoe(4, 6, 0)],
            ClassFixtures.FieldSeed, hero: P1);
        s = InFight(s, P1, P2, E3, E4);
        return s with { Combat = s.Combat! with { Round = 2 } };
    }

    private static GameState With(GameState s, UnitId id, UnitId target, int left)
    {
        var u = s.FindUnit(id)!;
        return s with { Units = s.Units.Replace(u, u with { Momentum = new Momentum(target, left) }) };
    }

    private static StepResult EndTurn(GameState s)
    {
        Assert.Equal(StateDigest.Of(s), StateDigest.Of(Snapshot.Load(Snapshot.Save(s))));
        var r = Engine.Apply(s, new EndTurnCommand(s.Combat!.CurrentUnit), R);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    private static MomentumEnded[] Ends(IEnumerable<GameEvent> events) => [.. events.OfType<MomentumEnded>()];

    [Fact]
    public void It_expires_at_the_end_of_the_holders_next_turn()
    {
        var s = With(Fight(), P1, E3, Momentum.Fresh);
        for (int turn = 0; turn < 4; turn++)
        {
            var r = EndTurn(s);
            Assert.Empty(Ends(r.Events));
            s = r.State;
            Assert.Equal(new Momentum(E3, 1), s.FindUnit(P1)!.Momentum); // counted down once, by P1's own turn end
        }

        Assert.Equal((P1, 3L), (s.Combat!.CurrentUnit, s.Combat.Round));
        var last = EndTurn(s);
        Assert.Equal<GameEvent>(
            [new TurnEnded(P1), new MomentumEnded(P1, E3, MomentumEndReason.Expired), new TurnStarted(P2, 3)], last.Events.ToArray());
        Assert.Null(last.State.FindUnit(P1)!.Momentum);
    }

    /// <summary>It expires with the turn, before the turn-end step and what ends there: here a Frightened of one turn.</summary>
    [Fact]
    public void It_expires_before_the_turn_end_step()
    {
        var s = With(Fight(), P1, E3, 1);
        long seq = s.NextEffectSeq;
        (_, s) = Conditions.Insert(
            R, s, Catalogue.Frightened, P1, new EffectSource(E4), new ConditionInsert(Duration: [new DurationTerm.Turns(1)]));
        s = s with { Phase = s.Phase + 2 }; // it came on an earlier turn, so this turn end counts
        Assert.Equal<GameEvent>(
            [
                new TurnEnded(P1), new MomentumEnded(P1, E3, MomentumEndReason.Expired),
                new ConditionEnded(seq, Catalogue.Frightened, P1, ConditionEndReason.Expired), new TurnStarted(P2, 2),
            ],
            EndTurn(s).Events.ToArray());
    }

    [Fact]
    public void A_turn_end_counts_down_only_the_Momentum_of_the_unit_whose_turn_it_was()
    {
        var s = EndTurn(With(With(Fight(), P1, E3, 1), P2, E4, 1)).State;
        Assert.Null(s.FindUnit(P1)!.Momentum);
        Assert.Equal(new Momentum(E4, 1), s.FindUnit(P2)!.Momentum);
        Assert.Equal([new MomentumEnded(P2, E4, MomentumEndReason.Expired)], Ends(EndTurn(s).Events));
    }

    /// <summary>The target dies: every Momentum against it ends, after its <see cref="UnitDied"/>, and one on another unit stays.</summary>
    [Fact]
    public void It_ends_when_its_target_dies()
    {
        var blow = new DamageRoll([new PartRoll(new DamagePart(DamageType.Slashing, 0, 0, 99), [], 99)], false);
        var s = With(With(Fight(), P1, E3, 2), P2, E3, 1);
        var (dead, next) = Harm.Deal(R, s, E3, blow);
        var died = dead.Events.Single(e => e is UnitDied);
        Assert.Equal(
            [new MomentumEnded(P1, E3, MomentumEndReason.TargetGone), new MomentumEnded(P2, E3, MomentumEndReason.TargetGone)],
            dead.Events.Skip(dead.Events.IndexOf(died) + 1).ToArray());
        Assert.All(next.Units, u => Assert.Null(u.Momentum));
        Assert.Equal(StateDigest.Of(next), StateDigest.Of(Snapshot.Load(Snapshot.Save(next))));

        var (other, kept) = Harm.Deal(R, s, E4, blow);
        Assert.Contains(other.Events, e => e is UnitDied);
        Assert.Empty(Ends(other.Events));
        Assert.Equal((new Momentum(E3, 2), new Momentum(E3, 1)), (kept.FindUnit(P1)!.Momentum, kept.FindUnit(P2)!.Momentum));
    }

    /// <summary>The holder is Stunned, which implies Incapacitated. A lesser condition, and a Stun on anyone else, end nothing. Floor 3,
    /// since the depth gate keeps a foe's hard condition off the party above it (CO 7.2).</summary>
    [Fact]
    public void It_ends_when_its_holder_is_incapacitated()
    {
        (MomentumEnded[] Ends, GameState Next) Struck(string condition, UnitId unit)
        {
            var (events, next) = Conditions.Apply(
                R, With(Fight(), P1, E3, 2) with { Floor = 3 }, new ConditionApplication(condition, unit, new EffectSource(E4), ConditionEntry.TriggerAction));
            Assert.Contains(events, e => e is ConditionApplied a && a.Holder == unit && a.ConditionId == condition);
            return (Ends(events), next);
        }

        var (ends, stunned) = Struck(Catalogue.Stunned, P1);
        Assert.Equal([new MomentumEnded(P1, E3, MomentumEndReason.OwnerIncapacitated)], ends);
        Assert.Null(stunned.FindUnit(P1)!.Momentum);

        foreach (var (condition, unit) in new[] { (Catalogue.Prone, P1), (Catalogue.Stunned, P2), (Catalogue.Stunned, E3) })
        {
            var (none, next) = Struck(condition, unit);
            Assert.Empty(none);
            Assert.Equal(new Momentum(E3, 2), next.FindUnit(P1)!.Momentum);
        }
    }

    /// <summary>
    /// The Stun first ends what an incapacitated unit sheds, here its Dodging, and then the Momentum. The reason is the Stun's,
    /// with one turn end left as with two.
    /// </summary>
    [Theory]
    [InlineData(2)]
    [InlineData(1)]
    public void A_stunned_holder_loses_it_after_the_conditions_it_sheds(int left)
    {
        var s = With(Fight(), P1, E3, left) with { Floor = 3 };
        long dodging = s.NextEffectSeq;
        (_, s) = Conditions.Insert(R, s, Catalogue.Dodging, P1, new EffectSource(P1), new ConditionInsert());
        var (events, next) = Conditions.Apply(
            R, s, new ConditionApplication(Catalogue.Stunned, P1, new EffectSource(E4), ConditionEntry.TriggerAction));
        Assert.Equal<GameEvent>(
            [
                new ConditionEnded(dodging, Catalogue.Dodging, P1, ConditionEndReason.Ended),
                new MomentumEnded(P1, E3, MomentumEndReason.OwnerIncapacitated),
            ],
            events.Where(e => e is ConditionEnded or MomentumEnded).ToArray());
        Assert.Null(next.FindUnit(P1)!.Momentum);
    }

    /// <summary>
    /// A won fight has no enemy left, so only a Momentum on an ally is there to end: a weapon attack may name one. It ends before
    /// <see cref="CombatEnded"/>, whoever's turn it was. The turn ends first, so on the holder's own turn one with a single turn end
    /// left has expired by then.
    /// </summary>
    [Fact]
    public void It_ends_with_the_fight()
    {
        foreach (var (current, left, reason) in new[]
        {
            (0, 2, MomentumEndReason.CombatEnded), (1, 1, MomentumEndReason.CombatEnded), (0, 1, MomentumEndReason.Expired),
        })
        {
            var s = With(Fight(), P1, P2, left);
            s = s with
            {
                Units = [.. s.Units.Where(u => u.Faction == Faction.Party)],
                Combat = s.Combat! with { Order = [P1, P2], Current = current },
            };
            var (events, won) = CombatEnd.EndIfWon(R, s);
            Assert.Equal<GameEvent>(
                [new TurnEnded(s.Combat!.CurrentUnit), new MomentumEnded(P1, P2, reason), new CombatEnded(CombatEndReason.Win)],
                events.ToArray());
            Assert.All(won.Units, u => Assert.Null(u.Momentum));
        }
    }

    /// <summary>The fight's end ends every Momentum that is left, not the hero's alone, each with its event, in unit order.</summary>
    [Fact]
    public void The_fights_end_ends_every_holders()
    {
        var s = With(With(Fight(), P1, P2, 2), P2, P1, 1);
        s = s with
        {
            Units = [.. s.Units.Where(u => u.Faction == Faction.Party)],
            Combat = s.Combat! with { Order = [P1, P2], Current = 0 },
        };
        var (events, won) = CombatEnd.EndIfWon(R, s);
        Assert.Equal<GameEvent>(
            [
                new TurnEnded(P1), new MomentumEnded(P1, P2, MomentumEndReason.CombatEnded),
                new MomentumEnded(P2, P1, MomentumEndReason.CombatEnded), new CombatEnded(CombatEndReason.Win),
            ],
            events.ToArray());
        Assert.All(won.Units, u => Assert.Null(u.Momentum));
    }
}
