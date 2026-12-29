using System.Text.RegularExpressions;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Validation;
using Dungeon.Core.Validation.Checks;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;
using static Dungeon.Core.Tests.KitFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-19c Task 3: the V21 <c>StartingKits</c> static checks (SK 9.2 (a) to (e)). Each fixture loads, and is run through all
/// ten checks: <see cref="Fails"/> asserts the whole list, so no other check fires and none throws.
/// </summary>
public class V21CheckTests
{
    private static readonly IStaticCheck[] Checks =
        [.. StaticChecks.All.Where(c => c.Id.Value.StartsWith("V21.", StringComparison.Ordinal))];

    private const string Trinket = """{"id": "item.trinket.button", "family": "family.button", "category": "trinket", "rarity": "mundane", "size": 1, "equip": {"slot": "trinket"}, "beltable": false}""";
    private const string TrinketFamily = """{"id": "family.button", "category": "trinket"}""";
    private const string Tonic = """{"id": "item.tonic.bitters", "family": "family.tonic", "category": "consumable", "kind": "tonic", "rarity": "common", "size": 1, "equip": {"slot": "none"}, "beltable": true}""";
    private const string TonicFamily = """{"id": "family.tonic", "category": "consumable"}""";

    private static readonly (string, Func<string, string>)[] WithTrinket =
        [Append(ItemsKind.File, Trinket), Append(FamiliesKind.File, TrinketFamily), Named("item.trinket.button")];

    private static readonly (string, Func<string, string>)[] WithTonic =
        [Append(ItemsKind.File, Tonic), Append(FamiliesKind.File, TonicFamily), Named("item.tonic.bitters")];

    private static (string, Func<string, string>) Named(string id) =>
        Append("strings/en.json", $$"""{"key": "{{id}}.name", "text": "Fixture", "field": "name"}""");

    private static ContentSet Load(params (string File, Func<string, string> Edit)[] edits) =>
        ContentLoader.Load(ItemFixtures.EditedRepository(edits));

    private static void Fails((string, Func<string, string>)[] edits, params (string Id, string Key, string Problem)[] expected)
    {
        var content = Load(edits);
        Assert.Equal(
            expected.Select(e => new CheckFailure(new CheckId("V21." + e.Id), KitsKind.File, e.Key, e.Problem)),
            Checks.SelectMany(c => c.Run(content)));
    }

    [Theory]
    [InlineData("V21.KitMundane")]
    [InlineData("V21.KitHealing")]
    [InlineData("V21.KitNoTrinket")]
    [InlineData("V21.KitCoin")]
    [InlineData("V21.KitSetLegal")]
    [InlineData("V21.KitTrained")]
    [InlineData("V21.KitTwoTypes")]
    [InlineData("V21.KitVerbPerSet")]
    [InlineData("V21.KitHasFallbackDamage")]
    [InlineData("V21.KitAcFloor")]
    public void Each_V21_check_is_registered_and_passes_on_the_repository_content(string id)
    {
        var check = Assert.Single(StaticChecks.All, c => c.Id.Value == id);
        var row = Catalogue.Content.Find<CheckRow>(id)!;
        Assert.Equal((Phase.S, "build", "pr", "M1", "starting kits"), (row.Phase, row.Class, row.CiTier, row.Wave, row.Owner));
        Assert.Empty(check.Run(Catalogue.Content));
        Assert.Equal(10, Checks.Length);
    }

    // A result is cached by the digest of the files a check declares, so each names every file it looks at.
    [Fact]
    public void Each_check_declares_the_files_it_reads()
    {
        string[] Reads(string id) => [.. Checks.Single(c => c.Id.Value == "V21." + id).Reads];
        Assert.Equal([KitsKind.File, ItemsKind.File], Reads("KitMundane"));
        Assert.Equal([KitsKind.File, ItemsKind.File, InventoryKind.File], Reads("KitHealing"));
        Assert.Equal([KitsKind.File, ItemsKind.File], Reads("KitNoTrinket"));
        Assert.Equal([KitsKind.File], Reads("KitCoin"));
        Assert.All(Checks.OfType<KitRulesCheck>(), c => Assert.Equal(RulesContext.ContentFiles.ToArray(), c.Reads.ToArray()));
        Assert.Equal(6, Checks.OfType<KitRulesCheck>().Count());
    }

    // --- (a) ---

    [Fact]
    public void A_notable_weapon_fails_KitMundane() =>
        Fails(
            [Kit("\"main\": \"item.weapon.warhammer\"", "\"main\": \"item.weapon.gatebreaker\"")],
            ("KitMundane", "$.kits[0].sets.A.main", "\"item.weapon.gatebreaker\" is not a mundane item; a kit's weapons, shield and armour are."));

    [Fact]
    public void A_notable_armour_fails_KitMundane() =>
        Fails(
            OtherKit("item.armour.duskleather_jerkin", potions: 2),
            ("KitMundane", "$.kits[1].armour", "\"item.armour.duskleather_jerkin\" is not a mundane item; a kit's weapons, shield and armour are."));

    // --- (b) ---

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void Another_number_of_potions_fails_KitHealing(int count) =>
        Fails(
            [Kit("\"count\": 2", $"\"count\": {count}")],
            ("KitHealing", "$.kits[0].belt[0].count", $"the kit has {count} healing potions; heroKitPotions is 2."));

    [Fact]
    public void KitHealing_reads_the_number_from_the_tuning() =>
        Fails(
            [Swap(InventoryKind.File, "\"heroKitPotions\": 2", "\"heroKitPotions\": 3")],
            ("KitHealing", "$.kits[0].belt[0].count", "the kit has 2 healing potions; heroKitPotions is 3."));

    [Fact]
    public void An_empty_belt_fails_KitHealing() =>
        Fails(
            [Kit(BeltLine, "\"belt\": []")],
            ("KitHealing", "$.kits[0].belt", "the belt holds 0 stacks; a hero's kit has one belt slot of healing potions."));

    /// <summary>The second entry must be another beltable item, and none ships; one dose of each leaves no merge to make room for.</summary>
    [Fact]
    public void A_second_belt_slot_fails_KitHealing() =>
        Fails(
            [
                .. WithTonic, Swap(InventoryKind.File, "\"heroKitPotions\": 2", "\"heroKitPotions\": 1"),
                Kit(BeltLine, "\"belt\": [{\"item\": \"item.potion.healing\", \"count\": 1}, {\"item\": \"item.tonic.bitters\", \"count\": 1}]"),
            ],
            ("KitHealing", "$.kits[0].belt", "the belt holds 2 stacks; a hero's kit has one belt slot of healing potions."),
            ("KitHealing", "$.kits[0].belt[1].item", "\"item.tonic.bitters\" is not a healing potion."));

    [Fact]
    public void Another_consumable_fails_KitHealing() =>
        Fails(
            [.. WithTonic, Kit(BeltLine, "\"belt\": [{\"item\": \"item.tonic.bitters\", \"count\": 1}]")],
            ("KitHealing", "$.kits[0].belt[0].item", "\"item.tonic.bitters\" is not a healing potion."));

    // --- (c) ---

    [Theory]
    [InlineData("\"coinStart\": 15", "\"coinStart\": 14", "14")]
    [InlineData("\"coinStart\": 15", "\"coinStart\": 0", "0")]
    [InlineData("\"coinStart\": 15,", "", "missing")]
    public void Another_coin_fails_KitCoin(string from, string to, string found) =>
        Fails([Kit(from, to)], ("KitCoin", "$.kits[0].coinStart", $"coinStart is {found}; a hero's kit has 15."));

    /// <summary>A trinket in a hand loads. It is no weapon either, so the set is illegal and has no verb, and nothing throws.</summary>
    [Fact]
    public void A_trinket_fails_KitNoTrinket() =>
        Fails(
            [.. WithTrinket, Kit(SetB, "\"B\": {\"main\": \"item.trinket.button\"}")],
            ("KitNoTrinket", "$.kits[0].sets.B.main", "\"item.trinket.button\" is a trinket; a kit has none."),
            ("KitSetLegal", "$.kits[0].sets.B", "\"item.trinket.button\" is not a legal set: WrongHand (W 11.1)."),
            ("KitTwoTypes", "$.kits[0].sets", "the weapons deal 1 physical damage types; a kit has at least 2."),
            ("KitVerbPerSet", "$.kits[0].sets.B", "no weapon of the set has a verb that works in its hand."));

    // --- (d) ---

    [Fact]
    public void A_shield_beside_a_two_handed_weapon_fails_KitSetLegal() =>
        Fails(
            [Kit("\"main\": \"item.weapon.greataxe\"", "\"main\": \"item.weapon.greataxe\", \"off\": \"item.shield.shield\"")],
            ("KitSetLegal", "$.kits[0].sets.B", "\"item.weapon.greataxe\" beside \"item.shield.shield\" is not a legal set: HandBlocked (W 11.1)."));

    [Theory]
    [InlineData("\"armourTraining\": \"heavy\"", "\"armourTraining\": \"medium\"", "armour", "item.armour.chain_mail")]
    [InlineData("\"shields\": true", "\"shields\": false", "sets.A.off", "item.shield.shield")]
    public void Untrained_armour_or_shield_fails_KitTrained(string from, string to, string key, string item) =>
        Fails([Swap(ClassesKind.File, from, to)], ("KitTrained", "$.kits[0]." + key, $"\"class.vanguard\" is not trained in \"{item}\"."));

    [Fact]
    public void Untrained_weapons_fail_KitTrained_alone() =>
        Fails(
            [Swap(ClassesKind.File, "\"martial\": \"all\"", "\"martial\": \"none\"")],
            ("KitTrained", "$.kits[0].sets.A.main", "\"class.vanguard\" is not trained in \"item.weapon.warhammer\"."),
            ("KitTrained", "$.kits[0].sets.B.main", "\"class.vanguard\" is not trained in \"item.weapon.greataxe\"."));

    private static readonly (string, Func<string, string>) StrengthZero = Swap(
        ClassesKind.File,
        "\"suggestedArray\": {\"strength\": 3, \"dexterity\": -1, \"constitution\": 2, \"intelligence\": 0,",
        "\"suggestedArray\": {\"strength\": 0, \"dexterity\": -1, \"constitution\": 2, \"intelligence\": 3,");

    [Fact]
    public void Strain_at_the_suggested_array_fails_KitTrained_alone() =>
        Fails(
            [StrengthZero],
            ("KitTrained", "$.kits[0].sets.B.main", "\"item.weapon.greataxe\" strains a Strength of 0."),
            ("KitTrained", "$.kits[0].armour", "\"item.armour.chain_mail\" strains a Strength of 0."));

    [Fact]
    public void One_damage_type_fails_KitTwoTypes() =>
        Fails(
            [Kit(SetB, "\"B\": {\"main\": \"item.weapon.greatclub\"}")],
            ("KitTwoTypes", "$.kits[0].sets", "the weapons deal 1 physical damage types; a kit has at least 2."));

    /// <summary>SK 2.3 F10's own case: a dagger alone, whose Nick needs an off hand.</summary>
    [Fact]
    public void A_dagger_alone_fails_KitVerbPerSet() =>
        Fails(
            [Kit(SetB, "\"B\": {\"main\": \"item.weapon.dagger\"}")],
            ("KitVerbPerSet", "$.kits[0].sets.B", "no weapon of the set has a verb that works in its hand."));

    /// <summary>VG 7.10: both sets carry an on-hit verb, since Practised Hand applies its line. Skewer's is one; Parry is a guard.</summary>
    [Fact]
    public void A_set_without_an_on_hit_verb_fails_KitVerbPerSet() =>
        Fails(
            [Kit(SetB, "\"B\": {\"main\": \"item.weapon.longsword\"}")],
            ("KitVerbPerSet", "$.kits[0].sets.B", "no weapon of the set has an on-hit verb with a payable Empower line, which \"feature.vanguard.practised_hand\" applies."));

    [Fact]
    public void No_fallback_damage_type_fails_KitHasFallbackDamage() =>
        Fails(
            [Swap(ClassesKind.File, "\"fallbackDamageTypes\": [\"bludgeoning\", \"slashing\"]", "\"fallbackDamageTypes\": [\"piercing\"]")],
            ("KitHasFallbackDamage", "$.kits[0].sets", "no weapon deals a fallback damage type of \"class.vanguard\"."));

    // --- (e) ---

    [Theory]
    [InlineData("\"acFloor\": 16", "\"acFloor\": 10", "acFloor is 10; it is at least 11, the lowest AC a party member may have (AR-20).")]
    [InlineData(",\n   \"acFloor\": 16", "", "acFloor is missing; it is at least 11, the lowest AC a party member may have (AR-20).")]
    [InlineData("\"acFloor\": 16", "\"acFloor\": 19", "the better set has AC 18, below the kit's 19.")]
    public void An_acFloor_too_low_missing_or_not_reached_fails_KitAcFloor(string from, string to, string problem) =>
        Fails([Kit(from, to)], ("KitAcFloor", "$.kits[0].acFloor", problem));

    /// <summary>Only a kit whose AC reads Dexterity can fail this clause alone: heavy armour gives one AC in all arrangements.</summary>
    [Fact]
    public void An_arrangement_below_eleven_fails_KitAcFloor() =>
        Fails(
            [.. OtherKit(potions: 2, acFloor: 11), Swap(ArmourKind.File, "\"light\": [12,", "\"light\": [11,")],
            ("KitAcFloor", "$.kits[1].acFloor", "with the array (0, -1, +1, +1, +2, +3) the better set has AC 10, below 11."));

    /// <summary>
    /// The M1-19a carry, "KitAcFloor only when KitSetLegal and KitTrained would pass": the runner orders checks by id and shows none
    /// another's result, so KitAcFloor asks itself. The number is asked all the same.
    /// </summary>
    [Fact]
    public void KitAcFloor_asks_the_AC_only_of_a_legal_trained_kit()
    {
        var floor = Kit("\"acFloor\": 16", "\"acFloor\": 19");
        string[] AcFloorOf(params (string, Func<string, string>)[] edits) =>
            [.. Checks.Single(c => c.Id.Value == "V21.KitAcFloor").Run(Load(edits)).Select(f => f.Problem)];

        Assert.Empty(AcFloorOf(floor, Swap(ClassesKind.File, "\"shields\": true", "\"shields\": false")));
        Assert.Empty(AcFloorOf(floor, Swap(ClassesKind.File, "\"martial\": \"all\"", "\"martial\": \"none\"")));
        Assert.Empty(AcFloorOf(floor, StrengthZero));
        Assert.Empty(AcFloorOf(floor, Kit(SetB, "\"B\": {\"main\": \"item.potion.healing\"}")));
        Assert.Equal(
            ["acFloor is 10; it is at least 11, the lowest AC a party member may have (AR-20)."],
            AcFloorOf(Kit("\"acFloor\": 16", "\"acFloor\": 10"), Swap(ClassesKind.File, "\"shields\": true", "\"shields\": false")));
    }

    // --- The shared parts ---

    /// <summary>
    /// The 19a carry: content that loads and that <see cref="RulesContext.Create"/> refuses is a failure at the kit, never a throw
    /// out of a check. The other four checks do not build the rules.
    /// </summary>
    [Fact]
    public void Content_the_rules_refuse_is_one_failure_a_check()
    {
        var content = Load(RulesRefused);
        string message = Assert.Throws<ContentLoadException>(() => RulesContext.Create(content)).Message;

        var failures = Checks.SelectMany(c => c.Run(content)).ToArray();
        Assert.Equal(Checks.OfType<KitRulesCheck>().Select(c => c.Id), failures.Select(f => f.Check));
        Assert.All(failures, f => Assert.Equal(
            (KitsKind.File, "$.kits", "the rules cannot be built from this content: " + message), (f.File, f.Field, f.Problem)));
    }

    // An effect on a number that is not one: the loader does not know the numbers, the rules do.
    private static readonly (string, Func<string, string>) RulesRefused = (
        "effects/effects.json",
        _ => "{\"effects\": [" + ContestKit.Def("trait.x", "trait", "{\"target\": \"nothing\", \"add\": 1}") + "]}");

    [Fact]
    public void Content_without_kits_passes()
    {
        ContentSet WithoutKits(params (string File, Func<string, string> Edit)[] edits) =>
            ContentLoader.Load([.. ItemFixtures.EditedRepository(edits).Where(f => f.Name != KitsKind.File)]);

        Assert.All(Checks, c => Assert.Empty(c.Run(WithoutKits())));
        Assert.All(Checks, c => Assert.Empty(c.Run(WithoutKits(RulesRefused)))); // no kit, so the rules are not built
    }

    // --- The README table ---

    [Fact]
    public void Every_V21_M1_clause_is_a_check_a_refusal_or_a_named_deferral()
    {
        var lines = File.ReadAllLines(Path.Combine(RepoRoot.Find(), "docs", "roadmap", "README.md"));
        int start = Array.FindIndex(lines, l => l.StartsWith("### V21 (a) to (e) on the M1 data", StringComparison.Ordinal));
        Assert.True(start >= 0, "The README has no V21 table.");
        var rows = lines
            .Skip(start + 1)
            .TakeWhile(l => !l.StartsWith('#'))
            .Where(l => l.StartsWith("| ", StringComparison.Ordinal))
            .Skip(1)
            .Select(l => l.Trim().Trim('|').Split('|').Select(c => c.Trim()).ToArray())
            .ToArray();

        // SK 9.2's M1 clauses, in its order: a missing or repeated clause fails.
        Assert.Equal(
            [
                ("(a) `KitMundane`", "check"), ("(b) `KitHealing`, hero", "check + refusal"), ("(b) `KitHealing`, recruit", "deferral"),
                ("(c) `KitNoTrinket`", "check + refusal"), ("(c) `KitPackEmpty`", "refusal"), ("(c) `KitCoin`, hero", "check + refusal"),
                ("(c) `KitCoin`, companion", "deferral"), ("(d) `KitSetLegal`", "check"), ("(d) `KitTrained`", "check"),
                ("(d) `KitTwoTypes`", "check"), ("(d) `KitVerbPerSet`", "check"), ("(d) `KitVerbPerSet`, on-hit", "check"),
                ("(d) `KitVerbPerSet`, focus and `fallbackOnly`", "deferral"), ("(d) `KitHasFallbackDamage`", "check"),
                ("(e) `KitAcFloor`, the number", "check + refusal"), ("(e) `KitAcFloor`, suggested", "check"),
                ("(e) `KitAcFloor`, arrangements", "check"),
            ],
            rows.Select(r => (r[0], r[2])));

        var named = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            Assert.Equal(4, row.Length);
            Assert.All(row, cell => Assert.False(string.IsNullOrWhiteSpace(cell)));
            var ids = Regex.Matches(row[3], @"`(V21\.[A-Za-z0-9]+)`").Select(m => m.Groups[1].Value).ToArray();
            Assert.Equal(row[2].Contains("check", StringComparison.Ordinal), ids.Length > 0);
            Assert.Equal(row[2] == "deferral", Regex.IsMatch(row[3], "^M(2-09|2-21) "));
            Assert.All(ids, id => Assert.Contains("`" + id["V21.".Length..] + "`", row[0], StringComparison.Ordinal)); // its own clause's check
            named.UnionWith(ids);
        }

        Assert.Equal(Checks.Select(c => c.Id.Value).Order(StringComparer.Ordinal), named.Order(StringComparer.Ordinal));
    }
}
