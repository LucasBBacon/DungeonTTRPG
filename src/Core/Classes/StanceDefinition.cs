using System;
using System.Collections.Immutable;
using System.Text.Json.Serialization;
using Dungeon.Core.Canonical;
using Dungeon.Core.Content;
using Dungeon.Core.Items;
using Dungeon.Core.Validation;
using static Dungeon.Core.Content.ContentJson;

namespace Dungeon.Core.ClassModel;

/// <summary>
/// What a stance's reactions are keyed to (VG 7.4). Its own enum, not a reaction trigger: the set hit comes from a verb
/// policy, not a reaction record.
/// </summary>
public enum StanceTrigger
{
    /// <summary>A hostile leaves the unit's zone.</summary>
    LeaveZone,

    /// <summary>A hit made by the Receive verb. It parses, but no M1 record lists it.</summary>
    SetHit,
}

/// <summary>
/// A stance record (VG 7.4, 7.13): its wave, the effect kinds it names, the triggers it is keyed to, and whom it is for.
/// <paramref name="Trigger"/> is always <see cref="EffectTrigger.KeyedHit"/>; <paramref name="KeyedTriggers"/> say which hits.
/// <paramref name="Flag"/> is the state flag its effect kinds leave, or null.
/// </summary>
public sealed record StanceDefinition(
    string File,
    string Id,
    Wave Wave,
    ImmutableArray<string> EffectKinds,
    ImmutableArray<StanceTrigger> KeyedTriggers,
    EffectSubject Subject,
    EffectTrigger Trigger,
    ClassFlag? Flag = null)
    : ContentRecord(File, Id)
{
    /// <inheritdoc />
    public override void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(7);
        w.String(0, Id);
        w.Enum(1, Wave);
        w.List(2, EffectKinds, (iw, kind) => iw.String(0, kind));
        w.List(3, KeyedTriggers, (iw, trigger) => iw.Enum(0, trigger));
        w.Enum(4, Subject);
        w.Enum(5, Trigger);
        w.OptionalRecord(6, Flag);
        w.EndRecord();
    }
}

/// <summary>
/// The stance records, <c>classes/stances.json</c>: <c>{"stances": [...]}</c>, one <see cref="StanceDefinition"/> per
/// stance, ids starting <c>stance.</c>. Every key but <c>flag</c> is required: <c>id</c>, <c>wave</c>, <c>effectKinds</c>,
/// <c>subject</c>, <c>trigger</c> and <c>keyedTriggers</c> (may be empty). Refused at <c>$.stances[i].&lt;key&gt;</c>: no effect
/// kind, one <see cref="ClassEffectKinds"/> does not know, or one of a condition without a <c>flag</c>; a subject other than
/// <c>self</c> or <c>mover</c>; a trigger other than <c>keyedHit</c>; a repeated effect kind or keyed trigger; a stance
/// without its name string <c>&lt;id&gt;.name</c> or its line string <c>&lt;id&gt;.text</c>.
/// </summary>
public sealed class StancesKind : ContentKind, INamedRecordSource
{
    /// <summary>The file name.</summary>
    public const string File = "classes/stances.json";

    /// <inheritdoc />
    public override string FileName => File;

    /// <inheritdoc />
    public override string ArrayName => "stances";

    /// <inheritdoc />
    public override bool IdsAreContentIds => true;

    /// <inheritdoc />
    public override ImmutableArray<ContentRecord> Read(ContentFile file)
    {
        var rows = Need(file, "$.stances", ContentJson.Read<StancesDto>(file).Stances);
        var result = ImmutableArray.CreateBuilder<ContentRecord>(rows.Length);
        for (int i = 0; i < rows.Length; i++)
        {
            string at = Item("$.stances", i);
            result.Add(ReadStance(file, at, Need(file, at, rows[i])));
        }

        return result.MoveToImmutable();
    }

    /// <inheritdoc />
    public override void Resolve(ContentSet set)
    {
        var rows = set.RecordsIn(FileName);
        for (int i = 0; i < rows.Length; i++)
        {
            string at = Member(Item("$.stances", i), "id");
            ClassJson.NeedString(set, FileName, at, rows[i].Id + ".name", StringField.Name);
            ClassJson.NeedString(set, FileName, at, rows[i].Id + ".text", StringField.Line);
        }
    }

    /// <inheritdoc />
    public ImmutableArray<NamedRecord> NamedRecords(ContentSet set)
    {
        ArgumentNullException.ThrowIfNull(set);
        var rows = set.RecordsIn(FileName);
        var names = ImmutableArray.CreateBuilder<NamedRecord>(rows.Length);
        for (int i = 0; i < rows.Length; i++)
        {
            names.Add(ClassJson.Named(set, FileName, Item("$.stances", i), rows[i].Id, "ability"));
        }

        return names.MoveToImmutable();
    }

    private static StanceDefinition ReadStance(ContentFile file, string at, StanceDto s)
    {
        string id = ItemsKind.PrefixedId(file, Member(at, "id"), s.Id, "stance.");
        var wave = ClassJson.Wave(file, Member(at, "wave"), s.Wave);

        string kindsField = Member(at, "effectKinds");
        var kinds = ClassEffectKinds.Read(file, kindsField, s.EffectKinds, conditions: s.Flag is not null);
        if (kinds.IsEmpty)
        {
            throw new ContentLoadException(file.Name, kindsField, "a stance names what it does.");
        }

        string subjectField = Member(at, "subject");
        var subject = ParseLowerEnum<EffectSubject>(file, subjectField, s.Subject);
        if (subject is not (EffectSubject.Self or EffectSubject.Mover))
        {
            throw new ContentLoadException(file.Name, subjectField, "a stance's subject is self or mover.");
        }

        string triggerField = Member(at, "trigger");
        var trigger = ParseLowerEnum<EffectTrigger>(file, triggerField, s.Trigger);
        if (trigger != EffectTrigger.KeyedHit)
        {
            throw new ContentLoadException(file.Name, triggerField, "a stance's trigger is keyedHit.");
        }

        string triggersField = Member(at, "keyedTriggers");
        var triggerRows = Need(file, triggersField, s.KeyedTriggers);
        var triggers = ImmutableArray.CreateBuilder<StanceTrigger>(triggerRows.Length);
        for (int i = 0; i < triggerRows.Length; i++)
        {
            triggers.Add(ParseLowerEnum<StanceTrigger>(file, Item(triggersField, i), triggerRows[i]));
        }

        return new StanceDefinition(
            file.Name,
            id,
            wave,
            kinds,
            ClassJson.Distinct(file, triggersField, triggers.MoveToImmutable()),
            subject,
            trigger,
            ClassJson.Flag(file, Member(at, "flag"), s.Flag));
    }

    private sealed class StancesDto
    {
        [JsonPropertyName("stances")] public StanceDto?[]? Stances { get; set; }
    }

    private sealed class StanceDto
    {
        [JsonPropertyName("id")] public string? Id { get; set; }
        [JsonPropertyName("wave")] public string? Wave { get; set; }
        [JsonPropertyName("effectKinds")] public string?[]? EffectKinds { get; set; }
        [JsonPropertyName("subject")] public string? Subject { get; set; }
        [JsonPropertyName("trigger")] public string? Trigger { get; set; }
        [JsonPropertyName("keyedTriggers")] public string?[]? KeyedTriggers { get; set; }
        [JsonPropertyName("flag")] public FlagDto? Flag { get; set; }
    }
}
