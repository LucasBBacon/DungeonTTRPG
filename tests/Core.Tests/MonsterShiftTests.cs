using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Core.MonsterModel;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;

namespace Dungeon.Core.Tests;

/// <summary>M1-22a Task 6: what a monster record gives at each level of its shift (ENM 5.2, 5.4, 7.3, 13.3).</summary>
public class MonsterShiftTests
{
    private const string File = MonstersKind.File;
    private const string PoacherLevel = "\"id\": \"monster.poacher\", \"nativeLevel\": 2, \"levelShift\": [-2, 0]";
    private const string HuntsmanLevel = "\"id\": \"monster.huntsman\", \"nativeLevel\": 1, \"levelShift\": [0, 1]";

    private static readonly RulesContext Rules = RulesContext.Create(ItemFixtures.Repository());

    private static MonsterNumbers At(string id, int level, params (string File, Func<string, string> Edit)[] edits)
    {
        var rules = edits.Length == 0 ? Rules : RulesContext.Create(ItemFixtures.RepositoryWith(edits));
        return Monsters.At(rules, rules.FindMonster("monster." + id)!, level);
    }

    /// <summary>
    /// Each legal level of each record: its HP, and its first attack's die and flat. The Mastiff's die grows at level 2 (ENM 7.3
    /// as changed by M1-22a): at d4 its 5.5 a hit would be under the row's band. The sling's largest die, and the minion's size
    /// less, keep the others at d4.
    /// </summary>
    [Theory]
    [InlineData("kennel_mastiff", 0, 10, 4, 2)]
    [InlineData("kennel_mastiff", 1, 14, 4, 3)]
    [InlineData("kennel_mastiff", 2, 17, 6, 3)]
    [InlineData("huntsman", 1, 12, 4, 2)]
    [InlineData("huntsman", 2, 15, 6, 2)]
    [InlineData("poacher", 0, 6, 4, 1)]
    [InlineData("poacher", 1, 8, 4, 2)]
    [InlineData("poacher", 2, 11, 4, 3)]
    [InlineData("whelp", 0, 1, 4, 0)]
    [InlineData("whelp", 1, 1, 4, 0)]
    [InlineData("whelp", 2, 1, 4, 0)]
    public void The_numbers_of_each_legal_level(string id, int level, int hp, int die, int flat)
    {
        var n = At(id, level);
        Assert.Equal((level, hp, HpTier.Table), (n.Stats.Level, n.Stats.TableHp, n.Stats.HpTier));
        Assert.Equal((die, flat), (n.Attacks[0].DieSides, n.Attacks[0].Flat));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 2)]
    [InlineData(2, 3)]
    public void The_Poachers_knife_keeps_the_slings_numbers(int level, int flat) =>
        Assert.Equal<MonsterAttackNumbers>([new("atk.poacher_sling", 4, flat), new("atk.poacher_knife", 4, flat)], At("poacher", level).Attacks);

    [Fact]
    public void The_stat_block_is_the_records()
    {
        var s = At("huntsman", 1).Stats;
        Assert.Equal((new Abilities(2, 1, 0, 0, 0, 0), Ability.Strength, Save.Will), (s.Abilities, s.MainAbility, s.TrainedSave));
        Assert.Equal<Skill>([Skill.Athletics, Skill.Perception], s.TrainedSkills);
        Assert.Equal(Ability.Constitution, At("kennel_mastiff", 2).Stats.MainAbility);
    }

    /// <summary>ENM 5.3: the spread's step at level 3 moves the main and the secondary ability, and no other.</summary>
    [Fact]
    public void The_main_and_the_secondary_ability_follow_the_spread()
    {
        var wide = Swap(File, PoacherLevel, "\"id\": \"monster.poacher\", \"nativeLevel\": 2, \"levelShift\": [-2, 2]");
        Assert.Equal(new Abilities(0, 2, 0, 0, 1, 0), At("poacher", 2, wide).Stats.Abilities);
        Assert.Equal(new Abilities(0, 3, 0, 0, 2, 0), At("poacher", 3, wide).Stats.Abilities);
        Assert.Equal((13, 4), (At("poacher", 3, wide).Stats.TableHp, At("poacher", 3, wide).Attacks[0].Flat));
        Assert.Equal((16, 4), (At("poacher", 4, wide).Stats.TableHp, At("poacher", 4, wide).Attacks[0].Flat));
        Assert.Equal((13, 14), (At("poacher", 2, wide).Guile, At("poacher", 3, wide).Guile)); // Wisdom is the secondary ability: 1, then 2
    }

    /// <summary>A record that stands off the spread keeps its distance from it: a secondary of 2 at level 2 is 3 at level 3.</summary>
    [Fact]
    public void A_shift_keeps_the_records_difference_from_the_spread() =>
        Assert.Equal(
            new Abilities(0, 3, 0, 0, 3, 0),
            At(
                "poacher", 3,
                Swap(File, PoacherLevel, "\"id\": \"monster.poacher\", \"nativeLevel\": 2, \"levelShift\": [-2, 2]"),
                Swap(File, "{\"dexterity\": 2, \"wisdom\": 1}", "{\"dexterity\": 2, \"wisdom\": 2}")).Stats.Abilities);

    /// <summary>Each of the two moves by its own column, also where the table steps one of them and not the other.</summary>
    [Fact]
    public void The_main_and_the_secondary_ability_each_follow_their_own_column()
    {
        // At level 0 the secondary ability alone is 1 lower; at level 3 the main one alone is 1 higher.
        var zero = Swap(MonsterTuningKind.File, "\"damageTenths\": 35, \"main\": 2, \"secondary\": 1", "\"damageTenths\": 35, \"main\": 2, \"secondary\": 0");
        var three = Swap(MonsterTuningKind.File, "\"damageTenths\": 75, \"main\": 3, \"secondary\": 2", "\"damageTenths\": 75, \"main\": 3, \"secondary\": 1");
        Assert.Equal(new Abilities(0, 0, 2, 0, 0, 0), At("kennel_mastiff", 0, zero).Stats.Abilities);
        var wide = Swap(File, PoacherLevel, "\"id\": \"monster.poacher\", \"nativeLevel\": 2, \"levelShift\": [-2, 2]");
        Assert.Equal(new Abilities(0, 3, 0, 0, 1, 0), At("poacher", 3, wide, three).Stats.Abilities);
    }

    /// <summary>W 17.1: the warhammer's d10 needs the free hand, so the shield holds the Huntsman's die at d8.</summary>
    [Fact]
    public void A_shield_keeps_a_versatile_weapon_to_its_one_handed_die()
    {
        var seven = Swap(File, HuntsmanLevel, "\"id\": \"monster.huntsman\", \"nativeLevel\": 7, \"levelShift\": [0, 1]");
        Assert.Equal(8, At("huntsman", 7, seven).Attacks[0].DieSides);
        Assert.Equal(10, At("huntsman", 7, seven, Swap(File, "\"offHand\": \"item.shield.shield\", ", "")).Attacks[0].DieSides);
    }

    /// <summary>Each attack is made with its own weapon: at level 5 the row's d8 is the longsword's, and the sling stays at d4.</summary>
    [Fact]
    public void Each_attack_rolls_the_die_of_its_own_weapon()
    {
        var five = Swap(File, PoacherLevel, "\"id\": \"monster.poacher\", \"nativeLevel\": 5, \"levelShift\": [-2, 0]");
        var n = At("poacher", 5, five, Swap(File, "\"item.weapon.dagger\"", "\"item.weapon.longsword\""));
        Assert.Equal([4, 8], n.Attacks.Select(a => a.DieSides));
    }

    /// <summary>ENM 7.1: a minion rolls one size smaller, with a weapon too.</summary>
    [Fact]
    public void An_armed_minion_rolls_a_size_less()
    {
        var four = Swap(File, HuntsmanLevel + ", \"role\": \"soldier\", \"rank\": \"standard\"", "\"id\": \"monster.huntsman\", \"nativeLevel\": 4, \"levelShift\": [0, 1], \"role\": \"soldier\", \"rank\": \"minion\"");
        Assert.Equal(6, At("huntsman", 4, four, Swap(File, "\"hp\": 12", "\"hp\": 1")).Attacks[0].DieSides);
    }

    // --- Guile ---

    [Theory]
    [InlineData("kennel_mastiff", 0, 10)]
    [InlineData("kennel_mastiff", 2, 10)]
    [InlineData("huntsman", 1, 12)]
    [InlineData("poacher", 2, 13)]
    [InlineData("whelp", 1, 10)]
    public void Guile_is_10_and_Wisdom_and_proficiency_and_the_role(string id, int level, int guile) => Assert.Equal(guile, At(id, level).Guile);

    // ENM 13.3's example: a level 5 soldier with Wisdom 0.
    [Fact]
    public void Guile_grows_with_proficiency() =>
        Assert.Equal(13, At("huntsman", 5, Swap(File, HuntsmanLevel, "\"id\": \"monster.huntsman\", \"nativeLevel\": 5, \"levelShift\": [0, 1]")).Guile);

    /// <summary>
    /// ENM 7.3: proficiency comes from the new level. A Huntsman written at level 4 has +2 there, and +3 at level 5.
    /// </summary>
    [Theory]
    [InlineData(4, 12)]
    [InlineData(5, 13)]
    public void Guile_takes_the_proficiency_of_the_new_level(int level, int guile) =>
        Assert.Equal(guile, At("huntsman", level, Swap(File, HuntsmanLevel, "\"id\": \"monster.huntsman\", \"nativeLevel\": 4, \"levelShift\": [0, 1]")).Guile);

    [Fact]
    public void A_minion_has_the_minions_guile_whatever_its_role() =>
        Assert.Equal(10, At("whelp", 1, Swap(File, "\"role\": \"swarmer\"", "\"role\": \"soldier\"")).Guile);

    // --- The tint ---

    [Theory]
    [InlineData(0, LevelTint.Weaker, "weaker than usual")]
    [InlineData(1, LevelTint.None, null)]
    [InlineData(2, LevelTint.Stronger, "stronger than usual")]
    public void The_tint_says_which_way_the_level_moved(int level, LevelTint tint, string? tooltip)
    {
        Assert.Equal(tint, At("whelp", level).Tint);
        string? key = Monsters.TooltipKey(tint);
        Assert.Equal(tooltip, key is null ? null : ItemFixtures.Repository().Find<StringEntry>(key)!.Text);
    }

    // --- Refusals ---

    /// <summary>AR 12.3: at level 0 the Huntsman's AC leaves the band, so its shift starts at its native level.</summary>
    [Theory]
    [InlineData("huntsman", 0)]
    [InlineData("huntsman", 3)]
    [InlineData("poacher", 3)]
    [InlineData("whelp", -1)]
    public void A_level_outside_the_shift_throws(string id, int level) => Assert.Throws<ArgumentOutOfRangeException>(() => At(id, level));

    [Fact]
    public void Rules_without_the_tuning_throw() =>
        Assert.Throws<InvalidOperationException>(() => Monsters.At(RulesContext.Empty, Rules.FindMonster("monster.whelp")!, 1));

    private static readonly MonsterDefinition Huntsman = Rules.FindMonster("monster.huntsman")!;

    /// <summary>
    /// A record built in code skips the loader. A level of its shift that is no level, 0 to 12, is refused as one outside it.
    /// </summary>
    [Theory]
    [InlineData(12, 13, "met at levels 11 to 12.")]
    [InlineData(0, -1, "met at levels 0 to 1.")]
    public void A_level_of_the_shift_that_is_no_level_throws(int native, int level, string says)
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(
            () => Monsters.At(Rules, Huntsman with { NativeLevel = native, ShiftMin = -1 }, level));
        Assert.Equal("level", ex.ParamName);
        Assert.Contains("\"monster.huntsman\" is " + says, ex.Message, StringComparison.Ordinal);
    }

    public static TheoryData<string, MonsterDefinition, int> NotLoadable => new()
    {
        { "the native level -1 is not 0 to 12", Huntsman with { NativeLevel = -1 }, 0 },
        { "the native level 13 is not 0 to 12", Huntsman with { NativeLevel = 13, ShiftMin = -1 }, 12 },
        { "no attacks", Huntsman with { Attacks = default }, 1 },
        { "no mainHand weapon", Huntsman with { Loadout = null }, 1 },
        { "no spare weapon", Huntsman with { Attacks = [Huntsman.Attacks[0] with { Item = MonsterWeapon.Spare }] }, 1 },
        { "no mainHand weapon", Huntsman with { Loadout = Huntsman.Loadout! with { MainHand = "item.weapon.nothing" } }, 1 },
        { "no mainHand weapon", Huntsman with { Loadout = Huntsman.Loadout! with { MainHand = "item.shield.shield" } }, 1 },
    };

    /// <summary>
    /// What else the loader would have refused is refused by the monster's name, and never as a null or an index.
    /// </summary>
    [Theory]
    [MemberData(nameof(NotLoadable))]
    public void A_record_that_the_loader_would_refuse_throws_by_name(string says, MonsterDefinition monster, int level)
    {
        var ex = Assert.Throws<ArgumentException>(() => Monsters.At(Rules, monster, level));
        Assert.Equal("monster", ex.ParamName);
        Assert.Contains("\"monster.huntsman\"", ex.Message, StringComparison.Ordinal);
        Assert.Contains(says, ex.Message, StringComparison.Ordinal);
    }

    /// <summary>The loader looks at every level of the shift, not at the native one alone.</summary>
    [Theory]
    [InlineData("\"levelShift\": [-2, 0]", "\"levelShift\": [-2, 2]", "{\"dexterity\": 2, \"wisdom\": 1}", "{\"dexterity\": 5, \"wisdom\": 1}", "abilities.dexterity", "at level 3 the ability is 6")]
    [InlineData("\"levelShift\": [-2, 0]", "\"levelShift\": [-2, 2]", "{\"dexterity\": 2, \"wisdom\": 1}", "{\"dexterity\": 2, \"wisdom\": 5}", "abilities.wisdom", "at level 3 the ability is 6")]
    [InlineData("\"nativeLevel\": 2, \"levelShift\": [-2, 0]", "\"nativeLevel\": 3, \"levelShift\": [-2, 0]", "{\"dexterity\": 2, \"wisdom\": 1}", "{\"dexterity\": 2, \"wisdom\": -3}", "abilities.wisdom", "at level 1 the ability is -4")]
    [InlineData("\"nativeLevel\": 2, \"levelShift\": [-2, 0]", "\"nativeLevel\": 3, \"levelShift\": [-2, 0]", "{\"dexterity\": 2, \"wisdom\": 1}", "{\"dexterity\": -3, \"wisdom\": 1}", "abilities.dexterity", "at level 1 the ability is -4")]
    [InlineData("\"nativeLevel\": 2, \"levelShift\": [-2, 0]", "\"nativeLevel\": 2, \"levelShift\": [-1, 0]", "\"hp\": 11", "\"hp\": 1", "hp", "at level 1 the HP is 0")]
    public void A_record_that_a_legal_level_breaks_is_refused(string from, string to, string from2, string to2, string field, string says) =>
        RefusedSaying(File, "$.monsters[2]." + field, says, Swap(File, from, to), Swap(File, from2, to2));
}
