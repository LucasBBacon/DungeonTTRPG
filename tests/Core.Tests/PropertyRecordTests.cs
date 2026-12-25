using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Canonical;
using Dungeon.Core.Combat;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// The property records, <c>items/properties.json</c> (M1-16e-1 Task 2; lead's calls 2, 3, 5, 6, 7, 9, 11 and 12, owner
/// answer 18): the 52 M1 <c>prop.*</c> records (the 34 weapon records of W 18.2, 18.3 and 18.4 and, from M1-17d-1, the 18
/// armour and shield records of AR 14.2-14.5, which <c>ArmourPropertyRecordTests</c> reads in detail), their strings, the
/// load refusals, the code list of properties carried out of M1 and the rarity budgets. Every refusal names its file and
/// JSON path (MAIN 6.5).
/// </summary>
public class PropertyRecordTests
{
    private const string File = PropertiesKind.File;

    // M1-17d-1 Task 2: the 18 armour and shield records (AR 14.2-14.5) join the 34 weapon records.
    private static readonly string[] Ids =
    [
        "prop.adamant",
        "prop.binding_parry",
        "prop.converted_bludgeoning",
        "prop.converted_piercing",
        "prop.converted_slashing",
        "prop.deflect",
        "prop.double_ring",
        "prop.driving",
        "prop.driving_graze",
        "prop.edge_acid",
        "prop.edge_cold",
        "prop.edge_fire",
        "prop.edge_lightning",
        "prop.edge_necrotic",
        "prop.edge_radiant",
        "prop.fan_throw",
        "prop.far_flight",
        "prop.fitted",
        "prop.floorer",
        "prop.forestroke",
        "prop.forewarned",
        "prop.ghost_step",
        "prop.hailguard",
        "prop.heavy_push",
        "prop.keep_back",
        "prop.kiters_step",
        "prop.long_haft",
        "prop.long_skewer",
        "prop.low_stance",
        "prop.lunge_guard",
        "prop.lunging",
        "prop.muffled",
        "prop.paired_throw",
        "prop.parrying",
        "prop.proof_acid",
        "prop.proof_cold",
        "prop.proof_fire",
        "prop.proof_lightning",
        "prop.proof_necrotic",
        "prop.proof_radiant",
        "prop.quick_lunge",
        "prop.quickdraw",
        "prop.raise",
        "prop.reaping",
        "prop.ricochet",
        "prop.settled_aim",
        "prop.shadowed",
        "prop.short_grip",
        "prop.spiked_boss",
        "prop.thunderous",
        "prop.unbowed",
        "prop.wide_cleave",
    ];

    // --- The repository content ---

    [Fact]
    public void Every_M1_property_loads()
    {
        var content = ItemFixtures.Repository();
        var properties = content.All<PropertyDefinition>();

        // M1-17d-1 Task 2: the 18 armour and shield records (AR 14.2-14.5).
        Assert.Equal(52, properties.Length);
        Assert.Equal(Ids.Order(StringComparer.Ordinal).ToArray(), Ids);
        Assert.Equal(Ids, properties.Select(p => p.Id).ToArray());

        // The file itself is ordinal by id.
        Assert.Equal(Ids, content.RecordsIn(File).Select(r => r.Id).ToArray());
        Assert.All(properties, p => Assert.Equal(File, p.File));
        Assert.All(properties, p => Assert.Equal(Wave.M1, p.Wave));

        var longHaft = Property("prop.long_haft");
        Assert.Equal(new ReachUp(2, 3), longHaft.ReachUp);
        Assert.Equal(["polearm", "spear"], longHaft.Eligible!.FamilyTags.ToArray());
        Assert.Equal([EffectKind.ReachUp], longHaft.EffectKinds.ToArray());

        var farFlight = Property("prop.far_flight");
        Assert.Equal(new PropertyBand(4, 3), farFlight.Bands!.At(0));
        Assert.Equal(new PropertyBand(6, 4), farFlight.Bands.At(1));
        Assert.Equal(new PropertyBand(8, 5), farFlight.Bands.At(2));
        Assert.Equal(20, farFlight.RangeUp!.Cap);

        var settledAim = Property("prop.settled_aim");
        Assert.Equal(PropertyTable.Verb, settledAim.Table);
        Assert.Equal("verb.aim", settledAim.Verb);
        Assert.Equal(1, settledAim.AimMaxMoved);
        Assert.Empty(settledAim.EffectKinds);

        Assert.Equal(1, Property("prop.quick_lunge").LungeMinMoved);
        Assert.Equal("verb.lunge", Property("prop.quick_lunge").Verb);

        var thunderous = Property("prop.thunderous");
        Assert.Equal(PropertyTable.WeaponMajor, thunderous.Table);
        Assert.Equal(2, thunderous.Value);
        // M1-17d-1 Task 2: Muffled and the six element-proof records are armourMajor, value 2 (AR 14.3).
        Assert.All(
            properties.Where(p => p.Id != "prop.thunderous" && p.Id != "prop.muffled" && !p.Id.StartsWith("prop.proof_", StringComparison.Ordinal)),
            p => Assert.Equal(1, p.Value));
        Assert.Equal(8, properties.Count(p => p.Value == 2));

        var converted = Property("prop.converted_bludgeoning");
        Assert.Equal(TypeChangeMode.Whole, converted.TypeChange!.Mode);
        Assert.Equal([DamageType.Bludgeoning], converted.TypeChange.DamageTypes.ToArray());
        var edge = Property("prop.edge_fire");
        Assert.Equal(TypeChangeMode.LargestDie, edge.TypeChange!.Mode);
        Assert.Equal([DamageType.Fire], edge.TypeChange.DamageTypes.ToArray());

        // Every type record names one type, so no M1 record is a per-attack type choice (lead's call 11).
        Assert.All(properties.Where(p => p.TypeChange is not null), p => Assert.Single(p.TypeChange!.DamageTypes));

        // Lead's call 6: Quickdraw is always on (no charge tag) with no kinds.
        var quickdraw = Property(PropertyRules.QuickdrawId);
        Assert.Equal([PropertyTest.Economy], quickdraw.Test.ToArray());
        Assert.Empty(quickdraw.EffectKinds);

        foreach (var p in properties)
        {
            Assert.Equal(StringField.Name, content.Find<StringEntry>(p.Id + ".name")?.Field);
            Assert.Equal(StringField.Line, content.Find<StringEntry>(p.Id + ".text")?.Field);
        }

        Assert.Equal("Settled Aim", content.Find<StringEntry>("prop.settled_aim.name")!.Text);
        Assert.Equal("Converted (bludgeoning)", content.Find<StringEntry>("prop.converted_bludgeoning.name")!.Text);
        Assert.Equal("Edge (fire)", content.Find<StringEntry>("prop.edge_fire.name")!.Text);
    }

    [Fact]
    public void Every_carried_property_has_a_record()
    {
        var content = ItemFixtures.Repository();

        Assert.Equal(13, PropertyRules.NotInM1.Length);
        Assert.Equal(PropertyRules.NotInM1.Order(StringComparer.Ordinal).ToArray(), PropertyRules.NotInM1.ToArray());
        Assert.All(PropertyRules.NotInM1, id => Assert.NotNull(content.Find<PropertyDefinition>(id)));
    }

    [Fact]
    public void FindProperty_reads_the_records()
    {
        var rules = RulesContext.Create(ItemFixtures.Repository());

        Assert.Equal(new ReachUp(2, 3), rules.FindProperty("prop.long_haft")!.ReachUp);
        Assert.Null(rules.FindProperty("prop.none"));
        Assert.Null(RulesContext.Empty.FindProperty("prop.long_haft"));
    }

    [Fact]
    public void The_properties_kind_is_a_content_id_kind_not_read_by_generation()
    {
        var kind = new PropertiesKind();

        Assert.Equal("items/properties.json", kind.FileName);
        Assert.Equal("properties", kind.ArrayName);
        Assert.True(kind.IdsAreContentIds);
        Assert.False(kind.ReadByGeneration);

        var names = ContentKinds.All.Select(k => k.FileName).ToArray();
        int at = Array.IndexOf(names, File);
        Assert.Equal((ItemsKind.File, VerbsKind.File), (names[at - 1], names[at + 1]));
    }

    // --- The refusals ---

    [Fact]
    public void A_property_without_a_test_tag_is_refused() =>
        Refused("prop.forestroke", "\"test\": [\"charge\"]", "\"test\": []", "test");

    [Fact]
    public void A_repeated_test_tag_is_refused() =>
        Refused("prop.forestroke", "\"test\": [\"charge\"]", "\"test\": [\"charge\", \"charge\"]", "test[1]");

    [Fact]
    public void A_verb_table_record_must_name_a_verb()
    {
        Refused("prop.floorer", "\"verb\": \"verb.topple\", ", string.Empty, "verb");
        Refused("prop.forestroke", "\"table\": \"weaponMinor\", ", "\"table\": \"weaponMinor\", \"verb\": \"verb.push\", ", "verb");
    }

    [Fact]
    public void A_verb_naming_no_verb_record_is_refused()
    {
        // M1-16e-1 Task 6: the notables. Bonebreaker Mace holds Floorer, so a Floorer naming no verb makes it ineligible
        // and the items file is refused first; Driving is on no notable.
        Assert.DoesNotContain(Catalogue.Content.All<ItemDefinition>(), i => i.Properties.Contains("prop.driving", StringComparer.Ordinal));
        Refused("prop.driving", "\"verb\": \"verb.push\"", "\"verb\": \"verb.none\"", "verb");
    }

    [Fact]
    public void A_major_property_is_worth_2()
    {
        Refused("prop.thunderous", "\"value\": 2", "\"value\": 1", "value");
        Refused("prop.forestroke", "\"value\": 1", "\"value\": 2", "value");
    }

    [Fact]
    public void An_unknown_effect_kind_is_refused() =>
        Refused("prop.forestroke", "\"effectKinds\": [\"advantage\"]", "\"effectKinds\": [\"economy\"]", "effectKinds[0]");

    [Fact]
    public void A_repeated_effect_kind_is_refused() =>
        Refused("prop.forestroke", "\"effectKinds\": [\"advantage\"]", "\"effectKinds\": [\"advantage\", \"advantage\"]", "effectKinds[1]");

    [Fact]
    public void An_absent_effectKinds_is_refused() =>
        Refused("prop.floorer", ", \"effectKinds\": []", string.Empty, "effectKinds");

    [Fact]
    public void An_id_without_the_prop_prefix_is_refused() =>
        Refused("prop.forestroke", "\"id\": \"prop.forestroke\"", "\"id\": \"forestroke\"", "id");

    // pin: passes once the kind exists (strict JSON); positive control Every_M1_property_loads.
    [Theory]
    [InlineData("toHit")]
    [InlineData("damage")]
    [InlineData("ac")]
    public void A_numeric_bonus_key_is_refused(string key)
    {
        var ex = Throws("prop.long_haft", "\"id\": \"prop.long_haft\"", $"\"id\": \"prop.long_haft\", \"{key}\": 1");
        Assert.StartsWith(At("prop.long_haft"), ex.Field, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("prop.long_haft", "\"effectKinds\": [\"reachUp\"]", "\"effectKinds\": []", "reachUp")]
    [InlineData("prop.far_flight", "\"rangeUp\": {\"cap\": 20}, ", "", "effectKinds")]
    [InlineData("prop.quickdraw", "\"effectKinds\": []", "\"effectKinds\": [], \"typeChange\": {\"mode\": \"whole\", \"damageTypes\": [\"fire\"]}", "typeChange")]
    public void A_descriptor_and_its_effect_kind_go_together(string id, string from, string to, string field) =>
        Refused(id, from, to, field);

    [Fact]
    public void A_typeChange_needs_the_type_tag() =>
        Refused("prop.converted_piercing", "\"test\": [\"type\"]", "\"test\": [\"rider\"]", "typeChange");

    [Theory]
    [InlineData("\"damageTypes\": [\"piercing\"]", "\"damageTypes\": []", "typeChange.damageTypes")]
    [InlineData("\"damageTypes\": [\"piercing\"]", "\"damageTypes\": [\"piercing\", \"piercing\"]", "typeChange.damageTypes[1]")]
    public void A_typeChange_names_distinct_types(string from, string to, string field) =>
        Refused("prop.converted_piercing", from, to, field);

    [Fact]
    public void A_two_type_typeChange_loads()
    {
        // Rule 12 counts a 2-type record as a per-attack choice, so its failing fixture must load (lead's call 11).
        var set = Edited("prop.converted_piercing", "\"damageTypes\": [\"piercing\"]", "\"damageTypes\": [\"piercing\", \"fire\"]");

        Assert.Equal([DamageType.Piercing, DamageType.Fire], set.Find<PropertyDefinition>("prop.converted_piercing")!.TypeChange!.DamageTypes.ToArray());
    }

    [Fact]
    public void AimMaxMoved_off_Aim_is_refused()
    {
        Refused("prop.quick_lunge", "\"lungeMinMoved\": 1", "\"lungeMinMoved\": 1, \"aimMaxMoved\": 1", "aimMaxMoved");
        Refused("prop.settled_aim", "\"aimMaxMoved\": 1", "\"aimMaxMoved\": 1, \"lungeMinMoved\": 1", "lungeMinMoved");
        Refused("prop.settled_aim", "\"aimMaxMoved\": 1", "\"aimMaxMoved\": 0", "aimMaxMoved");
        Refused("prop.quick_lunge", "\"lungeMinMoved\": 1", "\"lungeMinMoved\": 0", "lungeMinMoved");
    }

    // M1-16e-2 lead's call 13: four verb-gated numbers, each on one signature record.
    [Fact]
    public void The_four_signature_numbers_load()
    {
        Assert.Equal(2, Property("prop.heavy_push").PushSquares);
        Assert.Equal(2, Property("prop.floorer").ToppleMissBy);
        Assert.Equal(1, Property("prop.long_skewer").SkewerAllySkips);
        Assert.Equal(1, Property("prop.binding_parry").ParryPush);

        string[] holders = ["prop.binding_parry", "prop.floorer", "prop.heavy_push", "prop.long_skewer"];
        Assert.All(
            ItemFixtures.Repository().All<PropertyDefinition>().Where(p => !holders.Contains(p.Id, StringComparer.Ordinal)),
            p => Assert.Equal((null, null, null, null), (p.PushSquares, p.ToppleMissBy, p.SkewerAllySkips, p.ParryPush)));

        // Each holder carries only its own number.
        Assert.Equal((null, null, null), (Property("prop.heavy_push").ToppleMissBy, Property("prop.heavy_push").SkewerAllySkips, Property("prop.heavy_push").ParryPush));
        Assert.Equal((null, null, null), (Property("prop.floorer").PushSquares, Property("prop.floorer").SkewerAllySkips, Property("prop.floorer").ParryPush));
        Assert.Equal((null, null, null), (Property("prop.long_skewer").PushSquares, Property("prop.long_skewer").ToppleMissBy, Property("prop.long_skewer").ParryPush));
        Assert.Equal((null, null, null), (Property("prop.binding_parry").PushSquares, Property("prop.binding_parry").ToppleMissBy, Property("prop.binding_parry").SkewerAllySkips));

        Assert.Equal("prop.wide_cleave", PropertyRules.WideCleaveId);
        Assert.Equal("prop.paired_throw", PropertyRules.PairedThrowId);
        Assert.Equal("prop.short_grip", PropertyRules.ShortGripId);
        Assert.Equal("prop.driving", PropertyRules.DrivingId);
        Assert.All(
            new[] { PropertyRules.WideCleaveId, PropertyRules.PairedThrowId, PropertyRules.ShortGripId, PropertyRules.DrivingId },
            id => Assert.NotNull(Property(id)));
    }

    [Theory]
    [InlineData("prop.floorer", "pushSquares")]
    [InlineData("prop.heavy_push", "toppleMissBy")]
    [InlineData("prop.floorer", "skewerAllySkips")]
    [InlineData("prop.floorer", "parryPush")]
    public void A_signature_number_off_its_verb_is_refused(string id, string key)
    {
        var ex = Throws(id, "\"effectKinds\": []", $"\"effectKinds\": [], \"{key}\": 1");

        Assert.Equal(Member(At(id), key), ex.Field);
        Assert.Contains("signature gives this number", ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("prop.heavy_push", "pushSquares", 2, 0)]
    [InlineData("prop.heavy_push", "pushSquares", 2, 4)]
    [InlineData("prop.floorer", "toppleMissBy", 2, 0)]
    [InlineData("prop.floorer", "toppleMissBy", 2, 4)]
    [InlineData("prop.long_skewer", "skewerAllySkips", 1, 0)]
    [InlineData("prop.long_skewer", "skewerAllySkips", 1, 4)]
    [InlineData("prop.binding_parry", "parryPush", 1, 0)]
    [InlineData("prop.binding_parry", "parryPush", 1, 4)]
    public void A_signature_number_out_of_bounds_is_refused(string id, string key, int record, int value)
    {
        var ex = Throws(id, $"\"{key}\": {record}", $"\"{key}\": {value}");

        Assert.Equal(Member(At(id), key), ex.Field);
        Assert.Contains("from 1 to 3", ex.Message, StringComparison.Ordinal);
    }

    // The bound is inclusive: 3 loads on each key.
    [Theory]
    [InlineData("prop.heavy_push", "pushSquares", 2)]
    [InlineData("prop.floorer", "toppleMissBy", 2)]
    [InlineData("prop.long_skewer", "skewerAllySkips", 1)]
    [InlineData("prop.binding_parry", "parryPush", 1)]
    public void A_signature_number_of_3_loads(string id, string key, int record)
    {
        var set = Edited(id, $"\"{key}\": {record}", $"\"{key}\": 3");
        var p = set.Find<PropertyDefinition>(id)!;

        Assert.Equal(3, p.PushSquares ?? p.ToppleMissBy ?? p.SkewerAllySkips ?? p.ParryPush);
    }

    [Theory]
    [InlineData("prop.long_haft", "\"cap\": 2", "\"cap\": 0", "reachUp.cap")]
    [InlineData("prop.long_haft", "\"capMinReach2\": 3", "\"capMinReach2\": 0", "reachUp.capMinReach2")]
    [InlineData("prop.far_flight", "\"rangeUp\": {\"cap\": 20}", "\"rangeUp\": {\"cap\": 0}", "rangeUp.cap")]
    public void A_descriptor_cap_below_1_is_refused(string id, string from, string to, string field) =>
        Refused(id, from, to, field);

    [Theory]
    [InlineData(", \"b3\": {\"range\": 8, \"thrown\": 5}", "", "bands.b3")]
    [InlineData("\"b2\": {\"range\": 6, \"thrown\": 4}", "\"b2\": {\"range\": 6}", "bands.b2")]
    [InlineData("\"b2\": {\"range\": 6, \"thrown\": 4}", "\"b2\": {\"range\": 0, \"thrown\": 4}", "bands.b2.range")]
    public void Bands_need_all_three_with_the_same_keys(string from, string to, string field) =>
        Refused("prop.far_flight", from, to, field);

    // pin: passes at HEAD (no pool on Long Haft); its message is now "bands are given only with rangeUp or a pool."
    // (The_pool_refusals_name_their_rule). Retargeted from prop.lunging in M1-16e-4 Task 2: Lunging now declares its own
    // rest pool and bands, so injecting bands into it no longer tests a bands-without-rangeUp-or-pool record. Positive
    // control: the unedited prop.long_haft loads (Every_M1_property_loads).
    [Fact]
    public void Bands_without_rangeUp_are_refused() =>
        Refused(
            "prop.long_haft",
            "\"reachUp\": {\"cap\": 2, \"capMinReach2\": 3}",
            "\"reachUp\": {\"cap\": 2, \"capMinReach2\": 3}, \"bands\": {\"b1\": {}, \"b2\": {}, \"b3\": {}}",
            "bands");

    // pin: passes once the kind exists (strict JSON); positive control Every_M1_property_loads.
    [Theory]
    [InlineData("\"obvious\": true")]
    [InlineData("\"tags\": []")]
    public void Obvious_and_tags_are_refused(string member)
    {
        var ex = Throws("prop.forestroke", "\"id\": \"prop.forestroke\"", "\"id\": \"prop.forestroke\", " + member);
        Assert.StartsWith(At("prop.forestroke"), ex.Field, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(".name")]
    [InlineData(".text")]
    public void A_property_without_a_name_or_text_string_is_refused(string suffix)
    {
        string key = "prop.floorer" + suffix;
        var files = ItemFixtures.EditedRepository(
            ("strings/en.json", t => string.Join('\n', t.Split('\n').Where(l => !l.Contains($"\"key\": \"{key}\"", StringComparison.Ordinal)))));

        var ex = Assert.Throws<ContentLoadException>(() => ContentLoader.Load(files));

        Assert.Equal((File, Member(At("prop.floorer"), "id")), (ex.File, ex.Field));
        Assert.Contains(key, ex.Message, StringComparison.Ordinal);
    }

    // --- The pools and grants (M1-16e-3 Task 3; owner answer 28; lead's calls 3, 4 and 18) ---

    [Fact]
    public void The_charge_records_declare_their_pools()
    {
        var thunderous = Property("prop.thunderous");
        Assert.Equal(new PropertyPool(RefillTag.Rest, null), thunderous.Pool);
        Assert.Equal(new int?[] { 1, 1, 2 }, new[] { 0, 1, 2 }.Select(b => thunderous.Bands!.At(b).Uses).ToArray());
        Assert.All(new[] { 0, 1, 2 }, b => Assert.Equal((null, null), (thunderous.Bands!.At(b).Range, thunderous.Bands.At(b).Thrown)));
        Assert.Equal(new PropertyGrant("ability.item.thunderous", false), thunderous.Grants);

        var keepBack = Property("prop.keep_back");
        Assert.Equal(new PropertyPool(RefillTag.Rest, 2), keepBack.Pool);
        Assert.Null(keepBack.Bands);
        Assert.Equal(new PropertyGrant("ability.item.keep_back", true), keepBack.Grants);

        Assert.Equal("prop.forestroke", PropertyRules.ForestrokeId);
        foreach (var id in new[] { PropertyRules.QuickdrawId, PropertyRules.ForestrokeId })
        {
            Assert.Equal(new PropertyPool(RefillTag.Fight, 1), Property(id).Pool);
            Assert.Null(Property(id).Grants);
            Assert.Null(Property(id).Bands);
        }

        // M1-16e-4 Task 2 (lead's calls 2 and 3): Kiter's Step and Lunging declare rest pools by band, and grant nothing.
        var kiter = Property("prop.kiters_step");
        Assert.Equal(new PropertyPool(RefillTag.Rest, null), kiter.Pool);
        Assert.Equal(new int?[] { 1, 1, 2 }, new[] { 0, 1, 2 }.Select(b => kiter.Bands!.At(b).Uses).ToArray());
        Assert.Null(kiter.Grants);

        var lunging = Property("prop.lunging");
        Assert.Equal(new PropertyPool(RefillTag.Rest, null), lunging.Pool);
        Assert.Equal(new int?[] { 1, 2, 2 }, new[] { 0, 1, 2 }.Select(b => lunging.Bands!.At(b).Uses).ToArray());
        Assert.Null(lunging.Grants);

        Assert.Equal("prop.kiters_step", PropertyRules.KitersStepId);
        Assert.Equal("prop.lunging", PropertyRules.LungingId);
        Assert.Equal(2, PropertyRules.LungingSquares);

        // M1-17d-1 Task 2: Adamant, Hailguard, Raise, Shadowed and Unbowed declare their pools (AR 14.2-14.5).
        // Re-pinned in M1-17g-1 Task 3: Double Ring declares its fight pool (AR 14.4; lead's call 7).
        string[] holders =
        [
            "prop.adamant", "prop.double_ring", "prop.forestroke", "prop.hailguard", "prop.keep_back", "prop.kiters_step", "prop.lunging",
            "prop.quickdraw", "prop.raise", "prop.shadowed", "prop.thunderous", "prop.unbowed",
        ];
        Assert.All(
            ItemFixtures.Repository().All<PropertyDefinition>().Where(p => !holders.Contains(p.Id, StringComparer.Ordinal)),
            p => Assert.Equal((null, null), (p.Pool, p.Grants)));

        // Far-flight's bands give no uses.
        Assert.All(new[] { 0, 1, 2 }, b => Assert.Null(Property("prop.far_flight").Bands!.At(b).Uses));
    }

    [Fact]
    public void The_two_charge_abilities_load()
    {
        var rules = RulesContext.Create(ItemFixtures.Repository());

        var thunderous = rules.Ability("ability.item.thunderous");
        Assert.Equal(AbilityKind.Limited, thunderous.Kind);
        Assert.Equal(CostKind.OnHit, thunderous.Cost.Kind);
        Assert.Equal(new SaveResolve(Save.Fortitude), thunderous.Resolve);
        Assert.Equal([new ForcedPart(ForcedKind.Push, 2, false)], thunderous.ForcedMovement.ToArray());
        Assert.Equal(["cond.dazed"], thunderous.Effects.Select(e => e.Id).ToArray());
        Assert.Null(thunderous.Pool);

        var keepBack = rules.Ability("ability.item.keep_back");
        Assert.Equal(AbilityKind.Limited, keepBack.Kind);
        Assert.Equal(CostKind.OnHit, keepBack.Cost.Kind);
        Assert.Null(keepBack.Resolve);
        Assert.Equal([new ForcedPart(ForcedKind.Push, 1, true)], keepBack.ForcedMovement.ToArray());
        Assert.True(keepBack.Effects.IsDefaultOrEmpty);
        Assert.Null(keepBack.Pool);
    }

    // The far_flight row is pin: passes at HEAD (the strict DTO refused the unknown band key "uses" at the same path);
    // every other row failed at HEAD.
    [Theory]
    [InlineData("prop.keep_back", "\"refill\": \"rest\", ", "", "pool.refill")]
    [InlineData("prop.keep_back", "\"refill\": \"rest\"", "\"refill\": \"camp\"", "pool.refill")]
    [InlineData("prop.keep_back", "\"refill\": \"rest\"", "\"refill\": \"never\"", "pool.refill")]
    [InlineData("prop.keep_back", "\"refill\": \"rest\"", "\"refill\": \"turn\"", "pool.refill")]
    [InlineData("prop.thunderous", "\"refill\": \"rest\"", "\"refill\": \"fight\"", "pool.refill")]
    [InlineData("prop.keep_back", "\"uses\": 2", "\"uses\": 0", "pool.uses")]
    [InlineData("prop.thunderous", "\"pool\": {\"refill\": \"rest\"}", "\"pool\": {\"refill\": \"rest\", \"uses\": 1}", "pool.uses")]
    [InlineData("prop.quickdraw", "\"pool\": {\"refill\": \"fight\", \"uses\": 1}", "\"pool\": {\"refill\": \"fight\"}", "pool.uses")]
    [InlineData("prop.quickdraw", "\"pool\": {\"refill\": \"fight\", \"uses\": 1}", "\"bands\": {\"b1\": {\"uses\": 1}, \"b2\": {\"uses\": 1}, \"b3\": {\"uses\": 1}}", "bands")]
    [InlineData("prop.thunderous", "\"b3\": {\"uses\": 2}", "\"b3\": {\"uses\": 0}", "bands.b3.uses")]
    [InlineData("prop.thunderous", "\"b2\": {\"uses\": 1}", "\"b2\": {}", "bands.b2")]
    [InlineData("prop.thunderous", "\"b1\": {\"uses\": 1}", "\"b1\": {\"uses\": 1, \"range\": 1}", "bands.b1.range")]
    [InlineData("prop.far_flight", "\"b1\": {\"range\": 4, \"thrown\": 3}", "\"b1\": {\"range\": 4, \"thrown\": 3, \"uses\": 1}", "bands.b1.uses")]
    [InlineData("prop.forestroke", "\"pool\": {\"refill\": \"fight\", \"uses\": 1}", "\"grants\": {\"ability\": \"ability.item.keep_back\"}", "grants")]
    [InlineData("prop.forestroke", "\"uses\": 1}", "\"uses\": 1}, \"grants\": {\"ability\": \"ability.item.keep_back\", \"reactionOnly\": true}", "grants.reactionOnly")]
    [InlineData("prop.keep_back", "\"ability\": \"ability.item.keep_back\", ", "", "grants.ability")]
    public void A_pool_refusal_is_refused(string id, string from, string to, string field) =>
        Refused(id, from, to, field);

    [Fact]
    public void The_pool_refusals_name_their_rule()
    {
        Assert.Contains("`fight` or `rest`", Throws("prop.keep_back", "\"refill\": \"rest\"", "\"refill\": \"camp\"").Message, StringComparison.Ordinal);
        Assert.Contains("AB 6.2", Throws("prop.thunderous", "\"refill\": \"rest\"", "\"refill\": \"fight\"").Message, StringComparison.Ordinal);
        // Retargeted from prop.lunging in M1-16e-4 Task 2: Lunging now declares its own rest pool and bands. pin: passes at
        // HEAD, as Bands_without_rangeUp_are_refused; positive control Every_M1_property_loads.
        Assert.Contains(
            "bands are given only with rangeUp or a pool.",
            Throws(
                "prop.long_haft",
                "\"reachUp\": {\"cap\": 2, \"capMinReach2\": 3}",
                "\"reachUp\": {\"cap\": 2, \"capMinReach2\": 3}, \"bands\": {\"b1\": {}, \"b2\": {}, \"b3\": {}}").Message,
            StringComparison.Ordinal);
    }

    // M1-20d: a taken charge deals its damage, so damage alone is enough to act.
    [Fact]
    public void A_granted_charge_may_deal_damage_and_nothing_else()
    {
        var set = ItemFixtures.RepositoryWith(ClassRecordKit.Swap(
            "abilities/abilities.json", "\"forcedMovement\": [{\"kind\": \"push\", \"squares\": 1, \"verbSourced\": true}]",
            "\"damage\": [{\"type\": \"fire\", \"flat\": 3}]"));

        var charge = set.Find<AbilityDefinition>("ability.item.keep_back")!;
        Assert.Equal<DamagePart>([new DamagePart(DamageType.Fire, 0, 0, 3)], charge.Damage.ToArray());
        Assert.True(charge.Effects.IsEmpty && charge.ForcedMovement.IsEmpty && charge.Resolve is null);
    }

    [Theory]
    [InlineData("act.attack")]
    [InlineData("ability.item.none")]
    public void A_grant_naming_no_onHit_ability_is_refused(string ability)
    {
        var ex = Throws("prop.keep_back", "\"ability\": \"ability.item.keep_back\"", $"\"ability\": \"{ability}\"");

        Assert.Equal(Member(Member(At("prop.keep_back"), "grants"), "ability"), ex.Field);
        Assert.Contains("names no onHit ability", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_grant_naming_an_ability_that_does_nothing_is_refused()
    {
        const string Push = ", \"forcedMovement\": [{\"kind\": \"push\", \"squares\": 1, \"verbSourced\": true}]";
        var files = ItemFixtures.EditedRepository(("abilities/abilities.json", t => string.Join('\n', t.Split('\n').Select(l =>
        {
            if (!l.Contains("\"id\": \"ability.item.keep_back\"", StringComparison.Ordinal))
            {
                return l;
            }

            Assert.Contains(Push, l, StringComparison.Ordinal);
            return l.Replace(Push, string.Empty, StringComparison.Ordinal);
        }))));

        var ex = Assert.Throws<ContentLoadException>(() => ContentLoader.Load(files));

        Assert.Equal((File, Member(Member(At("prop.keep_back"), "grants"), "ability")), (ex.File, ex.Field));
        Assert.Contains("does nothing; a granted charge acts.", ex.Message, StringComparison.Ordinal);
    }

    // --- The reaction descriptor (M1-16e-4 Task 3; lead's call 12; owner answer 30) ---

    [Fact]
    public void Kiters_step_declares_an_always_reaction()
    {
        Assert.Equal(new PropertyReaction(ReactionMode.Always), Property(PropertyRules.KitersStepId).Reaction);
        Assert.All(
            Ids.Where(id => !string.Equals(id, PropertyRules.KitersStepId, StringComparison.Ordinal)),
            id => Assert.Null(Property(id).Reaction));
    }

    [Theory]
    [InlineData("prop.kiters_step", "\"effectKinds\": [\"reaction\", \"selfMove\"]", "\"effectKinds\": [\"selfMove\"]", "reaction")]
    [InlineData("prop.kiters_step", "\"policy\": \"always\"", "\"policy\": \"ifItChangesOutcome\"", "reaction.policy")]
    [InlineData("prop.kiters_step", "\"policy\": \"always\"", "\"policy\": \"sometimes\"", "reaction.policy")]
    [InlineData("prop.kiters_step", "{\"policy\": \"always\"}", "{}", "reaction.policy")]
    [InlineData("prop.kiters_step", "\"policy\": \"always\"", "\"policy\": \"askMe\"", "reaction.policy")]
    [InlineData("prop.parrying", "\"effectKinds\": [\"reaction\"]", "\"effectKinds\": [\"reaction\"], \"reaction\": {\"policy\": \"whilePoolAtLeastHalf\"}", "reaction.policy")]
    public void A_reaction_descriptor_refusal_is_refused(string id, string from, string to, string field) =>
        Refused(id, from, to, field);

    [Fact]
    public void The_reaction_refusals_name_their_rule()
    {
        Assert.Contains(
            "a reaction policy needs the reaction effect kind.",
            Throws("prop.kiters_step", "\"effectKinds\": [\"reaction\", \"selfMove\"]", "\"effectKinds\": [\"selfMove\"]").Message,
            StringComparison.Ordinal);
        Assert.Contains(
            "a property reaction has no roll.",
            Throws("prop.kiters_step", "\"policy\": \"always\"", "\"policy\": \"ifItChangesOutcome\"").Message,
            StringComparison.Ordinal);
        Assert.Contains(
            "a property's data policy is automatic; askMe is a party unit's own setting.",
            Throws("prop.kiters_step", "\"policy\": \"always\"", "\"policy\": \"askMe\"").Message,
            StringComparison.Ordinal);
        Assert.Contains(
            "a property with no pool, so whilePoolAtLeastHalf could never fire.",
            Throws("prop.parrying", "\"effectKinds\": [\"reaction\"]", "\"effectKinds\": [\"reaction\"], \"reaction\": {\"policy\": \"whilePoolAtLeastHalf\"}").Message,
            StringComparison.Ordinal);

        // Control: with its pool, Kiter's Step takes whilePoolAtLeastHalf, and Parrying loads with the kind and no descriptor.
        var edited = Edited("prop.kiters_step", "\"policy\": \"always\"", "\"policy\": \"whilePoolAtLeastHalf\"");
        Assert.Equal(new PropertyReaction(ReactionMode.WhilePoolAtLeastHalf), edited.Find<PropertyDefinition>(PropertyRules.KitersStepId)!.Reaction);
        Assert.Null(Property("prop.parrying").Reaction);
    }

    [Fact]
    public void ChargeFixtures_load()
    {
        var rules = ChargeFixtures.Rules();

        string[] items =
        [
            ChargeFixtures.ThunderousWarhammer, ChargeFixtures.KeepBackPike, ChargeFixtures.KeepBackShortGripPike,
            ChargeFixtures.ForestrokeDagger, ChargeFixtures.ForestrokePike, ChargeFixtures.QuickdrawDagger,
            ChargeFixtures.ConvertedDagger, ChargeFixtures.MarkDagger, ChargeFixtures.MarkHandaxe,
            ChargeFixtures.KitersCrossbow, ChargeFixtures.LungingDagger, ChargeFixtures.LungingRapier,
            ChargeFixtures.LungingHandaxe,
        ];
        Assert.All(items, id => Assert.NotNull(rules.FindItem(id)));

        var mark = rules.Ability(ChargeFixtures.MarkAbility);
        Assert.Equal(CostKind.OnHit, mark.Cost.Kind);
        Assert.Equal([WeaponFixtures.TraitMarkId], mark.Effects.Select(e => e.Id).ToArray());

        var property = rules.FindProperty(ChargeFixtures.MarkProperty)!;
        Assert.Equal(new PropertyPool(RefillTag.Rest, 2), property.Pool);
        Assert.Equal(new PropertyGrant(ChargeFixtures.MarkAbility, false), property.Grants);

        foreach (var id in new[] { ChargeFixtures.MarkDagger, ChargeFixtures.MarkHandaxe })
        {
            Assert.Equal([ChargeFixtures.MarkProperty], Properties.Of(rules, rules.FindItem(id)!).Select(p => p.Id).ToArray());
        }

        Assert.Equal(
            [PropertyRules.KitersStepId],
            Properties.Of(rules, rules.FindItem(ChargeFixtures.KitersCrossbow)!).Select(p => p.Id).ToArray());
        foreach (var id in new[] { ChargeFixtures.LungingDagger, ChargeFixtures.LungingRapier, ChargeFixtures.LungingHandaxe })
        {
            Assert.Equal([PropertyRules.LungingId], Properties.Of(rules, rules.FindItem(id)!).Select(p => p.Id).ToArray());
        }
    }

    // --- The gear tables (M1-17d-1 Task 1; lead's calls 1, 2, 3, 13 and 17; owner answer Q-W) ---

    private const string GearLine =
        "{\"id\": \"prop.test_gear\", \"table\": \"armourMinor\", \"value\": 1, \"wave\": \"M1\", \"test\": [\"prevent\"], \"effectKinds\": [], \"hook\": \"hook.prop.fitted\"}";

    [Theory]
    [InlineData("armourMinor")]
    [InlineData("armourMajor")]
    [InlineData("averb")]
    [InlineData("shieldMinor")]
    [InlineData("resist")]
    [InlineData("window")]
    [InlineData("negates")]
    [InlineData("srd")]
    [InlineData("eligible")]
    public void A_gear_record_of_each_table_loads(string row)
    {
        switch (row)
        {
            case "armourMinor":
                var minor = GearLoaded();
                Assert.Equal(PropertyTable.ArmourMinor, minor.Table);
                Assert.Equal("hook.prop.fitted", minor.Hook);
                Assert.Empty(minor.Negates);
                Assert.Null(minor.Window);
                Assert.Null(minor.Resist);
                Assert.Equal((false, null, false), (minor.Srd, minor.SrdSource, minor.Adapted));
                Assert.Null(minor.Verb);
                break;
            case "armourMajor":
                var major = GearLoaded(
                    ("\"table\": \"armourMinor\", \"value\": 1", "\"table\": \"armourMajor\", \"value\": 2"),
                    ("hook.prop.fitted", "hook.prop.muffled"));
                Assert.Equal((PropertyTable.ArmourMajor, 2, "hook.prop.muffled"), (major.Table, major.Value, major.Hook));
                break;
            case "averb":
                var averb = GearLoaded(("\"table\": \"armourMinor\"", "\"table\": \"averb\", \"verb\": \"averb.supple\""));
                Assert.Equal((PropertyTable.Averb, "averb.supple"), (averb.Table, averb.Verb));
                break;
            case "shieldMinor":
                var shield = GearLoaded(
                    ("\"table\": \"armourMinor\"", "\"table\": \"shieldMinor\""),
                    ("\"effectKinds\": []", "\"effectKinds\": [], \"eligible\": {\"shieldKinds\": [\"shield\"]}"));
                Assert.Equal(PropertyTable.ShieldMinor, shield.Table);
                Assert.Equal([ShieldKind.Shield], shield.Eligible!.ShieldKinds.ToArray());
                break;
            case "resist":
                var proof = GearLoaded(
                    ("\"table\": \"armourMinor\", \"value\": 1", "\"table\": \"armourMajor\", \"value\": 2"),
                    ("\"test\": [\"prevent\"], \"effectKinds\": []", "\"test\": [\"type\"], \"effectKinds\": [\"resistance\"], \"resist\": {\"damageType\": \"fire\"}"),
                    ("hook.prop.fitted", "hook.prop.proof"));
                Assert.Equal(new PropertyResist(DamageType.Fire), proof.Resist);
                Assert.Equal([EffectKind.Resistance], proof.EffectKinds.ToArray());
                Assert.Equal("hook.prop.proof", proof.Hook);
                break;
            case "window":
                Assert.Equal(PropertyWindow.FightStart, GearLoaded(("\"effectKinds\": []", "\"effectKinds\": [], \"window\": \"fightStart\"")).Window);
                break;
            case "negates":
                Assert.Equal(
                    ["prone", "shove"],
                    GearLoaded(("\"effectKinds\": []", "\"effectKinds\": [], \"negates\": [\"prone\", \"shove\"]")).Negates.ToArray());
                break;
            case "srd":
                var srd = GearLoaded(("\"effectKinds\": []", "\"effectKinds\": [], \"srd\": true, \"srdSource\": \"SRD 5.2.1\", \"adapted\": true"));
                Assert.Equal((true, "SRD 5.2.1", true), (srd.Srd, srd.SrdSource, srd.Adapted));
                break;
            case "eligible":
                var eligible = GearLoaded((
                    "\"effectKinds\": []",
                    "\"effectKinds\": [], \"eligible\": {\"armourCategories\": [\"heavy\"], \"notFamilies\": [\"family.hide\"], \"notWith\": [\"prop.quickdraw\"]}")).Eligible!;
                Assert.Equal([ArmourCategory.Heavy], eligible.ArmourCategories.ToArray());
                Assert.Equal(["family.hide"], eligible.NotFamilies.ToArray());
                Assert.Equal(["prop.quickdraw"], eligible.NotWith.ToArray());
                Assert.Empty(eligible.FamilyTags);
                Assert.Empty(eligible.ShieldKinds);
                Assert.Equal((false, null, false), (eligible.Melee, eligible.NotVerb, eligible.Shields));
                break;
            default:
                Assert.Fail($"no row \"{row}\"");
                break;
        }
    }

    // Before the loader rules, with only the new members in place, the strict DTO refused the then-unknown keys hook,
    // window, resist and eligible.shields/shieldKinds at these same paths, so those rows passed there; every row is
    // pinned to its loader rule by its field and by The_gear_refusals_name_their_rule. Positive control:
    // A_gear_record_of_each_table_loads.
    [Theory]
    [InlineData("\"armourMinor\"", "\"armourMajor\"", "value")]
    [InlineData("\"table\": \"armourMinor\", \"value\": 1", "\"table\": \"armourMajor\", \"value\": 2, \"pool\": {\"refill\": \"fight\", \"uses\": 1}", "pool.refill")]
    [InlineData("\"armourMinor\"", "\"averb\"", "verb")]
    [InlineData("\"value\": 1", "\"verb\": \"averb.supple\", \"value\": 1", "verb")]
    [InlineData("\"table\": \"armourMinor\"", "\"table\": \"averb\", \"verb\": \"verb.push\"", "verb")]
    [InlineData(", \"hook\": \"hook.prop.fitted\"", "", "hook")]
    [InlineData("hook.prop.fitted", "hook.prop.nope", "hook")]
    [InlineData("\"wave\": \"M1\"", "\"wave\": \"M2\"", "hook")]
    [InlineData("\"effectKinds\": []", "\"effectKinds\": [], \"negates\": [\"prone\", \"prone\"]", "negates[1]")]
    [InlineData("\"effectKinds\": []", "\"effectKinds\": [], \"window\": \"turnStart\"", "window")]
    [InlineData("\"test\": [\"prevent\"]", "\"test\": [\"economy\"], \"window\": \"fightStart\"", "window")]
    [InlineData("\"test\": [\"prevent\"], \"effectKinds\": []", "\"test\": [\"type\"], \"effectKinds\": [\"resistance\"], \"resist\": {\"damageType\": \"fire\"}", "resist")]
    [InlineData("\"table\": \"armourMinor\", \"value\": 1, \"wave\": \"M1\", \"test\": [\"prevent\"], \"effectKinds\": []", "\"table\": \"armourMajor\", \"value\": 2, \"wave\": \"M1\", \"test\": [\"type\"], \"effectKinds\": [\"resistance\"], \"resist\": {\"damageType\": \"piercing\"}", "resist.damageType")]
    [InlineData("\"table\": \"armourMinor\", \"value\": 1, \"wave\": \"M1\", \"test\": [\"prevent\"], \"effectKinds\": []", "\"table\": \"armourMajor\", \"value\": 2, \"wave\": \"M1\", \"test\": [\"type\"], \"effectKinds\": [\"resistance\"], \"resist\": {\"damageType\": \"psychic\"}", "resist.damageType")]
    [InlineData("\"effectKinds\": []", "\"effectKinds\": [], \"resist\": {\"damageType\": \"fire\"}", "resist")]
    [InlineData("\"effectKinds\": []", "\"effectKinds\": [\"resistance\"]", "effectKinds")]
    [InlineData("\"effectKinds\": []", "\"effectKinds\": [], \"eligible\": {\"familyTags\": [\"blade\"]}", "eligible.familyTags")]
    [InlineData("\"effectKinds\": []", "\"effectKinds\": [], \"eligible\": {\"shields\": true}", "eligible.shields")]
    [InlineData("\"effectKinds\": []", "\"effectKinds\": [], \"eligible\": {\"shieldKinds\": [\"shield\"]}", "eligible.shieldKinds")]
    [InlineData("\"table\": \"armourMinor\"", "\"table\": \"shieldMinor\", \"eligible\": {\"shieldKinds\": [\"tower\"]}", "eligible.shieldKinds[0]")]
    [InlineData("\"effectKinds\": []", "\"effectKinds\": [], \"eligible\": {\"armourCategories\": [\"heavy\", \"heavy\"]}", "eligible.armourCategories[1]")]
    [InlineData("\"effectKinds\": []", "\"effectKinds\": [], \"eligible\": {\"notFamilies\": [\"family.longsword\"]}", "eligible.notFamilies[0]")]
    [InlineData("\"effectKinds\": []", "\"effectKinds\": [], \"eligible\": {\"notWith\": [\"prop.nope\"]}", "eligible.notWith[0]")]
    public void A_gear_record_refusal_is_refused(string from, string to, string field) =>
        GearRefused(from, to, field);

    // pin: passes at HEAD (the strict DTO refused each new key at the same path); positive control
    // A_gear_record_of_each_table_loads, where the same keys load on a gear table.
    [Theory]
    [InlineData("prop.quickdraw", "\"effectKinds\": []", "\"effectKinds\": [], \"hook\": \"hook.prop.fitted\"", "hook")]
    [InlineData("prop.forestroke", "\"effectKinds\": [\"advantage\"]", "\"effectKinds\": [\"advantage\"], \"window\": \"fightStart\"", "window")]
    [InlineData("prop.forestroke", "\"effectKinds\": [\"advantage\"]", "\"effectKinds\": [\"advantage\"], \"eligible\": {\"armourCategories\": [\"heavy\"]}", "eligible.armourCategories")]
    [InlineData("prop.long_haft", "\"eligible\": {\"familyTags\": [\"polearm\", \"spear\"]}", "\"eligible\": {\"familyTags\": [\"polearm\", \"spear\"], \"shields\": true}", "eligible.shields")]
    [InlineData("prop.settled_aim", "\"aimMaxMoved\": 1", "\"aimMaxMoved\": 1, \"eligible\": {\"shields\": true}", "eligible.shields")]
    public void A_weapon_table_refusal_is_refused(string id, string from, string to, string field) =>
        Refused(id, from, to, field);

    [Fact]
    public void The_gear_refusals_name_their_rule()
    {
        Assert.Contains(
            "AB 6.2",
            GearThrows("\"table\": \"armourMinor\", \"value\": 1", "\"table\": \"armourMajor\", \"value\": 2, \"pool\": {\"refill\": \"fight\", \"uses\": 1}").Message,
            StringComparison.Ordinal);
        Assert.Contains(
            "W 20.1",
            Throws("prop.quickdraw", "\"effectKinds\": []", "\"effectKinds\": [], \"hook\": \"hook.prop.fitted\"").Message,
            StringComparison.Ordinal);
        Assert.Contains(
            "AR 8.1 rule 5",
            GearThrows("\"test\": [\"prevent\"]", "\"test\": [\"economy\"], \"window\": \"fightStart\"").Message,
            StringComparison.Ordinal);
        Assert.Contains(
            "AR 14.3",
            GearThrows(
                "\"table\": \"armourMinor\", \"value\": 1, \"wave\": \"M1\", \"test\": [\"prevent\"], \"effectKinds\": []",
                "\"table\": \"armourMajor\", \"value\": 2, \"wave\": \"M1\", \"test\": [\"type\"], \"effectKinds\": [\"resistance\"], \"resist\": {\"damageType\": \"piercing\"}").Message,
            StringComparison.Ordinal);
        Assert.Contains(
            "names no armour verb",
            GearThrows("\"table\": \"armourMinor\"", "\"table\": \"averb\", \"verb\": \"verb.push\"").Message,
            StringComparison.Ordinal);
    }

    // Review Focus 3: a window is refused on every weapon table, so for a weapon-table record AlwaysOn is exactly "no
    // charge tag". The repository half is pin: passes at HEAD (it reads the 34 weapon-table records only); positive control:
    // the window rows, where the same gear record is always on without its window and not with it.
    [Fact]
    public void A_weapon_table_record_is_always_on_exactly_without_charge()
    {
        // M1-17d-1 Task 2: the repository now holds gear records, and Forewarned carries a window (owner answer Q-W), so the
        // sweep reads the weapon tables only, as the test's name says; the 34 weapon-table records are all still read.
        var properties = ItemFixtures.Repository().All<PropertyDefinition>()
            .Where(p => p.Table is PropertyTable.WeaponMinor or PropertyTable.WeaponMajor or PropertyTable.Verb)
            .ToArray();
        Assert.Equal(34, properties.Length);
        Assert.All(properties, p =>
        {
            Assert.Null(p.Window);
            Assert.Equal(!p.Test.Contains(PropertyTest.Charge), PropertyFacts.From(p).AlwaysOn);
        });

        var windowed = GearLoaded(("\"effectKinds\": []", "\"effectKinds\": [], \"window\": \"fightStart\""));
        Assert.False(PropertyFacts.From(windowed).AlwaysOn);
        Assert.True(PropertyFacts.From(GearLoaded()).AlwaysOn);
    }

    // --- Gear grants (M1-17f-1 Task 2; lead's call 5, B1): a gear table's grant names a self ability that acts ---

    // The gear fixture with a fight pool and a grant of `ability`.
    private static (string From, string To) GrantOf(string ability) =>
        ("\"effectKinds\": []", $"\"effectKinds\": [], \"pool\": {{\"refill\": \"fight\", \"uses\": 1}}, \"grants\": {{\"ability\": \"{ability}\"}}");

    [Fact]
    public void A_gear_grant_naming_an_onHit_ability_is_refused()
    {
        var (from, to) = GrantOf("ability.item.keep_back");

        GearRefused(from, to, "grants.ability");
        Assert.Contains("names no self ability", GearThrows(from, to).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_gear_grant_naming_a_self_ability_with_no_hook_effects_or_resolve_is_refused()
    {
        const string Idle = "ability.item.test_idle";
        var files = ItemFixtures.EditedRepository(
        [
            .. PropertyFixtures.Property(Gear(GrantOf(Idle)), "Test Gear"),
            ("abilities/abilities.json", text => PropertyFixtures.InsertOrdinal(
                text,
                "id",
                Idle,
                $"{{\"id\": \"{Idle}\", \"kind\": \"limited\", \"cost\": \"bonus\", \"target\": {{\"shape\": \"self\"}}, \"combatOnly\": true}}")),
        ]);

        var ex = Assert.Throws<ContentLoadException>(() => ContentLoader.Load(files));
        Assert.Equal(File, ex.File);
        Assert.Equal($"$.properties[{PropertyFixtures.PropertyIndex(files, "prop.test_gear")}].grants.ability", ex.Field);
        Assert.Contains("does nothing; a granted charge acts.", ex.Message, StringComparison.Ordinal);
    }

    // M1-20b: a heal acts, so a gear grant may heal, beside a hook or alone; with neither the grant does nothing.
    [Theory]
    [InlineData(", \"hook\": \"raise\", \"heal\": {\"kind\": \"healRecovery\", \"permille\": 500}", true)]
    [InlineData(", \"heal\": {\"kind\": \"healRecovery\", \"permille\": 500}", true)]
    [InlineData("", false)]
    public void A_gear_grant_naming_an_ability_that_heals_loads(string acts, bool loads)
    {
        const string Mend = "ability.item.test_mend";
        var files = ItemFixtures.EditedRepository(
        [
            .. PropertyFixtures.Property(Gear(GrantOf(Mend)), "Test Gear"),
            ("abilities/abilities.json", text => PropertyFixtures.InsertOrdinal(
                text,
                "id",
                Mend,
                $"{{\"id\": \"{Mend}\", \"kind\": \"limited\", \"cost\": \"bonus\", \"target\": {{\"shape\": \"self\"}}{acts}, \"combatOnly\": true}}")),
        ]);

        var ex = Record.Exception(() => ContentLoader.Load(files));
        if (loads)
        {
            Assert.Null(ex);
            return;
        }

        var refused = Assert.IsType<ContentLoadException>(ex);
        Assert.Equal(File, refused.File);
        Assert.Equal($"$.properties[{PropertyFixtures.PropertyIndex(files, "prop.test_gear")}].grants.ability", refused.Field);
        Assert.Contains("does nothing; a granted charge acts.", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_gear_grant_naming_a_hook_ability_loads() =>
        Assert.Equal("act.dash", GearLoaded(GrantOf("act.dash")).Grants!.Ability);

    // --- Hailguard's automatic policy (M1-17f-2 Task 3; lead's call 14; owner answer OQ3) ---

    private const string P = ", \"policy\": {\"kind\": \"always\", \"filter\": \"nonMinion\"}";
    private const string Pool = ", \"pool\": {\"refill\": \"rest\", \"uses\": 1}";

    [Theory]
    [InlineData("both")]
    [InlineData("weapon table")]
    [InlineData("no pool")]
    [InlineData("askMe")]
    [InlineData("ifItChangesOutcome")]
    [InlineData("no filter")]
    [InlineData("unknown filter")]
    public void A_gear_policy_is_refused(string row)
    {
        const string Kinds = "\"effectKinds\": []";
        string pooled = Kinds + Pool + P;
        var (to, field, fragment) = row switch
        {
            "both" => ("\"effectKinds\": [\"reaction\"]" + Pool + ", \"reaction\": {\"policy\": \"always\"}" + P, "policy", "never both"),
            "weapon table" => ("", "policy", "a gear property's"),
            "no pool" => (Kinds + P, "policy", "spends a charge"),
            "askMe" => (pooled.Replace("always", "askMe", StringComparison.Ordinal), "policy.kind", "automatic"),
            "ifItChangesOutcome" => (pooled.Replace("always", "ifItChangesOutcome", StringComparison.Ordinal), "policy.kind", "nothing to judge"),
            "no filter" => (Kinds + Pool + ", \"policy\": {\"kind\": \"always\"}", "policy.filter", null),
            "unknown filter" => (pooled.Replace("nonMinion", "everyone", StringComparison.Ordinal), "policy.filter", (string?)null),
            _ => throw new ArgumentOutOfRangeException(nameof(row), row, null),
        };

        ContentLoadException ex;
        if (row == "weapon table")
        {
            // prop.forestroke: a weapon record with a pool; P keeps its leading comma after the effectKinds value.
            const string From = "\"effectKinds\": [\"advantage\"]";
            Refused("prop.forestroke", From, From + P, field);
            ex = Throws("prop.forestroke", From, From + P);
        }
        else
        {
            GearRefused(Kinds, to, field);
            ex = GearThrows(Kinds, to);
        }

        if (fragment is not null)
        {
            Assert.Contains(fragment, ex.Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void A_gear_policy_loads()
    {
        const string Kinds = "\"effectKinds\": []";
        Assert.Equal(
            new VerbPolicy(ReactionMode.Always, VerbTargetFilter.NonMinion),
            GearLoaded((Kinds, Kinds + Pool + P)).Policy);

        // Lead's call 14: whilePoolAtLeastHalf loads (on bands 1/1/2 it behaves as always).
        Assert.Equal(
            new VerbPolicy(ReactionMode.WhilePoolAtLeastHalf, VerbTargetFilter.NonMinion),
            GearLoaded((Kinds, Kinds + Pool + P.Replace("always", "whilePoolAtLeastHalf", StringComparison.Ordinal))).Policy);
        Assert.Null(GearLoaded().Policy);
    }

    // --- chargedAc (M1-17f-1 Task 3; lead's call 9): a shield charge, declared only on a shieldMinor record ---

    [Theory]
    [InlineData("armourMinor")]
    [InlineData("weapon")]
    public void ChargedAc_is_refused_off_a_shieldMinor_record(string row)
    {
        ContentLoadException ex;
        if (row == "armourMinor")
        {
            GearRefused("\"effectKinds\": []", "\"effectKinds\": [\"chargedAc\"]", "effectKinds");
            ex = GearThrows("\"effectKinds\": []", "\"effectKinds\": [\"chargedAc\"]");
        }
        else
        {
            Refused("prop.keep_back", "\"effectKinds\": [\"forcedMove\"]", "\"effectKinds\": [\"forcedMove\", \"chargedAc\"]", "effectKinds");
            ex = Throws("prop.keep_back", "\"effectKinds\": [\"forcedMove\"]", "\"effectKinds\": [\"forcedMove\", \"chargedAc\"]");
        }

        Assert.Contains("only a shieldMinor record declares it", ex.Message, StringComparison.Ordinal);
    }

    // --- The canonical bytes ---

    [Fact]
    public void Every_field_changes_the_canonical_bytes()
    {
        var d = Property("prop.far_flight");
        PropertyDefinition[] changed =
        [
            d with { Id = "prop.far_flighu" },
            d with { Table = PropertyTable.WeaponMajor },
            d with { Verb = "verb.aim" },
            d with { Value = 2 },
            d with { Wave = Wave.M2 },
            d with { Test = [PropertyTest.Targeting, PropertyTest.Charge] },
            d with { EffectKinds = [EffectKind.RangeUp, EffectKind.ReachUp] },
            d with { Eligible = null },
            d with { Eligible = d.Eligible! with { FamilyTags = ["launcher"] } },
            d with { Eligible = d.Eligible! with { Melee = true } },
            d with { Eligible = d.Eligible! with { NotVerb = "verb.parry" } },
            d with { ReachUp = new ReachUp(2, 3) },
            d with { RangeUp = null },
            d with { RangeUp = new RangeUp(19) },
            d with { TypeChange = new TypeChange(TypeChangeMode.Whole, [DamageType.Fire]) },
            d with { AimMaxMoved = 1 },
            d with { LungeMinMoved = 1 },
            d with { PushSquares = 1 },
            d with { ToppleMissBy = 1 },
            d with { SkewerAllySkips = 1 },
            d with { ParryPush = 1 },
            d with { Bands = null },
            d with { Bands = d.Bands! with { B1 = new PropertyBand(5, 3) } },
            d with { Bands = d.Bands! with { B2 = new PropertyBand(6, null) } },
            d with { Bands = d.Bands! with { B3 = new PropertyBand(8, 6) } },
            d with { Bands = d.Bands! with { B1 = new PropertyBand(4, 3, 1) } },
            d with { Pool = new PropertyPool(RefillTag.Fight, 1) },
            d with { Pool = new PropertyPool(RefillTag.Rest, null) },
            d with { Grants = new PropertyGrant("ability.item.keep_back", false) },
            d with { Reaction = new PropertyReaction(ReactionMode.Always) },
            d with { Table = PropertyTable.Averb },
            d with { Eligible = d.Eligible! with { ArmourCategories = [ArmourCategory.Heavy] } },
            d with { Eligible = d.Eligible! with { NotFamilies = ["family.hide"] } },
            d with { Eligible = d.Eligible! with { ShieldKinds = [ShieldKind.Shield] } },
            d with { Eligible = d.Eligible! with { NotWith = ["prop.quickdraw"] } },
            d with { Eligible = d.Eligible! with { Shields = true } },
            d with { Hook = "hook.prop.fitted" },
            d with { Negates = ["prone"] },
            d with { Window = PropertyWindow.FightStart },
            d with { Resist = new PropertyResist(DamageType.Fire) },
            d with { Srd = true },
            d with { SrdSource = "SRD 5.2.1" },
            d with { Adapted = true },
            d with { Policy = new VerbPolicy(ReactionMode.Always, VerbTargetFilter.NonMinion) },
        ];

        byte[] bytes = CanonicalWriter.Serialize(d);
        Assert.All(changed, c => Assert.NotEqual(bytes, CanonicalWriter.Serialize(c)));

        // A present OptionalInt32 adds 4 bytes over an absent one.
        Assert.Equal(bytes.Length + 4, CanonicalWriter.Serialize(d with { PushSquares = 1 }).Length);

        var typed = Property("prop.edge_fire");
        Assert.NotEqual(
            CanonicalWriter.Serialize(typed),
            CanonicalWriter.Serialize(typed with { TypeChange = typed.TypeChange! with { Mode = TypeChangeMode.Whole } }));
        Assert.NotEqual(
            CanonicalWriter.Serialize(typed),
            CanonicalWriter.Serialize(typed with { TypeChange = typed.TypeChange! with { DamageTypes = [DamageType.Cold] } }));
        var reach = Property("prop.long_haft");
        Assert.NotEqual(CanonicalWriter.Serialize(reach), CanonicalWriter.Serialize(reach with { ReachUp = new ReachUp(3, 3) }));
        Assert.NotEqual(CanonicalWriter.Serialize(reach), CanonicalWriter.Serialize(reach with { ReachUp = new ReachUp(2, 4) }));

        // M1-16e-3: the pool and the grant are written, each field of them too.
        Assert.True(CanonicalWriter.Serialize(d with { Pool = new PropertyPool(RefillTag.Fight, 1) }).Length > bytes.Length);
        var charged = Property("prop.keep_back");
        byte[] chargedBytes = CanonicalWriter.Serialize(charged);
        Assert.All(
            new[]
            {
                charged with { Pool = charged.Pool! with { Refill = RefillTag.Fight } },
                charged with { Pool = charged.Pool! with { Uses = 3 } },
                charged with { Pool = charged.Pool! with { Uses = null } },
                charged with { Grants = charged.Grants! with { Ability = "ability.item.thunderous" } },
                charged with { Grants = charged.Grants! with { ReactionOnly = false } },
                charged with { Grants = null },
            },
            c => Assert.NotEqual(chargedBytes, CanonicalWriter.Serialize(c)));

        // M1-16e-4: the reaction descriptor (field 20) is written, its policy too.
        var kiter = Property(PropertyRules.KitersStepId);
        byte[] kiterBytes = CanonicalWriter.Serialize(kiter);
        Assert.NotEqual(kiterBytes, CanonicalWriter.Serialize(kiter with { Reaction = new PropertyReaction(ReactionMode.Never) }));
        Assert.NotEqual(kiterBytes, CanonicalWriter.Serialize(kiter with { Reaction = null }));

        // M1-17d-1: the resist descriptor's damage type is written.
        Assert.NotEqual(
            CanonicalWriter.Serialize(d with { Resist = new PropertyResist(DamageType.Fire) }),
            CanonicalWriter.Serialize(d with { Resist = new PropertyResist(DamageType.Cold) }));

        // The file is not a rules field.
        Assert.Equal(bytes, CanonicalWriter.Serialize(d with { File = "elsewhere.json" }));
    }

    [Fact]
    public void Bands_At_reads_bands_0_to_2()
    {
        var bands = Property("prop.far_flight").Bands!;

        Assert.Equal(bands.B1, bands.At(0));
        Assert.Equal(bands.B2, bands.At(1));
        Assert.Equal(bands.B3, bands.At(2));
        Assert.Throws<ArgumentOutOfRangeException>(() => bands.At(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => bands.At(3));
    }

    // --- The budgets ---

    [Fact]
    public void Budget_is_0_1_2_3_4_by_rarity()
    {
        Assert.Equal(0, PropertyRules.Budget(Rarity.Mundane));
        Assert.Equal(1, PropertyRules.Budget(Rarity.Common));
        Assert.Equal(2, PropertyRules.Budget(Rarity.Uncommon));
        Assert.Equal(3, PropertyRules.Budget(Rarity.Rare));
        Assert.Equal(4, PropertyRules.Budget(Rarity.VeryRare));
    }

    // --- Helpers ---

    private static PropertyDefinition Property(string id) => ItemFixtures.Repository().Find<PropertyDefinition>(id)!;

    // The path of record id in the repository file, which is ordinal by id.
    private static string At(string id) => $"$.properties[{Array.IndexOf(Ids, id)}]";

    private static string Member(string path, string name) => path + "." + name;

    // The repository with the line of record id edited from -> to; asserts the line holds from.
    private static ImmutableArray<ContentFile> EditedFiles(string id, string from, string to) =>
        ItemFixtures.EditedRepository((File, t => string.Join('\n', t.Split('\n').Select(l =>
        {
            if (!l.Contains($"\"id\": \"{id}\"", StringComparison.Ordinal))
            {
                return l;
            }

            Assert.Contains(from, l, StringComparison.Ordinal);
            return l.Replace(from, to, StringComparison.Ordinal);
        }))));

    private static ContentSet Edited(string id, string from, string to) => ContentLoader.Load(EditedFiles(id, from, to));

    private static ContentLoadException Throws(string id, string from, string to)
    {
        var files = EditedFiles(id, from, to);
        var ex = Assert.Throws<ContentLoadException>(() => ContentLoader.Load(files));
        Assert.Equal(File, ex.File);
        return ex;
    }

    private static void Refused(string id, string from, string to, string field)
    {
        var ex = Throws(id, from, to);
        Assert.Equal(Member(At(id), field), ex.Field);
    }

    // The gear fixture line with each (from, to) applied in turn; asserts the line holds each from.
    private static string Gear(params (string From, string To)[] edits)
    {
        string line = GearLine;
        foreach (var (from, to) in edits)
        {
            Assert.Contains(from, line, StringComparison.Ordinal);
            line = line.Replace(from, to, StringComparison.Ordinal);
        }

        return line;
    }

    private static ImmutableArray<ContentFile> GearFiles(params (string From, string To)[] edits) =>
        ItemFixtures.EditedRepository(PropertyFixtures.Property(Gear(edits), "Test Gear"));

    private static PropertyDefinition GearLoaded(params (string From, string To)[] edits) =>
        ContentLoader.Load(GearFiles(edits)).Find<PropertyDefinition>("prop.test_gear")!;

    private static ContentLoadException GearThrows(string from, string to)
    {
        var files = GearFiles((from, to));
        var ex = Assert.Throws<ContentLoadException>(() => ContentLoader.Load(files));
        Assert.Equal(File, ex.File);
        return ex;
    }

    // The gear fixture edited from -> to is refused at field.
    private static void GearRefused(string from, string to, string field)
    {
        var files = GearFiles((from, to));
        var ex = Assert.Throws<ContentLoadException>(() => ContentLoader.Load(files));
        Assert.Equal(File, ex.File);
        Assert.Equal($"$.properties[{PropertyFixtures.PropertyIndex(files, "prop.test_gear")}].{field}", ex.Field);
    }
}
