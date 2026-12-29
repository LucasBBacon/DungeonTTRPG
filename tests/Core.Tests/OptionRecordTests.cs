using System.Collections.Immutable;
using Dungeon.Core.Canonical;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;

namespace Dungeon.Core.Tests;

/// <summary>M1-19a Task 3: the option records with ranks (<c>classes/options.json</c>; VG 6.5, 9.1, 13.1).</summary>
public class OptionRecordTests
{
    private const string File = OptionsKind.File;
    private const string HewSubject = "\"ability\": \"ability.vanguard.hew\", \"subject\": \"hitTarget\", \"trigger\"";
    private const string HewRank = "{\"rank\": 1, \"minClassLevel\": 1, \"effectKinds\": [\"damage.extraDice\"]}";

    [Theory]
    [InlineData("option.vanguard.empower", "", "verb.empower")]
    [InlineData("option.vanguard.hew", "Damage", "damage.extraDice")]
    [InlineData("option.vanguard.press", "Position", "forcedMovement.push,collision.enable")]
    public void The_three_Techniques_load_at_rank_one(string id, string tags, string kinds)
    {
        var option = RulesContext.Create(ItemFixtures.Repository()).FindOption(id)!;

        Assert.Equal(("pool.techniques", RankCategory.Core), (option.Pool, option.RankCategory));
        Assert.Equal(id.Replace("option.", "ability.", StringComparison.Ordinal), option.Ability);
        Assert.Equal((id.EndsWith("empower", StringComparison.Ordinal) ? EffectSubject.PerLine : EffectSubject.HitTarget, EffectTrigger.OnHit), (option.Subject, option.Trigger));
        Assert.Equal(tags, string.Join(',', option.Tags));
        var rank = Assert.Single(option.Ranks);
        Assert.Equal((1, 1, kinds), (rank.Rank, rank.MinClassLevel, string.Join(',', rank.EffectKinds)));
    }

    [Fact]
    public void There_are_three_options() => Assert.Equal(3, ItemFixtures.Repository().All<OptionDefinition>().Length);

    [Theory]
    [InlineData(2, 0)]
    [InlineData(3, 1)]
    [InlineData(4, 1)]
    [InlineData(5, 2)]
    [InlineData(7, 3)]
    [InlineData(10, 3)]
    public void The_current_rank_is_the_highest_the_level_has_reached(int level, int rank)
    {
        string[] kinds = ["verb.empower"];
        var signature = new OptionDefinition(
            File, "option.test", "pool.techniques", RankCategory.Signature, [], [new(1, 3, [.. kinds]), new(2, 5, [.. kinds]), new(3, 7, [.. kinds])], "ability.test", EffectSubject.PerLine, EffectTrigger.OnHit);
        Assert.Equal(rank, signature.RankAt(level));
    }

    [Fact]
    public void Rising_ranks_load()
    {
        var two = Swap(File, HewRank, HewRank + ", {\"rank\": 2, \"minClassLevel\": 5, \"effectKinds\": [\"damage.extraDice\"]}");
        RefusedSaying(File, "$.options[1].ranks[1]", "there is no line string \"option.vanguard.hew.rank2.text\"", two);
        var set = ItemFixtures.RepositoryWith(two, Append("strings/en.json", "{\"key\": \"option.vanguard.hew.rank2.text\", \"text\": \"Test.\", \"field\": \"line\"}"));
        Assert.Equal(2, set.Find<OptionDefinition>("option.vanguard.hew")!.RankAt(5));
    }

    [Theory]
    [InlineData("\"rank\": 1", "\"rank\": 2", "ranks[0].rank", "ranks run 1, 2, 3 in order")]
    [InlineData("\"minClassLevel\": 1", "\"minClassLevel\": 0", "ranks[0].minClassLevel", "the rank before")]
    [InlineData("\"minClassLevel\": 1, ", "", "ranks[0].minClassLevel", "")]
    [InlineData("[\"damage.extraDice\"]", "[]", "ranks[0].effectKinds", "a rank names what it does")]
    [InlineData("[\"damage.extraDice\"]", "[\"damage.extraDie\"]", "ranks[0].effectKinds[0]", "unknown class effect kind")]
    [InlineData("[\"damage.extraDice\"]", "[\"damage.extraDice\", \"damage.extraDice\"]", "ranks[0].effectKinds[1]", "appears twice")]
    public void Rank_refusals(string from, string to, string field, string says)
    {
        Assert.Contains(from, HewRank, StringComparison.Ordinal);
        RefusedSaying(File, "$.options[1]." + field, says, Swap(File, HewRank, HewRank.Replace(from, to, StringComparison.Ordinal)));
    }

    [Fact]
    public void The_option_that_names_verb_empower_has_the_subject_perLine() =>
        RefusedSaying(File, "$.options[0].subject", "has the subject perLine", Swap(File, "\"perLine\"", "\"hitTarget\""));

    [Fact]
    public void A_second_rank_at_the_first_ranks_level_is_refused() =>
        RefusedSaying(File, "$.options[1].ranks[1].minClassLevel", "the rank before", Swap(File, HewRank, HewRank + ", " + HewRank.Replace("\"rank\": 1", "\"rank\": 2", StringComparison.Ordinal)));

    [Theory]
    [InlineData("\"tags\": [\"damage\"]", "\"tags\": [\"damage\", \"damage\"]", "tags[1]", "appears twice")]
    [InlineData("\"tags\": [\"damage\"]", "\"tags\": [\"harm\"]", "tags[0]", "")]
    [InlineData("\"tags\": [\"damage\"]", "\"tags\": [\"damage\"], \"rankOverride\": true", "rankOverride", "")]
    [InlineData(HewRank, "", "ranks", "at least one rank")]
    [InlineData("\"option.vanguard.hew\"", "\"vanguard.hew\"", "id", "does not start with \"option.\"")]
    [InlineData(HewSubject, "\"ability\": \"ability.vanguard.hew\", \"trigger\"", "subject", "")]
    [InlineData(HewSubject, "\"ability\": \"ability.vanguard.hew\", \"subject\": \"mover\", \"trigger\"", "subject", "only a stance's")]
    [InlineData(HewSubject, "\"ability\": \"ability.vanguard.hew\", \"subject\": \"perLine\", \"trigger\"", "subject", "has the subject perLine")]
    [InlineData(HewSubject + ": \"onHit\"", HewSubject + ": \"ownTurn\"", "trigger", "costs onHit, which is not the trigger ownTurn")]
    [InlineData(HewSubject + ": \"onHit\"", HewSubject + ": \"techniquePaid\"", "trigger", "costs onHit")]
    public void Option_refusals(string from, string to, string field, string says) =>
        RefusedSaying(File, "$.options[1]." + field, says, Swap(File, from, to));

    // Resolve's refusals, on an appended option that no class offers: the class file resolves first.
    [Theory]
    [InlineData("pool.unknown", "ability.vanguard.hew", "pool", "names no named pool")]
    [InlineData("pool.test", "ability.vanguard.hew", "pool", "names no named pool")] // a turn allowance
    [InlineData("pool.techniques", "ability.vanguard.hew", "id", "there is no name string")] // no option.test.name string
    [InlineData("pool.techniques", "ability.vanguard.cut", "ability", "names no record of abilities/abilities.json")]
    [InlineData("pool.techniques", "ability.vanguard.patch_up", "ability", "spends \"pool.second_wind\", not \"pool.techniques\"")]
    [InlineData("pool.techniques", "act.dash", "ability", "spends \"no pool\"")]
    public void Option_reference_refusals(string pool, string ability, string field, string says) =>
        RefusedSaying(
            File,
            "$.options[3]." + field,
            says,
            Append(PoolsKind.File, "  {\"id\": \"pool.test\", \"kind\": \"turnAllowance\", \"refill\": \"turn\", \"max\": {\"byLevel\": [1, 1, 1]}}"),
            Append(File, $"  {{\"id\": \"option.test\", \"pool\": \"{pool}\", \"ability\": \"{ability}\", \"subject\": \"hitTarget\", \"trigger\": \"onHit\", \"rankCategory\": \"other\", \"tags\": [], \"ranks\": [{HewRank}]}}"));

    [Fact]
    public void Every_field_of_an_option_record_is_in_the_canonical_bytes()
    {
        var option = new OptionDefinition(File, "option.test", "pool.a", RankCategory.Core, [OptionTag.Damage], [new(1, 1, ["verb.empower"])], "ability.a", EffectSubject.PerLine, EffectTrigger.OnHit);
        OptionDefinition[] others =
        [
            option with { Id = "option.other" }, option with { Pool = "pool.b" }, option with { Ability = "ability.b" },
            option with { Subject = EffectSubject.Self }, option with { Trigger = EffectTrigger.OwnTurn }, option with { RankCategory = RankCategory.Art },
            option with { Tags = [] }, option with { Ranks = [new(2, 1, ["verb.empower"])] },
            option with { Ranks = [new(1, 2, ["verb.empower"])] }, option with { Ranks = [new(1, 1, ["damage.extraDice"])] },
        ];
        Assert.All(others, o => Assert.NotEqual(Digest.Of(option), Digest.Of(o)));
    }

    [Fact]
    public void The_effect_kind_lists_are_the_design_lists_sorted_and_disjoint()
    {
        ImmutableArray<string>[] lists = [ClassEffectKinds.Allowed, ClassEffectKinds.Forbidden, ClassEffectKinds.Conditions];
        foreach (var list in lists)
        {
            Assert.Equal(list.Order(StringComparer.Ordinal).Distinct(StringComparer.Ordinal), list);
        }

        // CL 6.3, one id per enumerated line.
        Assert.Equal<string>(
            [
                "ai.targeting", "ally.action", "campSpend.override", "coin.grant", "liftsDowned", "loot.grant", "movement.teleport", "potion.value",
                "rally.extra", "reaction.second", "refill.override", "rest.generate", "speed.change", "stealth.party", "supply.generate", "unit.extra",
            ],
            ClassEffectKinds.Forbidden);

        // VG 7.13 with the talents and the Weaponmaster, and the kinds of the Empower lines (VG 6.6).
        Assert.Equal<string>(
            [
                "action.extra", "attack.noAdjacentDisadvantage", "cleave.anyAdjacent", "collision.enable", "condition.end", "cost.free.empower", "cost.free.momentum",
                "damage.extraDice", "forcedMovement.pull", "forcedMovement.push", "forcedMovement.shift", "heal.recovery", "momentum.load",
                "movement.remainingZero", "opportunityAttack.deny", "reactionAc.ally", "save.disadvantage", "shove.free", "skewer.pastAlly", "stand.free",
                "verb.empower", "verb.pry.turn",
            ],
            ClassEffectKinds.Allowed);
        Assert.Equal(lists.Sum(l => l.Length), lists.SelectMany(l => l).Distinct(StringComparer.Ordinal).Count());

        // A condition's kind is no class's to name (VG 9.2); ClassFlagTests has the flag block's exception.
        Assert.True(ClassEffectKinds.IsCondition("movement.speedZero") && !ClassEffectKinds.IsKnown("movement.speedZero"));
        Assert.False(ClassEffectKinds.IsCondition("movement.remainingZero"));
        Assert.True(ClassEffectKinds.IsKnown("movement.teleport") && ClassEffectKinds.IsForbidden("movement.teleport"));
        Assert.True(ClassEffectKinds.IsKnown("movement.remainingZero") && !ClassEffectKinds.IsForbidden("movement.remainingZero"));
        Assert.False(ClassEffectKinds.IsKnown("movement.fly"));
    }

    [Fact]
    public void The_options_kind_is_a_content_id_kind_not_read_by_generation()
    {
        var kind = Assert.Single(ContentKinds.All, k => k is OptionsKind);
        Assert.Equal(("classes/options.json", "options"), (kind.FileName, kind.ArrayName));
        Assert.True(kind.IdsAreContentIds);
        Assert.False(kind.ReadByGeneration);
    }

    // The copying With... methods go through RulesContext's copy constructor, which lists its tables by hand.
    [Fact]
    public void A_copied_context_keeps_the_options() =>
        Assert.NotNull(RulesContext.Create(ItemFixtures.Repository()).WithAttacksPerAction(2).FindOption("option.vanguard.hew"));
}
