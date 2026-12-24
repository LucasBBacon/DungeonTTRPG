using Dungeon.Core.ClassModel;
using Dungeon.Core.Items;
using Dungeon.Core.Validation;
using Dungeon.Core.Validation.Checks;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-19a Task 5: the class-layer checks (CL 12.2; DH 21.2; AB 14.5). Each passes on the repository's content and fails on a
/// fixture that still loads, so the check is what catches it.
/// </summary>
public class ClassCheckTests
{
    private const string Classes = ClassesKind.File;
    private const string PatchUpTags = "\"tags\": [\"restDefensiveTool\", \"chassisOnly\"]";

    [Theory]
    [InlineData("content.DH21.MissingRestDefensiveTool")]
    [InlineData("content.ABL145.CapOfEight")]
    [InlineData("content.ABL145.ClassPools")]
    [InlineData("content.CL122.ForbiddenClassGrant")]
    [InlineData("content.CL122.ClassGatedContent")]
    [InlineData("content.CL10.ClassNames")]
    public void Each_class_check_is_registered_and_passes_on_the_repository_content(string id)
    {
        var check = Assert.Single(StaticChecks.All, c => c.Id.Value == id);
        Assert.NotNull(Catalogue.Content.Find<CheckRow>(id));
        Assert.Empty(check.Run(Catalogue.Content));
    }

    // A result is cached by the digest of the files a check declares, so each names every file it looks at.
    [Fact]
    public void Each_check_declares_the_files_it_reads()
    {
        Assert.Equal<string>([Classes, PoolsKind.File], new MissingRestDefensiveToolCheck().Reads);
        Assert.Equal<string>([Classes, PoolsKind.File], new CapOfEightCheck().Reads);
        Assert.Equal<string>([Classes, PoolsKind.File], new ClassPoolsCheck().Reads);
        Assert.Equal<string>([Classes, OptionsKind.File, StancesKind.File], new ForbiddenClassGrantCheck().Reads);
        Assert.Equal<string>([Classes, OptionsKind.File, PoolsKind.File, StancesKind.File, ItemsKind.File], new ClassGatedContentCheck().Reads);
    }

    // --- MissingRestDefensiveTool ---

    [Fact]
    public void A_class_with_no_rest_tool_fails() =>
        Fails(new MissingRestDefensiveToolCheck(), Classes, "$.classes[0].features", Swap(Classes, PatchUpTags, "\"tags\": [\"chassisOnly\"]"));

    [Fact]
    public void A_class_with_two_rest_tools_fails() =>
        Fails(
            new MissingRestDefensiveToolCheck(),
            Classes,
            "$.classes[0].features",
            Swap(Classes, "\"effectKinds\": [\"momentum.load\", \"cost.free.momentum\"]", "\"tags\": [\"restDefensiveTool\"], \"pool\": \"pool.techniques\", \"effectKinds\": [\"heal.recovery\"]"));

    [Theory]
    [InlineData("\"pool\": \"pool.second_wind\", ", "\"pool\": \"pool.surge\", ", "pool")] // a camp pool
    [InlineData("\"pool\": \"pool.second_wind\", ", "", "pool")]
    [InlineData("\"effectKinds\": [\"heal.recovery\"], \"subject\": \"self\"", "\"effectKinds\": [\"heal.recovery\"], \"subject\": \"hitTarget\"", "effectKinds")]
    [InlineData("\"effectKinds\": [\"heal.recovery\"]", "\"effectKinds\": [\"action.extra\"]", "effectKinds")]
    public void A_rest_tool_that_is_not_a_self_heal_from_a_rest_pool_fails(string from, string to, string field) =>
        Fails(
            new MissingRestDefensiveToolCheck(), Classes, "$.classes[0].features[0]." + field,
            Swap(Classes, from, to), Swap(Classes, "\"bonusAction\", \"ability\": \"ability.vanguard.patch_up\"", "\"ownTurn\"")); // unlinked: the link's own rules would refuse the pool first

    // --- The pools ---

    private static string Pool(int n, string kind = "named", string refill = "rest") =>
        $"  {{\"id\": \"pool.test_{n}\", \"kind\": \"{kind}\", \"refill\": \"{refill}\", \"max\": {{\"byLevel\": [1, 1, 1]}}}}";

    private static string ClassPools(int extra) =>
        "\"pool.surge\", " + string.Join(", ", Enumerable.Range(1, extra).Select(n => $"\"pool.test_{n}\"")) + "],";

    [Fact]
    public void A_ninth_named_pool_fails_and_an_eighth_passes()
    {
        string[] pools = [.. Enumerable.Range(1, 6).Select(n => Pool(n))];
        Assert.Empty(new CapOfEightCheck().Run(ItemFixtures.RepositoryWith(Append(PoolsKind.File, pools), Swap(Classes, "\"pool.surge\"],", ClassPools(5)))));
        Fails(new CapOfEightCheck(), Classes, "$.classes[0].pools", Append(PoolsKind.File, pools), Swap(Classes, "\"pool.surge\"],", ClassPools(6)));
    }

    [Fact]
    public void A_turn_allowance_does_not_count_toward_the_cap()
    {
        string[] pools = [.. Enumerable.Range(1, 5).Select(n => Pool(n)), Pool(6, "turnAllowance", "turn")];
        Assert.Empty(new CapOfEightCheck().Run(ItemFixtures.RepositoryWith(Append(PoolsKind.File, pools), Swap(Classes, "\"pool.surge\"],", ClassPools(6)))));
    }

    [Fact]
    public void A_class_without_a_camp_pool_fails() =>
        Fails(new ClassPoolsCheck(), Classes, "$.classes[0].pools", Swap(PoolsKind.File, "\"camp\"", "\"rest\""));

    [Fact]
    public void A_class_without_a_rest_pool_fails() =>
        Fails(
            new ClassPoolsCheck(),
            Classes,
            "$.classes[0].pools",
            (PoolsKind.File, text => text.Replace("\"rest\"", "\"camp\"", StringComparison.Ordinal)));

    // --- ForbiddenClassGrant ---

    public static TheoryData<string> Forbidden => new([.. ClassEffectKinds.Forbidden]);

    [Theory]
    [MemberData(nameof(Forbidden))]
    public void A_forbidden_effect_kind_loads_and_fails_the_check(string kind) =>
        Fails(new ForbiddenClassGrantCheck(), Classes, "$.classes[0].features[2].effectKinds[0]", Swap(Classes, "action.extra", kind));

    [Fact]
    public void The_check_reads_option_ranks_and_stances_too()
    {
        Fails(new ForbiddenClassGrantCheck(), OptionsKind.File, "$.options[2].ranks[0].effectKinds[1]", Swap(OptionsKind.File, "collision.enable", "movement.teleport"));
        Fails(new ForbiddenClassGrantCheck(), StancesKind.File, "$.stances[0].effectKinds[0]", Swap(StancesKind.File, "movement.remainingZero", "speed.change"));
    }

    // --- ClassGatedContent ---

    [Theory]
    [InlineData("class.vanguard")]
    [InlineData("feature.vanguard.patch_up")]
    [InlineData("option.vanguard.hew")]
    [InlineData("pool.techniques")]
    [InlineData("stance.bar_the_way")]
    [InlineData("talent.vanguard.pivot")]
    [InlineData("subclass.vanguard.weaponmaster")]
    public void An_item_naming_a_class_layer_id_fails(string id)
    {
        const string ChainMail = "\"id\": \"item.armour.chain_mail\", ";
        var set = ItemFixtures.RepositoryWith(Swap(ItemsKind.File, ChainMail, ChainMail + $"\"tags\": [\"{id}\"], "));

        var failure = Assert.Single(new ClassGatedContentCheck().Run(set));
        Assert.Equal(
            ("content.CL122.ClassGatedContent", ItemsKind.File, "$.items[1].tags[0]"),
            (failure.Check.Value, failure.File, failure.Field));
        Assert.Contains(ItemsKind.File, new ClassGatedContentCheck().Reads);
    }

    [Theory]
    [InlineData("starter")]
    [InlineData("class.other")] // no such record: the check compares loaded ids, not a prefix
    [InlineData("pool.rest")]
    public void An_item_tag_that_names_no_class_layer_record_passes(string tag)
    {
        const string ChainMail = "\"id\": \"item.armour.chain_mail\", ";
        Assert.Empty(new ClassGatedContentCheck().Run(ItemFixtures.RepositoryWith(Swap(ItemsKind.File, ChainMail, ChainMail + $"\"tags\": [\"{tag}\"], "))));
    }

    private static void Fails(IStaticCheck check, string file, string field, params (string File, Func<string, string> Edit)[] edits)
    {
        Assert.All(edits, e => Assert.Contains(e.File, check.Reads)); // an edit that changes the result is of a declared file
        var failure = Assert.Single(check.Run(ItemFixtures.RepositoryWith(edits)));
        Assert.Equal((check.Id, file, field), (failure.Check, failure.File, failure.Field));
    }
}
