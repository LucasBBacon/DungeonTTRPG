using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json.Serialization;
using Dungeon.Core.Canonical;
using Dungeon.Core.Content;
using Dungeon.Core.Items;
using static Dungeon.Core.Content.ContentJson;

namespace Dungeon.Core.ClassModel;

/// <summary>Who starts with a kit (SK 9.1).</summary>
public enum KitOwnerKind
{
    /// <summary>A hero of the class.</summary>
    Class,

    /// <summary>A hired companion. The loader refuses it until M2-21.</summary>
    Companion,
}

/// <summary>One weapon set of a kit: the item in the main hand, and the one in the off hand (null for none).</summary>
public sealed record KitSet(string Main, string? Off) : ICanonical
{
    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(2);
        w.String(0, Main);
        w.OptionalString(1, Off);
        w.EndRecord();
    }
}

/// <summary>One stack on a kit's belt: <paramref name="Count"/> doses of <paramref name="Item"/>.</summary>
public sealed record KitBeltEntry(string Item, int Count) : ICanonical
{
    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(2);
        w.String(0, Item);
        w.Int32(1, Count);
        w.EndRecord();
    }
}

/// <summary>
/// A starting kit (SK 4.1, 4.2, 9.1), M1 keys only: whose it is, its two weapon sets, its armour, its belt in slot order, the
/// coin it starts with and the AC it promises. <paramref name="CoinStart"/> and <paramref name="AcFloor"/> are null when the
/// record leaves them out, which loads so that a static check can report it.
/// </summary>
public sealed record KitDefinition(
    string File,
    string Id,
    KitOwnerKind OwnerKind,
    string ClassId,
    KitSet SetA,
    KitSet SetB,
    string Armour,
    ImmutableArray<KitBeltEntry> Belt,
    int? CoinStart,
    int? AcFloor)
    : ContentRecord(File, Id)
{
    /// <inheritdoc />
    public override void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(9);
        w.String(0, Id);
        w.Enum(1, OwnerKind);
        w.String(2, ClassId);
        w.Record(3, SetA);
        w.Record(4, SetB);
        w.String(5, Armour);
        w.List(6, Belt, (iw, e) => iw.Record(0, e));
        w.OptionalInt32(7, CoinStart);
        w.OptionalInt32(8, AcFloor);
        w.EndRecord();
    }
}

/// <summary>
/// The kit records, <c>classes/kits.json</c>: <c>{"kits": [...]}</c>, one <see cref="KitDefinition"/> per class, ids starting
/// <c>kit.</c> (SK 9.1). Every key is required but a set's <c>off</c>, <c>coinStart</c> and <c>acFloor</c>. Refused at
/// <c>$.kits[i].&lt;key&gt;</c>:
/// <list type="bullet">
/// <item>the owner kind <c>companion</c>, which arrives with M2-21; a class that an earlier kit has;</item>
/// <item>an id that names no record; an armour that is not armour;</item>
/// <item>a belt item that is not beltable, is a consumable without a kind or is listed twice; a count below 1 or above the
/// item's stack; a belt that needs more slots than <c>beltSlots</c>, where a stack of two doses or more needs one free slot to
/// merge from;</item>
/// <item>a <c>coinStart</c> below 0; an <c>acFloor</c> below 1.</item>
/// </list>
/// What the kit rules of SK 9.2 refuse loads: a kit that breaks one is the static checks' to report.
/// </summary>
public sealed class KitsKind : ContentKind
{
    /// <summary>The file name.</summary>
    public const string File = "classes/kits.json";

    /// <inheritdoc />
    public override string FileName => File;

    /// <inheritdoc />
    public override string ArrayName => "kits";

    /// <inheritdoc />
    public override bool IdsAreContentIds => true;

    /// <inheritdoc />
    public override ImmutableArray<ContentRecord> Read(ContentFile file)
    {
        var rows = Need(file, "$.kits", ContentJson.Read<KitsDto>(file).Kits);
        var result = ImmutableArray.CreateBuilder<ContentRecord>(rows.Length);
        for (int i = 0; i < rows.Length; i++)
        {
            string at = Item("$.kits", i);
            result.Add(ReadKit(file, at, Need(file, at, rows[i])));
        }

        return result.MoveToImmutable();
    }

    /// <inheritdoc />
    public override void Resolve(ContentSet set)
    {
        ArgumentNullException.ThrowIfNull(set);
        var tuning = set.Find<InventoryTuning>(InventoryTuning.RecordId) ?? InventoryTuning.Default;
        var rows = set.RecordsIn(FileName);
        for (int i = 0; i < rows.Length; i++)
        {
            string at = Item("$.kits", i);
            var kit = (KitDefinition)rows[i];
            string classField = Member(at, "classId");
            NeedRecord<ClassDefinition>(set, classField, kit.ClassId, ClassesKind.File);
            RefuseSecondKit(rows, i, classField);

            string setsField = Member(at, "sets");
            ResolveSet(set, Member(setsField, "A"), kit.SetA);
            ResolveSet(set, Member(setsField, "B"), kit.SetB);

            string armourField = Member(at, "armour");
            if (NeedRecord<ItemDefinition>(set, armourField, kit.Armour, ItemsKind.File).Category != ItemCategory.Armour)
            {
                throw Fail(armourField, $"\"{kit.Armour}\" is not armour.");
            }

            ResolveBelt(set, Member(at, "belt"), kit.Belt, tuning);
        }
    }

    private static void RefuseSecondKit(ImmutableArray<ContentRecord> rows, int index, string field)
    {
        string classId = ((KitDefinition)rows[index]).ClassId;
        for (int i = 0; i < index; i++)
        {
            var before = (KitDefinition)rows[i];
            if (string.Equals(before.ClassId, classId, StringComparison.Ordinal))
            {
                throw Fail(field, $"\"{classId}\" already has the kit \"{before.Id}\".");
            }
        }
    }

    private static void ResolveSet(ContentSet set, string field, KitSet hands)
    {
        NeedRecord<ItemDefinition>(set, Member(field, "main"), hands.Main, ItemsKind.File);
        if (hands.Off is { } off)
        {
            NeedRecord<ItemDefinition>(set, Member(field, "off"), off, ItemsKind.File);
        }
    }

    private static void ResolveBelt(ContentSet set, string field, ImmutableArray<KitBeltEntry> belt, InventoryTuning tuning)
    {
        bool merges = false;
        for (int i = 0; i < belt.Length; i++)
        {
            string at = Item(field, i);
            var entry = belt[i];
            var item = NeedRecord<ItemDefinition>(set, Member(at, "item"), entry.Item, ItemsKind.File);
            if (!item.Beltable)
            {
                throw Fail(Member(at, "item"), $"\"{entry.Item}\" is not beltable.");
            }

            // The items resolve after the kits, so their own refusal of a missing kind has not run, and StackMaxOf needs the kind.
            if (item.Category == ItemCategory.Consumable && item.Kind is null)
            {
                throw Fail(Member(at, "item"), $"\"{entry.Item}\" is a consumable without a kind.");
            }

            int stack = ItemRules.StackMaxOf(item, tuning);
            if (entry.Count > stack)
            {
                throw Fail(Member(at, "count"), $"the count is {Text(entry.Count)}; a stack of \"{entry.Item}\" holds {Text(stack)}.");
            }

            merges |= entry.Count >= 2;
        }

        // Each later dose is created in the first free belt slot and merged into its stack, so a stack of two needs a free slot.
        int needed = belt.Length + (merges ? 1 : 0);
        if (needed > tuning.BeltSlots)
        {
            throw Fail(
                field,
                $"the kit needs {Text(needed)} belt slots, the one its doses are merged from included; beltSlots is {Text(tuning.BeltSlots)}.");
        }
    }

    private static T NeedRecord<T>(ContentSet set, string at, string id, string file)
        where T : ContentRecord =>
        set.Find<T>(id) ?? throw Fail(at, $"\"{id}\" names no record of {file}.");

    private static KitDefinition ReadKit(ContentFile file, string at, KitDto k)
    {
        string id = ItemsKind.PrefixedId(file, Member(at, "id"), k.Id, "kit.");
        string ownerField = Member(at, "ownerKind");
        var owner = ParseLowerEnum<KitOwnerKind>(file, ownerField, k.OwnerKind);
        if (owner == KitOwnerKind.Companion)
        {
            throw Fail(ownerField, "companion kits arrive with M2-21.");
        }

        string classId = ItemsKind.PrefixedId(file, Member(at, "classId"), k.ClassId, "class.");
        string setsField = Member(at, "sets");
        var sets = Need(file, setsField, k.Sets);
        var a = ReadSet(file, Member(setsField, "A"), sets.A);
        var b = ReadSet(file, Member(setsField, "B"), sets.B);
        string armour = ItemId(file, Member(at, "armour"), k.Armour);
        var belt = ReadBelt(file, Member(at, "belt"), k.Belt);
        return new KitDefinition(
            file.Name,
            id,
            owner,
            classId,
            a,
            b,
            armour,
            belt,
            OptionalAtLeast(Member(at, "coinStart"), k.CoinStart, 0),
            OptionalAtLeast(Member(at, "acFloor"), k.AcFloor, 1));
    }

    private static KitSet ReadSet(ContentFile file, string field, KitSetDto? dto)
    {
        var hands = Need(file, field, dto);
        string main = ItemId(file, Member(field, "main"), hands.Main);
        return new KitSet(main, hands.Off is null ? null : ItemId(file, Member(field, "off"), hands.Off));
    }

    private static ImmutableArray<KitBeltEntry> ReadBelt(ContentFile file, string field, KitBeltDto?[]? dto)
    {
        var rows = Need(file, field, dto);
        var belt = ImmutableArray.CreateBuilder<KitBeltEntry>(rows.Length);
        for (int i = 0; i < rows.Length; i++)
        {
            string at = Item(field, i);
            var row = Need(file, at, rows[i]);
            string itemField = Member(at, "item");
            string item = ItemId(file, itemField, row.Item);
            foreach (var before in belt)
            {
                if (string.Equals(before.Item, item, StringComparison.Ordinal))
                {
                    throw Fail(itemField, $"\"{item}\" is already on the belt.");
                }
            }

            string countField = Member(at, "count");
            belt.Add(new KitBeltEntry(item, AtLeast(countField, Need(file, countField, row.Count), 1)));
        }

        return belt.MoveToImmutable();
    }

    private static string ItemId(ContentFile file, string field, string? s) => ItemsKind.PrefixedId(file, field, s, "item.");

    private static int? OptionalAtLeast(string field, int? value, int min) => value is { } v ? AtLeast(field, v, min) : null;

    private static int AtLeast(string field, int value, int min) =>
        value >= min ? value : throw Fail(field, $"the value is {Text(value)}; it is at least {Text(min)}.");

    private static ContentLoadException Fail(string field, string problem) => new(File, field, problem);

    private static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);

    private sealed class KitsDto
    {
        [JsonPropertyName("kits")] public KitDto?[]? Kits { get; set; }
    }

    private sealed class KitDto
    {
        [JsonPropertyName("id")] public string? Id { get; set; }
        [JsonPropertyName("ownerKind")] public string? OwnerKind { get; set; }
        [JsonPropertyName("classId")] public string? ClassId { get; set; }
        [JsonPropertyName("sets")] public KitSetsDto? Sets { get; set; }
        [JsonPropertyName("armour")] public string? Armour { get; set; }
        [JsonPropertyName("belt")] public KitBeltDto?[]? Belt { get; set; }
        [JsonPropertyName("coinStart")] public int? CoinStart { get; set; }
        [JsonPropertyName("acFloor")] public int? AcFloor { get; set; }
    }

    private sealed class KitSetsDto
    {
        [JsonPropertyName("A")] public KitSetDto? A { get; set; }
        [JsonPropertyName("B")] public KitSetDto? B { get; set; }
    }

    private sealed class KitSetDto
    {
        [JsonPropertyName("main")] public string? Main { get; set; }
        [JsonPropertyName("off")] public string? Off { get; set; }
    }

    private sealed class KitBeltDto
    {
        [JsonPropertyName("item")] public string? Item { get; set; }
        [JsonPropertyName("count")] public int? Count { get; set; }
    }
}
