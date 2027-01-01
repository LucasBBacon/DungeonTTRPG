using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Xunit;
using static Dungeon.Core.Tests.ExperienceKit;
using static Dungeon.Core.Tests.TechniqueKit;

namespace Dungeon.Core.Tests;

/// <summary>
/// The Forecourt Top-up (M1-21f Task 4; RS 9.4; D-03 items 1 and 3): the experience it gives, that it acts once, and its place at a
/// fight's end. No map has a Forecourt before M1-28, so the tests say that the hero stands there.
/// </summary>
public class ForecourtTopUpTests
{
    /// <summary>Box 2 of M1-21, the experience: max(xp, 540), one event, and the flag, also for a hero that had enough.</summary>
    [Theory]
    [InlineData(0, 540, 0)]
    [InlineData(200, 540, 0)]
    [InlineData(455, 540, 0)]
    [InlineData(539, 540, 0)]
    [InlineData(540, 540, 0)]
    [InlineData(560, 560, 20)]
    public void It_brings_the_hero_to_540_once(int from, int to, int overflow)
    {
        var s = Calm(7, from);
        var (events, next) = ForecourtTopUp.Apply(s);
        Assert.Equal<GameEvent>([new AntechamberCatchUp(from, to, overflow)], events);
        Assert.Equal((to, true), (next.Experience, next.AntechamberCatchUpApplied));

        // Nothing else of the state changes: no draw, no level.
        Assert.Equal(StateDigest.Of(s), StateDigest.Of(next with { Experience = from, AntechamberCatchUpApplied = false }));

        var again = ForecourtTopUp.Apply(next);
        Assert.Empty(again.Events);
        Assert.Same(next, again.Next);
    }

    [Fact]
    public void Without_a_hero_nothing_happens()
    {
        var s = Calm(7) with { Hero = null };
        var (events, next) = ForecourtTopUp.Apply(s);
        Assert.Empty(events);
        Assert.Same(s, next);
    }

    /// <summary>
    /// Box 3 of M1-21: a hero at 500, level 2, kills a patrol of 70 in a room that expects level 1.7. It is paid at level 2, 65, and
    /// then the Top-up finds 565. Off the Forecourt the flag stays as it is.
    /// </summary>
    [Theory]
    [InlineData(500, 2, 70, 17, 65, 25)]
    [InlineData(500, 2, 16, 22, 16, 0)]
    [InlineData(200, 1, 84, 12, 88, 0)]
    public void At_a_fights_end_it_comes_after_the_shares(int experience, int level, int nominal, int tenths, int paid, int overflow)
    {
        var s = Slain(Fight(7, experience, ClassFixtures.Levelled(1, 1, 1, level), Worth(2, 2, 1, nominal, tenths)), F);
        int sum = experience + paid;

        var (events, next) = CombatEnd.EndIfWon(K, s, onForecourt: true);
        Assert.Collection(
            events,
            e => Assert.Equal(new TurnEnded(H), e),
            e => Assert.Equal(paid, Assert.IsType<ExperienceGained>(e).Total),
            e => Assert.Equal(new AntechamberCatchUp(sum, Math.Max(sum, 540), overflow), e),
            e => Assert.Equal(new CombatEnded(CombatEndReason.Win), e));
        Assert.Equal((Math.Max(sum, 540), true), (next.Experience, next.AntechamberCatchUpApplied));
        Assert.Equal(s.Rng, next.Rng);

        // A second fight won there: paid as ever, and no second Top-up.
        var later = Slain(Fight(7, next.Experience, ClassFixtures.Levelled(1, 1, 1, 3), Worth(2, 2, 1, 84, 22)) with { AntechamberCatchUpApplied = true }, F);
        var second = CombatEnd.EndIfWon(K, later, onForecourt: true);
        Assert.Equal(67, Assert.Single(second.Events.OfType<ExperienceGained>()).Total);
        Assert.DoesNotContain(second.Events, e => e is AntechamberCatchUp);

        var elsewhere = CombatEnd.EndIfWon(K, s);
        Assert.DoesNotContain(elsewhere.Events, e => e is AntechamberCatchUp);
        Assert.Equal((sum, false), (elsewhere.Next.Experience, elsewhere.Next.AntechamberCatchUpApplied));
    }

    /// <summary>A fight won there whose foes have no share tops up too.</summary>
    [Fact]
    public void It_needs_no_payment()
    {
        var (events, next) = CombatEnd.EndIfWon(K, Slain(Fight(7, 200, foes: WeaponFixtures.ToughFoe(2, 2, 1)), F), onForecourt: true);
        Assert.Equal<GameEvent>([new TurnEnded(H), new AntechamberCatchUp(200, 540, 0), new CombatEnded(CombatEndReason.Win)], events);
        Assert.Equal((540, true), (next.Experience, next.AntechamberCatchUpApplied));
    }

    /// <summary>
    /// The place of step 4 (DH 20.5): after the ends of the <c>combatOnly</c> conditions, and with the Top-up before the Momentum
    /// that the fight's end ends.
    /// </summary>
    [Fact]
    public void The_payment_stands_between_the_conditions_and_the_momentum()
    {
        var ally = Fixtures.U(4, 6, 2);
        var s = Slain(Fight(7, foes: [Worth(2, 2, 1, 84, 12)]), F);
        s = s with { Units = [MomentumKit.Holding(s, new Momentum(ally.Id, 2)).FindUnit(H)!, ally] };
        s = Conditions.Conditions.Insert(K, s, "cond.grappling", H, new EffectSource(H), new ConditionInsert()).Next;
        var (events, _) = CombatEnd.EndIfWon(K, s, onForecourt: true);
        Assert.Equal(
            [typeof(TurnEnded), typeof(ConditionEnded), typeof(ExperienceGained), typeof(AntechamberCatchUp), typeof(MomentumEnded), typeof(CombatEnded)],
            events.Select(e => e.GetType()));
    }

    /// <summary>A fight that is not won does nothing on the Forecourt either.</summary>
    [Fact]
    public void A_fight_that_goes_on_does_not_call_it()
    {
        var s = Fight(7, 200, null, Worth(2, 2, 1, 84, 12));
        var (events, next) = CombatEnd.EndIfWon(K, s, onForecourt: true);
        Assert.Empty(events);
        Assert.Same(s, next);
    }

    /// <summary>No square is the Forecourt's before M1-35, which replaces this test with one on a map that has rooms.</summary>
    [Fact]
    public void No_play_reaches_it_yet() => Assert.False(ForecourtTopUp.HeroIsThere(Calm(7)));
}
