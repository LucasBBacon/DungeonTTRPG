using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Canonical;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// The item content (M1-15a Task 1, plan call 1): the inventory tuning file, families and item records, their
/// validation, and the rules-context lookups. Every refusal names its file and JSON path (MAIN 6.5).
/// </summary>
public class ItemContentTests
{
    private const string InventoryJson =
        """
        {"packBase": 3, "packMin": 2, "bulkySize": 2, "supplyCap": 3, "supplyStart": 2,
         "beltSlots": 2, "beltSlotsMax": 3, "trinketSlots": 2, "weaponSets": 2,
         "stackMax": {"potion": 3, "tonic": 3, "flask": 2, "coating": 2, "remedy": 1, "scroll": 1, "wand": 1, "talisman": 1},
         "packInCombat": "action", "consumables": {"potionPermille": 1000, "heroKitPotions": 2}}
        """;

    private const string Families =
        """{"families": [{"id": "family.potion", "category": "consumable"}, {"id": "family.key", "category": "key"}]}""";

    // The healing potion's use block, as content/items/items.json writes it.
    private const string UseText =
        """
        "use": {"effect": {"kind": "healRecovery", "permille": "potionPermille"}, "targets": [{"mode": "self", "side": "self", "area": "unit", "cost": "bonus"}]}
        """;

    private const string Potion =
        """{"id": "item.potion.healing", "family": "family.potion", "category": "consumable", "kind": "potion", "rarity": "common", "size": 1, "equip": {"slot": "none"}, "beltable": true, """ + UseText + "}";

    private const string Key =
        """{"id": "item.key.floor", "family": "family.key", "category": "key", "rarity": "mundane", "size": 0, "equip": {"slot": "none"}, "beltable": false}""";

    // The use of a healing potion, for the definitions built in code.
    private static readonly ItemUse HealUse = new(
        new ItemUseEffect(ItemEffectKind.HealRecovery, "potionPermille"),
        [new ItemUseTarget(ItemUseMode.Self, CostKind.Bonus)]);

    private const string Strings =
        """{"strings": [{"key": "item.potion.healing.name", "text": "Healing Potion", "field": "name"}]}""";

    // --- The inventory file ---

    [Fact]
    public void The_repository_inventory_file_loads_with_the_ITEMS_5_1_values()
    {
        var tuning = ItemFixtures.Repository().Find<InventoryTuning>(InventoryTuning.RecordId)!;

        Assert.Equal((3, 2, 2, 2, 3, 2, 2), (tuning.PackBase, tuning.PackMin, tuning.BulkySize, tuning.BeltSlots, tuning.BeltSlotsMax, tuning.TrinketSlots, tuning.WeaponSets));
        Assert.Equal(
            [3, 3, 2, 2, 1, 1, 1, 1],
            InventoryTuning.StackKeys.Select(tuning.StackMax).ToArray());
        Assert.Equal(3, tuning.StackMax("potion"));
        Assert.Equal(PackInCombat.Action, tuning.PackInCombat);
        Assert.Equal((3, 2, 2), (tuning.SupplyCap, tuning.SupplyStart, tuning.HeroKitPotions));

        // The default is the same values, and the rules context reads the loaded record.
        var d = InventoryTuning.Default;
        Assert.Equal((3, 2, 2, 2, 3, 2, 2), (d.PackBase, d.PackMin, d.BulkySize, d.BeltSlots, d.BeltSlotsMax, d.TrinketSlots, d.WeaponSets));
        Assert.Equal(tuning.StackMaxes.ToArray(), d.StackMaxes.ToArray());
        Assert.Equal(PackInCombat.Action, d.PackInCombat);
        Assert.Equal((3, 2, 2), (d.SupplyCap, d.SupplyStart, d.HeroKitPotions));
        Assert.Equal(tuning.Id, ItemFixtures.Rules().Inventory.Id);
        Assert.Same(InventoryTuning.Default, RulesContext.Empty.Inventory);
    }

    [Theory]
    [InlineData("\"packBase\": 3, ", "", "$.packBase")]
    [InlineData("\"packBase\": 3, ", "\"packBase\": 3, \"extra\": 1, ", "$.extra")]
    [InlineData("\"packMin\": 2", "\"packMin\": 0", "$.packMin")]
    [InlineData("\"beltSlots\": 2", "\"beltSlots\": 4", "$.beltSlots")]
    [InlineData("\"weaponSets\": 2", "\"weaponSets\": 3", "$.weaponSets")]
    [InlineData(", \"wand\": 1", "", "$.stackMax.wand")]
    [InlineData("\"flask\": 2", "\"flask\": 0", "$.stackMax.flask")]
    [InlineData("\"packInCombat\": \"action\"", "\"packInCombat\": \"freeOncePerFight\"", "$.packInCombat")]
    [InlineData("\"potionPermille\": 1000", "\"potionPermille\": 0", "$.consumables.potionPermille")]
    [InlineData(", \"consumables\": {\"potionPermille\": 1000, \"heroKitPotions\": 2}", "", "$.consumables")]
    [InlineData("\"potionPermille\": 1000, ", "", "$.consumables.potionPermille")]
    [InlineData(", \"heroKitPotions\": 2", "", "$.consumables.heroKitPotions")]
    [InlineData("\"heroKitPotions\": 2", "\"heroKitPotions\": 0", "$.consumables.heroKitPotions")]
    [InlineData("\"heroKitPotions\": 2", "\"heroKitPotions\": 4", "$.consumables.heroKitPotions")] // stackMax.potion is 3
    [InlineData("\"potionPermille\": 1000", "\"potionPermille\": 1000, \"extra\": 1", "$.consumables.extra")]
    [InlineData("\"supplyCap\": 3, ", "", "$.supplyCap")]
    [InlineData("\"supplyCap\": 3", "\"supplyCap\": 0", "$.supplyCap")]
    [InlineData("\"supplyStart\": 2,", "", "$.supplyStart")]
    [InlineData("\"supplyStart\": 2", "\"supplyStart\": -1", "$.supplyStart")]
    [InlineData("\"supplyStart\": 2", "\"supplyStart\": 4", "$.supplyStart")]
    public void Inventory_file_refusals(string from, string to, string field)
    {
        string text = InventoryJson.Replace(from, to, StringComparison.Ordinal);
        Assert.NotEqual(InventoryJson, text);

        var ex = Assert.Throws<ContentLoadException>(
            () => ContentLoader.Load([new ContentFile(InventoryKind.File, text)], [new InventoryKind()]));

        Assert.Equal((InventoryKind.File, field), (ex.File, ex.Field));
        if (field == "$.packInCombat")
        {
            Assert.Contains("client approval (ITEMS 5.1)", ex.Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Potion_permille_is_1000()
    {
        var loaded = ItemFixtures.Repository().Find<InventoryTuning>(InventoryTuning.RecordId)!;
        foreach (var tuning in new[] { loaded, InventoryTuning.Default })
        {
            Assert.Equal(1000, tuning.PotionPermille);
            Assert.Equal(1000, tuning.Consumable("potionPermille"));
            Assert.Throws<ArgumentException>(() => tuning.Consumable("x"));
        }

        // The key reads the field, and the field is in the canonical bytes.
        var half = InventoryTuning.Default with { PotionPermille = 500 };
        Assert.Equal(500, half.Consumable("potionPermille"));
        Assert.NotEqual(CanonicalWriter.Serialize(InventoryTuning.Default), CanonicalWriter.Serialize(half));
        Assert.Equal(["potionPermille"], InventoryTuning.ConsumableKeys.ToArray());
    }

    [Fact]
    public void Supply_tuning_reaches_the_canonical_bytes()
    {
        var bytes = CanonicalWriter.Serialize(InventoryTuning.Default);

        Assert.NotEqual(bytes, CanonicalWriter.Serialize(InventoryTuning.Default with { SupplyCap = 4 }));
        Assert.NotEqual(bytes, CanonicalWriter.Serialize(InventoryTuning.Default with { SupplyStart = 1 }));
    }

    // --- The repository records ---

    [Fact]
    public void The_healing_potion_and_floor_key_load()
    {
        var content = ItemFixtures.Repository();
        var tuning = content.Find<InventoryTuning>(InventoryTuning.RecordId)!;

        var potion = content.Find<ItemDefinition>(ItemFixtures.HealingPotion)!;
        Assert.Equal(
            ("items/items.json", "family.potion", ItemCategory.Consumable, (ConsumableKind?)ConsumableKind.Potion, Rarity.Common, 1, EquipSlot.None, true),
            (potion.File, potion.Family, potion.Category, potion.Kind, potion.Rarity, potion.Size, potion.Slot, potion.Beltable));
        Assert.Empty(potion.Tags);
        Assert.Equal(3, ItemRules.StackMaxOf(potion, tuning));
        Assert.True(ItemRules.Stackable(potion));

        var key = content.Find<ItemDefinition>(ItemFixtures.FloorKey)!;
        Assert.Equal(
            ("items/items.json", "family.key", ItemCategory.Key, (ConsumableKind?)null, Rarity.Mundane, 0, EquipSlot.None, false),
            (key.File, key.Family, key.Category, key.Kind, key.Rarity, key.Size, key.Slot, key.Beltable));
        Assert.Empty(key.Tags);
        Assert.Equal(1, ItemRules.StackMaxOf(key, tuning));
        Assert.False(ItemRules.Stackable(key));
        Assert.Equal(0, ItemRules.PackCost(key));

        var rules = RulesContext.Create(content);
        Assert.Same(potion, rules.FindItem(ItemFixtures.HealingPotion));
        Assert.Same(key, rules.FindItem(ItemFixtures.FloorKey));
        Assert.Equal(ItemCategory.Consumable, rules.FindFamily("family.potion")!.Category);
        Assert.Equal(ItemCategory.Key, rules.FindFamily("family.key")!.Category);
        Assert.Null(rules.FindItem("item.none"));
        Assert.Null(rules.FindFamily("family.none"));
        Assert.Null(RulesContext.Empty.FindItem(ItemFixtures.HealingPotion));
    }

    // --- The use block and the SRD fields (M1-18a) ---

    [Fact]
    public void The_healing_potion_heals_recovery()
    {
        var potion = ItemFixtures.Repository().Find<ItemDefinition>(ItemFixtures.HealingPotion)!;

        Assert.Equal(new ItemUseEffect(ItemEffectKind.HealRecovery, "potionPermille"), potion.Use!.Effect);
        Assert.Equal([new ItemUseTarget(ItemUseMode.Self, CostKind.Bonus)], potion.Use.Targets.ToArray());
        Assert.True(potion.Srd);
        Assert.True(potion.Adapted);
        Assert.Equal(
            "SRD 5.2.1, Adventuring Gear (p. 99): Potion of Healing; adapted: heals Recovery, no roll (CN 7.2)",
            potion.SrdSource);
    }

    [Theory]
    // Read: the shape.
    [InlineData("\"healRecovery\"", "\"heal\"", ".effect.kind", "unknown ItemEffectKind")]
    [InlineData("\"mode\": \"self\"", "\"mode\": \"throw\"", ".targets[0].mode", "unknown ItemUseMode")]
    [InlineData("\"bonus\"", "\"swift\"", ".targets[0].cost", "unknown CostKind")]
    [InlineData("\"side\": \"self\"", "\"side\": \"ally\"", ".targets[0].side", "\"ally\"")]
    [InlineData("\"area\": \"unit\"", "\"area\": \"burst\"", ".targets[0].area", "\"burst\"")]
    [InlineData("\"effect\": {\"kind\": \"healRecovery\", \"permille\": \"potionPermille\"}, ", "", ".effect", "missing")]
    [InlineData("\"kind\": \"healRecovery\", ", "", ".effect.kind", "missing")]
    [InlineData(", \"permille\": \"potionPermille\"", "", ".effect.permille", "missing")]
    [InlineData(", \"targets\": [{\"mode\": \"self\", \"side\": \"self\", \"area\": \"unit\", \"cost\": \"bonus\"}]", "", ".targets", "missing")]
    [InlineData("[{\"mode\": \"self\", \"side\": \"self\", \"area\": \"unit\", \"cost\": \"bonus\"}]", "[null]", ".targets[0]", "missing")]
    [InlineData("\"mode\": \"self\", ", "", ".targets[0].mode", "missing")]
    [InlineData("\"side\": \"self\", ", "", ".targets[0].side", "missing")]
    [InlineData("\"area\": \"unit\", ", "", ".targets[0].area", "missing")]
    [InlineData(", \"cost\": \"bonus\"", "", ".targets[0].cost", "missing")]
    [InlineData("\"use\": {", "\"use\": {\"ability\": \"ability.item.heal_recovery\", ", ".ability", "")]
    [InlineData("\"use\": {", "\"use\": {\"difficulty\": \"user\", ", ".difficulty", "")]
    [InlineData("\"use\": {", "\"use\": {\"trigger\": \"wouldDropToZero\", ", ".trigger", "")]
    [InlineData("\"use\": {", "\"use\": {\"extra\": 1, ", ".extra", "")]
    [InlineData("\"effect\": {", "\"effect\": {\"extra\": 1, ", ".effect.extra", "")]
    [InlineData("\"targets\": [{", "\"targets\": [{\"extra\": 1, ", ".targets[0].extra", "")]
    // Rule 12.
    [InlineData(", " + UseText, "", "", "a potion has a use block")]
    [InlineData("\"potionPermille\"", "\"tonicPermille\"", ".effect.permille", "tonicPermille")]
    [InlineData("[{\"mode\": \"self\", \"side\": \"self\", \"area\": \"unit\", \"cost\": \"bonus\"}]", "[]", ".targets", "exactly one target")]
    [InlineData("\"cost\": \"bonus\"}", "\"cost\": \"bonus\"}, {\"mode\": \"self\", \"side\": \"self\", \"area\": \"unit\", \"cost\": \"bonus\"}", ".targets", "exactly one target")]
    [InlineData("\"bonus\"", "\"action\"", ".targets[0].cost", "bonus action")]
    [InlineData("\"bonus\"", "\"free\"", ".targets[0].cost", "bonus action")]
    public void Use_refusals(string from, string to, string field, string message)
    {
        string text = Potion.Replace(from, to, StringComparison.Ordinal);
        Assert.NotEqual(Potion, text);

        var ex = LoadFails(Items(text));

        Assert.Equal(("items/items.json", "$.items[0].use" + field), (ex.File, ex.Field));
        Assert.Contains(message, ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_use_block_on_a_key_is_refused()
    {
        var ex = LoadFails(Items(Potion, Key.Replace("\"beltable\": false", "\"beltable\": false, " + UseText, StringComparison.Ordinal)));
        Assert.Equal(("items/items.json", "$.items[1].use"), (ex.File, ex.Field));
        Assert.Contains("only a potion has a use block", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Use_and_srd_are_in_the_canonical_bytes()
    {
        var potion = ItemFixtures.Repository().Find<ItemDefinition>(ItemFixtures.HealingPotion)!;
        byte[] bytes = CanonicalWriter.Serialize(potion);
        Assert.Equal(bytes, CanonicalWriter.Serialize(potion with { }));

        Assert.NotEqual(bytes, CanonicalWriter.Serialize(potion with { Use = null }));
        Assert.NotEqual(bytes, CanonicalWriter.Serialize(potion with { Srd = false }));
        Assert.NotEqual(bytes, CanonicalWriter.Serialize(potion with { SrdSource = "other" }));
        Assert.NotEqual(bytes, CanonicalWriter.Serialize(potion with { Adapted = false }));

        // The parts of the use block that can vary in M1.
        Assert.NotEqual(bytes, CanonicalWriter.Serialize(potion with { Use = HealUse with { Effect = HealUse.Effect with { PermilleKey = "other" } } }));
        Assert.NotEqual(bytes, CanonicalWriter.Serialize(potion with { Use = HealUse with { Targets = [] } }));
        Assert.NotEqual(bytes, CanonicalWriter.Serialize(potion with { Use = HealUse with { Targets = [new ItemUseTarget(ItemUseMode.Self, CostKind.Action)] } }));
    }

    // --- The item rules ---

    [Theory]
    [InlineData("consumable without kind", "kind")]
    [InlineData("weapon with kind", "kind")]
    [InlineData("shield in the main hand", "equip.slot")]
    [InlineData("potion in either hand", "equip.slot")]
    [InlineData("shield of size 1", "size")]
    [InlineData("two-hander of size 1", "size")]
    [InlineData("longsword of size 2", "size")]
    [InlineData("key of size 1", "size")]
    [InlineData("beltable remedy", "beltable")]
    [InlineData("unbeltable potion", "beltable")]
    [InlineData("beltable weapon", "beltable")]
    [InlineData("repeated tag", "tags")]
    [InlineData("weapon without weapon block", "weapon")]
    [InlineData("shield with weapon block", "weapon")]
    [InlineData("light tag", "tags")]
    [InlineData("heavy tag", "tags")]
    [InlineData("dagger in either hand", "equip.slot")]
    [InlineData("greataxe in the main hand at size 1", "equip.slot")]
    [InlineData("light two-hander", "weapon.light")]
    [InlineData("armour without armour block", "armour")]
    [InlineData("shield without shield block", "shield")]
    [InlineData("shield block on a weapon", "shield")]
    [InlineData("potion without use", "use")]
    [InlineData("use on a remedy", "use")]
    public void Item_rule_refusals(string name, string field)
    {
        var potion = new ItemDefinition(
            "t", "item.t.potion", "family.potion", ItemCategory.Consumable, ConsumableKind.Potion, [], Rarity.Common, 1, EquipSlot.None, true, Use: HealUse);
        var longsword = ItemFixtures.All.Single(i => i.Id == ItemFixtures.Longsword);
        // M1-17a re-point: the shield and the mail come from the rules context, which holds the interim fixtures until
        // Task 5 and the content records after it, so neither lookup needs an edit when the fixtures are re-pointed.
        var shield = ItemFixtures.Rules().FindItem(ItemFixtures.Shield)!;
        var mail = ItemFixtures.Rules().FindItem(ItemFixtures.ChainMail)!;
        var greataxe = ItemFixtures.All.Single(i => i.Id == ItemFixtures.Greataxe);
        var dagger = ItemFixtures.All.Single(i => i.Id == ItemFixtures.Dagger);
        var key = new ItemDefinition("t", "item.t.key", "family.key", ItemCategory.Key, null, [], Rarity.Mundane, 0, EquipSlot.None, false);
        Assert.All(new[] { potion, longsword, shield, mail, greataxe, dagger, key }, d => Assert.Null(ItemRules.Check(d, InventoryTuning.Default)));

        var item = name switch
        {
            "consumable without kind" => potion with { Kind = null },
            "weapon with kind" => longsword with { Kind = ConsumableKind.Potion },
            "shield in the main hand" => shield with { Slot = EquipSlot.MainHand },
            "potion in either hand" => potion with { Slot = EquipSlot.Either },
            "shield of size 1" => shield with { Size = 1 },
            "two-hander of size 1" => greataxe with { Size = 1 },
            "longsword of size 2" => longsword with { Size = 2 },
            "key of size 1" => key with { Size = 1 },
            "beltable remedy" => potion with { Kind = ConsumableKind.Remedy },
            "unbeltable potion" => potion with { Beltable = false },
            "beltable weapon" => longsword with { Beltable = true },
            "repeated tag" => longsword with { Tags = ["heavy", "heavy"] },
            "weapon without weapon block" => longsword with { Weapon = null },
            "shield with weapon block" => shield with { Weapon = longsword.Weapon },
            "light tag" => longsword with { Tags = ["light"] },
            "heavy tag" => greataxe with { Tags = ["heavy"] },
            "dagger in either hand" => dagger with { Slot = EquipSlot.Either },
            "greataxe in the main hand at size 1" => greataxe with { Slot = EquipSlot.MainHand, Size = 1 },
            "light two-hander" => greataxe with { Weapon = greataxe.Weapon! with { Light = true } },
            "armour without armour block" => mail with { Armour = null },
            "shield without shield block" => shield with { Shield = null },
            "shield block on a weapon" => longsword with { Shield = shield.Shield },
            "potion without use" => potion with { Use = null },
            // Not beltable, as a remedy is; left beltable, rule 4 would answer first.
            "use on a remedy" => potion with { Kind = ConsumableKind.Remedy, Beltable = false },
            _ => throw new ArgumentException(name),
        };

        Assert.NotNull(ItemRules.Check(item, InventoryTuning.Default));
        Assert.Equal(field, ItemRules.Problem(item, InventoryTuning.Default)!.Value.Field);
    }

    [Fact]
    public void An_item_with_an_unknown_family_or_a_family_of_another_category_is_refused()
    {
        var unknown = LoadFails(Items(Potion.Replace("\"family.potion\"", "\"family.tonic\"", StringComparison.Ordinal)));
        Assert.Equal(("items/items.json", "$.items[0].family"), (unknown.File, unknown.Field));

        var other = LoadFails(Items(Potion.Replace("\"family.potion\"", "\"family.key\"", StringComparison.Ordinal)));
        Assert.Equal(("items/items.json", "$.items[0].category"), (other.File, other.Field));
    }

    [Fact]
    public void An_item_without_a_name_string_is_refused()
    {
        var ex = Assert.Throws<ContentLoadException>(() => ContentLoader.Load(
            [new ContentFile(FamiliesKind.File, Families), Items(Potion), new ContentFile("strings/en.json", """{"strings": []}""")]));
        Assert.Equal(("items/items.json", "$.items[0].id"), (ex.File, ex.Field));
    }

    [Theory]
    [InlineData("value", "10")]
    [InlineData("channels", "[\"shop\"]")]
    [InlineData("focus", "{}")]
    public void An_item_with_a_later_field_is_refused(string key, string value)
    {
        var ex = LoadFails(Items(Potion.Replace("\"beltable\": true", $"\"beltable\": true, \"{key}\": {value}", StringComparison.Ordinal)));
        Assert.Equal(("items/items.json", $"$.items[0].{key}"), (ex.File, ex.Field));
    }

    [Fact]
    public void A_content_item_breaking_a_rule_is_refused_at_its_field()
    {
        var ex = LoadFails(Items(Potion.Replace("\"size\": 1", "\"size\": 2", StringComparison.Ordinal)));
        Assert.Equal(("items/items.json", "$.items[0].size"), (ex.File, ex.Field));
    }

    // --- Fixture items in the rules context ---

    [Fact]
    public void Fixture_items_are_checked_when_the_rules_context_is_built()
    {
        var rules = ItemFixtures.Rules();
        foreach (var item in ItemFixtures.All)
        {
            Assert.Same(item, rules.FindItem(item.Id));
        }

        var bad = ItemFixtures.Gear("item.test.buckler", ItemCategory.Shield, EquipSlot.OffHand, 1);
        var ex = Assert.Throws<ArgumentException>(() => RulesContext.Create(ItemFixtures.Repository(), items: [bad]));
        Assert.Contains("item.test.buckler", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_fixture_item_repeating_a_content_id_is_refused()
    {
        var copy = new ItemDefinition(
            "t", ItemFixtures.HealingPotion, "family.potion", ItemCategory.Consumable, ConsumableKind.Potion, [], Rarity.Common, 1, EquipSlot.None, true, Use: HealUse);
        var ex = Assert.Throws<ArgumentException>(() => RulesContext.Create(ItemFixtures.Repository(), items: [copy]));
        Assert.Contains("registered twice", ex.Message, StringComparison.Ordinal);
    }

    // --- Light ---

    [Fact]
    public void IsLight_reads_the_weapon_light_field()
    {
        var rules = ItemFixtures.Rules();
        Assert.True(ItemRules.IsLight(rules.FindItem(ItemFixtures.Dagger)!));
        Assert.True(ItemRules.IsLight(rules.FindItem(ItemFixtures.Handaxe)!));
        Assert.False(ItemRules.IsLight(rules.FindItem(ItemFixtures.Longsword)!));
        Assert.False(ItemRules.IsLight(rules.FindItem(ItemFixtures.Greataxe)!));
        Assert.False(ItemRules.IsLight(rules.FindItem(ItemFixtures.Shield)!));
        Assert.False(ItemRules.IsLight(rules.FindItem(ItemFixtures.HealingPotion)!));

        // The field alone decides: a light weapon with no tags is light.
        var sickle = ItemFixtures.Weapon(
            "item.test.sickle",
            EquipSlot.MainHand,
            1,
            new WeaponDefinition([new WeaponDice(1, 4)], null, DamageType.Slashing, null, false, WeaponHands.OneHanded, true, false, 1, 1, null, null, false, false, "verb.nick"));
        Assert.Empty(sickle.Tags);
        Assert.True(ItemRules.IsLight(sickle));
    }

    [Fact]
    public void Chassis_tags_and_light_two_handers_are_refused()
    {
        var longsword = ItemFixtures.All.Single(i => i.Id == ItemFixtures.Longsword);
        var greataxe = ItemFixtures.All.Single(i => i.Id == ItemFixtures.Greataxe);
        foreach (string tag in new[] { "light", "heavy", "finesse", "reach" })
        {
            Assert.Equal("tags", ItemRules.Problem(longsword with { Tags = [tag] }, InventoryTuning.Default)!.Value.Field);
        }

        var lightAxe = greataxe with { Id = "item.test.lightaxe", Weapon = greataxe.Weapon! with { Light = true } };
        Assert.Equal("weapon.light", ItemRules.Problem(lightAxe, InventoryTuning.Default)!.Value.Field);
        Assert.Throws<ArgumentException>(() => RulesContext.Create(ItemFixtures.Repository(), items: [lightAxe]));

        var taggedSword = longsword with { Id = "item.test.taggedsword", Tags = ["finesse"] };
        Assert.Throws<ArgumentException>(() => RulesContext.Create(ItemFixtures.Repository(), items: [taggedSword]));
    }

    // --- Kinds ---

    [Fact]
    public void The_item_and_family_kinds_hold_content_ids()
    {
        Assert.True(new ItemsKind().IdsAreContentIds);
        Assert.True(new FamiliesKind().IdsAreContentIds);
        Assert.False(new InventoryKind().IdsAreContentIds);
        Assert.False(new ItemsKind().ReadByGeneration);
        Assert.False(new FamiliesKind().ReadByGeneration);
        Assert.False(new InventoryKind().ReadByGeneration);
    }

    private static ContentFile Items(params string[] records) =>
        new(ItemsKind.File, "{\"items\": [" + string.Join(", ", records) + "]}");

    // The families, the strings and the given items file; no inventory file, so the default tuning applies.
    private static ContentLoadException LoadFails(ContentFile items) =>
        Assert.Throws<ContentLoadException>(() => ContentLoader.Load(
            [new ContentFile(FamiliesKind.File, Families), items, new ContentFile("strings/en.json", Strings)]));
}
