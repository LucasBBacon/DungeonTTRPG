using System.Collections.Immutable;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Xunit;
using static Dungeon.Core.Tests.ConditionFixtures;
using static Dungeon.Core.Tests.Fixtures;

namespace Dungeon.Core.Tests;

// The classes share their names with their namespaces, so name them explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// CO 20.2's control properties (M1-12b Task 9; owner rulings 3 and 4), over generated fights and an exhaustive layer of
/// short sequences:
/// <list type="bullet">
/// <item>no party unit loses two consecutive turn starts;</item>
/// <item>no unit loses more than two turn starts in a fight;</item>
/// <item>a party unit gains no hostile turn-part major in its next turn after one ends (owner ruling 3: CO 20.2's third
/// property, weakened).</item>
/// </list>
/// The randomness is the test's own: a <see cref="DrawStream"/> keyed by the seed. The engine's combat stream rolls the
/// repeat saves. Every application goes through <see cref="Conditions.Apply"/>: off-turn, in the wearer's Act phase and
/// right after <see cref="EndTurnCommand"/> directly; in the turn-start step through a <c>turnStarted</c> data trigger
/// whose <c>applyEffect</c> names the condition, held by the source (so a trigger action, sourced from its holder), or,
/// for the environment, which can hold no trigger, a <c>turnStarted</c> hook trigger on the target that calls
/// <see cref="Conditions.Apply"/> inside the step.
/// </summary>
public class ControlPropertyTests
{
    private static readonly UnitId P1 = new(1);
    private static readonly UnitId P2 = new(2);
    private static readonly UnitId E3 = new(3);
    private static readonly UnitId E4 = new(4);
    private static readonly UnitId E5 = new(5);

    /// <summary>The seeds of the generated fights, each fought on floors 2 and 3.</summary>
    private const int Seeds = 400;

    private const int Rounds = 10;

    private const long Difficulty = 12;

    private const string EnvHook = "ctrl.env";

    private enum Point
    {
        OffTurn,
        WearerAct,
        TurnStart,
        AfterEndTurn,
    }

    private enum Src
    {
        Standard,
        Elite,
        Boss,
        Ally,
        Self,
        Environment,
    }

    // The fixtures drawn: Stun, Held (a party override turns:1), Daze, nausea, distract, grip.
    private static readonly ImmutableArray<string> Pool = [Stun, Held, Daze, Nausea, Distract, Grip];

    private static string Short(string id) => id["test.cond.".Length..];

    private static readonly RulesContext R = RulesContext.Create(
        Load(
            [
                .. EffectRecords,
                .. Pool.Select(id =>
                    $$"""{"id": "ctrl.start.{{Short(id)}}", "kind": "trait", "triggers": [{"on": "turnStarted", "scope": "any", "do": [{"applyEffect": "{{id}}", "to": "subject"}]}]}"""),
                .. Pool.Select(id =>
                    $$"""{"id": "ctrl.env.{{Short(id)}}", "kind": "trait", "triggers": [{"on": "turnStarted", "scope": "holder", "do": [{"hook": "{{EnvHook}}", "args": ["{{id}}"]}]}]}"""),
            ],
            Records),
        hooks: HookRegistry.Core.With(EnvHook, EnvApply));

    private static bool IsParty(UnitId u) => u == P1 || u == P2;

    // The application of `id` on `target`: a skill action from a unit, terrain from the environment; Held on a party
    // unit with its party override turns:1; always a recorded difficulty, so the repeat saves of Held and grip roll.
    private static ConditionApplication App(string id, UnitId target, UnitId? source) =>
        new(
            id,
            target,
            new EffectSource(source),
            source is null ? ConditionEntry.Terrain : ConditionEntry.SkillAction,
            Duration: id == Held && IsParty(target) ? [new DurationTerm.Turns(1)] : null,
            RecordedDifficulty: Difficulty);

    // ctrl.env: the environment's turn-start application (args: the condition) on the trigger's holder, inside the step.
    private static GameState EnvApply(HookContext ctx)
    {
        var (events, next) = Conditions.Apply(ctx.Rules, ctx.State, App(ctx.Args[0], ctx.Instance.Holder, null));
        foreach (var e in events)
        {
            ctx.Emit(e);
        }

        return next;
    }

    // --- One fight ---

    // A fight: the log (each event with the round it came in), the drawn script, and what it reached.
    private sealed class Fight
    {
        private readonly List<(long Seq, string Id)> _installed = [];

        private readonly HashSet<long> _marked = [];

        public Fight(string name, GameState held, IEnumerable<(string Id, Src Source)>? starts = null)
        {
            Name = name;
            Starting.AddRange(starts ?? []);
            var (events, s) = Turns.BeginRound1(R, Install(held));
            S = s;
            Order = s.Combat!.Order;
            Uninstall();
            Record(events);
        }

        public string Name { get; }

        // The initiative order the fight started with, for the failure description.
        public ImmutableArray<UnitId> Order { get; }

        public GameState S { get; private set; }

        public List<(int Round, GameEvent Event)> Log { get; } = [];

        public List<string> Script { get; } = [];

        public int Marks { get; private set; }

        public int Round => (int)S.Combat!.Round;

        public UnitId Current => S.Combat!.CurrentUnit;

        // The unit whose turn starts at the next EndTurn: no unit leaves the order, nothing is vacated.
        public UnitId Next
        {
            get
            {
                var c = S.Combat!;
                return c.Order[(c.Current + 1) % c.Order.Length];
            }
        }

        // Turn-start applications waiting for the next turn start: (condition, source) on Next, or on the first unit
        // for the fight's construction.
        public List<(string Id, Src Source)> Starting { get; } = [];

        public void Apply(Point point, string id, Src src, UnitId target)
        {
            var source = Resolve(src, target);
            Script.Add($"r{Round} turn {Current.Value}: {point} {Short(id)} from {src} ({Who(source)}) on {target.Value}");
            var (events, next) = Conditions.Apply(R, S, App(id, target, source));
            S = next;
            Record(events);
        }

        public void Cure(UnitId unit, int pick)
        {
            var held = S.Effects.Where(e => e.Holder == unit && e.Condition is not null && Pool.Contains(e.EffectId)).ToList();
            if (held.Count == 0)
            {
                return;
            }

            var instance = held[pick % held.Count];
            Script.Add($"r{Round} turn {Current.Value}: cure {Short(instance.EffectId)} on {unit.Value}");
            var (events, next) = Conditions.End(R, S, instance.Seq, ConditionEndReason.Ended);
            S = next;
            Record(events);
        }

        public void EndTurn()
        {
            var ending = Current;
            S = Install(S);
            var r = Engine.Apply(S, new EndTurnCommand(ending), R);
            Assert.True(r.Ok, $"{Name}: EndTurn refused: {r.Error}\n{string.Join("\n", Script)}");
            S = r.State;
            Uninstall();
            Record(r.Events);
        }

        // Gives each waiting turn-start application's trigger to its holder: the source unit, or the target for the
        // environment.
        private GameState Install(GameState s)
        {
            var target = s.Combat!.BeforeRound1 ? s.Combat.Order[0] : Next;
            foreach (var (id, src) in Starting)
            {
                var source = Resolve(src, target);
                Script.Add($"r{s.Combat!.Round} turn start of {target.Value}: {Short(id)} from {src} ({Who(source)})");
                var holder = source ?? target;
                long seq = s.NextEffectSeq;
                s = Effects.Apply(s, (source is null ? "ctrl.env." : "ctrl.start.") + Short(id), holder, new EffectSource(holder));
                _installed.Add((seq, id));
            }

            Starting.Clear();
            return s;
        }

        private void Uninstall()
        {
            foreach (var (seq, _) in _installed)
            {
                if (S.Effects.Any(e => e.Seq == seq))
                {
                    S = Effects.Remove(S, seq);
                }
            }

            _installed.Clear();
        }

        private void Record(ImmutableArray<GameEvent> events)
        {
            int round = (int)(S.Combat?.Round ?? 0);
            foreach (var e in events)
            {
                Log.Add((round, e));
            }

            foreach (var e in S.Effects)
            {
                if (e.Condition is { MarkedHard: true } && _marked.Add(e.Seq))
                {
                    Marks++;
                }
            }
        }

        private static string Who(UnitId? u) => u is { } unit ? unit.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) : "env";

        public string Describe(int round) =>
            $"{Name}, round {round}, initiative order [{string.Join(", ", Order.Select(u => Who(u)))}]. Script:\n" + string.Join("\n", Script);
    }

    // The source unit for `src` on `target`: the enemies by rank, an ally of the target (the other party unit, or the
    // first other enemy), the target itself, or none for the environment.
    private static UnitId? Resolve(Src src, UnitId target) => src switch
    {
        Src.Standard => E3,
        Src.Elite => E4,
        Src.Boss => E5,
        Src.Ally => IsParty(target) ? (target == P1 ? P2 : P1) : (target == E3 ? E4 : E3),
        Src.Self => target,
        _ => null,
    };

    // --- The generated fights ---

    private static GameState Start(ulong seed, int floor, ImmutableArray<UnitId> order) =>
        GameState.Create(
            GridMap.Parse(".........", ".........", "........."),
            [
                new Unit(P1, new GridPos(0, 1), Faction.Party, [], Fixtures.Stats, FullHp),
                new Unit(P2, new GridPos(2, 1), Faction.Party, [], Fixtures.Stats, FullHp),
                new Unit(E3, new GridPos(4, 1), Faction.Enemy, [], EnemyStats, 12, Rank: UnitRank.Standard),
                new Unit(E4, new GridPos(6, 1), Faction.Enemy, [], EnemyStats, 12, Rank: UnitRank.Elite),
                new Unit(E5, new GridPos(8, 1), Faction.Enemy, [], EnemyStats, 12, Rank: UnitRank.Boss),
            ],
            seed,
            RunConfig.M1 with { RouteFloorCount = 5 },
            hero: P1) with
        {
            Floor = floor,
            Combat = new CombatState(order, 0, 1, BeforeRound1: true),
        };

    // The test's draws: a stream keyed by the seed and the floor.
    private sealed class Draws(ulong key)
    {
        private DrawStream _stream = DrawStream.Open(key);

        public int Below(int n)
        {
            var (value, next) = _stream.NextBelow((ulong)n);
            _stream = next;
            return (int)value;
        }
    }

    private static Fight Generate(int seed, int floor)
    {
        var draws = new Draws(KeyAlgebra.Derive((ulong)seed, "control.property", (ulong)floor));
        UnitId[] order = [P1, P2, E3, E4, E5];
        for (int i = order.Length - 1; i > 0; i--)
        {
            int j = draws.Below(i + 1);
            (order[i], order[j]) = (order[j], order[i]);
        }

        var fight = new Fight($"seed {seed}, floor {floor}", Start((ulong)seed, floor, [.. order]));
        var after = new List<(string Id, Src Source, UnitId Target)>();
        while (fight.Round <= Rounds)
        {
            int actions = draws.Below(4);
            for (int a = 0; a < actions; a++)
            {
                var point = (Point)draws.Below(4);
                string id = Pool[draws.Below(Pool.Length)];
                var src = (Src)draws.Below(6);
                var target = order[draws.Below(order.Length)];
                switch (point)
                {
                    case Point.WearerAct:
                        fight.Apply(point, id, src, fight.Current);
                        break;
                    case Point.OffTurn:
                        // An optional cure, drawn only off-turn.
                        var other = target == fight.Current ? fight.Next : target;
                        if (draws.Below(4) == 0)
                        {
                            fight.Cure(other, draws.Below(4));
                        }
                        else
                        {
                            fight.Apply(point, id, src, other);
                        }

                        break;
                    case Point.TurnStart:
                        fight.Starting.Add((id, src));
                        break;
                    default:
                        after.Add((id, src, target));
                        break;
                }
            }

            fight.EndTurn();
            foreach (var (id, src, target) in after)
            {
                fight.Apply(Point.AfterEndTurn, id, src, target);
            }

            after.Clear();
        }

        return fight;
    }

    private static readonly Lazy<ImmutableArray<Fight>> Generated = new(() =>
        [.. Enumerable.Range(1, Seeds).SelectMany(seed => new[] { Generate(seed, 2), Generate(seed, 3) })]);

    // --- The exhaustive layer ---

    // The four timing points around P1's turn in the order [P1, P2, E4]: its turn-start step, its Act phase, right after
    // its EndTurn (P2's Act), and off-turn (E4's Act).
    private static readonly ImmutableArray<Point> Slots = [Point.TurnStart, Point.WearerAct, Point.AfterEndTurn, Point.OffTurn];

    private static readonly ImmutableArray<string> ShortPool = [Stun, Daze, Nausea, Distract];

    private static readonly ImmutableArray<(Point Point, string Id, Src Source)> Elements =
    [
        .. from point in Slots from id in ShortPool from src in new[] { Src.Elite, Src.Environment } select (point, id, src),
    ];

    private static GameState Small(int floor) =>
        GameState.Create(
            GridMap.Parse(".......", ".......", "......."),
            [
                new Unit(P1, new GridPos(0, 1), Faction.Party, [], Fixtures.Stats, FullHp),
                new Unit(P2, new GridPos(2, 1), Faction.Party, [], Fixtures.Stats, FullHp),
                new Unit(E4, new GridPos(6, 1), Faction.Enemy, [], EnemyStats, 12, Rank: UnitRank.Elite),
            ],
            7,
            RunConfig.M1 with { RouteFloorCount = 5 },
            hero: P1) with
        {
            Floor = floor,
            Combat = new CombatState([P1, P2, E4], 0, 1, BeforeRound1: true),
        };

    // Plays one sequence on P1 over three rounds: each element at the next occurrence of its slot, at or after the last
    // element's (so several can share a slot, in sequence order).
    private static Fight Sequence(int floor, ImmutableArray<(Point Point, string Id, Src Source)> sequence)
    {
        var bySlot = new List<(string Id, Src Source)>[12];
        for (int k = 0; k < bySlot.Length; k++)
        {
            bySlot[k] = [];
        }

        int cursor = 0;
        foreach (var (point, id, src) in sequence)
        {
            int slot = cursor - (cursor % 4) + Slots.IndexOf(point);
            if (slot < cursor)
            {
                slot += 4;
            }

            bySlot[slot].Add((id, src));
            cursor = slot;
        }

        string name = $"floor {floor}, sequence [{string.Join(", ", sequence.Select(e => $"{e.Point} {Short(e.Id)} {e.Source}"))}]";
        var fight = new Fight(name, Small(floor), bySlot[0]);
        for (int round = 0; round < 3; round++)
        {
            foreach (var (id, src) in bySlot[(round * 4) + 1])
            {
                fight.Apply(Point.WearerAct, id, src, P1);
            }

            fight.EndTurn();
            foreach (var (id, src) in bySlot[(round * 4) + 2])
            {
                fight.Apply(Point.AfterEndTurn, id, src, P1);
            }

            fight.EndTurn();
            foreach (var (id, src) in bySlot[(round * 4) + 3])
            {
                fight.Apply(Point.OffTurn, id, src, P1);
            }

            if (round < 2)
            {
                fight.Starting.AddRange(bySlot[(round + 1) * 4]);
            }

            fight.EndTurn();
        }

        return fight;
    }

    private static IEnumerable<ImmutableArray<(Point Point, string Id, Src Source)>> Sequences()
    {
        yield return [];
        foreach (var a in Elements)
        {
            yield return [a];
            foreach (var b in Elements)
            {
                yield return [a, b];
                foreach (var c in Elements)
                {
                    yield return [a, b, c];
                }
            }
        }
    }

    // --- The properties: each gives the round and a message of the first breach, or null ---

    private delegate (int Round, string Message)? Property(Fight fight);

    // The turns of `unit` in the log, in order: the round and whether its turn start was lost.
    private static List<(int Round, bool Lost)> TurnsOf(Fight fight, UnitId unit)
    {
        var turns = new List<(int Round, bool Lost)>();
        foreach (var (round, e) in fight.Log)
        {
            if (e is TurnStarted started && started.Unit == unit)
            {
                turns.Add(((int)started.Round, false));
            }
            else if (e is TurnStartLost lost && lost.Unit == unit)
            {
                turns[^1] = (turns[^1].Round, true);
            }
        }

        return turns;
    }

    private static (int Round, string Message)? NoConsecutiveLoss(Fight fight)
    {
        foreach (var unit in new[] { P1, P2 })
        {
            var turns = TurnsOf(fight, unit);
            for (int t = 1; t < turns.Count; t++)
            {
                if (turns[t].Lost && turns[t - 1].Lost)
                {
                    return (turns[t].Round, $"party unit {unit.Value} lost the turn starts of rounds {turns[t - 1].Round} and {turns[t].Round}");
                }
            }
        }

        return null;
    }

    private static (int Round, string Message)? AtMostTwoLosses(Fight fight)
    {
        var counts = new Dictionary<UnitId, int>();
        foreach (var (round, e) in fight.Log)
        {
            if (e is TurnStartLost lost)
            {
                counts[lost.Unit] = counts.GetValueOrDefault(lost.Unit) + 1;
                if (counts[lost.Unit] > 2)
                {
                    return (round, $"unit {lost.Unit.Value} lost a third turn start");
                }
            }
        }

        return null;
    }

    private static bool TurnPartMajor(string id) => R.Condition(id).Flags.TurnPartGroup;

    private static bool Hostile(EffectSource source) => source.Unit is not { } unit || !IsParty(unit);

    // Owner ruling 3: once a turn-part major ends on a party unit (but at combat start or end), no hostile turn-part major
    // is applied to it until its next turn's turn-end step is over.
    private static (int Round, string Message)? NoHostileMajorInTheNextTurn(Fight fight)
    {
        var log = fight.Log;
        for (int i = 0; i < log.Count; i++)
        {
            if (log[i].Event is not ConditionEnded ended || !IsParty(ended.Holder) || !TurnPartMajor(ended.ConditionId)
                || ended.Reason is ConditionEndReason.CombatStart or ConditionEndReason.CombatEnd)
            {
                continue;
            }

            int end = Next(log, i + 1, e => e is TurnStarted s && s.Unit == ended.Holder);
            end = Next(log, end + 1, e => e is TurnEnded t && t.Unit == ended.Holder);
            end = Next(log, end + 1, e => e is TurnStarted);
            for (int m = i + 1; m < end; m++)
            {
                if (log[m].Event is ConditionApplied applied && applied.Holder == ended.Holder && TurnPartMajor(applied.ConditionId)
                    && Hostile(applied.Source))
                {
                    return (log[m].Round, $"party unit {ended.Holder.Value} gained a hostile {Short(applied.ConditionId)} in the turn after its {Short(ended.ConditionId)} ended (round {log[i].Round})");
                }
            }
        }

        return null;
    }

    // The index of the first event at or after `from` matching `match`, or the log's length.
    private static int Next(List<(int Round, GameEvent Event)> log, int from, Func<GameEvent, bool> match)
    {
        for (int i = Math.Min(from, log.Count); i < log.Count; i++)
        {
            if (match(log[i].Event))
            {
                return i;
            }
        }

        return log.Count;
    }

    private static void Check(IEnumerable<Fight> fights, string name, Property property)
    {
        foreach (var fight in fights)
        {
            if (property(fight) is { } breach)
            {
                Assert.Fail($"{name}: {breach.Message}. {fight.Describe(breach.Round)}");
            }
        }
    }

    // --- The tests ---

    [Fact]
    public void No_party_unit_loses_two_consecutive_turn_starts() =>
        Check(Generated.Value, nameof(No_party_unit_loses_two_consecutive_turn_starts), NoConsecutiveLoss);

    [Fact]
    public void No_unit_loses_more_than_two_turn_starts_per_fight() =>
        Check(Generated.Value, nameof(No_unit_loses_more_than_two_turn_starts_per_fight), AtMostTwoLosses);

    [Fact]
    public void A_party_unit_gains_no_hostile_turn_part_major_in_its_next_turn() =>
        Check(Generated.Value, nameof(A_party_unit_gains_no_hostile_turn_part_major_in_its_next_turn), NoHostileMajorInTheNextTurn);

    // The exhaustive layer, a class per floor so xUnit runs the two in parallel with the generated fights.
    private static void EveryShortSequence(int floor)
    {
        int count = 0;
        foreach (var sequence in Sequences())
        {
            var fight = Sequence(floor, sequence);
            Check([fight], "no two consecutive", NoConsecutiveLoss);
            Check([fight], "at most two", AtMostTwoLosses);
            Check([fight], "no hostile major in the next turn", NoHostileMajorInTheNextTurn);
            count++;
        }

        // 1 + 32 + 32² + 32³ sequences.
        Assert.Equal(1 + 32 + (32 * 32) + (32 * 32 * 32), count);
    }

    /// <summary>The exhaustive layer on floor 2: an Elite source passes the depth gate, the environment does not.</summary>
    public class OnFloor2
    {
        [Fact]
        public void Every_short_sequence_on_a_party_unit_keeps_the_properties() => EveryShortSequence(2);
    }

    /// <summary>The exhaustive layer on floor 3: the depth gate is open.</summary>
    public class OnFloor3
    {
        [Fact]
        public void Every_short_sequence_on_a_party_unit_keeps_the_properties() => EveryShortSequence(3);
    }

    [Fact]
    public void The_generator_bites()
    {
        var fights = Generated.Value;
        var reasons = fights.SelectMany(f => f.Log).Select(l => l.Event).OfType<ConditionResisted>().Select(r => r.Reason).ToHashSet();
        foreach (var reason in new[]
        {
            ConditionResistReason.Steeled, ConditionResistReason.AlreadyControlled, ConditionResistReason.DepthGate,
            ConditionResistReason.PartyFacing, ConditionResistReason.Unyielding, ConditionResistReason.Composure,
        })
        {
            Assert.Contains(reason, reasons);
        }

        var events = fights.SelectMany(f => f.Log).Select(l => l.Event).ToList();
        Assert.Contains(events, e => e is TurnStartLost);
        Assert.Contains(events, e => e is TurnStartLost lost && IsParty(lost.Unit));
        Assert.Contains(events, e => e is ConditionResisted { Reason: ConditionResistReason.Composure } r && IsParty(r.Holder));
        Assert.Contains(events, e => e is ConditionApplied { ConditionId: Conditions.UnyieldingId, New: true });
        Assert.True(fights.Sum(f => f.Marks) > 0, "no lockout was marked");
    }
}
