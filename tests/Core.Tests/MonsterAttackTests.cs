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
/// M1-16b-2 Task 18 (ruling 1, WA-14, lead's call 13; plan calls 1 and 25): the monster-attack profile seam,
/// <see cref="RulesContext.WithMonsterProfiles"/>, and <c>natural.*</c> attacks. A profile is keyed on (unit, ability),
/// never on faction. Its attack rolls one die (<see cref="MonsterWeapons.Die"/> or <see cref="MonsterWeapons.NaturalDie"/>)
/// with the profile's flat and no ability term; a <c>natural.*</c> attack is trained and never takes Exploit. The monster
/// (1) stands at (0,0) and attacks the exposed hero (2) at (distance, 0), in a fight, on the monster's turn.
/// </summary>
public class MonsterAttackTests
{
    private static readonly UnitId M = new(1);
    private static readonly UnitId T = new(2);

    private const string Greatsword = "item.weapon.greatsword";
    private const string Greataxe = "item.weapon.greataxe";
    private const string Longsword = "item.weapon.longsword";
    private const string Dagger = "item.weapon.dagger";
    private const string Pike = "item.weapon.pike";
    private const string LightCrossbow = "item.weapon.light_crossbow";

    private static readonly GridMap Open = GridMap.Parse(
        "........",
        "........",
        "........");

    /// <summary>The four monster records and the shield ward, on the weapon fixture rules; no profile yet.</summary>
    private static readonly RulesContext Base = RulesWith(
        [MonsterStrike, MonsterShot, NaturalBite, NaturalDexBite, AbilityFixtures.Reaction(AbilityFixtures.ShieldWard, ReactionTrigger.AttackRoll, null)]);

    private static readonly ImmutableArray<string> MonsterIds =
        [.. new[] { MonsterStrike.Id, MonsterShot.Id, NaturalBite.Id, NaturalDexBite.Id }.Order(StringComparer.Ordinal)];

    private static ItemDefinition Item(string id) => Base.FindItem(id) ?? throw new ArgumentException($"No item {id}.", nameof(id));

    private static MonsterAttackProfile ItemProfile(AbilityDefinition ability, string item, int flat = 0, bool offHandEmpty = false, int unit = 1) =>
        new(new UnitId(unit), ability.Id, flat, Item(item), offHandEmpty, null);

    private static MonsterAttackProfile NaturalProfile(AbilityDefinition ability, int reach = 1, int flat = 0, int unit = 1) =>
        new(new UnitId(unit), ability.Id, flat, null, false, new NaturalAttack(DamageType.Piercing, reach));

    private static RulesContext With(params MonsterAttackProfile[] profiles) => Base.WithMonsterProfiles([.. profiles]);

    // The monster: an enemy at (0,0) of `level` and `rank`, Strength `str` and Dexterity `dex`, holding the four records.
    private static Unit Monster(int level, UnitRank rank = UnitRank.Standard, int str = 0, int dex = 0) =>
        Foe(1, 0, 0) with
        {
            Rank = rank,
            Stats = Fixtures.EnemyStats with { Level = level, Abilities = new Abilities(str, dex, 0, 0, 0, 0) },
            Abilities = MonsterIds,
        };

    // The monster and the exposed hero at (distance, 0) in a fight, the monster's turn; the monster keen when asked.
    private static GameState Scene(Unit monster, int distance = 1, ulong seed = 7, bool keen = false, Unit? target = null)
    {
        var s = GameState.Create(Open, [monster, target ?? Hero(2, distance, 0)], seed);
        s = Give(s, T, AbilityFixtures.Exposed);
        if (keen)
        {
            s = Give(s, M, KeenId);
        }

        return InFight(s, M, T);
    }

    private static AttackPlan PlanOf(RulesContext rules, GameState s, AbilityDefinition ability) =>
        WeaponAttack.Plan(rules, s, M, rules.Ability(ability.Id), AttackMode.Melee, T);

    private static UseAbilityCommand Strike(AbilityDefinition ability, UnitId user, UnitId target, AttackMode? mode = null) =>
        new(user, ability.Id, new UnitsTarget([target]), mode);

    // The first seeded scene on which the monster's attack is a plain hit, and that step.
    private static StepResult Hit(RulesContext rules, Func<ulong, GameState> make, AbilityDefinition ability)
    {
        StepResult Act(GameState s) => Engine.Apply(s, Strike(ability, M, T), rules);
        ulong seed = SeedWhere(make, Act, PlainHit);
        return Act(make(seed));
    }

    // Plan part 0 is `expected`, and a resolved hit rolls the same part 0.
    private static AttackPlan AssertPart0(RulesContext rules, Func<ulong, GameState> make, AbilityDefinition ability, DamagePart expected)
    {
        var plan = PlanOf(rules, make(7), ability);
        Assert.Equal(expected, plan.Parts[0]);
        var r = Hit(rules, make, ability);
        Assert.Equal(expected, r.Events.OfType<DamageRolled>().Single().Roll.Parts[0].Part);
        return plan;
    }

    // --- The one-die rule (W 17; W 21.2 tests 15 and 25) ---

    [Theory]
    [InlineData(4, Greatsword, 2, false, DamageType.Slashing, 6)]
    [InlineData(10, Greataxe, 0, false, DamageType.Slashing, 12)]
    [InlineData(7, Longsword, 0, true, DamageType.Slashing, 10)]
    [InlineData(7, Longsword, 0, false, DamageType.Slashing, 8)]
    public void A_profile_attack_rolls_one_die_from_the_row_and_the_row_flat(
        int level, string item, int flat, bool offHandEmpty, DamageType type, int sides)
    {
        var rules = With(ItemProfile(MonsterStrike, item, flat, offHandEmpty));
        var plan = AssertPart0(rules, seed => Scene(Monster(level), seed: seed), MonsterStrike, new DamagePart(type, 1, sides, flat));
        Assert.Single(plan.Parts);
        Assert.Equal(Ability.Strength, plan.Spec.Ability);
        Assert.Null(plan.Source.Instance);
        Assert.Same(Item(item), plan.Source.Item);
    }

    [Theory]
    [InlineData(2, Longsword, 4)]
    [InlineData(4, Greataxe, 6)]
    public void A_minion_profile_steps_its_die_down(int level, string item, int sides)
    {
        var rules = With(ItemProfile(MonsterStrike, item));
        AssertPart0(rules, seed => Scene(Monster(level, UnitRank.Minion), seed: seed), MonsterStrike, new DamagePart(DamageType.Slashing, 1, sides, 0));
    }

    [Theory]
    [InlineData(0, UnitRank.Minion, 4)]
    [InlineData(2, UnitRank.Minion, 4)]
    [InlineData(5, UnitRank.Minion, 6)]
    [InlineData(5, UnitRank.Standard, 8)]
    public void Natural_bites_by_level_and_rank(int level, UnitRank rank, int sides)
    {
        var rules = With(NaturalProfile(NaturalBite));
        var plan = AssertPart0(rules, seed => Scene(Monster(level, rank), seed: seed), NaturalBite, new DamagePart(DamageType.Piercing, 1, sides, 0));
        Assert.Equal(AttackKind.Melee, plan.Source.Kind);
        Assert.True(plan.Source.Natural);
        Assert.Null(plan.Source.Item);
        Assert.Equal(Ability.Strength, plan.Spec.Ability);
    }

    [Theory]
    [InlineData(-2)]
    [InlineData(3)]
    public void Profile_damage_has_no_ability_term(int str)
    {
        var rules = With(NaturalProfile(NaturalBite, flat: 2), ItemProfile(MonsterStrike, Greatsword, flat: 1));
        AssertPart0(rules, seed => Scene(Monster(4, str: str), seed: seed), MonsterStrike, new DamagePart(DamageType.Slashing, 1, 6, 1));
        AssertPart0(rules, seed => Scene(Monster(4, str: str), seed: seed), NaturalBite, new DamagePart(DamageType.Piercing, 1, 8, 2));
    }

    // --- Exploit (W 6.3; W 21.2 test 22; owner answer 4) ---

    [Theory]
    [InlineData(1, 1)]
    [InlineData(5, 2)]
    [InlineData(9, 3)]
    public void A_Dexterity_profile_takes_Exploit_with_its_one_die(int level, int dice)
    {
        var rules = With(ItemProfile(MonsterShot, Dagger), ItemProfile(MonsterStrike, Dagger));
        GameState Make(ulong seed) => Scene(Monster(level, dex: 3), seed: seed, keen: true);

        var plan = PlanOf(rules, Make(7), MonsterShot);
        Assert.Equal(Ability.Dexterity, plan.Spec.Ability);
        Assert.Equal(RollMode.Advantage, plan.Setup.Mode);
        Assert.Equal(dice, plan.ExploitDice);
        Assert.Equal(
            [new DamagePart(DamageType.Piercing, 1, 4, 0), new DamagePart(DamageType.Piercing, dice, 4, 0)],
            plan.Parts.ToArray());

        // Once per turn: the hit spends it, and the next plan this turn takes none.
        var r = Hit(rules, Make, MonsterShot);
        Assert.Equal(plan.Parts.ToArray(), r.Events.OfType<DamageRolled>().Single().Roll.Parts.Select(p => p.Part).ToArray());
        Assert.Equal(new ExploitApplied(M, dice, 4, false), r.Events.OfType<ExploitApplied>().Single());
        Assert.Equal(0, PlanOf(rules, r.State, MonsterShot).ExploitDice);

        // A Strength profile takes none.
        var strike = PlanOf(rules, Make(7), MonsterStrike);
        Assert.Equal(Ability.Strength, strike.Spec.Ability);
        Assert.Equal(0, strike.ExploitDice);
    }

    [Fact]
    public void A_Dexterity_profile_takes_Exploit_on_its_versatile_die()
    {
        var rules = With(ItemProfile(MonsterShot, Longsword, offHandEmpty: true));
        var plan = PlanOf(rules, Scene(Monster(7, dex: 3), keen: true), MonsterShot);
        int dice = rules.Weapons.ExploitDiceAt(7);
        Assert.Equal(
            [new DamagePart(DamageType.Slashing, 1, 10, 0), new DamagePart(DamageType.Slashing, dice, 10, 0)],
            plan.Parts.ToArray());
        Assert.Equal(dice, plan.ExploitDice);
    }

    [Fact]
    public void A_natural_attack_never_takes_Exploit_even_declared_Dexterity()
    {
        // Owner answer 4: the gate tests the natural. id prefix. The natural bite is a Melee kind, rolled with Dexterity at
        // advantage with Exploit unspent, so nothing but the id gate refuses it. The control is a Dexterity item profile.
        var rules = With(NaturalProfile(NaturalDexBite), ItemProfile(MonsterShot, Dagger));
        var s = Scene(Monster(1, dex: 3), keen: true);

        var control = PlanOf(rules, s, MonsterShot);
        Assert.Equal(AttackKind.Melee, control.Source.Kind);
        Assert.Equal(1, control.ExploitDice);

        var bite = PlanOf(rules, s, NaturalDexBite);
        Assert.Equal(AttackKind.Melee, bite.Source.Kind);
        Assert.True(bite.Source.Natural);
        Assert.Equal(Ability.Dexterity, bite.Spec.Ability);
        Assert.Equal(RollMode.Advantage, bite.Setup.Mode);
        Assert.Equal(0, bite.ExploitDice);
        Assert.Equal([new DamagePart(DamageType.Piercing, 1, 4, 0)], bite.Parts.ToArray());
    }

    // --- Training (ruling 1) ---

    [Fact]
    public void Natural_attacks_count_as_trained()
    {
        var profiled = With(NaturalProfile(NaturalBite), ItemProfile(MonsterStrike, Greatsword));
        var s = Scene(Monster(4));
        Assert.True(PlanOf(profiled, s, NaturalBite).Spec.Trained);
        Assert.True(PlanOf(profiled, s, MonsterStrike).Spec.Trained);

        var untrained = profiled.WithUntrainedUnits([M]);
        Assert.True(PlanOf(untrained, s, NaturalBite).Spec.Trained);
        Assert.False(PlanOf(untrained, s, MonsterStrike).Spec.Trained);
    }

    // --- Presence, not faction (lead's call 13) ---

    [Fact]
    public void The_profile_is_keyed_on_presence_not_faction()
    {
        // A party unit with a profile attacks with the one-die rule: level 1's row die d4 under the longsword's d8.
        var plain = Hero(1, 0, 0);
        var partyMonster = plain with { Abilities = [.. plain.Abilities.Append(MonsterStrike.Id).Order(StringComparer.Ordinal)] };
        var foe = Foe(2, 1, 0);
        var rules = With(ItemProfile(MonsterStrike, Longsword, flat: 1));
        GameState Make(ulong seed) => InFight(Give(GameState.Create(Open, [partyMonster, foe], seed), T, AbilityFixtures.Exposed), M, T);
        AssertPart0(rules, Make, MonsterStrike, new DamagePart(DamageType.Slashing, 1, 4, 1));

        // An enemy without one is refused.
        var s = Scene(Monster(4));
        var bare = Base;
        AssertRefused(bare, s, Strike(MonsterStrike, M, T), CommandError.InvalidOption);
        AssertRefused(bare, s, Strike(NaturalBite, M, T), CommandError.InvalidOption);
        Assert.Equal(CommandError.InvalidOption, AbilityUse.CheckUsable(bare, s, M, NaturalBite.Id));

        // A profile for another unit does not count.
        var other = With(NaturalProfile(NaturalBite, unit: 2), ItemProfile(MonsterStrike, Longsword, unit: 2));
        AssertRefused(other, s, Strike(MonsterStrike, M, T), CommandError.InvalidOption);
        AssertRefused(other, s, Strike(NaturalBite, M, T), CommandError.InvalidOption);
    }

    [Fact]
    public void A_hero_held_weapon_attack_that_declares_an_ability_is_refused()
    {
        var plain = Hero(1, 0, 0);
        var hero = plain with { Abilities = [.. plain.Abilities.Append(MonsterShot.Id).Order(StringComparer.Ordinal)] };
        var s = InFight(Arm(Base, Give(GameState.Create(Open, [hero, Foe(2, 1, 0)], 7), T, AbilityFixtures.Exposed), M, Dagger), M, T);
        var target = new UnitsTarget([T]);

        Assert.Equal(CommandError.InvalidOption, AbilityUse.CheckUsable(Base, s, M, MonsterShot.Id));
        Assert.Equal(CommandError.InvalidOption, AbilityUse.CheckTarget(Base, s, M, MonsterShot.Id, target));
        Assert.Equal(CommandError.InvalidOption, AbilityUse.Preview(Base, s, M, MonsterShot.Id, target).Error);
        AssertRefused(Base, s, Strike(MonsterShot, M, T), CommandError.InvalidOption);

        // The control: the same hero's act.attack with the same dagger is legal.
        Assert.Equal(CommandError.None, AbilityUse.CheckTarget(Base, s, M, Attack, target));
    }

    // --- Targeting (plan call 25) ---

    [Fact]
    public void A_profile_pike_strikes_with_the_haft_at_1()
    {
        // Re-pinned in M1-16d-1 (owner answer 15; lead's call 6): at 1, inside its minReach, a profile pike makes the haft
        // strike a hero's pike makes (it was TooClose): the family's improvised die, bludgeoning, the profile kept.
        var rules = With(ItemProfile(MonsterStrike, Pike));
        var near = Scene(Monster(4), distance: 1);
        Assert.Equal(CommandError.None, AbilityUse.CheckTarget(rules, near, M, MonsterStrike.Id, new UnitsTarget([T])));
        var haft = PlanOf(rules, near, MonsterStrike);
        Assert.Equal((AttackKind.Improvised, true), (haft.Source.Kind, haft.Source.Haft));
        Assert.NotNull(haft.Source.Profile);
        Assert.Equal(new DamagePart(DamageType.Bludgeoning, 1, 6, 0), haft.Parts[0]);

        var far = Scene(Monster(4), distance: 2);
        Assert.Equal(CommandError.None, AbilityUse.CheckTarget(rules, far, M, MonsterStrike.Id, new UnitsTarget([T])));
        var plan = PlanOf(rules, far, MonsterStrike);
        Assert.Equal(AttackKind.Reach, plan.Source.Kind);
        Assert.False(plan.Source.Haft);
        Assert.Equal(new DamagePart(DamageType.Piercing, 1, 8, 0), plan.Parts[0]);
    }

    [Theory]
    [InlineData(0, UnitRank.Standard, 4)]
    [InlineData(1, UnitRank.Standard, 4)]
    [InlineData(2, UnitRank.Minion, 4)]
    [InlineData(3, UnitRank.Minion, 4)]
    [InlineData(2, UnitRank.Standard, 6)]
    [InlineData(4, UnitRank.Standard, 6)]
    [InlineData(4, UnitRank.Minion, 6)]
    public void A_profile_pike_haft_is_capped_at_the_profile_die(int level, UnitRank rank, int sides)
    {
        // M1-16d-1 final ruling (TP-1): a monster's haft die is min(the family's improvised d6, MonsterWeapons.Die for the
        // profile, minion step-down included), so the answer at 1 never out-damages the pike it replaces (W 13 :1324).
        var rules = With(ItemProfile(MonsterStrike, Pike));
        var near = Scene(Monster(level, rank), distance: 1);
        var haft = PlanOf(rules, near, MonsterStrike);
        Assert.Equal((AttackKind.Improvised, true), (haft.Source.Kind, haft.Source.Haft));
        Assert.NotNull(haft.Source.Profile);
        Assert.Equal(new DamagePart(DamageType.Bludgeoning, 1, sides, 0), haft.Parts[0]);
        Assert.True(sides <= MonsterWeapons.Die(rules.Weapons, Item(Pike).Weapon!, level, rank == UnitRank.Minion, false));
    }

    [Fact]
    public void A_haftless_profile_pike_is_TooClose_at_1()
    {
        // The TooClose pin moves to a pike family with no haftStrike (WeaponFixtures.HaftlessPikeRules).
        var bare = HaftlessPikeRulesWith([MonsterStrike, MonsterShot, NaturalBite, NaturalDexBite]);
        var rules = bare.WithMonsterProfiles([new MonsterAttackProfile(M, MonsterStrike.Id, 0, bare.FindItem(Pike)!, false, null)]);
        var near = Scene(Monster(4), distance: 1);
        Assert.Equal(CommandError.TooClose, AbilityUse.CheckTarget(rules, near, M, MonsterStrike.Id, new UnitsTarget([T])));
        AssertRefused(rules, near, Strike(MonsterStrike, M, T), CommandError.TooClose);
    }

    [Theory]
    [InlineData(AttackMode.Throw)]
    [InlineData(AttackMode.Improvised)]
    [InlineData(AttackMode.Unarmed)]
    // M1-17d-2: the profile branch refuses the bash before any held item is read (pin: passes at HEAD; control: the
    // melee input below).
    [InlineData(AttackMode.Bash)]
    public void A_profile_throws_nothing(AttackMode mode)
    {
        var rules = With(NaturalProfile(NaturalBite), ItemProfile(MonsterStrike, Dagger));
        var s = Scene(Monster(4));
        AssertRefused(rules, s, Strike(MonsterStrike, M, T, mode), CommandError.InvalidOption);
        AssertRefused(rules, s, Strike(NaturalBite, M, T, mode), CommandError.InvalidOption);

        // The control: the melee input is legal.
        Assert.Equal(CommandError.None, AbilityUse.CheckTarget(rules, s, M, MonsterStrike.Id, new UnitsTarget([T]), AttackMode.Melee));
    }

    // --- The seam's checks ---

    public static TheoryData<string> BadProfiles =>
    [
        "a negative flat",
        "both item and natural",
        "neither item nor natural",
        "natural on a non-natural id",
        "an item on a natural id",
        "an unsorted list",
        "unsorted by unit",
        "a duplicate (unit, ability)",
        "an unknown ability",
        "a non-weaponAttack ability",
        "an item profile on act.attack",
        "a non-weapon item",
        "natural reach 0",
        "natural reach 4",
    ];

    [Theory]
    [MemberData(nameof(BadProfiles))]
    public void WithMonsterProfiles_refuses_bad_profiles(string name)
    {
        var u = new UnitId(1);
        var bite = new NaturalAttack(DamageType.Piercing, 1);
        var sword = Item(Longsword);
        Func<ImmutableArray<MonsterAttackProfile>> make = name switch
        {
            "a negative flat" => () => [new(u, MonsterStrike.Id, -1, sword, false, null)],
            "both item and natural" => () => [new(u, NaturalBite.Id, 0, sword, false, bite)],
            "neither item nor natural" => () => [new(u, MonsterStrike.Id, 0, null, false, null)],
            "natural on a non-natural id" => () => [new(u, MonsterStrike.Id, 0, null, false, bite)],
            "an item on a natural id" => () => [new(u, NaturalDexBite.Id, 0, sword, false, null)],
            "an unsorted list" => () => [ItemProfile(MonsterStrike, Longsword), ItemProfile(MonsterShot, Longsword)],
            "unsorted by unit" => () => [ItemProfile(MonsterShot, Longsword, unit: 2), ItemProfile(MonsterStrike, Longsword, unit: 1)],
            "a duplicate (unit, ability)" => () => [ItemProfile(MonsterStrike, Longsword), ItemProfile(MonsterStrike, Dagger)],
            "an unknown ability" => () => [new(u, "test.monster.none", 0, sword, false, null)],
            "a non-weaponAttack ability" => () => [new(u, "act.shove", 0, sword, false, null)],
            "an item profile on act.attack" => () => [new(u, Attack, 0, sword, false, null)],
            "a non-weapon item" => () => [new(u, MonsterStrike.Id, 0, Item(ItemFixtures.Shield), false, null)],
            "natural reach 0" => () => [new(u, NaturalBite.Id, 0, null, false, bite with { Reach = 0 })],
            "natural reach 4" => () => [new(u, NaturalBite.Id, 0, null, false, bite with { Reach = 4 })],
            _ => throw new ArgumentOutOfRangeException(nameof(name)),
        };

        Assert.Throws<ArgumentException>(() => Base.WithMonsterProfiles(make()));
    }

    [Fact]
    public void WithMonsterProfiles_accepts_a_sorted_list_and_finds_each_profile()
    {
        // The edges of the bounds: flat 0, reach 1 and reach 3; two units, each ability-sorted.
        var a = NaturalProfile(NaturalBite, reach: 3);
        var b = ItemProfile(MonsterStrike, Longsword);
        var c = NaturalProfile(NaturalBite, reach: 1, unit: 2);
        var rules = Base.WithMonsterProfiles([a, b, c]);
        Assert.Equal([a, b, c], rules.MonsterProfiles.ToArray());
        Assert.Same(b, rules.MonsterProfile(M, MonsterStrike.Id));
        Assert.Same(c, rules.MonsterProfile(T, NaturalBite.Id));
        Assert.Null(rules.MonsterProfile(T, MonsterStrike.Id));
        Assert.Empty(Base.MonsterProfiles);
        Assert.Empty(Base.WithMonsterProfiles(default).MonsterProfiles);
    }

    // --- Launchers (W 6.5, W 9.2; W 21.2 test 4) ---

    [Fact]
    public void A_Dexterity_crossbow_profile_takes_Precision()
    {
        var off = With(ItemProfile(MonsterShot, LightCrossbow, flat: 1));
        var on = off.WithWeaponsTuning(off.Weapons with { PrecisionEnabled = true });
        Assert.Equal(1, on.Weapons.PrecisionAt(1));
        GameState Make(ulong seed) => Scene(Monster(1, dex: 3), distance: 3, seed: seed);

        var plan = AssertPart0(on, Make, MonsterShot, new DamagePart(DamageType.Piercing, 1, 4, 2));
        Assert.Equal(AttackKind.Launcher, plan.Source.Kind);
        AssertPart0(off, Make, MonsterShot, new DamagePart(DamageType.Piercing, 1, 4, 1));
    }

    [Fact]
    public void A_crossbow_profile_shooting_in_melee_has_disadvantage()
    {
        var rules = With(ItemProfile(MonsterShot, LightCrossbow));
        var s = Scene(Monster(1, dex: 3));
        var plan = PlanOf(rules, s, MonsterShot);
        Assert.Equal(AttackKind.Launcher, plan.Source.Kind);
        Assert.True(plan.RangedInMelee);
        Assert.Equal(RollMode.Disadvantage, plan.Setup.Mode);
        Assert.Null(WeaponAttack.LoadingInstance(rules, s, M, rules.Ability(MonsterShot.Id), AttackMode.Melee));

        var r = Engine.Apply(s, Strike(MonsterShot, M, T), rules);
        Assert.True(r.Ok, r.Error.ToString());
        var declared = r.Events.OfType<AttackDeclared>().Single();
        Assert.Equal(AttackKind.Launcher, declared.AttackMode);
        Assert.Equal(RollMode.Disadvantage, declared.RollMode);
        Assert.Equal(LightCrossbow, declared.Weapon);
    }

    [Fact]
    public void A_profile_attack_holds_no_instance_and_no_Loading()
    {
        // A party unit holding a light crossbow, with a crossbow profile: the profile names no instance, so its shots are
        // never Loading-limited (plan call 25), and two shots fit one action of two attacks.
        var plain = Hero(1, 0, 0, dex: 3);
        var shooter = plain with { Abilities = [.. plain.Abilities.Append(MonsterShot.Id).Order(StringComparer.Ordinal)] };
        var rules = With(ItemProfile(MonsterShot, LightCrossbow)).WithAttacksPerAction(2);
        var s = InFight(Arm(rules, GameState.Create(Open, [shooter, ToughFoe(2, 3, 0)], 7), M, LightCrossbow), M, T);

        Assert.Null(WeaponAttack.LoadingInstance(rules, s, M, rules.Ability(MonsterShot.Id), AttackMode.Melee));
        Assert.Null(PlanOf(rules, s, MonsterShot).Source.Instance);
        var first = Engine.Apply(s, Strike(MonsterShot, M, T), rules);
        Assert.True(first.Ok, first.Error.ToString());
        Assert.Null(first.State.FindUnit(M)!.Budget.ActionWeapon);
        var second = Engine.Apply(first.State, Strike(MonsterShot, M, T), rules);
        Assert.True(second.Ok, second.Error.ToString());

        // The control: the same unit's act.attack shot with the crossbow is Loading-limited.
        var shot = Engine.Apply(s, Command(M, T), rules);
        Assert.True(shot.Ok, shot.Error.ToString());
        Assert.Equal(CommandError.LoadingSpent, Engine.Apply(shot.State, Command(M, T), rules).Error);
    }

    [Fact]
    public void A_natural_attack_kind_follows_the_distance()
    {
        var rules = With(NaturalProfile(NaturalBite, reach: 2));
        var bite = rules.Ability(NaturalBite.Id);
        foreach (var (distance, kind) in new[] { (1, AttackKind.Melee), (2, AttackKind.Reach) })
        {
            var s = Scene(Monster(5), distance: distance);
            var (error, source) = WeaponAttack.Source(rules, s, M, bite, AttackMode.Melee, distance);
            Assert.Equal(CommandError.None, error);
            Assert.Equal(kind, source!.Kind);
            Assert.Null(source.Item);
            Assert.Null(source.Instance);
            Assert.True(source.Natural);
            Assert.Equal(new WeaponDice(1, 8), source.Die);
            Assert.Equal((1, 2), (source.MinRange, source.MaxRange));

            var r = Hit(rules, seed => Scene(Monster(5), distance: distance, seed: seed), NaturalBite);
            var declared = r.Events.OfType<AttackDeclared>().Single();
            Assert.Equal(kind, declared.AttackMode);
            Assert.Null(declared.Weapon);
        }

        Assert.Equal(CommandError.OutOfRange, AbilityUse.CheckTarget(rules, Scene(Monster(5), distance: 3), M, NaturalBite.Id, new UnitsTarget([T])));
    }

    // --- Suspension (WA-13) ---

    [Fact]
    public void A_suspended_profile_attack_round_trips()
    {
        var rules = With(ItemProfile(MonsterStrike, Greatsword, flat: 1));
        var plain = Hero(2, 1, 0);
        var warded = plain with
        {
            Abilities = [.. plain.Abilities.Append(AbilityFixtures.ShieldWard).Order(StringComparer.Ordinal)],
            Reactions = [new ReactionSetting(AbilityFixtures.ShieldWard, ReactionMode.AskMe)],
        };
        var s = Scene(Monster(4), target: warded);

        var asked = Engine.Apply(s, Strike(MonsterStrike, M, T), rules);
        Assert.True(asked.Ok, asked.Error.ToString());
        var frame = asked.State.Resolution!;
        Assert.Null(frame.Weapon);
        Assert.Equal(Ability.Strength, frame.AttackAbility);
        Assert.Equal(AttackMode.Melee, frame.Mode);
        Assert.Equal(T, asked.State.Pending!.Unit);

        string json = Snapshot.Save(asked.State);
        var loaded = Snapshot.Load(json);
        Assert.Equal(json, Snapshot.Save(loaded));
        Assert.Equal(StateDigest.Of(asked.State), StateDigest.Of(loaded));

        foreach (bool take in new[] { false, true })
        {
            var answer = new AnswerDecisionCommand(asked.State.Pending!.Id, take ? Resolution.Take : Resolution.Decline);
            var fromOriginal = Engine.Apply(asked.State, answer, rules);
            var fromLoaded = Engine.Apply(loaded, answer, rules);
            Assert.True(fromOriginal.Ok, fromOriginal.Error.ToString());
            Assert.Equal(StateDigest.Of(fromOriginal.State), StateDigest.Of(fromLoaded.State));
            Assert.Equal(fromOriginal.Events.Select(Describe), fromLoaded.Events.Select(Describe));
            Assert.Equal(typeof(AbilityResolved), Types(fromOriginal)[^1]);
        }
    }

    private static string Describe(GameEvent e) => e is DamageRolled d
        ? $"DamageRolled {d.Target} {d.Roll.Crit} " + string.Join("; ", d.Roll.Parts.Select(p => $"{p.Part} [{string.Join(",", p.Faces)}] {p.Raw}"))
        : e.ToString();
}
