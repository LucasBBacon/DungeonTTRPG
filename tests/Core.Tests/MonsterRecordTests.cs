using Dungeon.Core.Canonical;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.MonsterModel;
using Dungeon.Core.Stats;
using Dungeon.Core.Validation;
using Dungeon.Core.Validation.Checks;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;

namespace Dungeon.Core.Tests;

/// <summary>M1-22a Task 3: the monster records (<c>monsters/monsters.json</c>; ENM 5.1, 19.1): what they hold, and what the file refuses.</summary>
public class MonsterRecordTests
{
    private const string File = MonstersKind.File;
    private const string Strings = "strings/en.json";

    private static MonsterDefinition Monster(string id) => ItemFixtures.Repository().Find<MonsterDefinition>(id)!;

    // --- The four records ---

    [Fact]
    public void The_Kennel_Wood_has_four_monsters() =>
        Assert.Equal(
            ["monster.huntsman", "monster.kennel_mastiff", "monster.poacher", "monster.whelp"],
            ItemFixtures.Repository().All<MonsterDefinition>().Select(m => m.Id));

    [Fact]
    public void The_Kennel_Mastiff()
    {
        var m = Monster("monster.kennel_mastiff");
        Assert.Equal((1, -1, 1, MonsterRole.Brute, UnitRank.Standard), (m.NativeLevel, m.ShiftMin, m.ShiftMax, m.Role, m.Rank));
        Assert.Equal(
            (new Abilities(1, 0, 2, 0, 0, 0), Ability.Constitution, Ability.Strength, SpreadSlot.Other), (m.Abilities, m.Main, m.Secondary, m.DexSlot));
        Assert.Equal((14, Save.Reflex, 6, UnitSize.Medium), (m.Hp, m.TrainedSave, m.Speed, m.Size));
        Assert.Equal<Skill>([Skill.Athletics, Skill.Perception], m.Skills);
        Assert.Equal((-2, null), (m.NaturalArmour, m.Loadout));
        Assert.Equal<MonsterAttack>([new("natural.claw", 3, null, new NaturalAttack(DamageType.Slashing, 1))], m.Attacks);
        Assert.Equal<string>(["natural.claw", "act.shove", "act.shove_prone"], m.AtWills);
        Assert.Null(m.Reaction);
        Assert.Equal((MonsterBehaviour.Charger, MonsterMorale.Skittish, "hound"), (m.Behaviour, m.Morale, m.Family));
    }

    [Fact]
    public void The_Huntsman()
    {
        var m = Monster("monster.huntsman");
        Assert.Equal((1, 0, 1, MonsterRole.Soldier, UnitRank.Standard), (m.NativeLevel, m.ShiftMin, m.ShiftMax, m.Role, m.Rank));
        Assert.Equal(
            (new Abilities(2, 1, 0, 0, 0, 0), Ability.Strength, Ability.Dexterity, SpreadSlot.Secondary), (m.Abilities, m.Main, m.Secondary, m.DexSlot));
        Assert.Equal((12, Save.Will, 6, UnitSize.Medium), (m.Hp, m.TrainedSave, m.Speed, m.Size));
        Assert.Equal<Skill>([Skill.Athletics, Skill.Perception], m.Skills);
        Assert.Null(m.NaturalArmour);
        Assert.Equal(new MonsterLoadout("item.weapon.warhammer", "item.shield.shield", null, "item.armour.chain_shirt"), m.Loadout);
        Assert.Equal<MonsterAttack>([new("atk.huntsman_maul", 2, MonsterWeapon.MainHand, null)], m.Attacks);
        Assert.Equal<string>(["atk.huntsman_maul", "act.shove", "act.shove_prone"], m.AtWills);
        Assert.Equal("react.interpose", m.Reaction);
        Assert.Equal((MonsterBehaviour.Holder, MonsterMorale.Normal, null), (m.Behaviour, m.Morale, m.Family));
    }

    [Fact]
    public void The_Poacher()
    {
        var m = Monster("monster.poacher");
        Assert.Equal((2, -2, 0, MonsterRole.Marksman, UnitRank.Standard), (m.NativeLevel, m.ShiftMin, m.ShiftMax, m.Role, m.Rank));
        Assert.Equal(
            (new Abilities(0, 2, 0, 0, 1, 0), Ability.Dexterity, Ability.Wisdom, SpreadSlot.Main), (m.Abilities, m.Main, m.Secondary, m.DexSlot));
        Assert.Equal((11, Save.Reflex, 6, UnitSize.Medium), (m.Hp, m.TrainedSave, m.Speed, m.Size));
        Assert.Equal<Skill>([Skill.Perception], m.Skills);
        Assert.Null(m.NaturalArmour); // and no armour in the loadout: unarmoured
        Assert.Equal(new MonsterLoadout("item.weapon.sling", null, "item.weapon.dagger", null), m.Loadout);
        Assert.Equal<MonsterAttack>(
            [new("atk.poacher_sling", 3, MonsterWeapon.MainHand, null), new("atk.poacher_knife", 3, MonsterWeapon.Spare, null)], m.Attacks);
        Assert.Equal<string>(["atk.poacher_sling", "atk.poacher_knife"], m.AtWills);
        Assert.Null(m.Reaction);
        Assert.Equal((MonsterBehaviour.Kiter, MonsterMorale.Normal, null), (m.Behaviour, m.Morale, m.Family));
    }

    [Fact]
    public void The_Whelp()
    {
        var m = Monster("monster.whelp");
        Assert.Equal((1, -1, 1, MonsterRole.Swarmer, UnitRank.Minion), (m.NativeLevel, m.ShiftMin, m.ShiftMax, m.Role, m.Rank));
        Assert.Equal(
            (new Abilities(2, 1, 0, 0, 0, 0), Ability.Strength, Ability.Dexterity, SpreadSlot.Secondary), (m.Abilities, m.Main, m.Secondary, m.DexSlot));
        Assert.Equal((1, Save.Reflex, 6, UnitSize.Small), (m.Hp, m.TrainedSave, m.Speed, m.Size));
        Assert.Empty(m.Skills);
        Assert.Equal((-1, null), (m.NaturalArmour, m.Loadout));
        Assert.Equal<MonsterAttack>([new("natural.bite", 0, null, new NaturalAttack(DamageType.Piercing, 1))], m.Attacks);
        Assert.Equal<string>(["natural.bite"], m.AtWills);
        Assert.Null(m.Reaction);
        Assert.Equal((MonsterBehaviour.Mob, MonsterMorale.Skittish, "hound"), (m.Behaviour, m.Morale, m.Family));
    }

    [Fact]
    public void Each_is_of_the_Kennel_Wood() =>
        Assert.All(ItemFixtures.Repository().All<MonsterDefinition>(), m => Assert.Equal<string>(["theme.kennel_wood"], m.Themes));

    // --- Names ---

    [Fact]
    public void The_kind_names_its_records()
    {
        var names = ((INamedRecordSource)ContentKinds.All.Single(k => k is MonstersKind)).NamedRecords(ItemFixtures.Repository());
        Assert.Equal(["Huntsman", "Kennel Mastiff", "Poacher", "Whelp"], names.Select(n => n.DisplayName));
        Assert.All(names, n => Assert.Equal(("enemy type", false), (n.Category, n.Internal)));
        Assert.Equal((File, "$.monsters[1].id", "monster.kennel_mastiff.name"), (names[1].File, names[1].Field, names[1].DisplayKey));
    }

    [Fact]
    public void Each_name_is_the_name_lists_enemy_type()
    {
        var set = ItemFixtures.Repository();
        Assert.All(
            set.All<MonsterDefinition>(),
            m => Assert.Contains(set.All<NameListRecord>(), r => r.Name == set.Find<StringEntry>(m.Id + ".name")!.Text && r.Category == "enemy type"));
    }

    [Fact]
    public void A_retired_enemy_name_on_a_monster_fails_V24()
    {
        Assert.Contains(File, new NameRegistryCheck().Reads);
        var failure = Assert.Single(new R2RetiredReusedCheck().Run(ItemFixtures.RepositoryWith(Swap(Strings, "\"Poacher\"", "\"Doppel\""))));
        Assert.Equal((File, "$.monsters[2].id"), (failure.File, failure.Field));
    }

    [Theory]
    [InlineData("{\"key\": \"monster.whelp.name\", \"text\": \"Whelp\", \"field\": \"name\"},", "")]
    [InlineData("\"text\": \"Whelp\", \"field\": \"name\"", "\"text\": \"Whelp\", \"field\": \"line\"")]
    public void A_monster_without_its_name_is_refused(string from, string to) =>
        RefusedSaying(File, "$.monsters[3].id", "there is no name string \"monster.whelp.name\"", Swap(Strings, from, to));

    // --- The refusals of the shape ---

    private const string Mastiff = "\"id\": \"monster.kennel_mastiff\", ";

    [Theory]
    [InlineData("\"monster.whelp\"", "\"whelp\"", "monsters[3].id", "does not start with \"monster.\"")]
    [InlineData("\"monster.whelp\"", "\"monster.poacher\"", "monsters[3].id", "")]
    [InlineData(Mastiff + "\"nativeLevel\": 1, ", Mastiff, "monsters[1].nativeLevel", "missing")]
    [InlineData(Mastiff + "\"nativeLevel\": 1", Mastiff + "\"nativeLevel\": 13", "monsters[1].nativeLevel", "it is 0 to 12")]
    [InlineData(Mastiff + "\"nativeLevel\": 1", Mastiff + "\"nativeLevel\": -1", "monsters[1].nativeLevel", "it is 0 to 12")]
    [InlineData("\"levelShift\": [-2, 0]", "\"levelShift\": [-2]", "monsters[2].levelShift", "its lowest and its highest")]
    [InlineData("\"nativeLevel\": 2, \"levelShift\": [-2, 0]", "\"nativeLevel\": 5, \"levelShift\": [-3, 0]", "monsters[2].levelShift[0]", "it is -2 to 0")]
    [InlineData("\"levelShift\": [-2, 0]", "\"levelShift\": [1, 1]", "monsters[2].levelShift[0]", "it is -2 to 0")]
    [InlineData("\"levelShift\": [-2, 0]", "\"levelShift\": [-2, 3]", "monsters[2].levelShift[1]", "it is 0 to 2")]
    [InlineData("\"levelShift\": [-2, 0]", "\"levelShift\": [-2, -1]", "monsters[2].levelShift[1]", "it is 0 to 2")]
    [InlineData("\"nativeLevel\": 2", "\"nativeLevel\": 1", "monsters[2].levelShift[0]", "at least 0")]
    [InlineData("\"nativeLevel\": 2, \"levelShift\": [-2, 0]", "\"nativeLevel\": 12, \"levelShift\": [-2, 1]", "monsters[2].levelShift[1]", "at most 12")]
    [InlineData("\"soldier\"", "\"tank\"", "monsters[0].role", "unknown MonsterRole")]
    [InlineData("{\"strength\": 1, \"constitution\": 2}", "{\"strength\": 1, \"constitution\": 6}", "monsters[1].abilities.constitution", "it is -3 to 5")]
    [InlineData("{\"strength\": 1, \"constitution\": 2}", "{\"strength\": -4, \"constitution\": 2}", "monsters[1].abilities.strength", "it is -3 to 5")]
    [InlineData("{\"strength\": 1, \"constitution\": 2}", "{\"str\": 1, \"constitution\": 2}", "monsters[1].abilities.str", "")]
    [InlineData("\"secondary\": \"wisdom\"", "\"secondary\": \"dexterity\"", "monsters[2].secondary", "two abilities")]
    [InlineData("\"dexSlot\": \"main\"", "\"dexSlot\": \"other\"", "monsters[2].dexSlot", "Dexterity's slot main, not other")]
    [InlineData("\"dexSlot\": \"other\"", "\"dexSlot\": \"secondary\"", "monsters[1].dexSlot", "Dexterity's slot other, not secondary")]
    [InlineData("\"main\": \"constitution\", \"secondary\": \"strength\"", "\"main\": \"constitution\", \"secondary\": \"dexterity\"", "monsters[1].dexSlot", "Dexterity's slot secondary, not other")]
    [InlineData("\"hp\": 14", "\"hp\": 0", "monsters[1].hp", "at least 1")]
    [InlineData("\"hp\": 14", "\"hp\": 10001", "monsters[1].hp", "at most 10000")]
    [InlineData("\"hp\": 1,", "\"hp\": 2,", "monsters[3].hp", "a minion has 1 HP")]
    [InlineData("\"trainedSave\": \"will\"", "\"trainedSave\": \"mind\"", "monsters[0].trainedSave", "unknown Save")]
    [InlineData("[\"perception\"]", "[\"lore\"]", "monsters[2].skills[0]", "not trained in lore")]
    [InlineData("[\"perception\"]", "[\"perception\", \"perception\"]", "monsters[2].skills[1]", "appears twice")]
    [InlineData("[\"perception\"]", "[\"perception\", \"stealth\", \"acrobatics\"]", "monsters[2].skills", "at most 2")]
    [InlineData("\"skills\": [\"perception\"], \"speed\": 6", "\"skills\": [\"perception\"], \"speed\": 2", "monsters[2].speed", "it is 3 to 8")]
    [InlineData("\"skills\": [\"perception\"], \"speed\": 6", "\"skills\": [\"perception\"], \"speed\": 9", "monsters[2].speed", "it is 3 to 8")]
    [InlineData("\"size\": \"small\"", "\"size\": \"wee\"", "monsters[3].size", "unknown UnitSize")]
    [InlineData("{\"natural\": -2}", "{\"natural\": -4}", "monsters[1].armour.natural", "it is -3 to 2")]
    [InlineData("{\"natural\": -2}", "{\"natural\": 3}", "monsters[1].armour.natural", "it is -3 to 2")]
    [InlineData("{\"natural\": -2}", "{}", "monsters[1].armour.natural", "missing")]
    [InlineData("\"armed\": true, \"loadout\": {\"mainHand\": \"item.weapon.warhammer\"", "\"armour\": {\"natural\": 0}, \"armed\": true, \"loadout\": {\"mainHand\": \"item.weapon.warhammer\"", "monsters[0].armour", "not both")]
    [InlineData("\"behaviour\": \"mob\"", "\"behaviour\": \"swarm\"", "monsters[3].behaviour", "unknown MonsterBehaviour")]
    [InlineData("\"behaviour\": \"mob\", \"morale\": \"skittish\"", "\"behaviour\": \"mob\", \"morale\": \"brave\"", "monsters[3].morale", "unknown MonsterMorale")]
    [InlineData("\"behaviour\": \"kiter\", \"morale\": \"normal\", \"themes\": [\"theme.kennel_wood\"]", "\"behaviour\": \"kiter\", \"morale\": \"normal\", \"themes\": []", "monsters[2].themes", "the list is empty")]
    [InlineData("\"behaviour\": \"kiter\", \"morale\": \"normal\", \"themes\": [\"theme.kennel_wood\"]", "\"behaviour\": \"kiter\", \"morale\": \"normal\", \"themes\": [\"theme.warren\"]", "monsters[2].themes[0]", "unknown theme \"theme.warren\"")]
    [InlineData("\"behaviour\": \"mob\", \"morale\": \"skittish\", \"themes\": [\"theme.kennel_wood\"], \"family\": \"hound\"", "\"behaviour\": \"mob\", \"morale\": \"skittish\", \"themes\": [\"theme.kennel_wood\"], \"family\": \"cat\"", "monsters[3].family", "unknown family \"cat\"")]
    public void Shape_refusals(string from, string to, string field, string says) =>
        RefusedSaying(File, "$." + field, says, Swap(File, from, to));

    // --- Defaults ---

    [Fact]
    public void An_absent_speed_is_6_and_an_absent_size_medium()
    {
        var m = ItemFixtures.RepositoryWith(
            Swap(File, "\"skills\": [\"perception\"], \"speed\": 6, \"size\": \"medium\",", "\"skills\": [\"perception\"],")).Find<MonsterDefinition>("monster.poacher")!;
        Assert.Equal((6, UnitSize.Medium), (m.Speed, m.Size));
    }

    // UnitStats wants the trained skills in the enum's order, and the order of the list says nothing.
    [Fact]
    public void The_skills_are_held_in_the_enums_order()
    {
        var m = ItemFixtures.RepositoryWith(Swap(File, "[\"perception\"]", "[\"perception\", \"stealth\"]")).Find<MonsterDefinition>("monster.poacher")!;
        Assert.Equal<Skill>([Skill.Stealth, Skill.Perception], m.Skills);
    }

    // --- The bytes, the kind and the rules ---

    [Fact]
    public void Every_field_of_a_record_is_in_the_canonical_bytes()
    {
        var m = Monster("monster.poacher");
        var a = m.Attacks[0];
        var gear = m.Loadout!;
        var bite = new NaturalAttack(DamageType.Piercing, 1);
        MonsterDefinition[] others =
        [
            m, m with { Id = "monster.other" }, m with { NativeLevel = 3 }, m with { ShiftMin = -1 }, m with { ShiftMax = 1 }, m with { Role = MonsterRole.Brute },
            m with { Rank = UnitRank.Minion }, m with { Main = Ability.Strength }, m with { Secondary = Ability.Strength },
            .. Enum.GetValues<Ability>().Select(x => m with { Abilities = Raised(m.Abilities, x) }),
            m with { DexSlot = SpreadSlot.Other }, m with { Hp = 12 }, m with { TrainedSave = Save.Will }, m with { Skills = [] }, m with { Speed = 5 },
            m with { Size = UnitSize.Small }, m with { NaturalArmour = 0 }, m with { Attacks = [a] }, m with { AtWills = [m.AtWills[0]] },
            m with { Reaction = "react.interpose" }, m with { Loadout = null }, m with { Behaviour = MonsterBehaviour.Mob },
            m with { Morale = MonsterMorale.Skittish }, m with { Themes = [] }, m with { Family = "hound" },
            .. new[] { a with { Ability = "x" }, a with { Flat = 4 }, a with { Item = null }, a with { Natural = bite }, a with { Natural = bite with { Reach = 2 } }, a with { Natural = bite with { Type = DamageType.Slashing } } }
                .Select(x => m with { Attacks = m.Attacks.SetItem(0, x) }),
            .. new[] { gear with { MainHand = "x" }, gear with { OffHand = "x" }, gear with { Spare = "x" }, gear with { Armour = "x" } }
                .Select(x => m with { Loadout = x }),
        ];
        Assert.Equal(others.Length, others.Select(o => Digest.Of(o)).Distinct().Count());

        static Abilities Raised(Abilities a, Ability which) => which switch
        {
            Ability.Strength => a with { Strength = 5 },
            Ability.Dexterity => a with { Dexterity = 5 },
            Ability.Constitution => a with { Constitution = 5 },
            Ability.Intelligence => a with { Intelligence = 5 },
            Ability.Wisdom => a with { Wisdom = 5 },
            _ => a with { Presence = 5 },
        };
    }

    [Fact]
    public void The_kind_has_content_ids_and_generation_reads_it()
    {
        var kind = Assert.Single(ContentKinds.All, k => k is MonstersKind);
        Assert.Equal((File, true, true), (kind.FileName, kind.IdsAreContentIds, kind.ReadByGeneration));
    }

    [Fact]
    public void The_rules_find_a_monster_by_its_id()
    {
        var rules = RulesContext.Create(ItemFixtures.Repository());
        Assert.Equal("monster.whelp", rules.FindMonster("monster.whelp")?.Id);
        Assert.Same(rules.FindMonster("monster.whelp"), rules.WithActionsPerTurn(2).FindMonster("monster.whelp"));
        Assert.Null(rules.FindMonster("monster.other"));
        Assert.Null(RulesContext.Empty.FindMonster("monster.whelp"));
    }
}
