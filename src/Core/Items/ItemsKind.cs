using System;
using System.Collections.Immutable;
using System.Text.Json.Serialization;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using static Dungeon.Core.Content.ContentJson;

namespace Dungeon.Core.Items;

/// <summary>
/// The item families, <c>items/families.json</c>: records <c>{id, category, tags?, basePrice?, wave?, training?,
/// strengthClass?, verb?, improvised? {dice, haftStrike?}, focus? {tradition, hands}, srd?, srdSource?, adapted?}</c> with
/// content ids that start <c>family.</c>. Tags are distinct; <c>basePrice</c>, if present, is at least 1. The weapon and
/// focus fields (M1-16a plan call 3) are refused, at <c>$.families[i].&lt;key&gt;</c>: on a family that is neither a weapon
/// nor a focus family (M1-17 adds the armour fields); <c>wave</c> missing on a weapon or focus family; <c>training</c>
/// missing on a weapon family; <c>focus</c> on a weapon family; a weapon or focus family tag outside
/// <see cref="GroupTags"/> (W 10.2: chassis facts are fields, never tags); <c>bow</c> or <c>crossbow</c> without
/// <c>launcher</c>; an <c>improvised</c> die that is not <c>NdS</c> with S in {4, 6, 8, 10, 12}; a <c>focus</c> without
/// <c>tradition</c> or <c>hands</c>; unknown keys (strict JSON, so <c>strengthThreshold</c> and <c>ability</c> are refused,
/// W 10.1, W 20.1). <c>verb</c>, <c>strengthClass</c>, <c>improvised</c> and <c>focus</c> are optional here: the W 21.1
/// static checks enforce them, so their failing fixtures load. <see cref="Resolve"/> refuses a <c>verb</c> that names no
/// verb record.
/// </summary>
public sealed class FamiliesKind : ContentKind
{
    /// <summary>The file name.</summary>
    public const string File = "items/families.json";

    /// <summary>The weapon and focus group tags of W 10.2, ordinal: the only tags a weapon or focus family may carry.</summary>
    public static readonly ImmutableArray<string> GroupTags =
        ["axe", "blade", "bow", "crossbow", "flexible", "focus", "impact", "launcher", "polearm", "spear", "thrown"];

    /// <summary>The top-level group tags, ordinal: <see cref="GroupTags"/> without the subtags <c>bow</c> and <c>crossbow</c>.</summary>
    public static readonly ImmutableArray<string> TopLevelGroupTags =
        ["axe", "blade", "flexible", "focus", "impact", "launcher", "polearm", "spear", "thrown"];

    private const string Launcher = "launcher";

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

            string id = ItemsKind.PrefixedId(file, Member(at, "id"), f.Id, "family.");
            var category = ParseLowerEnum<ItemCategory>(file, Member(at, "category"), f.Category);
            var tags = ItemsKind.Tags(file, Member(at, "tags"), f.Tags);
            result.Add(category is ItemCategory.Weapon or ItemCategory.Focus
                ? WeaponOrFocus(file, at, f, id, category, tags, basePrice)
                : Plain(file, at, f, id, category, tags, basePrice));
        }

        return result.MoveToImmutable();
    }

    /// <inheritdoc />
    public override void Resolve(ContentSet set)
    {
        var rows = set.RecordsIn(FileName);
        for (int i = 0; i < rows.Length; i++)
        {
            var family = (FamilyDefinition)rows[i];
            if (family.Verb is { } verb && set.Find<VerbDefinition>(verb) is null)
            {
                throw new ContentLoadException(FileName, Member(Item("$.families", i), "verb"), $"\"{verb}\" names no verb.");
            }
        }
    }

    // A family that is neither a weapon nor a focus family: none of the weapon and focus keys.
    private static FamilyDefinition Plain(
        ContentFile file, string at, FamilyDto f, string id, ItemCategory category, ImmutableArray<string> tags, int? basePrice)
    {
        (string Key, bool Present)[] keys =
        [
            ("wave", f.Wave is not null),
            ("training", f.Training is not null),
            ("strengthClass", f.StrengthClass is not null),
            ("verb", f.Verb is not null),
            ("improvised", f.Improvised is not null),
            ("focus", f.Focus is not null),
            ("srd", f.Srd is not null),
            ("srdSource", f.SrdSource is not null),
            ("adapted", f.Adapted is not null),
        ];
        foreach (var (key, present) in keys)
        {
            if (present)
            {
                throw new ContentLoadException(
                    file.Name, Member(at, key), $"{key} belongs to a weapon or focus family, not a {category} family.");
            }
        }

        return new FamilyDefinition(file.Name, id, category, tags, basePrice);
    }

    private static FamilyDefinition WeaponOrFocus(
        ContentFile file, string at, FamilyDto f, string id, ItemCategory category, ImmutableArray<string> tags, int? basePrice)
    {
        bool weapon = category == ItemCategory.Weapon;
        GroupTagsOnly(file, Member(at, "tags"), tags);

        string waveText = RuleString(file, Member(at, "wave"), f.Wave);
        var wave = Waves.TryParse(waveText, out var w)
            ? w
            : throw new ContentLoadException(file.Name, Member(at, "wave"), $"unknown wave \"{waveText}\".");

        WeaponTraining? training = f.Training is null && !weapon
            ? null
            : ParseLowerEnum<WeaponTraining>(file, Member(at, "training"), f.Training);
        WeaponStrengthClass? strengthClass = f.StrengthClass is null
            ? null
            : ParseLowerEnum<WeaponStrengthClass>(file, Member(at, "strengthClass"), f.StrengthClass);
        string? verb = f.Verb is null ? null : Id(file, Member(at, "verb"), f.Verb).Value;
        var improvised = f.Improvised is null ? null : Improvised(file, Member(at, "improvised"), f.Improvised);

        FocusFacts? focus = null;
        if (f.Focus is not null)
        {
            if (weapon)
            {
                throw new ContentLoadException(file.Name, Member(at, "focus"), "focus belongs to a focus family, not a weapon family.");
            }

            focus = new FocusFacts(
                ParseLowerEnum<FocusTradition>(file, Member(Member(at, "focus"), "tradition"), f.Focus.Tradition),
                ParseLowerEnum<FocusHands>(file, Member(Member(at, "focus"), "hands"), f.Focus.Hands));
        }

        return new FamilyDefinition(
            file.Name,
            id,
            category,
            tags,
            basePrice,
            wave,
            training,
            strengthClass,
            verb,
            improvised,
            focus,
            f.Srd ?? false,
            OptionalRuleString(file, Member(at, "srdSource"), f.SrdSource),
            f.Adapted ?? false);
    }

    // Every tag is a W 10.2 group tag, and a bow or crossbow is also a launcher.
    private static void GroupTagsOnly(ContentFile file, string field, ImmutableArray<string> tags)
    {
        bool launcher = false;
        string? subtag = null;
        for (int j = 0; j < tags.Length; j++)
        {
            if (GroupTags.BinarySearch(tags[j], StringComparer.Ordinal) < 0)
            {
                throw new ContentLoadException(
                    file.Name,
                    Item(field, j),
                    $"\"{tags[j]}\" is not a group tag (W 10.2); the tags are {string.Join(", ", GroupTags)}. Chassis facts are fields.");
            }

            launcher |= string.Equals(tags[j], Launcher, StringComparison.Ordinal);
            if (tags[j] is "bow" or "crossbow")
            {
                subtag ??= tags[j];
            }
        }

        if (subtag is not null && !launcher)
        {
            throw new ContentLoadException(file.Name, field, $"the tag \"{subtag}\" needs \"{Launcher}\" (W 10.2).");
        }
    }

    private static ImprovisedAttack Improvised(ContentFile file, string field, ImprovisedDto dto)
    {
        string diceField = Member(field, "dice");
        var items = Need(file, diceField, dto.Dice);
        if (items.Length == 0)
        {
            throw new ContentLoadException(file.Name, diceField, "the list is empty; an improvised attack has at least one die.");
        }

        if (items.Length > 1)
        {
            throw new ContentLoadException(
                file.Name, diceField, "a weapon has one die group; several groups have no meaning yet (M1-16b lead's call 4).");
        }

        var dice = ImmutableArray.CreateBuilder<WeaponDice>(items.Length);
        for (int j = 0; j < items.Length; j++)
        {
            dice.Add(WeaponDice.Read(file, Item(diceField, j), items[j]));
        }

        return new ImprovisedAttack(dice.MoveToImmutable(), dto.HaftStrike ?? false);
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
        [JsonPropertyName("wave")] public string? Wave { get; set; }
        [JsonPropertyName("training")] public string? Training { get; set; }
        [JsonPropertyName("strengthClass")] public string? StrengthClass { get; set; }
        [JsonPropertyName("verb")] public string? Verb { get; set; }
        [JsonPropertyName("improvised")] public ImprovisedDto? Improvised { get; set; }
        [JsonPropertyName("focus")] public FocusDto? Focus { get; set; }
        [JsonPropertyName("srd")] public bool? Srd { get; set; }
        [JsonPropertyName("srdSource")] public string? SrdSource { get; set; }
        [JsonPropertyName("adapted")] public bool? Adapted { get; set; }
    }

    private sealed class ImprovisedDto
    {
        [JsonPropertyName("dice")] public string?[]? Dice { get; set; }
        [JsonPropertyName("haftStrike")] public bool? HaftStrike { get; set; }
    }

    private sealed class FocusDto
    {
        [JsonPropertyName("tradition")] public string? Tradition { get; set; }
        [JsonPropertyName("hands")] public string? Hands { get; set; }
    }
}

/// <summary>
/// The item records, <c>items/items.json</c>: <c>{id, family, category, kind?, tags?, rarity, size, equip: {slot},
/// beltable, weapon?}</c> with content ids that start <c>item.</c>. Strict JSON, so every later field (<c>channels</c>,
/// <c>value</c>, <c>use</c>, <c>focus{}</c> ...) is refused until its step adds it, and so is any key of <c>weapon{}</c>
/// outside W 20.1 (<c>strengthClass</c>, <c>training</c>, <c>ability</c>: W 21.1 rules 5 and 8).
/// <c>weapon{dice, versatileDice?, damageType, altDamageType?, riderFlag?, hands, light?, finesse?, reach?, minReach?,
/// range?, thrown? {range}, loading?, pointBlank?, verb}</c> (M1-16a plan call 2) is refused, at
/// <c>$.items[i].weapon.&lt;field&gt;</c>, when: <c>dice</c> is empty or a die is not <c>NdS</c> with S in {4, 6, 8, 10,
/// 12}; <c>versatileDice</c> is present other than exactly when <c>hands</c> is <c>versatile</c>; not exactly one of
/// <c>reach</c> and <c>range</c> is present; <c>minReach</c> or <c>thrown</c> appears without <c>reach</c>;
/// <c>reach</c>, <c>minReach</c>, <c>range</c> or <c>thrown.range</c> is below 1; <c>loading</c> or <c>pointBlank</c> is
/// true without <c>range</c>; <c>altDamageType</c> equals <c>damageType</c>. A melee weapon without <c>minReach</c> reads 1
/// (W 20.1). Reach above <c>reachMax</c> and <c>minReach</c> above <c>reach</c> are left to the W 21.1 static check.
/// <see cref="Resolve"/> checks each record with <see cref="ItemRules.Check"/> against the loaded tuning (else
/// <see cref="InventoryTuning.Default"/>); that its family exists with the same category, is not a focus family (focus
/// items are M2) and is not a stub of a wave later than <see cref="Waves.Build"/>; that <c>weapon.verb</c> names a verb;
/// and that it has the name string <c>&lt;id&gt;.name</c>.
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
            var weapon = r.Weapon is null ? null : Weapon(file, Member(at, "weapon"), r.Weapon);
            result.Add(new ItemDefinition(file.Name, id, family, category, kind, tags, rarity, size, slot, beltable, weapon));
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

            if (family.Category == ItemCategory.Weapon && family.Wave is { } wave && wave > Waves.Build)
            {
                throw new ContentLoadException(
                    FileName, Member(at, "family"), $"the family \"{family.Id}\" is a {wave} stub; its step fills it.");
            }

            if (family.Category == ItemCategory.Focus)
            {
                throw new ContentLoadException(
                    FileName, Member(at, "family"), $"the family \"{family.Id}\" is a focus family; focus items are M2.");
            }

            if (item.Weapon is { } weapon && set.Find<VerbDefinition>(weapon.Verb) is null)
            {
                throw new ContentLoadException(
                    FileName, Member(Member(at, "weapon"), "verb"), $"\"{weapon.Verb}\" names no verb.");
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

    // The weapon{} block at field (plan call 2).
    private static WeaponDefinition Weapon(ContentFile file, string field, WeaponDto dto)
    {
        string diceField = Member(field, "dice");
        var items = Need(file, diceField, dto.Dice);
        if (items.Length == 0)
        {
            throw new ContentLoadException(file.Name, diceField, "the list is empty; a weapon has at least one die.");
        }

        if (items.Length > 1)
        {
            throw new ContentLoadException(
                file.Name, diceField, "a weapon has one die group; several groups have no meaning yet (M1-16b lead's call 4).");
        }

        var dice = ImmutableArray.CreateBuilder<WeaponDice>(items.Length);
        for (int j = 0; j < items.Length; j++)
        {
            dice.Add(WeaponDice.Read(file, Item(diceField, j), items[j]));
        }

        var damageType = ParseLowerEnum<DamageType>(file, Member(field, "damageType"), dto.DamageType);
        DamageType? altDamageType = dto.AltDamageType is null
            ? null
            : ParseLowerEnum<DamageType>(file, Member(field, "altDamageType"), dto.AltDamageType);
        var hands = ParseLowerEnum<WeaponHands>(file, Member(field, "hands"), dto.Hands);
        string verb = Id(file, Member(field, "verb"), dto.Verb).Value;

        bool versatile = hands == WeaponHands.Versatile;
        if (versatile != dto.VersatileDice is not null)
        {
            throw new ContentLoadException(file.Name, Member(field, "versatileDice"), versatile
                ? "a versatile weapon has versatileDice."
                : $"only a versatile weapon has versatileDice; this weapon is {dto.Hands}.");
        }

        WeaponDice? versatileDice = versatile ? WeaponDice.Read(file, Member(field, "versatileDice"), dto.VersatileDice) : null;

        if (dto.Reach is not null && dto.Range is not null)
        {
            throw new ContentLoadException(file.Name, Member(field, "range"), "a weapon has reach or range, not both.");
        }

        if (dto.Reach is null && dto.Range is null)
        {
            throw new ContentLoadException(file.Name, Member(field, "reach"), "a weapon has reach (melee) or range (a launcher).");
        }

        bool melee = dto.Reach is not null;
        if (!melee && dto.MinReach is not null)
        {
            throw new ContentLoadException(file.Name, Member(field, "minReach"), "only a melee weapon (one with reach) has minReach.");
        }

        if (!melee && dto.Thrown is not null)
        {
            throw new ContentLoadException(file.Name, Member(field, "thrown"), "only a melee weapon (one with reach) is thrown.");
        }

        if (melee && dto.Loading == true)
        {
            throw new ContentLoadException(file.Name, Member(field, "loading"), "only a launcher (a weapon with range) has loading.");
        }

        if (melee && dto.PointBlank == true)
        {
            throw new ContentLoadException(file.Name, Member(field, "pointBlank"), "only a launcher (a weapon with range) has pointBlank.");
        }

        if (altDamageType == damageType)
        {
            throw new ContentLoadException(file.Name, Member(field, "altDamageType"), $"altDamageType repeats damageType ({dto.DamageType}).");
        }

        int? reach = AtLeastOne(file, Member(field, "reach"), dto.Reach);
        int? minReach = melee ? AtLeastOne(file, Member(field, "minReach"), dto.MinReach) ?? 1 : null;
        int? range = AtLeastOne(file, Member(field, "range"), dto.Range);
        int? thrownRange = dto.Thrown is null
            ? null
            : AtLeastOne(file, Member(Member(field, "thrown"), "range"), Need(file, Member(Member(field, "thrown"), "range"), dto.Thrown.Range));

        return new WeaponDefinition(
            dice.MoveToImmutable(),
            versatileDice,
            damageType,
            altDamageType,
            dto.RiderFlag ?? false,
            hands,
            dto.Light ?? false,
            dto.Finesse ?? false,
            reach,
            minReach,
            range,
            thrownRange,
            dto.Loading ?? false,
            dto.PointBlank ?? false,
            verb);
    }

    // An optional distance that, when present, is at least 1.
    private static int? AtLeastOne(ContentFile file, string field, int? value) =>
        value < 1 ? throw new ContentLoadException(file.Name, field, $"the value is {value}; it is at least 1.") : value;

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
        [JsonPropertyName("weapon")] public WeaponDto? Weapon { get; set; }
    }

    private sealed class WeaponDto
    {
        [JsonPropertyName("dice")] public string?[]? Dice { get; set; }
        [JsonPropertyName("versatileDice")] public string? VersatileDice { get; set; }
        [JsonPropertyName("damageType")] public string? DamageType { get; set; }
        [JsonPropertyName("altDamageType")] public string? AltDamageType { get; set; }
        [JsonPropertyName("riderFlag")] public bool? RiderFlag { get; set; }
        [JsonPropertyName("hands")] public string? Hands { get; set; }
        [JsonPropertyName("light")] public bool? Light { get; set; }
        [JsonPropertyName("finesse")] public bool? Finesse { get; set; }
        [JsonPropertyName("reach")] public int? Reach { get; set; }
        [JsonPropertyName("minReach")] public int? MinReach { get; set; }
        [JsonPropertyName("range")] public int? Range { get; set; }
        [JsonPropertyName("thrown")] public ThrownDto? Thrown { get; set; }
        [JsonPropertyName("loading")] public bool? Loading { get; set; }
        [JsonPropertyName("pointBlank")] public bool? PointBlank { get; set; }
        [JsonPropertyName("verb")] public string? Verb { get; set; }
    }

    private sealed class ThrownDto
    {
        [JsonPropertyName("range")] public int? Range { get; set; }
    }

    private sealed class EquipDto
    {
        [JsonPropertyName("slot")] public string? Slot { get; set; }
    }
}
