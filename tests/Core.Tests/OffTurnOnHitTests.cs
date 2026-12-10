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
/// M1-16d-2 Task 3 (lead's calls 13, 14, 26 and 29; owner answer 13; VG 6.4 rule 5; W 7.5 step 7): a reaction attack
/// reads its reactor's off-turn <c>onHit</c> policy. Under <see cref="OnHitPolicy.Always"/> a hit pays the first payable
/// <c>onHit</c> charge the party reactor holds (ordinal), inline, with no suspend; never a condition-applying one; at most
/// one per hit; none on a Cleave's second hit. Unless a row says otherwise the reactor H (1, Str 2, a longsword, the
/// fixture OA) stands at (1,1) and the mover M (2, a tough foe, exposed) at (2,1) steps E out of the zone on its own turn.
/// </summary>
public class OffTurnOnHitTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId M = new(2);
    private static readonly UnitId Z = new(3);

    private const string Longsword = "item.weapon.longsword";
    private const string Greataxe = "item.weapon.greataxe";
    private const string FightPool = "pool.fight";
    private const string TurnPool = "pool.turn";

    private static readonly RulesContext R = RulesWith([AbilityFixtures.Opportunity(), OnHitFixture, TraitCharge, TurnCharge]);

    private static readonly GridMap Field = GridMap.Parse("........", "........", "........", "........");

    // The reactor: a party hero at (1,1), Str 2, holding the fixture OA and `charges` (ordinal), on `policy`.
    private static Unit Reactor(OnHitPolicy policy, params string[] charges)
    {
        var hero = Reacting(Hero(1, 1, 1, str: 2));
        return hero with
        {
            Abilities = [.. hero.Abilities.Concat(charges).Order(StringComparer.Ordinal)],
            OffTurnOnHit = policy,
        };
    }

    // H (`reactor`, armed with `weapon`) and the mover (a tough foe at (2,1) by default, given `moverAc` when not null), then
    // `extra`; a fight on the mover's turn, then the extra units, H last.
    private static GameState Scene(
        ulong seed, Unit reactor, Unit? mover = null, string weapon = Longsword, string? moverAc = AbilityFixtures.Exposed,
        params Unit[] extra)
    {
        var s = GameState.Create(Field, [reactor, mover ?? ToughFoe(2, 2, 1), .. extra], seed);
        s = Arm(R, s, H, weapon);
        s = moverAc is null ? s : Give(s, M, moverAc);
        foreach (var u in extra)
        {
            s = Give(s, u.Id, AbilityFixtures.Exposed);
        }

        return InFight(s, [M, .. extra.Select(u => u.Id), H]);
    }

    // The mover's step E, out of a longsword's zone: it provokes H's OA.
    private static StepResult Leave(GameState s) => Step(R, s, M, Direction.E);

    // The OA's roll on the mover.
    private static AttackResult OaRoll(StepResult r) => r.Events.OfType<AttackRolled>().First(a => a.Attacker == H && a.Target == M).Result;

    private static bool OaHit(StepResult r) => OaRoll(r) is { Hit: true, Crit: false };

    // The first state `make` builds from a seed whose step through `act` is `wanted`.
    private static GameState Seeded(Func<ulong, GameState> make, Func<GameState, StepResult> act, Func<StepResult, bool> wanted) =>
        make(SeedWhere(make, act, wanted));

    // The first state on which the mover's step draws a plain OA hit.
    private static GameState Hitting(Func<ulong, GameState> make) => Seeded(make, Leave, OaHit);

    private static int Spent(GameState s, UnitId unit, string pool) => GameState.SpentCount(s.FindUnit(unit)!.Spent, pool);

    private static void AssertPaid(AbilityCostPaid paid, UnitId user, string ability, string pool)
    {
        Assert.Equal((user, ability, default(TurnBudget)), (paid.User, paid.AbilityId, paid.Charged));
        Assert.Equal(new[] { new PoolSpend(pool, 1) }, paid.Pools.ToArray());
    }

    // --- The policy ---

    [Fact]
    public void Off_turn_never_spends_nothing()
    {
        // Pin: passes at HEAD (the default is never); the positive control is the always row below.
        var s = Hitting(seed => Scene(seed, Reactor(OnHitPolicy.Never, TraitChargeId)));
        Assert.Equal(OnHitPolicy.Never, s.FindUnit(H)!.OffTurnOnHit);

        var r = Leave(s);

        Assert.True(OaHit(r));
        Assert.DoesNotContain(r.Events, e => e is AbilityCostPaid);
        Assert.DoesNotContain(r.Events, e => e is EffectApplied { EffectId: TraitMarkId });
        Assert.Equal(0, Spent(r.State, H, FightPool));
    }

    [Fact]
    public void Off_turn_always_takes_the_first_payable_charge_on_an_opportunity_attack()
    {
        var s = Hitting(seed => Scene(seed, Reactor(OnHitPolicy.Always, TraitChargeId)));
        Assert.Equal(0, Spent(s, H, FightPool));

        var r = Leave(s);
        var events = r.Events;

        var paid = Assert.Single(events.OfType<AbilityCostPaid>());
        AssertPaid(paid, H, TraitChargeId, FightPool);
        int at = events.IndexOf(paid);
        int rolled = events.IndexOf(events.OfType<AttackRolled>().Single(a => a.Attacker == H));
        int damage = events.IndexOf(events.OfType<DamageRolled>().First());
        Assert.InRange(at, rolled + 1, damage - 1);

        var mark = Assert.Single(events.OfType<EffectApplied>(), e => e.EffectId == TraitMarkId);
        Assert.Equal(M, mark.Holder);
        Assert.True(events.IndexOf(mark) > damage);

        // No own-action events: the charge rides the reaction, and the OA raises no AbilityUsed or AbilityResolved.
        Assert.DoesNotContain(events, e => e is AbilityUsed or AbilityResolved or DecisionRequested);
        Assert.Equal(1, Spent(r.State, H, FightPool));
        Assert.Null(r.State.Pending);
        Assert.Null(r.State.Resolution);
        Assert.Null(r.State.Moving);
        Assert.Equal(new GridPos(3, 1), r.State.FindUnit(M)!.Pos);
    }

    [Fact]
    public void Off_turn_always_takes_at_most_one()
    {
        // H holds two payable charges (pool.fight and pool.turn); the ordinal-first is paid, the other is kept.
        var s = Hitting(seed => Scene(seed, Reactor(OnHitPolicy.Always, TraitChargeId, TurnCharge.Id)));
        Assert.Equal(CommandError.None, AbilityUse.Payable(R, s, H, TraitCharge));
        Assert.Equal(CommandError.None, AbilityUse.Payable(R, s, H, TurnCharge));

        var r = Leave(s);

        AssertPaid(Assert.Single(r.Events.OfType<AbilityCostPaid>()), H, TraitChargeId, FightPool);
        Assert.Single(r.Events.OfType<EffectApplied>(), e => e.EffectId == TraitMarkId);
        Assert.Equal(1, Spent(r.State, H, FightPool));
        Assert.Equal(0, Spent(r.State, H, TurnPool));
    }

    [Fact]
    public void Off_turn_always_with_an_empty_pool_spends_nothing()
    {
        // Pin: passes at HEAD; the positive control is the first-payable row.
        var s = Hitting(seed => Pools.Spend(R, Scene(seed, Reactor(OnHitPolicy.Always, TraitChargeId)), H, FightPool, 1).Next);
        Assert.NotEqual(CommandError.None, AbilityUse.Payable(R, s, H, TraitCharge));

        var r = Leave(s);

        Assert.True(OaHit(r));
        Assert.DoesNotContain(r.Events, e => e is AbilityCostPaid);
        Assert.DoesNotContain(r.Events, e => e is EffectApplied { EffectId: TraitMarkId });
        Assert.Null(r.State.Pending);
    }

    [Fact]
    public void An_unpayable_charge_is_skipped_to_the_next()
    {
        var s = Hitting(seed => Pools.Spend(R, Scene(seed, Reactor(OnHitPolicy.Always, TraitChargeId, TurnCharge.Id)), H, FightPool, 1).Next);
        Assert.NotEqual(CommandError.None, AbilityUse.Payable(R, s, H, TraitCharge));

        var r = Leave(s);

        AssertPaid(Assert.Single(r.Events.OfType<AbilityCostPaid>()), H, TurnCharge.Id, TurnPool);
        Assert.Equal(1, Spent(r.State, H, TurnPool));
    }

    // --- VG 6.4 rule 5: no condition option on a reaction attack (lead's call 14) ---

    [Fact]
    public void A_condition_charge_never_fires_on_a_reaction_attack()
    {
        // The Clumsy fixture alone (its effect is condition-kind): nothing paid. Pin: passes at HEAD; the positive control
        // is the first-payable row.
        var alone = Hitting(seed => Scene(seed, Reactor(OnHitPolicy.Always, OnHitId)));
        Assert.Equal(CommandError.None, AbilityUse.Payable(R, alone, H, OnHitFixture));
        var r = Leave(alone);
        Assert.True(OaHit(r));
        Assert.DoesNotContain(r.Events, e => e is AbilityCostPaid);
        Assert.DoesNotContain(r.Events, e => e is EffectApplied { EffectId: AbilityFixtures.Clumsy });
        Assert.Equal(0, Spent(r.State, H, FightPool));

        // Both held, the Clumsy one ordinal-first ("test.onhit" < "test.onhit.trait"): the whole Clumsy charge is skipped
        // and the trait one is paid.
        Assert.True(string.CompareOrdinal(OnHitId, TraitChargeId) < 0);
        var both = Hitting(seed => Scene(seed, Reactor(OnHitPolicy.Always, OnHitId, TraitChargeId)));
        var b = Leave(both);
        AssertPaid(Assert.Single(b.Events.OfType<AbilityCostPaid>()), H, TraitChargeId, FightPool);
        Assert.Single(b.Events.OfType<EffectApplied>(), e => e.EffectId == TraitMarkId);
        Assert.DoesNotContain(b.Events, e => e is EffectApplied { EffectId: AbilityFixtures.Clumsy });
    }

    // --- Misses and kills ---

    [Fact]
    public void A_miss_spends_nothing()
    {
        // Pin: passes at HEAD; the positive control is the first-payable row.
        var s = Seeded(
            seed => Scene(seed, Reactor(OnHitPolicy.Always, TraitChargeId), moverAc: AbilityFixtures.Guarded), Leave, r => !OaRoll(r).Hit);

        var r = Leave(s);

        Assert.False(OaRoll(r).Hit);
        Assert.DoesNotContain(r.Events, e => e is AbilityCostPaid);
        Assert.Equal(0, Spent(r.State, H, FightPool));
    }

    [Fact]
    public void A_parried_OA_spends_nothing()
    {
        // The mover holds a longsword and Parry on always, at its plain armour class: a roll the plain target hits and
        // Parry's +2 turns into a miss. Pin: passes at HEAD; the positive control is the first-payable row.
        ImmutableArray<ReactionSetting> always = [new ReactionSetting(VerbIds.Parry, ReactionMode.Always)];
        GameState Make(ulong seed)
        {
            var s = Scene(seed, Reactor(OnHitPolicy.Always, TraitChargeId), mover: ToughFoe(2, 2, 1) with { Reactions = always }, moverAc: null);
            return Arm(R, s, M, Longsword);
        }

        static bool ParriedMiss(StepResult r) =>
            r.Events.Contains(new ReactionTaken(M, VerbIds.Parry))
            && OaRoll(r) is { Hit: false, Roll.Kept: > 1 and < 20 } a
            && a.Total >= a.Target - WeaponAttack.ParryBonus;

        var r = Leave(Seeded(Make, Leave, ParriedMiss));

        Assert.True(ParriedMiss(r));
        Assert.DoesNotContain(r.Events, e => e is AbilityCostPaid);
        Assert.Equal(0, Spent(r.State, H, FightPool));
    }

    [Fact]
    public void A_killing_OA_still_pays_the_charge()
    {
        // The literal always (owner FYI): the weapon damage alone kills the 1 HP mover, the charge is still paid, and its
        // effect is lost with the target.
        var s = Hitting(seed => Scene(seed, Reactor(OnHitPolicy.Always, TraitChargeId), mover: Foe(2, 2, 1) with { Hp = 1 }));

        var r = Leave(s);

        Assert.Contains(r.Events, e => e is UnitDied d && d.Unit == M);
        AssertPaid(Assert.Single(r.Events.OfType<AbilityCostPaid>()), H, TraitChargeId, FightPool);
        Assert.DoesNotContain(r.Events, e => e is EffectApplied a && a.Holder == M);
    }

    // --- Who pays ---

    [Fact]
    public void A_foe_reactor_never_spends()
    {
        // An enemy reactor (1, longsword, the fixture OA, a payable TraitCharge) and a party mover (2) on its turn. The
        // foe's policy is set after Create on purpose, past its validation: OffTurnCharge keeps its own party test (lead's
        // call 16). The positive control is the first-payable row (a party reactor pays).
        var foe = Reacting(ToughFoe(1, 1, 1));
        foe = foe with { Abilities = [.. foe.Abilities.Append(TraitChargeId).Order(StringComparer.Ordinal)] };
        GameState Make(ulong seed)
        {
            var s = GameState.Create(Field, [foe, Hero(2, 2, 1)], seed);
            s = Give(Arm(R, s, H, Longsword), M, AbilityFixtures.Exposed);
            var reactor = s.FindUnit(H)!;
            s = s with { Units = s.Units.SetItem(s.Units.IndexOf(reactor), reactor with { OffTurnOnHit = OnHitPolicy.Always }) };
            return InFight(s, M, H);
        }

        var s = Hitting(Make);
        Assert.Equal((Faction.Enemy, OnHitPolicy.Always), (s.FindUnit(H)!.Faction, s.FindUnit(H)!.OffTurnOnHit));
        Assert.Equal(CommandError.None, AbilityUse.Payable(R, s, H, TraitCharge));

        var r = Leave(s);

        Assert.True(OaHit(r));
        Assert.DoesNotContain(r.Events, e => e is AbilityCostPaid);
        Assert.Equal(0, Spent(r.State, H, FightPool));
    }

    // --- Cleave (lead's call 26) ---

    [Fact]
    public void A_cleave_after_an_OA_pays_at_most_the_first_hits_charge()
    {
        // H with a greataxe at (1,1), holding two payable charges; the mover (1 HP) at (1,2) steps S out of the zone; the
        // OA kills it and cleaves Z (a tough foe at (2,2), exposed). The Cleave's hit takes no charge, though the turn one
        // is still payable.
        GameState Make(ulong seed) =>
            Scene(
                seed, Reactor(OnHitPolicy.Always, TraitChargeId, TurnCharge.Id), mover: Foe(2, 1, 2) with { Hp = 1 }, weapon: Greataxe,
                extra: ToughFoe(3, 2, 2));
        static StepResult South(GameState s) => Step(R, s, M, Direction.S);
        static bool BothHit(StepResult r) =>
            OaRoll(r) is { Hit: true, Crit: false }
            && r.Events.OfType<AttackRolled>().SingleOrDefault(a => a.Target == Z)?.Result is { Hit: true };

        var r = South(Seeded(Make, South, BothHit));

        Assert.Contains(r.Events, e => e is UnitDied d && d.Unit == M);
        var cleave = Assert.Single(r.Events.OfType<AttackDeclared>(), d => d.Role == AttackRole.Cleave);
        Assert.Equal(Z, cleave.Target);
        Assert.Contains(r.Events, e => e is DamageRolled d && d.Target == Z);
        var paid = Assert.Single(r.Events.OfType<AbilityCostPaid>());
        AssertPaid(paid, H, TraitChargeId, FightPool);
        Assert.True(r.Events.IndexOf(paid) < r.Events.IndexOf(cleave));
        Assert.DoesNotContain(r.Events, e => e is EffectApplied a && a.Holder == Z);
        Assert.Equal(1, Spent(r.State, H, FightPool));
        Assert.Equal(0, Spent(r.State, H, TurnPool));
    }

    // --- The own turn ---

    [Fact]
    public void An_own_turn_hit_still_asks()
    {
        // H on always attacks on its own turn: the step-7 ask as at HEAD, nothing paid inline. Pin: passes at HEAD.
        GameState Make(ulong seed) => InFight(Scene(seed, Reactor(OnHitPolicy.Always, TraitChargeId)), H, M);
        var s = Seeded(Make, x => Use(R, x, H, M), PlainHit);

        var r = Use(R, s, H, M);

        Assert.Equal(DecisionKind.OnHit, r.State.Pending!.Kind);
        Assert.Equal(TraitChargeId, r.State.Resolution!.Candidate);
        Assert.Equal(typeof(DecisionRequested), Types(r)[^1]);
        Assert.DoesNotContain(r.Events, e => e is AbilityCostPaid { AbilityId: TraitChargeId });
        Assert.Equal(0, Spent(r.State, H, FightPool));
    }

    // --- Turn pools spent off-turn (lead's call 29) ---

    [Fact]
    public void An_off_turn_turn_pool_spend_lasts_until_the_reactors_own_turn()
    {
        // The order is M, Z, H: the OA spends pool.turn on M's turn; Z's turn start does not refill H's pool; H's does.
        var s = Hitting(seed => Scene(seed, Reactor(OnHitPolicy.Always, TurnCharge.Id), extra: ToughFoe(3, 7, 3)));
        Assert.Equal(new[] { M, Z, H }, s.Combat!.Order.ToArray());

        var r = Leave(s);
        AssertPaid(Assert.Single(r.Events.OfType<AbilityCostPaid>()), H, TurnCharge.Id, TurnPool);
        Assert.Equal(1, Spent(r.State, H, TurnPool));

        var zTurn = Engine.Apply(r.State, new EndTurnCommand(M), R);
        Assert.True(zTurn.Ok, zTurn.Error.ToString());
        Assert.Equal(Z, zTurn.State.Combat!.CurrentUnit);
        Assert.Equal(1, Spent(zTurn.State, H, TurnPool));

        var hTurn = Engine.Apply(zTurn.State, new EndTurnCommand(Z), R);
        Assert.True(hTurn.Ok, hTurn.Error.ToString());
        Assert.Equal(H, hTurn.State.Combat!.CurrentUnit);
        Assert.Equal(0, Spent(hTurn.State, H, TurnPool));
    }

    // --- M1-16d-2 Task 5: the charge on a Receive ---

    private const string Pike = "item.weapon.pike";

    // H's Receive on the mover, called directly (no engine hook yet), as a step result.
    private static StepResult Received(GameState s)
    {
        var (events, next) = Resolution.Receive(R, s, H, M);
        return new StepResult(next, events, CommandError.None);
    }

    [Fact]
    public void A_Receive_hit_under_always_pays_the_charge()
    {
        // H (Str 2, at least the pike's heavy threshold) holds a pike; the mover has stepped to (3,1), distance 2.
        GameState Make(ulong seed) => Scene(seed, Reactor(OnHitPolicy.Always, TraitChargeId), ToughFoe(2, 3, 1), Pike);
        var s = Seeded(Make, Received, r => Rolled(r) is { Hit: true, Crit: false });
        Assert.Equal(0, Spent(s, H, FightPool));

        var r = Received(s);
        var events = r.Events;

        Assert.Equal(AttackRole.Receive, events.OfType<AttackDeclared>().Single().Role);
        AssertPaid(Assert.Single(events.OfType<AbilityCostPaid>()), H, TraitChargeId, FightPool);
        var mark = Assert.Single(events.OfType<EffectApplied>(), e => e.EffectId == TraitMarkId);
        Assert.Equal(M, mark.Holder);
        Assert.Equal(1, Spent(r.State, H, FightPool));
        Assert.DoesNotContain(events, e => e is AbilityUsed or AbilityResolved or DecisionRequested);
        Assert.Null(r.State.Pending);
        Assert.Null(r.State.Resolution);
    }
}
