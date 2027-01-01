using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Core.MonsterModel;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-22a Task 5: what a monster record may refer to (ENM 5.5, 9.1, 15.1, 15.2): the abilities, the gear and the tuning.
/// </summary>
public class MonsterReferenceTests
{
    private const string File = MonstersKind.File;
    private const string Abilities = "abilities/abilities.json";

    private static (string File, Func<string, string> Edit) MastiffKnows(string id) =>
        Swap(File, "[\"natural.claw\", \"act.shove\", \"act.shove_prone\"]", $"[\"natural.claw\", \"{id}\"]");

    // --- At-wills ---

    [Theory]
    [InlineData("act.nothing", "names no record of abilities/abilities.json")]
    [InlineData("react.interpose", "is reaction, not atWill")]
    [InlineData("ability.item.raise", "is limited, not atWill")]
    [InlineData("act.rally", "arrives with M1-23")]
    [InlineData("act.attack", "attacks has no row for it")]
    [InlineData("act.dash", "every monster may use")]
    [InlineData("act.disengage", "every monster may use")]
    [InlineData("act.dodge", "every monster may use")]
    [InlineData("act.search", "every monster may use")]
    public void An_at_will_no_monster_has_is_refused(string id, string says) =>
        RefusedSaying(File, "$.monsters[1].atWills[1]", says, MastiffKnows(id));

    /// <summary>ENM 5.5: Shove, Grapple, Hide and Frighten are a monster's when its kit declares them.</summary>
    [Theory]
    [InlineData("act.grapple")]
    [InlineData("act.hide")]
    [InlineData("act.frighten")]
    public void A_declared_universal_action_loads(string id) =>
        Assert.Contains(id, ItemFixtures.RepositoryWith(MastiffKnows(id)).Find<MonsterDefinition>("monster.kennel_mastiff")!.AtWills);

    // --- Attacks ---

    [Fact]
    public void An_attack_that_is_no_weapon_attack_is_refused() =>
        RefusedSaying(
            File, "$.monsters[0].attacks[1].ability", "is not a weapon attack",
            Swap(File, "{\"ability\": \"atk.huntsman_maul\", \"item\": \"mainHand\", \"flat\": 2}", "{\"ability\": \"atk.huntsman_maul\", \"item\": \"mainHand\", \"flat\": 2}, {\"ability\": \"act.shove\", \"item\": \"mainHand\", \"flat\": 2}"));

    // ENM 5.3: each monster at-will declares its attack ability, a natural one too.
    [Fact]
    public void An_attack_that_declares_no_ability_is_refused() =>
        RefusedSaying(
            File, "$.monsters[1].attacks[0].ability", "declares the ability it rolls",
            Swap(Abilities, "\"ability\": \"strength\", \"effects\": [{\"condition\": \"cond.bleeding\"", "\"effects\": [{\"condition\": \"cond.bleeding\""));

    [Fact]
    public void An_attack_without_its_name_is_refused() =>
        RefusedSaying(
            File, "$.monsters[3].attacks[0].ability", "there is no name string \"ability.natural.bite.name\"",
            Swap("strings/en.json", "{\"key\": \"ability.natural.bite.name\", \"text\": \"Bite\", \"field\": \"name\"},", ""));

    // --- The reaction ---

    [Theory]
    [InlineData("react.nothing", "names no record of abilities/abilities.json")]
    [InlineData("react.opportunity", "not a reaction beyond the opportunity attack")]
    [InlineData("act.shove", "not a reaction beyond the opportunity attack")]
    public void A_reaction_no_monster_has_is_refused(string id, string says) =>
        RefusedSaying(File, "$.monsters[0].reaction", says, Swap(File, "\"react.interpose\"", $"\"{id}\""));

    // --- The gear ---

    [Theory]
    [InlineData("\"item.weapon.warhammer\"", "\"item.weapon.nothing\"", "monsters[0].loadout.mainHand", "names no record of items/items.json")]
    [InlineData("\"item.weapon.warhammer\"", "\"item.shield.shield\"", "monsters[0].loadout.mainHand", "is not a weapon.")]
    [InlineData("\"item.weapon.warhammer\"", "\"item.weapon.gatebreaker\"", "monsters[0].loadout.mainHand", "has properties")]
    [InlineData("\"item.shield.shield\"", "\"item.weapon.dagger\"", "monsters[0].loadout.offHand", "is not a shield.")]
    [InlineData("\"item.shield.shield\"", "\"item.shield.wicket_shield\"", "monsters[0].loadout.offHand", "has properties")]
    [InlineData("\"item.shield.shield\"", "\"item.shield.nothing\"", "monsters[0].loadout.offHand", "names no record of items/items.json")]
    [InlineData("\"item.armour.chain_shirt\"", "\"item.weapon.dagger\"", "monsters[0].loadout.armour", "is not armour")]
    [InlineData("\"item.armour.chain_shirt\"", "\"item.armour.nothing\"", "monsters[0].loadout.armour", "names no record of items/items.json")]
    [InlineData("\"item.armour.chain_shirt\"", "\"item.armour.boar_hide_coat\"", "monsters[0].loadout.armour", "has properties")]
    [InlineData("\"item.weapon.dagger\"", "\"item.weapon.nothing\"", "monsters[2].loadout.spare", "names no record of items/items.json")]
    [InlineData("\"item.weapon.dagger\"", "\"item.weapon.gatebreaker\"", "monsters[2].loadout.spare", "has properties")]
    [InlineData("\"item.weapon.dagger\"", "\"item.armour.hide\"", "monsters[2].loadout.spare", "is not a weapon.")]
    [InlineData("\"item.weapon.warhammer\"", "\"item.weapon.greataxe\"", "monsters[0].loadout.offHand", "\"item.weapon.greataxe\" takes both hands, so the off hand cannot hold \"item.shield.shield\".")]
    [InlineData("\"armour\": \"item.armour.chain_shirt\"", "\"spare\": \"item.weapon.dagger\", \"armour\": \"item.armour.chain_shirt\"", "monsters[0].loadout.spare", "no attack is made with \"item.weapon.dagger\"")]
    [InlineData("{\"ability\": \"atk.poacher_sling\", \"item\": \"mainHand\"", "{\"ability\": \"atk.poacher_sling\", \"item\": \"spare\"", "monsters[2].loadout.mainHand", "no attack is made with \"item.weapon.sling\"")]
    public void Gear_refusals(string from, string to, string field, string says) =>
        RefusedSaying(File, "$." + field, says, Swap(File, from, to));

    /// <summary>
    /// The off hand keeps its shield while the spare is in use, so a two-handed spare is refused beside one (W 17.1).
    /// </summary>
    [Fact]
    public void A_two_handed_spare_beside_an_off_hand_item_is_refused() =>
        RefusedSaying(
            File, "$.monsters[0].loadout.spare",
            "\"item.weapon.greataxe\" takes both hands, so the off hand cannot hold \"item.shield.shield\".",
            Swap(File, "\"armour\": \"item.armour.chain_shirt\"", "\"spare\": \"item.weapon.greataxe\", \"armour\": \"item.armour.chain_shirt\""),
            Swap(File, "\"item\": \"mainHand\", \"flat\": 2}", "\"item\": \"mainHand\", \"flat\": 2}, {\"ability\": \"atk.poacher_knife\", \"item\": \"spare\", \"flat\": 2}"),
            Swap(File, "[\"atk.huntsman_maul\", ", "[\"atk.huntsman_maul\", \"atk.poacher_knife\", "));

    [Fact]
    public void A_two_handed_spare_with_the_off_hand_empty_loads()
    {
        var set = ItemFixtures.RepositoryWith(Swap(File, "\"item.weapon.dagger\"", "\"item.weapon.greataxe\""));
        Assert.Equal("item.weapon.greataxe", set.Find<MonsterDefinition>("monster.poacher")!.Loadout!.Spare);
    }

    // --- The tuning ---

    [Fact]
    public void Monsters_without_the_tuning_are_refused()
    {
        var ex = Assert.Throws<ContentLoadException>(
            () => ContentLoader.Load(ItemFixtures.EditedRepository().Where(f => f.Name != MonsterTuningKind.File)));
        Assert.Equal((File, "$.monsters"), (ex.File, ex.Field));
        Assert.Contains("there is no monsters/tuning.json", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>Both files are optional, as every content kind is: without the monsters the tuning is not missed.</summary>
    [Fact]
    public void Content_without_monsters_needs_no_tuning()
    {
        var set = ContentLoader.Load(ItemFixtures.EditedRepository().Where(f => !f.Name.StartsWith("monsters/", StringComparison.Ordinal)));
        Assert.Null(RulesContext.Create(set).MonsterTuning);
    }
}
