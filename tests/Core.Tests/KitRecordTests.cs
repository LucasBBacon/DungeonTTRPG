using Dungeon.Core.ClassModel;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Validation;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;
using static Dungeon.Core.Tests.KitFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// The kit records, <c>classes/kits.json</c> (M1-19c Task 1; SK 4.1, 4.2, 9.1): the approved Vanguard kit, and what the loader
/// refuses. What the kit rules of SK 9.2 refuse loads, and is <see cref="V21CheckTests"/>'s.
/// </summary>
public class KitRecordTests
{
    [Fact]
    public void The_Vanguard_kit_is_the_approved_one()
    {
        var kit = Assert.Single(ItemFixtures.Repository().All<KitDefinition>());

        Assert.Equal((KitsFile, "kit.vanguard", KitOwnerKind.Class, "class.vanguard"), (kit.File, kit.Id, kit.OwnerKind, kit.ClassId));
        Assert.Equal(new KitSet("item.weapon.warhammer", "item.shield.shield"), kit.SetA);
        Assert.Equal(new KitSet("item.weapon.greataxe", null), kit.SetB);
        Assert.Equal("item.armour.chain_mail", kit.Armour);
        Assert.Equal([new KitBeltEntry("item.potion.healing", 2)], kit.Belt.ToArray());
        Assert.Equal((15, 16), (kit.CoinStart, kit.AcFloor));
    }

    /// <summary>A class without a kit loads (the run start refuses it by name), so the repository's own is pinned here.</summary>
    [Fact]
    public void Every_built_class_has_one_kit()
    {
        var content = ItemFixtures.Repository();
        Assert.Equal(
            content.All<ClassDefinition>().Select(c => c.Id),
            content.All<KitDefinition>().Select(k => k.ClassId).Order(StringComparer.Ordinal));

        var rules = ClassFixtures.Rules;
        Assert.Equal("kit.vanguard", rules.FindKitOf(ClassFixtures.VanguardId)!.Id);
        Assert.Null(rules.FindKitOf("class.nobody"));
        Assert.Null(RulesContext.Empty.FindKitOf(ClassFixtures.VanguardId));
    }

    /// <summary>
    /// SK 4.2: each set's verb is on-hit, which the Vanguard's Practised Hand reads (VG 7.10). The check of it is M1-21's, where
    /// the feature's record ships; until then this pins the content.
    /// </summary>
    [Fact]
    public void Both_Vanguard_sets_carry_an_on_hit_verb()
    {
        var rules = ClassFixtures.Rules;
        var kit = rules.FindKitOf(ClassFixtures.VanguardId)!;
        VerbDefinition Verb(string item) => rules.FindVerb(rules.FindItem(item)!.Weapon!.Verb)!;

        Assert.Equal(("verb.push", VerbTrigger.OnHit), (Verb(kit.SetA.Main).Id, Verb(kit.SetA.Main).Trigger));
        Assert.Equal(("verb.cleave", VerbTrigger.OnHit), (Verb(kit.SetB.Main).Id, Verb(kit.SetB.Main).Trigger));
    }

    [Fact]
    public void The_kit_kind_is_rules_content_that_generation_does_not_read()
    {
        var files = ContentKinds.All.Select(k => k.FileName).ToArray();
        int at = Array.IndexOf(files, KitsFile);
        Assert.Equal((ClassesKind.File, OptionsKind.File), (files[at - 1], files[at + 1]));

        var kind = ContentKinds.All[at];
        Assert.Equal((true, false, "kits"), (kind.IdsAreContentIds, kind.ReadByGeneration, kind.ArrayName));
        Assert.False(kind is INamedRecordSource); // an M1 kit has no name (SK 10)
    }

    [Theory]
    [InlineData("\"id\": \"kit.vanguard\"", "\"id\": \"vanguard\"", "id", "\"vanguard\" does not start with \"kit.\"")]
    [InlineData("\"classId\": \"class.vanguard\"", "\"classId\": \"vanguard\"", "classId", "\"vanguard\" does not start with \"class.\"")]
    [InlineData("\"classId\": \"class.vanguard\"", "\"classId\": \"class.nobody\"", "classId", "\"class.nobody\" names no record of classes/classes.json")]
    [InlineData("\"classId\": \"class.vanguard\",", "", "classId", "the field is missing")]
    [InlineData("\"ownerKind\": \"class\"", "\"ownerKind\": \"companion\"", "ownerKind", "companion kits arrive with M2-21")]
    [InlineData("\"ownerKind\": \"class\"", "\"ownerKind\": \"boon\"", "ownerKind", "unknown KitOwnerKind \"boon\"")]
    [InlineData(SetB, "\"B\": null", "sets.B", "the field is missing")]
    [InlineData(SetB, "\"B\": {}", "sets.B.main", "the field is missing")]
    [InlineData("\"main\": \"item.weapon.greataxe\"", "\"main\": \"weapon.greataxe\"", "sets.B.main", "\"weapon.greataxe\" does not start with \"item.\"")]
    [InlineData("\"main\": \"item.weapon.greataxe\"", "\"main\": \"item.weapon.nothing\"", "sets.B.main", "\"item.weapon.nothing\" names no record of items/items.json")]
    [InlineData("\"off\": \"item.shield.shield\"", "\"off\": \"item.shield.nothing\"", "sets.A.off", "\"item.shield.nothing\" names no record of items/items.json")]
    [InlineData(ArmourLine + ",", "", "armour", "the field is missing")]
    [InlineData(ArmourLine, "\"armour\": \"item.armour.nothing\"", "armour", "\"item.armour.nothing\" names no record of items/items.json")]
    [InlineData(ArmourLine, "\"armour\": \"item.shield.shield\"", "armour", "\"item.shield.shield\" is not armour")]
    [InlineData(BeltLine + ",", "", "belt", "the field is missing")]
    [InlineData("\"item\": \"item.potion.healing\"", "\"item\": \"item.potion.nothing\"", "belt[0].item", "\"item.potion.nothing\" names no record of items/items.json")]
    [InlineData("\"count\": 2", "\"count\": -1", "belt[0].count", "the value is -1; it is at least 1")]
    [InlineData("\"count\": 2", "\"count\": 0", "belt[0].count", "the value is 0; it is at least 1")]
    [InlineData("\"count\": 2", "\"count\": 4", "belt[0].count", "the count is 4; a stack of \"item.potion.healing\" holds 3")]
    [InlineData("\"item\": \"item.potion.healing\"", "\"item\": \"item.weapon.dagger\"", "belt[0].item", "\"item.weapon.dagger\" is not beltable")]
    [InlineData("\"count\": 2}", "\"count\": 1}, {\"item\": \"item.potion.healing\", \"count\": 1}", "belt[1].item", "\"item.potion.healing\" is already on the belt")]
    [InlineData("\"coinStart\": 15", "\"coinStart\": -1", "coinStart", "the value is -1; it is at least 0")]
    [InlineData("\"acFloor\": 16", "\"acFloor\": 0", "acFloor", "the value is 0; it is at least 1")]
    public void Kit_refusals(string from, string to, string key, string says) =>
        RefusedSaying(KitsFile, "$.kits[0]." + key, says, Kit(from, to));

    /// <summary>
    /// Every key of SK 9.1 that no step reads yet, and the two a kit never has (SK 4.2: empty pack, no trinket; the refusal half
    /// of V21 (c)), is an unknown property (M1-19a plan call 10).
    /// </summary>
    [Theory]
    [InlineData("creationPickId", "\"pick.x\"")]
    [InlineData("companionKitId", "\"kit.x\"")]
    [InlineData("namedPiece", "{}")]
    [InlineData("kitLineKeys", "{}")]
    [InlineData("oddmentPoolId", "\"pool.x\"")]
    [InlineData("level3SpareHintKey", "\"x\"")]
    [InlineData("level3SpareHintFamilies", "[]")]
    [InlineData("accentIds", "{}")]
    [InlineData("lootLanes", "[]")]
    [InlineData("chassisOnly", "true")]
    [InlineData("pack", "[]")]
    [InlineData("trinket", "\"item.trinket.x\"")]
    public void A_key_that_nothing_reads_is_refused(string key, string value) =>
        RefusedSaying(KitsFile, "$.kits[0]." + key, "could not be mapped", Kit("\"acFloor\": 16", $"\"acFloor\": 16, \"{key}\": {value}"));

    [Fact]
    public void A_fallback_only_set_is_refused() =>
        RefusedSaying(
            KitsFile, "$.kits[0].sets.B.fallbackOnly", "could not be mapped", Kit(SetB, SetB.Replace("}", ", \"fallbackOnly\": true}", StringComparison.Ordinal)));

    [Fact]
    public void A_class_has_one_kit() =>
        RefusedSaying(
            KitsFile, "$.kits[1].classId", "\"class.vanguard\" already has the kit \"kit.vanguard\"",
            (KitsFile, text =>
            {
                string record = text[text.IndexOf("{\"id\"", StringComparison.Ordinal)..text.LastIndexOf(']')].TrimEnd();
                return "{\"kits\": [" + record + ", " + record.Replace("kit.vanguard", "kit.other", StringComparison.Ordinal) + "]}";
            }));

    /// <summary>
    /// The potions of a stack are created one by one in the next free belt slot and merged, so a full belt has no room for a
    /// second dose (SK 4.1).
    /// </summary>
    [Fact]
    public void A_kit_keeps_a_belt_slot_free_for_the_doses_it_merges()
    {
        var slots = Swap(InventoryKind.File, "\"beltSlots\": 2", "\"beltSlots\": 1");
        RefusedSaying(KitsFile, "$.kits[0].belt", "the kit needs 2 belt slots, the one its doses are merged from included; beltSlots is 1", slots);
        Assert.NotNull(ContentLoader.Load(ItemFixtures.EditedRepository(slots, Kit("\"count\": 2", "\"count\": 1"))));
    }

    /// <summary>
    /// The kits resolve before the items (the order of the file names), so the rule that a consumable has a kind is not yet
    /// checked when the belt is, and the stack size asks for the kind.
    /// </summary>
    [Fact]
    public void A_belt_consumable_without_a_kind_is_refused_at_the_belt() =>
        RefusedSaying(
            KitsFile, "$.kits[0].belt[0].item", "\"item.potion.healing\" is a consumable without a kind",
            Swap(ItemsKind.File, "\"category\": \"consumable\", \"kind\": \"potion\"", "\"category\": \"consumable\""));

    [Fact]
    public void Coin_and_AC_floor_may_be_absent_so_that_a_check_reports_them()
    {
        var kit = ItemFixtures.RepositoryWith(Kit(",\n   \"coinStart\": 15,\n   \"acFloor\": 16", "")).Find<KitDefinition>("kit.vanguard")!;
        Assert.Equal((null, null), (kit.CoinStart, kit.AcFloor));
    }
}
