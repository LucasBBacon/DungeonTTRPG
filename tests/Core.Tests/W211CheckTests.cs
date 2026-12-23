using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Dungeon.Core.Content;
using Dungeon.Core.Items;
using Dungeon.Core.Validation;
using Dungeon.Core.Validation.Checks;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-16a Tasks 7a and 7b (plan call 6; W 21.1 on the M1 data): rules 1, 2, 3, 5, 8, 9, 12, 13, 14, 15 and 16 as
/// <c>content.W211.*</c> static checks, each passing on the repository's <c>content/</c> and failing on a fixture that
/// still loads; rules 4, 5 (the stored attack ability) and 8 (a written threshold or training) as load refusals; rules 10
/// and 11 on property records (M1-16e-1 Task 4: <c>content.W211.PropertyCopy</c> and <c>content.W211.QuickdrawType</c>);
/// the property halves of rules 3 and 12 (M1-16e-1 Task 5: a <c>reachUp</c> record's raised reach, a <c>typeChange</c>
/// listing 2 or more types); and the README table that maps all 17 rules.
/// </summary>
public class W211CheckTests
{
    private const string Families = FamiliesKind.File;
    private const string Items = ItemsKind.File;
    private const string Verbs = VerbsKind.File;
    // The property records' file (named PropertiesFile: `Properties` is the Dungeon.Core.Items class this file calls).
    private const string PropertiesFile = PropertiesKind.File;
    private const string Strings = "strings/en.json";
    private const string Greyed = "naming/greyed_reasons.json";

    public static TheoryData<string> Checks => new()
    {
        "content.W211.OneVerb",
        "content.W211.VerbWave",
        "content.W211.Reach",
        "content.W211.LauncherRange",
        "content.W211.StrainedNamed",
        "content.W211.Improvised",
        "content.W211.FocusShape",
        "content.W211.PropertyCopy",
        "content.W211.QuickdrawType",
        "content.W211.AltTypeCap",
        "content.W211.StrictDominance",
        "content.W211.GroupTagFamilies",
        "content.W211.SrdSource",
    };

    [Theory]
    [MemberData(nameof(Checks))]
    public void Each_check_is_registered_and_passes_on_the_repository_content(string id)
    {
        var check = Assert.Single(StaticChecks.All, c => c.Id.Value == id);
        Assert.NotNull(Catalogue.Content.Find<CheckRow>(id));
        Assert.Empty(check.Run(Catalogue.Content));
    }

    // --- Rule 1 ---

    [Fact]
    public void Rule_1_a_built_family_without_a_verb_fails()
    {
        var set = ItemFixtures.RepositoryWith(On(Families, "family.mace", ", \"verb\": \"verb.topple\"", ""));
        Fails(new OneVerbCheck(), set, Families, $"$.families[{Index(Families, "family.mace")}].verb");
    }

    [Fact]
    public void Rule_1_an_item_with_another_verb_than_its_family_fails()
    {
        // M1-16e-1 Task 6: a notable takes this base's block, and the edit would make its property ineligible. The row
        // moves from the mace (Bonebreaker's Floorer needs Topple) to the pike: Doorwarden takes the edited block and
        // still loads (Long Haft and Quickdraw are tied to no verb), and the check reports the base alone, once.
        var set = ItemFixtures.RepositoryWith(On(Items, "item.weapon.pike", "\"verb.receive\"", "\"verb.push\""));
        Assert.Equal("verb.push", set.Find<ItemDefinition>("item.weapon.doorwardens_pike")!.Weapon!.Verb);
        Fails(new OneVerbCheck(), set, Items, $"$.items[{IndexIn(set, Items, "item.weapon.pike")}].weapon.verb");
    }

    [Fact]
    public void Rule_1_runs_over_stubs()
    {
        var set = ItemFixtures.RepositoryWith(On(Families, "family.battleaxe", ", \"verb\": \"verb.cleave\"", ""));
        Fails(new OneVerbCheck(), set, Families, $"$.families[{Index(Families, "family.battleaxe")}].verb");
    }

    // --- Rule 2 ---

    [Fact]
    public void Rule_2_a_family_earlier_than_its_verb_fails()
    {
        // M1-16e-1 Task 6: a notable takes this base's block, and the edit would make its property ineligible. The row
        // moves from the mace (Bonebreaker's Floorer needs Topple) to the flail, which has no notable.
        var set = ItemFixtures.RepositoryWith(
            [.. TestVerb("M2"),
            On(Families, "family.flail", "\"verb.pry\"", "\"verb.test\""),
            On(Items, "item.weapon.flail", "\"verb.pry\"", "\"verb.test\"")]);
        Fails(new VerbWaveCheck(), set, Families, $"$.families[{Index(Families, "family.flail")}].verb");
    }

    [Fact]
    public void Rule_2_a_verb_naming_an_unloaded_condition_fails()
    {
        var set = ItemFixtures.RepositoryWith(On(Verbs, "verb.topple", "\"cond.prone\"", "\"cond.helped\""));
        Fails(new VerbWaveCheck(), set, Verbs, $"$.verbs[{Index(Verbs, "verb.topple")}].conditionsUsed[0]");
    }

    [Fact]
    public void Rule_2_counts_core_conditions_as_loaded()
    {
        var set = ItemFixtures.RepositoryWith(On(Verbs, "verb.topple", "\"cond.prone\"", "\"cond.steeled\""));
        Assert.Empty(new VerbWaveCheck().Run(set));
    }

    [Fact]
    public void Rule_2_reads_stubs()
    {
        // The battleaxe stub (M2) names the M1 Cleave, and the whip stub (M2) the stub verb Hook (M2): both pass.
        Assert.Equal(Wave.M2, Catalogue.Content.Find<FamilyDefinition>("family.battleaxe")!.Wave);
        Assert.Equal("verb.cleave", Catalogue.Content.Find<FamilyDefinition>("family.battleaxe")!.Verb);
        Assert.Equal("verb.hook", Catalogue.Content.Find<FamilyDefinition>("family.whip")!.Verb);
        Assert.Equal(Wave.M2, Catalogue.Content.Find<VerbDefinition>("verb.hook")!.Wave);
        Assert.Empty(new VerbWaveCheck().Run(Catalogue.Content));

        // A stub of wave M2 naming a verb of wave Later fails.
        var set = ItemFixtures.RepositoryWith(
            [.. TestVerb("Later"), On(Families, "family.battleaxe", "\"verb.cleave\"", "\"verb.test\"")]);
        Fails(new VerbWaveCheck(), set, Families, $"$.families[{Index(Families, "family.battleaxe")}].verb");
    }

    // --- Rule 3 ---

    [Fact]
    public void Rule_3_reach_above_reachMax_fails()
    {
        var set = ItemFixtures.RepositoryWith(On(Items, "item.weapon.pike", "\"reach\": 2", "\"reach\": 4"));
        Fails(new ReachCheck(), set, Items, $"$.items[{Index(Items, "item.weapon.pike")}].weapon.reach");
    }

    [Fact]
    public void Rule_3_minReach_above_reach_fails()
    {
        var set = ItemFixtures.RepositoryWith(On(Items, "item.weapon.pike", "\"minReach\": 2", "\"minReach\": 3"));
        Fails(new ReachCheck(), set, Items, $"$.items[{Index(Items, "item.weapon.pike")}].weapon.minReach");
    }

    [Fact]
    public void Rule_3_minReach_2_without_an_improvised_close_attack_fails()
    {
        var set = ItemFixtures.RepositoryWith(
            On(Families, "family.pike", ", \"improvised\": {\"dice\": [\"1d6\"], \"haftStrike\": true}", ""));
        Fails(new ReachCheck(), set, Items, $"$.items[{Index(Items, "item.weapon.pike")}].weapon.minReach");
    }

    [Fact]
    public void Rule_3_reach_3_with_minReach_1_fails()
    {
        // Base reach above 2 fails at reach (W 8), and reach 3 with minReach 1 at minReach.
        var set = ItemFixtures.RepositoryWith(
            On(Items, "item.weapon.pike", "\"reach\": 2, \"minReach\": 2", "\"reach\": 3, \"minReach\": 1"));
        FailsAt(new ReachCheck(), set, Items, $"$.items[{Index(Items, "item.weapon.pike")}].weapon.reach", $"$.items[{Index(Items, "item.weapon.pike")}].weapon.minReach");
    }

    [Fact]
    public void Rule_3_a_base_reach_of_3_fails_even_with_minReach_2()
    {
        // W 8: base reach is 1 or 2; reach 3 comes only from the Long Haft property on a minReach 2 weapon.
        var set = ItemFixtures.RepositoryWith(On(Items, "item.weapon.pike", "\"reach\": 2", "\"reach\": 3"));
        var failure = Fails(new ReachCheck(), set, Items, $"$.items[{Index(Items, "item.weapon.pike")}].weapon.reach");
        Assert.Contains("(W 8", failure.Problem, StringComparison.Ordinal);
    }

    [Fact]
    public void Rule_3_reach_above_3_with_minReach_1_fails_at_minReach_too()
    {
        var set = ItemFixtures.RepositoryWith(
            On(Items, "item.weapon.pike", "\"reach\": 2, \"minReach\": 2", "\"reach\": 4, \"minReach\": 1"));
        FailsAt(new ReachCheck(), set, Items, $"$.items[{Index(Items, "item.weapon.pike")}].weapon.reach", $"$.items[{Index(Items, "item.weapon.pike")}].weapon.minReach");
    }

    [Fact]
    public void Rule_3_a_Long_Haft_pike_reaches_3_and_passes()
    {
        var set = ItemFixtures.RepositoryWith(PropertyFixtures.Notable("item.weapon.test_long_pike", "item.weapon.pike", "common", "prop.long_haft"));
        Assert.Equal((2, 3), ReachOf(set, "item.weapon.test_long_pike"));
        Assert.Empty(new ReachCheck().Run(set));
    }

    [Fact]
    public void Rule_3_Long_Haft_on_a_spear_reaches_2_and_passes()
    {
        var set = ItemFixtures.RepositoryWith(PropertyFixtures.Notable("item.weapon.test_long_spear", "item.weapon.spear", "common", "prop.long_haft"));
        Assert.Equal((1, 2), ReachOf(set, "item.weapon.test_long_spear"));
        Assert.Empty(new ReachCheck().Run(set));
    }

    [Fact]
    public void Rule_3_a_fixture_raiser_reaching_3_with_minReach_1_fails()
    {
        var set = ItemFixtures.RepositoryWith(
        [
            .. FarReach(capMinReach2: 3),
            .. PropertyFixtures.Notable("item.weapon.test_far_spear", "item.weapon.spear", "uncommon", "prop.long_haft", "prop.test_far_reach"),
        ]);
        Assert.Equal((1, 3), ReachOf(set, "item.weapon.test_far_spear"));
        var failure = Fails(new ReachCheck(), set, Items, $"$.items[{IndexIn(set, Items, "item.weapon.test_far_spear")}].properties.fixed[1]");
        Assert.Contains("prop.test_far_reach", failure.Problem, StringComparison.Ordinal);
        Assert.Contains("(W 21.1 rule 3)", failure.Problem, StringComparison.Ordinal);
    }

    [Fact]
    public void Rule_3_a_raiser_above_reachMax_fails()
    {
        var set = ItemFixtures.RepositoryWith(
        [
            .. FarReach(capMinReach2: 4),
            .. PropertyFixtures.Notable("item.weapon.test_far_pike", "item.weapon.pike", "uncommon", "prop.long_haft", "prop.test_far_reach"),
        ]);
        Assert.Equal((2, 4), ReachOf(set, "item.weapon.test_far_pike"));
        Assert.Equal(3, set.Find<WeaponsTuning>(WeaponsTuning.RecordId)!.ReachMax);
        var failure = Fails(new ReachCheck(), set, Items, $"$.items[{IndexIn(set, Items, "item.weapon.test_far_pike")}].properties.fixed[1]");
        Assert.Contains("prop.test_far_reach", failure.Problem, StringComparison.Ordinal);
        Assert.Contains("(W 21.1 rule 3)", failure.Problem, StringComparison.Ordinal);
    }

    [Fact]
    public void Rule_3_a_base_failure_is_not_repeated_by_Long_Haft()
    {
        // The pike line at reach 4 fails once, at the base's reach. Doorwarden and the fixture haft take the block; Long
        // Haft raises nothing from 4 (max(4, min(5, 3))), so the property half's "raised" guard keeps them silent, and
        // the base half reads base items only (lead's call 15).
        var set = ItemFixtures.RepositoryWith(
        [
            On(Items, "item.weapon.pike", "\"reach\": 2", "\"reach\": 4"),
            .. PropertyFixtures.Notable("item.weapon.test_haft", "item.weapon.pike", "uncommon", "prop.long_haft", "prop.quickdraw"),
        ]);
        Assert.Equal((2, 4), ReachOf(set, "item.weapon.test_haft"));
        Assert.Equal((2, 4), ReachOf(set, "item.weapon.doorwardens_pike"));
        Fails(new ReachCheck(), set, Items, $"$.items[{IndexIn(set, Items, "item.weapon.pike")}].weapon.reach");
    }

    [Fact]
    public void Base_weapon_items_leave_out_the_notables()
    {
        var bases = WeaponRecordCheck.BaseWeaponItems(Catalogue.Content);
        Assert.Equal(15, bases.Length);
        Assert.All(bases, b => Assert.Null(b.Item.Base));
        Assert.Contains(bases, b => b.Item.Id == "item.weapon.pike");
        Assert.DoesNotContain(bases, b => b.Item.Id == "item.weapon.doorwardens_pike");
        Assert.Contains(Catalogue.Content.All<ItemDefinition>(), i => i.Id == "item.weapon.doorwardens_pike");
    }

    [Fact]
    public void Properties_reach_raises_once_per_record()
    {
        var longHaft = Catalogue.Content.Find<PropertyDefinition>("prop.long_haft")!.ReachUp!;
        Assert.Equal(3, Properties.RaiseReach(2, 2, longHaft));
        Assert.Equal(2, Properties.RaiseReach(1, 1, longHaft));
        Assert.Equal(2, Properties.RaiseReach(1, 2, longHaft));
        Assert.Null(Properties.Reach(Catalogue.Content.Find<ItemDefinition>("item.weapon.longbow")!.Weapon!, []));
    }

    // --- Rule 4 (load refusals) ---

    [Fact]
    public void Rule_4_a_two_hander_that_is_not_bulky_is_refused()
    {
        string at = $"$.items[{Index(Items, "item.weapon.greataxe")}]";
        Refused(Items, at + ".size", On(Items, "item.weapon.greataxe", "\"size\": 2", "\"size\": 1"));
        Refused(
            Items,
            at + ".equip.slot",
            On(Items, "item.weapon.greataxe", "\"size\": 2, \"equip\": {\"slot\": \"twoHand\"}", "\"size\": 1, \"equip\": {\"slot\": \"mainHand\"}"));
    }

    // --- Rule 5 ---

    [Fact]
    public void Rule_5_a_launcher_without_range_fails()
    {
        var set = ItemFixtures.RepositoryWith(On(Items, "item.weapon.sling", "\"range\": 8", "\"reach\": 1"));
        Fails(new LauncherRangeCheck(), set, Items, $"$.items[{Index(Items, "item.weapon.sling")}].weapon.range");
    }

    [Fact]
    public void Rule_5_range_without_the_launcher_tag_fails()
    {
        var set = ItemFixtures.RepositoryWith(On(Families, "family.sling", "\"tags\": [\"launcher\"]", "\"tags\": []"));
        Fails(new LauncherRangeCheck(), set, Items, $"$.items[{Index(Items, "item.weapon.sling")}].weapon.range");
    }

    [Fact]
    public void Rule_5_thrown_without_the_thrown_tag_fails()
    {
        // M1-16e-1 Task 6: a notable takes this base's block, and the edit would make its property ineligible. The row
        // moves from the dagger (Magpie's Far-flight needs launcher or thrown) to the handaxe, which has no notable.
        var set = ItemFixtures.RepositoryWith(On(Families, "family.handaxe", "\"tags\": [\"axe\", \"thrown\"]", "\"tags\": [\"axe\"]"));
        Fails(new LauncherRangeCheck(), set, Items, $"$.items[{Index(Items, "item.weapon.handaxe")}].weapon.thrown");
    }

    [Fact]
    public void Rule_5_a_stored_attack_ability_is_refused()
    {
        Refused(
            Items,
            $"$.items[{Index(Items, "item.weapon.mace")}].weapon.ability",
            On(Items, "item.weapon.mace", "\"verb\": \"verb.topple\"", "\"verb\": \"verb.topple\", \"ability\": \"strength\""));
        Refused(
            Families,
            $"$.families[{Index(Families, "family.mace")}].ability",
            On(Families, "family.mace", "\"verb\": \"verb.topple\"", "\"verb\": \"verb.topple\", \"ability\": \"strength\""));
    }

    // --- Rule 8 ---

    [Fact]
    public void Rule_8_a_strength_class_with_no_Strained_row_fails()
    {
        // The row is the file's last, so the comma before it goes with it.
        var set = ItemFixtures.RepositoryWith((Greyed, text =>
        {
            int start = text.IndexOf("{\"id\": \"StrengthThreshold\"", StringComparison.Ordinal);
            Assert.True(start >= 0);
            return text[..text.LastIndexOf(',', start)] + text[(text.IndexOf('}', start) + 1)..];
        }));
        Fails(new StrainedNamedCheck(), set, Greyed, "$.reasons");
    }

    [Fact]
    public void Rule_8_a_built_family_without_a_strength_class_fails()
    {
        var set = ItemFixtures.RepositoryWith(On(Families, "family.greataxe", ", \"strengthClass\": \"heavy\"", ""));
        Fails(new StrainedNamedCheck(), set, Families, $"$.families[{Index(Families, "family.greataxe")}].strengthClass");
    }

    [Fact]
    public void Rule_8_a_threshold_or_training_written_on_a_record_is_refused()
    {
        string item = $"$.items[{Index(Items, "item.weapon.greataxe")}].weapon";
        Refused(
            Items,
            item + ".strengthThreshold",
            On(Items, "item.weapon.greataxe", "\"verb\": \"verb.cleave\"", "\"verb\": \"verb.cleave\", \"strengthThreshold\": 1"));
        Refused(
            Items,
            item + ".training",
            On(Items, "item.weapon.greataxe", "\"verb\": \"verb.cleave\"", "\"verb\": \"verb.cleave\", \"training\": \"martial\""));
        Refused(
            Families,
            $"$.families[{Index(Families, "family.greataxe")}].strengthThreshold",
            On(Families, "family.greataxe", "\"strengthClass\": \"heavy\"", "\"strengthClass\": \"heavy\", \"strengthThreshold\": 1"));
    }

    // --- Rule 15 ---

    [Theory]
    [InlineData("family.mace")]
    [InlineData("family.whip")]
    public void Rule_15_a_weapon_family_without_improvised_fails(string family)
    {
        var set = ItemFixtures.RepositoryWith(On(Families, family, ", \"improvised\": {\"dice\": [\"1d4\"]}", ""));
        Fails(new ImprovisedCheck(), set, Families, $"$.families[{Index(Families, family)}].improvised");
    }

    // --- Rule 9 ---

    [Fact]
    public void Rule_9_a_focus_without_a_tradition_fails()
    {
        // `tradition` is required inside focus{}, so the whole key goes.
        var set = ItemFixtures.RepositoryWith(On(Families, "family.orb", ", \"focus\": {\"tradition\": \"arcane\", \"hands\": \"off\"}", ""));
        Fails(new FocusShapeCheck(), set, Families, $"$.families[{Index(Families, "family.orb")}].focus");
    }

    [Fact]
    public void Rule_9_a_focus_without_a_bash_fails()
    {
        var set = ItemFixtures.RepositoryWith(On(Families, "family.orb", ", \"improvised\": {\"dice\": [\"1d4\"]}", ""));
        Fails(new FocusShapeCheck(), set, Families, $"$.families[{Index(Families, "family.orb")}].improvised");
    }

    // --- Rule 10 ---

    [Fact]
    public void Rule_10_on_fixtures()
    {
        var push = Catalogue.Content.Find<VerbDefinition>("verb.push");
        Assert.NotNull(push);
        Assert.Contains(EffectKind.ForcedMove, push.EffectKinds);
        Assert.DoesNotContain(EffectKind.Advantage, push.EffectKinds);

        // The bare-number half is a load refusal, M1-16e-1 lead's call 4.
        Assert.NotNull(WeaponPropertyRules.Rule10(Facts("prop.shove", alwaysOn: true, kinds: [EffectKind.ForcedMove]), push));
        Assert.Null(WeaponPropertyRules.Rule10(Facts("prop.charge", kinds: [EffectKind.ForcedMove]), push));
        Assert.Null(WeaponPropertyRules.Rule10(Facts("prop.keen", alwaysOn: true, kinds: [EffectKind.Advantage]), push));
    }

    [Fact]
    public void Rule_10_an_always_on_property_copying_the_verb_fails()
    {
        var set = ItemFixtures.RepositoryWith(KeenBow("targeting"));
        Assert.Contains(EffectKind.Advantage, Catalogue.Content.Find<VerbDefinition>("verb.aim")!.EffectKinds);
        var failure = Fails(new PropertyCopyCheck(), set, Items, $"$.items[{IndexIn(set, Items, "item.weapon.test_keen_bow")}].properties.fixed[0]");
        Assert.Contains("prop.test_keen", failure.Problem, StringComparison.Ordinal);
    }

    [Fact]
    public void Rule_10_a_charge_may_copy()
    {
        var set = ItemFixtures.RepositoryWith(KeenBow("charge"));
        Assert.Empty(new PropertyCopyCheck().Run(set));
    }

    // pin: passes at HEAD (no check yet); positive control: Rule_10_an_always_on_property_copying_the_verb_fails.
    [Fact]
    public void Rule_10_a_signature_that_only_tunes_its_verb_passes()
    {
        var set = ItemFixtures.RepositoryWith(PropertyFixtures.Notable("item.weapon.test_aim_bow", "item.weapon.longbow", "common", "prop.settled_aim"));
        Assert.Equal<string>(["prop.settled_aim"], set.Find<ItemDefinition>("item.weapon.test_aim_bow")!.Properties);
        Assert.Empty(new PropertyCopyCheck().Run(set));
    }

    [Fact]
    public void Rule_10_Forewarned_passes_on_Supple_and_Sure_Footed_by_its_window()
    {
        // Forewarned (incomingDisadvantage) sits on Ironwood Vest (hide: Sure-Footed) and Tumbler's Leathers (leather:
        // Supple), whose armour verbs declare incomingDisadvantage too; its window makes it limited (owner answer Q-W).
        Assert.Empty(new PropertyCopyCheck().Run(Catalogue.Content));

        var set = ItemFixtures.RepositoryWith(On(PropertiesFile, "prop.forewarned", ", \"window\": \"fightStart\"", ""));
        Assert.True(Index(Items, "item.armour.ironwood_vest") < Index(Items, "item.armour.tumblers_leathers"));
        FailsAt(
            new PropertyCopyCheck(),
            set,
            Items,
            $"$.items[{Index(Items, "item.armour.ironwood_vest")}].properties.fixed[1]",
            $"$.items[{Index(Items, "item.armour.tumblers_leathers")}].properties.fixed[1]");
        Assert.All(new PropertyCopyCheck().Run(set), f => Assert.Contains("AR 8.1 rule 8", f.Problem, StringComparison.Ordinal));
    }

    [Fact]
    public void Rule_10_a_shield_reads_its_bash_verb()
    {
        // Driving ([selfMove]) beside the shield's Push bash ([forcedMove]) passes.
        Assert.Equal("verb.push", Catalogue.Content.Find<ItemDefinition>("item.shield.shield")!.Shield!.Bash!.Verb);
        Assert.Contains(EffectKind.ForcedMove, Catalogue.Content.Find<VerbDefinition>("verb.push")!.EffectKinds);
        var driving = ItemFixtures.RepositoryWith(PropertyFixtures.Notable("item.shield.test_driving", "item.shield.shield", "common", "prop.driving"));
        Assert.Empty(new PropertyCopyCheck().Run(driving));

        // An always-on Push signature declaring forcedMove copies the bash verb.
        var set = ItemFixtures.RepositoryWith(
        [
            .. PropertyFixtures.Property(
                "{\"id\": \"prop.test_shove\", \"table\": \"verb\", \"verb\": \"verb.push\", \"value\": 1, \"wave\": \"M1\", \"test\": [\"targeting\"], \"effectKinds\": [\"forcedMove\"]}",
                "Test Shove"),
            .. PropertyFixtures.Notable("item.shield.test_shove", "item.shield.shield", "common", "prop.test_shove"),
        ]);
        var failure = Fails(new PropertyCopyCheck(), set, Items, $"$.items[{IndexIn(set, Items, "item.shield.test_shove")}].properties.fixed[0]");
        Assert.Contains("prop.test_shove", failure.Problem, StringComparison.Ordinal);
        Assert.Contains("W 21.1 rule 10", failure.Problem, StringComparison.Ordinal);
    }

    [Fact]
    public void Rule_10_an_authored_line_reports_at_properties_authored()
    {
        // A common leather signature: Shadowed fixed, and an always-on armourMinor fixture declaring incomingDisadvantage,
        // which Supple declares, as its authored line.
        var set = ItemFixtures.RepositoryWith(
        [
            .. PropertyFixtures.Property(
                "{\"id\": \"prop.test_wary\", \"table\": \"armourMinor\", \"value\": 1, \"wave\": \"M1\", \"test\": [\"prevent\"], \"effectKinds\": [\"incomingDisadvantage\"], \"hook\": \"hook.prop.forewarned\"}",
                "Test Wary"),
            .. PropertyFixtures.Signature("item.armour.test_wary", "item.armour.leather", "common", "prop.test_wary", "prop.shadowed"),
        ]);
        Assert.Equal<string>(["prop.shadowed", "prop.test_wary"], set.Find<ItemDefinition>("item.armour.test_wary")!.Properties);
        var failure = Fails(new PropertyCopyCheck(), set, Items, $"$.items[{IndexIn(set, Items, "item.armour.test_wary")}].properties.authored");
        Assert.Contains("averb.supple", failure.Problem, StringComparison.Ordinal);
        Assert.Contains("AR 8.1 rule 8", failure.Problem, StringComparison.Ordinal);
    }

    // --- Rule 11 ---

    [Fact]
    public void Rule_11_on_fixtures()
    {
        var quickdraw = Facts("prop.quickdraw", quickdraw: true);
        var flame = Facts("prop.flame", typeProperty: true);
        var frost = Facts("prop.frost", typeProperty: true);

        Assert.NotNull(WeaponPropertyRules.Rule11([quickdraw, flame]));
        Assert.Null(WeaponPropertyRules.Rule11([quickdraw]));
        Assert.Null(WeaponPropertyRules.Rule11([flame, frost]));
    }

    [Fact]
    public void Rule_11_Quickdraw_with_Converted_on_one_item_fails()
    {
        var set = ItemFixtures.RepositoryWith(PropertyFixtures.QuickdrawConverted);
        var failure = Fails(new QuickdrawTypeCheck(), set, Items, $"$.items[{IndexIn(set, Items, "item.weapon.test_quick")}].properties.fixed");
        Assert.Contains("prop.converted_bludgeoning", failure.Problem, StringComparison.Ordinal);
    }

    [Fact]
    public void Rule_11_Quickdraw_alone_passes()
    {
        var set = ItemFixtures.RepositoryWith(PropertyFixtures.Notable("item.weapon.test_quick", "item.weapon.longsword", "common", PropertyRules.QuickdrawId));
        Assert.Equal<string>([PropertyRules.QuickdrawId], set.Find<ItemDefinition>("item.weapon.test_quick")!.Properties);
        Assert.Empty(new QuickdrawTypeCheck().Run(set));
    }

    [Fact]
    public void Rule_11_Spiked_Boss_with_Quickdraw_on_one_shield_fails()
    {
        var set = ItemFixtures.RepositoryWith(
            PropertyFixtures.Notable("item.shield.test_spiked_quick", "item.shield.shield", "uncommon", "prop.spiked_boss", "prop.quickdraw"));
        Assert.Equal<string>(["prop.spiked_boss", "prop.quickdraw"], set.Find<ItemDefinition>("item.shield.test_spiked_quick")!.Properties);
        var failure = Fails(new QuickdrawTypeCheck(), set, Items, $"$.items[{IndexIn(set, Items, "item.shield.test_spiked_quick")}].properties.fixed");
        Assert.Contains("prop.spiked_boss", failure.Problem, StringComparison.Ordinal);
    }

    // --- Rule 12 ---

    [Fact]
    public void Rule_12_a_third_alt_type_family_fails()
    {
        var dagger = On(Items, "item.weapon.dagger", "\"damageType\": \"piercing\"", "\"damageType\": \"piercing\", \"altDamageType\": \"slashing\"");
        var flail = On(Items, "item.weapon.flail", "\"damageType\": \"bludgeoning\"", "\"damageType\": \"bludgeoning\", \"altDamageType\": \"piercing\"");
        var greataxe = On(Items, "item.weapon.greataxe", "\"damageType\": \"slashing\"", "\"damageType\": \"slashing\", \"altDamageType\": \"piercing\"");

        Assert.Empty(new AltTypeCapCheck().Run(ItemFixtures.RepositoryWith(dagger, flail)));
        Fails(
            new AltTypeCapCheck(),
            ItemFixtures.RepositoryWith(dagger, flail, greataxe),
            Items,
            $"$.items[{Index(Items, "item.weapon.greataxe")}].weapon.altDamageType");
    }

    [Fact]
    public void Rule_12_a_property_type_choice_pushes_a_third_family_over_the_cap()
    {
        var set = ItemFixtures.RepositoryWith(
        [
            AltDagger,
            AltFlail,
            .. PropertyFixtures.Property(
                "{\"id\": \"prop.test_two_types\", \"table\": \"weaponMinor\", \"value\": 1, \"wave\": \"M1\", \"test\": [\"type\"], \"effectKinds\": [\"typeChange\"], \"typeChange\": {\"mode\": \"whole\", \"damageTypes\": [\"bludgeoning\", \"piercing\"]}}",
                "Two Types"),
            .. PropertyFixtures.Notable("item.weapon.test_two_type_axe", "item.weapon.greataxe", "common", "prop.test_two_types"),
        ]);
        Assert.True(string.CompareOrdinal("item.weapon.test_two_type_axe", "item.weapon.flail") > 0);
        var failure = Fails(new AltTypeCapCheck(), set, Items, $"$.items[{IndexIn(set, Items, "item.weapon.test_two_type_axe")}].properties.fixed[0]");
        Assert.Contains("(W 21.1 rule 12)", failure.Problem, StringComparison.Ordinal);
    }

    // pin: passes at HEAD (no property half yet); positive control: Rule_12_a_property_type_choice_pushes_a_third_family_over_the_cap.
    [Fact]
    public void Rule_12_Converted_is_not_a_choice()
    {
        var set = ItemFixtures.RepositoryWith(
        [
            AltDagger,
            AltFlail,
            .. PropertyFixtures.Notable("item.weapon.test_converted", "item.weapon.longsword", "common", "prop.converted_bludgeoning"),
        ]);
        Assert.Single(set.Find<PropertyDefinition>("prop.converted_bludgeoning")!.TypeChange!.DamageTypes);
        Assert.Empty(new AltTypeCapCheck().Run(set));
    }

    // --- Rule 13 ---

    [Fact]
    public void Rule_13_a_strictly_dominated_family_fails()
    {
        var set = ItemFixtures.RepositoryWith([.. Club("simple", "1d6"), LightMace]);
        Fails(new StrictDominanceCheck(), set, Families, $"$.families[{IndexIn(set, Families, "family.club")}]");
    }

    [Fact]
    public void Rule_13_training_does_not_distinguish()
    {
        var set = ItemFixtures.RepositoryWith([.. Club("martial", "1d6"), LightMace]);
        Fails(new StrictDominanceCheck(), set, Families, $"$.families[{IndexIn(set, Families, "family.club")}]");
    }

    [Fact]
    public void Rule_13_a_different_die_passes()
    {
        var set = ItemFixtures.RepositoryWith([.. Club("simple", "1d8"), LightMace]);
        Assert.Empty(new StrictDominanceCheck().Run(set));
    }

    // --- Rule 14 ---

    [Fact]
    public void Rule_14_a_top_level_tag_with_two_families_fails()
    {
        var set = ItemFixtures.RepositoryWith((Families, text => RemoveLines(text, l => l.Contains("\"id\": \"family.whip\"", StringComparison.Ordinal))));
        var failure = Fails(new GroupTagFamiliesCheck(), set, Families, $"$.families[{IndexIn(set, Families, "family.bolas")}].tags");
        Assert.Contains("\"flexible\"", failure.Problem, StringComparison.Ordinal);
    }

    [Fact]
    public void Rule_14_subtags_are_not_counted()
    {
        // `bow` is left on the longbow alone.
        var set = ItemFixtures.RepositoryWith(On(Families, "family.shortbow", "\"tags\": [\"launcher\", \"bow\"]", "\"tags\": [\"launcher\"]"));
        Assert.Single(set.RecordsIn(Families), r => r is FamilyDefinition f && f.Tags.Contains("bow"));
        Assert.Empty(new GroupTagFamiliesCheck().Run(set));
    }

    [Fact]
    public void Rule_14_counts_stubs_across_waves()
    {
        var set = ItemFixtures.RepositoryWith((Families, text => RemoveLines(
            text, l => l.Contains("\"wave\": \"M2\"", StringComparison.Ordinal) || l.Contains("\"wave\": \"Later\"", StringComparison.Ordinal))));
        var failures = new GroupTagFamiliesCheck().Run(set);

        Assert.All(failures, f => Assert.Equal(Families, f.File));
        Assert.Equal(
            new[]
            {
                ("axe", $"$.families[{IndexIn(set, Families, "family.greataxe")}].tags"),
                ("flexible", $"$.families[{IndexIn(set, Families, "family.flail")}].tags"),
                ("focus", "$.families"),
                ("polearm", $"$.families[{IndexIn(set, Families, "family.pike")}].tags"),
                ("spear", $"$.families[{IndexIn(set, Families, "family.pike")}].tags"),
            },
            failures.Select(f => (Regex.Match(f.Problem, "\"([a-z]+)\"").Groups[1].Value, f.Field)).ToArray());
    }

    // --- Rule 16 ---

    [Theory]
    [InlineData(Families, "family.mace", ", \"srdSource\": \"SRD 5.2.1, Weapons table (p. 91): Mace\"")]
    [InlineData(Verbs, "verb.nick", ", \"srdSource\": \"SRD 5.2.1, Weapon Mastery Properties (p. 90): Nick\"")]
    public void Rule_16_srd_without_srdSource_fails(string file, string id, string srdSource)
    {
        var set = ItemFixtures.RepositoryWith(On(file, id, srdSource, ""));
        Fails(new SrdSourceCheck(), set, file, $"{RecordPath(file, id)}.srdSource");
    }

    [Fact]
    public void Rule_16_an_SRD_adapted_verb_without_adapted_fails()
    {
        var set = ItemFixtures.RepositoryWith(On(Verbs, "verb.topple", ", \"adapted\": true", ""));
        Fails(new SrdSourceCheck(), set, Verbs, $"{RecordPath(Verbs, "verb.topple")}.adapted");
    }

    [Fact]
    public void Rule_16_an_SRD_adapted_verb_without_srd_fails()
    {
        var set = ItemFixtures.RepositoryWith(
            On(Verbs, "verb.push", "\"srd\": true, ", ""),
            On(Verbs, "verb.push", ", \"adapted\": true", ""));
        Fails(new SrdSourceCheck(), set, Verbs, $"{RecordPath(Verbs, "verb.push")}.srd");
    }

    [Fact]
    public void Rule_16_an_original_verb_with_srd_fails()
    {
        var set = ItemFixtures.RepositoryWith(
            On(Verbs, "verb.skewer", "\"previewHint\": \"secondTarget\"", "\"previewHint\": \"secondTarget\", \"srd\": true, \"srdSource\": \"SRD 5.2.1\""));
        Fails(new SrdSourceCheck(), set, Verbs, $"{RecordPath(Verbs, "verb.skewer")}.srd");
    }

    [Fact]
    public void Rule_16_adapted_without_srd_fails()
    {
        var set = ItemFixtures.RepositoryWith(
            On(Families, "family.whip", "\"improvised\": {\"dice\": [\"1d4\"]}", "\"improvised\": {\"dice\": [\"1d4\"]}, \"adapted\": true"));
        Fails(new SrdSourceCheck(), set, Families, $"{RecordPath(Families, "family.whip")}.adapted");
    }

    [Fact]
    public void Rule_16_a_property_srd_without_srdSource_fails()
    {
        var set = ItemFixtures.RepositoryWith((PropertiesFile, text => Regex.Replace(
            text,
            "(\\{\"id\": \"prop\\.fitted\"[^\\n]*?), \"srdSource\": \"[^\"]*\"",
            "$1")));
        Assert.Null(set.Find<PropertyDefinition>("prop.fitted")!.SrdSource);
        Fails(new SrdSourceCheck(), set, PropertiesFile, $"{RecordPath(PropertiesFile, "prop.fitted")}.srdSource");

        var adapted = ItemFixtures.RepositoryWith(On(PropertiesFile, "prop.muffled", "\"hook\": \"hook.prop.muffled\"", "\"hook\": \"hook.prop.muffled\", \"adapted\": true"));
        Fails(new SrdSourceCheck(), adapted, PropertiesFile, $"{RecordPath(PropertiesFile, "prop.muffled")}.adapted");
    }

    [Fact]
    public void Rule_16_an_item_srd_without_srdSource_fails()
    {
        var set = ItemFixtures.RepositoryWith(On(
            Items,
            ItemFixtures.HealingPotion,
            ", \"srdSource\": \"SRD 5.2.1, Adventuring Gear (p. 99): Potion of Healing; adapted: heals Recovery, no roll (CN 7.2)\"",
            ""));
        Fails(new SrdSourceCheck(), set, Items, $"{RecordPath(Items, ItemFixtures.HealingPotion)}.srdSource");

        var adapted = ItemFixtures.RepositoryWith(On(Items, ItemFixtures.HealingPotion, "\"srd\": true, ", ""));
        Fails(new SrdSourceCheck(), adapted, Items, $"{RecordPath(Items, ItemFixtures.HealingPotion)}.adapted");
    }

    [Fact]
    public void The_SRD_verb_lists_follow_W_19()
    {
        Assert.Equal<string>(["verb.cleave", "verb.graze", "verb.push", "verb.topple", "verb.vex"], W211Checks.SrdAdaptedVerbs);
        Assert.Equal<string>(["verb.cleave", "verb.graze", "verb.nick", "verb.push", "verb.topple", "verb.vex"], W211Checks.SrdVerbs);
    }

    // --- The README table ---

    [Fact]
    public void Every_W_21_1_rule_is_a_refusal_a_check_or_a_named_deferral()
    {
        var lines = File.ReadAllLines(Path.Combine(RepoRoot.Find(), "docs", "roadmap", "README.md"));
        int start = Array.FindIndex(lines, l => l.StartsWith("### W 21.1 on the M1 data", StringComparison.Ordinal));
        Assert.True(start >= 0, "The README has no W 21.1 table.");

        var rows = lines
            .Skip(start + 1)
            .TakeWhile(l => !l.StartsWith('#'))
            .Where(l => l.StartsWith("| ", StringComparison.Ordinal))
            .Skip(1)
            .Select(l => l.Trim().Trim('|').Split('|').Select(c => c.Trim()).ToArray())
            .ToArray();

        Assert.Equal(17, rows.Length);
        string[] kinds = ["refusal", "check", "refusal + check", "check + refusal", "check + deferral", "refusal + check + deferral", "deferral"];
        var checkIds = StaticChecks.All.Select(c => c.Id.Value).ToHashSet(StringComparer.Ordinal);
        var named = new HashSet<string>(StringComparer.Ordinal);
        for (int r = 0; r < rows.Length; r++)
        {
            var row = rows[r];
            Assert.Equal(4, row.Length);
            Assert.All(row, cell => Assert.False(string.IsNullOrWhiteSpace(cell)));
            Assert.Equal((r + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), row[0]);
            Assert.Contains(row[2], kinds);

            var ids = Regex.Matches(row[3], @"`(content\.W211\.[A-Za-z0-9]+)`").Select(m => m.Groups[1].Value).ToArray();
            Assert.All(ids, id => Assert.Contains(id, checkIds));
            named.UnionWith(ids);
            if (row[2].Contains("check", StringComparison.Ordinal))
            {
                Assert.NotEmpty(ids);
            }

            if (row[2].Contains("deferral", StringComparison.Ordinal))
            {
                Assert.Matches(@"M1-22|M2|Later", row[3]);
            }
        }

        Assert.Equal(13, named.Count);
        Assert.Equal(checkIds.Where(id => id.StartsWith("content.W211.", StringComparison.Ordinal)).Order(StringComparer.Ordinal), named.Order(StringComparer.Ordinal));
        foreach (int deferred in new[] { 6, 7 })
        {
            Assert.Equal("deferral", rows[deferred - 1][2]);
        }

        Assert.Equal("check", rows[2][2]);
        Assert.Equal("refusal + check + deferral", rows[9][2]);
        Assert.Equal("check", rows[10][2]);
        Assert.Equal("check", rows[11][2]);
        Assert.Equal("deferral", rows[16][2]);
        Assert.Contains("Later", rows[16][3], StringComparison.Ordinal);
    }

    // --- Helpers ---

    // Fixture facts for rules 10 and 11.
    private static PropertyFacts Facts(
        string id,
        bool alwaysOn = false,
        ImmutableArray<EffectKind> kinds = default,
        bool typeProperty = false,
        bool quickdraw = false) =>
        new(id, alwaysOn, kinds.IsDefault ? [] : kinds, typeProperty, quickdraw);

    // Rule 10's fixture: `prop.test_keen` (a minor M1 property declaring Advantage, which Aim declares too), tagged
    // <paramref name="test"/>, on a common longbow notable `item.weapon.test_keen_bow`.
    private static (string File, Func<string, string> Edit)[] KeenBow(string test) =>
    [
        .. PropertyFixtures.Property(
            $"{{\"id\": \"prop.test_keen\", \"table\": \"weaponMinor\", \"value\": 1, \"wave\": \"M1\", \"test\": [\"{test}\"], \"effectKinds\": [\"advantage\"]}}",
            "Keen"),
        .. PropertyFixtures.Notable("item.weapon.test_keen_bow", "item.weapon.longbow", "common", "prop.test_keen"),
    ];

    // Rule 3's fixture raiser: `prop.test_far_reach`, a minor M1 `reachUp` record with cap 3 and
    // <paramref name="capMinReach2"/> on a minReach 2 weapon.
    private static (string File, Func<string, string> Edit)[] FarReach(int capMinReach2) =>
        PropertyFixtures.Property(
            $"{{\"id\": \"prop.test_far_reach\", \"table\": \"weaponMinor\", \"value\": 1, \"wave\": \"M1\", \"test\": [\"targeting\"], \"effectKinds\": [\"reachUp\"], \"reachUp\": {{\"cap\": 3, \"capMinReach2\": {capMinReach2}}}}}",
            "Far Reach");

    // The effective (minReach, reach) of the item <paramref name="id"/> in <paramref name="set"/>, after its properties.
    private static (int Min, int Max)? ReachOf(ContentSet set, string id)
    {
        var item = set.Find<ItemDefinition>(id)!;
        return Properties.Reach(item.Weapon!, Properties.Of(set, item));
    }

    // Rule 12's two alt-type families: the dagger and the flail with an `altDamageType`.
    private static (string File, Func<string, string> Edit) AltDagger =>
        On(Items, "item.weapon.dagger", "\"damageType\": \"piercing\"", "\"damageType\": \"piercing\", \"altDamageType\": \"slashing\"");

    private static (string File, Func<string, string> Edit) AltFlail =>
        On(Items, "item.weapon.flail", "\"damageType\": \"bludgeoning\"", "\"damageType\": \"bludgeoning\", \"altDamageType\": \"piercing\"");

    // The mace item made light, so the mace has a chassis feature a plain club lacks.
    private static (string File, Func<string, string> Edit) LightMace =>
        On(Items, "item.weapon.mace", "\"hands\": \"oneHanded\"", "\"hands\": \"oneHanded\", \"light\": true");

    // A fixture family `family.club` (Topple, no Strength class) of <paramref name="training"/>, with one one-handed
    // reach-1 bludgeoning item `item.weapon.club` of <paramref name="die"/> and its name string.
    private static (string File, Func<string, string> Edit)[] Club(string training, string die) =>
    [
        (Families, text => Insert(
            text,
            "{\"id\": \"family.dagger\"",
            $"{{\"id\": \"family.club\", \"category\": \"weapon\", \"tags\": [\"impact\"], \"wave\": \"M1\", \"training\": \"{training}\", \"strengthClass\": \"none\", \"verb\": \"verb.topple\", \"improvised\": {{\"dice\": [\"1d4\"]}}}},\n    ")),
        (Items, text => Insert(
            text,
            "{\"id\": \"item.weapon.dagger\"",
            $"{{\"id\": \"item.weapon.club\", \"family\": \"family.club\", \"category\": \"weapon\", \"rarity\": \"mundane\", \"size\": 1, \"equip\": {{\"slot\": \"mainHand\"}}, \"beltable\": false, \"weapon\": {{\"dice\": [\"{die}\"], \"damageType\": \"bludgeoning\", \"hands\": \"oneHanded\", \"reach\": 1, \"verb\": \"verb.topple\"}}}},\n    ")),
        (Strings, text => Insert(
            text,
            "{\"key\": \"item.weapon.dagger.name\"",
            "{\"key\": \"item.weapon.club.name\", \"text\": \"Club\", \"field\": \"name\"},\n    ")),
    ];

    // The text with every line matching <paramref name="remove"/> removed, and a comma left before the closing `]` dropped.
    private static string RemoveLines(string text, Func<string, bool> remove)
    {
        var kept = text.Split('\n').Where(l => !remove(l)).ToList();
        Assert.True(kept.Count < text.Split('\n').Length, "no line removed");
        for (int i = 1; i < kept.Count; i++)
        {
            if (kept[i].TrimStart().StartsWith(']') && kept[i - 1].TrimEnd().EndsWith(','))
            {
                kept[i - 1] = kept[i - 1].TrimEnd()[..^1];
            }
        }

        return string.Join('\n', kept);
    }

    // The path of the record <paramref name="id"/> in the repository's <paramref name="file"/>.
    private static string RecordPath(string file, string id) =>
        $"$.{(file == Families ? "families" : file == PropertiesFile ? "properties" : file == Items ? "items" : "verbs")}[{Index(file, id)}]";

    // The index of the record with id <paramref name="id"/> in <paramref name="file"/> of <paramref name="set"/>.
    private static int IndexIn(ContentSet set, string file, string id)
    {
        var records = set.RecordsIn(file);
        for (int i = 0; i < records.Length; i++)
        {
            if (records[i].Id == id)
            {
                return i;
            }
        }

        throw new ArgumentException($"No record \"{id}\" in {file}.", nameof(id));
    }

    // Asserts the check reports exactly one failure, its own, at the file and field.
    private static CheckFailure Fails(IStaticCheck check, ContentSet set, string file, string field)
    {
        var failure = Assert.Single(check.Run(set));
        Assert.Equal(check.Id, failure.Check);
        Assert.Equal((file, field), (failure.File, failure.Field));
        return failure;
    }

    // Asserts the check reports exactly the failures at <paramref name="fields"/> of <paramref name="file"/>, in order.
    private static void FailsAt(IStaticCheck check, ContentSet set, string file, params string[] fields)
    {
        var failures = check.Run(set);
        Assert.All(failures, f => Assert.Equal(check.Id, f.Check));
        Assert.Equal(fields.Select(f => (file, f)), failures.Select(f => (f.File, f.Field)));
    }

    // Asserts the edited repository content is refused at load, at the file and field.
    private static void Refused(string file, string field, params (string File, Func<string, string> Edit)[] edits)
    {
        var ex = Assert.Throws<ContentLoadException>(() => ContentLoader.Load(ItemFixtures.EditedRepository(edits)));
        Assert.Equal((file, field), (ex.File, ex.Field));
    }

    // The index of the record with id <paramref name="id"/> in the repository's <paramref name="file"/>.
    private static int Index(string file, string id)
    {
        var records = Catalogue.Content.RecordsIn(file);
        for (int i = 0; i < records.Length; i++)
        {
            if (records[i].Id == id)
            {
                return i;
            }
        }

        throw new ArgumentException($"No record \"{id}\" in {file}.", nameof(id));
    }

    // An edit of <paramref name="file"/> replacing <paramref name="from"/> with <paramref name="to"/> on the one line
    // holding the record <paramref name="id"/>.
    private static (string File, Func<string, string> Edit) On(string file, string id, string from, string to) =>
        (file, text =>
        {
            int start = text.IndexOf($"{{\"id\": \"{id}\"", StringComparison.Ordinal);
            Assert.True(start >= 0, $"no record \"{id}\" in {file}");
            int lineStart = text.LastIndexOf('\n', start) + 1;
            int end = text.IndexOf('\n', start) + 1;
            string line = text[lineStart..end];
            Assert.Contains(from, line, StringComparison.Ordinal);
            return text[..lineStart] + line.Replace(from, to, StringComparison.Ordinal) + text[end..];
        });

    // A fixture verb `verb.test` of <paramref name="wave"/>, with its name and text strings, placed before Topple.
    private static (string File, Func<string, string> Edit)[] TestVerb(string wave) =>
    [
        On(Verbs, "verb.topple", "{\"id\": \"verb.topple\"", $"{{\"id\": \"verb.test\", \"kind\": \"tempo\", \"wave\": \"{wave}\", \"trigger\": \"onHit\", \"modes\": [\"melee\"]}},\n    {{\"id\": \"verb.topple\""),
        (Strings, text => Insert(text, "{\"key\": \"verb.topple.name\"", "{\"key\": \"verb.test.name\", \"text\": \"Test\", \"field\": \"name\"},\n    {\"key\": \"verb.test.text\", \"text\": \"A test verb.\", \"field\": \"line\"},\n    ")),
    ];

    private static string Insert(string text, string before, string inserted)
    {
        int at = text.IndexOf(before, StringComparison.Ordinal);
        Assert.True(at >= 0, $"no \"{before}\"");
        return text[..at] + inserted + text[at..];
    }
}
