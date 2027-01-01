using Dungeon.Core.Combat;
using Xunit;
using static Dungeon.Core.Tests.ExperienceKit;
using static Dungeon.Core.Tests.TechniqueKit;

namespace Dungeon.Core.Tests;

/// <summary>
/// A state that waits for a level-up (M1-21f Task 6): it saves and loads, and a load refuses a question that the run does not owe
/// and a run that owes one and does not ask.
/// </summary>
public class LevelUpStateTests
{
    private static GameState Waiting(int experience = 270) => Settled(Calm(7, experience)).State;

    private static string Refusal(GameState s) =>
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(Snapshot.Save(s))).Message;

    private static GameState Asking(Func<PendingDecision, PendingDecision> change)
    {
        var s = Waiting();
        return s with { Pending = change(s.Pending!) };
    }

    private static GameState AtLevel(GameState s, int level)
    {
        var hero = s.FindUnit(H)!;
        return s with { Units = s.Units.Replace(hero, hero with { Stats = hero.Stats with { Level = level } }) };
    }

    [Fact]
    public void It_saves_and_loads()
    {
        var s = Waiting();
        string json = Snapshot.Save(s);
        Assert.Contains("\"kind\":\"LevelUp\",\"options\":[0,1,2]", json);
        var loaded = Snapshot.Load(json);
        Assert.Equal(json, Snapshot.Save(loaded));
        Assert.Equal(StateDigest.Of(s), StateDigest.Of(loaded));
        Assert.NotEqual(StateDigest.Of(s), StateDigest.Of(s with { Pending = s.Pending! with { Kind = DecisionKind.Reaction } }));
    }

    public static TheoryData<string, string> Forged => new()
    {
        { "not due", "for a level that its experience gives" },
        { "taken already", "for a level that its experience gives" },
        { "level 3", "for a level that its experience gives" },
        { "in a fight", "out of combat" },
        { "after the end", "out of combat" },
        { "another unit", "a level-up is the hero's" },
        { "no hero", "a level-up is the hero's" },
        { "no class", "for a level that its experience gives" },
        { "another square", "source is the hero's square" },
        { "no options", "no options" },
        { "a gap", "options are 0 and up, each once" },
        { "from one", "options are 0 and up, each once" },
        { "twice", "options are 0 and up, each once" },
        { "a bank", "they are paid at once there" },
    };

    [Theory]
    [MemberData(nameof(Forged))]
    public void A_question_that_is_not_owed_is_refused(string what, string message)
    {
        var s = Waiting();
        var hero = s.FindUnit(H)!;
        var other = ClassFixtures.Created(4, 6, 2);
        GameState forged = what switch
        {
            "not due" => s with { Experience = 269 },
            "taken already" => AtLevel(s, 2),
            "level 3" => AtLevel(s with { Experience = 810 }, 3),
            "in a fight" => s with { Combat = new CombatState([H], 0, 1), TurnId = 1 },
            "after the end" => s with { Ended = new RunEnd(RunEndCause.Victory, null) },
            "another unit" => s with { Units = [hero, other], Pending = s.Pending! with { Unit = other.Id, Source = other.Pos } },
            "no hero" => s with { Hero = null },
            "no class" => s with { Units = [hero with { Class = null }] },
            "another square" => Asking(p => p with { Source = new GridPos(5, 1) }),
            "no options" => Asking(p => p with { Options = [] }),
            "a gap" => Asking(p => p with { Options = [0, 2] }),
            "from one" => Asking(p => p with { Options = [1, 2] }),
            "twice" => Asking(p => p with { Options = [0, 0, 1] }),
            _ => s with { Banked = [new BankedShare(F, 84, 12)] },
        };
        Assert.Contains(message, Refusal(forged), StringComparison.Ordinal);
    }

    /// <summary>
    /// A level that the experience gives is asked about at once, so a run that owes it asks, unless something else waits.
    /// </summary>
    [Fact]
    public void A_level_that_nobody_asks_about_is_refused()
    {
        var s = Waiting() with { Pending = null };
        Assert.Contains("gives unit 1 a level above 1, and no decision asks about it", Refusal(s), StringComparison.Ordinal);

        void Loads(GameState fine) => Assert.Equal(StateDigest.Of(fine), StateDigest.Of(Snapshot.Load(Snapshot.Save(fine))));
        Loads(AtLevel(s, 2));
        Loads(AtLevel(s with { Experience = 0 }, 3));
        Loads(s with { Hero = null });
        Loads(s with { Ended = new RunEnd(RunEndCause.Victory, null) });
        Loads(s with { Combat = new CombatState([H], 0, 1), TurnId = 1 });
        var shrine = Do(Calm(7) with { Map = GridMap.Parse(".......", "..*....", ".......") }, new MoveCommand(H, Direction.E)).State;
        Loads(shrine with { Experience = 270 });
    }
}
