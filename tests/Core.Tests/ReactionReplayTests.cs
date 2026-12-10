using System.Collections.Immutable;
using System.Text.Json;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-16d-1 Task 12 (W 21.2 :2232-2235; Review Focus 8; lead's call 15, Critic 11): reaction scripts replay identically.
/// Each row plays a script live, then checks three replays against it: <see cref="Replay.Run(GameState, IEnumerable{Command}, RulesContext)"/>
/// of the commands through a saved and loaded <see cref="CommandLog"/>, and, at every split index k, the script's first k
/// entries, a <see cref="Snapshot"/> save and load, then the rest (a suspended frame mid-move or mid-attack included).
/// Each must give the same <see cref="Snapshot.Save"/> text and <see cref="StateDigest.Bytes"/>, and each split the same
/// canonical event text (<see cref="Canon"/>). The pattern is
/// <c>ContestReplayTests.A_contest_sequence_continues_identically_after_a_save_and_load</c>.
/// All five rows are "pin: passes at HEAD" (Tasks 4-11 built the behaviour); each asserts in its live run that the
/// behaviour it replays happened, and the report's mutation checks show the replay asserts can fail.
/// </summary>
public class ReactionReplayTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);
    private static readonly UnitId F2 = new(3);

    private const string Warhammer = "item.weapon.warhammer";
    private const string Longsword = "item.weapon.longsword";
    private const string Parry = "verb.parry";
    private const string Oa = AbilityFixtures.OpportunityAttack;

    // The OA test rules (Global Constraints): the fixture leaveZone record; the repository's items and verbs.
    private static readonly RulesContext R = RulesWith([AbilityFixtures.Opportunity()]);

    private static readonly GridMap Open = GridMap.Parse(
        "..........",
        "..........",
        "..........",
        "..........");

    // --- The harness ---

    /// <summary>
    /// One script entry: a command (made from the state it is applied to, so an answer can name the pending decision),
    /// or a fixture step between commands (only the two-fight row's second fight, which no command starts).
    /// </summary>
    private sealed record Entry(
        Func<GameState, Command>? Command = null,
        Func<GameState, (ImmutableArray<GameEvent> Events, GameState Next)>? Fixture = null);

    private static Entry Cmd(Command command) => new(Command: _ => command);

    private static Entry Cmd(Func<GameState, Command> command) => new(Command: command);

    private static Entry Answer(bool take) =>
        new(Command: s => new AnswerDecisionCommand(s.Pending!.Id, take ? Resolution.Take : Resolution.Decline));

    /// <summary>A played script: the commands as applied, each entry's events, and the final state.</summary>
    private sealed record Played(GameState Initial, ImmutableArray<Command?> Commands, ImmutableArray<ImmutableArray<GameEvent>> Events, GameState Final);

    // Plays `script` from `initial`; null when a command is refused (a seed search moves on).
    private static Played? TryPlay(GameState initial, Entry[] script)
    {
        var s = initial;
        var commands = ImmutableArray.CreateBuilder<Command?>();
        var events = ImmutableArray.CreateBuilder<ImmutableArray<GameEvent>>();
        foreach (var entry in script)
        {
            if (entry.Command is { } make)
            {
                var command = make(s);
                var r = Engine.Apply(s, command, R);
                if (!r.Ok)
                {
                    return null;
                }

                commands.Add(command);
                events.Add(r.Events);
                s = r.State;
            }
            else
            {
                var (e, next) = entry.Fixture!(s);
                commands.Add(null);
                events.Add(e);
                s = next;
            }
        }

        return new Played(initial, commands.ToImmutable(), events.ToImmutable(), s);
    }

    private static Played Play(GameState initial, Entry[] script)
    {
        var played = TryPlay(initial, script);
        Assert.NotNull(played);
        return played;
    }

    // Applies the played entries [from, to) to `s` again: the recorded commands through Engine.Apply (each asserted
    // accepted), the fixtures re-run.
    private static (List<GameEvent> Events, GameState Final) Apply(Played played, Entry[] script, GameState s, int from, int to)
    {
        var events = new List<GameEvent>();
        for (int i = from; i < to; i++)
        {
            if (played.Commands[i] is { } command)
            {
                var r = Engine.Apply(s, command, R);
                Assert.True(r.Ok, $"entry {i}: {r.Error}");
                events.AddRange(r.Events);
                s = r.State;
            }
            else
            {
                var (e, next) = script[i].Fixture!(s);
                events.AddRange(e);
                s = next;
            }
        }

        return (events, s);
    }

    /// <summary>
    /// An event as canonical text: its type and its JSON, so arrays (a damage roll's parts, VerbFired's targets, a
    /// fight's initiative) are compared by content, not by reference.
    /// </summary>
    private static string Canon(GameEvent e) => $"{e.GetType().Name} {JsonSerializer.Serialize(e, e.GetType())}";

    private static List<string> Canonical(IEnumerable<GameEvent> events) => [.. events.Select(Canon)];

    // The three replays of `played` (see the class summary).
    private static void AssertReplays(Played played, Entry[] script, ulong seed)
    {
        string final = Snapshot.Save(played.Final);
        byte[] digest = StateDigest.Bytes(played.Final);
        var whole = Canonical(played.Events.SelectMany(e => e));

        // 1. The commands through a saved and loaded log, replayed with the rules (fixtures between command runs).
        var log = new CommandLog(seed, [.. played.Commands.OfType<Command>()]);
        string text = log.Save();
        var loadedLog = CommandLog.Load(text);
        Assert.Equal(text, loadedLog.Save());
        var replayed = played.Initial;
        int next = 0;
        for (int i = 0; i < script.Length;)
        {
            if (played.Commands[i] is null)
            {
                replayed = script[i].Fixture!(replayed).Next;
                i++;
                continue;
            }

            int run = 0;
            while (i + run < script.Length && played.Commands[i + run] is not null)
            {
                run++;
            }

            replayed = Replay.Run(replayed, loadedLog.Commands.Skip(next).Take(run), R);
            next += run;
            i += run;
        }

        Assert.Equal(loadedLog.Commands.Length, next);
        Assert.Equal(final, Snapshot.Save(replayed));
        Assert.Equal(digest, StateDigest.Bytes(replayed));

        // 2. At each split index k: entries [0, k), a save and load, then entries [k, n).
        for (int k = 0; k <= script.Length; k++)
        {
            var (head, mid) = Apply(played, script, played.Initial, 0, k);
            string saved = Snapshot.Save(mid);
            var loaded = Snapshot.Load(saved);
            Assert.Equal(saved, Snapshot.Save(loaded));
            Assert.Equal(StateDigest.Bytes(mid), StateDigest.Bytes(loaded));
            var (tail, split) = Apply(played, script, loaded, k, script.Length);

            Assert.True(whole.SequenceEqual(Canonical(head.Concat(tail))), $"split at {k}: the events differ");
            Assert.True(final == Snapshot.Save(split), $"split at {k}: the save differs");
            Assert.True(digest.SequenceEqual(StateDigest.Bytes(split)), $"split at {k}: the digest differs");
        }
    }

    // The first seed from 1 whose live run of `script` is accepted and `wanted`, played.
    private static (ulong Seed, Played Played) Seeded(Func<ulong, GameState> make, Entry[] script, Func<Played, bool> wanted)
    {
        for (ulong seed = 1; seed < 2000; seed++)
        {
            if (TryPlay(make(seed), script) is { } played && wanted(played))
            {
                return (seed, played);
            }
        }

        throw new InvalidOperationException("No seed gives the wanted run.");
    }

    private static Unit Set(Unit u, params (string Id, ReactionMode Mode)[] settings) =>
        u with { Reactions = [.. settings.OrderBy(x => x.Id, StringComparer.Ordinal).Select(x => new ReactionSetting(x.Id, x.Mode))] };

    private static IEnumerable<T> Of<T>(Played p, int entry) => p.Events[entry].OfType<T>();

    private static AttackResult RollOf(Played p, int entry) => Of<AttackRolled>(p, entry).Single().Result;

    // --- The OA scene (PushTests' OaScene): the hero (1, Strength 2, a warhammer, the fixture OA) at (0,0); the exposed
    // foe (2) at (1,1), on its turn, steps E to (2,1), leaving the hero's zone; a Push moves it to (2,2) instead. ---

    private static readonly GridPos OaStart = new(1, 1);
    private static readonly GridPos OaPushed = new(2, 2);

    private static GameState OaScene(ulong seed, Func<Unit, Unit>? hero = null, Unit? foe = null)
    {
        var h = Reacting(Hero(1, 0, 0, str: 2));
        var s = GameState.Create(Open, [hero is null ? h : hero(h), foe ?? ToughFoe(2, 1, 1)], seed);
        s = Give(Arm(R, s, H, Warhammer), F, AbilityFixtures.Exposed);
        return InFight(s, F, H);
    }

    // The OA's step was cut short by its Push: one UnitMoved for the foe, the push's, and the foe on the pushed square.
    private static bool CutShortByPush(ImmutableArray<GameEvent> events) =>
        events.OfType<AttackRolled>().SingleOrDefault() is { Result: { Hit: true, Crit: false } }
        && events.OfType<VerbFired>().Any(v => v.Verb == VerbIds.Push && v.Result == VerbResult.Applied)
        && events.OfType<UnitMoved>().Where(m => m.Unit == F).ToArray() is [{ From: var from, To: var to }]
        && from == OaStart && to == OaPushed;

    [Fact]
    public void An_OA_with_Push_replays_identically()
    {
        // Pin: passes at HEAD. The foe's step provokes the hero's warhammer OA; its Push ends the step (lead's call 8).
        // The foe walks on from the pushed square to (3,2); on its turn the hero closes in and strikes.
        Entry[] script =
        [
            Cmd(new MoveCommand(F, Direction.E)),
            Cmd(new MoveCommand(F, Direction.E)),
            Cmd(new EndTurnCommand(F)),
            Cmd(new MoveCommand(H, Direction.SE)),
            Cmd(new MoveCommand(H, Direction.E)),
            Cmd(Command(H, F)),
            Cmd(new EndTurnCommand(H)),
        ];

        var (seed, played) = Seeded(x => OaScene(x), script, p => CutShortByPush(p.Events[0]));

        Assert.Equal(AttackRole.Opportunity, Assert.Single(Of<AttackDeclared>(played, 0)).Role);
        Assert.Equal(new GridPos(3, 2), played.Final.FindUnit(F)!.Pos);
        AssertReplays(played, script, seed);
    }

    // --- The Parry scene (ParryTests' Scene): the hero (1) at (0,0) with a longsword; the itemless tough foe (2) at (1,0)
    // holding act.attack, on its turn; its unarmed strike is a close attack Parry answers. ---

    private static GameState ParryScene(ulong seed, params (string Id, ReactionMode Mode)[] settings)
    {
        var s = GameState.Create(Open, [Set(Hero(1, 0, 0), settings), ToughFoe(2, 1, 0) with { Abilities = [Attack] }], seed);
        return InFight(Arm(R, s, H, Longsword), F, H);
    }

    private static UseAbilityCommand Strike(UnitId attacker, UnitId target) =>
        new(attacker, Attack, new UnitsTarget([target]), AttackMode.Unarmed);

    // A roll Parry changed: it missed the warded target, and would have hit the plain one.
    private static bool ParriedHit(AttackResult a) => !a.Hit && a.Roll.Kept is > 1 and < 20 && a.Total >= a.Target - WeaponAttack.ParryBonus;

    // A plain hit Parry would have changed: it hit the plain target by 0 or 1.
    private static bool UnparriedChangeable(AttackResult a) =>
        a.Hit && a.Roll.Kept is > 1 and < 20 && a.Total - a.Target < WeaponAttack.ParryBonus;

    [Fact]
    public void A_Parry_replays_identically()
    {
        // Pin: passes at HEAD. An ask-me Parry suspends the foe's strike (Task 9); the hero takes it; the hit becomes a
        // miss. Then the hero's turn.
        Entry[] script =
        [
            Cmd(Strike(F, H)),
            Answer(take: true),
            Cmd(new EndTurnCommand(F)),
            Cmd(Command(H, F)),
            Cmd(new EndTurnCommand(H)),
        ];

        var (seed, played) = Seeded(
            x => ParryScene(x, (Parry, ReactionMode.AskMe)),
            script,
            p => Of<DecisionRequested>(p, 0).Any() && ParriedHit(RollOf(p, 1)));

        Assert.Equal(Parry, Snapshot.Load(Snapshot.Save(Apply(played, script, played.Initial, 0, 1).Final)).Resolution!.Candidate);
        Assert.Equal(new ReactionTaken(H, Parry), Assert.Single(Of<ReactionTaken>(played, 1)));
        AssertReplays(played, script, seed);
    }

    [Fact]
    public void A_parry_policy_command_replays_identically()
    {
        // Pin: passes at HEAD (lead's call 15, Critic 11: CommandLog's setReactionPolicy parse takes "verb.parry" as it
        // is). The policy is set to never, so a strike Parry would turn to a miss hits; then always, so the next strike
        // is parried. The positive control: the same seed without the first command parries the first strike.
        Entry[] script =
        [
            Cmd(new SetReactionPolicyCommand(H, Parry, ReactionMode.Never)),
            Cmd(Strike(F, H)),
            Cmd(new EndTurnCommand(F)),
            Cmd(new SetReactionPolicyCommand(H, Parry, ReactionMode.Always)),
            Cmd(new EndTurnCommand(H)),
            Cmd(Strike(F, H)),
        ];

        var (seed, played) = Seeded(x => ParryScene(x), script, p => UnparriedChangeable(RollOf(p, 1)));

        Assert.Empty(Of<ReactionTaken>(played, 1));
        Assert.Equal(new ReactionTaken(H, Parry), Assert.Single(Of<ReactionTaken>(played, 5)));
        var log = new CommandLog(seed, [.. played.Commands.OfType<Command>()]).Save();
        Assert.Contains("\"verb.parry\"", log);
        var control = Play(ParryScene(seed), [.. script.Skip(1)]);
        Assert.Equal(new ReactionTaken(H, Parry), Assert.Single(control.Events[0].OfType<ReactionTaken>()));

        AssertReplays(played, script, seed);
    }

    [Fact]
    public void An_ask_me_OA_that_pushes_replays_identically()
    {
        // Pin: passes at HEAD. The hero's OA is on "ask me": the foe's step suspends in a MoveFrame (split at 1 saves it);
        // the hero takes it, and the hit pushes the foe, ending the step. The foe walks on, then the hero closes in and strikes.
        Entry[] script =
        [
            Cmd(new MoveCommand(F, Direction.E)),
            Answer(take: true),
            Cmd(new MoveCommand(F, Direction.E)),
            Cmd(new EndTurnCommand(F)),
            Cmd(new MoveCommand(H, Direction.SE)),
            Cmd(new MoveCommand(H, Direction.E)),
            Cmd(Command(H, F)),
            Cmd(new EndTurnCommand(H)),
        ];

        var (seed, played) = Seeded(
            x => OaScene(x, h => Set(h, (Oa, ReactionMode.AskMe))),
            script,
            p => Of<DecisionRequested>(p, 0).Any() && CutShortByPush(p.Events[1]));

        var frame = Apply(played, script, played.Initial, 0, 1).Final.Moving!;
        Assert.Equal((F, Direction.E, H, Oa), (frame.Mover, frame.Dir, frame.Reactor, frame.Candidate));
        Assert.Empty(played.Events[0].OfType<AttackRolled>());
        Assert.Equal(new GridPos(3, 2), played.Final.FindUnit(F)!.Pos);
        AssertReplays(played, script, seed);
    }

    // --- Two fights: fight 1 is the OA scene with a weak foe (11 HP), the hero holding a longsword in set B; the hero's
    // Parry policy is set to always while it holds no Parry weapon (AB 7.3: a setting lasts for the run). The foe's step
    // is pushed; the hero kills it, which ends the fight. Out of combat the hero swaps to set B; a fixture step brings in
    // a second foe (3) at (0,1) and starts fight 2 on its turn. Its strike is parried under the same policy. ---

    // Fight 2 (no command starts a fight): the new foe, then ItemFixtures.Fight.
    private static (ImmutableArray<GameEvent>, GameState) SecondFight(GameState s)
    {
        Assert.Null(s.Combat);
        var foe = ToughFoe(3, 0, 1) with { Abilities = [Attack] };
        return ([], InFight(s with { Units = s.Units.Add(foe) }, F2, H));
    }

    [Fact]
    public void A_parry_policy_and_a_push_replay_across_two_fights()
    {
        // Pin: passes at HEAD. Fight 2's roll is one the default policy (ifItChangesOutcome) would not parry, so the
        // Parry there is the always setting's, kept from fight 1. The positive control: the same seed without the policy
        // command does not parry it.
        Entry[] script =
        [
            Cmd(new SetReactionPolicyCommand(H, Parry, ReactionMode.Always)),
            Cmd(new MoveCommand(F, Direction.E)),
            Cmd(new EndTurnCommand(F)),
            Cmd(new MoveCommand(H, Direction.SE)),
            Cmd(Command(H, F)),
            Cmd(new SwapWeaponSetsCommand(H)),
            new(Fixture: SecondFight),
            Cmd(Strike(F2, H)),
            Cmd(new EndTurnCommand(F2)),
            Cmd(Command(H, F2)),
            Cmd(new EndTurnCommand(H)),
        ];

        GameState Make(ulong seed) =>
            Arm(R, OaScene(seed, foe: Foe(2, 1, 1) with { Hp = 11 }), H, Longsword, set: WeaponSetId.B);

        var (seed, played) = Seeded(
            Make,
            script,
            p => CutShortByPush(p.Events[1]) && Of<CombatEnded>(p, 4).Any() && Of<ReactionTaken>(p, 7).Any() && !ParriedHit(RollOf(p, 7)));

        // Fight 1 held no Parry weapon; the setting was accepted and kept, and fight 2's Parry spent under it.
        Assert.Null(WeaponAttack.GuardVerb(R, Apply(played, script, played.Initial, 0, 1).Final, H, VerbIds.Parry));
        Assert.Equal(new ReactionTaken(H, Parry), Assert.Single(Of<ReactionTaken>(played, 7)));
        Assert.Equal(new ReactionSetting(Parry, ReactionMode.Always), Assert.Single(played.Final.FindUnit(H)!.Reactions));
        Assert.Equal(played.Initial.FightCount + 1, played.Final.FightCount);
        var control = Play(Make(seed), [.. script.Skip(1)]);
        Assert.Empty(control.Events[6].OfType<ReactionTaken>());
        AssertReplays(played, script, seed);
    }
}
