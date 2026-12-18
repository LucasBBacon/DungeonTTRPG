using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-16e-2 Task 7 (W 18.4 Binding Parry, W 7.5 step 6b; lead's calls 1, 3, 7, 8 and 9; owner answers 10, 11 and 24):
/// when a Parry made with Vowkeeper (<c>parryPush</c> 1) was applied to an attack and the roll missed, the parrier pushes
/// the attacker 1 square, verb-sourced: <see cref="UnitMoved"/>, then <see cref="ForcedMoved"/> with the parrier as
/// causer, the attacker marked <see cref="RoundKeys.VerbMoved"/>, and no <see cref="VerbFired"/> for Parry. The hero H (1)
/// at (0,0) holds Vowkeeper (a longsword: Strength class none, so never Strained), its Parry on the data default unless
/// named; the attacker F (2) at (1,0) is an enemy swordsman (a hero block on the enemy side, 60 HP) with a longsword. In a
/// fight on F's turn. The d20 is drawn before the window, so each row is seeded on its Parry-never run and replayed with
/// the policy it names. Every pin's positive control is <see cref="A_turned_hit_pushes_the_attacker_1"/> unless named.
/// </summary>
public class BindingParryTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);
    private static readonly UnitId A = new(3);
    private static readonly UnitId B = new(4);

    private const string Vowkeeper = "item.weapon.vowkeeper";
    private const string Longsword = "item.weapon.longsword";
    private const string Greataxe = "item.weapon.greataxe";
    private const string Greatsword = "item.weapon.greatsword";
    private const string Rapier = "item.weapon.rapier";
    private const string Pike = "item.weapon.pike";
    private const string Parry = "verb.parry";

    private static readonly RulesContext R = RulesWith([AbilityFixtures.Opportunity()]);

    private static readonly GridMap Open = GridMap.Parse(
        "........",
        "........",
        "........",
        "........");

    private static readonly GridMap Walled = GridMap.Parse(
        "..#.....",
        "........",
        "........",
        "........");

    // --- Units and scenes ---

    // A hero block on the enemy side (so not a monster, and trained), 60 HP.
    private static Unit Enemy(int id, int x, int y, int str = 0, int dex = 0)
    {
        var u = Hero(id, x, y, str: str, dex: dex);
        return u with { Faction = Faction.Enemy, Stats = u.Stats with { HpTier = HpTier.Table, TableHp = 60 }, Hp = 60 };
    }

    // An itemless tough foe holding act.attack (an unarmed strike; ParryTests' attacker).
    private static Unit Brawler(int id, int x, int y) => ToughFoe(id, x, y) with { Abilities = [Attack] };

    private static Unit Policy(Unit u, ReactionMode? parry) =>
        parry is { } mode ? u with { Reactions = [new ReactionSetting(Parry, mode)] } : u;

    // H (at `at`, default (0,0)) with `weapon` and its Parry on `parry`; F (default the swordsman at (1,0)) with `foeWeapon`
    // when given; `others` after them. In a fight on F's turn (then H, then the others) unless `ownTurn` (H first), with
    // `hero` the run's hero.
    private static GameState Scene(
        ulong seed, ReactionMode? parry = null, string weapon = Vowkeeper, Unit? foe = null, string? foeWeapon = Longsword,
        GridMap? map = null, GridPos? at = null, Unit? self = null, UnitId? hero = null, bool ownTurn = false,
        params Unit[] others)
    {
        var pos = at ?? new GridPos(0, 0);
        var h = Policy(self ?? Hero(1, pos.X, pos.Y), parry);
        var s = GameState.Create(map ?? Open, [h, foe ?? Enemy(2, 1, 0), .. others], seed, hero: hero);
        s = Arm(R, s, H, weapon);
        s = foeWeapon is null ? s : Arm(R, s, F, foeWeapon);
        UnitId[] first = ownTurn ? [H, F] : [F, H];
        return InFight(s, [.. first, .. others.Select(o => o.Id)]);
    }

    private static StepResult Strike(GameState s, AttackMode mode = AttackMode.Melee, UnitId? target = null) =>
        Engine.Apply(s, new UseAbilityCommand(F, Attack, new UnitsTarget([target ?? H]), mode), R);

    private static AttackPlan PlanOf(GameState s, AttackMode mode = AttackMode.Melee, AttackRole role = AttackRole.Primary) =>
        WeaponAttack.Plan(R, s, F, R.Ability(Attack), mode, H, role: role);

    private static StepResult Ok(GameState s, Command command)
    {
        var r = Engine.Apply(s, command, R);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    // The attack roll on `target` in `r`, if any.
    private static AttackResult? RollOn(StepResult r, UnitId target) =>
        r.Events.OfType<AttackRolled>().SingleOrDefault(a => a.Target == target)?.Result;

    // The attack roll on H in `r`.
    private static AttackResult OnH(StepResult r) => RollOn(r, H)!.Value;

    // F's roll on H hits the plain target by `from` to `to` (inclusive), on a face that is neither 1 nor 20.
    private static Func<StepResult, bool> HitBy(long plain, long from, long to) =>
        r => r.Ok && RollOn(r, H) is { Roll.Kept: > 1 and < 20 } a && a.Total - plain >= from && a.Total - plain <= to;

    // A roll Parry's +2 turns from a hit into a miss.
    private static Func<StepResult, bool> Changeable(long plain) => HitBy(plain, 0, 1);

    // A roll that misses the plain target, so it misses the warded one too.
    private static Func<StepResult, bool> WouldMiss(long plain) => HitBy(plain, long.MinValue, -1);

    // A roll that hits even the warded target.
    private static Func<StepResult, bool> SureHit(long plain) => HitBy(plain, WeaponAttack.ParryBonus, long.MaxValue);

    // The first seed whose Parry-never run (`make(seed, Never)`) is `wanted`; the step under `mode`, and its state.
    private static (GameState State, StepResult Step) Seeded(
        Func<ulong, ReactionMode, GameState> make, Func<GameState, StepResult> act, Func<StepResult, bool> wanted,
        ReactionMode mode = ReactionMode.IfItChangesOutcome)
    {
        ulong seed = SeedWhere(x => make(x, ReactionMode.Never), act, wanted);
        var s = make(seed, mode);
        return (s, act(s));
    }

    private static void AssertUnstrained(GameState s, UnitId unit, string weapon) =>
        Assert.False(Weapons.IsStrained(R, s, unit, R.FindItem(weapon)!));

    // H parried: its ReactionTaken, and the roll on H against the warded target.
    private static void AssertParried(StepResult r, long plain)
    {
        Assert.Contains(new ReactionTaken(H, Parry), r.Events);
        Assert.Equal(plain + WeaponAttack.ParryBonus, OnH(r).Target);
    }

    // The Binding Parry push: one ForcedMoved (causer H, moved `attacker`, a Push of `squares` from `from` to `to`, stop
    // `stop`), after the roll on H; a UnitMoved per square just before it; `attacker` on `to` and verb-moved; no collision
    // and no VerbFired for Parry. Returns the ForcedMoved's index.
    private static int AssertPushed(
        StepResult r, UnitId attacker, GridPos from, GridPos to, int squares = 1, ForcedStop stop = ForcedStop.Full)
    {
        var moved = Assert.Single(r.Events.OfType<ForcedMoved>());
        Assert.Equal(
            (H, attacker, ForcedKind.Push, from, to, squares, stop),
            (moved.Causer, moved.Moved, moved.Kind, moved.From, moved.To, moved.Squares, moved.Stop));
        int at = r.Events.IndexOf(moved);
        Assert.True(at > r.Events.IndexOf(r.Events.OfType<AttackRolled>().Single(a => a.Target == H)));
        var steps = r.Events.OfType<UnitMoved>().Where(m => m.Unit == attacker).ToArray();
        Assert.Equal(squares, steps.Length);
        if (squares > 0)
        {
            Assert.Equal(new UnitMoved(attacker, from, to), r.Events[at - 1]);
        }

        Assert.Equal(to, r.State.FindUnit(attacker)!.Pos);
        Assert.True(GameState.RoundMarked(r.State, attacker, RoundKeys.VerbMoved));
        Assert.DoesNotContain(r.Events, e => e is Collided);
        Assert.DoesNotContain(r.Events, e => e is VerbFired v && v.Verb == Parry);
        return at;
    }

    // No Binding Parry push: no ForcedMoved, `attacker` where it was and not verb-moved.
    private static void AssertNotPushed(GameState before, StepResult r, UnitId attacker)
    {
        Assert.DoesNotContain(r.Events, e => e is ForcedMoved);
        Assert.Equal(before.FindUnit(attacker)!.Pos, r.State.FindUnit(attacker)!.Pos);
        Assert.False(GameState.RoundMarked(r.State, attacker, RoundKeys.VerbMoved));
    }

    // --- The reader ---

    [Fact]
    public void Parry_push_is_Vowkeepers_1_only_while_Parry_is_on()
    {
        var parry = R.FindVerb(VerbIds.Parry);
        Assert.Equal(1, WeaponAttack.ParryPushFor(R, R.FindItem(Vowkeeper), parry));
        Assert.Equal(0, WeaponAttack.ParryPushFor(R, R.FindItem(Vowkeeper), null));
        Assert.Equal(0, WeaponAttack.ParryPushFor(R, R.FindItem(Vowkeeper), R.FindVerb(VerbIds.Push)));
        Assert.Equal(0, WeaponAttack.ParryPushFor(R, R.FindItem(Longsword), parry));
        Assert.Equal(0, WeaponAttack.ParryPushFor(R, null, parry));
    }

    // --- When it pushes ---

    [Fact]
    public void A_turned_hit_pushes_the_attacker_1()
    {
        var (s, r) = Seeded((x, m) => Scene(x, m), x => Strike(x), Changeable(PlanOf(Scene(1)).Setup.Target));
        AssertUnstrained(s, H, Vowkeeper);
        long plain = PlanOf(s).Setup.Target;

        AssertParried(r, plain);
        Assert.False(OnH(r).Hit);
        AssertPushed(r, F, new GridPos(1, 0), new GridPos(2, 0));
        Assert.DoesNotContain(r.Events, e => e is VerbFired);
        Assert.IsType<AbilityResolved>(r.Events[^1]);
    }

    [Fact]
    public void Always_on_a_would_miss_pushes()
    {
        long plain = PlanOf(Scene(1)).Setup.Target;
        var (_, r) = Seeded((x, m) => Scene(x, m), x => Strike(x), WouldMiss(plain), ReactionMode.Always);

        AssertParried(r, plain);
        Assert.False(OnH(r).Hit);
        AssertPushed(r, F, new GridPos(1, 0), new GridPos(2, 0));
    }

    [Fact]
    public void Always_on_a_sure_hit_does_not()
    {
        // Pin: passes at HEAD; positive control Always_on_a_would_miss_pushes (the same policy on a roll that misses).
        long plain = PlanOf(Scene(1)).Setup.Target;
        var (s, r) = Seeded((x, m) => Scene(x, m), x => Strike(x), SureHit(plain), ReactionMode.Always);

        AssertParried(r, plain);
        Assert.True(OnH(r).Hit);
        AssertNotPushed(s, r, F);
    }

    [Fact]
    public void A_plain_longsword_parry_does_not_push()
    {
        // Pin: passes at HEAD.
        long plain = PlanOf(Scene(1, weapon: Longsword)).Setup.Target;
        var (s, r) = Seeded((x, m) => Scene(x, m, weapon: Longsword), x => Strike(x), Changeable(plain));

        AssertParried(r, plain);
        Assert.False(OnH(r).Hit);
        AssertNotPushed(s, r, F);
    }

    [Fact]
    public void A_wall_blocks_at_0_and_still_marks()
    {
        long plain = PlanOf(Scene(1, map: Walled)).Setup.Target;
        var (_, r) = Seeded((x, m) => Scene(x, m, map: Walled), x => Strike(x), Changeable(plain));

        AssertParried(r, plain);
        AssertPushed(r, F, new GridPos(1, 0), new GridPos(1, 0), squares: 0, stop: ForcedStop.Wall);
    }

    [Fact]
    public void A_verb_moved_attacker_is_not_pushed()
    {
        // Pin: passes at HEAD (the explicit Contributing.IsEmpty && VerbDropped skip: no 0-square ForcedMoved).
        GameState Make(ulong seed, ReactionMode mode) => GameState.MarkRound(Scene(seed, mode), F, RoundKeys.VerbMoved);
        long plain = PlanOf(Make(1, ReactionMode.Never)).Setup.Target;
        var (s, r) = Seeded(Make, x => Strike(x), Changeable(plain));

        AssertParried(r, plain);
        Assert.False(OnH(r).Hit);
        Assert.DoesNotContain(r.Events, e => e is ForcedMoved or UnitMoved);
        Assert.Equal(s.FindUnit(F)!.Pos, r.State.FindUnit(F)!.Pos);
    }

    [Fact]
    public void A_Huge_attacker_is_pushed()
    {
        // Lead's call 9: Binding Parry has no size limit (Push's own limit is Push's sentence).
        GameState Make(ulong seed, ReactionMode mode) =>
            Scene(seed, mode, foe: Brawler(2, 1, 0) with { Size = UnitSize.Huge }, foeWeapon: null);
        long plain = PlanOf(Make(1, ReactionMode.Never), AttackMode.Unarmed).Setup.Target;
        var (_, r) = Seeded(Make, x => Strike(x, AttackMode.Unarmed), Changeable(plain));

        AssertParried(r, plain);
        AssertPushed(r, F, new GridPos(1, 0), new GridPos(2, 0));
    }

    [Fact]
    public void A_minion_attack_is_not_parried_so_not_pushed()
    {
        // Owner answer 10. Pin: passes at HEAD.
        GameState Make(ulong seed, ReactionMode mode) =>
            Scene(seed, mode, foe: Brawler(2, 1, 0) with { Rank = UnitRank.Minion }, foeWeapon: null);
        long plain = PlanOf(Make(1, ReactionMode.Never), AttackMode.Unarmed).Setup.Target;
        var (s, r) = Seeded(Make, x => Strike(x, AttackMode.Unarmed), Changeable(plain));

        Assert.DoesNotContain(r.Events, e => e is ReactionTaken);
        Assert.True(OnH(r).Hit);
        AssertNotPushed(s, r, F);
    }

    // --- "Ask me" (Review Focus 1: the Continue paths) ---

    // ParryTests' ask-me scene: the party hero H with Vowkeeper, its Parry on `mode`; the brawler F.
    private static GameState AskScene(ulong seed, ReactionMode mode) => Scene(seed, mode, foe: Brawler(2, 1, 0), foeWeapon: null);

    private static (GameState Start, StepResult Asked) Asked()
    {
        long plain = PlanOf(AskScene(1, ReactionMode.Never), AttackMode.Unarmed).Setup.Target;
        ulong seed = SeedWhere(x => AskScene(x, ReactionMode.Never), x => Strike(x, AttackMode.Unarmed), Changeable(plain));
        var s = AskScene(seed, ReactionMode.AskMe);
        var asked = Ok(s, new UseAbilityCommand(F, Attack, new UnitsTarget([H]), AttackMode.Unarmed));
        Assert.Equal(Parry, asked.State.Resolution!.Candidate);
        Assert.Equal((DecisionKind.Reaction, H), (asked.State.Pending!.Kind, asked.State.Pending.Unit));
        Assert.DoesNotContain(asked.Events, e => e is AttackRolled or ForcedMoved);
        return (s, asked);
    }

    private static StepResult Answer(GameState s, bool take) =>
        Ok(s, new AnswerDecisionCommand(s.Pending!.Id, take ? Resolution.Take : Resolution.Decline));

    [Fact]
    public void An_ask_me_parry_taken_pushes()
    {
        var (_, asked) = Asked();
        var r = Answer(asked.State, take: true);

        Assert.Contains(new ReactionTaken(H, Parry), r.Events);
        Assert.False(OnH(r).Hit);
        AssertPushed(r, F, new GridPos(1, 0), new GridPos(2, 0));
        Assert.Null(r.State.Resolution);
    }

    [Fact]
    public void An_ask_me_parry_declined_does_not()
    {
        // Pin: passes at HEAD; positive control An_ask_me_parry_taken_pushes.
        var (s, asked) = Asked();
        var r = Answer(asked.State, take: false);

        Assert.DoesNotContain(r.Events, e => e is ReactionTaken);
        Assert.True(OnH(r).Hit);
        AssertNotPushed(s, r, F);
    }

    [Fact]
    public void An_Interpose_turned_miss_does_not_push()
    {
        // M1-17e Task 4 (lead's call 5): Binding Parry reads fired.Parried, so a miss an ally's Interpose caused pushes
        // nothing. H's Parry is never; the ally A (3) at (0,1), beside H, Interposes on ifItChangesOutcome. Red until
        // tier 2 (its ReactionTaken assert needs the Interpose take); the no-push half rests on fired.Parried. Control:
        // An_ask_me_parry_taken_pushes.
        var ally = Hero(3, 0, 1);
        ally = ally with
        {
            Abilities = [.. ally.Abilities.Append(InterposeTests.Interpose).Order(StringComparer.Ordinal)],
            Reactions = [new ReactionSetting(InterposeTests.Interpose, ReactionMode.IfItChangesOutcome)],
        };
        ulong seed = SeedWhere(
            x => Scene(x, ReactionMode.Never, others: [ally]), x => Strike(x), Changeable(PlanOf(Scene(1)).Setup.Target));
        var s = Scene(seed, ReactionMode.Never, others: [ally]);
        var r = Strike(s);

        Assert.Equal(new ReactionTaken(A, InterposeTests.Interpose), Assert.Single(r.Events.OfType<ReactionTaken>()));
        Assert.False(OnH(r).Hit);
        AssertNotPushed(s, r, F);
    }

    // --- Reaction attacks (owner answer 11) ---

    [Fact]
    public void A_parry_on_an_OA_pushes_and_the_walk_goes_on()
    {
        // H (on its turn) at (2,1) steps W, leaving the zone of the reacting brawler F at (3,1); F's OA is parried
        // automatically and F is pushed to (4,1); H's step resolves, and its next step too.
        GameState Make(ulong seed, ReactionMode mode)
        {
            var s = GameState.Create(Open, [Policy(Hero(1, 2, 1), mode), Reacting(Brawler(2, 3, 1))], seed);
            return InFight(Arm(R, s, H, Vowkeeper), H, F);
        }

        StepResult Away(GameState s) => Engine.Apply(s, new MoveCommand(H, Direction.W), R);
        long plain = WeaponAttack.Plan(R, Make(1, ReactionMode.Never), F, R.Ability(Attack), AttackMode.Unarmed, H, role: AttackRole.Opportunity)
            .Setup.Target;
        var (s, r) = Seeded(Make, Away, Changeable(plain));

        Assert.True(r.Ok);
        Assert.Equal(AttackRole.Opportunity, Opportunity(r, F).Role);
        AssertParried(r, plain);
        int pushed = AssertPushed(r, F, new GridPos(3, 1), new GridPos(4, 1));
        var step = new UnitMoved(H, new GridPos(2, 1), new GridPos(1, 1));
        Assert.True(r.Events.IndexOf(step) > pushed);
        Assert.Null(r.State.Moving);

        var next = Ok(r.State, new MoveCommand(H, Direction.W));
        Assert.Equal([new UnitMoved(H, new GridPos(1, 1), new GridPos(0, 1))], next.Events.OfType<UnitMoved>().ToArray());
        Assert.Equal(new GridPos(0, 1), next.State.FindUnit(H)!.Pos);
    }

    [Fact]
    public void A_parry_on_a_Receive_pushes()
    {
        // H at (0,1) steps E to (1,1), into the reach-2 ring of the enemy pikeman F (Strength 1: the pike is heavy) at
        // (3,1); F's Receive is parried and F is pushed to (4,1).
        GameState Make(ulong seed, ReactionMode mode) =>
            Scene(seed, mode, foe: Enemy(2, 3, 1, str: 1), foeWeapon: Pike, at: new GridPos(0, 1), ownTurn: true);
        StepResult Enter(GameState s) => Engine.Apply(s, new MoveCommand(H, Direction.E), R);
        bool Wanted(StepResult r) =>
            r.Ok && r.Events.Contains(new ReactionTaken(F, "verb.receive"))
            && RollOn(r, H) is { Hit: true, Roll.Kept: > 1 and < 20 } a && a.Total - a.Target is 0 or 1;
        var (s, r) = Seeded(Make, Enter, Wanted);
        AssertUnstrained(s, F, Pike);

        Assert.Equal(AttackRole.Receive, Assert.Single(r.Events.OfType<AttackDeclared>()).Role);
        Assert.Contains(new ReactionTaken(H, Parry), r.Events);
        Assert.False(OnH(r).Hit);
        AssertPushed(r, F, new GridPos(3, 1), new GridPos(4, 1));
        Assert.Equal(new GridPos(1, 1), r.State.FindUnit(H)!.Pos);
    }

    [Fact]
    public void The_pushed_attacker_provokes_nothing()
    {
        // The push takes F from (1,0) to (2,0): out of the zone of the reacting party unit A at (0,1), and into the pike
        // ring of the party pikeman B (Strength 1) at (4,0). Neither reacts: a forced move provokes nothing.
        var a = Reacting(Hero(3, 0, 1));
        var b = Hero(4, 4, 0, str: 1);
        GameState Make(ulong seed, ReactionMode mode) => Arm(R, Scene(seed, mode, others: [a, b]), B, Pike);
        long plain = PlanOf(Make(1, ReactionMode.Never)).Setup.Target;
        var (s, r) = Seeded(Make, x => Strike(x), Changeable(plain));
        AssertUnstrained(s, B, Pike);
        Assert.NotNull(WeaponAttack.GuardHand(R, s, B, VerbIds.Receive));

        AssertPushed(r, F, new GridPos(1, 0), new GridPos(2, 0));
        Assert.DoesNotContain(r.Events, e => e is OpportunityAttacked);
        Assert.Equal([new ReactionTaken(H, Parry)], r.Events.OfType<ReactionTaken>().ToArray());
        Assert.Single(r.Events.OfType<AttackDeclared>());
        Assert.False(r.State.FindUnit(A)!.Budget.ReactionUsed);
        Assert.False(r.State.FindUnit(B)!.Budget.ReactionUsed);
    }

    // --- Cleave (lead's call 3: CleaveStruck pushes only on a miss) ---

    // The axeman F (Strength 2, a greataxe) at (1,1) strikes the party unit A at (2,1), exposed; H at (2,0), Parry on
    // `mode`, is the first candidate around A, so F cleaves H. In a fight on F's turn.
    private static GameState CleaveScene(ulong seed, ReactionMode mode)
    {
        var s = GameState.Create(Open, [Policy(Hero(1, 2, 0), mode), Enemy(2, 1, 1, str: 2), Hero(3, 2, 1)], seed);
        s = Give(Arm(R, Arm(R, s, H, Vowkeeper), F, Greataxe), A, AbilityFixtures.Exposed);
        return InFight(s, F, H, A);
    }

    private static StepResult Cleave(GameState s) => Engine.Apply(s, new UseAbilityCommand(F, Attack, new UnitsTarget([A]), AttackMode.Melee), R);

    private static long CleaveTarget(GameState s) => PlanOf(s, role: AttackRole.Cleave).Setup.Target;

    private static Func<StepResult, bool> CleaveOnH(Func<StepResult, bool> roll) =>
        r => r.Ok && RollOn(r, A) is { Hit: true, Crit: false } && roll(r);

    private static VerbFired CleaveFired(StepResult r) => Assert.Single(r.Events.OfType<VerbFired>(), v => v.Verb == TurnKeys.Cleave);

    [Fact]
    public void A_parry_on_a_Cleave_second_pushes_before_step_15()
    {
        long plain = CleaveTarget(CleaveScene(1, ReactionMode.Never));
        var (s, r) = Seeded(CleaveScene, Cleave, CleaveOnH(Changeable(plain)));
        AssertUnstrained(s, F, Greataxe);

        Assert.Equal(H, Assert.Single(r.Events.OfType<AttackDeclared>(), d => d.Role == AttackRole.Cleave).Target);
        AssertParried(r, plain);
        Assert.False(OnH(r).Hit);
        int pushed = AssertPushed(r, F, new GridPos(1, 1), new GridPos(0, 2));
        var fired = CleaveFired(r);
        Assert.Equal(VerbResult.Missed, fired.Result);
        Assert.True(pushed < r.Events.IndexOf(fired));
    }

    [Fact]
    public void Always_on_a_sure_Cleave_hit_does_not_push()
    {
        // Pin: passes at HEAD; positive control A_parry_on_a_Cleave_second_pushes_before_step_15 (the !result.Hit guard).
        long plain = CleaveTarget(CleaveScene(1, ReactionMode.Never));
        var (s, r) = Seeded(CleaveScene, Cleave, CleaveOnH(SureHit(plain)), ReactionMode.Always);

        AssertParried(r, plain);
        Assert.True(OnH(r).Hit);
        Assert.Equal(VerbResult.Applied, CleaveFired(r).Result);
        AssertNotPushed(s, r, F);
    }

    [Fact]
    public void An_ask_me_parry_on_a_suspended_Cleave_pushes()
    {
        // Review Focus 1: the Cleave suspends on H's "ask me" Parry and DecideCleave resumes it.
        long plain = CleaveTarget(CleaveScene(1, ReactionMode.Never));
        ulong seed = SeedWhere(x => CleaveScene(x, ReactionMode.Never), Cleave, CleaveOnH(Changeable(plain)));
        var asked = Ok(CleaveScene(seed, ReactionMode.AskMe), new UseAbilityCommand(F, Attack, new UnitsTarget([A]), AttackMode.Melee));
        Assert.Equal((Parry, (UnitId?)H), (asked.State.Resolution!.Candidate, asked.State.Resolution.Secondary));
        Assert.DoesNotContain(asked.Events, e => e is ForcedMoved);

        var r = Answer(asked.State, take: true);

        Assert.Equal(new ReactionTaken(H, Parry), Assert.Single(r.Events.OfType<ReactionTaken>()));
        Assert.False(OnH(r).Hit);
        int pushed = AssertPushed(r, F, new GridPos(1, 1), new GridPos(0, 2));
        Assert.True(pushed < r.Events.IndexOf(CleaveFired(r)));
    }

    // --- Event order (lead's call 3) ---

    [Fact]
    public void The_push_comes_before_the_attackers_closing_VerbFired()
    {
        // The enemy duellist F (Dexterity 3, a rapier) at (0,1) moves 2 squares E to H at (3,1) and lunges; the push
        // comes before Lunge's VerbFired, the miss branch's closing event.
        GameState Make(ulong seed, ReactionMode mode)
        {
            var s = Scene(seed, mode, foe: Enemy(2, 0, 1, dex: 3), foeWeapon: Rapier, at: new GridPos(3, 1));
            s = Ok(s, new MoveCommand(F, Direction.E)).State;
            return Ok(s, new MoveCommand(F, Direction.E)).State;
        }

        long plain = PlanOf(Make(1, ReactionMode.Never)).Setup.Target;
        Assert.True(PlanOf(Make(1, ReactionMode.Never)).Lunge);
        var (_, r) = Seeded(Make, x => Strike(x), Changeable(plain));

        AssertParried(r, plain);
        int pushed = AssertPushed(r, F, new GridPos(2, 1), new GridPos(1, 1));
        var lunge = Assert.Single(r.Events.OfType<VerbFired>());
        Assert.Equal((VerbIds.Lunge, F), (lunge.Verb, lunge.Source));
        Assert.True(pushed < r.Events.IndexOf(lunge));
        Assert.Same(lunge, r.Events[^2]);
    }

    [Fact]
    public void Graze_comes_before_the_push()
    {
        // The enemy F (Strength 1, a greatsword) misses H under an always Parry on a roll that misses anyway: Graze
        // fires (the Parry did not cause the miss, W 7.6), then the push.
        GameState Make(ulong seed, ReactionMode mode) => Scene(seed, mode, foe: Enemy(2, 1, 0, str: 1), foeWeapon: Greatsword);
        long plain = PlanOf(Make(1, ReactionMode.Never)).Setup.Target;
        var (s, r) = Seeded(Make, x => Strike(x), WouldMiss(plain), ReactionMode.Always);
        AssertUnstrained(s, F, Greatsword);

        AssertParried(r, plain);
        var rolled = r.Events.OfType<DamageRolled>().Single(d => d.Target == H);
        var graze = Assert.Single(r.Events.OfType<VerbFired>());
        Assert.Equal(MonsterWeapons.GrazeVerb, graze.Verb);
        int pushed = AssertPushed(r, F, new GridPos(1, 0), new GridPos(2, 0));
        Assert.True(r.Events.IndexOf(rolled) < r.Events.IndexOf(graze));
        Assert.True(r.Events.IndexOf(graze) < pushed);
    }

    [Fact]
    public void A_parrier_killed_by_Graze_does_not_push()
    {
        // H at 1 HP; the party unit A (the run's hero) at (5,3) keeps the run going. Graze kills H; nothing pushes and
        // nothing throws (the presence check runs before GuardHand).
        GameState Make(ulong seed, ReactionMode mode) =>
            Scene(
                seed, mode, foe: Enemy(2, 1, 0, str: 1), foeWeapon: Greatsword, self: Hero(1, 0, 0) with { Hp = 1 }, hero: A,
                others: [Hero(3, 5, 3)]);
        long plain = PlanOf(Make(1, ReactionMode.Never)).Setup.Target;
        var (s, r) = Seeded(Make, x => Strike(x), WouldMiss(plain), ReactionMode.Always);

        Assert.True(r.Ok);
        AssertParried(r, plain);
        Assert.Contains(r.Events, e => e is UnitDied d && d.Unit == H);
        Assert.Null(r.State.FindUnit(H));
        Assert.Null(r.State.Ended);
        AssertNotPushed(s, r, F);
    }
}
