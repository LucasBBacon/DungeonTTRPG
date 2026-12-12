using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Content;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// M1-16c-2 Task 9 (W 6.3 :474-491, W 7.1 :666-668, W 7.6 :983-986, W 21.2 test 24; owner answer 5; lead's calls 4, 8, 14
/// and 18): Aim. The first weapon attack declared on the wielder's own turn (or as its opener), before it has moved,
/// counts as having advantage for Exploit only: its roll mode is unchanged. It raises <c>VerbFired("verb.aim")</c>
/// (Applied: Aim qualified) at the attack's tail, and <see cref="ExploitApplied.ViaAim"/> is set when Exploit would not
/// have applied without Aim. The hero (1, Dexterity 3) at (0,1) with a longbow; the exposed tough foe (2) at (3,1) unless
/// named. In a fight on the hero's turn unless calm.
/// </summary>
public class AimTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);
    private static readonly UnitId G = new(3);

    private const string Longbow = "item.weapon.longbow";
    private const string FowlersLongbow = "item.weapon.fowlers_longbow";
    private const string Rapier = "item.weapon.rapier";
    private const string Shove = "act.shove";

    private static readonly RulesContext R = RulesWith(
        [AbilityFixtures.Reaction(AbilityFixtures.ShieldWard, ReactionTrigger.AttackRoll, null)]);

    private static readonly GridMap Open = GridMap.Parse(
        "..........",
        "..........",
        "..........");

    // The hero (or `hero`) armed with `weapon`, the foe (or `foe`) exposed, `others` after them. In a fight in id order
    // (the hero first) unless calm.
    private static GameState Scene(
        RulesContext rules, ulong seed, string weapon = Longbow, Unit? hero = null, Unit? foe = null, bool calm = false,
        params Unit[] others)
    {
        var s = GameState.Create(Open, [hero ?? Hero(1, 0, 1, dex: 3), foe ?? ToughFoe(2, 3, 1), .. others], seed);
        s = Give(Arm(rules, s, H, weapon), F, AbilityFixtures.Exposed);
        return calm ? s : InFight(s, [.. s.Units.Select(u => u.Id)]);
    }

    private static StepResult Ok(RulesContext rules, GameState s, Command command)
    {
        var r = Engine.Apply(s, command, rules);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    // The first seeded state (through `make`) on which `act` is `wanted` (default a plain hit), and that step.
    private static (GameState State, StepResult Step) Seeded(
        Func<ulong, GameState> make, Func<GameState, StepResult> act, Func<StepResult, bool>? wanted = null)
    {
        var s = make(SeedWhere(make, act, wanted ?? PlainHit));
        var r = act(s);
        Assert.True((wanted ?? PlainHit)(r));
        return (s, r);
    }

    private static AttackDeclared Declared(StepResult r) => Assert.Single(r.Events.OfType<AttackDeclared>());

    // Aim's one VerbFired on `target`: Applied, from the hero.
    private static void AssertAimed(StepResult r, UnitId target)
    {
        var v = Assert.Single(r.Events.OfType<VerbFired>());
        Assert.Equal((VerbIds.Aim, H, VerbResult.Applied), (v.Verb, v.Source, v.Result));
        Assert.Equal([target], v.Targets.ToArray());
    }

    private static AttackPlan PlanOf(RulesContext rules, GameState s, UnitId target, AttackMode mode = AttackMode.Melee) =>
        WeaponAttack.Plan(rules, s, H, rules.Ability(Attack), mode, target);

    [Fact]
    public void The_first_unmoved_attack_aims()
    {
        var (s, r) = Seeded(x => Scene(R, x), x => Use(R, x, H, F));
        var declared = Declared(r);
        Assert.True(declared.Aim);
        Assert.Equal(RollMode.Normal, declared.RollMode);
        Assert.Null(Rolled(r).Roll.Second);

        // W 7.5 step 15: the attack's one VerbFired, then ExploitApplied, then AbilityResolved.
        Assert.Equal([typeof(VerbFired), typeof(ExploitApplied), typeof(AbilityResolved)], Types(r)[^3..]);
        AssertAimed(r, F);
        Assert.Equal(new ExploitApplied(H, 1, 8, ViaAim: true), r.Events[^2]);

        // The preview shows Aim's line first, and its Exploit dice.
        var attack = AbilityUse.Preview(R, s, H, Attack, new UnitsTarget([F])).Targets[0].Attack!;
        Assert.Equal(1, attack.ExploitDice);
        var line = attack.Verbs[0];
        Assert.Equal((VerbIds.Aim, (UnitId?)null, Rational.Of(1, 1), Rational.Of(0, 1)), (line.Verb, line.Second, line.Chance, line.ExpectedDamage));
        Assert.Empty(line.Parts);
    }

    [Fact]
    public void Aim_under_disadvantage_still_exploits()
    {
        var (_, r) = Seeded(x => Give(Scene(R, x), H, ShakyId), x => Use(R, x, H, F));
        var declared = Declared(r);
        Assert.True(declared.Aim);
        Assert.Equal(RollMode.Disadvantage, declared.RollMode);
        Assert.Equal(new ExploitApplied(H, 1, 8, ViaAim: true), Assert.Single(r.Events.OfType<ExploitApplied>()));
        AssertAimed(r, F);
    }

    [Fact]
    public void Aim_with_advantage_qualifies_once()
    {
        var (_, r) = Seeded(x => Give(Scene(R, x), H, KeenId), x => Use(R, x, H, F));
        var declared = Declared(r);
        Assert.True(declared.Aim);
        Assert.Equal(RollMode.Advantage, declared.RollMode);

        // One Exploit die, not two: Exploit would have applied without Aim.
        Assert.Equal(new ExploitApplied(H, 1, 8, ViaAim: false), Assert.Single(r.Events.OfType<ExploitApplied>()));
        Assert.Equal(2, r.Events.OfType<DamageRolled>().Single().Roll.Parts.Length);
    }

    [Fact]
    public void An_earlier_attack_spends_Aim()
    {
        // The first attack, on the guarded foe, misses; Aim's VerbFired closes step 6. The second, on G, does not aim.
        var rules = R.WithAttacksPerAction(2);
        GameState Make(ulong seed) => Give(Scene(rules, seed, others: [ToughFoe(3, 3, 2)]), F, AbilityFixtures.Guarded);
        var (_, miss) = Seeded(Make, x => Use(rules, x, H, F), Missed);
        Assert.True(Declared(miss).Aim);
        Assert.Equal([typeof(AttackRolled), typeof(VerbFired), typeof(AbilityResolved)], Types(miss)[^3..]);
        AssertAimed(miss, F);
        Assert.DoesNotContain(miss.Events, e => e is ExploitApplied);

        Assert.False(PlanOf(rules, miss.State, G).Aim);
        var second = Ok(rules, miss.State, Command(H, G));
        Assert.False(Declared(second).Aim);
        Assert.DoesNotContain(second.Events, e => e is VerbFired);
    }

    [Fact]
    public void Moving_one_square_spends_Aim()
    {
        var s = Ok(R, Scene(R, 7), new MoveCommand(H, Direction.E)).State;
        Assert.Equal(1, s.FindUnit(H)!.Budget.SquaresMoved);
        Assert.False(PlanOf(R, s, F).Aim);
        var r = Ok(R, s, Command(H, F));
        Assert.False(Declared(r).Aim);
        Assert.DoesNotContain(r.Events, e => e is VerbFired);
    }

    // M1-16e-1 Task 10 (lead's call 20; W 18.4 Settled Aim, W 21.2 test 24): Fowler's Longbow aims after 1 square. The
    // hero (Strength 0, at the longbow's threshold) is not Strained.
    [Fact]
    public void Settled_Aim_aims_after_1_square()
    {
        var s = Ok(R, Scene(R, 7, FowlersLongbow), new MoveCommand(H, Direction.E)).State;
        Assert.Equal(1, s.FindUnit(H)!.Budget.SquaresMoved);
        var plan = PlanOf(R, s, F);
        Assert.False(plan.Strained);
        Assert.True(plan.Aim);
        Assert.Equal(1, plan.ExploitDice);

        var attack = AbilityUse.Preview(R, s, H, Attack, new UnitsTarget([F])).Targets[0].Attack!;
        Assert.Equal(VerbIds.Aim, attack.Verbs[0].Verb);
        var r = Ok(R, s, Command(H, F));
        Assert.True(Declared(r).Aim);
        AssertAimed(r, F);
    }

    // Pin: passes at HEAD; its positive control is Settled_Aim_aims_after_1_square.
    [Fact]
    public void Settled_Aim_does_not_aim_after_2()
    {
        var s = Ok(R, Scene(R, 7, FowlersLongbow, foe: ToughFoe(2, 5, 1)), new MoveCommand(H, Direction.E)).State;
        s = Ok(R, s, new MoveCommand(H, Direction.E)).State;
        Assert.Equal(2, s.FindUnit(H)!.Budget.SquaresMoved);
        var plan = PlanOf(R, s, F);
        Assert.False(plan.Strained);
        Assert.False(plan.Aim);
        var r = Ok(R, s, Command(H, F));
        Assert.False(Declared(r).Aim);
        Assert.DoesNotContain(r.Events, e => e is VerbFired);
    }

    // W 21.2 test 24's Settled Aim item: after 1 square under disadvantage, one d20 roll mode (unchanged by Aim) and
    // the Exploit dice via Aim.
    [Fact]
    public void Settled_Aim_still_exploits_under_disadvantage()
    {
        GameState Make(ulong seed) => Ok(R, Give(Scene(R, seed, FowlersLongbow), H, ShakyId), new MoveCommand(H, Direction.E)).State;
        var (s, r) = Seeded(Make, x => Use(R, x, H, F));
        Assert.Equal(1, s.FindUnit(H)!.Budget.SquaresMoved);
        Assert.False(PlanOf(R, s, F).Strained);
        var declared = Declared(r);
        Assert.True(declared.Aim);
        Assert.Equal(RollMode.Disadvantage, declared.RollMode);
        Assert.Equal(new ExploitApplied(H, 1, 8, ViaAim: true), Assert.Single(r.Events.OfType<ExploitApplied>()));
        AssertAimed(r, F);
    }

    [Fact]
    public void Standing_does_not_spend_Aim()
    {
        var prone = Conditions.Insert(R, Scene(R, 7), Conditions.ProneId, H, new EffectSource(H), ConditionInsert.None).Next;
        var s = Ok(R, prone, new StandCommand(H)).State;
        Assert.True(s.FindUnit(H)!.Budget.MovementUsed > 0);
        Assert.True(PlanOf(R, s, F).Aim);
        Assert.True(Declared(Ok(R, s, Command(H, F))).Aim);
    }

    [Theory]
    [InlineData("improvised")]
    [InlineData("strained")]
    [InlineData("untrained")]
    public void An_off_Aim_does_nothing(string row)
    {
        // An improvised blow with the longbow (the foe adjacent), Strength −1 under the longbow's 0 (Strained), and an
        // untrained hero: Aim is off (W 7.2 rule 5), so nothing aims.
        var rules = row == "untrained" ? R.WithUntrainedUnits([H]) : R;
        var hero = row == "strained" ? Hero(1, 0, 1, str: -1, dex: 3) : null;
        var foe = row == "improvised" ? ToughFoe(2, 1, 1) : null;
        var mode = row == "improvised" ? AttackMode.Improvised : AttackMode.Melee;
        var s = Scene(rules, 7, hero: hero, foe: foe);

        var plan = PlanOf(rules, s, F, mode);
        Assert.Equal(row == "strained", plan.Strained);
        Assert.False(plan.Aim);
        Assert.Equal(0, plan.ExploitDice);
        var r = Ok(rules, s, Command(H, F, mode));
        Assert.False(Declared(r).Aim);
        Assert.DoesNotContain(r.Events, e => e is VerbFired or ExploitApplied);
        Assert.Empty(AbilityUse.Preview(rules, s, H, Attack, new UnitsTarget([F]), mode).Targets[0].Attack!.Verbs);
    }

    [Fact]
    public void Aim_with_Exploit_spent_adds_no_dice()
    {
        static GameState Spent(GameState s) =>
            s with { Units = [.. s.Units.Select(u => u.Id == H ? u with { LastUsed = [new TurnKeyUse(TurnKeys.Exploit, s.TurnId)] } : u)] };

        var (s, r) = Seeded(x => Spent(Scene(R, x)), x => Use(R, x, H, F));
        var plan = PlanOf(R, s, F);
        Assert.True(plan.Aim);
        Assert.Equal(0, plan.ExploitDice);
        Assert.True(Declared(r).Aim);
        Assert.DoesNotContain(r.Events, e => e is ExploitApplied);
        Assert.Single(r.Events.OfType<DamageRolled>().Single().Roll.Parts);
        AssertAimed(r, F);
    }

    // The ward scene: the hero attacks its exposed ally (2) at (3,1), who holds the shield ward on ask (or, unwarded,
    // holds none); a tough foe (3) far off keeps the fight going.
    private static GameState WardScene(ulong seed, string weapon = Longbow, int distance = 3, bool warded = true)
    {
        var plain = Hero(2, distance, 1);
        var ally = warded
            ? plain with
            {
                Abilities = [.. plain.Abilities.Append(AbilityFixtures.ShieldWard).Order(StringComparer.Ordinal)],
                Reactions = [new ReactionSetting(AbilityFixtures.ShieldWard, ReactionMode.AskMe)],
            }
            : plain;
        return Scene(R, seed, weapon, foe: ally, others: [ToughFoe(3, 9, 2)]);
    }

    private static AnswerDecisionCommand Decline(GameState s) => new(s.Pending!.Id, Resolution.Decline);

    // One event, its arrays spelled out (records compare ImmutableArray by reference).
    private static string Describe(GameEvent e) => e switch
    {
        VerbFired v => $"VerbFired {v.Verb} {v.Source} [{string.Join(",", v.Targets)}] {v.Result}",
        DamageRolled d => $"DamageRolled {d.Target} {d.Roll.Crit} "
            + string.Join("; ", d.Roll.Parts.Select(p => $"{p.Part} [{string.Join(",", p.Faces)}] {p.Raw}")),
        _ => e.ToString(),
    };

    private static string[] FromRoll(StepResult r) =>
        [.. r.Events.SkipWhile(e => e is not AttackRolled).Select(Describe)];

    [Fact]
    public void A_suspended_attack_keeps_its_Aim()
    {
        // The asked attack holds Aim in its frame; declined, it resumes into the same tail as the unwarded attack on the
        // same seed: the hit, Aim's VerbFired, then Exploit via Aim.
        StepResult Resumed(GameState x)
        {
            var asked = Engine.Apply(x, Command(H, F), R);
            return asked.State.Pending is { Kind: DecisionKind.Reaction } ? Engine.Apply(asked.State, Decline(asked.State), R) : asked;
        }

        bool Hit(StepResult r) => r.Ok && r.State.Resolution is null && r.Events.Any(e => e is DamageDealt d && d.Target == F);
        ulong seed = SeedWhere(x => WardScene(x), Resumed, Hit);

        var asked = Ok(R, WardScene(seed), Command(H, F));
        Assert.True(Declared(asked).Aim);
        Assert.True(asked.State.Resolution!.Aim);
        var resumed = Ok(R, asked.State, Decline(asked.State));
        Assert.True(Hit(resumed));

        var plain = Ok(R, WardScene(seed, warded: false), Command(H, F));
        Assert.True(Declared(plain).Aim);
        Assert.Equal(FromRoll(plain), FromRoll(resumed));
        Assert.Equal(new ExploitApplied(H, 1, 8, ViaAim: true), Assert.Single(resumed.Events.OfType<ExploitApplied>()));
        AssertAimed(resumed, F);
    }

    [Fact]
    public void A_resume_whose_aim_differs_from_the_plan_throws()
    {
        // A rapier never aims: a saved frame tampered to aim loads (a weapon frame may aim), and the resume refuses it.
        var asked = Ok(R, WardScene(7, Rapier, distance: 1), Command(H, F)).State;
        Assert.False(asked.Resolution!.Aim);
        string json = Snapshot.Save(asked);
        Assert.Contains("\"aim\":false,", json);
        var tampered = Snapshot.Load(json.Replace("\"aim\":false,", "\"aim\":true,", StringComparison.Ordinal));
        Assert.True(tampered.Resolution!.Aim);

        var ex = Assert.Throws<InvalidOperationException>(() => Engine.Apply(tampered, Decline(tampered), R));
        Assert.Contains("aim", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void An_opener_aims_and_round_one_aims_again()
    {
        // Owner answer 5: the opener aims, and so does the hero's first round-1 attack. The opener's charge spends round
        // 1's first action, so the rules give two.
        var rules = R.WithActionsPerTurn(2);
        GameState Make(ulong seed) => Scene(rules, seed, calm: true);

        var s = Make(SeedWhere(Make, x => Use(rules, x, H, F), PlainHit));
        var preview = AbilityUse.Preview(rules, s, H, Attack, new UnitsTarget([F])).Targets[0].Attack!;
        Assert.Equal(VerbIds.Aim, preview.Verbs[0].Verb);

        var opener = Ok(rules, s, Command(H, F));
        Assert.True(PlainHit(opener));
        Assert.True(Declared(opener).Aim);
        Assert.Equal(preview.ExploitDice, Assert.Single(opener.Events.OfType<ExploitApplied>()).Dice);
        AssertAimed(opener, F);

        var t = opener.State;
        while (t.Combat!.CurrentUnit != H)
        {
            t = Ok(rules, t, new EndTurnCommand(t.Combat.CurrentUnit)).State;
        }

        var first = Ok(rules, t, Command(H, F));
        Assert.True(Declared(first).Aim);
    }

    [Fact]
    public void A_shove_does_not_spend_Aim()
    {
        // Lead's call 8: a shove (an attack-cost skill contest) is no attack. The sturdy foe beside the hero resists it.
        var rules = R.WithAttacksPerAction(2);
        var s = Give(Scene(rules, 7, foe: ToughFoe(2, 1, 1)), F, SturdyId);
        var shoved = Ok(rules, s, new UseAbilityCommand(H, Shove, new UnitsTarget([F])));
        Assert.Equal(new GridPos(1, 1), shoved.State.FindUnit(F)!.Pos);
        Assert.Equal(0, shoved.State.FindUnit(H)!.Budget.AttacksDeclared);

        var r = Ok(rules, shoved.State, Command(H, F));
        Assert.True(Declared(r).Aim);
    }
}
