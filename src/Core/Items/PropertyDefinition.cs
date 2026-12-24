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

/// <summary>
/// The W 18 or AR 14 table a property belongs to (M1-16e-1 lead's call 2; M1-17d-1 lead's call 1, the gear tables
/// appended). Written lower camel in JSON.
/// </summary>
public enum PropertyTable
{
    /// <summary><c>props.weapon_minor</c> (W 18.2), value 1.</summary>
    WeaponMinor,

    /// <summary><c>props.weapon_major</c> (W 18.3), value 2.</summary>
    WeaponMajor,

    /// <summary>A verb signature, <c>props.verb.&lt;verb&gt;</c> (W 18.4), value 1; the record names its verb.</summary>
    Verb,

    /// <summary><c>props.armour_minor</c> (AR 14.2), value 1.</summary>
    ArmourMinor,

    /// <summary><c>props.armour_major</c> (AR 14.3), value 2.</summary>
    ArmourMajor,

    /// <summary>An armour-verb signature, <c>props.averb.&lt;verb&gt;</c> (AR 14.4), value 1; the record names its armour verb.</summary>
    Averb,

    /// <summary><c>props.shield_minor</c> (AR 14.5), value 1.</summary>
    ShieldMinor,
}

/// <summary>
/// A property's limited window (AR 8.1 rule 5; M1-17d-1 owner answer Q-W, lead's call 17). A property with a window is
/// not always on. Written lower camel in JSON.
/// </summary>
public enum PropertyWindow
{
    /// <summary>Open from the start of a fight (Forewarned; <c>fightStart</c>).</summary>
    FightStart,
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

/// <summary>An element-proof property's resistance (AR 14.3; M1-17d-1 lead's call 3): the one damage type it resists.</summary>
public sealed record PropertyResist(DamageType DamageType) : ICanonical
{
    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(1);
        w.Enum(0, DamageType);
        w.EndRecord();
    }
}

/// <summary>
/// The eligible column (W 18.2; AR 14.2-14.5; M1-17d-1 lead's call 1): for a weapon-table property, the family tags of
/// which the weapon's family must carry one (empty is any), melee weapons only, a verb the weapon must not have, and
/// <see cref="Shields"/>, true when a shield may also hold it (Quickdraw, AR-50); for an armour-table property, the armour
/// categories it may sit on (empty is any) and the armour families it may not; for a shield property, the shield kinds
/// (empty is any); and on any table, the properties it never shares an item with (<see cref="NotWith"/>). Read by the
/// item loader. A default list reads as empty.
/// </summary>
public sealed record PropertyEligibility(
    ImmutableArray<string> FamilyTags,
    bool Melee,
    string? NotVerb,
    ImmutableArray<ArmourCategory> ArmourCategories,
    ImmutableArray<string> NotFamilies,
    ImmutableArray<ShieldKind> ShieldKinds,
    ImmutableArray<string> NotWith,
    bool Shields) : ICanonical
{
    /// <summary>The family tags of which the weapon's family must carry one; empty is any.</summary>
    public ImmutableArray<string> FamilyTags { get; init; } = FamilyTags.IsDefault ? ImmutableArray<string>.Empty : FamilyTags;

    /// <summary>The armour categories the property may sit on; empty is any.</summary>
    public ImmutableArray<ArmourCategory> ArmourCategories { get; init; } =
        ArmourCategories.IsDefault ? ImmutableArray<ArmourCategory>.Empty : ArmourCategories;

    /// <summary>The armour families the property may not sit on.</summary>
    public ImmutableArray<string> NotFamilies { get; init; } = NotFamilies.IsDefault ? ImmutableArray<string>.Empty : NotFamilies;

    /// <summary>The shield kinds the property may sit on; empty is any.</summary>
    public ImmutableArray<ShieldKind> ShieldKinds { get; init; } = ShieldKinds.IsDefault ? ImmutableArray<ShieldKind>.Empty : ShieldKinds;

    /// <summary>The properties this one never shares an item with, in either order.</summary>
    public ImmutableArray<string> NotWith { get; init; } = NotWith.IsDefault ? ImmutableArray<string>.Empty : NotWith;

    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(8);
        w.List(0, FamilyTags, (iw, t) => iw.String(0, t));
        w.Bool(1, Melee);
        w.OptionalString(2, NotVerb);
        w.List(3, ArmourCategories, (iw, c) => iw.Enum(0, c));
        w.List(4, NotFamilies, (iw, f) => iw.String(0, f));
        w.List(5, ShieldKinds, (iw, k) => iw.Enum(0, k));
        w.List(6, NotWith, (iw, p) => iw.String(0, p));
        w.Bool(7, Shields);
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
/// The ability a charge property grants its item (M1-16e-3 lead's call 18): on a weapon table or <c>averb</c>, an
/// <c>onHit</c> ability record, offered only on a reaction attack (<see cref="AttackRole"/> Opportunity or Receive) when
/// <see cref="ReactionOnly"/> (verb signatures only); on a gear table (<c>armourMinor</c>, <c>armourMajor</c>,
/// <c>shieldMinor</c>), a self ability used on its own and paid from the item's pool (M1-17f-1 lead's call 5).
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
/// The property hook ids (M1-17d-1 lead's call 2), as <see cref="ArmourVerbHooks"/>: a build-wave gear property names one
/// of these, and its live PR binds it. A hook id is a declared binding label, bound by id or by descriptor (Adamant's by id since
/// M1-17g-2, <c>PropertyRules.AdamantId</c> in <c>Armour.CritDowngraders</c>; M1-17g-1 lead's call 11, <c>GearHookBindingTests</c>). The six element-proof records share <c>hook.prop.proof</c>, which reads
/// <see cref="PropertyDefinition.Resist"/>.
/// </summary>
internal static class PropertyHooks
{
    /// <summary>The known hook ids, ordinal-sorted.</summary>
    internal static ImmutableArray<string> Known { get; } =
    [
        "hook.prop.adamant",
        "hook.prop.double_ring",
        "hook.prop.fitted",
        "hook.prop.forewarned",
        "hook.prop.ghost_step",
        "hook.prop.hailguard",
        "hook.prop.low_stance",
        "hook.prop.muffled",
        "hook.prop.proof",
        "hook.prop.raise",
        "hook.prop.shadowed",
        "hook.prop.spiked_boss",
        "hook.prop.unbowed",
    ];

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
/// One weapon property or verb signature (W 18.2-18.4; ITEMS 12.4; M1-16e-1 lead's call 3): what it adds, as
/// <see cref="EffectKinds"/> from W 20.1's closed list, its buff-test tags, its eligibility, and one typed descriptor per
/// behaviour, with band-scaled numbers under <see cref="Bands"/>. Its display name and text are the strings
/// <c>&lt;id&gt;.name</c> and <c>&lt;id&gt;.text</c>. Behaviour arrives with each property's step; the records are data
/// in Task 2. A charge property declares its <see cref="Pool"/> and the ability it <see cref="Grants"/> (M1-16e-3 owner
/// answer 28); the spent counts live on each item instance. A property reaction names its automatic policy in
/// <see cref="Reaction"/> (M1-16e-4 lead's call 12); a property without one is not a reaction, whatever its kinds. From
/// M1-17d-1 a record may sit on a gear table (AR 14.2-14.5): a build-wave gear record names its <see cref="Hook"/>
/// (lead's call 2); any record may list the tags it <see cref="Negates"/> (AR 8.1 rule 10); a gear prevent property may
/// open in a <see cref="Window"/> (AR 8.1 rule 5); an element-proof record names the type it resists in
/// <see cref="Resist"/> (AR 14.3); and it carries the SRD flags <see cref="Srd"/>, <see cref="SrdSource"/> and
/// <see cref="Adapted"/> (AR 15; lead's call 13). From M1-17f-2 a gear property with a pool may carry an automatic
/// <see cref="Policy"/> (AR 14.5 Hailguard; lead's call 14), read by <c>Reactions.Mode</c>, <c>CheckSetting</c> and
/// <c>Filtered</c>.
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
    PropertyReaction? Reaction = null,
    string? Hook = null,
    ImmutableArray<string> Negates = default,
    PropertyWindow? Window = null,
    PropertyResist? Resist = null,
    bool Srd = false,
    string? SrdSource = null,
    bool Adapted = false,
    VerbPolicy? Policy = null) : ContentRecord(File, Id)
{
    /// <summary>The free tags the property negates (AR 8.1 rule 10), in listed order; a default array reads as empty.</summary>
    public ImmutableArray<string> Negates { get; init; } = Negates.IsDefault ? ImmutableArray<string>.Empty : Negates;

    /// <inheritdoc />
    public override void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(29);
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
        w.OptionalString(21, Hook);
        w.List(22, Negates, (iw, n) => iw.String(0, n));
        w.OptionalString(23, Window?.ToString());
        w.OptionalRecord(24, Resist);
        w.Bool(25, Srd);
        w.OptionalString(26, SrdSource);
        w.Bool(27, Adapted);
        w.OptionalRecord(28, Policy);
        w.EndRecord();
    }
}

/// <summary>
/// The property records, <c>items/properties.json</c>: <c>{"properties": [...]}</c>, one <see cref="PropertyDefinition"/>
/// per record, ids starting <c>prop.</c>: <c>{id, table, verb?, value, wave, test, effectKinds, eligible? {familyTags?,
/// melee?, notVerb?, shields?, armourCategories?, notFamilies?, shieldKinds?, notWith?}, reachUp? {cap, capMinReach2},
/// rangeUp? {cap}, typeChange? {mode, damageTypes}, aimMaxMoved?, lungeMinMoved?, bands? {b1, b2, b3}, pushSquares?,
/// toppleMissBy?, skewerAllySkips?, parryPush?, pool? {refill, uses?}, grants? {ability, reactionOnly?}, reaction?
/// {policy}, negates?, window?, resist? {damageType}, srd?, srdSource?, adapted?, hook?}</c>, each band <c>{range?,
/// thrown?, uses?}</c>. <c>table</c> is <c>weaponMinor</c>, <c>weaponMajor</c>, <c>verb</c> or, from M1-17d-1, a gear
/// table: <c>armourMinor</c>, <c>armourMajor</c>, <c>averb</c> or <c>shieldMinor</c>. Refused at
/// <c>$.properties[i].&lt;key&gt;</c>, in this order: an id without the <c>prop.</c> prefix; <c>table</c> missing, or
/// <c>verb</c> present other than exactly for <c>table: verb</c> or <c>averb</c>; <c>value</c> missing or other than 2
/// (<c>weaponMajor</c>, <c>armourMajor</c>) or 1 (every other table); <c>wave</c> missing or unknown; <c>test</c> missing,
/// empty or repeated; <c>effectKinds</c> missing, unknown or repeated; an <c>eligible</c> key on the wrong tables
/// (<c>familyTags</c>, <c>melee</c> and <c>notVerb</c> on the weapon tables, <c>shields</c> on <c>weaponMinor</c> and
/// <c>weaponMajor</c> and never beside the three weapon keys, <c>armourCategories</c> and <c>notFamilies</c> on the armour
/// tables, <c>shieldKinds</c> on <c>shieldMinor</c>, <c>notWith</c> on any), an unknown armour category or shield kind
/// (so <c>tower</c> is refused), or a repeat in any of its lists; each of <c>reachUp</c>, <c>rangeUp</c> and <c>typeChange</c> present without its effect kind (at the
/// descriptor) or its kind without the descriptor (at <c>effectKinds</c>); a cap below 1; <c>typeChange.damageTypes</c>
/// empty or repeated; <c>aimMaxMoved</c> other than on <c>verb: verb.aim</c>, <c>lungeMinMoved</c> other than on
/// <c>verb: verb.lunge</c>, either below 1; <c>pushSquares</c> other than on <c>verb: verb.push</c>,
/// <c>toppleMissBy</c> other than on <c>verb: verb.topple</c>, <c>skewerAllySkips</c> other than on
/// <c>verb: verb.skewer</c>, <c>parryPush</c> other than on <c>verb: verb.parry</c>, any of the four outside 1 to 3
/// (M1-16e-2 lead's call 13); <c>typeChange</c> without the <c>type</c> test tag; <c>pool.refill</c> missing or other
/// than <c>fight</c> or <c>rest</c>, or <c>fight</c> on a <c>weaponMajor</c> or <c>armourMajor</c> record (AB 6.2), and a flat
/// <c>pool.uses</c> below 1 (M1-16e-3 lead's call 4); <c>bands</c> present with neither <c>rangeUp</c> nor <c>pool</c>,
/// absent with <c>rangeUp</c>, missing a band, <c>range</c> or <c>thrown</c> without <c>rangeUp</c>, <c>uses</c> without a
/// <c>pool</c>, a band key below 1, or bands with different keys; a pool giving its <c>uses</c> both flat and in bands, or
/// neither; <c>grants</c> without a <c>pool</c>; <c>grants.reactionOnly</c> other than on <c>table: verb</c>;
/// <c>reaction</c> without the <c>reaction</c> effect kind, and <c>reaction.policy</c> missing, unknown,
/// <c>ifItChangesOutcome</c> (no roll), <c>askMe</c> (a party unit's own setting) or <c>whilePoolAtLeastHalf</c> without a
/// <c>pool</c> (M1-16e-4 lead's call 12; the kind without the descriptor loads, as Parrying's does); a repeated
/// <c>negates</c> tag; a <c>window</c> unknown, on a weapon table (W 18.1) or without the <c>prevent</c> tag (AR 8.1
/// rule 5); <c>resist</c> without the <c>resistance</c> kind or the kind without it, <c>resist</c> on any table but
/// <c>armourMajor</c>, or a <c>resist.damageType</c> other than fire, cold, lightning, acid, radiant or necrotic (AR 14.3);
/// and last <c>hook</c>: any hook on a weapon table (W 20.1), a hook on a gear record of a later wave, none on a
/// build-wave gear record, or one not in <see cref="PropertyHooks.Known"/> (M1-17d-1 lead's call 2). <c>srd</c>,
/// <c>srdSource</c> and <c>adapted</c> are read as on families and refused nowhere (lead's call 13); unknown
/// keys (strict JSON, so a to-hit, damage or AC bonus, <c>obvious</c> and <c>tags</c> are refused). <see cref="Resolve"/>
/// refuses a <c>verb</c> or <c>eligible.notVerb</c> naming no verb record (on <c>averb</c>, a <c>verb</c> naming no
/// armour verb), an <c>eligible.notFamilies</c> entry naming no armour family, an <c>eligible.notWith</c> entry naming no
/// property, a record without its <c>&lt;id&gt;.name</c>
/// (field <c>name</c>) or <c>&lt;id&gt;.text</c> (field <c>line</c>) string in <c>strings/en.json</c>, and a
/// <c>grants.ability</c> that does not fit its table (M1-16e-3 lead's call 18; M1-17f-1 lead's call 5): on a weapon
/// table or <c>averb</c>, one naming no <c>onHit</c> ability record, one with damage parts (until M1-20d), or one with
/// no effects, resolve or forced movement; on a gear table (<c>armourMinor</c>, <c>armourMajor</c>, <c>shieldMinor</c>), one naming no self ability (missing,
/// <c>onHit</c>, a reaction by cost or kind, or a target shape other than <c>self</c>), one with a <c>heal</c> block (until
/// M1-20b), or one with no effects, resolve, forced movement or hook.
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
            if (property.Table == PropertyTable.Averb)
            {
                NeedArmourVerb(set, Member(at, "verb"), property.Verb);
            }
            else
            {
                NeedVerb(set, Member(at, "verb"), property.Verb);
            }

            string eligibleAt = Member(at, "eligible");
            NeedVerb(set, Member(eligibleAt, "notVerb"), property.Eligible?.NotVerb);
            NeedArmourFamilies(set, Member(eligibleAt, "notFamilies"), property.Eligible?.NotFamilies ?? ImmutableArray<string>.Empty);
            NeedProperties(set, Member(eligibleAt, "notWith"), property.Eligible?.NotWith ?? ImmutableArray<string>.Empty);
            NeedString(set, Member(at, "id"), property.Id, ".name", StringField.Name);
            NeedString(set, Member(at, "id"), property.Id, ".text", StringField.Line);
            NeedGrant(set, Member(Member(at, "grants"), "ability"), property.Table, property.Grants?.Ability);
        }
    }

    // M1-16e-3 lead's call 18; Critic N5: a weapon-table (or averb) grant is an onHit ability record that acts (effects, a
    // resolve or forced movement), so a grant can never be offered and do nothing. Until M1-20d it has no damage parts: no
    // taken charge deals them, so the charge would be paid and its damage dropped (M1-20a-1). M1-17f-1 lead's
    // call 5 (B1): a gear-table grant is a self ability used on its own (never onHit, never a reaction), and it acts:
    // effects, a resolve, forced movement or a hook. Until M1-20b it has no heal block: no use reads one, so the heal would be
    // dropped (M1-20a-1).
    private void NeedGrant(ContentSet set, string at, PropertyTable table, string? ability)
    {
        if (ability is null)
        {
            return;
        }

        var record = set.Find<AbilityDefinition>(ability);
        if (table is PropertyTable.ArmourMinor or PropertyTable.ArmourMajor or PropertyTable.ShieldMinor)
        {
            if (record is null || record.Cost.Kind is CostKind.OnHit or CostKind.Reaction || record.Kind == AbilityKind.Reaction
                || record.Target?.Shape != TargetShape.Self)
            {
                throw new ContentLoadException(FileName, at, $"\"{ability}\" names no self ability; a gear grant is used on its own.");
            }

            if (record.Heal is not null)
            {
                throw new ContentLoadException(FileName, at, $"\"{ability}\" has a heal block; a gear grant heals nothing until M1-20b.");
            }

            if (record.Effects.IsDefaultOrEmpty && record.Resolve is null && record.ForcedMovement.IsEmpty && record.Hook == ActionHook.None)
            {
                throw new ContentLoadException(FileName, at, $"\"{ability}\" does nothing; a granted charge acts.");
            }

            return;
        }

        if (record is null || record.Cost.Kind != CostKind.OnHit)
        {
            throw new ContentLoadException(FileName, at, $"\"{ability}\" names no onHit ability.");
        }

        if (!record.Damage.IsDefaultOrEmpty)
        {
            throw new ContentLoadException(FileName, at, $"\"{ability}\" has damage parts; a granted charge deals none until M1-20d.");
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

    private void NeedArmourVerb(ContentSet set, string at, string? verb)
    {
        if (verb is not null && set.Find<ArmourVerbDefinition>(verb) is null)
        {
            throw new ContentLoadException(FileName, at, $"\"{verb}\" names no armour verb.");
        }
    }

    // M1-17d-1: eligible.notFamilies names armour families.
    private void NeedArmourFamilies(ContentSet set, string field, ImmutableArray<string> families)
    {
        for (int j = 0; j < families.Length; j++)
        {
            var family = set.Find<FamilyDefinition>(families[j]);
            if (family is null || family.Category != ItemCategory.Armour)
            {
                throw new ContentLoadException(FileName, Item(field, j), $"\"{families[j]}\" names no armour family.");
            }
        }
    }

    // M1-17d-1: eligible.notWith names property records.
    private void NeedProperties(ContentSet set, string field, ImmutableArray<string> properties)
    {
        for (int j = 0; j < properties.Length; j++)
        {
            if (set.Find<PropertyDefinition>(properties[j]) is null)
            {
                throw new ContentLoadException(FileName, Item(field, j), $"\"{properties[j]}\" names no property.");
            }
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
        if ((verb is not null) != (table is PropertyTable.Verb or PropertyTable.Averb))
        {
            throw new ContentLoadException(
                file.Name,
                Member(at, "verb"),
                verb is null ? "a verb signature names its verb." : "only a verb signature (table verb or averb) names a verb.");
        }

        int value = Need(file, Member(at, "value"), p.Value);
        int expected = IsMajor(table) ? 2 : 1;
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
        if (effectKinds.Contains(EffectKind.ChargedAc) && table != PropertyTable.ShieldMinor)
        {
            // M1-17f-1 lead's call 9: Raise's kind, on a shield property only.
            throw new ContentLoadException(
                file.Name,
                Member(at, "effectKinds"),
                "chargedAc is a shield charge; only a shieldMinor record declares it (AR 17.1 rule 10).");
        }

        var eligible = p.Eligible is null ? null : Eligibility(file, Member(at, "eligible"), p.Eligible, table);

        // Each descriptor goes exactly with its kind.
        NeedKind(file, at, effectKinds, EffectKind.ReachUp, p.ReachUp is not null);
        var reachUp = p.ReachUp is null
            ? null
            : new ReachUp(
                AtLeast1(file, Member(Member(at, "reachUp"), "cap"), p.ReachUp.Cap),
                AtLeast1(file, Member(Member(at, "reachUp"), "capMinReach2"), p.ReachUp.CapMinReach2));

        NeedKind(file, at, effectKinds, EffectKind.RangeUp, p.RangeUp is not null);
        var rangeUp = p.RangeUp is null ? null : new RangeUp(AtLeast1(file, Member(Member(at, "rangeUp"), "cap"), p.RangeUp.Cap));

        NeedKind(file, at, effectKinds, EffectKind.TypeChange, p.TypeChange is not null);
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
        var policy = p.Policy is null ? null : ReadPolicy(file, at, p.Policy, table, pool is not null, reaction is not null);

        // M1-17d-1: negates, the fight-start window, the resist descriptor and the SRD flags (lead's calls 3, 13, 17).
        string negatesField = Member(at, "negates");
        var negates = p.Negates is null ? ImmutableArray<string>.Empty : RuleStrings(file, negatesField, p.Negates);
        Distinct(file, negatesField, negates, n => n);

        var window = p.Window is null ? (PropertyWindow?)null : ReadWindow(file, Member(at, "window"), p.Window, table, test);

        NeedKind(file, at, effectKinds, EffectKind.Resistance, p.Resist is not null);
        var resist = p.Resist is null ? null : ReadResist(file, Member(at, "resist"), p.Resist, table);

        bool srd = p.Srd ?? false;
        string? srdSource = OptionalRuleString(file, Member(at, "srdSource"), p.SrdSource);
        bool adapted = p.Adapted ?? false;

        string? hook = Hook(file, Member(at, "hook"), p.Hook, table, wave);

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
            reaction,
            hook,
            negates,
            window,
            resist,
            srd,
            srdSource,
            adapted,
            policy);
    }

    // The weapon tables (W 18): their properties bind by id or descriptor, so they give no hook and no window.
    private static bool IsWeaponTable(PropertyTable table) =>
        table is PropertyTable.WeaponMinor or PropertyTable.WeaponMajor or PropertyTable.Verb;

    // The major tables, worth 2 and never per-fight (AB 6.2).
    private static bool IsMajor(PropertyTable table) => table is PropertyTable.WeaponMajor or PropertyTable.ArmourMajor;

    // M1-17d-1 lead's call 2, as ArmourVerbsKind's hook. Checked last, so every other refusal keeps its own field.
    private static string? Hook(ContentFile file, string field, string? raw, PropertyTable table, Wave wave)
    {
        string? hook = OptionalRuleString(file, field, raw);
        if (IsWeaponTable(table))
        {
            return hook is null
                ? null
                : throw new ContentLoadException(file.Name, field, "a weapon-table property binds by id or descriptor; it gives no hook (W 20.1).");
        }

        if (Waves.IsInert(wave))
        {
            return hook is null
                ? null
                : throw new ContentLoadException(
                    file.Name, field, $"a {Lower(table)} property of wave {wave} has no hook; only a property of the build wave {Waves.Build} gives one.");
        }

        if (hook is null)
        {
            throw new ContentLoadException(file.Name, field, $"a {Lower(table)} property of the build wave {Waves.Build} gives its hook.");
        }

        return PropertyHooks.IsKnown(hook)
            ? hook
            : throw new ContentLoadException(file.Name, field, $"unknown property hook \"{hook}\".");
    }

    // Owner answer Q-W: a window sits only on a gear property that prevents something (AR 8.1 rule 5).
    private static PropertyWindow ReadWindow(
        ContentFile file, string field, string raw, PropertyTable table, ImmutableArray<PropertyTest> test)
    {
        var window = ParseLowerEnum<PropertyWindow>(file, field, raw);
        if (IsWeaponTable(table))
        {
            throw new ContentLoadException(file.Name, field, "a weapon-table property has no window (W 18.1: only charge makes it limited).");
        }

        return test.Contains(PropertyTest.Prevent)
            ? window
            : throw new ContentLoadException(file.Name, field, "a window belongs to a prevent property (AR 8.1 rule 5).");
    }

    // The elements an element-proof property may resist (AR 14.3), never a physical type or psychic.
    private static readonly ImmutableArray<DamageType> ProofElements =
        [DamageType.Fire, DamageType.Cold, DamageType.Lightning, DamageType.Acid, DamageType.Radiant, DamageType.Necrotic];

    // Lead's call 3: only an armourMajor property resists, and only an element.
    private static PropertyResist ReadResist(ContentFile file, string field, ResistDto r, PropertyTable table)
    {
        if (table != PropertyTable.ArmourMajor)
        {
            throw new ContentLoadException(file.Name, field, "only an armourMajor property resists (AR 14.3).");
        }

        string typeField = Member(field, "damageType");
        var type = ParseLowerEnum<DamageType>(file, typeField, r.DamageType);
        return ProofElements.Contains(type)
            ? new PropertyResist(type)
            : throw new ContentLoadException(
                file.Name,
                typeField,
                $"an element-proof property resists fire, cold, lightning, acid, radiant or necrotic, never {Lower(type)} (AR 14.3).");
    }

    // Refuses a repeat at its later index.
    private static void Distinct<T>(ContentFile file, string field, ImmutableArray<T> items, Func<T, string> text)
    {
        for (int i = 1; i < items.Length; i++)
        {
            for (int j = 0; j < i; j++)
            {
                if (string.Equals(text(items[i]), text(items[j]), StringComparison.Ordinal))
                {
                    throw new ContentLoadException(file.Name, Item(field, i), $"\"{text(items[i])}\" appears twice.");
                }
            }
        }
    }

    // A descriptor without its kind fails at the descriptor; a kind without its descriptor at effectKinds. The descriptor's
    // key is its kind's name, except resistance's, which is "resist" (M1-17d-1).
    private static void NeedKind(ContentFile file, string at, ImmutableArray<EffectKind> kinds, EffectKind kind, bool present)
    {
        string name = Lower(kind);
        string key = kind == EffectKind.Resistance ? "resist" : name;
        bool declared = kinds.Contains(kind);
        if (present && !declared)
        {
            throw new ContentLoadException(file.Name, Member(at, key), $"\"{key}\" needs {name} in effectKinds.");
        }

        if (declared && !present)
        {
            throw new ContentLoadException(file.Name, Member(at, "effectKinds"), $"the effect kind {name} needs its \"{key}\" block.");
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

    // M1-17d-1 lead's calls 1 and 9: each key on its tables; shields never beside the weapon keys; each list distinct.
    // Whether notFamilies and notWith name records is Resolve's.
    private static PropertyEligibility Eligibility(ContentFile file, string field, EligibleDto e, PropertyTable table)
    {
        const string WeaponTables = "weaponMinor, weaponMajor or verb";
        const string ShieldTables = "weaponMinor or weaponMajor";
        const string ArmourTables = "armourMinor, armourMajor or averb";
        bool weapon = IsWeaponTable(table);
        bool armour = table is PropertyTable.ArmourMinor or PropertyTable.ArmourMajor or PropertyTable.Averb;

        OnTables(file, field, "familyTags", e.FamilyTags is not null, weapon, WeaponTables, table);
        OnTables(file, field, "melee", e.Melee is not null, weapon, WeaponTables, table);
        OnTables(file, field, "notVerb", e.NotVerb is not null, weapon, WeaponTables, table);
        OnTables(file, field, "shields", e.Shields is not null, table is PropertyTable.WeaponMinor or PropertyTable.WeaponMajor, ShieldTables, table);
        if (e.Shields is not null && (e.FamilyTags is not null || e.Melee is not null || e.NotVerb is not null))
        {
            throw new ContentLoadException(file.Name, Member(field, "shields"), "a shield-eligible weapon property names no weapon eligibility.");
        }

        OnTables(file, field, "armourCategories", e.ArmourCategories is not null, armour, ArmourTables, table);
        OnTables(file, field, "notFamilies", e.NotFamilies is not null, armour, ArmourTables, table);
        OnTables(file, field, "shieldKinds", e.ShieldKinds is not null, table == PropertyTable.ShieldMinor, "shieldMinor", table);

        var categories = LowerEnums<ArmourCategory>(file, Member(field, "armourCategories"), e.ArmourCategories);
        var notFamilies = Ids(file, Member(field, "notFamilies"), e.NotFamilies);
        var shieldKinds = LowerEnums<ShieldKind>(file, Member(field, "shieldKinds"), e.ShieldKinds);
        var notWith = Ids(file, Member(field, "notWith"), e.NotWith);

        return new PropertyEligibility(
            ItemsKind.Tags(file, Member(field, "familyTags"), e.FamilyTags),
            e.Melee ?? false,
            e.NotVerb is null ? null : Id(file, Member(field, "notVerb"), e.NotVerb).Value,
            categories,
            notFamilies,
            shieldKinds,
            notWith,
            e.Shields ?? false);
    }

    private static void OnTables(
        ContentFile file, string field, string key, bool present, bool allowed, string tables, PropertyTable table)
    {
        if (present && !allowed)
        {
            throw new ContentLoadException(
                file.Name, Member(field, key), $"eligible.{key} is for {tables} properties; this one is {Lower(table)}.");
        }
    }

    // An optional list of lower-camel enum members: absent is empty; none repeats.
    private static ImmutableArray<T> LowerEnums<T>(ContentFile file, string field, string?[]? items)
        where T : struct, Enum
    {
        if (items is null)
        {
            return ImmutableArray<T>.Empty;
        }

        var result = ImmutableArray.CreateBuilder<T>(items.Length);
        for (int j = 0; j < items.Length; j++)
        {
            result.Add(ParseLowerEnum<T>(file, Item(field, j), items[j]));
        }

        var list = result.MoveToImmutable();
        Distinct(file, field, list, v => Lower(v));
        return list;
    }

    // An optional list of content ids: absent is empty; none repeats.
    private static ImmutableArray<string> Ids(ContentFile file, string field, string?[]? items)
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

        var list = result.MoveToImmutable();
        Distinct(file, field, list, v => v);
        return list;
    }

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

        if (refill == RefillTag.Fight && IsMajor(table))
        {
            throw new ContentLoadException(
                file.Name, refillField, $"a {Lower(table)} property has no fight pool: no major power is per-fight (AB 6.2).");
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

    // M1-17f-2 lead's call 14: a gear property's automatic policy (AR 14.5 Hailguard), refused in this order: beside a
    // reaction, off a gear table, with no pool, then the kind (askMe is a party unit's own setting; ifItChangesOutcome
    // has nothing to judge before the roll), then the filter, as the verb parser reads it.
    private static VerbPolicy ReadPolicy(
        ContentFile file, string at, PropertyPolicyDto p, PropertyTable table, bool withPool, bool withReaction)
    {
        string field = Member(at, "policy");
        if (withReaction)
        {
            throw new ContentLoadException(file.Name, field, "a property is a reaction or carries an automatic policy, never both.");
        }

        if (table is not (PropertyTable.ArmourMinor or PropertyTable.ArmourMajor or PropertyTable.ShieldMinor))
        {
            throw new ContentLoadException(file.Name, field, "an automatic policy is a gear property's; this table has none.");
        }

        if (!withPool)
        {
            throw new ContentLoadException(file.Name, field, "an automatic gear policy spends a charge; this property has no pool.");
        }

        string kindField = Member(field, "kind");
        var kind = ParseLowerEnum<ReactionMode>(file, kindField, p.Kind);
        string? refusal = kind switch
        {
            ReactionMode.AskMe => "a gear property's data policy is automatic; askMe is a party unit's own setting.",
            ReactionMode.IfItChangesOutcome => "a gear policy is decided before the roll; there is nothing to judge.",
            _ => null,
        };
        if (refusal is not null)
        {
            throw new ContentLoadException(file.Name, kindField, refusal);
        }

        return new VerbPolicy(kind, ParseLowerEnum<VerbTargetFilter>(file, Member(field, "filter"), p.Filter));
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
        [JsonPropertyName("hook")] public string? Hook { get; set; }
        [JsonPropertyName("negates")] public string?[]? Negates { get; set; }
        [JsonPropertyName("window")] public string? Window { get; set; }
        [JsonPropertyName("resist")] public ResistDto? Resist { get; set; }
        [JsonPropertyName("srd")] public bool? Srd { get; set; }
        [JsonPropertyName("srdSource")] public string? SrdSource { get; set; }
        [JsonPropertyName("adapted")] public bool? Adapted { get; set; }
        [JsonPropertyName("policy")] public PropertyPolicyDto? Policy { get; set; }
    }

    private sealed class PropertyPolicyDto
    {
        [JsonPropertyName("kind")] public string? Kind { get; set; }
        [JsonPropertyName("filter")] public string? Filter { get; set; }
    }

    private sealed class ResistDto
    {
        [JsonPropertyName("damageType")] public string? DamageType { get; set; }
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
        [JsonPropertyName("armourCategories")] public string?[]? ArmourCategories { get; set; }
        [JsonPropertyName("notFamilies")] public string?[]? NotFamilies { get; set; }
        [JsonPropertyName("shieldKinds")] public string?[]? ShieldKinds { get; set; }
        [JsonPropertyName("notWith")] public string?[]? NotWith { get; set; }
        [JsonPropertyName("shields")] public bool? Shields { get; set; }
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
