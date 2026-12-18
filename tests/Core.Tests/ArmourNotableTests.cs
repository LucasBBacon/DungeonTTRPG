using Dungeon.Core.Canonical;
using Dungeon.Core.Content;
using Dungeon.Core.Items;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// The 11 M1 armour and shield notables (M1-17d-1 Task 4; AR 14.6): each is an item record with its base, rarity, fixed
/// properties and, on Hound-Collar Mail, one authored signature line (ITEMS 12.5); the fixed lines spend exactly the
/// rarity's budget, the item takes its base's category, family, size, slot, beltable flag and <c>armour{}</c> or
/// <c>shield{}</c> block, has a name string, and holds no property carried out of M1. M1-33 places them.
/// </summary>
public class ArmourNotableTests
{
    private static readonly ContentSet Content = Catalogue.Content;

    // id, base, rarity, fixed properties, authored property or null, name (the plan's Task 4 table).
    public static TheoryData<string, string, Rarity, string[], string?, string> Notables => new()
    {
        { "item.armour.boar_hide_coat", "item.armour.hide", Rarity.Common, ["prop.low_stance"], null, "Boar-hide Coat" },
        { "item.armour.duskleather_jerkin", "item.armour.leather", Rarity.Common, ["prop.shadowed"], null, "Duskleather Jerkin" },
        { "item.armour.hound_collar_mail", "item.armour.chain_mail", Rarity.Uncommon, ["prop.adamant", "prop.forewarned"], "prop.unbowed", "Hound-Collar Mail" },
        { "item.armour.ironwood_vest", "item.armour.hide", Rarity.Uncommon, ["prop.adamant", "prop.forewarned"], null, "Ironwood Vest" },
        { "item.armour.kneeguard_mail", "item.armour.chain_mail", Rarity.Common, ["prop.unbowed"], null, "Kneeguard Mail" },
        { "item.armour.linkmenders_shirt", "item.armour.chain_shirt", Rarity.Uncommon, ["prop.double_ring", "prop.unbowed"], null, "Linkmender's Shirt" },
        { "item.armour.muffled_hauberk", "item.armour.chain_mail", Rarity.Uncommon, ["prop.muffled"], null, "Muffled Hauberk" },
        { "item.armour.tumblers_leathers", "item.armour.leather", Rarity.Uncommon, ["prop.ghost_step", "prop.forewarned"], null, "Tumbler's Leathers" },
        { "item.shield.hailstruck_shield", "item.shield.shield", Rarity.Uncommon, ["prop.hailguard", "prop.spiked_boss"], null, "Hailstruck Shield" },
        { "item.shield.toll_takers_shield", "item.shield.shield", Rarity.Common, ["prop.raise"], null, "Toll-Taker's Shield" },
        { "item.shield.wicket_shield", "item.shield.shield", Rarity.Common, ["prop.heavy_push"], null, "Wicket Shield" },
    };

    [Theory]
    [MemberData(nameof(Notables))]
    public void The_eleven_armour_and_shield_notables_load_within_budget(
        string id, string baseId, Rarity rarity, string[] fixedIds, string? authored, string name)
    {
        var item = Content.Find<ItemDefinition>(id);
        Assert.NotNull(item);
        var b = Content.Find<ItemDefinition>(baseId)!;

        Assert.Equal(b.Id, item!.Base);
        Assert.Equal(rarity, item.Rarity);
        Assert.Equal<string>(authored is null ? fixedIds : [.. fixedIds, authored], item.Properties);
        Assert.Equal(authored is not null, item.Signature);
        Assert.Equal(authored, item.AuthoredProperty);
        Assert.Equal(b.Category, item.Category);
        Assert.Equal((b.Family, b.Size, b.Slot, b.Beltable), (item.Family, item.Size, item.Slot, item.Beltable));

        // Only the fixed lines spend the budget; the authored line sits outside it (ITEMS 12.5).
        var records = Properties.Of(Content, item);
        Assert.Equal(PropertyRules.Budget(rarity), records.Take(fixedIds.Length).Sum(p => p.Value));

        Assert.Null(item.Weapon);
        if (b.Category == ItemCategory.Armour)
        {
            Assert.Null(item.Shield);
            Assert.Equal(CanonicalWriter.Serialize(b.Armour!), CanonicalWriter.Serialize(item.Armour!));
        }
        else
        {
            Assert.Equal(ItemCategory.Shield, b.Category);
            Assert.Null(item.Armour);
            Assert.Equal(CanonicalWriter.Serialize(b.Shield!), CanonicalWriter.Serialize(item.Shield!));
        }

        Assert.Equal(name, Content.Find<StringEntry>(item.Id + ".name")!.Text);
    }

    [Fact]
    public void There_are_eleven()
    {
        var notables = Content.All<ItemDefinition>()
            .Where(i => i.Base is not null && i.Category is ItemCategory.Armour or ItemCategory.Shield)
            .ToArray();

        Assert.Equal(11, notables.Length);
        Assert.Equal(11, Notables.Count);
        foreach (var item in notables)
        {
            Assert.NotEmpty(item.Properties);
            Assert.All(item.Properties, p => Assert.DoesNotContain(p, PropertyRules.NotInM1));
        }

        var signature = Assert.Single(notables, i => i.Signature);
        Assert.Equal("item.armour.hound_collar_mail", signature.Id);
    }
}
