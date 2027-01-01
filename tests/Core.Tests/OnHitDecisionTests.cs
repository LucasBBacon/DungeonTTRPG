using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-16b-2 Task 17 (ruling 4; WA-33; owner answer 2; the owner's 2026-12-09 answers on plan calls 18 and 19): a
/// weapon hit on the user's own turn, or on an opener, suspends at W 7.5 step 7 on a <see cref="DecisionKind.OnHit"/>
/// decision when the party user holds a payable <c>onHit</c> ability. Take pays it and lands its effects after the
/// weapon's own (step 11); decline lands the hit as if the user held none. The hero (1, Str 2, a dagger) holds
/// <c>act.attack</c> and <see cref="OnHitId"/>, and attacks an exposed tough foe (2).
/// </summary>
public class OnHitDecisionTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);
    private static readonly UnitId A = new(3);

    private const string Dagger = "item.weapon.dagger";
    private const string Rapier = "item.weapon.rapier";

    private static readonly AbilityDefinition StrikeDef =
        AbilityFixtures.Definitions.Single(d => d.Id == AbilityFixtures.Strike);

    private static readonly RulesContext R = RulesWith(
        [OnHitFixture, StrikeDef, AbilityFixtures.Reaction(AbilityFixtures.ShieldWard, ReactionTrigger.AttackRoll, null)]);

    // The fixture on a turn pool, so an opener's spend is charged to the striker's round-1 turn.
    private static readonly RulesContext TurnPoolRules = RulesWith([OnHitFixture with { Pool = new PoolUse("pool.turn", 1) }]);

    private static readonly GridMap Open = GridMap.Parse(
        "........",
        "........",
        "........");

    private static Unit Holding(Unit u, params string[] ids) =>
        u with { Abilities = [.. u.Abilities.Concat(ids).Order(StringComparer.Ordinal)] };

    // The hero at (0,1) (holding the onHit fixture when `onHit`, and `extra`), armed with `weapon`; the tough foe at
    // (1,1), exposed; in a fight on the hero's turn unless `calm`.
    private static GameState Scene(
        RulesContext rules, ulong seed, bool onHit = true, bool calm = false, Unit? hero = null, string weapon = Dagger,
        params string[] extra)
    {
        var plain = hero ?? Hero(1, 0, 1, str: 2);
        var held = Holding(plain, onHit ? [OnHitId, .. extra] : extra);
        var s = GameState.Create(Open, [held, ToughFoe(2, 1, 1)], seed);
        s = Give(Arm(rules, s, H, weapon), F, AbilityFixtures.Exposed);
        return calm ? s : InFight(s, H, F);
    }

    private static StepResult Ok(RulesContext rules, GameState s, Command command)
    {
        var r = Engine.Apply(s, command, rules);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    private static AnswerDecisionCommand Answer(GameState s, bool take) =>
        new(s.Pending!.Id, take ? Resolution.Take : Resolution.Decline);

    // A hit that asks: accepted, its one roll a plain hit, and an OnHit decision pending.
    private static bool Asks(StepResult r) => PlainHit(r) && r.State.Pending is { Kind: DecisionKind.OnHit };

    // The first seed on which the hero's attack on the foe in Scene asks.
    private static GameState Asking(RulesContext rules, bool calm = false)
    {
        GameState Make(ulong seed) => Scene(rules, seed, calm: calm);
        return Make(SeedWhere(Make, x => Use(rules, x, H, F), Asks));
    }

    private static int MainInstance(GameState s) => Inventory.At(s, new WeaponSetSlot(H, WeaponSetId.A, Hand.Main))!.Id;

    // An event as text, a damage roll's parts written out (the record compares its arrays by reference).
    private static string Describe(GameEvent e) => e switch
    {
        DamageRolled d => $"DamageRolled {d.Target} {d.Roll.Crit} "
            + string.Join("; ", d.Roll.Parts.Select(p => $"{p.Part} [{string.Join(",", p.Faces)}] {p.Raw}")),
        AbilityCostPaid c => $"AbilityCostPaid {c.User} {c.AbilityId} {c.Charged} [{string.Join(", ", c.Pools)}]",
        _ => e.ToString(),
    };

    private static int Spent(GameState s, UnitId unit, string pool) => GameState.SpentCount(s.FindUnit(unit)!.Spent, pool);

    // --- The ask ---

    [Fact]
    public void An_own_turn_hit_asks()
    {
        var s = Asking(R);
        var r = Use(R, s, H, F);

        Assert.Equal([typeof(AttackDeclared), typeof(AttackRolled), typeof(DecisionRequested)], Types(r)[^3..]);
        Assert.DoesNotContain(r.Events, e => e is DamageRolled or AbilityResolved);

        var pending = r.State.Pending!;
        Assert.Equal(DecisionKind.OnHit, pending.Kind);
        Assert.Equal(H, pending.Unit);
        Assert.Equal(s.FindUnit(H)!.Pos, pending.Source);
        Assert.Equal(new[] { 0, 1 }, pending.Options.ToArray());
        Assert.Equal(pending, r.Events.OfType<DecisionRequested>().Single().Decision);

        var frame = r.State.Resolution!;
        var declared = r.Events.OfType<AttackDeclared>().Single();
        Assert.Null(frame.Window);
        Assert.Null(frame.SaveDifficulty);
        Assert.Equal(OnHitId, frame.Candidate);
        Assert.Equal(Attack, frame.AbilityId);
        Assert.Equal(H, frame.User);
        Assert.Equal(0, frame.Index);
        // The setup and roll that hit: together they give the roll event.
        Assert.Equal(Rolled(r), Contests.ResolveAttack(frame.Setup, frame.Roll));
        Assert.Equal(AttackMode.Melee, frame.Mode);
        Assert.Equal(MainInstance(s), frame.Weapon);
        Assert.Equal(declared.Ability, frame.AttackAbility);
        Assert.False(frame.Aim);
        Assert.Null(r.State.FindUnit(H)!.Opener);
    }

    [Fact]
    public void Take_pays_and_lands_the_effect()
    {
        var asked = Use(R, Asking(R), H, F).State;
        Assert.Equal(0, Spent(asked, H, "pool.fight"));
        int hp = asked.FindUnit(F)!.Hp;

        var r = Ok(R, asked, Answer(asked, take: true));

        Assert.Equal(
            [
                typeof(DecisionResolved), typeof(AbilityCostPaid), typeof(DamageRolled), typeof(DamageDealt), typeof(EffectApplied),
                typeof(AbilityResolved),
            ],
            Types(r));
        Assert.Equal(new DecisionResolved(asked.Pending!.Id, H, Resolution.Take), r.Events[0]);
        var paid = Assert.IsType<AbilityCostPaid>(r.Events[1]);
        Assert.Equal((H, OnHitId, default(TurnBudget)), (paid.User, paid.AbilityId, paid.Charged));
        Assert.Equal(new[] { new PoolSpend("pool.fight", 1) }, paid.Pools.ToArray());
        var effect = Assert.IsType<EffectApplied>(r.Events[4]);
        Assert.Equal((AbilityFixtures.Clumsy, F, new EffectSource(H)), (effect.EffectId, effect.Holder, effect.Source));
        Assert.Equal(new AbilityResolved(H, Attack), r.Events[^1]);

        Assert.Equal(1, Spent(r.State, H, "pool.fight"));
        Assert.True(r.State.FindUnit(F)!.Hp < hp);
        Assert.Null(r.State.Pending);
        Assert.Null(r.State.Resolution);
    }

    [Fact]
    public void Take_lands_the_onHit_effect_before_ExploitApplied()
    {
        // Keen and Dexterity: the rapier hit takes Exploit, raised after every effect (W 7.5 steps 10 and 11).
        GameState Make(ulong seed) => Give(Scene(R, seed, hero: Hero(1, 0, 1, dex: 3), weapon: Rapier), H, KeenId);
        var asked = Use(R, Make(SeedWhere(Make, x => Use(R, x, H, F), Asks)), H, F).State;

        var r = Ok(R, asked, Answer(asked, take: true));

        Assert.Equal([typeof(EffectApplied), typeof(ExploitApplied), typeof(AbilityResolved)], Types(r)[^3..]);
        Assert.Single(r.Events.OfType<DamageRolled>());
    }

    [Fact]
    public void Decline_equals_not_holding_it()
    {
        ulong seed = SeedWhere(x => Scene(R, x), x => Use(R, x, H, F), Asks);
        var asked = Use(R, Scene(R, seed), H, F).State;
        var declined = Ok(R, asked, Answer(asked, take: false));
        var twin = Use(R, Scene(R, seed, onHit: false), H, F);

        Assert.True(PlainHit(twin));
        Assert.Null(twin.State.Pending);
        Assert.DoesNotContain(declined.Events, e => e is AbilityCostPaid or EffectApplied);
        Assert.Equal(
            Describe(twin.Events.OfType<DamageRolled>().Single()),
            Describe(declined.Events.OfType<DamageRolled>().Single()));
        Assert.Equal(twin.State.Rng, declined.State.Rng);
        Assert.Equal(twin.State.FindUnit(F)!.Hp, declined.State.FindUnit(F)!.Hp);
        Assert.Equal(0, Spent(declined.State, H, "pool.fight"));
        Assert.Equal(typeof(AbilityResolved), Types(declined)[^1]);
    }

    // A second onHit ability after the fixture in ordinal order, on the turn pool.
    private const string SecondId = "test.onhit2";

    private static readonly RulesContext TwoRules =
        RulesWith([OnHitFixture, OnHitFixture with { Id = SecondId, Pool = new PoolUse("pool.turn", 1) }]);

    [Fact]
    public void Decline_asks_the_next_onHit_ability_in_ordinal_order()
    {
        GameState Make(ulong seed) => Scene(TwoRules, seed, extra: SecondId);
        var asked = Use(TwoRules, Make(SeedWhere(Make, x => Use(TwoRules, x, H, F), Asks)), H, F).State;
        Assert.Equal(OnHitId, asked.Resolution!.Candidate);

        var again = Ok(TwoRules, asked, Answer(asked, take: false));
        Assert.Equal([typeof(DecisionResolved), typeof(DecisionRequested)], Types(again));
        Assert.Equal(SecondId, again.State.Resolution!.Candidate);
        Assert.Equal(DecisionKind.OnHit, again.State.Pending!.Kind);
        Assert.NotEqual(asked.Pending!.Id, again.State.Pending.Id);

        var taken = Ok(TwoRules, again.State, Answer(again.State, take: true));
        var paid = taken.Events.OfType<AbilityCostPaid>().Single();
        Assert.Equal(SecondId, paid.AbilityId);
        Assert.Equal(typeof(AbilityResolved), Types(taken)[^1]);
        Assert.Equal(0, Spent(taken.State, H, "pool.fight"));
        Assert.Equal(1, Spent(taken.State, H, "pool.turn"));
    }

    [Fact]
    public void Take_ends_the_walk_one_per_hit()
    {
        GameState Make(ulong seed) => Scene(TwoRules, seed, extra: SecondId);
        var asked = Use(TwoRules, Make(SeedWhere(Make, x => Use(TwoRules, x, H, F), Asks)), H, F).State;

        var taken = Ok(TwoRules, asked, Answer(asked, take: true));

        Assert.Null(taken.State.Pending);
        Assert.Equal(OnHitId, taken.Events.OfType<AbilityCostPaid>().Single().AbilityId);
        Assert.Single(taken.Events.OfType<EffectApplied>());
        Assert.Equal(typeof(AbilityResolved), Types(taken)[^1]);
    }

    // --- No ask ---

    public static TheoryData<string> NoAskRows => new() { "a miss", "an empty pool", "off turn", "an AttackResolve hit", "a foe user" };

    [Theory]
    [MemberData(nameof(NoAskRows))]
    public void No_ask(string row)
    {
        // Each row's step, and the state it starts from on a seed.
        Func<GameState, StepResult> act = row switch
        {
            "off turn" => x =>
            {
                // Plan call 30: a direct use while the foe holds the turn.
                var (events, next) = Resolution.Use(R, x, H, R.Ability(Attack), new UnitsTarget([F]));
                return new StepResult(next, events, CommandError.None);
            },
            "an AttackResolve hit" => x => Engine.Apply(x, new UseAbilityCommand(H, AbilityFixtures.Strike, new UnitsTarget([F])), R),
            "a foe user" => x => Use(R, x, F, H, AttackMode.Unarmed),
            _ => x => Use(R, x, H, F),
        };
        Func<ulong, GameState> make = row switch
        {
            "a miss" => seed => Give(Scene(R, seed), F, AbilityFixtures.Guarded),
            "an empty pool" => seed => Pools.Spend(R, Scene(R, seed), H, "pool.fight", 1).Next,
            "off turn" => seed => InFight(Scene(R, seed, calm: true), F, H),
            "an AttackResolve hit" => seed => Scene(R, seed, extra: AbilityFixtures.Strike),
            "a foe user" => seed =>
            {
                var s = Scene(R, seed, calm: true);
                var foe = s.FindUnit(F)!;
                s = s with { Units = s.Units.SetItem(s.Units.IndexOf(foe), foe with { Abilities = [Attack, OnHitId] }) };
                return InFight(Give(s, H, AbilityFixtures.Exposed), F, H);
            },
            _ => throw new ArgumentException(row),
        };
        bool miss = row == "a miss";

        var start = make(SeedWhere(make, act, miss ? Missed : PlainHit));
        if (row == "an empty pool")
        {
            Assert.NotEqual(CommandError.None, AbilityUse.Payable(R, start, H, OnHitFixture));
        }

        var r = act(start);

        Assert.True(r.Ok);
        Assert.Null(r.State.Pending);
        Assert.Null(r.State.Resolution);
        Assert.DoesNotContain(r.Events, e => e is DecisionRequested);
        Assert.Equal(typeof(AbilityResolved), Types(r)[^1]);
        Assert.Equal(miss ? 0 : 1, r.Events.OfType<DamageRolled>().Count());
        Assert.DoesNotContain(r.Events, e => e is EffectApplied);
    }

    // --- Chained asks ---

    // The hero at (0,0) holding the onHit fixture and a dagger; the ally (3) at (1,0) holding the shield ward, asking,
    // and exposed; the foe far off at (7,2); in a fight on the hero's turn.
    private static GameState WardScene(ulong seed)
    {
        var plain = Hero(3, 1, 0);
        var ally = Holding(plain, AbilityFixtures.ShieldWard) with
        {
            Reactions = [new ReactionSetting(AbilityFixtures.ShieldWard, ReactionMode.AskMe)],
        };
        var s = GameState.Create(Open, [Holding(Hero(1, 0, 0, str: 2), OnHitId), ToughFoe(2, 7, 2), ally], seed);
        s = Give(Arm(R, s, H, Dagger), A, AbilityFixtures.Exposed);
        return InFight(s, H, A, F);
    }

    // The attack on the ally, its ward answered by `takeWard`.
    private static StepResult WardAnswered(GameState s, bool takeWard)
    {
        var first = Use(R, s, H, A);
        return first.State.Pending is { Kind: DecisionKind.Reaction } ? Engine.Apply(first.State, Answer(first.State, takeWard), R) : first;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_ward_ask_then_an_onHit_ask_are_two_decisions(bool takeWard)
    {
        var s = WardScene(SeedWhere(WardScene, x => WardAnswered(x, takeWard), Asks));
        var first = Ok(R, s, Command(H, A));
        Assert.Equal(DecisionKind.Reaction, first.State.Pending!.Kind);
        var wardFrame = first.State.Resolution!;

        var second = Ok(R, first.State, Answer(first.State, takeWard));
        Assert.Equal([typeof(AttackRolled), typeof(DecisionRequested)], Types(second)[^2..]);
        Assert.DoesNotContain(second.Events, e => e is AbilityResolved or DamageRolled or AttackDeclared);
        Assert.Equal(DecisionKind.OnHit, second.State.Pending!.Kind);
        Assert.Equal(H, second.State.Pending.Unit);

        var frame = second.State.Resolution!;
        Assert.Null(frame.Window);
        Assert.Equal(OnHitId, frame.Candidate);
        // The post-window setup: a taken ward raised the roll target by 2.
        Assert.Equal(wardFrame.Setup.Target + (takeWard ? 2 : 0), frame.Setup.Target);
        Assert.Equal(wardFrame.Roll, frame.Roll);
        Assert.Equal(
            Engine.Dispatchable(R, first.Events).Concat(Engine.Dispatchable(R, second.Events)).ToArray(),
            frame.Held.ToArray());
        // Harmful is written when Continue re-suspends: an attack on an ally harms no one.
        Assert.Equal(Resolution.IsHarmful(R, s, H, [.. first.Events, .. second.Events]), frame.Harmful);

        var third = Ok(R, second.State, Answer(second.State, take: true));
        Assert.Equal(typeof(AbilityResolved), Types(third)[^1]);
        Assert.Single(first.Events.Concat(second.Events).Concat(third.Events).OfType<AttackDeclared>());
        Assert.Single(first.Events.Concat(second.Events).Concat(third.Events).OfType<AttackRolled>());
        Assert.Null(third.State.Pending);
    }

    [Fact]
    public void The_ward_frame_s_harmful_bit_and_held_events_reach_the_onHit_frame()
    {
        // Continue writes Harmful on re-suspension from the use's bit and its events, so a bit already set is kept; the
        // engine holds the stored events, then the answer's. The ward frame is marked by hand: an attack on an ally
        // harms no one and raises no rule event before the hit.
        var s = WardScene(SeedWhere(WardScene, x => WardAnswered(x, false), Asks));
        var first = Ok(R, s, Command(H, A)).State;
        var stood = new UnitStood(H, StandRoute.Movement);
        Assert.NotEmpty(R.EventsRaisedBy(stood));
        var marked = first with { Resolution = first.Resolution! with { Harmful = true, Held = [stood] } };

        var second = Ok(R, marked, Answer(marked, take: false));

        Assert.Equal(DecisionKind.OnHit, second.State.Pending!.Kind);
        Assert.True(second.State.Resolution!.Harmful);
        Assert.Equal(new GameEvent[] { stood }, second.State.Resolution.Held.ToArray());
    }

    // --- The opener ---

    [Fact]
    public void An_opener_hit_asks_before_round_1()
    {
        var s = Asking(R, calm: true);
        Assert.Null(s.Combat);

        var r = Use(R, s, H, F);
        Assert.Contains(r.Events, e => e is CombatStarted);
        Assert.Equal([typeof(AttackRolled), typeof(DecisionRequested)], Types(r)[^2..]);
        Assert.True(r.State.Combat!.BeforeRound1);
        Assert.NotNull(r.State.FindUnit(H)!.Opener);
        Assert.Equal(DecisionKind.OnHit, r.State.Pending!.Kind);
        string json = Snapshot.Save(r.State);
        Assert.Equal(json, Snapshot.Save(Snapshot.Load(json)));

        var move = Engine.Apply(r.State, new MoveCommand(H, Direction.S), R);
        Assert.Equal(CommandError.DecisionPending, move.Error);

        var answered = Ok(R, r.State, Answer(r.State, take: true));
        var types = Types(answered).ToList();
        int resolved = types.IndexOf(typeof(AbilityResolved));
        int turn = types.IndexOf(typeof(TurnStarted));
        Assert.True(resolved >= 0 && resolved < turn, string.Join(", ", types.Select(t => t.Name)));
        Assert.Equal(new TurnStarted(answered.State.Combat!.Order[0], 1), answered.Events[turn]);
        Assert.False(answered.State.Combat.BeforeRound1);
    }

    [Fact]
    public void An_opener_turn_pool_onHit_spend_merges_into_the_charge()
    {
        // A seed whose fight puts the foe first, so the hero's opener mark outlasts the answer's round-1 start.
        GameState Make(ulong seed) => Scene(TurnPoolRules, seed, calm: true);
        var start = Make(SeedWhere(Make, x => Use(TurnPoolRules, x, H, F), r => Asks(r) && r.State.Combat!.Order[0] == F));
        var asked = Use(TurnPoolRules, start, H, F).State;
        Assert.Empty(asked.FindUnit(H)!.Opener!.TurnPools);

        var (events, next) = Resolution.ContinueOnHit(TurnPoolRules, asked, ChargePayer.Paid);
        Assert.Equal(new[] { new PoolSpend("pool.turn", 1) }, next.FindUnit(H)!.Opener!.TurnPools.ToArray());
        Assert.Equal(typeof(AbilityResolved), events[^1].GetType());

        // Through the engine: round 1 starts on the foe, the mark holds the merged spend, and the state loads.
        var t = Ok(TurnPoolRules, asked, Answer(asked, take: true)).State;
        Assert.Equal(F, t.Combat!.CurrentUnit);
        Assert.Equal(new[] { new PoolSpend("pool.turn", 1) }, t.FindUnit(H)!.Opener!.TurnPools.ToArray());
        Assert.Equal(1, Spent(t, H, "pool.turn"));
        string json = Snapshot.Save(t);
        Assert.Equal(json, Snapshot.Save(Snapshot.Load(json)));

        // The striker's round-1 turn keeps the spend.
        t = Ok(TurnPoolRules, t, new EndTurnCommand(F)).State;
        Assert.Equal(H, t.Combat!.CurrentUnit);
        Assert.Null(t.FindUnit(H)!.Opener);
        Assert.Equal(1, Spent(t, H, "pool.turn"));
    }

    // --- Save and load ---

    [Fact]
    public void Save_and_load_while_OnHit_is_pending()
    {
        var start = Asking(R);
        var use = Command(H, F);
        var asked = Ok(R, start, use).State;

        string json = Snapshot.Save(asked);
        Assert.Contains("\"kind\":\"OnHit\"", json);
        Assert.Contains("\"window\":null", json);
        var loaded = Snapshot.Load(json);
        Assert.Equal(json, Snapshot.Save(loaded));
        Assert.Equal(StateDigest.Of(asked), StateDigest.Of(loaded));

        foreach (bool take in new[] { false, true })
        {
            var answer = Answer(asked, take);
            var fromOriginal = Ok(R, asked, answer);
            var fromLoaded = Ok(R, loaded, answer);
            Assert.Equal(StateDigest.Of(fromOriginal.State), StateDigest.Of(fromLoaded.State));
            Assert.Equal(fromOriginal.Events.Select(Describe), fromLoaded.Events.Select(Describe));

            var log = CommandLog.Load(new CommandLog(start.RunSeed, [use, answer]).Save());
            Assert.Equal(StateDigest.Of(fromOriginal.State), StateDigest.Of(Replay.Run(start, log.Commands, R)));
        }
    }

    // --- Rules-dependent frame checks ---

    [Fact]
    public void Each_option_names_its_payer()
    {
        Assert.Null(Resolution.PayerOf(Resolution.Decline));
        Assert.Equal(ChargePayer.Paid, Resolution.PayerOf(Resolution.Take));
        Assert.Equal(ChargePayer.Momentum, Resolution.PayerOf(Resolution.TakeFree));
        Assert.Equal(ChargePayer.PractisedHand, Resolution.PayerOf(Resolution.TakeWithHand));
        Assert.Throws<InvalidOperationException>(() => Resolution.PayerOf(9));
    }

    public static TheoryData<string, bool> BadFrames => new()
    {
        { "a candidate that is not onHit", false },
        { "a candidate that is not onHit", true },
        { "a frame ability that is not a weapon attack", false },
        { "a frame ability that is not a weapon attack", true },
    };

    [Theory]
    [MemberData(nameof(BadFrames))]
    public void ContinueOnHit_throws_for_a_bad_candidate(string bad, bool take)
    {
        var s = OnHitFrameTests.OnHitPending();
        Assert.Equal(CommandError.None, AbilityUse.Payable(R, s, H, OnHitFixture));
        var frame = s.Resolution!;
        var broken = s with
        {
            Resolution = bad switch
            {
                "a candidate that is not onHit" => frame with { Candidate = "act.dash" },
                "a frame ability that is not a weapon attack" => frame with { AbilityId = AbilityFixtures.Strike },
                _ => throw new ArgumentException(bad),
            },
        };

        Assert.Throws<InvalidOperationException>(() => Resolution.ContinueOnHit(R, broken, take ? ChargePayer.Paid : null));
    }
}
