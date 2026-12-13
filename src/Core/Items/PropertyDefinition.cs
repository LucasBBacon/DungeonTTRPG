using System;
using System.Collections.Immutable;
using System.Text.Json.Serialization;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Canonical;
using Dungeon.Core.Combat;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using static Dungeon.Core.Content.ContentJson;

namespace Dungeon.Core.Items;

/// <summary>The W 18 table a property belongs to (M1-16e-1 lead's call 2). Written lower camel in JSON.</summary>
public enum PropertyTable
{
    /// <summary><c>props.weapon_minor</c> (W 18.2), value 1.</summary>
    WeaponMinor,

    /// <summary><c>props.weapon_major</c> (W 18.3), value 2.</summary>
    WeaponMajor,

    /// <summary>A verb signature, <c>props.verb.&lt;verb&gt;</c> (W 18.4), value 1; the record names its verb.</summary>
    Verb,
}

/// <summary>
/// The buff-test tags of ITEMS 12.4 and W 18.2. Only <see cref="Type"/> (W 21.1 rule 11) and <see cref="Charge"/> (a
/// property without it is always on; lead's call 6) change an outcome.
/// </summary>
public enum PropertyTest
{
    /// <summary>Saves an action or a swap.</summary>
    Economy,

    /// <summary>A limited ability with uses; a property without this tag is always on.</summary>
    Charge,

    /// <summary>Changes what or where the weapon reaches.</summary>
    Targeting,

    /// <summary>Prevents something (a reaction, an opportunity attack).</summary>
    Prevent,

    /// <summary>Carries a rider.</summary>
    Rider,

    /// <summary>Changes the damage type.</summary>
    Type,

    /// <summary>Costs the wielder something.</summary>
    Cost,
}

/// <summary>How a type property changes the weapon's damage (lead's call 11).</summary>
public enum TypeChangeMode
{
    /// <summary>All the weapon's damage becomes the type (Converted).</summary>
    Whole,

    /// <summary>The largest die deals the type; on a launcher, the whole weapon die (Edge).</summary>
    LargestDie,
}

/// <summary>Long Haft's reach raise: reach + 1, at most <see cref="Cap"/>, or <see cref="CapMinReach2"/> on a <c>minReach</c> 2 weapon.</summary>
public sealed record ReachUp(int Cap, int CapMinReach2) : ICanonical
{
    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(2);
        w.Int32(0, Cap);
        w.Int32(1, CapMinReach2);
        w.EndRecord();
    }
}

/// <summary>Far-flight's range raise: the launcher range is at most <see cref="Cap"/>; the per-band amounts are in <c>bands</c>.</summary>
public sealed record RangeUp(int Cap) : ICanonical
{
    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(1);
        w.Int32(0, Cap);
        w.EndRecord();
    }
}

/// <summary>A type property's change: the mode and the named types, one per M1 record (lead's call 11).</summary>
public sealed record TypeChange(TypeChangeMode Mode, ImmutableArray<DamageType> DamageTypes) : ICanonical
{
    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(2);
        w.Enum(0, Mode);
        w.List(1, DamageTypes, (iw, t) => iw.Enum(0, t));
        w.EndRecord();
    }
}

/// <summary>
/// W 18.2's eligible column: the family tags of which the weapon's family must carry one (empty is any), melee weapons
/// only, and a verb the weapon must not have. Read by the item loader (Task 3).
/// </summary>
public sealed record PropertyEligibility(ImmutableArray<string> FamilyTags, bool Melee, string? NotVerb) : ICanonical
{
    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(3);
        w.List(0, FamilyTags, (iw, t) => iw.String(0, t));
        w.Bool(1, Melee);
        w.OptionalString(2, NotVerb);
        w.EndRecord();
    }
}

/// <summary>
/// One band's numbers: the launcher range bonus and the thrown range bonus (with <c>rangeUp</c>), and a pool's maximum
/// uses (with <c>pool</c>; M1-16e-3 lead's call 3).
/// </summary>
public sealed record PropertyBand(int? Range, int? Thrown, int? Uses = null) : ICanonical
{
    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(3);
        w.OptionalInt32(0, Range);
        w.OptionalInt32(1, Thrown);
        w.OptionalInt32(2, Uses);
        w.EndRecord();
    }
}

/// <summary>
/// A property's pool declaration (M1-16e-3 owner answer 28; lead's calls 3 and 4): when it refills, <see cref="RefillTag.Fight"/>
/// or <see cref="RefillTag.Rest"/> in M1, and its flat maximum <see cref="Uses"/>, or null when the maximum is given per
/// band (<see cref="PropertyBand.Uses"/>). The spent counts live on each item instance, never here.
/// </summary>
public sealed record PropertyPool(RefillTag Refill, int? Uses) : ICanonical
{
    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(2);
        w.Enum(0, Refill);
        w.OptionalInt32(1, Uses);
        w.EndRecord();
    }
}

/// <summary>
/// The ability a charge property grants its item (M1-16e-3 lead's call 18): an <c>onHit</c> ability record, offered only on
/// a reaction attack (<see cref="AttackRole"/> Opportunity or Receive) when <see cref="ReactionOnly"/> (verb signatures only).
/// </summary>
public sealed record PropertyGrant(string Ability, bool ReactionOnly) : ICanonical
{
    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(2);
        w.String(0, Ability);
        w.Bool(1, ReactionOnly);
        w.EndRecord();
    }
}

/// <summary>
/// A property reaction's automatic policy (M1-16e-4 lead's call 12; owner answer 30; AB 7.3: "each reaction's data names
/// its automatic policy"): the default a unit follows until it sets its own in <c>Unit.Reactions</c>, keyed by the
/// property id. Content gives <see cref="ReactionMode.Always"/>, <see cref="ReactionMode.Never"/> or, with a pool,
/// <see cref="ReactionMode.WhilePoolAtLeastHalf"/>; never <see cref="ReactionMode.AskMe"/> (a party unit's own setting)
/// nor <see cref="ReactionMode.IfItChangesOutcome"/> (a property reaction has no roll).
/// </summary>
public sealed record PropertyReaction(ReactionMode Policy) : ICanonical
{
    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(1);
        w.Enum(0, Policy);
        w.EndRecord();
    }
}

/// <summary>A property's band-scaled numbers, b1 / b2 / b3 (W 18.1: levels 0-4 / 5-8 / 9-12).</summary>
public sealed record PropertyBands(PropertyBand B1, PropertyBand B2, PropertyBand B3) : ICanonical
{
    /// <summary>The band <paramref name="band"/>, 0 to 2 (<c>Bands.Of</c>).</summary>
    public PropertyBand At(int band) => band switch
    {
        0 => B1,
        1 => B2,
        2 => B3,
        _ => throw new ArgumentOutOfRangeException(nameof(band), band, "A band is 0, 1 or 2."),
    };

    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(3);
        w.Record(0, B1);
        w.Record(1, B2);
        w.Record(2, B3);
        w.EndRecord();
    }
}

/// <summary>
/// One weapon property or verb signature (W 18.2-18.4; ITEMS 12.4; M1-16e-1 lead's call 3): what it adds, as
/// <see cref="EffectKinds"/> from W 20.1's closed list, its buff-test tags, its eligibility, and one typed descriptor per
/// behaviour, with band-scaled numbers under <see cref="Bands"/>. Its display name and text are the strings
/// <c>&lt;id&gt;.name</c> and <c>&lt;id&gt;.text</c>. Behaviour arrives with each property's step; the records are data
/// in Task 2. A charge property declares its <see cref="Pool"/> and the ability it <see cref="Grants"/> (M1-16e-3 owner
/// answer 28); the spent counts live on each item instance. A property reaction names its automatic policy in
/// <see cref="Reaction"/> (M1-16e-4 lead's call 12); a property without one is not a reaction, whatever its kinds.
/// </summary>
public sealed record PropertyDefinition(
    string File,
    string Id,
    PropertyTable Table,
    string? Verb,
    int Value,
    Wave Wave,
    ImmutableArray<PropertyTest> Test,
    ImmutableArray<EffectKind> EffectKinds,
    PropertyEligibility? Eligible,
    ReachUp? ReachUp,
    RangeUp? RangeUp,
    TypeChange? TypeChange,
    int? AimMaxMoved,
    int? LungeMinMoved,
    PropertyBands? Bands,
    int? PushSquares = null,
    int? ToppleMissBy = null,
    int? SkewerAllySkips = null,
    int? ParryPush = null,
    PropertyPool? Pool = null,
    PropertyGrant? Grants = null,
    PropertyReaction? Reaction = null) : ContentRecord(File, Id)
{
    /// <inheritdoc />
    public override void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(21);
        w.String(0, Id);
        w.Enum(1, Table);
        w.OptionalString(2, Verb);
        w.Int32(3, Value);
        w.Enum(4, Wave);
        w.List(5, Test, (iw, t) => iw.Enum(0, t));
        w.List(6, EffectKinds, (iw, e) => iw.Enum(0, e));
        w.OptionalRecord(7, Eligible);
        w.OptionalRecord(8, ReachUp);
        w.OptionalRecord(9, RangeUp);
        w.OptionalRecord(10, TypeChange);
        w.OptionalInt32(11, AimMaxMoved);
        w.OptionalInt32(12, LungeMinMoved);
        w.OptionalRecord(13, Bands);
        w.OptionalInt32(14, PushSquares);
        w.OptionalInt32(15, ToppleMissBy);
        w.OptionalInt32(16, SkewerAllySkips);
        w.OptionalInt32(17, ParryPush);
        w.OptionalRecord(18, Pool);
        w.OptionalRecord(19, Grants);
        w.OptionalRecord(20, Reaction);
        w.EndRecord();
    }
}

/// <summary>
/// The property records, <c>items/properties.json</c>: <c>{"properties": [...]}</c>, one <see cref="PropertyDefinition"/>
/// per record, ids starting <c>prop.</c>: <c>{id, table, verb?, value, wave, test, effectKinds, eligible? {familyTags?,
/// melee?, notVerb?}, reachUp? {cap, capMinReach2}, rangeUp? {cap}, typeChange? {mode, damageTypes}, aimMaxMoved?,
/// lungeMinMoved?, bands? {b1, b2, b3}, pushSquares?, toppleMissBy?, skewerAllySkips?, parryPush?, pool? {refill, uses?},
/// grants? {ability, reactionOnly?}, reaction? {policy}}</c>, each band <c>{range?, thrown?, uses?}</c>. Refused at
/// <c>$.properties[i].&lt;key&gt;</c>, in this order: an id without the <c>prop.</c> prefix; <c>table</c> missing, or
/// <c>verb</c> present other than exactly for <c>table: verb</c>; <c>value</c> missing or other than 1 (minor, verb) or
/// 2 (major); <c>wave</c> missing or unknown; <c>test</c> missing, empty or repeated; <c>effectKinds</c> missing, unknown
/// or repeated; each of <c>reachUp</c>, <c>rangeUp</c> and <c>typeChange</c> present without its effect kind (at the
/// descriptor) or its kind without the descriptor (at <c>effectKinds</c>); a cap below 1; <c>typeChange.damageTypes</c>
/// empty or repeated; <c>aimMaxMoved</c> other than on <c>verb: verb.aim</c>, <c>lungeMinMoved</c> other than on
/// <c>verb: verb.lunge</c>, either below 1; <c>pushSquares</c> other than on <c>verb: verb.push</c>,
/// <c>toppleMissBy</c> other than on <c>verb: verb.topple</c>, <c>skewerAllySkips</c> other than on
/// <c>verb: verb.skewer</c>, <c>parryPush</c> other than on <c>verb: verb.parry</c>, any of the four outside 1 to 3
/// (M1-16e-2 lead's call 13); <c>typeChange</c> without the <c>type</c> test tag; <c>pool.refill</c> missing or other
/// than <c>fight</c> or <c>rest</c>, or <c>fight</c> on a <c>weaponMajor</c> record (AB 6.2), and a flat
/// <c>pool.uses</c> below 1 (M1-16e-3 lead's call 4); <c>bands</c> present with neither <c>rangeUp</c> nor <c>pool</c>,
/// absent with <c>rangeUp</c>, missing a band, <c>range</c> or <c>thrown</c> without <c>rangeUp</c>, <c>uses</c> without a
/// <c>pool</c>, a band key below 1, or bands with different keys; a pool giving its <c>uses</c> both flat and in bands, or
/// neither; <c>grants</c> without a <c>pool</c>; <c>grants.reactionOnly</c> other than on <c>table: verb</c>;
/// <c>reaction</c> without the <c>reaction</c> effect kind, and <c>reaction.policy</c> missing, unknown,
/// <c>ifItChangesOutcome</c> (no roll), <c>askMe</c> (a party unit's own setting) or <c>whilePoolAtLeastHalf</c> without a
/// <c>pool</c> (M1-16e-4 lead's call 12; the kind without the descriptor loads, as Parrying's does); unknown
/// keys (strict JSON, so a to-hit, damage or AC bonus, <c>obvious</c> and <c>tags</c> are refused). <see cref="Resolve"/>
/// refuses a <c>verb</c> or <c>eligible.notVerb</c> naming no verb record, a record without its <c>&lt;id&gt;.name</c>
/// (field <c>name</c>) or <c>&lt;id&gt;.text</c> (field <c>line</c>) string in <c>strings/en.json</c>, and a
/// <c>grants.ability</c> naming no <c>onHit</c> ability record, or one with no effects, resolve or forced movement
/// (M1-16e-3 lead's call 18).
/// </summary>
public sealed class PropertiesKind : ContentKind
{
    /// <summary>The file name.</summary>
    public const string File = "items/properties.json";

    private const string Strings = "strings/en.json";

    /// <inheritdoc />
    public override string FileName => File;

    /// <inheritdoc />
    public override string ArrayName => "properties";

    /// <inheritdoc />
    public override bool IdsAreContentIds => true;

    /// <inheritdoc />
    public override ImmutableArray<ContentRecord> Read(ContentFile file)
    {
        var rows = Need(file, "$.properties", ContentJson.Read<PropertiesDto>(file).Properties);
        var result = ImmutableArray.CreateBuilder<ContentRecord>(rows.Length);
        for (int i = 0; i < rows.Length; i++)
        {
            string at = Item("$.properties", i);
            result.Add(ReadProperty(file, at, Need(file, at, rows[i])));
        }

        return result.MoveToImmutable();
    }

    /// <inheritdoc />
    public override void Resolve(ContentSet set)
    {
        var rows = set.RecordsIn(FileName);
        for (int i = 0; i < rows.Length; i++)
        {
            string at = Item("$.properties", i);
            var property = (PropertyDefinition)rows[i];
            NeedVerb(set, Member(at, "verb"), property.Verb);
            NeedVerb(set, Member(Member(at, "eligible"), "notVerb"), property.Eligible?.NotVerb);
            NeedString(set, Member(at, "id"), property.Id, ".name", StringField.Name);
            NeedString(set, Member(at, "id"), property.Id, ".text", StringField.Line);
            NeedGrant(set, Member(Member(at, "grants"), "ability"), property.Grants?.Ability);
        }
    }

    // M1-16e-3 lead's call 18; Critic N5: a granted ability is an onHit ability record that acts (effects, a resolve or
    // forced movement), so a grant can never be offered and do nothing.
    private void NeedGrant(ContentSet set, string at, string? ability)
    {
        if (ability is null)
        {
            return;
        }

        var record = set.Find<AbilityDefinition>(ability);
        if (record is null || record.Cost.Kind != CostKind.OnHit)
        {
            throw new ContentLoadException(FileName, at, $"\"{ability}\" names no onHit ability.");
        }

        if (record.Effects.IsDefaultOrEmpty && record.Resolve is null && record.ForcedMovement.IsEmpty)
        {
            throw new ContentLoadException(FileName, at, $"\"{ability}\" does nothing; a granted charge acts.");
        }
    }

    private void NeedVerb(ContentSet set, string at, string? verb)
    {
        if (verb is not null && set.Find<VerbDefinition>(verb) is null)
        {
            throw new ContentLoadException(FileName, at, $"\"{verb}\" names no verb.");
        }
    }

    private void NeedString(ContentSet set, string at, string id, string suffix, StringField field)
    {
        string key = id + suffix;
        var entry = set.Find<StringEntry>(key);
        if (entry is null || entry.Field != field)
        {
            throw new ContentLoadException(
                FileName, at, $"property \"{id}\" has no {field.ToString().ToLowerInvariant()} string \"{key}\" in {Strings}.");
        }
    }

    private static PropertyDefinition ReadProperty(ContentFile file, string at, PropertyDto p)
    {
        string id = ItemsKind.PrefixedId(file, Member(at, "id"), p.Id, "prop.");

        var table = ParseLowerEnum<PropertyTable>(file, Member(at, "table"), p.Table);
        string? verb = p.Verb is null ? null : Id(file, Member(at, "verb"), p.Verb).Value;
        if ((verb is not null) != (table == PropertyTable.Verb))
        {
            throw new ContentLoadException(
                file.Name,
                Member(at, "verb"),
                verb is null ? "a verb signature names its verb." : "only a verb signature (table verb) names a verb.");
        }

        int value = Need(file, Member(at, "value"), p.Value);
        int expected = table == PropertyTable.WeaponMajor ? 2 : 1;
        if (value != expected)
        {
            throw new ContentLoadException(
                file.Name, Member(at, "value"), $"a {Lower(table)} property has value {expected}, not {value}.");
        }

        string waveText = RuleString(file, Member(at, "wave"), p.Wave);
        var wave = Waves.TryParse(waveText, out var w)
            ? w
            : throw new ContentLoadException(file.Name, Member(at, "wave"), $"unknown wave \"{waveText}\".");

        var test = Tests(file, Member(at, "test"), p.Test);
        var effectKinds = EffectKinds(file, Member(at, "effectKinds"), p.EffectKinds);
        var eligible = p.Eligible is null ? null : Eligibility(file, Member(at, "eligible"), p.Eligible);

        // Each descriptor goes exactly with its kind.
        NeedKind(file, at, effectKinds, EffectKind.ReachUp, "reachUp", p.ReachUp is not null);
        var reachUp = p.ReachUp is null
            ? null
            : new ReachUp(
                AtLeast1(file, Member(Member(at, "reachUp"), "cap"), p.ReachUp.Cap),
                AtLeast1(file, Member(Member(at, "reachUp"), "capMinReach2"), p.ReachUp.CapMinReach2));

        NeedKind(file, at, effectKinds, EffectKind.RangeUp, "rangeUp", p.RangeUp is not null);
        var rangeUp = p.RangeUp is null ? null : new RangeUp(AtLeast1(file, Member(Member(at, "rangeUp"), "cap"), p.RangeUp.Cap));

        NeedKind(file, at, effectKinds, EffectKind.TypeChange, "typeChange", p.TypeChange is not null);
        var typeChange = p.TypeChange is null ? null : ReadTypeChange(file, Member(at, "typeChange"), p.TypeChange);

        int? aimMaxMoved = VerbNumber(file, Member(at, "aimMaxMoved"), p.AimMaxMoved, verb, VerbIds.Aim, int.MaxValue);
        int? lungeMinMoved = VerbNumber(file, Member(at, "lungeMinMoved"), p.LungeMinMoved, verb, VerbIds.Lunge, int.MaxValue);
        int? pushSquares = VerbNumber(file, Member(at, "pushSquares"), p.PushSquares, verb, VerbIds.Push, SignatureMax);
        int? toppleMissBy = VerbNumber(file, Member(at, "toppleMissBy"), p.ToppleMissBy, verb, VerbIds.Topple, SignatureMax);
        int? skewerAllySkips = VerbNumber(file, Member(at, "skewerAllySkips"), p.SkewerAllySkips, verb, TurnKeys.Skewer, SignatureMax);
        int? parryPush = VerbNumber(file, Member(at, "parryPush"), p.ParryPush, verb, VerbIds.Parry, SignatureMax);

        if (typeChange is not null && !test.Contains(PropertyTest.Type))
        {
            throw new ContentLoadException(file.Name, Member(at, "typeChange"), "a type change needs the type test tag.");
        }

        var pool = p.Pool is null ? null : ReadPool(file, Member(at, "pool"), p.Pool, table);
        var bands = ReadBands(file, Member(at, "bands"), p.Bands, rangeUp is not null, pool is not null);
        CheckUses(file, Member(at, "pool"), pool, bands);
        var grants = p.Grants is null ? null : ReadGrant(file, at, p.Grants, pool is not null, table);
        var reaction = p.Reaction is null ? null : ReadReaction(file, at, p.Reaction, effectKinds, pool is not null);

        return new PropertyDefinition(
            file.Name,
            id,
            table,
            verb,
            value,
            wave,
            test,
            effectKinds,
            eligible,
            reachUp,
            rangeUp,
            typeChange,
            aimMaxMoved,
            lungeMinMoved,
            bands,
            pushSquares,
            toppleMissBy,
            skewerAllySkips,
            parryPush,
            pool,
            grants,
            reaction);
    }

    // A descriptor without its kind fails at the descriptor; a kind without its descriptor at effectKinds.
    private static void NeedKind(
        ContentFile file, string at, ImmutableArray<EffectKind> kinds, EffectKind kind, string key, bool present)
    {
        bool declared = kinds.Contains(kind);
        if (present && !declared)
        {
            throw new ContentLoadException(file.Name, Member(at, key), $"\"{key}\" needs {key} in effectKinds.");
        }

        if (declared && !present)
        {
            throw new ContentLoadException(file.Name, Member(at, "effectKinds"), $"the effect kind {key} needs its \"{key}\" block.");
        }
    }

    private static int AtLeast1(ContentFile file, string field, int? value)
    {
        int v = Need(file, field, value);
        return v >= 1 ? v : throw new ContentLoadException(file.Name, field, $"{v} is below 1.");
    }

    // The bound of the four 16e-2 signature numbers (lead's call 13; Critic S8: an unbounded toppleMissBy would topple
    // on nearly every miss).
    private const int SignatureMax = 3;

    // Each number only on its verb's signature (aimMaxMoved on verb.aim, lungeMinMoved on verb.lunge, pushSquares on
    // verb.push, toppleMissBy on verb.topple, skewerAllySkips on verb.skewer, parryPush on verb.parry). With max
    // int.MaxValue the number is at least 1; otherwise it is 1 to max.
    private static int? VerbNumber(ContentFile file, string field, int? value, string? verb, string needed, int max)
    {
        if (value is null)
        {
            return null;
        }

        if (!string.Equals(verb, needed, StringComparison.Ordinal))
        {
            throw new ContentLoadException(file.Name, field, $"only a {needed} signature gives this number.");
        }

        if (max == int.MaxValue)
        {
            return AtLeast1(file, field, value);
        }

        int v = value.Value;
        return v >= 1 && v <= max ? v : throw new ContentLoadException(file.Name, field, $"{v} is not a number from 1 to {max}.");
    }

    // At least one tag, none repeated.
    private static ImmutableArray<PropertyTest> Tests(ContentFile file, string field, string?[]? items)
    {
        var array = Need(file, field, items);
        if (array.Length == 0)
        {
            throw new ContentLoadException(file.Name, field, "a property has at least one test tag.");
        }

        var result = ImmutableArray.CreateBuilder<PropertyTest>(array.Length);
        for (int j = 0; j < array.Length; j++)
        {
            var tag = ParseLowerEnum<PropertyTest>(file, Item(field, j), array[j]);
            if (result.Contains(tag))
            {
                throw new ContentLoadException(file.Name, Item(field, j), $"the test tag {Lower(tag)} appears twice.");
            }

            result.Add(tag);
        }

        return result.MoveToImmutable();
    }

    // Required, possibly empty (lead's call 5), none repeated.
    private static ImmutableArray<EffectKind> EffectKinds(ContentFile file, string field, string?[]? items)
    {
        var array = Need(file, field, items);
        var result = ImmutableArray.CreateBuilder<EffectKind>(array.Length);
        for (int j = 0; j < array.Length; j++)
        {
            var kind = ParseLowerEnum<EffectKind>(file, Item(field, j), array[j]);
            if (result.Contains(kind))
            {
                throw new ContentLoadException(file.Name, Item(field, j), $"the effect kind {Lower(kind)} appears twice.");
            }

            result.Add(kind);
        }

        return result.MoveToImmutable();
    }

    private static PropertyEligibility Eligibility(ContentFile file, string field, EligibleDto e) =>
        new(
            ItemsKind.Tags(file, Member(field, "familyTags"), e.FamilyTags),
            e.Melee ?? false,
            e.NotVerb is null ? null : Id(file, Member(field, "notVerb"), e.NotVerb).Value);

    private static TypeChange ReadTypeChange(ContentFile file, string field, TypeChangeDto t)
    {
        var mode = ParseLowerEnum<TypeChangeMode>(file, Member(field, "mode"), t.Mode);
        string typesField = Member(field, "damageTypes");
        var array = Need(file, typesField, t.DamageTypes);
        if (array.Length == 0)
        {
            throw new ContentLoadException(file.Name, typesField, "a type change names at least one damage type.");
        }

        var types = ImmutableArray.CreateBuilder<DamageType>(array.Length);
        for (int j = 0; j < array.Length; j++)
        {
            var type = ParseLowerEnum<DamageType>(file, Item(typesField, j), array[j]);
            if (types.Contains(type))
            {
                throw new ContentLoadException(file.Name, Item(typesField, j), $"the damage type {Lower(type)} appears twice.");
            }

            types.Add(type);
        }

        return new TypeChange(mode, types.MoveToImmutable());
    }

    // M1-16e-3 lead's call 4: the refill is fight or rest (camp and never wait for a record that needs them); no major
    // power is per-fight (AB 6.2); a flat uses is at least 1. Whether uses is given at all is CheckUses's, once the bands
    // are read.
    private static PropertyPool ReadPool(ContentFile file, string field, PoolDto pool, PropertyTable table)
    {
        string refillField = Member(field, "refill");
        var refill = pool.Refill switch
        {
            "fight" => RefillTag.Fight,
            "rest" => RefillTag.Rest,
            _ => throw new ContentLoadException(file.Name, refillField, "M1 pools refill at `fight` or `rest`."),
        };

        if (refill == RefillTag.Fight && table == PropertyTable.WeaponMajor)
        {
            throw new ContentLoadException(file.Name, refillField, "a weaponMajor property has no fight pool: no major power is per-fight (AB 6.2).");
        }

        int? uses = pool.Uses is null ? null : AtLeast1(file, Member(field, "uses"), pool.Uses);
        return new PropertyPool(refill, uses);
    }

    // A pool gives its maximum uses flat or in bands, exactly one of the two.
    private static void CheckUses(ContentFile file, string field, PropertyPool? pool, PropertyBands? bands)
    {
        if (pool is null)
        {
            return;
        }

        bool banded = bands?.B1.Uses is not null;
        if (pool.Uses is not null && banded)
        {
            throw new ContentLoadException(file.Name, Member(field, "uses"), "a pool gives its uses flat or in bands, not both.");
        }

        if (pool.Uses is null && !banded)
        {
            throw new ContentLoadException(file.Name, Member(field, "uses"), "a pool gives its uses, flat or in bands.");
        }
    }

    // A grant needs a pool; reactionOnly only on a verb signature (the reaction attacks are Opportunity and Receive).
    // Whether the ability exists, is onHit and acts is Resolve's.
    private static PropertyGrant ReadGrant(ContentFile file, string at, GrantDto grant, bool withPool, PropertyTable table)
    {
        string field = Member(at, "grants");
        if (!withPool)
        {
            throw new ContentLoadException(file.Name, field, "a property grants an ability only with a pool.");
        }

        if (grant.ReactionOnly is not null && table != PropertyTable.Verb)
        {
            throw new ContentLoadException(file.Name, Member(field, "reactionOnly"), "only a verb signature (table verb) gives reactionOnly.");
        }

        string ability = Id(file, Member(field, "ability"), grant.Ability).Value;
        return new PropertyGrant(ability, grant.ReactionOnly ?? false);
    }

    // M1-16e-4 lead's call 12: a reaction policy needs the reaction kind (the kind alone loads: Parrying's), and names an
    // automatic policy a property reaction can follow, as the verb loader refuses data policies a holder cannot follow.
    private static PropertyReaction ReadReaction(
        ContentFile file, string at, ReactionDto reaction, ImmutableArray<EffectKind> kinds, bool withPool)
    {
        string field = Member(at, "reaction");
        if (!kinds.Contains(EffectKind.Reaction))
        {
            throw new ContentLoadException(file.Name, field, "a reaction policy needs the reaction effect kind.");
        }

        string policyField = Member(field, "policy");
        var policy = ParseLowerEnum<ReactionMode>(file, policyField, reaction.Policy);
        string? refusal = policy switch
        {
            ReactionMode.IfItChangesOutcome => "a property reaction has no roll.",
            ReactionMode.AskMe => "a property's data policy is automatic; askMe is a party unit's own setting.",
            ReactionMode.WhilePoolAtLeastHalf when !withPool => "a property with no pool, so whilePoolAtLeastHalf could never fire.",
            _ => null,
        };

        return refusal is null ? new PropertyReaction(policy) : throw new ContentLoadException(file.Name, policyField, refusal);
    }

    // With rangeUp or a pool (a rangeUp property must give them): all three bands, range and thrown only with rangeUp,
    // uses only with a pool, each key at least 1, every band with b1's keys.
    private static PropertyBands? ReadBands(ContentFile file, string field, BandsDto? b, bool withRangeUp, bool withPool)
    {
        if (b is null && withRangeUp)
        {
            throw new ContentLoadException(file.Name, field, "a rangeUp property gives its bands.");
        }

        if (b is not null && !withRangeUp && !withPool)
        {
            throw new ContentLoadException(file.Name, field, "bands are given only with rangeUp or a pool.");
        }

        if (b is null)
        {
            return null;
        }

        var b1 = ReadBand(file, Member(field, "b1"), b.B1, withRangeUp, withPool);
        var b2 = ReadBand(file, Member(field, "b2"), b.B2, withRangeUp, withPool);
        var b3 = ReadBand(file, Member(field, "b3"), b.B3, withRangeUp, withPool);
        SameKeys(file, Member(field, "b2"), b1, b2);
        SameKeys(file, Member(field, "b3"), b1, b3);
        return new PropertyBands(b1, b2, b3);
    }

    private static PropertyBand ReadBand(ContentFile file, string field, BandDto? b, bool withRangeUp, bool withPool)
    {
        var band = Need(file, field, b);
        return new PropertyBand(
            BandKey(file, Member(field, "range"), band.Range, withRangeUp, "rangeUp"),
            BandKey(file, Member(field, "thrown"), band.Thrown, withRangeUp, "rangeUp"),
            BandKey(file, Member(field, "uses"), band.Uses, withPool, "a pool"));
    }

    private static int? BandKey(ContentFile file, string field, int? value, bool allowed, string with)
    {
        if (value is null)
        {
            return null;
        }

        return allowed
            ? AtLeast1(file, field, value)
            : throw new ContentLoadException(file.Name, field, $"this band key is given only with {with}.");
    }

    private static void SameKeys(ContentFile file, string field, PropertyBand b1, PropertyBand other)
    {
        if ((b1.Range is null) != (other.Range is null)
            || (b1.Thrown is null) != (other.Thrown is null)
            || (b1.Uses is null) != (other.Uses is null))
        {
            throw new ContentLoadException(file.Name, field, "every band gives the same keys as b1.");
        }
    }

    private static string Lower<T>(T value)
        where T : struct, Enum
    {
        string name = value.ToString();
        return char.ToLowerInvariant(name[0]) + name.Substring(1);
    }

    private sealed class PropertiesDto
    {
        [JsonPropertyName("properties")] public PropertyDto?[]? Properties { get; set; }
    }

    private sealed class PropertyDto
    {
        [JsonPropertyName("id")] public string? Id { get; set; }
        [JsonPropertyName("table")] public string? Table { get; set; }
        [JsonPropertyName("verb")] public string? Verb { get; set; }
        [JsonPropertyName("value")] public int? Value { get; set; }
        [JsonPropertyName("wave")] public string? Wave { get; set; }
        [JsonPropertyName("test")] public string?[]? Test { get; set; }
        [JsonPropertyName("effectKinds")] public string?[]? EffectKinds { get; set; }
        [JsonPropertyName("eligible")] public EligibleDto? Eligible { get; set; }
        [JsonPropertyName("reachUp")] public ReachUpDto? ReachUp { get; set; }
        [JsonPropertyName("rangeUp")] public RangeUpDto? RangeUp { get; set; }
        [JsonPropertyName("typeChange")] public TypeChangeDto? TypeChange { get; set; }
        [JsonPropertyName("aimMaxMoved")] public int? AimMaxMoved { get; set; }
        [JsonPropertyName("lungeMinMoved")] public int? LungeMinMoved { get; set; }
        [JsonPropertyName("bands")] public BandsDto? Bands { get; set; }
        [JsonPropertyName("pushSquares")] public int? PushSquares { get; set; }
        [JsonPropertyName("toppleMissBy")] public int? ToppleMissBy { get; set; }
        [JsonPropertyName("skewerAllySkips")] public int? SkewerAllySkips { get; set; }
        [JsonPropertyName("parryPush")] public int? ParryPush { get; set; }
        [JsonPropertyName("pool")] public PoolDto? Pool { get; set; }
        [JsonPropertyName("grants")] public GrantDto? Grants { get; set; }
        [JsonPropertyName("reaction")] public ReactionDto? Reaction { get; set; }
    }

    private sealed class ReactionDto
    {
        [JsonPropertyName("policy")] public string? Policy { get; set; }
    }

    private sealed class PoolDto
    {
        [JsonPropertyName("refill")] public string? Refill { get; set; }
        [JsonPropertyName("uses")] public int? Uses { get; set; }
    }

    private sealed class GrantDto
    {
        [JsonPropertyName("ability")] public string? Ability { get; set; }
        [JsonPropertyName("reactionOnly")] public bool? ReactionOnly { get; set; }
    }

    private sealed class EligibleDto
    {
        [JsonPropertyName("familyTags")] public string?[]? FamilyTags { get; set; }
        [JsonPropertyName("melee")] public bool? Melee { get; set; }
        [JsonPropertyName("notVerb")] public string? NotVerb { get; set; }
    }

    private sealed class ReachUpDto
    {
        [JsonPropertyName("cap")] public int? Cap { get; set; }
        [JsonPropertyName("capMinReach2")] public int? CapMinReach2 { get; set; }
    }

    private sealed class RangeUpDto
    {
        [JsonPropertyName("cap")] public int? Cap { get; set; }
    }

    private sealed class TypeChangeDto
    {
        [JsonPropertyName("mode")] public string? Mode { get; set; }
        [JsonPropertyName("damageTypes")] public string?[]? DamageTypes { get; set; }
    }

    private sealed class BandsDto
    {
        [JsonPropertyName("b1")] public BandDto? B1 { get; set; }
        [JsonPropertyName("b2")] public BandDto? B2 { get; set; }
        [JsonPropertyName("b3")] public BandDto? B3 { get; set; }
    }

    private sealed class BandDto
    {
        [JsonPropertyName("range")] public int? Range { get; set; }
        [JsonPropertyName("thrown")] public int? Thrown { get; set; }
        [JsonPropertyName("uses")] public int? Uses { get; set; }
    }
}
