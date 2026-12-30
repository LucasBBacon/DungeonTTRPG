using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Damage;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// Step 7 of a Cleave's own hit (M1-20d Task 6; W 7.5: a Cleave re-enters the order at step 2; VG 6.4: one Technique per hit).
/// The Vanguard's greataxe hits the foe at (2,0) and cleaves unit 3 at (2,1).
/// </summary>
public class CleaveChoiceTests
{
    private static readonly GridPos Primary = new(2, 0);

    private static GameState Two(ulong seed, Unit hero, Unit? foe = null, params string[] effects) =>
        Scene(seed, hero, Greataxe, foe ?? ToughFoe(2, 2, 0), ToughFoe(3, 2, 1), effects);

    private static AttackResult? On(StepResult r, UnitId target) =>
        r.Events.OfType<AttackRolled>().SingleOrDefault(a => a.Target == target)?.Result;

    private static StepResult Answered(GameState s, bool take)
    {
        var r = Engine.Apply(s, new AnswerDecisionCommand(s.Pending!.Id, take ? Resolution.Take : Resolution.Decline), R);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    // Every question up to the Cleave's declined; the state that asks about the Cleave's hit is the last.
    private static StepResult ToTheCleave(StepResult r)
    {
        while (r.State.Pending is { Kind: DecisionKind.OnHit } && r.State.Resolution!.Secondary is null)
        {
            var next = Answered(r.State, take: false);
            r = new StepResult(next.State, [.. r.Events, .. next.Events], CommandError.None);
        }

        return r;
    }

    // The first scene on which the primary's hit is plain and the Cleave hits as `crit` says, up to the Cleave's question.
    private static StepResult AtTheCleave(Func<ulong, GameState> make, bool crit = false)
    {
        StepResult Act(GameState s) => ToTheCleave(Attack(s));
        return Act(make(SeedWhere(make, Act, r =>
            r.Ok && On(r, F) is { Hit: true, Crit: false } && On(r, X) is { Hit: true } a && a.Crit == crit)));
    }

    [Fact]
    public void The_Cleaves_hit_asks_its_own_question()
    {
        var asked = AtTheCleave(seed => Two(seed, Vanguard(Hew, Press)));
        var frame = asked.State.Resolution!;
        Assert.Equal((X, F, Hew), (frame.Secondary, frame.Locked[frame.Index], frame.Candidate));
        Assert.Null(frame.Window);
        Assert.Equal((H, new GridPos(1, 1)), (asked.State.Pending!.Unit, asked.State.Pending.Source));

        // Nothing of the hit has landed: no damage on the second target, no VerbFired.
        Assert.Equal(typeof(DecisionRequested), asked.Events[^1].GetType());
        Assert.DoesNotContain(asked.Events, e => e is VerbFired or AbilityResolved || e is DamageRolled d && d.Target == X);

        var next = Answered(asked.State, take: false);
        Assert.Equal((X, Press), (next.State.Resolution!.Secondary, next.State.Resolution.Candidate));

        var hew = Answered(asked.State, take: true);
        Assert.Null(hew.State.Pending);
        Assert.Equal([Hew], Paid(hew));
        Assert.Equal(new DamagePart(DamageType.Slashing, 1, 4, 0), RollOn(hew, X).Parts[^1].Part);
        Assert.Equal(
            [typeof(DecisionResolved), typeof(AbilityCostPaid), typeof(DamageRolled), typeof(DamageDealt), typeof(VerbFired), typeof(AbilityResolved)],
            Types(hew));
        Assert.Equal((TurnKeys.Cleave, VerbResult.Applied), hew.Events.OfType<VerbFired>().Select(v => (v.Verb, v.Result)).Single());
    }

    /// <summary>
    /// Every question of a Cleave's hit is judged on the unit it hit, not on the first target, the first question and the ones
    /// after a decline alike: unit 3 is immune to slashing and to fire, so of Hew, Press and the fire charge only Press is asked.
    /// </summary>
    [Fact]
    public void The_Cleaves_questions_are_judged_on_the_unit_it_hit()
    {
        GameState Make(ulong seed) =>
            Give(Give(Two(seed, Vanguard(Hew, Press, FireCharge.Id)), X, "t.immune.slashing"), X, "t.immune.fire");
        StepResult Act(GameState s) => Landed(R, Attack(s));
        var r = Attack(Make(SeedWhere(Make, Act, x => x.Ok && On(x, F) is { Hit: true } && On(x, X) is { Hit: true })));

        var offers = new List<(UnitId? Second, string Candidate)>();
        while (r.State.Pending is { Kind: DecisionKind.OnHit })
        {
            offers.Add((r.State.Resolution!.Secondary, r.State.Resolution.Candidate));
            r = Answered(r.State, take: false);
        }

        Assert.Equal([(null, Hew), (null, Press), (null, FireCharge.Id), (X, Press)], offers);
    }

    /// <summary>Two hits, two Techniques; the last one spent on the first hit leaves nothing to ask about on the second.</summary>
    [Fact]
    public void Each_of_the_two_hits_may_take_a_Technique()
    {
        StepResult Both(GameState s) => Landed(R, Attack(s), Hew);
        GameState Make(ulong seed) => Two(seed, Vanguard(Hew));
        bool Hits(StepResult r) => On(r, F) is { Hit: true } && On(r, X) is { Hit: true };
        var r = Both(Make(SeedWhere(Make, Both, Hits)));
        Assert.Equal(["act.attack", Hew, Hew], Paid(r));
        Assert.Equal(0, Left(r.State));
        Assert.All(new[] { F, X }, id => Assert.Equal(new DamagePart(DamageType.Slashing, 1, 4, 0), RollOn(r, id).Parts[^1].Part));

        GameState One(ulong seed) => Pools.Spend(R, Make(seed), H, Pool, 1).Next;
        var last = Both(One(SeedWhere(One, Both, Hits)));
        Assert.Equal(["act.attack", Hew], Paid(last));
        Assert.Single(last.Events.OfType<DecisionRequested>());
    }

    [Fact]
    public void Hew_on_the_Cleaves_critical_hit_doubles()
    {
        var crit = Answered(AtTheCleave(seed => Two(seed, Vanguard(Hew)), crit: true).State, take: true);
        Assert.Equal([2, 2], RollOn(crit, X).Parts.Select(p => p.Faces.Length));
    }

    /// <summary>
    /// A crit guard on the unit the question is about (Adamant; AR 8.1 rule 7): the natural 20 is a normal hit in the roll, and
    /// in the damage after either answer; the guard's charge is spent once, at the landing and not at the question.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_crit_guard_on_the_second_target_holds_through_the_question(bool take)
    {
        // Round 2, so the vest's other property (Forewarned) is closed.
        GameState Make(ulong seed)
        {
            var s = ItemFixtures.Seed(
                R, Two(seed, Vanguard(Hew)), (ForewarnedTests.IronwoodVest, new ArmourSlot(X), 1)).State;
            return s with { Combat = s.Combat! with { Round = 2 } };
        }

        StepResult Act(GameState s) => ToTheCleave(Attack(s));
        var s = Make(SeedWhere(Make, Act, r => r.Ok && On(r, F) is { Hit: true } && On(r, X) is { Roll.Kept: 20 }));
        int vest = Inventory.At(s, new ArmourSlot(X))!.Id;
        var asked = Act(s);
        Assert.Equal((X, Hew), (asked.State.Resolution!.Secondary, asked.State.Resolution.Candidate));
        Assert.True(On(asked, X) is { Hit: true, Crit: false });
        Assert.DoesNotContain(asked.Events, e => e is ItemChargeSpent);

        var r = Answered(asked.State, take);
        var roll = RollOn(r, X);
        Assert.False(roll.Crit);
        Assert.Equal(take ? [1, 1] : [1], roll.Parts.Select(p => p.Faces.Length));
        var spent = Assert.Single(r.Events.OfType<ItemChargeSpent>());
        Assert.Equal(new ItemChargeSpent(X, vest, PropertyRules.AdamantId), spent);
        Assert.True(r.Events.IndexOf(spent) < r.Events.IndexOf(r.Events.OfType<DamageRolled>().Single()));
    }

    /// <summary>The push is of the second target, from the hero's square: (2,1) goes to (3,1), and the foe stays.</summary>
    [Fact]
    public void Press_on_the_Cleaves_hit_pushes_the_second_target()
    {
        var pushed = Answered(AtTheCleave(seed => Two(seed, Vanguard(Press))).State, take: true);
        var moved = Assert.Single(pushed.Events.OfType<ForcedMoved>());
        Assert.Equal(X, moved.Moved);
        Assert.Equal(new GridPos(3, 1), pushed.State.FindUnit(X)!.Pos);
        Assert.Equal(Primary, pushed.State.FindUnit(F)!.Pos);
    }

    [Fact]
    public void A_charges_condition_lands_on_the_second_target()
    {
        var clumsy = Answered(AtTheCleave(seed => Two(seed, Vanguard(ClumsyCharge.Id))).State, take: true);
        Assert.Contains(clumsy.State.Effects, e => e.EffectId == AbilityFixtures.Clumsy && e.Holder == X);
        Assert.DoesNotContain(clumsy.State.Effects, e => e.EffectId == AbilityFixtures.Clumsy && e.Holder == F);
    }

    /// <summary>
    /// The record's own damage, push and condition are the primary's. They neither land with the charge nor, a push of 3 being a
    /// hit's most, hide the charge's own push from the offer.
    /// </summary>
    [Fact]
    public void The_records_own_parts_stay_with_the_primary()
    {
        // The foe falls to the Sweep, so its push does not carry the Cleave's anchor away.
        GameState Make(ulong seed)
        {
            var hero = Vanguard(PushCharge.Id);
            return Two(seed, hero with { Abilities = hero.Abilities.Add(Sweep.Id) }, ToughFoe(2, 2, 0) with { Hp = 1 });
        }

        StepResult Act(GameState s) => ToTheCleave(Engine.Apply(s, new UseAbilityCommand(H, Sweep.Id, new UnitsTarget([F]), null), R));
        var asked = Act(Make(SeedWhere(Make, Act, r => r.Ok && On(r, F) is { Hit: true } && On(r, X) is { Hit: true })));
        Assert.Equal(PushCharge.Id, asked.State.Resolution!.Candidate);

        var taken = Answered(asked.State, take: true);
        Assert.Equal([DamageType.Slashing], RollOn(taken, X).Parts.Select(p => p.Part.Type));
        Assert.Equal(1, Assert.Single(taken.Events.OfType<ForcedMoved>()).Squares);
        Assert.DoesNotContain(taken.State.Effects, e => e.EffectId == AbilityFixtures.Clumsy);
    }

    /// <summary>A Cleave whose questions are all declined is the Cleave of a hero that holds no Technique.</summary>
    [Fact]
    public void Declined_is_the_Cleave_without_a_choice()
    {
        var asked = AtTheCleave(seed => Two(seed, Vanguard(Hew, Press)));
        ulong seed = SeedWhere(s => Two(s, Vanguard(Hew, Press)), s => ToTheCleave(Attack(s)), r =>
            r.Ok && On(r, F) is { Hit: true, Crit: false } && On(r, X) is { Hit: true, Crit: false });
        var declined = Landed(R, asked);
        var plain = Attack(Two(seed, Vanguard()));
        Assert.Equal(
            HeroReplayTests.Canon([.. plain.Events]),
            HeroReplayTests.Canon([.. declined.Events.Where(e => e is not (DecisionRequested or DecisionResolved))]));

        // The whole state, but for what the questions and the held Techniques themselves change: budgets, marks, streams too.
        var bare = declined.State with
        {
            NextDecisionId = plain.State.NextDecisionId,
            Units = [.. declined.State.Units.Select(u => u.Id == H ? u with { Abilities = plain.State.FindUnit(H)!.Abilities } : u)],
        };
        Assert.Equal(Snapshot.Save(plain.State), Snapshot.Save(bare));
    }

    /// <summary>
    /// The save holds the question, a primary that fell included, with the fields it had (save version 27), and its answers go on
    /// as without the save.
    /// </summary>
    [Fact]
    public void A_save_at_the_Cleaves_question_goes_on_the_same()
    {
        var asked = AtTheCleave(seed => Two(seed, Vanguard(Hew), ToughFoe(2, 2, 0) with { Hp = 1 }));
        Assert.Null(asked.State.FindUnit(F));
        string json = Snapshot.Save(asked.State);
        Assert.Contains("\"secondary\":3,\"primaryExploit\":0,\"taken\":null,\"payer\":null}", json);
        var loaded = Snapshot.Load(json);
        Assert.Equal(json, Snapshot.Save(loaded));
        foreach (bool take in new[] { true, false })
        {
            var (kept, again) = (Answered(asked.State, take), Answered(loaded, take));
            Assert.Equal(HeroReplayTests.Canon([.. kept.Events]), HeroReplayTests.Canon([.. again.Events]));
            Assert.Equal(Snapshot.Save(kept.State), Snapshot.Save(again.State));
        }
    }

    /// <summary>A second target that falls to the charge does not stop the attack's close.</summary>
    [Fact]
    public void A_kill_with_the_Cleaves_charge_still_closes_the_verb()
    {
        var s = AtTheCleave(seed => Two(seed, Vanguard(Hew))).State;
        var weak = s with { Units = [.. s.Units.Select(u => u.Id == X ? u with { Hp = 1 } : u)] };
        var r = Answered(weak, take: true);
        Assert.Null(r.State.FindUnit(X));
        Assert.Single(r.Events.OfType<VerbFired>());
        Assert.Equal(1, Left(r.State));
    }

    /// <summary>The primary fell to the first hit and the last foe falls to the Cleave's charge: the fight ends, the attack closes.</summary>
    [Fact]
    public void The_last_foe_may_fall_to_the_Cleaves_charge()
    {
        var s = AtTheCleave(seed => Two(seed, Vanguard(Hew), ToughFoe(2, 2, 0) with { Hp = 1 })).State;
        var r = Answered(s with { Units = [.. s.Units.Select(u => u.Id == X ? u with { Hp = 1 } : u)] }, take: true);
        Assert.Null(r.State.Combat);
        Assert.Null(r.State.Resolution);
        Assert.Equal(
            [typeof(VerbFired), typeof(AbilityResolved), typeof(CombatEnded)],
            Types(r).Where(t => t == typeof(VerbFired) || t == typeof(AbilityResolved) || t == typeof(CombatEnded)));
    }

    // --- Bad frames ---

    [Theory]
    [InlineData("gone", "the secondary target 9 is not in the state")]
    [InlineData("of the party", "is of the user's faction")]
    [InlineData("the user", "is of the user's faction")]
    [InlineData("the primary", "is the user or the primary target")]
    [InlineData("not held", "no weapon grants one on a Cleave")]
    [InlineData("a window", "no reaction window and no save difficulty")]
    public void A_bad_Cleave_question_is_refused(string bad, string message)
    {
        var s = AtTheCleave(seed => Two(seed, Vanguard(Hew))).State;
        var frame = s.Resolution!;
        Snapshot.Load(Snapshot.Save(s));
        var broken = bad switch
        {
            "gone" => s with { Resolution = frame with { Secondary = new UnitId(9) } },
            "of the party" => s with
            {
                Units = [.. s.Units.Select(u => u.Id == X ? Hero(3, 2, 1) : u)],
            },
            "the user" => s with { Resolution = frame with { Secondary = H } },
            "the primary" => s with { Resolution = frame with { Secondary = F } },
            "not held" => s with { Resolution = frame with { Candidate = "ability.item.thunderous" } },
            "a window" => s with { Resolution = frame with { Window = ReactionTrigger.AttackRoll } },
            _ => throw new ArgumentException(bad),
        };
        var ex = Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(Snapshot.Save(broken)));
        Assert.Contains(message, ex.Message, StringComparison.Ordinal);
    }

    /// <summary>A first hit's question that a save turned into a Cleave's throws at the answer: no Cleave was made this turn.</summary>
    [Fact]
    public void A_question_that_names_a_second_target_without_a_Cleave_throws()
    {
        GameState Make(ulong seed) => Scene(seed, Vanguard(Hew), Longsword, ToughFoe(2, 2, 1), ToughFoe(3, 2, 0));
        var s = Attack(Hitting(Make)).State;
        var forged = Snapshot.Load(Snapshot.Save(s with { Resolution = s.Resolution! with { Secondary = X } }));
        Assert.Throws<InvalidOperationException>(() => Answered(forged, take: true));
        Assert.Throws<InvalidOperationException>(() => Answered(forged, take: false));
    }

    /// <summary>
    /// A question about a charge the user does not hold throws at the answer, as a primary's does. (That the offer never names a
    /// weapon's grant on a Cleave: <see cref="HeldChargeTests.A_cleave_second_hit_takes_no_grant"/>.)
    /// </summary>
    [Fact]
    public void An_answer_to_a_charge_the_user_does_not_hold_throws()
    {
        var s = AtTheCleave(seed => Two(seed, Vanguard(Hew))).State;
        var other = s with { Resolution = s.Resolution! with { Candidate = Press } };
        Assert.Throws<InvalidOperationException>(() => Answered(other, take: true));
    }
}
