using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.ContestKit;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// The armour strain queries (M1-17c Task 2; AR 7.1, open questions ruling 1; lead's calls 5, 12, 22): an armour or
/// shield item's Strength threshold, whether a unit is Strained by its worn armour or its active-set shield (Strength
/// excluding conditions, gear counted), the Strained warning and the threshold a Strained unit needs. Never a condition;
/// never a refusal.
/// <para>
/// Fixtures: <see cref="Rules"/> is the repository content plus the fixture items and two Strength effect records (a
/// condition +2 and a gear +1), as <see cref="WeaponQueryTests"/>. <see cref="HeavyShieldRules"/> is the same with the
/// repository shield family's <c>strengthClass</c> overlaid from <c>none</c> to <c>heavy</c> (critic S3). The hero H is a
/// party unit on <see cref="Fixtures.Stats"/> with the given Strength and effects; E is an enemy on
/// <see cref="Fixtures.EnemyStats"/> (Strength 0). Items are seeded through <see cref="ItemFixtures.Seed"/>.
/// </para>
/// </summary>
public class ArmourStrainTests
{
    private const string ConditionStrength = "cond.test.strength.plus2";
    private const string GearStrength = "gear.test.strength.plus1";

    private const string Leather = "item.armour.leather";
    private const string Hide = "item.armour.hide";
    private const string ChainShirt = "item.armour.chain_shirt";
    private const string ChainMail = ItemFixtures.ChainMail;
    private const string Shield = ItemFixtures.Shield;
    private const string Longsword = ItemFixtures.Longsword;

    private static readonly UnitId H = Fixtures.Hero;
    private static readonly UnitId E = new(3);

    private static readonly string[] StrengthRecords =
    [
        Def(ConditionStrength, "condition", Add("strength", 2)),
        Def(GearStrength, "gear", Add("strength", 1)),
    ];

    private static readonly RulesContext Rules = ItemFixtures.Rules(StrengthRecords);

    private static readonly RulesContext HeavyShieldRules = RulesContext.Create(
        ItemFixtures.RepositoryWith(
            ("items/families.json", t => t.Replace(
                "\"id\": \"family.shield\", \"category\": \"shield\", \"wave\": \"M1\", \"strengthClass\": \"none\"",
                "\"id\": \"family.shield\", \"category\": \"shield\", \"wave\": \"M1\", \"strengthClass\": \"heavy\"",
                StringComparison.Ordinal)),
            ("effects/effects.json", _ => "{\"effects\": [" + string.Join(", ", StrengthRecords) + "]}")),
        items: ItemFixtures.All);

    // M1-17d-1 Task 6 (AR 7.1, AR 14.2): a common chain mail notable holding Fitted, under the Strength effect records.
    private const string FittedMail = "item.armour.test_fitted_mail";

    private static readonly RulesContext FittedRules = RulesContext.Create(
        ItemFixtures.RepositoryWith(
        [
            .. PropertyFixtures.Notable(FittedMail, ChainMail, "common", PropertyRules.FittedId),
            ("effects/effects.json", _ => "{\"effects\": [" + string.Join(", ", StrengthRecords) + "]}"),
        ]),
        items: ItemFixtures.All);

    // FittedRules with the repository shield family overlaid to a heavy Strength class, as HeavyShieldRules.
    private static readonly RulesContext FittedHeavyShieldRules = RulesContext.Create(
        ItemFixtures.RepositoryWith(
        [
            .. PropertyFixtures.Notable(FittedMail, ChainMail, "common", PropertyRules.FittedId),
            ("items/families.json", t => t.Replace(
                "\"id\": \"family.shield\", \"category\": \"shield\", \"wave\": \"M1\", \"strengthClass\": \"none\"",
                "\"id\": \"family.shield\", \"category\": \"shield\", \"wave\": \"M1\", \"strengthClass\": \"heavy\"",
                StringComparison.Ordinal)),
            ("effects/effects.json", _ => "{\"effects\": [" + string.Join(", ", StrengthRecords) + "]}"),
        ]),
        items: ItemFixtures.All);

    private static ItemDefinition Record(RulesContext rules, string id) =>
        rules.FindItem(id) ?? throw new ArgumentException($"No item {id}.", nameof(id));

    // H (party, Strength as given, the effects on it) and E (enemy, Strength 0), out of combat, holding items (count 1).
    private static GameState State(
        RulesContext rules, int strength, string[] effects, params (string Record, ItemLocation At)[] items)
    {
        var stats = Fixtures.Stats with { Abilities = Fixtures.Stats.Abilities.With(Ability.Strength, strength) };
        var s = GameState.Create(
            GridMap.Parse("....."),
            [
                new Unit(H, new GridPos(0, 0), Faction.Party, [], stats, Fixtures.FullHp),
                new Unit(E, new GridPos(4, 0), Faction.Enemy, [], Fixtures.EnemyStats, 12),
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
        State(rules, strength, [], items);

    private static (string, ItemLocation) Worn(string record, UnitId? unit = null) => (record, new ArmourSlot(unit ?? H));

    private static (string, ItemLocation) Held(string record, WeaponSetId set) => (record, new WeaponSetSlot(H, set, Hand.Off));

    private static (string, ItemLocation) Packed(string record) => (record, new CarriedBy(H));

    [Theory]
    [InlineData(ChainMail, false, 1)]
    [InlineData(ChainShirt, false, null)]
    [InlineData(Hide, false, null)]
    [InlineData(Leather, false, null)]
    [InlineData(Shield, false, null)]
    [InlineData(Shield, true, 1)]
    [InlineData(Longsword, false, null)]
    public void Thresholds_by_record(string record, bool heavyShield, int? expected)
    {
        var rules = heavyShield ? HeavyShieldRules : Rules;
        Assert.Equal(expected, Armour.Threshold(rules, Record(rules, record)));
    }

    [Fact]
    public void An_armour_record_with_no_family_throws()
    {
        var mail = Record(Rules, ChainMail) with { Family = "family.test.none" };
        var e = Assert.Throws<InvalidOperationException>(() => Armour.Threshold(Rules, mail));
        Assert.Contains("family.test.none", e.Message, StringComparison.Ordinal);

        var shield = Record(Rules, Shield) with { Family = "family.test.none" };
        e = Assert.Throws<InvalidOperationException>(() => Armour.Threshold(Rules, shield));
        Assert.Contains("family.test.none", e.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("strength_0", 0, null, true)]
    [InlineData("strength_0_with_a_plus_2_condition", 0, ConditionStrength, true)]
    [InlineData("strength_1", 1, null, false)]

    // Gear counts (open questions ruling 1), as for weapons and pack capacity.
    [InlineData("strength_0_with_plus_1_gear", 0, GearStrength, false)]
    [InlineData("strength_minus_1", -1, null, true)]
    public void Strained_reads_Strength_excluding_conditions(string name, int strength, string? effect, bool strained)
    {
        _ = name;
        var s = State(Rules, strength, effect is null ? [] : [effect], Worn(ChainMail));
        int lift = effect switch { ConditionStrength => 2, GearStrength => 1, _ => 0 };
        Assert.Equal(strength + lift, Effects.Number(Rules, s, H, StatIds.Number(Ability.Strength)));
        Assert.Equal(strained, Armour.IsStrainedBy(Rules, s, H, Record(Rules, ChainMail)));
        Assert.Equal(strained, Armour.IsStrained(Rules, s, H));
    }

    [Theory]
    [InlineData("nothing", false)]
    [InlineData("chain_mail_in_the_pack", false)]
    [InlineData("the_shield_in_set_A_off", true)]
    [InlineData("the_shield_in_set_B_off", false)]
    [InlineData("chain_shirt_worn_and_the_shield_in_set_A_off", true)]
    [InlineData("chain_mail_worn_and_the_shield_in_set_A_off", true)]
    public void Only_the_worn_armour_and_the_active_shield_strain(string row, bool strained)
    {
        (string, ItemLocation)[] items = row switch
        {
            "nothing" => [],
            "chain_mail_in_the_pack" => [Packed(ChainMail)],
            "the_shield_in_set_A_off" => [Held(Shield, WeaponSetId.A)],
            "the_shield_in_set_B_off" => [Held(Shield, WeaponSetId.B)],
            "chain_shirt_worn_and_the_shield_in_set_A_off" => [Worn(ChainShirt), Held(Shield, WeaponSetId.A)],
            "chain_mail_worn_and_the_shield_in_set_A_off" => [Worn(ChainMail), Held(Shield, WeaponSetId.A)],
            _ => throw new ArgumentOutOfRangeException(nameof(row), row, "Not a row."),
        };
        Assert.Equal(strained, Armour.IsStrained(HeavyShieldRules, State(HeavyShieldRules, 0, items), H));
    }

    [Fact]
    public void An_untrained_active_shield_still_strains()
    {
        // Lead's call 5: weight does not depend on training, so the untrained shield strains but gives no AC.
        var rules = HeavyShieldRules.WithArmourTraining([new UnitArmourTraining(H, ArmourTraining.Heavy, Shields: false)]);
        var s = State(rules, 0, Held(Shield, WeaponSetId.A));
        Assert.True(Armour.IsStrained(rules, s, H));
        Assert.Equal(0, Armour.ShieldPart(rules, s, H));
    }

    [Fact]
    public void The_monster_seam_strains_by_its_entry()
    {
        var mail = Record(Rules, ChainMail);
        var calm = State(Rules, 0);
        Assert.True(Armour.IsStrained(Rules.WithMonsterArmour([new MonsterArmour(E, mail, null, null)]), calm, E));
        Assert.False(Armour.IsStrained(Rules.WithMonsterArmour([new MonsterArmour(E, null, 0, null)]), calm, E));

        var heavyShield = HeavyShieldRules.WithMonsterArmour([new MonsterArmour(E, null, null, Record(HeavyShieldRules, Shield))]);
        Assert.True(Armour.IsStrained(heavyShield, State(HeavyShieldRules, 0), E));

        // The entry decides alone: E's armour slot holds chain mail, but its entry is leather.
        var leather = Rules.WithMonsterArmour([new MonsterArmour(E, Record(Rules, Leather), null, null)]);
        var mailed = State(Rules, 0, Worn(ChainMail, E));
        Assert.True(Armour.IsStrained(Rules, mailed, E));
        Assert.False(Armour.IsStrained(leather, mailed, E));
    }

    [Fact]
    public void StrengthWarning_is_a_warning_and_CanWear_is_unchanged()
    {
        var mail = Record(Rules, ChainMail);
        var weak = State(Rules, 0, Worn(ChainMail));
        Assert.Equal(Weapons.StrainedReason, Armour.StrengthWarning(Rules, weak, H, mail));
        Assert.Equal("StrengthThreshold", Armour.StrengthWarning(Rules, weak, H, mail));
        Assert.Equal(CommandError.None, Armour.CanWear(Rules, weak, H, mail));
        Assert.Null(Armour.StrengthWarning(Rules, State(Rules, 1, Worn(ChainMail)), H, mail));
        Assert.Null(Armour.StrengthWarning(Rules, State(Rules, 0), H, Record(Rules, Longsword)));
    }

    [Theory]
    [InlineData(0, true, 1)]
    [InlineData(-1, true, 1)] // The threshold, not the gap (lead's call 12): AR 7.1's verdict reads "needs Str +1".
    [InlineData(1, true, null)]
    [InlineData(0, false, null)]
    public void StrainNeed_is_the_unmet_threshold(int strength, bool mailed, int? need)
    {
        var s = mailed ? State(Rules, strength, Worn(ChainMail)) : State(Rules, strength);
        Assert.Equal(need, Armour.StrainNeed(Rules, s, H));
    }

    [Fact]
    public void A_unit_not_in_the_state_throws()
    {
        var s = State(Rules, 0);
        Assert.Throws<ArgumentException>(() => Armour.IsStrained(Rules, s, new UnitId(9)));
        Assert.Throws<ArgumentException>(() => Armour.StrainNeed(Rules, s, new UnitId(9)));
    }

    [Fact]
    public void Strain_keeps_AC()
    {
        // pin: passes at HEAD (behaviourally); positive control: Strained_reads_Strength_excluding_conditions. Lead's
        // call 22: AC and other properties are kept when Strained (AR 7.1).
        var weak = State(Rules, 0, Worn(ChainMail), Held(Shield, WeaponSetId.A));
        var strong = State(Rules, 1, Worn(ChainMail), Held(Shield, WeaponSetId.A));
        Assert.True(Armour.IsStrained(Rules, weak, H));
        Assert.False(Armour.IsStrained(Rules, strong, H));
        Assert.Equal(18, Armour.VisibleAC(Rules, weak, H));
        Assert.Equal(18, Armour.VisibleAC(Rules, strong, H));
    }

    // --- Fitted (M1-17d-1 Task 6; AR 7.1 "Fitted removes the threshold", AR 14.2) ---

    private static long Speed(RulesContext rules, GameState s, UnitId unit) => Effects.Number(rules, s, unit, "speed");

    [Fact]
    public void Fitted_lifts_the_strain()
    {
        // Outcome change: at Str 0, plain chain mail strains (speed 3, Ringed off as Strained); the Fitted mail has no
        // threshold, so nothing strains (speed 5, Ringed on). Weighty, Clatter and Stiff stay.
        var fitted = Record(FittedRules, FittedMail);
        Assert.Contains(PropertyRules.FittedId, fitted.Properties);
        Assert.Equal(1, Armour.Threshold(FittedRules, Record(FittedRules, ChainMail)));
        Assert.Null(Armour.Threshold(FittedRules, fitted));

        var plain = State(FittedRules, 0, Worn(ChainMail));
        var s = State(FittedRules, 0, Worn(FittedMail));
        Assert.True(Armour.IsStrained(FittedRules, plain, H));
        Assert.False(Armour.IsStrained(FittedRules, s, H));
        Assert.False(Armour.IsStrainedBy(FittedRules, s, H, fitted));
        Assert.Equal(1, Armour.StrainNeed(FittedRules, plain, H));
        Assert.Null(Armour.StrainNeed(FittedRules, s, H));
        Assert.Equal(Weapons.StrainedReason, Armour.StrengthWarning(FittedRules, plain, H, Record(FittedRules, ChainMail)));
        Assert.Null(Armour.StrengthWarning(FittedRules, s, H, fitted));

        var ringed = FittedRules.FindArmourVerb("averb.ringed");
        Assert.NotNull(ringed);
        Assert.Equal((ringed, ArmourVerbOff.Strained), Armour.VerbStatus(FittedRules, plain, H));
        Assert.Equal((ringed, ArmourVerbOff.None), Armour.VerbStatus(FittedRules, s, H));

        Assert.Equal(3, Speed(FittedRules, plain, H));
        Assert.Equal(5, Speed(FittedRules, s, H));
        Assert.Equal(3, Turns.MovementLeft(FittedRules, ItemFixtures.Fight(plain, H, E), H));
        Assert.Equal(5, Turns.MovementLeft(FittedRules, ItemFixtures.Fight(s, H, E), H));

        Assert.Equal(1, Armour.HeavySpeedPenalty(FittedRules, s, H));
        Assert.Equal(5, Armour.Clatter(FittedRules, s, H));
        Assert.True(Armour.IsStiff(FittedRules, s, H));
    }

    [Fact]
    public void Fitted_mail_with_a_heavy_shield_is_strained_by_the_shield()
    {
        // Strain is per item for the verb (M1-17c lead's call 6): the heavy shield strains H, the Fitted mail does not,
        // so speed pays the Strained penalty once and Ringed stays on.
        var rules = FittedHeavyShieldRules;
        var s = State(rules, 0, Worn(FittedMail), Held(Shield, WeaponSetId.A));
        Assert.True(Armour.IsStrained(rules, s, H));
        Assert.Equal(3, Speed(rules, s, H));
        Assert.False(Armour.IsStrainedBy(rules, s, H, Record(rules, FittedMail)));
        Assert.True(Armour.IsStrainedBy(rules, s, H, Record(rules, Shield)));
        Assert.Equal(1, Armour.StrainNeed(rules, s, H));
        Assert.Equal((rules.FindArmourVerb("averb.ringed"), ArmourVerbOff.None), Armour.VerbStatus(rules, s, H));
    }

    [Fact]
    public void Fitted_counts_on_a_seam_entry()
    {
        var calm = State(FittedRules, 0);
        var plain = FittedRules.WithMonsterArmour([new MonsterArmour(E, Record(FittedRules, ChainMail), null, null)]);
        var fitted = FittedRules.WithMonsterArmour([new MonsterArmour(E, Record(FittedRules, FittedMail), null, null)]);
        Assert.True(Armour.IsStrained(plain, calm, E));
        Assert.Equal(3, Speed(plain, calm, E));
        Assert.False(Armour.IsStrained(fitted, calm, E));
        Assert.Equal(5, Speed(fitted, calm, E));
    }
}
