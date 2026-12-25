using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

// The classes share their names with their namespaces, so name them explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// The <c>heal</c> block of a used ability (M1-20b Task 3; VG 7.2, DH 11, DH 20.4), on Patch Up: a bonus action and one
/// <c>pool.second_wind</c> for the user's Recovery, without the Medicine bonus. Unit 1 is the created Vanguard (21 HP,
/// Recovery 8, trained in Medicine) at (1,1); unit 2 a tough foe on its east side.
/// </summary>
public class PatchUpTests
{
    private const string PatchUp = "ability.vanguard.patch_up";
    private const string Pool = "pool.second_wind";

    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);
    private static readonly RulesContext R = ClassFixtures.Rules;

    private static UseAbilityCommand Use => new(H, PatchUp, new SelfTarget());

    private static GameState Calm(int hp) =>
        GameState.Create(ClassFixtures.Field, [ClassFixtures.Created(1, 1, 1) with { Hp = hp }, ToughFoe(2, 2, 1)], ClassFixtures.FieldSeed, hero: H);

    private static GameState Scene(int hp) => InFight(Calm(hp), H, F);

    private static GameState With(GameState s, string condition, int? value = null) =>
        Conditions.Insert(R, s, condition, H, new EffectSource(F), new ConditionInsert(Value: value)).Next;

    private static GameState Edit(GameState s, Func<Unit, Unit> edit)
    {
        var u = s.FindUnit(H)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), edit(u)) };
    }

    private static int Hp(GameState s) => s.FindUnit(H)!.Hp;

    private static StepResult Ok(GameState s, RulesContext? rules = null, UseAbilityCommand? command = null)
    {
        var r = Engine.Apply(s, command ?? Use, rules ?? R);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    [Fact]
    public void Patch_Up_heals_exactly_Recovery_for_a_bonus_action_and_one_use()
    {
        var s = Scene(5);
        Assert.Equal(8, HitPoints.Recovery(R, s, H));
        Assert.True(Effects.Number(R, s, H, "medicineRestBonus") > 0);

        var r = Ok(s);

        Assert.Equal(
            [typeof(AbilityUsed), typeof(AbilityCostPaid), typeof(TargetsLocked), typeof(HealApplied), typeof(AbilityResolved)], Types(r));
        Assert.Equal(new HealApplied(H, HealSource.Ability, 8, 8, 0, 13), r.Events.OfType<HealApplied>().Single());
        var paid = r.Events.OfType<AbilityCostPaid>().Single();
        Assert.Equal((true, new PoolSpend(Pool, 1)), (paid.Charged.BonusUsed, Assert.Single(paid.Pools)));
        Assert.Equal(13, Hp(r.State));
        Assert.Equal(new TurnBudget(0, 0, true, false, false, false), r.State.FindUnit(H)!.Budget);
        Assert.Equal(0, Pools.Current(R, r.State, H, Pool));
        Assert.Equal(s.Rng, r.State.Rng);
    }

    [Theory]
    [InlineData(17, 4, 4)]
    [InlineData(20, 1, 7)] // one below the maximum: still allowed
    public void Overheal_is_clamped_and_reported(int hp, long healed, long overheal)
    {
        var r = Ok(Scene(hp));

        Assert.Equal(new HealApplied(H, HealSource.Ability, 8, healed, overheal, 21), r.Events.OfType<HealApplied>().Single());
        Assert.Equal(21, Hp(r.State));
    }

    [Fact]
    public void It_ends_Bleeding_after_the_heal()
    {
        var r = Ok(With(Scene(5), Catalogue.Bleeding, 2));

        Assert.Equal([typeof(HealApplied), typeof(ConditionEnded), typeof(AbilityResolved)], Types(r)[^3..]);
        var ended = r.Events.OfType<ConditionEnded>().Single();
        Assert.Equal((Catalogue.Bleeding, ConditionEndReason.Cured), (ended.ConditionId, ended.Reason));
        Assert.Empty(r.State.Effects);
    }

    // VG 7.2, as a potion (M1-18a): nothing to gain, so nothing is paid. Bleeding does not change it.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void At_full_HP_it_is_refused_and_greyed(bool bleeding)
    {
        var s = Scene(21);
        s = bleeding ? With(s, Catalogue.Bleeding, 2) : s;

        Assert.Equal(CommandError.FullHealth, AbilityUse.CheckUsable(R, s, H, PatchUp));
        AssertRefused(R, s, Use, CommandError.FullHealth);
        var preview = AbilityUse.Preview(R, s, H, PatchUp, new SelfTarget());
        Assert.Equal(CommandError.FullHealth, preview.Error);
        Assert.Null(preview.Heal);
    }

    public static TheoryData<string, CommandError> EarlierRefusals => new()
    {
        { "off turn", CommandError.NotYourTurn },
        { "denied", CommandError.BonusActionDenied },
        { "bonus used", CommandError.NoBonusActionLeft },
        { "pool spent", CommandError.NoUsesLeft },
    };

    // Each at full HP, so FullHealth is the last reason of the action-bar stage.
    [Theory]
    [MemberData(nameof(EarlierRefusals))]
    public void Every_other_action_bar_reason_comes_before_FullHealth(string row, CommandError error)
    {
        var s = Scene(21);
        s = row switch
        {
            "off turn" => Engine.Apply(s, new EndTurnCommand(H), R).State,
            "denied" => With(s, Catalogue.Stunned),
            "bonus used" => Edit(s, u => u with { Budget = u.Budget with { BonusUsed = true } }),
            "pool spent" => Pools.Spend(R, s, H, Pool, 1).Next,
            _ => throw new ArgumentOutOfRangeException(nameof(row), row, "unknown row"),
        };

        AssertRefused(R, s, Use, error);
    }

    // The other pool reason: Patch Up's own pool is no camp pool, so a fixture heal on one stands in for it.
    [Fact]
    public void CampSpendUsed_comes_before_FullHealth()
    {
        var mend = R.Ability(PatchUp) with { Id = "test.camp_heal", Pool = new PoolUse("pool.test_camp", 1) };
        var rules = RulesContext.Create(
            ItemFixtures.Repository(), pools: [new("pool.test_camp", RefillTag.Camp, _ => 1)], abilities: [mend]);
        var s = Edit(Scene(21), u => u with { Abilities = [.. u.Abilities, "test.camp_heal"] });
        var use = new UseAbilityCommand(H, "test.camp_heal", new SelfTarget());
        AssertRefused(rules, s, use, CommandError.FullHealth);

        AssertRefused(rules, Edit(s, u => u with { Budget = u.Budget with { CampSpent = true } }), use, CommandError.CampSpendUsed);
    }

    // pin (M1-20b final review, HEAL-1): only a class's rest tool is checked for a pool (MissingRestDefensiveTool), so any
    // other at-will heal without one loads and heals at every use. No shipped record is one, and DH 12.1 forbids it: M2-04
    // adds the content check.
    [Fact]
    public void An_unpaid_heal_loads_and_heals_without_limit()
    {
        var free = R.Ability(PatchUp) with
        {
            Id = "test.free_heal", Kind = AbilityKind.AtWill, Cost = new AbilityCost(CostKind.None), Pool = null,
        };
        var rules = RulesContext.Create(ItemFixtures.Repository(), abilities: [free]);
        var s = Edit(Scene(1), u => u with { Abilities = [.. u.Abilities, "test.free_heal"] });
        var use = new UseAbilityCommand(H, "test.free_heal", new SelfTarget());

        s = Ok(Ok(s, rules, use).State, rules, use).State;

        Assert.Equal((17, default(TurnBudget)), (Hp(s), s.FindUnit(H)!.Budget));
    }

    // pin (plan call 9): the target stage comes after the action-bar stage, so at full HP a combatOnly heal answers FullHealth
    // outside combat too, and NotInCombat only for a hurt unit.
    [Theory]
    [InlineData(21, CommandError.FullHealth)]
    [InlineData(20, CommandError.NotInCombat)]
    public void FullHealth_comes_before_the_target_stages_reasons(int hp, CommandError error)
    {
        var rally = R.Ability(PatchUp) with { Id = "test.fight_heal", CombatOnly = true };
        var rules = RulesContext.Create(ItemFixtures.Repository(), abilities: [rally]);
        var s = Edit(Calm(hp), u => u with { Abilities = [.. u.Abilities, "test.fight_heal"] });

        AssertRefused(rules, s, new UseAbilityCommand(H, "test.fight_heal", new SelfTarget()), error);
    }

    // DH 12.1: a limited heal is allowed out of combat, because it spends a pool. It is a tick, so its turn-start steps come
    // first: Bleeding 2 takes 5 to 3, then the heal gives 8 and ends it.
    [Fact]
    public void Out_of_combat_it_is_a_tick()
    {
        var s = With(Calm(5), Catalogue.Bleeding, 2);

        var r = Ok(s);

        Assert.Equal(s.Tick + 1, r.State.Tick);
        Assert.Null(r.State.Combat);
        Assert.Equal(new HealApplied(H, HealSource.Ability, 8, 8, 0, 11), r.Events.OfType<HealApplied>().Single());
        Assert.Empty(r.State.Effects);
        Assert.Equal(0, Pools.Current(R, r.State, H, Pool));
    }

    // The potion's pinned rule (M1-18a): the stored HP decides, before the tick's own damage.
    [Fact]
    public void Out_of_combat_a_Bleeding_unit_at_full_HP_is_refused() =>
        AssertRefused(R, With(Calm(21), Catalogue.Bleeding, 2), Use, CommandError.FullHealth);

    // pin, as a potion's preview (Drinking.Preview): the numbers come before the tick's own damage. Bleeding 2 at 5 HP: the
    // preview says 13 and the use leaves 11.
    [Fact]
    public void Out_of_combat_the_preview_comes_before_the_ticks_own_damage()
    {
        var s = With(Calm(5), Catalogue.Bleeding, 2);

        var shown = AbilityUse.Preview(R, s, H, PatchUp, new SelfTarget()).Heal!;

        Assert.Equal((8L, 8L, 0L, 13), (shown.Amount, shown.Healed, shown.Overheal, shown.HpAfter));
        Assert.Equal(11, Ok(s).Events.OfType<HealApplied>().Single().HpAfter);
    }

    // In a fight; out of combat see above.
    [Fact]
    public void Preview_equals_resolution()
    {
        var s = With(Scene(17), Catalogue.Bleeding, 2);
        var digest = StateDigest.Of(s);

        var preview = AbilityUse.Preview(R, s, H, PatchUp, new SelfTarget());
        var r = Ok(s);

        Assert.Equal(CommandError.None, preview.Error);
        var shown = preview.Heal!;
        var heal = r.Events.OfType<HealApplied>().Single();
        Assert.Equal((8L, 4L, 4L, 21), (shown.Amount, shown.Healed, shown.Overheal, shown.HpAfter));
        Assert.Equal((heal.Amount, heal.Healed, heal.Overheal, heal.HpAfter), (shown.Amount, shown.Healed, shown.Overheal, shown.HpAfter));
        Assert.Equal<string>(r.Events.OfType<ConditionEnded>().Select(e => e.ConditionId), shown.Cures);
        Assert.Equal<string>([Catalogue.Bleeding], shown.Cures);
        Assert.Equal(digest, StateDigest.Of(s));
        Assert.Null(AbilityUse.Preview(R, s, H, "act.dash", new SelfTarget()).Heal);
    }

    // The share is rounded down and never below 1: of Recovery 8, 500 is 4, 499 is 3 and 1 is 1.
    [Theory]
    [InlineData(500, 4)]
    [InlineData(499, 3)]
    [InlineData(1, 1)]
    public void The_amount_is_permille_of_Recovery_rounded_down_and_at_least_1(int permille, long amount)
    {
        var rules = RulesContext.Create(ItemFixtures.RepositoryWith(
            ClassRecordKit.Swap("abilities/abilities.json", "\"permille\": 1000", $"\"permille\": {permille}")));

        Assert.Equal(amount, Ok(Scene(5), rules).Events.OfType<HealApplied>().Single().Amount);
    }

    // The heal is the use's first landing, so its cures do not end what the same use applies.
    [Fact]
    public void The_heal_comes_before_the_uses_own_effects()
    {
        var bled = R.Ability(PatchUp) with { Id = "test.bled", Effects = [new AbilityEffect(Catalogue.Bleeding, 2, null, 0)] };
        var rules = RulesContext.Create(ItemFixtures.Repository(), abilities: [bled]);
        var s = Edit(Scene(5), u => u with { Abilities = [.. u.Abilities, "test.bled"] });

        var r = Ok(s, rules, new UseAbilityCommand(H, "test.bled", new SelfTarget()));

        Assert.Equal(13, Hp(r.State));
        Assert.Equal(Catalogue.Bleeding, Assert.Single(r.State.Effects).EffectId);
    }

    /// <summary>
    /// A gear grant heals too (M1-17f-1 lead's call 5): the Toll-Taker's Shield's Raise given a heal of half Recovery heals 4,
    /// raises and spends the shield's charge; at full HP the whole use is refused, the raise too, and the charge is kept.
    /// </summary>
    [Fact]
    public void A_gear_grants_heal_acts_and_is_paid_by_the_item()
    {
        var rules = RulesContext.Create(ItemFixtures.RepositoryWith(ClassRecordKit.Swap(
            "abilities/abilities.json", "\"hook\": \"raise\"", "\"heal\": {\"kind\": \"healRecovery\", \"permille\": 500}, \"hook\": \"raise\"")));
        var raise = new UseAbilityCommand(H, RaiseTests.Raise, new SelfTarget());
        GameState Held(int hp) => InFight(Arm(rules, Calm(hp), H, null, RaiseTests.TollTakers), H, F);

        var r = Ok(Held(5), rules, raise);

        Assert.Equal(new HealApplied(H, HealSource.Ability, 4, 4, 0, 9), r.Events.OfType<HealApplied>().Single());
        Assert.True(r.State.FindUnit(H)!.Budget.Raised);
        Assert.Single(r.Events.OfType<ItemChargeSpent>());
        AssertRefused(rules, Held(21), raise, CommandError.FullHealth);
    }
}
