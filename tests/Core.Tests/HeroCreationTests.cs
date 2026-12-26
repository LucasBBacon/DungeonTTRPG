using System.Collections.Immutable;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>M1-19b Task 5: hero creation (<see cref="HeroCreation"/>; CL 7.4, VG 7.1, 7.14): the defaults, the refusals and the unit built.</summary>
public class HeroCreationTests
{
    private static readonly UnitId Id = new(1);
    private static readonly GridPos At = new(0, 0);
    private static readonly RulesContext R = ClassFixtures.Rules;
    private static readonly HeroInputs Defaults = HeroCreation.Defaults(R, "class.vanguard");

    private static GameState State(Unit unit) => GameState.Create(GridMap.Parse("..."), [unit], 7, hero: unit.Id);

    // The five offered skills, two at a time: 10 pairs.
    private static IEnumerable<ImmutableArray<Skill>> SkillPairs()
    {
        var list = R.FindClass("class.vanguard")!.SkillList;
        for (int i = 0; i < list.Length; i++)
        {
            for (int j = i + 1; j < list.Length; j++)
            {
                yield return [list[i], list[j]];
            }
        }
    }

    // Every distinct arrangement of +3, +2, +1, +1, 0, -1: 6!/2! = 360.
    private static List<Abilities> Arrangements()
    {
        var found = new HashSet<Abilities>();
        void Place(List<int> placed, List<int> left)
        {
            if (left.Count == 0)
            {
                found.Add(new(placed[0], placed[1], placed[2], placed[3], placed[4], placed[5]));
                return;
            }

            for (int i = 0; i < left.Count; i++)
            {
                Place([.. placed, left[i]], [.. left[..i], .. left[(i + 1)..]]);
            }
        }

        Place([], [3, 2, 1, 1, 0, -1]);
        return [.. found];
    }

    [Fact]
    public void The_defaults_are_the_class_records()
    {
        Assert.Equal("class.vanguard", Defaults.ClassId);
        Assert.Equal(new Abilities(3, -1, 2, 0, 1, 1), Defaults.Array);
        Assert.Equal([Skill.Athletics, Skill.Medicine], Defaults.Skills.ToArray());
        Assert.Equal("stance.bar_the_way", Defaults.StanceId);
        Assert.Empty(HeroCreation.Problems(R, Defaults));

        var ex = Assert.Throws<ArgumentException>(() => HeroCreation.Defaults(R, "class.nobody"));
        Assert.Contains("\"class.nobody\" names no class record.", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_default_Vanguard_is_built_from_its_class_record()
    {
        var hero = HeroCreation.Build(R, Defaults, new UnitId(4), new GridPos(2, 0));

        Assert.Equal((new UnitId(4), new GridPos(2, 0), Faction.Party), (hero.Id, hero.Pos, hero.Faction));
        Assert.Equal((1, new Abilities(3, -1, 2, 0, 1, 1)), (hero.Stats.Level, hero.Stats.Abilities));
        Assert.Equal((Ability.Strength, Save.Fortitude, HpTier.Sturdy, 0), (hero.Stats.MainAbility, hero.Stats.TrainedSave, hero.Stats.HpTier, hero.Stats.TableHp));
        Assert.Equal([Skill.Athletics, Skill.Medicine], hero.Stats.TrainedSkills.ToArray());
        Assert.Equal(21, hero.Hp);
        Assert.Equal("class.vanguard", hero.Class!.Id);
        Assert.Equal(["stance.bar_the_way"], hero.Class.Stances.ToArray());
        Assert.Empty(hero.Boons);
        Assert.Empty(hero.Spent);
        Assert.Empty(hero.Reactions);
        Assert.Equal(hero.Id, State(hero).Hero);

        // The whole unit, by its save, so nothing of the state its HP is read on stays on it.
        var byHand = new Unit(
            new UnitId(4), new GridPos(2, 0), Faction.Party, [],
            new UnitStats(1, new Abilities(3, -1, 2, 0, 1, 1), Ability.Strength, Save.Fortitude, [Skill.Athletics, Skill.Medicine], HpTier.Sturdy, 0), 21)
        {
            Abilities = R.FindClass("class.vanguard")!.Grants[0].Abilities,
            Class = new UnitClass("class.vanguard", ["stance.bar_the_way"]),
        };
        Assert.Equal(Snapshot.Save(State(byHand)), Snapshot.Save(State(hero)));
    }

    /// <summary>The chassis and the grants are the class's own: a second class, since only the Vanguard ships.</summary>
    [Fact]
    public void A_hero_of_another_class_takes_that_classes_chassis_and_grants()
    {
        var rules = RulesContext.Create(ItemFixtures.RepositoryWith(ClassFixtures.OtherClass()));
        var hero = HeroCreation.Build(rules, HeroCreation.Defaults(rules, ClassFixtures.OtherId), Id, At);

        Assert.Equal((Ability.Dexterity, Save.Reflex, HpTier.Sound, 19), (hero.Stats.MainAbility, hero.Stats.TrainedSave, hero.Stats.HpTier, hero.Hp));
        Assert.Equal(new Abilities(-1, 3, 1, 0, 2, 1), hero.Stats.Abilities);
        Assert.Equal([Skill.Stealth, Skill.Perception], hero.Stats.TrainedSkills.ToArray());
        Assert.Equal(["act.dash", "act.dodge"], hero.Abilities.ToArray());
        Assert.Equal(ClassFixtures.OtherId, hero.Class!.Id);
    }

    [Fact]
    public void The_stance_picked_is_the_stance_learned()
    {
        var rules = RulesContext.Create(ItemFixtures.RepositoryWith(
            ClassRecordKit.Append(StancesKind.File, "{\"id\": \"stance.other\", \"wave\": \"M1\", \"effectKinds\": [\"movement.remainingZero\"], \"subject\": \"mover\", \"trigger\": \"keyedHit\", \"keyedTriggers\": []}"),
            ClassRecordKit.Append("strings/en.json", "{\"key\": \"stance.other.name\", \"text\": \"Other\", \"field\": \"name\"}", "{\"key\": \"stance.other.text\", \"text\": \"Other.\", \"field\": \"line\"}"),
            ClassRecordKit.Swap(ClassesKind.File, "\"stances\": [\"stance.bar_the_way\"]", "\"stances\": [\"stance.bar_the_way\", \"stance.other\"]")));
        var inputs = HeroCreation.Defaults(rules, "class.vanguard") with { StanceId = "stance.other" };

        Assert.Empty(HeroCreation.Problems(rules, inputs));
        Assert.Equal(["stance.other"], HeroCreation.Build(rules, inputs, Id, At).Class!.Stances.ToArray());
    }

    /// <summary>The five class abilities, the 13 universal and skill actions and the opportunity attack, whatever the skill picks.</summary>
    [Fact]
    public void A_created_Vanguard_holds_exactly_its_class_grants()
    {
        string[] grants =
        [
            "ability.vanguard.empower", "ability.vanguard.hew", "ability.vanguard.onslaught", "ability.vanguard.patch_up",
            "ability.vanguard.press", "act.attack", "act.dash", "act.disengage", "act.dodge", "act.drop_prone", "act.frighten",
            "act.grapple", "act.hide", "act.offhand", "act.rally", "act.search", "act.shove", "act.shove_prone", "react.opportunity",
        ];
        Assert.All(SkillPairs(), pair => Assert.Equal(grants, HeroCreation.Build(R, Defaults with { Skills = pair }, Id, At).Abilities.ToArray()));
    }

    /// <summary>A hero's array is any arrangement of the spread; nothing ties it to the class's suggested one (M1-19a's carry).</summary>
    [Fact]
    public void Every_arrangement_of_the_spread_and_every_skill_pair_builds()
    {
        var arrays = Arrangements();
        var pairs = SkillPairs().ToArray();
        Assert.Equal((360, 10), (arrays.Count, pairs.Length));
        Assert.Contains(arrays, a => a.Strength == -1); // the main ability need not hold the best score
        foreach (var array in arrays)
        {
            foreach (var pair in pairs)
            {
                var hero = HeroCreation.Build(R, Defaults with { Array = array, Skills = pair }, Id, At);
                Assert.Equal((array, 19 + array.Constitution), (hero.Stats.Abilities, hero.Hp));
                Assert.Equal(pair.Order().ToArray(), hero.Stats.TrainedSkills.ToArray());
                Assert.NotNull(State(hero));
            }
        }
    }

    public static TheoryData<HeroInputs, CreationProblemKind, string, string> Refusals() => new()
    {
        { Defaults with { ClassId = "class.nobody", StanceId = "stance.nothing" }, CreationProblemKind.UnknownClass, "classId", "\"class.nobody\" names no class record." },
        {
            Defaults with { Array = new(3, 3, 1, 1, 0, -1) }, CreationProblemKind.ArrayNotTheSpread, "array",
            "The array (+3, +3, +1, +1, 0, -1) is not an arrangement of the class's (+3, -1, +2, 0, +1, +1)."
        },
        {
            Defaults with { Array = new(4, 1, 1, 1, 0, -1) }, CreationProblemKind.ArrayNotTheSpread, "array",
            "The array (+4, +1, +1, +1, 0, -1) is not an arrangement of the class's (+3, -1, +2, 0, +1, +1)."
        },
        { Defaults with { Skills = [Skill.Athletics, (Skill)99] }, CreationProblemKind.SkillUndefined, "skills", "99 is not a skill." },
        { Defaults with { Skills = [Skill.Athletics] }, CreationProblemKind.SkillCount, "skills", "Skills picked: 1; the class trains 2." },
        { Defaults with { Skills = [] }, CreationProblemKind.SkillCount, "skills", "Skills picked: 0; the class trains 2." },
        {
            Defaults with { Skills = [Skill.Athletics, Skill.Medicine, Skill.Lore] }, CreationProblemKind.SkillCount, "skills",
            "Skills picked: 3; the class trains 2."
        },
        { Defaults with { Skills = [Skill.Athletics, Skill.Stealth] }, CreationProblemKind.SkillNotOffered, "skills", "Stealth is not one of the class's skills." },
        { Defaults with { Skills = [Skill.Lore, Skill.Lore] }, CreationProblemKind.SkillRepeated, "skills", "Lore is picked more than once." },
        { Defaults with { StanceId = "stance.nothing" }, CreationProblemKind.UnknownStance, "stanceId", "\"stance.nothing\" names no stance record." },
    };

    [Theory]
    [MemberData(nameof(Refusals))]
    public void An_illegal_input_is_refused_alone(HeroInputs inputs, CreationProblemKind kind, string field, string text) =>
        Assert.Equal(new CreationProblem(kind, field, text), Assert.Single(HeroCreation.Problems(R, inputs)));

    // The Vanguard lists every stance shipped, so a stance it does not list needs a second one.
    [Fact]
    public void A_stance_the_class_does_not_offer_is_refused()
    {
        var rules = RulesContext.Create(ItemFixtures.RepositoryWith(
            ClassRecordKit.Append(StancesKind.File, "{\"id\": \"stance.other\", \"wave\": \"M1\", \"effectKinds\": [\"movement.remainingZero\"], \"subject\": \"mover\", \"trigger\": \"keyedHit\", \"keyedTriggers\": []}"),
            ClassRecordKit.Append("strings/en.json", "{\"key\": \"stance.other.name\", \"text\": \"Other\", \"field\": \"name\"}", "{\"key\": \"stance.other.text\", \"text\": \"Other.\", \"field\": \"line\"}")));

        Assert.Equal(
            new CreationProblem(CreationProblemKind.StanceNotOffered, "stanceId", "\"stance.other\" is not one of the class's stances."),
            Assert.Single(HeroCreation.Problems(rules, Defaults with { StanceId = "stance.other" })));
    }

    [Fact]
    public void Every_problem_is_reported_in_order_and_Build_throws_with_them_all()
    {
        var inputs = new HeroInputs("class.vanguard", new(0, 0, 0, 0, 0, 0), [Skill.Stealth, Skill.Stealth, (Skill)99], "stance.nothing");
        var problems = HeroCreation.Problems(R, inputs);

        Assert.Equal(
            [
                CreationProblemKind.ArrayNotTheSpread, CreationProblemKind.SkillUndefined, CreationProblemKind.SkillCount,
                CreationProblemKind.SkillNotOffered, CreationProblemKind.SkillNotOffered, CreationProblemKind.SkillRepeated,
                CreationProblemKind.UnknownStance,
            ],
            problems.Select(p => p.Kind));

        var ex = Assert.Throws<ArgumentException>(() => HeroCreation.Build(R, inputs, Id, At));
        Assert.StartsWith("The hero cannot be created: " + string.Join(" ", problems.Select(p => p.Text)), ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Missing_inputs_are_a_callers_mistake()
    {
        Assert.Throws<ArgumentException>(() => HeroCreation.Problems(R, Defaults with { ClassId = null! }));
        Assert.Throws<ArgumentException>(() => HeroCreation.Problems(R, Defaults with { StanceId = null! }));
        Assert.Throws<ArgumentException>(() => HeroCreation.Problems(R, Defaults with { Skills = default }));
    }

    [Fact]
    public void Skills_in_either_order_build_the_same_unit()
    {
        string Save(params Skill[] skills) => Snapshot.Save(State(HeroCreation.Build(R, Defaults with { Skills = [.. skills] }, Id, At)));
        Assert.Equal(Save(Skill.Athletics, Skill.Perception), Save(Skill.Perception, Skill.Athletics));
    }

    /// <summary>The square asked for is the only difference it makes: the state the HP is read on never leaks out.</summary>
    [Fact]
    public void Two_builds_differ_only_in_what_was_asked()
    {
        var here = HeroCreation.Build(R, Defaults, Id, At);
        var there = HeroCreation.Build(R, Defaults, Id, new GridPos(2, 0));
        Assert.Equal(Snapshot.Save(State(here with { Pos = there.Pos })), Snapshot.Save(State(there)));
    }

    private static readonly string[] FirstFeatures =
        ["feature.vanguard.patch_up", "feature.vanguard.techniques", "feature.vanguard.onslaught", "feature.vanguard.momentum"];

    private static void AssertLine(LadderLine line, int level, string[] features, LadderChoice choice, string[] options, string recommended)
    {
        Assert.Equal((level, choice, recommended), (line.Level, line.Choice, line.Recommended));
        Assert.Equal(features, line.Features.ToArray());
        Assert.Equal(options, line.Options.ToArray());
    }

    [Fact]
    public void The_ladder_lists_levels_one_to_three()
    {
        var ladder = HeroCreation.Ladder(R, "class.vanguard");

        Assert.Equal(ClassLevels.Built, ladder.Length);
        AssertLine(ladder[0], 1, FirstFeatures, LadderChoice.CreationPicks, ["stance.bar_the_way"], "stance.bar_the_way");
        AssertLine(
            ladder[1], 2, [], LadderChoice.Talent,
            ["talent.vanguard.drive_through", "talent.vanguard.pivot", "talent.vanguard.grim_resolve"], "talent.vanguard.drive_through");
        AssertLine(ladder[2], 3, [], LadderChoice.Subclass, ["subclass.vanguard.weaponmaster"], "subclass.vanguard.weaponmaster");
    }

    [Fact]
    public void A_feature_that_arrives_later_is_listed_at_its_level()
    {
        var rules = RulesContext.Create(ItemFixtures.RepositoryWith(ClassRecordKit.Swap(
            ClassesKind.File, "\"feature.vanguard.momentum\", \"level\": 1", "\"feature.vanguard.momentum\", \"level\": 2")));
        var ladder = HeroCreation.Ladder(rules, "class.vanguard");

        Assert.Equal(FirstFeatures[..3], ladder[0].Features.ToArray());
        Assert.Equal(["feature.vanguard.momentum"], ladder[1].Features.ToArray());
    }

    /// <summary>The class shown at creation has a line for all it lists, and a subclass its preview.</summary>
    [Fact]
    public void Every_ladder_id_has_a_name_string_and_a_subclass_a_preview_line()
    {
        var strings = ItemFixtures.Repository().All<StringEntry>().Select(s => s.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var line in HeroCreation.Ladder(R, "class.vanguard"))
        {
            Assert.All(line.Features.Concat(line.Options), id => Assert.Contains(id + ".name", strings));
            Assert.All(line.Options.Where(_ => line.Choice == LadderChoice.Subclass), id => Assert.Contains(id + ".preview", strings));
        }
    }

    [Fact]
    public void The_ladder_of_an_unknown_class_throws() =>
        Assert.Throws<ArgumentException>(() => HeroCreation.Ladder(R, "class.nobody"));
}
