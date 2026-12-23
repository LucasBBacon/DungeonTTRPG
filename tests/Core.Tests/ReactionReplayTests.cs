using System.Collections.Immutable;
using System.Text.Json;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using ConditionInsert = Dungeon.Core.Conditions.ConditionInsert;
using Conditions = Dungeon.Core.Conditions.Conditions;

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
/// M1-16d-2 Task 10 (lead's calls 22 and 25; W 21.2 :2237-2240) adds the Receive rows: hit, miss, kill, ask me taken and
/// declined (the split at 1 saves the Enter frame), the off-turn always charge, the reaction shared across rounds, the
/// policies across two fights, and Exploit on a Receive with the finesse pike (the harness takes those rules). Each is
/// "pin: passes at HEAD" (Tasks 1-9 built the behaviour) and asserts in its live run that its Receive happened.
/// M1-16e-4 Task 10 (W 21.2 :2263-2266) adds Kiter's Step on a split move, with ask me (the split saves the Enter frame
/// asking about <c>prop.kiters_step</c>), across two fights, and after a Keep Back push; and a granted Lunging move past
/// an OA, whose <c>lunging</c> log line replays through <see cref="Replay.Run(GameState, IEnumerable{Command}, RulesContext)"/>.
/// Each is "pin: passes at HEAD" (Tasks 5-9 built the behaviour), carries a positive control or a live-run assert, and
/// the Task 10 report's mutation checks show its replay asserts can fail.
/// M1-17b adds a Pry strike with an ask-me Parry: the flail's strike suspends on the pried target, and the split at 1
/// saves that frame. It is "pin: passes at HEAD" (Tasks 5 and 7 built Pry); its positive control is
/// <c>PryTests.An_ask_me_Parry_suspends_on_the_pried_target</c>.
/// M1-17g-1 Task 7 (lead's call 13) adds the gear-prevention rows: an Unbowed Topple, and a Ringed stop across two
/// fights. The hero is the wearer in both, since a save refuses an armour-slot item held by an enemy. Each is "pin:
/// passes once it compiles" (Tasks 2-5 built the behaviour) and asserts its stop in the live run.
/// M1-17g-2 Task 5 (lead's call 13; Review Focus 2) adds <c>An_Adamant_crit_replays_identically</c>: an enemy's natural
/// bite rolls a natural 20 on the hero in the Ironwood Vest and suspends on the hero's ask-me Parry. The split at k = 2
/// saves that frame, so the resumed Replan must rebuild the guard from the saved state; k = 3 saves the spent pool. It is
/// "pin: passes once it compiles" (Tasks 2 and 3 built Adamant); its positive controls are the same seed in plain hide,
/// in the row, and <c>AdamantTests.Plain_hide_doubles_the_same_natural_20</c>. The same task tightens
/// <c>A_Forewarned_strike_replays_identically</c> to a seed where Forewarned's disadvantage turned a hit into a miss.
/// M1-18a Task 7 adds a potion drunk out of combat and the last dose in a fight. It is "pin: passes once it compiles"
/// (Tasks 4-6 built drinking) and draws nothing, so its seed is fixed.
/// M1-18b Task 6 (Done-when box 2) adds <c>A_rest_between_two_fights_replays_identically</c>: a fight, a drink, a short
/// rest and a second fight. It is "pin: passes once it compiles" (Tasks 2-5 built the rest); its control, the same seed
/// with two moves in place of the rest, shows that the rest is what refilled Kiter's Step. M1-18c Task 5 adds two armour
/// changes after the rest, so the splits there save and load inside the rest's window.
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

    // The OA test rules (Global Constraints): the fixture leaveZone record; the repository's items and verbs; and (M1-16d-2
    // lead's call 22) the trait-kind onHit charge TraitCharge, which only the Receive rows' heroes hold.
    private static readonly RulesContext R = RulesWith([AbilityFixtures.Opportunity(), TraitCharge]);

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
    private static Played? TryPlay(GameState initial, Entry[] script, RulesContext? rules = null)
    {
        rules ??= R;
        var s = initial;
        var commands = ImmutableArray.CreateBuilder<Command?>();
        var events = ImmutableArray.CreateBuilder<ImmutableArray<GameEvent>>();
        foreach (var entry in script)
        {
            if (entry.Command is { } make)
            {
                var command = make(s);
                var r = Engine.Apply(s, command, rules);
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

    private static Played Play(GameState initial, Entry[] script, RulesContext? rules = null)
    {
        var played = TryPlay(initial, script, rules);
        Assert.NotNull(played);
        return played;
    }

    // Applies the played entries [from, to) to `s` again: the recorded commands through Engine.Apply (each asserted
    // accepted), the fixtures re-run.
    private static (List<GameEvent> Events, GameState Final) Apply(
        Played played, Entry[] script, GameState s, int from, int to, RulesContext? rules = null)
    {
        rules ??= R;
        var events = new List<GameEvent>();
        for (int i = from; i < to; i++)
        {
            if (played.Commands[i] is { } command)
            {
                var r = Engine.Apply(s, command, rules);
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
    private static void AssertReplays(Played played, Entry[] script, ulong seed, RulesContext? rules = null)
    {
        rules ??= R;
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

            replayed = Replay.Run(replayed, loadedLog.Commands.Skip(next).Take(run), rules);
            next += run;
            i += run;
        }

        Assert.Equal(loadedLog.Commands.Length, next);
        Assert.Equal(final, Snapshot.Save(replayed));
        Assert.Equal(digest, StateDigest.Bytes(replayed));

        // 2. At each split index k: entries [0, k), a save and load, then entries [k, n).
        for (int k = 0; k <= script.Length; k++)
        {
            var (head, mid) = Apply(played, script, played.Initial, 0, k, rules);
            string saved = Snapshot.Save(mid);
            var loaded = Snapshot.Load(saved);
            Assert.Equal(saved, Snapshot.Save(loaded));
            Assert.Equal(StateDigest.Bytes(mid), StateDigest.Bytes(loaded));
            var (tail, split) = Apply(played, script, loaded, k, script.Length, rules);

            Assert.True(whole.SequenceEqual(Canonical(head.Concat(tail))), $"split at {k}: the events differ");
            Assert.True(final == Snapshot.Save(split), $"split at {k}: the save differs");
            Assert.True(digest.SequenceEqual(StateDigest.Bytes(split)), $"split at {k}: the digest differs");
        }
    }

    // The first seed from 1 whose live run of `script` is accepted and `wanted`, played.
    private static (ulong Seed, Played Played) Seeded(
        Func<ulong, GameState> make, Entry[] script, Func<Played, bool> wanted, RulesContext? rules = null)
    {
        for (ulong seed = 1; seed < 2000; seed++)
        {
            if (TryPlay(make(seed), script, rules) is { } played && wanted(played))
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

    private static GameState OaScene(
        ulong seed, Func<Unit, Unit>? hero = null, Unit? foe = null, string? weapon = Warhammer, string? off = null)
    {
        var h = Reacting(Hero(1, 0, 0, str: 2));
        var s = GameState.Create(Open, [hero is null ? h : hero(h), foe ?? ToughFoe(2, 1, 1)], seed);
        s = Give(Arm(R, s, H, weapon, off), F, AbilityFixtures.Exposed);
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

    // M1-16e-2 Task 3 (lead's call 10): Gatebreaker's Heavy Push on the OA moves the foe 2 squares along (0,0) -> (1,1),
    // to (3,3), and ends the step: the foe's only UnitMoveds are the push's two.
    private static readonly GridPos HeavyPushed = new(3, 3);

    private static bool CutShortByHeavyPush(ImmutableArray<GameEvent> events) =>
        events.OfType<AttackRolled>().SingleOrDefault() is { Result: { Hit: true, Crit: false } }
        && events.OfType<VerbFired>().Any(v => v.Verb == VerbIds.Push && v.Result == VerbResult.Applied)
        && events.OfType<UnitMoved>().Where(m => m.Unit == F).ToArray() is [{ From: var a, To: var b }, { From: var c, To: var d }]
        && a == OaStart && b == OaPushed && c == OaPushed && d == HeavyPushed;

    [Fact]
    public void An_OA_with_Heavy_Push_replays_identically()
    {
        // The foe's step provokes the hero's Gatebreaker OA; its 2-square Push ends the step. The foe walks on from the
        // pushed square to (4,3); on its turn the hero closes in to (3,2) and strikes.
        Entry[] script =
        [
            Cmd(new MoveCommand(F, Direction.E)),
            Cmd(new MoveCommand(F, Direction.E)),
            Cmd(new EndTurnCommand(F)),
            Cmd(new MoveCommand(H, Direction.SE)),
            Cmd(new MoveCommand(H, Direction.SE)),
            Cmd(new MoveCommand(H, Direction.E)),
            Cmd(Command(H, F)),
            Cmd(new EndTurnCommand(H)),
        ];

        var (seed, played) = Seeded(x => OaScene(x, weapon: "item.weapon.gatebreaker"), script, p => CutShortByHeavyPush(p.Events[0]));
        Assert.False(Weapons.IsStrained(R, OaScene(seed, weapon: "item.weapon.gatebreaker"), H, R.FindItem("item.weapon.gatebreaker")!));

        Assert.Equal(AttackRole.Opportunity, Assert.Single(Of<AttackDeclared>(played, 0)).Role);
        Assert.Equal(new GridPos(4, 3), played.Final.FindUnit(F)!.Pos);
        AssertReplays(played, script, seed);
    }

    [Fact]
    public void An_OA_with_a_Wicket_Shield_bash_replays_identically()
    {
        // M1-17d-2 (owner answer Q6 (b)): the hero holds only the Wicket Shield, so its OA is the shield bash, whose Heavy
        // Push moves the foe 2 squares to (3,3) and ends the step. The foe walks on to (4,3); on its turn the hero closes
        // in to (3,2) and bashes.
        const string Wicket = "item.shield.wicket_shield";
        Entry[] script =
        [
            Cmd(new MoveCommand(F, Direction.E)),
            Cmd(new MoveCommand(F, Direction.E)),
            Cmd(new EndTurnCommand(F)),
            Cmd(new MoveCommand(H, Direction.SE)),
            Cmd(new MoveCommand(H, Direction.SE)),
            Cmd(new MoveCommand(H, Direction.E)),
            Cmd(Command(H, F, AttackMode.Bash)),
            Cmd(new EndTurnCommand(H)),
        ];

        var (seed, played) = Seeded(x => OaScene(x, weapon: null, off: Wicket), script, p => CutShortByHeavyPush(p.Events[0]));
        Assert.False(Armour.IsStrainedBy(R, OaScene(seed, weapon: null, off: Wicket), H, R.FindItem(Wicket)!));

        var declared = Assert.Single(Of<AttackDeclared>(played, 0));
        Assert.Equal((AttackRole.Opportunity, AttackKind.Bash), (declared.Role, declared.AttackMode));
        Assert.Equal(new GridPos(4, 3), played.Final.FindUnit(F)!.Pos);
        AssertReplays(played, script, seed);
    }

    // --- M1-16e-2 Task 7 (lead's calls 7 and 8): Binding Parry. The hero holds Vowkeeper (a longsword: never Strained);
    // a successful Parry pushes the attacker 1 square away from the hero. ---

    private const string Vowkeeper = "item.weapon.vowkeeper";

    // ParryScene with Vowkeeper in place of the longsword.
    private static GameState VowScene(ulong seed, params (string Id, ReactionMode Mode)[] settings)
    {
        var s = GameState.Create(Open, [Set(Hero(1, 0, 0), settings), ToughFoe(2, 1, 0) with { Abilities = [Attack] }], seed);
        return InFight(Arm(R, s, H, Vowkeeper), F, H);
    }

    // The Binding Parry push in `entry`: one ForcedMoved of F by H, a Push of 1 from `from` to `to`.
    private static bool BoundBack(Played p, int entry, GridPos from, GridPos to) =>
        Of<ForcedMoved>(p, entry).SingleOrDefault() is { Kind: ForcedKind.Push, Squares: 1 } m
        && m.Causer == H && m.Moved == F && m.From == from && m.To == to;

    [Fact]
    public void A_Binding_Parry_replays_identically()
    {
        // An ask-me Parry suspends the foe's strike; the hero takes it, the hit becomes a miss, and the foe is pushed from
        // (1,0) to (2,0). The hero steps up and strikes on its turn.
        Entry[] script =
        [
            Cmd(Strike(F, H)),
            Answer(take: true),
            Cmd(new EndTurnCommand(F)),
            Cmd(new MoveCommand(H, Direction.E)),
            Cmd(Command(H, F)),
            Cmd(new EndTurnCommand(H)),
        ];

        var (seed, played) = Seeded(
            x => VowScene(x, (Parry, ReactionMode.AskMe)),
            script,
            p => Of<DecisionRequested>(p, 0).Any() && ParriedHit(RollOf(p, 1)) && BoundBack(p, 1, new GridPos(1, 0), new GridPos(2, 0)));

        Assert.Equal(new ReactionTaken(H, Parry), Assert.Single(Of<ReactionTaken>(played, 1)));
        Assert.True(GameState.RoundMarked(Apply(played, script, played.Initial, 0, 2).Final, F, RoundKeys.VerbMoved));
        AssertReplays(played, script, seed);
    }

    [Fact]
    public void An_OA_Binding_Parry_replays_identically()
    {
        // The hero (on its turn) at (2,1) steps W out of the reacting foe's zone; the foe's OA is parried automatically
        // (owner answer 11) and the foe is pushed from (3,1) to (4,1); the hero walks on, then the foe steps back W.
        Entry[] script =
        [
            Cmd(new MoveCommand(H, Direction.W)),
            Cmd(new MoveCommand(H, Direction.W)),
            Cmd(new EndTurnCommand(H)),
            Cmd(new MoveCommand(F, Direction.W)),
            Cmd(new EndTurnCommand(F)),
        ];

        GameState Make(ulong seed)
        {
            var s = GameState.Create(Open, [Hero(1, 2, 1), Reacting(ToughFoe(2, 3, 1) with { Abilities = [Attack] })], seed);
            return InFight(Arm(R, s, H, Vowkeeper), H, F);
        }

        var (seed, played) = Seeded(
            Make,
            script,
            p => Of<ReactionTaken>(p, 0).Contains(new ReactionTaken(H, Parry)) && !RollOf(p, 0).Hit
                && BoundBack(p, 0, new GridPos(3, 1), new GridPos(4, 1)));

        Assert.Equal(AttackRole.Opportunity, Assert.Single(Of<AttackDeclared>(played, 0)).Role);
        Assert.Equal(new GridPos(0, 1), played.Final.FindUnit(H)!.Pos);
        Assert.Equal(new GridPos(3, 1), played.Final.FindUnit(F)!.Pos);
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
    public void A_Forewarned_strike_replays_identically()
    {
        // M1-17f-2 Task 5 (AR 18: the replays cover the cap). ParryScene with the hero (slot 1, so pending) in the Ironwood
        // Vest: the foe's unarmed strike, a weapon attack, rolls at Disadvantage by Forewarned, so the ask-me Parry's
        // window is shut and nothing asks. Then the hero's turn.
        Entry[] script =
        [
            Cmd(Strike(F, H)),
            Cmd(new EndTurnCommand(F)),
            Cmd(Command(H, F)),
            Cmd(new EndTurnCommand(H)),
        ];

        GameState Make(ulong seed)
        {
            var s = GameState.Create(
                Open, [Set(Hero(1, 0, 0), (Parry, ReactionMode.AskMe)), ToughFoe(2, 1, 0) with { Abilities = [Attack] }], seed);
            s = Arm(R, s, H, Longsword);
            s = ItemFixtures.Seed(R, s, (ForewarnedTests.IronwoodVest, new ArmourSlot(H), 1)).State;
            return InFight(s, F, H);
        }

        // Tightened in M1-17g-2: the strike missed only because of Forewarned's disadvantage (its plain die, First, would
        // have hit). Reverting Forewarned already fails the RollMode clause.
        var (seed, played) = Seeded(
            Make,
            script,
            p => !Of<DecisionRequested>(p, 0).Any()
                && Of<AttackDeclared>(p, 0).Single().RollMode == RollMode.Disadvantage
                && RollOf(p, 0) is { Hit: false } r
                && WouldHitAtNormal(r));
        Assert.NotEqual(0UL, seed);

        Assert.Empty(Of<ReactionTaken>(played, 0));
        AssertReplays(played, script, seed);
    }

    // The plain die is First (Dice.cs: the first drawn is the plain die): at Normal only it is drawn.
    private static bool WouldHitAtNormal(AttackResult r) =>
        r.Roll.First != 1 && (r.Roll.First == 20 || r.Roll.First + (r.Total - r.Roll.Kept) >= r.Target);

    // --- The Pry scene (M1-17b): ParryScene's hero (1), who also holds the shield in set A off hand, its Parry on ask me;
    // the tough foe (2) strikes with a profile flail, whose Pry drops the hero's shield part from the AC the roll meets.
    // Enemies hold no items, and a save refuses a weapon set held by one (GameState.CheckLocation), so the flail is the
    // foe's MonsterAttackProfile item (keyed on (unit, ability), never saved) rather than an Arm in its hands. ---

    private const string Flail = "item.weapon.flail";

    private static readonly RulesContext PryR = RulesWith([AbilityFixtures.Opportunity(), TraitCharge, MonsterStrike])
        .WithMonsterProfiles([new MonsterAttackProfile(F, MonsterStrike.Id, 0, R.FindItem(Flail), false, null)]);

    private static GameState PryParryScene(ulong seed)
    {
        var s = GameState.Create(
            Open, [Set(Hero(1, 0, 0), (Parry, ReactionMode.AskMe)), ToughFoe(2, 1, 0) with { Abilities = [MonsterStrike.Id] }], seed);
        return InFight(Arm(PryR, s, H, Longsword, ItemFixtures.Shield), F, H);
    }

    [Fact]
    public void An_ask_me_Parry_on_a_Pry_strike_replays_identically()
    {
        // Pin: passes at HEAD (Tasks 5 and 7 built Pry); the target and VerbFired asserts fail if Pry is reverted. Positive
        // control: PryTests.An_ask_me_Parry_suspends_on_the_pried_target. The flail's strike suspends on the hero's ask-me
        // Parry (the split at 1 saves the frame, its target pried); the hero takes it; the strike resolves with Pry's
        // VerbFired.
        Entry[] script =
        [
            Cmd(new UseAbilityCommand(F, MonsterStrike.Id, new UnitsTarget([H]), null)),
            Answer(take: true),
            Cmd(new EndTurnCommand(F)),
        ];

        var (seed, played) = Seeded(PryParryScene, script, p => Of<DecisionRequested>(p, 0).Any(), PryR);

        var initial = played.Initial;
        Assert.Equal(2, Armour.ShieldPart(PryR, initial, H));
        var suspended = Snapshot.Load(Snapshot.Save(Apply(played, script, initial, 0, 1, PryR).Final)).Resolution!;
        Assert.Equal(Parry, suspended.Candidate);
        Assert.Equal(Armour.VisibleAC(PryR, initial, H) - Armour.ShieldPart(PryR, initial, H), suspended.Setup.Target);
        Assert.Equal(new ReactionTaken(H, Parry), Assert.Single(Of<ReactionTaken>(played, 1)));
        var pried = Assert.Single(Of<VerbFired>(played, 1), v => v.Verb == VerbIds.Pry);
        Assert.Equal((F, VerbResult.Applied), (pried.Source, pried.Result));
        Assert.Equal(new[] { H }, pried.Targets.ToArray());

        // The run resumed from the saved frame holds Pry's VerbFired, and its events are the uninterrupted run's.
        var whole = Canonical(played.Events.SelectMany(e => e));
        var (head, mid) = Apply(played, script, initial, 0, 1, PryR);
        var (tail, _) = Apply(played, script, Snapshot.Load(Snapshot.Save(mid)), 1, script.Length, PryR);
        Assert.Single(tail.OfType<VerbFired>(), v => v.Verb == VerbIds.Pry);
        Assert.Equal(whole, Canonical(head.Concat(tail)));

        AssertReplays(played, script, seed, PryR);
    }

    // --- M1-17e Task 4: a declined Parry resumes the window into tier 2 (lead's call 18; Review Focus 2). The ally (3) at
    // (0,1), beside the hero, holds Interpose on always. ---

    private static Unit Interposer() =>
        Set(Hero(3, 0, 1) with { Abilities = [.. Hero(3, 0, 1).Abilities.Append(InterposeTests.Interpose).Order(StringComparer.Ordinal)] },
            (InterposeTests.Interpose, ReactionMode.Always));

    // ParryScene with the hero's Parry on ask me, plus the ally.
    private static GameState ParryAllyScene(ulong seed)
    {
        var s = GameState.Create(
            Open, [Set(Hero(1, 0, 0), (Parry, ReactionMode.AskMe)), ToughFoe(2, 1, 0) with { Abilities = [Attack] }, Interposer()], seed);
        return InFight(Arm(R, s, H, Longsword), F, H, F2);
    }

    // PryParryScene plus the ally.
    private static GameState PryParryAllyScene(ulong seed)
    {
        var s = GameState.Create(
            Open,
            [Set(Hero(1, 0, 0), (Parry, ReactionMode.AskMe)), ToughFoe(2, 1, 0) with { Abilities = [MonsterStrike.Id] }, Interposer()],
            seed);
        return InFight(Arm(PryR, s, H, Longsword, ItemFixtures.Shield), F, H, F2);
    }

    [Fact]
    public void A_declined_Parry_then_Interpose_replays_identically()
    {
        // The foe's strike suspends on the hero's ask-me Parry; the hero declines; the resumed window walks tier 2 and the
        // ally Interposes. The split at 1 saves the frame; resumed from it, the events are the uninterrupted run's.
        Entry[] script =
        [
            Cmd(Strike(F, H)),
            Answer(take: false),
            Cmd(new EndTurnCommand(F)),
        ];

        var (seed, played) = Seeded(ParryAllyScene, script, p => Of<DecisionRequested>(p, 0).Any());

        Assert.Equal(new ReactionTaken(F2, InterposeTests.Interpose), Assert.Single(Of<ReactionTaken>(played, 1)));
        Assert.True(Apply(played, script, played.Initial, 0, 2).Final.FindUnit(F2)!.Budget.ReactionUsed);

        var whole = Canonical(played.Events.SelectMany(e => e));
        var (head, mid) = Apply(played, script, played.Initial, 0, 1);
        var (tail, _) = Apply(played, script, Snapshot.Load(Snapshot.Save(mid)), 1, script.Length);
        Assert.Single(tail.OfType<ReactionTaken>(), x => x.Reactor == F2);
        Assert.Equal(whole, Canonical(head.Concat(tail)));

        AssertReplays(played, script, seed);
    }

    [Fact]
    public void A_declined_Parry_on_a_Pry_strike_skips_Interpose()
    {
        // Lead's call 18 (critic S5): the decline branch replans before the window, so the resumed window reads the flail's
        // Pry and skips tier 2. Red without the pre-window replan: with the Ac default, the ally fires. pin: passes once it
        // compiles; control: A_declined_Parry_then_Interpose_replays_identically.
        Entry[] script =
        [
            Cmd(new UseAbilityCommand(F, MonsterStrike.Id, new UnitsTarget([H]), null)),
            Answer(take: false),
            Cmd(new EndTurnCommand(F)),
        ];

        var (seed, played) = Seeded(PryParryAllyScene, script, p => Of<DecisionRequested>(p, 0).Any(), PryR);

        var suspended = Snapshot.Load(Snapshot.Save(Apply(played, script, played.Initial, 0, 1, PryR).Final)).Resolution!;
        Assert.Equal(Parry, suspended.Candidate);
        Assert.Empty(Of<ReactionTaken>(played, 1));
        Assert.Equal(suspended.Setup.Target, RollOf(played, 1).Target);
        Assert.False(Apply(played, script, played.Initial, 0, 2, PryR).Final.FindUnit(F2)!.Budget.ReactionUsed);

        AssertReplays(played, script, seed, PryR);
    }

    [Fact]
    public void A_suspended_pried_strike_with_an_Interposer_resumes_from_a_load()
    {
        // M1-17e lead's call 9 (Review Focus 5): the Replan guard holds on both answers of a pried strike beside an
        // Interposer, since Pry never spends the Interposer and the resumed plan meets the recorded target and bonus. For
        // each answer, the original and the saved-and-loaded frame resume to the same state and events. pin: passes once
        // the guard holds; control: the guard's own full-suite run (WeaponFrameTests.A_resume_whose_setup_differs_from_
        // the_plan_throws is its red half).
        var (_, played) = Seeded(
            PryParryAllyScene, [Cmd(new UseAbilityCommand(F, MonsterStrike.Id, new UnitsTarget([H]), null))],
            p => Of<DecisionRequested>(p, 0).Any(), PryR);
        var asked = played.Final;
        Assert.NotNull(asked.Pending);
        Assert.Equal(Armour.VisibleAC(PryR, played.Initial, H) - Armour.ShieldPart(PryR, played.Initial, H), asked.Resolution!.Setup.Target);
        var loaded = Snapshot.Load(Snapshot.Save(asked));

        foreach (bool take in new[] { false, true })
        {
            var answer = new AnswerDecisionCommand(asked.Pending!.Id, take ? Resolution.Take : Resolution.Decline);
            var fromOriginal = Engine.Apply(asked, answer, PryR);
            var fromLoaded = Engine.Apply(loaded, answer, PryR);
            Assert.True(fromOriginal.Ok, fromOriginal.Error.ToString());
            Assert.True(fromLoaded.Ok, fromLoaded.Error.ToString());
            Assert.Equal(StateDigest.Bytes(fromOriginal.State), StateDigest.Bytes(fromLoaded.State));
            Assert.Equal(Canonical(fromOriginal.Events), Canonical(fromLoaded.Events));
            Assert.DoesNotContain(fromOriginal.Events.OfType<ReactionTaken>(), x => x.Reactor == F2);
            Assert.Single(fromOriginal.Events.OfType<VerbFired>(), v => v.Verb == VerbIds.Pry);
        }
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

    // --- M1-16d-2 Task 10 (lead's calls 22 and 25; W 21.2 :2237-2240): Receive rows. The Receive scene: the hero H (1,
    // Strength 2: the pike is heavy) at (0,0) with a pike; the tough foe F (2) at (3,0), on its turn. F's step W from
    // (3,0) to (2,0) enters the pike's reach 2 from outside the zone. Every state comes from engine-legal orthogonal
    // steps; no row reaches a distance-1 (haft) Receive (the Task 4 ruling). ---

    private const string Pike = "item.weapon.pike";
    private const string Receive = "verb.receive";
    private static readonly GridPos Entered = new(2, 0);

    // M1-16e-3 Task 9: `pike` and `rules` arm the Keep Back pike under KeepBackR.
    private static GameState ReceiveScene(
        ulong seed, Func<Unit, Unit>? hero = null, Unit? foe = null, string pike = Pike, RulesContext? rules = null)
    {
        var h = Hero(1, 0, 0, str: 2);
        var s = GameState.Create(Open, [hero is null ? h : hero(h), foe ?? ToughFoe(2, 3, 0)], seed);
        return InFight(Arm(rules ?? R, s, H, pike), F, H);
    }

    // `u` also holding TraitCharge (ordinal), on the off-turn onHit `policy`.
    private static Unit Charged(Unit u, OnHitPolicy policy = OnHitPolicy.Never) =>
        u with { Abilities = [.. u.Abilities.Append(TraitChargeId).Order(StringComparer.Ordinal)], OffTurnOnHit = policy };

    // H's Receive in `entry`: its ReactionTaken, then an AttackDeclared with the Receive role and `weapon` (the pike), on F
    // (or `target`).
    private static bool Received(Played p, int entry, UnitId? target = null, string weapon = Pike) =>
        Of<ReactionTaken>(p, entry).Contains(new ReactionTaken(H, Receive))
        && Of<AttackDeclared>(p, entry).SingleOrDefault(d => d.Source == H) is { Role: AttackRole.Receive, Weapon: var w } d
        && w == weapon
        && d.Target == (target ?? F);

    // H's one attack roll in `entry`.
    private static AttackResult HRoll(Played p, int entry) => Of<AttackRolled>(p, entry).Single(a => a.Attacker == H).Result;

    // The Receive's event order (lead's call 10) in `entry`, unparried: ReactionTaken(H, verb.receive), AttackDeclared
    // (Role: Receive), AttackRolled.
    private static void AssertReceiveOrder(Played p, int entry)
    {
        var events = p.Events[entry];
        int taken = events.IndexOf(new ReactionTaken(H, Receive));
        Assert.True(taken >= 0);
        Assert.Equal(AttackRole.Receive, Assert.IsType<AttackDeclared>(events[taken + 1]).Role);
        Assert.Equal(H, Assert.IsType<AttackRolled>(events[taken + 2]).Attacker);
    }

    // F steps in and is Received; then F ends its turn, H strikes back at reach 2 and ends its turn.
    private static readonly Entry[] ReceiveScript =
    [
        Cmd(new MoveCommand(F, Direction.W)),
        Cmd(new EndTurnCommand(F)),
        Cmd(Command(H, F)),
        Cmd(new EndTurnCommand(H)),
    ];

    [Fact]
    public void A_Receive_replays_identically()
    {
        // Pin: passes at HEAD (Tasks 4-9 built the Receive). A plain hit.
        var (seed, played) = Seeded(x => ReceiveScene(x), ReceiveScript, p => Received(p, 0) && HRoll(p, 0) is { Hit: true, Crit: false });

        AssertReceiveOrder(played, 0);
        Assert.Contains(played.Events[0], e => e is DamageRolled);
        Assert.Equal(Entered, Apply(played, ReceiveScript, played.Initial, 0, 1).Final.FindUnit(F)!.Pos);
        Assert.True(Apply(played, ReceiveScript, played.Initial, 0, 1).Final.FindUnit(H)!.Budget.ReactionUsed);
        AssertReplays(played, ReceiveScript, seed);
    }

    [Fact]
    public void A_missed_Receive_replays_identically()
    {
        // Pin: passes at HEAD. A miss: the reaction is spent, no damage is rolled.
        var (seed, played) = Seeded(x => ReceiveScene(x), ReceiveScript, p => Received(p, 0) && !HRoll(p, 0).Hit);

        Assert.DoesNotContain(played.Events[0], e => e is DamageRolled);
        Assert.True(Apply(played, ReceiveScript, played.Initial, 0, 1).Final.FindUnit(H)!.Budget.ReactionUsed);
        AssertReplays(played, ReceiveScript, seed);
    }

    // No parried-Receive row (brief's A_parried_Receive_replays_identically): a Parry needs a weapon in the mover's active
    // set, and only a party unit may hold a weapon-set item (GameState's item validation; Snapshot.Load refuses the state),
    // while a Receive's mover must be hostile to its party reactor. So no saveable M1 state has a Receive the mover
    // parries; ReceiveTests and WeaponPreviewTests pin the parried Receive on unsaved fixture states.

    // The ask-me script: F's step suspends after it (an Enter frame); H answers.
    private static Entry[] AskScript(bool take) =>
    [
        Cmd(new MoveCommand(F, Direction.W)),
        Answer(take),
        Cmd(new EndTurnCommand(F)),
        Cmd(Command(H, F)),
        Cmd(new EndTurnCommand(H)),
    ];

    // The split at k = 1 saves the Enter frame, F on the square it entered, and no d20 drawn in entry 0.
    private static void AssertEnterFrame(Played played, Entry[] script, RulesContext? rules = null)
    {
        Assert.Empty(played.Events[0].OfType<AttackRolled>());
        Assert.Single(played.Events[0].OfType<DecisionRequested>());
        var mid = Apply(played, script, played.Initial, 0, 1, rules).Final;
        string saved = Snapshot.Save(mid);
        Assert.Contains("\"phase\":\"Enter\"", saved);
        var frame = Snapshot.Load(saved).Moving!;
        Assert.Equal((F, Direction.W, H, Receive, MovePhase.Enter), (frame.Mover, frame.Dir, frame.Reactor, frame.Candidate, frame.Phase));
        Assert.Equal(Entered, mid.FindUnit(F)!.Pos);
    }

    [Fact]
    public void An_ask_me_Receive_replays_identically()
    {
        // Pin: passes at HEAD (Task 7). H's Receive is on ask me; it takes the Receive and hits.
        var script = AskScript(take: true);
        var (seed, played) = Seeded(
            x => ReceiveScene(x, h => Set(h, (Receive, ReactionMode.AskMe))),
            script,
            p => Of<DecisionRequested>(p, 0).Any() && Received(p, 1) && HRoll(p, 1).Hit);

        AssertEnterFrame(played, script);
        Assert.Equal(new ReactionTaken(H, Receive), Assert.Single(Of<ReactionTaken>(played, 1)));
        AssertReplays(played, script, seed);
    }

    [Fact]
    public void A_declined_ask_me_Receive_replays_identically()
    {
        // Pin: passes at HEAD (Task 7). H declines: no attack, the reaction is kept; H strikes on its own turn instead.
        var script = AskScript(take: false);
        var (seed, played) = Seeded(
            x => ReceiveScene(x, h => Set(h, (Receive, ReactionMode.AskMe))),
            script,
            p => Of<DecisionRequested>(p, 0).Any() && Of<AttackDeclared>(p, 3).Any());

        AssertEnterFrame(played, script);
        Assert.Empty(Of<ReactionTaken>(played, 1));
        Assert.Empty(Of<AttackDeclared>(played, 1));
        Assert.False(Apply(played, script, played.Initial, 0, 2).Final.FindUnit(H)!.Budget.ReactionUsed);
        AssertReplays(played, script, seed);
    }

    [Fact]
    public void A_Receive_kill_replays_identically()
    {
        // Pin: passes at HEAD. A 1-HP foe dies to the Receive after its step, which ends the fight; H then walks off.
        Entry[] script =
        [
            Cmd(new MoveCommand(F, Direction.W)),
            Cmd(new MoveCommand(H, Direction.S)),
        ];

        var (seed, played) = Seeded(
            x => ReceiveScene(x, foe: Foe(2, 3, 0) with { Hp = 1 }),
            script,
            p => Received(p, 0) && Of<UnitDied>(p, 0).Any());

        Assert.Equal(new UnitDied(F, Entered), Assert.Single(Of<UnitDied>(played, 0)));
        Assert.Single(Of<CombatEnded>(played, 0));
        Assert.Null(played.Final.Combat);
        AssertReplays(played, script, seed);
    }

    [Fact]
    public void An_off_turn_charge_on_a_Receive_replays_identically()
    {
        // Pin: passes at HEAD (Task 3). H holds TraitCharge; the policy command sets its off-turn onHit to always, so the
        // Receive hit pays the charge inline (after its AttackRolled). The positive control: the same seed without the
        // command Receives and pays nothing.
        // H makes no own-turn attack: its own-turn hit would ask the onHit choice (W 7.5 step 7), which is not this row's.
        Entry[] script =
        [
            Cmd(new SetOnHitPolicyCommand(H, OnHitPolicy.Always)),
            Cmd(new MoveCommand(F, Direction.W)),
            Cmd(new EndTurnCommand(F)),
            Cmd(new EndTurnCommand(H)),
        ];

        var (seed, played) = Seeded(
            x => ReceiveScene(x, h => Charged(h)),
            script,
            p => Received(p, 1) && HRoll(p, 1) is { Hit: true, Crit: false });

        var events = played.Events[1];
        var paid = Assert.Single(events.OfType<AbilityCostPaid>());
        Assert.Equal((H, TraitChargeId), (paid.User, paid.AbilityId));
        Assert.True(events.IndexOf(events.OfType<AttackRolled>().Single()) < events.IndexOf(paid));
        Assert.Contains("\"setOnHitPolicy\"", new CommandLog(seed, [.. played.Commands.OfType<Command>()]).Save());
        var control = Play(ReceiveScene(seed, h => Charged(h)), [.. script.Skip(1)]);
        Assert.True(Received(control, 0));
        Assert.Empty(control.Events[0].OfType<AbilityCostPaid>());
        AssertReplays(played, script, seed);
    }

    [Fact]
    public void A_shared_reaction_replays_across_rounds()
    {
        // Pin: passes at HEAD (W 8: Receive and the OA share the round's one reaction). Round 1: F enters and is
        // Received; F leaves with no OA (the reaction is spent); F enters again, no Receive. H's reaction resets at its
        // turn start. Round 2: F leaves and the pike OA fires at reach 2.
        Entry[] script =
        [
            Cmd(new MoveCommand(F, Direction.W)),
            Cmd(new MoveCommand(F, Direction.E)),
            Cmd(new MoveCommand(F, Direction.W)),
            Cmd(new EndTurnCommand(F)),
            Cmd(new EndTurnCommand(H)),
            Cmd(new MoveCommand(F, Direction.E)),
        ];

        var (seed, played) = Seeded(
            x => ReceiveScene(x, Reacting),
            script,
            p => Received(p, 0) && Of<AttackDeclared>(p, 5).Any(d => d.Source == H));

        Assert.DoesNotContain(Of<AttackDeclared>(played, 1), d => d.Source == H);
        Assert.DoesNotContain(Of<AttackDeclared>(played, 2), d => d.Source == H);
        Assert.Empty(Of<ReactionTaken>(played, 1));
        Assert.Empty(Of<ReactionTaken>(played, 2));
        var oa = Of<AttackDeclared>(played, 5).Single(d => d.Source == H);
        Assert.Equal((AttackRole.Opportunity, Pike, F), (oa.Role, oa.Weapon, oa.Target));
        Assert.Equal(new GridPos(3, 0), played.Final.FindUnit(F)!.Pos);
        AssertReplays(played, script, seed);
    }

    // Fight 2 of the Receive rows: a tough foe F2 (3) at (3,0), outside H's reach, then ItemFixtures.Fight on its turn.
    // (SecondFight's foe stands at (0,1), inside the zone, so it could not enter the reach from outside.)
    private static (ImmutableArray<GameEvent>, GameState) SecondReceiveFight(GameState s)
    {
        Assert.Null(s.Combat);
        return ([], InFight(s with { Units = s.Units.Add(ToughFoe(3, 3, 0)) }, F2, H));
    }

    [Fact]
    public void Receive_and_onHit_policies_replay_across_two_fights()
    {
        // Pin: passes at HEAD (W 21.2 :2237 "across fights with ... Receive"; AB 7.3: a setting lasts for the run). Fight
        // 1, on the defaults: a 1-HP F is Received and dies, ending the fight; nothing is paid (onHit never). Between
        // fights: Receive to never, onHit to always. Fight 2: F2 enters and is not Received; it leaves, and the OA hit pays
        // TraitCharge inline (pool.fight is unspent: fight 1 paid nothing).
        Entry[] script =
        [
            Cmd(new MoveCommand(F, Direction.W)),
            Cmd(new SetReactionPolicyCommand(H, Receive, ReactionMode.Never)),
            Cmd(new SetOnHitPolicyCommand(H, OnHitPolicy.Always)),
            new(Fixture: SecondReceiveFight),
            Cmd(new MoveCommand(F2, Direction.W)),
            Cmd(new MoveCommand(F2, Direction.E)),
            Cmd(new EndTurnCommand(F2)),
        ];

        var (seed, played) = Seeded(
            x => ReceiveScene(x, h => Charged(Reacting(h)), Foe(2, 3, 0) with { Hp = 1 }),
            script,
            p => Received(p, 0) && Of<UnitDied>(p, 0).Any()
                && Of<AbilityCostPaid>(p, 5).Any(c => c.User == H && c.AbilityId == TraitChargeId));

        Assert.Single(Of<CombatEnded>(played, 0));
        Assert.Empty(Of<AbilityCostPaid>(played, 0));
        Assert.Empty(Of<ReactionTaken>(played, 4));
        Assert.Empty(Of<AttackDeclared>(played, 4));
        Assert.False(Apply(played, script, played.Initial, 0, 5).Final.FindUnit(H)!.Budget.ReactionUsed);
        var leave = played.Events[5];
        Assert.Equal(AttackRole.Opportunity, leave.OfType<AttackDeclared>().Single(d => d.Source == H).Role);
        var paid = leave.OfType<AbilityCostPaid>().Single();
        Assert.True(leave.IndexOf(leave.OfType<AttackRolled>().Single()) < leave.IndexOf(paid));
        var final = played.Final.FindUnit(H)!;
        Assert.Equal(new ReactionSetting(Receive, ReactionMode.Never), Assert.Single(final.Reactions));
        Assert.Equal(OnHitPolicy.Always, final.OffTurnOnHit);
        Assert.Equal(played.Initial.FightCount + 1, played.Final.FightCount);
        AssertReplays(played, script, seed);
    }

    // --- Exploit on a Receive (lead's call 25): the finesse pike, wielded by a Hidden hero (Dexterity +3, Strength 1)
    // holding the fixture OA. Every attack by H ends its Hidden, so a fixture step re-inserts Hidden before each later
    // attack that must Exploit. ---

    private static readonly RulesContext PikeR = FinessePikeRulesWith([AbilityFixtures.Opportunity()]);

    private static GameState HideH(GameState s) =>
        Conditions.Insert(PikeR, s, Conditions.HiddenId, H, new EffectSource(H), ConditionInsert.None).Next;

    private static GameState FinesseScene(ulong seed)
    {
        var s = GameState.Create(Open, [Reacting(Hero(1, 0, 0, str: 1, dex: 3)), ToughFoe(2, 3, 0)], seed);
        return HideH(InFight(Arm(PikeR, s, H, Pike), F, H));
    }

    // H's attack in `entry` was a Dexterity roll at advantage with the pike, and applied Exploit.
    private static bool Exploited(Played p, int entry) =>
        Of<AttackDeclared>(p, entry).SingleOrDefault(d => d.Source == H) is { RollMode: RollMode.Advantage, Ability: Ability.Dexterity, Weapon: Pike }
        && Of<ExploitApplied>(p, entry).Any(e => e.Source == H);

    [Fact]
    public void An_Exploit_on_a_Receive_replays_identically()
    {
        // Pin: passes at HEAD (Task 5). Round 1: the Hidden H Receives F with Exploit (keyed on F's turn). Hidden again,
        // H Exploits on its own turn (its own turn id). Round 2: Hidden again, F leaves and H's OA Exploits (F's new turn).
        Entry[] script =
        [
            Cmd(new MoveCommand(F, Direction.W)),
            Cmd(new EndTurnCommand(F)),
            new(Fixture: s => ([], HideH(s))),
            Cmd(Command(H, F)),
            Cmd(new EndTurnCommand(H)),
            new(Fixture: s => ([], HideH(s))),
            Cmd(new MoveCommand(F, Direction.E)),
        ];

        var (seed, played) = Seeded(
            FinesseScene,
            script,
            p => Received(p, 0) && Exploited(p, 0) && Exploited(p, 3) && Exploited(p, 6),
            PikeR);

        Assert.Equal(AttackRole.Receive, Of<AttackDeclared>(played, 0).Single().Role);
        Assert.Equal(AttackRole.Opportunity, Of<AttackDeclared>(played, 6).Single().Role);
        Assert.Contains(played.Events[0], e => e is ConditionEnded { ConditionId: Conditions.HiddenId, Holder.Value: 1 });
        AssertReplays(played, script, seed, PikeR);
    }

    // --- M1-16e-3 Task 9 (W 21.2 :2259-2262; owner answer 17; lead's calls 9, 11 and 19; Q7): the Keep Back rows. The
    // Receive scene with the Keep Back pike (ChargeFixtures.KeepBackPike: prop.keep_back, a rest pool of 2, granting the
    // reactionOnly ability.item.keep_back, which pushes 1, verb-sourced). H's off-turn onHit policy is always (Q7), set by
    // the policy command or on the unit. Each row is "pin: passes at HEAD" (Tasks 6b-8 built Keep Back); each first
    // asserts its push (KeptBack), so it fails if Keep Back is off, and AssertReplays splits it at every k, so the item's
    // pool spends round-trip through Snapshot and the command log. ---

    private const string KeepBackId = "ability.item.keep_back";
    private const string KeepBackPool = "prop.keep_back";

    // The Keep Back rules: R's records on ChargeFixtures' content. Qualified: a bare RulesWith binds to WeaponFixtures.
    private static readonly RulesContext KeepBackR = ChargeFixtures.RulesWith([AbilityFixtures.Opportunity(), TraitCharge]);

    // F pushed 1 from Entered, away from H at (0,0).
    private static readonly GridPos KeptBackTo = new(3, 0);

    private static ItemInstance HMain(GameState s) => Inventory.At(s, new WeaponSetSlot(H, WeaponSetId.A, Hand.Main))!;

    // The scene holds the Keep Back pike, unStrained (Global Constraints, test hygiene).
    private static void AssertKeepBackPike(GameState s)
    {
        Assert.Equal(ChargeFixtures.KeepBackPike, HMain(s).Record);
        Assert.False(Weapons.IsStrained(KeepBackR, s, H, KeepBackR.FindItem(ChargeFixtures.KeepBackPike)!));
    }

    // H's Keep Back in `entry` on `target`: right after H's AttackRolled, AbilityCostPaid(H, keep_back) then
    // ItemChargeSpent on the pike `item`; then one ForcedMoved, a verb-sourced push of 1 from `from` to `to`.
    private static void AssertKeptBack(Played p, int entry, UnitId target, int item, GridPos from, GridPos to)
    {
        var events = p.Events[entry];
        var push = Assert.Single(events.OfType<ForcedMoved>());
        Assert.Equal((H, target, ForcedKind.Push, from, to, 1), (push.Causer, push.Moved, push.Kind, push.From, push.To, push.Squares));
        int rolled = events.IndexOf(events.OfType<AttackRolled>().Single(a => a.Attacker == H));
        var paid = Assert.IsType<AbilityCostPaid>(events[rolled + 1]);
        Assert.Equal((H, KeepBackId), (paid.User, paid.AbilityId));
        Assert.Equal(new ItemChargeSpent(H, item, KeepBackPool), events[rolled + 2]);
        Assert.True(rolled + 2 < events.IndexOf(push));
    }

    // No Keep Back in `entry`: no Keep Back cost, no item spend, no forced move.
    private static void AssertNoKeepBack(Played p, int entry)
    {
        Assert.DoesNotContain(Of<AbilityCostPaid>(p, entry), c => c.AbilityId == KeepBackId);
        Assert.Empty(Of<ItemChargeSpent>(p, entry));
        Assert.Empty(Of<ForcedMoved>(p, entry));
    }

    // The pike's pools: Keep Back's alone, spent `spent` times (an ImmutableArray compares by reference, so as an array).
    private static void AssertSpent(int spent, ImmutableArray<PoolSpend> pools) =>
        Assert.Equal(new[] { new PoolSpend(KeepBackPool, spent) }, pools.ToArray());

    private static ImmutableArray<PoolSpend> PoolsAt(Played p, Entry[] script, int k) =>
        HMain(Apply(p, script, p.Initial, 0, k, KeepBackR).Final).Pools;

    [Fact]
    public void A_Keep_Back_Receive_push_replays_identically()
    {
        // Pin: passes at HEAD (Tasks 6b-8). W 21.2 "a Receive hit that pushes the mover": the policy command sets H's
        // off-turn onHit to always; F steps W into the ring and H's Receive hit pays Keep Back and pushes F back to (3,0),
        // which ends F's walk (lead's call 19). F moves on from the pushed square (no Receive: the reaction is spent), ends
        // its turn, and H strikes on its turn (reactionOnly: no Keep Back) and ends it. The positive control: the same
        // seed's step with no policy command Receives and pushes nothing.
        Entry[] script =
        [
            Cmd(new SetOnHitPolicyCommand(H, OnHitPolicy.Always)),
            Cmd(new MoveCommand(F, Direction.W)),
            Cmd(new MoveCommand(F, Direction.W)),
            Cmd(new EndTurnCommand(F)),
            Cmd(Command(H, F)),
            Cmd(new EndTurnCommand(H)),
        ];

        var (seed, played) = Seeded(
            x => ReceiveScene(x, pike: ChargeFixtures.KeepBackPike, rules: KeepBackR),
            script,
            p => Received(p, 1, weapon: ChargeFixtures.KeepBackPike) && HRoll(p, 1) is { Hit: true, Crit: false },
            KeepBackR);

        AssertKeepBackPike(played.Initial);
        int pike = HMain(played.Initial).Id;
        AssertReceiveOrder(played, 1);
        AssertKeptBack(played, 1, F, pike, Entered, KeptBackTo);

        // The ended walk: F's only moves in entry 1 are its step and the push.
        Assert.Equal(
            [new UnitMoved(F, new GridPos(3, 0), Entered), new UnitMoved(F, Entered, KeptBackTo)],
            Of<UnitMoved>(played, 1).Where(m => m.Unit == F));
        var pushed = Apply(played, script, played.Initial, 0, 2, KeepBackR).Final;
        Assert.Equal(KeptBackTo, pushed.FindUnit(F)!.Pos);
        Assert.True(GameState.RoundMarked(pushed, F, RoundKeys.VerbMoved));
        Assert.Null(pushed.Pending);
        Assert.Empty(PoolsAt(played, script, 1));
        AssertSpent(1, PoolsAt(played, script, 2));

        // F moves on; H's own-turn hit or miss never offers Keep Back.
        Assert.Empty(Of<ReactionTaken>(played, 2));
        Assert.Equal(Entered, played.Final.FindUnit(F)!.Pos);
        Assert.Single(Of<AttackDeclared>(played, 4));
        AssertNoKeepBack(played, 4);
        AssertSpent(1, HMain(played.Final).Pools);

        var control = Play(ReceiveScene(seed, pike: ChargeFixtures.KeepBackPike, rules: KeepBackR), [script[1]], KeepBackR);
        Assert.True(Received(control, 0, weapon: ChargeFixtures.KeepBackPike) && HRoll(control, 0).Hit);
        AssertNoKeepBack(control, 0);
        AssertReplays(played, script, seed, KeepBackR);
    }

    // The OA scene of the two-fight row: F (2, 6 HP) starts at Entered, inside H's ring; F's step SE to (3,1) leaves it.
    private static GameState KeepBackOaScene(ulong seed) =>
        ReceiveScene(seed, Reacting, Foe(2, Entered.X, Entered.Y) with { Hp = 6 }, ChargeFixtures.KeepBackPike, KeepBackR);

    // Fight 2's foe: the tough foe F2 (3) at (3,0), 2 squares from H on (1,0), added once fight 1 is over. No fixture
    // starts fight 2 (InFight runs no FightReady): H's opener does.
    private static (ImmutableArray<GameEvent>, GameState) KeepBackFoe2(GameState s)
    {
        // Still in fight 1 (F lived): F2 is not added, so H's opener is refused and the seed search moves on.
        return ([], s.Combat is null ? s with { Units = s.Units.Add(ToughFoe(3, 3, 0)) } : s);
    }

    [Fact]
    public void A_Keep_Back_OA_and_pool_replay_across_two_fights()
    {
        // Pin: passes at HEAD (Tasks 6b-8). W 21.2 "Keep Back" across fights. Fight 1: F leaves H's ring and H's pike OA
        // hit pays Keep Back and pushes F to (3,0), which cancels the step (lead's call 19; F never reaches (3,1)). H
        // closes to (1,0) and kills F, ending fight 1. Fight 2 is started by H's opener on F2, so Turns.BeginCombat runs
        // FightReady inside the script: the rest pool keeps its spend. F2, first in initiative, leaves the ring; the OA
        // hit spends the pool's second use and pushes F2 to (4,0), cancelling its step. In round 2, F2 steps back in and
        // H's Receive hit pays nothing: the pool is empty.
        Entry[] script =
        [
            Cmd(new SetOnHitPolicyCommand(H, OnHitPolicy.Always)),
            Cmd(new MoveCommand(F, Direction.SE)),
            Cmd(new EndTurnCommand(F)),
            Cmd(new MoveCommand(H, Direction.E)),
            Cmd(Command(H, F)),
            new(Fixture: KeepBackFoe2),
            Cmd(Command(H, F2)),
            Cmd(new MoveCommand(F2, Direction.SE)),
            Cmd(new EndTurnCommand(F2)),
            Cmd(new EndTurnCommand(H)),
            Cmd(new MoveCommand(F2, Direction.W)),
        ];

        static bool Oa(Played p, int entry, UnitId target) =>
            Of<AttackDeclared>(p, entry).SingleOrDefault(d => d.Source == H) is { Role: AttackRole.Opportunity, Target: var t }
            && t == target
            && HRoll(p, entry) is { Hit: true, Crit: false };

        var (seed, played) = Seeded(
            KeepBackOaScene,
            script,
            p => Oa(p, 1, F) && !Of<UnitDied>(p, 1).Any()
                && Of<UnitDied>(p, 4).Any()
                && Oa(p, 7, F2)
                && Received(p, 10, F2, ChargeFixtures.KeepBackPike) && HRoll(p, 10) is { Hit: true, Crit: false },
            KeepBackR);

        AssertKeepBackPike(played.Initial);
        int pike = HMain(played.Initial).Id;

        // Fight 1: the OA push is F's only move, and the step is not taken.
        AssertKeptBack(played, 1, F, pike, Entered, KeptBackTo);
        Assert.Equal([new UnitMoved(F, Entered, KeptBackTo)], Of<UnitMoved>(played, 1).Where(m => m.Unit == F));
        AssertSpent(1, PoolsAt(played, script, 2));
        Assert.Equal(new UnitDied(F, KeptBackTo), Assert.Single(Of<UnitDied>(played, 4)));
        Assert.Single(Of<CombatEnded>(played, 4));

        // Fight 2's opener begins combat in the script; the rest pool survives the real refill.
        Assert.Null(Apply(played, script, played.Initial, 0, 5, KeepBackR).Final.Combat);
        Assert.Single(Of<CombatStarted>(played, 6));
        var opened = Apply(played, script, played.Initial, 0, 7, KeepBackR).Final;
        // The initial state is already in fight 1 (InFight raises the count), so the opener's fight is the next one.
        Assert.Equal(played.Initial.FightCount + 1, opened.FightCount);
        AssertSpent(1, HMain(opened).Pools);
        AssertNoKeepBack(played, 6);

        // The second spend: F2's step is cancelled by the push.
        AssertKeptBack(played, 7, F2, pike, new GridPos(3, 0), new GridPos(4, 0));
        Assert.Equal([new UnitMoved(F2, new GridPos(3, 0), new GridPos(4, 0))], Of<UnitMoved>(played, 7).Where(m => m.Unit == F2));
        AssertSpent(2, PoolsAt(played, script, 8));

        // The third hit pays nothing and pushes nothing.
        AssertNoKeepBack(played, 10);
        Assert.Equal(new GridPos(3, 0), played.Final.FindUnit(F2)!.Pos);
        AssertSpent(2, HMain(played.Final).Pools);
        AssertReplays(played, script, seed, KeepBackR);
    }

    [Fact]
    public void An_ask_me_Receive_with_Keep_Back_replays_identically()
    {
        // Pin: passes at HEAD (Tasks 6b-8). H's Receive is on ask me and its off-turn onHit on always: F's step suspends
        // on the Enter frame (the split at k = 1 saves it, before the push, with the pool unspent); H takes the Receive,
        // hits, pays Keep Back and pushes F. F moves on, and H strikes on its turn.
        Entry[] script =
        [
            Cmd(new MoveCommand(F, Direction.W)),
            Answer(take: true),
            Cmd(new MoveCommand(F, Direction.W)),
            Cmd(new EndTurnCommand(F)),
            Cmd(Command(H, F)),
            Cmd(new EndTurnCommand(H)),
        ];

        var (seed, played) = Seeded(
            x => ReceiveScene(
                x, h => Set(h, (Receive, ReactionMode.AskMe)) with { OffTurnOnHit = OnHitPolicy.Always },
                pike: ChargeFixtures.KeepBackPike, rules: KeepBackR),
            script,
            p => Of<DecisionRequested>(p, 0).Any()
                && Received(p, 1, weapon: ChargeFixtures.KeepBackPike) && HRoll(p, 1) is { Hit: true, Crit: false },
            KeepBackR);

        AssertKeepBackPike(played.Initial);
        AssertEnterFrame(played, script, KeepBackR);
        AssertNoKeepBack(played, 0);
        Assert.Empty(PoolsAt(played, script, 1));
        AssertKeptBack(played, 1, F, HMain(played.Initial).Id, Entered, KeptBackTo);
        Assert.Equal(KeptBackTo, Apply(played, script, played.Initial, 0, 2, KeepBackR).Final.FindUnit(F)!.Pos);
        AssertSpent(1, HMain(played.Final).Pools);
        AssertNoKeepBack(played, 4);
        AssertReplays(played, script, seed, KeepBackR);
    }

    // --- M1-16e-4 Task 10 (W 21.2 :2263-2266; RM:1621; Critic S5): Kiter's Step and Lunging. The Kiter scene: the party
    // archer H (1, Strength 1) at (5,1) holds ChargeFixtures.KitersCrossbow in its active main hand; the tough foe F (2,
    // holding act.attack) at (3,1), on its turn, steps E to (4,1), adjacent to H from distance 2, and H steps 1 square
    // away. The party ally A (3) at (4,2) is a unit F can strike. Kiter's Step is on its default, always (answer 30). ---

    private static readonly UnitId A = new(3);
    private const string Kiter = PropertyRules.KitersStepId;

    // The Kiter and Lunging rules: the fixture OA on ChargeFixtures' content (the Kiter crossbow; Forager's Spear is shipped).
    private static readonly RulesContext KiterR = ChargeFixtures.RulesWith([AbilityFixtures.Opportunity()]);

    private static readonly GridPos KiterFrom = new(5, 1);
    private static readonly GridPos KiterTo = new(6, 1);

    private static GameState KiterScene(ulong seed, Unit? foe = null)
    {
        var s = GameState.Create(
            Open, [Hero(1, KiterFrom.X, KiterFrom.Y, str: 1), foe ?? ToughFoe(2, 3, 1) with { Abilities = [Attack] }, Hero(3, 4, 2)], seed);
        s = Arm(KiterR, s, H, ChargeFixtures.KitersCrossbow);
        return InFight(s, F, H, A);
    }

    private static ItemInstance Bow(GameState s) => HMain(s);

    // The Kiter scene's crossbow, unStrained, and H's Kiter's Step on its default (asserted once per row).
    private static void AssertKiterScene(GameState s, UnitId kiter)
    {
        var bow = Inventory.At(s, new WeaponSetSlot(kiter, WeaponSetId.A, Hand.Main))!;
        Assert.Equal(ChargeFixtures.KitersCrossbow, bow.Record);
        Assert.False(Weapons.IsStrained(KiterR, s, kiter, KiterR.FindItem(ChargeFixtures.KitersCrossbow)!));
        Assert.Equal(ReactionMode.Always, Reactions.Mode(KiterR, s, kiter, Kiter));
    }

    // `kiter`'s Kiter's Step in `entry`: exactly ReactionTaken, ItemChargeSpent on `bow`, UnitMoved(from, to), in a row.
    private static void AssertKited(Played p, int entry, UnitId kiter, int bow, GridPos from, GridPos to)
    {
        var events = p.Events[entry];
        int taken = events.IndexOf(new ReactionTaken(kiter, Kiter));
        Assert.True(taken >= 0, $"entry {entry}: no Kiter's Step");
        Assert.Equal(new ItemChargeSpent(kiter, bow, Kiter), events[taken + 1]);
        Assert.Equal(new UnitMoved(kiter, from, to), events[taken + 2]);
    }

    private static int KiterCount(Played p, UnitId kiter) =>
        p.Events.SelectMany(e => e).Count(e => e == new ReactionTaken(kiter, Kiter));

    [Fact]
    public void Kiters_Step_on_a_split_move_replays_identically()
    {
        // pin: passes at HEAD (Tasks 5-6 built the walk). W 21.2 "Kiter's Step on a split move": F steps E to (4,1), adjacent
        // to H, and H steps to (6,1). F strikes A (the segment ends), then steps E to (5,1), adjacent to H again from
        // distance 2: no second Kiter's Step, as the reaction is used and the rest pool is empty.
        Entry[] script =
        [
            Cmd(new MoveCommand(F, Direction.E)),
            Cmd(Strike(F, A)),
            Cmd(new MoveCommand(F, Direction.E)),
            Cmd(new EndTurnCommand(F)),
        ];

        var (seed, played) = Seeded(x => KiterScene(x), script, p => Of<AttackDeclared>(p, 1).Any(d => d.Source == F), KiterR);

        AssertKiterScene(played.Initial, H);
        int bow = Bow(played.Initial).Id;
        AssertKited(played, 0, H, bow, KiterFrom, KiterTo);
        var kited = Apply(played, script, played.Initial, 0, 1, KiterR).Final;
        Assert.True(kited.FindUnit(H)!.Budget.ReactionUsed);
        Assert.Equal(0, ItemPools.Current(KiterR, kited, Bow(kited), Kiter));

        // The second approach: F ends adjacent to H from distance 2, and nothing is offered.
        Assert.Equal([new UnitMoved(F, new GridPos(4, 1), new GridPos(5, 1))], Of<UnitMoved>(played, 2));
        Assert.Equal(2, GridPos.Distance(new GridPos(4, 1), KiterTo));
        Assert.Equal(1, GridPos.Distance(new GridPos(5, 1), KiterTo));
        Assert.Empty(Of<ReactionTaken>(played, 2));
        Assert.Equal(1, KiterCount(played, H));
        Assert.Equal(KiterTo, played.Final.FindUnit(H)!.Pos);
        AssertReplays(played, script, seed, KiterR);
    }

    public static TheoryData<bool> TakeRows => [true, false];

    [Theory]
    [MemberData(nameof(TakeRows))]
    public void An_ask_me_Kiters_Step_saved_mid_frame_replays_identically(bool take)
    {
        // pin: passes at HEAD (Task 6). H's Kiter's Step is set to ask me by the policy command; F's step suspends on the
        // Enter frame asking about prop.kiters_step (the split at k = 2 saves it); H takes it (steps, spends) or declines
        // (stays, keeps the pool and the reaction). F then ends its turn.
        Entry[] script =
        [
            Cmd(new SetReactionPolicyCommand(H, Kiter, ReactionMode.AskMe)),
            Cmd(new MoveCommand(F, Direction.E)),
            Answer(take),
            Cmd(new EndTurnCommand(F)),
        ];

        var (seed, played) = Seeded(x => KiterScene(x), script, p => Of<DecisionRequested>(p, 1).Any(), KiterR);

        AssertKiterScene(played.Initial, H);
        var asked = Apply(played, script, played.Initial, 0, 2, KiterR).Final;
        Assert.Equal(ReactionMode.AskMe, Reactions.Mode(KiterR, asked, H, Kiter));
        Assert.Equal([new UnitMoved(F, new GridPos(3, 1), new GridPos(4, 1))], Of<UnitMoved>(played, 1));
        Assert.Empty(Of<ReactionTaken>(played, 1));
        string saved = Snapshot.Save(asked);
        Assert.Contains("\"phase\":\"Enter\"", saved);
        var frame = Snapshot.Load(saved).Moving!;
        Assert.Equal((F, Direction.E, H, Kiter, MovePhase.Enter), (frame.Mover, frame.Dir, frame.Reactor, frame.Candidate, frame.Phase));
        Assert.Equal(KiterFrom, asked.FindUnit(H)!.Pos);

        int bow = Bow(played.Initial).Id;
        var answered = Apply(played, script, played.Initial, 0, 3, KiterR).Final;
        if (take)
        {
            AssertKited(played, 2, H, bow, KiterFrom, KiterTo);
            Assert.Equal(0, ItemPools.Current(KiterR, answered, Bow(answered), Kiter));
        }
        else
        {
            Assert.Empty(Of<ReactionTaken>(played, 2));
            Assert.Empty(Of<ItemChargeSpent>(played, 2));
            Assert.Equal(KiterFrom, answered.FindUnit(H)!.Pos);
            Assert.False(answered.FindUnit(H)!.Budget.ReactionUsed);
            Assert.Equal(1, ItemPools.Current(KiterR, answered, Bow(answered), Kiter));
        }

        Assert.Null(answered.Moving);
        Assert.Null(answered.Pending);
        AssertReplays(played, script, seed, KiterR);
    }

    // Fight 2 of the Kiter rows: the tough foe G (4) at (8,1), 2 squares from H on (6,1), added once fight 1 is over.
    // H's opener starts fight 2 (Turns.BeginCombat runs FightReady in the script, so the rest pool meets the real refill).
    private static readonly UnitId G = new(4);

    private static (ImmutableArray<GameEvent>, GameState) KiterFoe2(GameState s) =>
        ([], s.Combat is null ? s with { Units = s.Units.Add(ToughFoe(4, 8, 1)) } : s);

    [Fact]
    public void Kiters_Step_across_two_fights_keeps_the_rest_pool_spent()
    {
        // pin: passes at HEAD (Tasks 5-6). W 21.2 "Kiter's Step across fights". Fight 1, on the default always: the 1-HP F
        // steps adjacent and H steps to (6,1), spending the pool; F and H end their turns and the ally A's unarmed strike
        // kills F, ending fight 1.
        // The policy command sets Kiter's Step to ask me. Fight 2 starts with H's opener on G; G, first in initiative,
        // steps W to (7,1), adjacent to H from distance 2: the offer fails on the empty pool, so nothing is asked.
        Entry[] script =
        [
            Cmd(new MoveCommand(F, Direction.E)),
            Cmd(new EndTurnCommand(F)),
            Cmd(new EndTurnCommand(H)),
            Cmd(Strike(A, F)),
            Cmd(new SetReactionPolicyCommand(H, Kiter, ReactionMode.AskMe)),
            new(Fixture: KiterFoe2),
            Cmd(Command(H, G)),
            Cmd(new MoveCommand(G, Direction.W)),
        ];

        // G must come first in fight 2's initiative: a refused step moves the seed search on.
        var (seed, played) = Seeded(
            x => KiterScene(x, Foe(2, 3, 1) with { Hp = 1 }),
            script,
            p => Of<UnitDied>(p, 3).Any() && Of<CombatEnded>(p, 3).Any() && Of<CombatStarted>(p, 6).Any(),
            KiterR);

        AssertKiterScene(played.Initial, H);
        int bow = Bow(played.Initial).Id;

        // Fight 1: one Kiter's Step, the pool spent.
        AssertKited(played, 0, H, bow, KiterFrom, KiterTo);
        Assert.Null(Apply(played, script, played.Initial, 0, 5, KiterR).Final.Combat);

        // Fight 2: the setting is kept across fights, and the pool keeps its spend through FightReady.
        var opened = Apply(played, script, played.Initial, 0, 7, KiterR).Final;
        Assert.Equal(played.Initial.FightCount + 1, opened.FightCount);
        Assert.Equal(ReactionMode.AskMe, Reactions.Mode(KiterR, opened, H, Kiter));
        Assert.Equal(1, ItemPools.Spent(Bow(opened), Kiter));
        Assert.Equal(0, ItemPools.Current(KiterR, opened, Bow(opened), Kiter));
        Assert.False(opened.FindUnit(H)!.Budget.ReactionUsed);

        // G's approach: adjacent from distance 2, and no ask, no Kiter's Step.
        Assert.Equal([new UnitMoved(G, new GridPos(8, 1), new GridPos(7, 1))], Of<UnitMoved>(played, 7));
        Assert.Equal(1, GridPos.Distance(new GridPos(7, 1), KiterTo));
        Assert.Empty(Of<DecisionRequested>(played, 7));
        Assert.Empty(Of<ReactionTaken>(played, 7));
        Assert.Null(played.Final.Pending);
        Assert.Equal(1, KiterCount(played, H));

        // Positive control: the same state with the pool unspent asks H about Kiter's Step.
        var full = opened with { Items = opened.Items.Replace(Bow(opened), Bow(opened) with { Pools = [] }) };
        var control = Engine.Apply(full, new MoveCommand(G, Direction.W), KiterR);
        Assert.True(control.Ok, control.Error.ToString());
        Assert.Single(control.Events.OfType<DecisionRequested>());
        Assert.Equal((H, Kiter, MovePhase.Enter), (control.State.Moving!.Reactor, control.State.Moving.Candidate, control.State.Moving.Phase));
        AssertReplays(played, script, seed, KiterR);
    }

    // The Kiter scene for the rest row: F has 1 HP, H is at 5 HP with one potion (item 2) on its belt, wears leather (3) and
    // carries chain mail (4), and the supply is 1.
    private static GameState KiterRestScene(ulong seed)
    {
        var s = KiterScene(seed, Foe(2, 3, 1) with { Hp = 1, Abilities = [Attack] });
        var h = s.FindUnit(H)!;
        s = s with { Units = s.Units.Replace(h, h with { Hp = 5 }), Supply = 1 };
        return ItemFixtures.Seed(
            KiterR,
            s,
            (ItemFixtures.HealingPotion, new BeltSlot(H, 0), 1),
            ("item.armour.leather", new ArmourSlot(H), 1),
            (ItemFixtures.ChainMail, new PackSlot(H, 0), 1)).State;
    }

    [Fact]
    public void A_rest_between_two_fights_replays_identically()
    {
        // pin: passes once it compiles (Tasks 2-5). Fight 1: F steps adjacent and H's Kiter's Step spends its rest pool; F
        // hits the ally A, whose strike then kills F. H drinks, the party rests, H changes its leather for the mail and A
        // puts the leather on (M1-18c), A steps away and G comes in (in view, it would refuse the rest). H's opener starts
        // fight 2, and G's approach meets a second Kiter's Step.
        const int potion = 2, leather = 3, mail = 4;
        Entry[] Script(bool rest) =>
        [
            Cmd(new MoveCommand(F, Direction.E)),
            Cmd(Strike(F, A)),
            Cmd(new EndTurnCommand(F)),
            Cmd(new EndTurnCommand(H)),
            Cmd(Strike(A, F)),
            Cmd(new DrinkCommand(H, potion)),
            .. rest
                ? new[]
                {
                    Cmd(new ShortRestCommand()),
                    Cmd(new MoveItemCommand(mail, new ItemPlace(PlaceKind.Armour, H))),
                    Cmd(new MoveItemCommand(leather, new ItemPlace(PlaceKind.Armour, A))),
                    Cmd(new MoveCommand(A, Direction.S)),
                }
                : [Cmd(new MoveCommand(A, Direction.S)), Cmd(new MoveCommand(A, Direction.N))],
            new(Fixture: KiterFoe2),
            Cmd(Command(H, G)),
            Cmd(new MoveCommand(G, Direction.W)),
        ];

        // G must come first in fight 2's initiative: a refused step moves the seed search on.
        var script = Script(rest: true);
        var (seed, played) = Seeded(
            KiterRestScene,
            script,
            p => Of<AttackRolled>(p, 1).Any(a => a.Result.Hit) && Of<UnitDied>(p, 4).Any() && Of<CombatEnded>(p, 4).Any(),
            KiterR);

        AssertKiterScene(played.Initial, H);
        int bow = Bow(played.Initial).Id;
        GameState After(int entries) => Apply(played, script, played.Initial, 0, entries, KiterR).Final;

        // Fight 1: the pool is spent, both members are hurt, and the fight is won.
        AssertKited(played, 0, H, bow, KiterFrom, KiterTo);
        Assert.Equal(16, After(2).FindUnit(A)!.Hp);
        Assert.Contains(Of<UnitDied>(played, 4), d => d.Unit == F);
        Assert.Null(After(5).Combat);
        Assert.Equal(11, Assert.Single(Of<HealApplied>(played, 5)).HpAfter);

        // The rest: 20 ticks, 1 supply, 6 HP offered to each member, and the pool refilled.
        var tired = After(6);
        Assert.Equal((1, 0), (tired.Supply, ItemPools.Current(KiterR, tired, Bow(tired), Kiter)));
        Assert.Equal(
            [(H, 6L, 6L, 0L, 17), (A, 6L, 1L, 5L, 17)],
            Of<HealApplied>(played, 6).Select(h => (h.Unit, h.Amount, h.Healed, h.Overheal, h.HpAfter)));
        Assert.Equal([new SupplyChanged(-1, SupplySource.Rest)], Of<SupplyChanged>(played, 6));
        Assert.IsType<RestCompleted>(played.Events[6][^1]);
        var rested = After(7);
        Assert.Equal(tired.Tick + Rests.Ticks, rested.Tick);
        Assert.Equal((0, 1), (rested.Supply, ItemPools.Current(KiterR, rested, Bow(rested), Kiter)));

        // The armour: two events and one, no tick, and the save keeps the window (AssertReplays splits between them). A's
        // step shuts it.
        Assert.Equal<GameEvent>(
            [new ItemEquipped(leather, new ArmourSlot(H), new PackSlot(H, 0)), new ItemEquipped(mail, new PackSlot(H, 0), new ArmourSlot(H))],
            played.Events[7]);
        Assert.Equal<GameEvent>([new ItemEquipped(leather, new PackSlot(H, 0), new ArmourSlot(A))], played.Events[8]);
        var dressed = After(9);
        Assert.True(Inventory.ArmourChangeAllowed(dressed));
        Assert.Equal((rested.Tick, new RestMark(rested.Tick, 1)), (dressed.Tick, dressed.Rested));
        Assert.True(Armour.VisibleAC(KiterR, dressed, H) > Armour.VisibleAC(KiterR, rested, H));
        Assert.True(Armour.VisibleAC(KiterR, dressed, A) > Armour.VisibleAC(KiterR, rested, A));
        Assert.Equal(rested.Tick + 1, After(10).Tick);
        Assert.False(Inventory.ArmourChangeAllowed(After(10)));

        // Fight 2: Kiter's Step fires again and spends the refilled pool.
        Assert.Single(Of<CombatStarted>(played, 11));
        AssertKited(played, 12, H, bow, KiterTo, KiterFrom);
        Assert.Equal(2, KiterCount(played, H));
        Assert.Equal(0, ItemPools.Current(KiterR, played.Final, Bow(played.Final), Kiter));

        // Control, the same seed: A steps away and back instead of resting, and G's approach meets no Kiter's Step.
        var control = Play(KiterRestScene(seed), Script(rest: false), KiterR);
        Assert.Equal([new UnitMoved(G, new GridPos(8, 1), new GridPos(7, 1))], Of<UnitMoved>(control, 10));
        Assert.Empty(Of<ReactionTaken>(control, 10));
        Assert.Empty(Of<ItemChargeSpent>(control, 10));
        AssertReplays(played, script, seed, KiterR);
    }

    // The Keep Back Receive scene plus the party archer K (3, Strength 1) at (1,1) with the Kiter crossbow: F's step W
    // from (3,0) to (2,0) makes it adjacent to K from distance 2.
    private static readonly UnitId K3 = new(3);
    private static readonly GridPos K3At = new(1, 1);

    private static GameState KeepBackKiterScene(ulong seed)
    {
        var s = GameState.Create(Open, [Hero(1, 0, 0, str: 2), ToughFoe(2, 3, 0), Hero(3, K3At.X, K3At.Y, str: 1)], seed);
        s = Arm(KeepBackR, s, H, ChargeFixtures.KeepBackPike);
        s = Arm(KeepBackR, s, K3, ChargeFixtures.KitersCrossbow);
        return InFight(s, F, H, K3);
    }

    [Fact]
    public void Kiters_Step_after_a_Keep_Back_Receive_replays_identically()
    {
        // pin: passes at HEAD (Task 5, lead's call 11). W 21.2 "Kiter's Step after Keep Back": H's off-turn onHit is set
        // to always; F steps W into the pike's ring and next to K; H's Receive hit pays Keep Back and pushes F back to
        // (3,0), which ends the walk before the Kiter stage: K does not step. F ends its turn. The positive control: the
        // same seed's step with no policy command Receives without the push, and K steps.
        Entry[] script =
        [
            Cmd(new SetOnHitPolicyCommand(H, OnHitPolicy.Always)),
            Cmd(new MoveCommand(F, Direction.W)),
            Cmd(new EndTurnCommand(F)),
        ];

        var (seed, played) = Seeded(
            KeepBackKiterScene,
            script,
            p => Received(p, 1, weapon: ChargeFixtures.KeepBackPike) && HRoll(p, 1) is { Hit: true, Crit: false },
            KeepBackR);

        AssertKeepBackPike(played.Initial);
        Assert.False(Weapons.IsStrained(KeepBackR, played.Initial, K3, KeepBackR.FindItem(ChargeFixtures.KitersCrossbow)!));
        Assert.Equal(ReactionMode.Always, Reactions.Mode(KeepBackR, played.Initial, K3, Kiter));
        Assert.Equal(1, GridPos.Distance(Entered, K3At));
        Assert.Equal(2, GridPos.Distance(new GridPos(3, 0), K3At));

        AssertKeptBack(played, 1, F, HMain(played.Initial).Id, Entered, KeptBackTo);
        Assert.DoesNotContain(new ReactionTaken(K3, Kiter), played.Events[1]);
        Assert.DoesNotContain(Of<UnitMoved>(played, 1), m => m.Unit == K3);
        var k = played.Final.FindUnit(K3)!;
        Assert.Equal(K3At, k.Pos);
        Assert.False(k.Budget.ReactionUsed);
        var bow = Inventory.At(played.Final, new WeaponSetSlot(K3, WeaponSetId.A, Hand.Main))!;
        Assert.Equal(1, ItemPools.Current(KeepBackR, played.Final, bow, Kiter));

        var control = Play(KeepBackKiterScene(seed), [script[1]], KeepBackR);
        Assert.True(Received(control, 0, weapon: ChargeFixtures.KeepBackPike) && HRoll(control, 0).Hit);
        Assert.DoesNotContain(Of<AbilityCostPaid>(control, 0), c => c.AbilityId == KeepBackId);
        Assert.Empty(Of<ForcedMoved>(control, 0));
        Assert.Equal([new ItemChargeSpent(K3, bow.Id, Kiter)], Of<ItemChargeSpent>(control, 0));
        Assert.Contains(new ReactionTaken(K3, Kiter), control.Events[0]);
        Assert.NotEqual(K3At, control.Final.FindUnit(K3)!.Pos);
        AssertReplays(played, script, seed, KeepBackR);
    }

    // --- The Lunging scene: the party H (1, Strength 1) at (2,1) with Forager's Spear (prop.lunging, reach 1); the tough
    // foes T = F (2) at (3,2) and U = F2 (3) at (3,0), both holding act.attack and the fixture OA (always), adjacent to
    // H. H holds the turn. ---

    private const string Spear = "item.weapon.foragers_spear";

    private static GameState LungingScene(ulong seed)
    {
        var s = GameState.Create(
            Open,
            [Hero(1, 2, 1, str: 1), Reacting(ToughFoe(2, 3, 2) with { Abilities = [Attack] }), Reacting(ToughFoe(3, 3, 0) with { Abilities = [Attack] })],
            seed);
        s = Arm(KiterR, s, H, Spear);
        return InFight(s, H, F, F2);
    }

    [Fact]
    public void A_granted_Lunging_move_past_an_OA_replays_identically()
    {
        // pin: passes at HEAD (Tasks 7-9). W 21.2 "Lunging": H takes Lunging naming T. Granted step 1, W to (1,1), leaves
        // the zones of T and U: U's always OA resolves, T makes none. Granted step 2, SE to (2,2), re-enters a square next
        // to T and outside U's reach 1 (Used == 2). H's attack on T is allowed under the lock and ends the grant. The
        // replay runs the `lunging` log line through Replay.Run. The positive control: the same step with no grant draws
        // T's OA too.
        Entry[] script =
        [
            Cmd(new LungingCommand(H, F)),
            Cmd(new MoveCommand(H, Direction.W)),
            Cmd(new MoveCommand(H, Direction.SE)),
            Cmd(Command(H, F)),
        ];

        var (seed, played) = Seeded(
            LungingScene,
            script,
            p => Of<ReactionTaken>(p, 1).Contains(new ReactionTaken(F2, Oa)) && Of<AttackDeclared>(p, 3).Any(d => d.Source == H),
            KiterR);

        Assert.False(Weapons.IsStrained(KiterR, played.Initial, H, KiterR.FindItem(Spear)!));
        Assert.Equal(ReactionMode.Always, Reactions.Mode(KiterR, played.Initial, F2, Oa));
        int spear = HMain(played.Initial).Id;

        // The take: the charge, then the grant naming T.
        Assert.Equal([new ItemChargeSpent(H, spear, PropertyRules.LungingId), new LungingGranted(H, F, spear)], played.Events[0].ToArray());

        // Step 1: U's OA, none from T; both steps granted, so no movement is spent.
        Assert.Equal(new LungingGrant(F, 1), Apply(played, script, played.Initial, 0, 2, KiterR).Final.Combat!.Lunging);
        var stepped = Apply(played, script, played.Initial, 0, 3, KiterR).Final;
        Assert.Equal(new GridPos(2, 2), stepped.FindUnit(H)!.Pos);
        Assert.Equal(1, GridPos.Distance(stepped.FindUnit(H)!.Pos, stepped.FindUnit(F)!.Pos));
        Assert.Equal(2, GridPos.Distance(stepped.FindUnit(H)!.Pos, stepped.FindUnit(F2)!.Pos));
        Assert.Equal(new LungingGrant(F, 2), stepped.Combat!.Lunging);
        Assert.Equal(0, stepped.FindUnit(H)!.Budget.MovementUsed);

        // Exactly one reaction in the run, U's; the attack on T is H's and ends the grant.
        Assert.Equal(new ReactionTaken(F2, Oa), Assert.Single(played.Events.SelectMany(e => e).OfType<ReactionTaken>()));
        Assert.Equal(F, Of<AttackDeclared>(played, 3).Single(d => d.Source == H).Target);
        Assert.Null(played.Final.Combat!.Lunging);

        // The log carries the lunging line.
        Assert.Contains("\"type\":\"lunging\"", new CommandLog(seed, [.. played.Commands.OfType<Command>()]).Save());

        // Positive control: without the grant, step 1 draws T's OA as well.
        var control = Play(LungingScene(seed), [script[1]], KiterR);
        Assert.Contains(new ReactionTaken(F, Oa), control.Events[0]);
        AssertReplays(played, script, seed, KiterR);
    }

    // --- M1-17g-1 Task 7: gear prevention (lead's call 13). The hero is the wearer in both rows: a save refuses an
    // armour-slot item held by an enemy (GameState.CheckLocation). ---

    // The Unbowed rules: the tough foe F strikes with a profile mace, which offers Topple (enemies hold no items).
    private static readonly RulesContext UnbowedR = RulesWith([AbilityFixtures.Opportunity(), TraitCharge, MonsterStrike])
        .WithMonsterProfiles([new MonsterAttackProfile(F, MonsterStrike.Id, 0, R.FindItem("item.weapon.mace"), false, null)]);

    // The Unbowed scene: H (1, Strength 1, a longsword, Kneeguard Mail) at (0,0); the tough foe F (2) at (1,0) holding the
    // profiled strike. F's turn.
    private static GameState UnbowedScene(ulong seed)
    {
        var s = GameState.Create(Open, [Hero(1, 0, 0, str: 1), ToughFoe(2, 1, 0) with { Abilities = [MonsterStrike.Id] }], seed);
        s = Arm(UnbowedR, s, H, Longsword);
        s = ItemFixtures.Seed(UnbowedR, s, (UnbowedTests.KneeguardMail, new ArmourSlot(H), 1)).State;
        return InFight(s, F, H);
    }

    private static bool HoldsProne(GameState s, UnitId unit) =>
        s.Effects.Any(e => e.EffectId == Conditions.ProneId && e.Holder == unit);

    [Fact]
    public void An_Unbowed_Topple_replays_identically()
    {
        // pin: passes once it compiles (Tasks 4 and 5). Discriminating check: with the gear step reverted, no seed gives
        // the ArmourVerbFired, and the Topple floors H. F's mace strike hits H, H fails the Topple save, and Unbowed stops
        // the Prone, spending its one charge; F ends its turn and H strikes back. The split at 1 saves the spent charge.
        Entry[] script =
        [
            Cmd(new UseAbilityCommand(F, MonsterStrike.Id, new UnitsTarget([H]), null)),
            Cmd(new EndTurnCommand(F)),
            Cmd(Command(H, F)),
            Cmd(new EndTurnCommand(H)),
        ];

        var (seed, played) = Seeded(
            UnbowedScene,
            script,
            p => !Of<DecisionRequested>(p, 0).Any()
                && Of<SaveRolled>(p, 0).Any(r => r.Target == H && !r.Result.Success)
                && Of<ArmourVerbFired>(p, 0).Contains(new ArmourVerbFired(H, PropertyRules.UnbowedId, Conditions.ProneId)),
            UnbowedR);
        Assert.NotEqual(0UL, seed);

        int mail = Inventory.At(played.Initial, new ArmourSlot(H))!.Id;
        Assert.Equal(0, ItemPools.Spent(Inventory.At(played.Initial, new ArmourSlot(H))!, PropertyRules.UnbowedId));
        Assert.Contains(new ItemChargeSpent(H, mail, PropertyRules.UnbowedId), played.Events[0]);
        Assert.Contains(
            new ConditionResisted(Conditions.ProneId, H, new EffectSource(F), ConditionResistReason.ArmourVerb), played.Events[0]);
        Assert.False(HoldsProne(Apply(played, script, played.Initial, 0, 1, UnbowedR).Final, H));
        Assert.False(HoldsProne(played.Final, H));
        Assert.Equal(1, ItemPools.Spent(Inventory.At(played.Final, new ArmourSlot(H))!, PropertyRules.UnbowedId));
        AssertReplays(played, script, seed, UnbowedR);
    }

    // The Ringed rules: R's records and the fixture Bleed (automatic Bleeding on one target).
    private static readonly RulesContext RingedR = RulesWith([AbilityFixtures.Opportunity(), TraitCharge, RingedTests.Bleed]);

    // The Ringed scene: H (1, Strength 2, a longsword, a chain shirt) at (0,0); F (2, 11 HP) at (1,0) holding act.attack and
    // the fixture Bleed. F's turn.
    private static GameState RingedScene(ulong seed)
    {
        var s = GameState.Create(
            Open, [Hero(1, 0, 0, str: 2), Foe(2, 1, 0) with { Hp = 11, Abilities = [Attack, RingedTests.BleedId] }], seed);
        s = Arm(RingedR, s, H, Longsword);
        s = ItemFixtures.Seed(RingedR, s, (RingedTests.ChainShirt, new ArmourSlot(H), 1)).State;
        return InFight(s, F, H);
    }

    // Fight 2's foe: the tough foe F2 (3) at (0,1), next to H, holding act.attack and the fixture Bleed; added once fight 1
    // is over (the KeepBackFoe2 shape: no fixture starts fight 2, H's opener does).
    private static (ImmutableArray<GameEvent>, GameState) RingedFoe2(GameState s) =>
        ([], s.Combat is null ? s with { Units = s.Units.Add(ToughFoe(3, 0, 1) with { Abilities = [Attack, RingedTests.BleedId] }) } : s);

    private static ImmutableArray<PoolSpend> ShirtPools(GameState s) => Inventory.At(s, new ArmourSlot(H))!.Pools;

    [Fact]
    public void A_Ringed_stop_replays_across_two_fights()
    {
        // pin: passes once it compiles (Task 2; Review Focus 4). Discriminating check: the pools at k = 5 are empty only if
        // Turns.FightReady refills the Ringed key (a missing refill leaves it spent, and entry 5's Bleeding then lands), and
        // the splits round-trip the spend through a save. Fight 1: F's Bleed on H is stopped by Ringed; H kills F, ending
        // the fight. Fight 2 is begun by H's opener on F2, so FightReady runs inside the script; F2's Bleed is stopped again.
        Entry[] script =
        [
            Cmd(new UseAbilityCommand(F, RingedTests.BleedId, new UnitsTarget([H]), null)),
            Cmd(new EndTurnCommand(F)),
            Cmd(Command(H, F)),
            new(Fixture: RingedFoe2),
            Cmd(Command(H, F2)),
            Cmd(new UseAbilityCommand(F2, RingedTests.BleedId, new UnitsTarget([H]), null)),
        ];

        static bool Stopped(Played p, int entry) =>
            Of<ConditionResisted>(p, entry).Any(r => r.Reason == ConditionResistReason.ArmourVerb);

        var (seed, played) = Seeded(
            RingedScene,
            script,
            p => Stopped(p, 0) && Stopped(p, 5) && Of<UnitDied>(p, 2).Any(d => d.Unit == F) && Of<CombatEnded>(p, 2).Any(),
            RingedR);
        Assert.NotEqual(0UL, seed);

        // Positive control: the verb is on for the wearer.
        Assert.True(Armour.VerbOn(RingedR, played.Initial, H, ArmourVerbIds.Ringed));
        Assert.Empty(ShirtPools(played.Initial));

        var spent = new[] { new PoolSpend(ArmourVerbIds.Ringed, 1) };
        Assert.Equal(spent, ShirtPools(Apply(played, script, played.Initial, 0, 1, RingedR).Final).ToArray());

        // A fight's end refills nothing (Turns.FightReady is the only fight refill).
        Assert.Equal(spent, ShirtPools(Apply(played, script, played.Initial, 0, 4, RingedR).Final).ToArray());

        // The opener begins fight 2 and refills the key.
        Assert.Single(Of<CombatStarted>(played, 4));
        Assert.Empty(ShirtPools(Apply(played, script, played.Initial, 0, 5, RingedR).Final));

        Assert.Contains(new ArmourVerbFired(H, ArmourVerbIds.Ringed, "cond.bleeding"), played.Events[5]);
        Assert.Equal(spent, ShirtPools(played.Final).ToArray());
        AssertReplays(played, script, seed, RingedR);
    }

    // --- M1-17g-2 Task 5 (lead's call 13; Review Focus 2): Adamant. The tough foe F bites with a natural profile attack
    // (enemies hold no items), a melee roll the hero's ask-me Parry answers. The hero is the wearer: a save refuses an
    // armour-slot item held by an enemy. ---

    private static readonly RulesContext AdamantR = RulesWith([AbilityFixtures.Opportunity(), TraitCharge, NaturalBite])
        .WithMonsterProfiles([new MonsterAttackProfile(F, NaturalBite.Id, 0, null, false, new NaturalAttack(DamageType.Piercing, 1))]);

    // The Adamant scene: H (1, Strength 1, a longsword, `armour` in its armour slot, Parry on ask me) at (0,0); the tough
    // foe F (2) at (1,0) holding the natural bite. H's turn first, so H's end of turn closes Forewarned.
    private static GameState AdamantScene(ulong seed, string armour = ForewarnedTests.IronwoodVest)
    {
        var s = GameState.Create(
            Open, [Set(Hero(1, 0, 0, str: 1), (Parry, ReactionMode.AskMe)), ToughFoe(2, 1, 0) with { Abilities = [NaturalBite.Id] }], seed);
        s = Arm(AdamantR, s, H, Longsword);
        s = ItemFixtures.Seed(AdamantR, s, (armour, new ArmourSlot(H), 1)).State;
        return InFight(s, H, F);
    }

    private static int AdamantSpent(GameState s) => ItemPools.Spent(Inventory.At(s, new ArmourSlot(H))!, PropertyRules.AdamantId);

    [Fact]
    public void An_Adamant_crit_replays_identically()
    {
        // pin: passes once it compiles (Tasks 2 and 3 built Adamant). H ends its turn (closing Forewarned); F's bite rolls
        // a natural 20 and suspends on H's ask-me Parry (the split at k = 2 saves that frame, the natural 20 in it, the
        // charge unspent); H declines; the resumed hit is downgraded and spends the vest's charge (k = 3 saves the spent
        // pool). Then F ends its turn and H strikes back. Positive control: the same seed in plain hide crits.
        Entry[] script =
        [
            Cmd(new EndTurnCommand(H)),
            Cmd(new UseAbilityCommand(F, NaturalBite.Id, new UnitsTarget([H]), null)),
            Answer(take: false),
            Cmd(new EndTurnCommand(F)),
            Cmd(Command(H, F)),
            Cmd(new EndTurnCommand(H)),
        ];

        var (seed, played) = Seeded(
            x => AdamantScene(x),
            script,
            p => Of<DecisionRequested>(p, 1).Any() && RollOf(p, 2) is { Roll.Kept: 20, Hit: true },
            AdamantR);
        Assert.NotEqual(0UL, seed);
        Assert.False(RollOf(played, 2).Crit, "Adamant downgrades the natural 20");

        // Entry 2: the roll, the spend, then normal dice.
        int vest = Inventory.At(played.Initial, new ArmourSlot(H))!.Id;
        var events = played.Events[2];
        int rolled = events.IndexOf(events.OfType<AttackRolled>().Single());
        int spent = events.IndexOf(new ItemChargeSpent(H, vest, PropertyRules.AdamantId));
        var damage = events.OfType<DamageRolled>().Single(d => d.Target == H);
        Assert.True(rolled < spent && spent < events.IndexOf(damage), $"rolled {rolled}, spent {spent}");
        Assert.False(damage.Roll.Crit);

        // The charge: unspent at the start and at the Parry frame, spent once from the answer on.
        Assert.Equal(0, AdamantSpent(played.Initial));
        Assert.Equal(0, AdamantSpent(Apply(played, script, played.Initial, 0, 2, AdamantR).Final));
        Assert.Equal(1, AdamantSpent(Apply(played, script, played.Initial, 0, 3, AdamantR).Final));
        Assert.Equal(1, AdamantSpent(played.Final));

        // Positive control: the same seed in plain hide doubles the natural 20.
        var control = Play(AdamantScene(seed, AdamantTests.Hide), script, AdamantR);
        Assert.True(RollOf(control, 2) is { Roll.Kept: 20, Hit: true, Crit: true });

        AssertReplays(played, script, seed, AdamantR);
    }

    // --- M1-18a Task 7 (CN 7.2): H, alone at 5 of 17 HP with two doses on its belt, drinks one out of combat (a tick); a
    // fixture step brings in a tough foe and starts a fight on H's turn; H drinks the last dose there (its bonus action). ---

    // H holds the turn (SecondFight's order, the foe first, would refuse the drink NotYourTurn).
    private static (ImmutableArray<GameEvent>, GameState) DrinkFight(GameState s)
    {
        Assert.Null(s.Combat);
        return ([], InFight(s with { Units = s.Units.Add(ToughFoe(3, 0, 1)) }, H, F2));
    }

    [Fact]
    public void A_drink_in_and_out_of_combat_replays_identically()
    {
        const ulong seed = 7;
        const int potion = 1;
        Entry[] script =
        [
            Cmd(new DrinkCommand(H, potion)),
            new(Fixture: DrinkFight),
            Cmd(new DrinkCommand(H, potion)),
            Cmd(new EndTurnCommand(H)),
        ];
        var start = ItemFixtures.Seed(
            R,
            GameState.Create(Open, [Hero(1, 0, 0) with { Hp = 5 }], seed),
            (ItemFixtures.HealingPotion, new BeltSlot(H, 0), 2)).State;

        var played = Play(start, script);

        Assert.Equal(11, Assert.Single(Of<HealApplied>(played, 0)).HpAfter);
        Assert.Equal(17, Assert.Single(Of<HealApplied>(played, 2)).HpAfter);
        Assert.Single(played.Events.SelectMany(e => e).OfType<ItemDestroyed>());
        Assert.Single(Of<ItemDestroyed>(played, 2));
        Assert.Equal(start.Tick + 1, Apply(played, script, start, 0, 1).Final.Tick);
        Assert.True(Apply(played, script, start, 0, 3).Final.FindUnit(H)!.Budget.BonusUsed);
        AssertReplays(played, script, seed);
    }
}
