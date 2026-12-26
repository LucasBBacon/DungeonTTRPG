using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// Empower in a whole fight (M1-20e Task 9), on shipped content with the hero its class makes: a fight with each line replays
/// and survives a save at every command, no order of answers breaks the rules of a charge or of a line, and the guards of a hit
/// hold through Empower's question.
/// </summary>
public class EmpowerReplayTests
{
    private const string AttackId = "act.attack";
    private const string OffHandId = "act.offhand";
    private const string Onslaught = "ability.vanguard.onslaught";
    private const string Shield = ItemFixtures.Shield;
    private const string Dagger = "item.weapon.dagger";
    private const string Warhammer = "item.weapon.warhammer";

    private static readonly RulesContext Shipped = ClassFixtures.Rules;

    private static readonly Unit Granted = ClassFixtures.Created(1, 1, 1);

    private static readonly UnitId A = new(4);

    // One scene for each line that acts: the weapons, the foe's square, unit 3's, whether an ally stands at (3,1).
    private static readonly (string Verb, string Main, string? Off, GridPos Foe, GridPos Third, bool Ally)[] Lines =
    [
        ("verb.push", Warhammer, null, new(2, 1), new(6, 2), false),
        ("verb.topple", "item.weapon.mace", null, new(2, 1), new(6, 2), false),
        ("verb.cleave", Greataxe, null, new(2, 1), new(0, 1), false),
        ("verb.skewer", "item.weapon.spear", null, new(2, 1), new(4, 1), true),
        ("verb.receive", "item.weapon.pike", null, new(3, 1), new(6, 2), false),
        (VerbIds.Pry, "item.weapon.flail", null, new(2, 1), new(2, 2), false),
        ("verb.lunge", "item.weapon.rapier", null, new(2, 1), new(6, 2), false),
        ("verb.nick", Dagger, Dagger, new(2, 1), new(3, 2), false),
    ];

    public static TheoryData<string> Verbs => [.. Lines.Select(l => l.Verb)];

    // The scene of `verb` on the hero's turn: each foe makes opportunity attacks. In Pry's each would also Interpose for the
    // other, which Pry denies; or, with `shields`, each holds a shield instead, and that fight cannot be saved, since a save
    // holds no item of a foe (M1-15a).
    private static GameState Scene(string verb, ulong seed, OnHitPolicy policy, int hp = 60, int thirdHp = 60, bool shields = false)
    {
        var line = Lines.Single(l => l.Verb == verb);
        Unit Foe(int id, GridPos at, int left) => ToughFoe(id, at.X, at.Y) with
        {
            Hp = left,
            Abilities = verb == VerbIds.Pry && !shields ? [AttackId, InterposeTests.Interpose, "react.opportunity"] : [AttackId, "react.opportunity"],
        };
        Unit[] units =
        [
            Granted with { OffTurnOnHit = policy }, Foe(2, line.Foe, hp), Foe(3, line.Third, thirdHp),
            .. line.Ally ? [Hero(4, 3, 1)] : Array.Empty<Unit>(),
        ];
        var s = Arm(Shipped, GameState.Create(ClassFixtures.Field, [.. units], seed, hero: H), H, line.Main, line.Off);
        s = !shields ? s : ItemFixtures.Seed(
            Shipped, s, (Shield, new WeaponSetSlot(F, WeaponSetId.A, Hand.Off), 1), (Shield, new WeaponSetSlot(X, WeaponSetId.A, Hand.Off), 1)).State;
        return InFight(s, [.. units.Select(u => u.Id)]);
    }

    private sealed record Played(List<Command> Commands, List<GameEvent> Events, GameState Final, int Marked);

    /// <summary>
    /// Two rounds. The hero attacks, takes Onslaught, attacks again and with the off hand, and steps away; each foe steps at it and
    /// away. A command that the state refuses is left out; <paramref name="take"/> answers each question by its candidate.
    /// <paramref name="look"/> sees every state before a command.
    /// </summary>
    private static Played Play(GameState s, Func<string, bool> take, Action<GameState>? look = null)
    {
        var (commands, events, marked) = (new List<Command>(), new List<GameEvent>(), 0);
        void Do(Command command)
        {
            look?.Invoke(s);
            if (s.Ended is not null || Engine.Apply(s, command, Shipped) is not { Ok: true } r)
            {
                return;
            }

            commands.Add(command);
            events.AddRange(r.Events);
            s = r.State;
            marked += s.FindUnit(H) is { EmpowerMarks.IsEmpty: false } ? 1 : 0;
            while (s.Pending is { } pending)
            {
                Assert.Equal(DecisionKind.OnHit, pending.Kind);
                Do(new AnswerDecisionCommand(pending.Id, take(s.Resolution!.Candidate) ? Resolution.Take : Resolution.Decline));
            }
        }

        void AttackSomeone(string id, AttackMode? mode)
        {
            int before = commands.Count;
            foreach (var target in new[] { F, X })
            {
                if (commands.Count == before && s.FindUnit(target) is not null)
                {
                    Do(new UseAbilityCommand(H, id, new UnitsTarget([target]), mode));
                }
            }
        }

        for (int round = 0; round < 2; round++)
        {
            AttackSomeone(AttackId, null);
            Do(new UseAbilityCommand(H, Onslaught, new SelfTarget()));
            AttackSomeone(AttackId, null);
            AttackSomeone(OffHandId, AttackMode.Throw);
            Do(new MoveCommand(H, Direction.W));
            Do(new EndTurnCommand(H));
            foreach (var foe in new[] { F, X })
            {
                Do(new MoveCommand(foe, Direction.W));
                Do(new MoveCommand(foe, Direction.E));
                Do(new EndTurnCommand(foe));
            }

            Do(new EndTurnCommand(A));
        }

        return new Played(commands, events, s, marked);
    }

    private static string[] LinesOf(IEnumerable<GameEvent> events) => [.. events.OfType<EmpowerApplied>().Select(e => e.VerbId)];

    /// <summary>
    /// The hero takes Empower wherever it is asked about it, and nothing else, for each line in turn. The log replays to the same
    /// bytes, and so does the fight saved and loaded before any one of its commands: those that answer Empower's question, and
    /// those with a live mark, among them.
    /// </summary>
    [Theory]
    [MemberData(nameof(Verbs))]
    public void A_fight_with_a_line_replays_and_survives_a_save_at_every_command(string verb)
    {
        Played Fight(ulong seed) => Play(Scene(verb, seed, OnHitPolicy.Always), id => id == Empower);
        ulong seed = 1;
        while (!LinesOf(Fight(seed).Events).Contains(verb))
        {
            seed++;
            Assert.True(seed < 200, $"no seed plays {verb}");
        }

        var played = Fight(seed);
        Assert.Equal(EmpowerMark.Verbs.Contains(verb), played.Marked > 0);

        string text = new CommandLog(seed, [.. played.Commands]).Save();
        var log = CommandLog.Load(text);
        Assert.Equal(text, log.Save());
        var start = Scene(verb, seed, OnHitPolicy.Always);
        var replayed = Replay.Run(Snapshot.Load(Snapshot.Save(start)), log.Commands, Shipped);
        Assert.Equal(Snapshot.Save(played.Final), Snapshot.Save(replayed));
        Assert.Equal(StateDigest.Bytes(played.Final), StateDigest.Bytes(replayed));

        int asked = 0;
        for (int cut = 0; cut < played.Commands.Count; cut++)
        {
            var (s, events) = (start, new List<GameEvent>());
            for (int i = 0; i < played.Commands.Count; i++)
            {
                asked += i == cut && s.Pending is not null && s.Resolution!.Candidate == Empower ? 1 : 0;
                s = i == cut ? Snapshot.Load(Snapshot.Save(s)) : s;
                var r = Engine.Apply(s, played.Commands[i], Shipped);
                Assert.True(r.Ok, $"{verb}, cut {cut}, command {i}: {r.Error}");
                events.AddRange(r.Events);
                s = r.State;
            }

            Assert.Equal(HeroReplayTests.Canon(played.Events), HeroReplayTests.Canon(events));
            Assert.Equal(Snapshot.Save(played.Final), Snapshot.Save(s));
        }

        // A Receive is never the hero's own hit, so its line is paid by the policy and never asked about.
        Assert.Equal(verb != "verb.receive", asked > 0);
    }

    /// <summary>
    /// Pry's line against a shield, which it drops where the scene above denies an Interpose. A save holds no item of a foe, so
    /// this fight is not saved; its log replays to the same state.
    /// </summary>
    [Fact]
    public void A_fight_against_shields_replays_the_Pry_line()
    {
        static GameState Start(ulong seed) => Scene(VerbIds.Pry, seed, OnHitPolicy.Always, shields: true);
        static Played Fight(ulong seed) => Play(Start(seed), id => id == Empower);
        ulong seed = 1;
        while (!LinesOf(Fight(seed).Events).Contains(VerbIds.Pry))
        {
            seed++;
            Assert.True(seed < 200, "no seed plays verb.pry");
        }

        var played = Fight(seed);
        Assert.True(played.Marked > 0);
        var log = CommandLog.Load(new CommandLog(seed, [.. played.Commands]).Save());
        Assert.Equal(StateDigest.Bytes(played.Final), StateDigest.Bytes(Replay.Run(Start(seed), log.Commands, Shipped)));
    }

    /// <summary>
    /// Whatever is answered, over 60 seeds of each line's scene under every policy, with foes that may fall: a hit takes at most
    /// one charge; a line acts only on a hit that took Empower, by the verb of that weapon; Empower taken with no line is a
    /// hit whose own target fell; no hit moves its target more than 2 squares, the most that a weapon or a line of these scenes
    /// gives, so no two are summed; <c>ifKills</c> never pays for Empower; and every state on
    /// the way loads as it was saved. Each line acts, and each of the cases is met: a target that fell, a saved state with a live
    /// mark, Empower paid off the hero's turn, a hit off its turn under <c>ifKills</c>, and a charge other than Empower.
    /// </summary>
    [Fact]
    public void No_order_of_answers_breaks_the_rules_of_a_line()
    {
        var acted = Lines.ToDictionary(l => l.Verb, _ => 0);
        var (fell, marked, offTurn, spared, others) = (0, 0, 0, 0, 0);
        foreach (var (verb, _, _, _, _, _) in Lines)
        {
            for (int seed = 1; seed <= 60; seed++)
            {
                var random = new Random(seed);
                var policy = (OnHitPolicy)random.Next(3);
                var start = Scene(verb, (ulong)seed, policy, random.Next(1, 40), random.Next(1, 40));
                var taken = new List<string>();
                bool Answer(string id)
                {
                    bool yes = random.Next(2) == 0;
                    taken.AddRange(yes ? [id] : Array.Empty<string>());
                    return yes;
                }

                var played = Play(start, Answer, s =>
                {
                    Assert.Equal(Snapshot.Save(s), Snapshot.Save(Snapshot.Load(Snapshot.Save(s))));
                    marked += s.FindUnit(H) is { } hero && hero.EmpowerMarks.Any(m => m.TurnId == s.TurnId) ? 1 : 0;
                });
                string at = $"{verb}, seed {seed}";
                var paid = new List<string>();
                foreach (var hit in Hits(played.Events))
                {
                    string[] charges =
                    [
                        .. hit.OfType<AbilityCostPaid>().Select(p => p.AbilityId).Where(id => Shipped.Ability(id).Cost.Kind == CostKind.OnHit),
                        .. hit.OfType<MomentumCashedIn>().Select(c => c.AbilityId), // with an empty pool, the take is a free one (M1-20f)
                    ];
                    Assert.True(charges.Length <= 1, at);
                    paid.AddRange(charges);
                    string[] lines = LinesOf(hit);
                    Assert.True(lines.Length <= charges.Count(c => c == Empower), $"{at}: a line without Empower");
                    if (charges.Contains(Empower) && lines.Length == 0)
                    {
                        var target = hit.OfType<AttackRolled>().Single().Target;
                        Assert.Contains(hit, e => e is UnitDied d && d.Unit == target);
                        fell++;
                    }

                    foreach (string line in lines)
                    {
                        Assert.Equal(verb, line);
                        acted[line]++;
                    }

                    others += charges.Length - charges.Count(c => c == Empower);
                    Assert.All(hit.OfType<ForcedMoved>().GroupBy(m => m.Moved), m => Assert.InRange(m.Sum(x => x.Squares), 0, 2));
                }

                // What no answer took was paid off the hero's turn, by the policy.
                foreach (string id in taken)
                {
                    Assert.True(paid.Remove(id), at);
                }

                Assert.True(policy != OnHitPolicy.Never || paid.Count == 0, at);
                Assert.True(policy != OnHitPolicy.IfKills || !paid.Contains(Empower), at);
                offTurn += paid.Count(id => id == Empower);
                spared += policy == OnHitPolicy.IfKills && verb is TurnKeys.Cleave or "verb.receive" ? OffTurnHits(played.Events) : 0;
                if (played.Final.FindUnit(H) is not null)
                {
                    Assert.Equal(
                        2 - played.Events.OfType<AbilityCostPaid>().Count(p => p.AbilityId is Empower or Hew or Press),
                        Pools.Current(Shipped, played.Final, H, Pool));
                }
            }
        }

        Assert.True(
            acted.Values.All(n => n > 0) && fell > 0 && marked > 0 && offTurn > 0 && spared > 0 && others > 0,
            $"{string.Join(", ", acted)}; {fell} fell, {marked} marked, {offTurn} off turn, {spared} spared, {others} others");
    }

    // The hero's hits off its own turn: its opportunity attacks and Receives.
    private static int OffTurnHits(List<GameEvent> events)
    {
        var (hits, role) = (0, AttackRole.Primary);
        foreach (var e in events)
        {
            role = e is AttackDeclared d ? (d.Source == H ? d.Role : AttackRole.Primary) : role;
            hits += e is AttackRolled { Result.Hit: true } && role is AttackRole.Opportunity or AttackRole.Receive ? 1 : 0;
        }

        return hits;
    }

    // The events from each attack roll to the next: one hit each, a Cleave's its own.
    private static List<List<GameEvent>> Hits(List<GameEvent> events)
    {
        var hits = new List<List<GameEvent>>();
        foreach (var e in events)
        {
            if (e is AttackRolled)
            {
                hits.Add([]);
            }

            if (hits.Count > 0)
            {
                hits[^1].Add(e);
            }
        }

        return hits;
    }

    /// <summary>
    /// The preview reads the marks as the attack does: a fist on the marked foe ignores its shield, and a Nick throw beside a
    /// hostile has no disadvantage.
    /// </summary>
    [Fact]
    public void The_preview_of_a_marked_attack_is_the_attack()
    {
        static ContestSetup Shown(GameState s, string id, AttackMode? mode) =>
            AbilityUse.Preview(Shipped, s, H, id, new UnitsTarget([F]), mode).Targets.Single().Setup!.Value;
        static AttackResult Rolled(GameState s, string id, AttackMode? mode) =>
            Engine.Apply(s, new UseAbilityCommand(H, id, new UnitsTarget([F]), mode), Shipped).Events.OfType<AttackRolled>().First().Result;

        var plain = Scene(VerbIds.Pry, 1, OnHitPolicy.Never, shields: true);
        var pried = GameState.MarkEmpower(plain, H, VerbIds.Pry, F);
        Assert.Equal(Shown(plain, AttackId, AttackMode.Unarmed).Target - 2, Shown(pried, AttackId, AttackMode.Unarmed).Target);
        Assert.Equal(Rolled(pried, AttackId, AttackMode.Unarmed).Target, Shown(pried, AttackId, AttackMode.Unarmed).Target);

        var unlocked = Landed(Shipped, Use(Shipped, Scene(VerbIds.Nick, 1, OnHitPolicy.Never), H, F)).State;
        var nicked = GameState.MarkEmpower(unlocked, H, VerbIds.Nick, F);
        Assert.Equal(RollMode.Disadvantage, Shown(unlocked, OffHandId, AttackMode.Throw).Mode);
        Assert.Equal(RollMode.Normal, Shown(nicked, OffHandId, AttackMode.Throw).Mode);
        Assert.Equal(RollMode.Normal, Rolled(nicked, OffHandId, AttackMode.Throw).Roll.Mode);
    }

    public static TheoryData<string> Asked => [.. Lines.Select(l => l.Verb).Where(v => v != "verb.receive")];

    /// <summary>
    /// The preview does not change for a held or a declined Empower (roadmap M1-16, box 3; lead's call 19) on a hit that asks
    /// about it: it is the preview of a hero without Techniques, and the declined hit plays as that hero's does. A Receive asks
    /// nobody, so its line is not here.
    /// </summary>
    [Theory]
    [MemberData(nameof(Asked))]
    public void The_preview_of_a_hit_that_asks_about_Empower_is_the_declined_attack(string verb)
    {
        static GameState Bare(GameState s)
        {
            var hero = s.FindUnit(H)!;
            return s with { Units = s.Units.Replace(hero, hero with { Abilities = [.. hero.Abilities.Except([Empower, Hew, Press])] }) };
        }

        static string Shown(GameState s) =>
            System.Text.Json.JsonSerializer.Serialize(AbilityUse.Preview(Shipped, s, H, AttackId, new UnitsTarget([F])));
        static StepResult Strike(GameState s) => Use(Shipped, s, H, F);

        GameState Make(ulong seed) => Scene(verb, seed, OnHitPolicy.Never);
        var s = Make(SeedWhere(Make, Strike, r => r.Ok && r.State.Resolution?.Candidate == Empower));

        Assert.Equal(Shown(Bare(s)), Shown(s));
        Assert.Equal(
            HeroReplayTests.Canon(Strike(Bare(s)).Events),
            HeroReplayTests.Canon(Landed(Shipped, Strike(s)).Events.Where(e => e is not (DecisionRequested or DecisionResolved))));
    }

    /// <summary>
    /// A crit guard on the target (Adamant; AR 8.1 rule 7) holds through Empower's question: the natural 20 is a normal hit in the
    /// roll and in the damage, taken or declined, and the guard's charge is spent once, at the landing.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_crit_guard_holds_through_Empowers_question(bool take)
    {
        // Round 2, so the vest's other property (Forewarned) is closed.
        GameState Make(ulong seed)
        {
            var s = ItemFixtures.Seed(
                R, TechniqueKit.Scene(seed, Vanguard(Empower), Warhammer), (ForewarnedTests.IronwoodVest, new ArmourSlot(F), 1)).State;
            return s with { Combat = s.Combat! with { Round = 2 } };
        }

        var asked = Attack(Make(SeedWhere(Make, Attack, r => r.Events.OfType<AttackRolled>().SingleOrDefault()?.Result is { Hit: true, Roll.Kept: 20 })));
        Assert.Equal(Empower, asked.State.Resolution!.Candidate);
        Assert.False(asked.Events.OfType<AttackRolled>().Single().Result.Crit);
        Assert.DoesNotContain(asked.Events, e => e is ItemChargeSpent);

        var r = Landed(R, asked, take ? [Empower] : []);

        Assert.False(RollOn(r).Crit);
        Assert.Equal(PropertyRules.AdamantId, Assert.Single(r.Events.OfType<ItemChargeSpent>()).Pool);
        Assert.Equal(take ? 2 : 1, Assert.Single(r.Events.OfType<ForcedMoved>()).Squares);
    }

    /// <summary>
    /// A critical hit takes a line as a plain one does: the damage doubles, the line does not (VG 6.6 gives no line a crit), and a
    /// save cut at the question keeps the crit.
    /// </summary>
    [Fact]
    public void A_critical_hit_does_not_double_a_line()
    {
        GameState Make(ulong seed) => TechniqueKit.Scene(seed, Vanguard(Empower), Warhammer);
        var asked = Attack(Make(SeedWhere(Make, Attack, r => r.Events.OfType<AttackRolled>().SingleOrDefault()?.Result is { Crit: true })));
        var r = Landed(R, asked with { State = Snapshot.Load(Snapshot.Save(asked.State)) }, Empower);
        Assert.True(RollOn(r).Crit);
        Assert.All(RollOn(r).Parts, p => Assert.Equal(2 * p.Part.Dice, p.Faces.Length));
        Assert.Contains(RollOn(r).Parts, p => p.Part.Dice > 0);
        Assert.Equal(2, Assert.Single(r.Events.OfType<ForcedMoved>()).Squares);
    }
}
