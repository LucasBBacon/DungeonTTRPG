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
using ConditionInsert = Dungeon.Core.Conditions.ConditionInsert;
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// M1-16e-2 Task 6b (W 18.4 Floorer; lead's calls 2 to 5; owner answer 24): on a miss by the item's <c>toppleMissBy</c>
/// (Bonebreaker Mace: 2) or less, not a natural 1, and with no Parry applied to the attack, Topple is attempted from
/// the miss branch with step 9's save slot and bounds, and sets Topple's round mark. No damage, no forced move. The
/// hero (1, Strength 2, level 1) at (0,1) with Bonebreaker; the tough foe F (2) at (1,1) at AC 15, Frail (every save
/// fails) unless named; an ally (3, Strength 2, a mace) at (1,0) when asked. In a fight on the hero's turn unless calm.
/// Every pin's positive control is <see cref="A_miss_by_2_topples"/> unless named.
/// </summary>
public class FloorerTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);
    private static readonly UnitId A2 = new(3);

    private const string Bonebreaker = "item.weapon.bonebreaker_mace";
    private const string Mace = "item.weapon.mace";
    private const string Longsword = "item.weapon.longsword";
    private const string WideFloor = "item.weapon.test_wide_floor";
    private const int Ac = 15;

    private const string FumblingId = "test.floorer.fumbling";

    private static string AcId(int delta) => $"test.floorer.ac.{delta}";

    private static readonly string[] Extra =
    [
        ContestKit.Def(FumblingId, "trait", """{"target": "unit", "flag": "autoFail.fortitude"}"""),
        .. Enumerable.Range(-30, 61).Where(n => n != 0).Select(n => ContestKit.Def(AcId(n), "gear", ContestKit.Add("armourClass", n))),
    ];

    // A common mace notable holding a fixture Floorer with toppleMissBy 3 (the B1 row: a margin wider than Parry's +2).
    private static readonly RulesContext R = RulesWith(
        [AbilityFixtures.Opportunity(), AbilityFixtures.Reaction(AbilityFixtures.ShieldWard, ReactionTrigger.AttackRoll, null, ReactionMode.IfItChangesOutcome)],
        ItemFixtures.RepositoryWith(
        [
            .. PropertyFixtures.Property(
                """{"id": "prop.test_wide_floor", "table": "verb", "verb": "verb.topple", "value": 1, "wave": "M1", "test": ["targeting"], "effectKinds": [], "toppleMissBy": 3}""",
                "Test Wide Floor"),
            .. PropertyFixtures.Notable(WideFloor, Mace, "common", "prop.test_wide_floor"),
            ("effects/effects.json", _ => "{\"effects\": [" + string.Join(", ", EffectRecords(Extra)) + "]}"),
        ]));

    private static readonly GridMap Open = GridMap.Parse(
        "......",
        "......",
        "......");

    // `s` with `unit` at armour class `ac`.
    private static GameState WithAc(RulesContext rules, GameState s, UnitId unit, int ac)
    {
        long delta = ac - Effects.Number(rules, s, unit, "armourClass");
        return delta == 0 ? s : Give(s, unit, AcId((int)delta));
    }

    // The hero with `weapon`, F (or `foe`) at AC 15 with `fortitude` when named and, with `parry`, a longsword and that
    // Parry policy; the ally when asked. In a fight in `order` (default the hero, the ally when present, then F) unless
    // calm.
    private static GameState Scene(
        RulesContext rules, ulong seed, string weapon = Bonebreaker, string? fortitude = FrailId, bool ally = false,
        ReactionMode? parry = null, bool calm = false, ReactionMode? ward = null, ReactionMode? interposer = null)
    {
        var f = ToughFoe(2, 1, 1);
        var settings = f.Reactions;
        settings = parry is { } mode ? Reactions.With(settings, VerbIds.Parry, mode) : settings;
        settings = ward is { } wardMode ? Reactions.With(settings, AbilityFixtures.ShieldWard, wardMode) : settings;
        f = f with { Reactions = settings };
        f = ward is null ? f : f with { Abilities = [.. f.Abilities, AbilityFixtures.ShieldWard] };
        Unit[] units = ally ? [Hero(1, 0, 1, str: 2), f, Hero(3, 1, 0, str: 2)] : [Hero(1, 0, 1, str: 2), f];
        if (interposer is { } stand)
        {
            // M1-17e Task 4: an enemy Interposer (4) at (2,0), beside F and at distance 2 from the hero.
            var i = ToughFoe(4, 2, 0) with { Abilities = [InterposeTests.Interpose] };
            units = [.. units, i with { Reactions = Reactions.With(i.Reactions, InterposeTests.Interpose, stand) }];
        }

        var s = GameState.Create(Open, units, seed);
        s = Arm(rules, s, H, weapon);
        s = ally ? Arm(rules, s, A2, Mace) : s;
        s = parry is null ? s : Arm(rules, s, F, Longsword);
        s = WithAc(rules, s, F, Ac);
        s = fortitude is null ? s : Give(s, F, fortitude);
        UnitId[] order = ally ? [H, A2, F] : [H, F];
        order = interposer is null ? order : [.. order, new UnitId(4)];
        return calm ? s : InFight(s, order);
    }

    private static StepResult Ok(RulesContext rules, GameState s, Command command)
    {
        var r = Engine.Apply(s, command, rules);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    // A miss whose total falls short of its target by `from` to `to`, on a face that is not a natural 1.
    private static Func<StepResult, bool> MissBy(long from, long to) =>
        r => r.Ok && Rolled(r) is { Hit: false, Roll.Kept: > 1 } a && a.Target - a.Total >= from && a.Target - a.Total <= to;

    private static readonly Func<StepResult, bool> NearMiss = MissBy(1, 2);

    // The first seeded `make` on which `act` is `wanted`, and that step.
    private static (GameState State, StepResult Step) Seeded(
        Func<ulong, GameState> make, Func<GameState, StepResult> act, Func<StepResult, bool> wanted)
    {
        var s = make(SeedWhere(make, act, wanted));
        var r = act(s);
        Assert.True(wanted(r));
        return (s, r);
    }

    // The first seed from 1 on whose state `ok` holds.
    private static ulong SeedFor(Func<ulong, GameState> make, Func<GameState, bool> ok)
    {
        for (ulong seed = 1; seed < 2000; seed++)
        {
            if (ok(make(seed)))
            {
                return seed;
            }
        }

        throw new InvalidOperationException("No seed gives the wanted steps.");
    }

    private static AttackPlan PlanOf(RulesContext rules, GameState s, UnitId? user = null, UnitId? target = null) =>
        WeaponAttack.Plan(rules, s, user ?? H, rules.Ability(Attack), AttackMode.Melee, target ?? F);

    private static void AssertUnstrained(RulesContext rules, GameState s, UnitId unit, string weapon) =>
        Assert.False(Weapons.IsStrained(rules, s, unit, rules.FindItem(weapon)!));

    // `s` with turns ended until `unit` next holds the turn.
    private static GameState TurnOf(RulesContext rules, GameState s, UnitId unit)
    {
        do
        {
            s = Ok(rules, s, new EndTurnCommand(s.Combat!.CurrentUnit)).State;
        }
        while (s.Combat!.CurrentUnit != unit);

        return s;
    }

    // The events after the AttackRolled, as types.
    private static Type[] After(StepResult r)
    {
        var types = Types(r);
        return types[(Array.IndexOf(types, typeof(AttackRolled)) + 1)..];
    }

    private static bool Saved(StepResult r, UnitId unit) =>
        r.Events.Any(e => e is SaveRolled x && x.Target == unit) || r.Events.Any(e => e is SaveAutoFailed x && x.Unit == unit);

    private static bool Toppling(StepResult r) => r.Events.OfType<VerbFired>().Any(v => v.Verb == VerbIds.Topple);

    // Topple's VerbFired, `result`, from `source` on `target`, second-last before AbilityResolved.
    private static void AssertVerb(StepResult r, UnitId source, UnitId target, VerbResult result)
    {
        var v = Assert.Single(r.Events.OfType<VerbFired>());
        Assert.Equal((VerbIds.Topple, source, result), (v.Verb, v.Source, v.Result));
        Assert.Equal(new[] { target }, v.Targets.ToArray());
        Assert.IsType<AbilityResolved>(r.Events[^1]);
        Assert.Same(v, r.Events[^2]);
    }

    // A floored miss on F whose save failed: SaveRolled, Prone, Topple's VerbFired (Applied) and AbilityResolved after
    // the AttackRolled; no damage; F Prone and marked.
    private static void AssertFloored(GameState before, StepResult r)
    {
        Assert.False(Rolled(r).Hit);
        Assert.Equal([typeof(SaveRolled), typeof(ConditionApplied), typeof(VerbFired), typeof(AbilityResolved)], After(r));
        var save = r.Events.OfType<SaveRolled>().Single();
        Assert.Equal(F, save.Target);
        Assert.Equal(Effects.Number(R, before, H, "abilityDifficulty"), save.Result.Target);
        Assert.False(save.Result.Success);
        var applied = r.Events.OfType<ConditionApplied>().Single();
        Assert.Equal((Conditions.ProneId, F, H), (applied.ConditionId, applied.Holder, applied.Source.Unit));
        AssertVerb(r, H, F, VerbResult.Applied);
        Assert.DoesNotContain(r.Events, e => e is DamageRolled or DamageDealt or ForcedMoved or ExploitApplied);
        Assert.True(Conditions.HoldsProne(r.State, F));
        Assert.True(GameState.RoundMarked(r.State, F, RoundKeys.Topple));
    }

    // No Topple on `unit`: no save, no Prone application, no Topple VerbFired and no mark.
    private static void AssertNoFloor(StepResult r, UnitId unit)
    {
        Assert.False(Saved(r, unit));
        Assert.DoesNotContain(r.Events, e => e is ConditionApplied or ConditionResisted);
        Assert.False(Toppling(r));
        Assert.True(r.State.FindUnit(unit) is not { } u || u.RoundMarks.IsEmpty);
    }

    // --- Floors ---

    // A miss by exactly `by` on Bonebreaker floors.
    private static void AssertMissByTopples(long by)
    {
        var (s, r) = Seeded(x => Scene(R, x), x => Use(R, x, H, F), MissBy(by, by));
        AssertUnstrained(R, s, H, Bonebreaker);
        Assert.Equal(VerbIds.Topple, PlanOf(R, s).Verb?.Id);
        Assert.Equal(Ac, Rolled(r).Target);
        AssertFloored(s, r);
    }

    [Fact]
    public void A_miss_by_2_topples() => AssertMissByTopples(2);

    [Fact]
    public void A_miss_by_1_topples() => AssertMissByTopples(1);

    [Fact]
    public void A_resisted_near_miss_still_marks()
    {
        var (s, r) = Seeded(x => Scene(R, x, fortitude: SturdyId), x => Use(R, x, H, F), NearMiss);
        AssertUnstrained(R, s, H, Bonebreaker);
        var save = Assert.Single(r.Events.OfType<SaveRolled>());
        Assert.True(save.Result.Success);
        Assert.Equal(Conditions.ProneId, Assert.Single(r.Events.OfType<ConditionResisted>()).ConditionId);
        AssertVerb(r, H, F, VerbResult.Resisted);
        Assert.False(Conditions.HoldsProne(r.State, F));
        Assert.True(GameState.RoundMarked(r.State, F, RoundKeys.Topple));
    }

    [Fact]
    public void An_auto_failed_save_floors()
    {
        GameState Make(ulong seed) => Give(Scene(R, seed, fortitude: SturdyId), F, FumblingId);
        var (s, r) = Seeded(Make, x => Use(R, x, H, F), NearMiss);
        AssertUnstrained(R, s, H, Bonebreaker);
        Assert.True(Conditions.AutoFails(R, s, F, Save.Fortitude));
        Assert.Equal(
            [typeof(SaveAutoFailed), typeof(ConditionApplied), typeof(VerbFired), typeof(AbilityResolved)], After(r));
        Assert.Equal(new SaveAutoFailed(F, Save.Fortitude), r.Events.OfType<SaveAutoFailed>().Single());
        Assert.DoesNotContain(r.Events, e => e is SaveRolled);
        AssertVerb(r, H, F, VerbResult.Applied);
        Assert.True(Conditions.HoldsProne(r.State, F));
        Assert.True(GameState.RoundMarked(r.State, F, RoundKeys.Topple));
    }

    [Fact]
    public void A_wider_margin_floors_a_miss_by_3()
    {
        // The positive control of A_wider_margin_still_refuses_any_parry: the fixture's toppleMissBy 3 floors a miss by 3.
        var (s, r) = Seeded(x => Scene(R, x, weapon: WideFloor), x => Use(R, x, H, F), MissBy(3, 3));
        AssertUnstrained(R, s, H, WideFloor);
        AssertFloored(s, r);
    }

    // --- Once per round ---

    [Fact]
    public void A_near_miss_mark_blocks_a_later_hit_topple()
    {
        // The Floorer save passes, so F is never Prone: only the mark stops the ally's mace-hit save.
        GameState Make(ulong seed) => Scene(R, seed, fortitude: SturdyId, ally: true);
        ulong seed = SeedFor(Make, x =>
        {
            var first = Use(R, x, H, F);
            return NearMiss(first) && PlainHit(Use(R, TurnOf(R, first.State, A2), A2, F));
        });
        var s = Make(seed);
        AssertUnstrained(R, s, H, Bonebreaker);
        AssertUnstrained(R, s, A2, Mace);

        var first = Use(R, s, H, F);
        AssertVerb(first, H, F, VerbResult.Resisted);
        Assert.False(Conditions.HoldsProne(first.State, F));
        Assert.True(GameState.RoundMarked(first.State, F, RoundKeys.Topple));

        var t = TurnOf(R, first.State, A2);
        Assert.Equal(first.State.Combat!.Round, t.Combat!.Round);
        Assert.Equal(VerbIds.Topple, PlanOf(R, t, user: A2).Verb?.Id);
        var second = Use(R, t, A2, F);
        Assert.True(PlainHit(second));
        Assert.False(Saved(second, F));
        Assert.False(Toppling(second));
    }

    [Fact]
    public void An_opener_floor_mark_clears_at_round_one()
    {
        // Mirrors ToppleTests.An_opener_Topple_does_not_block_round_ones_Topple: the opener is charged to the hero's
        // round-1 turn (its one action), so a second action is the seam's.
        var rules = R.WithActionsPerTurn(2);
        GameState Make(ulong seed) => Scene(rules, seed, fortitude: SturdyId, calm: true);
        GameState RoundOne(GameState t)
        {
            while (t.Combat!.CurrentUnit != H)
            {
                t = Ok(rules, t, new EndTurnCommand(t.Combat.CurrentUnit)).State;
            }

            return t;
        }

        ulong seed = SeedFor(Make, x =>
        {
            var opener = Use(rules, x, H, F);
            return NearMiss(opener) && NearMiss(Use(rules, RoundOne(opener.State), H, F));
        });
        var s = Make(seed);
        AssertUnstrained(rules, s, H, Bonebreaker);

        var opener = Use(rules, s, H, F);
        Assert.True(Saved(opener, F));
        Assert.True(Toppling(opener));

        var after = RoundOne(opener.State);
        Assert.Equal(1, after.Combat!.Round);
        Assert.Empty(after.FindUnit(F)!.RoundMarks);
        var first = Use(rules, after, H, F);
        Assert.True(NearMiss(first));
        Assert.True(Saved(first, F));
        Assert.True(Toppling(first));
        Assert.True(GameState.RoundMarked(first.State, F, RoundKeys.Topple));
    }

    // --- No attempt ---

    [Fact]
    public void A_miss_by_3_does_not_topple()
    {
        // Pin: passes at HEAD.
        var (s, r) = Seeded(x => Scene(R, x), x => Use(R, x, H, F), MissBy(3, 3));
        AssertUnstrained(R, s, H, Bonebreaker);
        AssertNoFloor(r, F);
    }

    [Fact]
    public void A_natural_1_within_2_does_not_floor()
    {
        // Pin: passes at HEAD. F's armour class is lowered so a kept 1 totals AC - 1 (the fixture to-hit bonus of the
        // brief, read as a lower AC: the gap between the bonus and the AC is what matters).
        long bonus = PlanOf(R, Scene(R, 1)).Setup.Bonus;
        GameState Make(ulong seed) => WithAc(R, Scene(R, seed), F, checked((int)bonus + 2));
        var (s, r) = Seeded(Make, x => Use(R, x, H, F), x => x.Ok && Rolled(x) is { Hit: false, Roll.Kept: 1 });
        AssertUnstrained(R, s, H, Bonebreaker);
        var a = Rolled(r);
        Assert.Equal(1, a.Target - a.Total);
        AssertNoFloor(r, F);
    }

    [Fact]
    public void A_plain_mace_near_miss_does_not_topple()
    {
        // Pin: passes at HEAD.
        var (s, r) = Seeded(x => Scene(R, x, weapon: Mace), x => Use(R, x, H, F), NearMiss);
        Assert.Equal(VerbIds.Topple, PlanOf(R, s).Verb?.Id);
        AssertUnstrained(R, s, H, Mace);
        AssertNoFloor(r, F);
    }

    [Fact]
    public void A_prone_target_is_not_attempted()
    {
        // Pin: passes at HEAD.
        GameState Make(ulong seed) =>
            Conditions.Insert(R, Scene(R, seed), Conditions.ProneId, F, new EffectSource(F), ConditionInsert.None).Next;
        var (s, r) = Seeded(Make, x => Use(R, x, H, F), NearMiss);
        Assert.True(Conditions.HoldsProne(s, F));
        AssertUnstrained(R, s, H, Bonebreaker);
        AssertNoFloor(r, F);
    }

    [Fact]
    public void A_declined_Topple_does_not_floor()
    {
        // Pin: passes at HEAD.
        StepResult Declined(GameState x) => Engine.Apply(x, Command(H, F) with { DeclineVerb = true }, R);
        var (s, r) = Seeded(x => Scene(R, x), Declined, NearMiss);
        Assert.Equal(VerbIds.Topple, PlanOf(R, s).Verb?.Id);
        AssertUnstrained(R, s, H, Bonebreaker);
        AssertNoFloor(r, F);
    }

    [Fact]
    public void An_OA_with_Bonebreaker_does_not_floor()
    {
        // Pin: passes at HEAD. Topple is off on reactions (VerbOf). F, on its turn, steps E from (1,1) to (2,1), leaving
        // the reacting hero's zone. (No Receive row: a mace cannot Receive.)
        GameState Make(ulong seed)
        {
            var s = GameState.Create(Open, [Reacting(Hero(1, 0, 1, str: 2)), ToughFoe(2, 1, 1)], seed);
            s = Give(WithAc(R, Arm(R, s, H, Bonebreaker), F, Ac), F, FrailId);
            return InFight(s, F, H);
        }

        var (s, r) = Seeded(Make, x => Engine.Apply(x, new MoveCommand(F, Direction.E), R), NearMiss);
        AssertUnstrained(R, s, H, Bonebreaker);
        Assert.Equal(AttackRole.Opportunity, Opportunity(r, H).Role);
        AssertNoFloor(r, F);
    }

    [Fact]
    public void Untrained_does_not_floor()
    {
        // Pin: passes at HEAD. No Strained row: the mace has strengthClass none, so Bonebreaker cannot be Strained.
        var rules = R.WithUntrainedUnits([H]);
        var (s, r) = Seeded(x => Scene(rules, x), x => Use(rules, x, H, F), NearMiss);
        Assert.Null(PlanOf(rules, s).Verb);
        AssertNoFloor(r, F);
    }

    // --- Parry (owner answer 24) ---

    [Fact]
    public void A_parried_turned_hit_does_not_floor()
    {
        // Pin: passes at HEAD. A roll that hits AC 15 and misses 17: F's Parry fires, and the miss it caused misses by 1
        // or 2, which would floor without the parried term.
        var (s, r) = Seeded(
            x => Scene(R, x, parry: ReactionMode.IfItChangesOutcome),
            x => Use(R, x, H, F),
            x => x.Ok && Rolled(x) is { Roll.Kept: > 1 and < 20 } a && a.Total - Ac is 0 or 1);
        AssertUnstrained(R, s, H, Bonebreaker);
        Assert.Equal(new ReactionTaken(F, VerbIds.Parry), Assert.Single(r.Events.OfType<ReactionTaken>()));
        Assert.True(Missed(r));
        Assert.InRange(Rolled(r).Target - Rolled(r).Total, 1, 2);
        AssertNoFloor(r, F);
    }

    [Fact]
    public void A_wider_margin_still_refuses_any_parry()
    {
        // The B1 row: F's always Parry on a roll that misses AC 15 by 1 makes it miss 17 by 3, inside the fixture's
        // toppleMissBy 3. Without the parried term this row floors. Positive control: A_wider_margin_floors_a_miss_by_3.
        var (s, r) = Seeded(
            x => Scene(R, x, weapon: WideFloor, parry: ReactionMode.Always),
            x => Use(R, x, H, F),
            x => x.Ok && Rolled(x) is { Roll.Kept: > 1 } a && a.Total == Ac - 1);
        AssertUnstrained(R, s, H, WideFloor);
        Assert.Equal(VerbIds.Topple, PlanOf(R, s).Verb?.Id);
        Assert.Equal(new ReactionTaken(F, VerbIds.Parry), Assert.Single(r.Events.OfType<ReactionTaken>()));
        Assert.Equal(3, Rolled(r).Target - Rolled(r).Total);
        AssertNoFloor(r, F);
    }

    // --- Any reaction AC bonus (owner answer 36; M1-17e Task 2) ---

    [Fact]
    public void A_ward_that_turns_a_hit_into_a_near_miss_does_not_floor()
    {
        // M1-17e Task 2: F's ward.shield (+2, ifItChangesOutcome) turns a roll that hits AC 15 by 0 or 1 into a miss by 1
        // or 2, inside Bonebreaker's toppleMissBy 2. Red at HEAD: only a Parry denied Floorer. Control: A_miss_by_2_topples.
        var (s, r) = Seeded(
            x => Scene(R, x, ward: ReactionMode.IfItChangesOutcome),
            x => Use(R, x, H, F),
            x => x.Ok && Rolled(x) is { Roll.Kept: > 1 and < 20 } a && a.Total - Ac is 0 or 1);
        AssertUnstrained(R, s, H, Bonebreaker);
        Assert.Equal(new ReactionTaken(F, AbilityFixtures.ShieldWard), Assert.Single(r.Events.OfType<ReactionTaken>()));
        Assert.True(Missed(r));
        AssertNoFloor(r, F);
    }

    [Fact]
    public void An_always_ward_on_a_near_miss_does_not_floor()
    {
        // M1-17e Task 2: an always ward on a plain miss by 1 makes it a miss by 3, inside the fixture's toppleMissBy 3.
        // Red at HEAD (it floors). Control: A_never_ward_leaves_the_near_miss_to_floor.
        var (s, r) = Seeded(
            x => Scene(R, x, weapon: WideFloor, ward: ReactionMode.Always),
            x => Use(R, x, H, F),
            x => x.Ok && Rolled(x) is { Roll.Kept: > 1 } a && a.Total == Ac - 1);
        AssertUnstrained(R, s, H, WideFloor);
        Assert.Equal(new ReactionTaken(F, AbilityFixtures.ShieldWard), Assert.Single(r.Events.OfType<ReactionTaken>()));
        Assert.Equal(3, Rolled(r).Target - Rolled(r).Total);
        AssertNoFloor(r, F);
    }

    [Fact]
    public void A_never_ward_leaves_the_near_miss_to_floor()
    {
        // Pin: passes at HEAD; control: An_always_ward_on_a_near_miss_does_not_floor.
        var (s, r) = Seeded(
            x => Scene(R, x, weapon: WideFloor, ward: ReactionMode.Never),
            x => Use(R, x, H, F),
            x => x.Ok && Rolled(x) is { Roll.Kept: > 1 } a && a.Total == Ac - 1);
        Assert.Empty(r.Events.OfType<ReactionTaken>());
        AssertFloored(s, r);
    }

    [Fact]
    public void An_Interpose_turned_near_miss_does_not_floor()
    {
        // M1-17e Task 4 (owner answer 36): an adjacent ally's Interpose (+2, ifItChangesOutcome) turns a roll that hits
        // AC 15 by 0 or 1 into a miss by 1 or 2, inside Bonebreaker's toppleMissBy 2. Control: A_miss_by_2_topples.
        var (s, r) = Seeded(
            x => Scene(R, x, interposer: ReactionMode.IfItChangesOutcome),
            x => Use(R, x, H, F),
            x => x.Ok && Rolled(x) is { Roll.Kept: > 1 and < 20 } a && a.Total - Ac is 0 or 1);
        AssertUnstrained(R, s, H, Bonebreaker);
        Assert.Equal(new ReactionTaken(new UnitId(4), InterposeTests.Interpose), Assert.Single(r.Events.OfType<ReactionTaken>()));
        Assert.True(Missed(r));
        AssertNoFloor(r, F);
    }

    [Fact]
    public void A_taken_ask_me_parry_on_a_turned_hit_does_not_floor()
    {
        // Pin: passes at HEAD; it guards Task 6a's take value (Review Focus 1). Roles swapped, since an ask-me Parry
        // suspends only for a party defender: the attacker A (2) at (1,1) is a tough foe holding act.attack, armed with
        // Bonebreaker at Strength 2; the defender is the Frail hero H (1) at (0,1), AC 15, with a longsword. On A's turn.
        var a = new UnitId(2);
        GameState Make(ulong seed, ReactionMode mode)
        {
            var foe = ToughFoe(2, 1, 1);
            foe = foe with { Abilities = [Attack], Stats = foe.Stats with { Abilities = new Abilities(2, 0, 0, 0, 0, 0) } };
            var hero = Hero(1, 0, 1) with { Reactions = [new ReactionSetting(VerbIds.Parry, mode)] };
            var s = GameState.Create(Open, [hero, foe], seed);
            s = Arm(R, Arm(R, s, H, Longsword), a, Bonebreaker);
            s = Give(WithAc(R, s, H, Ac), H, FrailId);
            return InFight(s, a, H);
        }

        StepResult Strike(GameState s) => Engine.Apply(s, new UseAbilityCommand(a, Attack, new UnitsTarget([H]), AttackMode.Melee), R);
        bool TurnedHit(StepResult x) => x.Ok && Rolled(x) is { Roll.Kept: > 1 and < 20 } r && r.Total - Ac is 0 or 1;

        // Seeded on the never run (the d20 is drawn before the window, so the ask-me run draws the same); that run hits
        // and topples, so the scene floors nothing only because of the Parry.
        ulong seed = SeedWhere(x => Make(x, ReactionMode.Never), Strike, TurnedHit);
        var never = Strike(Make(seed, ReactionMode.Never));
        Assert.True(Rolled(never).Hit);
        Assert.True(Saved(never, H));

        var asked = Ok(R, Make(seed, ReactionMode.AskMe), new UseAbilityCommand(a, Attack, new UnitsTarget([H]), AttackMode.Melee));
        AssertUnstrained(R, asked.State, a, Bonebreaker);
        Assert.Equal(VerbIds.Topple, PlanOf(R, Make(seed, ReactionMode.AskMe), a, H).Verb?.Id);
        Assert.Equal(VerbIds.Parry, asked.State.Resolution!.Candidate);
        Assert.Equal((DecisionKind.Reaction, H), (asked.State.Pending!.Kind, asked.State.Pending.Unit));

        var taken = Ok(R, asked.State, new AnswerDecisionCommand(asked.State.Pending.Id, Resolution.Take));
        Assert.Equal(new ReactionTaken(H, VerbIds.Parry), Assert.Single(taken.Events.OfType<ReactionTaken>()));
        Assert.True(Missed(taken));
        Assert.InRange(Rolled(taken).Target - Rolled(taken).Total, 1, 2);
        AssertNoFloor(taken, H);
    }
}
