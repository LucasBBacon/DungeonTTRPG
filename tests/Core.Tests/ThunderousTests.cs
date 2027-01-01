using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// M1-16e-3 Task 7 (lead's calls 10, 13-15 and 17; owner answer 20; Critic S8, S11, N9; Review Focus 2 and 3): a taken
/// Thunderous pushes the target 2 squares at W 7.5 step 10, in W 7.2 order with the record's parts and Push's verb part
/// (one plan, cut to 3), reserves the target's step-9 save slot (no Topple), and at step 11 the target makes one
/// Fortitude save against the user's <c>abilityDifficulty</c> or is Dazed
/// (<see cref="Dungeon.Core.Conditions.ConditionEntry.AbilityUse"/>); a passed save still pushes. On a reaction it is
/// skipped whole. Unless a row says otherwise the level-1 hero H (1, Str 2) at (0,1) holds
/// <see cref="ChargeFixtures.ThunderousWarhammer"/> in its main hand and attacks the exposed, Frail tough foe F (2) at
/// (1,1) on its own turn, on an open map, seeded to a hit, and takes Thunderous. Every pin's positive control is
/// <see cref="Thunderous_and_Push_sum_to_3"/> unless named.
/// </summary>
public class ThunderousTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);

    private const string Thunderous = "ability.item.thunderous";
    private const string ThunderousProperty = "prop.thunderous";
    private const string Greatclub = "item.weapon.thudding_greatclub";
    private const string FumblingId = "test.thunderous.fumbling";

    private static readonly string Fumbling =
        ContestKit.Def(FumblingId, "trait", """{"target": "unit", "flag": "autoFail.fortitude"}""");

    private static readonly RulesContext R = ChargeFixtures.RulesWith([AbilityFixtures.Opportunity()], Fumbling);

    private static readonly GridMap Open = GridMap.Parse(
        "........",
        "........",
        "........",
        "........");

    /// <summary>A wall at (2,1), right behind F.</summary>
    private static readonly GridMap Walled = GridMap.Parse(
        "........",
        "..#.....",
        "........",
        "........");

    // H with `weapon` at (0,1); F (or `foe`) at (1,1), exposed, with `fortitude` when named; on `map`; a fight on H's turn
    // unless calm.
    private static GameState Scene(
        ulong seed, string weapon = ChargeFixtures.ThunderousWarhammer, string? fortitude = FrailId, Unit? foe = null,
        GridMap? map = null, bool calm = false)
    {
        var s = GameState.Create(map ?? Open, [Hero(1, 0, 1, str: 2), foe ?? ToughFoe(2, 1, 1)], seed);
        s = Give(Arm(R, s, H, weapon), F, AbilityFixtures.Exposed);
        s = fortitude is null ? s : Give(s, F, fortitude);
        return calm ? s : InFight(s, H, F);
    }

    private static StepResult Ok(GameState s, Command command)
    {
        var r = Engine.Apply(s, command, R);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    private static AnswerDecisionCommand Answer(GameState s, bool take) =>
        new(s.Pending!.Id, take ? Resolution.Take : Resolution.Decline);

    // A hit that asks about Thunderous: accepted, its one roll a plain hit, and Thunderous the pending candidate.
    private static bool Asks(StepResult r) =>
        PlainHit(r) && r.State.Pending is { Kind: DecisionKind.OnHit } && r.State.Resolution!.Candidate == Thunderous;

    // The first Scene (through `make`) on which H's attack on F (declining its verb when `declineVerb`) asks.
    private static GameState Asking(Func<ulong, GameState> make, bool declineVerb = false) =>
        make(SeedWhere(make, x => Attack(x, declineVerb), Asks));

    private static StepResult Attack(GameState s, bool declineVerb = false) =>
        Engine.Apply(s, Command(H, F) with { DeclineVerb = declineVerb }, R);

    // H's attack on F, asked, then answered: the answer's step.
    private static StepResult Answered(GameState s, bool take = true, bool declineVerb = false)
    {
        var asked = Attack(s, declineVerb);
        Assert.True(Asks(asked));
        return Ok(asked.State, Answer(asked.State, take));
    }

    private static ItemInstance MainHand(GameState s, UnitId unit) => Inventory.At(s, new WeaponSetSlot(unit, WeaponSetId.A, Hand.Main))!;

    private static void AssertNotStrained(GameState s, UnitId unit) =>
        Assert.False(Weapons.IsStrained(R, s, unit, R.FindItem(MainHand(s, unit).Record)!));

    private static ForcedMoved Moved(StepResult r) => Assert.Single(r.Events.OfType<ForcedMoved>());

    private static VerbFired? PushFired(StepResult r) => r.Events.OfType<VerbFired>().SingleOrDefault(v => v.Verb == VerbIds.Push);

    private static bool Dazed(GameEvent e) => e is ConditionApplied { ConditionId: "cond.dazed" } a && a.Holder == F;

    private static bool DazedResisted(GameEvent e) => e is ConditionResisted { ConditionId: "cond.dazed" } a && a.Holder == F;

    // --- Step 10 ---

    [Fact]
    public void Thunderous_and_Push_sum_to_3()
    {
        var s = Asking(seed => Scene(seed));
        AssertNotStrained(s, H);
        int hammer = MainHand(s, H).Id;

        var r = Answered(s);
        var events = r.Events;

        var moved = Moved(r);
        Assert.Equal(new ForcedMoved(H, F, ForcedKind.Push, new GridPos(1, 1), new GridPos(4, 1), 3, ForcedStop.Full, null), moved);
        var push = PushFired(r)!;
        Assert.Equal((H, VerbResult.Applied), (push.Source, push.Result));
        Assert.Equal(new[] { F }, push.Targets.ToArray());
        Assert.True(GameState.RoundMarked(r.State, F, RoundKeys.VerbMoved));

        var paid = Assert.Single(events.OfType<AbilityCostPaid>(), c => c.AbilityId == Thunderous);
        var spent = Assert.Single(events.OfType<ItemChargeSpent>());
        Assert.Equal(new ItemChargeSpent(H, hammer, ThunderousProperty), spent);
        Assert.Equal(events.IndexOf(paid) + 1, events.IndexOf(spent));
        Assert.Equal(new[] { new PoolSpend(ThunderousProperty, 1) }, MainHand(r.State, H).Pools.ToArray());
    }

    [Fact]
    public void Thunderous_into_a_wall_collides()
    {
        var s = Asking(seed => Scene(seed, map: Walled));
        AssertNotStrained(s, H);

        var r = Answered(s);

        Assert.Equal(new ForcedMoved(H, F, ForcedKind.Push, new GridPos(1, 1), new GridPos(1, 1), 0, ForcedStop.Wall, null), Moved(r));
        Assert.Single(r.Events.OfType<Collided>());
        Assert.Equal(VerbResult.Blocked, PushFired(r)!.Result);
    }

    [Fact]
    public void A_verb_moved_target_is_still_pushed_2()
    {
        var s = Asking(seed => GameState.MarkRound(Scene(seed), F, RoundKeys.VerbMoved));
        AssertNotStrained(s, H);

        var r = Answered(s);

        Assert.Equal(2, Moved(r).Squares);
        Assert.Equal(new GridPos(3, 1), r.State.FindUnit(F)!.Pos);
        Assert.Null(PushFired(r));
    }

    [Fact]
    public void A_declined_Push_with_Thunderous_raises_no_Push_VerbFired()
    {
        // Review Focus 2 (StepTen.PushPart): with the verb declined there is no Push part, though the charge's part makes the
        // step-10 parts longer than the record's. Driving Thunderous Warhammer: no Driving step either. Its positive
        // control: the same weapon, not declined, pushes 3 and drives.
        GameState Make(ulong seed) => Scene(seed, weapon: ChargeFixtures.DrivingThunderousWarhammer);

        var control = Answered(Asking(Make));
        Assert.Equal(3, Moved(control).Squares);
        Assert.Equal(VerbResult.Applied, PushFired(control)!.Result);
        Assert.Equal(new GridPos(1, 1), control.State.FindUnit(H)!.Pos);

        var s = Asking(Make, declineVerb: true);
        AssertNotStrained(s, H);
        var r = Answered(s, declineVerb: true);

        Assert.Equal(2, Moved(r).Squares);
        Assert.Null(PushFired(r));
        Assert.DoesNotContain(r.Events, e => e is VerbFired);
        Assert.DoesNotContain(r.Events, e => e is UnitMoved m && m.Unit == H);
        Assert.Equal(new GridPos(0, 1), r.State.FindUnit(H)!.Pos);
    }

    [Fact]
    public void Heavy_Push_with_Thunderous_is_cut_to_3()
    {
        var s = Asking(seed => Scene(seed, weapon: ChargeFixtures.HeavyThunderousWarhammer));
        AssertNotStrained(s, H);

        var r = Answered(s);

        Assert.Equal(3, Moved(r).Squares);
        Assert.Equal(VerbResult.Applied, PushFired(r)!.Result);
    }

    [Fact]
    public void A_too_large_target_is_pushed_by_Thunderous_alone()
    {
        // Lead's call 10: Thunderous has no size limit; Push's part (W:659) is absent on a Huge target.
        var s = Asking(seed => Scene(seed, foe: ToughFoe(2, 1, 1) with { Size = UnitSize.Huge }));
        AssertNotStrained(s, H);

        var r = Answered(s);

        Assert.Equal(2, Moved(r).Squares);
        Assert.Null(PushFired(r));
    }

    // --- Step 11 ---

    [Fact]
    public void Thunderous_saves_after_the_push()
    {
        var s = Asking(seed => Scene(seed));
        var events = Answered(s).Events;

        int moved = events.IndexOf(events.OfType<ForcedMoved>().Single());
        int save = events.IndexOf(Assert.Single(events.OfType<SaveRolled>(), x => x.Target == F));
        int dazed = events.IndexOf(Assert.Single(events, Dazed));
        int push = events.IndexOf(events.OfType<VerbFired>().Single(v => v.Verb == VerbIds.Push));
        Assert.True(moved < save && save < dazed && dazed < push, $"{moved} {save} {dazed} {push}");
        Assert.False(events.OfType<SaveRolled>().Single().Result.Success);
    }

    [Fact]
    public void A_passed_save_still_pushes()
    {
        // Review Focus 3: the save gates the effects only (Decide and Saved are not reused).
        var s = Asking(seed => Scene(seed, fortitude: SturdyId));

        var r = Answered(s);

        Assert.True(Assert.Single(r.Events.OfType<SaveRolled>()).Result.Success);
        Assert.Equal(3, Moved(r).Squares);
        Assert.DoesNotContain(r.Events, Dazed);
        Assert.Single(r.Events, DazedResisted);
    }

    [Fact]
    public void An_auto_failed_save_draws_nothing()
    {
        var s = Asking(seed => Give(Scene(seed, fortitude: SturdyId), F, FumblingId));
        Assert.True(Conditions.AutoFails(R, s, F, Save.Fortitude));
        var asked = Attack(s).State;

        var taken = Ok(asked, Answer(asked, take: true));
        var declined = Ok(asked, Answer(asked, take: false));

        Assert.Equal(new SaveAutoFailed(F, Save.Fortitude), Assert.Single(taken.Events.OfType<SaveAutoFailed>()));
        Assert.DoesNotContain(taken.Events, e => e is SaveRolled);
        Assert.Single(taken.Events, Dazed);

        // The decline draws the attack's damage only; the taken Thunderous draws nothing more.
        Assert.Equal(declined.State.Rng.Combat.Counter, taken.State.Rng.Combat.Counter);
    }

    [Fact]
    public void A_taken_Thunderous_applies_Dazed_once()
    {
        // Critic S8: the save's failure applies Dazed once (LandRest skips the charge's effects when it has a resolve).
        var r = Answered(Asking(seed => Scene(seed)));

        Assert.Single(r.Events, Dazed);
        Assert.Single(r.Events.OfType<SaveRolled>());
    }

    [Fact]
    public void A_taken_Thunderous_draws_one_d20_for_its_save()
    {
        // The positive control of An_auto_failed_save_draws_nothing: one d20 for the save.
        var s = Asking(seed => Scene(seed));
        var asked = Attack(s).State;

        var taken = Ok(asked, Answer(asked, take: true));
        var declined = Ok(asked, Answer(asked, take: false));

        Assert.Equal(declined.State.Rng.Combat.Counter + 1, taken.State.Rng.Combat.Counter);
    }

    [Fact]
    public void Thudding_Greatclub_Thunderous_blocks_Topple()
    {
        // Carried (a): the shipped greatclub's Take pushes 2 and saves for Dazed; the save slot is reserved, so no Topple.
        GameState Make(ulong seed) => Scene(seed, weapon: Greatclub);
        var s = Asking(Make);
        AssertNotStrained(s, H);
        var asked = Attack(s).State;

        var taken = Ok(asked, Answer(asked, take: true));
        int moved = taken.Events.IndexOf(Moved(taken));
        Assert.Equal(2, taken.Events.OfType<ForcedMoved>().Single().Squares);
        int save = taken.Events.IndexOf(Assert.Single(taken.Events.OfType<SaveRolled>(), x => x.Target == F));
        Assert.True(moved < save);
        Assert.Single(taken.Events, Dazed);
        Assert.False(GameState.RoundMarked(taken.State, F, RoundKeys.Topple));
        Assert.DoesNotContain(taken.Events, e => e is VerbFired { Verb: VerbIds.Topple });
        Assert.DoesNotContain(taken.Events, e => e is ConditionApplied { ConditionId: Conditions.ProneId });

        // The control: declined, Topple's save comes with no forced move, and Topple marks the round.
        var declined = Ok(asked, Answer(asked, take: false));
        Assert.Single(declined.Events.OfType<SaveRolled>(), x => x.Target == F);
        Assert.DoesNotContain(declined.Events, e => e is ForcedMoved);
        Assert.True(GameState.RoundMarked(declined.State, F, RoundKeys.Topple));
        Assert.Contains(declined.Events, e => e is VerbFired { Verb: VerbIds.Topple });
    }

    // --- Off the own turn, a kill, the opener ---

    [Fact]
    public void Thunderous_is_skipped_whole_on_a_reaction()
    {
        // Owner answer 20; Critic N9: H (always) with the greatclub at (1,1) OAs F, which steps E out of its zone on F's
        // turn. Pin: passes at HEAD (AppliesCondition); the positive control is
        // HeldChargeTests.Off_turn_always_takes_a_held_item_grant_on_an_OA.
        GameState Make(ulong seed)
        {
            var hero = Reacting(Hero(1, 1, 1, str: 2)) with { OffTurnOnHit = OnHitPolicy.Always };
            var s = GameState.Create(Open, [hero, ToughFoe(2, 2, 1)], seed);
            s = Give(Give(Arm(R, s, H, Greatclub), F, AbilityFixtures.Exposed), F, FrailId);
            return InFight(s, F, H);
        }

        static bool OaHit(StepResult r) =>
            r.Events.OfType<AttackRolled>().FirstOrDefault(a => a.Attacker == H)?.Result is { Hit: true, Crit: false };
        var s = Make(SeedWhere(Make, x => Step(R, x, F, Direction.E), OaHit));
        AssertNotStrained(s, H);

        var r = Step(R, s, F, Direction.E);

        Assert.True(OaHit(r));
        Assert.DoesNotContain(r.Events, e => e is AbilityCostPaid or ItemChargeSpent or ForcedMoved or SaveRolled or DecisionRequested);
        Assert.Empty(MainHand(r.State, H).Pools);
    }

    [Fact]
    public void A_killing_hit_still_spends_the_charge()
    {
        // Q5 (RMR:1678): the charge is paid before step 8. Pin: passes at HEAD (the charge was paid there too); the positive
        // control is Thunderous_and_Push_sum_to_3.
        var s = Asking(seed => Scene(seed, foe: ToughFoe(2, 1, 1) with { Hp = 1 }));
        AssertNotStrained(s, H);

        var r = Answered(s);

        Assert.Single(r.Events.OfType<ItemChargeSpent>());
        Assert.Contains(r.Events, e => e is UnitDied d && d.Unit == F);
        Assert.DoesNotContain(r.Events, e => e is ForcedMoved or SaveRolled);
    }

    [Fact]
    public void The_opener_asks_and_takes_Thunderous()
    {
        var s = Asking(seed => Scene(seed, calm: true));
        Assert.Null(s.Combat);
        AssertNotStrained(s, H);

        var asked = Attack(s);
        Assert.Contains(asked.Events, e => e is CombatStarted);
        Assert.True(asked.State.Combat!.BeforeRound1);
        string json = Snapshot.Save(asked.State);
        var loaded = Snapshot.Load(json);
        Assert.Equal(json, Snapshot.Save(loaded));

        var r = Ok(asked.State, Answer(asked.State, take: true));
        var fromLoaded = Ok(loaded, Answer(loaded, take: true));
        Assert.Equal(StateDigest.Of(r.State), StateDigest.Of(fromLoaded.State));

        Assert.Equal(3, Moved(r).Squares);
        Assert.Single(r.Events.OfType<ItemChargeSpent>());
        Assert.Single(r.Events.OfType<SaveRolled>());
        Assert.Single(r.Events, Dazed);
        Assert.Equal(VerbResult.Applied, PushFired(r)!.Result);
        string after = Snapshot.Save(r.State);
        Assert.Equal(after, Snapshot.Save(Snapshot.Load(after)));
    }
}
