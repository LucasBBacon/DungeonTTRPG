using System;
using System.Collections.Immutable;
using System.Text.Json.Serialization;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Canonical;
using Dungeon.Core.Content;
using static Dungeon.Core.Content.ContentJson;

namespace Dungeon.Core.Items;

/// <summary>The five verb kinds of W 7.1.</summary>
public enum VerbKind
{
    /// <summary>Moves or topples the target (Push, Hook, Topple).</summary>
    Position,

    /// <summary>Reaches a second target (Cleave, Skewer).</summary>
    ReachOut,

    /// <summary>Changes the attack's timing or roll (Nick, Vex, Lunge, Flourish, Aim).</summary>
    Tempo,

    /// <summary>Reacts to an enemy (Parry, Receive).</summary>
    Guard,

    /// <summary>Gets through a defence (Graze, Pry, Puncture).</summary>
    Penetrate,
}

/// <summary>
/// How often a verb may fire. Aim's and Lunge's limits come from W 7.6's movement facts, not from this field.
/// </summary>
public enum OncePer
{
    /// <summary>No limit of its own.</summary>
    None,

    /// <summary>
    /// Once per turn: the wielder's <c>verb.&lt;id&gt;</c> key in <c>Unit.LastUsed</c>, compared with <c>TurnId</c> (Cleave,
    /// Skewer, Graze). Nick's limit is the off-hand key (16c-2).
    /// </summary>
    Turn,

    /// <summary>
    /// Once per round, as per-target round state: Topple's attempt (W 7.2 rule 2), and for Push the verb-moved mark (16c-2).
    /// </summary>
    Round,
}

/// <summary>When a verb is considered. The on-turn triggers are read since 16c; the two reaction triggers arrive with M1-16d.</summary>
public enum VerbTrigger
{
    /// <summary>On a hit with the weapon.</summary>
    OnHit,

    /// <summary>On a miss with the weapon.</summary>
    OnMiss,

    /// <summary>On an attack with the weapon, hit or miss.</summary>
    OnAttack,

    /// <summary>On the off-hand attack with the weapon.</summary>
    OffHandAttack,

    /// <summary>An enemy's melee attack roll against the wielder; a reaction trigger.</summary>
    EnemyMeleeRoll,

    /// <summary>An enemy entering the wielder's threatened zone; a reaction trigger.</summary>
    EnemyEntersZone,
}

/// <summary>How an attack is delivered. <see cref="Melee"/> includes reach; 16b maps the W 7.5 attack modes onto these.</summary>
public enum VerbDelivery
{
    /// <summary>A melee attack, reach included.</summary>
    Melee,

    /// <summary>A thrown attack.</summary>
    Thrown,

    /// <summary>A launcher attack.</summary>
    Launcher,
}

/// <summary>What the preview shows for a verb (W 7.2 rule 7).</summary>
public enum VerbPreviewHint
{
    /// <summary>Nothing beyond the verb's line.</summary>
    None,

    /// <summary>The square the target lands on.</summary>
    LandingSquare,

    /// <summary>The second target.</summary>
    SecondTarget,

    /// <summary>The squares that qualify.</summary>
    QualifyingSquares,

    /// <summary>The planted badge.</summary>
    PlantedBadge,

    /// <summary>The threatened-zone ring.</summary>
    ZoneRing,

    /// <summary>
    /// The warded AC (M1-16d-1 lead's call 22): read by the preview's Parry line (<c>VerbPreview</c> with <c>Verb</c>
    /// <c>"verb.parry"</c>), whose setup is the plain one while the target's setup is the warded one.
    /// </summary>
    WardAc,
}

/// <summary>
/// The effect kinds: the closed list of W 20.1, extended by open questions ruling 3 and by M1-17a (lead's call 13: the
/// armour verbs' three kinds, appended last), by M1-17d-1 (<c>resistance</c>, appended last) and by M1-17f-1
/// (<c>chargedAc</c>, appended last). Weapon verbs, armour verbs and properties share it. A new member is a rules-version
/// change.
/// </summary>
public enum EffectKind
{
    /// <summary>Grants advantage.</summary>
    Advantage,

    /// <summary>Adds dice.</summary>
    ExtraDice,

    /// <summary>Moves the target.</summary>
    ForcedMove,

    /// <summary>Moves the wielder.</summary>
    SelfMove,

    /// <summary>Raises reach.</summary>
    ReachUp,

    /// <summary>Raises range.</summary>
    RangeUp,

    /// <summary>Ignores part of the target's AC.</summary>
    AcIgnore,

    /// <summary>Is a reaction.</summary>
    Reaction,

    /// <summary>Changes the damage type.</summary>
    TypeChange,

    /// <summary>Carries a rider.</summary>
    Rider,

    /// <summary>Imposes a condition (Topple).</summary>
    Condition,

    /// <summary>Reaches a second target (Cleave, Skewer).</summary>
    SecondTarget,

    /// <summary>Grants an extra attack (Nick).</summary>
    ExtraAttack,

    /// <summary>Deals damage on a miss (Graze).</summary>
    MissDamage,

    /// <summary>
    /// Gives an incoming roll disadvantage (Supple; Sure-Footed's Shove half). Read by id (Supple since M1-17f-2,
    /// Sure-Footed's Shove half since M1-17f-1).
    /// </summary>
    IncomingDisadvantage,

    /// <summary>Gives the wearer advantage on a save (Sure-Footed's Prone half). Read by id from M1-17f.</summary>
    SaveAdvantage,

    /// <summary>Stops a condition from landing (Ringed). Read since M1-17g-1 (<c>Armour.GearPreventionOf</c>).</summary>
    PreventCondition,

    /// <summary>Resists one damage type (element-proof, AR 14.3). Read at the ladder from M1-17d-1.</summary>
    Resistance,

    /// <summary>
    /// A charged AC bonus (Raise, AR 14.5; AR 17.1 rule 10; M1-17f-1 lead's call 9): legal only on a <c>shieldMinor</c>
    /// property record, never on a verb. Descriptive: nothing reads the kind at runtime; Raise acts through its hook and
    /// the budget's <c>Raised</c> bit.
    /// </summary>
    ChargedAc,
}

/// <summary>Which targets a reaction verb's policy fires against.</summary>
public enum VerbTargetFilter
{
    /// <summary>Any target.</summary>
    None,

    /// <summary>Not a minion.</summary>
    NonMinion,
}

/// <summary>
/// A reaction verb's default policy (W 7.1): the reaction mode and the target filter. Read since M1-16d-1 (Task 7):
/// <see cref="Kind"/> is the default <c>Reactions.Mode</c> gives when the unit has no override for the verb id, and
/// <see cref="Filter"/> is applied by <c>Reactions.Filtered</c> before any ask (owner answer 10). Parry's policy is
/// followed by the attack-roll window from Task 8 (<c>Reactions.Window</c>; from Task 9 a party unit's "ask me" override
/// asks, and is decided as <see cref="ReactionMode.IfItChangesOutcome"/> on a reaction attack). The loader refuses a
/// kind the verb could not follow on its own: <see cref="ReactionMode.AskMe"/>,
/// <see cref="ReactionMode.WhilePoolAtLeastHalf"/>, and <see cref="ReactionMode.IfItChangesOutcome"/> on an
/// <see cref="VerbTrigger.EnemyEntersZone"/> verb. Also a gear property's automatic policy
/// (<see cref="PropertyDefinition.Policy"/>, M1-17f-2).
/// </summary>
public sealed record VerbPolicy(ReactionMode Kind, VerbTargetFilter Filter) : ICanonical
{
    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(2);
        w.Enum(0, Kind);
        w.Enum(1, Filter);
        w.EndRecord();
    }
}

/// <summary>
/// One weapon verb (W 7.1, W 20.1; M1-16a plan call 4), read by the weapon attack since M1-16c. Its display name and text
/// are the strings <c>&lt;id&gt;.name</c> and <c>&lt;id&gt;.text</c>, not record fields. <see cref="ConditionsUsed"/> is not
/// resolved at load (<c>content.W211.VerbWave</c> checks it). <see cref="Trigger"/>, <see cref="Modes"/> and
/// <see cref="EffectKinds"/> were settled in M1-16c-1. In M1-16c-2, <see cref="OwnTurnOnly"/> is read by Aim and Lunge,
/// <see cref="VerbSourcedMove"/> by Push (a second verb-sourced move on a unit in the same round is dropped), and
/// <see cref="Optional"/> by the opt-out: Push, Topple and Cleave are optional and can be declined with
/// <c>UseAbilityCommand.DeclineVerb</c>. In M1-16d-1 (W 7.2 rule 3), <c>WeaponAttack.VerbOf</c> turns a verb off on a
/// reaction attack when it is <see cref="OwnTurnOnly"/>, has a non-empty <see cref="ConditionsUsed"/> or the trigger
/// <see cref="VerbTrigger.OffHandAttack"/>. <see cref="PreviewHint"/> is read through <c>VerbPreview</c> for the built
/// verbs. Since M1-16d-1 (Task 7) <see cref="Policy"/> is read by <c>Reactions.Mode</c>, <c>Reactions.CheckSetting</c>
/// and <c>Reactions.Filtered</c> (Receive comes in 16d-2). Since Task 8 the attack-roll window walks Parry
/// (<c>Reactions.ParryOffered</c>, <c>Reactions.GuardFires</c>) from the wielder's held weapon first, then the target's
/// wards and, since M1-17e, its adjacent allies' Interpose (AR 10.4's tiers, <c>Reactions.Window</c>).
/// <see cref="Modes"/> has two readings: for a verb the wielder's attack carries, the wielder's own delivery
/// (<c>WeaponAttack.VerbOf</c>); for Parry, a guard, the delivery of the incoming roll it answers (lead's call 13), its
/// <c>melee</c> read as every close attack, a shield bash included (<c>WeaponAttack.IsMeleeRoll</c>; owner answer 14).
/// <see cref="Hook"/> is the W 20.1 hook id, null for a verb of a later wave; <see cref="Trigger"/> is checked against
/// it (<c>VerbHooks</c>). <see cref="SharesToppleCount"/> (VG 6.4 rule 6; M1-21a) says that the verb's save shares Topple's
/// count, one attempt per target per round over every verb that shares it: <c>WeaponAttack.ToppleSave</c> reads the count
/// (<c>RoundKeys.Topple</c>) and the resolution adds to it only for such a verb. A talent whose free Shove shares the count
/// (<c>TalentDefinition.SharesToppleCount</c>, M1-21d) reads it too (<c>FreeShove.Options</c>) and adds to it
/// (<c>FreeShove.Make</c>).
/// </summary>
public sealed record VerbDefinition(
    string File,
    string Id,
    VerbKind Kind,
    Wave Wave,
    OncePer OncePer,
    VerbTrigger Trigger,
    ImmutableArray<VerbDelivery> Modes,
    bool OwnTurnOnly,
    bool StrengthOnly,
    bool VerbSourcedMove,
    VerbPreviewHint PreviewHint,
    ImmutableArray<string> ConditionsUsed,
    ImmutableArray<EffectKind> EffectKinds,
    bool IsReaction,
    VerbPolicy? Policy,
    bool Optional,
    bool Srd,
    string? SrdSource,
    bool Adapted,
    string? Hook,
    bool SharesToppleCount) : ContentRecord(File, Id)
{
    /// <inheritdoc />
    public override void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(20);
        w.String(0, Id);
        w.Enum(1, Kind);
        w.Enum(2, Wave);
        w.Enum(3, OncePer);
        w.Enum(4, Trigger);
        w.List(5, Modes, (iw, m) => iw.Enum(0, m));
        w.Bool(6, OwnTurnOnly);
        w.Bool(7, StrengthOnly);
        w.Bool(8, VerbSourcedMove);
        w.Enum(9, PreviewHint);
        w.List(10, ConditionsUsed, (iw, c) => iw.String(0, c));
        w.List(11, EffectKinds, (iw, e) => iw.Enum(0, e));
        w.Bool(12, IsReaction);
        w.OptionalRecord(13, Policy);
        w.Bool(14, Optional);
        w.Bool(15, Srd);
        w.OptionalString(16, SrdSource);
        w.Bool(17, Adapted);
        w.OptionalString(18, Hook);
        w.Bool(19, SharesToppleCount);
        w.EndRecord();
    }
}

/// <summary>
/// The verb records, <c>items/verbs.json</c>: <c>{"verbs": [...]}</c>, one <see cref="VerbDefinition"/> per verb, ids starting
/// <c>verb.</c>. Required keys: <c>id</c>, <c>kind</c>, <c>wave</c>, <c>trigger</c> and <c>modes</c>; <c>oncePer</c> and
/// <c>previewHint</c> default to <c>none</c>, booleans to false and arrays to empty. Refused at <c>$.verbs[i].&lt;key&gt;</c>:
/// <c>policy</c> without <c>isReaction</c> or the reverse; a reaction trigger (<c>enemyMeleeRoll</c>,
/// <c>enemyEntersZone</c>) without <c>isReaction</c> or the reverse; <c>modes</c> empty or repeated; <c>optional</c> on a
/// trigger other than <c>onHit</c>; <c>verbSourcedMove</c> without <c>forcedMove</c> in <c>effectKinds</c>;
/// <c>sharesToppleCount</c> without <c>conditionsUsed</c> (VG 6.4 rule 6); unknown keys (strict JSON, so <c>mastery</c>
/// is refused). Refused at <c>$.verbs[i].hook</c>: a hook on a verb whose wave is after the build wave; no hook on a
/// built-wave verb; a hook id not in <c>VerbHooks.Known</c>; a hook whose trigger is not the
/// record's <c>trigger</c>. <see cref="Resolve"/> refuses a verb without its
/// <c>&lt;id&gt;.name</c> (field <c>name</c>) or <c>&lt;id&gt;.text</c> (field <c>line</c>) string in <c>strings/en.json</c>.
/// </summary>
public sealed class VerbsKind : ContentKind
{
    /// <summary>The file name.</summary>
    public const string File = "items/verbs.json";

    private const string Strings = "strings/en.json";

    /// <inheritdoc />
    public override string FileName => File;

    /// <inheritdoc />
    public override string ArrayName => "verbs";

    /// <inheritdoc />
    public override bool IdsAreContentIds => true;

    /// <inheritdoc />
    public override ImmutableArray<ContentRecord> Read(ContentFile file)
    {
        var rows = Need(file, "$.verbs", ContentJson.Read<VerbsDto>(file).Verbs);
        var result = ImmutableArray.CreateBuilder<ContentRecord>(rows.Length);
        for (int i = 0; i < rows.Length; i++)
        {
            string at = Item("$.verbs", i);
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
            string at = Member(Item("$.verbs", i), "id");
            var verb = (VerbDefinition)rows[i];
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
                FileName, at, $"verb \"{id}\" has no {field.ToString().ToLowerInvariant()} string \"{key}\" in {Strings}.");
        }
    }

    private static VerbDefinition ReadVerb(ContentFile file, string at, VerbDto v)
    {
        string id = ItemsKind.PrefixedId(file, Member(at, "id"), v.Id, "verb.");
        var kind = ParseLowerEnum<VerbKind>(file, Member(at, "kind"), v.Kind);
        string waveText = RuleString(file, Member(at, "wave"), v.Wave);
        var wave = Waves.TryParse(waveText, out var w)
            ? w
            : throw new ContentLoadException(file.Name, Member(at, "wave"), $"unknown wave \"{waveText}\".");
        var oncePer = v.OncePer is null ? OncePer.None : ParseLowerEnum<OncePer>(file, Member(at, "oncePer"), v.OncePer);
        var trigger = ParseLowerEnum<VerbTrigger>(file, Member(at, "trigger"), v.Trigger);
        var modes = Modes(file, Member(at, "modes"), v.Modes);
        var previewHint = v.PreviewHint is null
            ? VerbPreviewHint.None
            : ParseLowerEnum<VerbPreviewHint>(file, Member(at, "previewHint"), v.PreviewHint);
        var conditions = ConditionIds(file, Member(at, "conditionsUsed"), v.ConditionsUsed);
        var effectKinds = EffectKinds(file, Member(at, "effectKinds"), v.EffectKinds);
        bool isReaction = v.IsReaction ?? false;
        VerbPolicy? policy = v.Policy is null ? null : Policy(file, Member(at, "policy"), v.Policy, trigger);

        if (policy is not null && !isReaction)
        {
            throw new ContentLoadException(file.Name, Member(at, "policy"), "a policy is given only with \"isReaction\": true.");
        }

        if (isReaction && policy is null)
        {
            throw new ContentLoadException(file.Name, Member(at, "isReaction"), "a reaction verb gives its policy.");
        }

        bool reactionTrigger = trigger is VerbTrigger.EnemyMeleeRoll or VerbTrigger.EnemyEntersZone;
        if (reactionTrigger != isReaction)
        {
            throw new ContentLoadException(
                file.Name,
                Member(at, "trigger"),
                isReaction
                    ? $"a reaction verb's trigger is enemyMeleeRoll or enemyEntersZone, not {Lower(trigger)}."
                    : $"the trigger {Lower(trigger)} is a reaction trigger; the verb needs \"isReaction\": true.");
        }

        bool optional = v.Optional ?? false;
        if (optional && trigger != VerbTrigger.OnHit)
        {
            throw new ContentLoadException(
                file.Name, Member(at, "optional"), $"only an onHit verb is optional (W 7.1); the trigger is {Lower(trigger)}.");
        }

        bool verbSourcedMove = v.VerbSourcedMove ?? false;
        if (verbSourcedMove && !effectKinds.Contains(EffectKind.ForcedMove))
        {
            throw new ContentLoadException(
                file.Name, Member(at, "verbSourcedMove"), "a verb-sourced move needs forcedMove in effectKinds.");
        }

        bool sharesToppleCount = v.SharesToppleCount ?? false;
        if (sharesToppleCount && conditions.IsEmpty)
        {
            throw new ContentLoadException(
                file.Name,
                Member(at, "sharesToppleCount"),
                "only a verb with conditionsUsed, such as Topple, shares Topple's count (VG 6.4 rule 6).");
        }

        string? hook = Hook(file, Member(at, "hook"), v.Hook, wave, trigger);

        return new VerbDefinition(
            file.Name,
            id,
            kind,
            wave,
            oncePer,
            trigger,
            modes,
            v.OwnTurnOnly ?? false,
            v.StrengthOnly ?? false,
            verbSourcedMove,
            previewHint,
            conditions,
            effectKinds,
            isReaction,
            policy,
            optional,
            v.Srd ?? false,
            OptionalRuleString(file, Member(at, "srdSource"), v.SrdSource),
            v.Adapted ?? false,
            hook,
            sharesToppleCount);
    }

    // Checked last, so every other refusal keeps its own field.
    private static string? Hook(ContentFile file, string field, string? raw, Wave wave, VerbTrigger trigger)
    {
        string? hook = OptionalRuleString(file, field, raw);
        if (Waves.IsInert(wave))
        {
            return hook is null
                ? null
                : throw new ContentLoadException(
                    file.Name, field, $"a verb of wave {wave} has no hook; only a verb of the build wave {Waves.Build} gives one.");
        }

        if (hook is null)
        {
            throw new ContentLoadException(file.Name, field, $"a verb of the build wave {Waves.Build} gives its hook.");
        }

        var hookTrigger = VerbHooks.TriggerOf(hook)
            ?? throw new ContentLoadException(file.Name, field, $"unknown hook \"{hook}\".");
        if (hookTrigger != trigger)
        {
            throw new ContentLoadException(
                file.Name, field, $"the hook \"{hook}\" runs on {Lower(hookTrigger)}, not the verb's trigger {Lower(trigger)}.");
        }

        return hook;
    }

    // At least one delivery, none repeated.
    private static ImmutableArray<VerbDelivery> Modes(ContentFile file, string field, string?[]? items)
    {
        var array = Need(file, field, items);
        if (array.Length == 0)
        {
            throw new ContentLoadException(file.Name, field, "a verb has at least one mode.");
        }

        var result = ImmutableArray.CreateBuilder<VerbDelivery>(array.Length);
        for (int j = 0; j < array.Length; j++)
        {
            var mode = ParseLowerEnum<VerbDelivery>(file, Item(field, j), array[j]);
            if (result.Contains(mode))
            {
                throw new ContentLoadException(file.Name, Item(field, j), $"the mode {Lower(mode)} appears twice.");
            }

            result.Add(mode);
        }

        return result.MoveToImmutable();
    }

    // Content ids, not resolved here: content.W211.VerbWave checks them, so its failing fixture loads. Also read by
    // ArmourVerbsKind (M1-17a).
    internal static ImmutableArray<string> ConditionIds(ContentFile file, string field, string?[]? items)
    {
        if (items is null)
        {
            return ImmutableArray<string>.Empty;
        }

        var result = ImmutableArray.CreateBuilder<string>(items.Length);
        for (int j = 0; j < items.Length; j++)
        {
            result.Add(Id(file, Item(field, j), items[j]).Value);
        }

        return result.MoveToImmutable();
    }

    internal static ImmutableArray<EffectKind> EffectKinds(ContentFile file, string field, string?[]? items)
    {
        if (items is null)
        {
            return ImmutableArray<EffectKind>.Empty;
        }

        var result = ImmutableArray.CreateBuilder<EffectKind>(items.Length);
        for (int j = 0; j < items.Length; j++)
        {
            var kind = ParseLowerEnum<EffectKind>(file, Item(field, j), items[j]);
            if (kind == EffectKind.ChargedAc)
            {
                // M1-17f-1 lead's call 9: a weapon or armour verb never carries a shield charge.
                throw new ContentLoadException(file.Name, Item(field, j), "chargedAc is a shield property's kind, never a verb's.");
            }

            result.Add(kind);
        }

        return result.MoveToImmutable();
    }

    // A data default the verb can follow on its own (M1-16d-1 lead's call 15): no askMe (a monster could not follow it),
    // no whilePoolAtLeastHalf (no verb spends a pool), and no ifItChangesOutcome on enemyEntersZone (no roll to judge).
    private static VerbPolicy Policy(ContentFile file, string field, PolicyDto p, VerbTrigger trigger)
    {
        string kindField = Member(field, "kind");
        var kind = ParseLowerEnum<ReactionMode>(file, kindField, p.Kind);
        string? refusal = kind switch
        {
            ReactionMode.AskMe => "a verb's data policy is automatic; askMe is a party unit's own setting.",
            ReactionMode.WhilePoolAtLeastHalf => "a verb spends no pool, so whilePoolAtLeastHalf could never fire.",
            ReactionMode.IfItChangesOutcome when trigger == VerbTrigger.EnemyEntersZone =>
                "ifItChangesOutcome needs a roll to judge; an enemyEntersZone verb has none.",
            _ => null,
        };
        if (refusal is not null)
        {
            throw new ContentLoadException(file.Name, kindField, refusal);
        }

        return new VerbPolicy(kind, ParseLowerEnum<VerbTargetFilter>(file, Member(field, "filter"), p.Filter));
    }

    private static string Lower<T>(T value)
        where T : struct, Enum
    {
        string name = value.ToString();
        return char.ToLowerInvariant(name[0]) + name.Substring(1);
    }

    private sealed class VerbsDto
    {
        [JsonPropertyName("verbs")] public VerbDto?[]? Verbs { get; set; }
    }

    private sealed class VerbDto
    {
        [JsonPropertyName("id")] public string? Id { get; set; }
        [JsonPropertyName("kind")] public string? Kind { get; set; }
        [JsonPropertyName("wave")] public string? Wave { get; set; }
        [JsonPropertyName("oncePer")] public string? OncePer { get; set; }
        [JsonPropertyName("trigger")] public string? Trigger { get; set; }
        [JsonPropertyName("modes")] public string?[]? Modes { get; set; }
        [JsonPropertyName("ownTurnOnly")] public bool? OwnTurnOnly { get; set; }
        [JsonPropertyName("strengthOnly")] public bool? StrengthOnly { get; set; }
        [JsonPropertyName("verbSourcedMove")] public bool? VerbSourcedMove { get; set; }
        [JsonPropertyName("previewHint")] public string? PreviewHint { get; set; }
        [JsonPropertyName("conditionsUsed")] public string?[]? ConditionsUsed { get; set; }
        [JsonPropertyName("sharesToppleCount")] public bool? SharesToppleCount { get; set; }
        [JsonPropertyName("effectKinds")] public string?[]? EffectKinds { get; set; }
        [JsonPropertyName("isReaction")] public bool? IsReaction { get; set; }
        [JsonPropertyName("policy")] public PolicyDto? Policy { get; set; }
        [JsonPropertyName("optional")] public bool? Optional { get; set; }
        [JsonPropertyName("srd")] public bool? Srd { get; set; }
        [JsonPropertyName("srdSource")] public string? SrdSource { get; set; }
        [JsonPropertyName("adapted")] public bool? Adapted { get; set; }
        [JsonPropertyName("hook")] public string? Hook { get; set; }
    }

    private sealed class PolicyDto
    {
        [JsonPropertyName("kind")] public string? Kind { get; set; }
        [JsonPropertyName("filter")] public string? Filter { get; set; }
    }
}
