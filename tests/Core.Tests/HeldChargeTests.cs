using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-16e-3 Task 6b (lead's calls 6, 7, 8, 11 and 12; Review Focus 4): a held item's charge joins the step-7
/// <c>onHit</c> walk. The attack's source instance grants its properties' abilities (<see cref="ItemPools.Grants"/>),
/// walked with the unit's own in one ordinal union; a taken grant pays the item's pool (<see cref="ItemChargeSpent"/>)
/// after <see cref="AbilityCostPaid"/>. Unless a row says otherwise the hero H (1, level 1, Str 2) at (0,1) holds
/// <see cref="ChargeFixtures.MarkDagger"/> in its main hand and attacks the exposed tough foe F (2) at (1,1) on its own
/// turn. No row takes Thunderous (Critic S9): its save and push are Task 7's.
/// </summary>
public class HeldChargeTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);
    private static readonly UnitId X = new(3);

    private const string Dagger = "item.weapon.dagger";
    private const string KeepBack = "ability.item.keep_back";

    // TraitCharge under an id that sorts before every grant's ("ability.item."), so that the walk after it meets the grant.
    private static readonly AbilityDefinition EarlyCharge = TraitCharge with { Id = "ability.first" };

    private static readonly RulesContext R = ChargeFixtures.RulesWith([AbilityFixtures.Opportunity(), TraitCharge, EarlyCharge]);

    private static readonly GridMap Open = GridMap.Parse(
        "........",
        "........",
        "........",
        "........");

    private static Unit Holding(Unit u, params string[] ids) =>
        u with { Abilities = [.. u.Abilities.Concat(ids).Order(StringComparer.Ordinal)] };

    // H (holding `extra`) with `main` (and `off`) at (0,1); F at (1,1), exposed; a fight on H's turn.
    private static GameState Scene(ulong seed, string main = ChargeFixtures.MarkDagger, string? off = null, params string[] extra)
    {
        var s = GameState.Create(Open, [Holding(Hero(1, 0, 1, str: 2), extra), ToughFoe(2, 1, 1)], seed);
        s = Give(Arm(R, s, H, main, off), F, AbilityFixtures.Exposed);
        return InFight(s, H, F);
    }

    private static StepResult Ok(GameState s, Command command)
    {
        var r = Engine.Apply(s, command, R);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    private static AnswerDecisionCommand Answer(GameState s, bool take) =>
        new(s.Pending!.Id, take ? Resolution.Take : Resolution.Decline);

    // The first Scene (through `make`) on which H's attack on F is a plain hit.
    private static GameState Hitting(Func<ulong, GameState> make) => make(SeedWhere(make, x => Use(R, x, H, F), PlainHit));

    private static ItemInstance MainHand(GameState s, UnitId unit) => Inventory.At(s, new WeaponSetSlot(unit, WeaponSetId.A, Hand.Main))!;

    private static void AssertNotStrained(GameState s, UnitId unit) =>
        Assert.False(Weapons.IsStrained(R, s, unit, R.FindItem(MainHand(s, unit).Record)!));

    // An event as text, a damage roll's parts written out (the record compares its arrays by reference).
    private static string Describe(GameEvent e) => e switch
    {
        DamageRolled d => $"DamageRolled {d.Target} {d.Roll.Crit} "
            + string.Join("; ", d.Roll.Parts.Select(p => $"{p.Part} [{string.Join(",", p.Faces)}] {p.Raw}")),
        AbilityCostPaid c => $"AbilityCostPaid {c.User} {c.AbilityId} {c.Charged} [{string.Join(", ", c.Pools)}]",
        _ => e.ToString(),
    };

    // --- The own-turn ask ---

    [Fact]
    public void A_held_item_grant_is_asked_on_the_own_turn()
    {
        var s = Hitting(seed => Scene(seed));
        AssertNotStrained(s, H);
        Assert.DoesNotContain(ChargeFixtures.MarkAbility, s.FindUnit(H)!.Abilities);

        var r = Use(R, s, H, F);

        Assert.True(PlainHit(r));
        Assert.Equal(DecisionKind.OnHit, r.State.Pending!.Kind);
        Assert.Equal(ChargeFixtures.MarkAbility, r.State.Resolution!.Candidate);
        Assert.Equal(MainHand(s, H).Id, r.State.Resolution!.Weapon);
        Assert.Equal(typeof(DecisionRequested), Types(r)[^1]);
        Assert.DoesNotContain(r.Events, e => e is AbilityCostPaid { AbilityId: ChargeFixtures.MarkAbility } or ItemChargeSpent);
    }

    [Fact]
    public void Take_spends_the_item_pool_and_lands_the_effect()
    {
        var s = Hitting(seed => Scene(seed));
        int dagger = MainHand(s, H).Id;
        var asked = Use(R, s, H, F).State;
        var spentBefore = asked.FindUnit(H)!.Spent;

        var r = Ok(asked, Answer(asked, take: true));
        var events = r.Events;

        var paid = Assert.Single(events.OfType<AbilityCostPaid>());
        Assert.Equal((H, ChargeFixtures.MarkAbility, default(TurnBudget)), (paid.User, paid.AbilityId, paid.Charged));
        Assert.Empty(paid.Pools);
        var spent = Assert.Single(events.OfType<ItemChargeSpent>());
        Assert.Equal(new ItemChargeSpent(H, dagger, ChargeFixtures.MarkProperty), spent);
        int damage = events.IndexOf(events.OfType<DamageRolled>().First());
        Assert.Equal(events.IndexOf(paid) + 1, events.IndexOf(spent));
        Assert.True(events.IndexOf(spent) < damage);

        var mark = Assert.Single(events.OfType<EffectApplied>(), e => e.EffectId == TraitMarkId);
        Assert.Equal(F, mark.Holder);
        Assert.Equal(new[] { new PoolSpend(ChargeFixtures.MarkProperty, 1) }, MainHand(r.State, H).Pools.ToArray());
        Assert.Equal(spentBefore.ToArray(), r.State.FindUnit(H)!.Spent.ToArray());
    }

    [Fact]
    public void Decline_lands_as_without_it()
    {
        ulong seed = SeedWhere(seed => Scene(seed), x => Use(R, x, H, F), PlainHit);
        var asked = Use(R, Scene(seed), H, F).State;
        var r = Ok(asked, Answer(asked, take: false));
        var after = r.Events.SkipWhile(e => e is not DecisionResolved).Skip(1).Select(Describe).ToArray();

        var plain = Scene(seed, main: Dagger);
        AssertNotStrained(plain, H);
        var p = Use(R, plain, H, F);
        Assert.True(PlainHit(p));
        Assert.Null(p.State.Pending);
        var landed = p.Events.SkipWhile(e => e is not AttackRolled).Skip(1).Select(Describe).ToArray();

        Assert.NotEmpty(after);
        Assert.Equal(landed, after);
        Assert.DoesNotContain(r.Events, e => e is AbilityCostPaid or ItemChargeSpent);
        Assert.Empty(MainHand(r.State, H).Pools);
    }

    // --- Which instance grants (lead's calls 7 and 12) ---

    [Fact]
    public void Only_the_attacking_instance_grants()
    {
        // Pin: passes at HEAD (nothing is granted there); the positive control is A_held_item_grant_is_asked_on_the_own_turn.
        var s = Hitting(seed => Scene(seed, main: Dagger, off: ChargeFixtures.MarkDagger));
        AssertNotStrained(s, H);
        Assert.Equal(ChargeFixtures.MarkDagger, Inventory.At(s, new WeaponSetSlot(H, WeaponSetId.A, Hand.Off))!.Record);

        var r = Use(R, s, H, F);

        Assert.True(PlainHit(r));
        Assert.Null(r.State.Pending);
        Assert.DoesNotContain(r.Events, e => e is DecisionRequested or ItemChargeSpent);
    }

    [Fact]
    public void Granted_and_unit_abilities_walk_in_ordinal_order()
    {
        Assert.True(string.CompareOrdinal(ChargeFixtures.MarkAbility, TraitChargeId) < 0);
        var s = Hitting(seed => Scene(seed, extra: TraitChargeId));
        AssertNotStrained(s, H);

        var asked = Use(R, s, H, F).State;
        Assert.Equal(ChargeFixtures.MarkAbility, asked.Resolution!.Candidate);

        var next = Ok(asked, Answer(asked, take: false));
        Assert.Equal(DecisionKind.OnHit, next.State.Pending!.Kind);
        Assert.Equal(TraitChargeId, next.State.Resolution!.Candidate);
        Assert.DoesNotContain(next.Events, e => e is AbilityCostPaid or ItemChargeSpent or DamageRolled);
    }

    [Fact]
    public void An_empty_item_pool_asks_nothing()
    {
        // Pin: passes at HEAD; the positive control is A_held_item_grant_is_asked_on_the_own_turn.
        var s = Hitting(seed =>
        {
            var x = Scene(seed);
            return ChargeFixtures.Spend(x, H, MainHand(x, H).Id, ChargeFixtures.MarkProperty, 2);
        });
        AssertNotStrained(s, H);
        Assert.Equal(0, ItemPools.Current(R, s, MainHand(s, H), ChargeFixtures.MarkProperty));

        var r = Use(R, s, H, F);

        Assert.True(PlainHit(r));
        Assert.Null(r.State.Pending);
        Assert.DoesNotContain(r.Events, e => e is DecisionRequested or ItemChargeSpent);
    }

    // --- Cleave (M1-16d-2 lead's call 26) ---

    // H (Str 2) at (1,1) with the mark handaxe; F (1 HP) at (2,1); X (an exposed tough foe) at (2,0); a fight on H's turn.
    private static GameState CleaveScene(ulong seed)
    {
        var s = GameState.Create(Open, [Hero(1, 1, 1, str: 2), Foe(2, 2, 1) with { Hp = 1 }, ToughFoe(3, 2, 0)], seed);
        s = Give(Give(Arm(R, s, H, ChargeFixtures.MarkHandaxe), F, AbilityFixtures.Exposed), X, AbilityFixtures.Exposed);
        return InFight(s, H, F, X);
    }

    // H's attack on F, every OnHit ask declined, the events of each answer appended.
    private static StepResult DeclineAll(GameState s)
    {
        var r = Use(R, s, H, F);
        var events = r.Events;
        while (r.Ok && r.State.Pending is { Kind: DecisionKind.OnHit } p)
        {
            r = Engine.Apply(r.State, new AnswerDecisionCommand(p.Id, Resolution.Decline), R);
            events = events.AddRange(r.Events);
        }

        return r with { Events = events };
    }

    private static AttackResult? RollOn(StepResult r, UnitId target) =>
        r.Events.OfType<AttackRolled>().SingleOrDefault(a => a.Target == target)?.Result;

    [Fact]
    public void A_cleave_second_hit_takes_no_grant()
    {
        // The Cleave's hit has its own step 7 since M1-20d, for the abilities the user holds; a weapon's grant is not asked
        // about there. The positive control is A_held_item_grant_is_asked_on_the_own_turn.
        static bool BothHit(StepResult r) =>
            r.Ok && RollOn(r, F) is { Hit: true, Crit: false } && RollOn(r, X) is { Hit: true, Crit: false };
        var s = CleaveScene(SeedWhere(CleaveScene, DeclineAll, BothHit));
        AssertNotStrained(s, H);

        var r = DeclineAll(s);

        Assert.True(BothHit(r));
        Assert.Equal(X, Assert.Single(r.Events.OfType<AttackDeclared>(), d => d.Role == AttackRole.Cleave).Target);
        Assert.Contains(r.Events, e => e is DamageRolled d && d.Target == X);
        Assert.Single(r.Events.OfType<DecisionRequested>());
        Assert.DoesNotContain(r.Events, e => e is ItemChargeSpent);
        Assert.Empty(MainHand(r.State, H).Pools);
    }

    /// <summary>
    /// The walk that goes on after a declined question leaves the grant out too: the primary's hit asks about the held charge,
    /// then the grant; the Cleave's about the held charge alone.
    /// </summary>
    [Fact]
    public void After_a_declined_held_charge_a_cleaves_hit_still_takes_no_grant()
    {
        Assert.True(string.CompareOrdinal(EarlyCharge.Id, ChargeFixtures.MarkAbility) < 0);
        GameState Make(ulong seed)
        {
            var x = CleaveScene(seed);
            var hero = x.FindUnit(H)!;
            return x with { Units = x.Units.SetItem(x.Units.IndexOf(hero), Holding(hero, EarlyCharge.Id)) };
        }

        var s = Make(SeedWhere(Make, DeclineAll, r => r.Ok && RollOn(r, F) is { Hit: true } && RollOn(r, X) is { Hit: true }));
        AssertNotStrained(s, H);

        var asked = new List<(UnitId? Second, string Candidate)>();
        var r = Use(R, s, H, F);
        while (r.State.Pending is { Kind: DecisionKind.OnHit })
        {
            asked.Add((r.State.Resolution!.Secondary, r.State.Resolution.Candidate));
            r = Ok(r.State, Answer(r.State, take: false));
        }

        Assert.Equal([(null, EarlyCharge.Id), (null, ChargeFixtures.MarkAbility), (X, EarlyCharge.Id)], asked);
        Assert.Contains(r.Events, e => e is DamageRolled d && d.Target == X);
        Assert.Empty(MainHand(r.State, H).Pools);
    }

    [Fact]
    public void Grants_excludes_the_cleave_role()
    {
        var s = CleaveScene(1);
        AssertNotStrained(s, H);
        int handaxe = MainHand(s, H).Id;
        var plan = WeaponAttack.Plan(R, s, H, R.Ability(Attack), AttackMode.Melee, F);

        Assert.Empty(ItemPools.Grants(R, s, handaxe, plan with { Role = AttackRole.Cleave }, AttackRole.Cleave));
        Assert.Equal(new[] { ChargeFixtures.MarkAbility }, ItemPools.Grants(R, s, handaxe, plan, AttackRole.Primary).ToArray());
    }

    [Fact]
    public void An_improvised_blow_takes_no_grant()
    {
        // Pin: passes at HEAD; the positive control is A_held_item_grant_is_asked_on_the_own_turn.
        GameState Make(ulong seed) => Scene(seed);
        var s = Make(SeedWhere(Make, x => Use(R, x, H, F, AttackMode.Improvised), PlainHit));
        AssertNotStrained(s, H);

        var r = Use(R, s, H, F, AttackMode.Improvised);

        Assert.True(PlainHit(r));
        Assert.Equal(AttackKind.Improvised, r.Events.OfType<AttackDeclared>().Single().AttackMode);
        Assert.Null(r.State.Pending);
        Assert.DoesNotContain(r.Events, e => e is DecisionRequested or ItemChargeSpent);
    }

    // --- Off the own turn ---

    // The mover's step E out of the reactor's zone.
    private static StepResult Leave(GameState s, UnitId mover) => Step(R, s, mover, Direction.E);

    private static bool OaHit(StepResult r, UnitId reactor) =>
        r.Events.OfType<AttackRolled>().FirstOrDefault(a => a.Attacker == reactor)?.Result is { Hit: true, Crit: false };

    [Fact]
    public void A_foe_never_spends_an_item_pool()
    {
        // An enemy reactor (1) with the mark dagger, on always (set after Create, past its validation, as
        // OffTurnOnHitTests.A_foe_reactor_never_spends), and a party mover (2) on its turn. Pin: passes at HEAD; the
        // positive control is Take_spends_the_item_pool_and_lands_the_effect.
        GameState Make(ulong seed)
        {
            var s = GameState.Create(Open, [Reacting(ToughFoe(1, 1, 1)), Hero(2, 2, 1)], seed);
            s = Give(Arm(R, s, H, ChargeFixtures.MarkDagger), F, AbilityFixtures.Exposed);
            var reactor = s.FindUnit(H)!;
            s = s with { Units = s.Units.SetItem(s.Units.IndexOf(reactor), reactor with { OffTurnOnHit = OnHitPolicy.Always }) };
            return InFight(s, F, H);
        }

        var s = Make(SeedWhere(Make, x => Leave(x, F), r => OaHit(r, H)));
        AssertNotStrained(s, H);
        Assert.Equal(Faction.Enemy, s.FindUnit(H)!.Faction);

        var r = Leave(s, F);

        Assert.True(OaHit(r, H));
        Assert.DoesNotContain(r.Events, e => e is AbilityCostPaid or ItemChargeSpent);
        Assert.Empty(MainHand(r.State, H).Pools);
    }

    [Fact]
    public void Off_turn_always_takes_a_held_item_grant_on_an_OA()
    {
        // H (Str 2, the fixture OA, always) with the mark dagger at (1,1); F (a tough foe, exposed) at (2,1) steps E out of
        // the dagger's zone on its own turn.
        GameState Make(ulong seed)
        {
            var hero = Reacting(Hero(1, 1, 1, str: 2)) with { OffTurnOnHit = OnHitPolicy.Always };
            var s = GameState.Create(Open, [hero, ToughFoe(2, 2, 1)], seed);
            s = Give(Arm(R, s, H, ChargeFixtures.MarkDagger), F, AbilityFixtures.Exposed);
            return InFight(s, F, H);
        }

        var s = Make(SeedWhere(Make, x => Leave(x, F), r => OaHit(r, H)));
        AssertNotStrained(s, H);
        int dagger = MainHand(s, H).Id;

        var r = Leave(s, F);
        var events = r.Events;

        Assert.True(OaHit(r, H));
        var paid = Assert.Single(events.OfType<AbilityCostPaid>());
        Assert.Equal((H, ChargeFixtures.MarkAbility, default(TurnBudget)), (paid.User, paid.AbilityId, paid.Charged));
        var spent = Assert.Single(events.OfType<ItemChargeSpent>());
        Assert.Equal(new ItemChargeSpent(H, dagger, ChargeFixtures.MarkProperty), spent);
        Assert.Equal(events.IndexOf(paid) + 1, events.IndexOf(spent));
        Assert.Single(events.OfType<EffectApplied>(), e => e.EffectId == TraitMarkId && e.Holder == F);
        Assert.Null(r.State.Pending);
        Assert.DoesNotContain(events, e => e is DecisionRequested);
        Assert.Equal(new[] { new PoolSpend(ChargeFixtures.MarkProperty, 1) }, MainHand(r.State, H).Pools.ToArray());
    }

    // --- Save and load, and the frame check ---

    [Fact]
    public void Save_and_load_while_a_granted_OnHit_is_pending()
    {
        var start = Hitting(seed => Scene(seed));
        AssertNotStrained(start, H);
        var use = Command(H, F);
        var asked = Ok(start, use).State;
        Assert.Equal(ChargeFixtures.MarkAbility, asked.Resolution!.Candidate);

        string json = Snapshot.Save(asked);
        Assert.Contains("\"kind\":\"OnHit\"", json);
        var loaded = Snapshot.Load(json);
        Assert.Equal(json, Snapshot.Save(loaded));
        Assert.Equal(StateDigest.Of(asked), StateDigest.Of(loaded));

        foreach (bool take in new[] { false, true })
        {
            var answer = Answer(asked, take);
            var fromOriginal = Ok(asked, answer);
            var fromLoaded = Ok(loaded, answer);
            Assert.Equal(StateDigest.Of(fromOriginal.State), StateDigest.Of(fromLoaded.State));
            Assert.Equal(fromOriginal.Events.Select(Describe), fromLoaded.Events.Select(Describe));
            Assert.Equal(take, fromLoaded.Events.Any(e => e is ItemChargeSpent));

            var log = CommandLog.Load(new CommandLog(start.RunSeed, [use, answer]).Save());
            Assert.Equal(StateDigest.Of(fromOriginal.State), StateDigest.Of(Replay.Run(start, log.Commands, R)));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ContinueOnHit_throws_for_an_ungranted_candidate(bool take)
    {
        var asked = Use(R, Hitting(seed => Scene(seed)), H, F).State;
        AssertNotStrained(asked, H);
        Assert.Equal(ChargeFixtures.MarkAbility, asked.Resolution!.Candidate);
        Assert.DoesNotContain(KeepBack, asked.FindUnit(H)!.Abilities);
        var broken = asked with { Resolution = asked.Resolution with { Candidate = KeepBack } };

        var e = Assert.Throws<InvalidOperationException>(() => Resolution.ContinueOnHit(R, broken, take ? ChargePayer.Paid : null));
        Assert.Contains("nor granted by its weapon", e.Message);
    }
}
