using System;
using System.Collections.Immutable;
using System.Text.Json.Serialization;
using Dungeon.Core.Canonical;
using Dungeon.Core.Content;
using static Dungeon.Core.Content.ContentJson;

namespace Dungeon.Core.Items;

/// <summary>
/// How often an armour verb may fire (AR 16.1). Its own enum, not <see cref="OncePer"/>: <see cref="Fight"/> would widen
/// the weapon verbs' domain (M1-17a lead's call 3).
/// </summary>
public enum ArmourVerbOncePer
{
    /// <summary>No limit of its own (Supple, Sure-Footed).</summary>
    None,

    /// <summary>Once per turn.</summary>
    Turn,

    /// <summary>Once per round.</summary>
    Round,

    /// <summary>Once per fight (Ringed).</summary>
    Fight,
}

/// <summary>What the preview shows for an armour verb (AR 8.1 rule 4): required on every armour verb.</summary>
public enum ArmourVerbPreviewHint
{
    /// <summary>The verb changes a roll mode (Supple, Sure-Footed).</summary>
    RollMode,

    /// <summary>The verb prevents something (Ringed).</summary>
    Prevention,
}

/// <summary>
/// The closed table of armour-verb hook ids (M1-17a lead's call 12). A hook id is a declared binding label; its binding is the by-id reader (M1-17g-1 lead's call 11; <c>GearHookBindingTests</c>).
/// </summary>
internal static class ArmourVerbHooks
{
    /// <summary>The known hook ids, ordinal-sorted.</summary>
    internal static ImmutableArray<string> Known { get; } =
        ["hook.averb.ringed", "hook.averb.supple", "hook.averb.sure_footed"];

    /// <summary>True when <paramref name="hookId"/> is in <see cref="Known"/>.</summary>
    internal static bool IsKnown(string hookId)
    {
        foreach (string id in Known)
        {
            if (string.Equals(id, hookId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}

/// <summary>
/// One armour verb (AR 16.1, AR 8.1; M1-17a lead's calls 3, 12 and 14). Passive, never a reaction (AR 8.1 rule 1), and
/// always original (AR 15), so it carries no <c>isReaction</c> or SRD fields. Its display name and text are the strings
/// <c>&lt;id&gt;.name</c> and <c>&lt;id&gt;.text</c>, not record fields. <see cref="ConditionsUsed"/> is not resolved at
/// load (AR 17.1 rule 2's check owns it). <see cref="Negates"/> holds distinct free tags whose spelling is provisional
/// until M1-22. <see cref="Hook"/> is the armour-verb hook id, null for a verb of a later wave. Switched off by
/// <see cref="Armour.VerbStatus"/> since M1-17c; its hook is bound by its by-id reader (M1-17g-1).
/// </summary>
public sealed record ArmourVerbDefinition(
    string File,
    string Id,
    Wave Wave,
    ArmourVerbOncePer OncePer,
    ImmutableArray<string> ConditionsUsed,
    ImmutableArray<EffectKind> EffectKinds,
    ImmutableArray<string> Negates,
    ArmourVerbPreviewHint PreviewHint,
    string? Hook) : ContentRecord(File, Id)
{
    /// <inheritdoc />
    public override void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(8);
        w.String(0, Id);
        w.Enum(1, Wave);
        w.Enum(2, OncePer);
        w.List(3, ConditionsUsed, (iw, c) => iw.String(0, c));
        w.List(4, EffectKinds, (iw, e) => iw.Enum(0, e));
        w.List(5, Negates, (iw, n) => iw.String(0, n));
        w.Enum(6, PreviewHint);
        w.OptionalString(7, Hook);
        w.EndRecord();
    }
}

/// <summary>
/// The armour verb records, <c>items/averbs.json</c>: <c>{"averbs": [...]}</c>, one <see cref="ArmourVerbDefinition"/> per
/// verb, ids starting <c>averb.</c>. Required keys: <c>id</c>, <c>wave</c> and <c>previewHint</c>; <c>oncePer</c> defaults
/// to <c>none</c> and the arrays to empty. Refused at <c>$.averbs[i].&lt;key&gt;</c>: a repeated entry in
/// <c>conditionsUsed</c>, <c>effectKinds</c> or <c>negates</c> (at the later index); unknown keys (strict JSON, so
/// <c>isReaction</c>, <c>srd</c>, <c>srdSource</c>, <c>adapted</c> and <c>text</c> are refused). Refused at
/// <c>$.averbs[i].hook</c>: a hook on a verb whose wave is after the build wave; no hook on a built-wave verb; a hook id
/// not in <see cref="ArmourVerbHooks.Known"/>. <see cref="Resolve"/> refuses a verb without its <c>&lt;id&gt;.name</c>
/// (field <c>name</c>) or <c>&lt;id&gt;.text</c> (field <c>line</c>) string in <c>strings/en.json</c>.
/// </summary>
public sealed class ArmourVerbsKind : ContentKind
{
    /// <summary>The file name.</summary>
    public const string File = "items/averbs.json";

    private const string Strings = "strings/en.json";

    /// <inheritdoc />
    public override string FileName => File;

    /// <inheritdoc />
    public override string ArrayName => "averbs";

    /// <inheritdoc />
    public override bool IdsAreContentIds => true;

    /// <inheritdoc />
    public override ImmutableArray<ContentRecord> Read(ContentFile file)
    {
        var rows = Need(file, "$.averbs", ContentJson.Read<ArmourVerbsDto>(file).Averbs);
        var result = ImmutableArray.CreateBuilder<ContentRecord>(rows.Length);
        for (int i = 0; i < rows.Length; i++)
        {
            string at = Item("$.averbs", i);
            result.Add(ReadVerb(file, at, Need(file, at, rows[i])));
        }

        return result.MoveToImmutable();
    }

    /// <inheritdoc />
    public override void Resolve(ContentSet set)
    {
        var rows = set.RecordsIn(FileName);
        for (int i = 0; i < rows.Length; i++)
        {
            string at = Member(Item("$.averbs", i), "id");
            var verb = (ArmourVerbDefinition)rows[i];
            NeedString(set, at, verb.Id, ".name", StringField.Name);
            NeedString(set, at, verb.Id, ".text", StringField.Line);
        }
    }

    private void NeedString(ContentSet set, string at, string id, string suffix, StringField field)
    {
        string key = id + suffix;
        var entry = set.Find<StringEntry>(key);
        if (entry is null || entry.Field != field)
        {
            throw new ContentLoadException(
                FileName, at, $"armour verb \"{id}\" has no {field.ToString().ToLowerInvariant()} string \"{key}\" in {Strings}.");
        }
    }

    private static ArmourVerbDefinition ReadVerb(ContentFile file, string at, ArmourVerbDto v)
    {
        string id = ItemsKind.PrefixedId(file, Member(at, "id"), v.Id, "averb.");
        string waveText = RuleString(file, Member(at, "wave"), v.Wave);
        var wave = Waves.TryParse(waveText, out var w)
            ? w
            : throw new ContentLoadException(file.Name, Member(at, "wave"), $"unknown wave \"{waveText}\".");
        var oncePer = v.OncePer is null
            ? ArmourVerbOncePer.None
            : ParseLowerEnum<ArmourVerbOncePer>(file, Member(at, "oncePer"), v.OncePer);

        string conditionsField = Member(at, "conditionsUsed");
        var conditions = VerbsKind.ConditionIds(file, conditionsField, v.ConditionsUsed);
        NoRepeatedString(file, conditionsField, conditions, "condition");

        string effectsField = Member(at, "effectKinds");
        var effectKinds = VerbsKind.EffectKinds(file, effectsField, v.EffectKinds);
        for (int i = 1; i < effectKinds.Length; i++)
        {
            for (int j = 0; j < i; j++)
            {
                if (effectKinds[i] == effectKinds[j])
                {
                    throw new ContentLoadException(
                        file.Name, Item(effectsField, i), $"the effect kind {effectKinds[i]} appears twice.");
                }
            }
        }

        string negatesField = Member(at, "negates");
        var negates = v.Negates is null ? ImmutableArray<string>.Empty : RuleStrings(file, negatesField, v.Negates);
        NoRepeatedString(file, negatesField, negates, "negated tag");

        var previewHint = ParseLowerEnum<ArmourVerbPreviewHint>(file, Member(at, "previewHint"), v.PreviewHint);
        string? hook = Hook(file, Member(at, "hook"), v.Hook, wave);

        return new ArmourVerbDefinition(file.Name, id, wave, oncePer, conditions, effectKinds, negates, previewHint, hook);
    }

    // Checked last, so every other refusal keeps its own field.
    private static string? Hook(ContentFile file, string field, string? raw, Wave wave)
    {
        string? hook = OptionalRuleString(file, field, raw);
        if (Waves.IsInert(wave))
        {
            return hook is null
                ? null
                : throw new ContentLoadException(
                    file.Name, field, $"an armour verb of wave {wave} has no hook; only a verb of the build wave {Waves.Build} gives one.");
        }

        if (hook is null)
        {
            throw new ContentLoadException(file.Name, field, $"an armour verb of the build wave {Waves.Build} gives its hook.");
        }

        return ArmourVerbHooks.IsKnown(hook)
            ? hook
            : throw new ContentLoadException(file.Name, field, $"unknown armour-verb hook \"{hook}\".");
    }

    // Refuses a repeat at its later index.
    private static void NoRepeatedString(ContentFile file, string field, ImmutableArray<string> items, string what)
    {
        for (int i = 1; i < items.Length; i++)
        {
            for (int j = 0; j < i; j++)
            {
                if (string.Equals(items[i], items[j], StringComparison.Ordinal))
                {
                    throw new ContentLoadException(file.Name, Item(field, i), $"the {what} \"{items[i]}\" appears twice.");
                }
            }
        }
    }

    private sealed class ArmourVerbsDto
    {
        [JsonPropertyName("averbs")] public ArmourVerbDto?[]? Averbs { get; set; }
    }

    private sealed class ArmourVerbDto
    {
        [JsonPropertyName("id")] public string? Id { get; set; }
        [JsonPropertyName("wave")] public string? Wave { get; set; }
        [JsonPropertyName("oncePer")] public string? OncePer { get; set; }
        [JsonPropertyName("conditionsUsed")] public string?[]? ConditionsUsed { get; set; }
        [JsonPropertyName("effectKinds")] public string?[]? EffectKinds { get; set; }
        [JsonPropertyName("negates")] public string?[]? Negates { get; set; }
        [JsonPropertyName("previewHint")] public string? PreviewHint { get; set; }
        [JsonPropertyName("hook")] public string? Hook { get; set; }
    }
}
