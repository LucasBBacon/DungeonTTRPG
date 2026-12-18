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

// The classes share their names with their namespaces, so name them explicitly inside this namespace.
using ConditionInsert = Dungeon.Core.Conditions.ConditionInsert;
using Conditions = Dungeon.Core.Conditions.Conditions;
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// M1-16d-1 Task 3 (lead's calls 5 and 6; owner answers 9 and 15; W 8 :1012-1026, W 9.5): the opportunity-attack weapon
/// pick, <see cref="WeaponAttack.OpportunityWeapon"/>. A hero tries its main hand, its off hand, the haft, the shield bash
/// when shield-trained (M1-17d-2, owner answer Q6 (b)), an improvised blow, then the unarmed strike; a monster its first
/// reaching profile, then the haft, then the punch. Every step needs an error-free <see cref="WeaponAttack.Source"/>. The
/// holder (1) stands alone at (0,0); the pick reads no target.
/// </summary>
public class OpportunityWeaponTests
{
    private static readonly UnitId H = new(1);

    private const string Longsword = "item.weapon.longsword";
    private const string Pike = "item.weapon.pike";
    private const string Longbow = "item.weapon.longbow";
    private const string Sling = "item.weapon.sling";
    private const string Dagger = "item.weapon.dagger";
    private const string DoorwardensPike = "item.weapon.doorwardens_pike";

    private static readonly GridMap Open = GridMap.Parse(".......", ".......", ".......");

    private static readonly RulesContext R = RulesWith([AbilityFixtures.Opportunity(), MonsterPike, NaturalBite]);

    // As HaftlessPikeRules, with the OA record and the pike soldier's attack.
    private static RulesContext HaftlessR(params (string File, Func<string, string> Edit)[] edits) =>
        HaftlessPikeRulesWith([AbilityFixtures.Opportunity(), MonsterPike], edits);

    private static ItemDefinition Item(RulesContext rules, string id) =>
        rules.FindItem(id) ?? throw new ArgumentException($"No item {id}.", nameof(id));

    private static GameState Alone(Unit unit) => GameState.Create(Open, [unit], 7);

    // The hero at (0,0), main and off as given.
    private static GameState Armed(RulesContext rules, string? main, string? off = null, int str = 0) =>
        Arm(rules, Alone(Hero(1, 0, 0, str: str)), H, main, off);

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
    public void A_Long_Haft_pike_OAs_at_3()
    {
        // M1-16e-1 Task 7 (lead's call 17): Doorwarden's Pike reaches 3 through Weapons.Reach(rules, item). Strength 1, so
        // the heavy pike is not Strained. The reach at 3 is the positive control; null at 4 passes at HEAD.
        var s = Arm(R, Alone(Hero(1, 0, 0, str: 1)), H, DoorwardensPike);
        Assert.Equal((Attack, AttackMode.Melee), Pick(R, s, 3));
        Assert.Equal(AttackKind.Reach, SourceOf(R, s, 3).Kind);
        Assert.Equal((2, 3), (SourceOf(R, s, 3).MinRange, SourceOf(R, s, 3).MaxRange));

        Assert.Equal((Attack, AttackMode.Melee), Pick(R, s, 2));
        Assert.Equal(AttackKind.Reach, SourceOf(R, s, 2).Kind);

        Assert.Equal((Attack, AttackMode.Melee), Pick(R, s, 1));
        var haft = SourceOf(R, s, 1);
        Assert.Equal((AttackKind.Improvised, true), (haft.Kind, haft.Haft));

        Assert.Null(Pick(R, s, 4));
    }

    [Fact]
    public void Short_Grip_is_the_OA_pick_at_1()
    {
        // M1-16e-2 Task 9 (owner answer 25; lead's call 17): the main hand's melee source at 1 is the thrust, of kind Melee,
        // so step 1 of the pick takes it, as it took the haft at step 3: the pick (act.attack, Melee) is the same, its source
        // is the pike's 1d10 piercing. Strength 1, so the heavy pike is not Strained.
        var rules = SignatureFixtures.RulesWith([AbilityFixtures.Opportunity(), MonsterPike, NaturalBite]);
        var s = Arm(rules, Alone(Hero(1, 0, 0, str: 1)), H, SignatureFixtures.ShortGripPike);
        Assert.False(Weapons.IsStrained(rules, s, H, Item(rules, SignatureFixtures.ShortGripPike)));
        Assert.Equal((Attack, AttackMode.Melee), Pick(rules, s, 1));
        var thrust = SourceOf(rules, s, 1);
        Assert.Equal((AttackKind.Melee, false, true), (thrust.Kind, thrust.Haft, thrust.ShortGrip));
        Assert.Equal((1, 10, DamageType.Piercing), (thrust.Die.Count, thrust.Die.Sides, thrust.Type));

        Assert.Equal((Attack, AttackMode.Melee), Pick(rules, s, 2));
        Assert.Equal(AttackKind.Reach, SourceOf(rules, s, 2).Kind);
        Assert.Null(Pick(rules, s, 3));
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
        // The focus bash (W 14) is not built: a focus holder falls to the unarmed strike until M2. (M1-17d-2 lead's call 9:
        // the shield scene moved to A_trained_shield_picks_the_bash_at_1.)
        foreach (var s in new[] { Armed(R, null), Armed(R, Wand.Id) })
        {
            Assert.Equal((Attack, AttackMode.Unarmed), Pick(R, s, 1));
            Assert.Null(Pick(R, s, 2));
            Assert.Equal(AttackKind.Unarmed, SourceOf(R, s, 1).Kind);
        }
    }

    // --- The shield bash (M1-17d-2; owner answer Q6 (b); lead's call 9) ---

    [Theory]
    [InlineData(null)]
    [InlineData("item.test.wand")]
    public void A_trained_shield_picks_the_bash_at_1(string? main)
    {
        // A bare main hand, or a focus beside the shield.
        var s = Armed(R, main, ItemFixtures.Shield);
        Assert.Equal((Attack, AttackMode.Bash), Pick(R, s, 1));
        Assert.Equal(AttackKind.Bash, SourceOf(R, s, 1).Kind);
        Assert.Null(Pick(R, s, 2));
    }

    [Fact]
    public void A_sling_and_a_shield_pick_the_bash()
    {
        // The Q6 (b) discriminator: the bash comes before the improvised blow.
        Assert.Equal((Attack, AttackMode.Bash), Pick(R, Armed(R, Sling, ItemFixtures.Shield), 1));

        // The control: the sling alone clubs.
        Assert.Equal((Attack, AttackMode.Improvised), Pick(R, Armed(R, Sling), 1));
    }

    [Fact]
    public void An_untrained_shield_falls_through_the_bash()
    {
        var untrained = R.WithArmourTraining([new UnitArmourTraining(H, ArmourTraining.Heavy, false)]);
        Assert.Equal((Attack, AttackMode.Unarmed), Pick(untrained, Armed(untrained, null, ItemFixtures.Shield), 1));
        Assert.Equal((Attack, AttackMode.Improvised), Pick(untrained, Armed(untrained, Sling, ItemFixtures.Shield), 1));

        // The control (lead's call 9): Ready accepts an untrained bash, so the pick's own training gate does the work.
        var s = Armed(untrained, null, ItemFixtures.Shield);
        Assert.Equal(CommandError.None, WeaponAttack.Source(untrained, s, H, untrained.Ability(Attack), AttackMode.Bash, 1).Error);
    }

    [Fact]
    public void A_shield_in_set_B_does_not_bash()
    {
        var s = Arm(R, Alone(Hero(1, 0, 0)), H, null, ItemFixtures.Shield, WeaponSetId.B);
        Assert.Equal((Attack, AttackMode.Unarmed), Pick(R, s, 1));
    }

    [Fact]
    public void A_main_hand_weapon_comes_before_the_bash()
    {
        var s = Armed(R, Longsword, ItemFixtures.Shield);
        Assert.Equal((Attack, AttackMode.Melee), Pick(R, s, 1));
        Assert.Equal(AttackKind.Melee, SourceOf(R, s, 1).Kind);
    }

    [Fact]
    public void A_monster_never_picks_the_bash()
    {
        // Pin: passes at HEAD; control A_trained_shield_picks_the_bash_at_1. A profiled hero holds no profiled ability, so
        // the monster branch ends at the punch; Ready refuses its bash (the monster check).
        var profiled = R.WithMonsterProfiles([new MonsterAttackProfile(H, MonsterPikeId, 0, Item(R, Pike), false, null)]);
        var p = Armed(profiled, null, ItemFixtures.Shield);
        Assert.Equal((Attack, AttackMode.Unarmed), Pick(profiled, p, 1));
        Assert.Equal(
            CommandError.InvalidOption,
            WeaponAttack.Source(profiled, p, H, profiled.Ability(Attack), AttackMode.Bash, 1).Error);

        // A seam hero is not a monster: it reaches the bash step, Ready refuses it, and the pick falls to the punch.
        var seam = R.WithMonsterArmour([new MonsterArmour(H, null, null, Item(R, ItemFixtures.Shield))]);
        var m = Armed(seam, null, ItemFixtures.Shield);
        Assert.Equal((Attack, AttackMode.Unarmed), Pick(seam, m, 1));
        Assert.Equal(CommandError.InvalidOption, WeaponAttack.Source(seam, m, H, seam.Ability(Attack), AttackMode.Bash, 1).Error);
    }

    // The shield family overlaid to a heavy Strength class (AR 7.1), so a Strength 0 hero is Strained by the shield.
    private static readonly RulesContext HeavyShieldR = RulesWith(
        [AbilityFixtures.Opportunity(), MonsterPike, NaturalBite],
        ItemFixtures.RepositoryWith(ArmourFixtures.HeavyShieldEdit, EffectsEdit([])));

    [Fact]
    public void A_strained_trained_shield_still_bashes()
    {
        // Lead's call 9: the pick reads training only; a Strained bash still beats the fallbacks, without its Push.
        var s = Armed(HeavyShieldR, null, ItemFixtures.Shield, str: 0);
        Assert.True(Armour.IsStrainedBy(HeavyShieldR, s, H, Item(HeavyShieldR, ItemFixtures.Shield)));
        Assert.Equal((Attack, AttackMode.Bash), Pick(HeavyShieldR, s, 1));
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
        // The leaveZone record the monster holds is skipped: it has no profile and is a reaction. A profiled leaveZone
        // record is A_profiled_leaveZone_record_sorted_first_is_never_picked's.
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
    public void A_profiled_leaveZone_record_sorted_first_is_never_picked()
    {
        // M1-16d-1 Task 5 (the Task 3 carry): a leaveZone record is a weaponAttack policy carrier, so it can hold a
        // profile. A natural one needs a natural.* id, which sorts before the pike. Its reach-2 bite reaches 1 and 2 (the
        // positive control), but the walk skips reaction records: the pike's haft at 1 and its reach at 2.
        const string NaturalOa = "natural.oa";
        var rules = RulesWith([AbilityFixtures.Opportunity(NaturalOa), MonsterPike]).WithMonsterProfiles(
        [
            new MonsterAttackProfile(H, NaturalOa, 0, null, false, new NaturalAttack(DamageType.Piercing, 2)),
            new MonsterAttackProfile(H, MonsterPikeId, 0, Item(R, Pike), false, null),
        ]);
        var s = Monster(NaturalOa, MonsterPikeId);
        Assert.True(string.CompareOrdinal(NaturalOa, MonsterPikeId) < 0);
        Assert.Equal(ReactionTrigger.LeaveZone, rules.Ability(NaturalOa).Reaction!.Trigger);
        Assert.Equal(CommandError.None, WeaponAttack.Source(rules, s, H, rules.Ability(NaturalOa), AttackMode.Melee, 1).Error);
        Assert.Equal(CommandError.None, WeaponAttack.Source(rules, s, H, rules.Ability(NaturalOa), AttackMode.Melee, 2).Error);

        Assert.Equal((MonsterPikeId, AttackMode.Melee), Pick(rules, s, 1));
        Assert.Equal((AttackKind.Improvised, true), (SourceOf(rules, s, 1).Kind, SourceOf(rules, s, 1).Haft));
        Assert.Equal((MonsterPikeId, AttackMode.Melee), Pick(rules, s, 2));
        Assert.Equal(AttackKind.Reach, SourceOf(rules, s, 2).Kind);
    }

    [Fact]
    public void A_monster_pike_profile_picks_the_haft_at_1()
    {
        var rules = R.WithMonsterProfiles([new MonsterAttackProfile(H, MonsterPikeId, 0, Item(R, Pike), false, null)]);
        var s = Monster(MonsterPikeId, AbilityFixtures.OpportunityAttack);

        Assert.Equal((MonsterPikeId, AttackMode.Melee), Pick(rules, s, 1));
        var haft = SourceOf(rules, s, 1);
        Assert.Equal((AttackKind.Improvised, true), (haft.Kind, haft.Haft));
        Assert.Equal(DamageType.Bludgeoning, haft.Type);

        // The final ruling (TP-1): the family's improvised d6, capped at the level-1 profile's die (row d4).
        Assert.Equal(new WeaponDice(1, 6), Weapons.Improvised(rules, Item(rules, Pike)).Dice[0]);
        Assert.Equal(new WeaponDice(1, 4), haft.Die);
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
        foreach (var s in new[] { Armed(R, Pike), Armed(R, null, ItemFixtures.Shield) })
        {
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

    // --- M1-16d-1 Task 4: the opportunity attack is a weapon attack (lead's calls 4, 7, 19 and 21; W 7.2 rule 3, W 8) ---
    //
    // The reactor (1) holds the fixture OA (always) at (1,1); the mover (2) stands `distance` squares east and steps E out
    // of the zone on its own turn, unless a row says otherwise. Rows whose step cannot leave the zone (a pike's haft at 1:
    // every square next to the mover is still at reach 2) call Resolution.Opportunity directly, as the engine's walk does.

    private static readonly UnitId M = new(2);
    private static readonly UnitId X = new(3);

    private const string Oa = AbilityFixtures.OpportunityAttack;
    private const string Mace = "item.weapon.mace";
    private const string Rapier = "item.weapon.rapier";
    private const string Greatsword = "item.weapon.greatsword";
    private const string Greataxe = "item.weapon.greataxe";
    private const string Spear = "item.weapon.spear";
    private const string Handaxe = "item.weapon.handaxe";

    private static readonly GridMap Field = GridMap.Parse("........", "........", "........", "........");

    // The reactor armed with `main` and `off`; the mover (default a tough foe at (1 + distance, 1)) given `moverAc`; the
    // `extra` units after; a fight on the mover's turn (the reactor's when `reactorFirst`).
    private static GameState OaScene(
        RulesContext rules, ulong seed, Unit reactor, string? main, string? off = null, int distance = 1, Unit? mover = null,
        string? moverAc = AbilityFixtures.Exposed, bool reactorFirst = false, Unit[]? extra = null)
    {
        extra ??= [];
        var m = mover ?? ToughFoe(2, 1 + distance, 1);
        var s = GameState.Create(Field, [reactor, m, .. extra], seed);
        s = Arm(rules, s, H, main, off);
        s = moverAc is null ? s : Give(s, M, moverAc);
        UnitId[] rest = [.. extra.Select(u => u.Id)];
        return InFight(s, reactorFirst ? [H, M, .. rest] : [M, H, .. rest]);
    }

    // The mover's step E (or `dir`), which provokes.
    private static StepResult Leave(RulesContext rules, GameState s, Direction dir = Direction.E) => Step(rules, s, M, dir);

    // The reactor's OA on the mover, straight through Resolution.Opportunity.
    private static (ImmutableArray<GameEvent> Events, GameState Next) Struck(RulesContext rules, GameState s) =>
        Resolution.Opportunity(rules, s, H, Oa, M);

    // The first state `make` builds from a seed in 1..1999 whose events through `act` are `wanted`.
    private static GameState Seeded(
        Func<ulong, GameState> make, Func<GameState, ImmutableArray<GameEvent>> act, Func<ImmutableArray<GameEvent>, bool> wanted)
    {
        for (ulong seed = 1; seed < 2000; seed++)
        {
            var s = make(seed);
            if (wanted(act(s)))
            {
                return s;
            }
        }

        throw new InvalidOperationException("No seed gives the wanted events.");
    }

    // The reactor's first roll (the OA's) hit without a crit, or missed.
    private static bool Hit(ImmutableArray<GameEvent> events) => events.OfType<AttackRolled>().First().Result is { Hit: true, Crit: false };

    private static bool Miss(ImmutableArray<GameEvent> events) => !events.OfType<AttackRolled>().First().Result.Hit;

    private static ulong Counter(GameState s) => s.Rng.Combat.Counter;

    // The rolled bonus of the OA: the total less the kept face.
    private static long Bonus(ImmutableArray<GameEvent> events)
    {
        var result = events.OfType<AttackRolled>().First().Result;
        return result.Total - result.Roll.Kept;
    }

    private static long Proficiency(RulesContext rules, GameState s) => Effects.Number(rules, s, H, "proficiency");

    // A table-HP enemy at (1,1) on the hero block (Strength `str`), so a heavy weapon is not Strained (no disadvantage).
    private static Unit EnemyHero(int str)
    {
        var hero = Hero(1, 1, 1, str: str);
        return hero with { Faction = Faction.Enemy, Stats = hero.Stats with { HpTier = HpTier.Table, TableHp = 60 }, Hp = 60 };
    }

    private static Unit Holding(Unit unit, params string[] abilities) =>
        unit with { Abilities = [.. unit.Abilities.Concat(abilities).Order(StringComparer.Ordinal)] };

    [Fact]
    public void The_OA_is_declared_with_role_Opportunity()
    {
        var s = OaScene(R, 7, Reacting(Hero(1, 1, 1, str: 2)), Longsword);
        var r = Leave(R, s);

        Assert.Equal([typeof(OpportunityAttacked), typeof(ReactionTaken), typeof(AttackDeclared), typeof(AttackRolled)], Types(r)[..4]);
        Assert.Equal(new OpportunityAttacked(H, M, Oa), r.Events[0]);
        Assert.Equal(new ReactionTaken(H, Oa), r.Events[1]);
        Assert.Equal(
            new AttackDeclared(H, M, AttackKind.Melee, RollMode.Normal, false, Ability.Strength, Longsword, AttackRole.Opportunity),
            r.Events[2]);
    }

    [Fact]
    public void A_pike_OA_at_reach_2_hits_with_the_pike()
    {
        var s = OaScene(R, 7, Reacting(Hero(1, 1, 1, str: 2)), Pike, distance: 2);
        var d = Opportunity(Leave(R, s), H);
        Assert.Equal((AttackKind.Reach, Pike), (d.AttackMode, d.Weapon));
    }

    [Fact]
    public void A_pike_OA_at_1_is_a_haft_strike()
    {
        GameState Make(ulong seed) => OaScene(R, seed, Reacting(Hero(1, 1, 1, str: 2)), Pike);
        var s = Seeded(Make, x => Struck(R, x).Events, Hit);
        var (events, _) = Struck(R, s);

        var d = Assert.Single(events.OfType<AttackDeclared>());
        Assert.Equal((AttackKind.Improvised, Pike, AttackRole.Opportunity), (d.AttackMode, d.Weapon, d.Role));
        var die = Weapons.Improvised(R, Item(R, Pike)).Dice[0];
        Assert.Equal(new WeaponDice(1, 6), die);
        Assert.Equal(new DamagePart(DamageType.Bludgeoning, die.Count, die.Sides, 2), events.OfType<DamageRolled>().Single().Roll.Parts[0].Part);
    }

    [Fact]
    public void A_monster_pike_OA_at_1_is_a_haft_strike()
    {
        // Owner answer 15: the pike soldier (Strength 2, so not Strained) strikes with the haft at 1, bludgeoning, not
        // piercing; the profile's flat (0) is kept. The family's improvised d6 is capped at the level-1 profile's die, the
        // row d4 (final ruling TP-1).
        var rules = R.WithMonsterProfiles([new MonsterAttackProfile(H, MonsterPikeId, 0, Item(R, Pike), false, null)]);
        GameState Make(ulong seed) =>
            OaScene(rules, seed, Holding(EnemyHero(2), MonsterPikeId, Oa), null, mover: Hero(2, 2, 1));
        var s = Seeded(Make, x => Struck(rules, x).Events, Hit);
        var (events, next) = Struck(rules, s);

        var d = Assert.Single(events.OfType<AttackDeclared>());
        Assert.Equal((AttackKind.Improvised, Pike), (d.AttackMode, d.Weapon));
        var part = events.OfType<DamageRolled>().Single().Roll.Parts[0];
        Assert.Equal(new DamagePart(DamageType.Bludgeoning, 1, 4, 0), part.Part);
        Assert.Equal(DamageType.Piercing, Item(rules, Pike).Weapon!.DamageType);

        // The d20 and the haft's one die.
        Assert.Equal(2UL, Counter(next) - Counter(s));
    }

    [Fact]
    public void A_haftless_monster_pike_OA_at_1_is_an_unarmed_strike()
    {
        var bare = HaftlessR();
        var rules = bare.WithMonsterProfiles([new MonsterAttackProfile(H, MonsterPikeId, 0, Item(bare, Pike), false, null)]);
        GameState Make(ulong seed) =>
            OaScene(rules, seed, Holding(EnemyHero(2), MonsterPikeId, Oa), null, mover: Hero(2, 2, 1));
        var s = Seeded(Make, x => Struck(rules, x).Events, Hit);
        var (events, next) = Struck(rules, s);

        var d = Assert.Single(events.OfType<AttackDeclared>());
        Assert.Equal((AttackKind.Unarmed, (string?)null, Ability.Strength), (d.AttackMode, d.Weapon, d.Ability));
        long str = Effects.Number(rules, s, H, StatIds.Number(Ability.Strength));
        var part = Assert.Single(events.OfType<DamageRolled>().Single().Roll.Parts);
        Assert.Equal(new DamagePart(DamageType.Bludgeoning, 0, 0, checked((int)(1 + str))), part.Part);
        Assert.Equal(1UL, Counter(next) - Counter(s));
    }

    [Fact]
    public void A_monster_pike_OA_at_2_uses_its_profile()
    {
        var rules = R.WithMonsterProfiles([new MonsterAttackProfile(H, MonsterPikeId, 0, Item(R, Pike), false, null)]);
        GameState Make(ulong seed) =>
            OaScene(rules, seed, Holding(EnemyHero(2), MonsterPikeId, Oa), null, distance: 2, mover: Hero(2, 3, 1));
        var s = Seeded(Make, x => Leave(rules, x).Events, Hit);
        var r = Leave(rules, s);

        var d = Opportunity(r, H);
        Assert.Equal((AttackKind.Reach, Pike), (d.AttackMode, d.Weapon));
        int sides = MonsterWeapons.Die(rules.Weapons, Item(rules, Pike).Weapon!, s.FindUnit(H)!.Stats.Level, false, false);
        Assert.Equal(new DamagePart(DamageType.Piercing, 1, sides, 0), r.Events.OfType<DamageRolled>().Single().Roll.Parts[0].Part);
    }

    [Fact]
    public void An_empty_handed_OA_deals_1_plus_Strength_bludgeoning()
    {
        // Owner answer 9; lead's call 19.
        GameState Make(ulong seed) => OaScene(R, seed, Reacting(Hero(1, 1, 1, str: 2)), null);
        var s = Seeded(Make, x => Leave(R, x).Events, Hit);
        var r = Leave(R, s);

        var d = Opportunity(r, H);
        Assert.Equal((AttackKind.Unarmed, (string?)null), (d.AttackMode, d.Weapon));
        var part = Assert.Single(r.Events.OfType<DamageRolled>().Single().Roll.Parts);
        Assert.Equal(new DamagePart(DamageType.Bludgeoning, 0, 0, 3), part.Part);
        Assert.Equal(1UL, Counter(r.State) - Counter(s));
    }

    // --- Proficiency on the fallback blows (W 9.5, W 13; M1-16b ruling 3) ---

    [Fact]
    public void A_launcher_only_OA_adds_no_proficiency()
    {
        var s = OaScene(R, 7, Reacting(Hero(1, 1, 1, str: 2)), Longbow);
        Assert.True(Proficiency(R, s) > 0);
        var r = Leave(R, s);

        Assert.Equal((AttackKind.Improvised, Longbow), (Opportunity(r, H).AttackMode, Opportunity(r, H).Weapon));
        Assert.Equal(2, Bonus(r.Events));
    }

    [Fact]
    public void A_pike_haft_OA_adds_proficiency_when_trained()
    {
        var s = OaScene(R, 7, Reacting(Hero(1, 1, 1, str: 2)), Pike);
        long proficiency = Proficiency(R, s);
        Assert.True(proficiency > 0);
        var trained = Struck(R, s).Events;
        Assert.Equal(AttackKind.Improvised, trained.OfType<AttackDeclared>().Single().AttackMode);
        Assert.Equal(2 + proficiency, Bonus(trained));

        var untrained = R.WithUntrainedUnits([H]);
        Assert.Equal(2, Bonus(Struck(untrained, s).Events));
    }

    [Fact]
    public void An_unarmed_OA_adds_proficiency()
    {
        var s = OaScene(R, 7, Reacting(Hero(1, 1, 1, str: 2)), null);
        var r = Leave(R, s);
        Assert.Equal(AttackKind.Unarmed, Opportunity(r, H).AttackMode);
        Assert.Equal(2 + Proficiency(R, s), Bonus(r.Events));
    }

    // --- Verbs off on a reaction (W 7.2 rule 3; lead's call 21) ---

    [Fact]
    public void An_opportunity_attack_never_topples()
    {
        GameState Make(ulong seed) => OaScene(R, seed, Reacting(Hero(1, 1, 1, str: 2)), Mace);
        var s = Seeded(Make, x => Leave(R, x).Events, Hit);
        var r = Leave(R, s);

        Assert.Equal(Mace, Opportunity(r, H).Weapon);
        Assert.Contains(r.Events, e => e is DamageDealt { Target: var t } && t == M);
        Assert.DoesNotContain(r.Events, e => e is SaveRolled or SaveAutoFailed or VerbFired);
        Assert.False(GameState.RoundMarked(r.State, M, RoundKeys.Topple));
        Assert.False(Conditions.HoldsProne(r.State, M));
    }

    [Fact]
    public void An_opportunity_attack_never_lunges()
    {
        // The reactor (Dexterity 3, rapier) moves two squares E on its own turn to (2,1), beside the mover at (3,1), which
        // it was not beside at its turn start: Lunge's facts are met (LungeTests). Then the mover steps E away.
        var s = GameState.Create(Field, [Reacting(Hero(1, 0, 1, dex: 3)), ToughFoe(2, 3, 1)], 7);
        s = InFight(Arm(R, s, H, Rapier), H, M);
        s = Step(R, Step(R, s, H, Direction.E).State, H, Direction.E).State;

        // The control: on its own turn the reactor's attack on the mover would lunge.
        Assert.True(WeaponAttack.Plan(R, s, H, R.Ability(Attack), AttackMode.Melee, M).Lunge);

        s = Engine.Apply(s, new EndTurnCommand(H), R).State;
        Assert.Equal(M, s.Combat!.CurrentUnit);
        var r = Leave(R, s);

        var d = Opportunity(r, H);
        Assert.Equal((Rapier, false, RollMode.Normal), (d.Weapon, d.Aim, d.RollMode));
        Assert.DoesNotContain(r.Events, e => e is VerbFired);
    }

    private static readonly RulesContext AimRapier = RulesContext.Create(
        ItemFixtures.RepositoryWith(("items/items.json", t =>
        {
            const string Lunge = "\"finesse\": true, \"reach\": 1, \"verb\": \"verb.lunge\"";
            Assert.Contains(Lunge, t, StringComparison.Ordinal);

            // M1-16e-1 Task 6: a notable takes this base's block, and the edit would make its property ineligible:
            // Courtier's Rapier holds Quick Lunge, Lunge's signature, so it trades it for Converted (piercing).
            const string QuickLunge = "\"prop.quick_lunge\"";
            Assert.Contains(QuickLunge, t, StringComparison.Ordinal);
            return t.Replace(Lunge, "\"finesse\": true, \"reach\": 1, \"verb\": \"verb.aim\"", StringComparison.Ordinal)
                .Replace(QuickLunge, "\"prop.converted_piercing\"", StringComparison.Ordinal);
        })),
        pools: AbilityFixtures.PoolTable,
        abilities: [AbilityFixtures.Opportunity()],
        items: [.. ItemFixtures.All, Wand]);

    [Fact]
    public void An_opportunity_attack_never_aims()
    {
        // The rapier's verb is Aim (VerbAvailabilityTests' AimRapier). The control: on the reactor's own turn it aims.
        var own = OaScene(AimRapier, 7, Reacting(Hero(1, 1, 1, dex: 3)), Rapier, moverAc: null, reactorFirst: true);
        Assert.True(WeaponAttack.Plan(AimRapier, own, H, AimRapier.Ability(Attack), AttackMode.Melee, M).Aim);

        var r = Leave(AimRapier, OaScene(AimRapier, 7, Reacting(Hero(1, 1, 1, dex: 3)), Rapier, moverAc: null));
        var d = Opportunity(r, H);
        Assert.Equal((Rapier, false), (d.Weapon, d.Aim));
        Assert.DoesNotContain(r.Events, e => e is VerbFired);
        Assert.DoesNotContain(r.Events, e => e is ExploitApplied { ViaAim: true });
    }

    [Fact]
    public void An_off_hand_dagger_OA_raises_no_Nick()
    {
        var s = OaScene(R, 7, Reacting(Hero(1, 1, 1, dex: 3)), Sling, Dagger);
        var before = s.FindUnit(H)!;
        var r = Leave(R, s);

        var d = Opportunity(r, H);
        Assert.Equal((Dagger, AttackKind.Melee), (d.Weapon, d.AttackMode));
        Assert.DoesNotContain(r.Events, e => e is VerbFired { Verb: VerbIds.Nick });

        // The bonus action, the off-hand key and every own-turn fact untouched: only the reaction is spent.
        var after = r.State.FindUnit(H)!;
        Assert.Equal(before.Budget with { ReactionUsed = true }, after.Budget);
        Assert.DoesNotContain(after.LastUsed, k => k.Key == TurnKeys.OffHand);
    }

    [Fact]
    public void An_off_hand_OA_adds_the_full_Strength_modifier()
    {
        // Lead's call 7 (W 11.3 :1265-1269): the off-hand flat is the off-hand attack's (role OffHand), not the off hand's;
        // an OA made with the off-hand handaxe at Strength 3 adds +3. The control: the off-hand attack's plan adds 0.
        GameState Make(ulong seed) => OaScene(R, seed, Reacting(Hero(1, 1, 1, str: 3)), Sling, Handaxe);
        var s = Seeded(Make, x => Leave(R, x).Events, Hit);
        var r = Leave(R, s);

        Assert.Equal((Handaxe, Ability.Strength), (Opportunity(r, H).Weapon, Opportunity(r, H).Ability));
        Assert.Equal(3, r.Events.OfType<DamageRolled>().Single().Roll.Parts[0].Part.Flat);
        var offHand = WeaponAttack.Plan(R, s, H, R.Ability(WeaponAttack.OffHandAbility), AttackMode.Melee, M);
        Assert.Equal((AttackRole.OffHand, 0), (offHand.Role, offHand.Parts[0].Flat));
    }

    // --- Verbs on a reaction (W 7.2 rule 3) ---

    [Fact]
    public void An_opportunity_attack_grazes()
    {
        GameState Make(ulong seed) =>
            OaScene(R, seed, Reacting(Hero(1, 1, 1, str: 2)), Greatsword, moverAc: AbilityFixtures.Guarded);
        var s = Seeded(Make, x => Leave(R, x).Events, Miss);
        var r = Leave(R, s);

        var v = Assert.Single(r.Events.OfType<VerbFired>());
        Assert.Equal((MonsterWeapons.GrazeVerb, H, VerbResult.Applied), (v.Verb, v.Source, v.Result));
        Assert.Equal(new[] { M }, v.Targets.ToArray());
        var part = Assert.Single(Assert.Single(r.Events.OfType<DamageRolled>()).Roll.Parts);
        Assert.Equal(new DamagePart(DamageType.Slashing, 0, 0, 2), part.Part);
        Assert.Contains(new TurnKeyUse(TurnKeys.Graze, s.TurnId), r.State.FindUnit(H)!.LastUsed);
    }

    [Fact]
    public void An_opportunity_attack_skewers()
    {
        // The spear at (1,1), the mover at (2,1) and X behind it at (3,1), both exposed; the mover steps NE to (3,0).
        GameState Make(ulong seed) =>
            Give(OaScene(R, seed, Reacting(Hero(1, 1, 1, str: 2)), Spear, extra: [ToughFoe(3, 3, 1)]), X, AbilityFixtures.Exposed);
        var s = Seeded(Make, x => Leave(R, x, Direction.NE).Events, Hit);
        var r = Leave(R, s, Direction.NE);

        var v = Assert.Single(r.Events.OfType<VerbFired>());
        Assert.Equal((TurnKeys.Skewer, H, VerbResult.Applied), (v.Verb, v.Source, v.Result));
        Assert.Equal(new[] { X }, v.Targets.ToArray());
        Assert.Single(r.Events.OfType<DamageRolled>(), e => e.Target == X);

        // Lead's call 18: X gets no roll, no window and no reaction.
        Assert.Single(r.Events.OfType<AttackDeclared>());
        Assert.Single(r.Events.OfType<AttackRolled>());
        Assert.DoesNotContain(r.Events, e => e is ReactionTaken t && t.Reactor == X);
        Assert.Contains(new TurnKeyUse(TurnKeys.Skewer, s.TurnId), r.State.FindUnit(H)!.LastUsed);
    }

    // The OA rules with a party ask-me attack-roll ward.
    private static readonly RulesContext WardR = RulesWith(
        [AbilityFixtures.Opportunity(), AbilityFixtures.Reaction(AbilityFixtures.AskWard, ReactionTrigger.AttackRoll, null, ReactionMode.AskMe)]);

    [Fact]
    public void An_opportunity_attack_cleaves()
    {
        // An enemy greataxe (Strength 2) at (1,1); the party mover (1 HP, exposed) at (2,1) steps E; the party unit X at
        // (2,2), beside the mover's square and in reach, holds an ask-me ward. The Cleave after the OA opens no window
        // (lead's calls 16 and 17: Parry alone answers it, from Task 10), so X is never asked and nothing suspends.
        var reactor = Reacting(EnemyHero(2));
        GameState Make(ulong seed) =>
            OaScene(WardR, seed, reactor, Greataxe, mover: Hero(2, 2, 1) with { Hp = 1 }, extra: [Holding(Hero(3, 2, 2), AbilityFixtures.AskWard)]);
        var s = Seeded(Make, x => Leave(WardR, x).Events, Hit);
        Assert.Equal(ReactionMode.AskMe, Reactions.Mode(WardR, s, X, AbilityFixtures.AskWard));
        var r = Leave(WardR, s);

        Assert.Contains(r.Events, e => e is UnitDied { Unit: var u } && u == M);
        var cleave = Assert.Single(r.Events.OfType<AttackDeclared>(), d => d.Role == AttackRole.Cleave);
        Assert.Equal((H, X, Greataxe), (cleave.Source, cleave.Target, cleave.Weapon));
        Assert.Single(r.Events.OfType<VerbFired>(), v => v.Verb == TurnKeys.Cleave);
        Assert.DoesNotContain(r.Events, e => e is ReactionTaken t && t.Reactor == X);
        Assert.DoesNotContain(r.Events, e => e is DecisionRequested);
        Assert.Null(r.State.Resolution);
        Assert.Null(r.State.Pending);
        Assert.False(r.State.FindUnit(X)!.Budget.ReactionUsed);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void An_off_hand_handaxe_reaction_cleaves(bool inReach)
    {
        // Main sling, off handaxe: the OA is the off hand's (the sling's melee input is a shot). The mover (1 HP) at (2,1)
        // steps E and dies; the candidate X stands beside its square, at distance 1 from the reactor ((2,2)) or 2 ((3,2)).
        // CleaveCandidate reads the off hand (HandOf(act.offhand)), whose reach is 1.
        var candidate = ToughFoe(3, inReach ? 2 : 3, 2);
        GameState Make(ulong seed) =>
            Give(OaScene(R, seed, Reacting(Hero(1, 1, 1)), Sling, Handaxe, mover: Foe(2, 2, 1) with { Hp = 1 }, extra: [candidate]), X, AbilityFixtures.Exposed);
        var s = Seeded(Make, x => Leave(R, x).Events, Hit);
        var r = Leave(R, s);

        var d = Opportunity(r, H);
        Assert.Equal((Handaxe, AttackKind.Melee), (d.Weapon, d.AttackMode));
        Assert.Contains(r.Events, e => e is UnitDied { Unit: var u } && u == M);
        if (inReach)
        {
            var cleave = Assert.Single(r.Events.OfType<AttackDeclared>(), a => a.Role == AttackRole.Cleave);
            Assert.Equal((X, Handaxe, AttackKind.Melee), (cleave.Target, cleave.Weapon, cleave.AttackMode));
            Assert.Single(r.Events.OfType<VerbFired>(), v => v.Verb == TurnKeys.Cleave);
        }
        else
        {
            Assert.DoesNotContain(r.Events, e => e is AttackDeclared { Role: AttackRole.Cleave });
            Assert.DoesNotContain(r.Events, e => e is VerbFired);
            Assert.False(WeaponAttack.Spent(r.State, H, TurnKeys.Cleave));
        }
    }

    [Fact]
    public void An_off_hand_reaction_spends_no_off_hand_attack()
    {
        // The off-hand dagger OA, with X (a tough foe) beside the reactor at (1,2) for its next own turn.
        var s = OaScene(R, 7, Reacting(Hero(1, 1, 1, dex: 3)), Sling, Dagger, extra: [ToughFoe(3, 1, 2)]);
        var r = Leave(R, s);
        Assert.Equal(Dagger, Opportunity(r, H).Weapon);
        Assert.DoesNotContain(r.State.FindUnit(H)!.LastUsed, k => k.Key == TurnKeys.OffHand);

        // The reactor's next own turn, with the off-hand trigger met (one action used, the light Attack action, as in
        // OffHandAttackTests): the off-hand attack is open. The control: the off-hand key spent this turn refuses it.
        var t = Engine.Apply(r.State, new EndTurnCommand(M), R).State;
        Assert.Equal(H, t.Combat!.CurrentUnit);
        var h = t.FindUnit(H)!;
        t = t with { Units = t.Units.SetItem(t.Units.IndexOf(h), h with { Budget = h.Budget with { ActionsUsed = 1, LightAttackAction = 1 } }) };
        Assert.Equal(CommandError.None, AbilityUse.CheckTarget(R, t, H, WeaponAttack.OffHandAbility, new UnitsTarget([X])));

        var spent = Resolution.MarkUsed(t, H, TurnKeys.OffHand);
        Assert.NotEqual(CommandError.None, AbilityUse.CheckTarget(R, spent, H, WeaponAttack.OffHandAbility, new UnitsTarget([X])));
    }

    [Fact]
    public void A_reaction_writes_no_attack_facts()
    {
        // The reactor (light dagger, Dexterity 3) has moved two squares on its own turn, so an own-turn attack would write
        // AttacksDeclared, LightAttackAction and LungeUsed (RecordAttackFacts). The OA writes none of them.
        var s = GameState.Create(Field, [Reacting(Hero(1, 0, 1, dex: 3)), ToughFoe(2, 3, 1)], 7);
        s = InFight(Arm(R, s, H, Dagger), H, M);
        s = Step(R, Step(R, s, H, Direction.E).State, H, Direction.E).State;
        s = Engine.Apply(s, new EndTurnCommand(H), R).State;
        var before = s.FindUnit(H)!;
        Assert.Equal(2, before.Budget.SquaresMoved);
        var r = Leave(R, s);

        Assert.Equal(Dagger, Opportunity(r, H).Weapon);
        Assert.Equal(before.Budget with { ReactionUsed = true }, r.State.FindUnit(H)!.Budget);
        Assert.Equal(s.Combat!.LungeUsed, r.State.Combat!.LungeUsed);
    }

    [Fact]
    public void An_OA_from_hiding_ends_Hidden_after_ExploitApplied()
    {
        // The Hidden reactor (dagger, Dexterity 3) attacks with advantage: a hit takes Exploit (W 7.5 step 15), and then
        // the OA ends Hidden.
        GameState Make(ulong seed) =>
            Conditions.Insert(R, OaScene(R, seed, Reacting(Hero(1, 1, 1, dex: 3)), Dagger), Conditions.HiddenId, H, new EffectSource(H), ConditionInsert.None).Next;
        var s = Seeded(Make, x => Leave(R, x).Events, Hit);
        var r = Leave(R, s);

        Assert.Equal(RollMode.Advantage, Opportunity(r, H).RollMode);
        Assert.Equal([typeof(ExploitApplied), typeof(ConditionEnded), typeof(UnitMoved)], Types(r)[^3..]);
        var ended = (ConditionEnded)r.Events[^2];
        Assert.Equal((Conditions.HiddenId, H), (ended.ConditionId, ended.Holder));
    }

    // --- The shield bash as the OA (M1-17d-2; owner answer Q6 (b)) ---

    [Fact]
    public void A_shield_bash_OA_pushes_the_mover_and_ends_its_move()
    {
        GameState Make(ulong seed) => OaScene(R, seed, Reacting(Hero(1, 1, 1, str: 2)), null, ItemFixtures.Shield);
        var s = Seeded(Make, x => Leave(R, x).Events, Hit);
        var r = Leave(R, s);

        var d = Opportunity(r, H);
        Assert.Equal((AttackKind.Bash, (string?)ItemFixtures.Shield), (d.AttackMode, d.Weapon));
        var push = Assert.Single(r.Events.OfType<VerbFired>(), v => v.Verb == VerbIds.Push);
        Assert.Equal(VerbResult.Applied, push.Result);
        var forced = Assert.Single(r.Events.OfType<ForcedMoved>(), f => f.Moved == M);
        Assert.Equal(1, forced.Squares);

        // The mover's move ends: nothing of it moves after the Push.
        int verb = r.Events.IndexOf(push);
        Assert.DoesNotContain(r.Events.Skip(verb + 1), e => e is UnitMoved m && m.Unit == M);
    }

    // The fixture Driving shield (as ShieldBashPropertyTests.R): the effect records kept by the effects edit.
    private static readonly RulesContext DrivingR = RulesWith(
        [AbilityFixtures.Opportunity(), MonsterPike, NaturalBite],
        ItemFixtures.RepositoryWith(
        [
            EffectsEdit([]),
            .. PropertyFixtures.Notable("item.shield.test_driving_shield", ItemFixtures.Shield, "common", "prop.driving"),
        ]));

    [Fact]
    public void A_Driving_shield_OA_never_drives()
    {
        // Lead's call 16: Driving never steps on an opportunity attack.
        GameState Make(ulong seed) =>
            OaScene(DrivingR, seed, Reacting(Hero(1, 1, 1, str: 2)), null, "item.shield.test_driving_shield");
        var s = Seeded(Make, x => Leave(DrivingR, x).Events, Hit);
        var r = Leave(DrivingR, s);

        Assert.Equal(AttackKind.Bash, Opportunity(r, H).AttackMode);
        Assert.Single(r.Events.OfType<VerbFired>(), v => v.Verb == VerbIds.Push && v.Result == VerbResult.Applied);
        Assert.Single(r.Events.OfType<ForcedMoved>(), f => f.Moved == M);
        Assert.DoesNotContain(r.Events, e => e is UnitMoved m && m.Unit == H);
    }

    [Fact]
    public void A_bash_OA_from_hiding_takes_no_Exploit()
    {
        // As An_OA_from_hiding_ends_Hidden_after_ExploitApplied: the Hidden reactor (Dexterity 3) bashes with advantage,
        // but the bash is Strength-based and never takes Exploit (AR 10.2); the OA still ends Hidden.
        GameState Make(ulong seed) =>
            Conditions.Insert(R, OaScene(R, seed, Reacting(Hero(1, 1, 1, dex: 3)), null, ItemFixtures.Shield), Conditions.HiddenId, H, new EffectSource(H), ConditionInsert.None).Next;
        var s = Seeded(Make, x => Leave(R, x).Events, Hit);
        var r = Leave(R, s);

        var d = Opportunity(r, H);
        Assert.Equal((AttackKind.Bash, (string?)ItemFixtures.Shield), (d.AttackMode, d.Weapon));
        Assert.Equal(RollMode.Advantage, d.RollMode);
        Assert.DoesNotContain(r.Events, e => e is ExploitApplied);
        Assert.Contains(r.Events, e => e is ConditionEnded c && c.ConditionId == Conditions.HiddenId && c.Holder == H);
    }
}
