using System;
using System.Collections.Immutable;
using System.Text.Json.Serialization;
using Dungeon.Core.Content;
using static Dungeon.Core.Content.ContentJson;

namespace Dungeon.Core.Items;

/// <summary>
/// The item families, <c>items/families.json</c>: records <c>{id, category, tags?, basePrice?}</c> with content ids that
/// start <c>family.</c>. Tags are distinct; <c>basePrice</c>, if present, is at least 1.
/// </summary>
public sealed class FamiliesKind : ContentKind
{
    /// <summary>The file name.</summary>
    public const string File = "items/families.json";

    /// <inheritdoc />
    public override string FileName => File;

    /// <inheritdoc />
    public override string ArrayName => "families";

    /// <inheritdoc />
    public override bool IdsAreContentIds => true;

    /// <inheritdoc />
    public override ImmutableArray<ContentRecord> Read(ContentFile file)
    {
        var rows = Need(file, "$.families", ContentJson.Read<FamiliesDto>(file).Families);
        var result = ImmutableArray.CreateBuilder<ContentRecord>(rows.Length);
        for (int i = 0; i < rows.Length; i++)
        {
            string at = Item("$.families", i);
            var f = Need(file, at, rows[i]);
            int? basePrice = f.BasePrice;
            if (basePrice < 1)
            {
                throw new ContentLoadException(file.Name, Member(at, "basePrice"), $"the value is {basePrice}; it is at least 1.");
            }

            result.Add(new FamilyDefinition(
                file.Name,
                ItemsKind.PrefixedId(file, Member(at, "id"), f.Id, "family."),
                ParseLowerEnum<ItemCategory>(file, Member(at, "category"), f.Category),
                ItemsKind.Tags(file, Member(at, "tags"), f.Tags),
                basePrice));
        }

        return result.MoveToImmutable();
    }

    private sealed class FamiliesDto
    {
        [JsonPropertyName("families")] public FamilyDto?[]? Families { get; set; }
    }

    private sealed class FamilyDto
    {
        [JsonPropertyName("id")] public string? Id { get; set; }
        [JsonPropertyName("category")] public string? Category { get; set; }
        [JsonPropertyName("tags")] public string?[]? Tags { get; set; }
        [JsonPropertyName("basePrice")] public int? BasePrice { get; set; }
    }
}

/// <summary>
/// The item records, <c>items/items.json</c>: <c>{id, family, category, kind?, tags?, rarity, size, equip: {slot},
/// beltable}</c> with content ids that start <c>item.</c>. Strict JSON, so every later field (<c>channels</c>,
/// <c>value</c>, <c>use</c>, <c>weapon{}</c> ...) is refused until its step adds it. <see cref="Resolve"/> checks each
/// record with <see cref="ItemRules.Check"/> against the loaded tuning (else <see cref="InventoryTuning.Default"/>), that
/// its family exists with the same category, and that it has the name string <c>&lt;id&gt;.name</c>.
/// </summary>
public sealed class ItemsKind : ContentKind
{
    /// <summary>The file name.</summary>
    public const string File = "items/items.json";

    private const string Strings = "strings/en.json";

    /// <inheritdoc />
    public override string FileName => File;

    /// <inheritdoc />
    public override string ArrayName => "items";

    /// <inheritdoc />
    public override bool IdsAreContentIds => true;

    /// <inheritdoc />
    public override ImmutableArray<ContentRecord> Read(ContentFile file)
    {
        var rows = Need(file, "$.items", ContentJson.Read<ItemsDto>(file).Items);
        var result = ImmutableArray.CreateBuilder<ContentRecord>(rows.Length);
        for (int i = 0; i < rows.Length; i++)
        {
            string at = Item("$.items", i);
            var r = Need(file, at, rows[i]);
            string id = PrefixedId(file, Member(at, "id"), r.Id, "item.");
            string family = Id(file, Member(at, "family"), r.Family).Value;
            var category = ParseLowerEnum<ItemCategory>(file, Member(at, "category"), r.Category);
            ConsumableKind? kind = r.Kind is null ? null : ParseLowerEnum<ConsumableKind>(file, Member(at, "kind"), r.Kind);
            var tags = Tags(file, Member(at, "tags"), r.Tags);
            var rarity = ParseLowerEnum<Rarity>(file, Member(at, "rarity"), r.Rarity);
            int size = Need(file, Member(at, "size"), r.Size);
            var equip = Need(file, Member(at, "equip"), r.Equip);
            var slot = ParseLowerEnum<EquipSlot>(file, Member(Member(at, "equip"), "slot"), equip.Slot);
            bool beltable = Need(file, Member(at, "beltable"), r.Beltable);
            result.Add(new ItemDefinition(file.Name, id, family, category, kind, tags, rarity, size, slot, beltable));
        }

        return result.MoveToImmutable();
    }

    /// <inheritdoc />
    public override void Resolve(ContentSet set)
    {
        var tuning = set.Find<InventoryTuning>(InventoryTuning.RecordId) ?? InventoryTuning.Default;
        var rows = set.RecordsIn(FileName);
        for (int i = 0; i < rows.Length; i++)
        {
            string at = Item("$.items", i);
            var item = (ItemDefinition)rows[i];
            if (ItemRules.Problem(item, tuning) is { } problem)
            {
                throw new ContentLoadException(FileName, Member(at, problem.Field), problem.Message);
            }

            var family = set.Find<FamilyDefinition>(item.Family)
                ?? throw new ContentLoadException(FileName, Member(at, "family"), $"\"{item.Family}\" names no family.");
            if (family.Category != item.Category)
            {
                throw new ContentLoadException(
                    FileName, Member(at, "category"), $"the family \"{family.Id}\" is a {family.Category}, not a {item.Category}.");
            }

            string key = item.Id + ".name";
            var name = set.Find<StringEntry>(key);
            if (name is null || name.Field != StringField.Name)
            {
                throw new ContentLoadException(FileName, Member(at, "id"), $"item \"{item.Id}\" has no name string \"{key}\" in {Strings}.");
            }
        }
    }

    /// <summary>A content id at <paramref name="field"/> that starts with <paramref name="prefix"/>.</summary>
    internal static string PrefixedId(ContentFile file, string field, string? s, string prefix)
    {
        string id = Id(file, field, s).Value;
        return id.StartsWith(prefix, StringComparison.Ordinal) && id.Length > prefix.Length
            ? id
            : throw new ContentLoadException(file.Name, field, $"\"{id}\" does not start with \"{prefix}\".");
    }

    /// <summary>An optional tag list: absent is empty; each tag is a rules string and none repeats.</summary>
    internal static ImmutableArray<string> Tags(ContentFile file, string field, string?[]? items)
    {
        if (items is null)
        {
            return ImmutableArray<string>.Empty;
        }

        var tags = RuleStrings(file, field, items);
        for (int i = 1; i < tags.Length; i++)
        {
            for (int j = 0; j < i; j++)
            {
                if (string.Equals(tags[i], tags[j], StringComparison.Ordinal))
                {
                    throw new ContentLoadException(file.Name, Item(field, i), $"the tag \"{tags[i]}\" appears twice.");
                }
            }
        }

        return tags;
    }

    private sealed class ItemsDto
    {
        [JsonPropertyName("items")] public ItemDto?[]? Items { get; set; }
    }

    private sealed class ItemDto
    {
        [JsonPropertyName("id")] public string? Id { get; set; }
        [JsonPropertyName("family")] public string? Family { get; set; }
        [JsonPropertyName("category")] public string? Category { get; set; }
        [JsonPropertyName("kind")] public string? Kind { get; set; }
        [JsonPropertyName("tags")] public string?[]? Tags { get; set; }
        [JsonPropertyName("rarity")] public string? Rarity { get; set; }
        [JsonPropertyName("size")] public int? Size { get; set; }
        [JsonPropertyName("equip")] public EquipDto? Equip { get; set; }
        [JsonPropertyName("beltable")] public bool? Beltable { get; set; }
    }

    private sealed class EquipDto
    {
        [JsonPropertyName("slot")] public string? Slot { get; set; }
    }
}
