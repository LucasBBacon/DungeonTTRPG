using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;
using static Dungeon.Core.Tests.MomentumKit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-20f Task 3 (VG 6.7, "Set", "Paying again"): a hit with a Technique paid on Press or Empower, on the hero's own turn, gives
/// it Momentum against the target; nothing else does.
/// </summary>
public class MomentumSetTests
{
    private static readonly Momentum OnFoe = new(F, Momentum.Fresh);

    private static StepResult Hit(string weapon, params string[] charges) =>
        Attack(Hitting(seed => Scene(seed, Vanguard(charges), weapon)));

    // The hero has just taken `charge` on a hit with `weapon`.
    private static StepResult Took(string charge, string weapon = Longsword) => Landed(R, Hit(weapon, charge), charge);

    [Fact]
    public void A_paid_Press_gives_Momentum_against_the_target()
    {
        var r = Took(Press);
        Assert.Equal(OnFoe, Held(r.State));
        Assert.Equal([new MomentumGained(H, F)], Told(r));
        Assert.Equal(1, Left(r.State));

        // After what the hit does to its target, before the attack is over.
        Assert.Equal(
            [typeof(AbilityCostPaid), typeof(DamageRolled), typeof(DamageDealt), typeof(UnitMoved), typeof(ForcedMoved), typeof(MomentumGained), typeof(AbilityResolved)],
            Types(r)[Array.LastIndexOf(Types(r), typeof(AbilityCostPaid))..]);
    }

    [Fact]
    public void A_paid_Empower_gives_it_after_its_line()
    {
        var r = Took(Empower, Warhammer);
        Assert.Equal(OnFoe, Held(r.State));
        Assert.Equal(typeof(MomentumGained), Types(r)[Array.IndexOf(Types(r), typeof(EmpowerApplied)) + 1]);
    }

    /// <summary>Neither Hew, nor a charge that is no option of the class though it pushes as Press does, nor a declined hit.</summary>
    [Theory]
    [InlineData(Hew, true)]
    [InlineData("test.onhit.fire", true)]
    [InlineData("test.onhit.push", true)]
    [InlineData(Press, false)]
    public void Nothing_else_gives_it(string charge, bool take)
    {
        var asked = Hit(Longsword, charge);
        Assert.Equal(charge, Offered(asked));
        var r = Landed(R, asked, take ? [charge] : []);
        Assert.Equal(take ? 1 : 2, Left(r.State));
        Assert.Null(Held(r.State));
        Assert.Empty(Told(r));
    }

    /// <summary>A Technique on a target it kills leaves nothing to hold Momentum against, and what was held on another stays.</summary>
    [Fact]
    public void A_target_that_falls_gives_none_and_leaves_what_was_held()
    {
        var on3 = new Momentum(X, 1);
        GameState Make(ulong seed) => Holding(
            Scene(seed, Vanguard(Press), foe: ToughFoe(2, 2, 1) with { Hp = 1 }, third: ToughFoe(3, 5, 1)) is var s
                ? s with { Combat = s.Combat! with { Round = 2 } } : s, on3);
        var r = Landed(R, Attack(Hitting(Make)), Press);
        Assert.Null(r.State.FindUnit(F));
        Assert.Equal(1, Left(r.State));
        Assert.Equal(on3, Held(r.State));
        Assert.Empty(Told(r));
    }

    /// <summary>
    /// The same on a Cleave's hit: a Press paid on it that kills its unit is spent for nothing, and the Momentum held on the unit
    /// the first hit struck stays. It is neither replaced nor ended, so no Momentum event is raised.
    /// </summary>
    [Fact]
    public void A_Cleaves_paid_hit_that_kills_gives_none_and_leaves_what_was_held()
    {
        var onFoe = new Momentum(F, 1);
        GameState Make(ulong seed)
        {
            var s = Scene(seed, Vanguard(Press), Greataxe, ToughFoe(2, 2, 0), ToughFoe(3, 2, 1) with { Hp = 1 });
            return Holding(s with { Combat = s.Combat! with { Round = 2 } }, onFoe);
        }

        StepResult Declined(GameState s)
        {
            var hit = Attack(s);
            return hit.State.Resolution is { Secondary: null } ? Answer(R, hit.State, Resolution.Decline) : hit;
        }

        var cut = Declined(Make(SeedWhere(Make, Declined, r => r.State.Resolution is { Secondary: not null })));
        Assert.Equal((X, onFoe), (cut.State.Resolution!.Secondary!.Value, Held(cut.State)));
        var r = Answered(R, cut with { Events = [] }, (Press, Resolution.Take));
        Assert.Contains(r.Events, e => e is UnitDied { Unit: var dead } && dead == X);
        Assert.Null(r.State.FindUnit(X));
        Assert.Equal([Press], Paid(r));
        Assert.Equal(1, Left(r.State));
        Assert.Equal(onFoe, Held(r.State));
        Assert.Empty(Told(r));
    }

    /// <summary>It is one: a new one replaces the old, on the same target with both turn ends left again.</summary>
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void A_new_one_replaces_the_old(int old)
    {
        GameState Make(ulong seed)
        {
            var s = Scene(seed, Vanguard(Press), third: ToughFoe(3, 5, 1));
            return Holding(s with { Combat = s.Combat! with { Round = 2 } }, new Momentum(new UnitId(old), 1));
        }

        var r = Landed(R, Attack(Hitting(Make)), Press);
        Assert.Equal(OnFoe, Held(r.State));
        Assert.Equal([new MomentumGained(H, F)], Told(r));
    }

    /// <summary>Off the hero's turn the policy pays for Press on its opportunity attack, and that gives nothing.</summary>
    [Fact]
    public void A_reaction_attack_gives_none()
    {
        GameState Make(ulong seed) => InFight(Scene(seed, Vanguard(Press) with { OffTurnOnHit = OnHitPolicy.Always }), F, H);
        static StepResult Leave(GameState s) => Step(R, s, F, Direction.E);
        var r = Leave(Make(SeedWhere(Make, Leave, PlainHit)));
        Assert.Equal([Press], Paid(r));
        Assert.Null(Held(r.State));
        Assert.Empty(Told(r));
    }

    /// <summary>
    /// The strike that opens the fight is the hero's own, part of its round-1 turn: the Momentum keeps both turn ends until that
    /// turn is over, and the state between, with the opener's mark while a foe acts first, loads.
    /// </summary>
    [Fact]
    public void An_openers_strike_gives_it_for_the_round_one_turn_and_the_next()
    {
        // A seed on which the foe acts first, so the opener waits for its round-1 turn with its mark and both turn ends.
        static GameState Make(ulong seed) => Scene(seed, Vanguard(Press)) with { Combat = null };
        var r = Landed(R, Attack(Hitting(Make, hit => PlainHit(hit) && hit.State.Combat is { } fight && fight.CurrentUnit != H)), Press);
        Assert.Equal(OnFoe, Held(r.State));
        var s = r.State;
        Assert.NotNull(s.FindUnit(H)!.Opener);
        Assert.NotEqual(H, s.Combat!.CurrentUnit);
        var seen = new List<(long Round, int? Left)>();
        for (int ends = 0; Held(s) is not null; ends++)
        {
            Assert.True(ends < 8, "the Momentum never ends");
            Assert.Equal(StateDigest.Of(s), StateDigest.Of(Snapshot.Load(Snapshot.Save(s))));
            bool own = s.Combat!.CurrentUnit == H;
            long round = s.Combat.Round;
            var next = Engine.Apply(s, new EndTurnCommand(s.Combat.CurrentUnit), R);
            Assert.True(next.Ok, next.Error.ToString());
            s = next.State;
            if (own)
            {
                seen.Add((round, Held(s)?.TurnEndsLeft));
            }
        }

        Assert.Equal([(1, 1), (2, null)], seen);
    }

    /// <summary>
    /// A Cleave's own hit is a hit of its own: a Press paid on it gives Momentum against the unit it hit, in place of the one the
    /// first hit gave; declined, the first one stays, and it is already in a save cut at the Cleave's question (critic B1).
    /// </summary>
    [Fact]
    public void Each_hit_of_a_Cleave_gives_its_own()
    {
        StepResult Act(GameState s)
        {
            var r = Attack(s);
            return r.State.Resolution is { Secondary: null } ? Answer(R, r.State, Resolution.Take) : r;
        }

        GameState Make(ulong seed) => Scene(seed, Vanguard(Press), Greataxe, ToughFoe(2, 2, 0), ToughFoe(3, 2, 1));
        var cut = Act(Make(SeedWhere(Make, Act, r => r.State.Resolution is { Secondary: not null })));
        Assert.Equal([new MomentumGained(H, F)], Told(cut));
        var loaded = Snapshot.Load(Snapshot.Save(cut.State));
        Assert.Equal(OnFoe, Held(loaded));

        Assert.Equal(OnFoe, Held(Answered(R, new StepResult(loaded, [], default), (Press, Resolution.Decline)).State));
        var both = Answered(R, new StepResult(loaded, [], default), (Press, Resolution.Take));
        Assert.Equal(new Momentum(X, Momentum.Fresh), Held(both.State));
        Assert.Equal([new MomentumGained(H, X)], Told(both));

        // The opener's strike: before round 1 no unit holds the turn, and the cut at the Cleave's question loads with the Momentum.
        GameState Opening(ulong seed) => Make(seed) with { Combat = null };
        var opened = Act(Opening(SeedWhere(Opening, Act, r => r.State.Resolution is { Secondary: not null }))).State;
        Assert.True(opened.Combat!.BeforeRound1);
        Assert.Equal(OnFoe, Held(Snapshot.Load(Snapshot.Save(opened))));
    }

    /// <summary>
    /// No play pays a charge outside a fight or after the run, so the rule is asked directly: there it gives nothing, since no
    /// state may hold Momentum outside a fight, and an ended run changes no more.
    /// </summary>
    [Fact]
    public void It_is_given_only_in_a_fight_of_a_run_that_goes_on()
    {
        static (GameState Next, int Events) Set(GameState s, ChargePayer? payer = ChargePayer.Paid)
        {
            var events = ImmutableArray.CreateBuilder<GameEvent>();
            return (MomentumRules.Set(R, s, H, F, R.Ability(Press), payer, events), events.Count);
        }

        var fight = Scene(1, Vanguard(Press));
        var (given, told) = Set(fight);
        Assert.Equal((OnFoe, 1), (Held(given), told));

        // Nor does one that something else paid for (VG 6.7: "never a free effect"), or a hit that names no payer.
        Assert.Equal((fight, 0), Set(fight, ChargePayer.Momentum));
        Assert.Equal((fight, 0), Set(fight, null));
        foreach (var s in new[] { fight with { Combat = null }, fight with { Ended = new RunEnd(RunEndCause.Victory, null) } })
        {
            var (next, none) = Set(s);
            Assert.Same(s, next);
            Assert.Equal(0, none);
        }
    }

    /// <summary>The class gives it, by the kind that its feature names and from the feature's level.</summary>
    [Fact]
    public void Only_a_class_with_the_feature_has_it()
    {
        static Momentum? After(int level, params (string From, string To)[] edits)
        {
            var rules = RulesContext.Create(
                edits.Length == 0
                    ? ItemFixtures.Repository()
                    : ItemFixtures.RepositoryWith([.. edits.Select(e => Swap("classes/classes.json", e.From, e.To))]));
            GameState Make(ulong seed)
            {
                var hero = Vanguard(Press);
                hero = hero with { Stats = hero.Stats with { Level = level } };
                return InFight(Arm(rules, GameState.Create(ClassFixtures.Field, [hero, ToughFoe(2, 2, 1)], seed, hero: H), H, Longsword), H, F);
            }

            StepResult Act(GameState s) => Use(rules, s, H, F);
            var r = Landed(rules, Act(Make(SeedWhere(Make, Act, PlainHit))), Press);
            Assert.Equal(["act.attack", Press], Paid(r));
            return Held(r.State);
        }

        const string Feature = "\"id\": \"feature.vanguard.momentum\", \"level\": ";
        Assert.Equal(OnFoe, After(1));
        Assert.Null(After(1, (Feature + "1", Feature + "2")));
        Assert.Equal(OnFoe, After(2, (Feature + "1", Feature + "2")));
        Assert.Null(After(1, ("\"momentum.load\", ", "")));

        // And the option is Momentum's by being a core one: the same Press as an option of another category is not.
        const string Core = "\"ability\": \"ability.vanguard.press\", \"subject\": \"hitTarget\", \"trigger\": \"onHit\", \"rankCategory\": \"core\"";
        var other = RulesContext.Create(
            ItemFixtures.RepositoryWith(Swap("classes/options.json", Core, Core.Replace("\"core\"", "\"other\"", StringComparison.Ordinal))));
        Assert.True(R.IsMomentumOption(Press) && other.IsMomentumOption(Empower));
        Assert.False(other.IsMomentumOption(Press));
    }
}
