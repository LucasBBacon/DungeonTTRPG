using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.MomentumKit;
using static Dungeon.Core.Tests.PivotKit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// Pivot on both hits of a Cleave (M1-21c Task 3; VG 7.6, W 7.5 step 12). The hero at (1,1) hits the foe (unit 2) with a greataxe and
/// cleaves unit 3.
/// </summary>
public class PivotCleaveTests
{
    private static GameState Two(ulong seed, GridPos first, GridPos second, int hp = 60) =>
        Scene(seed, Hero(Pivot, Press), Greataxe, ToughFoe(2, first.X, first.Y) with { Hp = hp }, ToughFoe(3, second.X, second.Y));

    // The attack with its questions answered in turn, up to `answers`' end: the state after the last one, with all events.
    private static StepResult Play(GameState s, params int[] answers)
    {
        var r = Attack(s);
        foreach (int option in answers)
        {
            if (r.State.Pending is null || !r.State.Pending.Options.Contains(option))
            {
                break;
            }

            var next = Answer(R, r.State, option);
            r = new StepResult(next.State, [.. r.Events, .. next.Events], next.Error);
        }

        return r;
    }

    private static bool Hit(StepResult r, UnitId target) => r.Events.OfType<AttackRolled>().Any(a => a.Target == target && a.Result is { Hit: true, Crit: false });

    // The first scene on which `answers` lead to two hits, and its play.
    private static StepResult Played(Func<ulong, GameState> make, params int[] answers) =>
        Play(make(SeedWhere(make, s => Play(s, answers), r => r.Ok && Hit(r, F) && Hit(r, X))), answers);

    // The Cleave's hit on unit 3, at (2,1), asked about Pivot, the first hit's Press declined. The foe is at (2,0).
    private static StepResult AtTheCleave() => Played(seed => Two(seed, new GridPos(2, 0), new GridPos(2, 1)), Resolution.Decline, Resolution.Take);

    /// <summary>
    /// The question is about the unit the Cleave hit: its squares, the first target standing on one of them. Every answer lands the
    /// Cleave's hit and closes the attack as the Cleave.
    /// </summary>
    [Theory]
    [InlineData(0, 3, 1)]
    [InlineData(3, 1, 0)]
    [InlineData(8, 1, 2)]
    [InlineData(9, 2, 2)]
    public void The_Cleaves_hit_asks_and_moves_the_second_target(int option, int x, int y)
    {
        var asked = AtTheCleave();
        var frame = asked.State.Resolution!;
        Assert.Equal((X, F, ChargePayer.Paid), (frame.Secondary, frame.Locked[frame.Index], frame.Payer!.Value));
        Assert.Equal([0, To(1, 0), To(1, 2), To(2, 2)], Options(asked));
        Assert.DoesNotContain(asked.Events, e => e is VerbFired or AbilityResolved);

        var r = Answer(R, asked.State, option);

        Assert.Equal(
            [typeof(DecisionResolved), typeof(DamageRolled), typeof(DamageDealt), typeof(UnitMoved), typeof(ForcedMoved), typeof(MomentumGained), typeof(VerbFired), typeof(AbilityResolved)],
            Types(r));
        Assert.Equal((X, new GridPos(x, y)), (Assert.Single(r.Events.OfType<ForcedMoved>()).Moved, r.State.FindUnit(X)!.Pos));
        Assert.Equal(new GridPos(2, 0), r.State.FindUnit(F)!.Pos);
        var fired = Assert.Single(r.Events.OfType<VerbFired>());
        Assert.Equal((TurnKeys.Cleave, VerbResult.Applied, X), (fired.Verb, fired.Result, fired.Targets.Single()));
        Assert.Equal((new Momentum(X, Momentum.Fresh), 1), (Held(r.State), Left(r.State)));
    }

    /// <summary>The primary's Exploit, carried by the frame, is told after the Cleave's verb, as when the first question is the last.</summary>
    [Fact]
    public void The_primarys_Exploit_is_told_at_the_close()
    {
        var s = AtTheCleave().State;
        var r = Answer(R, s with { Resolution = s.Resolution! with { PrimaryExploit = 1 } }, To(1, 2));
        Assert.Equal([typeof(VerbFired), typeof(ExploitApplied), typeof(AbilityResolved)], Types(r).TakeLast(3));
        Assert.Equal(1, Assert.Single(r.Events.OfType<ExploitApplied>()).Dice);
    }

    /// <summary>The first question hands the primary's Exploit on to the second, whose answer tells it.</summary>
    [Fact]
    public void The_primarys_Exploit_goes_from_the_first_question_to_the_second()
    {
        var first = Played(seed => Two(seed, new GridPos(2, 0), new GridPos(2, 1)), Resolution.Decline).State;
        Assert.Equal((Press, X), (first.Resolution!.Candidate, first.Resolution.Secondary));
        var asked = Answer(R, first with { Resolution = first.Resolution with { PrimaryExploit = 1 } }, Resolution.Take).State;
        Assert.Equal((Pivot, X, 1), (asked.Resolution!.Candidate, asked.Resolution.Secondary, asked.Resolution.PrimaryExploit));
        Assert.Equal(1, Assert.Single(Answer(R, asked, To(1, 2)).Events.OfType<ExploitApplied>()).Dice);
    }

    /// <summary>Both hits take Press and both ask: four questions, two Techniques, and each target goes where it was sent.</summary>
    [Fact]
    public void Each_hit_has_its_own_choice()
    {
        var r = Played(
            seed => Two(seed, new GridPos(2, 0), new GridPos(2, 1)), Resolution.Take, To(1, 0), Resolution.Take, To(2, 2));
        Assert.Null(r.State.Pending);
        Assert.Equal(["act.attack", Press, Press], Paid(r));
        Assert.Equal(
            [(F, Press), (F, Pivot), (X, Press), (X, Pivot)],
            Questions(seed => Two(seed, new GridPos(2, 0), new GridPos(2, 1)), Resolution.Take, To(1, 0), Resolution.Take, To(2, 2)));
        Assert.Equal((new GridPos(1, 0), new GridPos(2, 2)), (r.State.FindUnit(F)!.Pos, r.State.FindUnit(X)!.Pos));
        Assert.Equal(new Momentum(X, Momentum.Fresh), Held(r.State));
    }

    // The unit and the candidate of each question of the play that `Played` finds.
    private static List<(UnitId, string)> Questions(Func<ulong, GameState> make, params int[] answers)
    {
        var s = make(SeedWhere(make, x => Play(x, answers), r => r.Ok && Hit(r, F) && Hit(r, X)));
        return [.. Enumerable.Range(0, answers.Length).Select(n => Play(s, answers[..n]).State.Resolution!)
            .Select(f => (f.Secondary ?? f.Locked[f.Index], f.Candidate))];
    }

    /// <summary>
    /// The Cleave goes from where the first target stands after its move (W 7.5 step 12): shifted next to unit 3, at (2,2), it is
    /// cleaved from there; shifted to the hero's far side it leads to nobody.
    /// </summary>
    [Fact]
    public void The_Cleave_goes_from_where_the_shift_left_the_target()
    {
        GameState Make(ulong seed) => Two(seed, new GridPos(2, 1), new GridPos(2, 2));
        var near = Played(Make, Resolution.Take, To(1, 2), Resolution.Decline);
        Assert.Equal(new GridPos(1, 2), near.State.FindUnit(F)!.Pos);

        var s = Make(SeedWhere(Make, Attack, PlainHit));
        var far = Play(s, Resolution.Take, To(1, 0));
        Assert.Null(far.State.Pending);
        Assert.Equal(new GridPos(1, 0), far.State.FindUnit(F)!.Pos);
        Assert.Single(far.Events.OfType<AttackRolled>());
    }

    /// <summary>
    /// The record's own push of 3 is the primary's: it hides no move of the Cleave's hit, from the question or from its answer. The
    /// foe falls to the first hit, so the push does not carry the Cleave away.
    /// </summary>
    [Fact]
    public void The_records_own_push_is_not_the_Cleaves()
    {
        GameState Sweeping(ulong seed)
        {
            var s = Two(seed, new GridPos(2, 0), new GridPos(2, 1), hp: 1);
            var hero = s.FindUnit(H)!;
            return s with { Units = s.Units.Replace(hero, hero with { Abilities = [.. hero.Abilities.Append(Sweep.Id).Order(StringComparer.Ordinal)] }) };
        }

        static StepResult Act(GameState s) => Engine.Apply(s, new UseAbilityCommand(H, Sweep.Id, new UnitsTarget([F]), null), R);
        var asked = Taken(R, Act(Sweeping(SeedWhere(Sweeping, Act, r => r.Ok && Hit(r, X)))));
        Assert.Equal([0, To(1, 0), To(2, 0), To(1, 2), To(2, 2)], Options(asked));
        Assert.Equal(new GridPos(1, 2), Answer(R, asked.State, To(1, 2)).State.FindUnit(X)!.Pos);
    }

    /// <summary>Momentum against the second target pays for the Cleave's Press; the hit gives none.</summary>
    [Fact]
    public void Press_taken_free_on_the_Cleave_gives_no_Momentum()
    {
        var asked = Played(
            seed => Holding(Two(seed, new GridPos(2, 0), new GridPos(2, 1)), new Momentum(X, 2)), Resolution.Decline, Resolution.TakeFree);
        Assert.Equal((ChargePayer.Momentum, X), (asked.State.Resolution!.Payer!.Value, asked.State.Resolution.Secondary));
        var r = Answer(R, asked.State, To(1, 2));
        Assert.Equal((null, 2, new GridPos(1, 2)), (Held(r.State), Left(r.State), r.State.FindUnit(X)!.Pos));
    }

    /// <summary>A save at the Cleave's question goes on the same, with the first target standing or fallen.</summary>
    [Theory]
    [InlineData(60)]
    [InlineData(1)]
    public void A_save_at_the_Cleaves_question_goes_on_the_same(int hp)
    {
        var s = Played(seed => Two(seed, new GridPos(2, 0), new GridPos(2, 1), hp), Resolution.Decline, Resolution.Take).State;
        Assert.Equal(hp == 1, s.FindUnit(F) is null);
        var loaded = Snapshot.Load(Snapshot.Save(s));
        var frame = loaded.Resolution!;
        Assert.Equal(
            (DecisionKind.OnHitTalent, Pivot, Press, X, ChargePayer.Paid),
            (loaded.Pending!.Kind, frame.Candidate, frame.Taken, frame.Secondary, frame.Payer!.Value));
        foreach (int option in s.Pending!.Options)
        {
            var (kept, again) = (Answer(R, s, option), Answer(R, loaded, option));
            Assert.Equal(HeroReplayTests.Canon([.. kept.Events]), HeroReplayTests.Canon([.. again.Events]));
            Assert.Equal(Snapshot.Save(kept.State), Snapshot.Save(again.State));
        }
    }
}
