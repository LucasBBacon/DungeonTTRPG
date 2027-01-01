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

/// <summary>
/// M1-22a Tasks 3 and 4: the monster records (<c>monsters/monsters.json</c>; ENM 5.1, 19.1): what they hold, and what the file
/// refuses.
/// </summary>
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
    [InlineData("\"hp\": 1,", "\"hp\": 0,", "monsters[3].hp", "a minion has 1 HP, not 0")]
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
    [InlineData("\"behaviour\": \"kiter\", \"morale\": \"normal\", \"themes\": [\"theme.kennel_wood\"]", "\"behaviour\": \"kiter\", \"morale\": \"normal\", \"themes\": [\"theme.kennel_wood\", \"theme.kennel_wood\"]", "monsters[2].themes[1]", "appears twice")]
    [InlineData("\"behaviour\": \"mob\", \"morale\": \"skittish\", \"themes\": [\"theme.kennel_wood\"], \"family\": \"hound\"", "\"behaviour\": \"mob\", \"morale\": \"skittish\", \"themes\": [\"theme.kennel_wood\"], \"family\": \"cat\"", "monsters[3].family", "unknown family \"cat\"")]
    public void Shape_refusals(string from, string to, string field, string says) =>
        RefusedSaying(File, "$." + field, says, Swap(File, from, to));

    private const string Claw = "{\"ability\": \"natural.claw\", \"natural\": {\"type\": \"slashing\", \"reach\": 1}, \"flat\": 3}";
    private const string Maul = "{\"ability\": \"atk.huntsman_maul\", \"item\": \"mainHand\", \"flat\": 2}";
    private const string Knife = "{\"ability\": \"atk.poacher_knife\", \"item\": \"spare\", \"flat\": 3}";

    [Theory]
    [InlineData("[" + Claw + "]", "[]", "monsters[1].attacks", "a monster has an attack")]
    [InlineData(Claw, Claw + ", " + Claw, "monsters[1].attacks[1].ability", "appears twice")]
    [InlineData("\"atWills\": [\"natural.bite\"]", "\"atWills\": []", "monsters[3].attacks[0].ability", "not one of the monster's at-wills")]
    [InlineData("\"atWills\": [\"natural.bite\"]", "\"atWills\": [\"natural.bite\", \"natural.bite\"]", "monsters[3].atWills[1]", "appears twice")]
    [InlineData(Maul, "{\"ability\": \"atk.huntsman_maul\", \"item\": \"mainHand\"}", "monsters[0].attacks[0].flat", "missing")]
    [InlineData(Maul, "{\"ability\": \"atk.huntsman_maul\", \"item\": \"mainHand\", \"flat\": -1}", "monsters[0].attacks[0].flat", "at least 0")]
    [InlineData(Maul, "{\"ability\": \"atk.huntsman_maul\", \"item\": \"mainHand\", \"flat\": 1001}", "monsters[0].attacks[0].flat", "at most 1000")]
    [InlineData(Maul, "{\"ability\": \"atk.huntsman_maul\", \"flat\": 2}", "monsters[0].attacks[0].item", "missing")]
    [InlineData(Maul, "{\"ability\": \"atk.huntsman_maul\", \"item\": \"spare\", \"flat\": 2}", "monsters[0].attacks[0].item", "no spare weapon")]
    [InlineData(Maul, "{\"ability\": \"atk.huntsman_maul\", \"natural\": {\"type\": \"slashing\", \"reach\": 1}, \"flat\": 2}", "monsters[0].attacks[0].natural", "exactly when")]
    [InlineData(Claw, "{\"ability\": \"natural.claw\", \"item\": \"mainHand\", \"flat\": 3}", "monsters[1].attacks[0].item", "exactly when")]
    [InlineData(Claw, "{\"ability\": \"natural.claw\", \"flat\": 3}", "monsters[1].attacks[0].natural", "missing")]
    [InlineData(Claw, "{\"ability\": \"natural.claw\", \"natural\": {\"type\": \"sharp\", \"reach\": 1}, \"flat\": 3}", "monsters[1].attacks[0].natural.type", "unknown DamageType")]
    [InlineData(Claw, "{\"ability\": \"natural.claw\", \"natural\": {\"type\": \"slashing\", \"reach\": 0}, \"flat\": 3}", "monsters[1].attacks[0].natural.reach", "it is 1 to 3")]
    [InlineData(Claw, "{\"ability\": \"natural.claw\", \"natural\": {\"type\": \"slashing\", \"reach\": 4}, \"flat\": 3}", "monsters[1].attacks[0].natural.reach", "it is 1 to 3")]
    [InlineData("\"armed\": true, \"loadout\": {\"mainHand\": \"item.weapon.sling\", \"spare\": \"item.weapon.dagger\"},", "\"armed\": true,", "monsters[2].loadout", "missing")]
    [InlineData("\"armed\": true, \"loadout\": {\"mainHand\": \"item.weapon.sling\"", "\"armed\": false, \"loadout\": {\"mainHand\": \"item.weapon.sling\"", "monsters[2].loadout", "an unarmed monster")]
    [InlineData("\"armed\": true, \"loadout\": {\"mainHand\": \"item.weapon.sling\"", "\"loadout\": {\"mainHand\": \"item.weapon.sling\"", "monsters[2].armed", "missing")]
    [InlineData("{\"mainHand\": \"item.weapon.sling\", ", "{", "monsters[2].loadout.mainHand", "missing")]
    [InlineData("\"mainHand\": \"item.weapon.sling\"", "\"mainHand\": \"sling\"", "monsters[2].loadout.mainHand", "does not start with \"item.\"")]
    public void Attack_and_loadout_refusals(string from, string to, string field, string says) =>
        RefusedSaying(File, "$." + field, says, Swap(File, from, to));

    /// <summary>
    /// A weapon attack needs a weapon in hand, so an unarmed monster has none: the Mastiff with the Huntsman's maul.
    /// </summary>
    [Theory]
    [InlineData("mainHand")]
    [InlineData("spare")]
    public void A_weapon_attack_of_an_unarmed_monster_is_refused(string item) =>
        RefusedSaying(
            File, "$.monsters[1].attacks[1].item", $"the monster has no {item} weapon in its loadout.",
            Swap(File, Claw, Claw + $", {{\"ability\": \"atk.huntsman_maul\", \"item\": \"{item}\", \"flat\": 2}}"),
            Swap(File, "[\"natural.claw\", \"act.shove\", \"act.shove_prone\"]", "[\"natural.claw\", \"atk.huntsman_maul\"]"));

    /// <summary>
    /// The longest natural reach is the <c>reachMax</c> that <c>items/weapons.json</c> holds, as every weapon's is.
    /// </summary>
    [Fact]
    public void A_natural_reach_is_bounded_by_the_loaded_weapon_tuning()
    {
        RefusedSaying(File, "$.monsters[1].attacks[0].natural.reach", "the reach is 3; it is 1 to 2.", ReachMax(2), ClawReach(3));
        var claw = ItemFixtures.RepositoryWith(ReachMax(4), ClawReach(4)).Find<MonsterDefinition>("monster.kennel_mastiff")!.Attacks[0];
        Assert.Equal(4, claw.Natural!.Reach);

        static (string, Func<string, string>) ReachMax(int max) => Swap(WeaponsKind.File, "\"reachMax\": 3", $"\"reachMax\": {max}");
        static (string, Func<string, string>) ClawReach(int reach) =>
            Swap(File, Claw, Claw.Replace("\"reach\": 1", $"\"reach\": {reach}", StringComparison.Ordinal));
    }

    /// <summary>Every natural attack's reach is bounded, not the first alone: the Mastiff with a bite of reach 4 after its claw.</summary>
    [Fact]
    public void A_second_natural_attacks_reach_is_bounded_too() =>
        RefusedSaying(
            File, "$.monsters[1].attacks[1].natural.reach", "the reach is 4; it is 1 to 3.",
            Swap(File, Claw, Claw + ", {\"ability\": \"natural.bite\", \"natural\": {\"type\": \"piercing\", \"reach\": 4}, \"flat\": 1}"),
            Swap(File, "[\"natural.claw\", \"act.shove\", \"act.shove_prone\"]", "[\"natural.claw\", \"natural.bite\"]"));

    /// <summary>The highest value of each bound loads: 10000 HP, a flat of 1000 and a natural reach of 3.</summary>
    [Fact]
    public void The_highest_legal_values_load()
    {
        var m = ItemFixtures.RepositoryWith(
            Swap(File, "\"hp\": 14", "\"hp\": 10000"),
            Swap(File, Claw, "{\"ability\": \"natural.claw\", \"natural\": {\"type\": \"slashing\", \"reach\": 3}, \"flat\": 1000}"))
            .Find<MonsterDefinition>("monster.kennel_mastiff")!;
        Assert.Equal((10_000, 1000, 3), (m.Hp, m.Attacks[0].Flat, m.Attacks[0].Natural!.Reach));
    }

    /// <summary>A field or a value of the design that nothing reads yet is refused by name, whatever it holds, with its step.</summary>
    [Theory]
    [InlineData("limited", "M1-23")]
    [InlineData("bonus", "M1-23")]
    [InlineData("signature", "M1-24")]
    [InlineData("notableSlot", "M1-33")]
    [InlineData("concentrates", "M2-10")]
    [InlineData("mindless", "M2-10")]
    [InlineData("traits", "M2-10")]
    [InlineData("senses", "M2-10")]
    [InlineData("promotable", "M2-10")]
    [InlineData("allowedAwareness", "M2-17")]
    [InlineData("improvised", "the Disarmed step")]
    public void A_field_of_a_later_step_is_refused_by_name(string key, string step)
    {
        foreach (string value in new[] { "null", "false", "[]" })
        {
            RefusedSaying(File, "$.monsters[1]." + key, $"\"{key}\" arrives with {step};", Swap(File, Mastiff, Mastiff + $"\"{key}\": {value}, "));
        }
    }

    [Theory]
    [InlineData("{\"natural\": -2}", "{\"natural\": -2, \"metal\": true}", "monsters[1].armour.metal", "\"metal\" arrives with the rust rule")]
    [InlineData("\"spare\": \"item.weapon.dagger\"", "\"spare\": \"item.weapon.dagger\", \"carried\": null", "monsters[2].loadout.carried", "\"carried\" arrives with M1-33")]
    [InlineData(Knife, "{\"ability\": \"atk.poacher_knife\", \"item\": \"offHand\", \"flat\": 3}", "monsters[2].attacks[1].item", "\"offHand\" arrives with M2-10")]
    [InlineData("\"soldier\"", "\"skirmisher\"", "monsters[0].role", "\"skirmisher\" arrives with M2-10")]
    [InlineData("\"soldier\"", "\"leader\"", "monsters[0].role", "\"leader\" arrives with M2-10")]
    [InlineData("\"soldier\"", "\"hinderer\"", "monsters[0].role", "\"hinderer\" arrives with M2-10")]
    [InlineData("\"soldier\"", "\"lurker\"", "monsters[0].role", "\"lurker\" arrives with M2-10")]
    [InlineData("\"role\": \"brute\", \"rank\": \"standard\"", "\"role\": \"brute\", \"rank\": \"boss\"", "monsters[1].rank", "\"boss\" arrives with M1-24")]
    [InlineData("\"role\": \"brute\", \"rank\": \"standard\"", "\"role\": \"brute\", \"rank\": \"elite\"", "monsters[1].rank", "\"elite\" arrives with M2-10")]
    [InlineData("\"behaviour\": \"mob\"", "\"behaviour\": \"boss\"", "monsters[3].behaviour", "\"boss\" arrives with M1-24")]
    [InlineData("\"behaviour\": \"mob\"", "\"behaviour\": \"automaton\"", "monsters[3].behaviour", "\"automaton\" arrives with M2-10")]
    [InlineData("\"behaviour\": \"mob\"", "\"behaviour\": \"raider\"", "monsters[3].behaviour", "\"raider\" arrives with M2-10")]
    [InlineData("\"behaviour\": \"mob\"", "\"behaviour\": \"protector\"", "monsters[3].behaviour", "\"protector\" arrives with M2-10")]
    [InlineData("\"behaviour\": \"mob\"", "\"behaviour\": \"disruptor\"", "monsters[3].behaviour", "\"disruptor\" arrives with M2-10")]
    [InlineData("\"behaviour\": \"mob\"", "\"behaviour\": \"commander\"", "monsters[3].behaviour", "\"commander\" arrives with M2-10")]
    [InlineData("\"behaviour\": \"mob\"", "\"behaviour\": \"stalker\"", "monsters[3].behaviour", "\"stalker\" arrives with M2-10")]
    [InlineData("\"behaviour\": \"mob\"", "\"behaviour\": \"ambusher\"", "monsters[3].behaviour", "\"ambusher\" arrives with M2-10")]
    [InlineData("\"behaviour\": \"mob\"", "\"behaviour\": \"opportunist\"", "monsters[3].behaviour", "\"opportunist\" arrives with M2-10")]
    [InlineData("\"behaviour\": \"mob\"", "\"behaviour\": \"sentinel\"", "monsters[3].behaviour", "\"sentinel\" arrives with M2-10")]
    [InlineData("\"behaviour\": \"mob\", \"morale\": \"skittish\"", "\"behaviour\": \"mob\", \"morale\": \"fearless\"", "monsters[3].morale", "\"fearless\" arrives with M1-24")]
    [InlineData("\"behaviour\": \"mob\", \"morale\": \"skittish\"", "\"behaviour\": \"mob\", \"morale\": \"steady\"", "monsters[3].morale", "\"steady\" arrives with M2-10")]
    public void A_value_of_a_later_step_is_refused_by_name(string from, string to, string field, string says) =>
        RefusedSaying(File, "$." + field, says, Swap(File, from, to));

    /// <summary>A later value is one of its own key only: no step brings a morale "boss".</summary>
    [Fact]
    public void A_later_value_under_another_key_is_only_unknown() =>
        RefusedSaying(File, "$.monsters[3].morale", "unknown MonsterMorale \"boss\"", Swap(
            File, "\"behaviour\": \"mob\", \"morale\": \"skittish\"", "\"behaviour\": \"mob\", \"morale\": \"boss\""));

    /// <summary>
    /// ENM 5.2, 20.1: a derived number is never authored. The limits of an ability (<c>uses</c>, <c>cooldown</c>,
    /// <c>readyAt</c>) are an ability's and not a monster's (ENM 9.3).
    /// </summary>
    [Theory]
    [InlineData("ac")]
    [InlineData("attack")]
    [InlineData("difficulty")]
    [InlineData("guile")]
    [InlineData("cost")]
    [InlineData("earliestRoomLevel")]
    [InlineData("uses")]
    [InlineData("cooldown")]
    [InlineData("readyAt")]
    public void A_field_that_no_record_has_is_refused(string key) =>
        RefusedSaying(File, "$.monsters[1]." + key, "", Swap(File, Mastiff, Mastiff + $"\"{key}\": 1, "));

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

    // ENM 5.1's list of a monster's skills; the records and the test above have the other three.
    [Fact]
    public void A_monster_may_be_trained_in_Acrobatics_and_Intimidation()
    {
        var m = ItemFixtures.RepositoryWith(Swap(File, "[\"perception\"]", "[\"acrobatics\", \"intimidation\"]")).Find<MonsterDefinition>("monster.poacher")!;
        Assert.Equal<Skill>([Skill.Acrobatics, Skill.Intimidation], m.Skills);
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
