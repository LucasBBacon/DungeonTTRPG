using System.Collections.Immutable;
using Dungeon.Core.Combat;
using Xunit;
using static Dungeon.Core.Tests.Fixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// What a run holds of experience (M1-21f Task 2, save version 33; ENM 16, RS 9.4): a foe's share, the total, the shares not yet
/// paid and the Forecourt's flag: the shape, the save and load checks and the digest. The states are built by hand.
/// </summary>
public class ExperienceStateTests
{
    private static readonly UnitId Foe = new(5);

    // The hero and a foe worth 84 of a group whose room expects level 1.2, out of combat.
    private static GameState Calm(ExperienceShare? share = null) =>
        GameState.Create(
            GridMap.Parse("....."),
            [U(1, 0, 0), new Unit(Foe, new GridPos(4, 0), Faction.Enemy, [], EnemyStats, 12, Share: share ?? new ExperienceShare(84, 12))],
            7,
            hero: Hero);

    private static GameState Fight() => Calm() with { Combat = new CombatState([Hero, Foe], 0, 1), TurnId = 1 };

    // In the fight, with 300 experience and two foes dead.
    private static GameState Banked() =>
        Fight() with { Experience = 300, Banked = [new BankedShare(new UnitId(2), 16, 12), new BankedShare(new UnitId(3), 0, 120)] };

    private static string Refusal(GameState s) =>
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(Snapshot.Save(s))).Message;

    private static void Loads(GameState s)
    {
        string json = Snapshot.Save(s);
        var loaded = Snapshot.Load(json);
        Assert.Equal(json, Snapshot.Save(loaded));
        Assert.Equal(StateDigest.Of(s), StateDigest.Of(loaded));
    }

    [Fact]
    public void A_new_run_has_none()
    {
        var s = GameState.Create(GridMap.Parse("..."), [U(1, 0, 0)], 7, hero: Hero);
        Assert.Equal((0, 0, false), (s.Experience, s.Banked.Length, s.AntechamberCatchUpApplied));
        Assert.Null(s.FindUnit(Hero)!.Share);
        Assert.False((s with { Banked = default }).Banked.IsDefault);
        string json = Snapshot.Save(s);
        Assert.EndsWith(",\"rested\":null,\"experience\":0,\"banked\":[],\"antechamberCatchUpApplied\":false}", json);
        Assert.Contains(",\"momentum\":null,\"share\":null}", json);
    }

    [Fact]
    public void Each_field_round_trips()
    {
        var s = Banked() with { Experience = 560, AntechamberCatchUpApplied = true };
        Loads(s);
        string json = Snapshot.Save(s);
        Assert.Contains(",\"share\":{\"nominal\":84,\"expectedTenths\":12}}", json);
        Assert.EndsWith(
            ",\"experience\":560,\"banked\":[{\"member\":2,\"nominal\":16,\"expectedTenths\":12},"
            + "{\"member\":3,\"nominal\":0,\"expectedTenths\":120}],\"antechamberCatchUpApplied\":true}",
            json);
        var loaded = Snapshot.Load(json);
        Assert.Equal(new ExperienceShare(84, 12), loaded.FindUnit(Foe)!.Share);
        Assert.Equal<BankedShare>([new(new UnitId(2), 16, 12), new(new UnitId(3), 0, 120)], loaded.Banked);
    }

    /// <summary>Every field tells two states apart.</summary>
    [Fact]
    public void Each_field_reaches_the_digest()
    {
        var s = Banked() with { Experience = 560 };
        GameState Worth(ExperienceShare? share) => s with { Units = s.Units.Replace(s.FindUnit(Foe)!, s.FindUnit(Foe)! with { Share = share }) };
        GameState With(BankedShare first) => s with { Banked = s.Banked.SetItem(0, first) };
        GameState[] states =
        [
            s, s with { Experience = 561 }, s with { AntechamberCatchUpApplied = true }, s with { Banked = [] }, s with { Banked = s.Banked.RemoveAt(1) },
            With(new(new UnitId(1), 16, 12)), With(new(new UnitId(2), 17, 12)), With(new(new UnitId(2), 16, 13)),
            Worth(null), Worth(new(85, 12)), Worth(new(84, 13)),
        ];
        Assert.Equal(states.Length, states.Select(StateDigest.Of).Distinct().Count());
    }

    /// <summary>Each key is needed.</summary>
    [Theory]
    [InlineData(",\"share\":{\"nominal\":84,\"expectedTenths\":12}")]
    [InlineData(",\"experience\":300")]
    [InlineData(",\"banked\":[{\"member\":2,\"nominal\":16,\"expectedTenths\":12},{\"member\":3,\"nominal\":0,\"expectedTenths\":120}]")]
    [InlineData(",\"antechamberCatchUpApplied\":false")]
    [InlineData("\"nominal\":84,")]
    [InlineData(",\"expectedTenths\":12}}")]
    [InlineData("\"member\":2,")]
    [InlineData("\"nominal\":0,")]
    [InlineData(",\"expectedTenths\":120")]
    public void A_missing_key_is_refused(string key)
    {
        string json = Snapshot.Save(Banked());
        Assert.Contains(key, json);
        string without = json.Replace(key, key.EndsWith("}}", StringComparison.Ordinal) ? "}}" : "", StringComparison.Ordinal);
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(without));
    }

    [Theory]
    [InlineData(0, 10, null)]
    [InlineData(200, 120, null)]
    [InlineData(-1, 12, "a share is 0 to 200")]
    [InlineData(201, 12, "a share is 0 to 200")]
    [InlineData(84, 9, "it is 10 to 120")]
    [InlineData(84, 121, "it is 10 to 120")]
    public void A_share_has_bounds(int nominal, int tenths, string? refusal)
    {
        var banked = Fight() with { Banked = [new BankedShare(new UnitId(2), nominal, tenths)] };
        if (refusal is null)
        {
            Loads(Calm(new ExperienceShare(nominal, tenths)));
            Loads(banked);
            return;
        }

        var ex = Assert.Throws<ArgumentException>(() => Calm(new ExperienceShare(nominal, tenths)));
        Assert.Contains("unit 5 has an experience share that", ex.Message, StringComparison.Ordinal);
        Assert.Contains(refusal, ex.Message, StringComparison.Ordinal);
        string message = Refusal(banked);
        Assert.Contains("the banked share of unit 2", message, StringComparison.Ordinal);
        Assert.Contains(refusal, message, StringComparison.Ordinal);
    }

    [Fact]
    public void Only_a_foe_has_a_share()
    {
        var ex = Assert.Throws<ArgumentException>(
            () => GameState.Create(GridMap.Parse("..."), [U(1, 0, 0) with { Share = new ExperienceShare(84, 12) }], 7));
        Assert.Contains("only a foe is worth one", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_banked_shares_are_sorted_and_of_units_that_have_left()
    {
        BankedShare Of(int id) => new(new UnitId(id), 16, 12);
        Loads(Fight() with { Banked = [Of(2), Of(3), Of(7)] });
        Assert.Contains("sorted by unit, each once", Refusal(Fight() with { Banked = [Of(3), Of(2)] }), StringComparison.Ordinal);
        Assert.Contains("sorted by unit, each once", Refusal(Fight() with { Banked = [Of(2), Of(2)] }), StringComparison.Ordinal);
        Assert.Contains("still in the state", Refusal(Fight() with { Banked = [Of(5)] }), StringComparison.Ordinal);
    }

    /// <summary>
    /// Out of combat a share is paid at once, unless a decision is pending or the run has ended, where nothing more happens.
    /// </summary>
    [Fact]
    public void A_bank_is_held_out_of_combat_only_where_the_run_waits()
    {
        ImmutableArray<BankedShare> bank = [new(new UnitId(2), 16, 12)];
        Assert.Contains("banked outside combat", Refusal(Calm() with { Banked = bank }), StringComparison.Ordinal);

        var hero = Calm().FindUnit(Hero)!;
        Loads(Calm() with
        {
            Banked = bank, Units = Calm().Units.Replace(hero, hero with { Hp = 0 }), NextEventSeq = 2, Ended = new RunEnd(RunEndCause.HeroDeath, 1),
        });

        var shrine = Engine.Apply(ShrineState(), new MoveCommand(Hero, Direction.E)).State;
        Assert.Equal(DecisionKind.ShrineBoon, shrine.Pending!.Kind);
        Loads(shrine with { Banked = bank });
    }

    [Theory]
    [InlineData(-1, false, "is negative")]
    [InlineData(539, true, "below 540")]
    [InlineData(0, false, null)]
    [InlineData(539, false, null)]
    [InlineData(540, true, null)]
    [InlineData(100000, false, null)]
    public void The_total_and_the_flag_agree(int experience, bool toppedUp, string? refusal)
    {
        // In a fight, where no level is due whatever the total is.
        var s = Fight() with { Experience = experience, AntechamberCatchUpApplied = toppedUp };
        if (refusal is null)
        {
            Loads(s);
        }
        else
        {
            Assert.Contains(refusal, Refusal(s), StringComparison.Ordinal);
        }
    }
}
