using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.PivotKit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-21c Task 1: the shape of a hit's second question (<see cref="DecisionKind.OnHitTalent"/>): the frame names the talent, the
/// charge the hit has taken and what paid for it, and the load checks them. Nothing asks it until Task 3, so the state is made
/// by hand from a real first question (<see cref="Asked"/>).
/// </summary>
public class OnHitTalentFrameTests
{
    /// <summary>
    /// The hero with Pivot has hit the foe with Press taken, and is asked about its push. <paramref name="opener"/>: before round
    /// 1, the hero being the opener.
    /// </summary>
    private static GameState Asked(bool opener = false)
    {
        var s = Attack(Hitting(seed => Scene(seed, Hero(Pivot, Press)))).State;
        Assert.Equal((DecisionKind.OnHit, Press), (s.Pending!.Kind, s.Resolution!.Candidate));
        s = s with
        {
            Pending = s.Pending with { Kind = DecisionKind.OnHitTalent, Options = [0, 2, 9] },
            Resolution = s.Resolution with { Candidate = Pivot, Taken = Press, Payer = ChargePayer.Paid },
        };
        var hero = s.FindUnit(H)!;
        return !opener ? s : s with
        {
            Combat = s.Combat! with { BeforeRound1 = true },
            Units = s.Units.Replace(hero, hero with { Opener = new OpenerCharge(hero.Budget, []) }),
        };
    }

    [Theory]
    [InlineData(false, ChargePayer.Paid)]
    [InlineData(false, ChargePayer.Momentum)]
    [InlineData(false, ChargePayer.PractisedHand)]
    [InlineData(true, ChargePayer.Paid)]
    public void The_question_loads_as_it_was_saved(bool opener, ChargePayer payer)
    {
        var s = Asked(opener);
        s = s with { Resolution = s.Resolution! with { Payer = payer } };
        string json = Snapshot.Save(s);
        Assert.Contains("\"kind\":\"OnHitTalent\",\"options\":[0,2,9]", json);
        Assert.Contains($"\"primaryExploit\":0,\"taken\":\"{Press}\",\"payer\":\"{payer}\"}}", json);

        var loaded = Snapshot.Load(json);

        Assert.Equal((Pivot, Press, payer), (loaded.Resolution!.Candidate, loaded.Resolution.Taken, loaded.Resolution.Payer!.Value));
        Assert.Equal(json, Snapshot.Save(loaded));
        Assert.Equal(StateDigest.Of(s), StateDigest.Of(loaded));
    }

    // Each breach and a fragment of the refusal it must give, so a row cannot pass on another check.
    public static TheoryData<string, string> BadRows => new()
    {
        { "no frame", "on-hit decision is pending with no suspended ability use" },
        { "one option", "two options or more, ascending from 0" },
        { "no option 0", "two options or more, ascending from 0" },
        { "an option twice", "two options or more, ascending from 0" },
        { "a talent the user does not hold", "does not hold the talent 'talent.vanguard.drive_through'" },
        { "a user without a class", "does not hold the talent 'talent.vanguard.pivot'" },
        { "no charge", "does not hold the taken charge ''" },
        { "a charge the user does not hold", "does not hold the taken charge 'ability.vanguard.hew'" },
        { "no payer", "a taken charge has a payer" },
        { "an unknown payer", "unknown resolution payer 'Coin'" },
        { "a save without the payer", "payer" },
        { "Momentum paid and held", "still holds one" },
        { "a charge at the first question", "only a frame that asks about a talent" },
        { "a payer at the first question", "only a frame that asks about a talent" },
        { "a charge at a reaction", "only a frame that asks about a talent" },
        { "a miss", "setup and roll must hit" },
        { "a window", "no reaction window and no save difficulty" },
        { "a decision for another unit", "must name the user 1" },
        { "a user without the turn", "neither holds the turn nor is the opener" },
    };

    [Theory]
    [MemberData(nameof(BadRows))]
    public void A_bad_question_about_a_talent_is_refused(string bad, string message)
    {
        var s = Asked();
        var (frame, hero) = (s.Resolution!, s.FindUnit(H)!);
        string json = Snapshot.Save(s);
        string Edit(string find, string replace)
        {
            Assert.Contains(find, json);
            return json.Replace(find, replace, StringComparison.Ordinal);
        }

        string Framed(AbilityFrame changed) => Snapshot.Save(s with { Resolution = changed });
        string As(Unit changed) => Snapshot.Save(s with { Units = s.Units.Replace(hero, changed) });
        string First(AbilityFrame changed) =>
            Snapshot.Save(s with { Resolution = changed with { Candidate = Press }, Pending = s.Pending! with { Kind = DecisionKind.OnHit, Options = [0, 1] } });
        string broken = bad switch
        {
            "no frame" => Snapshot.Save(s with { Resolution = null }),
            "one option" => Edit("\"options\":[0,2,9]", "\"options\":[0]"),
            "no option 0" => Edit("\"options\":[0,2,9]", "\"options\":[1,4]"),
            "an option twice" => Edit("\"options\":[0,2,9]", "\"options\":[0,4,4]"),
            "a talent the user does not hold" => Framed(frame with { Candidate = "talent.vanguard.drive_through" }),
            "a user without a class" => As(hero with { Class = null }),
            "no charge" => Framed(frame with { Taken = null }),
            "a charge the user does not hold" => Framed(frame with { Taken = Hew }),
            "no payer" => Framed(frame with { Payer = null }),
            "an unknown payer" => Edit("\"payer\":\"Paid\"", "\"payer\":\"Coin\""),
            "a save without the payer" => Edit(",\"payer\":\"Paid\"", ""),
            "Momentum paid and held" => Snapshot.Save(MomentumKit.Holding(s, new Momentum(F, 2)) with { Resolution = frame with { Payer = ChargePayer.Momentum } }),
            "a charge at the first question" => First(frame with { Payer = null }),
            "a payer at the first question" => First(frame with { Taken = null }),
            "a charge at a reaction" => Snapshot.Save(s with { Pending = s.Pending! with { Kind = DecisionKind.Reaction, Options = [0, 1] } }),
            "a miss" => Framed(frame with { Setup = frame.Setup with { Target = 99 } }),
            "a window" => Framed(frame with { Window = ReactionTrigger.AttackRoll }),
            "a decision for another unit" => Snapshot.Save(s with { Pending = s.Pending! with { Unit = F } }),
            "a user without the turn" => Snapshot.Save(s with { Combat = s.Combat! with { Current = 1 } }),
            _ => throw new ArgumentException(bad),
        };

        // The unbroken state loads, and so does the first question it was made from, so each failure is the breach's own.
        Snapshot.Load(json);
        Snapshot.Load(First(frame with { Taken = null, Payer = null }));
        var ex = Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(broken));
        Assert.Contains(message, ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A payer that is no member of its enum is refused by the state check and by the digest. No save can hold one, so both are asked
    /// directly.
    /// </summary>
    [Fact]
    public void An_undefined_payer_is_refused()
    {
        static void Check(GameState s) =>
            GameState.CheckRunState(s.Units, s.Hero, s.Combat, s.Ended, s.NextEventSeq, s.Pending, s.Resolution, s.Moving, s.Items);
        var s = Asked();
        Check(s);
        var bad = s with { Resolution = s.Resolution! with { Payer = (ChargePayer)99 } };
        Assert.Contains("a taken charge has a payer", Assert.Throws<ArgumentException>(() => Check(bad)).Message, StringComparison.Ordinal);
        Assert.Contains("Unknown payer 99", Assert.Throws<ArgumentException>(() => StateDigest.Of(bad)).Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A user that paid with Momentum may not hold one; one that paid the pool, or with Practised Hand, may, against any unit
    /// (VG 6.7, 6.4 rule 3).
    /// </summary>
    [Theory]
    [InlineData(ChargePayer.Paid)]
    [InlineData(ChargePayer.PractisedHand)]
    public void A_Momentum_that_did_not_pay_may_be_held(ChargePayer payer)
    {
        var s = MomentumKit.Holding(Asked(), new Momentum(F, 2));
        string json = Snapshot.Save(s with { Resolution = s.Resolution! with { Payer = payer } });
        Assert.Equal(json, Snapshot.Save(Snapshot.Load(json)));
    }
}
