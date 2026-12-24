using System;
using System.Collections.Immutable;
using System.Linq;
using System.Text.Json.Serialization;
using Dungeon.Core.Canonical;
using Dungeon.Core.Content;
using static Dungeon.Core.Content.ContentJson;

namespace Dungeon.Core.Items;

/// <summary>How a unit may take something from its pack in combat (ITEMS 5.1). Only <see cref="Action"/> is approved.</summary>
public enum PackInCombat
{
    /// <summary>Retrieving from the pack costs an action (a client decision).</summary>
    Action,
}

/// <summary>One <c>stackMax</c> entry: the stack size of the consumable kind or category <see cref="Key"/>.</summary>
public sealed record StackLimit(string Key, int Max);

/// <summary>
/// The inventory tuning, <c>items/inventory.json</c> (ITEMS 5.1), M1 keys only: pack, belt and trinket slots, the weapon
/// sets, the stack sizes by consumable kind or category, <c>packInCombat</c>, the <c>consumables</c> values and the supply
/// cap and start. One record, with id <see cref="RecordId"/>. <see cref="StackMaxes"/> holds exactly
/// the eight keys of <see cref="StackKeys"/>, ordinal
/// by key. <see cref="PotionPermille"/> is the share of Recovery a potion heals, in thousandths (CN 7.2), and
/// <see cref="HeroKitPotions"/> the healing potions in a hero's starting kit (DH-37; any value but 2 needs the client).
/// <see cref="SupplyCap"/> is the most supply the party carries and <see cref="SupplyStart"/> a run's first supply, given
/// by <see cref="RunStart.Begin"/> (M1-18b).
/// </summary>
public sealed record InventoryTuning(
    string File,
    int PackBase,
    int PackMin,
    int BulkySize,
    int BeltSlots,
    int BeltSlotsMax,
    int TrinketSlots,
    int WeaponSets,
    ImmutableArray<StackLimit> StackMaxes,
    PackInCombat PackInCombat,
    int PotionPermille,
    int HeroKitPotions,
    int SupplyCap,
    int SupplyStart) : ContentRecord(File, RecordId)
{
    /// <summary>The one record's id. It is not a manifest id (<see cref="InventoryKind"/> keeps <c>IdsAreContentIds</c> false).</summary>
    public const string RecordId = "inventory";

    /// <summary>The <c>stackMax</c> keys: the five consumable kinds, then the three stacking categories (ITEMS 5.1).</summary>
    public static readonly ImmutableArray<string> StackKeys =
        ["potion", "tonic", "flask", "coating", "remedy", "scroll", "wand", "talisman"];

    /// <summary>The ITEMS 5.1 values, used when no <c>items/inventory.json</c> is loaded.</summary>
    public static InventoryTuning Default { get; } = new(
        InventoryKind.File,
        PackBase: 3,
        PackMin: 2,
        BulkySize: 2,
        BeltSlots: 2,
        BeltSlotsMax: 3,
        TrinketSlots: 2,
        WeaponSets: 2,
        Sorted([
            new("potion", 3), new("tonic", 3), new("flask", 2), new("coating", 2),
            new("remedy", 1), new("scroll", 1), new("wand", 1), new("talisman", 1),
        ]),
        PackInCombat.Action,
        PotionPermille: 1000,
        HeroKitPotions: 2,
        SupplyCap: 3,
        SupplyStart: 2);

    /// <summary>The stack size of <paramref name="key"/>. Throws <see cref="ArgumentException"/> if it is not a <c>stackMax</c> key.</summary>
    public int StackMax(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        foreach (var limit in StackMaxes)
        {
            if (string.Equals(limit.Key, key, StringComparison.Ordinal))
            {
                return limit.Max;
            }
        }

        throw new ArgumentException($"\"{key}\" is not a stackMax key.", nameof(key));
    }

    /// <summary>The <c>consumables</c> keys, which an item's <c>use.effect.permille</c> names.</summary>
    public static readonly ImmutableArray<string> ConsumableKeys = ["potionPermille"];

    /// <summary>The <c>consumables</c> value of <paramref name="key"/>. Throws <see cref="ArgumentException"/> if it is not one of <see cref="ConsumableKeys"/>.</summary>
    public int Consumable(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return string.Equals(key, "potionPermille", StringComparison.Ordinal)
            ? PotionPermille
            : throw new ArgumentException($"\"{key}\" is not a consumables key.", nameof(key));
    }

    /// <inheritdoc />
    public override void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(14);
        w.String(0, Id);
        w.Int32(1, PackBase);
        w.Int32(2, PackMin);
        w.Int32(3, BulkySize);
        w.Int32(4, BeltSlots);
        w.Int32(5, BeltSlotsMax);
        w.Int32(6, TrinketSlots);
        w.Int32(7, WeaponSets);
        w.List(8, StackMaxes, (iw, s) => iw.Record(0, new StackBytes(s)));
        w.Enum(9, PackInCombat);
        w.Int32(10, PotionPermille);
        w.Int32(11, SupplyCap);
        w.Int32(12, SupplyStart);
        w.Int32(13, HeroKitPotions);
        w.EndRecord();
    }

    /// <summary><paramref name="limits"/> ordinal by key.</summary>
    internal static ImmutableArray<StackLimit> Sorted(ImmutableArray<StackLimit> limits) =>
        limits.OrderBy(l => l.Key, StringComparer.Ordinal).ToImmutableArray();

    private sealed record StackBytes(StackLimit Limit) : ICanonical
    {
        public void WriteCanonical(CanonicalWriter w)
        {
            w.BeginRecord(2);
            w.String(0, Limit.Key);
            w.Int32(1, Limit.Max);
            w.EndRecord();
        }
    }
}

/// <summary>
/// The inventory tuning file, <c>items/inventory.json</c>: one JSON object of the ITEMS 5.1 shape (not a record array),
/// read as one <see cref="InventoryTuning"/>. Every key is required and no other is allowed; errors are named at
/// <c>$.&lt;key&gt;</c> (a <c>stackMax</c> entry at <c>$.stackMax.&lt;key&gt;</c>, and <c>consumables {potionPermille, heroKitPotions}</c>,
/// each at least 1, at <c>$.consumables.&lt;key&gt;</c>). <c>heroKitPotions</c> is at most <c>stackMax.potion</c>: a kit has
/// one stack.
/// </summary>
public sealed class InventoryKind : ContentKind
{
    /// <summary>The file name.</summary>
    public const string File = "items/inventory.json";

    /// <inheritdoc />
    public override string FileName => File;

    /// <inheritdoc />
    /// <remarks>The file is one object, so this name is never part of an error path: one record cannot repeat an id.</remarks>
    public override string ArrayName => "inventory";

    /// <inheritdoc />
    public override ImmutableArray<ContentRecord> Read(ContentFile file)
    {
        var dto = ContentJson.Read<InventoryDto>(file);
        int packBase = AtLeast(file, "$.packBase", dto.PackBase, 0);
        int packMin = AtLeast(file, "$.packMin", dto.PackMin, 1);
        int bulkySize = AtLeast(file, "$.bulkySize", dto.BulkySize, 2);
        int supplyCap = AtLeast(file, "$.supplyCap", dto.SupplyCap, 1);
        int supplyStart = AtLeast(file, "$.supplyStart", dto.SupplyStart, 0);
        if (supplyStart > supplyCap)
        {
            throw new ContentLoadException(
                file.Name, "$.supplyStart", $"supplyStart ({supplyStart}) is above supplyCap ({supplyCap}).");
        }

        int beltSlots = AtLeast(file, "$.beltSlots", dto.BeltSlots, 1);
        int beltSlotsMax = Need(file, "$.beltSlotsMax", dto.BeltSlotsMax);
        if (beltSlots > beltSlotsMax)
        {
            throw new ContentLoadException(
                file.Name, "$.beltSlots", $"beltSlots ({beltSlots}) is above beltSlotsMax ({beltSlotsMax}).");
        }

        int trinketSlots = AtLeast(file, "$.trinketSlots", dto.TrinketSlots, 0);
        int weaponSets = Need(file, "$.weaponSets", dto.WeaponSets);
        if (weaponSets != 2)
        {
            throw new ContentLoadException(file.Name, "$.weaponSets", "weaponSets is 2: the model has sets A and B.");
        }

        var stack = Need(file, "$.stackMax", dto.StackMax);
        int?[] values = [stack.Potion, stack.Tonic, stack.Flask, stack.Coating, stack.Remedy, stack.Scroll, stack.Wand, stack.Talisman];
        var limits = ImmutableArray.CreateBuilder<StackLimit>(values.Length);
        for (int i = 0; i < values.Length; i++)
        {
            string key = InventoryTuning.StackKeys[i];
            limits.Add(new StackLimit(key, AtLeast(file, Member("$.stackMax", key), values[i], 1)));
        }

        var packInCombat = PackInCombatOf(file, "$.packInCombat", dto.PackInCombat);
        var consumables = Need(file, "$.consumables", dto.Consumables);
        int potionPermille = AtLeast(file, "$.consumables.potionPermille", consumables.PotionPermille, 1);
        int heroKitPotions = AtLeast(file, "$.consumables.heroKitPotions", consumables.HeroKitPotions, 1);
        int potionStack = Need(file, "$.stackMax.potion", stack.Potion);
        if (heroKitPotions > potionStack)
        {
            throw new ContentLoadException(
                file.Name,
                "$.consumables.heroKitPotions",
                $"heroKitPotions ({heroKitPotions}) is above stackMax.potion ({potionStack}): a kit has one stack.");
        }

        return
        [
            new InventoryTuning(
                file.Name,
                packBase,
                packMin,
                bulkySize,
                beltSlots,
                beltSlotsMax,
                trinketSlots,
                weaponSets,
                InventoryTuning.Sorted(limits.MoveToImmutable()),
                packInCombat,
                potionPermille,
                heroKitPotions,
                supplyCap,
                supplyStart),
        ];
    }

    private static int AtLeast(ContentFile file, string field, int? value, int min)
    {
        int v = Need(file, field, value);
        return v >= min ? v : throw new ContentLoadException(file.Name, field, $"the value is {v}; it is at least {min}.");
    }

    // ITEMS 5.1: action is the client's decision; freeOncePerFight and closed exist in the spec but are not approved.
    private static PackInCombat PackInCombatOf(ContentFile file, string field, string? s)
    {
        string value = RuleString(file, field, s);
        return string.Equals(value, "action", StringComparison.Ordinal)
            ? PackInCombat.Action
            : throw new ContentLoadException(
                file.Name, field, $"packInCombat is \"action\"; \"{value}\" or any other value needs client approval (ITEMS 5.1).");
    }

    private sealed class InventoryDto
    {
        [JsonPropertyName("packBase")] public int? PackBase { get; set; }
        [JsonPropertyName("packMin")] public int? PackMin { get; set; }
        [JsonPropertyName("bulkySize")] public int? BulkySize { get; set; }
        [JsonPropertyName("supplyCap")] public int? SupplyCap { get; set; }
        [JsonPropertyName("supplyStart")] public int? SupplyStart { get; set; }
        [JsonPropertyName("beltSlots")] public int? BeltSlots { get; set; }
        [JsonPropertyName("beltSlotsMax")] public int? BeltSlotsMax { get; set; }
        [JsonPropertyName("trinketSlots")] public int? TrinketSlots { get; set; }
        [JsonPropertyName("weaponSets")] public int? WeaponSets { get; set; }
        [JsonPropertyName("stackMax")] public StackMaxDto? StackMax { get; set; }
        [JsonPropertyName("packInCombat")] public string? PackInCombat { get; set; }
        [JsonPropertyName("consumables")] public ConsumablesDto? Consumables { get; set; }
    }

    private sealed class ConsumablesDto
    {
        [JsonPropertyName("potionPermille")] public int? PotionPermille { get; set; }
        [JsonPropertyName("heroKitPotions")] public int? HeroKitPotions { get; set; }
    }

    private sealed class StackMaxDto
    {
        [JsonPropertyName("potion")] public int? Potion { get; set; }
        [JsonPropertyName("tonic")] public int? Tonic { get; set; }
        [JsonPropertyName("flask")] public int? Flask { get; set; }
        [JsonPropertyName("coating")] public int? Coating { get; set; }
        [JsonPropertyName("remedy")] public int? Remedy { get; set; }
        [JsonPropertyName("scroll")] public int? Scroll { get; set; }
        [JsonPropertyName("wand")] public int? Wand { get; set; }
        [JsonPropertyName("talisman")] public int? Talisman { get; set; }
    }
}
