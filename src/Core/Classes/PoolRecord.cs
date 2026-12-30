using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json.Serialization;
using Dungeon.Core.Canonical;
using Dungeon.Core.Combat;
using Dungeon.Core.Content;
using Dungeon.Core.Items;
using static Dungeon.Core.Content.ContentJson;

namespace Dungeon.Core.ClassModel;

/// <summary>The class levels the content covers, and the reader of a list with one entry for each (CL 12.1).</summary>
public static class ClassLevels
{
    /// <summary>The highest class level built. A by-level list has one entry for each level from 1 to this.</summary>
    public const int Built = 3;

    /// <summary>The level of the first talent choice (CL 7.3): a unit below it holds no talent.</summary>
    public const int FirstTalent = 2;

    /// <summary>
    /// The required object <c>{"byLevel": [...]}</c> at <paramref name="at"/>: one whole number of at least 0 for each level
    /// from 1 to <see cref="Built"/>.
    /// </summary>
    internal static ImmutableArray<int> ByLevel(ContentFile file, string at, ByLevelDto? dto)
    {
        string field = Member(at, "byLevel");
        int[] values = Need(file, field, Need(file, at, dto).ByLevel);
        if (values.Length != Built)
        {
            throw new ContentLoadException(
                file.Name, field, $"the list has {Text(values.Length)} entries; it has one for each level 1 to {Text(Built)}.");
        }

        for (int i = 0; i < values.Length; i++)
        {
            if (values[i] < 0)
            {
                throw new ContentLoadException(file.Name, Item(field, i), $"the value is {Text(values[i])}; it is at least 0.");
            }
        }

        return [.. values];
    }

    private static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);
}

/// <summary>A by-level list as content writes it: <c>{"byLevel": [..]}</c>.</summary>
internal sealed class ByLevelDto
{
    [JsonPropertyName("byLevel")] public int[]? ByLevel { get; set; }
}

/// <summary>What a class pool is for (VG 7.8, 7.9).</summary>
public enum PoolKind
{
    /// <summary>A pool the player sees and spends, such as Techniques.</summary>
    Named,

    /// <summary>A once-per-turn allowance: it holds exactly 1 and refills at the unit's turn start.</summary>
    TurnAllowance,
}

/// <summary>
/// A class pool record (AB 6.2; VG 7.8, 7.9): its kind, its refill tag and its maximum at each class level from 1.
/// <see cref="Effects.RulesContext"/> puts every record in its pool table.
/// </summary>
public sealed record PoolRecord(string File, string Id, PoolKind Kind, RefillTag Refill, ImmutableArray<int> MaxByLevel)
    : ContentRecord(File, Id)
{
    /// <summary>
    /// The maximum at <paramref name="classLevel"/>. It never clamps: a level the record does not cover throws
    /// <see cref="InvalidOperationException"/> naming the pool and the level.
    /// </summary>
    public int MaxAt(int classLevel) =>
        classLevel >= 1 && classLevel <= MaxByLevel.Length
            ? MaxByLevel[classLevel - 1]
            : throw new InvalidOperationException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Pool \"{Id}\" has no maximum for class level {classLevel}; its record covers 1 to {MaxByLevel.Length}."));

    /// <inheritdoc />
    public override void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(4);
        w.String(0, Id);
        w.Enum(1, Kind);
        w.Enum(2, Refill);
        w.List(3, MaxByLevel, (iw, max) => iw.Int32(0, max));
        w.EndRecord();
    }
}

/// <summary>
/// The class pool records, <c>classes/pools.json</c>: <c>{"pools": [...]}</c>, one <see cref="PoolRecord"/> per pool, ids
/// starting <c>pool.</c>. Every key is required: <c>id</c>, <c>kind</c>, <c>refill</c> and <c>max</c>
/// (<c>{"byLevel": [..]}</c>, one entry for each level 1 to <see cref="ClassLevels.Built"/>). Refused at
/// <c>$.pools[i].&lt;key&gt;</c>: the refill <c>never</c>; the refill <c>turn</c> on a pool that is not a
/// <c>turnAllowance</c>, or the reverse; a <c>turnAllowance</c> whose maximum is not 1 at every level.
/// </summary>
public sealed class PoolsKind : ContentKind
{
    /// <summary>The file name.</summary>
    public const string File = "classes/pools.json";

    /// <inheritdoc />
    public override string FileName => File;

    /// <inheritdoc />
    public override string ArrayName => "pools";

    /// <inheritdoc />
    public override bool IdsAreContentIds => true;

    /// <inheritdoc />
    public override ImmutableArray<ContentRecord> Read(ContentFile file)
    {
        var rows = Need(file, "$.pools", ContentJson.Read<PoolsDto>(file).Pools);
        var result = ImmutableArray.CreateBuilder<ContentRecord>(rows.Length);
        for (int i = 0; i < rows.Length; i++)
        {
            string at = Item("$.pools", i);
            result.Add(ReadPool(file, at, Need(file, at, rows[i])));
        }

        return result.MoveToImmutable();
    }

    private static PoolRecord ReadPool(ContentFile file, string at, PoolDto p)
    {
        string id = ItemsKind.PrefixedId(file, Member(at, "id"), p.Id, "pool.");
        var kind = ParseLowerEnum<PoolKind>(file, Member(at, "kind"), p.Kind);
        string refillField = Member(at, "refill");
        var refill = ParseLowerEnum<RefillTag>(file, refillField, p.Refill);
        if (refill == RefillTag.Never)
        {
            throw new ContentLoadException(file.Name, refillField, "a class pool refills; \"never\" is not one of its tags.");
        }

        bool allowance = kind == PoolKind.TurnAllowance;
        if (allowance != (refill == RefillTag.Turn))
        {
            throw new ContentLoadException(
                file.Name, refillField, "a turnAllowance, and only one, has the refill \"turn\" (VG 7.9).");
        }

        string maxField = Member(at, "max");
        var max = ClassLevels.ByLevel(file, maxField, p.Max);
        for (int i = 0; allowance && i < max.Length; i++)
        {
            if (max[i] != 1)
            {
                throw new ContentLoadException(
                    file.Name, Item(Member(maxField, "byLevel"), i), "a turnAllowance holds exactly 1 (VG 7.9).");
            }
        }

        return new PoolRecord(file.Name, id, kind, refill, max);
    }

    private sealed class PoolsDto
    {
        [JsonPropertyName("pools")] public PoolDto?[]? Pools { get; set; }
    }

    private sealed class PoolDto
    {
        [JsonPropertyName("id")] public string? Id { get; set; }
        [JsonPropertyName("kind")] public string? Kind { get; set; }
        [JsonPropertyName("refill")] public string? Refill { get; set; }
        [JsonPropertyName("max")] public ByLevelDto? Max { get; set; }
    }
}
