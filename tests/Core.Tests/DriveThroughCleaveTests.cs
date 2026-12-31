using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.DriveKit;
using static Dungeon.Core.Tests.MomentumKit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// Drive Through on both hits of a Cleave (M1-21d Task 4; VG 7.6, W 7.5 step 12): one Shove for the two. The hero at (1,1) hits the foe
/// (unit 2, at (2,0)) with a greataxe and cleaves unit 3, at (2,1).
/// </summary>
public class DriveThroughCleaveTests
{
    private static GameState Two(ulong seed) => Make(seed, Greataxe, ToughFoe(2, 2, 0), ToughFoe(3, 2, 1));

    // The attack with its questions answered in turn, as far as `answers` go: the state after the last one, with all events.
    private static StepResult Play(GameState s, params int[] answers)
    {
        var r = Strike(s);
        foreach (int option in answers)
        {
            if (r.State.Pending is null || !r.State.Pending.Options.Contains(option))
            {
                break;
            }

            var next = Answer(D, r.State, option);
            r = new StepResult(next.State, [.. r.Events, .. next.Events], next.Error);
        }

        return r;
    }

    private static bool Hit(StepResult r, UnitId target) => r.Events.OfType<AttackRolled>().Any(a => a.Target == target && a.Result is { Hit: true, Crit: false });

    // The first scene on which `answers` lead to two hits that `wanted` holds of, and its play.
    private static StepResult Played(Func<StepResult, bool> wanted, params int[] answers) =>
        Play(Two(SeedWhere(Two, s => Play(s, answers), r => r.Ok && Hit(r, F) && Hit(r, X) && wanted(r))), answers);

    private static bool Won(StepResult r) => r.Events.OfType<SkillContested>().All(c => c.Success);

    /// <summary>The Cleave's Press asks about the unit the Cleave hit, and its Shove is against that unit alone.</summary>
    [Theory]
    [InlineData(FreeShove.Prone, 3)]
    [InlineData(FreeShove.Farther, 4)]
    public void The_Cleaves_hit_asks_and_Shoves_the_second_target(int option, int x)
    {
        var r = Played(r => Won(r) && r.State.Pending is null, Resolution.Decline, Resolution.Take, option);
        var asked = Play(Two(SeedWhere(Two, s => Play(s, Resolution.Decline, Resolution.Take, option), r => r.Ok && Hit(r, F) && Hit(r, X) && Won(r))), Resolution.Decline, Resolution.Take);
        var frame = asked.State.Resolution!;
        Assert.Equal((Drive, Press, X, F), (frame.Candidate, frame.Taken, frame.Secondary, frame.Locked[frame.Index]));
        Assert.Equal([0, 1, 2], Options(asked));

        Assert.Equal((H, X), (Contest(r).User, Contest(r).Against!.Value));
        Assert.Equal((new GridPos(x, 1), new GridPos(2, 0)), (r.State.FindUnit(X)!.Pos, r.State.FindUnit(F)!.Pos));
        Assert.Equal((option == FreeShove.Prone, false), (Prone(r.State, X), Prone(r.State, F)));
        Assert.Equal((0, new Momentum(X, Momentum.Fresh)), (Allowance(r.State), Held(r.State)));

        // The damage, the Shove, the push, and the attack closed as the Cleave.
        Type[] end = option == FreeShove.Prone
            ? [typeof(DamageDealt), typeof(TurnAllowanceSpent), typeof(SkillContested), typeof(ConditionApplied), typeof(UnitMoved), typeof(ForcedMoved), typeof(MomentumGained), typeof(VerbFired), typeof(AbilityResolved)]
            : [typeof(DamageDealt), typeof(TurnAllowanceSpent), typeof(SkillContested), typeof(UnitMoved), typeof(UnitMoved), typeof(ForcedMoved), typeof(MomentumGained), typeof(VerbFired), typeof(AbilityResolved)];
        Assert.Equal(end, Types(r).TakeLast(end.Length));
    }

    /// <summary>One allowance for the two hits: Shoved on the first, the second takes Press and asks nothing; declined there, it asks.</summary>
    [Fact]
    public void The_two_hits_share_the_allowance()
    {
        var used = Played(_ => true, Resolution.Take, FreeShove.Prone, Resolution.Take);
        Assert.Null(used.State.Pending);
        Assert.Equal(["act.attack", Press, Press], Paid(used));
        Assert.Equal(F, Contest(used).Against);

        var kept = Played(_ => true, Resolution.Take, FreeShove.None, Resolution.Take);
        Assert.Equal([0, 1, 2], Options(kept));
        Assert.Equal((X, 1), (kept.State.Resolution!.Secondary, Allowance(kept.State)));
    }

    /// <summary>Topple's count is each target's own: the first target's is no bar to felling the second, whose own is.</summary>
    [Theory]
    [InlineData(2, new[] { 0, 1, 2 })]
    [InlineData(3, new[] { 0, 2 })]
    public void The_count_is_the_second_targets(int marked, int[] options)
    {
        GameState Marked(ulong seed) => GameState.MarkRound(Two(seed), new UnitId(marked), RoundKeys.Topple);
        StepResult Asks(GameState s) => Play(s, Resolution.Decline, Resolution.Take);
        var r = Asks(Marked(SeedWhere(Marked, Asks, r => r.Ok && Hit(r, F) && Hit(r, X))));
        Assert.Equal(X, r.State.Resolution!.Secondary);
        Assert.Equal(options, Options(r));
    }

    /// <summary>A second target that falls to the Cleave's damage is not Shoved: nothing is rolled and the allowance stays.</summary>
    [Fact]
    public void A_Cleave_that_kills_makes_no_Shove()
    {
        static GameState Frail(ulong seed) => Make(seed, Greataxe, ToughFoe(2, 2, 0), ToughFoe(3, 2, 1) with { Hp = 1 });
        static StepResult Asks(GameState s) => Play(s, Resolution.Decline, Resolution.Take);
        var asked = Asks(Frail(SeedWhere(Frail, Asks, r => r.Ok && Hit(r, F) && Hit(r, X))));
        Assert.Equal([0, 1, 2], Options(asked));

        var r = Answer(D, asked.State, FreeShove.Prone);
        Assert.Null(r.State.FindUnit(X));
        Assert.DoesNotContain(r.Events, e => e is SkillContested or TurnAllowanceSpent);
        Assert.Equal(1, Allowance(r.State));
    }

    /// <summary>
    /// The record's own push of 3 is the primary's: it takes no square of the Cleave's Press, so the Cleave's hit asks. The foe falls
    /// to the first hit, so that the push does not carry the Cleave away.
    /// </summary>
    [Fact]
    public void The_records_own_push_is_not_the_Cleaves()
    {
        static GameState Sweeping(ulong seed) =>
            Scene(seed, Driver(Press, Sweep.Id), Greataxe, ToughFoe(2, 2, 0) with { Hp = 1 }, ToughFoe(3, 2, 1));
        static StepResult Act(GameState s) => Engine.Apply(s, new UseAbilityCommand(H, Sweep.Id, new UnitsTarget([F]), null), D);
        var asked = Taken(D, Act(Sweeping(SeedWhere(Sweeping, Act, r => r.Ok && Hit(r, X)))));
        Assert.Equal([0, 1, 2], Options(asked));
        Assert.Equal(new GridPos(3, 1), Answer(D, asked.State, FreeShove.None).State.FindUnit(X)!.Pos);
    }

    /// <summary>
    /// The Cleave goes from where the first target stands (W 7.5 step 12). Pushed 1 square, from (2,1) to (3,1), it is still beside
    /// unit 3 at (2,2); pushed 2 it is not, and nobody is cleaved.
    /// </summary>
    [Fact]
    public void The_Cleave_goes_from_where_the_longer_push_left_the_target()
    {
        static int Rolls(StepResult r) => r.Events.OfType<AttackRolled>().Count();
        static bool Shoves(StepResult r) => r.Ok && r.Events.OfType<SkillContested>().Any(c => c.Success);
        static GameState Row(ulong seed) => Make(seed, Greataxe, ToughFoe(2, 2, 1), ToughFoe(3, 2, 2));
        var s = Row(SeedWhere(Row, s => Play(s, Resolution.Take, FreeShove.Farther), Shoves));
        Assert.Equal((1, new GridPos(4, 1)), (Rolls(Play(s, Resolution.Take, FreeShove.Farther)), Play(s, Resolution.Take, FreeShove.Farther).State.FindUnit(F)!.Pos));
        Assert.Equal(2, Rolls(Play(s, Resolution.Take, FreeShove.None)));
    }

    /// <summary>The primary's Exploit, carried by the frame, is told at the close, and a save at the Cleave's question changes nothing.</summary>
    [Fact]
    public void The_question_keeps_the_attack_through_a_save()
    {
        var s = Played(_ => true, Resolution.Decline, Resolution.Take).State;
        s = s with { Resolution = s.Resolution! with { PrimaryExploit = 1 } };
        var loaded = Snapshot.Load(Snapshot.Save(s));
        foreach (int option in new[] { 0, 1, 2 })
        {
            var (kept, again) = (Answer(D, s, option), Answer(D, loaded, option));
            Assert.Equal(1, Assert.Single(kept.Events.OfType<ExploitApplied>()).Dice);
            Assert.Equal(HeroReplayTests.Canon([.. kept.Events]), HeroReplayTests.Canon([.. again.Events]));
            Assert.Equal(Snapshot.Save(kept.State), Snapshot.Save(again.State));
        }
    }
}
