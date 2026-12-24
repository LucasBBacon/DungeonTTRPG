using Dungeon.Core.Canonical;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;

namespace Dungeon.Core.Tests;

/// <summary>M1-19a Task 3: the stance records (<c>classes/stances.json</c>; VG 7.4, 7.13, 9.1 N10).</summary>
public class StanceRecordTests
{
    private const string File = StancesKind.File;

    // VG 7.4: setHit and slipPast each need the Redoubt clause or a triggerMenu trigger, which are M2.
    [Fact]
    public void Bar_the_Way_loads_keyed_to_leaving_its_zone()
    {
        Assert.Single(ItemFixtures.Repository().All<StanceDefinition>());
        var stance = RulesContext.Create(ItemFixtures.Repository()).FindStance("stance.bar_the_way")!;

        Assert.Equal(Wave.M1, stance.Wave);
        Assert.Equal(["movement.remainingZero"], stance.EffectKinds.ToArray());
        Assert.Equal([StanceTrigger.LeaveZone], stance.KeyedTriggers.ToArray());
        Assert.Equal((EffectSubject.Mover, EffectTrigger.KeyedHit), (stance.Subject, stance.Trigger));
    }

    [Theory]
    [InlineData("\"wave\": \"M1\"", "\"wave\": \"M9\"", "wave", "unknown wave")]
    [InlineData("[\"movement.remainingZero\"]", "[]", "effectKinds", "a stance names what it does")]
    [InlineData("[\"movement.remainingZero\"]", "[\"movement.stop\"]", "effectKinds[0]", "unknown class effect kind")]
    [InlineData("[\"leaveZone\"]", "[\"leaveZone\", \"slipPast\"]", "keyedTriggers[1]", "unknown StanceTrigger")] // M2 (VG 7.4)
    [InlineData("[\"leaveZone\"]", "[\"leaveZone\", \"leaveZone\"]", "keyedTriggers[1]", "appears twice")]
    [InlineData("\"mover\"", "\"hitTarget\"", "subject", "is self or mover")]
    [InlineData("\"mover\"", "\"perLine\"", "subject", "is self or mover")]
    [InlineData("\"subject\": \"mover\", ", "", "subject", "")]
    [InlineData("\"keyedHit\"", "\"onHit\"", "trigger", "is keyedHit")]
    [InlineData("\"trigger\": \"keyedHit\", ", "", "trigger", "")]
    [InlineData("\"stance.bar_the_way\"", "\"bar_the_way\"", "id", "does not start with \"stance.\"")]
    public void Stance_refusals(string from, string to, string field, string says) =>
        RefusedSaying(File, "$.stances[0]." + field, says, Swap(File, from, to));

    [Fact]
    public void A_stance_without_a_name_string_is_refused() =>
        RefusedSaying(
            File,
            "$.stances[1].id",
            "there is no name string",
            Append(File, "  {\"id\": \"stance.test\", \"wave\": \"M1\", \"effectKinds\": [\"movement.remainingZero\"], \"subject\": \"self\", \"trigger\": \"keyedHit\", \"keyedTriggers\": []}"));

    [Fact]
    public void A_stance_without_a_text_string_is_refused() =>
        RefusedSaying(File, "$.stances[0].id", "there is no line string", Swap("strings/en.json", "\"stance.bar_the_way.text\"", "\"stance.bar_the_way.gone\""));

    [Fact]
    public void Every_field_of_a_stance_record_is_in_the_canonical_bytes()
    {
        var stance = new StanceDefinition(File, "stance.test", Wave.M1, ["movement.remainingZero"], [StanceTrigger.SetHit], EffectSubject.Mover, EffectTrigger.KeyedHit);
        StanceDefinition[] others =
        [
            stance with { Id = "stance.other" }, stance with { Wave = Wave.M2 }, stance with { EffectKinds = [] }, stance with { KeyedTriggers = [] },
            stance with { Subject = EffectSubject.Self }, stance with { Trigger = EffectTrigger.OnHit },
        ];
        Assert.All(others, o => Assert.NotEqual(Digest.Of(stance), Digest.Of(o)));
    }

    [Fact]
    public void The_stances_kind_is_a_content_id_kind_not_read_by_generation()
    {
        var kind = Assert.Single(ContentKinds.All, k => k is StancesKind);
        Assert.Equal(("classes/stances.json", "stances"), (kind.FileName, kind.ArrayName));
        Assert.True(kind.IdsAreContentIds);
        Assert.False(kind.ReadByGeneration);
    }

    [Fact]
    public void A_copied_context_keeps_the_stances() =>
        Assert.NotNull(RulesContext.Create(ItemFixtures.Repository()).WithAttacksPerAction(2).FindStance("stance.bar_the_way"));
}
