using Dungeon.Core.Canonical;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Content;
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
    [InlineData("[1, 4, 5, 10]", "[]", "hewCeilingLevels", "the list is empty")]
    [InlineData("[1, 4, 5, 10]", "[0, 4]", "hewCeilingLevels[0]", "levels rise")]
    [InlineData("[1, 4, 5, 10]", "[1, 4, 4]", "hewCeilingLevels[2]", "levels rise")]
    [InlineData("[1, 4, 5, 10]", "[1, 13]", "hewCeilingLevels[1]", "from 1 to 12")]
    [InlineData("\"hitPermille\": 650", "\"hitPermille\": 650, \"contactRatePermille\": 100", "contactRatePermille", "")] // TR-30: its reader's step adds it
    public void Tuning_refusals(string from, string to, string field, string says) =>
        RefusedSaying(File, "$.validation." + field, says, Swap(File, from, to));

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
    [InlineData("feature.vanguard.patch_up.text", "Bonus action: regain HP equal to your Recovery.")]
    [InlineData("option.vanguard.press.rank1.text", "Push the target 1 square.")]
    [InlineData("option.vanguard.hew.rank1.text", "The hit deals 1d4 more damage of the weapon's type.")]
    [InlineData("stance.bar_the_way.text", "When your opportunity attack hits, the target stops: it loses the movement it had left. Movement it gains later this turn still counts.")]
    [InlineData("empower.push.rank1.text", "Push the target up to 2 squares.")]
    public void The_texts_say_the_rule(string key, string text) =>
        Assert.Equal((StringField.Line, text), (ItemFixtures.Repository().Find<StringEntry>(key)!.Field, ItemFixtures.Repository().Find<StringEntry>(key)!.Text));

    /// <summary>The abilities have no name of their own: the display reads the feature's or the option's.</summary>
    [Fact]
    public void No_class_ability_has_a_name_string() =>
        Assert.DoesNotContain(ItemFixtures.Repository().All<StringEntry>(), e => e.Id.Contains("ability.vanguard.", StringComparison.Ordinal));
}
