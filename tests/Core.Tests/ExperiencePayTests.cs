using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Xunit;
using static Dungeon.Core.Tests.ExperienceKit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// A foe's share (M1-21f Task 3; ENM 16; D-03 item 3): banked as it dies, whatever kills it, and paid once, at the fight's end or
/// at once out of combat, by the level the hero has then.
/// </summary>
public class ExperiencePayTests
{
    private static readonly PaidShare Paid84 = new(F, 84, 12, 105, 88);
    private static readonly PaidShare Paid16 = new(X, 16, 12, 105, 16);

    // The hero against the two members of a guard post in a room that expects level 1.2, next to it at (2,1) and (2,2).
    private static GameState Post(ulong seed = 7, int hp2 = 60, int experience = 0, Unit? hero = null) =>
        Fight(seed, experience, hero, Worth(2, 2, 1, 84, 12, hp2), Worth(3, 2, 2, 16, 12));

    // The hero's attack on unit 2, Press declined.
    private static StepResult Strike(GameState s) => Landed(K, Use(K, s, H, F));

    // The first scene of `make` in which that attack kills.
    private static GameState Killing(Func<ulong, GameState> make) => make(SeedWhere(make, Strike, r => r.Events.OfType<UnitDied>().Any()));

    /// <summary>
    /// The bank holds the first foe's share while the fight goes on, and the last one's death pays both, before the fight's end.
    /// </summary>
    [Fact]
    public void A_fight_pays_all_its_foes_when_it_ends()
    {
        var first = Strike(Killing(seed => Post(seed, hp2: 1)));
        Assert.DoesNotContain(first.Events, e => e is ExperienceGained);
        Assert.Equal<BankedShare>([new(F, 84, 12)], first.State.Banked);
        Assert.Equal(0, first.State.Experience);

        var s = Slain(first.State, X);
        Assert.Equal<BankedShare>([new(F, 84, 12), new(X, 16, 12)], s.Banked);
        Assert.Equal(first.State.Rng, s.Rng);
        var (events, next) = CombatEnd.EndIfWon(K, s);
        Assert.Collection(
            events,
            e => Assert.Equal(new TurnEnded(H), e),
            e => Assert.Equal((104, true), (((ExperienceGained)e).Total, ((ExperienceGained)e).Shares.SequenceEqual([Paid84, Paid16]))),
            e => Assert.Equal(new CombatEnded(CombatEndReason.Win), e));
        Assert.Equal((104, 0), (next.Experience, next.Banked.Length));

        // Nothing is left to pay a second time.
        Assert.Empty(CombatEnd.EndIfWon(K, next).Events);
        Assert.Empty(Do(next, new MoveCommand(H, Direction.W)).Events.OfType<ExperienceGained>());
    }

    /// <summary>The bank is sorted by unit, and so is the payment, whatever the order of the deaths.</summary>
    [Fact]
    public void The_order_of_the_deaths_does_not_matter()
    {
        var s = Slain(Slain(Post(), X), F);
        Assert.Equal<BankedShare>([new(F, 84, 12), new(X, 16, 12)], s.Banked);
        Assert.Equal([Paid84, Paid16], PaidIn(CombatEnd.EndIfWon(K, s).Events));
    }

    /// <summary>The rank changes nothing: a minion pays its share, and so do an elite and a boss.</summary>
    [Theory]
    [InlineData(UnitRank.Minion)]
    [InlineData(UnitRank.Elite)]
    [InlineData(UnitRank.Boss)]
    public void Every_rank_pays(UnitRank rank)
    {
        var s = Slain(Fight(7, foes: Worth(2, 2, 1, 84, 12) with { Rank = rank }), F);
        Assert.Equal([Paid84], PaidIn(CombatEnd.EndIfWon(K, s).Events));
    }

    /// <summary>A fight that begins in the tick in which a foe died keeps the bank, and its end pays it.</summary>
    [Fact]
    public void A_fight_that_begins_keeps_the_bank()
    {
        var s = Calm(7, foes: Worth(3, 5, 1, 16, 12)) with { Banked = [new BankedShare(F, 84, 12)] };
        var fight = Turns.BeginCombat(K, s).Next;
        Assert.Equal<BankedShare>([new(F, 84, 12)], fight.Banked);
        Assert.Equal([Paid84, Paid16], PaidIn(CombatEnd.EndIfWon(K, Slain(fight, X)).Events));
    }

    public static TheoryData<string> Deaths => ["attack", "opportunity attack", "collision", "tick", "trigger on a turn start", "opener"];

    /// <summary>Each way a foe dies in M1 pays its share once. <paramref name="way"/> is the last foe's.</summary>
    [Theory]
    [MemberData(nameof(Deaths))]
    public void Every_death_pays_once(string way)
    {
        Unit foe = Worth(2, 2, 1, 84, 12, hp: 1);
        List<GameEvent> events = [];
        GameState Did(StepResult r)
        {
            events.AddRange(r.Events);
            return r.State;
        }

        GameState s;
        switch (way)
        {
            case "attack":
                s = Did(Strike(Killing(seed => Fight(seed, foes: foe))));
                break;
            case "opener":
                s = Did(Strike(Killing(seed => Calm(seed, foes: foe))));
                break;
            case "opportunity attack":
                GameState Leaving(ulong seed) => Do(Fight(seed, foes: foe), new EndTurnCommand(H)).State;
                StepResult Leaves(GameState before) => Engine.Apply(before, new MoveCommand(F, Direction.E), K);
                s = Did(Leaves(Leaving(SeedWhere(Leaving, Leaves, r => r.Events.OfType<UnitDied>().Any()))));
                Assert.Contains(events, e => e is OpportunityAttacked);
                break;
            case "tick":
                s = Did(Do(Hold(Fight(7, foes: foe), F, RestFixtures.Bleeding, 1), new EndTurnCommand(H)));
                break;
            case "trigger on a turn start":
                s = Did(Do(Hold(Give(Fight(7, foes: [foe]), F, Slay2), F, Window), new EndTurnCommand(H)));
                break;
            default:
                Assert.Equal("collision", way);
                s = CollidedToDeath(Did);
                Assert.Single(events.OfType<Collided>());
                Assert.Equal([X, F], events.OfType<UnitDied>().Select(d => d.Unit).OrderByDescending(u => u.Value));
                break;
        }

        Assert.Contains(events, e => e is UnitDied { Unit.Value: 2 });
        Assert.Equal(way == "collision" ? [Paid84, Paid16] : [Paid84], PaidIn(events));
        Assert.Single(events.OfType<ExperienceGained>());
        Assert.Equal(new CombatEnded(CombatEndReason.Win), events[^1]);
        Assert.Equal((way == "collision" ? 104 : 88, 0), (s.Experience, s.Banked.Length));
    }

    // Press pushes unit 2 into unit 3, and the collision kills both: their HP is what the same hit does to tough ones.
    private static GameState CollidedToDeath(Func<StepResult, GameState> did)
    {
        GameState Make(ulong seed, int hp2, int hp3) => Fight(seed, foes: [Worth(2, 2, 1, 84, 12, hp2), Worth(3, 3, 1, 16, 12, hp3)]);
        StepResult Pressed(GameState s)
        {
            var r = Use(K, s, H, F);
            return r.State.Pending is { } pending
                ? Engine.Apply(r.State, new AnswerDecisionCommand(pending.Id, pending.Options.IndexOf(Resolution.Take)), K)
                : r;
        }

        ulong seed = SeedWhere(n => Make(n, 60, 60), Pressed, r => r.Events.Any(e => e is Collided));
        var tough = Pressed(Make(seed, 60, 60)).State;
        return did(Pressed(Make(seed, 60 - tough.FindUnit(F)!.Hp, 60 - tough.FindUnit(X)!.Hp)));
    }

    /// <summary>One level counts for all the shares of a payment, also where the first of them would raise it.</summary>
    [Theory]
    [InlineData(0, 1, 104)]
    [InlineData(260, 1, 104)]
    [InlineData(300, 2, 79)]
    public void One_level_scales_them_all(int experience, int level, int total)
    {
        var s = Slain(Slain(Post(experience: experience, hero: ClassFixtures.Levelled(1, 1, 1, level)), F), X);
        var (events, next) = CombatEnd.EndIfWon(K, s);
        Assert.Equal(total, Assert.Single(events.OfType<ExperienceGained>()).Total);
        Assert.Equal(experience + total, next.Experience);
    }

    /// <summary>A foe with no share leaves no trace, and a fight of such foes ends as it always has.</summary>
    [Fact]
    public void No_share_no_event()
    {
        var s = Slain(Fight(7, foes: ToughFoe(2, 2, 1)), F);
        Assert.Empty(s.Banked);
        var (events, next) = CombatEnd.EndIfWon(K, s);
        Assert.Equal<GameEvent>([new TurnEnded(H), new CombatEnded(CombatEndReason.Win)], events);
        Assert.Equal(0, next.Experience);
    }

    /// <summary>Only a unit that is still in the state can be banked.</summary>
    [Fact]
    public void An_unknown_unit_is_not_banked() =>
        Assert.Throws<ArgumentException>(() => ExperienceBank.Bank(Calm(7), F));

    /// <summary>A share of 0, which a cheap member of a dear group may have, is told and pays nothing.</summary>
    [Fact]
    public void A_share_of_nothing_is_told()
    {
        var (events, next) = CombatEnd.EndIfWon(K, Slain(Fight(7, foes: Worth(2, 2, 1, 0, 12)), F));
        Assert.Equal([new PaidShare(F, 0, 12, 105, 0)], PaidIn(events));
        Assert.Equal(0, next.Experience);
    }

    /// <summary>
    /// The hero that dies with the last foe is paid nothing: the run has ended (DH 20.5). Its bank stays, and the state saves and
    /// loads.
    /// </summary>
    [Fact]
    public void A_hero_that_dies_is_not_paid()
    {
        var s = Hold(Give(Fight(7, foes: Worth(2, 2, 1, 84, 12)), F, SlayFoeThenHero), F, Window);
        var r = Do(s, new EndTurnCommand(H));
        Assert.Contains(r.Events, e => e is UnitDied);
        Assert.IsType<RunEnded>(r.Events[^1]);
        Assert.DoesNotContain(r.Events, e => e is ExperienceGained or CombatEnded);
        Assert.Equal((0, 1), (r.State.Experience, r.State.Banked.Length));
        Assert.Equal(StateDigest.Of(r.State), StateDigest.Of(Snapshot.Load(Snapshot.Save(r.State))));
    }

    /// <summary>
    /// Out of combat the share is paid in the same command, in a tick of a move as in a rest's, and nothing waits for a fight.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Out_of_combat_it_is_paid_at_once(bool rest)
    {
        var s = Hold(Give(Calm(7, foes: Worth(2, 6, 2, 84, 12)), H, Slay2), H, Window) with { Supply = 1 };

        // The foe sees the hero: the move starts no fight all the same, and the rest needs a wall.
        Assert.Equal(CommandError.HostileAware, Rests.Check(s));
        var r = Do(rest ? Walled(s) : s, rest ? new ShortRestCommand() : new MoveCommand(H, Direction.W));
        Assert.Equal([Paid84], PaidIn(r.Events));
        Assert.DoesNotContain(r.Events, e => e is CombatStarted or CombatEnded);
        Assert.Equal((88, 0), (r.State.Experience, r.State.Banked.Length));
        Assert.Equal(rest, r.Events.Any(e => e is RestCompleted));
    }

    // `s` with a wall that hides unit 2.
    private static GameState Walled(GameState s) => s with { Map = GridMap.Parse(".....#.", ".....#.", ".....#.") };

    /// <summary>A bank that a pending decision holds up is paid with the answer.</summary>
    [Fact]
    public void A_bank_behind_a_shrine_is_paid_with_its_answer()
    {
        var s = Calm(7) with { Map = GridMap.Parse(".......", "..*....", ".......") };
        var asked = Do(s, new MoveCommand(H, Direction.E)).State with { Banked = [new BankedShare(F, 84, 12)] };
        var r = Do(asked, new AnswerDecisionCommand(asked.Pending!.Id, 0));
        Assert.Equal([Paid84], PaidIn(r.Events));
        Assert.Equal(88, r.State.Experience);
    }

    /// <summary>A state without a hero, as many older tests have, pays nobody, and its bank does not stay.</summary>
    [Fact]
    public void Without_a_hero_nobody_is_paid()
    {
        var (events, next) = CombatEnd.EndIfWon(K, Slain(Fight(7, foes: Worth(2, 2, 1, 84, 12)) with { Hero = null }, F));
        Assert.DoesNotContain(events, e => e is ExperienceGained);
        Assert.Equal((0, 0), (next.Experience, next.Banked.Length));
    }

    /// <summary>A hero without a class is paid too: its level scales the share, and no level comes of it.</summary>
    [Fact]
    public void A_hero_without_a_class_is_paid()
    {
        var hero = Fixtures.U(1, 1, 1);
        var (_, next) = CombatEnd.EndIfWon(K, Slain(Fight(7, 700, hero, Worth(2, 2, 1, 84, 12)), F));
        Assert.Equal((788, 1), (next.Experience, next.FindUnit(H)!.Stats.Level));
    }
}
