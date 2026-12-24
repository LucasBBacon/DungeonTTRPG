using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json.Serialization;
using Dungeon.Core.Canonical;
using Dungeon.Core.Content;
using Dungeon.Core.Stats;
using static Dungeon.Core.Content.ContentJson;

namespace Dungeon.Core.ClassModel;

/// <summary>
/// The class tuning, <c>classes/tuning.json</c> (VG 6.4 rule 8): the assumed rates, in thousandths, and the class levels that
/// the limit on Hew's damage is checked with. <paramref name="CollisionRatePermille"/> is how often a push ends in a collision,
/// <paramref name="HitPermille"/> how often an attack hits, critical hits included, and <paramref name="CritPermille"/> how
/// often it is a critical hit; <paramref name="HewCeilingLevels"/> rise. One record, with id <see cref="RecordId"/>. Nothing in
/// play reads it: it is for the content checks.
/// </summary>
public sealed record ClassTuning(
    string File, int CollisionRatePermille, int HitPermille, int CritPermille, ImmutableArray<int> HewCeilingLevels)
    : ContentRecord(File, RecordId)
{
    /// <summary>The one record's id. It is not a manifest id (<see cref="ClassTuningKind"/> keeps <c>IdsAreContentIds</c> false).</summary>
    public const string RecordId = "classTuning";

    /// <inheritdoc />
    public override void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(5);
        w.String(0, Id);
        w.Int32(1, CollisionRatePermille);
        w.Int32(2, HitPermille);
        w.Int32(3, CritPermille);
        w.List(4, HewCeilingLevels, (iw, level) => iw.Int32(0, level));
        w.EndRecord();
    }
}

/// <summary>
/// The class tuning file, <c>classes/tuning.json</c>: one JSON object <c>{"validation": {"collisionRatePermille",
/// "hitPermille", "critPermille", "hewCeilingLevels"}}</c> (not a record array), read as one <see cref="ClassTuning"/>. Every
/// key is required and no other is allowed. Refused at <c>$.validation.&lt;key&gt;</c>: a collision rate outside 0 to 1000; a
/// hit rate outside 1 to 1000, since an attack that never hits limits nothing; a critical rate outside 0 to the hit rate,
/// since a critical hit is a hit; no level, and levels that do not rise from 1 to <see cref="UnitStats.MaxLevel"/>. The file
/// is optional: without it the content loads with no tuning, and <c>content.VG132.HewCeiling</c> fails where a class has Hew.
/// </summary>
public sealed class ClassTuningKind : ContentKind
{
    /// <summary>The file name.</summary>
    public const string File = "classes/tuning.json";

    private const string Validation = "$.validation";

    /// <inheritdoc />
    public override string FileName => File;

    /// <inheritdoc />
    /// <remarks>The file is one object, so this name is never part of an error path: one record cannot repeat an id.</remarks>
    public override string ArrayName => "validation";

    /// <inheritdoc />
    public override ImmutableArray<ContentRecord> Read(ContentFile file)
    {
        var v = Need(file, Validation, ContentJson.Read<TuningDto>(file).Validation);
        int collision = Rate(file, "collisionRatePermille", v.CollisionRatePermille, 0, 1000);
        int hit = Rate(file, "hitPermille", v.HitPermille, 1, 1000);
        int crit = Rate(file, "critPermille", v.CritPermille, 0, hit);
        return [new ClassTuning(file.Name, collision, hit, crit, Levels(file, Member(Validation, "hewCeilingLevels"), v.HewCeilingLevels))];
    }

    private static int Rate(ContentFile file, string key, int? value, int min, int max)
    {
        string field = Member(Validation, key);
        int rate = Need(file, field, value);
        return rate >= min && rate <= max
            ? rate
            : throw new ContentLoadException(
                file.Name, field, $"the rate is {Text(rate)}; it is {Text(min)} to {Text(max)} permille.");
    }

    private static ImmutableArray<int> Levels(ContentFile file, string field, int?[]? items)
    {
        var rows = Need(file, field, items);
        if (rows.Length == 0)
        {
            throw new ContentLoadException(file.Name, field, "the list is empty.");
        }

        var levels = ImmutableArray.CreateBuilder<int>(rows.Length);
        int before = 0;
        for (int i = 0; i < rows.Length; i++)
        {
            int level = Need(file, Item(field, i), rows[i]);
            if (level <= before || level > UnitStats.MaxLevel)
            {
                throw new ContentLoadException(
                    file.Name, Item(field, i), $"the level is {Text(level)}; levels rise, from 1 to {Text(UnitStats.MaxLevel)}.");
            }

            before = level;
            levels.Add(level);
        }

        return levels.MoveToImmutable();
    }

    private static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);

    private sealed class TuningDto
    {
        [JsonPropertyName("validation")] public ValidationDto? Validation { get; set; }
    }

    private sealed class ValidationDto
    {
        [JsonPropertyName("collisionRatePermille")] public int? CollisionRatePermille { get; set; }
        [JsonPropertyName("hitPermille")] public int? HitPermille { get; set; }
        [JsonPropertyName("critPermille")] public int? CritPermille { get; set; }
        [JsonPropertyName("hewCeilingLevels")] public int?[]? HewCeilingLevels { get; set; }
    }
}
