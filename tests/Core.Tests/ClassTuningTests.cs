using Dungeon.Core.Canonical;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Core.Validation;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;

namespace Dungeon.Core.Tests;

/// <summary>M1-20a-1 Task 6: the class tuning (<c>classes/tuning.json</c>; VG 6.4 rule 8) and the class layer's texts.</summary>
public class ClassTuningTests
{
    private const string File = ClassTuningKind.File;

    [Fact]
    public void The_tuning_holds_the_design_figures()
    {
        var t = Assert.Single(ItemFixtures.Repository().All<ClassTuning>());
        Assert.Equal((400, 650, 50), (t.CollisionRatePermille, t.HitPermille, t.CritPermille));
        Assert.Equal([1, 4, 5, 10], t.HewCeilingLevels.ToArray()); // VG 6.4 rule 8: "at class levels 1, 4, 5 and 10"
    }

    [Theory]
    [InlineData("\"collisionRatePermille\": 400", "\"collisionRatePermille\": 1001", "collisionRatePermille", "0 to 1000 permille")]
    [InlineData("\"collisionRatePermille\": 400", "\"collisionRatePermille\": -1", "collisionRatePermille", "0 to 1000 permille")]
    [InlineData("\"hitPermille\": 650", "\"hitPermille\": 0", "hitPermille", "1 to 1000 permille")]
    [InlineData("\"critPermille\": 50", "\"critPermille\": 651", "critPermille", "0 to 650 permille")]
    [InlineData("\"critPermille\": 50, ", "", "critPermille", "missing")]
    [InlineData("\"hitPermille\": 650", "\"hitPermille\": 1001", "hitPermille", "1 to 1000 permille")]
    [InlineData("\"critPermille\": 50", "\"critPermille\": -1", "critPermille", "0 to 650 permille")]
    [InlineData("[1, 4, 5, 10]", "[1, null]", "hewCeilingLevels[1]", "missing")]
    [InlineData("[1, 4, 5, 10]", "[]", "hewCeilingLevels", "the list is empty")]
    [InlineData("[1, 4, 5, 10]", "[0, 4]", "hewCeilingLevels[0]", "levels rise")]
    [InlineData("[1, 4, 5, 10]", "[1, 4, 4]", "hewCeilingLevels[2]", "levels rise")]
    [InlineData("[1, 4, 5, 10]", "[1, 13]", "hewCeilingLevels[1]", "from 1 to 12")]
    [InlineData("\"hitPermille\": 650", "\"hitPermille\": 650, \"contactRatePermille\": 100", "contactRatePermille", "")] // TR-30: its reader's step adds it
    public void Tuning_refusals(string from, string to, string field, string says) =>
        RefusedSaying(File, "$.validation." + field, says, Swap(File, from, to));

    // Every hit may be a critical hit: the two rates may be equal.
    [Fact]
    public void A_crit_rate_equal_to_the_hit_rate_loads() =>
        Assert.Equal(650, ItemFixtures.RepositoryWith(Swap(File, "\"critPermille\": 50", "\"critPermille\": 650")).All<ClassTuning>()[0].CritPermille);

    [Theory]
    [InlineData("{\"validation\": null}")]
    [InlineData("{}")]
    public void A_tuning_without_its_validation_block_is_refused(string text) =>
        RefusedSaying(File, "$.validation", "missing", (File, _ => text));

    /// <summary>
    /// The file is optional, as every content kind is: without it the content loads and there is no tuning, and the loader does
    /// not say so. <c>HewCeiling</c> does (<see cref="VanguardCheckTests.Without_the_tuning_the_ceiling_fails"/>).
    /// </summary>
    [Fact]
    public void Without_its_file_the_content_loads_and_has_no_tuning()
    {
        var set = ContentLoader.Load(ItemFixtures.EditedRepository().Where(f => f.Name != File));
        Assert.Empty(set.All<ClassTuning>());
        Assert.NotNull(RulesContext.Create(set));
    }

    [Fact]
    public void Every_field_of_the_tuning_is_in_the_canonical_bytes()
    {
        var t = ItemFixtures.Repository().All<ClassTuning>()[0];
        ClassTuning[] others =
        [
            t with { CollisionRatePermille = 1 }, t with { HitPermille = 1 }, t with { CritPermille = 1 }, t with { HewCeilingLevels = [1] },
        ];
        Assert.All(others, o => Assert.NotEqual(Digest.Of(t), Digest.Of(o)));
    }

    [Fact]
    public void The_tuning_kind_is_one_object_not_read_by_generation()
    {
        var kind = Assert.Single(ContentKinds.All, k => k is ClassTuningKind);
        Assert.Equal((File, false, false), (kind.FileName, kind.IdsAreContentIds, kind.ReadByGeneration));
    }

    // --- The texts ---

    [Theory]
    [InlineData("feature.vanguard.patch_up.text", "Once per rest, as a bonus action, regain HP equal to your Recovery.")]
    [InlineData("feature.vanguard.onslaught.text", "Once per camp, on your turn, take one more action this turn.")]
    [InlineData("option.vanguard.press.rank1.text", "Push the target 1 square.")]
    [InlineData("option.vanguard.hew.rank1.text", "The hit deals 1d4 more damage of the weapon's type.")]
    [InlineData("stance.bar_the_way.text", "When your opportunity attack hits, the target stops: it loses the movement it had left this turn. Movement granted after that, as by a Dash, still counts; a raised speed gives none back.")]
    [InlineData("empower.push.rank1.text", "Push the target up to 2 squares.")]
    public void The_texts_say_the_rule(string key, string text) =>
        Assert.Equal((StringField.Line, text), (ItemFixtures.Repository().Find<StringEntry>(key)!.Field, ItemFixtures.Repository().Find<StringEntry>(key)!.Text));

    // A rule text is a line: a string with the field name is a name, whatever its key.
    [Theory]
    [InlineData("feature.vanguard.momentum.text", ClassesKind.File, "$.classes[0].features[3].id")]
    [InlineData("option.vanguard.hew.rank1.text", OptionsKind.File, "$.options[1].ranks[0]")]
    [InlineData("stance.bar_the_way.text", StancesKind.File, "$.stances[0].id")]
    [InlineData("empower.push.rank1.text", EmpowerKind.File, "$.lines[5].ranks[0]")]
    public void A_text_whose_string_is_a_name_is_refused(string key, string file, string field) =>
        RefusedSaying(file, field, $"there is no line string \"{key}\"", ("strings/en.json", text =>
        {
            int at = text.IndexOf("\"field\": \"line\"", text.IndexOf($"\"{key}\"", StringComparison.Ordinal), StringComparison.Ordinal);
            return text[..at] + "\"field\": \"name\"" + text[(at + "\"field\": \"line\"".Length)..];
        }));

    /// <summary>The abilities have no name of their own: the display reads the feature's or the option's.</summary>
    [Fact]
    public void No_class_ability_has_a_name_string() =>
        Assert.DoesNotContain(ItemFixtures.Repository().All<StringEntry>(), e => e.Id.Contains("ability.vanguard.", StringComparison.Ordinal));
}
