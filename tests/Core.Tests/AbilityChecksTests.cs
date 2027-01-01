using Dungeon.Core.AbilityModel;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Content;
using Dungeon.Core.Validation;
using Dungeon.Core.Validation.Checks;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>The two AB 14.5 checks over ability records: <c>content.ABL145.ReactionHasPolicy</c> and <c>content.ABL145.AreaCapByLevel</c>.</summary>
public class AbilityChecksTests
{
    private const string AbilitiesFile = "abilities/abilities.json";

    // --- ReactionHasPolicy ---

    [Fact]
    public void The_reaction_check_is_registered_and_reads_abilities()
    {
        var check = new ReactionHasPolicyCheck();
        Assert.Equal(new CheckId("content.ABL145.ReactionHasPolicy"), check.Id);
        Assert.Equal<string>([AbilitiesFile], check.Reads.ToArray());
        Assert.Contains(StaticChecks.All, c => c.Id == check.Id);
        Assert.Empty(check.Run(Load()));
    }

    [Theory]
    [InlineData("")]
    [InlineData(""", "policy": {"kind": "askMe"}""")]
    public void A_reaction_without_an_automatic_policy_fails(string policy)
    {
        var failure = Assert.Single(new ReactionHasPolicyCheck().Run(Load(Reaction("test.r", 2, policy))));

        Assert.Equal(new CheckId("content.ABL145.ReactionHasPolicy"), failure.Check);
        Assert.Equal(AbilitiesFile, failure.File);
        Assert.Equal("$.abilities[0].reaction.policy", failure.Field);
    }

    [Fact]
    public void Never_passes()
    {
        Assert.Empty(new ReactionHasPolicyCheck().Run(Load(Reaction("test.r", 2, """, "policy": {"kind": "never"}"""))));
    }

    [Fact]
    public void Always_passes()
    {
        Assert.Empty(new ReactionHasPolicyCheck().Run(Load(Reaction("test.r", 2, """, "policy": {"kind": "always"}"""))));
    }

    [Fact]
    public void While_pool_at_least_half_needs_a_pool()
    {
        const string Policy = """, "policy": {"kind": "whilePoolAtLeastHalf"}""";
        var failure = Assert.Single(new ReactionHasPolicyCheck().Run(Load(Reaction("test.r", 1, Policy))));
        Assert.Equal("$.abilities[0].pool", failure.Field);

        Assert.Empty(new ReactionHasPolicyCheck().Run(Load(Reaction("test.r", 1, Policy, """, "pool": {"id": "pool.a", "count": 1}"""))));
    }

    [Theory]
    [InlineData("ifItChangesOutcome", 0)]
    [InlineData("ifItChangesOutcome", -1)]
    [InlineData("always", 0)]
    [InlineData("always", -1)]
    [InlineData("never", 0)]
    [InlineData("never", -1)]
    public void A_reaction_needs_a_bonus_of_at_least_one(string kind, int bonus)
    {
        // M1-11 reactions are bonus wards (plan call 11): a bonus below 1 never helps, and under "always" it hurts.
        string policy = $$""", "policy": {"kind": "{{kind}}"}""";
        var failure = Assert.Single(new ReactionHasPolicyCheck().Run(Load(Reaction("test.r", bonus, policy))));
        Assert.Equal("$.abilities[0].reaction.bonus", failure.Field);

        Assert.Empty(new ReactionHasPolicyCheck().Run(Load(Reaction("test.r", 1, policy))));
    }

    [Fact]
    public void An_allyAttackRoll_reaction_needs_a_bonus_of_at_least_one()
    {
        const string policy = """, "policy": {"kind": "ifItChangesOutcome"}""";
        var failure = Assert.Single(new ReactionHasPolicyCheck().Run(Load(Reaction("test.r", 0, policy, trigger: "allyAttackRoll"))));
        Assert.Equal("$.abilities[0].reaction.bonus", failure.Field);

        Assert.Empty(new ReactionHasPolicyCheck().Run(Load(Reaction("test.r", 1, policy, trigger: "allyAttackRoll"))));
    }

    [Fact]
    public void The_reaction_check_names_each_failing_record_by_index_and_skips_other_abilities()
    {
        var content = Load(
            Strike("test.s", """{"shape": "single", "range": 1}"""),
            Reaction("test.ok", 1, """, "policy": {"kind": "always"}"""),
            Reaction("test.bad", 1, ""));

        var failure = Assert.Single(new ReactionHasPolicyCheck().Run(content));
        Assert.Equal("$.abilities[2].reaction.policy", failure.Field);
    }

    // --- AreaCapByLevel ---

    [Fact]
    public void The_area_check_is_registered_and_reads_abilities()
    {
        var check = new AreaCapByLevelCheck();
        Assert.Equal(new CheckId("content.ABL145.AreaCapByLevel"), check.Id);
        Assert.Equal<string>([AbilitiesFile, ClassesKind.File, OptionsKind.File], check.Reads.ToArray());
        Assert.Contains(StaticChecks.All, c => c.Id == check.Id);
        Assert.Empty(check.Run(Load()));
    }

    [Theory]
    [InlineData("""{"shape": "burst", "radius": 3}""")]
    [InlineData("""{"shape": "cone", "length": 5}""")]
    [InlineData("""{"shape": "line", "length": 26}""")]
    public void An_area_over_25_squares_fails(string target)
    {
        var failure = Assert.Single(new AreaCapByLevelCheck().Run(Load(Strike("test.a", target))));

        Assert.Equal(new CheckId("content.ABL145.AreaCapByLevel"), failure.Check);
        Assert.Equal(AbilitiesFile, failure.File);
        Assert.Equal("$.abilities[0].target", failure.Field);
        Assert.Contains("25", failure.Problem, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{"shape": "burst", "radius": 2}""")]
    [InlineData("""{"shape": "cone", "length": 4}""")]
    [InlineData("""{"shape": "line", "length": 25}""")]
    [InlineData("""{"shape": "single", "range": 99, "count": 40}""")]
    public void An_area_of_25_squares_or_fewer_passes(string target)
    {
        Assert.Empty(new AreaCapByLevelCheck().Run(Load(Strike("test.a", target))));
    }

    // M1-20a-2: a class's ability counts at the level its link arrives (ClassLinks.Of). A burst of radius 3 covers 49 squares.
    [Theory]
    [InlineData(3, 6, "covers 49 squares, over the cap of 25 at levels 1-6")]
    [InlineData(3, 7, null)]
    [InlineData(4, 7, "covers 81 squares, over the cap of 49 at levels 7-10")]
    [InlineData(4, 99, "covers 81 squares, over the cap of 49 at levels 7-10")] // a rank may name any level
    public void A_class_ability_is_capped_at_the_level_it_arrives(int radius, int level, string? says)
    {
        var failures = new AreaCapByLevelCheck().Run(ItemFixtures.RepositoryWith(Blast(radius, level)));
        if (says is null)
        {
            Assert.Empty(failures);
            return;
        }

        var failure = Assert.Single(failures);
        Assert.Equal((AbilitiesFile, ClassRecordKit.AppendedAbility + ".target"), (failure.File, failure.Field));
        Assert.Contains(says, failure.Problem, StringComparison.Ordinal);
    }

    // An area too large to count in an int is over the cap like any other.
    [Theory]
    [InlineData("burst", "radius", 50)]
    [InlineData("burst", "radius", 23169)]
    [InlineData("burst", "radius", 23170)]
    [InlineData("burst", "radius", int.MaxValue)]
    [InlineData("cone", "length", 46340)]
    [InlineData("cone", "length", int.MaxValue)]
    [InlineData("line", "length", int.MaxValue)]
    public void An_area_of_any_size_fails_and_does_not_throw(string shape, string key, int size)
    {
        var failure = Assert.Single(new AreaCapByLevelCheck().Run(
            Load(Strike("test.a", $$"""{"shape": "{{shape}}", "{{key}}": {{size}}}"""))));
        Assert.Equal("$.abilities[0].target", failure.Field);
        Assert.Contains("over the cap of 25 at levels 1-6", failure.Problem, StringComparison.Ordinal);
    }

    // One class links an ability once, so the second link is another class's. class.test comes first in id order.
    [Theory]
    [InlineData(7, 1, 1)]
    [InlineData(1, 7, 1)]
    [InlineData(7, 7, 0)]
    public void The_lowest_level_of_two_classes_counts(int vanguard, int second, int failures) =>
        Assert.Equal(
            failures,
            new AreaCapByLevelCheck().Run(ItemFixtures.RepositoryWith(
                [
                    .. Blast(3, vanguard),
                    .. ClassRecordKit.Option("test.other", "ability.test.blast", second, trigger: "ownTurn"),
                    .. ClassRecordKit.SecondClass(c => c.Replace("\"option.vanguard.empower\"]", "\"option.vanguard.empower\", \"option.test.other\"]", StringComparison.Ordinal)),
                ])).Length);

    [Fact]
    public void A_reaction_has_no_area_to_check()
    {
        Assert.Empty(new AreaCapByLevelCheck().Run(Load(Reaction("test.r", 1, ""))));
    }

    [Fact]
    public void AreaCap_is_25_to_level_6_and_49_from_7()
    {
        for (int level = 1; level <= 6; level++)
        {
            Assert.Equal(25, AreaCapByLevelCheck.AreaCap(level));
        }

        for (int level = 7; level <= 10; level++)
        {
            Assert.Equal(49, AreaCapByLevelCheck.AreaCap(level));
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => AreaCapByLevelCheck.AreaCap(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => AreaCapByLevelCheck.AreaCap(11));
    }

    // --- Helpers ---

    // An option of the Vanguard whose ability is a burst of the radius, from the level on.
    private static (string File, Func<string, string> Edit)[] Blast(int radius, int level) =>
        [
            ClassRecordKit.Append(
                AbilitiesFile,
                $$$"""{"id": "ability.test.blast", "kind": "limited", "cost": "none", "pool": {"id": "pool.techniques", "count": 1}, "target": {"shape": "burst", "radius": {{{radius}}}}}"""),
            .. ClassRecordKit.Option("test.blast", "ability.test.blast", level, trigger: "ownTurn"),
            ClassRecordKit.Swap(ClassesKind.File, "\"option.vanguard.empower\"]", "\"option.vanguard.empower\", \"option.test.blast\"]"),
        ];

    private static string Reaction(string id, int bonus, string policy, string extra = "", string trigger = "attackRoll") =>
        $$"""{"id": "{{id}}", "kind": "reaction", "cost": "reaction", "reaction": {"trigger": "{{trigger}}", "bonus": {{bonus}}{{policy}}}{{extra}}}""";

    private static string Strike(string id, string target) =>
        $$"""{"id": "{{id}}", "kind": "atWill", "cost": "action", "target": {{target}}}""";

    private static ContentSet Load(params string[] records) =>
        ContentLoader.Load(
            [new ContentFile(AbilitiesFile, "{\"abilities\": [" + string.Join(", ", records) + "]}")],
            [new AbilitiesKind()]);
}
