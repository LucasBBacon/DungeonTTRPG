using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Damage;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// M1-16c-1 Task 4 (W 7.1 Graze, W 7.5 step 6, W 7.6 "Graze's reaction test"; W 21.2 test 26): on a miss of a Strength
/// greatsword attack whose verb is on, the target takes the wielder's positive Strength as slashing damage, once per turn
/// (<see cref="TurnKeys.Graze"/>), never on a miss a reaction caused, never against a minion. The hero (1) at (0,0) holds a
/// greatsword at Strength 2 unless named; the foes are <see cref="ToughFoe"/>s, guarded (AC +50) so the roll misses.
/// </summary>
public class GrazeTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);
    private static readonly UnitId G = new(3);

    private const string Greatsword = "item.weapon.greatsword";
    private const string WeakId = "test.weak";
    private const int WardAc = 15;

    private static string AcId(int delta) => $"test.graze.ac.{delta}";

    private static readonly string[] AcEffects =
        [.. Enumerable.Range(-30, 61).Where(n => n != 0).Select(n => ContestKit.Def(AcId(n), "gear", ContestKit.Add("armourClass", n)))];

    private static readonly string Weak = ContestKit.Def(WeakId, "condition", ContestKit.Add(StatIds.Number(Ability.Strength), -1));

    private static readonly RulesContext R = RulesWith(
        [MonsterStrike, AbilityFixtures.Reaction(AbilityFixtures.ShieldWard, ReactionTrigger.AttackRoll, null)],
        ItemFixtures.Repository([.. EffectRecords([Weak, .. AcEffects])]));

    // M1-16d-1 Task 4: R with the fixture opportunity attack's record (the OA test rules of the Global Constraints).
    private static readonly RulesContext OaR = RulesWith(
        [MonsterStrike, AbilityFixtures.Reaction(AbilityFixtures.ShieldWard, ReactionTrigger.AttackRoll, null), AbilityFixtures.Opportunity()],
        ItemFixtures.Repository([.. EffectRecords([Weak, .. AcEffects])]));

    private static readonly GridMap Open = GridMap.Parse(
        "........",
        "........",
        "........");

    private static readonly DamagePart Flat2 = new(DamageType.Slashing, 0, 0, 2);

    // The hero (Strength `str`) at (0,0) with a greatsword, the guarded foe `foe` (default a tough foe at (1,0)) and a
    // guarded tough foe 3 at (0,1); `extra` units after them (M1-17e Task 4); in a fight on the hero's turn unless calm.
    private static GameState Scene(
        RulesContext rules, ulong seed, int str = 2, Unit? foe = null, bool calm = false, bool guarded = true, params Unit[] extra)
    {
        var s = GameState.Create(Open, [Hero(1, 0, 0, str: str), foe ?? ToughFoe(2, 1, 0), ToughFoe(3, 0, 1), .. extra], seed);
        s = Arm(rules, s, H, Greatsword);
        s = guarded ? Give(Give(s, F, AbilityFixtures.Guarded), G, AbilityFixtures.Guarded) : s;
        return calm ? s : InFight(s, [H, F, G, .. extra.Select(u => u.Id)]);
    }

    private static StepResult Ok(RulesContext rules, GameState s, Command command)
    {
        var r = Engine.Apply(s, command, rules);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    private static bool Grazed(StepResult r) => r.Events.OfType<VerbFired>().Any(v => v.Verb == MonsterWeapons.GrazeVerb);

    private static bool HasKey(GameState s, UnitId unit) => s.FindUnit(unit)!.LastUsed.Any(u => u.Key == TurnKeys.Graze);

    private static ImmutableArray<VerbPreview> PreviewedVerbs(RulesContext rules, GameState s, UnitId user, UnitId target) =>
        AbilityUse.Preview(rules, s, user, Attack, new UnitsTarget([target])).Targets[0].Attack!.Verbs;

    // The events after the AttackRolled, as types.
    private static Type[] After(StepResult r)
    {
        var types = Types(r);
        return types[(Array.IndexOf(types, typeof(AttackRolled)) + 1)..];
    }

    // A Graze of `flat` slashing by `source` on `target`: one flat part, its DamageDealt, then VerbFired.
    private static void AssertGraze(StepResult r, UnitId source, UnitId target, int flat)
    {
        var rolled = Assert.Single(r.Events.OfType<DamageRolled>());
        Assert.Equal(target, rolled.Target);
        Assert.False(rolled.Roll.Crit);
        var part = Assert.Single(rolled.Roll.Parts);
        Assert.Equal(new DamagePart(DamageType.Slashing, 0, 0, flat), part.Part);
        Assert.Empty(part.Faces);
        Assert.Equal(flat, part.Raw);

        var v = Assert.Single(r.Events.OfType<VerbFired>());
        Assert.Equal((MonsterWeapons.GrazeVerb, source, VerbResult.Applied), (v.Verb, v.Source, v.Result));
        Assert.Equal(new[] { target }, v.Targets.ToArray());
    }

    private static void AssertNoGraze(StepResult r, UnitId user)
    {
        Assert.DoesNotContain(r.Events, e => e is DamageRolled);
        Assert.False(Grazed(r));
        Assert.False(HasKey(r.State, user));
    }

    // --- The miss ---

    [Fact]
    public void A_miss_grazes_for_the_wielders_Strength()
    {
        GameState Make(ulong seed) => Scene(R, seed);
        var s = Make(SeedWhere(Make, x => Use(R, x, H, F), Missed));

        var r = Use(R, s, H, F);
        Assert.True(Missed(r));
        Assert.Equal([typeof(DamageRolled), typeof(DamageDealt), typeof(VerbFired), typeof(AbilityResolved)], After(r));
        AssertGraze(r, H, F, 2);
        var dealt = Assert.Single(r.Events.OfType<DamageDealt>());
        Assert.Equal((F, 2L, 58), (dealt.Target, dealt.Total, dealt.HpAfter));
        Assert.Equal([new TurnKeyUse(TurnKeys.Graze, s.TurnId)], r.State.FindUnit(H)!.LastUsed.ToArray());
    }

    [Fact]
    public void A_second_miss_in_the_same_turn_does_not_graze()
    {
        var rules = R.WithAttacksPerAction(2);
        GameState Make(ulong seed) => Scene(rules, seed);
        StepResult Both(GameState x)
        {
            var first = Use(rules, x, H, F);
            return Missed(first) ? Use(rules, first.State, H, F) : first;
        }

        var s = Make(SeedWhere(Make, Both, Missed));
        var first = Use(rules, s, H, F);
        Assert.True(Missed(first));
        Assert.True(Grazed(first));
        Assert.Empty(PreviewedVerbs(rules, first.State, H, F));

        var second = Use(rules, first.State, H, F);
        Assert.True(Missed(second));
        Assert.DoesNotContain(second.Events, e => e is DamageRolled);
        Assert.False(Grazed(second));
        Assert.Equal(58, second.State.FindUnit(F)!.Hp);
    }

    [Fact]
    public void The_next_own_turn_grazes_again()
    {
        GameState Make(ulong seed) => Scene(R, seed);
        GameState EndRound(GameState t)
        {
            foreach (var who in new[] { H, F, G })
            {
                t = Ok(R, t, new EndTurnCommand(who)).State;
            }

            return t;
        }

        StepResult Next(GameState x)
        {
            var first = Use(R, x, H, F);
            return Missed(first) ? Use(R, EndRound(first.State), H, F) : first;
        }

        var s = Make(SeedWhere(Make, Next, Missed));
        var r1 = Use(R, s, H, F);
        Assert.True(Missed(r1));
        Assert.True(Grazed(r1));

        var t = EndRound(r1.State);
        Assert.Equal(H, t.Combat!.CurrentUnit);
        Assert.True(t.TurnId > s.TurnId);
        Assert.Single(PreviewedVerbs(R, t, H, F));
        var r2 = Use(R, t, H, F);
        Assert.True(Missed(r2));
        AssertGraze(r2, H, F, 2);
        Assert.Equal([new TurnKeyUse(TurnKeys.Graze, t.TurnId)], r2.State.FindUnit(H)!.LastUsed.ToArray());
    }

    [Fact]
    public void An_opener_Graze_does_not_block_the_first_turn_Graze()
    {
        // The opener is charged to the striker's round-1 turn (its one action), so a second action is the seam's.
        var rules = R.WithActionsPerTurn(2);
        GameState Make(ulong seed) => Scene(rules, seed, calm: true);
        GameState ToHero(GameState t)
        {
            while (t.Combat!.CurrentUnit != H)
            {
                t = Ok(rules, t, new EndTurnCommand(t.Combat.CurrentUnit)).State;
            }

            return t;
        }

        StepResult Then(GameState x)
        {
            var opener = Use(rules, x, H, F);
            return Missed(opener) ? Use(rules, ToHero(opener.State), H, F) : opener;
        }

        var s = Make(SeedWhere(Make, Then, Missed));
        long declaration = Turns.CombatStartView(rules, s).TurnId;

        var opener = Use(rules, s, H, F);
        Assert.True(Missed(opener));
        AssertGraze(opener, H, F, 2);
        Assert.Equal([new TurnKeyUse(TurnKeys.Graze, declaration)], opener.State.FindUnit(H)!.LastUsed.ToArray());

        var t = ToHero(opener.State);
        Assert.True(t.TurnId > declaration);
        var first = Use(rules, t, H, F);
        Assert.True(Missed(first));
        AssertGraze(first, H, F, 2);
    }

    [Fact]
    public void A_natural_1_grazes()
    {
        GameState Make(ulong seed) => Scene(R, seed);
        var s = Make(SeedWhere(Make, x => Use(R, x, H, F), r => r.Ok && Rolled(r).Roll.Kept == 1));

        var r = Use(R, s, H, F);
        Assert.Equal(1, Rolled(r).Roll.Kept);
        AssertGraze(r, H, F, 2);
    }

    [Fact]
    public void A_hit_does_not_graze()
    {
        GameState Make(ulong seed) => Scene(R, seed, guarded: false);
        var s = Make(SeedWhere(Make, x => Use(R, x, H, F), PlainHit));

        var r = Use(R, s, H, F);
        Assert.True(PlainHit(r));
        Assert.False(Grazed(r));
        Assert.False(HasKey(r.State, H));
    }

    // --- Who grazes, and whom ---

    [Fact]
    public void A_minion_takes_no_Graze()
    {
        GameState Make(ulong seed) => Scene(R, seed, foe: ToughFoe(2, 1, 0) with { Rank = UnitRank.Minion });
        var s = Make(SeedWhere(Make, x => Use(R, x, H, F), Missed));
        Assert.Empty(PreviewedVerbs(R, s, H, F));

        var r = Use(R, s, H, F);
        Assert.True(Missed(r));
        AssertNoGraze(r, H);
    }

    [Fact]
    public void An_untrained_wielder_does_not_graze()
    {
        var rules = R.WithUntrainedUnits([H]);
        GameState Make(ulong seed) => Scene(rules, seed);
        var s = Make(SeedWhere(Make, x => Use(rules, x, H, F), Missed));
        Assert.Empty(PreviewedVerbs(rules, s, H, F));

        var r = Use(rules, s, H, F);
        Assert.True(Missed(r));
        AssertNoGraze(r, H);
    }

    [Fact]
    public void Strength_1_grazes_for_1()
    {
        GameState Make(ulong seed) => Scene(R, seed, str: 1);
        var s = Make(SeedWhere(Make, x => Use(R, x, H, F), Missed));

        var r = Use(R, s, H, F);
        AssertGraze(r, H, F, 1);
        Assert.Equal(59, r.State.FindUnit(F)!.Hp);
    }

    [Fact]
    public void A_weakened_Strength_1_wielder_is_not_Strained_but_does_not_graze()
    {
        // Strained reads Strength without conditions (W 10.1), so the verb is on; the gate reads it with them: 0.
        GameState Make(ulong seed) => Give(Scene(R, seed, str: 1), H, WeakId);
        var s = Make(SeedWhere(Make, x => Use(R, x, H, F), Missed));
        var plan = WeaponAttack.Plan(R, s, H, R.Ability(Attack), AttackMode.Melee, F);
        Assert.False(plan.Strained);
        Assert.Equal(MonsterWeapons.GrazeVerb, plan.Verb?.Id);
        Assert.Equal(0, Effects.Number(R, s, H, StatIds.Number(Ability.Strength)));
        Assert.Empty(PreviewedVerbs(R, s, H, F));

        var r = Use(R, s, H, F);
        Assert.True(Missed(r));
        AssertNoGraze(r, H);
    }

    // --- A monster's profile greatsword (W 21.2: monster Graze deals the monster's own Strength) ---

    private static readonly UnitId M = new(1);
    private static readonly UnitId T = new(2);

    private static RulesContext Profiled() =>
        R.WithMonsterProfiles([new MonsterAttackProfile(M, MonsterStrike.Id, 0, R.FindItem(Greatsword), false, null)]);

    // The monster (level 4, Strength `str`) at (0,0) and the guarded hero (HP `hp`) at (1,0), the run's hero; the
    // monster's turn.
    private static GameState MonsterScene(ulong seed, int str, int hp = Fixtures.FullHp)
    {
        var monster = Foe(1, 0, 0) with
        {
            Stats = Fixtures.EnemyStats with { Level = 4, Abilities = new Abilities(str, 0, 0, 0, 0, 0) },
            Abilities = [MonsterStrike.Id],
        };
        var s = GameState.Create(Open, [monster, Hero(2, 1, 0) with { Hp = hp }], seed, hero: T);
        return InFight(Give(s, T, AbilityFixtures.Guarded), M, T);
    }

    private static StepResult Strike(RulesContext rules, GameState s) =>
        Engine.Apply(s, new UseAbilityCommand(M, MonsterStrike.Id, new UnitsTarget([T]), null), rules);

    [Fact]
    public void A_profile_greatsword_grazes_for_the_monsters_Strength()
    {
        var rules = Profiled();
        GameState Make(ulong seed) => MonsterScene(seed, str: 2);
        var s = Make(SeedWhere(Make, x => Strike(rules, x), Missed));

        var r = Strike(rules, s);
        Assert.True(Missed(r));
        AssertGraze(r, M, T, 2);
        Assert.Equal(Fixtures.FullHp - 2, r.State.FindUnit(T)!.Hp);
        Assert.Equal(typeof(AbilityResolved), Types(r)[^1]);
    }

    [Fact]
    public void A_Strength_0_profile_is_Strained_and_does_not_graze()
    {
        var rules = Profiled();
        GameState Make(ulong seed) => MonsterScene(seed, str: 0);
        var s = Make(SeedWhere(Make, x => Strike(rules, x), Missed));
        var plan = WeaponAttack.Plan(rules, s, M, rules.Ability(MonsterStrike.Id), AttackMode.Melee, T);
        Assert.True(plan.Strained);
        Assert.Null(plan.Verb);

        var r = Strike(rules, s);
        Assert.True(Missed(r));
        AssertNoGraze(r, M);
    }

    [Fact]
    public void A_Graze_that_kills_the_hero_ends_the_run_with_no_VerbFired()
    {
        var rules = Profiled();
        GameState Make(ulong seed) => MonsterScene(seed, str: 2, hp: 1);
        var s = Make(SeedWhere(Make, x => Strike(rules, x), Missed));

        var r = Strike(rules, s);
        Assert.True(Missed(r));
        var after = After(r);
        Assert.Equal([typeof(DamageRolled), typeof(DamageDealt)], after[..2]);
        Assert.Equal(typeof(RunEnded), after[^1]);
        Assert.DoesNotContain(r.Events, e => e is VerbFired or AbilityResolved);
        Assert.NotNull(r.State.Ended);
        Assert.True(HasKey(r.State, M));
    }

    [Fact]
    public void A_Graze_that_kills_the_last_foe_ends_the_fight_as_a_killing_hit_does()
    {
        GameState Make(ulong seed, bool guarded)
        {
            var s = GameState.Create(Open, [Hero(1, 0, 0, str: 2), Foe(2, 1, 0) with { Hp = 2 }], seed);
            s = Arm(R, s, H, Greatsword);
            return InFight(guarded ? Give(s, F, AbilityFixtures.Guarded) : s, H, F);
        }

        var grazeSeed = SeedWhere(seed => Make(seed, true), x => Use(R, x, H, F), Missed);
        var graze = Use(R, Make(grazeSeed, true), H, F);
        var hitSeed = SeedWhere(seed => Make(seed, false), x => Use(R, x, H, F), PlainHit);
        var hit = Use(R, Make(hitSeed, false), H, F);

        Assert.True(Missed(graze));
        var after = After(graze);
        Assert.Equal(
            [typeof(DamageRolled), typeof(DamageDealt), typeof(UnitDied), typeof(VerbFired), typeof(AbilityResolved)], after[..5]);
        AssertGraze(graze, H, F, 2);
        Assert.Null(graze.State.FindUnit(F));

        // The fight ends exactly as it does after an ordinary killing hit.
        var hitAfter = After(hit);
        int resolved = Array.IndexOf(hitAfter, typeof(AbilityResolved));
        Assert.Equal(typeof(UnitDied), hitAfter[resolved - 1]);
        Assert.Equal(hitAfter[(resolved + 1)..], after[5..]);
        Assert.Equal(hit.State.CombatActive, graze.State.CombatActive);
        Assert.False(graze.State.CombatActive);
    }

    // --- The reaction test (W 7.6) ---

    private static readonly UnitId A = new(2);
    private static readonly UnitId Far = new(3);

    // The hero at (0,0) with a greatsword at Strength 2, the ally A at (1,0) at AC WardAc, holding the shield ward on
    // "ask me" when `ward`, and a tough foe far off; in a fight, the hero's turn.
    private static GameState WardScene(ulong seed, bool ward)
    {
        var plain = Hero(2, 1, 0);
        var ally = ward
            ? plain with
            {
                Abilities = [.. plain.Abilities.Append(AbilityFixtures.ShieldWard).Order(StringComparer.Ordinal)],
                Reactions = [new ReactionSetting(AbilityFixtures.ShieldWard, ReactionMode.AskMe)],
            }
            : plain;
        var s = GameState.Create(Open, [Hero(1, 0, 0, str: 2), ally, ToughFoe(3, 7, 2)], seed);
        s = Arm(R, s, H, Greatsword);
        long delta = WardAc - Effects.Number(R, s, A, "armourClass");
        s = delta == 0 ? s : Give(s, A, AcId((int)delta));
        return InFight(s, H, A, Far);
    }

    private static StepResult Asked(GameState s)
    {
        var r = Ok(R, s, Command(H, A));
        Assert.NotNull(r.State.Pending);
        return r;
    }

    private static StepResult Answer(StepResult asked, bool take) =>
        Ok(R, asked.State, new AnswerDecisionCommand(asked.State.Pending!.Id, take ? Resolution.Take : Resolution.Decline));

    private static StepResult Answered(GameState s, bool take) => Answer(Asked(s), take);

    [Fact]
    public void A_ward_that_turns_a_hit_into_a_miss_denies_Graze()
    {
        GameState Make(ulong seed) => WardScene(seed, ward: true);
        var s = Make(SeedWhere(
            Make, x => Answered(x, take: true), r => Missed(r) && Rolled(r).Total >= WardAc && Rolled(r).Total <= WardAc + 1));

        var r = Answered(s, take: true);
        Assert.Contains(r.Events, e => e is ReactionTaken);
        Assert.Equal(WardAc + 2, Rolled(r).Target);
        AssertNoGraze(r, H);
        Assert.Equal(typeof(AbilityResolved), Types(r)[^1]);
    }

    [Fact]
    public void A_ward_taken_on_a_roll_that_missed_anyway_allows_Graze()
    {
        GameState Make(ulong seed) => WardScene(seed, ward: true);
        var s = Make(SeedWhere(Make, x => Answered(x, take: true), r => Missed(r) && Rolled(r).Total < WardAc));

        var r = Answered(s, take: true);
        Assert.Contains(r.Events, e => e is ReactionTaken);
        AssertGraze(r, H, A, 2);
        Assert.Equal([new TurnKeyUse(TurnKeys.Graze, s.TurnId)], r.State.FindUnit(H)!.LastUsed.ToArray());
    }

    [Fact]
    public void A_suspended_and_resumed_miss_grazes_as_an_unsuspended_one()
    {
        GameState Make(ulong seed) => WardScene(seed, ward: true);
        ulong seed = SeedWhere(Make, x => Answered(x, take: false), Missed);

        var asked = Asked(Make(seed));
        var answered = Answer(asked, take: false);
        var baseline = Use(R, WardScene(seed, ward: false), H, A);
        Assert.True(Missed(baseline));
        Assert.True(Grazed(baseline));

        Type[] window = [typeof(DecisionRequested), typeof(DecisionResolved), typeof(ReactionTaken)];
        var resumed = asked.Events.Concat(answered.Events).Where(e => !window.Contains(e.GetType()));
        Assert.Equal(baseline.Events.Select(Describe), resumed.Select(Describe));
        Assert.Equal(baseline.State.Units.Select(u => (u.Id, u.Hp)), answered.State.Units.Select(u => (u.Id, u.Hp)));
        Assert.Equal(baseline.State.FindUnit(H)!.LastUsed.ToArray(), answered.State.FindUnit(H)!.LastUsed.ToArray());
    }

    // --- M1-16d-1 Task 8: Parry and Graze (W 7.6: a miss a reaction caused never grazes) ---

    private const string Longsword = "item.weapon.longsword";

    // Scene, with the foe F armed with a longsword (its Parry weapon), on `policy` when given; `extra` passed through.
    private static GameState ParryScene(ulong seed, bool guarded, ReactionMode? policy = null, params Unit[] extra)
    {
        var foe = ToughFoe(2, 1, 0);
        foe = policy is { } mode ? foe with { Reactions = [new ReactionSetting(VerbIds.Parry, mode)] } : foe;
        return Arm(R, Scene(R, seed, foe: foe, guarded: guarded, extra: extra), F, Longsword);
    }

    [Fact]
    public void A_Parry_on_a_would_miss_roll_does_not_deny_Graze()
    {
        GameState Make(ulong seed) => ParryScene(seed, guarded: true, ReactionMode.Always);
        var s = Make(SeedWhere(Make, x => Use(R, x, H, F), r => Missed(r) && Rolled(r).Roll.Kept > 1));

        var r = Use(R, s, H, F);
        var taken = Assert.Single(r.Events.OfType<ReactionTaken>());
        Assert.Equal(new ReactionTaken(F, VerbIds.Parry), taken);
        Assert.True(r.Events.IndexOf(taken) < r.Events.IndexOf(r.Events.OfType<AttackRolled>().Single()));
        Assert.True(Missed(r));
        Assert.Equal([typeof(DamageRolled), typeof(DamageDealt), typeof(VerbFired), typeof(AbilityResolved)], After(r));
        AssertGraze(r, H, F, 2);
    }

    [Fact]
    public void A_Parry_that_causes_the_miss_denies_Graze()
    {
        GameState Make(ulong seed) => ParryScene(seed, guarded: false);
        long plain = WeaponAttack.Plan(R, Make(1), H, R.Ability(Attack), AttackMode.Melee, F).Setup.Target;
        var s = Make(SeedWhere(
            Make, x => Use(R, x, H, F), r => r.Ok && Rolled(r) is { Roll.Kept: > 1 and < 20 } a && a.Total - plain is 0 or 1));

        var r = Use(R, s, H, F);
        Assert.Equal(new ReactionTaken(F, VerbIds.Parry), Assert.Single(r.Events.OfType<ReactionTaken>()));
        Assert.True(Missed(r));
        Assert.Equal(plain + WeaponAttack.ParryBonus, Rolled(r).Target);
        AssertNoGraze(r, H);
        Assert.Equal(typeof(AbilityResolved), Types(r)[^1]);
    }

    [Fact]
    public void An_Interpose_that_causes_the_miss_denies_Graze()
    {
        // M1-17e Task 4 (W 7.6: a miss a reaction caused never grazes): unit 4 at (2,1), beside F and at distance 2 from
        // H, Interposes (+2, ifItChangesOutcome); F's Parry is never, so its longsword Parry cannot fire first.
        var interposer = ToughFoe(4, 2, 1) with
        {
            Abilities = [InterposeTests.Interpose],
            Reactions = [new ReactionSetting(InterposeTests.Interpose, ReactionMode.IfItChangesOutcome)],
        };
        GameState Make(ulong seed) => ParryScene(seed, guarded: false, policy: ReactionMode.Never, extra: [interposer]);
        long plain = WeaponAttack.Plan(R, Make(1), H, R.Ability(Attack), AttackMode.Melee, F).Setup.Target;
        var s = Make(SeedWhere(
            Make, x => Use(R, x, H, F), r => r.Ok && Rolled(r) is { Roll.Kept: > 1 and < 20 } a && a.Total - plain is 0 or 1));

        var r = Use(R, s, H, F);
        Assert.Equal(new ReactionTaken(new UnitId(4), InterposeTests.Interpose), Assert.Single(r.Events.OfType<ReactionTaken>()));
        Assert.True(Missed(r));
        Assert.Equal(plain + 2, Rolled(r).Target);
        AssertNoGraze(r, H);
    }

    // --- M1-16d-1 Task 4: W 21.2 test 31, the reactions half (Graze keyed on the global turn id) ---

    // Foe 2 steps E from (1,0) to (2,0) on its turn, leaving the hero's zone: the hero's OA.
    private static StepResult Away(GameState s) => Step(OaR, s, F, Direction.E);

    [Fact]
    public void A_Graze_on_the_own_turn_does_not_block_a_Graze_on_an_opportunity_attack()
    {
        GameState Make(ulong seed) => Reacting(Scene(OaR, seed), H);
        StepResult Both(GameState x)
        {
            var own = Use(OaR, x, H, F);
            return Grazed(own) ? Away(Ok(OaR, own.State, new EndTurnCommand(H)).State) : own;
        }

        var s = Make(SeedWhere(Make, Both, r => Grazed(r) && r.Events.Any(e => e is OpportunityAttacked)));
        var own = Use(OaR, s, H, F);
        Assert.True(Grazed(own));
        Assert.Equal([new TurnKeyUse(TurnKeys.Graze, s.TurnId)], own.State.FindUnit(H)!.LastUsed.ToArray());

        var t = Ok(OaR, own.State, new EndTurnCommand(H)).State;
        Assert.Equal(F, t.Combat!.CurrentUnit);
        Assert.True(t.TurnId > s.TurnId);
        var r = Away(t);
        Assert.Equal(AttackRole.Opportunity, Opportunity(r, H).Role);
        Assert.True(Missed(r));
        AssertGraze(r, H, F, 2);
        Assert.Equal([new TurnKeyUse(TurnKeys.Graze, t.TurnId)], r.State.FindUnit(H)!.LastUsed.ToArray());
    }

    [Fact]
    public void A_Graze_on_a_reaction_does_not_block_the_next_own_turn_Graze()
    {
        // Foe 2's turn first: its step draws the OA, which grazes; on the hero's turn next, a miss on G (0,1) grazes again.
        GameState Make(ulong seed) => InFight(Reacting(Scene(OaR, seed, calm: true), H), F, H, G);
        StepResult Both(GameState x)
        {
            var oa = Away(x);
            return Grazed(oa) ? Use(OaR, Ok(OaR, oa.State, new EndTurnCommand(F)).State, H, G) : oa;
        }

        var s = Make(SeedWhere(Make, Both, r => Missed(r) && Grazed(r)));
        var oa = Away(s);
        Assert.Equal(AttackRole.Opportunity, Opportunity(oa, H).Role);
        AssertGraze(oa, H, F, 2);
        Assert.Equal([new TurnKeyUse(TurnKeys.Graze, s.TurnId)], oa.State.FindUnit(H)!.LastUsed.ToArray());

        var t = Ok(OaR, oa.State, new EndTurnCommand(F)).State;
        Assert.Equal(H, t.Combat!.CurrentUnit);
        Assert.True(t.TurnId > s.TurnId);
        var r = Use(OaR, t, H, G);
        Assert.True(Missed(r));
        AssertGraze(r, H, G, 2);
        Assert.Equal([new TurnKeyUse(TurnKeys.Graze, t.TurnId)], r.State.FindUnit(H)!.LastUsed.ToArray());
    }

    // MonsterAttackTests' Describe, with VerbFired's targets written out.
    private static string Describe(GameEvent e) => e switch
    {
        DamageRolled d => $"DamageRolled {d.Target} {d.Roll.Crit} "
            + string.Join("; ", d.Roll.Parts.Select(p => $"{p.Part} [{string.Join(",", p.Faces)}] {p.Raw}")),
        VerbFired v => $"VerbFired {v.Verb} {v.Source} [{string.Join(",", v.Targets)}] {v.Result}",
        _ => e.ToString(),
    };
}
