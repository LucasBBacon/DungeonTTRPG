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
/// The armour costs (M1-17c Task 3; AR 6.1, AR 7.1, AR 7.3, AR 16.3; lead's calls 1-6): Weighty (worn heavy armour, speed
/// less <see cref="ArmourTuning.HeavySpeedPenalty"/>) and Strained (below the worn armour's or active shield's Strength
/// threshold, speed less <see cref="ArmourTuning.StrainedSpeedPenalty"/>, once) in the <c>speed</c> base, before the
/// halving, <c>zero</c> and the floor; <see cref="Armour.HeavySpeedPenalty"/> and the worn-heavy half of
/// <see cref="Armour.CountsAsHeavy"/>.
/// <para>
/// Fixtures: as <see cref="ArmourStrainTests"/>, plus a <c>halve</c> and a <c>zero</c> speed condition (the zero record as
/// <see cref="EffectFoldTests"/>'s). H is a party unit on <see cref="Fixtures.Stats"/> with the given Strength and
/// effects; E is an enemy on <see cref="Fixtures.EnemyStats"/> with the given Strength.
/// </para>
/// </summary>
public class ArmourCostsTests
{
    private const string ConditionStrength = "cond.test.strength.plus2";
    private const string GearStrength = "gear.test.strength.plus1";
    private const string HalveSpeed = "test.halve.speed";
    private const string ZeroSpeed = "test.zero.speed";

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

    private static readonly RulesContext Rules = ItemFixtures.Rules(
        [
            .. StrengthRecords,
            Def(HalveSpeed, "condition", """{"target": "speed", "halve": true}"""),
            Def(ZeroSpeed, "condition", """{"target": "speed", "zero": true}"""),
        ]);

    private static readonly RulesContext HeavyShieldRules = RulesContext.Create(
        ItemFixtures.RepositoryWith(
            ("items/families.json", t => t.Replace(
                "\"id\": \"family.shield\", \"category\": \"shield\", \"wave\": \"M1\", \"strengthClass\": \"none\"",
                "\"id\": \"family.shield\", \"category\": \"shield\", \"wave\": \"M1\", \"strengthClass\": \"heavy\"",
                StringComparison.Ordinal)),
            ("effects/effects.json", _ => "{\"effects\": [" + string.Join(", ", StrengthRecords) + "]}")),
        items: ItemFixtures.All);

    private static ItemDefinition Record(RulesContext rules, string id) =>
        rules.FindItem(id) ?? throw new ArgumentException($"No item {id}.", nameof(id));

    // H (party, Strength as given, the effects on it) and E (enemy, Strength as given), out of combat, holding items.
    private static GameState State(
        RulesContext rules, int strength, string[] effects, int enemyStrength, params (string Record, ItemLocation At)[] items)
    {
        var stats = Fixtures.Stats with { Abilities = Fixtures.Stats.Abilities.With(Ability.Strength, strength) };
        var enemyStats = Fixtures.EnemyStats with
        {
            Abilities = Fixtures.EnemyStats.Abilities.With(Ability.Strength, enemyStrength),
        };
        var s = GameState.Create(
            GridMap.Parse("....."),
            [
                new Unit(H, new GridPos(0, 0), Faction.Party, [], stats, Fixtures.FullHp),
                new Unit(E, new GridPos(4, 0), Faction.Enemy, [], enemyStats, 12),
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
        State(rules, strength, [], 0, items);

    private static (string, ItemLocation) Worn(string record, UnitId? unit = null) => (record, new ArmourSlot(unit ?? H));

    private static (string, ItemLocation) Held(string record, WeaponSetId set) => (record, new WeaponSetSlot(H, set, Hand.Off));

    private static (string, ItemLocation) Packed(string record) => (record, new CarriedBy(H));

    private static long Speed(RulesContext rules, GameState s, UnitId unit) => Effects.Number(rules, s, unit, "speed");

    // The speed table's rows, by name: the rules and H's state.
    private static (RulesContext Rules, GameState State) Row(string row) => row switch
    {
        "unarmoured" => (Rules, State(Rules, 0)),
        "leather" => (Rules, State(Rules, 0, Worn(Leather))),
        "hide" => (Rules, State(Rules, 0, Worn(Hide))),
        "chain_shirt" => (Rules, State(Rules, 0, Worn(ChainShirt))),
        "chain_mail_str_1" => (Rules, State(Rules, 1, Worn(ChainMail))),
        "chain_mail_str_0" => (Rules, State(Rules, 0, Worn(ChainMail))),
        "chain_mail_str_0_gear_plus_1" => (Rules, State(Rules, 0, [GearStrength], 0, Worn(ChainMail))),
        "chain_mail_str_0_condition_plus_2" => (Rules, State(Rules, 0, [ConditionStrength], 0, Worn(ChainMail))),
        "heavy_shield_set_A_off_str_0" => (HeavyShieldRules, State(HeavyShieldRules, 0, Held(Shield, WeaponSetId.A))),
        "heavy_shield_set_B_off_str_0" => (HeavyShieldRules, State(HeavyShieldRules, 0, Held(Shield, WeaponSetId.B))),
        "chain_mail_and_heavy_shield_set_A_off_str_0" =>
            (HeavyShieldRules, State(HeavyShieldRules, 0, Worn(ChainMail), Held(Shield, WeaponSetId.A))),
        _ => throw new ArgumentOutOfRangeException(nameof(row), row, "Not a row."),
    };

    public static TheoryData<string, long> SpeedRows() => new()
    {
        // pin: passes at HEAD (no worn heavy armour, no threshold); positive control: the chain mail rows.
        { "unarmoured", 6 },
        { "leather", 6 },
        { "hide", 6 },
        { "chain_shirt", 6 },

        // Weighty only.
        { "chain_mail_str_1", 5 },

        // Weighty and Strained.
        { "chain_mail_str_0", 3 },

        // Gear Strength counts (open questions ruling 1).
        { "chain_mail_str_0_gear_plus_1", 5 },

        // Condition Strength does not.
        { "chain_mail_str_0_condition_plus_2", 3 },

        // The active shield strains; it is not Weighty.
        { "heavy_shield_set_A_off_str_0", 4 },

        // pin: passes at HEAD (the shield is not in the active set); positive control: the set A row.
        { "heavy_shield_set_B_off_str_0", 6 },

        // One Strained penalty however many items strain (AR 7.1).
        { "chain_mail_and_heavy_shield_set_A_off_str_0", 3 },
    };

    [Theory]
    [MemberData(nameof(SpeedRows))]
    public void The_speed_table(string row, long speed)
    {
        var (rules, s) = Row(row);
        Assert.Equal(speed, Speed(rules, s, H));
    }

    [Theory]
    [MemberData(nameof(SpeedRows))]
    public void Speed_takes_the_strained_penalty_iff_IsStrained(string row, long speed)
    {
        // Review Focus 1 and critic S4: speed and IsStrained go through one Armour.Strains, and Weighty is HeavySpeedPenalty.
        _ = speed;
        var (rules, s) = Row(row);
        long weighty = Armour.HeavySpeedPenalty(rules, s, H);
        long strained = Armour.IsStrained(rules, s, H) ? rules.Armour.StrainedSpeedPenalty : 0;
        Assert.Equal(strained, checked(6 - weighty - Speed(rules, s, H)));
    }

    [Theory]
    [InlineData("chain_mail_str_0", true)]
    [InlineData("chain_mail_str_1", true)]
    [InlineData("chain_shirt", false)]
    [InlineData("hide", false)]
    [InlineData("leather", false)]
    [InlineData("none", false)]
    [InlineData("chain_mail_in_the_pack", false)]
    [InlineData("seam_worn_chain_mail", true)]
    [InlineData("seam_natural", false)]
    public void CountsAsHeavy_is_worn_heavy_only(string row, bool heavy)
    {
        var (rules, s, unit) = row switch
        {
            "chain_mail_str_0" => (Rules, State(Rules, 0, Worn(ChainMail)), H),
            "chain_mail_str_1" => (Rules, State(Rules, 1, Worn(ChainMail)), H),
            "chain_shirt" => (Rules, State(Rules, 0, Worn(ChainShirt)), H),
            "hide" => (Rules, State(Rules, 0, Worn(Hide)), H),
            "leather" => (Rules, State(Rules, 0, Worn(Leather)), H),
            "none" => (Rules, State(Rules, 0), H),
            "chain_mail_in_the_pack" => (Rules, State(Rules, 0, Packed(ChainMail)), H),
            "seam_worn_chain_mail" =>
                (Rules.WithMonsterArmour([new MonsterArmour(E, Record(Rules, ChainMail), null, null)]), State(Rules, 0), E),
            "seam_natural" => (Rules.WithMonsterArmour([new MonsterArmour(E, null, -2, null)]), State(Rules, 0), E),
            _ => throw new ArgumentOutOfRangeException(nameof(row), row, "Not a row."),
        };
        Assert.Equal(heavy, Armour.CountsAsHeavy(rules, s, unit));
        Assert.Equal(heavy ? rules.Armour.HeavySpeedPenalty : 0, Armour.HeavySpeedPenalty(rules, s, unit));
    }

    [Theory]
    [InlineData("chain_mail", -5, 5, 5)]
    [InlineData("chain_shirt", 0, 10, 0)]
    [InlineData("hide", 0, 10, 0)]
    [InlineData("leather", 0, 10, 0)]
    [InlineData("none", 0, 10, 0)]
    [InlineData("seam_worn_chain_mail", -5, 5, 5)]
    [InlineData("seam_natural", 0, 10, 0)]
    public void Clatter_costs_stealth_and_passive_stealth(string row, long stealth, long passive, int clatter)
    {
        // M1-17c Task 4 (AR 7.3, lead's call 9): a unit that counts as heavy has HeavyStealthPenalty less on the stealth
        // base, so the check and the passive both pay. Str 1 everywhere, so nothing is Strained. The other skills (and
        // Acrobatics and Athletics in particular) are read against the unarmoured unit and do not move.
        // pin: the non-heavy rows pass at HEAD; positive control: the chain mail rows.
        var (rules, s, unit) = row switch
        {
            "chain_mail" => (Rules, State(Rules, 1, [], 1, Worn(ChainMail)), H),
            "chain_shirt" => (Rules, State(Rules, 1, [], 1, Worn(ChainShirt)), H),
            "hide" => (Rules, State(Rules, 1, [], 1, Worn(Hide)), H),
            "leather" => (Rules, State(Rules, 1, [], 1, Worn(Leather)), H),
            "none" => (Rules, State(Rules, 1, [], 1), H),
            "seam_worn_chain_mail" =>
                (Rules.WithMonsterArmour([new MonsterArmour(E, Record(Rules, ChainMail), null, null)]), State(Rules, 1, [], 1), E),
            "seam_natural" => (Rules.WithMonsterArmour([new MonsterArmour(E, null, -2, null)]), State(Rules, 1, [], 1), E),
            _ => throw new ArgumentOutOfRangeException(nameof(row), row, "Not a row."),
        };
        Assert.Equal(stealth, Effects.Number(rules, s, unit, StatIds.Number(Skill.Stealth)));
        Assert.Equal(passive, Effects.Number(rules, s, unit, "passiveStealth"));
        Assert.Equal(clatter, Armour.Clatter(rules, s, unit));
        // Clatter applies to CountsAsHeavy units (AR 6.1, AR 7.3), at the tuning's value.
        Assert.Equal(clatter != 0, Armour.CountsAsHeavy(rules, s, unit));
        Assert.Equal(Armour.CountsAsHeavy(rules, s, unit) ? rules.Armour.HeavyStealthPenalty : 0, clatter);

        var bare = State(Rules, 1, [], 1);
        foreach (var skill in Enum.GetValues<Skill>().Where(k => k != Skill.Stealth))
        {
            Assert.Equal(
                Effects.Number(Rules, bare, unit, StatIds.Number(skill)),
                Effects.Number(rules, s, unit, StatIds.Number(skill)));
        }
    }

    [Fact]
    public void The_public_queries_throw_for_a_unit_not_in_the_state()
    {
        var s = State(Rules, 0);
        Assert.Throws<ArgumentException>(() => Armour.CountsAsHeavy(Rules, s, new UnitId(9)));
        Assert.Throws<ArgumentException>(() => Armour.HeavySpeedPenalty(Rules, s, new UnitId(9)));
        Assert.Throws<ArgumentException>(() => Armour.Clatter(Rules, s, new UnitId(9)));
    }

    [Fact]
    public void Halve_and_zero_apply_after_the_armour_penalties()
    {
        // Review Focus 2: the penalties sit in the base, then one halving (rounding down), then zero, then the floor 0.
        Assert.Equal(1, Speed(Rules, State(Rules, 0, [HalveSpeed], 0, Worn(ChainMail)), H)); // floor(3 / 2)
        Assert.Equal(2, Speed(Rules, State(Rules, 1, [HalveSpeed], 0, Worn(ChainMail)), H)); // floor(5 / 2)
        Assert.Equal(0, Speed(Rules, State(Rules, 0, [ZeroSpeed], 0, Worn(ChainMail)), H));
    }

    [Fact]
    public void The_monster_seam_reads_as_AC_does()
    {
        // Review Focus 6 and lead's call 4: an entry decides alone; natural armour is never Weighty or Strained.
        var mail = Record(Rules, ChainMail);
        var calm = State(Rules, 0);
        var strong = State(Rules, 0, [], 1);
        Assert.Equal(3, Speed(Rules.WithMonsterArmour([new MonsterArmour(E, mail, null, null)]), calm, E));
        Assert.Equal(5, Speed(Rules.WithMonsterArmour([new MonsterArmour(E, mail, null, null)]), strong, E));
        Assert.Equal(6, Speed(Rules.WithMonsterArmour([new MonsterArmour(E, null, -2, null)]), calm, E));
        Assert.Equal(
            6,
            Speed(Rules.WithMonsterArmour([new MonsterArmour(E, Record(Rules, ChainShirt), null, Record(Rules, Shield))]), calm, E));

        // The all-null entry wins over the chain mail in E's own armour slot; without the entry the slot counts.
        var mailed = State(Rules, 0, Worn(ChainMail, E));
        Assert.Equal(6, Speed(Rules.WithMonsterArmour([new MonsterArmour(E, null, null, null)]), mailed, E));
        Assert.Equal(3, Speed(Rules, mailed, E));
    }

    [Fact]
    public void Movement_reads_the_armoured_speed()
    {
        var strong = ItemFixtures.Fight(State(Rules, 1, Worn(ChainMail)), H, E);
        Assert.Equal(5, Turns.MovementLeft(Rules, strong, H));
        Assert.Equal(2, Turns.StandCost(Rules, strong, H));

        var weak = ItemFixtures.Fight(State(Rules, 0, Worn(ChainMail)), H, E);
        Assert.Equal(3, Turns.MovementLeft(Rules, weak, H));
        Assert.Equal(1, Turns.StandCost(Rules, weak, H));
    }

    [Fact]
    public void Speed_throws_as_AC_does_for_a_bad_armour_slot()
    {
        // Review Focus 3: a non-armour record in the armour slot throws on every speed read, as on AC.
        var s = State(Rules, 0, Worn(Longsword));
        var ac = Assert.Throws<InvalidOperationException>(() => Armour.VisibleAC(Rules, s, H));
        Assert.Contains(Longsword, ac.Message, StringComparison.Ordinal);
        var speed = Assert.Throws<InvalidOperationException>(() => Speed(Rules, s, H));
        Assert.Contains(Longsword, speed.Message, StringComparison.Ordinal);

        // An item in the active off hand whose record the rules lack throws too.
        var held = State(Rules, 0, (Longsword, new WeaponSetSlot(H, WeaponSetId.A, Hand.Off)));
        var unknown = Assert.Throws<InvalidOperationException>(() => Speed(RulesContext.Empty, held, H));
        Assert.Contains(Longsword, unknown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Empty_rules_read_six()
    {
        // pin: passes at HEAD; positive control: The_speed_table's chain mail rows.
        Assert.Equal(6, Speed(RulesContext.Empty, Fixtures.RingState(), Fixtures.Hero));
    }
}
