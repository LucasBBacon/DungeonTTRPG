using Dungeon.Core.AbilityModel;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// Experience and level-ups in whole runs (M1-21f Task 8), on shipped content with the hero its class makes, foes worth a share and
/// whatever answers: each foe is paid once, by a table kept here; the levels follow; the log replays; and a save cut anywhere, at
/// each card too, goes on to the same end.
/// </summary>
public class LevelUpReplayTests
{
    private static readonly RulesContext Shipped = ClassFixtures.Rules;

    // The percentage of a share for a hero of level 1, 2 and 3, by hand from ENM 16: 25 a level of difference, a half rounded up.
    private static readonly SortedDictionary<int, int[]> Percents = new()
    {
        [12] = [105, 80, 55], [17] = [118, 93, 68], [22] = [130, 105, 80], [27] = [143, 118, 93],
    };

    private static readonly string[] Talents = ["talent.vanguard.drive_through", "talent.vanguard.pivot", "talent.vanguard.grim_resolve"];

    // The hero in the first room of a run.
    private static GameState Start(ulong seed, int experience = 0) =>
        Room(
            Arm(Shipped, GameState.Create(ClassFixtures.Field, [ClassFixtures.Created(1, 1, 1)], seed, hero: H), H, Greataxe)
                with { Experience = experience },
            seed,
            0);

    // `s` with two new foes, whose HP, place and worth the seed gives: the next room of the run, as no map has one yet.
    private static GameState Room(GameState s, ulong seed, int room)
    {
        var random = new Random((int)seed + (1000 * room));
        int[] tenths = [.. Percents.Keys];
        int column = s.FindUnit(H)!.Pos.X < 3 ? 5 : 0;
        Unit Foe(int id, int y) => ToughFoe(id, column + random.Next(2), y) with
        {
            Hp = random.Next(3, 16), Share = new ExperienceShare(random.Next(20, 101), tenths[random.Next(4)]),
        };
        return s with { Units = [.. s.Units, Foe((2 * room) + 2, 0), Foe((2 * room) + 3, 2)] };
    }

    private sealed record Played(List<Command> Commands, List<GameEvent> Events, GameState Final);

    // The hero goes to the nearest foe and attacks it, out of combat first; the foes end their turns. Every question is answered at
    // random. It ends when no foe and no question is left. `look` sees each command with the state before it and its result.
    private static Played Play(GameState s, ulong seed, Action<GameState, StepResult>? look = null)
    {
        var random = new Random((int)seed + 5000);
        var (commands, events) = (new List<Command>(), new List<GameEvent>());
        bool Do(Command command)
        {
            if (Engine.Apply(s, command, Shipped) is not { Ok: true } r)
            {
                return false;
            }

            look?.Invoke(s, r);
            commands.Add(command);
            events.AddRange(r.Events);
            s = r.State;
            return true;
        }

        while (s.Pending is not null || s.Units.Length > 1)
        {
            Assert.True(commands.Count < 300, $"seed {seed}: the run does not end");
            if (s.Pending is { } pending)
            {
                Assert.True(Do(new AnswerDecisionCommand(pending.Id, random.Next(pending.Options.Length))));
                continue;
            }

            if (s.Combat is { } combat && combat.CurrentUnit != H)
            {
                Assert.True(Do(new EndTurnCommand(combat.CurrentUnit)));
                continue;
            }

            var at = s.FindUnit(H)!.Pos;
            var foe = s.Units.Where(u => u.Id != H).MinBy(u => Math.Max(Math.Abs(u.Pos.X - at.X), Math.Abs(u.Pos.Y - at.Y)))!;
            Direction[] ways = foe.Pos.X > at.X ? [Direction.E, Direction.N, Direction.S] : [Direction.W, Direction.N, Direction.S];
            if (!Do(new UseAbilityCommand(H, "act.attack", new UnitsTarget([foe.Id]))) && !ways.Any(way => Do(new MoveCommand(H, way))))
            {
                Assert.True(Do(new EndTurnCommand(H)));
            }
        }

        return new Played(commands, events, s);
    }

    /// <summary>
    /// Over 30 runs of eight rooms: every foe that died is paid once, by the level the hero has as the payment comes, and nobody
    /// else; the total is the sum; a level-up is asked about exactly when one is owed out of combat, never in a fight; its answer
    /// draws nothing; and every state loads as it was saved. The runs meet every entry of <see cref="Percents"/>.
    /// </summary>
    [Fact]
    public void Every_foe_is_paid_once_and_the_levels_follow()
    {
        var (cards, atThree, late) = (0, 0, 0);
        var met = new SortedSet<(int Tenths, int Level)>();
        for (ulong seed = 1; seed <= 30; seed++)
        {
            string at = $"seed {seed}";
            var worth = new Dictionary<UnitId, ExperienceShare>();
            var (dead, paid) = (new List<UnitId>(), new List<UnitId>());
            var (sum, level) = (0, 1);
            void Look(GameState before, StepResult r)
            {
                foreach (var e in r.Events)
                {
                    switch (e)
                    {
                        case UnitDied died:
                            dead.Add(died.Unit);
                            break;
                        case ExperienceGained gained:
                            late += level > 1 ? 1 : 0;
                            foreach (var share in gained.Shares)
                            {
                                int percent = Percents[worth[share.Member].ExpectedTenths][level - 1];
                                Assert.Equal((worth[share.Member].Nominal, percent), (share.Nominal, share.Percent));
                                Assert.InRange((share.Nominal * percent) - (share.Paid * 100), 0, 99);
                                paid.Add(share.Member);
                                met.Add((worth[share.Member].ExpectedTenths, level));
                            }

                            Assert.Equal(gained.Shares.Sum(x => x.Paid), gained.Total);
                            sum += gained.Total;
                            break;
                        case LevelGained gained:
                            Assert.Equal(++level, gained.Level);
                            Assert.Equal(before.Rng, r.State.Rng);
                            cards++;
                            break;
                    }
                }

                var s = r.State;
                Assert.True((sum, level) == (s.Experience, s.FindUnit(H)!.Stats.Level), at);
                int reached = sum >= 540 ? 3 : sum >= 270 ? 2 : 1;
                bool owed = s.Combat is null && level < reached;
                Assert.True(owed == s.Pending is { Kind: DecisionKind.LevelUp }, $"{at}: {sum} at level {level}, pending {s.Pending}");
                if (s.Combat is null)
                {
                    Assert.True(dead.OrderBy(u => u.Value).SequenceEqual(paid.OrderBy(u => u.Value)), $"{at}: {dead.Count} dead, {paid.Count} paid");
                }

                Assert.Equal(StateDigest.Bytes(s), StateDigest.Bytes(Snapshot.Load(Snapshot.Save(s))));
            }

            var run = Start(seed);
            for (int room = 1; room <= 8; room++)
            {
                foreach (var foe in run.Units.Where(u => u.Id != H))
                {
                    worth[foe.Id] = foe.Share!;
                }

                run = Play(run, seed + (ulong)room, Look).Final;
                run = room == 8 ? run : Room(run, seed, room);
            }

            Assert.Equal(16, paid.Distinct().Count());
            Assert.Equal(16, paid.Count);
            atThree += run.FindUnit(H)!.Stats.Level == 3 ? 1 : 0;
        }

        Assert.True(cards > 50 && atThree > 25 && late > 100, $"{cards} cards, {atThree} at level 3, {late} fights paid above level 1");
        Assert.Equal(from tenths in Percents.Keys from level in new[] { 1, 2, 3 } select (tenths, level), met);
    }

    /// <summary>
    /// A fight that gives both level-ups: its log, written to text and read back, replays to the same bytes, and so does the run
    /// saved and loaded before any one of its commands, each card's answer among them. So does a run that starts at the first card
    /// after the Forecourt Top-up, which no command sets off before M1-35: both answers, then a fight won with the flag set. Some
    /// of the saves hold a share in the bank.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_run_with_level_ups_replays_and_survives_a_save_at_every_command(bool toppedUp)
    {
        const ulong seed = 1;
        var start = Start(seed);
        start = start with { Units = [.. start.Units.Select(u => u.Share is null ? u : u with { Share = new ExperienceShare(200, 27) })] };
        start = toppedUp ? Engine.Apply(ForecourtTopUp.Apply(start).Next, new MoveCommand(H, Direction.W), Shipped).State : start;
        Assert.Equal(toppedUp, start.Pending is { Kind: DecisionKind.LevelUp });
        var played = Play(start, seed);
        string text = new CommandLog(seed, [.. played.Commands]).Save();
        var log = CommandLog.Load(text);
        Assert.Equal(text, log.Save());
        Assert.Equal(StateDigest.Bytes(played.Final), StateDigest.Bytes(Replay.Run(Snapshot.Load(Snapshot.Save(start)), log.Commands, Shipped)));

        Assert.Single(played.Events.OfType<ExperienceGained>());
        Assert.Equal((toppedUp, 3), (played.Final.AntechamberCatchUpApplied, played.Final.FindUnit(H)!.Stats.Level));
        var (cards, banked) = (0, 0);
        for (int cut = 0; cut < played.Commands.Count; cut++)
        {
            var (s, events) = (start, new List<GameEvent>());
            for (int i = 0; i < played.Commands.Count; i++)
            {
                if (i == cut)
                {
                    cards += s.Pending is { Kind: DecisionKind.LevelUp } ? 1 : 0;
                    banked += s.Banked.IsEmpty ? 0 : 1;
                    s = Snapshot.Load(Snapshot.Save(s));
                }

                var r = Engine.Apply(s, played.Commands[i], Shipped);
                Assert.True(r.Ok, $"cut {cut}, command {i}: {r.Error}");
                events.AddRange(r.Events);
                s = r.State;
            }

            Assert.Equal(HeroReplayTests.Canon(played.Events), HeroReplayTests.Canon(events));
            Assert.Equal(StateDigest.Bytes(played.Final), StateDigest.Bytes(s));
        }

        Assert.Equal(2, cards);
        Assert.True(banked > 0, "no save holds a share in the bank");
    }

    /// <summary>The pick is in the state and the digest: the three answers to the level-2 card give three different states.</summary>
    [Fact]
    public void Each_talent_gives_its_own_state()
    {
        var s = Engine.Apply(Start(1, 270), new MoveCommand(H, Direction.E), Shipped).State;
        var after = Talents.Select((_, i) => Engine.Apply(s, new AnswerDecisionCommand(s.Pending!.Id, i), Shipped).State).ToList();
        Assert.Equal(Talents, after.Select(next => Assert.Single(next.FindUnit(H)!.Class!.Talents)));
        Assert.Equal(3, after.Select(StateDigest.Of).Distinct().Count());
        Assert.All(after, next => Assert.Equal(31, HitPoints.Max(Shipped, next, H)));
    }
}
