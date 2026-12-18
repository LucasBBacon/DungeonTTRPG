using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.ContestKit;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// The armour-verb gate (M1-17c Task 6; AR 8.1 rule 3, AR 14.1; lead's calls 6, 7, 8, 13, 14 and 15; Review Focus 5 and
/// 6): <see cref="Armour.VerbStatus"/>, <see cref="Armour.VerbOf"/> and <see cref="Armour.VerbOn"/>, and
/// <see cref="RulesContext.FindArmourVerb"/>. A worn armour's verb is off when there is none, its wave is later, the
/// wearer is a minion, untrained in the armour's category or Strained by that item, in that order. Sure-Footed reads the
/// gate from M1-17f-1 (SkillSetup's Shove disadvantage and ToppleSave's Prone-save advantage), and Low Stance reads it
/// through Armour.SignatureOn. Supple is live from M1-17f-2 (an opportunity attack's disadvantage, inside the roll-mode
/// cap: Supple_gives_an_opportunity_attack_disadvantage and Supple_rows). Ringed is live from M1-17g-1 (the gear step:
/// Ringed_stops_the_first_Bleeding_each_fight, RingedTests).
/// <para>
/// Fixtures: <see cref="Rules"/> is the repository content plus the fixture items, two Strength effect records (a
/// condition +2 and a gear +1, as <see cref="ArmourStrainTests"/>), <c>test.averb.dis</c> (a condition giving
/// disadvantage on attacks against its holder) and the roll-mode cap's <see cref="RollModeCapTests.Adv"/> and
/// <see cref="RollModeCapTests.Dis"/> (advantage and disadvantage on their holder's attack rolls; M1-17f-2).
/// <see cref="LaterR"/> overlays <c>items/averbs.json</c> so Supple is an M2 verb (critic S3). H is a party unit and E an
/// enemy; both get the given Strength and rank. Items are seeded through <see cref="ItemFixtures.Seed"/>.
/// </para>
/// </summary>
public class ArmourVerbTests
{
    private const string ConditionStrength = "cond.test.strength.plus2";
    private const string GearStrength = "gear.test.strength.plus1";
    private const string AttacksAgainstDis = "test.averb.dis";

    private const string Supple = "averb.supple";
    private const string SureFooted = "averb.sure_footed";
    private const string Ringed = "averb.ringed";

    private const string Leather = "item.armour.leather";
    private const string Hide = "item.armour.hide";
    private const string ChainShirt = "item.armour.chain_shirt";
    private const string ChainMail = ItemFixtures.ChainMail;
    private const string Longsword = "item.weapon.longsword";

    private static readonly UnitId H = Fixtures.Hero;
    private static readonly UnitId E = new(3);

    private static readonly RulesContext Rules = ItemFixtures.Rules(
        Def(ConditionStrength, "condition", Add("strength", 2)),
        Def(GearStrength, "gear", Add("strength", 1)),
        Def(AttacksAgainstDis, "condition", Roll("attacksAgainst", "disadvantage")),
        Def(RollModeCapTests.Adv, "condition", Roll("attackRoll", "advantage")),
        Def(RollModeCapTests.Dis, "condition", Roll("attackRoll", "disadvantage")));

    private static readonly RulesContext LaterR = RulesContext.Create(
        ItemFixtures.RepositoryWith(("items/averbs.json", t => t
            .Replace("{\"id\": \"averb.supple\", \"wave\": \"M1\"", "{\"id\": \"averb.supple\", \"wave\": \"M2\"", StringComparison.Ordinal)
            .Replace(", \"hook\": \"hook.averb.supple\"", "", StringComparison.Ordinal))),
        items: ItemFixtures.All);

    private static ItemDefinition Record(RulesContext rules, string id) =>
        rules.FindItem(id) ?? throw new ArgumentException($"No item {id}.", nameof(id));

    private static ArmourVerbDefinition Verb(RulesContext rules, string id) =>
        rules.FindArmourVerb(id) ?? throw new ArgumentException($"No armour verb {id}.", nameof(id));

    // H (party) at (0,0) and E (enemy) at (4,0), both with Strength `strength` and rank `rank`, out of combat; the
    // effects land on H; the items are seeded (count 1).
    private static GameState State(
        RulesContext rules, int strength, UnitRank rank, string[] effects, params (string Record, ItemLocation At)[] items)
    {
        var hero = Fixtures.Stats with { Abilities = Fixtures.Stats.Abilities.With(Ability.Strength, strength) };
        var enemy = Fixtures.EnemyStats with { Abilities = Fixtures.EnemyStats.Abilities.With(Ability.Strength, strength) };
        var s = GameState.Create(
            GridMap.Parse("....."),
            [
                new Unit(H, new GridPos(0, 0), Faction.Party, [], hero, Fixtures.FullHp) { Rank = rank },
                new Unit(E, new GridPos(4, 0), Faction.Enemy, [], enemy, 12) { Rank = rank },
            ],
            7,
            hero: H);
        foreach (var effect in effects)
        {
            s = Effects.Apply(s, effect, H, new EffectSource(H));
        }

        return ItemFixtures.Seed(rules, s, [.. items.Select(i => (i.Record, i.At, 1))]).State;
    }

    private static GameState State(RulesContext rules, int strength, params (string Record, ItemLocation At)[] items) =>
        State(rules, strength, UnitRank.Standard, [], items);

    private static (string, ItemLocation) Worn(string record, UnitId? unit = null) => (record, new ArmourSlot(unit ?? H));

    private static RulesContext Trained(RulesContext rules, ArmourTraining training, UnitId? unit = null) =>
        rules.WithArmourTraining([new UnitArmourTraining(unit ?? H, training, true)]);

    // --- RulesContext.FindArmourVerb ---

    [Fact]
    public void FindArmourVerb_reads_the_content_records()
    {
        var supple = Verb(Rules, Supple);
        Assert.Equal("hook.averb.supple", supple.Hook);
        Assert.Equal(ArmourVerbOncePer.None, supple.OncePer);
        Assert.Null(Rules.FindArmourVerb("averb.nope"));
        Assert.Null(RulesContext.Empty.FindArmourVerb(Supple));

        // A seam copy keeps the table (the copy constructor).
        Assert.Same(supple, Rules.WithMonsterArmour([]).FindArmourVerb(Supple));
    }

    // --- The positive control ---

    [Theory]
    [InlineData(Leather, 0, Supple)]
    [InlineData(Hide, 0, SureFooted)]
    [InlineData(ChainShirt, 0, Ringed)]
    [InlineData(ChainMail, 1, Ringed)]
    public void A_trained_unstrained_standard_wearer_has_its_verb_on(string armour, int strength, string verb)
    {
        var s = State(Rules, strength, Worn(armour));
        var (record, off) = Armour.VerbStatus(Rules, s, H);
        Assert.Same(Verb(Rules, verb), record);
        Assert.Equal(ArmourVerbOff.None, off);
        Assert.Same(record, Armour.VerbOf(Rules, s, H));
        Assert.True(Armour.VerbOn(Rules, s, H, verb));
        if (armour == Leather)
        {
            Assert.False(Armour.VerbOn(Rules, s, H, Ringed));
        }
    }

    // --- The off reasons ---

    [Theory]
    [InlineData("an_empty_slot")]
    [InlineData("chain_mail_in_the_pack")]
    [InlineData("seam_natural_minus_2")]
    [InlineData("the_all_null_seam_entry_over_leather_in_the_slot")]
    public void No_worn_armour_has_no_verb(string row)
    {
        var (rules, s) = row switch
        {
            "an_empty_slot" => (Rules, State(Rules, 0)),
            "chain_mail_in_the_pack" => (Rules, State(Rules, 0, (ChainMail, new CarriedBy(H)))),
            "seam_natural_minus_2" => (Rules.WithMonsterArmour([new MonsterArmour(H, null, -2, null)]), State(Rules, 0)),
            "the_all_null_seam_entry_over_leather_in_the_slot" =>
                (Rules.WithMonsterArmour([new MonsterArmour(H, null, null, null)]), State(Rules, 0, Worn(Leather))),
            _ => throw new ArgumentOutOfRangeException(nameof(row), row, "Not a row."),
        };
        Assert.Equal(((ArmourVerbDefinition?)null, ArmourVerbOff.NoVerb), Armour.VerbStatus(rules, s, H));
        Assert.Null(Armour.VerbOf(rules, s, H));
        Assert.False(Armour.VerbOn(rules, s, H, Supple));
    }

    [Fact]
    public void A_later_wave_verb_is_off()
    {
        var s = State(LaterR, 0, Worn(Leather));
        var supple = Verb(LaterR, Supple);
        Assert.Equal(Wave.M2, supple.Wave);
        Assert.Equal((supple, ArmourVerbOff.LaterWave), Armour.VerbStatus(LaterR, s, H));
        Assert.Null(Armour.VerbOf(LaterR, s, H));
        Assert.False(Armour.VerbOn(LaterR, s, H, Supple));
    }

    // Review Focus 5; lead's call 7: unlike a weapon verb, every armour verb is off on a minion.
    [Theory]
    [InlineData(UnitRank.Minion, ArmourVerbOff.Minion)]
    [InlineData(UnitRank.Standard, ArmourVerbOff.None)]
    [InlineData(UnitRank.Elite, ArmourVerbOff.None)]
    [InlineData(UnitRank.Boss, ArmourVerbOff.None)]
    public void A_minion_wearer_has_every_verb_off(UnitRank rank, ArmourVerbOff expected)
    {
        var s = State(Rules, 0, rank, [], Worn(Leather));
        var supple = Verb(Rules, Supple);
        Assert.Equal((supple, expected), Armour.VerbStatus(Rules, s, H));
        Assert.Equal(expected == ArmourVerbOff.None, Armour.VerbOn(Rules, s, H, Supple));

        // The contrast: a weapon verb with no guard kind and no conditions stays on for a minion (W 21.1 rule 7), while
        // Supple, which is neither a guard verb nor uses a condition, is off on one.
        var push = Rules.FindVerb("verb.push") ?? throw new InvalidOperationException("No verb.push.");
        Assert.NotEqual(VerbKind.Guard, push.Kind);
        Assert.Empty(push.ConditionsUsed);
        Assert.False(Weapons.InertOnMinion(push));
        Assert.Empty(supple.ConditionsUsed);
        if (rank == UnitRank.Minion)
        {
            Assert.Null(Armour.VerbOf(Rules, s, H));
        }
    }

    // Lead's call 8: untrained wearers keep AC and Stiff; only the verb is off.
    [Theory]
    [InlineData(Hide, 0, ArmourTraining.Light, ArmourVerbOff.Untrained)]
    [InlineData(Hide, 0, ArmourTraining.Medium, ArmourVerbOff.None)]
    [InlineData(Hide, 0, ArmourTraining.Heavy, ArmourVerbOff.None)]
    [InlineData(ChainMail, 1, ArmourTraining.Medium, ArmourVerbOff.Untrained)]
    [InlineData(Leather, 0, ArmourTraining.None, ArmourVerbOff.Untrained)]
    [InlineData(Leather, 0, ArmourTraining.Light, ArmourVerbOff.None)]
    public void Untrained_turns_the_verb_off(string armour, int strength, ArmourTraining training, ArmourVerbOff expected)
    {
        var rules = Trained(Rules, training);
        var s = State(Rules, strength, Worn(armour));
        var (record, off) = Armour.VerbStatus(rules, s, H);
        Assert.Same(Rules.FindArmourVerb(Record(Rules, armour).Armour!.Verb), record);
        Assert.Equal(expected, off);
        Assert.Equal(Armour.VisibleAC(Rules, s, H), Armour.VisibleAC(rules, s, H));
        Assert.Equal(Armour.IsStiff(Rules, s, H), Armour.IsStiff(rules, s, H));
    }

    // Lead's call 6: the item's own threshold; open questions ruling 1: gear Strength counts, condition Strength does not.
    [Theory]
    [InlineData(0, null, ArmourVerbOff.Strained)]
    [InlineData(1, null, ArmourVerbOff.None)]
    [InlineData(0, GearStrength, ArmourVerbOff.None)]
    [InlineData(0, ConditionStrength, ArmourVerbOff.Strained)]
    public void Strained_turns_the_verb_off_reading_Strength_without_conditions(int strength, string? effect, ArmourVerbOff expected)
    {
        var s = State(Rules, strength, UnitRank.Standard, effect is null ? [] : [effect], Worn(ChainMail));
        Assert.Equal((Verb(Rules, Ringed), expected), Armour.VerbStatus(Rules, s, H));
    }

    // M1-17b lead's call 5: a seam entry decides alone, and training is never asked for it.
    [Fact]
    public void A_monster_entry_is_never_asked_for_training()
    {
        var ringed = Verb(Rules, Ringed);
        var rules = Rules
            .WithMonsterArmour([new MonsterArmour(E, Record(Rules, ChainMail), null, null)])
            .WithArmourTraining([new UnitArmourTraining(E, ArmourTraining.None, false)]);
        Assert.Equal((ringed, ArmourVerbOff.None), Armour.VerbStatus(rules, State(Rules, 1), E));
        Assert.Equal((ringed, ArmourVerbOff.Minion), Armour.VerbStatus(rules, State(Rules, 1, UnitRank.Minion, []), E));
        Assert.Equal((ringed, ArmourVerbOff.Strained), Armour.VerbStatus(rules, State(Rules, 0), E));
    }

    // Lead's call 14: NoVerb, LaterWave, Minion, Untrained, Strained.
    [Fact]
    public void Off_reasons_come_in_a_fixed_order()
    {
        var ringed = Verb(Rules, Ringed);
        var untrained = Trained(Rules, ArmourTraining.None);
        Assert.Equal((ringed, ArmourVerbOff.Minion), Armour.VerbStatus(untrained, State(Rules, 0, UnitRank.Minion, [], Worn(ChainMail)), H));
        Assert.Equal((ringed, ArmourVerbOff.Untrained), Armour.VerbStatus(untrained, State(Rules, 0, Worn(ChainMail)), H));
    }

    [Fact]
    public void A_unit_not_in_the_state_throws()
    {
        Assert.Throws<ArgumentException>(() => Armour.VerbStatus(Rules, State(Rules, 0), new UnitId(99)));
    }

    // --- Supple (M1-17f-2) ---

    // H as in PryTests: a party hero at Str 2 with a longsword (no threshold, so not Strained); F an enemy at (1,0) in
    // leather, Standard and trained (or `rank`), in a fight with H first.
    private static GameState SuppleScene(UnitRank rank = UnitRank.Standard)
    {
        var f = new UnitId(2);
        var s = GameState.Create(
            GridMap.Parse("......", "......", "......"),
            [WeaponFixtures.Hero(1, 0, 0, str: 2), WeaponFixtures.ToughFoe(2, 1, 0) with { Abilities = [WeaponFixtures.Attack], Rank = rank }],
            7);
        s = WeaponFixtures.Arm(Rules, s, new UnitId(1), Longsword);
        s = ItemFixtures.Seed(Rules, s, (Leather, new ArmourSlot(f), 1)).State;
        return WeaponFixtures.InFight(s, new UnitId(1), f);
    }

    private static AttackPlan SupplePlan(RulesContext rules, GameState s, AttackRole role) =>
        WeaponAttack.Plan(rules, s, new UnitId(1), rules.Ability(WeaponFixtures.Attack), AttackMode.Melee, new UnitId(2), role: role);

    // Flipped (M1-17f-2 Task 2; was Supple_is_inert_until_M1_17f): Supple is live inside the roll-mode cap (AR 8.1 rule
    // 6), so an opportunity attack against the leather wearer has disadvantage and shuts the window (OQ2 (b)). The
    // discriminating controls are Supple_rows.
    [Fact]
    public void Supple_gives_an_opportunity_attack_disadvantage()
    {
        var s = SuppleScene();
        Assert.Same(Verb(Rules, Supple), Armour.VerbOf(Rules, s, new UnitId(2)));

        var plan = SupplePlan(Rules, s, AttackRole.Opportunity);
        Assert.Equal(RollMode.Disadvantage, plan.Setup.Mode);
        Assert.Equal(new GearMode(ArmourVerbIds.Supple, null, RollMode.Normal), plan.Gear);
        Assert.True(plan.WindowShut);
    }

    public static TheoryData<string, RollMode, bool> SuppleRows => new()
    {
        // Supple is OA-only; leather has no Forewarned.
        { "primary", RollMode.Normal, true },
        // Plain leather has no Ghost Step.
        { "receive", RollMode.Normal, true },
        { "untrained", RollMode.Normal, true },
        { "minion", RollMode.Normal, true },
        { "base disadvantage", RollMode.Disadvantage, true },
        // M1-17f-2 lead's call 3: a cancelled Normal is not changed by one more disadvantage.
        { "cancelling", RollMode.Normal, true },
    };

    // The discriminating controls of Supple_gives_an_opportunity_attack_disadvantage.
    [Theory]
    [MemberData(nameof(SuppleRows))]
    public void Supple_rows(string row, RollMode mode, bool noGear)
    {
        var f = new UnitId(2);
        var rules = row == "untrained" ? Rules.WithArmourTraining([new UnitArmourTraining(f, ArmourTraining.None, false)]) : Rules;
        var s = SuppleScene(row == "minion" ? UnitRank.Minion : UnitRank.Standard);
        s = row switch
        {
            "base disadvantage" => Effects.Apply(s, AttacksAgainstDis, f, new EffectSource(f)),
            "cancelling" => WeaponFixtures.Give(WeaponFixtures.Give(s, new UnitId(1), RollModeCapTests.Adv), new UnitId(1), RollModeCapTests.Dis),
            _ => s,
        };
        var role = row switch
        {
            "primary" => AttackRole.Primary,
            "receive" => AttackRole.Receive,
            _ => AttackRole.Opportunity,
        };

        var plan = SupplePlan(rules, s, role);
        Assert.Equal((mode, noGear), (plan.Setup.Mode, plan.Gear is null));
    }

    // --- Ringed at the gear step (M1-17g-1; the inertness pin of lead's call 13, flipped) ---

    // M1-17g-1 flips the inert pin: the gear step spends Ringed's one use, then a second Bleeding lands.
    [Fact]
    public void Ringed_stops_the_first_Bleeding_each_fight()
    {
        // Flipped in M1-17g-1: the gear step is live (it was Ringed_is_inert_until_M1_17g).
        var s = State(Rules, 0, Worn(ChainShirt));
        Assert.Same(Verb(Rules, Ringed), Armour.VerbOf(Rules, s, H));
        int shirt = Inventory.At(s, new ArmourSlot(H))!.Id;
        var app = new ConditionApplication("cond.bleeding", H, new EffectSource(E), ConditionEntry.TriggerAction);

        // TriggerAction enters at Blocks and skips only the contest, so nothing is drawn and the Gear step stops it.
        var (events, next, outcome, ran) = Conditions.Run(Rules, s, app);
        Assert.Equal<GameEvent>(
            [
                new ItemChargeSpent(H, shirt, ArmourVerbIds.Ringed),
                new ArmourVerbFired(H, ArmourVerbIds.Ringed, "cond.bleeding"),
                new ConditionResisted("cond.bleeding", H, new EffectSource(E), ConditionResistReason.ArmourVerb),
            ],
            events.ToArray());
        Assert.Equal((ConditionOutcomeKind.Resisted, ConditionResistReason.ArmourVerb), (outcome.Kind, outcome.Reason));
        Assert.Equal([PipelineStep.Blocks, PipelineStep.Gear], ran.ToArray());
        Assert.Equal(1, ItemPools.Spent(Inventory.Find(next, shirt)!, ArmourVerbIds.Ringed));

        // The one use is spent: a second Bleeding lands, and spends nothing.
        var (again, _, second, _) = Conditions.Run(Rules, next, app);
        Assert.Equal(ConditionOutcomeKind.Applied, second.Kind);
        Assert.DoesNotContain(again, e => e is ItemChargeSpent);
    }
}
