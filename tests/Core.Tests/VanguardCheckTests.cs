using System.Collections.Immutable;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Conditions;
using Dungeon.Core.Content;
using Dungeon.Core.Items;
using Dungeon.Core.Validation;
using Dungeon.Core.Validation.Checks;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;
using CoreConditions = Dungeon.Core.Conditions.Conditions;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-20a-2: the checks the Vanguard design adds (VG 13.2). Each passes on the repository's content and fails on a fixture that
/// still loads, so the check is what catches it.
/// </summary>
public class VanguardCheckTests
{
    private const string Abilities = "abilities/abilities.json";
    private const string Classes = ClassesKind.File;
    private const string Options = OptionsKind.File;
    private const string Lines = EmpowerKind.File;
    private const string Tuning = ClassTuningKind.File;
    private const string Stances = StancesKind.File;
    private const string Equiv = ConditionEquivalenceKind.File;

    [Theory]
    [InlineData("content.VG132.HewCeiling")]
    [InlineData("content.VG132.TechniquePickerSize")]
    [InlineData("content.VG132.FlagNotCondition")]
    [InlineData("content.VG33.TechniquePush")]
    public void Each_Vanguard_check_is_registered_and_passes_on_the_repository_content(string id)
    {
        var check = Assert.Single(StaticChecks.All, c => c.Id.Value == id);
        Assert.NotNull(Catalogue.Content.Find<CheckRow>(id));
        Assert.Empty(check.Run(Catalogue.Content));
    }

    // A result is cached by the digest of the files a check declares, so each names every file it looks at.
    [Fact]
    public void Each_check_declares_the_files_it_reads()
    {
        Assert.Equal<string>([Classes, Options, Stances, Lines, Tuning, SubclassesKind.File, TalentsKind.File, Abilities], new HewCeilingCheck().Reads);
        Assert.Equal<string>([Classes, Options, SubclassesKind.File], new TechniquePickerSizeCheck().Reads);
        Assert.Equal<string>([Classes, Options, Stances, Lines, SubclassesKind.File, TalentsKind.File, Equiv], new FlagNotConditionCheck().Reads);
        Assert.Equal<string>([Abilities, Options, PropertiesKind.File], new TechniquePushCheck().Reads);
    }

    // --- HewCeiling ---

    private const string HewDice = "\"dice\": \"1d4\"";
    private const string PressRank = "$.options[2].ranks[0]";
    private const string PushLine = "\"verb.push\", \"wave\": \"M1\", \"tags\": [\"position\"], \"payable\": true, \"pushSquares\": [2],\n   \"ranks\": [{\"rank\": 1, \"minClassLevel\": 1, \"effectKinds\": [\"forcedMovement.push\"";

    // The class's own uses. Drive Through and Pivot stand at Press's figure, so a fixture that fails Press fails them too, and
    // PickCheckTests holds them.
    private static ImmutableArray<CheckFailure> Hew(params (string File, Func<string, string> Edit)[] edits) =>
        [.. Run(new HewCeilingCheck(), edits).Where(f => f.File != TalentsKind.File)];

    private static (string, Func<string, string>) Rate(int permille) =>
        Swap(Tuning, "\"collisionRatePermille\": 400", $"\"collisionRatePermille\": {permille}");

    /// <summary>
    /// VG 10.1's Press row: 2 to each of 2 units at the collision rate, against 1d4 with crits (2692 thousandths). 673 permille
    /// is the last rate that passes, so the comparison is exact.
    /// </summary>
    [Theory]
    [InlineData(673, null)]
    [InlineData(674, "\"option.vanguard.press\" adds 2696 thousandths of a point from level 1, over the 2692 of \"option.vanguard.hew\"")]
    public void A_use_adds_at_most_Hews_expected_damage(int rate, string? says) => Ceiling(says, PressRank, Rate(rate));

    // 1d2 leaves room for the use (1600 of 1613) and none for the unit it hurts most (2000). Equal damage passes: 1d3, no crits.
    [Theory]
    [InlineData("1d2", 49, "\"option.vanguard.press\" can deal one unit 2000 thousandths of a point from level 1, over the 1613 of")]
    [InlineData("1d3", 0, null)]
    public void One_unit_takes_at_most_Hews_expected_damage(string dice, int crit, string? says) =>
        Ceiling(
            says, PressRank,
            Swap(Abilities, "\"weapon\", " + HewDice, $"\"weapon\", \"dice\": \"{dice}\""),
            Swap(Tuning, "\"critPermille\": 50", $"\"critPermille\": {crit}"));

    [Fact]
    public void A_Hew_without_dice_is_no_ceiling_to_pass_under() =>
        Assert.Equal([PressRank, PressRank], Hew(Swap(Abilities, ", \"damage\": [{\"type\": \"weapon\", " + HewDice + "}]", "")).Select(f => f.Field));

    // An option's own damage parts count in full: as much as Hew passes, more does not.
    [Theory]
    [InlineData("\"dice\": \"1d4\"", 1, 0)]
    [InlineData("\"dice\": \"1d6\"", 1, 2)]
    [InlineData("\"flat\": 2", 1, 0)]
    [InlineData("\"flat\": 3", 1, 2)]
    [InlineData("\"dice\": \"1d6\"", 3, 2)]
    [InlineData("\"dice\": \"1d6\"", 4, 0)] // level 4 is not built
    [InlineData("\"dice\": \"2d2\"", 1, 2)] // every die counts: 3230 thousandths against 2692
    [InlineData("\"dice\": \"1d4\"}, {\"type\": \"cold\", \"flat\": 1", 1, 2)] // the parts are summed
    [InlineData("\"dice\": \"1d2\"}, {\"type\": \"cold\", \"flat\": 1", 1, 0)]
    public void Another_option_that_deals_damage_is_held_to_it(string part, int level, int failures) =>
        Assert.Equal(
            Enumerable.Repeat("$.options[3].ranks[0]", failures), Hew(Strike(part, level)).Select(f => f.Field));

    /// <summary>Hew is the option of that id, wherever it is listed: another option that adds dice is a use, not the limit.</summary>
    [Theory]
    [InlineData("\"dice\": \"1d6\"", true, 2)]
    [InlineData("\"dice\": \"1d6\"", false, 2)]
    [InlineData("\"dice\": \"1d4\"", true, 0)]
    public void Another_option_that_adds_dice_is_no_ceiling(string part, bool first, int failures)
    {
        var found = Hew(Strike(part, 1, "\"damage.extraDice\"", first));
        Assert.Equal(Enumerable.Repeat("$.options[3].ranks[0]", failures), found.Select(f => f.Field));
        Assert.All(found, f => Assert.Contains("over the 2692 of \"option.vanguard.hew\"", f.Problem, StringComparison.Ordinal));
    }

    // With a critical hit on every hit, 1d4 is worth 5 a hit. A critical hit adds nothing to a flat part, so 5 flat equals it.
    [Theory]
    [InlineData(5, 0)]
    [InlineData(6, 2)]
    public void A_critical_hit_doubles_dice_and_not_flat_damage(int flat, int failures) =>
        Assert.Equal(
            failures,
            Hew([.. Strike($"\"flat\": {flat}", 1), Swap(Tuning, "\"critPermille\": 50", "\"critPermille\": 650")]).Length);

    // A fourth option of the Vanguard, whose ability deals the part on a hit.
    private static (string, Func<string, string>)[] Strike(
        string part, int level, string kinds = "\"save.disadvantage\"", bool first = false) =>
        [
            Append(Abilities, $"  {{\"id\": \"ability.test.strike\", \"kind\": \"limited\", \"cost\": \"onHit\", \"pool\": {{\"id\": \"pool.techniques\", \"count\": 1}}, \"damage\": [{{\"type\": \"fire\", {part}}}]}}"),
            .. Option("test.strike", "ability.test.strike", level, kinds),
            first
                ? Swap(Classes, "[\"option.vanguard.press\"", "[\"option.test.strike\", \"option.vanguard.press\"")
                : Swap(Classes, "\"option.vanguard.empower\"]", "\"option.vanguard.empower\", \"option.test.strike\"]"),
        ];

    // A penalty takes nothing off the collision, which is dealt apart.
    [Fact]
    public void Parts_below_0_count_as_0() =>
        Assert.Equal(
            [PressRank, PressRank],
            Hew(
                Rate(1000),
                Swap(Abilities, "\"weapon\", " + HewDice, "\"weapon\", \"dice\": \"1d2\""),
                Swap(Abilities, "\"techniquePush\": true}]", "\"techniquePush\": true}], \"damage\": [{\"type\": \"fire\", \"flat\": -9}]"))
                .Select(f => f.Field));

    // A push or a pull that no verb makes collides, whatever the rank says; a verb's push and a shift do not.
    [Theory]
    [InlineData("{\"kind\": \"push\", \"squares\": 1, \"verbSourced\": true}", 0)]
    [InlineData("{\"kind\": \"shift\", \"squares\": 1, \"verbSourced\": false}", 0)]
    [InlineData("{\"kind\": \"pull\", \"squares\": 1, \"verbSourced\": false}", 1)]
    [InlineData("{\"kind\": \"push\", \"squares\": 1, \"verbSourced\": false}", 1)]
    public void Only_a_push_or_a_pull_that_no_verb_makes_collides(string forced, int failures) =>
        Assert.Equal(
            failures,
            Hew(
                [
                    Rate(1000),
                    Append(Abilities, $"  {{\"id\": \"ability.test.strike\", \"kind\": \"limited\", \"cost\": \"onHit\", \"pool\": {{\"id\": \"pool.techniques\", \"count\": 1}}, \"forcedMovement\": [{forced}]}}"),
                    .. Option("test.strike", "ability.test.strike"),
                    Swap(Classes, "\"option.vanguard.empower\"]", "\"option.vanguard.empower\", \"option.test.strike\"]"),
                ]).Count(f => f.Field == "$.options[3].ranks[0]"));

    // What several units take is not one target's damage, so the check does not pass such a use, however little it deals.
    [Theory]
    [InlineData("\"shape\": \"burst\", \"radius\": 1", "has an area")]
    [InlineData("\"shape\": \"cone\", \"length\": 1", "has an area")]
    [InlineData("\"shape\": \"line\", \"length\": 1", "has an area")]
    [InlineData("\"shape\": \"single\", \"range\": 1, \"count\": 2", "names 2 targets")]
    [InlineData("\"shape\": \"single\", \"range\": 1, \"count\": 1", null)]
    [InlineData("\"shape\": \"self\"", null)]
    public void An_option_that_reaches_several_units_fails(string target, string? says)
    {
        var failures = Hew(
            [
                Append(Abilities, $"  {{\"id\": \"ability.test.blast\", \"kind\": \"limited\", \"cost\": \"none\", \"pool\": {{\"id\": \"pool.techniques\", \"count\": 1}}, \"target\": {{{target}}}}}"),
                .. Option("test.blast", "ability.test.blast", trigger: "ownTurn"),
                Swap(Classes, "\"option.vanguard.empower\"]", "\"option.vanguard.empower\", \"option.test.blast\"]"),
            ]);
        if (says is null)
        {
            Assert.Empty(failures);
            return;
        }

        var failure = Assert.Single(failures);
        Assert.Equal((Options, "$.options[3].ranks[0]"), (failure.File, failure.Field));
        Assert.Contains($"\"option.test.blast\" {says}, and the ceiling counts one target (VG 6.4 rule 8).", failure.Problem, StringComparison.Ordinal);
    }

    /// <summary>Hew's dice are the limit, so whatever else Hew did would be held to nothing: it reaches one unit and moves none into another.</summary>
    [Theory]
    [InlineData("onHit", "\"forcedMovement\": [{\"kind\": \"push\", \"squares\": 1, \"verbSourced\": false}]", "", "collides")]
    [InlineData("onHit", "\"forcedMovement\": [{\"kind\": \"push\", \"squares\": 1, \"verbSourced\": true}]", "", null)]
    [InlineData("onHit", "\"forcedMovement\": [{\"kind\": \"pull\", \"squares\": 1, \"verbSourced\": false}]", "", "collides")]
    [InlineData("onHit", "\"forcedMovement\": [{\"kind\": \"pull\", \"squares\": 1, \"verbSourced\": true}]", "", null)]
    [InlineData("onHit", "\"effects\": []", ", \"collision.enable\"", "collides")]
    [InlineData("onHit", "\"effects\": []", ", \"forcedMovement.push\"", "names \"forcedMovement.push\"")]
    [InlineData("onHit", "\"effects\": []", ", \"forcedMovement.pull\"", "names \"forcedMovement.pull\"")]
    [InlineData("none", "\"target\": {\"shape\": \"burst\", \"radius\": 1}", "", "has an area")]
    [InlineData("none", "\"target\": {\"shape\": \"single\", \"range\": 1, \"count\": 3}", "", "names 3 targets")]
    [InlineData("none", "\"target\": {\"shape\": \"single\", \"range\": 1}", "", null)]
    public void Hew_itself_adds_its_dice_to_one_unit_and_no_more(string cost, string does, string kind, string? says)
    {
        (string, Func<string, string>)[] options =
        [
            .. cost == "onHit" ? [] : new[] { Swap(Options, "\"ability.vanguard.hew\", \"subject\": \"hitTarget\", \"trigger\": \"onHit\"", "\"ability.vanguard.hew\", \"subject\": \"hitTarget\", \"trigger\": \"ownTurn\"") },
            .. kind.Length == 0 ? [] : new[] { Swap(Options, "\"damage.extraDice\"", $"\"damage.extraDice\"{kind}") },
        ];
        var failures = Hew(
            [
                Swap(
                    Abilities,
                    "\"ability.vanguard.hew\", \"kind\": \"limited\", \"cost\": \"onHit\", \"pool\": {\"id\": \"pool.techniques\", \"count\": 1}, \"damage\": [{\"type\": \"weapon\"",
                    $"\"ability.vanguard.hew\", \"kind\": \"limited\", \"cost\": \"{cost}\", \"pool\": {{\"id\": \"pool.techniques\", \"count\": 1}}, {does}, \"damage\": [{{\"type\": \"fire\""),
                .. options,
            ]);
        if (says is null)
        {
            Assert.Empty(failures);
            return;
        }

        var failure = Assert.Single(failures);
        Assert.Equal((Options, "$.options[1].ranks[0]"), (failure.File, failure.Field));
        Assert.StartsWith($"\"option.vanguard.hew\" {says}", failure.Problem, StringComparison.Ordinal);
    }

    // All forced movement of one use is one move, which ends once (CO 10.1; W 7.2 rule 4), so two pushes make one collision.
    [Fact]
    public void Two_pushes_of_one_use_are_one_collision() =>
        Assert.Empty(Hew(
            [
                Rate(673),
                Append(Abilities, "  {\"id\": \"ability.test.strike\", \"kind\": \"limited\", \"cost\": \"onHit\", \"pool\": {\"id\": \"pool.techniques\", \"count\": 1}, \"forcedMovement\": [{\"kind\": \"push\", \"squares\": 1, \"verbSourced\": false}, {\"kind\": \"push\", \"squares\": 1, \"verbSourced\": false}]}"),
                .. Option("test.strike", "ability.test.strike", kinds: "\"forcedMovement.push\", \"collision.enable\""),
                Swap(Classes, "\"option.vanguard.empower\"]", "\"option.vanguard.empower\", \"option.test.strike\"]"),
            ]));

    /// <summary>
    /// A kind that says a use adds dice, pushes or pulls, with no number behind it, is no use that adds nothing. An Empower
    /// line's move is the verb's (VG 6.6), and <c>collision.enable</c> beside a move says what it deals.
    /// </summary>
    [Theory]
    [InlineData(Stances, "\"movement.remainingZero\"", "damage.extraDice", "$.stances[0]", true)]
    [InlineData(Stances, "\"movement.remainingZero\"", "forcedMovement.push", "$.stances[0]", true)]
    [InlineData(Stances, "\"movement.remainingZero\"", "forcedMovement.pull", "$.stances[0]", true)]
    [InlineData(Stances, "\"movement.remainingZero\"", "forcedMovement.push\", \"collision.enable", "$.stances[0]", false)]
    [InlineData(Stances, "\"movement.remainingZero\"", "forcedMovement.pull\", \"collision.enable", "$.stances[0]", false)]
    [InlineData(Classes, "\"action.extra\"", "damage.extraDice", "$.classes[0].features[2]", true)]
    [InlineData(Classes, "\"action.extra\"", "forcedMovement.push", "$.classes[0].features[2]", true)]
    [InlineData(Classes, "\"action.extra\"", "forcedMovement.pull", "$.classes[0].features[2]", true)]
    [InlineData(Options, "\"verb.empower\"", "damage.extraDice", "$.options[0].ranks[0]", true)]
    [InlineData(Options, "\"verb.empower\"", "forcedMovement.push", "$.options[0].ranks[0]", true)]
    [InlineData(Options, "\"verb.empower\"", "forcedMovement.pull", "$.options[0].ranks[0]", true)]
    [InlineData(Lines, "\"save.disadvantage\"", "forcedMovement.push", "", false)]
    [InlineData(Lines, "\"save.disadvantage\"", "forcedMovement.pull", "", false)]
    public void A_kind_with_no_number_behind_it_fails(string file, string beside, string kind, string field, bool fails)
    {
        // A line that pushes also says how far (M1-20e).
        var failures = Hew(
            file == Lines && kind == ClassEffectKinds.Push
                ? [Swap(file, beside, $"{beside}, \"{kind}\""), Swap(file, "[\"control\"], ", "[\"control\"], \"pushSquares\": [1], ")]
                : [Swap(file, beside, $"{beside}, \"{kind}\"")]);
        if (!fails)
        {
            Assert.Empty(failures);
            return;
        }

        var failure = Assert.Single(failures);
        Assert.Equal((file, field), (failure.File, failure.Field));
        Assert.Contains($"names \"{kind}\", and no record says", failure.Problem, StringComparison.Ordinal);
        Assert.EndsWith("(VG 6.4 rule 8).", failure.Problem, StringComparison.Ordinal);
    }

    // Dice are measured by dice, a push by a push and a pull by a pull: a flat part or the other move is not what the kind says.
    [Theory]
    [InlineData("damage.extraDice", "\"damage\": [{\"type\": \"fire\", \"flat\": 1}]", 1)]
    [InlineData("damage.extraDice", "\"damage\": [{\"type\": \"fire\", \"dice\": \"1d2\"}]", 0)]
    [InlineData("forcedMovement.push", "\"forcedMovement\": [{\"kind\": \"pull\", \"squares\": 1, \"verbSourced\": false}]", 1)]
    [InlineData("forcedMovement.push", "\"forcedMovement\": [{\"kind\": \"push\", \"squares\": 1, \"verbSourced\": true}]", 0)]
    [InlineData("forcedMovement.pull", "\"forcedMovement\": [{\"kind\": \"push\", \"squares\": 1, \"verbSourced\": false}]", 1)]
    [InlineData("forcedMovement.pull", "\"forcedMovement\": [{\"kind\": \"pull\", \"squares\": 1, \"verbSourced\": true}]", 0)]
    public void A_kind_is_measured_by_the_part_it_names(string kind, string part, int failures) =>
        Assert.Equal(
            Enumerable.Repeat("$.options[3].ranks[0]", failures),
            Hew(
                [
                    Append(Abilities, $"  {{\"id\": \"ability.test.strike\", \"kind\": \"limited\", \"cost\": \"onHit\", \"pool\": {{\"id\": \"pool.techniques\", \"count\": 1}}, {part}}}"),
                    .. Option("test.strike", "ability.test.strike", kinds: $"\"{kind}\""),
                    Swap(Classes, "\"option.vanguard.empower\"]", "\"option.vanguard.empower\", \"option.test.strike\"]"),
                ]).Select(f => f.Field));

    // A feature's own ability is measured as an option's is: Onslaught, with a fixture ability in place of its own.
    [Theory]
    [InlineData("\"damage\": [{\"type\": \"fire\", \"dice\": \"1d4\"}]", 0)]
    [InlineData("\"damage\": [{\"type\": \"fire\", \"dice\": \"1d6\"}]", 2)]
    [InlineData("\"forcedMovement\": [{\"kind\": \"push\", \"squares\": 1, \"verbSourced\": false}]", 1)]
    [InlineData("\"forcedMovement\": [{\"kind\": \"pull\", \"squares\": 1, \"verbSourced\": false}]", 1)]
    public void A_features_own_ability_is_held_to_it(string payoff, int failures) =>
        Assert.Equal(
            failures,
            Hew(
                Rate(1000),
                Append(Abilities, $"  {{\"id\": \"ability.test.surge\", \"kind\": \"limited\", \"cost\": \"none\", \"pool\": {{\"id\": \"pool.surge\", \"count\": 1}}, \"target\": {{\"shape\": \"single\", \"range\": 1}}, {payoff}}}"),
                OnslaughtLinks("ability.test.surge"),
                Ungranted("ability.vanguard.onslaught"))
                .Count(f => f.Field == "$.classes[0].features[2]"));

    [Fact]
    public void A_line_rank_past_the_built_levels_is_not_read() =>
        Assert.Equal(
            [(Options, PressRank)],
            Hew(Rate(1000), Swap(Lines, PushLine, PushLine.Replace("Level\": 1", "Level\": 4", StringComparison.Ordinal) + ", \"collision.enable\""))
                .Select(f => (f.File, f.Field)));

    [Fact]
    public void A_use_is_had_from_its_features_level() =>
        Ceiling(
            "\"option.vanguard.press\" adds 2696 thousandths of a point from level 2", PressRank,
            [Rate(674), Swap(Classes, "\"feature.vanguard.techniques\", \"level\": 1", "\"feature.vanguard.techniques\", \"level\": 2"), .. NoGrants()]);

    // A grant at level 1 does not load with a link at level 2, or with none.
    private static (string File, Func<string, string> Edit)[] NoGrants() =>
        [
            Ungranted("ability.vanguard.empower"), Ungranted("ability.vanguard.hew"), Ungranted("ability.vanguard.onslaught"),
            Ungranted("ability.vanguard.press"),
        ];

    // A feature's own use and a line are had from their feature's level too.
    [Theory]
    [InlineData("feature.vanguard.onslaught", Classes, "\"action.extra\"", "$.classes[0].features[2]")]
    [InlineData("feature.vanguard.techniques", Lines, "\"save.disadvantage\"", "$.lines[8].ranks[0]")]
    public void A_features_use_and_a_line_are_had_from_the_features_level(string feature, string file, string beside, string field)
    {
        var failures = Hew(
            [Rate(1000), Swap(Classes, $"\"{feature}\", \"level\": 1", $"\"{feature}\", \"level\": 2"), Swap(file, beside, beside + ", \"collision.enable\""), .. NoGrants()]);
        var failure = Assert.Single(failures, f => f.File == file && f.Field == field);
        Assert.Contains("thousandths of a point from level 2,", failure.Problem, StringComparison.Ordinal);
    }

    private const string EmpowerKinds = "\"subject\": \"perLine\", \"trigger\": \"onHit\", \"rankCategory\": \"core\", \"tags\": [],\n   \"ranks\": [{\"rank\": 1, \"minClassLevel\": 1, \"effectKinds\": [\"verb.empower\"]";

    /// <summary>
    /// The lines are read where something of the class applies them (VG 6.6): an option, Hew included, a feature or a stance.
    /// Where nothing does, no unit has them; Practised Hand, which applies them too, names another kind here.
    /// </summary>
    [Theory]
    [InlineData(null, "", "", 0)]
    [InlineData(Options, "\"subject\": \"hitTarget\", \"trigger\": \"onHit\", \"rankCategory\": \"core\", \"tags\": [\"damage\"],\n   \"ranks\": [{\"rank\": 1, \"minClassLevel\": 1, \"effectKinds\": [", "\"subject\": \"perLine\", \"trigger\": \"onHit\", \"rankCategory\": \"core\", \"tags\": [\"damage\"],\n   \"ranks\": [{\"rank\": 1, \"minClassLevel\": 1, \"effectKinds\": [\"verb.empower\", ", 1)]
    [InlineData(Classes, "\"action.extra\"", "\"action.extra\", \"verb.empower\"", 1)]
    [InlineData(Stances, "\"movement.remainingZero\"", "\"movement.remainingZero\", \"verb.empower\"", 1)]
    public void The_lines_are_read_where_the_class_applies_them(string? file, string from, string to, int failures)
    {
        var found = Hew(
            [
                Rate(1000),
                Swap(Options, EmpowerKinds, EmpowerKinds.Replace("perLine", "hitTarget", StringComparison.Ordinal).Replace("verb.empower", "save.disadvantage", StringComparison.Ordinal)),
                Swap(Lines, PushLine, PushLine + ", \"collision.enable\""),
                Swap(SubclassesKind.File, "\"cost.free.empower\"", "\"save.disadvantage\""),
                .. file is null ? [] : new[] { Swap(file, from, to) },
            ]).Where(f => f.File == Lines).ToList();
        Assert.Equal(failures, found.Count);
        Assert.All(found, f => Assert.Contains("from level 1,", f.Problem, StringComparison.Ordinal));
    }

    /// <summary>Whichever rank of an option applies the lines: here the second alone.</summary>
    [Fact]
    public void An_option_whose_later_rank_applies_the_lines_brings_them() =>
        Assert.Single(
            Hew(
                Rate(1000),
                Swap(Options, "\"effectKinds\": [\"verb.empower\"]}", "\"effectKinds\": [\"save.disadvantage\"]}, {\"rank\": 2, \"minClassLevel\": 2, \"effectKinds\": [\"verb.empower\"]}"),
                Append("strings/en.json", Row("option.vanguard.empower.rank2.text", "Fixture.", "line")),
                Swap(Lines, PushLine, PushLine + ", \"collision.enable\""),
                Swap(SubclassesKind.File, "\"cost.free.empower\"", "\"save.disadvantage\"")),
            f => f.File == Lines);

    // Every place that can enable a collision is read, and Press collides by its record even when its rank does not say so.
    [Fact]
    public void Features_stances_ranks_and_lines_are_all_read() =>
        Assert.Equal(
            [(Classes, "$.classes[0].features[3]"), (Lines, "$.lines[5].ranks[0]"), (Options, PressRank), (Stances, "$.stances[0]")],
            Hew(
                Rate(1000),
                Swap(Options, ", \"collision.enable\"", ""),
                Swap(Classes, "\"cost.free.momentum\"", "\"cost.free.momentum\", \"collision.enable\""),
                Swap(Stances, "\"movement.remainingZero\"", "\"movement.remainingZero\", \"collision.enable\""),
                Swap(Lines, PushLine, PushLine + ", \"collision.enable\""))
                .Select(f => (f.File, f.Field)).OrderBy(f => f.File, StringComparer.Ordinal).ThenBy(f => f.Field, StringComparer.Ordinal));

    [Fact]
    public void Without_the_tuning_the_ceiling_fails()
    {
        var failure = Assert.Single(new HewCeilingCheck().Run(Without(Tuning)));
        Assert.Equal((Tuning, "$.validation"), (failure.File, failure.Field));
        Assert.Contains("there is no class tuning", failure.Problem, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("[4, 5, 10]", true)]
    [InlineData("[3, 5]", false)]
    public void A_tuning_that_names_no_built_level_fails(string levels, bool fails) =>
        Assert.Equal(
            fails ? ["$.validation.hewCeilingLevels"] : Array.Empty<string>(),
            Hew(Swap(Tuning, "[1, 4, 5, 10]", levels)).Select(f => f.Field));

    [Fact]
    public void The_uses_are_still_measured_when_no_level_is_built()
    {
        var failures = Hew(Rate(1000), Swap(Tuning, "[1, 4, 5, 10]", "[4, 5, 10]"));
        Assert.Equal(["$.validation.hewCeilingLevels", PressRank], failures.Select(f => f.Field));
        Assert.Contains("no level of the list is built; the built levels are 1 to 3", failures[0].Problem, StringComparison.Ordinal);
    }

    [Fact]
    public void Without_an_Empower_line_the_ceiling_fails()
    {
        Assert.Equal([(Lines, "$.lines")], new HewCeilingCheck().Run(Without(Lines)).Select(f => (f.File, f.Field)));
        Assert.Equal([(Lines, "$.lines")], Hew((Lines, _ => "{\"lines\": []}")).Select(f => (f.File, f.Field)));
    }

    private const string UseCap = ",\n   \"hewUseCap\": {\"byLevel\": [2, 2, 2]}";

    [Fact]
    public void A_class_without_Hew_has_no_ceiling() =>
        Assert.Empty(Hew(Rate(1000), Swap(Classes, "\"option.vanguard.hew\", ", ""), Ungranted("ability.vanguard.hew"), Swap(Classes, UseCap, "")));

    // The loader asks a cap of a class that adds dice, and of no other. Without Hew, nothing limits the dice.
    [Fact]
    public void A_class_that_adds_dice_without_Hew_fails()
    {
        var failure = Assert.Single(Hew(
            [.. Strike("\"dice\": \"1d4\"", 1, "\"damage.extraDice\""), Swap(Classes, "\"option.vanguard.hew\", ", ""), Ungranted("ability.vanguard.hew")]));
        Assert.Equal((Classes, "$.classes[0].hewUseCap"), (failure.File, failure.Field));
        Assert.Equal(
            "\"class.vanguard\" has an option that adds dice and no \"option.vanguard.hew\", which sets their limit (VG 6.4 rule 8).", failure.Problem);
    }

    // Hew is known by its id, so a label that is lost loses no limit.
    [Fact]
    public void A_Hew_that_names_no_dice_is_still_the_ceiling() =>
        Assert.Equal(
            [PressRank, PressRank],
            Hew(Rate(1000), Swap(Tuning, "\"critPermille\": 50", "\"critPermille\": 0"), Swap(Abilities, "\"weapon\", " + HewDice, "\"weapon\", \"dice\": \"1d2\""), Swap(Options, "damage.extraDice", "save.disadvantage"), Swap(Classes, UseCap, ""))
                .Select(f => f.Field));

    private static void Ceiling(string? says, string field, params (string File, Func<string, string> Edit)[] edits)
    {
        var failures = Hew(edits);
        if (says is null)
        {
            Assert.Empty(failures);
            return;
        }

        var failure = Assert.Single(failures);
        Assert.Equal(("content.VG132.HewCeiling", Options, field), (failure.Check.Value, failure.File, failure.Field));
        Assert.Contains(says, failure.Problem, StringComparison.Ordinal);
    }

    // --- TechniquePickerSize ---

    /// <summary>The Vanguard has three; six is the most, wherever they are listed, and an option no unit reaches is not known.</summary>
    [Theory]
    [InlineData(3, 1, false, null)]
    [InlineData(4, 1, false, 7)]
    [InlineData(4, 12, false, 7)]
    [InlineData(4, 13, false, null)] // the last option comes after the highest level
    [InlineData(4, 1, true, 7)] // the same pool, over two features
    [InlineData(3, 1, true, null)]
    public void At_most_six_options_of_a_pool_can_be_known(int extra, int lastLevel, bool second, int? known)
    {
        int[] added = [.. Enumerable.Range(1, extra)];
        string ids = string.Join(", ", added.Select(n => $"\"option.test.o{n}\""));
        var failures = RunWith(
            new TechniquePickerSizeCheck(),
            [Abilities],
            [
                (Abilities, text => added.Aggregate(text, (t, n) => Append(Abilities, Charge(n)).Edit(t))),
                .. added.SelectMany(n => Option($"test.o{n}", $"ability.test.o{n}", n == extra ? lastLevel : 1)),
                second
                    ? Swap(Classes, "\"effectKinds\": [\"momentum.load\", \"cost.free.momentum\"], \"subject\": \"self\", \"trigger\": \"techniquePaid\",\n      \"flag\": {\"heldBy\": \"source\", \"display\": \"glint\"}", $"\"pool\": \"pool.techniques\", \"options\": [{ids}]")
                    : Swap(Classes, "\"option.vanguard.empower\"]", $"\"option.vanguard.empower\", {ids}]"),
            ]);
        if (known is null)
        {
            Assert.Empty(failures);
            return;
        }

        var failure = Assert.Single(failures);
        Assert.Equal((Classes, $"$.classes[0].features[{(second ? 3 : 1)}].options"), (failure.File, failure.Field));
        Assert.Contains($"\"class.vanguard\" can know {known} options of \"pool.techniques\"; the picker holds 6", failure.Problem, StringComparison.Ordinal);
    }

    // Seven options on one feature and two on a later one of the same pool: the first is over, and it alone is reported.
    [Fact]
    public void The_picker_fails_once_a_pool()
    {
        int[] added = [.. Enumerable.Range(1, 6)];
        string Ids(IEnumerable<int> of) => string.Join(", ", of.Select(n => $"\"option.test.o{n}\""));
        var failure = Assert.Single(RunWith(
            new TechniquePickerSizeCheck(),
            [Abilities],
            [
                Append(Abilities, [.. added.Select(Charge)]),
                .. added.SelectMany(n => Option($"test.o{n}", $"ability.test.o{n}")),
                Swap(Classes, "\"effectKinds\": [\"momentum.load\", \"cost.free.momentum\"], \"subject\": \"self\", \"trigger\": \"techniquePaid\",\n      \"flag\": {\"heldBy\": \"source\", \"display\": \"glint\"}", $"\"pool\": \"pool.techniques\", \"options\": [{Ids(added.Skip(4))}]"),
                Swap(Classes, "\"option.vanguard.empower\"]", $"\"option.vanguard.empower\", {Ids(added.Take(4))}]"),
            ]));
        Assert.Equal((Classes, "$.classes[0].features[1].options"), (failure.File, failure.Field));
        Assert.Contains("can know 7 options", failure.Problem, StringComparison.Ordinal);
    }

    // The picker offers what one pool pays for, so four options of another pool are counted apart.
    [Fact]
    public void Options_of_another_pool_are_counted_apart()
    {
        int[] added = [1, 2, 3, 4];
        string ids = string.Join(", ", added.Select(n => $"\"option.test.o{n}\""));
        Assert.Empty(RunWith(
            new TechniquePickerSizeCheck(),
            [Abilities],
            [
                Append(Abilities, [.. added.Select(n => $"  {{\"id\": \"ability.test.o{n}\", \"kind\": \"limited\", \"cost\": \"none\", \"pool\": {{\"id\": \"pool.surge\", \"count\": 1}}, \"target\": {{\"shape\": \"self\"}}}}")]),
                Append(Options, [.. added.Select(n => $"  {{\"id\": \"option.test.o{n}\", \"pool\": \"pool.surge\", \"ability\": \"ability.test.o{n}\", \"subject\": \"self\", \"trigger\": \"ownTurn\", \"rankCategory\": \"other\", \"tags\": [], \"ranks\": [{{\"rank\": 1, \"minClassLevel\": 1, \"effectKinds\": [\"action.extra\"]}}]}}")]),
                Append("strings/en.json", [.. added.SelectMany(n => new[] { Row($"option.test.o{n}.name", $"Fixture o{n}", "name"), Row($"option.test.o{n}.rank1.text", "Fixture.", "line") })]),
                Swap(Classes, "\"pool\": \"pool.surge\", \"effectKinds\": [\"action.extra\"], \"subject\": \"self\", \"trigger\": \"ownTurn\",\n      \"ability\": \"ability.vanguard.onslaught\"", $"\"pool\": \"pool.surge\", \"options\": [{ids}]"),
                Ungranted("ability.vanguard.onslaught"),
            ]));
    }

    private static string Charge(int n) =>
        $"  {{\"id\": \"ability.test.o{n}\", \"kind\": \"limited\", \"cost\": \"onHit\", \"pool\": {{\"id\": \"pool.techniques\", \"count\": 1}}}}";

    // --- FlagNotCondition ---

    /// <summary>A flag of each of the three records, with a condition's kind: a record's, or one of the three defined in code.</summary>
    [Theory]
    [InlineData(Classes, "\"momentum.load\"", "movement.speedZero", "$.classes[0].features[3].effectKinds[0]", "cond.grappled")]
    [InlineData(Classes, "\"cost.free.momentum\"", "attack.disadvantage", "$.classes[0].features[3].effectKinds[1]", "cond.frightened")] // the first of two
    [InlineData(Classes, "\"momentum.load\"", "control.hardImmune", "$.classes[0].features[3].effectKinds[0]", "cond.steeled")]
    [InlineData(Classes, "\"momentum.load\"", "control.hardDowngrade", "$.classes[0].features[3].effectKinds[0]", "cond.unyielding")]
    [InlineData(Classes, "\"momentum.load\"", "control.lockoutImmune", "$.classes[0].features[3].effectKinds[0]", "cond.unyielding")]
    [InlineData(Classes, "\"momentum.load\"", "control.turnPartLimit", "$.classes[0].features[3].effectKinds[0]", "cond.unyielding")]
    [InlineData(Classes, "\"momentum.load\"", "control.turnPartImmune", "$.classes[0].features[3].effectKinds[0]", "cond.composed")]
    [InlineData(Stances, "\"movement.remainingZero\"", "movement.speedZero", "$.stances[0].effectKinds[0]", "cond.grappled")]
    [InlineData(Lines, "\"opportunityAttack.deny\"", "reaction.deny", "$.lines[1].ranks[0].effectKinds[0]", "cond.dazed")]
    public void A_flag_that_does_what_a_condition_does_fails(string file, string from, string kind, string field, string condition)
    {
        var failure = Assert.Single(Run(new FlagNotConditionCheck(), Swap(file, from, $"\"{kind}\"")));
        Assert.Equal((file, field), (failure.File, failure.Field));
        Assert.Contains($"does \"{kind}\", as \"{condition}\" does", failure.Problem, StringComparison.Ordinal);
    }

    // Each rank of a line with a flag is read.
    [Fact]
    public void A_lines_second_rank_is_held_to_the_table_too()
    {
        var failure = Assert.Single(Run(
            new FlagNotConditionCheck(),
            Swap(Lines, "[\"opportunityAttack.deny\"]}", "[\"opportunityAttack.deny\"]}, {\"rank\": 2, \"minClassLevel\": 2, \"effectKinds\": [\"reaction.deny\"]}"),
            Append("strings/en.json", Row("empower.lunge.rank2.text", "Fixture.", "line"))));
        Assert.Equal((Lines, "$.lines[1].ranks[1].effectKinds[0]"), (failure.File, failure.Field));
    }

    /// <summary>
    /// The one vocabulary is the table's too, so the row of a condition that keeps hard conditions away may say so (VG 9.2 asks
    /// one row of each catalogued condition). Of a row in the table and one in code with the same kind, the table's is named.
    /// </summary>
    [Fact]
    public void A_row_of_the_table_may_name_a_control_kind_and_is_named_first()
    {
        var failure = Assert.Single(Run(
            new FlagNotConditionCheck(),
            Swap(Equiv, "\"grapple.hold\"", "\"control.hardImmune\""),
            Swap(Classes, "\"momentum.load\"", "\"control.hardImmune\"")));
        Assert.Equal((Classes, "$.classes[0].features[3].effectKinds[0]"), (failure.File, failure.Field));
        Assert.Contains("as \"cond.grappling\" does", failure.Problem, StringComparison.Ordinal);
    }

    // The other way round: a condition that comes to do what a flag does.
    [Fact]
    public void A_condition_that_does_what_a_flag_does_fails()
    {
        var failure = Assert.Single(Run(new FlagNotConditionCheck(), Swap(Equiv, "\"grapple.hold\"", "\"movement.remainingZero\"")));
        Assert.Equal((Stances, "$.stances[0].effectKinds[0]"), (failure.File, failure.Field));
    }

    // What a record without a flag does is no state, and a condition that does the same is no fault.
    [Theory]
    [InlineData("\"forcedMovement.push\"")] // Push's line and Press's rank
    [InlineData("\"action.extra\"")] // Onslaught, a feature
    public void A_record_without_a_flag_is_not_read(string kind) =>
        Assert.Empty(Run(new FlagNotConditionCheck(), Swap(Equiv, "\"grapple.hold\"", kind)));

    private const string StanceFlag = ",\n   \"flag\": {\"heldBy\": \"turnPipeline\", \"display\": \"row\"}";

    [Fact]
    public void A_stance_without_a_flag_is_not_read() =>
        Assert.Empty(Run(
            new FlagNotConditionCheck(), Swap(Equiv, "\"grapple.hold\"", "\"movement.remainingZero\""), Swap(Stances, StanceFlag, "")));

    // The table is missed only where a record has a flag.
    [Fact]
    public void No_table_is_no_fault_where_no_record_has_a_flag()
    {
        var files = ItemFixtures.EditedRepository(
            Swap(Classes, ",\n      \"flag\": {\"heldBy\": \"source\", \"display\": \"glint\"}", ""),
            Swap(Stances, StanceFlag, ""),
            (Lines, text => text
                .Replace(", \"flag\": {\"heldBy\": \"source\", \"display\": \"glint\"}", "", StringComparison.Ordinal)
                .Replace(", \"flag\": {\"heldBy\": \"source\", \"display\": \"row\"}", "", StringComparison.Ordinal)));
        Assert.DoesNotContain(files, f => f.Name is Classes or Stances or Lines && f.Text.Contains("\"flag\"", StringComparison.Ordinal));
        Assert.Empty(new FlagNotConditionCheck().Run(ContentLoader.Load(files.Where(f => f.Name != Equiv))));
    }

    // An empty list of lines loads, and is as good as none.
    [Fact]
    public void With_an_empty_list_of_lines_the_flag_check_fails() =>
        Assert.Equal([(Lines, "$.lines")], Run(new FlagNotConditionCheck(), (Lines, _ => "{\"lines\": []}")).Select(f => (f.File, f.Field)));

    [Theory]
    [InlineData(Equiv, "$.equiv", "there is no condition equivalence table")]
    [InlineData(Lines, "$.lines", "there is no Empower line")]
    public void Without_the_table_or_the_lines_the_flag_check_fails(string file, string field, string says)
    {
        var failure = Assert.Single(new FlagNotConditionCheck().Run(Without(file)));
        Assert.Equal((file, field), (failure.File, failure.Field));
        Assert.Contains(says, failure.Problem, StringComparison.Ordinal);
    }

    [Fact]
    public void Without_the_table_the_rows_in_code_are_still_read()
    {
        var files = ItemFixtures.EditedRepository(Swap(Classes, "\"momentum.load\"", "\"control.hardImmune\""));
        Assert.Equal(
            [(Equiv, "$.equiv"), (Classes, "$.classes[0].features[3].effectKinds[0]")],
            new FlagNotConditionCheck().Run(ContentLoader.Load(files.Where(f => f.Name != Equiv))).Select(f => (f.File, f.Field)));
    }

    /// <summary>A condition defined in code has no record, so it has its row in code; a new one needs its own.</summary>
    [Fact]
    public void Each_condition_defined_in_code_has_a_row() =>
        Assert.Equal(CoreConditions.CoreDefinitions.Select(d => d.Id), ConditionEquivalence.Core.Select(r => r.Id));

    // --- TechniquePush ---

    [Fact]
    public void A_gear_charge_with_the_mark_fails()
    {
        var failures = Run(
            new TechniquePushCheck(),
            Swap(Abilities, "\"squares\": 2, \"verbSourced\": false", "\"squares\": 2, \"verbSourced\": false, \"techniquePush\": true"));
        Assert.Equal(
            [(Abilities, "$.abilities[3].forcedMovement[0].techniquePush"), (PropertiesKind.File, "$.properties[49].grants.ability")],
            failures.Select(f => (f.File, f.Field)));
        Assert.Contains("\"ability.item.thunderous\" is no class option's ability", failures[0].Problem, StringComparison.Ordinal);
    }

    // Of several marked parts the first is named, by its place among all the parts.
    [Fact]
    public void The_first_marked_part_is_named()
    {
        const string Part = "{\"kind\": \"push\", \"squares\": 1, \"verbSourced\": false";
        var failures = Run(
            new TechniquePushCheck(),
            Swap(Abilities, "{\"kind\": \"push\", \"squares\": 2, \"verbSourced\": false}", $"{Part}}}, {Part}, \"techniquePush\": true}}, {Part}, \"techniquePush\": true}}"));
        Assert.Equal("$.abilities[3].forcedMovement[1].techniquePush", failures[0].Field);
    }

    /// <summary>The size limit reads the mark (M1-20d), so a Technique's push without it fails, unless a verb makes the push.</summary>
    [Fact]
    public void A_Techniques_push_without_the_mark_fails()
    {
        const string Marked = "\"verbSourced\": false, \"techniquePush\": true}";
        const string PressRecord =
            "\"cost\": \"onHit\", \"pool\": {\"id\": \"pool.techniques\", \"count\": 1}, \"forcedMovement\": [{\"kind\": \"push\", \"squares\": 1, " + Marked;
        var failure = Assert.Single(Run(new TechniquePushCheck(), Swap(Abilities, Marked, "\"verbSourced\": false}")));
        Assert.Equal((Abilities, "$.abilities[8].forcedMovement[0]"), (failure.File, failure.Field));
        Assert.Contains("\"ability.vanguard.press\" is a class option's onHit ability", failure.Problem, StringComparison.Ordinal);

        Assert.Empty(Run(new TechniquePushCheck(), Swap(Abilities, Marked, "\"verbSourced\": true}")));

        // The loader allows the mark on an onHit ability only, so the push of a bonus action needs none.
        string bonus = PressRecord
            .Replace("\"cost\": \"onHit\"", "\"cost\": \"bonus\", \"target\": {\"shape\": \"single\", \"range\": 1}", StringComparison.Ordinal)
            .Replace(", \"techniquePush\": true", "", StringComparison.Ordinal);
        const string Trigger = "\"ability\": \"ability.vanguard.press\", \"subject\": \"hitTarget\", \"trigger\": ";
        Assert.Empty(RunWith(
            new TechniquePushCheck(), [TalentsKind.File], Swap(Abilities, PressRecord, bonus), Swap(Options, Trigger + "\"onHit\"", Trigger + "\"bonusAction\""),
            Swap(TalentsKind.File, "\"onHit\",\n   \"modifies\"", "\"bonusAction\",\n   \"modifies\""))); // Pivot has Press's trigger
    }

    [Fact]
    public void A_property_that_grants_Press_fails()
    {
        var failure = Assert.Single(Run(
            new TechniquePushCheck(), Swap(PropertiesKind.File, "\"ability.item.thunderous\"", "\"ability.vanguard.press\"")));
        Assert.Equal((PropertiesKind.File, "$.properties[49].grants.ability"), (failure.File, failure.Field));
        Assert.Contains("grants \"ability.vanguard.press\", whose push is a Technique's", failure.Problem, StringComparison.Ordinal);
    }

    // --- The fixtures ---

    private static ImmutableArray<CheckFailure> Run(IStaticCheck check, params (string File, Func<string, string> Edit)[] edits) =>
        RunWith(check, [], edits);

    // The files of loadOnly are edited only so that a fixture record loads; the check does not read them.
    private static ImmutableArray<CheckFailure> RunWith(
        IStaticCheck check, string[] loadOnly, params (string File, Func<string, string> Edit)[] edits)
    {
        // An edit that changes the result is of a declared file; the strings only let a fixture record load.
        Assert.All(edits.Where(e => e.File != "strings/en.json" && !loadOnly.Contains(e.File)), e => Assert.Contains(e.File, check.Reads));
        return check.Run(ItemFixtures.RepositoryWith(edits));
    }

    private static ContentSet Without(string file) => ContentLoader.Load(ItemFixtures.EditedRepository().Where(f => f.Name != file));
}
