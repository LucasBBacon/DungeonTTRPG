using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-16e-3 Task 8 (lead's calls 9-12 and 19; Q7; Review Focus 2 and 4): Keep Back, a <c>reactionOnly</c> grant of the
/// <c>verb.receive</c> property <c>prop.keep_back</c> (a <c>rest</c> pool of 2) whose ability pushes 1, verb-sourced, with
/// no size limit. Keep Back needs no code past Tasks 6b and 7, so every Keep Back row is a pin that passes after Task 7;
/// the positive control of the negative rows is <see cref="A_Receive_hit_under_always_pushes_1_and_spends"/>, whose own
/// control is the same seed under <see cref="OnHitPolicy.Never"/>. The task's code is <see cref="Engine.StillOn"/>, the one
/// predicate the three walk guards read. Unless a row says otherwise the party pike hero H (1, Strength 1, off-turn
/// <c>onHit</c> policy always, holding the fixture OA) holds <see cref="ChargeFixtures.KeepBackPike"/> at (2,2), and the
/// exposed tough foe F (2) steps W from (5,2) to (4,2) on its turn, entering the pike's reach from distance 3. The
/// <c>ReceiveTests</c> and <c>OpportunityAttackTests</c> scenes are copied, not their rules.
/// </summary>
public class KeepBackTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);
    private static readonly UnitId P3 = new(3);
    private static readonly UnitId P4 = new(4);

    private const string KeepBack = "ability.item.keep_back";
    private const string KeepBackProperty = "prop.keep_back";
    private const string Pike = "item.weapon.pike";
    private const string Longsword = "item.weapon.longsword";
    private const string Oa = AbilityFixtures.OpportunityAttack;

    private static readonly RulesContext R = ChargeFixtures.RulesWith([AbilityFixtures.Opportunity()]);

    private static readonly GridMap Field = GridMap.Parse(
        ".........",
        ".........",
        ".........",
        ".........",
        ".........",
        ".........",
        ".........");

    private static GridPos P(int x, int y) => new(x, y);

    // H on `policy`, holding `extra`, Strength `str`, at `at`.
    private static Unit Holder(GridPos at, OnHitPolicy policy = OnHitPolicy.Always, int str = 1, params string[] extra)
    {
        var u = Reacting(Hero(1, at.X, at.Y, str: str));
        return u with { Abilities = [.. u.Abilities.Concat(extra).Order(StringComparer.Ordinal)], OffTurnOnHit = policy };
    }

    // H (KeepBackPike at (2,2)), F (exposed, at `from`), then `extra`, on `map`; a fight on F's turn, H next, then the
    // extras.
    private static GameState Scene(
        ulong seed, OnHitPolicy policy = OnHitPolicy.Always, GridMap? map = null, GridPos? from = null, Unit? foe = null,
        string weapon = ChargeFixtures.KeepBackPike, int str = 1, string[]? held = null, params Unit[] extra)
    {
        var at = from ?? P(5, 2);
        var mover = foe ?? ToughFoe(2, at.X, at.Y);
        var s = GameState.Create(map ?? Field, [Holder(P(2, 2), policy, str, held ?? []), mover, .. extra], seed);
        s = Give(Arm(R, s, H, weapon), F, AbilityFixtures.Exposed);
        return InFight(s, [F, H, .. extra.Select(u => u.Id)]);
    }

    private static StepResult West(GameState s) => Step(R, s, F, Direction.W);

    private static ItemInstance MainHand(GameState s, UnitId unit) => Inventory.At(s, new WeaponSetSlot(unit, WeaponSetId.A, Hand.Main))!;

    private static void AssertNotStrained(GameState s, UnitId unit) =>
        Assert.False(Weapons.IsStrained(R, s, unit, R.FindItem(MainHand(s, unit).Record)!));

    // The attack roll `attacker` made in `events`, a plain hit (no crit).
    private static bool HitBy(ImmutableArray<GameEvent> events, UnitId attacker) =>
        events.OfType<AttackRolled>().FirstOrDefault(a => a.Attacker == attacker)?.Result is { Hit: true, Crit: false };

    private static bool Received(StepResult r, UnitId holder) => r.Events.Contains(new ReactionTaken(holder, VerbIds.Receive));

    private static bool Used(GameState s, UnitId unit) => s.FindUnit(unit)!.Budget.ReactionUsed;

    private static int IndexOf(ImmutableArray<GameEvent> events, Func<GameEvent, bool> match)
    {
        for (int i = 0; i < events.Length; i++)
        {
            if (match(events[i]))
            {
                return i;
            }
        }

        return -1;
    }

    private static bool Spent(ImmutableArray<GameEvent> events) => events.Any(e => e is AbilityCostPaid { AbilityId: KeepBack } or ItemChargeSpent);

    private static ForcedMoved Pushed(ImmutableArray<GameEvent> events) => Assert.Single(events.OfType<ForcedMoved>());

    // The first Scene (through `make`) on which H's Receive of F's step W is a plain hit.
    private static GameState Receiving(Func<ulong, GameState> make) => make(SeedWhere(make, West, r => HitBy(r.Events, H)));

    // --- The Receive ---

    [Fact]
    public void A_Receive_hit_under_always_pushes_1_and_spends()
    {
        ulong seed = SeedWhere(x => Scene(x), West, r => HitBy(r.Events, H));
        var s = Scene(seed);
        AssertNotStrained(s, H);
        int pike = MainHand(s, H).Id;

        var r = West(s);
        var events = r.Events;

        Assert.True(Received(r, H));
        int rolled = IndexOf(events, e => e is AttackRolled { Attacker: var a } && a == H);
        var paid = Assert.IsType<AbilityCostPaid>(events[rolled + 1]);
        Assert.Equal((H, KeepBack, default(TurnBudget)), (paid.User, paid.AbilityId, paid.Charged));
        Assert.Empty(paid.Pools);
        Assert.Equal(new ItemChargeSpent(H, pike, KeepBackProperty), events[rolled + 2]);
        int damage = IndexOf(events, e => e is DamageRolled);
        int moved = IndexOf(events, e => e == new UnitMoved(F, P(4, 2), P(5, 2)));
        int forced = IndexOf(events, e => e is ForcedMoved);
        Assert.True(rolled + 2 < damage && damage < moved && moved < forced, $"{rolled} {damage} {moved} {forced}");
        var push = Pushed(events);
        Assert.Equal((H, F, ForcedKind.Push, P(4, 2), P(5, 2), 1), (push.Causer, push.Moved, push.Kind, push.From, push.To, push.Squares));
        Assert.Equal(P(5, 2), r.State.FindUnit(F)!.Pos);
        Assert.True(GameState.RoundMarked(r.State, F, RoundKeys.VerbMoved));
        Assert.Equal(new[] { new PoolSpend(KeepBackProperty, 1) }, MainHand(r.State, H).Pools.ToArray());
        Assert.Null(r.State.Pending);
        Assert.Null(r.State.Resolution);

        // Control: the same seed under never hits, and pushes and spends nothing.
        var never = West(Scene(seed, OnHitPolicy.Never));
        Assert.True(HitBy(never.Events, H));
        Assert.DoesNotContain(never.Events, e => e is ForcedMoved);
        Assert.False(Spent(never.Events));
        Assert.Empty(MainHand(never.State, H).Pools);
    }

    [Fact]
    public void Keep_Back_raises_no_VerbFired_and_does_not_drive()
    {
        // Review Focus 2: a Receive raises no VerbFired (ReceiveTests.A_Receive_raises_no_VerbFired_and_no_marker), and the
        // charge part is not taken for Push's.
        var s = Receiving(x => Scene(x));
        var r = West(s);

        Assert.Equal(1, Pushed(r.Events).Squares);
        Assert.DoesNotContain(r.Events, e => e is VerbFired);
        Assert.DoesNotContain(r.Events, e => e is UnitMoved { Unit: var u } && u == H);
        Assert.Equal(P(2, 2), r.State.FindUnit(H)!.Pos);
    }

    [Fact]
    public void A_Keep_Back_Receive_ends_the_enter_walk_and_skips_the_shrine()
    {
        // Lead's call 19: H (1) at (2,3) and the plain pike P3 (3) at (6,3); F steps S from (4,0) onto the shrine at (4,1),
        // entering both reach-2 zones from distance 3. H's push displaces F, so P3 never strikes and no shrine asks.
        var map = GridMap.Parse(".........", "....*....", ".........", ".........", ".........", ".........", ".........");
        GameState Make(ulong seed, OnHitPolicy policy)
        {
            var s = GameState.Create(map, [Holder(P(2, 3), policy), ToughFoe(2, 4, 0), Hero(3, 6, 3, str: 1)], seed);
            s = Give(Arm(R, Arm(R, s, H, ChargeFixtures.KeepBackPike), P3, Pike), F, AbilityFixtures.Exposed);
            return InFight(s, F, H, P3);
        }

        StepResult South(GameState s) => Step(R, s, F, Direction.S);
        ulong seed = SeedWhere(x => Make(x, OnHitPolicy.Always), South, r => HitBy(r.Events, H));
        AssertNotStrained(Make(seed, OnHitPolicy.Always), H);

        var r = South(Make(seed, OnHitPolicy.Always));

        Assert.True(Received(r, H));
        Assert.Equal(1, Pushed(r.Events).Squares);
        Assert.NotEqual(P(4, 1), r.State.FindUnit(F)!.Pos);
        Assert.False(Received(r, P3));
        Assert.DoesNotContain(r.Events, e => e is AttackDeclared { Source: var a } && a == P3);
        Assert.False(Used(r.State, P3));
        Assert.DoesNotContain(r.Events, e => e is DecisionRequested);
        Assert.Null(r.State.Pending);

        // Control: the same seed under never: no push, P3 strikes, and the shrine asks F (ShrineAfter has no faction test).
        var never = South(Make(seed, OnHitPolicy.Never));
        Assert.DoesNotContain(never.Events, e => e is ForcedMoved);
        Assert.True(Received(never, P3));
        Assert.Contains(never.Events, e => e is DecisionRequested { Decision.Kind: DecisionKind.ShrineBoon });
        Assert.Equal((DecisionKind.ShrineBoon, F), (never.State.Pending!.Kind, never.State.Pending.Unit));
    }

    [Fact]
    public void A_blocked_Keep_Back_spends_and_the_walk_goes_on()
    {
        // As the shrine row with a wall at (5,0), where H's push from (2,3) would carry F from (4,1).
        var map = GridMap.Parse(".....#...", ".........", ".........", ".........", ".........", ".........", ".........");
        GameState Make(ulong seed)
        {
            var s = GameState.Create(map, [Holder(P(2, 3)), ToughFoe(2, 4, 0), Hero(3, 6, 3, str: 1)], seed);
            s = Give(Arm(R, Arm(R, s, H, ChargeFixtures.KeepBackPike), P3, Pike), F, AbilityFixtures.Exposed);
            return InFight(s, F, H, P3);
        }

        StepResult South(GameState s) => Step(R, s, F, Direction.S);
        var s = Make(SeedWhere(Make, South, r => HitBy(r.Events, H)));

        var r = South(s);

        var push = Pushed(r.Events);
        Assert.Equal((H, F, 0), (push.Causer, push.Moved, push.Squares));
        Assert.Equal(P(4, 1), r.State.FindUnit(F)!.Pos);
        Assert.Contains(r.Events, e => e is ItemChargeSpent);
        Assert.Equal(new[] { new PoolSpend(KeepBackProperty, 1) }, MainHand(r.State, H).Pools.ToArray());
        Assert.True(GameState.RoundMarked(r.State, F, RoundKeys.VerbMoved));

        // W 7.2 rule 4: a verb-only move never collides (W:722-730).
        Assert.DoesNotContain(r.Events, e => e is Collided);
        Assert.True(Received(r, P3));
        Assert.True(Used(r.State, P3));
    }

    [Fact]
    public void A_verb_moved_mover_is_not_pushed_and_nothing_is_spent()
    {
        // Lead's call 11: Keep Back on a mover already verb-moved this round is predictably void, so it is not offered.
        var s = Receiving(x => GameState.MarkRound(Scene(x), F, RoundKeys.VerbMoved));

        var r = West(s);

        Assert.True(HitBy(r.Events, H));
        Assert.DoesNotContain(r.Events, e => e is ForcedMoved);
        Assert.False(Spent(r.Events));
        Assert.Empty(MainHand(r.State, H).Pools);
        Assert.Equal(P(4, 2), r.State.FindUnit(F)!.Pos);
    }

    [Fact]
    public void A_Huge_mover_is_pushed()
    {
        // Lead's call 10: Keep Back has no size limit (Push's own sentence, W:659, sits only on Push's part).
        var s = Receiving(x => Scene(x, foe: ToughFoe(2, 5, 2) with { Size = UnitSize.Huge }));

        var r = West(s);

        Assert.Equal(1, Pushed(r.Events).Squares);
        Assert.Equal(P(5, 2), r.State.FindUnit(F)!.Pos);
        Assert.Contains(r.Events, e => e is ItemChargeSpent);
    }

    // --- The opportunity attack ---

    // F at (4,2) leaves H's reach-2 zone E to (5,2); the longsword hero P3 (3, holding the fixture OA) at (3,3) is a later
    // provoker whose zone the step also leaves.
    private static GameState Leaving(ulong seed, OnHitPolicy policy) =>
        Arm(R, Scene(seed, policy, from: P(4, 2), extra: [Reacting(Hero(3, 3, 3))]), P3, Longsword);

    [Fact]
    public void An_OA_hit_pushes_and_the_step_is_not_taken()
    {
        StepResult East(GameState s) => Step(R, s, F, Direction.E);
        ulong seed = SeedWhere(x => Leaving(x, OnHitPolicy.Always), East, r => HitBy(r.Events, H));
        var s = Leaving(seed, OnHitPolicy.Always);
        AssertNotStrained(s, H);
        Assert.Equal(new[] { H, P3 }, Queries.Provokers(R, s, F, Direction.E, false).ToArray());
        var before = s.FindUnit(F)!.Budget;

        var r = East(s);

        Assert.Single(r.Events.OfType<OpportunityAttacked>());
        var push = Pushed(r.Events);
        Assert.Equal((H, F, P(4, 2), P(5, 2), 1), (push.Causer, push.Moved, push.From, push.To, push.Squares));
        Assert.Contains(r.Events, e => e is ItemChargeSpent);

        // The push's own UnitMoved is the only one: no step, no movement spent, P3 skipped.
        Assert.Single(r.Events.OfType<UnitMoved>());
        Assert.Equal(before.MovementUsed, r.State.FindUnit(F)!.Budget.MovementUsed);
        Assert.Equal(before.SquaresMoved, r.State.FindUnit(F)!.Budget.SquaresMoved);
        Assert.False(Used(r.State, P3));

        // Control: under never the step is taken and P3 strikes too.
        var never = East(Leaving(seed, OnHitPolicy.Never));
        Assert.DoesNotContain(never.Events, e => e is ForcedMoved);
        Assert.Equal(2, never.Events.Count(e => e is OpportunityAttacked));
        Assert.Contains(never.Events, e => e == new UnitMoved(F, P(4, 2), P(5, 2)));
        Assert.Equal(before.MovementUsed + 1, never.State.FindUnit(F)!.Budget.MovementUsed);
    }

    // F adjacent at (3,2), H holding `weapon`: the OA called directly (no legal step leaves a pike's zone from 1).
    private static (ImmutableArray<GameEvent> Events, GameState Next) OaAtOne(string weapon)
    {
        GameState Make(ulong seed) => Scene(seed, from: P(3, 2), weapon: weapon);
        ulong seed = (ulong)Enumerable.Range(1, 1999).First(x => HitBy(Resolution.Opportunity(R, Make((ulong)x), H, Oa, F).Events, H));
        var s = Make(seed);
        AssertNotStrained(s, H);
        return Resolution.Opportunity(R, s, H, Oa, F);
    }

    [Fact]
    public void A_Short_Grip_OA_at_1_pushes()
    {
        var r = OaAtOne(ChargeFixtures.KeepBackShortGripPike);

        var declared = Assert.Single(r.Events.OfType<AttackDeclared>());
        Assert.Equal(AttackKind.Melee, declared.AttackMode);
        Assert.Equal(1, Pushed(r.Events).Squares);
        Assert.Equal(P(4, 2), r.Next.FindUnit(F)!.Pos);
        Assert.Contains(r.Events, e => e is ItemChargeSpent);
    }

    [Fact]
    public void A_haft_OA_at_1_does_not()
    {
        // Pin: passes at HEAD; positive control: A_Short_Grip_OA_at_1_pushes. The haft is Improvised, its verb off.
        var r = OaAtOne(ChargeFixtures.KeepBackPike);

        Assert.Equal(AttackKind.Improvised, Assert.Single(r.Events.OfType<AttackDeclared>()).AttackMode);
        Assert.DoesNotContain(r.Events, e => e is ForcedMoved);
        Assert.False(Spent(r.Events));
        Assert.Empty(MainHand(r.Next, H).Pools);
    }

    // --- Never on the own turn, never under never, never past the pool ---

    [Theory]
    [InlineData(ChargeFixtures.KeepBackPike, 4)]
    [InlineData(ChargeFixtures.KeepBackShortGripPike, 3)]
    public void Own_turn_pike_hits_never_offer_Keep_Back(string weapon, int x)
    {
        // Review Focus 4: an own-turn pike attack also plans verb.receive, and reactionOnly keeps the grant off it. The
        // positive control is A_Receive_hit_under_always_pushes_1_and_spends.
        GameState Make(ulong seed)
        {
            var s = GameState.Create(Field, [Holder(P(2, 2)), ToughFoe(2, x, 2)], seed);
            return InFight(Give(Arm(R, s, H, weapon), F, AbilityFixtures.Exposed), H, F);
        }

        var s = Make(SeedWhere(Make, y => Use(R, y, H, F), PlainHit));
        AssertNotStrained(s, H);

        var r = Use(R, s, H, F);

        Assert.True(PlainHit(r));
        Assert.Null(r.State.Pending);
        Assert.Null(r.State.Resolution);
        Assert.False(Spent(r.Events));
        Assert.DoesNotContain(r.Events, e => e is ForcedMoved);
        Assert.Empty(MainHand(r.State, H).Pools);
    }

    /// <summary>
    /// M1-20d (carried from M1-16e-3): Keep Back deals nothing, so <c>ifKills</c> never pays for it, on a foe that the hit may
    /// kill or leave standing (5 HP against 1d10 + 1). It applies no condition, so the reaction rule of VG 6.4 rule 5 does not
    /// hide it: <c>always</c> spends it on the same seed.
    /// </summary>
    [Fact]
    public void Under_ifKills_Keep_Back_is_never_spent()
    {
        static GameState Make(ulong seed, OnHitPolicy policy) => Scene(seed, policy, foe: ToughFoe(2, 5, 2) with { Hp = 5 });
        ulong seed = SeedWhere(x => Make(x, OnHitPolicy.IfKills), West, r => HitBy(r.Events, H));

        var r = West(Make(seed, OnHitPolicy.IfKills));

        Assert.True(Received(r, H));
        Assert.False(Spent(r.Events));
        Assert.True(Spent(West(Make(seed, OnHitPolicy.Always)).Events));
    }

    [Fact]
    public void Under_never_Keep_Back_is_silent()
    {
        // Q7. Pin: passes at HEAD; positive control: A_Receive_hit_under_always_pushes_1_and_spends.
        var s = Receiving(x => Scene(x, OnHitPolicy.Never));

        var r = West(s);

        Assert.True(Received(r, H));
        Assert.DoesNotContain(r.Events, e => e is ForcedMoved or DecisionRequested);
        Assert.False(Spent(r.Events));
        Assert.Empty(MainHand(r.State, H).Pools);
        Assert.Null(r.State.Pending);
    }

    [Fact]
    public void The_third_hit_in_a_run_pays_nothing()
    {
        // Two spends (one Receive's, one the scene's), then a second fight: the rest pool is not refilled at its start,
        // and the third Receive hit pays nothing.
        var first = West(Receiving(x => Scene(x)));
        int pike = MainHand(first.State, H).Id;
        Assert.Equal(new[] { new PoolSpend(KeepBackProperty, 1) }, MainHand(first.State, H).Pools.ToArray());
        var twice = ChargeFixtures.Spend(first.State, H, pike, KeepBackProperty);
        Assert.Equal(new[] { new PoolSpend(KeepBackProperty, 2) }, MainHand(twice, H).Pools.ToArray());

        var (_, again) = Turns.BeginCombat(R, twice with { Combat = null });
        Assert.Equal(new[] { new PoolSpend(KeepBackProperty, 2) }, MainHand(again, H).Pools.ToArray());

        // The third hit, on a fresh scene carrying the two spends into a fight.
        GameState Make(ulong seed) => ChargeFixtures.Spend(Scene(seed), H, pike, KeepBackProperty, times: 2);
        var r = West(Receiving(Make));

        Assert.True(HitBy(r.Events, H));
        Assert.DoesNotContain(r.Events, e => e is AbilityCostPaid or ItemChargeSpent or ForcedMoved);
        Assert.Equal(new[] { new PoolSpend(KeepBackProperty, 2) }, MainHand(r.State, H).Pools.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_untrained_or_Strained_pike_does_not_push(bool strained)
    {
        // Pin: passes at HEAD (W 10.2, W:1224-1226: untrained and Strained turn the verb off); positive control:
        // An_OA_hit_pushes_and_the_step_is_not_taken. Neither gives a Receive hand, so the row is the OA at reach 2.
        var rules = strained ? R : R.WithUntrainedUnits([H]);
        GameState Make(ulong seed) => Scene(seed, from: P(4, 2), str: strained ? 0 : 1);
        StepResult East(GameState s) => Step(rules, s, F, Direction.E);
        var s = Make(SeedWhere(Make, East, r => HitBy(r.Events, H)));
        Assert.Equal(strained, Weapons.IsStrained(rules, s, H, rules.FindItem(MainHand(s, H).Record)!));

        var r = East(s);

        Assert.Single(r.Events.OfType<OpportunityAttacked>());
        Assert.DoesNotContain(r.Events, e => e is ForcedMoved);
        Assert.False(Spent(r.Events));
        Assert.Empty(MainHand(r.State, H).Pools);
    }

    [Fact]
    public void The_pushed_mover_provokes_nothing()
    {
        // W:1062-1065: forced movement provokes nothing. Pin: passes at HEAD; positive control:
        // A_Receive_hit_under_always_pushes_1_and_spends. The push carries F from (4,2) to (5,2): out of the longsword
        // hero P3's zone ((3,1), holding the fixture OA) and into the pike hero P4's reach ((7,2), no OA record).
        GameState Make(ulong seed)
        {
            var s = Scene(seed, extra: [Reacting(Hero(3, 3, 1)), Hero(4, 7, 2, str: 1)]);
            return Arm(R, Arm(R, s, P3, Longsword), P4, Pike);
        }

        var s = Receiving(Make);

        var r = West(s);

        Assert.Equal(1, Pushed(r.Events).Squares);
        Assert.Equal(P(5, 2), r.State.FindUnit(F)!.Pos);
        Assert.DoesNotContain(r.Events, e => e is OpportunityAttacked);
        Assert.False(Received(r, P4));
        Assert.Single(r.Events.OfType<AttackDeclared>());
        Assert.False(Used(r.State, P3));
        Assert.False(Used(r.State, P4));
    }

    // --- The two open 6b pins ---

    [Fact]
    public void A_unit_holding_the_granted_id_pays_and_the_item_pool_is_untouched()
    {
        // Lead's call 8 (Task 6b minor M1): H holds ability.item.keep_back itself, and its pike grants it too; the unit
        // pays (the record has no pool), even with the item's pool already empty, and the item's spends do not move.
        GameState Make(ulong seed) => Scene(seed, held: [KeepBack]);
        var fresh = West(Receiving(Make));

        var paid = Assert.Single(fresh.Events.OfType<AbilityCostPaid>());
        Assert.Equal((H, KeepBack), (paid.User, paid.AbilityId));
        Assert.DoesNotContain(fresh.Events, e => e is ItemChargeSpent);
        Assert.Equal(1, Pushed(fresh.Events).Squares);
        Assert.Empty(MainHand(fresh.State, H).Pools);

        int pike = MainHand(Make(1), H).Id;
        var empty = West(Receiving(x => ChargeFixtures.Spend(Make(x), H, pike, KeepBackProperty, times: 2)));

        Assert.Single(empty.Events.OfType<AbilityCostPaid>(), e => e.AbilityId == KeepBack);
        Assert.DoesNotContain(empty.Events, e => e is ItemChargeSpent);
        Assert.Equal(1, Pushed(empty.Events).Squares);
        Assert.Equal(new[] { new PoolSpend(KeepBackProperty, 2) }, MainHand(empty.State, H).Pools.ToArray());
    }

    [Fact]
    public void ChargeVoid_reads_the_verb_moved_mark_and_never_voids_a_charge_with_effects()
    {
        // Lead's call 11 (Task 6b minor M2), on the Receive's plan after F's step: Keep Back contributes on a fresh mover
        // and is void on a verb-moved one; Thunderous (effects and a resolve) is never void.
        var s = Engine.Step(R, Scene(1), new MoveCommand(F, Direction.W)).Next;
        Assert.Equal(P(4, 2), s.FindUnit(F)!.Pos);
        var w = WeaponAttack.ReceiveWeapon(R, s, H, 2)!.Value;
        var attack = w.Ability;
        var keepBack = R.Ability(KeepBack);
        var thunderous = R.Ability("ability.item.thunderous");
        AttackPlan PlanOf(GameState x) => WeaponAttack.Plan(R, x, H, attack, w.Mode, F, role: AttackRole.Receive);

        Assert.False(WeaponAttack.ChargeVoid(R, s, H, F, attack, PlanOf(s), keepBack));

        var marked = GameState.MarkRound(s, F, RoundKeys.VerbMoved);
        Assert.True(WeaponAttack.ChargeVoid(R, marked, H, F, attack, PlanOf(marked), keepBack));
        Assert.False(WeaponAttack.ChargeVoid(R, marked, H, F, attack, PlanOf(marked), thunderous));
    }

    // --- Engine.StillOn ---

    [Fact]
    public void StillOn_holds_only_for_a_mover_in_the_state_on_the_square()
    {
        var s = Scene(1);

        Assert.True(Engine.StillOn(s, F, P(5, 2)));
        Assert.False(Engine.StillOn(s, F, P(4, 2)));
        Assert.False(Engine.StillOn(s, new UnitId(9), P(5, 2)));
    }
}
