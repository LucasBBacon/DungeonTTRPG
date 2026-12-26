using Dungeon.Core.Canonical;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Conditions;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Validation;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;

namespace Dungeon.Core.Tests;

/// <summary>M1-20a-1 Task 5: the Empower lines (<c>classes/empower.json</c>; VG 6.6, 13.1). M1-20e acts them.</summary>
public class EmpowerLineTests
{
    private const string File = EmpowerKind.File;

    private static EmpowerLine Line(string verb) => ItemFixtures.Repository().Find<EmpowerLine>("empower." + verb)!;

    [Theory]
    [InlineData("cleave", "Geometry,Accuracy", "cleave.anyAdjacent", null)]
    [InlineData("lunge", "Guard", "opportunityAttack.deny", FlagDisplay.Glint)]
    [InlineData("nick", "Geometry", "attack.noAdjacentDisadvantage", FlagDisplay.Row)]
    [InlineData("parry", "Guard", "reactionAc.ally", FlagDisplay.Row)]
    [InlineData("pry", "Accuracy", "verb.pry.turn", FlagDisplay.Glint)]
    [InlineData("push", "Position", "forcedMovement.push", null)]
    [InlineData("receive", "Position", "forcedMovement.push", null)]
    [InlineData("skewer", "Geometry", "skewer.pastAlly", null)]
    [InlineData("topple", "Control", "save.disadvantage", null)]
    public void The_M1_lines_are_the_canonical_table(string verb, string tags, string kind, FlagDisplay? mark)
    {
        var line = Line(verb);
        Assert.Equal(("verb." + verb, Wave.M1, true), (line.VerbId, line.Wave, line.Payable));
        Assert.Equal(tags, string.Join(',', line.Tags));
        var rank = Assert.Single(line.Ranks);
        Assert.Equal((1, 1, kind), (rank.Rank, rank.MinClassLevel, Assert.Single(rank.EffectKinds)));

        // The lines that leave a mark hold it on the source (VG 9.2; 13.1 empowerMarks).
        Assert.Equal(mark is { } display ? new ClassFlag(FlagHolder.Source, display) : null, line.Flag);
    }

    /// <summary>Every M1 verb has a line but Aim and Graze ("No line", VG 6.6), and no M2 verb has one yet.</summary>
    [Fact]
    public void Every_M1_verb_but_Aim_and_Graze_has_a_line()
    {
        var set = ItemFixtures.Repository();
        Assert.Equal(
            set.All<VerbDefinition>().Where(v => v.Wave == Wave.M1).Select(v => v.Id).Except(["verb.aim", "verb.graze"]),
            set.All<EmpowerLine>().Select(l => l.VerbId));
    }

    // Critic S1: no mark is a condition by another name. The check over every flag is <c>content.VG132.FlagNotCondition</c>.
    [Fact]
    public void No_mark_is_a_conditions_kind()
    {
        var set = ItemFixtures.Repository();
        Assert.Empty(set.All<EmpowerLine>().Where(l => l.Flag is not null).SelectMany(l => l.Ranks[0].EffectKinds)
            .Intersect(set.All<ConditionEquivalence>().SelectMany(r => r.EffectKinds)));
    }

    [Theory]
    [InlineData("\"verb.cleave\"", "\"verb.aim\"", "$.lines[0].verbId", "has no Empower line")]
    [InlineData("\"verb.lunge\"", "\"verb.graze\"", "$.lines[1].verbId", "has no Empower line")]
    [InlineData("\"verb.cleave\"", "\"verb.cleaver\"", "$.lines[0].verbId", "names no record of items/verbs.json")]
    [InlineData("\"verb.cleave\"", "\"cleave\"", "$.lines[0].verbId", "does not start with \"verb.\"")]
    [InlineData("\"verb.cleave\"", "\"verb.vex\"", "$.lines[1].verbId", "out of ordinal order")]
    [InlineData("\"verb.nick\"", "\"verb.lunge\"", "$.lines[2].verbId", "")] // the loader's repeated id
    [InlineData("\"verb.topple\"", "\"verb.vex\"", "$.lines[8].wave", "the verb's is M2")]
    [InlineData("[\"control\"]", "[]", "$.lines[8].tags", "at least one tag")]
    [InlineData("[\"control\"]", "[\"harm\"]", "$.lines[8].tags[0]", "unknown OptionTag")]
    [InlineData("[\"control\"]", "[\"control\", \"control\"]", "$.lines[8].tags[1]", "appears twice")]
    [InlineData("[\"control\"], \"payable\": true", "[\"control\"]", "$.lines[8].payable", "missing")]
    [InlineData("\"save.disadvantage\"", "\"save.worse\"", "$.lines[8].ranks[0].effectKinds[0]", "unknown class effect kind")]
    [InlineData("\"save.disadvantage\"", "\"movement.deny\"", "$.lines[8].ranks[0].effectKinds[0]", "only beside a flag block")]
    [InlineData("[\"control\"]", "[\"control\"], \"damage\": [{\"flat\": 1}]", "$.lines[8].damage", "")] // no line adds dice or flat damage
    [InlineData("\"save.disadvantage\"", "\"damage.extraDice\"", "$.lines[8].ranks[0].effectKinds[0]", "no Empower line adds dice")]
    [InlineData("\"save.disadvantage\"", "\"save.disadvantage\", \"damage.extraDice\"", "$.lines[8].ranks[0].effectKinds[1]", "no Empower line adds dice")]
    [InlineData("[{\"rank\": 1, \"minClassLevel\": 1, \"effectKinds\": [\"save.disadvantage\"]}]", "[]", "$.lines[8].ranks", "at least one rank")]
    [InlineData(", \"pushSquares\": [2]", "", "$.lines[5].pushSquares", "missing")]
    [InlineData("\"pushSquares\": [2]", "\"pushSquares\": []", "$.lines[5].pushSquares", "one figure for each rank")]
    [InlineData("\"pushSquares\": [2]", "\"pushSquares\": [2, 3]", "$.lines[5].pushSquares", "one figure for each rank")]
    [InlineData("\"pushSquares\": [2]", "\"pushSquares\": [0]", "$.lines[5].pushSquares[0]", "1 to 3 squares")]
    [InlineData("\"pushSquares\": [2]", "\"pushSquares\": [4]", "$.lines[5].pushSquares[0]", "1 to 3 squares")]
    [InlineData("\"pushSquares\": [2]", "\"pushSquares\": [null]", "$.lines[5].pushSquares[0]", "")]
    [InlineData("[\"control\"], \"payable\": true", "[\"control\"], \"payable\": true, \"pushSquares\": [0]", "$.lines[8].pushSquares", "no rank of the line names")]
    public void Line_refusals(string from, string to, string field, string says) => RefusedSaying(File, field, says, Swap(File, from, to));

    [Fact]
    public void A_line_without_its_text_is_refused() =>
        RefusedSaying(
            File, "$.lines[5].ranks[0]", "there is no line string \"empower.push.rank1.text\"",
            Swap("strings/en.json", "\"empower.push.rank1.text\"", "\"empower.push.text\""));

    [Fact]
    public void The_lines_without_the_verbs_file_are_refused()
    {
        var ex = Assert.Throws<ContentLoadException>(
            () => ContentLoader.Load(ItemFixtures.EditedRepository().Where(f => f.Name != VerbsKind.File)));
        Assert.Equal((File, "$.lines[0].verbId"), (ex.File, ex.Field));
        Assert.Contains("names no record of items/verbs.json", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_null_flag_reads_as_no_flag() =>
        Assert.Null(
            ItemFixtures.RepositoryWith(Swap(
                File, "[\"opportunityAttack.deny\"]}], \"flag\": {\"heldBy\": \"source\", \"display\": \"glint\"}",
                "[\"opportunityAttack.deny\"]}], \"flag\": null")).Find<EmpowerLine>("empower.lunge")!.Flag);

    /// <summary>
    /// The file is optional, as every content kind is: without it the content loads and there is no line, and the loader does
    /// not say so. The checks over the lines do (<see cref="ClassCheckTests.No_Empower_line_at_all_fails"/>).
    /// </summary>
    [Fact]
    public void Without_its_file_the_content_loads_and_has_no_line()
    {
        var set = ContentLoader.Load(ItemFixtures.EditedRepository().Where(f => f.Name != File));
        Assert.Empty(set.All<EmpowerLine>());
        Assert.NotNull(RulesContext.Create(set));
    }

    // An empty list is the same: it loads, and content.CL122.ForbiddenClassGrant and the VG checks report it.
    [Fact]
    public void An_empty_list_of_lines_loads() =>
        Assert.Empty(ItemFixtures.RepositoryWith((File, _ => "{\"lines\": []}")).All<EmpowerLine>());

    // No level is too high for the loader; a rank past the last level is never reached.
    [Fact]
    public void A_rank_may_name_a_level_past_the_last()
    {
        const string rank = "\"minClassLevel\": 1, \"effectKinds\": [\"save.disadvantage\"]";
        const string hew = "\"minClassLevel\": 1, \"effectKinds\": [\"damage.extraDice\"]";
        var set = ItemFixtures.RepositoryWith(
            Swap(File, rank, rank.Replace("1,", "99,", StringComparison.Ordinal)),
            Swap(OptionsKind.File, hew, hew.Replace("1,", "99,", StringComparison.Ordinal)),
            Ungranted("ability.vanguard.hew"));
        Assert.Equal(99, set.Find<EmpowerLine>("empower.topple")!.Ranks[0].MinClassLevel);
        Assert.Equal(0, set.Find<OptionDefinition>("option.vanguard.hew")!.RankAt(12));
    }

    /// <summary>A line whose second rank alone pushes, as Topple's will (VG 6.6), says 0 for the first.</summary>
    [Fact]
    public void A_rank_that_pushes_nobody_has_the_figure_0()
    {
        const string first = "[{\"rank\": 1, \"minClassLevel\": 1, \"effectKinds\": [\"save.disadvantage\"]}";
        EmpowerLine Topple(string squares) => ItemFixtures.RepositoryWith(
            Swap(File, first, first + ", {\"rank\": 2, \"minClassLevel\": 5, \"effectKinds\": [\"forcedMovement.push\"]}"),
            Swap(File, "[\"control\"], ", "[\"control\"], \"pushSquares\": " + squares + ", "),
            Append("strings/en.json", "{\"key\": \"empower.topple.rank2.text\", \"text\": \"Fixture.\", \"field\": \"line\"}")).Find<EmpowerLine>("empower.topple")!;
        var line = Topple("[0, 1]");
        Assert.Equal([0, 1], line.PushSquares.ToArray());
        Assert.Equal((0, 1, 1, 2), (line.RankAt(0), line.RankAt(1), line.RankAt(4), line.RankAt(5)));
        Assert.Contains("and any other 0", Assert.Throws<ContentLoadException>(() => Topple("[1, 1]")).Message, StringComparison.Ordinal);
        Assert.Contains("1 to 3 squares", Assert.Throws<ContentLoadException>(() => Topple("[0, -1]")).Message, StringComparison.Ordinal);
    }

    // The failing fixture FlagNotCondition needs: a mark whose kind a condition has.
    [Fact]
    public void A_marked_line_may_name_a_conditions_kind() =>
        Assert.Equal(
            ["reaction.deny"],
            ItemFixtures.RepositoryWith(Swap(File, "\"opportunityAttack.deny\"", "\"reaction.deny\""))
                .Find<EmpowerLine>("empower.lunge")!.Ranks[0].EffectKinds.ToArray());

    [Fact]
    public void Every_field_of_a_line_is_in_the_canonical_bytes()
    {
        var line = Line("lunge");
        EmpowerLine[] others =
        [
            line with { Id = "empower.other" }, line with { VerbId = "verb.other" }, line with { Wave = Wave.M2 }, line with { Tags = [] },
            line with { Payable = false }, line with { Ranks = [new(1, 2, line.Ranks[0].EffectKinds)] }, line with { Flag = null },
            line with { PushSquares = [1] },
        ];
        Assert.All(others, o => Assert.NotEqual(Digest.Of(line), Digest.Of(o)));
    }

    [Fact]
    public void The_empower_kind_is_a_content_id_kind_not_read_by_generation()
    {
        var kind = Assert.Single(ContentKinds.All, k => k is EmpowerKind);
        Assert.Equal(("classes/empower.json", "lines", "verbId"), (kind.FileName, kind.ArrayName, kind.IdField));
        Assert.Equal((true, false), (kind.IdsAreContentIds, kind.ReadByGeneration));
    }
}
