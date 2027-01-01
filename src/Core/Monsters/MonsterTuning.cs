using System.Collections.Immutable;
using System.Text.Json.Serialization;
using Dungeon.Core.Canonical;
using Dungeon.Core.Content;
using Dungeon.Core.Stats;
using static Dungeon.Core.Content.ContentJson;

namespace Dungeon.Core.MonsterModel;

/// <summary>
/// What a monster does in a fight: the M1 roles of ENM 17.1. Their order is the order of <see cref="MonsterTuning.Roles"/>,
/// so a role is its row's index.
/// </summary>
public enum MonsterRole
{
    /// <summary>Many hit points and hard blows.</summary>
    Brute,

    /// <summary>The target table's row as it is.</summary>
    Soldier,

    /// <summary>Attacks from range.</summary>
    Marksman,

    /// <summary>Weak alone, met in numbers.</summary>
    Swarmer,
}

/// <summary>
/// One row of the target table: a monster's numbers at <see cref="Level"/>, before its role and its record change them. The HP
/// and the damage per hit in tenths (45 is 4.5) are ENM 6.2's; <see cref="Main"/> and <see cref="Secondary"/>, the values of
/// the two abilities that follow the spread, are ENM 5.3's.
/// </summary>
public sealed record MonsterRow(int Level, int Hp, int DamageTenths, int Main, int Secondary) : ICanonical
{
    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(5);
        w.Int32(0, Level);
        w.Int32(1, Hp);
        w.Int32(2, DamageTenths);
        w.Int32(3, Main);
        w.Int32(4, Secondary);
        w.EndRecord();
    }
}

/// <summary>What the role <see cref="Role"/> changes: <see cref="Guile"/> is its adjustment to a monster's guile (ENM 13.3).</summary>
public sealed record MonsterRoleTuning(MonsterRole Role, int Guile) : ICanonical
{
    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(2);
        w.Enum(0, Role);
        w.Int32(1, Guile);
        w.EndRecord();
    }
}

/// <summary>
/// The monster tuning, <c>monsters/tuning.json</c>. One record, with id <see cref="RecordId"/>. <see cref="Rows"/> is the
/// target table, a row for each level in order, so a level is its row's index; <see cref="Roles"/> has a row for each
/// <see cref="MonsterRole"/>, in the enum's order; <see cref="LevelCost"/> is what a monster costs by its level less the
/// room's, from -<see cref="MaxCostSpan"/> to +<see cref="MaxCostSpan"/> (ENM 10.1).
/// </summary>
public sealed record MonsterTuning(
    string File,
    ImmutableArray<MonsterRow> Rows,
    ImmutableArray<MonsterRoleTuning> Roles,
    ImmutableArray<int> LevelCost) : ContentRecord(File, RecordId)
{
    /// <summary>The one record's id. It is not a manifest id (<see cref="MonsterTuningKind"/> keeps <c>IdsAreContentIds</c> false).</summary>
    public const string RecordId = "monsterTuning";

    /// <summary>The most levels that a monster may be above or below its room and still have a cost (ENM 10.1).</summary>
    public const int MaxCostSpan = 3;

    /// <summary>
    /// How many costs <see cref="LevelCost"/> has: one for each difference of level within <see cref="MaxCostSpan"/>.
    /// </summary>
    public const int CostCount = 2 * MaxCostSpan + 1;

    /// <inheritdoc />
    public override void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(4);
        w.String(0, Id);
        w.List(1, Rows, (iw, row) => iw.Record(0, row));
        w.List(2, Roles, (iw, role) => iw.Record(0, role));
        w.List(3, LevelCost, (iw, cost) => iw.Int32(0, cost));
        w.EndRecord();
    }
}

/// <summary>
/// The monster tuning file, <c>monsters/tuning.json</c>: one JSON object (not a record array), read as one
/// <see cref="MonsterTuning"/>. Every key is required and no other is allowed; errors are named at the value's own path
/// (<c>$.rows[1].hp</c>, <c>$.roles.brute.guile</c>, <c>$.levelCost[2]</c>). The HP, the damage and the costs rise from each
/// entry to the next and are at most 10,000, so that no product a shift makes of them overflows; the abilities never fall.
/// </summary>
public sealed class MonsterTuningKind : ContentKind
{
    /// <summary>The file name.</summary>
    public const string File = "monsters/tuning.json";

    private const int RowCount = UnitStats.MaxLevel + 1;
    private const int MaxValue = 10_000;
    private const int MaxGuile = 2;

    /// <inheritdoc />
    public override string FileName => File;

    /// <inheritdoc />
    /// <remarks>The file is one object, so this name is never part of a repeated id's path: one record cannot repeat an id.</remarks>
    public override string ArrayName => "rows";

    /// <inheritdoc />
    /// <remarks>A monster's cost comes from this file, and generation is to place monsters by their cost (ENM 10.1, M1-31).</remarks>
    public override bool ReadByGeneration => true;

    /// <inheritdoc />
    public override ImmutableArray<ContentRecord> Read(ContentFile file)
    {
        var dto = ContentJson.Read<TuningDto>(file);
        return [new MonsterTuning(file.Name, Rows(file, dto.Rows), Roles(file, dto.Roles), Costs(file, dto.LevelCost))];
    }

    private static ImmutableArray<MonsterRow> Rows(ContentFile file, RowDto?[]? dtos)
    {
        const string field = "$.rows";
        var array = Need(file, field, dtos);
        if (array.Length != RowCount)
        {
            throw new ContentLoadException(
                file.Name, field, $"there are {array.Length} rows; there is one for each level 0 to {UnitStats.MaxLevel}.");
        }

        var rows = ImmutableArray.CreateBuilder<MonsterRow>(array.Length);
        var before = new MonsterRow(Level: 0, Hp: 0, DamageTenths: 0, Main: 0, Secondary: 0);
        for (int i = 0; i < array.Length; i++)
        {
            before = Row(file, Item(field, i), array[i], i, before);
            rows.Add(before);
        }

        return rows.MoveToImmutable();
    }

    // The row of the level, checked against the row before it; before the first row every column counts as 0.
    private static MonsterRow Row(ContentFile file, string path, RowDto? dto, int level, MonsterRow before)
    {
        var row = Need(file, path, dto);
        string at = Member(path, "level");
        int written = Need(file, at, row.Level);
        if (written != level)
        {
            throw new ContentLoadException(
                file.Name, at, $"the level is {written}; the rows are the levels in order, and this is {level}.");
        }

        at = Member(path, "main");
        int main = Need(file, at, row.Main);
        if (main < before.Main || main > UnitStats.MaxAbility)
        {
            throw new ContentLoadException(
                file.Name, at, $"the main ability is {main}; it is {before.Main} to {UnitStats.MaxAbility} here.");
        }

        at = Member(path, "secondary");
        int secondary = Need(file, at, row.Secondary);
        if (secondary < before.Secondary || secondary >= main)
        {
            throw new ContentLoadException(
                file.Name, at, $"the secondary ability is {secondary}; it is at least {before.Secondary} and below the main one here.");
        }

        int hp = Above(file, Member(path, "hp"), row.Hp, before.Hp);
        int damage = Above(file, Member(path, "damageTenths"), row.DamageTenths, before.DamageTenths);
        return new MonsterRow(level, hp, damage, main, secondary);
    }

    // In the order of MonsterRole.
    private static ImmutableArray<MonsterRoleTuning> Roles(ContentFile file, RolesDto? dto)
    {
        const string field = "$.roles";
        var roles = Need(file, field, dto);
        return
        [
            Role(file, Member(field, "brute"), MonsterRole.Brute, roles.Brute),
            Role(file, Member(field, "soldier"), MonsterRole.Soldier, roles.Soldier),
            Role(file, Member(field, "marksman"), MonsterRole.Marksman, roles.Marksman),
            Role(file, Member(field, "swarmer"), MonsterRole.Swarmer, roles.Swarmer),
        ];
    }

    private static MonsterRoleTuning Role(ContentFile file, string path, MonsterRole role, RoleDto? dto)
    {
        var tuning = Need(file, path, dto);
        string at = Member(path, "guile");
        int guile = Need(file, at, tuning.Guile);
        return guile >= -MaxGuile && guile <= MaxGuile
            ? new MonsterRoleTuning(role, guile)
            : throw new ContentLoadException(file.Name, at, $"the adjustment is {guile}; it is -{MaxGuile} to {MaxGuile}.");
    }

    private static ImmutableArray<int> Costs(ContentFile file, int?[]? values)
    {
        const string field = "$.levelCost";
        var array = Need(file, field, values);
        if (array.Length != MonsterTuning.CostCount)
        {
            throw new ContentLoadException(
                file.Name,
                field,
                $"there are {array.Length} costs; there are {MonsterTuning.CostCount}, "
                + $"from -{MonsterTuning.MaxCostSpan} to +{MonsterTuning.MaxCostSpan} levels.");
        }

        var costs = ImmutableArray.CreateBuilder<int>(array.Length);
        int before = 0;
        for (int i = 0; i < array.Length; i++)
        {
            before = Above(file, Item(field, i), array[i], before);
            costs.Add(before);
        }

        return costs.MoveToImmutable();
    }

    // A value of a column that rises: above the one before it, and at most MaxValue.
    private static int Above(ContentFile file, string field, int? value, int before)
    {
        int v = Need(file, field, value);
        if (v <= before)
        {
            throw new ContentLoadException(file.Name, field, $"the value is {v}; it is above {before} here.");
        }

        return v <= MaxValue ? v : throw new ContentLoadException(file.Name, field, $"the value is {v}; it is at most {MaxValue}.");
    }

    private sealed class TuningDto
    {
        [JsonPropertyName("rows")] public RowDto?[]? Rows { get; set; }
        [JsonPropertyName("roles")] public RolesDto? Roles { get; set; }
        [JsonPropertyName("levelCost")] public int?[]? LevelCost { get; set; }
    }

    private sealed class RowDto
    {
        [JsonPropertyName("level")] public int? Level { get; set; }
        [JsonPropertyName("hp")] public int? Hp { get; set; }
        [JsonPropertyName("damageTenths")] public int? DamageTenths { get; set; }
        [JsonPropertyName("main")] public int? Main { get; set; }
        [JsonPropertyName("secondary")] public int? Secondary { get; set; }
    }

    private sealed class RolesDto
    {
        [JsonPropertyName("brute")] public RoleDto? Brute { get; set; }
        [JsonPropertyName("soldier")] public RoleDto? Soldier { get; set; }
        [JsonPropertyName("marksman")] public RoleDto? Marksman { get; set; }
        [JsonPropertyName("swarmer")] public RoleDto? Swarmer { get; set; }
    }

    private sealed class RoleDto
    {
        [JsonPropertyName("guile")] public int? Guile { get; set; }
    }
}
