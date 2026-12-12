using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// M1-16c-2 Task 15 (W 7.5, W 21.2 test 18; Review Focus 3; lead's calls 1 and 17): the step order across verbs. A hit's
/// damage (step 8), then Topple's save and Prone (9), then the forced move (10), then Cleave's attack (12); then, at step
/// 15, the attack's one <see cref="VerbFired"/>, <see cref="ExploitApplied"/> and <see cref="AbilityResolved"/>. Each scene
/// is in a fight on the hero's turn.
/// </summary>
public class VerbPipelineOrderTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);
    private static readonly UnitId X = new(3);

    private const string Mace = "item.weapon.mace";
    private const string Greataxe = "item.weapon.greataxe";
    private const string Handaxe = "item.weapon.handaxe";

    private static readonly RulesContext R = RulesWith([PushOne, MonsterShot]);

    private static readonly GridMap Open = GridMap.Parse(
        "........",
        "........",
        "........",
        "........");

    private static Unit Holding(Unit unit, string ability) =>
        unit with { Abilities = [.. unit.Abilities.Append(ability).Order(StringComparer.Ordinal)] };

    // The events from the first DamageRolled on, as types.
    private static Type[] FromDamage(StepResult r) =>
        [.. r.Events.SkipWhile(e => e is not DamageRolled).Select(e => e.GetType())];

    // The hero (1, Strength 2) at (0,1) holding test.wa.push1, with a mace; the exposed, Frail tough foe F (2) at (1,1).
    // test.wa.push1 is the record's own push, made with the mace, which topples: Topple's save comes before the push.
    [Fact]
    public void Topple_comes_before_the_push()
    {
        GameState Make(ulong seed)
        {
            var s = GameState.Create(Open, [Holding(Hero(1, 0, 1, str: 2), PushOneId), ToughFoe(2, 1, 1)], seed);
            s = Give(Give(Arm(R, s, H, Mace), F, AbilityFixtures.Exposed), F, FrailId);
            return InFight(s, H, F);
        }

        StepResult Push(GameState s) => Engine.Apply(s, new UseAbilityCommand(H, PushOneId, new UnitsTarget([F])), R);
        static bool Toppled(StepResult r) =>
            PlainHit(r) && r.Events.Any(e => e is SaveRolled { Result.Success: false });
        var r = Push(Make(SeedWhere(Make, Push, Toppled)));
        Assert.True(Toppled(r));

        Assert.Equal(
            [
                typeof(DamageRolled), typeof(DamageDealt), typeof(SaveRolled), typeof(ConditionApplied), typeof(UnitMoved),
                typeof(ForcedMoved), typeof(VerbFired), typeof(AbilityResolved),
            ],
            FromDamage(r));
        Assert.Equal((Conditions.ProneId, F), (r.Events.OfType<ConditionApplied>().Single().ConditionId, r.Events.OfType<ConditionApplied>().Single().Holder));
        var moved = r.Events.OfType<ForcedMoved>().Single();
        Assert.Equal((F, new GridPos(1, 1), new GridPos(2, 1)), (moved.Moved, moved.From, moved.To));
        var fired = r.Events.OfType<VerbFired>().Single();
        Assert.Equal((VerbIds.Topple, H, VerbResult.Applied), (fired.Verb, fired.Source, fired.Result));
    }

    // M1-16e-2 Task 6b (lead's calls 2 and 3): the hero (1, Strength 2) at (0,1) holding test.wa.push1, with Bonebreaker
    // Mace; the Frail tough foe F (2) at (1,1). A near miss (by 1 or 2, not a natural 1) floors: Topple's save and Prone,
    // then Topple's VerbFired closes the miss branch. No damage (step 8), no forced move (step 10, the record's push) and
    // no step 12 or Exploit: the miss is not a hit for any rule.
    [Fact]
    public void A_Floorer_miss_runs_no_step_10_or_12()
    {
        GameState Make(ulong seed)
        {
            var s = GameState.Create(Open, [Holding(Hero(1, 0, 1, str: 2), PushOneId), ToughFoe(2, 1, 1)], seed);
            s = Give(Arm(R, s, H, "item.weapon.bonebreaker_mace"), F, FrailId);
            return InFight(s, H, F);
        }

        StepResult Push(GameState s) => Engine.Apply(s, new UseAbilityCommand(H, PushOneId, new UnitsTarget([F])), R);
        static bool NearMiss(StepResult r) =>
            r.Ok && Rolled(r) is { Hit: false, Roll.Kept: > 1 } a && a.Target - a.Total is 1 or 2;
        var s = Make(SeedWhere(Make, Push, NearMiss));
        Assert.False(Weapons.IsStrained(R, s, H, R.FindItem("item.weapon.bonebreaker_mace")!));
        var r = Push(s);
        Assert.True(NearMiss(r));

        var types = Types(r);
        Assert.Equal(
            [typeof(AttackRolled), typeof(SaveRolled), typeof(ConditionApplied), typeof(VerbFired), typeof(AbilityResolved)],
            types[Array.IndexOf(types, typeof(AttackRolled))..]);
        Assert.DoesNotContain(r.Events, e => e is DamageRolled or ForcedMoved or ExploitApplied);
        var fired = r.Events.OfType<VerbFired>().Single();
        Assert.Equal((VerbIds.Topple, H, VerbResult.Applied), (fired.Verb, fired.Source, fired.Result));
    }

    // The hero (1) at (1,1); the exposed primary F (2) at (2,1) on 1 HP, so a hit kills it; the exposed tough foe X (3) at
    // (2,0), the Cleave candidate.
    private static GameState CleaveScene(ulong seed, Unit hero, string? weapon)
    {
        var s = GameState.Create(Open, [hero, Foe(2, 2, 1) with { Hp = 1 }, ToughFoe(3, 2, 0)], seed);
        s = weapon is null ? s : Arm(R, s, H, weapon);
        s = Give(Give(s, F, AbilityFixtures.Exposed), X, AbilityFixtures.Exposed);
        return InFight(s, H, F, X);
    }

    private static bool BothHit(StepResult r) =>
        r.Ok && r.Events.OfType<AttackRolled>().Select(a => a.Result).ToArray() is [{ Hit: true, Crit: false }, { Hit: true, Crit: false }];

    private static readonly Type[] CleaveOrder =
    [
        typeof(DamageRolled), typeof(DamageDealt), typeof(UnitDied), typeof(AttackDeclared), typeof(AttackRolled), typeof(DamageRolled),
        typeof(DamageDealt), typeof(VerbFired),
    ];

    // Cleave's attack comes after the primary's landing (its death square) and before the step-15 tail; with Exploit
    // taken (a keen Dexterity handaxe, a monster profile on the hero), ExploitApplied sits between VerbFired and
    // AbilityResolved.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Cleave_comes_after_the_landing_and_before_Exploit(bool exploit)
    {
        var rules = exploit
            ? R.WithMonsterProfiles([new MonsterAttackProfile(H, MonsterShot.Id, 0, R.FindItem(Handaxe), false, null)])
            : R;
        string ability = exploit ? MonsterShot.Id : Attack;
        GameState Make(ulong seed) => exploit
            ? Give(CleaveScene(seed, Holding(Hero(1, 1, 1, 0, 3), MonsterShot.Id), null), H, KeenId)
            : CleaveScene(seed, Hero(1, 1, 1, str: 2), Greataxe);
        StepResult Strike(GameState s) => Engine.Apply(s, new UseAbilityCommand(H, ability, new UnitsTarget([F])), rules);

        var s = Make(SeedWhere(Make, Strike, BothHit));
        var plan = WeaponAttack.Plan(rules, s, H, rules.Ability(ability), AttackMode.Melee, F);
        Assert.Equal((TurnKeys.Cleave, exploit ? 1 : 0), (plan.Verb?.Id, plan.ExploitDice));
        var r = Strike(s);
        Assert.True(BothHit(r));

        Type[] tail = exploit ? [typeof(ExploitApplied), typeof(AbilityResolved)] : [typeof(AbilityResolved)];
        Assert.Equal([.. CleaveOrder, .. tail], FromDamage(r));
        Assert.Equal((F, new GridPos(2, 1)), (r.Events.OfType<UnitDied>().Single().Unit, r.Events.OfType<UnitDied>().Single().At));
        var cleave = r.Events.OfType<AttackDeclared>().Single(d => d.Role == AttackRole.Cleave);
        Assert.Equal((H, X), (cleave.Source, cleave.Target));
        Assert.Equal([F, X], r.Events.OfType<DamageRolled>().Select(d => d.Target).ToArray());
        Assert.Equal([F, X], r.Events.OfType<DamageDealt>().Select(d => d.Target).ToArray());
        var fired = r.Events.OfType<VerbFired>().Single();
        Assert.Equal((TurnKeys.Cleave, H, VerbResult.Applied), (fired.Verb, fired.Source, fired.Result));
        Assert.Equal(new[] { X }, fired.Targets.ToArray());
        if (exploit)
        {
            Assert.Equal(new ExploitApplied(H, 1, plan.Source.Die.Sides, false), r.Events.OfType<ExploitApplied>().Single());
        }
    }

    // M1-16e-3 Task 7 (lead's calls 13-15): the hero (1, Strength 2, level 1) at (0,1) with the Thunderous fixture
    // warhammer; the exposed, Frail tough foe F (2) at (1,1). Thunderous taken: the damage (step 8), no Topple, one forced
    // move of Thunderous's 2 and Push's 1 (step 10, a UnitMoved per square), the save and Dazed (step 11), then Push's VerbFired (step 15).
    [Fact]
    public void A_Thunderous_hit_runs_steps_8_10_11_15_in_order()
    {
        var rules = ChargeFixtures.RulesWith([PushOne, MonsterShot]);
        GameState Make(ulong seed)
        {
            var s = GameState.Create(Open, [Hero(1, 0, 1, str: 2), ToughFoe(2, 1, 1)], seed);
            return InFight(Give(Give(Arm(rules, s, H, ChargeFixtures.ThunderousWarhammer), F, AbilityFixtures.Exposed), F, FrailId), H, F);
        }

        static bool Asks(StepResult r) => PlainHit(r) && r.State.Pending is { Kind: DecisionKind.OnHit };
        var asked = Use(rules, Make(SeedWhere(Make, x => Use(rules, x, H, F), Asks)), H, F);
        Assert.True(Asks(asked));
        Assert.Equal("ability.item.thunderous", asked.State.Resolution!.Candidate);
        var hammer = Inventory.At(asked.State, new WeaponSetSlot(H, WeaponSetId.A, Hand.Main))!;
        Assert.False(Weapons.IsStrained(rules, asked.State, H, rules.FindItem(hammer.Record)!));

        var r = Engine.Apply(asked.State, new AnswerDecisionCommand(asked.State.Pending!.Id, Resolution.Take), rules);
        Assert.True(r.Ok, r.Error.ToString());

        Assert.Equal(
            [
                typeof(DamageRolled), typeof(DamageDealt), typeof(UnitMoved), typeof(UnitMoved), typeof(UnitMoved),
                typeof(ForcedMoved), typeof(SaveRolled), typeof(ConditionApplied), typeof(VerbFired), typeof(AbilityResolved),
            ],
            FromDamage(r));
        Assert.Equal((F, 3), (r.Events.OfType<ForcedMoved>().Single().Moved, r.Events.OfType<ForcedMoved>().Single().Squares));
        Assert.Equal(("cond.dazed", F), (r.Events.OfType<ConditionApplied>().Single().ConditionId, r.Events.OfType<ConditionApplied>().Single().Holder));
        var fired = r.Events.OfType<VerbFired>().Single();
        Assert.Equal((VerbIds.Push, H, VerbResult.Applied), (fired.Verb, fired.Source, fired.Result));
    }
}
