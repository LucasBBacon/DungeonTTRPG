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
/// M1-16d-1 Task 3 (lead's calls 5 and 6; owner answers 9 and 15; W 8 :1012-1026, W 9.5): the opportunity-attack weapon
/// pick, <see cref="WeaponAttack.OpportunityWeapon"/>. A hero tries its main hand, its off hand, the haft, an improvised
/// blow, then the unarmed strike; a monster its first reaching profile, then the haft, then the punch. Every step needs an
/// error-free <see cref="WeaponAttack.Source"/>. The holder (1) stands alone at (0,0); the pick reads no target.
/// </summary>
public class OpportunityWeaponTests
{
    private static readonly UnitId H = new(1);

    private const string Longsword = "item.weapon.longsword";
    private const string Pike = "item.weapon.pike";
    private const string Longbow = "item.weapon.longbow";
    private const string Sling = "item.weapon.sling";
    private const string Dagger = "item.weapon.dagger";
    private const string MonsterPikeId = "test.monster.pike";

    private static readonly GridMap Open = GridMap.Parse(".......", ".......", ".......");

    /// <summary>The pike soldier's at-will attack (owner answer 15): <c>weaponAttack</c>, declaring Strength.</summary>
    private static readonly AbilityDefinition MonsterPike = MonsterStrike with { Id = MonsterPikeId };

    private static readonly RulesContext R = RulesWith([AbilityFixtures.Opportunity(), MonsterPike, NaturalBite]);

    // As HaftlessPikeRules, with the OA record and the pike soldier's attack.
    private static RulesContext HaftlessR(params (string File, Func<string, string> Edit)[] edits) =>
        HaftlessPikeRulesWith([AbilityFixtures.Opportunity(), MonsterPike], edits);

    private static ItemDefinition Item(RulesContext rules, string id) =>
        rules.FindItem(id) ?? throw new ArgumentException($"No item {id}.", nameof(id));

    private static GameState Alone(Unit unit) => GameState.Create(Open, [unit], 7);

    // The hero at (0,0), main and off as given.
    private static GameState Armed(RulesContext rules, string? main, string? off = null) =>
        Arm(rules, Alone(Hero(1, 0, 0)), H, main, off);

    // An enemy at (0,0) holding `abilities` (sorted here) and nothing else.
    private static GameState Monster(params string[] abilities) =>
        Alone(Foe(1, 0, 0) with { Abilities = [.. abilities.Order(StringComparer.Ordinal)] });

    private static (string Id, AttackMode Mode)? Pick(RulesContext rules, GameState s, int distance) =>
        WeaponAttack.OpportunityWeapon(rules, s, H, distance) is { } w ? (w.Ability.Id, w.Mode) : null;

    private static AttackSource SourceOf(RulesContext rules, GameState s, int distance)
    {
        var w = WeaponAttack.OpportunityWeapon(rules, s, H, distance)!.Value;
        var (error, source) = WeaponAttack.Source(rules, s, H, w.Ability, w.Mode, distance, loading: false);
        Assert.Equal(CommandError.None, error);
        return source!;
    }

    // --- A hero (lead's call 5) ---

    [Fact]
    public void A_longsword_picks_the_main_hand()
    {
        var s = Armed(R, Longsword);
        Assert.Equal((Attack, AttackMode.Melee), Pick(R, s, 1));
        Assert.Null(Pick(R, s, 2));
        Assert.Null(Pick(R, s, 3));

        // Past its reach Source refuses OutOfRange (not null), and the pick still rejects it.
        Assert.Equal(CommandError.OutOfRange, WeaponAttack.Source(R, s, H, R.Ability(Attack), AttackMode.Melee, 3, loading: false).Error);
    }

    [Fact]
    public void A_pike_picks_reach_at_2_and_the_haft_at_1()
    {
        var s = Armed(R, Pike);
        Assert.Equal((Attack, AttackMode.Melee), Pick(R, s, 2));
        Assert.Equal(AttackKind.Reach, SourceOf(R, s, 2).Kind);

        Assert.Equal((Attack, AttackMode.Melee), Pick(R, s, 1));
        var haft = SourceOf(R, s, 1);
        Assert.Equal(AttackKind.Improvised, haft.Kind);
        Assert.True(haft.Haft);

        Assert.Null(Pick(R, s, 3));
    }

    [Fact]
    public void A_haftless_pike_picks_an_improvised_blow_at_1()
    {
        var rules = HaftlessPikeRules();
        var s = Armed(rules, Pike);
        Assert.Equal((Attack, AttackMode.Improvised), Pick(rules, s, 1));
        Assert.Equal((Attack, AttackMode.Melee), Pick(rules, s, 2));

        // The control: the melee input at 1 is TooClose without the haft.
        Assert.Equal(CommandError.TooClose, WeaponAttack.Source(rules, s, H, rules.Ability(Attack), AttackMode.Melee, 1, loading: false).Error);
    }

    [Fact]
    public void A_sling_and_a_dagger_pick_the_off_hand()
    {
        var s = Armed(R, Sling, Dagger);
        Assert.Equal((WeaponAttack.OffHandAbility, AttackMode.Melee), Pick(R, s, 1));

        // The control: the main hand's melee input is a launcher shot, error-free but not a melee or reach kind.
        var (error, source) = WeaponAttack.Source(R, s, H, R.Ability(Attack), AttackMode.Melee, 1, loading: false);
        Assert.Equal((CommandError.None, AttackKind.Launcher), (error, source!.Kind));
    }

    [Fact]
    public void A_longbow_alone_picks_an_improvised_blow()
    {
        var s = Armed(R, Longbow);
        Assert.Equal((Attack, AttackMode.Improvised), Pick(R, s, 1));
        Assert.Null(Pick(R, s, 2));

        // Untrained, the same: training only carries penalties (W 10.1; W 9.5).
        var untrained = R.WithUntrainedUnits([H]);
        Assert.Equal((Attack, AttackMode.Improvised), Pick(untrained, s, 1));
        Assert.Null(Pick(untrained, s, 2));
    }

    [Fact]
    public void An_empty_hand_picks_the_unarmed_strike()
    {
        // focus bash (W 14) and shield bash (W 17.9) not built: a focus or shield holder falls to the unarmed strike until
        // M1-17 (shield) / M2 (foci).
        foreach (var s in new[] { Armed(R, null), Armed(R, null, ItemFixtures.Shield), Armed(R, Wand.Id) })
        {
            Assert.Equal((Attack, AttackMode.Unarmed), Pick(R, s, 1));
            Assert.Null(Pick(R, s, 2));
            Assert.Equal(AttackKind.Unarmed, SourceOf(R, s, 1).Kind);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    public void Outside_1_to_reachMax_there_is_no_pick(int distance)
    {
        Assert.Equal(3, R.Weapons.ReachMax);
        Assert.Null(Pick(R, Armed(R, Pike), distance));
        Assert.Null(Pick(R, Armed(R, null), distance));
    }

    // --- A monster (lead's calls 5 and 6; owner answer 15) ---

    [Fact]
    public void A_monster_picks_its_first_reaching_profile()
    {
        // An item pike profile: reach at 2.
        var pike = R.WithMonsterProfiles([new MonsterAttackProfile(H, MonsterPikeId, 0, Item(R, Pike), false, null)]);
        var s = Monster(MonsterPikeId, AbilityFixtures.OpportunityAttack);
        Assert.Equal((MonsterPikeId, AttackMode.Melee), Pick(pike, s, 2));
        Assert.Equal(AttackKind.Reach, SourceOf(pike, s, 2).Kind);

        // A natural reach-2 profile: its melee at 1 and its reach at 2, never 3.
        var bite = R.WithMonsterProfiles([new MonsterAttackProfile(H, NaturalBite.Id, 0, null, false, new NaturalAttack(DamageType.Piercing, 2))]);
        var b = Monster(NaturalBite.Id);
        Assert.Equal((NaturalBite.Id, AttackMode.Melee), Pick(bite, b, 1));
        Assert.Equal(AttackKind.Melee, SourceOf(bite, b, 1).Kind);
        Assert.Equal((NaturalBite.Id, AttackMode.Melee), Pick(bite, b, 2));
        Assert.Equal(AttackKind.Reach, SourceOf(bite, b, 2).Kind);
        Assert.Null(Pick(bite, b, 3));

        // Two profiles, walked in ordinal order: the reach-1 bite first at 1, the pike at 2 (the bite does not reach).
        // The leaveZone record the monster holds is skipped: it has no profile and is a reaction. A weaponAttack leaveZone
        // record (which could hold a profile) is refused by the content checks until Task 5, so that row carries there.
        var both = R.WithMonsterProfiles(
        [
            new MonsterAttackProfile(H, NaturalBite.Id, 0, null, false, new NaturalAttack(DamageType.Piercing, 1)),
            new MonsterAttackProfile(H, MonsterPikeId, 0, Item(R, Pike), false, null),
        ]);
        var m = Monster(AbilityFixtures.OpportunityAttack, NaturalBite.Id, MonsterPikeId);
        Assert.Equal((NaturalBite.Id, AttackMode.Melee), Pick(both, m, 1));
        Assert.Equal((MonsterPikeId, AttackMode.Melee), Pick(both, m, 2));
        Assert.Null(Pick(both, m, 3));
    }

    [Fact]
    public void A_monster_pike_profile_picks_the_haft_at_1()
    {
        var rules = R.WithMonsterProfiles([new MonsterAttackProfile(H, MonsterPikeId, 0, Item(R, Pike), false, null)]);
        var s = Monster(MonsterPikeId, AbilityFixtures.OpportunityAttack);

        Assert.Equal((MonsterPikeId, AttackMode.Melee), Pick(rules, s, 1));
        var haft = SourceOf(rules, s, 1);
        Assert.Equal((AttackKind.Improvised, true), (haft.Kind, haft.Haft));
        Assert.Equal(Weapons.Improvised(rules, Item(rules, Pike)).Dice[0], haft.Die);
        Assert.Equal(DamageType.Bludgeoning, haft.Type);
        Assert.Equal(new WeaponDice(1, 6), haft.Die);
        Assert.NotNull(haft.Profile);

        Assert.Equal((MonsterPikeId, AttackMode.Melee), Pick(rules, s, 2));
        Assert.Equal(AttackKind.Reach, SourceOf(rules, s, 2).Kind);
        Assert.Null(Pick(rules, s, 3));
    }

    [Fact]
    public void A_haftless_monster_pike_profile_picks_the_unarmed_strike_at_1()
    {
        var bare = HaftlessR();
        var rules = bare.WithMonsterProfiles([new MonsterAttackProfile(H, MonsterPikeId, 0, Item(bare, Pike), false, null)]);
        var s = Monster(MonsterPikeId, AbilityFixtures.OpportunityAttack);
        Assert.Equal(CommandError.TooClose, WeaponAttack.Source(rules, s, H, rules.Ability(MonsterPikeId), AttackMode.Melee, 1).Error);
        Assert.Equal((Attack, AttackMode.Unarmed), Pick(rules, s, 1));
        Assert.Equal((MonsterPikeId, AttackMode.Melee), Pick(rules, s, 2));
    }

    [Fact]
    public void A_launcher_only_monster_picks_the_unarmed_strike_at_1()
    {
        var rules = R.WithMonsterProfiles([new MonsterAttackProfile(H, MonsterPikeId, 0, Item(R, Longbow), false, null)]);
        var s = Monster(MonsterPikeId);
        Assert.Equal(AttackKind.Launcher, WeaponAttack.Source(rules, s, H, rules.Ability(MonsterPikeId), AttackMode.Melee, 1).Source!.Kind);
        Assert.Equal((Attack, AttackMode.Unarmed), Pick(rules, s, 1));
        Assert.Null(Pick(rules, s, 2));
    }

    [Fact]
    public void A_monster_whose_profile_is_act_attack_punches_at_1()
    {
        // act.attack declaring Strength, so an item profile may key to it (RulesContext.WithMonsterProfiles); the pike
        // family haftless. Ready's profile branch accepts the unarmed input on act.attack, and Source builds the unarmed row.
        const string Plain = "{\"id\": \"act.attack\", \"kind\": \"atWill\", \"cost\": \"attack\", \"target\": {\"shape\": \"single\"}, \"weaponAttack\": true, \"combatOnly\": true}";
        var bare = HaftlessR(("abilities/abilities.json", t =>
        {
            Assert.Contains(Plain, t, StringComparison.Ordinal);
            return t.Replace(Plain, Plain.Replace("\"weaponAttack\": true", "\"weaponAttack\": true, \"ability\": \"strength\"", StringComparison.Ordinal), StringComparison.Ordinal);
        }));
        var rules = bare.WithMonsterProfiles([new MonsterAttackProfile(H, Attack, 0, Item(bare, Pike), false, null)]);
        var s = Monster(Attack);

        Assert.Equal((Attack, AttackMode.Unarmed), Pick(rules, s, 1));
        var punch = SourceOf(rules, s, 1);
        Assert.Equal((AttackKind.Unarmed, (MonsterAttackProfile?)null), (punch.Kind, punch.Profile));
        Assert.Equal((Attack, AttackMode.Melee), Pick(rules, s, 2));

        // Another ability's profile still refuses the unarmed input.
        Assert.Equal(CommandError.InvalidOption, WeaponAttack.Ready(R.WithMonsterProfiles(
            [new MonsterAttackProfile(H, MonsterPikeId, 0, Item(R, Pike), false, null)]), Monster(MonsterPikeId), H, R.Ability(MonsterPikeId), AttackMode.Unarmed));
    }

    // --- Determinism ---

    [Fact]
    public void The_pick_draws_nothing()
    {
        var s = Armed(R, Pike);
        var rng = s.Rng;
        var digest = StateDigest.Of(s);
        for (int d = 0; d <= 4; d++)
        {
            _ = WeaponAttack.OpportunityWeapon(R, s, H, d);
        }

        Assert.Same(rng, s.Rng);
        Assert.Equal(digest, StateDigest.Of(s));
    }
}
