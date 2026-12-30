using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Canonical;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;

namespace Dungeon.Core.Tests;

/// <summary>M1-19a Task 4: the class record (<c>classes/classes.json</c>; CL 12.1, VG 7.1, 7.13, 7.14) and <c>react.opportunity</c>.</summary>
public class ClassRecordTests
{
    private const string File = ClassesKind.File;
    private const string C = "$.classes[0].";

    private static ClassDefinition Vanguard() => RulesContext.Create(ItemFixtures.Repository()).FindClass("class.vanguard")!;

    // --- The record ---

    [Fact]
    public void The_Vanguard_chassis_is_the_design_table()
    {
        Assert.Single(ItemFixtures.Repository().All<ClassDefinition>());
        var c = Vanguard();

        Assert.Equal((Wave.M1, ClassComplexity.Simple, Ability.Strength), (c.Wave, c.Complexity, c.MainAbility));
        Assert.Equal(new Abilities(3, -1, 2, 0, 1, 1), c.SuggestedArray);
        Assert.Equal((HpTier.Sturdy, Save.Fortitude), (c.HpTier, c.TrainedSave));
        Assert.Equal((WeaponTrainingScope.All, WeaponTrainingScope.All), (c.SimpleWeapons, c.MartialWeapons));
        Assert.Equal([Skill.Athletics, Skill.Intimidation, Skill.Medicine, Skill.Perception, Skill.Lore], c.SkillList.ToArray());
        Assert.Equal(2, c.SkillCount);
        Assert.Equal(["pool.second_wind", "pool.techniques", "pool.surge"], c.Pools.ToArray());
        Assert.Equal(["stance.bar_the_way"], c.Stances.ToArray());
        Assert.Equal([DamageType.Bludgeoning, DamageType.Slashing], c.FallbackDamageTypes.ToArray());
    }

    // OQ1 (b): what a hero starts with is its own pair of fields, beside what offers may raise it to.
    [Fact]
    public void The_Vanguard_starts_with_heavy_armour_and_shields()
    {
        var c = Vanguard();
        Assert.Equal((ArmourTraining.Heavy, true), (c.ArmourTraining, c.Shields));
        Assert.Equal((ArmourTraining.Heavy, ShieldTraining.Allowed), (c.ArmourTrainingCeiling, c.ShieldTraining));
    }

    [Fact]
    public void The_Vanguard_features_declare_their_pools_and_effects()
    {
        var features = Vanguard().Features;

        Assert.Equal(
            ["feature.vanguard.patch_up", "feature.vanguard.techniques", "feature.vanguard.onslaught", "feature.vanguard.momentum"],
            features.Select(f => f.Id));
        Assert.Equal(["pool.second_wind", "pool.techniques", "pool.surge", null], features.Select(f => f.Pool));
        Assert.All(features, f => Assert.Equal(1, f.Level));
        Assert.Equal([FeatureTag.RestDefensiveTool, FeatureTag.ChassisOnly], features[0].Tags.ToArray());
        Assert.Equal(["heal.recovery"], features[0].EffectKinds.ToArray());
        Assert.Equal(["option.vanguard.press", "option.vanguard.hew", "option.vanguard.empower"], features[1].Options.ToArray());
        Assert.Equal(["action.extra"], features[2].EffectKinds.ToArray());
        Assert.Equal(["momentum.load", "cost.free.momentum"], features[3].EffectKinds.ToArray());
        Assert.Equal([EffectSubject.Self, null, EffectSubject.Self, EffectSubject.Self], features.Select(f => f.Subject));
        Assert.Equal([EffectTrigger.BonusAction, null, EffectTrigger.OwnTurn, EffectTrigger.TechniquePaid], features.Select(f => f.Trigger));
    }

    [Fact]
    public void The_Vanguard_grants_its_five_abilities_every_universal_action_and_the_opportunity_attack()
    {
        var grant = Assert.Single(Vanguard().Grants);

        Assert.Equal(1, grant.Level);
        Assert.Equal(
            [
                "ability.vanguard.empower", "ability.vanguard.hew", "ability.vanguard.onslaught", "ability.vanguard.patch_up",
                "ability.vanguard.press",
                .. ItemFixtures.Repository().All<AbilityDefinition>().Select(a => a.Id).Where(id => id.StartsWith("act.", StringComparison.Ordinal)),
                "react.opportunity",
            ],
            grant.Abilities.ToArray());
        Assert.Equal(19, grant.Abilities.Length);
    }

    [Fact]
    public void The_defaults_are_the_design_defaults()
    {
        var c = Vanguard();
        Assert.Equal([Skill.Athletics, Skill.Medicine], c.CreationPicks.Skills.ToArray());
        Assert.Equal("stance.bar_the_way", c.CreationPicks.Stance);
        Assert.Equal([LadderChoice.CreationPicks, LadderChoice.Talent, LadderChoice.Subclass], c.Ladder.Select(r => r.Choice));
        Assert.Equal([null, "talent.vanguard.drive_through", "subclass.vanguard.weaponmaster"], c.Ladder.Select(r => r.Recommended));
        Assert.Equal(["talent.vanguard.drive_through", "talent.vanguard.pivot", "talent.vanguard.grim_resolve"], c.Ladder[1].Options.ToArray());
    }

    // The copying With... methods go through RulesContext's copy constructor, which lists its tables by hand.
    [Fact]
    public void A_copied_context_keeps_the_class_tables()
    {
        var copy = RulesContext.Create(ItemFixtures.Repository()).WithAttacksPerAction(2);

        Assert.NotNull(copy.FindClass("class.vanguard"));
        Assert.NotNull(copy.FindOption("option.vanguard.hew"));
        Assert.NotNull(copy.FindStance("stance.bar_the_way"));
        Assert.NotNull(copy.FindSubclass("subclass.vanguard.weaponmaster"));
        Assert.NotNull(copy.FindTalent("talent.vanguard.pivot"));
        Assert.Equal(5, copy.Pools.Length);
        Assert.Null(RulesContext.Empty.FindClass("class.vanguard"));
    }

    // --- The opportunity attack ---

    [Fact]
    public void The_opportunity_attack_record_is_a_leave_zone_weapon_reaction()
    {
        var ability = ItemFixtures.Repository().Find<AbilityDefinition>("react.opportunity")!;

        Assert.Equal((AbilityKind.Reaction, CostKind.Reaction), (ability.Kind, ability.Cost.Kind));
        Assert.True(ability.WeaponAttack);
        Assert.Equal((ReactionTrigger.LeaveZone, 0, (ReactionMode?)ReactionMode.Always), (ability.Reaction!.Trigger, ability.Reaction.Bonus, ability.Reaction.Policy));
    }

    // --- The refusals ---

    [Theory]
    [InlineData("\"hpTier\": \"sturdy\"", "\"hpTier\": \"table\"", "hpTier", "table HP is a monster's")]
    [InlineData("\"strength\": 3", "\"strength\": 4", "suggestedArray", "creation spread")]
    [InlineData("\"strength\": 3, \"dexterity\": -1", "\"strength\": 3, \"dexterity\": 0", "suggestedArray", "creation spread")]
    [InlineData("\"armourTrainingCeiling\": \"heavy\"", "\"armourTrainingCeiling\": \"medium\"", "armourTraining", "above the ceiling")]
    [InlineData("\"shieldTraining\": \"allowed\"", "\"shieldTraining\": \"never\"", "shields", "never trains shields")]
    [InlineData("\"armourTraining\": \"heavy\", ", "", "armourTraining", "")]
    [InlineData("\"shields\": true", "\"shields\": null", "shields", "")]
    [InlineData("\"martial\": \"all\"", "\"martial\": \"family.rapier\"", "weaponTraining.martial", "(M2)")]
    [InlineData("\"skillCount\": 2", "\"skillCount\": 0", "skillCount", "1 to the list's 5")]
    [InlineData("\"skillCount\": 2", "\"skillCount\": 6", "skillCount", "1 to the list's 5")]
    [InlineData("\"skillCount\": 2", "\"skillCount\": 3", "creationPicks.skills", "the class picks 3")]
    [InlineData("[\"athletics\", \"medicine\"]", "[\"medicine\", \"athletics\"]", "creationPicks.skills[1]", "out of skill order")]
    [InlineData("[\"athletics\", \"medicine\"]", "[\"athletics\", \"stealth\"]", "creationPicks.skills[1]", "is not in the class's skillList")]
    [InlineData("\"stance\": \"stance.bar_the_way\"", "\"stance\": \"stance.other\"", "creationPicks.stance", "is not one of the class's stances")]
    [InlineData("\"stances\": [\"stance.bar_the_way\"]", "\"stances\": [\"stance.bar_the_way\", \"stance.other\"]", "stances[1]", "names no record of classes/stances.json")]
    [InlineData("\"pool.surge\"],", "\"pool.surge\", \"pool.other\"],", "pools[3]", "names no record of classes/pools.json")]
    [InlineData("\"pool.surge\"],", "\"pool.surge\", \"pool.surge\"],", "pools[3]", "appears twice")]
    [InlineData("\"skillCount\": 2", "\"skillCount\": 2, \"rankSchedule\": {}", "rankSchedule", "")]
    [InlineData("\"armourTrainingCeiling\": \"heavy\"", "\"armourTrainingCeiling\": \"light\"", "armourTraining", "above the ceiling")]
    [InlineData("\"skillList\": [\"athletics\", \"intimidation\", \"medicine\", \"perception\", \"lore\"]", "\"skillList\": []", "skillList", "the list is empty")]
    [InlineData("\"perception\", \"lore\"]", "\"perception\", \"lore\", \"lore\"]", "skillList[5]", "appears twice")]
    [InlineData("[\"bludgeoning\", \"slashing\"]", "[]", "fallbackDamageTypes", "the list is empty")]
    [InlineData("[\"bludgeoning\", \"slashing\"]", "[\"slashing\", \"slashing\"]", "fallbackDamageTypes[1]", "appears twice")]
    [InlineData("\"simple\": \"all\"", "\"simple\": \"some\"", "weaponTraining.simple", "(M2)")]
    [InlineData("\"pool.surge\"],", "\"pool.surge\", \"surge\"],", "pools[3]", "does not start with \"pool.\"")]
    public void Chassis_refusals(string from, string to, string field, string says) => RefusedSaying(File, C + field, says, Swap(File, from, to));

    [Theory]
    [InlineData("\"act.attack\", \"act.dash\"", "\"act.dash\", \"act.attack\"", "grants[0].abilities[6]", "out of ordinal order")]
    [InlineData("\"react.opportunity\"]", "\"react.other\"]", "grants[0].abilities[18]", "names no record of abilities/abilities.json")]
    [InlineData("\"react.opportunity\"]", "\"react.opportunity\", \"react.opportunity\"]", "grants[0].abilities[19]", "appears twice")]
    [InlineData("\"ability.vanguard.empower\", ", "\"ability.item.raise\", \"ability.vanguard.empower\", ", "grants[0].abilities[0]", "a class does not grant one")] // a shipped gear ability (cost bonus): only the gear rule can refuse it
    [InlineData("\"react.opportunity\"]}]", "\"react.opportunity\"]}, {\"level\": 1, \"abilities\": []}]", "grants[1].level", "rising level order")]
    [InlineData("\"react.opportunity\"]}]", "\"react.opportunity\"]}, {\"level\": 2, \"abilities\": [\"act.dash\"]}]", "grants[1].abilities[0]", "\"act.dash\" is already granted at level 1.")]
    [InlineData("{\"level\": 1, \"abilities\"", "{\"level\": 4, \"abilities\"", "grants[0].level", "the built levels are 1 to 3")]
    public void Grant_refusals(string from, string to, string field, string says) => RefusedSaying(File, C + field, says, Swap(File, from, to));

    [Theory]
    [InlineData("\"effectKinds\": [\"heal.recovery\"], \"subject\": \"self\"", "\"effectKinds\": [\"heal.recovery\"]", "features[0].subject", "names its subject")]
    [InlineData("\"subject\": \"self\", \"trigger\": \"bonusAction\"", "\"subject\": \"target\", \"trigger\": \"bonusAction\"", "features[0].subject", "unknown EffectSubject")]
    [InlineData("\"subject\": \"self\", \"trigger\": \"bonusAction\"", "\"subject\": \"mover\", \"trigger\": \"bonusAction\"", "features[0].subject", "is self or hitTarget")]
    [InlineData("\"subject\": \"self\", \"trigger\": \"bonusAction\"", "\"subject\": \"perLine\", \"trigger\": \"bonusAction\"", "features[0].subject", "is self or hitTarget")]
    [InlineData("\"trigger\": \"bonusAction\"", "\"trigger\": \"free\"", "features[0].trigger", "unknown EffectTrigger")]
    [InlineData("\"trigger\": \"bonusAction\", ", "", "features[0].trigger", "names its trigger")]
    [InlineData("\"trigger\": \"bonusAction\"", "\"trigger\": \"onHit\"", "features[0].trigger", "costs bonus, which is not the trigger onHit")]
    [InlineData("\"trigger\": \"ownTurn\"", "\"trigger\": \"bonusAction\"", "features[2].trigger", "costs none, which is not the trigger bonusAction")]
    [InlineData("\"trigger\": \"ownTurn\",\n      \"ability\": \"ability.vanguard.onslaught\"", "\"trigger\": \"bonusAction\"", "features[2].trigger", "the feature links no ability")]
    [InlineData("\"trigger\": \"techniquePaid\"", "\"trigger\": \"keyedHit\"", "features[3].trigger", "the feature links no ability")]
    [InlineData("\"trigger\": \"techniquePaid\"", "\"trigger\": \"onHit\"", "features[3].trigger", "the feature links no ability")] // a subclass's may
    [InlineData("\"option.vanguard.empower\"]", "\"option.vanguard.empower\"], \"trigger\": \"onHit\"", "features[1].trigger", "names its trigger")]
    [InlineData("\"effectKinds\": [\"heal.recovery\"]", "\"effectKinds\": [\"heal.hp\"]", "features[0].effectKinds[0]", "unknown class effect kind")]
    [InlineData("\"tags\": [\"restDefensiveTool\", \"chassisOnly\"]", "\"tags\": [\"chassisOnly\", \"chassisOnly\"]", "features[0].tags[1]", "appears twice")]
    [InlineData("\"level\": 1, \"pool\": \"pool.second_wind\"", "\"level\": 4, \"pool\": \"pool.second_wind\"", "features[0].level", "the built levels are 1 to 3")]
    [InlineData("\"level\": 1, \"pool\": \"pool.second_wind\"", "\"level\": 1, \"pool\": \"pool.other\"", "features[0].pool", "is not one of the class's pools")]
    [InlineData("\"level\": 1, \"pool\": \"pool.techniques\",", "\"level\": 1,", "features[1].pool", "names the pool they spend")]
    [InlineData("\"level\": 1, \"pool\": \"pool.techniques\",", "\"level\": 1, \"pool\": \"pool.surge\",", "features[1].options[0]", "not the feature's pool")]
    [InlineData("\"option.vanguard.empower\"]", "\"option.vanguard.empower\", \"option.vanguard.cut\"]", "features[1].options[3]", "names no record of classes/options.json")]
    [InlineData("\"option.vanguard.empower\"]", "\"option.vanguard.empower\"], \"effectKinds\": [\"verb.empower\"]", "features[1].effectKinds", "and not both")]
    [InlineData("\"effectKinds\": [\"action.extra\"], ", "", "features[2].effectKinds", "and not both")]
    [InlineData("\"feature.vanguard.momentum\"", "\"feature.vanguard.patch_up\"", "features[3].id", "appears twice")]
    [InlineData("\"feature.vanguard.momentum\"", "\"feature.vanguard.impetus\"", "features[3].id", "there is no name string")] // no name string
    [InlineData("\"feature.vanguard.momentum\"", "\"vanguard.momentum\"", "features[3].id", "does not start with \"feature.\"")]
    [InlineData("\"option.vanguard.empower\"]", "\"option.vanguard.empower\"], \"effectKinds\": []", "features[1].effectKinds", "a feature names what it does")]
    public void Feature_refusals(string from, string to, string field, string says) => RefusedSaying(File, C + field, says, Swap(File, from, to));

    // --- The Hew-use cap (VG 6.4 rule 7) ---

    [Fact]
    public void The_Vanguards_Hew_use_cap_is_two_at_every_built_level() => Assert.Equal([2, 2, 2], Vanguard().HewUseCap.ToArray());

    [Theory]
    [InlineData(",\n   \"hewUseCap\": {\"byLevel\": [2, 2, 2]}", "", "hewUseCap", "has a hewUseCap")]
    [InlineData("\"hewUseCap\": {\"byLevel\": [2, 2, 2]}", "\"hewUseCap\": {\"byLevel\": [2, 2, 3]}", "hewUseCap.byLevel[2]", "holds 2 at level 3")]
    [InlineData("\"hewUseCap\": {\"byLevel\": [2, 2, 2]}", "\"hewUseCap\": {\"byLevel\": [2, 2]}", "hewUseCap.byLevel", "one for each level")]
    [InlineData("\"option.vanguard.hew\", ", "", "hewUseCap", "and only one, has a hewUseCap")]
    public void Hew_use_cap_refusals(string from, string to, string field, string says) => RefusedSaying(File, C + field, says, Swap(File, from, to));

    // CL 7.3: what no subclass of the class may introduce again. Shieldwall is VG 7.1's sixth; its rule is M2-04's.
    [Fact]
    public void The_Vanguards_level_1_mechanics_are_the_five_that_M1_has() =>
        Assert.Equal(["hold_the_line", "momentum", "second_wind_full", "surge", "techniques"], Vanguard().Level1MechanicIds.ToArray());

    [Theory]
    [InlineData("[\"hold_the_line\", \"momentum\", \"second_wind_full\", \"surge\", \"techniques\"]", "[]", "level1MechanicIds", "the list is empty")]
    [InlineData("\"hold_the_line\", \"momentum\"", "\"momentum\", \"momentum\"", "level1MechanicIds[1]", "appears twice")]
    [InlineData("\"hold_the_line\"", "\"holdTheLine\"", "level1MechanicIds[0]", "is not a content id")]
    [InlineData(",\n   \"level1MechanicIds\": [\"hold_the_line\", \"momentum\", \"second_wind_full\", \"surge\", \"techniques\"]", "", "level1MechanicIds", "")]
    public void Mechanic_id_refusals(string from, string to, string field, string says) => RefusedSaying(File, C + field, says, Swap(File, from, to));

    // A feature id names one feature whatever the class, so a second class may not repeat the Vanguard's.
    [Fact]
    public void A_feature_id_of_an_earlier_class_is_refused() =>
        RefusedSaying(
            File,
            "$.classes[1].features[0].id",
            "\"feature.vanguard.patch_up\" is already a feature of \"class.vanguard\"",
            (File, text =>
            {
                int start = text.IndexOf('[', StringComparison.Ordinal) + 1;
                int end = text.LastIndexOf(']');
                string copy = text[start..end].Trim().Replace("\"class.vanguard\"", "\"class.other\"", StringComparison.Ordinal);
                return text[..end].TrimEnd() + ",\n" + copy + "\n" + text[end..];
            }),
            Append("strings/en.json", "{\"key\": \"class.other.name\", \"text\": \"Other\", \"field\": \"name\"}"));

    [Theory]
    [InlineData("{\"level\": 1, \"choice\": \"creationPicks\"},", "", "ladder", "one for each level 1 to 3")]
    [InlineData("\"level\": 2, \"choice\": \"talent\"", "\"level\": 3, \"choice\": \"talent\"", "ladder[1].level", "row 1 is level 2")]
    [InlineData("{\"level\": 1, \"choice\": \"creationPicks\"}", "{\"level\": 1, \"choice\": \"talent\"}", "ladder[0].choice", "has the creation picks")]
    [InlineData("{\"level\": 1, \"choice\": \"creationPicks\"}", "{\"level\": 1, \"choice\": \"creationPicks\", \"options\": [\"talent.a\"]}", "ladder[0].options", "the creation row lists none")]
    [InlineData("\"options\": [\"subclass.vanguard.weaponmaster\"], ", "", "ladder[2].options", "lists its options")]
    [InlineData("\"recommended\": \"talent.vanguard.drive_through\"", "\"recommended\": \"talent.vanguard.other\"", "ladder[1].recommended", "one of the row's options")]
    [InlineData(", \"recommended\": \"subclass.vanguard.weaponmaster\"", "", "ladder[2].recommended", "one of the row's options")]
    [InlineData("\"talent.vanguard.pivot\"", "\"talent.vanguard.turn\"", "ladder[1].options[1]", "names no record of classes/talents.json")]
    [InlineData("[\"subclass.vanguard.weaponmaster\"], \"recommended\": \"subclass.vanguard.weaponmaster\"", "[\"subclass.nobody\"], \"recommended\": \"subclass.nobody\"", "ladder[2].options[0]", "names no record of classes/subclasses.json")]
    [InlineData("\"level\": 3, \"choice\": \"subclass\"", "\"level\": 3, \"choice\": \"talent\"", "ladder[2].choice", "a subclass is chosen at level 3")]
    [InlineData("\"level\": 2, \"choice\": \"talent\"", "\"level\": 2, \"choice\": \"subclass\"", "ladder[1].choice", "a subclass is chosen at level 3")]
    [InlineData("\"options\": [\"subclass.vanguard.weaponmaster\"]", "\"options\": [\"talent.vanguard.pivot\"]", "ladder[2].options[0]", "does not start with \"subclass.\"")]
    [InlineData("{\"level\": 1, \"choice\": \"creationPicks\"}", "{\"level\": 1, \"choice\": \"creationPicks\", \"recommended\": \"talent.a\"}", "ladder[0].recommended", "one of the row's options")]
    public void Ladder_refusals(string from, string to, string field, string says) => RefusedSaying(File, C + field, says, Swap(File, from, to));

    [Theory]
    [InlineData("class.vanguard.name", "id", "there is no name string")]
    [InlineData("feature.vanguard.momentum.text", "features[3].id", "there is no line string")]
    public void A_missing_string_is_refused_at_the_record_that_needs_it(string key, string field, string says) =>
        RefusedSaying(File, C + field, says, Swap("strings/en.json", $"\"{key}\"", $"\"{key}.gone\""));

    [Fact]
    public void The_training_refusals_name_their_rule()
    {
        Assert.Contains("AR 17.1 rule 16", Refused(File, C + "shields", Swap(File, "\"allowed\"", "\"never\"")), StringComparison.Ordinal);
        Assert.Contains("AR 17.1 rule 16", Refused(File, C + "armourTraining", Swap(File, "\"armourTrainingCeiling\": \"heavy\"", "\"armourTrainingCeiling\": \"none\"")), StringComparison.Ordinal);
    }

    // OQ1 (b): the start may be anywhere at or below the ceiling.
    [Theory]
    [InlineData("\"armourTraining\": \"heavy\"", "\"armourTraining\": \"none\"")]
    [InlineData("\"armourTraining\": \"heavy\"", "\"armourTraining\": \"light\"")]
    [InlineData("\"armourTraining\": \"heavy\"", "\"armourTraining\": \"medium\"")]
    [InlineData("\"shields\": true", "\"shields\": false")]
    public void A_class_may_start_below_its_ceiling(string from, string to) =>
        Assert.NotNull(ItemFixtures.RepositoryWith(Swap(File, from, to)).Find<ClassDefinition>("class.vanguard"));

    [Fact]
    public void A_weapon_group_may_be_untrained() =>
        Assert.Equal(
            WeaponTrainingScope.None,
            ItemFixtures.RepositoryWith(Swap(File, "\"martial\": \"all\"", "\"martial\": \"none\"")).Find<ClassDefinition>("class.vanguard")!.MartialWeapons);

    // --- The canonical bytes ---

    [Fact]
    public void Every_field_of_a_class_record_is_in_the_canonical_bytes()
    {
        var c = Vanguard();
        var a = c.SuggestedArray;
        ClassFeature F(Func<ClassFeature, ClassFeature> edit) => edit(c.Features[0]);
        ClassDefinition WithFeature(Func<ClassFeature, ClassFeature> edit) => c with { Features = c.Features.SetItem(0, F(edit)) };
        ClassDefinition WithRow(Func<LadderRow, LadderRow> edit) => c with { Ladder = c.Ladder.SetItem(1, edit(c.Ladder[1])) };
        ClassDefinition[] others =
        [
            c with { Id = "class.other" }, c with { Wave = Wave.M2 }, c with { Complexity = ClassComplexity.Complex }, c with { MainAbility = Ability.Dexterity },
            c with { SuggestedArray = new(9, a.Dexterity, a.Constitution, a.Intelligence, a.Wisdom, a.Presence) },
            c with { SuggestedArray = new(a.Strength, 9, a.Constitution, a.Intelligence, a.Wisdom, a.Presence) },
            c with { SuggestedArray = new(a.Strength, a.Dexterity, 9, a.Intelligence, a.Wisdom, a.Presence) },
            c with { SuggestedArray = new(a.Strength, a.Dexterity, a.Constitution, 9, a.Wisdom, a.Presence) },
            c with { SuggestedArray = new(a.Strength, a.Dexterity, a.Constitution, a.Intelligence, 9, a.Presence) },
            c with { SuggestedArray = new(a.Strength, a.Dexterity, a.Constitution, a.Intelligence, a.Wisdom, 9) },
            c with { HpTier = HpTier.Slight }, c with { TrainedSave = Save.Reflex }, c with { ArmourTrainingCeiling = ArmourTraining.Light },
            c with { ShieldTraining = ShieldTraining.Never }, c with { ArmourTraining = ArmourTraining.Light }, c with { Shields = false },
            c with { SimpleWeapons = WeaponTrainingScope.None }, c with { MartialWeapons = WeaponTrainingScope.None },
            c with { SkillList = [Skill.Lore] }, c with { SkillCount = 1 }, c with { Pools = [] }, c with { Stances = [] },
            c with { CreationPicks = c.CreationPicks with { Skills = [Skill.Lore] } }, c with { CreationPicks = c.CreationPicks with { Stance = "stance.other" } },
            c with { Grants = [c.Grants[0] with { Level = 2 }] }, c with { Grants = [c.Grants[0] with { Abilities = [] }] },
            WithFeature(f => f with { Id = "feature.other" }), WithFeature(f => f with { Level = 2 }), WithFeature(f => f with { Pool = null }),
            WithFeature(f => f with { Tags = [] }), WithFeature(f => f with { EffectKinds = [] }), WithFeature(f => f with { Subject = null }),
            WithFeature(f => f with { Options = ["option.a"] }), WithFeature(f => f with { Ability = null }), WithFeature(f => f with { Trigger = null }),
            WithRow(r => r with { Level = 3 }), WithRow(r => r with { Choice = LadderChoice.Subclass }), WithRow(r => r with { Options = [] }),
            WithRow(r => r with { Recommended = null }), c with { FallbackDamageTypes = [] }, c with { HewUseCap = [] }, c with { HewUseCap = [2, 2, 1] },
            c with { Level1MechanicIds = ["other"] },
        ];

        var digests = others.Select(o => Digest.Of(o)).Append(Digest.Of(c)).ToImmutableArray();
        Assert.Equal(digests.Length, digests.Distinct().Count());
    }

    [Fact]
    public void The_classes_kind_is_a_content_id_kind_not_read_by_generation()
    {
        var kind = Assert.Single(ContentKinds.All, k => k is ClassesKind);
        Assert.Equal(("classes/classes.json", "classes"), (kind.FileName, kind.ArrayName));
        Assert.True(kind.IdsAreContentIds);
        Assert.False(kind.ReadByGeneration);
    }
}
