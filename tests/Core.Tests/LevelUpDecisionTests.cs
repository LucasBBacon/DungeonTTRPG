using Dungeon.Core.ClassModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Xunit;
using static Dungeon.Core.Tests.ExperienceKit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// The level-up in play (M1-21f Task 6; AB 6.9; CL 7.3, 7.4; D-03 item 4): asked about when the experience gives a level and no
/// fight goes on, one level at a time; the level, its HP, the pick and the grants arrive with the answer.
/// </summary>
public class LevelUpDecisionTests
{
    private const string Pivot = "talent.vanguard.pivot";
    private const string DriveThrough = "talent.vanguard.drive_through";
    private const string GrimResolve = "talent.vanguard.grim_resolve";
    private const string Weaponmaster = "subclass.vanguard.weaponmaster";

    private static LevelGained Gained(StepResult r) => Assert.Single(r.Events.OfType<LevelGained>());

    private static DecisionRequested Asked(StepResult r) => Assert.Single(r.Events.OfType<DecisionRequested>());

    /// <summary>A hero at <paramref name="experience"/> whose next level is asked about.</summary>
    private static GameState Waiting(int experience, Unit? hero = null) => Settled(Calm(7, experience, hero)).State;

    /// <summary>
    /// Box 2 of M1-21: a fight on the Forecourt ends with the hero at 200, the Top-up brings 540, and two cards follow
    /// <see cref="CombatEnded"/>: a talent, then a subclass, with 31 and 41 HP. The result is the hero of
    /// <see cref="ClassFixtures.Levelled"/>, which every test of levels 2 and 3 uses.
    /// </summary>
    [Theory]
    [InlineData(DriveThrough)]
    [InlineData(Pivot)]
    [InlineData(GrimResolve)]
    public void The_forecourt_gives_two_cards(string talent)
    {
        var won = Slain(Fight(7, 112, ClassFixtures.Created(1, 1, 1), foes: Worth(2, 2, 1, 84, 12)), F);
        var ended = CombatEnd.EndIfWon(K, won, onForecourt: true).Next;
        Assert.Equal((540, 1), (ended.Experience, ended.FindUnit(H)!.Stats.Level));

        var first = Settled(ended);
        Assert.Equal(first.State.Pending, Asked(first).Decision);
        Assert.Equal((DecisionKind.LevelUp, H, new GridPos(0, 1)), (first.State.Pending!.Kind, first.State.Pending.Unit, first.State.Pending.Source));
        Assert.Equal<int>([0, 1, 2], first.State.Pending.Options);
        Assert.Equal((1, 21), (first.State.FindUnit(H)!.Stats.Level, first.State.FindUnit(H)!.Hp));

        var second = Pick(first.State, talent);
        int option = K.FindClass(ClassFixtures.VanguardId)!.Ladder[1].Options.IndexOf(talent);
        Assert.Collection(
            second.Events,
            e => Assert.Equal(new DecisionResolved(first.State.Pending.Id, H, option), e),
            e => Assert.Equal(
                (H, 2, LadderChoice.Talent, talent, 0, 10, 31),
                (Gained(second).Unit, Gained(second).Level, Gained(second).Choice, Gained(second).Picked, Gained(second).Abilities.Length, Gained(second).HpGained, Gained(second).HpAfter)),
            e => Assert.Equal(new DecisionRequested(second.State.Pending!), e));
        Assert.Equal<int>([0], second.State.Pending!.Options);
        Assert.Equal(first.State.Pending.Id.Value + 1, second.State.Pending.Id.Value);
        Assert.Equal(Snapshot.Save(At(first.State, ClassFixtures.Levelled(1, 0, 1, 2, talent))), Snapshot.Save(At(second.State, second.State.FindUnit(H)!)));

        var done = Pick(second.State, Weaponmaster);
        Assert.Equal((3, LadderChoice.Subclass, Weaponmaster, 10, 41), (Gained(done).Level, Gained(done).Choice, Gained(done).Picked, Gained(done).HpGained, Gained(done).HpAfter));
        Assert.Null(done.State.Pending);
        Assert.DoesNotContain(done.Events, e => e is DecisionRequested);
        Assert.Equal(StateDigest.Of(At(first.State, ClassFixtures.Levelled(1, 0, 1, 3, talent, Weaponmaster))), StateDigest.Of(At(done.State, done.State.FindUnit(H)!)));
        Assert.Equal(first.State.Rng, done.State.Rng);
    }

    // `s` with `hero` alone and nothing pending, so that the digests of two such states compare the heroes.
    private static GameState At(GameState s, Unit hero) =>
        s with { Pending = null, NextDecisionId = 1, Units = [hero] };

    /// <summary>The thresholds: 270 and 540, and nothing past level 3, which is the last built one.</summary>
    [Theory]
    [InlineData(269, 1, false)]
    [InlineData(270, 1, true)]
    [InlineData(539, 2, false)]
    [InlineData(540, 2, true)]
    [InlineData(810, 3, false)]
    [InlineData(5000, 3, false)]
    [InlineData(0, 2, false)]
    public void A_level_is_asked_about_when_it_is_owed(int experience, int level, bool asked)
    {
        var r = Settled(Calm(7, experience, ClassFixtures.Levelled(1, 1, 1, level)));
        Assert.Equal(asked, r.State.Pending is { Kind: DecisionKind.LevelUp });
        Assert.Equal(asked ? 1 : 0, r.Events.OfType<DecisionRequested>().Count());
    }

    [Fact]
    public void A_hero_without_a_class_is_not_asked()
    {
        Assert.Null(Settled(Calm(7, 540, Fixtures.U(1, 1, 1))).State.Pending);
        Assert.Null(Settled(Calm(7, 540) with { Hero = null }).State.Pending);
    }

    /// <summary>In a fight the level waits, and the fight's own win asks about it, after <see cref="CombatEnded"/>.</summary>
    [Fact]
    public void A_fight_is_finished_first()
    {
        var s = Fight(7, 260, foes: [Worth(2, 2, 1, 84, 12, hp: 1), Worth(3, 5, 1, 16, 12)]) with { Experience = 300 };
        var turn = Do(s, new EndTurnCommand(H));
        Assert.DoesNotContain(turn.Events, e => e is DecisionRequested);

        var last = Hold(Fight(7, 260, foes: Worth(2, 2, 1, 84, 12, hp: 1)), F, RestFixtures.Bleeding, 1);
        var r = Do(last, new EndTurnCommand(H));
        Assert.Collection(
            r.Events.SkipWhile(e => e is not ExperienceGained),
            e => Assert.Equal(88, Assert.IsType<ExperienceGained>(e).Total),
            e => Assert.Equal(new CombatEnded(CombatEndReason.Win), e),
            e => Assert.Equal(new DecisionRequested(r.State.Pending!), e));
        Assert.Equal((348, DecisionKind.LevelUp), (r.State.Experience, r.State.Pending!.Kind));
    }

    /// <summary>While the card waits nothing else is accepted, and nothing changes.</summary>
    [Fact]
    public void Nothing_else_is_done_before_the_answer()
    {
        var s = Waiting(270) with { Supply = 1 };
        Command[] others = [new MoveCommand(H, Direction.E), new ShortRestCommand(), new EndTurnCommand(H), new SwapWeaponSetsCommand(H)];
        foreach (var command in others)
        {
            var r = Engine.Apply(s, command, K);
            Assert.Equal(CommandError.DecisionPending, r.Error);
            Assert.Same(s, r.State);
        }

        Assert.Equal(CommandError.InvalidOption, Engine.Apply(s, new AnswerDecisionCommand(s.Pending!.Id, 3), K).Error);
        Assert.Equal(CommandError.InvalidOption, Engine.Apply(s, new AnswerDecisionCommand(s.Pending.Id, -1), K).Error);
        Assert.Equal(CommandError.WrongDecision, Engine.Apply(s, new AnswerDecisionCommand(new DecisionId(s.Pending.Id.Value + 1), 0), K).Error);
    }

    /// <summary>A hurt hero gains the rise alone, spent uses stay spent, and the HP ends Bleeding, with no heal told of.</summary>
    [Fact]
    public void The_hp_rises_by_the_rise_and_nothing_is_refilled()
    {
        var made = ClassFixtures.Created(1, 1, 1);
        var hero = made with { Hp = 5, Spent = [new PoolSpend("pool.second_wind", 1), new PoolSpend("pool.surge", 1)] };
        var s = Waiting(270, hero);
        s = Hold(s, H, RestFixtures.Bleeding, 1);
        var r = Pick(s, Pivot);
        Assert.Collection(
            r.Events,
            e => Assert.IsType<DecisionResolved>(e),
            e => Assert.Equal((10, 15), (((LevelGained)e).HpGained, ((LevelGained)e).HpAfter)),
            e => Assert.Equal((RestFixtures.Bleeding, H, ConditionEndReason.Cured), (((ConditionEnded)e).ConditionId, ((ConditionEnded)e).Holder, ((ConditionEnded)e).Reason)));
        var raised = r.State.FindUnit(H)!;
        Assert.Equal((15, 2), (raised.Hp, raised.Stats.Level));
        Assert.Equal<PoolSpend>(hero.Spent, raised.Spent);
        Assert.Empty(r.State.Effects);
    }

    /// <summary>
    /// A bank behind a shrine is paid with the shrine's answer, and the level it gives is asked about in the same command.
    /// </summary>
    [Fact]
    public void A_shrine_comes_first()
    {
        var map = GridMap.Parse(".......", "..*....", ".......");
        var asked = Do(Calm(7, 269) with { Map = map }, new MoveCommand(H, Direction.E)).State with { Banked = [new BankedShare(F, 84, 12)] };
        Assert.Equal(DecisionKind.ShrineBoon, asked.Pending!.Kind);
        var r = Do(asked, new AnswerDecisionCommand(asked.Pending.Id, 0));
        Assert.Equal(DecisionKind.LevelUp, r.State.Pending!.Kind);
        Assert.Equal(357, r.State.Experience);
        Assert.True(r.Events.Select(e => e.GetType()).ToList().IndexOf(typeof(ExperienceGained)) < r.Events.Select(e => e.GetType()).ToList().LastIndexOf(typeof(DecisionRequested)));
    }

    /// <summary>
    /// A foe that dies in a tick of a short rest, the last included, may give the level: the rest stops there, with no supply spent,
    /// and the card waits. No content that ships today kills in such a tick.
    /// </summary>
    [Theory]
    [InlineData(Window, 1)]
    [InlineData(Twenty, 20)]
    public void A_rest_stops_for_it(string condition, int ticks)
    {
        var s = Hold(Give(Calm(7, 269, foes: Worth(2, 6, 2, 84, 12)), H, Slay2), H, condition) with
        {
            Supply = 1, Map = GridMap.Parse(".....#.", ".....#.", ".....#."),
        };
        var r = Do(s, new ShortRestCommand());
        Assert.Equal(new RestInterrupted(ticks), r.Events[^1]);
        Assert.Equal(new DecisionRequested(r.State.Pending!), r.Events[^2]);
        Assert.Equal((DecisionKind.LevelUp, 1, 357), (r.State.Pending!.Kind, r.State.Supply, r.State.Experience));
        Assert.DoesNotContain(r.Events, e => e is RestCompleted);

        // The card answered, the rest can be taken again.
        Assert.Contains(Do(Pick(r.State, Pivot).State, new ShortRestCommand()).Events, e => e is RestCompleted);
    }

    /// <summary>Without the rules the class cannot be read, so the question throws instead of passing the level by.</summary>
    [Fact]
    public void Without_the_rules_an_owed_level_throws() =>
        Assert.Throws<InvalidOperationException>(() => Engine.Apply(Calm(7, 270), new MoveCommand(H, Direction.W)));

    /// <summary>A level's grants are given sorted, each once, and the event names the new ones. The Vanguard has none in M1.</summary>
    [Fact]
    public void The_grants_of_the_level_come_with_it()
    {
        static string Act(string id) =>
            $$"""{"id": "{{id}}", "kind": "atWill", "cost": "action", "target": {"shape": "self"}, "hook": "dash", "combatOnly": true}""";

        var rules = RulesContext.Create(ItemFixtures.RepositoryWith(
            ClassRecordKit.Append("abilities/abilities.json", Act("act.test_a"), Act("act.test_b"), Act("act.test_c")),
            ClassRecordKit.Swap(
                "classes/classes.json",
                "\"act.shove_prone\", \"react.opportunity\"]}]",
                "\"act.shove_prone\"]}, {\"level\": 2, \"abilities\": [\"act.test_a\", \"act.test_b\", \"react.opportunity\"]}, {\"level\": 3, \"abilities\": [\"act.test_c\"]}]")));
        var hero = ClassFixtures.Created(1, 1, 1);
        Assert.Contains("react.opportunity", hero.Abilities);
        var asked = Settled(Calm(7, 270, hero), rules).State;
        Assert.All(LevelUps.Card(rules, asked)!.Options, option => Assert.Equal<string>(["act.test_a", "act.test_b"], option.Abilities));
        var r = Pick(asked, Pivot, rules);
        Assert.Equal<string>(["act.test_a", "act.test_b"], Gained(r).Abilities);
        Assert.Equal(hero.Abilities.Concat(["act.test_a", "act.test_b"]).Order(StringComparer.Ordinal), r.State.FindUnit(H)!.Abilities);
    }

    /// <summary>A save does not know the class's options, so the answer checks their number, loudly.</summary>
    [Fact]
    public void Options_that_do_not_fit_the_level_are_refused_at_the_answer()
    {
        var s = Waiting(270);
        var forged = Snapshot.Load(Snapshot.Save(s with { Pending = s.Pending! with { Options = [0, 1] } }));
        var ex = Assert.Throws<InvalidOperationException>(() => Engine.Apply(forged, new AnswerDecisionCommand(forged.Pending!.Id, 0), K));
        Assert.Contains("asks about 2 options; \"class.vanguard\" has 3 at level 2", ex.Message, StringComparison.Ordinal);
    }
}
