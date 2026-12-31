using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;
using static Dungeon.Core.Tests.DriveKit;
using static Dungeon.Core.Tests.HandKit;
using static Dungeon.Core.Tests.MomentumKit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// Practised Hand on the hero's own turn (M1-21e Task 3; VG 8.1, 6.4 rule 3, 6.7): once per round a hit may take Empower with the
/// feature's turn allowance. The hero is unit 1 at (1,1), the foe unit 2, at (2,1) unless a test says otherwise. A Cleave's hit is in
/// <see cref="PractisedHandCleaveTests"/>.
/// </summary>
public class PractisedHandTests
{
    private static GameState Set(ulong seed, string charge, int spent, int? on, bool ready)
    {
        var s = Ready(seed, charges: [charge], third: ToughFoe(3, 6, 2));
        s = on is { } id ? WithMomentum(Spent(s, spent), new UnitId(id)) : Spent(s, spent);
        return ready ? s : HandSpent(s);
    }

    /// <summary>
    /// Option 3 stands on Empower alone and exactly while the allowance is left, whatever the Techniques and the Momentum say; it is
    /// enough by itself. What is asked loads as it was saved.
    /// </summary>
    [Theory]
    [InlineData(Empower, 0, null, true, "0,1,3")]
    [InlineData(Empower, 2, null, true, "0,3")]
    [InlineData(Empower, 0, 2, true, "0,1,2,3")]
    [InlineData(Empower, 2, 2, true, "0,2,3")]
    [InlineData(Empower, 0, 3, true, "0,1,3")]
    [InlineData(Empower, 0, null, false, "0,1")]
    [InlineData(Empower, 0, 2, false, "0,1,2")]
    [InlineData(Empower, 2, 2, false, "0,2")]
    [InlineData(Empower, 2, null, false, "")]
    [InlineData(Press, 0, null, true, "0,1")]
    [InlineData(Press, 0, 2, true, "0,1,2")]
    [InlineData(Press, 2, null, true, "")]
    [InlineData(Hew, 0, 2, true, "0,1")]
    [InlineData(Hew, 2, null, true, "")]
    public void It_is_offered_for_Empower_while_the_allowance_is_left(string charge, int spent, int? on, bool ready, string options)
    {
        var r = HitOf(seed => Set(seed, charge, spent, on, ready));
        Assert.Equal((options.Length == 0 ? null : charge, options), Question(r));
        Assert.Equal(StateDigest.Of(r.State), StateDigest.Of(Snapshot.Load(Snapshot.Save(r.State))));
    }

    /// <summary>Taken, it spends the allowance and nothing else, told before the damage, and the line acts as a paid one does.</summary>
    [Fact]
    public void Taken_it_spends_the_allowance_and_applies_the_line()
    {
        var asked = HitOf(seed => Ready(seed));
        var r = Answer(D, asked.State, Resolution.TakeWithHand);

        Assert.Equal(
            [
                typeof(DecisionResolved), typeof(TurnAllowanceSpent), typeof(DamageRolled), typeof(DamageDealt), typeof(UnitMoved), typeof(UnitMoved),
                typeof(ForcedMoved), typeof(EmpowerApplied), typeof(VerbFired), typeof(AbilityResolved),
            ],
            Types(r));
        Assert.Equal(new DecisionResolved(asked.State.Pending!.Id, H, Resolution.TakeWithHand), r.Events[0]);
        Assert.Equal(new TurnAllowanceSpent(H, HandPool), r.Events[1]);
        Assert.Contains(new EmpowerApplied(H, F, VerbIds.Push), r.Events);
        Assert.Equal((2, new GridPos(4, 1)), (Moved(r).Squares, r.State.FindUnit(F)!.Pos));
        Assert.Equal((2, null, 0), Purse(r.State));
        Assert.Null(r.State.Pending);
    }

    // Weapon, off hand, the foe's square, unit 3's: a scene for five of the lines that act on the hero's own turn.
    public static TheoryData<string, string, string?, int, int, int, int> Lines => new()
    {
        { VerbIds.Push, Warhammer, null, 2, 1, 6, 2 },
        { VerbIds.Topple, Mace, null, 2, 1, 6, 2 },
        { "verb.cleave", Greataxe, null, 2, 1, 0, 1 },
        { VerbIds.Lunge, "item.weapon.rapier", null, 2, 1, 6, 2 },
        { VerbIds.Nick, "item.weapon.dagger", "item.weapon.dagger", 2, 1, 3, 2 },
    };

    /// <summary>
    /// With each line the hit is the one that a paid Empower makes, from the same draws and to the same end: the two differ in what
    /// paid and in the Momentum that only a Technique gives.
    /// </summary>
    [Theory]
    [MemberData(nameof(Lines))]
    public void The_hit_is_the_one_a_paid_Empower_makes(string verb, string main, string? off, int fx, int fy, int xx, int xy)
    {
        static Unit Opponent(int id, int x, int y) => ToughFoe(id, x, y) with { Abilities = ["act.attack", "react.opportunity"] };
        GameState Make(ulong seed)
        {
            var s = GameState.Create(ClassFixtures.Field, [Weaponmaster([Empower]), Opponent(2, fx, fy), Opponent(3, xx, xy)], seed, hero: H);
            return InFight(Arm(D, s, H, main, off), H, F, X);
        }

        // The Cleave's second roll comes after the answer, so the scene is judged on the first command alone.
        var asked = HitOf(Make).State;
        Assert.Equal((Empower, "0,1,3"), (asked.Resolution!.Candidate, string.Join(',', asked.Pending!.Options)));
        var (paid, hand) = (Answer(D, asked, Resolution.Take), Answer(D, asked, Resolution.TakeWithHand));

        static string[] Bare(StepResult r) =>
            HeroReplayTests.Canon(r.Events.Where(e => e is not (DecisionResolved or AbilityCostPaid or TurnAllowanceSpent or MomentumGained))).ToArray();
        Assert.Contains(new EmpowerApplied(H, F, verb), hand.Events);
        Assert.Equal(Bare(paid), Bare(hand));
        Assert.Equal(paid.State.Rng, hand.State.Rng);
        Assert.NotEqual(asked.Rng, hand.State.Rng);
        Assert.Equal([typeof(AbilityCostPaid), typeof(MomentumGained)], Payments(paid).Select(e => e.GetType()));
        Assert.Equal([new TurnAllowanceSpent(H, HandPool)], Payments(hand));
        Assert.Equal((1, new Momentum(F, Momentum.Fresh), 1), Purse(paid.State));
        Assert.Equal((2, null, 0), Purse(hand.State));
    }

    /// <summary>
    /// Done-when box 10: with all three at hand, each answer spends its own alone, and Practised Hand leaves the Momentum held as it
    /// was, on this target or another.
    /// </summary>
    [Theory]
    [InlineData(Resolution.Decline, 2, 1, 1)]
    [InlineData(Resolution.Take, 1, 2, 1)]
    [InlineData(Resolution.TakeFree, 2, 0, 1)]
    [InlineData(Resolution.TakeWithHand, 2, 1, 0)]
    public void Only_the_payer_taken_is_spent(int option, long techniques, int turnEnds, long hand)
    {
        var asked = HitOf(seed => WithMomentum(Ready(seed), F));
        Assert.Equal((Empower, "0,1,2,3"), Question(asked));
        var r = Answer(D, Snapshot.Load(Snapshot.Save(asked.State)), option);
        Assert.Equal((techniques, turnEnds == 0 ? null : new Momentum(F, turnEnds), hand), Purse(r.State));
        Assert.Equal(Snapshot.Save(Answer(D, asked.State, option).State), Snapshot.Save(r.State));
    }

    [Fact]
    public void It_leaves_a_Momentum_held_against_another()
    {
        var r = Then(HitOf(seed => WithMomentum(Ready(seed, third: ToughFoe(3, 6, 2)), X)), Resolution.TakeWithHand);
        Assert.Equal((2, new Momentum(X, 1), 0), Purse(r.State));
    }

    /// <summary>
    /// Done-when box 9: it takes the hit's one place, so Hew and Press are not asked about after it. Declined, it is not spent, and the
    /// questions go on without it.
    /// </summary>
    [Fact]
    public void It_takes_the_hits_one_place()
    {
        var asked = HitOf(seed => Ready(seed, charges: [Empower, Hew, Press]));
        Assert.Equal((Empower, "0,1,3"), Question(asked));

        var taken = Then(asked, Resolution.TakeWithHand);
        Assert.Null(taken.State.Pending);
        Assert.Equal([new TurnAllowanceSpent(H, HandPool)], Payments(taken));

        var hew = Then(asked, Resolution.Decline);
        Assert.Equal((Hew, "0,1"), Question(hew));
        var press = Then(hew, Resolution.Decline);
        Assert.Equal((Press, "0,1"), Question(press));
        Assert.Equal((2, null, 1), Purse(press.State));
        var paid = Then(press, Resolution.Take);
        Assert.Equal((1, new Momentum(F, Momentum.Fresh), 1), Purse(paid.State));
    }

    /// <summary>A weapon's own charge is asked about first and takes the same one place, so Empower is not asked about after it.</summary>
    [Fact]
    public void A_weapons_own_charge_taken_leaves_it_unspent()
    {
        const string Thunderous = "ability.item.thunderous";
        var asked = HitOf(seed => Ready(seed, "item.weapon.thudding_greatclub"));
        Assert.Equal(Thunderous, asked.State.Resolution!.Candidate);
        Assert.DoesNotContain(Resolution.TakeWithHand, asked.State.Pending!.Options);
        var taken = Then(asked, Resolution.Take);
        Assert.Null(taken.State.Pending);
        Assert.Equal(1, HandLeft(taken.State));
        Assert.Equal((Empower, "0,1,3"), Question(Then(asked, Resolution.Decline)));
    }

    /// <summary>
    /// Once per round: a second attack in the turn is asked without it if the first took it, and with it if the first declined. It comes
    /// back at the hero's turn start, not at the foe's.
    /// </summary>
    [Fact]
    public void It_is_once_per_round_and_left_for_the_next_hit()
    {
        static bool Both(StepResult r) => r.Ok && r.Events.OfType<AttackRolled>().Count(a => a.Result is { Hit: true, Crit: false }) == 2;
        static StepResult Twice(GameState s, int first)
        {
            var hit = Strike(s);
            if (!PlainHit(hit))
            {
                return hit;
            }

            var r = Then(hit, first);
            var again = Engine.Apply(r.State, new UseAbilityCommand(H, Onslaught, new SelfTarget()), D);
            Assert.True(again.Ok, again.Error.ToString());

            // The push has moved the foe, so it is brought back beside the hero.
            var foe = again.State.FindUnit(F)!;
            var second = Strike(again.State with { Units = again.State.Units.Replace(foe, foe with { Pos = new GridPos(2, 1), RoundMarks = [] }) });
            return new StepResult(second.State, [.. r.Events, .. second.Events], second.Error);
        }

        StepResult Of(int first) => Twice(Ready(SeedWhere(seed => Ready(seed), s => Twice(s, first), Both)), first);
        Assert.Equal((Empower, "0,1"), Question(Of(Resolution.TakeWithHand)));
        Assert.Equal((Empower, "0,1,3"), Question(Of(Resolution.Decline)));

        var s = Then(HitOf(seed => Ready(seed)), Resolution.TakeWithHand).State;
        Assert.Equal(0, HandLeft(s));
        s = Engine.Apply(s, new EndTurnCommand(H), D).State;
        Assert.Equal((F, 0), (s.Combat!.CurrentUnit, HandLeft(s)));
        s = Engine.Apply(s, new EndTurnCommand(F), D).State;
        Assert.Equal((H, 1), (s.Combat!.CurrentUnit, HandLeft(s)));
    }

    /// <summary>
    /// It is offered only where the line would act, as a paid Empower is: not on a target too big to push, one that a verb has moved
    /// this round, a weapon without a line that acts, or a verb that was declined.
    /// </summary>
    [Fact]
    public void Where_the_line_does_nothing_it_is_not_offered()
    {
        Assert.Equal((Empower, "0,1,3"), Question(HitOf(seed => Ready(seed))));
        Assert.Equal((null, ""), Question(HitOf(seed => Ready(seed, foe: ToughFoe(2, 2, 1) with { Size = UnitSize.Huge }))));
        Assert.Equal((null, ""), Question(HitOf(seed => GameState.MarkRound(Ready(seed), F, RoundKeys.VerbMoved))));
        Assert.Equal((null, ""), Question(HitOf(seed => Ready(seed, Longsword))));

        static StepResult Declining(GameState s) => Engine.Apply(s, Command(H, F) with { DeclineVerb = true }, D);
        Assert.Equal((null, ""), Question(Declining(Ready(SeedWhere(seed => Ready(seed), Declining, PlainHit)))));
    }

    /// <summary>
    /// The feature gives it, by its record: a level-3 hero without the subclass has none, and a subclass whose feature names another
    /// kind gives none. (Its level cannot be told apart yet: the loader builds level 3 alone.) A line that is not payable is not taken
    /// with it (VG 8.1), though a Technique buys it.
    /// </summary>
    [Fact]
    public void Only_the_feature_gives_it_and_only_for_a_payable_line()
    {
        Assert.Equal((Empower, "0,1"), Question(HitOf(seed => Scene(seed, Weaponmaster([Empower], subclass: null), Warhammer))));

        static (string?, string) Asked(params (string File, Func<string, string> Edit)[] edits)
        {
            var rules = RulesOn(edits);
            StepResult Act(GameState s) => Use(rules, s, H, F);
            return Question(Act(Ready(SeedWhere(seed => Ready(seed), Act, PlainHit))));
        }

        const string PushLine = "\"tags\": [\"position\"], \"payable\": true, \"pushSquares\": [2]";
        Assert.Equal((Empower, "0,1,3"), Asked());
        Assert.Equal((Empower, "0,1"), Asked(Swap("classes/empower.json", PushLine, PushLine.Replace("true", "false", StringComparison.Ordinal))));
        Assert.Equal((Empower, "0,1"), Asked(Swap("classes/subclasses.json", "[\"cost.free.empower\"]", "[\"cost.free.momentum\"]")));
    }

    /// <summary>The kind acts on a feature, not on a talent (content/README.md).</summary>
    [Fact]
    public void A_talent_with_the_kind_gives_nothing()
    {
        const string Kinds = "[\"collision.enable\", \"forcedMovement.push\", \"shove.free\"]";
        var rules = RulesOn(Swap(
            "classes/talents.json", Kinds, Kinds.Replace("\"forcedMovement", "\"cost.free.empower\", \"forcedMovement", StringComparison.Ordinal)));
        GameState Make(ulong seed) => Scene(seed, Weaponmaster([Empower], Drive, subclass: null), Warhammer);
        StepResult Act(GameState s) => Use(rules, s, H, F);
        var s = Make(SeedWhere(Make, Act, PlainHit));
        Assert.False(Queries.PractisedHandReady(rules, s, H));
        Assert.Equal((Empower, "0,1"), Question(Act(s)));
    }

    /// <summary>What it spends is the pool that the feature's record names; Core knows no id.</summary>
    [Fact]
    public void It_spends_the_pool_that_the_feature_names()
    {
        var rules = RulesOn(Swap("classes/subclasses.json", "\"pool\": \"pool.practised_hand\"", "\"pool\": \"pool.drive_through\""));
        StepResult Act(GameState s) => Use(rules, s, H, F);
        var asked = Act(Ready(SeedWhere(seed => Ready(seed), Act, PlainHit)));
        Assert.Equal((Empower, "0,1,3"), Question(asked));
        Assert.Contains(new TurnAllowanceSpent(H, DrivePool), Answer(rules, asked.State, Resolution.TakeWithHand).Events);
    }

    /// <summary>The policy's nonMinion (VG 7.12) is for a Receive alone: on the hero's own turn the target's rank does not matter.</summary>
    [Theory]
    [InlineData(UnitRank.Minion)]
    [InlineData(UnitRank.Elite)]
    [InlineData(UnitRank.Boss)]
    public void On_the_own_turn_the_rank_of_the_target_does_not_matter(UnitRank rank) =>
        Assert.Equal((Empower, "0,1,3"), Question(HitOf(seed => Ready(seed, foe: ToughFoe(2, 2, 1) with { Rank = rank }))));

    /// <summary>A crit asks as any hit does.</summary>
    [Fact]
    public void A_crit_may_take_it()
    {
        static bool Crit(StepResult r) => r.Ok && Rolled(r).Crit;
        var r = Strike(Ready(SeedWhere(seed => Ready(seed), Strike, Crit)));
        Assert.Equal((Empower, "0,1,3"), Question(r));
        Assert.Equal((2, null, 0), Purse(Then(r, Resolution.TakeWithHand).State));
    }

    /// <summary>VG 8.1: "a hit whose verb (or bash Push) can fire". The bash of a shield takes Push's line.</summary>
    [Fact]
    public void The_shield_bash_takes_it()
    {
        static StepResult Bash(GameState s) => Use(D, s, H, F, AttackMode.Bash);
        static GameState Make(ulong seed) => InFight(
            Arm(D, Scene(seed, Weaponmaster([Empower]), null) with { Combat = null }, H, Longsword, "item.shield.shield"), H, F);
        var asked = Bash(Make(SeedWhere(Make, Bash, PlainHit)));
        Assert.Equal((Empower, "0,1,3"), Question(asked));

        var r = Then(asked, Resolution.TakeWithHand);
        Assert.Contains(new EmpowerApplied(H, F, VerbIds.Push), r.Events);
        Assert.Equal((2, null, 0), Purse(r.State));
        Assert.Equal(2, Moved(r).Squares);
    }

    /// <summary>
    /// The price is paid at the take, as a Technique is: a target that falls to the damage uses the allowance up, and the line does not act.
    /// </summary>
    [Fact]
    public void A_target_that_falls_uses_it_up()
    {
        var r = Then(HitOf(seed => Ready(seed, foe: ToughFoe(2, 2, 1) with { Hp = 1 }, third: ToughFoe(3, 6, 2))), Resolution.TakeWithHand);
        Assert.Null(r.State.FindUnit(F));
        Assert.Equal((2, null, 0), Purse(r.State));
        Assert.Empty(r.Events.OfType<EmpowerApplied>());
    }

    /// <summary>
    /// The strike that opens a fight may take it. The allowance is then spent for the hero's first turn as well, and back in round 2.
    /// </summary>
    [Fact]
    public void The_openers_strike_spends_the_first_turns_allowance()
    {
        static GameState Quiet(ulong seed) => Ready(seed) with { Combat = null };
        var asked = HitOf(Quiet).State;
        Assert.True(asked.Combat!.BeforeRound1);
        Assert.Equal([0, 1, 3], asked.Pending!.Options.ToArray());
        var s = Answer(D, asked, Resolution.TakeWithHand).State;
        Assert.Equal(Snapshot.Save(s), Snapshot.Save(Answer(D, Snapshot.Load(Snapshot.Save(asked)), Resolution.TakeWithHand).State));

        long[] left = [-1, -1, -1];
        while (s.Combat!.Round < 3)
        {
            if (s.Combat.HoldsTurn(H))
            {
                left[s.Combat.Round] = HandLeft(s);
            }

            s = Engine.Apply(s, new EndTurnCommand(s.Combat.CurrentUnit), D).State;
        }

        Assert.Equal([-1, 0, 1], left);
    }

    /// <summary>
    /// Beside Drive Through (VG 7.6), whose trigger is the push and not its price: the second question is asked after the allowance is
    /// spent, a save there goes on the same, and the two allowances are spent apart. No answer gives Momentum or ends the one held.
    /// </summary>
    [Theory]
    [InlineData(FreeShove.None)]
    [InlineData(FreeShove.Prone)]
    [InlineData(FreeShove.Farther)]
    public void Drive_Through_asks_after_it(int option)
    {
        var asked = Then(HitOf(seed => WithMomentum(Ready(seed, talent: Drive), F)), Resolution.TakeWithHand);
        Assert.Equal([0, 1, 2], Options(asked));
        Assert.Equal((Empower, ChargePayer.PractisedHand), (asked.State.Resolution!.Taken, asked.State.Resolution.Payer!.Value));
        Assert.Equal((2, new Momentum(F, 1), 0), Purse(asked.State));
        Assert.Equal(1, Allowance(asked.State));

        var loaded = Snapshot.Load(Snapshot.Save(asked.State));
        var (r, again) = (Answer(D, asked.State, option), Answer(D, loaded, option));
        Assert.Equal(HeroReplayTests.Canon([.. r.Events]), HeroReplayTests.Canon([.. again.Events]));
        Assert.Equal(Snapshot.Save(r.State), Snapshot.Save(again.State));
        Assert.Equal((2, new Momentum(F, 1), 0), Purse(r.State));
        Assert.Equal(option == FreeShove.None ? 1 : 0, Allowance(r.State));
        Assert.Equal(option == FreeShove.None ? [] : [new TurnAllowanceSpent(H, DrivePool)], Payments(r));
    }

    /// <summary>A saved question that a hand changed so that it still loads throws when 3 is answered.</summary>
    [Theory]
    [InlineData("the allowance spent")]
    [InlineData("no subclass")]
    [InlineData("another charge")]
    public void A_forged_question_throws_at_the_answer(string forged)
    {
        var s = HitOf(seed => Ready(seed, charges: [Empower, Press])).State;
        var hero = s.FindUnit(H)!;
        var bad = forged switch
        {
            "the allowance spent" => HandSpent(s),
            "no subclass" => s with { Units = s.Units.Replace(hero, hero with { Class = hero.Class! with { Subclass = null } }) },
            "another charge" => s with { Resolution = s.Resolution! with { Candidate = Press } },
            _ => throw new ArgumentException(forged),
        };

        var loaded = Snapshot.Load(Snapshot.Save(bad));
        var ex = Assert.Throws<InvalidOperationException>(() => Answer(D, loaded, Resolution.TakeWithHand));
        Assert.Contains("no Practised Hand ready", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// At Drive Through's question after it, a saved charge that a hand changed to Press throws: Practised Hand pays for Empower alone.
    /// The same question with the charge as it was taken goes on.
    /// </summary>
    [Fact]
    public void A_forged_charge_throws_at_the_second_question()
    {
        var asked = Then(HitOf(seed => Ready(seed, charges: [Empower, Press], talent: Drive)), Resolution.TakeWithHand).State;
        Assert.Equal(ChargePayer.PractisedHand, asked.Resolution!.Payer);
        Assert.True(Answer(D, asked, FreeShove.None).Ok);

        var loaded = Snapshot.Load(Snapshot.Save(asked with { Resolution = asked.Resolution with { Taken = Press } }));
        var ex = Assert.Throws<InvalidOperationException>(() => Answer(D, loaded, FreeShove.None));
        Assert.Contains("Practised Hand does not pay for", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>The query reads the feature and its allowance, whatever the hero holds in its hand; it is false for everyone else.</summary>
    [Fact]
    public void The_query_says_when_it_is_ready()
    {
        var s = Ready(1, Longsword);
        Assert.True(Queries.PractisedHandReady(D, s, H));
        Assert.True(Queries.PractisedHandReady(D, s with { Combat = null }, H));
        Assert.False(Queries.PractisedHandReady(D, HandSpent(s), H));
        Assert.False(Queries.PractisedHandReady(D, Scene(1, Weaponmaster([Empower], subclass: null)), H));
        Assert.False(Queries.PractisedHandReady(D, s, F));
        Assert.False(Queries.PractisedHandReady(D, s, new UnitId(9)));
    }

    /// <summary>The preview shows the attack with every charge declined, so Practised Hand changes nothing in it.</summary>
    [Fact]
    public void The_preview_is_the_same_with_it()
    {
        static string Shown(GameState s)
        {
            var preview = AbilityUse.Preview(D, s, H, "act.attack", new UnitsTarget([F]));
            Assert.Equal(CommandError.None, preview.Error); // two refusals would be equal too
            return System.Text.Json.JsonSerializer.Serialize(preview);
        }

        Assert.Equal(Shown(HandSpent(Ready(1))), Shown(Ready(1)));
    }
}
