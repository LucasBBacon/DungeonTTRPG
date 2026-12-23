using System;
using System.Collections.Immutable;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using static Dungeon.Core.Content.ContentJson;

namespace Dungeon.Core.Items;

/// <summary>
/// The item families, <c>items/families.json</c>: records <c>{id, category, tags?, basePrice?, wave?, training?,
/// strengthClass?, verb?, improvised? {dice, haftStrike?}, focus? {tradition, hands}, srd?, srdSource?, adapted?,
/// armourCategory?}</c> with content ids that start <c>family.</c>. Tags are distinct; <c>basePrice</c>, if present, is at
/// least 1. An armour or shield family (AR 16.1; M1-17a lead's call 6) reads <c>wave</c> and <c>strengthClass</c>
/// (required, as <see cref="ArmourStrengthClass"/>), <c>armourCategory</c> (required on armour, refused on a shield),
/// <c>verb</c> (an armour verb, optional on armour, refused on a shield), the SRD flags, and tags of <c>metal</c> only, into
/// <see cref="FamilyDefinition.Armour"/> or <see cref="FamilyDefinition.Shield"/>; it refuses <c>training</c>,
/// <c>improvised</c> and <c>focus</c>. <c>defaultMonsterProfile</c> (M1-22) is refused on every family, even as null. The
/// weapon and focus fields (M1-16a plan call 3) and <c>armourCategory</c> are refused, at <c>$.families[i].&lt;key&gt;</c>:
/// on a family that is neither a weapon, focus, armour nor shield family; <c>armourCategory</c> on a weapon or focus
/// family; <c>wave</c> missing on a weapon or focus family; <c>training</c> missing on a weapon family; <c>focus</c> on a weapon family; a weapon or focus family tag outside
/// <see cref="GroupTags"/> (W 10.2: chassis facts are fields, never tags); <c>bow</c> or <c>crossbow</c> without
/// <c>launcher</c>; an <c>improvised</c> die that is not <c>NdS</c> with S in {4, 6, 8, 10, 12}; a <c>focus</c> without
/// <c>tradition</c> or <c>hands</c>; unknown keys (strict JSON, so <c>strengthThreshold</c> and <c>ability</c> are refused,
/// W 10.1, W 20.1). <c>verb</c>, <c>strengthClass</c>, <c>improvised</c> and <c>focus</c> are optional here: the W 21.1
/// static checks enforce them, so their failing fixtures load. <see cref="Resolve"/> refuses a weapon or focus family's
/// <c>verb</c> that names no verb record, and an armour family's <c>verb</c> that names no armour verb record, so
/// <c>verb.*</c> and <c>averb.*</c> never cross.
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

    /// <summary>The only tag an armour or shield family may carry (M1-17a lead's call 6).</summary>
    public const string MetalTag = "metal";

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
            if (f.DefaultMonsterProfile.ValueKind != JsonValueKind.Undefined)
            {
                // Refused on every family, an explicit null included (AR 16.1; M1-17a lead's call 6).
                throw new ContentLoadException(
                    file.Name,
                    Member(at, "defaultMonsterProfile"),
                    "defaultMonsterProfile is read only by monster records, which M1-22 builds; it is not built yet.");
            }

            var tags = ItemsKind.Tags(file, Member(at, "tags"), f.Tags);
            result.Add(category switch
            {
                ItemCategory.Weapon or ItemCategory.Focus => WeaponOrFocus(file, at, f, id, category, tags, basePrice),
                ItemCategory.Armour or ItemCategory.Shield => ArmourOrShield(file, at, f, id, category, tags, basePrice),
                _ => Plain(file, at, f, id, category, tags, basePrice),
            });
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

            if (family.Armour?.Verb is { } armourVerb && set.Find<ArmourVerbDefinition>(armourVerb) is null)
            {
                throw new ContentLoadException(
                    FileName, Member(Item("$.families", i), "verb"), $"\"{armourVerb}\" names no armour verb.");
            }
        }
    }

    // A family that is neither a weapon, focus, armour nor shield family: none of their keys.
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
            ("armourCategory", f.ArmourCategory is not null),
        ];
        foreach (var (key, present) in keys)
        {
            if (present)
            {
                throw new ContentLoadException(
                    file.Name, Member(at, key), $"{key} belongs to a weapon, focus, armour or shield family, not a {category} family.");
            }
        }

        return new FamilyDefinition(file.Name, id, category, tags, basePrice);
    }

    private static FamilyDefinition WeaponOrFocus(
        ContentFile file, string at, FamilyDto f, string id, ItemCategory category, ImmutableArray<string> tags, int? basePrice)
    {
        bool weapon = category == ItemCategory.Weapon;
        if (f.ArmourCategory is not null)
        {
            throw new ContentLoadException(
                file.Name, Member(at, "armourCategory"), $"armourCategory belongs to an armour family, not {(weapon ? "a weapon" : "a focus")} family.");
        }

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

    // An armour or shield family (AR 16.1; M1-17a lead's call 6): wave and strengthClass required, armourCategory required
    // on armour, an optional armour verb on armour, the SRD flags, and the metal tag only. No stored training: armour
    // training is the armourCategory, shield training the shield category.
    private static FamilyDefinition ArmourOrShield(
        ContentFile file, string at, FamilyDto f, string id, ItemCategory category, ImmutableArray<string> tags, int? basePrice)
    {
        bool armour = category == ItemCategory.Armour;
        (string Key, bool Present, string Owner)[] refused =
        [
            ("training", f.Training is not null, "a weapon family; armour training is the armour category"),
            ("improvised", f.Improvised is not null, "a weapon or focus family"),
            ("focus", f.Focus is not null, "a focus family"),
            ("armourCategory", !armour && f.ArmourCategory is not null, "an armour family"),
            ("verb", !armour && f.Verb is not null, "an armour family"),
        ];
        foreach (var (key, present, owner) in refused)
        {
            if (present)
            {
                throw new ContentLoadException(
                    file.Name, Member(at, key), $"{key} belongs to {owner}, not {(armour ? "an armour" : "a shield")} family.");
            }
        }

        for (int j = 0; j < tags.Length; j++)
        {
            if (!string.Equals(tags[j], MetalTag, StringComparison.Ordinal))
            {
                throw new ContentLoadException(
                    file.Name,
                    Item(Member(at, "tags"), j),
                    $"\"{tags[j]}\" is not an armour or shield tag; the only one is {MetalTag}.");
            }
        }

        string waveText = RuleString(file, Member(at, "wave"), f.Wave);
        var wave = Waves.TryParse(waveText, out var w)
            ? w
            : throw new ContentLoadException(file.Name, Member(at, "wave"), $"unknown wave \"{waveText}\".");

        var strengthClass = ParseLowerEnum<ArmourStrengthClass>(file, Member(at, "strengthClass"), f.StrengthClass);
        ArmourFamilyFacts? armourFacts = null;
        ShieldFamilyFacts? shieldFacts = null;
        if (armour)
        {
            var armourCategory = ParseLowerEnum<ArmourCategory>(file, Member(at, "armourCategory"), f.ArmourCategory);
            string? verb = f.Verb is null ? null : Id(file, Member(at, "verb"), f.Verb).Value;
            armourFacts = new ArmourFamilyFacts(armourCategory, strengthClass, verb);
        }
        else
        {
            shieldFacts = new ShieldFamilyFacts(strengthClass);
        }

        return new FamilyDefinition(
            file.Name,
            id,
            category,
            tags,
            basePrice,
            wave,
            Srd: f.Srd ?? false,
            SrdSource: OptionalRuleString(file, Member(at, "srdSource"), f.SrdSource),
            Adapted: f.Adapted ?? false,
            Armour: armourFacts,
            Shield: shieldFacts);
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
        [JsonPropertyName("armourCategory")] public string? ArmourCategory { get; set; }

        // Read only to refuse it by name (M1-17a lead's call 6): M1-22 builds it, with the monster records. Not nullable,
        // so an explicit null reads as JsonValueKind.Null and an absent key as Undefined.
        [JsonPropertyName("defaultMonsterProfile")] public JsonElement DefaultMonsterProfile { get; set; }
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
/// beltable, weapon?, base?, signature?, properties? {fixed, authored?}, armour?, shield?, use?, srd?, srdSource?,
/// adapted?}</c> with content ids that start <c>item.</c>. Strict JSON, so every later field (<c>channels</c>,
/// <c>value</c>, <c>focus{}</c> ...) is refused until its step adds it, and so is any key of <c>weapon{}</c>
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
/// items are M2) and, for a weapon, armour or shield family, is not a stub of a wave later than <see cref="Waves.Build"/>; that <c>weapon.verb</c> names a verb;
/// and that it has the name string <c>&lt;id&gt;.name</c>.
/// The armour and shield sub-records (AR 16.1, AR 10.1–10.2; M1-17a lead's calls 7–9): <c>armour{armourCategory,
/// verb}</c>, both required, and <c>shield{kind, bash?}</c> with <c>bash{dice, damageType, riderFlag?, verb}</c>. Strict
/// JSON refuses any value key in <c>armour{}</c> (AR 17.1 rule 3) and <c>grants</c>, <c>focus</c> and
/// <c>strengthClass</c> in <c>shield{}</c>. <see cref="Read"/> refuses a <c>shield.kind</c> of <c>buckler</c> or
/// <c>reliquary</c> (M2) or <c>tower</c> (Later), a shield without <c>bash</c>, <c>bash.riderFlag</c> true (W-9) and bash
/// dice as a weapon's. <see cref="Resolve"/>, after the category check, refuses in this order: <c>armour.verb</c> naming
/// no armour verb; <c>armour.armourCategory</c> differing from the family's; <c>armour.verb</c> differing from the
/// family's verb when the family has one (a family with none is <c>content.AR171.OneVerb</c>'s); and
/// <c>shield.bash.verb</c> naming no weapon verb.
/// Notables, fixed properties and the signature line (M1-16e-1 lead's calls 1, 12, 13, 14 and 16; M1-17d-1 lead's calls
/// 1, 5, 6 and 9). <see cref="Read"/> makes a second pass after every row is read, refusing at
/// <c>$.items[i].&lt;key&gt;</c>: <c>base</c>, <c>properties</c> or <c>signature</c> on an item that is not a weapon, armour
/// or shield; then, on those, in this order: a notable (one with <c>base</c>) that writes its own <c>weapon</c>,
/// <c>armour</c> or <c>shield</c> block (it takes its base's); <c>properties.authored</c> without <c>signature: true</c>;
/// <c>signature: true</c> without <c>properties.authored</c>; <c>signature</c> on an item with no <c>base</c>; <c>base</c>
/// present other than exactly when the rarity is not mundane (at <c>base</c>, or at <c>rarity</c> when missing); a
/// <c>base</c> that is not a mundane, base-less row of this file of the same category and family. The notable's
/// <see cref="ItemDefinition.Weapon"/>, <see cref="ItemDefinition.Armour"/> or <see cref="ItemDefinition.Shield"/> is then
/// its base's. <see cref="ItemDefinition.Properties"/> lists the fixed lines then the authored one. <see cref="Resolve"/>
/// refuses, for each weapon, armour and shield item, in this order: more than 3 lines, fixed and authored together (at
/// <c>properties.fixed</c>); an id naming no property, or repeated; an id in <see cref="PropertyRules.NotInM1"/> (owner
/// answer 18); a property of a wave later than the family's; an ineligible property (its table on this category,
/// <see cref="PropertyRules.Carries"/>, with the item's <c>weapon.verb</c>, <c>armour.verb</c> or
/// <c>shield.bash.verb</c>; <c>eligible.armourCategories</c>, <c>notFamilies</c> and <c>shieldKinds</c>; and on a weapon
/// <c>familyTags</c>, <c>melee</c> and <c>notVerb</c>); a <c>notWith</c> pair, in either order (at the later line); a
/// second whole type change (M1-16e-2 lead's call 19); an authored line of value other than 1; and fixed values that do
/// not sum to <see cref="PropertyRules.Budget"/> (at <c>properties</c>; the authored line is outside it). A line's refusal
/// is at <c>properties.fixed[k]</c>, or at <c>properties.authored</c> for the authored line.
/// Quickdraw beside a <c>type</c> property loads: W 21.1 rule 11 is a static check (lead's call 8).
/// The use block (CN 18.3; M1-18a): <c>use{effect{kind, permille}, targets[{mode, side, area, cost}]}</c>, every key
/// required and no other allowed (<c>ability</c>, <c>difficulty</c> and <c>trigger</c> are M2). <see cref="Read"/> refuses
/// an unknown <c>kind</c>, <c>mode</c> or <c>cost</c>, a <c>side</c> other than <c>self</c> and an <c>area</c> other than
/// <c>unit</c>; <see cref="ItemRules"/> rule 12 checks the rest. The SRD flags are read as on families, and
/// <c>content.W211.SrdSource</c> checks them.
/// </summary>
public sealed class ItemsKind : ContentKind
{
    /// <summary>The file name.</summary>
    public const string File = "items/items.json";

    private const string Strings = "strings/en.json";

    // The most fixed properties an item holds.
    private const int MaxProperties = 3;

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
            var properties = r.PropertiesBlock is null
                ? ImmutableArray<string>.Empty
                : FixedProperties(file, Member(at, "properties"), r.PropertiesBlock);
            string? authored = r.PropertiesBlock?.Authored is null
                ? null
                : Id(file, Member(Member(at, "properties"), "authored"), r.PropertiesBlock.Authored).Value;
            string? @base = r.Base is null ? null : PrefixedId(file, Member(at, "base"), r.Base, "item.");
            var armour = r.Armour is null ? null : Armour(file, Member(at, "armour"), r.Armour);
            var shield = r.Shield is null ? null : Shield(file, Member(at, "shield"), r.Shield);
            var use = r.Use is null ? null : Use(file, Member(at, "use"), r.Use);
            // Properties lists the fixed lines then the authored one: every reader sees it; only the budget leaves it out.
            result.Add(new ItemDefinition(
                file.Name,
                id,
                family,
                category,
                kind,
                tags,
                rarity,
                size,
                slot,
                beltable,
                weapon,
                authored is null ? properties : properties.Add(authored),
                @base,
                armour,
                shield,
                r.Signature ?? false,
                authored,
                use,
                r.Srd ?? false,
                OptionalRuleString(file, Member(at, "srdSource"), r.SrdSource),
                r.Adapted ?? false));
        }

        return Notables(file, result.MoveToImmutable(), rows);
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

            // A weapon, armour or shield family of a later wave is a stub its step fills (final review RL-2 adds armour
            // and shields); refused before the sub-record checks, which would only restate it.
            if (family.Category is ItemCategory.Weapon or ItemCategory.Armour or ItemCategory.Shield
                && family.Wave is { } wave && wave > Waves.Build)
            {
                throw new ContentLoadException(
                    FileName, Member(at, "family"), $"the family \"{family.Id}\" is a {wave} stub; its step fills it.");
            }

            CheckArmourAndShield(set, at, item, family);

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

            if (item.Category is ItemCategory.Weapon or ItemCategory.Armour or ItemCategory.Shield)
            {
                // The carrier verb is read here, in the loader (M1-17d-1): the weapon's verb, the armour's or the bash's.
                CheckProperties(set, at, item, family, item.Weapon?.Verb ?? item.Armour?.Verb ?? item.Shield?.Bash?.Verb);
            }

            string key = item.Id + ".name";
            var name = set.Find<StringEntry>(key);
            if (name is null || name.Field != StringField.Name)
            {
                throw new ContentLoadException(FileName, Member(at, "id"), $"item \"{item.Id}\" has no name string \"{key}\" in {Strings}.");
            }
        }
    }

    // The Resolve refusals for armour{} and shield{} (M1-17a lead's call 9), in this order: armour.verb names no armour
    // verb; armour.armourCategory differs from the family's; armour.verb differs from the family's verb, when the family
    // has one (a family with none is content.AR171.OneVerb's, so AR 17.1 rule 1's failing fixture loads; the W 21.1
    // precedent); shield.bash.verb names no weapon verb. ItemRules rules 10 and 11 have already placed each block on its
    // category, and the category check has matched the family's, so an armour item's family carries ArmourFamilyFacts.
    private void CheckArmourAndShield(ContentSet set, string at, ItemDefinition item, FamilyDefinition family)
    {
        if (item.Armour is { } armour)
        {
            string field = Member(at, "armour");
            if (set.Find<ArmourVerbDefinition>(armour.Verb) is null)
            {
                throw new ContentLoadException(FileName, Member(field, "verb"), $"\"{armour.Verb}\" names no armour verb.");
            }

            var facts = family.Armour!;
            if (armour.Category != facts.Category)
            {
                throw new ContentLoadException(
                    FileName,
                    Member(field, "armourCategory"),
                    $"the item's armourCategory is {Lower(armour.Category)}; it must equal its family \"{family.Id}\"'s, {Lower(facts.Category)} (AR 16.1).");
            }

            if (facts.Verb is { } familyVerb && !string.Equals(armour.Verb, familyVerb, StringComparison.Ordinal))
            {
                throw new ContentLoadException(
                    FileName,
                    Member(field, "verb"),
                    $"the item's verb is {armour.Verb}; it must equal its family \"{family.Id}\"'s, {familyVerb} (AR 16.1).");
            }
        }

        if (item.Shield?.Bash is { } bash && set.Find<VerbDefinition>(bash.Verb) is null)
        {
            throw new ContentLoadException(
                FileName, Member(Member(Member(at, "shield"), "bash"), "verb"), $"\"{bash.Verb}\" names no verb.");
        }
    }

    // The second pass over the file (M1-16e-1 lead's call 14; M1-17d-1 lead's call 5), after every row is read: base,
    // properties and signature only on a weapon, armour or shield; then, on those, in this order: a notable writes no
    // block of its own; an authored line only with signature true; signature true only with an authored line; signature
    // only on a notable; base present exactly when the rarity is not mundane; the base is a mundane, base-less item of
    // this file of the same category and family; and the notable takes its base's weapon, armour or shield block.
    private static ImmutableArray<ContentRecord> Notables(ContentFile file, ImmutableArray<ContentRecord> records, ItemDto?[] rows)
    {
        var result = records.ToBuilder();
        for (int i = 0; i < records.Length; i++)
        {
            string at = Item("$.items", i);
            var item = (ItemDefinition)records[i];
            var row = rows[i]!;
            if (item.Category is not (ItemCategory.Weapon or ItemCategory.Armour or ItemCategory.Shield))
            {
                string? key =
                    row.Base is not null ? "base"
                    : row.PropertiesBlock is not null ? "properties"
                    : row.Signature is not null ? "signature"
                    : null;
                if (key is not null)
                {
                    throw new ContentLoadException(
                        file.Name, Member(at, key), "base and properties sit only on a weapon, armour or shield item (M1-17d-1).");
                }

                continue;
            }

            // The category's name is its block's key: weapon, armour or shield.
            string category = Lower(item.Category);
            bool writesBlock = item.Category switch
            {
                ItemCategory.Weapon => row.Weapon is not null,
                ItemCategory.Armour => row.Armour is not null,
                _ => row.Shield is not null,
            };
            if (item.Base is not null && writesBlock)
            {
                throw new ContentLoadException(
                    file.Name, Member(at, category), $"a notable takes its base's {category} block; it writes no {category} key (lead's call 14).");
            }

            bool signature = row.Signature == true;
            if (item.AuthoredProperty is not null && !signature)
            {
                throw new ContentLoadException(
                    file.Name, Member(Member(at, "properties"), "authored"), "only a signature carries an authored line (ITEMS 12.5).");
            }

            if (signature && item.AuthoredProperty is null)
            {
                throw new ContentLoadException(file.Name, Member(at, "signature"), "a signature carries one authored line (ITEMS 12.5).");
            }

            if (row.Signature is not null && item.Base is null)
            {
                throw new ContentLoadException(file.Name, Member(at, "signature"), "only a notable is a signature (ITEMS 12.5).");
            }

            bool mundane = item.Rarity == Rarity.Mundane;
            if (item.Base is null)
            {
                if (!mundane)
                {
                    throw new ContentLoadException(
                        file.Name, Member(at, "rarity"), $"a {Lower(item.Rarity)} {category} is a notable, so it names its base.");
                }

                continue;
            }

            if (mundane)
            {
                throw new ContentLoadException(file.Name, Member(at, "base"), $"a mundane {category} has no base; only a notable names one.");
            }

            var baseItem = Base(file, Member(at, "base"), records, item);
            result[i] = item.Category switch
            {
                ItemCategory.Weapon => item with { Weapon = baseItem.Weapon },
                ItemCategory.Armour => item with { Armour = baseItem.Armour },
                _ => item with { Shield = baseItem.Shield },
            };
        }

        return result.MoveToImmutable();
    }

    // The base a notable names: a row of this file that is a mundane item of the notable's category and family with no
    // base itself.
    private static ItemDefinition Base(ContentFile file, string field, ImmutableArray<ContentRecord> records, ItemDefinition notable)
    {
        string category = Lower(notable.Category);
        for (int j = 0; j < records.Length; j++)
        {
            var candidate = (ItemDefinition)records[j];
            if (!string.Equals(candidate.Id, notable.Base, StringComparison.Ordinal))
            {
                continue;
            }

            // The weapon text is 16e-1's, unchanged.
            string? problem =
                candidate.Category != notable.Category
                    ? notable.Category == ItemCategory.Weapon
                        ? $"is a {Lower(candidate.Category)}, not a weapon"
                        : $"is a {Lower(candidate.Category)}; the notable is {category}"
                : !string.Equals(candidate.Family, notable.Family, StringComparison.Ordinal) ? $"is of the family \"{candidate.Family}\", not \"{notable.Family}\""
                : candidate.Rarity != Rarity.Mundane ? $"is {Lower(candidate.Rarity)}, not mundane"
                : candidate.Base is not null ? "is itself a notable"
                : null;
            return problem is null
                ? candidate
                : throw new ContentLoadException(
                    file.Name, field, $"the base \"{candidate.Id}\" {problem}; a base is a mundane {category} of the same family.");
        }

        throw new ContentLoadException(file.Name, field, $"\"{notable.Base}\" names no item in {File}.");
    }

    // properties {fixed: [ids]} (lead's call 1): each entry a content id. Count, names and the rest are Resolve's.
    private static ImmutableArray<string> FixedProperties(ContentFile file, string field, PropertiesDto dto)
    {
        string fixedField = Member(field, "fixed");
        var items = Need(file, fixedField, dto.Fixed);
        var ids = ImmutableArray.CreateBuilder<string>(items.Length);
        for (int k = 0; k < items.Length; k++)
        {
            ids.Add(Id(file, Item(fixedField, k), items[k]).Value);
        }

        return ids.MoveToImmutable();
    }

    // The Resolve refusals for a weapon, armour or shield item's properties (M1-16e-1 lead's calls 12, 13 and 16;
    // M1-17d-1 lead's calls 5 and 6), in this order: at most three lines, fixed and authored together; each names a
    // property and none repeats; none is carried out of M1; none is of a wave later than the family's; each is eligible;
    // no notWith pair, in either order; at most one is a whole type change; the authored line has value 1; and the fixed
    // values sum to the rarity's budget. A refusal for line k reports at properties.fixed[k], or at properties.authored
    // for the authored line (the last of Properties).
    private void CheckProperties(ContentSet set, string at, ItemDefinition item, FamilyDefinition family, string? carrierVerb)
    {
        string field = Member(at, "properties");
        string fixedField = Member(field, "fixed");
        var ids = item.Properties;
        bool authored = item.AuthoredProperty is not null;
        int fixedCount = authored ? ids.Length - 1 : ids.Length;
        string Line(int k) => k < fixedCount ? Item(fixedField, k) : Member(field, "authored");

        if (ids.Length > MaxProperties)
        {
            throw new ContentLoadException(
                FileName, fixedField, $"an item holds at most {MaxProperties} properties; this one lists {ids.Length}.");
        }

        var records = ImmutableArray.CreateBuilder<PropertyDefinition>(ids.Length);
        for (int k = 0; k < ids.Length; k++)
        {
            records.Add(set.Find<PropertyDefinition>(ids[k])
                ?? throw new ContentLoadException(FileName, Line(k), $"\"{ids[k]}\" names no property."));
            for (int j = 0; j < k; j++)
            {
                if (string.Equals(ids[j], ids[k], StringComparison.Ordinal))
                {
                    throw new ContentLoadException(FileName, Line(k), $"the property \"{ids[k]}\" appears twice.");
                }
            }
        }

        for (int k = 0; k < ids.Length; k++)
        {
            if (PropertyRules.NotInM1.Contains(ids[k], StringComparer.Ordinal))
            {
                string milestone = string.Equals(ids[k], "prop.reaping", StringComparison.Ordinal) ? "M3" : "M2";
                throw new ContentLoadException(
                    FileName, Line(k), $"\"{ids[k]}\" is carried out of M1 (owner answer 18); it arrives in {milestone}.");
            }
        }

        for (int k = 0; k < ids.Length; k++)
        {
            if (family.Wave is { } wave && records[k].Wave > wave)
            {
                throw new ContentLoadException(
                    FileName, Line(k), $"\"{ids[k]}\" is a {records[k].Wave} property; the family \"{family.Id}\" is {wave}.");
            }
        }

        for (int k = 0; k < ids.Length; k++)
        {
            if (Ineligible(records[k], item, family, carrierVerb) is { } reason)
            {
                throw new ContentLoadException(FileName, Line(k), $"\"{ids[k]}\" {reason}.");
            }
        }

        // notWith is symmetric (critic S10): the pair is refused at the later line whichever record names the other.
        for (int k = 1; k < ids.Length; k++)
        {
            for (int j = 0; j < k; j++)
            {
                if (Names(records[k].Eligible?.NotWith, ids[j]) || Names(records[j].Eligible?.NotWith, ids[k]))
                {
                    throw new ContentLoadException(
                        FileName, Line(k), $"\"{ids[k]}\" never shares an item with \"{ids[j]}\" (AR 14.3).");
                }
            }
        }

        // Two whole-item type changes (Converted twice, or two on a shield) would set the item's damage type twice (M1-16e-2
        // lead's call 19; item-neutral since M1-17d-1, as a shield can hold a type change).
        int firstWhole = -1;
        for (int k = 0; k < records.Count; k++)
        {
            if (records[k].TypeChange is not { Mode: TypeChangeMode.Whole })
            {
                continue;
            }

            if (firstWhole >= 0)
            {
                throw new ContentLoadException(
                    FileName,
                    Line(k),
                    $"\"{ids[k]}\" is a second whole-item type change; \"{ids[firstWhole]}\" already sets this item's damage type (W 18.2 Converted).");
            }

            firstWhole = k;
        }

        if (authored && records[fixedCount].Value != 1)
        {
            throw new ContentLoadException(
                FileName,
                Line(fixedCount),
                $"the authored line \"{ids[fixedCount]}\" has value {records[fixedCount].Value}; an authored line has value 1 (ITEMS 12.5).");
        }

        int sum = 0;
        for (int k = 0; k < fixedCount; k++)
        {
            sum = checked(sum + records[k].Value);
        }

        int budget = PropertyRules.Budget(item.Rarity);
        if (sum != budget)
        {
            string outside = authored ? "; an authored line is outside it" : "";
            throw new ContentLoadException(
                FileName, field, $"the property values sum to {sum}; a {Lower(item.Rarity)} item's budget is {budget}{outside} (ITEMS 12.5).");
        }
    }

    // Whether the notWith list names the property id.
    private static bool Names(ImmutableArray<string>? notWith, string id) =>
        notWith is { } list && list.Contains(id, StringComparer.Ordinal);

    // Why the property may not sit on this item, or null: its table on this category (PropertyRules.Carries, which reads
    // the carrier verb), then eligible.armourCategories, notFamilies and shieldKinds (AR 14.2-14.5), then, on a weapon
    // only, W 18.2's eligible column (familyTags, melee, notVerb).
    private static string? Ineligible(PropertyDefinition property, ItemDefinition item, FamilyDefinition family, string? carrierVerb)
    {
        if (PropertyRules.Carries(item.Category, property, carrierVerb) is { } carries)
        {
            return carries;
        }

        if (property.Eligible is not { } eligible)
        {
            return null;
        }

        if (!eligible.ArmourCategories.IsEmpty && !eligible.ArmourCategories.Contains(item.Armour!.Category))
        {
            return $"needs {string.Join(" or ", eligible.ArmourCategories.Select(Lower))} armour; \"{family.Id}\" is {Lower(item.Armour.Category)}";
        }

        if (eligible.NotFamilies.Contains(family.Id, StringComparer.Ordinal))
        {
            return $"never sits on \"{family.Id}\"";
        }

        if (!eligible.ShieldKinds.IsEmpty && !eligible.ShieldKinds.Contains(item.Shield!.Kind))
        {
            return $"needs a shield of kind {string.Join(" or ", eligible.ShieldKinds.Select(Lower))}; this one is {Lower(item.Shield.Kind)}";
        }

        if (item.Weapon is not { } weapon)
        {
            return null;
        }

        if (!eligible.FamilyTags.IsEmpty && !eligible.FamilyTags.Any(t => family.Tags.Contains(t, StringComparer.Ordinal)))
        {
            return $"needs a family tagged {string.Join(" or ", eligible.FamilyTags)}; \"{family.Id}\" is not";
        }

        if (eligible.Melee && weapon.Reach is null)
        {
            return "needs a melee weapon (one with reach)";
        }

        return eligible.NotVerb is { } notVerb && string.Equals(notVerb, weapon.Verb, StringComparison.Ordinal)
            ? $"never sits on a weapon whose verb is {notVerb}"
            : null;
    }

    private static string Lower<T>(T value)
        where T : struct, Enum
    {
        string name = value.ToString();
        return char.ToLowerInvariant(name[0]) + name.Substring(1);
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

    // One die group at field, each die read as a weapon's (W 20.1): the weapon's dice and a shield bash's.
    private static ImmutableArray<WeaponDice> DieGroup(ContentFile file, string field, string?[]? items, string holder)
    {
        items = Need(file, field, items);
        if (items.Length == 0)
        {
            throw new ContentLoadException(file.Name, field, $"the list is empty; {holder} has at least one die.");
        }

        if (items.Length > 1)
        {
            throw new ContentLoadException(
                file.Name, field, $"{holder} has one die group; several groups have no meaning yet (M1-16b lead's call 4).");
        }

        var dice = ImmutableArray.CreateBuilder<WeaponDice>(items.Length);
        for (int j = 0; j < items.Length; j++)
        {
            dice.Add(WeaponDice.Read(file, Item(field, j), items[j]));
        }

        return dice.MoveToImmutable();
    }

    // The armour{} block at field (AR 16.1): armourCategory and verb, both required. Strict JSON refuses any value key
    // (AR 17.1 rule 3: the armour value, Dexterity mode, threshold and penalties are derived from armour.json).
    private static ArmourItem Armour(ContentFile file, string field, ArmourDto dto) =>
        new(
            ParseLowerEnum<ArmourCategory>(file, Member(field, "armourCategory"), dto.ArmourCategory),
            Id(file, Member(field, "verb"), dto.Verb).Value);

    // The shield{} block at field (AR 10.1–10.2; lead's calls 7 and 8): kind, and bash for a shield. Strict JSON refuses
    // grants (the tower shield, Later), focus (the Reliquary, M2) and strengthClass (it sits on the family).
    private static ShieldItem Shield(ContentFile file, string field, ShieldDto dto)
    {
        string kindField = Member(field, "kind");
        string? arrives =
            dto.Kind is "buckler" or "reliquary" ? "M2"
            : dto.Kind is "tower" ? "Later"
            : null;
        if (arrives is not null)
        {
            throw new ContentLoadException(file.Name, kindField, $"the {dto.Kind} arrives in {arrives}; M1 has only the shield (M1-17a lead's call 8).");
        }

        var kind = ParseLowerEnum<ShieldKind>(file, kindField, dto.Kind);
        string bashField = Member(field, "bash");
        var bashDto = Need(file, bashField, dto.Bash);
        if (bashDto.RiderFlag == true)
        {
            throw new ContentLoadException(file.Name, Member(bashField, "riderFlag"), "a shield bash never sets riderFlag (W-9).");
        }

        var bash = new ShieldBash(
            DieGroup(file, Member(bashField, "dice"), bashDto.Dice, "a shield bash"),
            ParseLowerEnum<DamageType>(file, Member(bashField, "damageType"), bashDto.DamageType),
            Id(file, Member(bashField, "verb"), bashDto.Verb).Value);
        return new ShieldItem(kind, bash);
    }

    // The weapon{} block at field (plan call 2).
    private static WeaponDefinition Weapon(ContentFile file, string field, WeaponDto dto)
    {
        var dice = DieGroup(file, Member(field, "dice"), dto.Dice, "a weapon");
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
            dice,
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

    // The use block (CN 18.3). side and area have one M1 value each, checked here and not stored.
    private static ItemUse Use(ContentFile file, string at, UseDto dto)
    {
        string effectAt = Member(at, "effect");
        var effect = Need(file, effectAt, dto.Effect);
        var kind = ParseLowerEnum<ItemEffectKind>(file, Member(effectAt, "kind"), effect.Kind);
        string permille = RuleString(file, Member(effectAt, "permille"), effect.Permille);

        string targetsAt = Member(at, "targets");
        var rows = Need(file, targetsAt, dto.Targets);
        var targets = ImmutableArray.CreateBuilder<ItemUseTarget>(rows.Length);
        for (int j = 0; j < rows.Length; j++)
        {
            string targetAt = Item(targetsAt, j);
            var row = Need(file, targetAt, rows[j]);
            var mode = ParseLowerEnum<ItemUseMode>(file, Member(targetAt, "mode"), row.Mode);
            Only(file, Member(targetAt, "side"), row.Side, "self");
            Only(file, Member(targetAt, "area"), row.Area, "unit");
            targets.Add(new ItemUseTarget(mode, ParseLowerEnum<CostKind>(file, Member(targetAt, "cost"), row.Cost)));
        }

        return new ItemUse(new ItemUseEffect(kind, permille), targets.MoveToImmutable());
    }

    // A required string with one allowed value.
    private static void Only(ContentFile file, string field, string? s, string allowed)
    {
        string value = RuleString(file, field, s);
        if (!string.Equals(value, allowed, StringComparison.Ordinal))
        {
            throw new ContentLoadException(file.Name, field, $"the value is \"{value}\"; only \"{allowed}\" is built (CN 18.3).");
        }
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
        [JsonPropertyName("base")] public string? Base { get; set; }
        [JsonPropertyName("properties")] public PropertiesDto? PropertiesBlock { get; set; }
        [JsonPropertyName("armour")] public ArmourDto? Armour { get; set; }
        [JsonPropertyName("shield")] public ShieldDto? Shield { get; set; }
        [JsonPropertyName("signature")] public bool? Signature { get; set; }
        [JsonPropertyName("use")] public UseDto? Use { get; set; }
        [JsonPropertyName("srd")] public bool? Srd { get; set; }
        [JsonPropertyName("srdSource")] public string? SrdSource { get; set; }
        [JsonPropertyName("adapted")] public bool? Adapted { get; set; }
    }

    private sealed class UseDto
    {
        [JsonPropertyName("effect")] public UseEffectDto? Effect { get; set; }
        [JsonPropertyName("targets")] public UseTargetDto?[]? Targets { get; set; }
    }

    private sealed class UseEffectDto
    {
        [JsonPropertyName("kind")] public string? Kind { get; set; }
        [JsonPropertyName("permille")] public string? Permille { get; set; }
    }

    private sealed class UseTargetDto
    {
        [JsonPropertyName("mode")] public string? Mode { get; set; }
        [JsonPropertyName("side")] public string? Side { get; set; }
        [JsonPropertyName("area")] public string? Area { get; set; }
        [JsonPropertyName("cost")] public string? Cost { get; set; }
    }

    private sealed class ArmourDto
    {
        [JsonPropertyName("armourCategory")] public string? ArmourCategory { get; set; }
        [JsonPropertyName("verb")] public string? Verb { get; set; }
    }

    private sealed class ShieldDto
    {
        [JsonPropertyName("kind")] public string? Kind { get; set; }
        [JsonPropertyName("bash")] public ShieldBashDto? Bash { get; set; }
    }

    private sealed class ShieldBashDto
    {
        [JsonPropertyName("dice")] public string?[]? Dice { get; set; }
        [JsonPropertyName("damageType")] public string? DamageType { get; set; }
        [JsonPropertyName("riderFlag")] public bool? RiderFlag { get; set; }
        [JsonPropertyName("verb")] public string? Verb { get; set; }
    }

    private sealed class PropertiesDto
    {
        [JsonPropertyName("fixed")] public string?[]? Fixed { get; set; }
        [JsonPropertyName("authored")] public string? Authored { get; set; }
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
