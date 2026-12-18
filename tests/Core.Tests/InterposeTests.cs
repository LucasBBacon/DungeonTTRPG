using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-17e Tasks 3-4 (AR 10.3 Interpose, AR 10.4 tier 2; lead's calls 1 to 3, 8; owner answer OQ2): the soldier's role
/// Interpose, <c>react.interpose</c>, an <see cref="ReactionTrigger.AllyAttackRoll"/> reaction (+2 AC to an adjacent
/// ally, <c>ifItChangesOutcome</c>, pool-free). Task 3 covers the record, its settings and its own-walk exclusion; Task 4
/// adds the window. Task 3's scene: the party hero (1) at (0,1), unarmed and holding Interpose, and the enemy (2) at
/// (1,1), holding <c>act.attack</c>, on a 6x3 map. Task 4's <c>Attacking</c> scene: H at (0,1), armed, on its turn
/// against F at (1,1), with each row's Interposers beside F.
/// </summary>
public class InterposeTests
{
    internal const string Interpose = "react.interpose";

    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);

    private static readonly UnitId I = new(3);
    private static readonly UnitId I2 = new(4);

    private const string NoReactId = "test.interpose.no_reaction";

    // M1-17e Task 4: a second always ally-attack-roll reaction, after Interpose by id ('r' < 't').
    private const string Second = "test.interpose.second";

    private const string Longsword = "item.weapon.longsword";
    private const string Flail = "item.weapon.flail";
    private const string Handaxe = "item.weapon.handaxe";
    private const string Spear = "item.weapon.spear";
    private const string Pike = "item.weapon.pike";

    internal static string AcId(int delta) => $"test.interpose.ac.{delta}";

    private static readonly string[] AcEffects =
        [.. Enumerable.Range(-30, 61).Where(n => n != 0).Select(n => ContestKit.Def(AcId(n), "gear", ContestKit.Add("armourClass", n)))];

    private static readonly string NoReact = ContestKit.Def(NoReactId, "trait", """{"target": "unit", "flag": "noReaction"}""");

    internal static readonly RulesContext R = RulesWith(
        [AbilityFixtures.Opportunity(), AbilityFixtures.Reaction(Second, ReactionTrigger.AllyAttackRoll, null)],
        ItemFixtures.Repository([.. EffectRecords([.. AcEffects, NoReact])]));

    private static readonly GridMap Open = GridMap.Parse(
        "......",
        "......",
        "......");

    // H holds Interpose (kept ordinal-sorted); F strikes on F's turn.
    private static GameState Scene(ulong seed)
    {
        var hero = Hero(1, 0, 1);
        hero = hero with { Abilities = [.. hero.Abilities.Append(Interpose).Order(StringComparer.Ordinal)] };
        var s = GameState.Create(Open, [hero, ToughFoe(2, 1, 1) with { Abilities = [Attack] }], seed);
        return InFight(s, F, H);
    }

    [Fact]
    public void The_record_is_the_soldiers_role_Interpose()
    {
        var a = R.Ability(Interpose);
        Assert.Equal(AbilityKind.Reaction, a.Kind);
        Assert.Equal(CostKind.Reaction, a.Cost.Kind);
        Assert.Null(a.Pool);
        Assert.Equal(new ReactionSpec(ReactionTrigger.AllyAttackRoll, 2, ReactionMode.IfItChangesOutcome), a.Reaction);
    }

    // pin: passes once it compiles (Window's trigger filter keeps AllyAttackRoll off the holder's own walk);
    // positive control: Task 4's tier-2 rows, where an adjacent ally's Interpose does fire.
    [Fact]
    public void An_Interposer_never_wards_itself()
    {
        for (ulong seed = 0; seed < 8; seed++)
        {
            var r = Engine.Apply(
                Scene(seed), new UseAbilityCommand(F, Attack, new UnitsTarget([H]), AttackMode.Unarmed), R);
            Assert.True(r.Ok, r.Error.ToString());
            Assert.DoesNotContain(r.Events.OfType<ReactionTaken>(), t => t.AbilityId == Interpose);
            Assert.False(r.State.FindUnit(H)!.Budget.ReactionUsed);
        }
    }

    // Owner answer OQ2: a party ally's "ask me" Interpose is accepted; it is decided as ifItChangesOutcome until M2's prompt.
    [Fact]
    public void A_party_unit_may_set_Interpose_to_ask_me()
    {
        var s = Scene(1);
        var r = Engine.Apply(s, new SetReactionPolicyCommand(H, Interpose, ReactionMode.AskMe), R);
        Assert.True(r.Ok, r.Error.ToString());
        Assert.Equal(ReactionMode.AskMe, Reactions.Mode(R, r.State, H, Interpose));
    }

    [Fact]
    public void Interpose_cannot_be_set_to_whilePoolAtLeastHalf()
    {
        var s = Scene(1);
        var r = Engine.Apply(s, new SetReactionPolicyCommand(H, Interpose, ReactionMode.WhilePoolAtLeastHalf), R);
        Assert.Equal(CommandError.PolicyNeedsPool, r.Error);
    }

    // --- M1-17e Task 4: tier 2 of the window (AR 10.4; lead's calls 2 to 4, 15, 17 and 18) ---

    // An enemy tough foe holding Interpose (and `more`, kept ordinal-sorted), on `mode` when given.
    internal static Unit Interposer(int id, int x, int y, ReactionMode? mode = null, params string[] more)
    {
        var u = ToughFoe(id, x, y) with { Abilities = [.. more.Append(Interpose).Order(StringComparer.Ordinal)] };
        return mode is { } m ? u with { Reactions = Reactions.With(u.Reactions, Interpose, m) } : u;
    }

    // H (1, Strength `str`) at (0,1) with `weapon`, on its turn, against F (2) at (1,1); `others` after F in the fight
    // order (lead's call 20: H holds the weapon only in rows where H attacks F).
    internal static GameState Attacking(ulong seed, string weapon = Longsword, int str = 0, params Unit[] others)
    {
        var s = GameState.Create(Open, [Hero(1, 0, 1, str: str), ToughFoe(2, 1, 1), .. others], seed);
        s = Arm(R, s, H, weapon);
        return InFight(s, [H, F, .. others.Select(o => o.Id)]);
    }

    private static StepResult HStrikes(GameState s) => Use(R, s, H, F);

    private static AttackPlan PlanOf(GameState s, RulesContext? rules = null)
    {
        var rr = rules ?? R;
        return WeaponAttack.Plan(rr, s, H, rr.Ability(Attack), AttackMode.Melee, F);
    }

    // A roll that hits the plain target by `from` to `to` (inclusive), on a face that is neither 1 nor 20.
    private static Func<StepResult, bool> HitBy(long plain, long from, long to) =>
        r => r.Ok && Rolled(r) is { Roll.Kept: > 1 and < 20 } a && a.Total - plain >= from && a.Total - plain <= to;

    // A roll Interpose's +2 would turn from a hit into a miss.
    private static Func<StepResult, bool> Changeable(long plain) => HitBy(plain, 0, 1);

    private static bool ReactionUsed(StepResult r, UnitId unit) => r.State.FindUnit(unit)!.Budget.ReactionUsed;

    // `s` with `unit`'s reaction spent.
    private static GameState Spent(GameState s, UnitId unit)
    {
        var u = s.FindUnit(unit)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), u with { Budget = u.Budget with { ReactionUsed = true } }) };
    }

    // An event as text, a damage roll's parts written out (ParryTests' Describe).
    private static string Describe(GameEvent e) => e is DamageRolled d
        ? $"DamageRolled {d.Target} {d.Roll.Crit} " + string.Join("; ", d.Roll.Parts.Select(p => $"{p.Part} [{string.Join(",", p.Faces)}] {p.Raw}"))
        : e.ToString();

    [Fact]
    public void Interpose_raises_the_target_AC_by_2()
    {
        GameState Make(ulong seed, ReactionMode mode) => Attacking(seed, others: Interposer(3, 2, 0, mode));
        var plan = PlanOf(Make(1, ReactionMode.Never));
        long plain = plan.Setup.Target;
        ulong seed = SeedWhere(x => Make(x, ReactionMode.Never), HStrikes, Changeable(plain));

        var r = HStrikes(Make(seed, ReactionMode.IfItChangesOutcome));
        var taken = Assert.Single(r.Events.OfType<ReactionTaken>());
        Assert.Equal(new ReactionTaken(I, Interpose), taken);
        Assert.InRange(
            r.Events.IndexOf(taken),
            r.Events.IndexOf(r.Events.OfType<AttackDeclared>().Single()) + 1,
            r.Events.IndexOf(r.Events.OfType<AttackRolled>().Single()) - 1);
        var rolled = Rolled(r);
        Assert.Equal(plain + 2, rolled.Target);
        Assert.Equal(plan.Setup.Bonus, rolled.Total - rolled.Roll.Kept);
        Assert.False(rolled.Hit);
        Assert.True(ReactionUsed(r, I));
        Assert.False(ReactionUsed(r, F));
    }

    public static TheoryData<string> PolicyRows =>
        ["always on a hit by 5", "ifItChangesOutcome on a hit by 3", "ifItChangesOutcome on a natural 20", "never on a changeable roll"];

    // The three non-firing rows: pin: pass once they compile (no tier-2 code fires them); positive control:
    // Interpose_raises_the_target_AC_by_2.
    [Theory]
    [MemberData(nameof(PolicyRows))]
    public void Every_Interpose_policy_fires_as_it_says(string row)
    {
        var mode = row switch
        {
            "always on a hit by 5" => ReactionMode.Always,
            "never on a changeable roll" => ReactionMode.Never,
            _ => ReactionMode.IfItChangesOutcome,
        };
        GameState Plain(ulong seed, ReactionMode m) => Attacking(seed, others: Interposer(3, 2, 0, m));
        var first = PlanOf(Plain(1, ReactionMode.Never));

        // The natural 20 row: F's armour class raised so the 20 hits by 0, which the +2 would otherwise beat.
        int delta = checked((int)(20 + first.Setup.Bonus - first.Setup.Target));
        GameState Make(ulong seed, ReactionMode m) =>
            row == "ifItChangesOutcome on a natural 20" && delta != 0 ? Give(Plain(seed, m), F, AcId(delta)) : Plain(seed, m);
        long plain = PlanOf(Make(1, ReactionMode.Never)).Setup.Target;
        Func<StepResult, bool> wanted = row switch
        {
            "always on a hit by 5" => HitBy(plain, 5, 5),
            "ifItChangesOutcome on a hit by 3" => HitBy(plain, 3, 3),
            "ifItChangesOutcome on a natural 20" => r => r.Ok && Rolled(r) is { Roll.Kept: 20 } a && a.Total - plain is 0 or 1,
            "never on a changeable roll" => Changeable(plain),
            _ => throw new ArgumentException(row),
        };
        ulong seed = SeedWhere(x => Make(x, ReactionMode.Never), HStrikes, wanted);

        var r = HStrikes(Make(seed, mode));
        bool fires = mode == ReactionMode.Always;
        Assert.Equal(fires, r.Events.Contains(new ReactionTaken(I, Interpose)));
        Assert.Equal(fires ? 1 : 0, r.Events.OfType<ReactionTaken>().Count());
        Assert.Equal(fires, ReactionUsed(r, I));
        Assert.True(Rolled(r).Hit);
        Assert.Equal(plain + (fires ? 2 : 0), Rolled(r).Target);
    }

    public static TheoryData<string> AskMeRows => ["a changeable roll", "a hit by 3"];

    [Theory]
    [MemberData(nameof(AskMeRows))]
    public void A_party_allys_ask_me_Interpose_is_decided_as_ifItChangesOutcome(string row)
    {
        // Owner answer OQ2: a party ally's "ask me" Interpose prompts no one until M2; it is decided as
        // ifItChangesOutcome. H (1) at (0,1) is unarmed, so no Parry masks tier 2 (lead's call 20); F (2) at (1,1) strikes
        // on its turn; P (3) at (0,0) is beside H.
        var p = new UnitId(3);
        GameState Make(ulong seed, ReactionMode mode)
        {
            var ally = Hero(3, 0, 0);
            ally = ally with
            {
                Abilities = [.. ally.Abilities.Append(Interpose).Order(StringComparer.Ordinal)],
                Reactions = [new ReactionSetting(Interpose, mode)],
            };
            var s = GameState.Create(Open, [Hero(1, 0, 1), ToughFoe(2, 1, 1) with { Abilities = [Attack] }, ally], seed);
            return InFight(s, F, H, p);
        }

        StepResult Strike(GameState s) => Engine.Apply(s, new UseAbilityCommand(F, Attack, new UnitsTarget([H]), AttackMode.Unarmed), R);
        long plain = WeaponAttack.Plan(R, Make(1, ReactionMode.Never), F, R.Ability(Attack), AttackMode.Unarmed, H).Setup.Target;
        ulong seed = SeedWhere(
            x => Make(x, ReactionMode.Never), Strike, row == "a hit by 3" ? HitBy(plain, 3, 3) : Changeable(plain));

        var asked = Strike(Make(seed, ReactionMode.AskMe));
        var baseline = Strike(Make(seed, ReactionMode.IfItChangesOutcome));
        Assert.True(asked.Ok, asked.Error.ToString());
        Assert.Equal(row == "a changeable roll", asked.Events.Contains(new ReactionTaken(p, Interpose)));
        Assert.Equal(row == "a changeable roll" ? 1 : 0, asked.Events.OfType<ReactionTaken>().Count());
        Assert.DoesNotContain(asked.Events, e => e is DecisionRequested);
        Assert.Null(asked.State.Pending);
        Assert.Null(asked.State.Resolution);
        Assert.Equal(baseline.Events.Select(Describe), asked.Events.Select(Describe));
    }

    public static TheoryData<string> SkipRows =>
        ["I's reaction used", "I holds noReaction", "I not adjacent", "a party unit beside F", "a same-faction attacker"];

    // pin: every row passes once it compiles (each gate is in place before any tier-2 code fires); positive control:
    // Interpose_raises_the_target_AC_by_2.
    [Theory]
    [MemberData(nameof(SkipRows))]
    public void Interpose_is_skipped_when(string row)
    {
        var e = new UnitId(5);
        StepResult r;
        GameState s;
        switch (row)
        {
            case "I's reaction used":
                s = Spent(Attacking(1, others: Interposer(3, 2, 0, ReactionMode.Always)), I);
                r = HStrikes(s);
                break;
            case "I holds noReaction":
                s = Give(Attacking(1, others: Interposer(3, 2, 0, ReactionMode.Always)), I, NoReactId);
                r = HStrikes(s);
                break;
            case "I not adjacent":
                s = Attacking(1, others: Interposer(3, 3, 1, ReactionMode.Always));
                r = HStrikes(s);
                break;
            case "a party unit beside F":
                var hero = Hero(3, 2, 0);
                hero = hero with
                {
                    Abilities = [.. hero.Abilities.Append(Interpose).Order(StringComparer.Ordinal)],
                    Reactions = [new ReactionSetting(Interpose, ReactionMode.Always)],
                };
                s = Attacking(1, others: hero);
                r = HStrikes(s);
                break;
            case "a same-faction attacker":
                var made = GameState.Create(
                    Open,
                    [Hero(1, 0, 1), ToughFoe(2, 1, 1), Interposer(3, 2, 0, ReactionMode.Always), ToughFoe(5, 0, 2) with { Abilities = [Attack] }],
                    1);
                s = InFight(made, e, H, F, I);
                r = Engine.Apply(s, new UseAbilityCommand(e, Attack, new UnitsTarget([F]), AttackMode.Unarmed), R);
                break;
            default:
                throw new ArgumentException(row);
        }

        Assert.True(r.Ok, r.Error.ToString());
        Assert.Single(r.Events.OfType<AttackRolled>());
        Assert.DoesNotContain(r.Events, x => x is ReactionTaken);
        Assert.Equal(s.Units.Select(u => (u.Id, u.Budget.ReactionUsed)), r.State.Units.Select(u => (u.Id, u.Budget.ReactionUsed)));
    }

    [Fact]
    public void Tier_1_closes_the_window_before_Interpose()
    {
        // pin: passes once it compiles (tier 1 closes the window first); positive control:
        // Interpose_raises_the_target_AC_by_2.
        var s = Attacking(1, others: Interposer(3, 2, 0, ReactionMode.Always));
        var f = s.FindUnit(F)!;
        s = s with { Units = s.Units.SetItem(s.Units.IndexOf(f), f with { Reactions = Reactions.With(f.Reactions, VerbIds.Parry, ReactionMode.Always) }) };
        s = Arm(R, s, F, Longsword);

        var r = HStrikes(s);
        Assert.Equal(new ReactionTaken(F, VerbIds.Parry), Assert.Single(r.Events.OfType<ReactionTaken>()));
        Assert.False(ReactionUsed(r, I));
    }

    [Fact]
    public void The_lower_id_Interposer_fires()
    {
        // I2 comes first in the turn order; tier 2 walks units by ascending id (lead's call 2).
        var s = GameState.Create(
            Open,
            [Hero(1, 0, 1), ToughFoe(2, 1, 1), Interposer(3, 2, 0, ReactionMode.Always), Interposer(4, 2, 2, ReactionMode.Always)],
            1);
        s = InFight(Arm(R, s, H, Longsword), H, I2, I, F);

        var r = HStrikes(s);
        Assert.Equal(new ReactionTaken(I, Interpose), Assert.Single(r.Events.OfType<ReactionTaken>()));
        Assert.True(ReactionUsed(r, I));
        Assert.False(ReactionUsed(r, I2));
    }

    public static TheoryData<string> WalkRows => ["both always", "first never"];

    [Theory]
    [MemberData(nameof(WalkRows))]
    public void An_allys_abilities_are_walked_in_id_order(string row)
    {
        var mode = row == "both always" ? ReactionMode.Always : ReactionMode.Never;
        var r = HStrikes(Attacking(1, others: Interposer(3, 2, 0, mode, Second)));

        string expected = row == "both always" ? Interpose : Second;
        Assert.Equal(new ReactionTaken(I, expected), Assert.Single(r.Events.OfType<ReactionTaken>()));
    }

    public static TheoryData<bool> PryRows => [true, false];

    [Theory]
    [MemberData(nameof(PryRows))]
    public void Pry_skips_Interpose(bool trained)
    {
        // Lead's call 4 (AR:1120): Pry skips tier 2 by tier rule, read from plan.Ac.Pry. F is shieldless, so Pry drops
        // nothing, yet it shows and fires (owner answer OQ1 (a)). The control row: an untrained flail has no verb, so no
        // Pry, and I fires (the PryTests.An_untrained_flail_wielder_is_not_pried analogue).
        var rules = trained ? R : R.WithUntrainedUnits([H]);
        var s = GameState.Create(Open, [Hero(1, 0, 1, str: 2), ToughFoe(2, 1, 1), Interposer(3, 2, 0, ReactionMode.Always)], 1);
        s = InFight(Arm(rules, s, H, Flail), H, F, I);
        var plan = PlanOf(s, rules);
        Assert.Equal(trained, plan.Ac.Pry);
        Assert.Equal(0, plan.Pried);
        Assert.Equal(trained, plan.PriedInterpose);

        var r = Use(rules, s, H, F);
        Assert.True(r.Ok, r.Error.ToString());
        if (trained)
        {
            Assert.DoesNotContain(r.Events, x => x is ReactionTaken);
            Assert.False(ReactionUsed(r, I));
            Assert.Equal(plan.Setup.Target, Rolled(r).Target);
            var pried = Assert.Single(r.Events.OfType<VerbFired>(), v => v.Verb == VerbIds.Pry);
            Assert.Equal((H, VerbResult.Applied), (pried.Source, pried.Result));
            Assert.Equal(new[] { F }, pried.Targets.ToArray());
        }
        else
        {
            Assert.Equal(new ReactionTaken(I, Interpose), Assert.Single(r.Events.OfType<ReactionTaken>()));
            Assert.Equal(plan.Setup.Target + 2, Rolled(r).Target);
            Assert.DoesNotContain(r.Events.OfType<VerbFired>(), v => v.Verb == VerbIds.Pry);
        }
    }

    // --- AB 7.3: Interpose never answers a reaction attack (Review Focus 3) ---

    [Fact]
    public void No_Interpose_on_an_opportunity_attack()
    {
        // pin: passes once it compiles (the window stops after Parry on a reaction attack); positive control:
        // Interpose_raises_the_target_AC_by_2. F steps E from (1,1) to (2,1), out of H's zone; I at (2,0) is beside F's
        // pre-step square, where the OA meets it.
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var s = GameState.Create(
                Open, [Reacting(Hero(1, 0, 1)), ToughFoe(2, 1, 1), Interposer(3, 2, 0, ReactionMode.Always)], seed);
            s = InFight(Arm(R, s, H, Longsword), F, H, I);

            var r = Step(R, s, F, Direction.E);
            Assert.Equal(AttackRole.Opportunity, Opportunity(r, H).Role);
            Assert.DoesNotContain(r.Events.OfType<ReactionTaken>(), t => t.Reactor == I);
            Assert.False(ReactionUsed(r, I));
        }
    }

    // ParryTests' ReceiveScene: the hero H (1, a longsword, Parry on `parry`) has stepped to (0,1) on its turn, entering
    // the zone of the pike foe (2, an enemy on the hero block, Strength 1) at (2,1), distance 2; with `extra` after them.
    private static GameState ReceiveScene(ulong seed, ReactionMode parry, params Unit[] extra)
    {
        var pikeFoe = Hero(2, 2, 1, str: 1);
        pikeFoe = pikeFoe with { Faction = Faction.Enemy, Stats = pikeFoe.Stats with { HpTier = HpTier.Table, TableHp = 60 }, Hp = 60 };
        var hero = Hero(1, 0, 1) with { Reactions = [new ReactionSetting(VerbIds.Parry, parry)] };
        var s = GameState.Create(Open, [hero, pikeFoe, .. extra], seed);
        return InFight(Arm(R, Arm(R, s, H, Longsword), F, Pike), [H, F, .. extra.Select(u => u.Id)]);
    }

    // The foe's Receive on the hero, called directly, as a step result (ParryTests' Received).
    private static StepResult Received(GameState s)
    {
        var (events, next) = Resolution.Receive(R, s, F, H);
        return new StepResult(next, events, CommandError.None);
    }

    // The Receive's plain target: the pike planned with the Receive role (ParryTests' ReceiveTarget).
    private static long ReceiveTarget(GameState s)
    {
        var pick = WeaponAttack.ReceiveWeapon(R, s, F, 2)!.Value;
        return WeaponAttack.Plan(R, s, F, Resolution.Surrogate(pick), pick.Mode, H, role: AttackRole.Receive).Setup.Target;
    }

    [Fact]
    public void No_Interpose_on_a_Receive()
    {
        // pin: passes once it compiles; positive control: Interpose_raises_the_target_AC_by_2. A party Interposer (3) at
        // (0,0), always, beside the received hero H at (0,1); H's Parry is never.
        var p = new UnitId(3);
        var ally = Hero(3, 0, 0);
        ally = ally with
        {
            Abilities = [.. ally.Abilities.Append(Interpose).Order(StringComparer.Ordinal)],
            Reactions = [new ReactionSetting(Interpose, ReactionMode.Always)],
        };
        var s = ReceiveScene(1, ReactionMode.Never, ally);
        long plain = ReceiveTarget(s);

        var r = Received(s);
        var declared = Assert.Single(r.Events.OfType<AttackDeclared>());
        Assert.Equal((F, AttackRole.Receive), (declared.Source, declared.Role));
        Assert.Equal(plain, Rolled(r).Target);
        Assert.DoesNotContain(r.Events.OfType<ReactionTaken>(), t => t.Reactor == p);
        Assert.False(ReactionUsed(r, p));
    }

    [Fact]
    public void No_Interpose_on_a_reaction_attack_window()
    {
        // pin: passes once it compiles; positive control: Interpose_raises_the_target_AC_by_2. The path a Cleave after an
        // OA takes (Resolution.Cleaved: its window's ReactionAttack).
        var s = Attacking(1, others: Interposer(3, 2, 0, ReactionMode.Always));
        var setup = PlanOf(s).Setup;
        var roll = new D20Roll(RollMode.Normal, 10, null);

        var window = Reactions.Window(
            R, s, F, ReactionTrigger.AttackRoll, setup, roll, new WindowAttack(H, true, ReactionAttack: true, default));
        Assert.Equal(default, window.Fired);
        Assert.Null(window.Ask);
        Assert.Equal(setup, window.Setup);
        Assert.Same(s, window.Next);
    }

    // M1-17e final review IF-1: R plus the ability fixtures, for AbilityFixtures.Strike, a non-weapon attack-roll ability.
    private static readonly RulesContext StrikeRules = RulesWith(
        [.. AbilityFixtures.Definitions], ItemFixtures.Repository([.. EffectRecords([.. AcEffects, NoReact])]));

    public static TheoryData<ReactionMode> NonWeaponModes => [ReactionMode.Always, ReactionMode.IfItChangesOutcome];

    [Theory]
    [MemberData(nameof(NonWeaponModes))]
    public void Interpose_answers_a_non_weapon_abilitys_attack_roll(ReactionMode mode)
    {
        // Lead's call 3: tier 2 also answers a non-weapon ability's attack roll (the ResolveTarget path; AR 10.4 names
        // attack rolls). H (1) at (0,1), holding AbilityFixtures.Strike, on its turn against F (2) at (1,1); I (3) at
        // (2,0), beside F, on `mode`. Red-first: red with ResolveTarget's WindowAttack given a null attacker.
        GameState Make(ulong seed, ReactionMode m)
        {
            var hero = Hero(1, 0, 1);
            hero = hero with { Abilities = [.. hero.Abilities.Append(AbilityFixtures.Strike).Order(StringComparer.Ordinal)] };
            var s = GameState.Create(Open, [hero, ToughFoe(2, 1, 1), Interposer(3, 2, 0, m)], seed);
            return InFight(s, H, F, I);
        }

        StepResult Strike(GameState s) =>
            Engine.Apply(s, new UseAbilityCommand(H, AbilityFixtures.Strike, new UnitsTarget([F])), StrikeRules);
        long plain = Rolled(Strike(Make(1, ReactionMode.Never))).Target;
        ulong seed = SeedWhere(x => Make(x, ReactionMode.Never), Strike, Changeable(plain));

        var r = Strike(Make(seed, mode));
        Assert.True(r.Ok, r.Error.ToString());
        Assert.Equal(new ReactionTaken(I, Interpose), Assert.Single(r.Events.OfType<ReactionTaken>()));
        Assert.Equal(plain + 2, Rolled(r).Target);
        Assert.False(Rolled(r).Hit);
        Assert.True(ReactionUsed(r, I));
        Assert.False(ReactionUsed(r, F));
    }

    // --- W 7.6: the Cleave second gets its own window; Skewer's second unit gets none ---

    [Fact]
    public void An_own_turn_Cleave_second_gets_Interpose()
    {
        // H (1,1) with a handaxe hits F (2,1); the Cleave goes to X (3) at (1,0), first in row-major order around F. I (4)
        // at (0,0) is beside X and at distance 2 from F, so only the Cleave's window has it.
        var x3 = new UnitId(3);
        var i4 = new UnitId(4);
        GameState Make(ulong seed)
        {
            var s = GameState.Create(
                Open, [Hero(1, 1, 1, str: 2), ToughFoe(2, 2, 1), ToughFoe(3, 1, 0), Interposer(4, 0, 0, ReactionMode.Always)], seed);
            return InFight(Arm(R, s, H, Handaxe), H, F, x3, i4);
        }

        bool Cleaved(StepResult r) =>
            r.Ok && r.Events.OfType<AttackRolled>().Any(a => a.Target == F && a.Result.Hit)
            && r.Events.OfType<AttackDeclared>().Any(d => d.Target == x3 && d.Role == AttackRole.Cleave);
        var s = Make(SeedWhere(Make, HStrikes, Cleaved));
        long ac = WeaponAttack.Plan(R, s, H, R.Ability(Attack), AttackMode.Melee, x3, role: AttackRole.Cleave).Setup.Target;

        var r = HStrikes(s);
        Assert.True(Cleaved(r));
        var taken = Assert.Single(r.Events.OfType<ReactionTaken>());
        Assert.Equal(new ReactionTaken(i4, Interpose), taken);
        var declared = r.Events.OfType<AttackDeclared>().Single(d => d.Target == x3);
        Assert.True(r.Events.IndexOf(taken) > r.Events.IndexOf(declared));
        Assert.Equal(ac + 2, r.Events.OfType<AttackRolled>().Single(a => a.Target == x3).Result.Target);
    }

    [Fact]
    public void Skewers_second_unit_gets_no_window()
    {
        // pin: passes once it compiles (W 7.6 :966: Skewer's second unit gets no reaction window); positive control:
        // An_own_turn_Cleave_second_gets_Interpose. H (0,1) with a spear; F (1,1); U (3) at (2,1); I (4) at (3,1),
        // beside U and at distance 2 from F.
        var u3 = new UnitId(3);
        var i4 = new UnitId(4);
        GameState Make(ulong seed)
        {
            var s = GameState.Create(
                Open,
                [Hero(1, 0, 1, str: 2, dex: 3), ToughFoe(2, 1, 1), ToughFoe(3, 2, 1), Interposer(4, 3, 1, ReactionMode.Always)],
                seed);
            return InFight(Arm(R, s, H, Spear), H, F, u3, i4);
        }

        bool Skewered(StepResult r) => r.Ok && r.Events.OfType<VerbFired>().Any(v => v.Verb == TurnKeys.Skewer);
        var r = HStrikes(Make(SeedWhere(Make, HStrikes, Skewered)));
        Assert.True(Skewered(r));
        Assert.DoesNotContain(r.Events.OfType<ReactionTaken>(), t => t.Reactor == i4);
        Assert.False(ReactionUsed(r, i4));
    }

    [Fact]
    public void An_Interpose_take_changes_only_the_Interposers_reaction()
    {
        // pin: passes once it compiles (Task 3's IsAcWindow); positive control: Interpose_raises_the_target_AC_by_2.
        // Review Focus 1: the +2 lands on the target, never on the attacker's bonus.
        var s = Attacking(1, others: Interposer(3, 2, 0, ReactionMode.Always));
        var setup = PlanOf(s).Setup;

        var (taken, next) = Reactions.Take(R, s, I, Interpose, ReactionTrigger.AllyAttackRoll, setup);
        Assert.Equal(setup with { Target = setup.Target + 2 }, taken);
        Assert.Equal(StateDigest.Of(Spent(s, I)), StateDigest.Of(next));
    }

    // --- M1-17f-2 Task 5: the gear skip shuts tier 2 (owner answer OQ2 (b)) ---

    [Fact]
    public void A_gear_shut_window_does_not_take_an_always_Interpose()
    {
        // F in `armour` in slot 1: the Ironwood Vest's Forewarned is open, so H's longsword strike rolls at Disadvantage
        // by gear; the Interposer I beside F is on always.
        GameState Make(string armour) =>
            ItemFixtures.Seed(R, Attacking(1, others: Interposer(3, 2, 0, ReactionMode.Always)), (armour, new ArmourSlot(F), 1)).State;

        var s = Make(ForewarnedTests.IronwoodVest);
        var plan = PlanOf(s);
        Assert.True(plan.WindowShut);
        var r = HStrikes(s);
        Assert.True(r.Ok, r.Error.ToString());
        Assert.DoesNotContain(r.Events, e => e is ReactionTaken);
        Assert.False(ReactionUsed(r, I));
        Assert.Equal(plan.Setup.Target, Rolled(r).Target);

        // Control: F in plain hide, so the window is open and the always Interpose is taken.
        var plain = Make("item.armour.hide");
        Assert.False(PlanOf(plain).WindowShut);
        var c = HStrikes(plain);
        Assert.Equal(new ReactionTaken(I, Interpose), Assert.Single(c.Events.OfType<ReactionTaken>()));
        Assert.Equal(PlanOf(plain).Setup.Target + 2, Rolled(c).Target);
    }
}
