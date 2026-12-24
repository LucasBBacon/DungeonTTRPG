using System;
using System.Collections.Immutable;
using System.Text.Json.Serialization;
using Dungeon.Core.Canonical;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Content;
using static Dungeon.Core.Content.ContentJson;

namespace Dungeon.Core.Conditions;

/// <summary>
/// One row of the condition equivalence table (VG 9.2, VG-11): what the condition <paramref name="Id"/> does, as effect kinds
/// of <see cref="ClassEffectKinds"/>. A class state flag whose kinds do the same is a condition under another name.
/// </summary>
public sealed record ConditionEquivalence(string File, string Id, ImmutableArray<string> EffectKinds) : ContentRecord(File, Id)
{
    /// <inheritdoc />
    public override void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(2);
        w.String(0, Id);
        w.List(1, EffectKinds, (iw, kind) => iw.String(0, kind));
        w.EndRecord();
    }
}

/// <summary>
/// The condition equivalence table, <c>conditions/conditions.equiv.json</c>: <c>{"equiv": [{"condition", "effectKinds"}]}</c>,
/// one <see cref="ConditionEquivalence"/> for each record of <c>conditions/conditions.json</c>, ordinal by condition. Both keys
/// are required. Refused at <c>$.equiv[i].&lt;key&gt;</c>: a row out of order; a condition that names no record; no effect
/// kind, a repeated one, or one that <see cref="ClassEffectKinds"/> does not list. Refused at <c>$.equiv</c>: a loaded condition
/// without a row. No rule of play reads the table.
/// </summary>
public sealed class ConditionEquivalenceKind : ContentKind
{
    /// <summary>The file name.</summary>
    public const string File = "conditions/conditions.equiv.json";

    private const string ConditionsFile = "conditions/conditions.json";

    /// <inheritdoc />
    public override string FileName => File;

    /// <inheritdoc />
    public override string ArrayName => "equiv";

    /// <inheritdoc />
    public override string IdField => "condition";

    /// <inheritdoc />
    public override ImmutableArray<ContentRecord> Read(ContentFile file)
    {
        var rows = Need(file, "$.equiv", ContentJson.Read<TableDto>(file).Equiv);
        var result = ImmutableArray.CreateBuilder<ContentRecord>(rows.Length);
        for (int i = 0; i < rows.Length; i++)
        {
            string at = Item("$.equiv", i);
            var row = Need(file, at, rows[i]);
            string idField = Member(at, "condition");
            string id = Id(file, idField, row.Condition).Value;

            // A repeated id is in order here; the loader refuses it.
            if (i > 0 && string.CompareOrdinal(result[i - 1].Id, id) > 0)
            {
                throw new ContentLoadException(file.Name, idField, $"\"{id}\" is out of ordinal order.");
            }

            string kindsField = Member(at, "effectKinds");
            var kinds = ClassEffectKinds.Read(file, kindsField, row.EffectKinds, conditions: true);
            if (kinds.IsEmpty)
            {
                throw new ContentLoadException(file.Name, kindsField, "a condition is equivalent to something.");
            }

            result.Add(new ConditionEquivalence(file.Name, id, kinds));
        }

        return result.MoveToImmutable();
    }

    /// <inheritdoc />
    public override void Resolve(ContentSet set)
    {
        if (!IsLoaded(set))
        {
            return;
        }

        var rows = set.RecordsIn(FileName);
        for (int i = 0; i < rows.Length; i++)
        {
            if (set.Find<ConditionDefinition>(rows[i].Id) is null)
            {
                throw new ContentLoadException(
                    FileName, Member(Item("$.equiv", i), "condition"), $"\"{rows[i].Id}\" names no record of {ConditionsFile}.");
            }
        }

        foreach (var condition in set.RecordsIn(ConditionsFile))
        {
            if (set.Find<ConditionEquivalence>(condition.Id) is null)
            {
                throw new ContentLoadException(FileName, "$.equiv", $"\"{condition.Id}\" of {ConditionsFile} has no row.");
            }
        }
    }

    // An absent table is optional; a table that is there and empty still owes its rows.
    private static bool IsLoaded(ContentSet set)
    {
        foreach (var file in set.Files)
        {
            if (string.Equals(file.Name, File, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private sealed class TableDto
    {
        [JsonPropertyName("equiv")] public RowDto?[]? Equiv { get; set; }
    }

    private sealed class RowDto
    {
        [JsonPropertyName("condition")] public string? Condition { get; set; }
        [JsonPropertyName("effectKinds")] public string?[]? EffectKinds { get; set; }
    }
}
