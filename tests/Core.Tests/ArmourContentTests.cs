using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// The repository's M1 armour and shield families and their items (M1-17a Task 5; AR 13.1, 13.3, 15.1, 10.2): leather,
/// hide, chain shirt, chain mail and the shield, one mundane item each, on the real content through the real loader. The
/// rows below are the AR 13.1 table and the AR 15.1 SRD check, written out by hand; the content must match them. The
/// fixture ids <see cref="ItemFixtures.Shield"/> and <see cref="ItemFixtures.ChainMail"/> point at these records.
/// </summary>
public class ArmourContentTests
{
    private const string SrdPrefix = "SRD 5.2.1, Armor table (p. 92): ";

    private static readonly ContentSet Content = Catalogue.Content;

    private static readonly RulesContext Rules = Catalogue.Rules;

    private static readonly string[] Families = ["leather", "hide", "chain_shirt", "chain_mail", "shield"];

    // --- The families (AR 13.1, 13.3, 15.1) ---

    [Theory]
    //          f              category  armourCategory strengthClass verb                 tags     adapted srdSource
    [InlineData("chain_mail",  "armour", "heavy",       "heavy",      "averb.ringed",      "metal", true,   "SRD 5.2.1, Armor table (p. 92): Chain Mail; adapted: AC banded by level (AR 6.2), Strength 13 as a soft +1 (AR 7.1), Clatter for Stealth Disadvantage, Weighty speed -1 for the Strength speed reduction (AR 7.3), hard training for the untrained penalties (AR 7.2)")]
    [InlineData("chain_shirt", "armour", "medium",      "none",       "averb.ringed",      "metal", true,   "SRD 5.2.1, Armor table (p. 92): Chain Shirt; adapted: AC banded by level (AR 6.2), hard training for the untrained penalties (AR 7.2)")]
    [InlineData("hide",        "armour", "medium",      "none",       "averb.sure_footed", "",      true,   "SRD 5.2.1, Armor table (p. 92): Hide Armor; adapted: AC banded by level (AR 6.2), hard training for the untrained penalties (AR 7.2)")]
    [InlineData("leather",     "armour", "light",       "none",       "averb.supple",      "",      true,   "SRD 5.2.1, Armor table (p. 92): Leather Armor; adapted: AC 12 + Dex for 11 + Dex (AR 6.2), hard training for the untrained penalties (AR 7.2)")]
    [InlineData("shield",      "shield", null,          "none",       null,                "",      false,  "SRD 5.2.1, Armor table (p. 92): Shield")]
    public void The_five_M1_families_carry_the_AR_13_1_facts(
        string f, string category, string? armourCategory, string strengthClass, string? verb, string tags, bool adapted, string srdSource)
    {
        var family = Content.Find<FamilyDefinition>("family." + f);

        Assert.NotNull(family);
        Assert.Equal(FamiliesKind.File, family!.File);
        Assert.Equal(category, family.Category.ToString().ToLowerInvariant());
        Assert.Equal(Wave.M1, family.Wave);
        Assert.Equal(tags.Length == 0 ? [] : tags.Split(','), family.Tags.ToArray());
        Assert.True(family.Srd);
        Assert.Equal(srdSource, family.SrdSource);
        Assert.Equal(adapted, family.Adapted);

        // The weapon fields stay null on an armour or shield family (lead's call 6).
        Assert.Null(family.Training);
        Assert.Null(family.StrengthClass);
        Assert.Null(family.Verb);
        Assert.Null(family.Improvised);
        Assert.Null(family.Focus);

        if (armourCategory is null)
        {
            Assert.Null(family.Armour);
            Assert.NotNull(family.Shield);
            Assert.Equal(strengthClass, family.Shield!.StrengthClass.ToString().ToLowerInvariant());
        }
        else
        {
            Assert.Null(family.Shield);
            Assert.NotNull(family.Armour);
            Assert.Equal(armourCategory, family.Armour!.Category.ToString().ToLowerInvariant());
            Assert.Equal(strengthClass, family.Armour.StrengthClass.ToString().ToLowerInvariant());
            Assert.Equal(verb, family.Armour.Verb);
        }
    }

    [Fact]
    public void The_armour_and_shield_families_are_exactly_the_five_M1_families()
    {
        var actual = Content.All<FamilyDefinition>()
            .Where(f => f.Category is ItemCategory.Armour or ItemCategory.Shield)
            .Select(f => f.Id)
            .OrderBy(x => x, StringComparer.Ordinal);

        Assert.Equal(Families.Select(f => "family." + f).OrderBy(x => x, StringComparer.Ordinal), actual);
    }

    // --- The items ---

    [Theory]
    [InlineData("leather", "item.armour.leather")]
    [InlineData("hide", "item.armour.hide")]
    [InlineData("chain_shirt", "item.armour.chain_shirt")]
    [InlineData("chain_mail", "item.armour.chain_mail")]
    [InlineData("shield", "item.shield.shield")]
    public void Each_family_has_one_mundane_item_whose_block_equals_the_familys(string f, string id)
    {
        var family = Content.Find<FamilyDefinition>("family." + f)!;
        // M1-17d-1: the AR 14.6 notables share the family; the mundane item is the one without a base.
        var item = Assert.Single(Content.All<ItemDefinition>().Where(i => i.Family == family.Id && i.Base is null));

        Assert.Equal(id, item.Id);
        Assert.Equal(ItemsKind.File, item.File);
        Assert.Equal(family.Category, item.Category);
        Assert.Null(item.Kind);
        Assert.Equal(Rarity.Mundane, item.Rarity);
        Assert.Empty(item.Tags);
        Assert.Null(item.Base);
        Assert.Empty(item.Properties);
        Assert.Null(item.Weapon);
        Assert.Same(item, Rules.FindItem(item.Id));

        if (family.Armour is { } facts)
        {
            Assert.Null(item.Shield);
            Assert.NotNull(item.Armour);
            Assert.Equal(facts.Category, item.Armour!.Category);
            Assert.Equal(facts.Verb, item.Armour.Verb);
        }
        else
        {
            Assert.Null(item.Armour);
            Assert.NotNull(item.Shield);
            Assert.Equal(ShieldKind.Shield, item.Shield!.Kind);
        }
    }

    [Fact]
    public void Every_armour_and_shield_item_is_bulky_and_not_beltable()
    {
        var items = Content.All<ItemDefinition>().Where(i => i.Category is ItemCategory.Armour or ItemCategory.Shield).ToArray();

        // M1-17d-1: + the 11 AR 14.6 notables.
        Assert.Equal(16, items.Length);
        Assert.All(items, item =>
        {
            Assert.Equal(Rules.Inventory.BulkySize, item.Size);
            Assert.False(item.Beltable);
            Assert.Equal(item.Category == ItemCategory.Armour ? EquipSlot.Armour : EquipSlot.OffHand, item.Slot);
        });
    }

    [Fact]
    public void The_shield_bashes_1d4_bludgeoning_with_Push()
    {
        var bash = Content.Find<ItemDefinition>("item.shield.shield")!.Shield!.Bash;

        Assert.NotNull(bash);
        Assert.Equal([new WeaponDice(1, 4)], bash!.Dice.ToArray());
        Assert.Equal(DamageType.Bludgeoning, bash.DamageType);
        Assert.Equal("verb.push", bash.Verb);
    }

    // --- The strings (AR 13.1; NP N3, NP-13) ---

    [Theory]
    [InlineData("item.armour.leather", "Leather")]
    [InlineData("item.armour.hide", "Hide Armour")]
    [InlineData("item.armour.chain_shirt", "Chain Shirt")]
    [InlineData("item.armour.chain_mail", "Chain Mail")]
    [InlineData("item.shield.shield", "Shield")]
    public void The_display_names_follow_AR_13_1(string id, string name)
    {
        Assert.Equal(name, Content.Find<StringEntry>(id + ".name")!.Text);

        // "Hide" is the universal action (NP-13), so no armour or shield item may show it bare.
        string hide = Content.Find<StringEntry>("ability.act.hide.name")!.Text;
        Assert.NotEqual(hide, Content.Find<StringEntry>(id + ".name")!.Text);
    }

    [Fact]
    public void The_srd_sources_cite_the_SRD_5_2_1_armour_table()
    {
        var families = Content.All<FamilyDefinition>().Where(f => f.Category is ItemCategory.Armour or ItemCategory.Shield).ToArray();

        Assert.Equal(5, families.Length);
        Assert.All(families, f =>
        {
            Assert.True(f.Srd);
            Assert.StartsWith(SrdPrefix, f.SrdSource, StringComparison.Ordinal);
        });
        Assert.Equal(
            ["family.chain_mail", "family.chain_shirt", "family.hide", "family.leather"],
            families.Where(f => f.Adapted).Select(f => f.Id).OrderBy(x => x, StringComparer.Ordinal).ToArray());
    }

    // --- The fixture re-point (lead's call 20) ---

    [Fact]
    public void The_fixture_shield_and_mail_are_the_content_records()
    {
        Assert.Equal("item.shield.shield", ItemFixtures.Shield);
        Assert.Equal("item.armour.chain_mail", ItemFixtures.ChainMail);

        var rules = ItemFixtures.Rules();
        // Found in the repository's items file, not the fixture file.
        Assert.Equal(ItemsKind.File, rules.FindItem(ItemFixtures.Shield)?.File);
        Assert.Equal(ItemsKind.File, rules.FindItem(ItemFixtures.ChainMail)?.File);

        Assert.DoesNotContain(ItemFixtures.All, i => i.Category is ItemCategory.Armour or ItemCategory.Shield);
    }

    // --- The content records read by the AC query ---

    // Re-pinned by M1-17b (geared 12 -> 18): heavy 16 at levels 0-4 (band index 0), Dex ignored, the trained shield in
    // the active set +2. The bare hero stays 10 + Dex 2 = 12.
    [Fact]
    public void Worn_mail_and_a_held_shield_give_eighteen_at_level_one()
    {
        var rules = ItemFixtures.Rules();
        var stats = Fixtures.Stats with { Abilities = Fixtures.Stats.Abilities.With(Ability.Dexterity, 2) };
        var bare = GameState.Create(
            GridMap.Parse("."),
            [new Unit(Fixtures.Hero, new GridPos(0, 0), Faction.Party, [], stats, Fixtures.FullHp)],
            7);
        var (geared, _) = ItemFixtures.Seed(
            rules,
            bare,
            (ItemFixtures.ChainMail, new ArmourSlot(Fixtures.Hero), 1),
            (ItemFixtures.Shield, new WeaponSetSlot(Fixtures.Hero, WeaponSetId.A, Hand.Off), 1));

        Assert.Equal(2, geared.Items.Count(i => i.Location is ArmourSlot or WeaponSetSlot));
        Assert.Equal(18, Dungeon.Core.Effects.Effects.Number(rules, geared, Fixtures.Hero, "armourClass"));
        Assert.Equal(12, Dungeon.Core.Effects.Effects.Number(rules, bare, Fixtures.Hero, "armourClass"));
    }
}
