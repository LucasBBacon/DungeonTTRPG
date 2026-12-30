using System.Collections.Immutable;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Content;
using Dungeon.Core.Validation;
using Dungeon.Core.Validation.Checks;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-21a: the checks on the talents and the subclasses (CL 12.2; VG 7.9, 13.2). Each passes on the repository's content and
/// fails on a fixture that still loads, so the check is what catches it.
/// </summary>
public class PickCheckTests
{
    private const string Abilities = "abilities/abilities.json";
    private const string Classes = ClassesKind.File;
    private const string Subclasses = SubclassesKind.File;
    private const string Talents = TalentsKind.File;
    private const string Hand = "\"pool\": \"pool.practised_hand\", \"effectKinds\": [\"cost.free.empower\"], \"subject\": \"hitTarget\", \"trigger\": \"onHit\"";

    [Theory]
    [InlineData("content.CL122.SubclassCopiesBaseLean")]
    [InlineData("content.CL122.SubclassAddsPool")]
    [InlineData("content.VG132.TurnAllowanceNoDamage")]
    public void Each_check_is_registered_and_passes_on_the_repository_content(string id)
    {
        var check = Assert.Single(StaticChecks.All, c => c.Id.Value == id);
        Assert.NotNull(Catalogue.Content.Find<CheckRow>(id));
        Assert.Empty(check.Run(Catalogue.Content));
    }

    // A result is cached by the digest of the files a check declares, so each names every file it looks at.
    [Fact]
    public void Each_check_declares_the_files_it_reads()
    {
        Assert.Equal<string>([Classes, Subclasses], new SubclassCopiesBaseLeanCheck().Reads);
        Assert.Equal<string>([Classes, Subclasses, PoolsKind.File, OptionsKind.File], new SubclassAddsPoolCheck().Reads);
        Assert.Equal<string>([Classes, PoolsKind.File, Subclasses, Talents, Abilities], new TurnAllowanceNoDamageCheck().Reads);
    }

    // --- SubclassCopiesBaseLean ---

    [Theory]
    [InlineData("\"surge\"", 0)]
    [InlineData("\"free_empower\", \"momentum\"", 1)]
    public void A_subclass_that_introduces_a_mechanic_of_its_class_fails(string ids, int at) =>
        Fails(
            new SubclassCopiesBaseLeanCheck(), Subclasses, $"$.subclasses[0].mechanicIds[{at}]", "which \"class.vanguard\" has at level 1 (CL 7.3)",
            Swap(Subclasses, "\"free_empower\"", ids));

    /// <summary>Each class that offers the subclass is held to its own list: the second one alone has the mechanic.</summary>
    [Fact]
    public void A_subclass_is_compared_with_every_class_that_offers_it() =>
        Fails(
            new SubclassCopiesBaseLeanCheck(), Subclasses, "$.subclasses[0].mechanicIds[0]", "which \"class.test\" has at level 1",
            SecondClass(c => c.Replace("\"hold_the_line\"", "\"free_empower\"", StringComparison.Ordinal)));

    [Fact]
    public void A_subclass_that_no_class_offers_is_not_compared() =>
        Assert.Empty(RunWith(new SubclassCopiesBaseLeanCheck(), [], Spare("\"surge\"", Hand)));

    /// <summary>A second subclass of the same ladder is reported at its own path.</summary>
    [Fact]
    public void A_later_subclass_of_the_ladder_is_reported_at_its_own_path() =>
        Fails(
            new SubclassCopiesBaseLeanCheck(), Subclasses, "$.subclasses[1].mechanicIds[0]", "\"subclass.test\" introduces \"surge\"",
            [.. Spare("\"surge\"", Hand), Swap(Classes, Offered, OfferedWithSpare)]);

    // --- SubclassAddsPool ---

    [Fact]
    public void A_subclass_feature_with_a_named_pool_its_class_lacks_fails() =>
        Fails(
            new SubclassAddsPoolCheck(), Subclasses, "$.subclasses[0].features[0].pool", "spends \"pool.test\", which \"class.vanguard\" does not have",
            Append(PoolsKind.File, "  {\"id\": \"pool.test\", \"kind\": \"named\", \"refill\": \"rest\", \"max\": {\"byLevel\": [1, 1, 1]}}"),
            Swap(Subclasses, "\"pool.practised_hand\"", "\"pool.test\""));

    /// <summary>Each class that offers the subclass is asked: the second one alone lacks the pool.</summary>
    [Fact]
    public void A_subclass_pool_is_asked_of_every_class_that_offers_it() =>
        Fails(
            new SubclassAddsPoolCheck(), Subclasses, "$.subclasses[0].features[0].pool", "which \"class.test\" does not have",
            [
                Append(PoolsKind.File, "  {\"id\": \"pool.test\", \"kind\": \"named\", \"refill\": \"rest\", \"max\": {\"byLevel\": [1, 1, 1]}}"),
                Swap(Classes, "\"pool.techniques\", \"pool.surge\"],", "\"pool.techniques\", \"pool.surge\", \"pool.test\"],"),
                .. SecondClass(),
                Swap(Subclasses, "\"pool.practised_hand\"", "\"pool.test\""),
            ]);

    [Fact]
    public void A_subclass_feature_with_a_pool_of_its_class_passes() =>
        Assert.Empty(RunWith(new SubclassAddsPoolCheck(), [], Swap(Subclasses, "\"pool.practised_hand\"", "\"pool.techniques\"")));

    [Fact]
    public void A_subclass_feature_with_a_button_fails() =>
        Fails(
            new SubclassAddsPoolCheck(), Subclasses, "$.subclasses[0].features[0].ability", "adds the button \"ability.vanguard.onslaught\"",
            Swap(Subclasses, Hand, "\"pool\": \"pool.surge\", \"effectKinds\": [\"action.extra\"], \"subject\": \"self\", \"trigger\": \"ownTurn\", \"ability\": \"ability.vanguard.onslaught\""));

    [Fact]
    public void Every_feature_of_a_subclass_is_read() =>
        Fails(
            new SubclassAddsPoolCheck(), Subclasses, "$.subclasses[0].features[1].ability", "\"feature.test.button\" adds the button",
            Swap(Subclasses, Hand + "}", Hand + "}, {\"id\": \"feature.test.button\", \"level\": 3, \"pool\": \"pool.surge\", \"effectKinds\": [\"action.extra\"], \"subject\": \"self\", \"trigger\": \"ownTurn\", \"ability\": \"ability.vanguard.onslaught\"}"),
            Append("strings/en.json", Row("feature.test.button.name", "Fixture button", "name"), Row("feature.test.button.text", "Fixture.", "line")));

    /// <summary>
    /// An own-turn use that links no ability yet is held to the rule of an option: nothing of the class spends Techniques on its
    /// own turn, nor an allowance, and Onslaught spends its pool so.
    /// </summary>
    [Theory]
    [InlineData("pool.techniques", true)]
    [InlineData("pool.practised_hand", true)]
    [InlineData("pool.surge", false)]
    public void A_subclass_feature_used_on_the_heros_own_turn_is_a_button_unless_its_class_has_one(string pool, bool fails)
    {
        var edit = Swap(Subclasses, Hand, $"\"pool\": \"{pool}\", \"effectKinds\": [\"action.extra\"], \"subject\": \"self\", \"trigger\": \"ownTurn\"");
        if (fails)
        {
            Fails(
                new SubclassAddsPoolCheck(), Subclasses, "$.subclasses[0].features[0].trigger",
                $"\"feature.vanguard.practised_hand\" is used as ownTurn, as nothing of \"class.vanguard\" that spends \"{pool}\" is; a subclass adds no button (CL 12.2).", edit);
        }
        else
        {
            Assert.Empty(RunWith(new SubclassAddsPoolCheck(), [], edit));
        }
    }

    /// <summary>Where the class lacks the named pool of such a use, the pool alone fails.</summary>
    [Fact]
    public void An_own_turn_use_of_a_pool_the_class_lacks_fails_for_the_pool_alone() =>
        Fails(
            new SubclassAddsPoolCheck(), Subclasses, "$.subclasses[0].features[0].pool", "spends \"pool.test\"",
            Append(PoolsKind.File, TestPool),
            Swap(Subclasses, Hand, "\"pool\": \"pool.test\", \"effectKinds\": [\"action.extra\"], \"subject\": \"self\", \"trigger\": \"ownTurn\""));

    [Fact]
    public void An_option_on_a_subclass_feature_is_no_button() =>
        Assert.Empty(RunWith(new SubclassAddsPoolCheck(), [], Swap(Subclasses, Hand, "\"pool\": \"pool.techniques\", \"options\": [\"option.vanguard.hew\"]")));

    /// <summary>Techniques are spent on hits, so a bonus action that spends one is a new button.</summary>
    [Fact]
    public void A_subclass_option_used_as_nothing_of_the_class_is_fails()
    {
        var failure = Assert.Single(RunWith(
            new SubclassAddsPoolCheck(), [Abilities],
            [
                Append(Abilities, "  {\"id\": \"ability.test.kick\", \"kind\": \"limited\", \"cost\": \"bonus\", \"pool\": {\"id\": \"pool.techniques\", \"count\": 1}, \"target\": {\"shape\": \"single\", \"range\": 1}}"),
                .. Option("test.kick", "ability.test.kick", trigger: "bonusAction"),
                Swap(Subclasses, Hand, "\"pool\": \"pool.techniques\", \"options\": [\"option.vanguard.hew\", \"option.test.kick\"]"),
            ]));
        Assert.Equal((Subclasses, "$.subclasses[0].features[0].options[1]"), (failure.File, failure.Field));
        Assert.Contains("\"option.test.kick\" is used as bonusAction, as nothing of \"class.vanguard\" that spends \"pool.techniques\" is", failure.Problem, StringComparison.Ordinal);
    }

    /// <summary>The pool of Onslaught has no option yet, but its feature is used on the hero's own turn, and so may an Art be.</summary>
    [Fact]
    public void A_subclass_option_used_as_the_feature_of_its_pool_passes() =>
        Assert.Empty(RunWith(
            new SubclassAddsPoolCheck(), [Abilities],
            [
                Append(Abilities, "  {\"id\": \"ability.test.art\", \"kind\": \"limited\", \"cost\": \"none\", \"pool\": {\"id\": \"pool.surge\", \"count\": 1}, \"target\": {\"shape\": \"self\"}}"),
                .. Option("test.art", "ability.test.art", trigger: "ownTurn"),
                Swap(OptionsKind.File, "\"option.test.art\", \"pool\": \"pool.techniques\"", "\"option.test.art\", \"pool\": \"pool.surge\""),
                Swap(Subclasses, Hand, "\"pool\": \"pool.surge\", \"options\": [\"option.test.art\"]"),
            ]));

    // An option used on the hero's own turn that spends the pool, and the Weaponmaster's feature that offers it.
    private static (string File, Func<string, string> Edit)[] Art(string pool) =>
    [
        Append(Abilities, $"  {{\"id\": \"ability.test.art\", \"kind\": \"limited\", \"cost\": \"none\", \"pool\": {{\"id\": \"{pool}\", \"count\": 1}}, \"target\": {{\"shape\": \"self\"}}}}"),
        .. Option("test.art", "ability.test.art", trigger: "ownTurn"),
        Swap(OptionsKind.File, "\"option.test.art\", \"pool\": \"pool.techniques\"", $"\"option.test.art\", \"pool\": \"{pool}\""),
        Swap(Subclasses, Hand, $"\"pool\": \"{pool}\", \"options\": [\"option.test.art\"]"),
    ];

    /// <summary>Where the class lacks the pool of an option, the pool alone fails.</summary>
    [Fact]
    public void A_subclass_option_of_a_pool_the_class_lacks_fails_for_the_pool_alone()
    {
        var failure = Assert.Single(RunWith(new SubclassAddsPoolCheck(), [Abilities], [Append(PoolsKind.File, TestPool), .. Art("pool.test")]));
        Assert.Equal((Subclasses, "$.subclasses[0].features[0].pool"), (failure.File, failure.Field));
    }

    /// <summary>How the pool is spent is asked of each class that offers the subclass: the second one alone has no own-turn use of it.</summary>
    [Fact]
    public void A_subclass_option_is_held_to_the_uses_of_each_class_that_offers_it()
    {
        var failure = Assert.Single(RunWith(
            new SubclassAddsPoolCheck(), [Abilities],
            [
                .. SecondClass(c => c
                    .Replace("\"trigger\": \"ownTurn\",\n      \"ability\": \"ability.vanguard.onslaught\"", "\"trigger\": \"techniquePaid\"", StringComparison.Ordinal)
                    .Replace("\"ability.vanguard.onslaught\", ", "", StringComparison.Ordinal)),
                .. Art("pool.surge"),
            ]));
        Assert.Equal((Subclasses, "$.subclasses[0].features[0].options[0]"), (failure.File, failure.Field));
        Assert.Contains("as nothing of \"class.test\" that spends \"pool.surge\" is", failure.Problem, StringComparison.Ordinal);
    }

    // --- TurnAllowanceNoDamage ---

    private const string Harm = "  {\"id\": \"ability.test.harm\", \"kind\": \"limited\", \"cost\": \"bonus\", \"pool\": {\"id\": \"pool.practised_hand\", \"count\": 1}, \"target\": {\"shape\": \"single\", \"range\": 1}, \"damage\": [{\"dice\": \"1d4\", \"type\": \"fire\"}]}";

    [Fact]
    public void A_talent_whose_allowance_pays_for_damage_fails() =>
        Fails(
            new TurnAllowanceNoDamageCheck(), Talents, "$.talents[0].effectKinds[1]", "names \"damage.extraDice\" and spends the turn allowance \"pool.drive_through\"",
            Swap(Talents, "\"collision.enable\", \"forcedMovement.push\", \"shove.free\"", "\"collision.enable\", \"damage.extraDice\", \"shove.free\""));

    [Fact]
    public void A_subclass_feature_whose_allowance_pays_for_damage_fails() =>
        Fails(
            new TurnAllowanceNoDamageCheck(), Subclasses, "$.subclasses[0].features[0].effectKinds[0]", "names \"damage.extraDice\"",
            Swap(Subclasses, "\"cost.free.empower\"", "\"damage.extraDice\""));

    [Fact]
    public void A_class_feature_whose_allowance_pays_for_damage_fails() =>
        Fails(
            new TurnAllowanceNoDamageCheck(), Classes, "$.classes[0].features[3].effectKinds[0]", "names \"damage.extraDice\"",
            Swap(Classes, "\"pool.techniques\", \"pool.surge\"],", "\"pool.techniques\", \"pool.surge\", \"pool.drive_through\"],"),
            Swap(Classes, "\"effectKinds\": [\"momentum.load\", \"cost.free.momentum\"]", "\"pool\": \"pool.drive_through\", \"effectKinds\": [\"damage.extraDice\", \"cost.free.momentum\"]"));

    [Theory]
    [InlineData("\"dice\": \"1d4\"")]
    [InlineData("\"flat\": 3")]
    public void An_allowance_whose_ability_deals_damage_fails(string part) =>
        Fails(
            new TurnAllowanceNoDamageCheck(), Subclasses, "$.subclasses[0].features[0].ability", "\"ability.test.harm\" deals damage",
            Append(Abilities, Harm.Replace("\"dice\": \"1d4\"", part, StringComparison.Ordinal)),
            Swap(Subclasses, "\"hitTarget\", \"trigger\": \"onHit\"", "\"hitTarget\", \"trigger\": \"bonusAction\", \"ability\": \"ability.test.harm\""));

    /// <summary>A named pool may pay for damage, as Techniques does for Hew.</summary>
    [Fact]
    public void Damage_from_a_named_pool_passes() =>
        Assert.Empty(RunWith(
            new TurnAllowanceNoDamageCheck(), [],
            Swap(Subclasses, "\"pool.practised_hand\", \"effectKinds\": [\"cost.free.empower\"]", "\"pool.techniques\", \"effectKinds\": [\"damage.extraDice\"]")));

    /// <summary>Asked of the kind itself: no record can name <c>collision.damage</c> yet, since the vocabulary has no such kind.</summary>
    [Theory]
    [InlineData("damage.extraDice", true)]
    [InlineData("collision.damage", true)]
    [InlineData("damage.overTime", true)]
    [InlineData("collision.enable", false)]
    public void A_damage_kind_starts_or_ends_with_the_word(string kind, bool adds) =>
        Assert.Equal(adds, TurnAllowanceNoDamageCheck.AddsDamage(kind));

    // --- HewCeiling ---

    private static (string, Func<string, string>) Rate(int permille) =>
        Swap(ClassTuningKind.File, "\"collisionRatePermille\": 400", $"\"collisionRatePermille\": {permille}");

    /// <summary>
    /// VG 10.1: each push of a talent adds what Press's does, 2 to each of 2 units at the collision rate, against 1d4 with crits
    /// (2692 thousandths). At the tuning's 400 permille that is 1600; 673 permille is the last rate that passes.
    /// </summary>
    [Theory]
    [InlineData(673)]
    [InlineData(674, "$.talents[0]", "$.talents[2]")]
    public void Drive_Through_and_Pivot_are_held_to_Hews_expected_damage(int rate, params string[] fields)
    {
        var failures = RunWith(new HewCeilingCheck(), [], Rate(rate)).Where(f => f.File == Talents).ToList();
        Assert.Equal(fields, failures.Select(f => f.Field));
        Assert.All(failures, f => Assert.Contains("adds 2696 thousandths of a point from level 2, over the 2692 of \"option.vanguard.hew\"", f.Problem, StringComparison.Ordinal));
    }

    /// <summary>What a subclass offers is had from the feature's level: a feature's own kinds, and an option's ability.</summary>
    [Theory]
    [InlineData("\"pool\": \"pool.practised_hand\", \"effectKinds\": [\"collision.enable\"], \"subject\": \"hitTarget\", \"trigger\": \"onHit\"", Subclasses, "$.subclasses[0].features[0]")]
    [InlineData("\"pool\": \"pool.techniques\", \"options\": [\"option.test.shove\"]", OptionsKind.File, "$.options[3].ranks[0]")]
    public void A_subclasss_uses_are_held_to_it(string body, string file, string field)
    {
        var failures = RunWith(
            new HewCeilingCheck(), [],
            [
                Rate(674),
                Append(Abilities, "  {\"id\": \"ability.test.shove\", \"kind\": \"limited\", \"cost\": \"onHit\", \"pool\": {\"id\": \"pool.techniques\", \"count\": 1}}"),
                .. Option("test.shove", "ability.test.shove", kinds: "\"collision.enable\""),
                Swap(Subclasses, Hand, body),
            ]);
        var failure = Assert.Single(failures, f => f.File == file && f.Field == field);
        Assert.Contains("adds 2696 thousandths of a point from level 3,", failure.Problem, StringComparison.Ordinal);
    }

    /// <summary>A talent is a use of the class that offers it, and of no other: without Pivot in the ladder only Drive Through fails.</summary>
    [Fact]
    public void A_talent_that_no_class_offers_is_not_held_to_Hew() =>
        Assert.Equal(
            ["$.talents[0]"],
            RunWith(new HewCeilingCheck(), [], Rate(674), Swap(Classes, ", \"talent.vanguard.pivot\"", "")).Where(f => f.File == Talents).Select(f => f.Field));

    // A push or a pull with no collision beside it, and dice, say nothing of how much: no record of a talent has a number.
    [Theory]
    [InlineData("\"collision.enable\", \"forcedMovement.push\"", "\"forcedMovement.push\"", 0, "names \"forcedMovement.push\", and no record says whose move it is")]
    [InlineData("\"collision.enable\", \"forcedMovement.pull\"", "\"forcedMovement.pull\"", 2, "names \"forcedMovement.pull\", and no record says whose move it is")]
    [InlineData("\"stand.free\"", "\"damage.extraDice\"", 1, "names \"damage.extraDice\", and no record says how many dice")]
    public void A_talent_with_no_number_behind_its_kind_fails(string from, string to, int talent, string says) =>
        Fails(new HewCeilingCheck(), Talents, $"$.talents[{talent}]", says, Swap(Talents, from, to));

    /// <summary>
    /// Practised Hand applies the lines too, from level 3, where no option of the class does (VG 7.9); a talent that did would
    /// bring them from level 2.
    /// </summary>
    [Theory]
    [InlineData("\"stand.free\", \"save.disadvantage\"", "from level 3,")]
    [InlineData("\"stand.free\", \"cost.free.empower\"", "from level 2,")]
    public void A_pick_that_applies_a_line_brings_them_all_at_its_level(string grimResolve, string says)
    {
        const string PushKinds = "\"pushSquares\": [2],\n   \"ranks\": [{\"rank\": 1, \"minClassLevel\": 1, \"effectKinds\": [\"forcedMovement.push\"";
        var failure = Assert.Single(
            RunWith(
                new HewCeilingCheck(), [],
                Rate(1000),
                Swap(Talents, "\"stand.free\"", grimResolve),
                Swap(OptionsKind.File, "\"verb.empower\"", "\"save.disadvantage\""),
                Swap(OptionsKind.File, "\"perLine\"", "\"hitTarget\""),
                Swap(EmpowerKind.File, PushKinds, PushKinds + ", \"collision.enable\"")),
            f => f.File == EmpowerKind.File);
        Assert.Contains(says, failure.Problem, StringComparison.Ordinal);
    }

    /// <summary>So does an option of a subclass: with Empower moved to the Weaponmaster, nothing applies a line before level 3.</summary>
    [Fact]
    public void An_option_of_a_subclass_brings_the_lines_at_its_level()
    {
        const string PushKinds = "\"pushSquares\": [2],\n   \"ranks\": [{\"rank\": 1, \"minClassLevel\": 1, \"effectKinds\": [\"forcedMovement.push\"";
        var failure = Assert.Single(
            RunWith(
                new HewCeilingCheck(), [],
                Rate(1000),
                Swap(Classes, ", \"option.vanguard.empower\"]", "]"),
                Ungranted("ability.vanguard.empower"),
                Swap(Subclasses, Hand, "\"pool\": \"pool.techniques\", \"options\": [\"option.vanguard.empower\"]"),
                Swap(EmpowerKind.File, PushKinds, PushKinds + ", \"collision.enable\"")),
            f => f.File == EmpowerKind.File);
        Assert.Contains("from level 3,", failure.Problem, StringComparison.Ordinal);
    }

    // --- TechniquePickerSize ---

    /// <summary>A subclass's options join the class's, so four more are one too many, and the subclass's feature is what fails.</summary>
    [Theory]
    [InlineData(3, null)]
    [InlineData(4, 7)]
    public void A_subclasss_options_join_those_of_the_class(int extra, int? known)
    {
        int[] added = [.. Enumerable.Range(1, extra)];
        var failures = RunWith(
            new TechniquePickerSizeCheck(), [Abilities],
            [
                Append(Abilities, [.. added.Select(n => $"  {{\"id\": \"ability.test.o{n}\", \"kind\": \"limited\", \"cost\": \"onHit\", \"pool\": {{\"id\": \"pool.techniques\", \"count\": 1}}}}")]),
                .. added.SelectMany(n => Option($"test.o{n}", $"ability.test.o{n}")),
                Swap(Subclasses, Hand, $"\"pool\": \"pool.techniques\", \"options\": [{string.Join(", ", added.Select(n => $"\"option.test.o{n}\""))}]"),
            ]);
        Assert.Equal(known is null ? [] : [(Subclasses, "$.subclasses[0].features[0].options")], failures.Select(f => (f.File, f.Field)));
        Assert.All(failures, f => Assert.Contains($"\"class.vanguard\" can know {known} options of \"pool.techniques\"", f.Problem, StringComparison.Ordinal));
    }

    /// <summary>The second feature of a subclass that takes the count over six is the one that fails.</summary>
    [Fact]
    public void Each_feature_of_a_subclass_counts_in_the_picker()
    {
        var failure = Assert.Single(RunWith(
            new TechniquePickerSizeCheck(), [Abilities],
            [
                .. Charges(4),
                Swap(Subclasses, Hand, TechniquesOf(1, 2)),
                .. SecondFeature(TechniquesOf(3, 4), after: TechniquesOf(1, 2)),
            ]));
        Assert.Equal((Subclasses, "$.subclasses[0].features[1].options"), (failure.File, failure.Field));
        Assert.Contains("can know 7 options", failure.Problem, StringComparison.Ordinal);
    }

    /// <summary>A class that is over six by itself fails once: its subclass is not blamed for it.</summary>
    [Fact]
    public void A_subclass_of_a_class_already_over_the_limit_is_not_reported()
    {
        var failure = Assert.Single(RunWith(
            new TechniquePickerSizeCheck(), [Abilities],
            [
                .. Charges(5),
                Swap(Classes, "\"option.vanguard.empower\"]", "\"option.vanguard.empower\", \"option.test.o1\", \"option.test.o2\", \"option.test.o3\", \"option.test.o4\"]"),
                Swap(Subclasses, Hand, TechniquesOf(5)),
            ]));
        Assert.Equal((Classes, "$.classes[0].features[1].options"), (failure.File, failure.Field));
    }

    // The options option.test.o1 to option.test.o<count>, each with an ability of its own.
    private static (string File, Func<string, string> Edit)[] Charges(int count)
    {
        int[] added = [.. Enumerable.Range(1, count)];
        return
        [
            Append(Abilities, [.. added.Select(n => $"  {{\"id\": \"ability.test.o{n}\", \"kind\": \"limited\", \"cost\": \"onHit\", \"pool\": {{\"id\": \"pool.techniques\", \"count\": 1}}}}")]),
            .. added.SelectMany(n => Option($"test.o{n}", $"ability.test.o{n}")),
        ];
    }

    private static string TechniquesOf(params int[] options) =>
        $"\"pool\": \"pool.techniques\", \"options\": [{string.Join(", ", options.Select(n => $"\"option.test.o{n}\""))}]";

    /// <summary>A hero has one subclass: two that each add three options do not add up.</summary>
    [Fact]
    public void Two_subclasses_do_not_add_up_in_the_picker()
    {
        int[] added = [.. Enumerable.Range(1, 6)];
        string Feature(IEnumerable<int> options) =>
            $"\"pool\": \"pool.techniques\", \"options\": [{string.Join(", ", options.Select(n => $"\"option.test.o{n}\""))}]";
        Assert.Empty(RunWith(
            new TechniquePickerSizeCheck(), [Abilities],
            [
                Append(Abilities, [.. added.Select(n => $"  {{\"id\": \"ability.test.o{n}\", \"kind\": \"limited\", \"cost\": \"onHit\", \"pool\": {{\"id\": \"pool.techniques\", \"count\": 1}}}}")]),
                .. added.SelectMany(n => Option($"test.o{n}", $"ability.test.o{n}")),
                Swap(Subclasses, Hand, Feature(added.Take(3))),
                .. Spare("\"a\"", Feature(added.Skip(3))),
                Swap(Classes, Offered, OfferedWithSpare),
            ]));
    }

    // --- ForbiddenClassGrant ---

    [Theory]
    [InlineData(Talents, "\"stand.free\"", "$.talents[1].effectKinds[1]")]
    [InlineData(Subclasses, "\"cost.free.empower\"", "$.subclasses[0].features[0].effectKinds[0]")]
    public void A_pick_that_grants_what_no_class_may_fails(string file, string kind, string field) =>
        Fails(new ForbiddenClassGrantCheck(), file, field, "grants \"movement.teleport\", which no class may grant", Swap(file, kind, "\"movement.teleport\""));

    /// <summary>The condition budget (CL 6.3; CO 16) leaves out the engine states; the two of them that have a record load.</summary>
    [Theory]
    [InlineData("cond.incapacitated", "cond.frightened", 1)]
    [InlineData("cond.grappling", "cond.frightened", 1)]
    [InlineData("cond.incapacitated", "cond.bleeding", 2)]
    public void A_talent_that_ends_an_engine_state_fails(string id, string insteadOf, int at) =>
        Fails(
            new ForbiddenClassGrantCheck(), Talents, $"$.talents[1].ends[{at}]", $"ends \"{id}\", an engine state outside the condition budget",
            Swap(Talents, $"\"{insteadOf}\"", $"\"{id}\""));

    // --- FlagNotCondition ---

    [Fact]
    public void A_flag_of_a_subclass_feature_that_does_what_a_condition_does_fails() =>
        Fails(
            new FlagNotConditionCheck(), Subclasses, "$.subclasses[0].features[0].effectKinds[1]", "as \"cond.incapacitated\" does",
            Swap(Subclasses, "[\"cost.free.empower\"], \"subject\": \"hitTarget\", \"trigger\": \"onHit\"", "[\"cost.free.empower\", \"action.deny\"], \"subject\": \"hitTarget\", \"trigger\": \"onHit\", \"flag\": {\"heldBy\": \"source\", \"display\": \"glint\"}"));

    // --- The second feature of a subclass ---

    [Theory]
    [InlineData("content.CL122.ForbiddenClassGrant", "movement.teleport", "", ".effectKinds[0]")]
    [InlineData("content.VG132.TurnAllowanceNoDamage", "damage.extraDice", "", ".effectKinds[0]")]
    [InlineData("content.VG132.FlagNotCondition", "action.deny", ", \"flag\": {\"heldBy\": \"source\", \"display\": \"glint\"}", ".effectKinds[0]")]
    [InlineData("content.VG132.HewCeiling", "damage.extraDice", "", "")]
    public void A_second_feature_of_a_subclass_is_read(string id, string kind, string flag, string field) =>
        Fails(
            Check(id), Subclasses, "$.subclasses[0].features[1]" + field, $"\"{kind}\"",
            SecondFeature(Hand.Replace("cost.free.empower", kind, StringComparison.Ordinal) + flag));

    // --- Picks that no ladder offers ---

    /// <summary>These three read every record, since what no class offers today may be offered by a later one.</summary>
    [Theory]
    [InlineData("content.CL122.ForbiddenClassGrant", "movement.teleport", "")]
    [InlineData("content.VG132.TurnAllowanceNoDamage", "damage.extraDice", "")]
    [InlineData("content.VG132.FlagNotCondition", "action.deny", ", \"flag\": {\"heldBy\": \"source\", \"display\": \"glint\"}")]
    public void A_subclass_that_no_class_offers_is_read(string id, string kind, string flag) =>
        Fails(
            Check(id), Subclasses, "$.subclasses[1].features[0].effectKinds[0]", $"\"{kind}\"",
            Spare("\"a\"", Hand.Replace("cost.free.empower", kind, StringComparison.Ordinal) + flag));

    /// <summary>As above; a talent has no <c>flag</c>.</summary>
    [Theory]
    [InlineData("content.CL122.ForbiddenClassGrant", "movement.teleport")]
    [InlineData("content.VG132.TurnAllowanceNoDamage", "damage.extraDice")]
    public void A_talent_that_no_class_offers_is_read(string id, string kind) =>
        Fails(
            Check(id), Talents, "$.talents[3].effectKinds[0]", $"\"{kind}\"",
            Append(Talents, $"  {{\"id\": \"talent.test.spare\", \"wave\": \"M1\", \"effectKinds\": [\"{kind}\"], \"subject\": \"hitTarget\", \"trigger\": \"onHit\", \"pool\": \"pool.drive_through\"}}"),
            Append("strings/en.json", Row("talent.test.spare.name", "Fixture spare", "name"), Row("talent.test.spare.text", "Fixture.", "line")));

    private static IStaticCheck Check(string id) => Assert.Single(StaticChecks.All, c => c.Id.Value == id);

    // --- The fixtures ---

    private const string TestPool = "  {\"id\": \"pool.test\", \"kind\": \"named\", \"refill\": \"rest\", \"max\": {\"byLevel\": [1, 1, 1]}}";

    // The ladder's subclasses, and the same with the record of Spare.
    private const string Offered = "[\"subclass.vanguard.weaponmaster\"], \"recommended\"";
    private const string OfferedWithSpare = "[\"subclass.vanguard.weaponmaster\", \"subclass.test\"], \"recommended\"";

    // A second feature of the Weaponmaster, after its first, whose body is Practised Hand's or the given one.
    private static (string File, Func<string, string> Edit)[] SecondFeature(string body, string after = Hand) =>
    [
        Swap(Subclasses, after + "}", after + $"}}, {{\"id\": \"feature.test.second\", \"level\": 3, {body}}}"),
        Append("strings/en.json", Row("feature.test.second.name", "Fixture second", "name"), Row("feature.test.second.text", "Fixture.", "line")),
    ];

    // A second subclass record that no ladder offers.
    private static (string File, Func<string, string> Edit)[] Spare(string mechanicIds, string body) =>
    [
        Append(Subclasses, $"{{\"id\": \"subclass.test\", \"wave\": \"M1\", \"mechanicIds\": [{mechanicIds}], \"features\": [{{\"id\": \"feature.test.spare\", \"level\": 3, {body}}}]}}"),
        Append(
            "strings/en.json", Row("subclass.test.name", "Fixture subclass", "name"), Row("subclass.test.preview", "Fixture.", "line"),
            Row("feature.test.spare.name", "Fixture spare", "name"), Row("feature.test.spare.text", "Fixture.", "line")),
    ];

    private static void Fails(IStaticCheck check, string file, string field, string says, params (string File, Func<string, string> Edit)[] edits)
    {
        var failure = Assert.Single(RunWith(check, [], edits));
        Assert.Equal((check.Id, file, field), (failure.Check, failure.File, failure.Field));
        Assert.Contains(says, failure.Problem, StringComparison.Ordinal);
    }

    // The files of loadOnly are edited only so that a fixture record loads; the check does not read them.
    private static ImmutableArray<CheckFailure> RunWith(
        IStaticCheck check, string[] loadOnly, params (string File, Func<string, string> Edit)[] edits)
    {
        // An edit that changes the result is of a declared file; the strings only let a fixture record load.
        Assert.All(edits.Where(e => e.File != "strings/en.json" && !loadOnly.Contains(e.File)), e => Assert.Contains(e.File, check.Reads));
        return check.Run(ItemFixtures.RepositoryWith(edits));
    }
}
