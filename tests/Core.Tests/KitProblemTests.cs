using Dungeon.Core.ClassModel;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.ClassModel.KitProblemKind;
using static Dungeon.Core.Tests.ClassRecordKit;
using static Dungeon.Core.Tests.KitFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-19c Task 2: <see cref="Kits.Problems"/> and <see cref="Kits.ArmourClasses"/>, the list that the V21 checks and
/// <see cref="Kits.Issue"/> both read (SK 4.2).
/// </summary>
public class KitProblemTests
{
    private const string Hammer = "\"main\": \"item.weapon.warhammer\"";

    private static KitProblem[] ProblemsOf(RulesContext rules, string classId = ClassFixtures.VanguardId, Abilities? array = null)
    {
        var held = rules.FindClass(classId)!;
        return [.. Kits.Problems(rules, held, rules.FindKitOf(classId)!, array ?? held.SuggestedArray)];
    }

    private static (KitProblemKind, string)[] KindsOf(params (string File, Func<string, string> Edit)[] edits) =>
        [.. ProblemsOf(Rules(edits)).Select(p => (p.Kind, p.Field))];

    [Fact]
    public void The_Vanguard_kit_has_no_problem() => Assert.Empty(ProblemsOf(ClassFixtures.Rules));

    /// <summary>One row for each kind, alone in its list where the kind can stand alone, with its field and text.</summary>
    [Theory]
    [InlineData(KitsFile, SetB, "\"B\": {\"main\": \"item.weapon.greataxe\", \"off\": \"item.shield.shield\"}",
        SetIllegal, "sets.B", "\"item.weapon.greataxe\" beside \"item.shield.shield\" is not a legal set: HandBlocked (W 11.1).")]
    [InlineData(ClassesKind.File, "\"armourTraining\": \"heavy\"", "\"armourTraining\": \"medium\"",
        ArmourUntrained, "armour", "\"class.vanguard\" is not trained in \"item.armour.chain_mail\".")]
    [InlineData(ClassesKind.File, "\"shields\": true", "\"shields\": false",
        ShieldUntrained, "sets.A.off", "\"class.vanguard\" is not trained in \"item.shield.shield\".")]
    [InlineData(KitsFile, SetB, "\"B\": {\"main\": \"item.weapon.greatclub\"}",
        OneDamageType, "sets", "the weapons deal 1 physical damage types; a kit has at least 2.")]
    [InlineData(KitsFile, SetB, "\"B\": {\"main\": \"item.weapon.dagger\"}",
        NoVerb, "sets.B", "no weapon of the set has a verb that works in its hand.")]
    [InlineData(KitsFile, SetB, "\"B\": {\"main\": \"item.weapon.longsword\"}",
        NoOnHitVerb, "sets.B", "no weapon of the set has an on-hit verb with a payable Empower line, which \"feature.vanguard.practised_hand\" applies.")]
    [InlineData(EmpowerKind.File, "\"verb.cleave\", \"wave\": \"M1\", \"tags\": [\"geometry\", \"accuracy\"], \"payable\": true", "\"verb.cleave\", \"wave\": \"M1\", \"tags\": [\"geometry\", \"accuracy\"], \"payable\": false",
        NoOnHitVerb, "sets.B", "no weapon of the set has an on-hit verb with a payable Empower line, which \"feature.vanguard.practised_hand\" applies.")]
    [InlineData(ClassesKind.File, "\"fallbackDamageTypes\": [\"bludgeoning\", \"slashing\"]", "\"fallbackDamageTypes\": [\"piercing\"]",
        NoFallbackDamage, "sets", "no weapon deals a fallback damage type of \"class.vanguard\".")]
    [InlineData(KitsFile, "\"acFloor\": 16", "\"acFloor\": 19",
        AcBelowFloor, "acFloor", "the better set has AC 18, below the kit's 19.")]
    public void Each_problem_is_reported_alone(string file, string from, string to, KitProblemKind kind, string field, string text)
    {
        var problem = Assert.Single(ProblemsOf(Rules(Swap(file, from, to))));
        Assert.Equal(new KitProblem(kind, field, text), problem);
    }

    [Fact]
    public void An_untrained_weapon_is_reported_for_each_set() =>
        Assert.Equal(
            [(WeaponUntrained, "sets.A.main"), (WeaponUntrained, "sets.B.main")],
            KindsOf(Swap(ClassesKind.File, "\"martial\": \"all\"", "\"martial\": \"none\"")));

    /// <summary>
    /// A Strength of -1 strains the greataxe and the chain mail (threshold +1) and nothing else: Strain is asked once, not again
    /// as a missing verb, and it does not lower AC (AR 7.1).
    /// </summary>
    [Fact]
    public void A_Strength_minus_one_arrangement_reports_Strained_and_nothing_else()
    {
        var problems = ProblemsOf(ClassFixtures.Rules, array: new Abilities(-1, 3, 2, 0, 1, 1));
        Assert.Equal(
            [
                new KitProblem(Strained, "sets.B.main", "\"item.weapon.greataxe\" strains a Strength of -1."),
                new KitProblem(Strained, "armour", "\"item.armour.chain_mail\" strains a Strength of -1."),
            ],
            problems);
    }

    /// <summary>The loader lets any item into a hand, so every question asked of a set must stand a potion there.</summary>
    [Fact]
    public void A_set_holding_a_non_weapon_reports_SetIllegal_and_does_not_throw() =>
        Assert.Equal(
            [(SetIllegal, "sets.A"), (SetIllegal, "sets.B"), (OneDamageType, "sets"), (NoVerb, "sets.A"), (NoVerb, "sets.B"), (NoFallbackDamage, "sets")],
            KindsOf(
                Kit(Hammer, "\"main\": \"item.armour.chain_mail\""), Kit("\"main\": \"item.weapon.greataxe\"", "\"main\": \"item.potion.healing\"")));

    /// <summary>
    /// SK 9.2 (d): Nick counts only in an off hand beside a light main hand, and a shield's bash is no weapon verb. The third row
    /// is the same dagger where its verb works, but Nick is of the off-hand attack, and a longbow's Aim of the attack: neither
    /// is on a hit. Beside a Cleave the dagger's set has one.
    /// </summary>
    [Theory]
    [InlineData("{\"main\": \"item.weapon.dagger\"}", NoVerb)]
    [InlineData("{\"main\": \"item.weapon.dagger\", \"off\": \"item.shield.shield\"}", NoVerb)]
    [InlineData("{\"main\": \"item.weapon.dagger\", \"off\": \"item.weapon.dagger\"}", NoOnHitVerb)]
    [InlineData("{\"main\": \"item.weapon.longbow\"}", NoOnHitVerb)]
    [InlineData("{\"main\": \"item.weapon.handaxe\"}", null)]
    [InlineData("{\"main\": \"item.weapon.handaxe\", \"off\": \"item.weapon.dagger\"}", null)]
    [InlineData("{\"main\": \"item.weapon.dagger\", \"off\": \"item.weapon.handaxe\"}", null)]
    public void A_verb_counts_where_the_weapon_is_held(string setB, KitProblemKind? problem) =>
        Assert.Equal(problem is { } kind ? [(kind, "sets.B")] : [], KindsOf(Kit(SetB, "\"B\": " + setB)));

    /// <summary>
    /// The on-hit verb is asked of a class that applies a free line, itself or by a pick its ladder offers (VG 7.10), whichever
    /// record names the kind.
    /// </summary>
    [Theory]
    [InlineData(null, null, false)]
    [InlineData(ClassesKind.File, "\"cost.free.momentum\"", true)]
    [InlineData(TalentsKind.File, "\"stand.free\"", true)]
    public void An_on_hit_verb_is_asked_where_a_free_line_is_applied(string? file, string? beside, bool asked) =>
        Assert.Equal(
            asked ? [(NoOnHitVerb, "sets.B")] : [],
            KindsOf(
                [
                    Kit(SetB, "\"B\": {\"main\": \"item.weapon.longsword\"}"),
                    Swap(SubclassesKind.File, "\"cost.free.empower\"", "\"save.disadvantage\""),
                    .. file is null ? [] : new[] { Swap(file, beside!, beside + ", \"cost.free.empower\"") },
                ]));

    /// <summary>A verb without any Empower line gives Practised Hand nothing to apply, as one whose line is not payable does.</summary>
    [Fact]
    public void An_on_hit_verb_without_an_Empower_line_does_not_count() =>
        Assert.Equal(
            [(NoOnHitVerb, "sets.B")],
            KindsOf((EmpowerKind.File, text =>
            {
                int from = text.IndexOf("  {\"verbId\": \"verb.cleave\"", StringComparison.Ordinal);
                int to = text.IndexOf("  {\"verbId\": \"verb.lunge\"", StringComparison.Ordinal);
                Assert.True(from >= 0 && to > from);
                return text[..from] + text[to..];
            })));

    /// <summary>Set A is asked as set B is, and a set with an on-hit verb answers for itself alone.</summary>
    [Fact]
    public void Set_A_is_asked_too() =>
        Assert.Equal(
            [(NoOnHitVerb, "sets.A")],
            KindsOf(Kit(Hammer, "\"main\": \"item.weapon.longsword\""), Kit(SetB, "\"B\": {\"main\": \"item.weapon.greatclub\"}")));

    /// <summary>The Weaponmaster is no pick of a class whose ladder offers another subclass, so its Practised Hand asks nothing.</summary>
    [Fact]
    public void A_subclass_that_the_class_does_not_offer_asks_nothing()
    {
        const string Offered = "[\"subclass.vanguard.weaponmaster\"], \"recommended\": \"subclass.vanguard.weaponmaster\"";
        Assert.Empty(KindsOf(
            Kit(SetB, "\"B\": {\"main\": \"item.weapon.longsword\"}"),
            Append(SubclassesKind.File, "{\"id\": \"subclass.test\", \"wave\": \"M1\", \"mechanicIds\": [\"a\"], \"features\": [{\"id\": \"feature.test.spare\", \"level\": 3, \"pool\": \"pool.practised_hand\", \"effectKinds\": [\"save.disadvantage\"], \"subject\": \"hitTarget\", \"trigger\": \"onHit\"}]}"),
            Append(
                "strings/en.json", Row("subclass.test.name", "Fixture subclass", "name"), Row("subclass.test.preview", "Fixture.", "line"),
                Row("feature.test.spare.name", "Fixture spare", "name"), Row("feature.test.spare.text", "Fixture.", "line")),
            Swap(ClassesKind.File, Offered, Offered.Replace("vanguard.weaponmaster", "test", StringComparison.Ordinal))));
    }

    /// <summary>SK 5's type lists leave the bash out: two bludgeoning weapons and a shield of another type are still one type.</summary>
    [Fact]
    public void A_shields_bash_is_not_a_damage_type_of_the_kit() =>
        Assert.Equal(
            [(OneDamageType, "sets")],
            KindsOf(
                Kit(SetB, "\"B\": {\"main\": \"item.weapon.greatclub\"}"),
                Swap("items/items.json", "\"bash\": {\"dice\": [\"1d4\"], \"damageType\": \"bludgeoning\"", "\"bash\": {\"dice\": [\"1d4\"], \"damageType\": \"piercing\"")));

    /// <summary>
    /// The AC of a kit that cannot be placed or worn is not asked; an untrained weapon or Strain does not stop it. The better set
    /// decides (AR-20: "the best sustained AC it can reach").
    /// </summary>
    [Fact]
    public void The_AC_is_asked_of_a_kit_that_can_be_worn()
    {
        var floor = Kit("\"acFloor\": 16", "\"acFloor\": 19");
        Assert.Equal([(ShieldUntrained, "sets.A.off")], KindsOf(floor, Swap(ClassesKind.File, "\"shields\": true", "\"shields\": false")));
        Assert.Equal(
            [(WeaponUntrained, "sets.A.main"), (WeaponUntrained, "sets.B.main"), (AcBelowFloor, "acFloor")],
            KindsOf(floor, Swap(ClassesKind.File, "\"martial\": \"all\"", "\"martial\": \"none\"")));
        Assert.Empty(KindsOf(Kit("\"acFloor\": 16", "\"acFloor\": 18"))); // set B's 16 is below it
    }

    [Fact]
    public void An_AC_below_eleven_is_reported_beside_the_kits_own_floor()
    {
        var rules = Rules([.. OtherKit(acFloor: 11), Swap("items/armour.json", "\"light\": [12,", "\"light\": [11,")]);
        Assert.Empty(ProblemsOf(rules, ClassFixtures.OtherId));
        Assert.Equal(
            [
                new KitProblem(AcBelowFloor, "acFloor", "the better set has AC 10, below the kit's 11."),
                new KitProblem(AcBelowLowest, "acFloor", "the better set has AC 10, below 11, the lowest a party member may have (AR-20)."),
            ],
            ProblemsOf(rules, ClassFixtures.OtherId, new Abilities(3, -1, 1, 0, 2, 1)));
    }

    /// <summary>Heavy armour ignores Dexterity and Strain keeps AC, so the array never moves the Vanguard's.</summary>
    [Fact]
    public void Chain_mail_gives_18_and_16_in_every_arrangement()
    {
        var rules = ClassFixtures.Rules;
        var held = rules.FindClass(ClassFixtures.VanguardId)!;
        var arrays = HeroCreation.Arrangements(held);

        Assert.Equal(360, arrays.Length);
        Assert.Equal(360, arrays.Distinct().Count());
        Assert.Contains(held.SuggestedArray, arrays);
        Assert.Equal((new Abilities(-1, 0, 1, 1, 2, 3), new Abilities(3, 2, 1, 1, 0, -1)), (arrays[0], arrays[^1]));
        var kit = rules.FindKitOf(held.Id)!;
        Assert.All(arrays, a => Assert.Equal((18L, 16L), Kits.ArmourClasses(rules, held, kit, a)));
    }

    [Fact]
    public void Another_class_or_array_is_the_callers_mistake()
    {
        var rules = Rules(OtherKit());
        var (vanguard, other) = (rules.FindClass(ClassFixtures.VanguardId)!, rules.FindClass(ClassFixtures.OtherId)!);
        var kit = rules.FindKitOf(ClassFixtures.VanguardId)!;

        var ex = Assert.Throws<ArgumentException>(() => Kits.Problems(rules, other, kit, other.SuggestedArray));
        Assert.StartsWith("\"kit.vanguard\" is the kit of \"class.vanguard\", not of \"class.other\".", ex.Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => Kits.Problems(rules, vanguard, kit, new Abilities(5, 5, 5, 5, 5, 5)));
    }
}
