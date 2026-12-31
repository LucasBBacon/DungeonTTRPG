using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;
using static Dungeon.Core.Tests.MomentumKit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// Momentum in whole fights (M1-20f Task 6), on shipped content with the hero its class makes and whatever answers: the log
/// replays, a save cut anywhere goes on to the same end, and the Momentum the state holds is the one the events tell of.
/// </summary>
public class MomentumReplayTests
{
    private const string AttackId = "act.attack";
    private const string Onslaught = "ability.vanguard.onslaught";
    private static readonly RulesContext Shipped = ClassFixtures.Rules;

    private static readonly string[] Arms = [Greataxe, Warhammer, Longsword];

    public static TheoryData<string> Weapons => [.. Arms];

    public static TheoryData<string, bool> Fights => new()
    {
        { Greataxe, true }, { Greataxe, false }, { Warhammer, true }, { Warhammer, false }, { Longsword, true }, { Longsword, false },
    };

    // The hero with `weapon` against two foes that stand together in its reach. The seed gives the foes' HP and the hero's
    // policy, `always` more often than the others; `prepare` may change the fight before it begins.
    internal static GameState Start(string weapon, ulong seed, Unit? made = null, Func<GameState, GameState>? prepare = null)
    {
        var random = new Random((int)seed);
        var hero = (made ?? ClassFixtures.Created(1, 1, 1)) with { OffTurnOnHit = random.Next(2) == 0 ? OnHitPolicy.Always : (OnHitPolicy)random.Next(3) };
        Unit Foe(int id, int y) => ToughFoe(id, 2, y) with { Hp = random.Next(5, 60) };
        Unit[] foes = [Foe(2, 0), Foe(3, 1)];

        // One hero in three holds no Hew, so that off its turn the policy pays for Press, on its Momentum target too.
        hero = random.Next(3) == 0 ? hero with { Abilities = [.. hero.Abilities.Except([Hew])] } : hero;
        var s = GameState.Create(ClassFixtures.Field, [hero, .. foes], seed, hero: H);
        s = InFight(Arm(Shipped, s, H, weapon), H, F, X);
        return prepare is null ? s : prepare(s);
    }

    internal sealed record Played(List<Command> Commands, List<GameEvent> Events, GameState Final);

    /// <summary>
    /// Four rounds. The hero steps up to a foe and attacks it, on one turn twice, and may step after it; each foe may step away or
    /// back. Every question is answered at random, among its own options, a free take more often. A command that the state refuses,
    /// or that follows the fight, is left out.
    /// <paramref name="look"/> sees each accepted command with the state before it and its result; <paramref name="hero"/> stands
    /// in for the created one, and <paramref name="prepare"/> may change the fight before it begins.
    /// </summary>
    internal static Played Play(
        string weapon, ulong seed, Action<GameState, StepResult>? look = null, Unit? hero = null, Func<GameState, GameState>? prepare = null)
    {
        var random = new Random((int)seed + 1000);
        var (s, commands, events) = (Start(weapon, seed, hero, prepare), new List<Command>(), new List<GameEvent>());
        bool Do(Command command)
        {
            if (s.Combat is null || Engine.Apply(s, command, Shipped) is not { Ok: true } r)
            {
                return false;
            }

            look?.Invoke(s, r);
            commands.Add(command);
            events.AddRange(r.Events);
            s = r.State;
            while (s.Pending is { } pending)
            {
                int last = pending.Options.Length - 1;
                bool free = pending.Kind == DecisionKind.OnHit && pending.Options[last] == Resolution.TakeFree && random.Next(2) == 0;
                Assert.True(Do(new AnswerDecisionCommand(pending.Id, free ? last : random.Next(last + 1))));
            }

            return true;
        }

        // An attack on the first foe in reach, after up to three steps toward one that stands.
        void Strike()
        {
            UnitId[] order = random.Next(2) == 0 ? [F, X] : [X, F];
            for (int step = 0; step < 4; step++)
            {
                if (order.Any(foe => s.FindUnit(foe) is not null && Do(new UseAbilityCommand(H, AttackId, new UnitsTarget([foe]))))
                    || order.Select(s.FindUnit).FirstOrDefault(u => u is not null) is not { } near
                    || !Do(new MoveCommand(H, near.Pos.X >= s.FindUnit(H)!.Pos.X ? Direction.E : Direction.W)))
                {
                    return;
                }
            }
        }

        for (int turn = 0; turn < 4 && s.Combat is not null; turn++)
        {
            Strike();
            if (random.Next(2) == 0 && Do(new UseAbilityCommand(H, Onslaught, new SelfTarget())))
            {
                Strike();
            }

            if (random.Next(2) == 0)
            {
                Do(new MoveCommand(H, Direction.E));
            }

            Do(new EndTurnCommand(H));
            foreach (var foe in new[] { F, X })
            {
                if (random.Next(2) == 0)
                {
                    Do(new MoveCommand(foe, random.Next(3) == 0 ? Direction.W : Direction.E));
                }

                Do(new EndTurnCommand(foe));
            }
        }

        return new Played(commands, events, s);
    }

    /// <summary>
    /// Review Focus: for each weapon, the first fight in which Momentum is cashed in, and the first in which it ends unused. The
    /// log replays to the same bytes, and so does the fight saved and loaded before any one of its commands: those that answer a
    /// question with a free take, and those with a Momentum held, among them.
    /// </summary>
    [Theory]
    [MemberData(nameof(Fights))]
    public void A_fight_with_Momentum_replays_and_survives_a_save_at_every_command(string weapon, bool cashed)
    {
        ulong seed = 1;
        while (!Play(weapon, seed).Events.Any(e => cashed ? e is MomentumCashedIn : e is MomentumEnded))
        {
            seed++;
            Assert.True(seed < 500, $"no seed plays {weapon}");
        }

        var (played, start) = (Play(weapon, seed), Start(weapon, seed));
        string text = new CommandLog(seed, [.. played.Commands]).Save();
        var log = CommandLog.Load(text);
        Assert.Equal(text, log.Save());
        var replayed = Replay.Run(Snapshot.Load(Snapshot.Save(start)), log.Commands, Shipped);
        Assert.Equal(Snapshot.Save(played.Final), Snapshot.Save(replayed));
        Assert.Equal(StateDigest.Bytes(played.Final), StateDigest.Bytes(replayed));

        var (free, held) = (0, 0);
        for (int cut = 0; cut < played.Commands.Count; cut++)
        {
            var (s, events) = (start, new List<GameEvent>());
            for (int i = 0; i < played.Commands.Count; i++)
            {
                if (i == cut)
                {
                    free += s.Pending?.Options.Contains(Resolution.TakeFree) == true ? 1 : 0;
                    held += Held(s) is not null ? 1 : 0;
                    s = Snapshot.Load(Snapshot.Save(s));
                }

                var r = Engine.Apply(s, played.Commands[i], Shipped);
                Assert.True(r.Ok, $"{weapon}, cut {cut}, command {i}: {r.Error}");
                events.AddRange(r.Events);
                s = r.State;
            }

            Assert.Equal(HeroReplayTests.Canon(played.Events), HeroReplayTests.Canon(events));
            Assert.Equal(Snapshot.Save(played.Final), Snapshot.Save(s));
        }

        Assert.True(free > 0 || !cashed, "no cut at a question with a free take");
        Assert.True(held > free, $"{free} free questions, {held} states with Momentum");
    }

    /// <summary>
    /// Whatever is answered, over 300 seeds of each weapon under every policy, the state holds the Momentum that these rules, kept
    /// here from the events alone, say: set by a paid Press or Empower on the hero's own turn, if the unit hit stands; used up by a
    /// free take; gone with its second turn end or with its target. A question offers the free take exactly for Press and Empower
    /// on that target, and the paid one exactly while a Technique is left; a hit takes at most one charge; there are never more
    /// free takes than Techniques paid for (VG 6.7, "Loop guards"); and every state loads as it was saved. A paid Press or Empower
    /// gives its Momentum before the next attack roll and before the command ends, a question open or not, unless the unit hit
    /// fell; and no command gives one against a unit that it then loses. Each case is met. All of it holds for a hero with Pivot
    /// too (M1-21c), whose charge is paid for in one command and lands in the next, with the question about its push between.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData(PivotKit.Pivot)]
    public void The_state_holds_the_Momentum_the_events_tell_of(string? talent)
    {
        var hero = talent is null ? null : ClassFixtures.Levelled(1, 1, 1, 2, talent);
        var met = new SortedDictionary<string, int>(StringComparer.Ordinal);
        void Meet(string what, bool so = true) => met[what] = met.GetValueOrDefault(what) + (so ? 1 : 0);
        foreach (string weapon in Arms)
        {
            for (ulong seed = 1; seed <= 300; seed++)
            {
                string at = $"{weapon}, seed {seed}";
                Momentum? held = null;
                var (paid, freed, charges) = (0, 0, 0);
                UnitId hit = default;
                string? taken = null;
                Play(weapon, seed, (before, r) =>
                {
                    bool own = before.Combat!.CurrentUnit == H;
                    UnitId? gained = null;
                    foreach (var e in r.Events)
                    {
                        switch (e)
                        {
                            case AttackRolled a:
                                Assert.True(taken is null, $"{at}: {taken} paid for, and no Momentum before the next attack");
                                (hit, charges, taken) = (a.Target, 0, null);
                                break;
                            case AbilityCostPaid { AbilityId: Empower or Hew or Press } p:
                                (charges, paid) = (charges + 1, paid + 1);
                                taken = own && p.AbilityId != Hew ? p.AbilityId : null;
                                Meet("a Technique paid off the turn while one was held", !own && held is not null);
                                Meet("Press or Empower paid off the turn on its target", !own && held?.Target == hit && p.AbilityId != Hew);
                                break;
                            case MomentumGained g:
                                Assert.True(taken is not null && g == new MomentumGained(H, hit), at);
                                Meet("renewed on its target", held?.Target == hit);
                                Meet("replaced by another", held is not null && held.Target != hit);
                                (held, taken, gained) = (new Momentum(hit, 2), null, hit);
                                break;
                            case MomentumCashedIn c:
                                Assert.True(own && held?.Target == hit && c.Target == hit && c.AbilityId is Press or Empower, at);
                                (held, charges, freed) = (null, charges + 1, freed + 1);
                                Meet("free " + c.AbilityId);
                                break;
                            case TurnEnded { Unit: var unit } when unit == H && held is not null:
                                held = held with { TurnEndsLeft = held.TurnEndsLeft - 1 };
                                break;
                            case MomentumEnded { Reason: MomentumEndReason.Expired } x:
                                Assert.True(held == new Momentum(x.Target, 0), at);
                                held = null;
                                Meet("expired");
                                break;
                            case MomentumEnded x:
                                Assert.True(x.Reason == MomentumEndReason.TargetGone && held?.Target == x.Target, at);
                                Assert.True(gained != x.Target, $"{at}: given against {x.Target} and lost with it in one command");
                                Assert.Null(r.State.FindUnit(x.Target));
                                held = null;
                                Meet("its target gone");
                                break;
                            case UnitDied d when d.Unit == hit:
                                Meet("a paid hit that killed", taken is not null);
                                taken = null;
                                break;
                        }

                        Assert.True(charges <= 1, at);
                    }

                    bool moving = r.State.Pending?.Kind == DecisionKind.OnHitTalent;
                    Assert.True(taken is null || moving, $"{at}: {taken} paid for, and no Momentum");
                    Assert.Equal(held, r.State.FindUnit(H)!.Momentum);
                    Assert.True(freed <= paid, at);
                    Assert.Equal(2 - paid, Pools.Current(Shipped, r.State, H, Pool));
                    Assert.Equal(StateDigest.Of(r.State), StateDigest.Of(Snapshot.Load(Snapshot.Save(r.State))));
                    if (moving)
                    {
                        Assert.Equal(taken is null ? ChargePayer.Momentum : ChargePayer.Paid, r.State.Resolution!.Payer);
                        Assert.Equal((Press, hit), (r.State.Resolution.Taken, r.State.Resolution.Secondary ?? r.State.Resolution.Locked[r.State.Resolution.Index]));
                    }
                    else if (r.State.Pending is { } asked)
                    {
                        string candidate = r.State.Resolution!.Candidate;
                        bool free = held?.Target == hit && candidate is Press or Empower;
                        int[] options = [0, .. paid < 2 ? [1] : Array.Empty<int>(), .. free ? [2] : Array.Empty<int>()];
                        Assert.Equal(options, asked.Options.ToArray());
                        Meet("asked with an empty pool", paid == 2);
                        Meet("free on a Cleave", free && r.State.Resolution.Secondary is not null);
                        Meet("not free for Hew", held?.Target == hit && candidate == Hew);
                    }
                }, hero);
            }
        }

        Assert.True(met.Count == 12, string.Join("; ", met.Select(m => $"{m.Key}: {m.Value}")));
        Assert.True(met.Values.All(n => n >= 5), string.Join("; ", met.Select(m => $"{m.Key}: {m.Value}")));
    }

    /// <summary>
    /// The preview shows the attack with every charge declined (roadmap M1-16, box 3), so Momentum changes nothing in it, with the
    /// pool full or empty; and the declined attack is the one that a hero without Momentum makes.
    /// </summary>
    [Theory]
    [MemberData(nameof(Weapons))]
    public void The_preview_is_the_declined_attack_with_Momentum_too(string weapon)
    {
        static string Shown(GameState s)
        {
            var preview = AbilityUse.Preview(Shipped, s, H, AttackId, new UnitsTarget([F]));
            Assert.Equal(CommandError.None, preview.Error); // two refusals would be equal too
            Assert.Equal(F, Assert.Single(preview.Targets).Target);
            return System.Text.Json.JsonSerializer.Serialize(preview);
        }

        static StepResult Declined(GameState s) => Landed(Shipped, Use(Shipped, s, H, F));
        static string[] Bare(StepResult r) => HeroReplayTests.Canon(r.Events.Where(e => e is not (DecisionRequested or DecisionResolved))).ToArray();

        int asked = 0;
        for (ulong seed = 1; seed <= 20; seed++)
        {
            foreach (int spent in new[] { 0, 2 })
            {
                var plain = Spent(Start(weapon, seed), spent);
                var holding = Holding(plain, new Momentum(F, Momentum.Fresh));
                Assert.Equal(Shown(plain), Shown(holding));
                var r = Declined(holding);
                Assert.Equal(Bare(Declined(plain)), Bare(r with { Events = [.. r.Events.Where(e => e is not MomentumEnded)] }));
                asked += r.Events.Count(e => e is DecisionRequested { Decision.Options.Length: 3 });
            }
        }

        Assert.True(asked > 0);
    }

    /// <summary>
    /// A free take keeps what the question held: a crit guard on the target (Adamant; AR 8.1 rule 7) makes the natural 20 a normal
    /// hit in the roll and in the damage, and spends its charge once, at the landing.
    /// </summary>
    [Fact]
    public void A_crit_guard_holds_through_a_free_take()
    {
        // Round 2, so the vest's other property (Forewarned) is closed.
        GameState Make(ulong seed)
        {
            var s = ItemFixtures.Seed(
                R, Scene(seed, Vanguard(Press)), (ForewarnedTests.IronwoodVest, new ArmourSlot(F), 1)).State;
            return Holding(s with { Combat = s.Combat! with { Round = 2 } }, new Momentum(F, 1));
        }

        var asked = Attack(Make(SeedWhere(Make, Attack, r => r.Events.OfType<AttackRolled>().SingleOrDefault()?.Result is { Hit: true, Roll.Kept: 20 })));
        Assert.False(asked.Events.OfType<AttackRolled>().Single().Result.Crit);
        Assert.DoesNotContain(asked.Events, e => e is ItemChargeSpent);

        var r = Answer(R, asked.State, Resolution.TakeFree);

        Assert.False(RollOn(r).Crit);
        Assert.Equal(PropertyRules.AdamantId, Assert.Single(r.Events.OfType<ItemChargeSpent>()).Pool);
        Assert.Equal([new MomentumCashedIn(H, F, Press)], Told(r));
    }

    /// <summary>A critical hit keeps its crit through a save cut at the question, and the free Press pushes no farther for it.</summary>
    [Fact]
    public void A_critical_hit_takes_Press_free_as_a_plain_one_does()
    {
        GameState Make(ulong seed) => Holding(Scene(seed, Vanguard(Press)), new Momentum(F, Momentum.Fresh));
        var asked = Attack(Make(SeedWhere(Make, Attack, r => r.Events.OfType<AttackRolled>().SingleOrDefault()?.Result is { Crit: true })));
        var r = Answer(R, Snapshot.Load(Snapshot.Save(asked.State)), Resolution.TakeFree);
        Assert.True(RollOn(r).Crit);
        Assert.Equal(1, Assert.Single(r.Events.OfType<ForcedMoved>()).Squares);
    }

    /// <summary>
    /// The weapon's own charge is asked about first, without a free take, since Momentum buys Press and Empower alone; taking
    /// Press free leaves that charge and the Techniques as they were.
    /// </summary>
    [Fact]
    public void A_free_take_spends_no_charge_of_the_weapon()
    {
        const string Thunderous = "ability.item.thunderous";
        var asked = Attack(Hitting(seed => Holding(
            Scene(seed, Vanguard(Press), "item.weapon.thudding_greatclub"), new Momentum(F, Momentum.Fresh))));
        Assert.Equal((Thunderous, "0,1"), (asked.State.Resolution!.Candidate, string.Join(",", asked.State.Pending!.Options)));
        var r = Answered(R, asked, (Thunderous, Resolution.Decline), (Press, Resolution.TakeFree));
        Assert.Empty(r.Events.OfType<ItemChargeSpent>());
        Assert.Equal(2, Left(r.State));
        Assert.Equal([new MomentumCashedIn(H, F, Press)], Told(r));
    }
}
