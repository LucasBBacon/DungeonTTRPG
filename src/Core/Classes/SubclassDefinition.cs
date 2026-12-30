using System;
using System.Collections.Immutable;
using System.Linq;
using System.Text.Json.Serialization;
using Dungeon.Core.Canonical;
using Dungeon.Core.Content;
using Dungeon.Core.Items;
using Dungeon.Core.Validation;
using static Dungeon.Core.Content.ContentJson;

namespace Dungeon.Core.ClassModel;

/// <summary>
/// A subclass record (CL 7.3, 12.1; VG 8, 8.1): its wave, the ids of the mechanics it brings, and its features. The class that
/// offers it names it in its ladder; the subclass names no class.
/// </summary>
public sealed record SubclassDefinition(
    string File, string Id, Wave Wave, ImmutableArray<string> MechanicIds, ImmutableArray<ClassFeature> Features)
    : ContentRecord(File, Id)
{
    /// <inheritdoc />
    public override void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(4);
        w.String(0, Id);
        w.Enum(1, Wave);
        w.List(2, MechanicIds, (iw, mechanic) => iw.String(0, mechanic));
        w.List(3, Features, (iw, feature) => iw.Record(0, feature));
        w.EndRecord();
    }
}

/// <summary>
/// The subclass records, <c>classes/subclasses.json</c>: <c>{"subclasses": [...]}</c>, one <see cref="SubclassDefinition"/> per
/// subclass, ids starting <c>subclass.</c>. Every key is required. Refused at <c>$.subclasses[i].&lt;key&gt;</c>:
/// <list type="bullet">
/// <item>an empty <c>mechanicIds</c>, a repeated one, or one that is not a content id;</item>
/// <item>no feature; a feature that <see cref="ClassFeatures"/> refuses; a feature id that a class or an earlier subclass has; a
/// feature's <c>pool</c> that names no record;</item>
/// <item>a subclass without its name string <c>&lt;id&gt;.name</c> or its line string <c>&lt;id&gt;.preview</c>.</item>
/// </list>
/// </summary>
public sealed class SubclassesKind : ContentKind, INamedRecordSource
{
    /// <summary>The file name.</summary>
    public const string File = "classes/subclasses.json";

    /// <inheritdoc />
    public override string FileName => File;

    /// <inheritdoc />
    public override string ArrayName => "subclasses";

    /// <inheritdoc />
    public override bool IdsAreContentIds => true;

    /// <inheritdoc />
    public override ImmutableArray<ContentRecord> Read(ContentFile file)
    {
        var rows = Need(file, "$.subclasses", ContentJson.Read<SubclassesDto>(file).Subclasses);
        var result = ImmutableArray.CreateBuilder<ContentRecord>(rows.Length);
        for (int i = 0; i < rows.Length; i++)
        {
            string at = Item("$.subclasses", i);
            result.Add(ReadSubclass(file, at, Need(file, at, rows[i])));
        }

        return result.MoveToImmutable();
    }

    /// <inheritdoc />
    public override void Resolve(ContentSet set)
    {
        // Features are not content records, so the loader does not see an id that two owners use.
        var taken = set.All<ClassDefinition>().SelectMany(c => c.Features).Select(f => f.Id).ToList();
        var rows = set.RecordsIn(FileName);
        for (int i = 0; i < rows.Length; i++)
        {
            string at = Item("$.subclasses", i);
            var subclass = (SubclassDefinition)rows[i];
            ClassJson.NeedString(set, FileName, Member(at, "id"), subclass.Id + ".name", StringField.Name);
            ClassJson.NeedString(set, FileName, Member(at, "id"), subclass.Id + ".preview", StringField.Line);

            string featuresField = Member(at, "features");
            for (int j = 0; j < subclass.Features.Length; j++)
            {
                var feature = subclass.Features[j];
                if (taken.Contains(feature.Id))
                {
                    throw Fail(
                        Member(Item(featuresField, j), "id"),
                        $"\"{feature.Id}\" is already a feature of a class or of another subclass.");
                }

                taken.Add(feature.Id);
                if (feature.Pool is { } pool)
                {
                    ClassJson.NeedRecord<PoolRecord>(set, FileName, Member(Item(featuresField, j), "pool"), pool, PoolsKind.File);
                }
            }

            ClassFeatures.Resolve(set, FileName, featuresField, subclass.Features);
        }
    }

    /// <summary>Each subclass, then its features.</summary>
    public ImmutableArray<NamedRecord> NamedRecords(ContentSet set)
    {
        ArgumentNullException.ThrowIfNull(set);
        var rows = set.RecordsIn(FileName);
        var names = ImmutableArray.CreateBuilder<NamedRecord>();
        for (int i = 0; i < rows.Length; i++)
        {
            string at = Item("$.subclasses", i);
            var subclass = (SubclassDefinition)rows[i];
            names.Add(ClassJson.Named(set, FileName, at, subclass.Id, "subclass"));
            for (int j = 0; j < subclass.Features.Length; j++)
            {
                names.Add(ClassJson.Named(set, FileName, Item(Member(at, "features"), j), subclass.Features[j].Id, "ability"));
            }
        }

        return names.ToImmutable();
    }

    private static SubclassDefinition ReadSubclass(ContentFile file, string at, SubclassDto row)
    {
        string featuresField = Member(at, "features");
        var subclass = new SubclassDefinition(
            file.Name,
            ItemsKind.PrefixedId(file, Member(at, "id"), row.Id, "subclass."),
            ClassJson.Wave(file, Member(at, "wave"), row.Wave),
            ClassJson.MechanicIds(file, Member(at, "mechanicIds"), row.MechanicIds),
            ClassFeatures.Read(file, featuresField, row.Features, pools: null));
        return subclass.Features.IsEmpty ? throw Fail(featuresField, "a subclass gives at least one feature.") : subclass;
    }

    private static ContentLoadException Fail(string field, string problem) => new(File, field, problem);

    private sealed class SubclassesDto
    {
        [JsonPropertyName("subclasses")] public SubclassDto?[]? Subclasses { get; set; }
    }

    private sealed class SubclassDto
    {
        [JsonPropertyName("id")] public string? Id { get; set; }
        [JsonPropertyName("wave")] public string? Wave { get; set; }
        [JsonPropertyName("mechanicIds")] public string?[]? MechanicIds { get; set; }
        [JsonPropertyName("features")] public FeatureDto?[]? Features { get; set; }
    }
}
