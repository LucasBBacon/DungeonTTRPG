using Dungeon.Core.Canonical;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Conditions;
using Dungeon.Core.Content;
using Dungeon.Core.Items;
using Dungeon.Core.Validation;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;

namespace Dungeon.Core.Tests;

/// <summary>M1-21a Task 1: the talent records (<c>classes/talents.json</c>; VG 7.6, 7.9, 7.13).</summary>
public class TalentRecordTests
{
    private const string File = TalentsKind.File;
    private const string Drive = "\"subject\": \"hitTarget\", \"trigger\": \"onHit\",\n   \"pool\": \"pool.drive_through\"";
    private const string Grim = "\"subject\": \"self\", \"trigger\": \"bonusAction\",\n   \"modifies\": \"feature.vanguard.patch_up\"";
    private const string Ends = "\"ends\": [\"cond.dazed\", \"cond.frightened\", \"cond.bleeding\"]";

    [Theory]
    [InlineData("talent.vanguard.drive_through", "collision.enable,forcedMovement.push,shove.free", EffectSubject.HitTarget, EffectTrigger.OnHit, null, "pool.drive_through", "")]
    [InlineData("talent.vanguard.grim_resolve", "condition.end,stand.free", EffectSubject.Self, EffectTrigger.BonusAction, "feature.vanguard.patch_up", null, "cond.dazed,cond.frightened,cond.bleeding")]
    [InlineData("talent.vanguard.pivot", "collision.enable,forcedMovement.pull,forcedMovement.shift", EffectSubject.HitTarget, EffectTrigger.OnHit, "option.vanguard.press", null, "")]
    public void The_three_talents_load(string id, string kinds, EffectSubject subject, EffectTrigger trigger, string? modifies, string? pool, string ends)
    {
        var talent = ItemFixtures.Repository().Find<TalentDefinition>(id)!;

        Assert.Equal((Wave.M1, subject, trigger, modifies, pool), (talent.Wave, talent.Subject, talent.Trigger, talent.Modifies, talent.Pool));
        Assert.Equal(kinds, string.Join(',', talent.EffectKinds));
        Assert.Equal(ends, string.Join(',', talent.Ends)); // in the record's order, which is the order of choice
    }

    /// <summary>The menu of VG 7.6 is whole: every talent is offered at level 2, and nothing else is.</summary>
    [Fact]
    public void The_records_are_the_level_2_menu()
    {
        var set = ItemFixtures.Repository();
        Assert.Equal(
            set.Find<ClassDefinition>("class.vanguard")!.Ladder[1].Options.Order(StringComparer.Ordinal), set.All<TalentDefinition>().Select(t => t.Id));
    }

    [Fact]
    public void The_kind_names_its_records_and_generation_does_not_read_it()
    {
        var kind = Assert.Single(ContentKinds.All, k => k is TalentsKind);
        Assert.Equal((File, "talents", true, false), (kind.FileName, kind.ArrayName, kind.IdsAreContentIds, kind.ReadByGeneration));
        var names = ((INamedRecordSource)kind).NamedRecords(ItemFixtures.Repository());
        Assert.Equal(["Drive Through", "Grim Resolve", "Pivot"], names.Select(n => n.DisplayName));
        Assert.All(names, n => Assert.Equal("ability", n.Category));
        Assert.Equal((File, "$.talents[0].id"), (names[0].File, names[0].Field));
    }

    [Theory]
    [InlineData("\"talent.vanguard.pivot\"", "\"vanguard.pivot\"", "talents[2].id", "does not start with \"talent.\"")]
    [InlineData("pivot\", \"wave\": \"M1\"", "pivot\", \"wave\": \"M9\"", "talents[2].wave", "unknown wave")]
    [InlineData("\"stand.free\"", "\"stand.fast\"", "talents[1].effectKinds[1]", "unknown class effect kind")]
    [InlineData("\"stand.free\"", "\"condition.end\"", "talents[1].effectKinds[1]", "appears twice")]
    [InlineData("\"stand.free\"", "\"movement.speedZero\"", "talents[1].effectKinds[1]", "\"movement.speedZero\" is what a condition does; a talent names none (VG 9.2).")]
    [InlineData("[\"collision.enable\", \"forcedMovement.push\", \"shove.free\"]", "[]", "talents[0].effectKinds", "a talent names what it does")]
    [InlineData("\"subject\": \"self\"", "\"subject\": \"mover\"", "talents[1].subject", "self or hitTarget")]
    [InlineData("\"subject\": \"self\"", "\"subject\": \"perLine\"", "talents[1].subject", "self or hitTarget")]
    [InlineData("\"option.vanguard.press\"", "\"option.vanguard.shove\"", "talents[2].modifies", "names no feature of classes/classes.json and no record of classes/options.json")]
    [InlineData("\"option.vanguard.press\"", "\"feature.vanguard.practised_hand\"", "talents[2].modifies", "names no feature of classes/classes.json")] // a subclass's
    [InlineData("\"feature.vanguard.patch_up\"", "\"feature.vanguard.techniques\"", "talents[1].modifies", "does nothing but offer options")]
    [InlineData("\"feature.vanguard.patch_up\"", "\"option.vanguard.press\"", "talents[1].trigger", "\"option.vanguard.press\" has the trigger onHit")]
    [InlineData(Grim, "\"subject\": \"self\", \"trigger\": \"onHit\",\n   \"modifies\": \"feature.vanguard.patch_up\"", "talents[1].trigger", "\"feature.vanguard.patch_up\" has the trigger bonusAction")]
    [InlineData(Grim, "\"subject\": \"self\", \"trigger\": \"bonusAction\"", "talents[1].trigger", "the talent modifies none")]
    [InlineData(Drive, "\"subject\": \"hitTarget\", \"trigger\": \"keyedHit\",\n   \"pool\": \"pool.drive_through\"", "talents[0].trigger", "the talent modifies none")]
    [InlineData("\"pool.drive_through\"", "\"pool.techniques\"", "talents[0].pool", "a talent adds no named pool")]
    [InlineData("\"pool.drive_through\"", "\"pool.nobody\"", "talents[0].pool", "names no turn allowance")]
    [InlineData(", " + Ends, "", "talents[1].ends", "and only one, lists the conditions it ends")]
    [InlineData(Ends, "\"ends\": []", "talents[1].ends", "and only one, lists the conditions it ends")]
    [InlineData("\"modifies\": \"option.vanguard.press\"", "\"modifies\": \"option.vanguard.press\", \"ends\": [\"cond.dazed\"]", "talents[2].ends", "and only one, lists the conditions it ends")]
    [InlineData("\"cond.bleeding\"", "\"cond.dazed\"", "talents[1].ends[2]", "appears twice")]
    [InlineData("\"cond.bleeding\"", "\"cond.staggered\"", "talents[1].ends[2]", "names no record of conditions/conditions.json")]
    [InlineData("\"cond.bleeding\"", "\"cond.steeled\"", "talents[1].ends[2]", "names no record of conditions/conditions.json")] // defined in code
    [InlineData("\"cond.bleeding\"", "\"bleeding\"", "talents[1].ends[2]", "does not start with \"cond.\"")]
    [InlineData(Drive, Drive + ", \"requires\": \"stance.bar_the_way\"", "talents[0].requires", "")] // a field without a reader
    [InlineData(Grim, Grim + ", \"sharesToppleCount\": true", "talents[1].sharesToppleCount", "only a talent that names shove.free may leave a target Prone")]
    [InlineData(Drive, "\"subject\": \"hitTarget\", \"trigger\": \"onHit\"", "talents[0].pool", "a talent that names shove.free spends a turn allowance on it")]
    public void Refusals(string from, string to, string field, string says) => RefusedSaying(File, "$." + field, says, Swap(File, from, to));

    [Theory]
    [InlineData("name")]
    [InlineData("text")]
    public void A_talent_has_a_name_and_a_text(string part) =>
        RefusedSaying(File, "$.talents[2].id", $"\"talent.vanguard.pivot.{part}\"", Swap("strings/en.json", $"\"talent.vanguard.pivot.{part}\"", $"\"talent.vanguard.pivot.{part}.gone\""));

    /// <summary>The text is of the field <c>line</c>: a key of another field is not enough.</summary>
    [Fact]
    public void A_talents_text_is_a_line() =>
        RefusedSaying(
            File, "$.talents[2].id", "there is no line string \"talent.vanguard.pivot.text\"",
            ("strings/en.json", text =>
            {
                int key = text.IndexOf("\"talent.vanguard.pivot.text\"", StringComparison.Ordinal);
                int field = text.IndexOf("\"line\"", key, StringComparison.Ordinal);
                return text[..field] + "\"name\"" + text[(field + "\"line\"".Length)..];
            }));

    [Theory]
    [InlineData(EffectTrigger.OwnTurn, "ownTurn")]
    [InlineData(EffectTrigger.TechniquePaid, "techniquePaid")]
    public void A_talent_that_modifies_nothing_may_act_on_its_own_turn_or_on_a_paid_Technique(EffectTrigger trigger, string token) =>
        Assert.Equal(
            trigger,
            ItemFixtures.RepositoryWith(Swap(File, Drive, Drive.Replace("onHit", token, StringComparison.Ordinal))).Find<TalentDefinition>("talent.vanguard.drive_through")!.Trigger);

    /// <summary>An empty <c>ends</c> counts as none, so it is no fault on a talent that ends nothing.</summary>
    [Fact]
    public void An_empty_ends_without_the_kind_counts_as_none() =>
        Assert.Empty(ItemFixtures.RepositoryWith(Swap(File, Drive, Drive + ", \"ends\": []")).Find<TalentDefinition>("talent.vanguard.drive_through")!.Ends);

    /// <summary>Drive Through's Prone shares Topple's count (VG 7.6, 6.4 rule 6; M1-21d); no other talent's record has the mark, and false is the default.</summary>
    [Fact]
    public void Drive_Through_alone_shares_Topples_count()
    {
        Assert.Equal(
            ["talent.vanguard.drive_through"], ItemFixtures.Repository().All<TalentDefinition>().Where(t => t.SharesToppleCount).Select(t => t.Id));
        const string Marked = "\"pool\": \"pool.drive_through\", \"sharesToppleCount\": true";
        foreach (string without in new[] { "\"pool\": \"pool.drive_through\"", "\"pool\": \"pool.drive_through\", \"sharesToppleCount\": false" })
        {
            Assert.False(ItemFixtures.RepositoryWith(Swap(File, Marked, without)).Find<TalentDefinition>("talent.vanguard.drive_through")!.SharesToppleCount);
        }
    }

    /// <summary>
    /// Only a talent has <c>ends</c>, so <c>condition.end</c> on any other record would say that a condition ends and not which.
    /// </summary>
    [Theory]
    [InlineData(ClassesKind.File, "\"action.extra\"", "$.classes[0].features[2].effectKinds[1]")]
    [InlineData(SubclassesKind.File, "\"cost.free.empower\"", "$.subclasses[0].features[0].effectKinds[1]")]
    [InlineData(OptionsKind.File, "\"damage.extraDice\"", "$.options[1].ranks[0].effectKinds[1]")]
    [InlineData(StancesKind.File, "\"movement.remainingZero\"", "$.stances[0].effectKinds[1]")]
    [InlineData(EmpowerKind.File, "\"save.disadvantage\"", "$.lines[8].ranks[0].effectKinds[1]")]
    [InlineData(ConditionEquivalenceKind.File, "\"grapple.hold\"", "$.equiv[5].effectKinds[1]")]
    public void Only_a_talent_names_the_kind_that_ends_a_condition(string file, string beside, string field) =>
        RefusedSaying(
            file, field, "\"condition.end\" needs the list \"ends\", which only a talent has (VG 7.6).",
            Swap(file, beside, beside + ", \"condition.end\""));

    [Fact]
    public void Every_field_of_a_talent_record_is_in_the_canonical_bytes()
    {
        var talent = new TalentDefinition(File, "talent.a", Wave.M1, ["stand.free"], EffectSubject.Self, EffectTrigger.OnHit, "option.a", "pool.a", ["cond.a"], SharesToppleCount: false);
        TalentDefinition[] others =
        [
            talent with { Id = "talent.b" }, talent with { Wave = Wave.M2 }, talent with { EffectKinds = ["shove.free"] },
            talent with { Subject = EffectSubject.HitTarget }, talent with { Trigger = EffectTrigger.OwnTurn }, talent with { Modifies = null },
            talent with { Pool = null }, talent with { Ends = [] },
            talent with { SharesToppleCount = true },
        ];
        Assert.All(others, o => Assert.NotEqual(Digest.Of(talent), Digest.Of(o)));
    }
}
