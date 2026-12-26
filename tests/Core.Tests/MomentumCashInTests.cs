using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;
using static Dungeon.Core.Tests.MomentumKit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-20f Task 4 (VG 6.7, "Cash in", "What a cash-in takes"): on a hit of the hero's own turn on its Momentum target, Press and
/// Empower may be taken free, by an option of the step-7 question.
/// </summary>
public class MomentumCashInTests
{
    // Round 2, with one turn end left: the turn after the one that set it.
    private static GameState Second(GameState s, UnitId? on) =>
        Holding(s with { Combat = s.Combat! with { Round = 2 } }, on is { } target ? new Momentum(target, 1) : null);

    // The hero's hit on the foe with `weapon`, holding `charge` alone and Momentum on `on`, with `spent` Techniques spent.
    private static StepResult Hit(string charge, UnitId? on, int spent = 0, string weapon = Warhammer, Unit? foe = null) =>
        Attack(Hitting(seed => Spent(Second(Scene(seed, Vanguard(charge), weapon, foe, ToughFoe(3, 6, 2)), on), spent)));

    // What the hit's question offers; empty when it asks nothing.
    private static int[] Offers(StepResult r) => Offered(r) is null ? [] : [.. r.State.Pending!.Options];

    /// <summary>Free beside the paid take, or in its place with an empty pool; only for Press and Empower, only on the target.</summary>
    [Theory]
    [InlineData(Press, 2, 0, new[] { 0, 1, 2 })]
    [InlineData(Press, 2, 2, new[] { 0, 2 })]
    [InlineData(Empower, 2, 0, new[] { 0, 1, 2 })]
    [InlineData(Empower, 2, 2, new[] { 0, 2 })]
    [InlineData(Press, 3, 0, new[] { 0, 1 })]
    [InlineData(Press, 3, 2, new int[0])]
    [InlineData(Empower, 3, 0, new[] { 0, 1 })]
    [InlineData(Press, null, 0, new[] { 0, 1 })]
    [InlineData(Press, null, 2, new int[0])]
    [InlineData(Hew, 2, 0, new[] { 0, 1 })]
    [InlineData(Hew, 2, 2, new int[0])]
    [InlineData("test.onhit.push", 2, 0, new[] { 0, 1 })]
    [InlineData("test.onhit.push", 2, 2, new int[0])]
    public void The_free_take_is_offered_for_Press_and_Empower_on_the_target(string charge, int? on, int spent, int[] options)
    {
        var r = Hit(charge, on is { } id ? new UnitId(id) : null, spent);
        Assert.Equal(options, Offers(r));
        Assert.Equal(StateDigest.Of(r.State), StateDigest.Of(Snapshot.Load(Snapshot.Save(r.State))));
    }

    /// <summary>The free take pays nothing, does what the paid one does, uses the Momentum up and gives none.</summary>
    [Theory]
    [InlineData(Press, 0, 1)]
    [InlineData(Press, 2, 1)]
    [InlineData(Empower, 0, 2)]
    [InlineData(Empower, 2, 2)]
    public void A_cash_in_costs_nothing_and_gives_no_new_Momentum(string charge, int spent, int squares)
    {
        // The hammer's own Push is one square, which Press does not add to.
        var asked = Hit(charge, F, spent, charge == Press ? Longsword : Warhammer);
        var r = Answer(R, asked.State, Resolution.TakeFree);
        Assert.Null(r.State.Pending);
        Assert.Equal(2 - spent, Left(r.State));
        Assert.Empty(Paid(r));
        Assert.Equal(squares, Assert.Single(r.Events.OfType<ForcedMoved>()).Squares);
        Assert.Null(Held(r.State));
        Assert.Equal([new MomentumCashedIn(H, F, charge)], Told(r));
        Assert.Equal([typeof(DecisionResolved), typeof(MomentumCashedIn), typeof(DamageRolled)], Types(r)[..3]);
        Assert.Equal(Resolution.TakeFree, r.Events.OfType<DecisionResolved>().Single().ChosenOption);
    }

    /// <summary>Paid for on its target, Press gives a fresh Momentum in place of the old, and declined it leaves the old alone.</summary>
    [Fact]
    public void Paying_renews_it_and_declining_leaves_it()
    {
        var asked = Hit(Press, F);
        var paid = Answer(R, asked.State, Resolution.Take);
        Assert.Equal(1, Left(paid.State));
        Assert.Equal(new Momentum(F, Momentum.Fresh), Held(paid.State));
        Assert.Equal([new MomentumGained(H, F)], Told(paid));

        var declined = Answer(R, asked.State, Resolution.Decline);
        Assert.Equal(new Momentum(F, 1), Held(declined.State));
        Assert.Empty(Told(declined));
    }

    /// <summary>
    /// A free take that would do nothing is not offered: Press on a target too big to push, and Empower on a weapon whose line does
    /// not act on the hit. Each is offered where it would.
    /// </summary>
    [Fact]
    public void A_void_option_is_not_offered_free()
    {
        Assert.Equal([0, 2], Offers(Hit(Press, F, spent: 2, Longsword)));
        Assert.Empty(Offers(Hit(Press, F, spent: 2, Longsword, ToughFoe(2, 2, 1) with { Size = UnitSize.Huge })));
        Assert.Equal([0, 2], Offers(Hit(Empower, F, spent: 2)));
        Assert.Empty(Offers(Hit(Empower, F, spent: 2, Longsword)));
    }

    /// <summary>
    /// A line that is not payable is never free, though a Technique buys it (Puncture, in M2); Press stays free on that weapon.
    /// And a class whose feature does not name the free take has none.
    /// </summary>
    [Fact]
    public void Only_a_payable_line_is_free_and_only_by_the_feature()
    {
        static int[] Asked(string charge, int spent, params (string File, Func<string, string> Edit)[] edits)
        {
            var rules = RulesContext.Create(edits.Length == 0 ? ItemFixtures.Repository() : ItemFixtures.RepositoryWith(edits));
            GameState Make(ulong seed)
            {
                var s = Arm(rules, GameState.Create(ClassFixtures.Field, [Vanguard(charge), ToughFoe(2, 2, 1)], seed, hero: H), H, Warhammer);
                return Spent(Second(InFight(s, H, F), F), spent);
            }

            StepResult Act(GameState s) => Use(rules, s, H, F);
            return Offers(Act(Make(SeedWhere(Make, Act, PlainHit))));
        }

        const string PushLine = "\"tags\": [\"position\"], \"payable\": true, \"pushSquares\": [2]";
        var unpayable = Swap("classes/empower.json", PushLine, PushLine.Replace("true", "false", StringComparison.Ordinal));
        Assert.Equal([0, 1, 2], Asked(Empower, 0));
        Assert.Equal([0, 1], Asked(Empower, 0, unpayable));
        Assert.Empty(Asked(Empower, 2, unpayable));
        Assert.Equal([0, 1, 2], Asked(Press, 0, unpayable));

        var loads = Swap("classes/classes.json", ", \"cost.free.momentum\"", "");
        Assert.Equal([0, 1], Asked(Press, 0, loads));
        Assert.Empty(Asked(Press, 2, loads));
    }

    /// <summary>The Momentum is used up at the take, so a cash-in that kills its target raises one event and no end.</summary>
    [Fact]
    public void A_cash_in_that_kills_ends_it_once()
    {
        var r = Answer(R, Hit(Press, F, foe: ToughFoe(2, 2, 1) with { Hp = 1 }).State, Resolution.TakeFree);
        Assert.Null(r.State.FindUnit(F));
        Assert.Equal([new MomentumCashedIn(H, F, Press)], Told(r));
    }

    /// <summary>
    /// A Cleave's hit on the Momentum target may cash it in: the first hit's question offers no free take, the Cleave's does, and a
    /// save cut there goes on to the same end. A Press paid on the first hit has moved the Momentum, so the Cleave's is not free.
    /// </summary>
    [Fact]
    public void A_Cleave_that_hits_the_target_may_cash_in()
    {
        StepResult To(GameState s, int first)
        {
            var r = Attack(s);
            return r.State.Resolution is { Secondary: null } ? Answer(R, r.State, first) : r;
        }

        GameState Make(ulong seed) => Second(Scene(seed, Vanguard(Press), Greataxe, ToughFoe(2, 2, 0), ToughFoe(3, 2, 1)), X);
        var start = Make(SeedWhere(Make, s => To(s, Resolution.Decline), r => r.State.Resolution is { Secondary: not null }));
        Assert.Equal([0, 1], Attack(start).State.Pending!.Options.ToArray());

        var cut = To(start, Resolution.Decline).State;
        Assert.Equal([0, 1, 2], cut.Pending!.Options.ToArray());
        var r = Answer(R, Snapshot.Load(Snapshot.Save(cut)), Resolution.TakeFree);
        Assert.Equal([new MomentumCashedIn(H, X, Press)], Told(r));
        Assert.Equal(X, Assert.Single(r.Events.OfType<ForcedMoved>()).Moved);
        Assert.Null(Held(r.State));
        Assert.Equal(2, Left(r.State));
        Assert.Equal(StateDigest.Of(Answer(R, cut, Resolution.TakeFree).State), StateDigest.Of(r.State));

        Assert.Equal([0, 1], To(start, Resolution.Take).State.Pending!.Options.ToArray());
    }

    /// <summary>A free take in a save is held to the state: to the unit that was hit on load, to Press and Empower on the answer.</summary>
    [Fact]
    public void A_free_take_no_play_could_offer_is_refused()
    {
        static GameState Edited(GameState s, Momentum? held) => Holding(s with { Pending = s.Pending! with { Options = [0, 2] } }, held);

        var asked = Hit(Press, F).State;
        Assert.Equal([0, 2], Snapshot.Load(Snapshot.Save(Edited(asked, new Momentum(F, 1)))).Pending!.Options.ToArray());
        foreach (var held in new[] { null, new Momentum(X, 1) })
        {
            var ex = Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(Snapshot.Save(Edited(asked, held))));
            Assert.Contains("holds no momentum on the unit it hit", ex.Message, StringComparison.Ordinal);
        }

        var hew = Snapshot.Load(Snapshot.Save(Edited(Hit(Hew, F).State, new Momentum(F, 1))));
        Assert.Contains(
            "takes \"ability.vanguard.hew\" free",
            Assert.Throws<InvalidOperationException>(() => Answer(R, hew, Resolution.TakeFree)).Message, StringComparison.Ordinal);
    }
}
