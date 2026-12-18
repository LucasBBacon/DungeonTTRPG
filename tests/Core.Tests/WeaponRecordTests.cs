using System.Collections.Immutable;
using Dungeon.Core.Canonical;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using Dungeon.Core.Items;
using Dungeon.Sim.Tools;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// The <c>weapon{}</c> block of an item record (M1-16a Task 5, plan call 2): its fields and defaults, its canonical bytes,
/// the load refusals in <see cref="ItemsKind"/>, and the item-to-family refusals (an M2 stub family, a focus family, a
/// verb that names no record). Every refusal names its file and JSON path (MAIN 6.5).
/// </summary>
public class WeaponRecordTests
{
    private const string LongswordWeapon =
        """{"dice": ["1d8"], "versatileDice": "1d10", "damageType": "slashing", "hands": "versatile", "reach": 1, "verb": "verb.parry"}""";

    private const string LongswordFamily =
        """{"id": "family.test.longsword", "category": "weapon", "tags": ["blade"], "wave": "M1", "training": "martial", "strengthClass": "none", "verb": "verb.parry", "improvised": {"dice": ["1d6"]}}""";

    // An M2 stub (ruling 3): wave, tags, training, and the settled facts (ruling 9).
    private const string ShortswordStub =
        """{"id": "family.test.shortsword", "category": "weapon", "tags": ["blade"], "wave": "M2", "training": "martial", "verb": "verb.vex", "improvised": {"dice": ["1d4"]}}""";

    private const string OrbFamily =
        """{"id": "family.test.orb", "category": "focus", "tags": ["focus"], "wave": "M1", "focus": {"tradition": "arcane", "hands": "off"}, "improvised": {"dice": ["1d4"]}}""";

    private const string ItemId = "item.test.longsword";

    private static readonly ImmutableArray<ContentFile> RepositoryFiles =
        [.. ContentDirectory.Read(Path.Combine(RepoRoot.Find(), "content"))];

    // --- The fields ---

    [Fact]
    public void A_weapon_item_loads_with_its_weapon_block()
    {
        var item = Load(Longsword(LongswordWeapon)).Find<ItemDefinition>(ItemId)!;
        var w = item.Weapon!;

        Assert.NotNull(w);
        Assert.Equal([new WeaponDice(1, 8)], w.Dice.ToArray());
        Assert.Equal(new WeaponDice(1, 10), w.VersatileDice);
        Assert.Equal(DamageType.Slashing, w.DamageType);
        Assert.Equal(WeaponHands.Versatile, w.Hands);
        Assert.Equal(1, w.Reach);
        Assert.Equal("verb.parry", w.Verb);

        // Omitted optional keys take call 2's defaults; a melee weapon without minReach reads 1 (W 20.1).
        Assert.Null(w.AltDamageType);
        Assert.False(w.RiderFlag);
        Assert.False(w.Light);
        Assert.False(w.Finesse);
        Assert.Equal(1, w.MinReach);
        Assert.Null(w.Range);
        Assert.Null(w.ThrownRange);
        Assert.False(w.Loading);
        Assert.False(w.PointBlank);
    }

    [Fact]
    public void Every_optional_key_is_read()
    {
        string dagger = """{"dice": ["1d4"], "damageType": "piercing", "altDamageType": "slashing", "riderFlag": true, "hands": "oneHanded", "light": true, "finesse": true, "reach": 2, "minReach": 2, "thrown": {"range": 5}, "verb": "verb.nick"}""";
        var w = Load(Longsword(dagger), family: LongswordFamily.Replace("verb.parry", "verb.nick", StringComparison.Ordinal))
            .Find<ItemDefinition>(ItemId)!.Weapon!;

        Assert.Equal(
            (DamageType.Piercing, (DamageType?)DamageType.Slashing, true, WeaponHands.OneHanded, true, true, (int?)2, (int?)2, (int?)5),
            (w.DamageType, w.AltDamageType, w.RiderFlag, w.Hands, w.Light, w.Finesse, w.Reach, w.MinReach, w.ThrownRange));
        Assert.Null(w.VersatileDice);

        string bow = """{"dice": ["1d8"], "damageType": "piercing", "hands": "twoHanded", "range": 30, "loading": true, "pointBlank": true, "verb": "verb.parry"}""";
        var b = Load(Longsword(bow, slot: "twoHand", size: 2)).Find<ItemDefinition>(ItemId)!.Weapon!;

        Assert.Equal(((int?)null, (int?)null, (int?)30, true, true), (b.Reach, b.MinReach, b.Range, b.Loading, b.PointBlank));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(10)]
    [InlineData(11)]
    [InlineData(12)]
    [InlineData(13)]
    [InlineData(14)]
    public void Each_weapon_field_is_in_the_canonical_bytes(int field)
    {
        var item = Load(Longsword(LongswordWeapon)).Find<ItemDefinition>(ItemId)!;
        var w = item.Weapon!;
        var changed = field switch
        {
            0 => w with { Dice = [new WeaponDice(2, 8)] },
            1 => w with { VersatileDice = new WeaponDice(1, 12) },
            2 => w with { DamageType = DamageType.Piercing },
            3 => w with { AltDamageType = DamageType.Piercing },
            4 => w with { RiderFlag = true },
            5 => w with { Hands = WeaponHands.OneHanded },
            6 => w with { Light = true },
            7 => w with { Finesse = true },
            8 => w with { Reach = 2 },
            9 => w with { MinReach = 2 },
            10 => w with { Range = 30 },
            11 => w with { ThrownRange = 5 },
            12 => w with { Loading = true },
            13 => w with { PointBlank = true },
            _ => w with { Verb = "verb.push" },
        };

        Assert.NotEqual(CanonicalWriter.Serialize(w), CanonicalWriter.Serialize(changed));
        Assert.NotEqual(CanonicalWriter.Serialize(item), CanonicalWriter.Serialize(item with { Weapon = changed }));
    }

    [Fact]
    public void The_weapon_block_is_in_the_item_bytes()
    {
        var item = Load(Longsword(LongswordWeapon)).Find<ItemDefinition>(ItemId)!;

        Assert.NotEqual(CanonicalWriter.Serialize(item), CanonicalWriter.Serialize(item with { Weapon = null }));
    }

    [Fact]
    public void Properties_and_base_change_the_canonical_bytes()
    {
        // M1-16e-1 Task 3: fields 10 (properties) and 11 (base) of the item record; fields 14 (signature) and 15
        // (authored), M1-17d-1.
        var item = Load(Longsword(LongswordWeapon)).Find<ItemDefinition>(ItemId)!;
        byte[] bytes = CanonicalWriter.Serialize(item);

        Assert.NotEqual(bytes, CanonicalWriter.Serialize(item with { Properties = ["prop.quickdraw"] }));
        Assert.NotEqual(bytes, CanonicalWriter.Serialize(item with { Base = "item.weapon.longsword" }));
        Assert.NotEqual(bytes, CanonicalWriter.Serialize(item with { Signature = true }));
        Assert.NotEqual(bytes, CanonicalWriter.Serialize(item with { AuthoredProperty = "prop.unbowed" }));
        Assert.NotEqual(
            CanonicalWriter.Serialize(item with { Properties = ["prop.quickdraw", "prop.forestroke"] }),
            CanonicalWriter.Serialize(item with { Properties = ["prop.forestroke", "prop.quickdraw"] }));
    }

    [Fact]
    public void A_positional_fixture_item_has_no_properties()
    {
        // The record normalises a default array once, so no reader checks IsDefault.
        var item = ItemFixtures.Weapon("item.test.plain", EquipSlot.MainHand, 1, ItemFixtures.All[0].Weapon!);

        Assert.False(item.Properties.IsDefault);
        Assert.True(item.Properties.IsEmpty);
        Assert.Null(item.Base);
        Assert.NotEmpty(CanonicalWriter.Serialize(item));
    }

    // --- The load refusals ---

    [Theory]
    [InlineData("[\"1d8\"]", "[]", "dice")]
    [InlineData("[\"1d8\"]", "[\"2d7\"]", "dice[0]")]
    [InlineData("\"hands\": \"versatile\"", "\"hands\": \"oneHanded\"", "versatileDice")]
    [InlineData("\"versatileDice\": \"1d10\", ", "", "versatileDice")]
    [InlineData("\"reach\": 1", "\"reach\": 1, \"range\": 30", "range")]
    [InlineData(", \"reach\": 1", "", "reach")]
    [InlineData("\"reach\": 1", "\"range\": 30, \"minReach\": 1", "minReach")]
    [InlineData("\"reach\": 1", "\"reach\": 0", "reach")]
    [InlineData("\"reach\": 1", "\"reach\": 1, \"minReach\": 0", "minReach")]
    [InlineData("\"reach\": 1", "\"range\": 0", "range")]
    [InlineData("\"reach\": 1", "\"reach\": 1, \"thrown\": {\"range\": 0}", "thrown.range")]
    [InlineData("\"reach\": 1", "\"range\": 30, \"thrown\": {\"range\": 5}", "thrown")]
    [InlineData("\"reach\": 1", "\"reach\": 1, \"loading\": true", "loading")]
    [InlineData("\"reach\": 1", "\"reach\": 1, \"pointBlank\": true", "pointBlank")]
    [InlineData("\"damageType\": \"slashing\"", "\"damageType\": \"slashing\", \"altDamageType\": \"slashing\"", "altDamageType")]
    [InlineData("\"hands\": \"versatile\"", "\"hands\": \"both\"", "hands")]
    [InlineData("\"reach\": 1", "\"reach\": 1, \"strengthClass\": \"heavy\"", "strengthClass")]
    [InlineData("\"reach\": 1", "\"reach\": 1, \"ability\": \"strength\"", "ability")]
    [InlineData("\"reach\": 1", "\"reach\": 1, \"training\": \"martial\"", "training")]
    [InlineData(", \"verb\": \"verb.parry\"", "", "verb")]
    [InlineData("\"damageType\": \"slashing\", ", "", "damageType")]
    public void Weapon_block_refusals(string from, string to, string field)
    {
        string weapon = LongswordWeapon.Replace(from, to, StringComparison.Ordinal);
        Assert.NotEqual(LongswordWeapon, weapon);

        var ex = Assert.Throws<ContentLoadException>(() => Load(Longsword(weapon)));

        Assert.Equal((ItemsKind.File, "$.items[0].weapon." + field), (ex.File, ex.Field));
    }

    [Fact]
    public void A_weapon_die_count_above_20_is_refused()
    {
        string weapon = LongswordWeapon.Replace("[\"1d8\"]", "[\"21d8\"]", StringComparison.Ordinal);

        var ex = Assert.Throws<ContentLoadException>(() => Load(Longsword(weapon)));

        Assert.Equal((ItemsKind.File, "$.items[0].weapon.dice[0]"), (ex.File, ex.Field));
        Assert.Contains("at most 20", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_weapon_die_count_of_20_loads()
    {
        string weapon = LongswordWeapon.Replace("[\"1d8\"]", "[\"20d8\"]", StringComparison.Ordinal);

        var item = Load(Longsword(weapon)).Find<ItemDefinition>(ItemId)!;

        Assert.Equal(new WeaponDice(20, 8), item.Weapon!.Dice[0]);
    }

    [Fact]
    public void A_versatile_die_count_above_20_is_refused()
    {
        string weapon = LongswordWeapon.Replace("\"1d10\"", "\"21d10\"", StringComparison.Ordinal);

        var ex = Assert.Throws<ContentLoadException>(() => Load(Longsword(weapon)));

        Assert.Equal((ItemsKind.File, "$.items[0].weapon.versatileDice"), (ex.File, ex.Field));
        Assert.Contains("at most 20", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Two_weapon_die_groups_are_refused()
    {
        string weapon = LongswordWeapon.Replace("[\"1d8\"]", "[\"1d8\", \"1d6\"]", StringComparison.Ordinal);

        var ex = Assert.Throws<ContentLoadException>(() => Load(Longsword(weapon)));

        Assert.Equal((ItemsKind.File, "$.items[0].weapon.dice"), (ex.File, ex.Field));
        Assert.Contains("one die group", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_weapon_naming_no_verb_is_refused()
    {
        string weapon = LongswordWeapon.Replace("verb.parry", "verb.none", StringComparison.Ordinal);

        var ex = Assert.Throws<ContentLoadException>(() => Load(Longsword(weapon)));

        Assert.Equal((ItemsKind.File, "$.items[0].weapon.verb"), (ex.File, ex.Field));
    }

    [Fact]
    public void An_item_of_a_later_wave_stub_family_is_refused()
    {
        // Review Focus 2: an item naming an M2 stub family cannot load, so a stub is never half-built by accident.
        string item = Longsword(LongswordWeapon.Replace("verb.parry", "verb.vex", StringComparison.Ordinal))
            .Replace("family.test.longsword", "family.test.shortsword", StringComparison.Ordinal);

        var ex = Assert.Throws<ContentLoadException>(() => Load(item));

        Assert.Equal((ItemsKind.File, "$.items[0].family"), (ex.File, ex.Field));
        Assert.Contains("is a M2 stub; its step fills it", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_item_of_a_focus_family_is_refused()
    {
        string orb = """{"id": "item.test.longsword", "family": "family.test.orb", "category": "focus", "rarity": "mundane", "size": 1, "equip": {"slot": "offHand"}, "beltable": false}""";

        var ex = Assert.Throws<ContentLoadException>(() => Load(orb));

        Assert.Equal((ItemsKind.File, "$.items[0].family"), (ex.File, ex.Field));
        Assert.Contains("focus", ex.Message, StringComparison.Ordinal);
    }

    // The longsword item with the given weapon block, first in the repository items.
    private static string Longsword(string weapon, string slot = "mainHand", int size = 1) =>
        "{\"id\": \"" + ItemId + "\", \"family\": \"family.test.longsword\", \"category\": \"weapon\", \"rarity\": \"mundane\", \"size\": "
        + size.ToString(System.Globalization.CultureInfo.InvariantCulture) + ", \"equip\": {\"slot\": \"" + slot
        + "\"}, \"beltable\": false, \"weapon\": " + weapon + "}";

    // The repository with the test families and its name string added, and item as the first item.
    private static ContentSet Load(string item, string family = LongswordFamily) =>
        ContentLoader.Load(RepositoryFiles.Select(f => f.Name switch
        {
            FamiliesKind.File => f with { Text = Prepend(f.Text, "\"families\": [", string.Join(", ", family, ShortswordStub, OrbFamily)) },
            ItemsKind.File => f with { Text = Prepend(f.Text, "\"items\": [", item) },
            "strings/en.json" => f with
            {
                Text = Prepend(f.Text, "\"strings\": [", "{\"key\": \"" + ItemId + ".name\", \"text\": \"Longsword\", \"field\": \"name\"}"),
            },
            _ => f,
        }));

    private static string Prepend(string text, string array, string records)
    {
        string changed = text.Replace(array, array + records + ", ", StringComparison.Ordinal);
        Assert.NotEqual(text, changed);
        return changed;
    }
}
