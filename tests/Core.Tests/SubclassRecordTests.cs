using Dungeon.Core.Canonical;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Content;
using Dungeon.Core.Items;
using Dungeon.Core.Validation;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;

namespace Dungeon.Core.Tests;

/// <summary>M1-21a Task 2: the subclass records (<c>classes/subclasses.json</c>; CL 7.3, 12.1; VG 8, 8.1).</summary>
public class SubclassRecordTests
{
    private const string File = SubclassesKind.File;
    private const string Strings = "strings/en.json";
    private const string Hand = "\"pool\": \"pool.practised_hand\", \"effectKinds\": [\"cost.free.empower\"], \"subject\": \"hitTarget\", \"trigger\": \"onHit\"";

    [Fact]
    public void The_Weaponmaster_loads_with_Practised_Hand_at_level_3()
    {
        var subclass = Assert.Single(ItemFixtures.Repository().All<SubclassDefinition>());
        Assert.Equal(("subclass.vanguard.weaponmaster", Wave.M1), (subclass.Id, subclass.Wave));
        Assert.Equal(["free_empower"], subclass.MechanicIds.ToArray());

        var hand = Assert.Single(subclass.Features);
        Assert.Equal(("feature.vanguard.practised_hand", 3, "pool.practised_hand"), (hand.Id, hand.Level, hand.Pool));
        Assert.Equal([ClassEffectKinds.EmpowerFree], hand.EffectKinds.ToArray());
        Assert.Equal((EffectSubject.HitTarget, EffectTrigger.OnHit), (hand.Subject, hand.Trigger));
        Assert.Null(hand.Ability);
        Assert.Null(hand.Flag);
        Assert.Empty(hand.Options);
    }

    [Fact]
    public void The_records_are_the_level_3_menu()
    {
        var set = ItemFixtures.Repository();
        Assert.Equal(set.Find<ClassDefinition>("class.vanguard")!.Ladder[2].Options, set.All<SubclassDefinition>().Select(s => s.Id));
    }

    [Fact]
    public void The_kind_names_its_records_and_generation_does_not_read_it()
    {
        var kind = Assert.Single(ContentKinds.All, k => k is SubclassesKind);
        Assert.Equal((File, "subclasses", true, false), (kind.FileName, kind.ArrayName, kind.IdsAreContentIds, kind.ReadByGeneration));
        var names = ((INamedRecordSource)kind).NamedRecords(ItemFixtures.Repository());
        Assert.Equal([("Weaponmaster", "subclass"), ("Practised Hand", "ability")], names.Select(n => (n.DisplayName, n.Category)));
        Assert.Equal(["$.subclasses[0].id", "$.subclasses[0].features[0].id"], names.Select(n => n.Field));
    }

    [Theory]
    [InlineData("\"subclass.vanguard.weaponmaster\"", "\"vanguard.weaponmaster\"", "id", "does not start with \"subclass.\"")]
    [InlineData("\"wave\": \"M1\"", "\"wave\": \"M9\"", "wave", "unknown wave")]
    [InlineData("[\"free_empower\"]", "[]", "mechanicIds", "the list is empty")]
    [InlineData("[\"free_empower\"]", "[\"free_empower\", \"free_empower\"]", "mechanicIds[1]", "appears twice")]
    [InlineData("[\"free_empower\"]", "[\"Free Empower\"]", "mechanicIds[0]", "is not a content id")]
    [InlineData("\"level\": 3", "\"level\": 2", "features[0].level", "the built levels are 3 to 3")]
    [InlineData("\"level\": 3", "\"level\": 4", "features[0].level", "the built levels are 3 to 3")]
    [InlineData("\"level\": 3", "\"level\": 3, \"tags\": [\"chassisOnly\"]", "features[0].tags", "a tag marks a class's own feature")]
    [InlineData("\"pool.practised_hand\"", "\"pool.nobody\"", "features[0].pool", "names no record of classes/pools.json")]
    [InlineData("\"onHit\"", "\"bonusAction\"", "features[0].trigger", "is an ability's cost, and the feature links no ability")]
    [InlineData("\"onHit\"", "\"keyedHit\"", "features[0].trigger", "is an ability's cost, and the feature links no ability")]
    [InlineData("\"feature.vanguard.practised_hand\"", "\"feature.vanguard.patch_up\"", "features[0].id", "is already a feature of a class")]
    [InlineData("\"mechanicIds\"", "\"lean\": \"damage\", \"mechanicIds\"", "lean", "")] // a field without a reader
    public void Refusals(string from, string to, string field, string says) =>
        RefusedSaying(File, "$.subclasses[0]." + field, says, Swap(File, from, to));

    private const string Onslaught = "\"pool\": \"pool.surge\", \"effectKinds\": [\"action.extra\"], \"subject\": \"self\", \"trigger\": \"ownTurn\", \"ability\": \"ability.vanguard.onslaught\"";

    // The Weaponmaster with a second feature, feature.<name>.
    private static (string File, Func<string, string> Edit)[] SecondFeature(string body, string name = "test.second") =>
    [
        Swap(File, Hand + "}", Hand + $"}}, {{\"id\": \"feature.{name}\", \"level\": 3, {body}}}"),
        .. name != "test.second" ? [] : new[] { Append(Strings, Row("feature.test.second.name", "Fixture second", "name"), Row("feature.test.second.text", "Fixture.", "line")) },
    ];

    /// <summary>The links of a subclass's feature are held to the rules of a class's.</summary>
    [Theory]
    [InlineData("\"pool\": \"pool.techniques\", \"effectKinds\": [\"damage.extraDice\"], \"subject\": \"hitTarget\", \"trigger\": \"onHit\", \"ability\": \"ability.vanguard.hew\"", "ability", "is an onHit ability; an option links one, not a feature")]
    [InlineData("\"pool\": \"pool.surge\", \"options\": [\"option.vanguard.hew\"]", "options[0]", "spends \"pool.techniques\", not the feature's pool \"pool.surge\"")]
    [InlineData("\"pool\": \"pool.surge\", \"effectKinds\": [\"action.extra\"], \"subject\": \"self\", \"trigger\": \"bonusAction\", \"ability\": \"ability.vanguard.onslaught\"", "trigger", "costs none, which is not the trigger bonusAction")]
    public void A_link_that_does_not_fit_the_feature_is_refused(string body, string field, string says) =>
        RefusedSaying(File, "$.subclasses[0].features[0]." + field, says, Swap(File, Hand, body));

    [Fact]
    public void An_ability_linked_by_two_features_is_refused() =>
        RefusedSaying(
            File, "$.subclasses[0].features[1].ability", "\"ability.vanguard.onslaught\" is linked twice",
            [.. SecondFeature(Onslaught), Swap(File, Hand + "}, ", Onslaught + "}, ")]);

    [Fact]
    public void A_second_feature_is_refused_at_its_own_path()
    {
        RefusedSaying(
            File, "$.subclasses[0].features[1].pool", "names no record of classes/pools.json",
            SecondFeature(Hand.Replace("pool.practised_hand", "pool.nobody", StringComparison.Ordinal)));
        RefusedSaying(File, "$.subclasses[0].features[1].id", "is already a feature of a class", SecondFeature(Hand, "vanguard.patch_up"));
    }

    [Fact]
    public void A_second_feature_is_named_at_its_own_path()
    {
        var names = ((INamedRecordSource)ContentKinds.All.Single(k => k is SubclassesKind)).NamedRecords(ItemFixtures.RepositoryWith(SecondFeature(Hand)));
        Assert.Equal(("Fixture second", "$.subclasses[0].features[1].id"), (names[2].DisplayName, names[2].Field));
    }

    /// <summary>A feature id is held against every class: of two, the first and the second, in the file's order or by id.</summary>
    [Fact]
    public void A_feature_of_any_class_is_refused() =>
        Assert.All(
            ["feature.vanguard.patch_up", "feature.test.patch_up"],
            id => RefusedSaying(
                File, "$.subclasses[0].features[0].id", "is already a feature of a class",
                [.. SecondClass(), Swap(File, "feature.vanguard.practised_hand", id)]));

    [Fact]
    public void A_subclass_without_a_feature_is_refused() =>
        RefusedSaying(File, "$.subclasses[1].features", "gives at least one feature", Append(File, "{\"id\": \"subclass.test\", \"wave\": \"M1\", \"mechanicIds\": [\"a\"], \"features\": []}"));

    [Fact]
    public void A_feature_of_two_subclasses_is_refused() =>
        RefusedSaying(
            File, "$.subclasses[1].features[0].id", "or of another subclass",
            Append(File, "{\"id\": \"subclass.test\", \"wave\": \"M1\", \"mechanicIds\": [\"a\"], \"features\": [{\"id\": \"feature.vanguard.practised_hand\", \"level\": 3, " + Hand + "}]}"),
            Append(Strings, Row("subclass.test.name", "Fixture subclass", "name"), Row("subclass.test.preview", "Fixture.", "line")));

    [Theory]
    [InlineData("subclass.vanguard.weaponmaster.name", "id")]
    [InlineData("subclass.vanguard.weaponmaster.preview", "id")]
    [InlineData("feature.vanguard.practised_hand.name", "features[0].id")]
    [InlineData("feature.vanguard.practised_hand.text", "features[0].id")]
    public void A_missing_string_is_refused_at_the_record_that_needs_it(string key, string field) =>
        RefusedSaying(File, "$.subclasses[0]." + field, $"\"{key}\"", Swap(Strings, $"\"{key}\"", $"\"{key}.gone\""));

    /// <summary>What a static check refuses must load: a named pool, a button and an option, each on a subclass's feature.</summary>
    [Theory]
    [InlineData("\"pool\": \"pool.techniques\", \"options\": [\"option.vanguard.hew\"]")]
    [InlineData("\"pool\": \"pool.surge\", \"effectKinds\": [\"action.extra\"], \"subject\": \"self\", \"trigger\": \"ownTurn\", \"ability\": \"ability.vanguard.onslaught\"")]
    public void A_feature_may_offer_an_option_or_link_an_ability(string body) =>
        Assert.Single(ItemFixtures.RepositoryWith(Swap(File, Hand, body)).All<SubclassDefinition>());

    [Fact]
    public void A_feature_whose_ability_spends_another_pool_is_refused_as_a_classs_is() =>
        RefusedSaying(
            File, "$.subclasses[0].features[0].ability", "spends \"pool.surge\"",
            Swap(File, Hand, "\"effectKinds\": [\"action.extra\"], \"subject\": \"self\", \"trigger\": \"ownTurn\", \"ability\": \"ability.vanguard.onslaught\""));

    [Fact]
    public void Every_field_of_a_subclass_record_is_in_the_canonical_bytes()
    {
        var subclass = Assert.Single(ItemFixtures.Repository().All<SubclassDefinition>());
        SubclassDefinition[] others =
        [
            subclass with { Id = "subclass.b" }, subclass with { Wave = Wave.M2 }, subclass with { MechanicIds = ["b"] }, subclass with { Features = [] },
        ];
        Assert.All(others, o => Assert.NotEqual(Digest.Of(subclass), Digest.Of(o)));
    }
}
