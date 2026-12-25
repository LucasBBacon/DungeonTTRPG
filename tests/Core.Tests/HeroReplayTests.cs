using System.Text.Json;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-19b Task 6: a created hero replays identically, on the shipped content. The script holds an unarmed attack, a policy
/// change, a foe's step that asks about the hero's opportunity attack, its answer, a grapple and a Dodge. The unarmed attack hits,
/// so the hero is asked about Hew and then Press, and declines both: three cuts save a pending question.
/// </summary>
public class HeroReplayTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);
    private static readonly RulesContext R = ClassFixtures.Rules;

    private static readonly Func<GameState, Command>[] Script =
    [
        _ => new UseAbilityCommand(H, "act.attack", new UnitsTarget([F]), AttackMode.Unarmed),
        s => new AnswerDecisionCommand(s.Pending!.Id, Resolution.Decline),
        s => new AnswerDecisionCommand(s.Pending!.Id, Resolution.Decline),
        _ => new SetReactionPolicyCommand(H, "react.opportunity", ReactionMode.AskMe),
        _ => new EndTurnCommand(H),
        _ => new MoveCommand(F, Direction.E),
        s => new AnswerDecisionCommand(s.Pending!.Id, Resolution.Take),
        _ => new EndTurnCommand(F),
        _ => new MoveCommand(H, Direction.E),
        _ => new UseAbilityCommand(H, "act.grapple", new UnitsTarget([F])),
        _ => new EndTurnCommand(H),
        _ => new EndTurnCommand(F),
        _ => new UseAbilityCommand(H, "act.dodge", new SelfTarget()),
        _ => new EndTurnCommand(H),
    ];

    internal sealed record Played(GameState Initial, List<Command> Commands, List<GameEvent> Events, GameState Final);

    internal static GameState Start(Unit hero) =>
        InFight(GameState.Create(ClassFixtures.Field, [hero, ToughFoe(2, 2, 1)], ClassFixtures.FieldSeed, hero: H), H, F);

    internal static Played Play(GameState initial)
    {
        var (s, commands, events) = (initial, new List<Command>(), new List<GameEvent>());
        foreach (var make in Script)
        {
            commands.Add(make(s));
            var r = Engine.Apply(s, commands[^1], R);
            Assert.True(r.Ok, $"command {commands.Count - 1}: {r.Error}");
            events.AddRange(r.Events);
            s = r.State;
        }

        return new Played(initial, commands, events, s);
    }

    /// <summary>Events as text: each one's type and JSON, so lists compare by content.</summary>
    internal static List<string> Canon(IEnumerable<GameEvent> events) =>
        [.. events.Select(e => $"{e.GetType().Name} {JsonSerializer.Serialize(e, e.GetType())}")];

    [Fact]
    public void A_classed_hero_replays_identically()
    {
        var played = Play(Start(ClassFixtures.Created(1, 1, 1)));

        // The script did what the summary says.
        Assert.Equal(2, played.Events.OfType<AttackRolled>().Count());
        Assert.Single(played.Events.OfType<OpportunityAttacked>());
        Assert.Single(played.Events.OfType<SkillContested>());

        string text = new CommandLog(ClassFixtures.FieldSeed, [.. played.Commands]).Save();
        var log = CommandLog.Load(text);
        Assert.Equal(text, log.Save());
        var replayed = Replay.Run(Snapshot.Load(Snapshot.Save(played.Initial)), log.Commands, R);
        Assert.Equal(Snapshot.Save(played.Final), Snapshot.Save(replayed));
        Assert.Equal(StateDigest.Bytes(played.Final), StateDigest.Bytes(replayed));
        Assert.Equal(["stance.bar_the_way"], replayed.FindUnit(H)!.Class!.Stances.ToArray());
    }

    [Fact]
    public void A_classed_hero_continues_identically_after_a_save_and_load()
    {
        var played = Play(Start(ClassFixtures.Created(1, 1, 1)));
        int pending = 0;
        for (int cut = 0; cut < played.Commands.Count; cut++)
        {
            var (s, events) = (played.Initial, new List<GameEvent>());
            for (int i = 0; i < played.Commands.Count; i++)
            {
                s = i == cut ? Snapshot.Load(Snapshot.Save(s)) : s;
                pending += i == cut && s.Pending is not null ? 1 : 0;
                var r = Engine.Apply(s, played.Commands[i], R);
                Assert.True(r.Ok, $"cut {cut}, command {i}: {r.Error}");
                events.AddRange(r.Events);
                s = r.State;
            }

            Assert.Equal(Canon(played.Events), Canon(events));
            Assert.Equal(Snapshot.Save(played.Final), Snapshot.Save(s));
        }

        Assert.Equal(3, pending);
        Assert.Equal(Snapshot.Save(played.Final), Snapshot.Save(Snapshot.Load(Snapshot.Save(played.Final))));
    }

    [Fact]
    public void A_classed_hero_built_twice_is_byte_identical()
    {
        var inputs = new HeroInputs(ClassFixtures.VanguardId, new Abilities(1, 3, 1, -1, 2, 0), [Skill.Perception, Skill.Lore], ClassFixtures.BarTheWay);
        GameState Built() => Start(HeroCreation.Build(R, inputs, H, new GridPos(1, 1)));

        var (one, two) = (Built(), Built());
        Assert.Equal(Snapshot.Save(one), Snapshot.Save(two));
        Assert.Equal(StateDigest.Bytes(one), StateDigest.Bytes(two));
        Assert.Equal(StateDigest.Bytes(Play(one).Final), StateDigest.Bytes(Play(two).Final));
    }
}
