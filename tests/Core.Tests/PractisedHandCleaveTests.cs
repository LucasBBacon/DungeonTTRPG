using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Xunit;
using static Dungeon.Core.Tests.DriveKit;
using static Dungeon.Core.Tests.HandKit;
using static Dungeon.Core.Tests.MomentumKit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// Practised Hand and a Cleave (M1-21e Task 3; VG 6.4 rule 3, W 7.5 step 12; Done-when box 9). The hero at (1,1) hits the foe (unit 2, at
/// (2,1)) with a greataxe and cleaves unit 3, at (0,1), which a Cleave reaches only with its Empower line. A Cleave's
/// hit has no verb, so no Empower line: it never takes Practised Hand.
/// </summary>
public class PractisedHandCleaveTests
{
    private static GameState Two(ulong seed) => Ready(seed, Greataxe, [Empower, Press], third: ToughFoe(3, 0, 1));

    private static StepResult Play(GameState s, int[] answers)
    {
        var r = Strike(s);
        foreach (int option in answers)
        {
            if (r.State.Pending?.Options.Contains(option) != true)
            {
                break;
            }

            r = Then(r, option);
        }

        return r;
    }

    // The first scene in which the answers lead to a hit on both, and its play.
    private static StepResult Both(params int[] answers)
    {
        static bool Hit(StepResult r, UnitId target) => r.Events.OfType<AttackRolled>().Any(a => a.Target == target && a.Result is { Hit: true, Crit: false });
        return Play(Two(SeedWhere(Two, s => Play(s, answers), r => r.Ok && Hit(r, F) && Hit(r, X))), answers);
    }

    /// <summary>
    /// Taken on the first hit, it buys the Cleave that the line gives. The Cleave's hit is another hit, with a place of its own: it asks
    /// about a paid Press, which sets its own Momentum.
    /// </summary>
    [Fact]
    public void Taken_on_the_first_hit_it_leaves_the_Cleaves_hit_its_own_place()
    {
        var asked = Both(Resolution.TakeWithHand);
        Assert.Equal((X, Press, "0,1"), (asked.State.Resolution!.Secondary!.Value, asked.State.Resolution.Candidate, string.Join(',', asked.State.Pending!.Options)));
        Assert.Equal((2, null, 0), Purse(asked.State));

        var r = Then(asked, Resolution.Take);
        Assert.Equal((1, new Momentum(X, Momentum.Fresh), 0), Purse(r.State));
        Assert.Equal([typeof(TurnAllowanceSpent), typeof(AbilityCostPaid), typeof(MomentumGained)], Payments(r).Select(e => e.GetType()));
    }

    /// <summary>Offered on the first hit, which pays a Technique, and still unspent, it is not offered on the Cleave's hit and stays left.</summary>
    [Fact]
    public void The_Cleaves_hit_is_never_offered_it()
    {
        var asked = Both(Resolution.Take);
        Assert.Equal((X, Press), (asked.State.Resolution!.Secondary!.Value, asked.State.Resolution.Candidate));
        Assert.Equal(["0,1,3", "0,1"], asked.Events.OfType<DecisionRequested>().Select(d => string.Join(',', d.Decision.Options)));
        Assert.Equal(1, HandLeft(asked.State));
        Assert.Equal(1, HandLeft(Then(asked, Resolution.Take).State));
    }

    /// <summary>A forged question that offers it on the Cleave's hit loads, and throws at the answer.</summary>
    [Fact]
    public void Forged_on_the_Cleaves_hit_it_throws()
    {
        var s = Both(Resolution.Take).State;
        var bad = s with { Resolution = s.Resolution! with { Candidate = Empower }, Pending = s.Pending! with { Options = [0, 3] } };
        var loaded = Snapshot.Load(Snapshot.Save(bad));
        Assert.Throws<InvalidOperationException>(() => Answer(D, loaded, Resolution.TakeWithHand));
    }
}
