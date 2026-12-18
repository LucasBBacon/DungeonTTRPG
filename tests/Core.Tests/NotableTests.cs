using Dungeon.Core.Canonical;
using Dungeon.Core.Content;
using Dungeon.Core.Items;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// The 12 shippable M1 notables (M1-16e-1 Task 6; owner answer 19; lead's calls 13, 14 and 16): each is an item record
/// with its base, rarity and fixed properties, spends exactly its rarity's budget, takes its base's <c>weapon{}</c>, has a
/// name string, and holds no property carried out of M1. They have no loot channel; M1-33 places them.
/// </summary>
public class NotableTests
{
    private static readonly ContentSet Content = Catalogue.Content;

    // id, base, rarity, fixed properties, name (the plan's Task 6 table).
    public static TheoryData<string, string, Rarity, string[], string> Notables => new()
    {
        { "bonebreaker_mace", "mace", Rarity.Common, ["floorer"], "Bonebreaker Mace" },
        { "corridor_crossbow", "light_crossbow", Rarity.Uncommon, ["long_skewer", "quickdraw"], "Corridor Crossbow" },
        { "courtiers_rapier", "rapier", Rarity.Common, ["quick_lunge"], "Courtier's Rapier" },
        { "doorwardens_pike", "pike", Rarity.Uncommon, ["long_haft", "quickdraw"], "Doorwarden's Pike" },
        { "foragers_spear", "spear", Rarity.Common, ["lunging"], "Forager's Spear" },
        { "fowlers_longbow", "longbow", Rarity.Common, ["settled_aim"], "Fowler's Longbow" },
        { "gatebreaker", "warhammer", Rarity.Common, ["heavy_push"], "Gatebreaker" },
        { "magpies_knife", "dagger", Rarity.Common, ["far_flight"], "Magpie's Knife" },
        { "skullsplitter", "longsword", Rarity.Common, ["converted_bludgeoning"], "Skullsplitter" },
        { "thudding_greatclub", "greatclub", Rarity.Uncommon, ["thunderous"], "Thudding Greatclub" },
        { "vowkeeper", "longsword", Rarity.Uncommon, ["binding_parry", "quickdraw"], "Vowkeeper" },
        { "wolfcleaver", "greataxe", Rarity.Uncommon, ["wide_cleave", "forestroke"], "Wolfcleaver" },
    };

    [Theory]
    [MemberData(nameof(Notables))]
    public void The_twelve_M1_notables_load_within_budget(string id, string baseId, Rarity rarity, string[] properties, string name)
    {
        var item = Content.Find<ItemDefinition>("item.weapon." + id);
        Assert.NotNull(item);
        var b = Content.Find<ItemDefinition>("item.weapon." + baseId)!;

        Assert.Equal(b.Id, item.Base);
        Assert.Equal(rarity, item.Rarity);
        Assert.Equal<string>(properties.Select(p => "prop." + p), item.Properties);
        Assert.Equal(ItemCategory.Weapon, item.Category);
        Assert.Equal((b.Family, b.Size, b.Slot, b.Beltable), (item.Family, item.Size, item.Slot, item.Beltable));

        var records = Properties.Of(Content, item);
        Assert.Equal(PropertyRules.Budget(rarity), records.Sum(p => p.Value));
        Assert.Equal(CanonicalWriter.Serialize(b.Weapon!), CanonicalWriter.Serialize(item.Weapon!));
        Assert.Equal(name, Content.Find<StringEntry>(item.Id + ".name")!.Text);
    }

    [Fact]
    public void There_are_twelve_notables()
    {
        Assert.Equal(12, Notables.Count);
        // M1-17d-1: the armour and shield notables are ArmourNotableTests'.
        Assert.Equal(12, Content.All<ItemDefinition>().Count(i => i.Category == ItemCategory.Weapon && i.Base is not null));
    }

    [Fact]
    public void No_notable_holds_a_property_carried_out_of_M1()
    {
        // M1-17d-1: the armour and shield notables are ArmourNotableTests'.
        var notables = Content.All<ItemDefinition>().Where(i => i.Category == ItemCategory.Weapon && i.Base is not null).ToArray();
        Assert.Equal(12, notables.Length);
        foreach (var item in notables)
        {
            Assert.NotEmpty(item.Properties);
            Assert.All(item.Properties, p => Assert.DoesNotContain(p, PropertyRules.NotInM1));
        }
    }
}
