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

    [Fact]
    public void An_allowance_whose_ability_deals_damage_fails() =>
        Fails(
            new TurnAllowanceNoDamageCheck(), Subclasses, "$.subclasses[0].features[0].ability", "\"ability.test.harm\" deals damage",
            Append(Abilities, Harm),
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

    // --- The fixtures ---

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
