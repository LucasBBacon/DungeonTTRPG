using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using ConditionApplication = Dungeon.Core.Conditions.ConditionApplication;
using ConditionEntry = Dungeon.Core.Conditions.ConditionEntry;
using ConditionInsert = Dungeon.Core.Conditions.ConditionInsert;
using ConditionOutcomeKind = Dungeon.Core.Conditions.ConditionOutcomeKind;
using Conditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// M1-16e-2 Task 10 (W 18.4 Driving, W 7.5 step 14; lead's call 18; owner answer 5; Review Focus 3): on the holder's own
/// turn, after its push moved the target, the holder of a Driving weapon steps into the vacated square: one
/// <see cref="UnitMoved"/> before Push's <see cref="VerbFired"/>, one own square counted while it holds the turn, no
/// movement spent, and nothing provoked. The hero H (1, Strength 2) at (2,2) holds the Driving warhammer
/// (<see cref="SignatureFixtures.DrivingWarhammer"/>: the warhammer has strengthClass none, so it is never Strained); the
/// exposed tough foe F (2) stands east at (3,2). In a fight on the hero's turn unless calm; each row is seeded to a plain
/// hit. Every pin's positive control is <see cref="A_push_steps_into_the_vacated_square"/> unless named.
/// </summary>
public class DrivingTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);
    private static readonly UnitId X = new(3);

    private const string Driving = SignatureFixtures.DrivingWarhammer;
    private const string Warhammer = "item.weapon.warhammer";
    private const string Longsword = "item.weapon.longsword";
    private const string Pike = "item.weapon.pike";

    private static readonly RulesContext R = SignatureFixtures.RulesWith([AbilityFixtures.Opportunity()]);

    // M1-16e-4 Task 5: R holds no Kiter item; these rules hold the charge fixtures (the crossbow) and the Driving warhammer.
    private static readonly RulesContext KR = ChargeFixtures.RulesWith([AbilityFixtures.Opportunity()]);

    private static readonly GridMap Open = GridMap.Parse(
        ".......",
        ".......",
        ".......",
        ".......",
        ".......");

    private static readonly GridPos Start = new(2, 2);
    private static readonly GridPos FAt = new(3, 2);

    // --- Scenes ---

    // A hero block on the enemy side (so not a monster, and trained), 60 HP.
    private static Unit Enemy(int id, int x, int y, int str = 0)
    {
        var u = Hero(id, x, y, str: str);
        return u with { Faction = Faction.Enemy, Stats = u.Stats with { HpTier = HpTier.Table, TableHp = 60 }, Hp = 60 };
    }

    // H with `weapon` at (2,2); F (or `foe`) exposed; `others` after them. In a fight in H, F, others order unless calm.
    private static GameState Scene(
        ulong seed, string weapon = Driving, Unit? foe = null, GridMap? map = null, bool calm = false,
        RulesContext? rules = null, params Unit[] others)
    {
        var s = GameState.Create(map ?? Open, [Hero(1, Start.X, Start.Y, str: 2), foe ?? ToughFoe(2, FAt.X, FAt.Y), .. others], seed);
        s = Give(Arm(rules ?? R, s, H, weapon), F, AbilityFixtures.Exposed);
        return calm ? s : InFight(s, [H, F, .. others.Select(o => o.Id)]);
    }

    // The first seeded state (through `make`) on which `act` is a plain hit, and that step.
    private static (GameState State, StepResult Step) Hitting(Func<ulong, GameState> make, Func<GameState, StepResult> act)
    {
        var s = make(SeedWhere(make, act, PlainHit));
        var r = act(s);
        Assert.True(PlainHit(r));
        return (s, r);
    }

    private static StepResult Strike(GameState s, RulesContext? rules = null) => Use(rules ?? R, s, H, F);

    private static GridPos At(GameState s, UnitId unit) => s.FindUnit(unit)!.Pos;

    private static TurnBudget Budget(GameState s, UnitId unit) => s.FindUnit(unit)!.Budget;

    private static void AssertUnstrained(GameState s, string weapon = Driving) =>
        Assert.False(Weapons.IsStrained(R, s, H, R.FindItem(weapon)!));

    // F pushed (a ForcedMoved on F), and H stayed where it stood: no UnitMoved of H.
    private static void AssertPushedNoStep(StepResult r, GridPos hero)
    {
        Assert.Contains(r.Events, e => e is ForcedMoved m && m.Moved == F);
        Assert.DoesNotContain(r.Events, e => e is UnitMoved m && m.Unit == H);
        Assert.Equal(hero, At(r.State, H));
    }

    // H stepped from `from` into `to`, the square F's push vacated: its one UnitMoved after the ForcedMoved, before
    // Push's VerbFired.
    private static void AssertStepped(StepResult r, GridPos from, GridPos to)
    {
        var step = Assert.Single(r.Events.OfType<UnitMoved>(), m => m.Unit == H);
        Assert.Equal(new UnitMoved(H, from, to), step);
        Assert.Equal(to, At(r.State, H));
        int forced = r.Events.IndexOf(r.Events.OfType<ForcedMoved>().Single(m => m.Moved == F));
        int pushed = r.Events.IndexOf(r.Events.OfType<VerbFired>().Single(v => v.Verb == VerbIds.Push));
        Assert.True(forced < r.Events.IndexOf(step));
        Assert.True(r.Events.IndexOf(step) < pushed);
    }

    // --- The step ---

    // Driving's step spends no movement and is earned by the push, which comes after the stop: a holder stopped on its own
    // turn still takes it (M1-20c plan call 8). Pin; no M1 play stops a holder before M1-22.
    [Fact]
    public void A_stopped_holder_still_steps()
    {
        GameState Make(ulong seed)
        {
            var s = Scene(seed);
            var u = s.FindUnit(H)!;
            return s with { Units = s.Units.Replace(u, u with { Budget = u.Budget.WithStop() }) };
        }

        var (s, r) = Hitting(Make, x => Strike(x));
        Assert.Equal(0, Turns.MovementLeft(R, s, H));

        AssertStepped(r, Start, FAt);
        var (before, after) = (Budget(s, H), Budget(r.State, H));
        Assert.Equal(
            (true, before.MovementUsed, before.StopGranted, before.StopUsed),
            (after.Stopped, after.MovementUsed, after.StopGranted, after.StopUsed));
        Assert.Equal(0, Turns.MovementLeft(R, r.State, H));
    }

    [Fact]
    public void A_push_steps_into_the_vacated_square()
    {
        var (s, r) = Hitting(x => Scene(x), x => Strike(x));
        AssertUnstrained(s);
        var before = Budget(s, H);

        // Push's UnitMoved(F), its ForcedMoved, the hero's UnitMoved, then Push's VerbFired (Applied), just before
        // AbilityResolved.
        var pushed = new UnitMoved(F, FAt, new GridPos(4, 2));
        var forced = r.Events.OfType<ForcedMoved>().Single();
        var step = new UnitMoved(H, Start, FAt);
        var fired = Assert.Single(r.Events.OfType<VerbFired>());
        Assert.Equal((VerbIds.Push, H, VerbResult.Applied), (fired.Verb, fired.Source, fired.Result));
        Assert.Equal(
            new GameEvent[] { pushed, forced, step, fired },
            r.Events.Where(e => e is UnitMoved or ForcedMoved or VerbFired).ToArray());
        Assert.Equal(r.Events.IndexOf(forced) + 1, r.Events.IndexOf(step));
        Assert.Same(fired, r.Events[^2]);
        Assert.IsType<AbilityResolved>(r.Events[^1]);

        Assert.Equal(FAt, At(r.State, H));
        Assert.Equal(new GridPos(4, 2), At(r.State, F));
        var after = Budget(r.State, H);
        Assert.Equal(before.SquaresMoved + 1, after.SquaresMoved);
        Assert.Equal(before.MovementUsed, after.MovementUsed);
    }

    public static TheoryData<string> NoStepRows => ["plain", "declined", "blocked", "verbMoved", "killed", "untrained"];

    [Theory]
    [MemberData(nameof(NoStepRows))]
    public void Plain_declined_blocked_dropped_killed_or_untrained_does_not_step(string row)
    {
        // Pin: passes at HEAD. A plain warhammer has no Driving; a declined or untrained attack has no verb; a wall right
        // behind F blocks the push at 0 squares; a verb-moved F drops the verb part; F at 1 HP dies at step 8.
        var rules = row == "untrained" ? R.WithUntrainedUnits([H]) : R;
        var map = row == "blocked" ? GridMap.Parse(".......", ".......", "....#..", ".......", ".......") : null;
        var foe = row == "killed" ? ToughFoe(2, FAt.X, FAt.Y) with { Hp = 1 } : null;
        GameState Make(ulong seed)
        {
            var s = Scene(seed, row == "plain" ? Warhammer : Driving, foe, map, rules: rules, others: [ToughFoe(3, 6, 4)]);
            return row == "verbMoved" ? GameState.MarkRound(s, F, RoundKeys.VerbMoved) : s;
        }

        StepResult Act(GameState x) => Engine.Apply(x, Command(H, F) with { DeclineVerb = row == "declined" }, rules);
        var (s, r) = Hitting(Make, Act);
        Assert.False(Weapons.IsStrained(rules, s, H, rules.FindItem(row == "plain" ? Warhammer : Driving)!));
        if (row == "killed")
        {
            Assert.Contains(r.Events, e => e is UnitDied d && d.Unit == F);
        }

        Assert.DoesNotContain(r.Events, e => e is UnitMoved m && m.Unit == H);
        Assert.Equal(Start, At(r.State, H));
    }

    [Fact]
    public void An_OA_push_does_not_step()
    {
        // Pin: passes at HEAD (Review Focus 3). H (reacting, the fixture OA on always) OAs F as F steps E out of its zone,
        // from (3,2) to (4,2); the OA pushes F along (2,2) -> (3,2) to (4,2), and H stays.
        GameState Make(ulong seed)
        {
            var s = GameState.Create(Open, [Reacting(Hero(1, Start.X, Start.Y, str: 2)), ToughFoe(2, FAt.X, FAt.Y)], seed);
            return InFight(Give(Arm(R, s, H, Driving), F, AbilityFixtures.Exposed), F, H);
        }

        StepResult Leave(GameState x) => Engine.Apply(x, new MoveCommand(F, Direction.E), R);
        var (s, r) = Hitting(Make, Leave);
        AssertUnstrained(s);
        Assert.Equal(AttackRole.Opportunity, Opportunity(r, H).Role);
        Assert.Contains(r.Events, e => e is VerbFired { Verb: VerbIds.Push, Result: VerbResult.Applied });
        AssertPushedNoStep(r, Start);
        Assert.Equal(new GridPos(4, 2), At(r.State, F));
    }

    [Fact]
    public void The_opener_steps_counts_0_and_loads()
    {
        // Owner answer 5 (Review Focus 3): the opener steps, but it is no own-turn step, so SquaresMoved stays 0 and the
        // opener charge still loads. An ally (3) far off may take slot 0, so the opener's own budget and mark are seen
        // before any turn start resets them.
        GameState Make(ulong seed) => Scene(seed, calm: true, others: [Hero(3, 6, 0)]);
        StepResult Opener(GameState x) => Strike(x);
        var s = Make(SeedWhere(Make, Opener, r => PlainHit(r) && r.State.Combat is { } c && c.Order[0] != H));
        AssertUnstrained(s);
        var r = Opener(s);

        Assert.True(r.State.Combat!.Round >= 1);
        Assert.False(r.State.Combat.HoldsTurn(H));
        AssertStepped(r, Start, FAt);
        var hero = r.State.FindUnit(H)!;
        Assert.NotNull(hero.Opener);
        Assert.Equal(0, hero.Budget.SquaresMoved);
        Assert.Equal(0, hero.Budget.MovementUsed);

        string json = Snapshot.Save(r.State);
        var back = Snapshot.Load(json);
        Assert.Equal(json, Snapshot.Save(back));
        Assert.Equal(FAt, At(back, H));
    }

    [Fact]
    public void DriveSquare_with_no_fight_is_the_vacated_square()
    {
        // Lead's call 18: out of combat is unreachable through Engine.Apply (a weapon attack there is the opener), but the
        // preview's combat-start view for an opener has no fight, and DriveSquare reads it as the own turn.
        var s = Scene(1, calm: true);
        Assert.Null(s.Combat);
        var plan = WeaponAttack.Plan(R, s, H, R.Ability(Attack), AttackMode.Melee, F);
        Assert.Equal(FAt, WeaponAttack.DriveSquare(R, s, H, F, plan, new GridPos(4, 2)));
        Assert.Null(WeaponAttack.DriveSquare(R, s, H, F, plan, FAt));
    }

    // --- Nothing provoked (lead's call 18; W 18.4 "without provoking") ---

    public static TheoryData<string> ProvokeRows => ["oa", "receive", "shrine"];

    [Theory]
    [MemberData(nameof(ProvokeRows))]
    public void The_step_draws_no_OA_no_Receive_no_shrine(string row)
    {
        // oa: the reacting enemy swordsman T (3) at (1,1); the step leaves its zone. receive: the enemy pikeman T (3,
        // Strength 1: the pike is heavy) at (5,2); the step enters its reach-2 ring (a monster has no Receive, so T is a
        // hero block). shrine: a shrine on F's square. Each control is the same hero walking into (3,2) with a MoveCommand,
        // F standing far off: it draws the OA, the Receive or the shrine decision.
        var map = row == "shrine" ? GridMap.Parse(".......", ".......", "...*...", ".......", ".......") : Open;
        Unit[] others = row switch
        {
            "oa" => [Reacting(Enemy(3, 1, 1))],
            "receive" => [Enemy(3, 5, 2, str: 1)],
            _ => [],
        };

        GameState Make(ulong seed, GridPos foeAt)
        {
            var s = Scene(seed, foe: ToughFoe(2, foeAt.X, foeAt.Y), map: map, others: others);
            return row switch
            {
                "oa" => Arm(R, s, X, Longsword),
                "receive" => Arm(R, s, X, Pike),
                _ => s,
            };
        }

        if (row == "receive")
        {
            Assert.False(Weapons.IsStrained(R, Make(1, FAt), X, R.FindItem(Pike)!));
            Assert.NotNull(WeaponAttack.GuardHand(R, Make(1, FAt), X, VerbIds.Receive));
        }

        var (s, r) = Hitting(x => Make(x, FAt), x => Strike(x));
        AssertUnstrained(s);
        AssertStepped(r, Start, FAt);
        Assert.DoesNotContain(r.Events, e => e is OpportunityAttacked or ReactionTaken or DecisionRequested);
        Assert.Single(r.Events.OfType<AttackDeclared>());
        Assert.Null(r.State.Pending);
        if (row != "shrine")
        {
            Assert.False(Budget(r.State, X).ReactionUsed);
        }

        // The control: the hero's own step into (3,2), F at (6,4).
        var walk = Engine.Apply(Make(1, new GridPos(6, 4)), new MoveCommand(H, Direction.E), R);
        Assert.True(walk.Ok, walk.Error.ToString());
        switch (row)
        {
            case "oa":
                Assert.Equal(AttackRole.Opportunity, Opportunity(walk, X).Role);
                break;
            case "receive":
                Assert.Contains(walk.Events, e => e is AttackDeclared { Role: AttackRole.Receive } d && d.Source == X);
                break;
            default:
                Assert.Contains(walk.Events, e => e is DecisionRequested);
                break;
        }
    }

    [Fact]
    public void Driving_never_triggers_Kiters_Step()
    {
        // M1-16e-4 Task 5 (Critic S2; lead's call 6): Driving's step is not the mover's own MoveCommand step
        // (Resolution.Driven never reaches ApplyMove), so it never triggers Kiter's Step. D (1), an enemy hero block
        // (Strength 2) with the Driving warhammer at (2,2) on its turn, pushes the party target T (2) from (3,2) to
        // (4,2) and drives into (3,2). The party archer K (3, level 1, KitersCrossbow) at (4,3) is next to (3,2) and at
        // distance 2 from (2,2); its Kiter square is (5,4), on the D-K line.
        var d = new UnitId(1);
        var t = new UnitId(2);
        var k = new UnitId(3);

        GameState Make(ulong seed, bool target)
        {
            Unit[] units = target
                ? [Enemy(1, Start.X, Start.Y, str: 2), Hero(2, FAt.X, FAt.Y), Hero(3, 4, 3)]
                : [Enemy(1, Start.X, Start.Y, str: 2), Hero(3, 4, 3)];
            var s = GameState.Create(Open, units, seed);
            s = Arm(KR, Arm(KR, s, d, Driving), k, ChargeFixtures.KitersCrossbow);
            return target ? InFight(Give(s, t, AbilityFixtures.Exposed), d, t, k) : InFight(s, d, k);
        }

        StepResult Drive(GameState s) => Use(KR, s, d, t);

        // A plain hit that pushes T (T survives it).
        var s = Make(SeedWhere(x => Make(x, true), Drive, x => PlainHit(x) && x.Events.Any(e => e is ForcedMoved { Moved: var m } && m == t)), true);
        var r = Drive(s);
        Assert.False(Weapons.IsStrained(KR, s, d, KR.FindItem(Driving)!));
        Assert.False(Weapons.IsStrained(KR, s, k, KR.FindItem(ChargeFixtures.KitersCrossbow)!));
        var bow = Inventory.At(s, new WeaponSetSlot(k, WeaponSetId.A, Hand.Main))!;

        Assert.Contains(new UnitMoved(d, Start, FAt), r.Events);
        Assert.Contains(r.Events, e => e is ForcedMoved { Moved: var m, To: var to } && m == t && to == new GridPos(4, 2));
        Assert.DoesNotContain(new ReactionTaken(k, PropertyRules.KitersStepId), r.Events);
        Assert.Equal(new GridPos(4, 3), At(r.State, k));
        Assert.False(Budget(r.State, k).ReactionUsed);
        Assert.Equal(1, ItemPools.Current(KR, r.State, bow, PropertyRules.KitersStepId));

        // Control: without T, D's own MoveCommand E into (3,2) fires K's three events.
        var walk = Engine.Apply(Make(1, false), new MoveCommand(d, Direction.E), KR);
        Assert.True(walk.Ok, walk.Error.ToString());
        int moved = walk.Events.IndexOf(new UnitMoved(d, Start, FAt));
        Assert.True(moved >= 0);
        Assert.Equal(
            new GameEvent[]
            {
                new ReactionTaken(k, PropertyRules.KitersStepId),
                new ItemChargeSpent(k, bow.Id, PropertyRules.KitersStepId),
                new UnitMoved(k, new GridPos(4, 3), new GridPos(5, 4)),
            },
            walk.Events.Skip(moved + 1).ToArray());
    }

    // --- Guards (lead's call 18) ---

    public static TheoryData<string> GuardRows => ["prone", "grappled", "frightened", "holding"];

    [Theory]
    [MemberData(nameof(GuardRows))]
    public void Prone_grappled_frightened_or_holding_does_not_step(string row)
    {
        // Pin: passes at HEAD. prone: H crawls (an automatic free crawl has no spec text). grappled: the tough foe G (3)
        // at (2,3) holds H, so its speed is 0. frightened: H fears the enemy E (3) at (5,2), beyond the square, so the step
        // goes toward it. holding: H holds the tough foe G (3) at (1,2): an automatic step never breaks a hold. The push
        // still happens.
        Unit[] others = row switch
        {
            "grappled" => [ToughFoe(3, 2, 3)],
            "frightened" => [ToughFoe(3, 5, 2)],
            "holding" => [ToughFoe(3, 1, 2)],
            _ => [],
        };

        GameState Make(ulong seed)
        {
            var s = Scene(seed, others: others);
            return row switch
            {
                "prone" => Conditions.Insert(R, s, Catalogue.Prone, H, new EffectSource(H), ConditionInsert.None).Next,
                "grappled" => Grappled(s, H, X),
                "frightened" => Conditions.Insert(R, s, Catalogue.Frightened, H, new EffectSource(X), ConditionInsert.None).Next,
                "holding" => Grappled(s, X, H),
                _ => throw new ArgumentOutOfRangeException(nameof(row)),
            };
        }

        var (s, r) = Hitting(Make, x => Strike(x));
        AssertUnstrained(s);
        switch (row)
        {
            case "prone":
                Assert.True(Conditions.HasFlag(R, s, H, Conditions.CrawlingFlag));
                break;
            case "grappled":
                Assert.Equal(0, Effects.Effects.Number(R, s, H, "speed"));
                break;
            case "frightened":
                Assert.True(Conditions.StepTowardFear(R, s, s.FindUnit(H)!, FAt));
                break;
            default:
                Assert.Equal(X, ForcedMovement.Dragged(s, H)?.Id);
                break;
        }

        AssertPushedNoStep(r, Start);
        Assert.Equal(new GridPos(4, 2), At(r.State, F));
    }

    // `held` grappled by `holder`.
    private static GameState Grappled(GameState s, UnitId held, UnitId holder)
    {
        var (_, next, outcome, _) = Conditions.Run(
            R, s, new ConditionApplication(Catalogue.Grappled, held, new EffectSource(holder), ConditionEntry.SkillAction));
        Assert.Equal(ConditionOutcomeKind.Applied, outcome.Kind);
        return next;
    }

    [Fact]
    public void A_diagonal_drive_past_a_corner_is_refused()
    {
        // Pin: passes at HEAD. F diagonal at (3,3), a wall at (3,2): the push runs (3,3) -> (4,4), open, but the hero's
        // diagonal step would cut the corner (Engine.CheckStep: CornerCut; one wall is enough). With walls at both (3,2)
        // and (2,3), as the brief has it, the attack itself is refused (NoLineOfSight), so no seed hits.
        var map = GridMap.Parse(".......", ".......", "...#...", ".......", ".......");
        var (s, r) = Hitting(x => Scene(x, foe: ToughFoe(2, 3, 3), map: map), x => Strike(x));
        AssertUnstrained(s);
        Assert.Equal(
            CommandError.CornerCut,
            Engine.CheckStep(s with { Units = [.. s.Units.Where(u => u.Id != F)] }, s.FindUnit(H)!, Direction.SE));
        AssertPushedNoStep(r, Start);
        Assert.Equal(new GridPos(4, 4), At(r.State, F));
    }

    // --- The sling (lead's call 18: the vacated square must be next to the wielder) ---

    [Fact]
    public void A_ranged_sling_push_does_not_step()
    {
        // Pin: passes at HEAD; positive control An_adjacent_sling_push_steps. F at distance 3 is pushed from (5,2) to
        // (6,2); its square is not next to the hero.
        const string sling = SignatureFixtures.DrivingSling;
        var (s, r) = Hitting(x => Scene(x, sling, ToughFoe(2, 5, 2)), x => Strike(x));
        AssertUnstrained(s, sling);
        Assert.Equal(AttackKind.Launcher, Assert.Single(r.Events.OfType<AttackDeclared>()).AttackMode);
        AssertPushedNoStep(r, Start);
        Assert.Equal(new GridPos(6, 2), At(r.State, F));
    }

    [Fact]
    public void An_adjacent_sling_push_steps()
    {
        const string sling = SignatureFixtures.DrivingSling;
        var (s, r) = Hitting(x => Scene(x, sling), x => Strike(x));
        AssertUnstrained(s, sling);
        Assert.Equal(AttackKind.Launcher, Assert.Single(r.Events.OfType<AttackDeclared>()).AttackMode);
        AssertStepped(r, Start, FAt);
        Assert.Equal(new GridPos(4, 2), At(r.State, F));
    }

    [Fact]
    public void Heavy_Push_and_Driving_move_2_and_step_1()
    {
        const string heavy = SignatureFixtures.HeavyDrivingWarhammer;
        var (s, r) = Hitting(x => Scene(x, heavy), x => Strike(x));
        AssertUnstrained(s, heavy);
        var forced = Assert.Single(r.Events.OfType<ForcedMoved>());
        Assert.Equal((FAt, new GridPos(5, 2), 2), (forced.From, forced.To, forced.Squares));
        AssertStepped(r, Start, FAt);
    }

    [Fact]
    public void Driving_draws_nothing()
    {
        // The same seed with the plain warhammer: the same hit, the same push, the same draws. The draw comparison alone
        // passes at HEAD (a pin); the step assert makes the row fail there, so the compared runs differ by the step.
        ulong seed = SeedWhere(x => Scene(x), x => Strike(x), PlainHit);
        var r = Strike(Scene(seed));
        AssertStepped(r, Start, FAt);
        var plain = Strike(Scene(seed, Warhammer));
        Assert.True(PlainHit(plain));
        Assert.DoesNotContain(plain.Events, e => e is UnitMoved m && m.Unit == H);
        Assert.Equal(plain.State.Rng, r.State.Rng);
    }
}
