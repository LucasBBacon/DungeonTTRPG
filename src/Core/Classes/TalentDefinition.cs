using System;
using System.Collections.Immutable;
using System.Text.Json.Serialization;
using Dungeon.Core.Canonical;
using Dungeon.Core.Conditions;
using Dungeon.Core.Content;
using Dungeon.Core.Items;
using Dungeon.Core.Validation;
using static Dungeon.Core.Content.ContentJson;

namespace Dungeon.Core.ClassModel;

/// <summary>
/// A talent record (VG 7.6, 7.13): its wave, the effect kinds it names, whom they are for and when they take effect. The class
/// that offers it names it in its ladder; the talent names no class.
/// <paramref name="Modifies"/> is the feature or the option it changes, whose trigger it has, or null;
/// <paramref name="Pool"/> is the turn allowance it spends (VG 7.9), or null; <paramref name="Ends"/> lists the conditions that
/// <see cref="ClassEffectKinds.EndCondition"/> may end, in the order in which they are tried, and is empty without that kind;
/// <paramref name="SharesToppleCount"/> says that the Prone of its <see cref="ClassEffectKinds.ShoveFree"/> counts with
/// Topple's, once per round per target (VG 6.4 rule 6), and is false without that kind.
/// </summary>
public sealed record TalentDefinition(
    string File,
    string Id,
    Wave Wave,
    ImmutableArray<string> EffectKinds,
    EffectSubject Subject,
    EffectTrigger Trigger,
    string? Modifies,
    string? Pool,
    ImmutableArray<string> Ends,
    bool SharesToppleCount)
    : ContentRecord(File, Id)
{
    /// <inheritdoc />
    public override void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(9);
        w.String(0, Id);
        w.Enum(1, Wave);
        w.List(2, EffectKinds, (iw, kind) => iw.String(0, kind));
        w.Enum(3, Subject);
        w.Enum(4, Trigger);
        w.OptionalString(5, Modifies);
        w.OptionalString(6, Pool);
        w.List(7, Ends, (iw, condition) => iw.String(0, condition));
        w.Bool(8, SharesToppleCount);
        w.EndRecord();
    }
}

/// <summary>
/// The talent records, <c>classes/talents.json</c>: <c>{"talents": [...]}</c>, one <see cref="TalentDefinition"/> per talent,
/// ids starting <c>talent.</c>. Required: <c>id</c>, <c>wave</c>, <c>effectKinds</c>, <c>subject</c> and <c>trigger</c>;
/// optional: <c>modifies</c>, <c>pool</c>, <c>ends</c> and <c>sharesToppleCount</c> (false). Refused at
/// <c>$.talents[i].&lt;key&gt;</c>:
/// <list type="bullet">
/// <item>no effect kind, a repeated one, one <see cref="ClassEffectKinds"/> does not know, or one of a condition; a subject
/// other than <c>self</c> or <c>hitTarget</c>;</item>
/// <item>a <c>modifies</c> that names no feature of a class and no option, or a feature with options; a trigger that is not the
/// one of what the talent modifies, or, without <c>modifies</c>, not <c>onHit</c>, <c>ownTurn</c> or
/// <c>techniquePaid</c>;</item>
/// <item>a pool that is not a <see cref="PoolKind.TurnAllowance"/> pool record (VG 7.9);</item>
/// <item>the kind <see cref="ClassEffectKinds.EndCondition"/> without <c>ends</c>, or the reverse; a repeated condition in
/// <c>ends</c>, or one that names no condition record;</item>
/// <item>the kind <see cref="ClassEffectKinds.ShoveFree"/> without a <c>pool</c>; <c>sharesToppleCount</c> true without that
/// kind;</item>
/// <item>a talent without its name string <c>&lt;id&gt;.name</c> or its line string <c>&lt;id&gt;.text</c>.</item>
/// </list>
/// </summary>
public sealed class TalentsKind : ContentKind, INamedRecordSource
{
    /// <summary>The file name.</summary>
    public const string File = "classes/talents.json";

    /// <inheritdoc />
    public override string FileName => File;

    /// <inheritdoc />
    public override string ArrayName => "talents";

    /// <inheritdoc />
    public override bool IdsAreContentIds => true;

    /// <inheritdoc />
    public override ImmutableArray<ContentRecord> Read(ContentFile file)
    {
        var rows = Need(file, "$.talents", ContentJson.Read<TalentsDto>(file).Talents);
        var result = ImmutableArray.CreateBuilder<ContentRecord>(rows.Length);
        for (int i = 0; i < rows.Length; i++)
        {
            string at = Item("$.talents", i);
            result.Add(ReadTalent(file, at, Need(file, at, rows[i])));
        }

        return result.MoveToImmutable();
    }

    /// <inheritdoc />
    public override void Resolve(ContentSet set)
    {
        var rows = set.RecordsIn(FileName);
        for (int i = 0; i < rows.Length; i++)
        {
            string at = Item("$.talents", i);
            var talent = (TalentDefinition)rows[i];
            ClassJson.NeedString(set, FileName, Member(at, "id"), talent.Id + ".name", StringField.Name);
            ClassJson.NeedString(set, FileName, Member(at, "id"), talent.Id + ".text", StringField.Line);
            if (talent.Modifies is { } modified)
            {
                var trigger = TriggerOf(set, Member(at, "modifies"), modified);
                if (trigger != talent.Trigger)
                {
                    throw Fail(
                        Member(at, "trigger"),
                        $"\"{modified}\" has the trigger {ClassJson.Token(trigger)}; what modifies it has the same.");
                }
            }

            if (talent.Pool is { } pool && set.Find<PoolRecord>(pool) is not { Kind: PoolKind.TurnAllowance })
            {
                throw Fail(
                    Member(at, "pool"),
                    $"\"{pool}\" names no turn allowance of {PoolsKind.File}; a talent adds no named pool (VG 7.9).");
            }

            for (int j = 0; j < talent.Ends.Length; j++)
            {
                ClassJson.NeedRecord<ConditionDefinition>(
                    set, FileName, Item(Member(at, "ends"), j), talent.Ends[j], "conditions/conditions.json");
            }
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
            names.Add(ClassJson.Named(set, FileName, Item("$.talents", i), rows[i].Id, "ability"));
        }

        return names.MoveToImmutable();
    }

    // The trigger of the option or the class feature that a talent modifies.
    private static EffectTrigger? TriggerOf(ContentSet set, string field, string id)
    {
        if (set.Find<OptionDefinition>(id) is { } option)
        {
            return option.Trigger;
        }

        foreach (var c in set.All<ClassDefinition>())
        {
            foreach (var feature in c.Features)
            {
                if (string.Equals(feature.Id, id, StringComparison.Ordinal))
                {
                    return feature.Options.IsEmpty
                        ? feature.Trigger
                        : throw Fail(field, $"\"{id}\" does nothing but offer options; a talent modifies one of them.");
                }
            }
        }

        throw Fail(field, $"\"{id}\" names no feature of {ClassesKind.File} and no record of {OptionsKind.File}.");
    }

    private static TalentDefinition ReadTalent(ContentFile file, string at, TalentDto t)
    {
        string id = ItemsKind.PrefixedId(file, Member(at, "id"), t.Id, "talent.");
        var wave = ClassJson.Wave(file, Member(at, "wave"), t.Wave);

        string kindsField = Member(at, "effectKinds");
        var kinds = ClassEffectKinds.Read(file, kindsField, t.EffectKinds, talent: true);
        if (kinds.IsEmpty)
        {
            throw Fail(kindsField, "a talent names what it does.");
        }

        string subjectField = Member(at, "subject");
        var subject = ParseLowerEnum<EffectSubject>(file, subjectField, t.Subject);
        if (subject is not (EffectSubject.Self or EffectSubject.HitTarget))
        {
            throw Fail(subjectField, "a talent's subject is self or hitTarget.");
        }

        // With modifies, Resolve compares the trigger with that of what the talent modifies.
        string? modifies = t.Modifies is null ? null : Id(file, Member(at, "modifies"), t.Modifies).Value;
        string triggerField = Member(at, "trigger");
        var trigger = ParseLowerEnum<EffectTrigger>(file, triggerField, t.Trigger);
        if (modifies is null && trigger is not (EffectTrigger.OnHit or EffectTrigger.OwnTurn or EffectTrigger.TechniquePaid))
        {
            throw Fail(
                triggerField, $"the trigger {ClassJson.Token(trigger)} is another record's, and the talent modifies none.");
        }

        string? pool = t.Pool is null ? null : Id(file, Member(at, "pool"), t.Pool).Value;
        bool shoves = kinds.Contains(ClassEffectKinds.ShoveFree);
        if (shoves && pool is null)
        {
            throw Fail(Member(at, "pool"), "a talent that names shove.free spends a turn allowance on it (VG 7.6).");
        }

        bool sharesToppleCount = t.SharesToppleCount ?? false;
        if (sharesToppleCount && !shoves)
        {
            throw Fail(
                Member(at, "sharesToppleCount"), "only a talent that names shove.free may leave a target Prone (VG 6.4 rule 6).");
        }

        // An empty list counts as none.
        string endsField = Member(at, "ends");
        var ends = t.Ends is null ? ImmutableArray<string>.Empty : ClassJson.Ids(file, endsField, t.Ends, "cond.");
        if (ends.IsEmpty == kinds.Contains(ClassEffectKinds.EndCondition))
        {
            throw Fail(endsField, "a talent that names condition.end, and only one, lists the conditions it ends.");
        }

        return new TalentDefinition(file.Name, id, wave, kinds, subject, trigger, modifies, pool, ends, sharesToppleCount);
    }

    private static ContentLoadException Fail(string field, string problem) => new(File, field, problem);

    private sealed class TalentsDto
    {
        [JsonPropertyName("talents")] public TalentDto?[]? Talents { get; set; }
    }

    private sealed class TalentDto
    {
        [JsonPropertyName("id")] public string? Id { get; set; }
        [JsonPropertyName("wave")] public string? Wave { get; set; }
        [JsonPropertyName("effectKinds")] public string?[]? EffectKinds { get; set; }
        [JsonPropertyName("subject")] public string? Subject { get; set; }
        [JsonPropertyName("trigger")] public string? Trigger { get; set; }
        [JsonPropertyName("modifies")] public string? Modifies { get; set; }
        [JsonPropertyName("pool")] public string? Pool { get; set; }
        [JsonPropertyName("ends")] public string?[]? Ends { get; set; }
        [JsonPropertyName("sharesToppleCount")] public bool? SharesToppleCount { get; set; }
    }
}
