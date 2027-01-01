using Dungeon.Core.AbilityModel;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Content;
using Dungeon.Core.Items;
using Dungeon.Core.MonsterModel;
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
    private const string Abilities = "abilities/abilities.json";
    private const string Onslaught = "ability.vanguard.onslaught";
    private const string PatchUp = "ability.vanguard.patch_up";
    private const string PatchUpTags = "\"tags\": [\"restDefensiveTool\", \"chassisOnly\"]";

    [Theory]
    [InlineData("content.DH21.MissingRestDefensiveTool")]
    [InlineData("content.ABL145.CapOfEight")]
    [InlineData("content.ABL145.ClassPools")]
    [InlineData("content.ABL145.ClassAtWills")]
    [InlineData("content.CL122.ForbiddenClassGrant")]
    [InlineData("content.CL122.UngrantedClassLink")]
    [InlineData("content.CL122.UnlinkedClassGrant")]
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
        Assert.Equal<string>([Classes, PoolsKind.File, Abilities], new MissingRestDefensiveToolCheck().Reads);
        Assert.Equal<string>([Classes, PoolsKind.File], new CapOfEightCheck().Reads);
        Assert.Equal<string>([Classes, PoolsKind.File, OptionsKind.File, Abilities], new ClassPoolsCheck().Reads);
        Assert.Equal<string>([Classes, Abilities], new ClassAtWillsCheck().Reads);
        Assert.Equal<string>(
            [Classes, OptionsKind.File, StancesKind.File, EmpowerKind.File, SubclassesKind.File, TalentsKind.File], new ForbiddenClassGrantCheck().Reads);
        Assert.Equal<string>([Classes, OptionsKind.File], new UngrantedClassLinkCheck().Reads);
        Assert.Equal<string>([Classes, OptionsKind.File], new UnlinkedClassGrantCheck().Reads);
        Assert.Equal<string>(
            [Classes, OptionsKind.File, PoolsKind.File, StancesKind.File, EmpowerKind.File, SubclassesKind.File, TalentsKind.File, ItemsKind.File, MonstersKind.File],
            new ClassGatedContentCheck().Reads);
    }

    // --- MissingRestDefensiveTool ---

    private const string MomentumText = "\"effectKinds\": [\"momentum.load\", \"cost.free.momentum\"], \"subject\": \"self\", \"trigger\": \"techniquePaid\"";

    private static string Mend(int permille) =>
        $"  {{\"id\": \"ability.test.mend\", \"kind\": \"limited\", \"cost\": \"bonus\", \"pool\": {{\"id\": \"pool.second_wind\", \"count\": 1}}, \"target\": {{\"shape\": \"self\"}}, \"heal\": {{\"kind\": \"healRecovery\", \"permille\": {permille}}}}}";

    [Fact]
    public void A_class_with_no_rest_tool_fails() =>
        Fails(
            new MissingRestDefensiveToolCheck(), Classes, "$.classes[0].features", "has 0 features tagged",
            Swap(Classes, PatchUpTags, "\"tags\": [\"chassisOnly\"]"));

    // The second tool breaks no other rule, so the count alone fails.
    [Fact]
    public void A_class_with_two_rest_tools_fails() =>
        Fails(
            new MissingRestDefensiveToolCheck(), Classes, "$.classes[0].features", "has 2 features tagged",
            Append(Abilities, Mend(500)),
            Swap(Classes, MomentumText, "\"tags\": [\"restDefensiveTool\"], \"pool\": \"pool.second_wind\", \"effectKinds\": [\"heal.recovery\"], \"subject\": \"self\", \"trigger\": \"bonusAction\", \"ability\": \"ability.test.mend\""));

    // Each row breaks one rule of the tool, and the failure is at the key to edit. Patch Up is not granted here: a class
    // without its link, or with a later one, would not load with the grant.
    [Theory]
    [InlineData("\"feature.vanguard.patch_up\", \"level\": 1", "\"feature.vanguard.patch_up\", \"level\": 2", "level", "arrives at level 2; a class has it from level 1")]
    [InlineData("\"self\", \"trigger\": \"bonusAction\"", "\"hitTarget\", \"trigger\": \"bonusAction\"", "subject", "is not for the unit that has it")]
    [InlineData("[\"heal.recovery\"]", "[\"action.extra\"]", "effectKinds", "does not name heal.recovery")]
    public void A_rest_tool_that_breaks_one_rule_fails_at_its_key(string from, string to, string key, string says) =>
        Fails(new MissingRestDefensiveToolCheck(), Classes, "$.classes[0].features[0]." + key, says, Swap(Classes, from, to), Ungranted(PatchUp));

    // Grim Resolve has the trigger of the feature it modifies, so its file changes too; the check does not read that file.
    [Fact]
    public void A_rest_tool_without_an_ability_fails_at_its_ability()
    {
        var failure = Assert.Single(new MissingRestDefensiveToolCheck().Run(ItemFixtures.RepositoryWith(
            Swap(Classes, "\"bonusAction\", \"ability\": \"ability.vanguard.patch_up\"", "\"ownTurn\""), Ungranted(PatchUp),
            Swap(TalentsKind.File, "\"bonusAction\"", "\"ownTurn\""))));
        Assert.Equal((Classes, "$.classes[0].features[0].ability"), (failure.File, failure.Field));
        Assert.Contains("links no ability with a heal block", failure.Problem, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("\"refill\": \"rest\", \"max\": {\"byLevel\": [1, 1, 1]}", "\"refill\": \"camp\", \"max\": {\"byLevel\": [1, 1, 1]}", "whose refill is \"camp\" and not \"rest\"")]
    [InlineData("\"refill\": \"rest\", \"max\": {\"byLevel\": [1, 1, 1]}", "\"refill\": \"rest\", \"max\": {\"byLevel\": [0, 1, 1]}", "which holds 0 at level 1")]
    [InlineData("\"refill\": \"rest\", \"max\": {\"byLevel\": [1, 1, 1]}", "\"refill\": \"rest\", \"max\": {\"byLevel\": [1, 1, 0]}", "which holds 0 at level 3")]
    public void A_rest_tool_whose_pool_does_not_serve_it_fails(string from, string to, string says) =>
        Fails(new MissingRestDefensiveToolCheck(), Classes, "$.classes[0].features[0].pool", says, Swap(PoolsKind.File, from, to));

    [Fact]
    public void A_rest_tool_without_a_pool_fails() =>
        Fails(
            new MissingRestDefensiveToolCheck(), Classes, "$.classes[0].features[0].pool", "spends no pool",
            Swap(Classes, "\"pool\": \"pool.second_wind\", ", ""),
            Swap(Abilities, "\"pool\": {\"id\": \"pool.second_wind\", \"count\": 1}, ", ""));

    [Fact]
    public void A_linked_ability_without_a_heal_fails() =>
        Fails(
            new MissingRestDefensiveToolCheck(), Classes, "$.classes[0].features[0].ability", "links no ability with a heal block",
            Swap(Abilities, ", \"heal\": {\"kind\": \"healRecovery\", \"permille\": 1000}", ""));

    [Fact]
    public void A_rest_tool_may_do_more_than_heal() =>
        Assert.Empty(new MissingRestDefensiveToolCheck().Run(
            ItemFixtures.RepositoryWith(Swap(Classes, "[\"heal.recovery\"]", "[\"action.extra\", \"heal.recovery\"]"))));

    /// <summary>DH 21.2: 1000 permille is the one fighter-type Patch Up's; any other class's rest tool heals at most 500.</summary>
    [Theory]
    [InlineData(500, false)]
    [InlineData(501, true)]
    [InlineData(1000, true)]
    public void Another_classs_rest_tool_heals_at_most_half(int permille, bool fails)
    {
        (string, Func<string, string>)[] edits =
        [
            Append(Abilities, Mend(permille)),
            .. SecondClass(c => c.Replace($"\"{PatchUp}\", ", "", StringComparison.Ordinal).Replace(PatchUp, "ability.test.mend", StringComparison.Ordinal)),
        ];
        if (fails)
        {
            Fails(
                new MissingRestDefensiveToolCheck(), Abilities, AppendedAbility + ".heal.permille",
                $"heals {permille} permille of Recovery; the limit for \"feature.test.patch_up\" is 500", edits);
        }
        else
        {
            Assert.Empty(new MissingRestDefensiveToolCheck().Run(ItemFixtures.RepositoryWith(edits)));
        }
    }

    // Patch Up's own record is within Patch Up's limit, and too much for the class beside it.
    [Fact]
    public void Another_class_may_not_link_Patch_Up_itself()
    {
        var failure = Assert.Single(new MissingRestDefensiveToolCheck().Run(ItemFixtures.RepositoryWith(SecondClass())));
        Assert.Equal((Abilities, "$.abilities[7].heal.permille"), (failure.File, failure.Field));
    }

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

    // Onslaught's record loses its hook with it: an extra action is paid from a camp pool or does not load (M1-20b).
    [Fact]
    public void A_class_without_a_camp_pool_fails() =>
        Fails(
            new ClassPoolsCheck(), Classes, "$.classes[0].pools",
            Swap(PoolsKind.File, "\"camp\"", "\"rest\""), Swap(Abilities, "\"hook\": \"onslaught\", ", ""));

    [Fact]
    public void A_class_without_a_rest_pool_fails() =>
        Fails(
            new ClassPoolsCheck(),
            Classes,
            "$.classes[0].pools",
            (PoolsKind.File, text => text.Replace("\"rest\"", "\"camp\"", StringComparison.Ordinal)));

    [Fact]
    public void A_pool_that_no_feature_spends_fails() =>
        Fails(
            new ClassPoolsCheck(), Classes, "$.classes[0].pools[3]", "no feature of \"class.vanguard\" spends \"pool.test_1\"",
            Append(PoolsKind.File, Pool(1)), Swap(Classes, "\"pool.surge\"],", ClassPools(1)));

    // A pool counts from its first spender's level: 0 before it is no fault, 0 at it or after it is.
    [Theory]
    [InlineData("[0, 1, 1]", 1, 1)]
    [InlineData("[1, 0, 1]", 1, 2)]
    [InlineData("[1, 1, 0]", 1, 3)]
    [InlineData("[0, 1, 1]", 2, null)]
    [InlineData("[1, 0, 1]", 2, 2)]
    public void A_pool_that_holds_0_where_a_feature_spends_it_fails(string max, int level, int? empty)
    {
        (string, Func<string, string>)[] edits =
        [
            Swap(PoolsKind.File, "\"refill\": \"camp\", \"max\": {\"byLevel\": [1, 1, 1]}", "\"refill\": \"camp\", \"max\": {\"byLevel\": " + max + "}"),
            .. level == 1 ? [] : new[] { Swap(Classes, "\"level\": 1, \"pool\": \"pool.surge\"", $"\"level\": {level}, \"pool\": \"pool.surge\""), Ungranted(Onslaught) },
        ];
        if (empty is null)
        {
            Assert.Empty(new ClassPoolsCheck().Run(ItemFixtures.RepositoryWith(edits)));
            return;
        }

        Fails(
            new ClassPoolsCheck(), Classes, "$.classes[0].pools[2]",
            $"\"pool.surge\" holds 0 at level {empty}, where \"feature.vanguard.onslaught\" spends it", edits);
    }

    // Two features spend the pool: it counts from the lower level, wherever that feature is listed.
    [Fact]
    public void A_pool_counts_from_its_lowest_spender() =>
        Fails(
            new ClassPoolsCheck(), Classes, "$.classes[0].pools[2]", "\"pool.surge\" holds 0 at level 1, where \"feature.vanguard.momentum\" spends it",
            Swap(PoolsKind.File, "\"refill\": \"camp\", \"max\": {\"byLevel\": [1, 1, 1]}", "\"refill\": \"camp\", \"max\": {\"byLevel\": [0, 1, 1]}"),
            Swap(Classes, "\"level\": 1, \"pool\": \"pool.surge\"", "\"level\": 2, \"pool\": \"pool.surge\""),
            Ungranted(Onslaught),
            Swap(Classes, "\"feature.vanguard.momentum\", \"level\": 1", "\"feature.vanguard.momentum\", \"level\": 1, \"pool\": \"pool.surge\""));

    /// <summary>A linked ability that costs more than its pool holds can never be paid for: the rest tool's, or a Technique's.</summary>
    [Theory]
    [InlineData("pool.second_wind", "\"target\"", 2, 7, "\"ability.vanguard.patch_up\" costs 2 of \"pool.second_wind\", which holds 1 at level 1 (AB 6.2).")]
    [InlineData("pool.techniques", "\"forcedMovement\"", 3, 8, "\"ability.vanguard.press\" costs 3 of \"pool.techniques\", which holds 2 at level 1 (AB 6.2).")]
    [InlineData("pool.techniques", "\"forcedMovement\"", 2, 8, null)]
    public void A_linked_ability_costs_at_most_what_its_pool_holds(string pool, string next, int count, int ability, string? says)
    {
        var edit = Swap(Abilities, $"\"pool\": {{\"id\": \"{pool}\", \"count\": 1}}, {next}", $"\"pool\": {{\"id\": \"{pool}\", \"count\": {count}}}, {next}");
        if (says is null)
        {
            Assert.Empty(new ClassPoolsCheck().Run(ItemFixtures.RepositoryWith(edit)));
            return;
        }

        Fails(new ClassPoolsCheck(), Abilities, $"$.abilities[{ability}].pool.count", says, edit);
    }

    // The cost counts at every built level from the link's on, and an empty pool is reported once, as empty.
    [Theory]
    [InlineData("[2, 2, 2]", 1, null, null)]
    [InlineData("[2, 1, 2]", 1, AppendedAbility + ".pool.count", "holds 1 at level 2")]
    [InlineData("[2, 2, 1]", 1, AppendedAbility + ".pool.count", "holds 1 at level 3")]
    [InlineData("[1, 2, 2]", 1, AppendedAbility + ".pool.count", "holds 1 at level 1")]
    [InlineData("[1, 2, 2]", 2, null, null)]
    [InlineData("[2, 0, 2]", 1, "$.classes[0].pools[2]", "holds 0 at level 2")]
    public void A_cost_is_held_to_its_pool_from_the_links_level(string max, int level, string? field, string? says)
    {
        var failures = new ClassPoolsCheck().Run(ItemFixtures.RepositoryWith(
            [
                Append(Abilities, "  {\"id\": \"ability.test.surge\", \"kind\": \"limited\", \"cost\": \"none\", \"pool\": {\"id\": \"pool.surge\", \"count\": 2}, \"target\": {\"shape\": \"self\"}}"),
                Swap(PoolsKind.File, "\"refill\": \"camp\", \"max\": {\"byLevel\": [1, 1, 1]}", "\"refill\": \"camp\", \"max\": {\"byLevel\": " + max + "}"),
                .. level == 1 ? [] : new[] { Swap(Classes, "\"level\": 1, \"pool\": \"pool.surge\"", $"\"level\": {level}, \"pool\": \"pool.surge\"") },
                OnslaughtLinks("ability.test.surge"),
                Ungranted(Onslaught),
            ]));
        Assert.Equal(field, failures.SingleOrDefault()?.Field);
        Assert.Contains(says ?? "", failures.SingleOrDefault()?.Problem ?? "", StringComparison.Ordinal);
    }

    // An option's ability is had from its rank's level.
    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 0)]
    public void An_options_cost_is_held_from_its_rank(int level, int failures) =>
        Assert.Equal(
            Enumerable.Repeat(AppendedAbility + ".pool.count", failures),
            new ClassPoolsCheck().Run(ItemFixtures.RepositoryWith(
                [
                    Append(Abilities, "  {\"id\": \"ability.test.big\", \"kind\": \"limited\", \"cost\": \"onHit\", \"pool\": {\"id\": \"pool.techniques\", \"count\": 2}}"),
                    .. Option("test.big", "ability.test.big", level),
                    Swap(PoolsKind.File, "[2, 2, 2]", "[1, 2, 2]"),
                    Swap(Classes, "[2, 2, 2]", "[1, 2, 2]"),
                    Swap(Classes, "\"option.vanguard.empower\"]", "\"option.vanguard.empower\", \"option.test.big\"]"),
                ])).Select(f => f.Field));

    // --- ClassAtWills ---

    // The class's one grants row, as the file writes it.
    private static readonly string Grants = GrantsRow(ItemFixtures.RepositoryFiles.Single(f => f.Name == Classes).Text);

    private static string GrantsRow(string text)
    {
        int from = text.IndexOf("{\"level\": 1, \"abilities\": [", StringComparison.Ordinal);
        return text[from..(text.IndexOf("]}", from, StringComparison.Ordinal) + 2)];
    }

    private const string TooFew = "has 1 at-will abilities at level 1";
    private const string NoDamage = "has no at-will ability at level 1 that deals damage";

    [Theory]
    [InlineData("""{"level": 1, "abilities": ["act.attack", "act.dash"]}""")]
    [InlineData("""{"level": 1, "abilities": ["act.dash", "act.zap"]}""")] // damage parts count, not only weapon attacks
    [InlineData("""{"level": 1, "abilities": ["act.attack", "react.opportunity"]}""", TooFew)] // a reaction is no at-will
    [InlineData("""{"level": 1, "abilities": ["act.dash", "act.dodge"]}""", NoDamage)]
    [InlineData("""{"level": 1, "abilities": ["act.dash"]}, {"level": 2, "abilities": ["act.attack"]}""", TooFew, NoDamage)]
    public void A_class_has_two_at_wills_at_level_1_and_one_deals_damage(string grants, params string[] says)
    {
        var failures = new ClassAtWillsCheck().Run(ItemFixtures.RepositoryWith(
            Append(Abilities, """{"id": "act.zap", "kind": "atWill", "cost": "action", "target": {"shape": "single", "range": 6}, "damage": [{"type": "fire", "dice": "1d6"}]}"""),
            Swap(Classes, Grants, grants)));
        Assert.Equal(says.Length, failures.Length);
        Assert.All(failures.Zip(says), p => Assert.Contains(p.Second, p.First.Problem, StringComparison.Ordinal));
        Assert.All(failures, f => Assert.Equal((Classes, "$.classes[0].grants"), (f.File, f.Field)));
    }

    /// <summary>
    /// AB 6.1: an at-will is limited by its action cost only. One that spends a pool is none, whatever its kind says; an onHit
    /// one always spends a pool, since only an option links it.
    /// </summary>
    [Theory]
    [InlineData("none")]
    [InlineData("onHit")]
    public void An_at_will_that_spends_a_pool_does_not_count(string cost)
    {
        const string id = "ability.test.jab";
        string Record(string pool, string target) =>
            $"  {{\"id\": \"{id}\", \"kind\": \"atWill\", \"cost\": \"{cost}\", \"pool\": {{\"id\": \"{pool}\", \"count\": 1}}, {target}\"damage\": [{{\"type\": \"fire\", \"dice\": \"1d2\"}}]}}";
        (string, Func<string, string>)[] link = cost == "none"
            ?
            [
                Append(Abilities, Record("pool.surge", "\"target\": {\"shape\": \"single\", \"range\": 1}, ")),
                OnslaughtLinks(id),
            ]
            :
            [
                Append(Abilities, Record("pool.techniques", "")),
                .. Option("test.jab", id),
                Swap(Classes, "\"option.vanguard.empower\"]", "\"option.vanguard.empower\", \"option.test.jab\"]"),
            ];
        var failures = new ClassAtWillsCheck().Run(ItemFixtures.RepositoryWith(
            [.. link, Swap(Classes, Grants, $"{{\"level\": 1, \"abilities\": [\"{id}\", \"act.dash\"]}}")]));
        Assert.Equal(2, failures.Length);
        Assert.Contains(TooFew, failures[0].Problem, StringComparison.Ordinal);
        Assert.Contains(NoDamage, failures[1].Problem, StringComparison.Ordinal);
    }

    // Such a class loads (M1-19a plan call 26).
    [Fact]
    public void A_class_without_grants_fails_both_halves() =>
        Assert.Equal(2, new ClassAtWillsCheck().Run(ItemFixtures.RepositoryWith(Swap(Classes, Grants, ""))).Length);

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

    // M1-20a-2: a line is read like a rank, and a line that names Empower names itself.
    [Theory]
    [InlineData("movement.teleport", "\"empower.topple\" grants \"movement.teleport\", which no class may grant")]
    [InlineData("verb.empower", "names \"verb.empower\", the option that applies it")]
    public void The_check_reads_the_Empower_lines(string kind, string says) =>
        Fails(
            new ForbiddenClassGrantCheck(), EmpowerKind.File, "$.lines[8].ranks[0].effectKinds[1]", says,
            Swap(EmpowerKind.File, "\"save.disadvantage\"", $"\"save.disadvantage\", \"{kind}\""));

    // Each rank of a line is read, and each kind of a rank: one that is forbidden and one that names Empower fail apart.
    [Fact]
    public void Every_kind_of_every_rank_of_a_line_is_read()
    {
        var failures = new ForbiddenClassGrantCheck().Run(ItemFixtures.RepositoryWith(
            Swap(EmpowerKind.File, "[\"save.disadvantage\"]}", "[\"save.disadvantage\"]}, {\"rank\": 2, \"minClassLevel\": 2, \"effectKinds\": [\"movement.teleport\", \"verb.empower\"]}"),
            Append("strings/en.json", Row("empower.topple.rank2.text", "Fixture.", "line"))));
        Assert.Equal(
            ["$.lines[8].ranks[1].effectKinds[0]", "$.lines[8].ranks[1].effectKinds[1]"], failures.Select(f => f.Field));
        Assert.Contains("grants \"movement.teleport\"", failures[0].Problem, StringComparison.Ordinal);
        Assert.Contains("names \"verb.empower\"", failures[1].Problem, StringComparison.Ordinal);
    }

    /// <summary>Whatever names <c>verb.empower</c> applies the lines (VG 6.6, 7.13), so a feature or a stance needs them as an option does.</summary>
    [Theory]
    [InlineData(Classes, "\"action.extra\"", "feature.vanguard.onslaught")]
    [InlineData(StancesKind.File, "\"movement.remainingZero\"", "stance.bar_the_way")]
    [InlineData(TalentsKind.File, "\"stand.free\"", "talent.vanguard.grim_resolve")]
    [InlineData(null, "", "feature.vanguard.practised_hand")] // by its own kind, cost.free.empower
    public void A_record_that_applies_a_line_needs_one(string? file, string beside, string id)
    {
        var files = ItemFixtures.EditedRepository(
            Swap(OptionsKind.File, "\"verb.empower\"", "\"save.disadvantage\""),
            Swap(OptionsKind.File, "\"perLine\"", "\"hitTarget\""),
            file is null
                ? Swap("strings/en.json", "\"Drive Through\"", "\"Drive Throughs\"") // changes no rule
                : Swap(file, beside, beside + ", \"verb.empower\""));
        var failure = Assert.Single(new ForbiddenClassGrantCheck().Run(ContentLoader.Load(files.Where(f => f.Name != EmpowerKind.File))));
        Assert.Equal((EmpowerKind.File, "$.lines"), (failure.File, failure.Field));
        Assert.Contains($"\"{id}\" applies one", failure.Problem, StringComparison.Ordinal);
    }

    [Fact]
    public void No_Empower_line_at_all_fails()
    {
        CheckFailure[] expected =
            [new(new CheckId("content.CL122.ForbiddenClassGrant"), EmpowerKind.File, "$.lines", "there is no Empower line, and \"option.vanguard.empower\" applies one (VG 6.6).")];
        Assert.Equal(expected, new ForbiddenClassGrantCheck().Run(ItemFixtures.RepositoryWith((EmpowerKind.File, _ => "{\"lines\": []}"))));
        Assert.Equal(expected, new ForbiddenClassGrantCheck().Run(Without(EmpowerKind.File)));
    }

    // Without a record that applies a line, there is nothing to miss.
    [Fact]
    public void No_Empower_line_is_no_fault_where_nothing_applies_one()
    {
        var files = ItemFixtures.EditedRepository(
            Swap(OptionsKind.File, "\"verb.empower\"", "\"save.disadvantage\""),
            Swap(OptionsKind.File, "\"perLine\"", "\"hitTarget\""),
            Swap(SubclassesKind.File, "\"cost.free.empower\"", "\"save.disadvantage\""));
        Assert.Empty(new ForbiddenClassGrantCheck().Run(ContentLoader.Load(files.Where(f => f.Name != EmpowerKind.File))));
    }

    // --- UnlinkedClassGrant ---

    /// <summary>
    /// The list is the content's: each id is a record, and each <c>act.*</c> record is one, so a new one is added here or it is
    /// a class's.
    /// </summary>
    [Fact]
    public void The_universal_actions_are_the_act_records_and_the_opportunity_attack()
    {
        var set = ItemFixtures.Repository();
        Assert.Equal(
            set.All<AbilityDefinition>().Select(a => a.Id).Where(id => id.StartsWith("act.", StringComparison.Ordinal)).Append("react.opportunity"),
            UniversalActions.Ids);
        Assert.Equal(UniversalActions.Ids.Order(StringComparer.Ordinal), UniversalActions.Ids); // Contains searches a sorted list
        var granted = set.Find<ClassDefinition>("class.vanguard")!.Grants[0].Abilities;
        Assert.All(UniversalActions.Ids, id => Assert.Contains(id, granted));
    }

    // The loader asks a link of onHit abilities and of ids that start "ability."; both of these load.
    [Theory]
    [InlineData("vanguard.x")]
    [InlineData("react.x")]
    [InlineData("act.x")]
    public void A_grant_of_another_id_without_a_link_loads_and_fails(string id)
    {
        var failure = Assert.Single(new UnlinkedClassGrantCheck().Run(
            ItemFixtures.RepositoryWith(Strange(id), Swap(Classes, Grants, Grants + $", {{\"level\": 2, \"abilities\": [\"{id}\"]}}"))));
        Assert.Equal((Classes, "$.classes[0].grants[1].abilities[0]"), (failure.File, failure.Field));
        Assert.Contains($"\"{id}\" is no universal action, and no feature or option of \"class.vanguard\" links it at level 2", failure.Problem, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(1, null)]
    [InlineData(2, "$.classes[0].grants[1].abilities[0]")]
    public void A_linked_ability_of_another_id_is_granted_at_its_level_only(int level, string? field)
    {
        const string id = "vanguard.x";
        (string, Func<string, string>)[] edits =
        [
            Strange(id),
            OnslaughtLinks(id),
            level == 1 ? Swap(Classes, "\"react.opportunity\"]", $"\"react.opportunity\", \"{id}\"]") : Swap(Classes, Grants, Grants + $", {{\"level\": 2, \"abilities\": [\"{id}\"]}}"),
            Ungranted(Onslaught),
        ];
        Assert.Equal(field, new UnlinkedClassGrantCheck().Run(ItemFixtures.RepositoryWith(edits)).SingleOrDefault()?.Field);
    }

    // Each class needs its own link: the second class grants what only the Vanguard's feature links.
    [Fact]
    public void Another_classs_link_does_not_count()
    {
        const string id = "vanguard.x";
        var failure = Assert.Single(new UnlinkedClassGrantCheck().Run(ItemFixtures.RepositoryWith(
            [
                Strange(id),
                OnslaughtLinks(id),
                Ungranted(Onslaught),
                .. SecondClass(c => c.Replace("\"react.opportunity\"]", $"\"react.opportunity\", \"{id}\"]", StringComparison.Ordinal)),
            ])));
        Assert.Equal((Classes, "$.classes[1].grants[0].abilities[19]"), (failure.File, failure.Field));
        Assert.Contains("no feature or option of \"class.test\" links it at level 1", failure.Problem, StringComparison.Ordinal);
    }

    private static (string, Func<string, string>) Strange(string id) =>
        Append(Abilities, $"  {{\"id\": \"{id}\", \"kind\": \"limited\", \"cost\": \"none\", \"pool\": {{\"id\": \"pool.surge\", \"count\": 1}}, \"target\": {{\"shape\": \"self\"}}}}");

    // --- UngrantedClassLink ---

    /// <summary>
    /// The converse (M1-20e): a feature or an option whose ability no row grants loads and fails, at its link. The loader does not
    /// refuse it, so the fixtures of the checks above may take a grant away.
    /// </summary>
    [Theory]
    [InlineData(PatchUp, "features[0].ability", "feature.vanguard.patch_up")]
    [InlineData("ability.vanguard.press", "features[1].options[0]", "option.vanguard.press")]
    [InlineData("ability.vanguard.hew", "features[1].options[1]", "option.vanguard.hew")]
    [InlineData("ability.vanguard.empower", "features[1].options[2]", "option.vanguard.empower")]
    [InlineData(Onslaught, "features[2].ability", "feature.vanguard.onslaught")]
    public void A_linked_ability_that_no_row_grants_fails(string id, string field, string link)
    {
        var failure = Assert.Single(new UngrantedClassLinkCheck().Run(ItemFixtures.RepositoryWith(Ungranted(id))));
        Assert.Equal((Classes, "$.classes[0]." + field), (failure.File, failure.Field));
        Assert.Contains($"\"{id}\" of \"{link}\" is granted by no row of \"class.vanguard\"", failure.Problem, StringComparison.Ordinal);
    }

    // The first class grants it; that does not help the second, whose own option links it.
    [Fact]
    public void Another_classs_grant_does_not_count()
    {
        var failure = Assert.Single(new UngrantedClassLinkCheck().Run(ItemFixtures.RepositoryWith(
            [.. SecondClass(c => c.Replace("\"ability.vanguard.hew\", ", "", StringComparison.Ordinal))])));
        Assert.Equal((Classes, "$.classes[1].features[1].options[1]"), (failure.File, failure.Field));
        Assert.Contains("\"ability.vanguard.hew\" of \"option.vanguard.hew\" is granted by no row of \"class.test\"", failure.Problem, StringComparison.Ordinal);
    }

    /// <summary>
    /// A link that arrives above the last built level is not asked for a grant, since the loader refuses a grants row there; one at
    /// the last built level is.
    /// </summary>
    [Theory]
    [InlineData(ClassLevels.Built, "$.classes[0].features[1].options[2]")]
    [InlineData(ClassLevels.Built + 1, null)]
    public void A_link_above_the_built_levels_needs_no_grant(int level, string? field)
    {
        const string rank = "\"minClassLevel\": 1, \"effectKinds\": [\"verb.empower\"]";
        var set = ItemFixtures.RepositoryWith(
            Swap(OptionsKind.File, rank, rank.Replace("1,", $"{level},", StringComparison.Ordinal)), Ungranted("ability.vanguard.empower"));
        Assert.Equal(field, new UngrantedClassLinkCheck().Run(set).SingleOrDefault()?.Field);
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
    [InlineData("feature.vanguard.practised_hand")]
    [InlineData("ability.vanguard.patch_up")] // linked by a feature
    [InlineData("ability.vanguard.press")] // linked by an option
    [InlineData("empower.push")]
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

    /// <summary>An ability that only a subclass's feature links is of the class layer too.</summary>
    [Fact]
    public void An_item_naming_the_ability_of_a_subclass_feature_fails()
    {
        const string ChainMail = "\"id\": \"item.armour.chain_mail\", ";
        var failure = Assert.Single(new ClassGatedContentCheck().Run(ItemFixtures.RepositoryWith(
            Append(Abilities, "  {\"id\": \"ability.test.kick\", \"kind\": \"limited\", \"cost\": \"bonus\", \"pool\": {\"id\": \"pool.practised_hand\", \"count\": 1}, \"target\": {\"shape\": \"single\", \"range\": 1}}"),
            Swap(SubclassesKind.File, "\"hitTarget\", \"trigger\": \"onHit\"", "\"hitTarget\", \"trigger\": \"bonusAction\", \"ability\": \"ability.test.kick\""),
            Swap(ItemsKind.File, ChainMail, ChainMail + "\"tags\": [\"ability.test.kick\"], "))));
        Assert.Equal((ItemsKind.File, "$.items[1].tags[0]"), (failure.File, failure.Field));
    }

    /// <summary>M1-22a: a monster holds no ability that a class's feature or option links, and the failure is at the at-will.</summary>
    [Fact]
    public void A_monster_with_a_classs_ability_fails()
    {
        const string Shout = "ability.test.shout";
        var failure = Assert.Single(new ClassGatedContentCheck().Run(ItemFixtures.RepositoryWith(
            Append(Abilities, $"  {{\"id\": \"{Shout}\", \"kind\": \"atWill\", \"cost\": \"none\", \"target\": {{\"shape\": \"self\"}}, \"effects\": [\"cond.dodging\"]}}"),
            Swap(Classes, "\"pool\": \"pool.surge\", \"effectKinds\": [\"action.extra\"]", "\"effectKinds\": [\"action.extra\"]"),
            OnslaughtLinks(Shout),
            Ungranted("ability.vanguard.onslaught"),
            Swap(MonstersKind.File, "[\"natural.claw\", \"act.shove\", \"act.shove_prone\"]", $"[\"natural.claw\", \"act.shove\", \"{Shout}\"]"))));
        Assert.Equal((MonstersKind.File, "$.monsters[1].atWills[2]"), (failure.File, failure.Field));
        Assert.Contains($"\"monster.kennel_mastiff\" names \"{Shout}\" of the class layer", failure.Problem, StringComparison.Ordinal);
    }

    /// <summary>
    /// The check reads a monster's at-wills alone. Its attacks need no look, since each is one of the at-wills, and its reaction
    /// needs none, since no feature and no option can link a reaction. Both are refusals at load, and the check rests on them.
    /// </summary>
    [Fact]
    public void A_classs_ability_reaches_a_monster_by_its_at_wills_alone()
    {
        RefusedSaying(
            MonstersKind.File, "$.monsters[1].attacks[0].ability", "is not one of the monster's at-wills",
            Swap(MonstersKind.File, "{\"ability\": \"natural.claw\"", $"{{\"ability\": \"{Onslaught}\""));
        RefusedSaying(
            Classes, "$.classes[0].features[2].trigger", "costs reaction, which is not the trigger",
            Swap(Classes, "\"pool\": \"pool.surge\", \"effectKinds\": [\"action.extra\"]", "\"effectKinds\": [\"action.extra\"]"),
            OnslaughtLinks("react.interpose"),
            Ungranted(Onslaught));
        RefusedSaying(
            OptionsKind.File, "$.options[3].trigger", "costs reaction, which is not the trigger",
            [
                Append(Abilities, "  {\"id\": \"ability.test.ward\", \"kind\": \"reaction\", \"cost\": \"reaction\", \"pool\": {\"id\": \"pool.techniques\", \"count\": 1}, \"reaction\": {\"trigger\": \"attackRoll\", \"bonus\": 2}}"),
                .. Option("test.ward", "ability.test.ward"),
            ]);
    }

    [Theory]
    [InlineData("starter")]
    [InlineData("class.other")] // no such record: the check compares loaded ids, not a prefix
    [InlineData("pool.rest")]
    [InlineData("act.dash")] // a universal action is no class's
    [InlineData("ability.item.raise")]
    public void An_item_tag_that_names_no_class_layer_record_passes(string tag)
    {
        const string ChainMail = "\"id\": \"item.armour.chain_mail\", ";
        Assert.Empty(new ClassGatedContentCheck().Run(ItemFixtures.RepositoryWith(Swap(ItemsKind.File, ChainMail, ChainMail + $"\"tags\": [\"{tag}\"], "))));
    }

    private static ContentSet Without(string file) => ContentLoader.Load(ItemFixtures.EditedRepository().Where(f => f.Name != file));

    private static void Fails(IStaticCheck check, string file, string field, params (string File, Func<string, string> Edit)[] edits) =>
        Fails(check, file, field, "", edits);

    private static void Fails(IStaticCheck check, string file, string field, string says, params (string File, Func<string, string> Edit)[] edits)
    {
        // An edit that changes the result is of a declared file; the strings only let a fixture record load.
        Assert.All(edits.Where(e => e.File != "strings/en.json"), e => Assert.Contains(e.File, check.Reads));
        var failure = Assert.Single(check.Run(ItemFixtures.RepositoryWith(edits)));
        Assert.Equal((check.Id, file, field), (failure.Check, failure.File, failure.Field));
        Assert.Contains(says, failure.Problem, StringComparison.Ordinal);
    }
}
