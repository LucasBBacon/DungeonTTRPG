using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-16b-2 Task 13 (W 7.5; WA-49, WA-52; plan calls 22, 23 and 31): <c>act.attack</c> resolves through
/// <c>Resolution.Use</c>. The event order, <see cref="AttackDeclared"/> against the preview, a thrown weapon staying
/// held, the active set, the attack cost, a stored effect, the opener, the null mode and the minimum damage. Forced hits
/// put <see cref="Exposed"/> on the target and forced misses <see cref="Guarded"/>; each seed is picked by the outcome
/// it needs, and each test asserts it.
/// </summary>
public class WeaponResolutionTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);

    private const string Rapier = "item.weapon.rapier";
    private const string Dagger = "item.weapon.dagger";
    private const string Longsword = "item.weapon.longsword";

    private static readonly RulesContext R = Rules();

    private static readonly GridMap Open = GridMap.Parse(
        "................",
        "................",
        "................");

    // The hero (1) at (0,0) and a foe (2) at (distance, 0), armed with main in set A, on seed, in a fight with the
    // hero's turn unless calm.
    private static GameState Scene(
        RulesContext rules, ulong seed, int distance, string? main, Unit? hero = null, Unit? foe = null, bool calm = false)
    {
        var s = GameState.Create(Open, [hero ?? Hero(1, 0, 0), foe ?? Foe(2, distance, 0)], seed);
        s = Arm(rules, s, H, main);
        return calm ? s : InFight(s, H, F);
    }

    private static AbilityPreview PreviewOf(RulesContext rules, GameState s, AttackMode? mode = null) =>
        AbilityUse.Preview(rules, s, H, Attack, new UnitsTarget([F]), mode);

    private static StepResult Ok(RulesContext rules, GameState s, Command command)
    {
        var r = Engine.Apply(s, command, rules);
        Assert.Equal(CommandError.None, r.Error);
        return r;
    }

    [Fact]
    public void A_hit_raises_the_events_in_order()
    {
        GameState Make(ulong seed) => Give(Scene(R, seed, 1, Dagger), F, AbilityFixtures.Exposed);
        var s = Make(SeedWhere(Make, x => Use(R, x, H, F), PlainHit));
        var r = Use(R, s, H, F);

        Assert.True(PlainHit(r));
        Assert.Equal(
            [
                typeof(AbilityUsed), typeof(AbilityCostPaid), typeof(TargetsLocked), typeof(AttackDeclared), typeof(AttackRolled),
                typeof(DamageRolled), typeof(DamageDealt), typeof(AbilityResolved),
            ],
            Types(r));
        Assert.Equal(new AttackDeclared(H, F, AttackKind.Melee, RollMode.Normal, false, Ability.Dexterity, Dagger), r.Events[3]);
    }

    [Fact]
    public void A_miss_has_no_damage_and_no_Exploit()
    {
        // Keen and Dexterity: the attack would take Exploit on a hit.
        GameState Make(ulong seed) =>
            Give(Give(Scene(R, seed, 1, Rapier, Hero(1, 0, 0, dex: 3)), F, AbilityFixtures.Guarded), H, KeenId);
        var s = Make(SeedWhere(Make, x => Use(R, x, H, F), Missed));
        Assert.Equal(1, PreviewOf(R, s).Targets[0].Attack!.ExploitDice);
        var r = Use(R, s, H, F);

        Assert.True(Missed(r));
        Assert.Equal(
            [typeof(AbilityUsed), typeof(AbilityCostPaid), typeof(TargetsLocked), typeof(AttackDeclared), typeof(AttackRolled), typeof(AbilityResolved)],
            Types(r));
        Assert.DoesNotContain(r.State.FindUnit(H)!.LastUsed, u => u.Key == TurnKeys.Exploit);
    }

    public static TheoryData<string?, AttackMode?, int> Declared => new()
    {
        { Rapier, null, 1 },
        { Dagger, AttackMode.Throw, 3 },
        { Longsword, AttackMode.Improvised, 1 },
        { null, AttackMode.Unarmed, 1 },
        { "item.weapon.pike", null, 1 },
        { "item.weapon.longbow", AttackMode.Melee, 4 },
    };

    [Theory]
    [MemberData(nameof(Declared))]
    public void The_declared_ability_equals_the_preview(string? weapon, AttackMode? mode, int distance)
    {
        var s = Give(Scene(R, 7, distance, weapon, Hero(1, 0, 0, 1, 3)), H, KeenId);
        var attack = PreviewOf(R, s, mode).Targets[0].Attack!;

        var r = Use(R, s, H, F, mode);
        var declared = r.Events.OfType<AttackDeclared>().Single();
        Assert.Equal(attack.Ability, declared.Ability);
        Assert.Equal(attack.Kind, declared.AttackMode);
        Assert.Equal(attack.Weapon, declared.Weapon);
        Assert.Equal(weapon, declared.Weapon);
        Assert.Equal(RollMode.Advantage, declared.RollMode);
        Assert.Equal(weapon == "item.weapon.longbow", declared.Aim);
        Assert.Equal((H, F), (declared.Source, declared.Target));
    }

    [Fact]
    public void A_thrown_weapon_stays_with_the_thrower()
    {
        var slot = new WeaponSetSlot(H, WeaponSetId.A, Hand.Main);
        var rules = R.WithActionsPerTurn(2);
        foreach (bool hit in new[] { true, false })
        {
            GameState Make(ulong seed) =>
                Give(Scene(rules, seed, 3, Dagger, foe: ToughFoe(2, 3, 0)), F, hit ? AbilityFixtures.Exposed : AbilityFixtures.Guarded);
            var s = Make(SeedWhere(Make, x => Use(rules, x, H, F, AttackMode.Throw), hit ? PlainHit : Missed));
            int instance = Inventory.At(s, slot)!.Id;

            var r = Use(rules, s, H, F, AttackMode.Throw);
            Assert.Equal(hit, Rolled(r).Hit);
            Assert.Equal(AttackKind.Throw, r.Events.OfType<AttackDeclared>().Single().AttackMode);
            Assert.Equal(instance, Inventory.At(r.State, slot)!.Id);
            InventoryAssert.Holds(rules, s, r.State);
            Assert.DoesNotContain(r.Events, e => e is ItemMoved or ItemCreated);

            // A second throw, in a new action.
            var again = Use(rules, r.State, H, F, AttackMode.Throw);
            Assert.Equal(CommandError.None, again.Error);
            Assert.Equal(instance, Inventory.At(again.State, slot)!.Id);
            Assert.DoesNotContain(again.Events, e => e is ItemMoved or ItemCreated);
        }
    }

    [Fact]
    public void Attacks_read_the_active_set()
    {
        // Set A a dagger; set B a longsword, with an empty off hand or a shield.
        foreach (string? off in new[] { null, ItemFixtures.Shield })
        {
            var s = Scene(R, 7, 1, Dagger);
            s = Arm(R, s, H, Longsword, off, WeaponSetId.B);
            s = Ok(R, s, new SwapWeaponSetsCommand(H)).State;

            var attack = PreviewOf(R, s).Targets[0];
            Assert.Equal(Longsword, attack.Attack!.Weapon);
            var r = Ok(R, s, Command(H, F));
            Assert.Equal(Longsword, r.Events.OfType<AttackDeclared>().Single().Weapon);
            var part0 = attack.Parts[0];
            Assert.Equal(off is null ? (1, 10) : (1, 8), (part0.Dice, part0.Sides));
        }

        var far = Scene(R, 7, 2, Dagger);
        far = Arm(R, far, H, Longsword, null, WeaponSetId.B);
        far = Ok(R, far, new SwapWeaponSetsCommand(H)).State;
        AssertRefused(R, far, Command(H, F), CommandError.OutOfRange);
    }

    [Fact]
    public void A_non_loading_weapon_attacks_twice_in_one_action()
    {
        var rules = R.WithAttacksPerAction(2);
        var s = Scene(rules, 7, 1, Dagger, foe: ToughFoe(2, 1, 0));

        var first = Ok(rules, s, Command(H, F));
        Assert.True(first.State.FindUnit(H)!.Budget.IsAttackOpen);
        var second = Ok(rules, first.State, Command(H, F));
        var budget = second.State.FindUnit(H)!.Budget;
        Assert.Equal((0, 0, 1), (budget.AttacksUsed, budget.AttacksAllowed, budget.ActionsUsed));
        Assert.Single(second.Events.OfType<AttackDeclared>());
    }

    [Fact]
    public void An_action_cost_weapon_attack_closes_and_never_opens()
    {
        var action = R.Ability(Attack) with { Id = "test.weapon_action", Cost = new AbilityCost(CostKind.Action) };
        var rules = RulesWith([action]).WithAttacksPerAction(2);
        var hero = Hero(1, 0, 0);
        hero = hero with { Abilities = [.. hero.Abilities, action.Id] };
        var s = Scene(rules, 7, 1, Dagger, hero);

        var r = Ok(rules, s, new UseAbilityCommand(H, action.Id, new UnitsTarget([F])));
        var budget = r.State.FindUnit(H)!.Budget;
        Assert.Equal((0, 0, 1), (budget.AttacksUsed, budget.AttacksAllowed, budget.ActionsUsed));
        Assert.Single(r.Events.OfType<AttackDeclared>());
    }

    [Fact]
    public void A_weapon_attack_stored_effect_lands_on_a_hit()
    {
        var clumsy = R.Ability(Attack) with { Id = "test.weapon_clumsy", Effects = [new AbilityEffect(AbilityFixtures.Clumsy)] };
        var rules = RulesWith([clumsy]);
        var hero = Hero(1, 0, 0, dex: 3);
        hero = hero with { Abilities = [.. hero.Abilities, clumsy.Id] };
        StepResult Strike(GameState x) => Engine.Apply(x, new UseAbilityCommand(H, clumsy.Id, new UnitsTarget([F])), rules);

        // The hit, keen with Dexterity: the effect lands, and Exploit is raised after it (WA-52).
        GameState Hit(ulong seed) =>
            Give(Give(Scene(rules, seed, 1, Rapier, hero, ToughFoe(2, 1, 0)), F, AbilityFixtures.Exposed), H, KeenId);
        var hit = Strike(Hit(SeedWhere(Hit, Strike, PlainHit)));
        Assert.True(PlainHit(hit));
        var applied = Assert.Single(hit.Events.OfType<EffectApplied>());
        Assert.Equal(new EffectApplied(applied.Seq, AbilityFixtures.Clumsy, F, new EffectSource(H)), applied);
        Assert.Equal(
            [typeof(EffectApplied), typeof(ExploitApplied), typeof(AbilityResolved)],
            Types(hit)[^3..]);

        GameState Miss(ulong seed) => Give(Scene(rules, seed, 1, Rapier, hero), F, AbilityFixtures.Guarded);
        var miss = Strike(Miss(SeedWhere(Miss, Strike, Missed)));
        Assert.True(Missed(miss));
        Assert.Empty(miss.Events.OfType<EffectApplied>());
    }

    [Fact]
    public void An_act_attack_opener_starts_the_fight_and_hits()
    {
        GameState Make(ulong seed) => Give(Scene(R, seed, 1, Dagger, calm: true), F, AbilityFixtures.Exposed);
        var s = Make(SeedWhere(Make, x => Use(R, x, H, F), PlainHit));
        Assert.Null(s.Combat);

        var r = Use(R, s, H, F);
        Assert.True(PlainHit(r));
        var types = Types(r).ToList();
        int started = types.IndexOf(typeof(CombatStarted));
        int declared = types.IndexOf(typeof(AttackDeclared));
        int rolled = types.IndexOf(typeof(AttackRolled));
        int damage = types.IndexOf(typeof(DamageRolled));
        int turn = types.IndexOf(typeof(TurnStarted));
        Assert.True(started >= 0 && started < declared && declared < rolled && rolled < damage && damage < turn);
        Assert.Equal(1, Assert.IsType<TurnStarted>(r.Events[turn]).Round);
    }

    [Fact]
    public void An_act_attack_opener_spends_the_round_1_action()
    {
        // Ruling 5 (M1-11): the opener is charged to the striker's round-1 turn, so at the default counts (one attack
        // per action, one action per turn) that turn has no attack left.
        var s = Scene(R, 7, 1, Dagger, foe: ToughFoe(2, 1, 0), calm: true);
        var t = Ok(R, s, Command(H, F)).State;
        while (t.Combat!.CurrentUnit != H)
        {
            t = Ok(R, t, new EndTurnCommand(t.Combat.CurrentUnit)).State;
        }

        Assert.Equal(1, t.Combat.Round);
        Assert.Equal(1, t.FindUnit(H)!.Budget.ActionsUsed);
        AssertRefused(R, t, Command(H, F), CommandError.NoActionLeft);
    }

    [Fact]
    public void Null_and_explicit_melee_replay_identically()
    {
        var s = Give(Scene(R, 7, 1, Rapier, Hero(1, 0, 0, dex: 3)), H, KeenId);
        string plain = new CommandLog(7, [Command(H, F), new EndTurnCommand(H)]).Save();
        string melee = new CommandLog(7, [Command(H, F, AttackMode.Melee), new EndTurnCommand(H)]).Save();
        Assert.DoesNotContain("attackMode", plain);
        Assert.Contains("\"attackMode\":\"melee\"", melee);

        var a = Replay.Run(s, CommandLog.Load(plain).Commands, R);
        var b = Replay.Run(s, CommandLog.Load(melee).Commands, R);
        Assert.Equal(StateDigest.Of(a), StateDigest.Of(b));
        Assert.NotEqual(StateDigest.Of(s), StateDigest.Of(a));
    }

    // --- Minimum damage (W 21.2 test 2's resolution half; WA-46) ---

    [Fact]
    public void An_Exploit_hit_deals_at_least_2()
    {
        // Strength -3 puts -3 on part 0, so part 0 may roll 0 or less; each part deals at least 1.
        bool low = false;
        int hits = 0;
        for (ulong seed = 0; seed < 64; seed++)
        {
            var s = Give(Give(Scene(R, seed, 1, Dagger, Hero(1, 0, 0, -3, 3)), F, AbilityFixtures.Exposed), H, KeenId);
            var r = Use(R, s, H, F);
            Assert.Equal(CommandError.None, r.Error);
            if (!Rolled(r).Hit)
            {
                continue;
            }

            hits++;
            Assert.Equal(1, r.Events.OfType<ExploitApplied>().Single().Dice);
            Assert.True(r.Events.OfType<DamageDealt>().Single().Total >= 2);
            low |= r.Events.OfType<DamageRolled>().Single().Roll.Parts[0].Raw <= 0;
        }

        Assert.True(hits > 0);
        Assert.True(low, "No hitting seed rolled part 0 at 0 or less.");
    }

    [Fact]
    public void A_crit_doubles_dice_not_flats()
    {
        GameState Make(ulong seed) =>
            Give(Give(Scene(R, seed, 1, Dagger, Hero(1, 0, 0, -1, 3), ToughFoe(2, 1, 0)), F, AbilityFixtures.Exposed), H, KeenId);
        var s = Make(SeedWhere(Make, x => Use(R, x, H, F), r => r.Ok && Rolled(r).Crit));
        var r = Use(R, s, H, F);

        Assert.True(Rolled(r).Crit);
        var exploit = r.Events.OfType<ExploitApplied>().Single();
        var parts = r.Events.OfType<DamageRolled>().Single().Roll.Parts;
        Assert.Equal(2, parts[0].Faces.Length);
        Assert.Equal(parts[0].Faces.Sum() - 1, parts[0].Raw);
        Assert.Equal(2 * exploit.Dice, parts[1].Faces.Length);
    }

    [Fact]
    public void A_dagger_rolling_1_at_Str_minus_1_deals_1()
    {
        GameState Make(ulong seed) => Give(Scene(R, seed, 1, Dagger, Hero(1, 0, 0, -1, 3)), F, AbilityFixtures.Exposed);
        static bool One(StepResult r) =>
            PlainHit(r) && r.Events.OfType<DamageRolled>().Single().Roll.Parts[0].Faces.SequenceEqual([1]);
        var s = Make(SeedWhere(Make, x => Use(R, x, H, F), One));
        var r = Use(R, s, H, F);

        Assert.True(One(r));
        Assert.Equal(RollMode.Normal, r.Events.OfType<AttackDeclared>().Single().RollMode);
        Assert.Single(r.Events.OfType<DamageRolled>().Single().Roll.Parts);
        Assert.Equal(1, r.Events.OfType<DamageDealt>().Single().Total);
    }

    [Theory]
    [InlineData(5, 2)]
    [InlineData(9, 3)]
    public void Level_5_and_9_units_attack(int level, int dice)
    {
        GameState Make(ulong seed) =>
            Give(Give(Scene(R, seed, 1, Rapier, Hero(1, 0, 0, dex: 3, level: level), ToughFoe(2, 1, 0)), F, AbilityFixtures.Exposed), H, KeenId);
        var s = Make(SeedWhere(Make, x => Use(R, x, H, F), PlainHit));
        var r = Use(R, s, H, F);

        Assert.True(PlainHit(r));
        Assert.Equal(new ExploitApplied(H, dice, 8, false), r.Events.OfType<ExploitApplied>().Single());
    }
}
