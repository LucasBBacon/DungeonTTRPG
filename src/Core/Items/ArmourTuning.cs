using System;
using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dungeon.Core.Canonical;
using Dungeon.Core.Content;
using Dungeon.Core.Stats;
using static Dungeon.Core.Content.ContentJson;

namespace Dungeon.Core.Items;

/// <summary>How much Dexterity an armour category adds to the armour value (AR 6.2; <c>armour.json</c> <c>dexMode</c>).</summary>
public enum DexMode
{
    /// <summary>The whole Dexterity modifier.</summary>
    Full,

    /// <summary>The Dexterity modifier, at most <see cref="ArmourTuning.MediumDexCap"/>.</summary>
    Capped,

    /// <summary>No Dexterity.</summary>
    None,
}

/// <summary>
/// One <c>sharedVerbAllowlist</c> entry (AR 16.2; M1-17a lead's call 5): the two families <see cref="FamilyA"/> and
/// <see cref="FamilyB"/> may share the armour verb <see cref="Verb"/> (AR 17.1 rule 1).
/// </summary>
public sealed record SharedVerbPair(string FamilyA, string FamilyB, string Verb) : ICanonical
{
    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(3);
        w.String(0, FamilyA);
        w.String(1, FamilyB);
        w.String(2, Verb);
        w.EndRecord();
    }
}

/// <summary>
/// The armour tuning, <c>items/armour.json</c> (AR 16.2; the AR 6.2 values are client decisions). One record, with id
/// <see cref="RecordId"/>, holding the keys M1 loads; three ship unread (<see cref="ReactionAcBonusesPerAttack"/>,
/// <see cref="GearRollModeEffectsPerAttack"/>, <see cref="CritDowngradeCapPerFight"/>) (M1-17a lead's call 4). Each <c>valueByCategory</c> row is
/// three band values (levels 0–4, 5–8, 9–12); <see cref="StiffCategories"/> and <see cref="SharedVerbAllowlist"/> are in
/// file order; <see cref="VerbDefencePermille"/> is ordinal by verb. Nothing here is stored on a unit or an item, and
/// it is read by <see cref="Armour.PartsOf"/> since M1-17b, and by the requirement queries (<see cref="Armour.LoadOf"/>,
/// <see cref="Armour.ClatterOf"/>, <see cref="Armour.IsStiff"/>) since M1-17c. <see cref="GearRollModeEffectsPerAttack"/>:
/// Unread: the cap is fixed at one in M1-17f-2 (lead's call 5); M2 reads it, or refuses any value but 1.
/// <see cref="CritDowngradeCapPerFight"/>: unread: no M1 unit can make more gear crit downgrades in a fight than the cap
/// (owner answer OQ4 (a) of M1-17g-1; <c>CritCapTests</c>); M2 builds <c>critDowngradesThisFight</c> and reads it.
/// <see cref="ReactionAcBonusesPerAttack"/>: unread: the reaction window closes on the first reaction that fires (<c>Reactions.Window</c>), so one
/// reaction AC bonus per attack (AR 10.4) is structural in M1, not read from here; M2 reads it, or refuses any value but 1.
/// </summary>
public sealed record ArmourTuning(
    string File,
    int UnarmouredBase,
    ImmutableArray<int> LightValues,
    ImmutableArray<int> MediumValues,
    ImmutableArray<int> HeavyValues,
    DexMode UnarmouredDex,
    DexMode LightDex,
    DexMode MediumDex,
    DexMode HeavyDex,
    int MediumDexCap,
    int StrengthHeavy,
    int StrengthHeavyPlus,
    int HeavySpeedPenalty,
    int StrainedSpeedPenalty,
    int HeavyStealthPenalty,
    ImmutableArray<ArmourCategory> StiffCategories,
    int ShieldAcShield,
    int CritDowngradeCapPerFight,
    int ReactionAcBonusesPerAttack,
    int GearRollModeEffectsPerAttack,
    ImmutableArray<SharedVerbPair> SharedVerbAllowlist,
    ImmutableArray<VerbRate> VerbDefencePermille) : ContentRecord(File, RecordId)
{
    /// <summary>The one record's id. It is not a manifest id (<see cref="ArmourKind"/> keeps <c>IdsAreContentIds</c> false).</summary>
    public const string RecordId = "armour";

    /// <summary>The highest level <see cref="Value"/> answers for (three bands, 0–4, 5–8 and 9–12).</summary>
    public const int MaxBandLevel = 12;

    /// <summary>The AR 16.2 values (M1-17a lead's call 4), used when no <c>items/armour.json</c> is loaded.</summary>
    public static ArmourTuning Default { get; } = new(
        ArmourKind.File,
        UnarmouredBase: 10,
        LightValues: [12, 12, 12],
        MediumValues: [13, 14, 15],
        HeavyValues: [16, 17, 18],
        UnarmouredDex: DexMode.Full,
        LightDex: DexMode.Full,
        MediumDex: DexMode.Capped,
        HeavyDex: DexMode.None,
        MediumDexCap: 2,
        StrengthHeavy: 1,
        StrengthHeavyPlus: 2,
        HeavySpeedPenalty: 1,
        StrainedSpeedPenalty: 2,
        HeavyStealthPenalty: 5,
        StiffCategories: [ArmourCategory.Medium, ArmourCategory.Heavy],
        ShieldAcShield: 2,
        CritDowngradeCapPerFight: 2,
        ReactionAcBonusesPerAttack: 1,
        GearRollModeEffectsPerAttack: 1,
        SharedVerbAllowlist: [new("family.chain_shirt", "family.chain_mail", "averb.ringed")],
        VerbDefencePermille: WeaponsTuning.Sorted([new("averb.supple", 20), new("averb.sure_footed", 15), new("averb.ringed", 10)]));

    /// <summary>
    /// The armour value of <paramref name="category"/> at <paramref name="level"/> (AR 6.2): its <c>valueByCategory</c>
    /// row's [0] at levels 0–4, [1] at 5–8 and [2] at 9–12. Throws <see cref="ArgumentOutOfRangeException"/> outside 0..12.
    /// </summary>
    public int Value(ArmourCategory category, int level)
    {
        if (level < 0 || level > MaxBandLevel)
        {
            throw new ArgumentOutOfRangeException(nameof(level), level, "The armour bands cover levels 0 to 12 (AR 6.2).");
        }

        var row = category switch
        {
            ArmourCategory.Light => LightValues,
            ArmourCategory.Medium => MediumValues,
            ArmourCategory.Heavy => HeavyValues,
            _ => throw new ArgumentOutOfRangeException(nameof(category), category, "Not an ArmourCategory."),
        };
        return row[Bands.Of(level)];
    }

    /// <summary>The Dexterity mode of <paramref name="category"/> (AR 6.2); null is unarmoured.</summary>
    public DexMode DexModeOf(ArmourCategory? category) => category switch
    {
        null => UnarmouredDex,
        ArmourCategory.Light => LightDex,
        ArmourCategory.Medium => MediumDex,
        ArmourCategory.Heavy => HeavyDex,
        _ => throw new ArgumentOutOfRangeException(nameof(category), category, "Not an ArmourCategory."),
    };

    /// <summary>The Strength threshold of <paramref name="strengthClass"/> (AR 16.2), or null for <see cref="ArmourStrengthClass.None"/>.</summary>
    public int? Threshold(ArmourStrengthClass strengthClass) => strengthClass switch
    {
        ArmourStrengthClass.Heavy => StrengthHeavy,
        ArmourStrengthClass.HeavyPlus => StrengthHeavyPlus,
        ArmourStrengthClass.None => null,
        _ => throw new ArgumentOutOfRangeException(nameof(strengthClass), strengthClass, "Not an ArmourStrengthClass."),
    };

    /// <summary>The AC bonus a held shield of <paramref name="kind"/> gives (AR 10.1; <c>shieldAc</c>).</summary>
    public int ShieldAc(ShieldKind kind) => kind switch
    {
        ShieldKind.Shield => ShieldAcShield,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Not a ShieldKind."),
    };

    /// <inheritdoc />
    public override void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(22);
        w.String(0, Id);
        w.Int32(1, UnarmouredBase);
        w.List(2, LightValues, (iw, n) => iw.Int32(0, n));
        w.List(3, MediumValues, (iw, n) => iw.Int32(0, n));
        w.List(4, HeavyValues, (iw, n) => iw.Int32(0, n));
        w.Enum(5, UnarmouredDex);
        w.Enum(6, LightDex);
        w.Enum(7, MediumDex);
        w.Enum(8, HeavyDex);
        w.Int32(9, MediumDexCap);
        w.Int32(10, StrengthHeavy);
        w.Int32(11, StrengthHeavyPlus);
        w.Int32(12, HeavySpeedPenalty);
        w.Int32(13, StrainedSpeedPenalty);
        w.Int32(14, HeavyStealthPenalty);
        w.List(15, StiffCategories, (iw, c) => iw.Enum(0, c));
        w.Int32(16, ShieldAcShield);
        w.Int32(17, CritDowngradeCapPerFight);
        w.Int32(18, ReactionAcBonusesPerAttack);
        w.Int32(19, GearRollModeEffectsPerAttack);
        w.List(20, SharedVerbAllowlist, (iw, p) => iw.Record(0, p));
        w.List(21, VerbDefencePermille, (iw, r) => iw.Record(0, r));
        w.EndRecord();
    }
}

/// <summary>
/// The armour tuning file, <c>items/armour.json</c>: one JSON object of the AR 16.2 shape (M1-17a lead's call 4), read
/// as one <see cref="ArmourTuning"/>. Every key is required and no other is allowed (so <c>piercing</c>,
/// <c>armourReductionCap</c>, <c>pittedCap</c>, <c>pittedRepairDifficulty</c>, <c>acEnvelope</c> and
/// <c>validation.controlValue</c> are refused until their step); errors are named at <c>$.&lt;key&gt;</c>, and an entry
/// of a keyed object at its raw key (<c>$.valueByCategory.medium</c>, <c>$.strengthByClass.none</c>,
/// <c>$.validation.verbDefencePermille.averb.supple</c>). The keyed objects are read in file order, so a
/// <c>"none": null</c> is told apart from a missing <c>none</c>.
/// </summary>
public sealed class ArmourKind : ContentKind
{
    /// <summary>The file name.</summary>
    public const string File = "items/armour.json";

    /// <inheritdoc />
    public override string FileName => File;

    /// <inheritdoc />
    /// <remarks>The file is one object, so this name is never part of an error path: one record cannot repeat an id.</remarks>
    public override string ArrayName => "armour";

    /// <inheritdoc />
    public override ImmutableArray<ContentRecord> Read(ContentFile file)
    {
        var dto = ContentJson.Read<ArmourDto>(file);
        int unarmoured = AtLeast(file, "$.unarmouredBase", dto.UnarmouredBase, 1);
        var (light, medium, heavy) = ValueByCategory(file, "$.valueByCategory", dto.ValueByCategory);
        var (unarmouredDex, lightDex, mediumDex, heavyDex) = DexModes(file, "$.dexMode", dto.DexMode);
        int dexCap = AtLeast(file, "$.mediumDexCap", dto.MediumDexCap, 0);
        var (strengthHeavy, strengthHeavyPlus) = StrengthByClass(file, "$.strengthByClass", dto.StrengthByClass);
        int heavySpeed = AtLeast(file, "$.heavySpeedPenalty", dto.HeavySpeedPenalty, 0);
        int strainedSpeed = AtLeast(file, "$.strainedSpeedPenalty", dto.StrainedSpeedPenalty, 0);
        int heavyStealth = AtLeast(file, "$.heavyStealthPenalty", dto.HeavyStealthPenalty, 0);
        var stiff = StiffCategories(file, "$.stiffCategories", dto.StiffCategories);
        int shield = ShieldAc(file, "$.shieldAc", dto.ShieldAc);
        int critCap = AtLeast(file, "$.critDowngradeCapPerFight", dto.CritDowngradeCapPerFight, 0);
        int reactionBonuses = AtLeast(file, "$.reactionAcBonusesPerAttack", dto.ReactionAcBonusesPerAttack, 0);
        int gearRollModes = AtLeast(file, "$.gearRollModeEffectsPerAttack", dto.GearRollModeEffectsPerAttack, 0);
        var allowlist = Allowlist(file, "$.sharedVerbAllowlist", dto.SharedVerbAllowlist);
        var validation = Need(file, "$.validation", dto.Validation);
        var prices = Rates(file, "$.validation.verbDefencePermille", validation.VerbDefencePermille);

        return
        [
            new ArmourTuning(
                file.Name,
                unarmoured,
                light,
                medium,
                heavy,
                unarmouredDex,
                lightDex,
                mediumDex,
                heavyDex,
                dexCap,
                strengthHeavy,
                strengthHeavyPlus,
                heavySpeed,
                strainedSpeed,
                heavyStealth,
                stiff,
                shield,
                critCap,
                reactionBonuses,
                gearRollModes,
                allowlist,
                prices),
        ];
    }

    /// <inheritdoc />
    /// <remarks>
    /// Refuses a <c>sharedVerbAllowlist</c> entry whose verb names no armour verb record (at <c>[k][2]</c>), then a
    /// <c>validation.verbDefencePermille</c> key that names none, at its raw key. The check runs when the set's kinds
    /// include <see cref="ArmourVerbsKind"/>; a set loaded without it has no armour-verb table to check against. The
    /// allowlist's family ids are not resolved here: AR 17.1 rule 1's check reads them (M1-17a lead's call 5).
    /// </remarks>
    public override void Resolve(ContentSet set)
    {
        if (set.Find<ArmourTuning>(ArmourTuning.RecordId) is not { } tuning || !set.IsKindFile(ArmourVerbsKind.File))
        {
            return;
        }

        for (int k = 0; k < tuning.SharedVerbAllowlist.Length; k++)
        {
            string verb = tuning.SharedVerbAllowlist[k].Verb;
            if (set.Find<ArmourVerbDefinition>(verb) is null)
            {
                throw new ContentLoadException(
                    File, Item(Item("$.sharedVerbAllowlist", k), 2), $"\"{verb}\" names no armour verb in {ArmourVerbsKind.File}.");
            }
        }

        foreach (var rate in tuning.VerbDefencePermille)
        {
            if (set.Find<ArmourVerbDefinition>(rate.Verb) is null)
            {
                throw new ContentLoadException(
                    File, Member("$.validation.verbDefencePermille", rate.Verb), $"\"{rate.Verb}\" names no armour verb in {ArmourVerbsKind.File}.");
            }
        }
    }

    // Exactly light, medium and heavy, in any order; each exactly three band values, each at least 1.
    private static (ImmutableArray<int> Light, ImmutableArray<int> Medium, ImmutableArray<int> Heavy) ValueByCategory(
        ContentFile file, string field, JsonElement element)
    {
        ImmutableArray<int>? light = null;
        ImmutableArray<int>? medium = null;
        ImmutableArray<int>? heavy = null;
        foreach (var property in Object(file, field, element).EnumerateObject())
        {
            string at = Member(field, property.Name);
            switch (property.Name)
            {
                case "light":
                    light = BandValues(file, at, property.Value);
                    break;
                case "medium":
                    medium = BandValues(file, at, property.Value);
                    break;
                case "heavy":
                    heavy = BandValues(file, at, property.Value);
                    break;
                default:
                    throw new ContentLoadException(file.Name, at, "the categories are exactly light, medium and heavy.");
            }
        }

        return (
            Need(file, Member(field, "light"), light),
            Need(file, Member(field, "medium"), medium),
            Need(file, Member(field, "heavy"), heavy));
    }

    private static ImmutableArray<int> BandValues(ContentFile file, string field, JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Array)
        {
            throw new ContentLoadException(file.Name, field, "the value is a JSON array of three band values.");
        }

        int length = value.GetArrayLength();
        if (length != 3)
        {
            throw new ContentLoadException(file.Name, field, $"there are {length} entries; there are exactly 3, one per band.");
        }

        var values = ImmutableArray.CreateBuilder<int>(3);
        foreach (var entry in value.EnumerateArray())
        {
            int v = Int(file, field, entry);
            if (v < 1)
            {
                throw new ContentLoadException(file.Name, field, $"an entry is {v}; each is at least 1.");
            }

            values.Add(v);
        }

        return values.MoveToImmutable();
    }

    // Exactly unarmoured, light, medium and heavy, in any order; each "full", "capped" or "none".
    private static (DexMode Unarmoured, DexMode Light, DexMode Medium, DexMode Heavy) DexModes(
        ContentFile file, string field, JsonElement element)
    {
        DexMode? unarmoured = null;
        DexMode? light = null;
        DexMode? medium = null;
        DexMode? heavy = null;
        foreach (var property in Object(file, field, element).EnumerateObject())
        {
            string at = Member(field, property.Name);
            var mode = ParseLowerEnum<DexMode>(file, at, property.Value.ValueKind == JsonValueKind.String ? property.Value.GetString() : null);
            switch (property.Name)
            {
                case "unarmoured":
                    unarmoured = mode;
                    break;
                case "light":
                    light = mode;
                    break;
                case "medium":
                    medium = mode;
                    break;
                case "heavy":
                    heavy = mode;
                    break;
                default:
                    throw new ContentLoadException(file.Name, at, "the keys are exactly unarmoured, light, medium and heavy.");
            }
        }

        return (
            Need(file, Member(field, "unarmoured"), unarmoured),
            Need(file, Member(field, "light"), light),
            Need(file, Member(field, "medium"), medium),
            Need(file, Member(field, "heavy"), heavy));
    }

    // Exactly none, heavy and heavyPlus, in any order; heavy and heavyPlus are integers and none is null (AR 16.2).
    private static (int Heavy, int HeavyPlus) StrengthByClass(ContentFile file, string field, JsonElement element)
    {
        int? heavy = null;
        int? heavyPlus = null;
        bool none = false;
        foreach (var property in Object(file, field, element).EnumerateObject())
        {
            string at = Member(field, property.Name);
            switch (property.Name)
            {
                case "heavy":
                    heavy = Int(file, at, property.Value);
                    break;
                case "heavyPlus":
                    heavyPlus = Int(file, at, property.Value);
                    break;
                case "none":
                    none = property.Value.ValueKind == JsonValueKind.Null
                        ? true
                        : throw new ContentLoadException(file.Name, at, "strengthByClass.none is null: a none family has no threshold.");
                    break;
                default:
                    throw new ContentLoadException(file.Name, at, "the classes are exactly none, heavy and heavyPlus.");
            }
        }

        if (!none)
        {
            throw new ContentLoadException(file.Name, Member(field, "none"), "the field is missing.");
        }

        return (Need(file, Member(field, "heavy"), heavy), Need(file, Member(field, "heavyPlus"), heavyPlus));
    }

    // Distinct armour categories, in file order.
    private static ImmutableArray<ArmourCategory> StiffCategories(ContentFile file, string field, string?[]? items)
    {
        var array = Need(file, field, items);
        var result = ImmutableArray.CreateBuilder<ArmourCategory>(array.Length);
        for (int i = 0; i < array.Length; i++)
        {
            string at = Item(field, i);
            var category = ParseLowerEnum<ArmourCategory>(file, at, array[i]);
            if (result.Contains(category))
            {
                throw new ContentLoadException(file.Name, at, $"\"{array[i]}\" appears twice.");
            }

            result.Add(category);
        }

        return result.MoveToImmutable();
    }

    // Exactly the M1 shield kind, shield (M1-17a lead's call 8), with a bonus of at least 0.
    private static int ShieldAc(ContentFile file, string field, JsonElement element)
    {
        int? shield = null;
        foreach (var property in Object(file, field, element).EnumerateObject())
        {
            string at = Member(field, property.Name);
            shield = property.Name switch
            {
                "shield" => InRange(file, at, Int(file, at, property.Value), 0, int.MaxValue),
                "buckler" or "reliquary" => throw new ContentLoadException(file.Name, at, $"the {property.Name} arrives in M2."),
                "tower" => throw new ContentLoadException(file.Name, at, "the tower shield arrives Later."),
                _ => throw new ContentLoadException(file.Name, at, "the M1 shield kinds are exactly shield."),
            };
        }

        return Need(file, Member(field, "shield"), shield);
    }

    // Each entry is exactly three content ids: two distinct family ids, then an armour verb id (M1-17a lead's call 5).
    private static ImmutableArray<SharedVerbPair> Allowlist(ContentFile file, string field, string?[]?[]? entries)
    {
        var array = Need(file, field, entries);
        var result = ImmutableArray.CreateBuilder<SharedVerbPair>(array.Length);
        for (int i = 0; i < array.Length; i++)
        {
            string at = Item(field, i);
            var entry = Need(file, at, array[i]);
            if (entry.Length != 3)
            {
                throw new ContentLoadException(
                    file.Name, at, $"there are {entry.Length} ids; an entry is exactly two family ids and an armour verb id.");
            }

            string a = Prefixed(file, Item(at, 0), entry[0], "family.");
            string b = Prefixed(file, Item(at, 1), entry[1], "family.");
            if (string.Equals(a, b, StringComparison.Ordinal))
            {
                throw new ContentLoadException(file.Name, Item(at, 1), "the two families differ.");
            }

            string verb = Prefixed(file, Item(at, 2), entry[2], "averb.");
            result.Add(new SharedVerbPair(a, b, verb));
        }

        return result.MoveToImmutable();
    }

    private static string Prefixed(ContentFile file, string field, string? s, string prefix)
    {
        string id = Id(file, field, s).Value;
        return id.StartsWith(prefix, StringComparison.Ordinal)
            ? id
            : throw new ContentLoadException(file.Name, field, $"\"{id}\" does not start \"{prefix}\".");
    }

    // Armour-verb-id keys, each price 0..1000, ordinal by verb. That each key names an armour verb is checked in Resolve.
    private static ImmutableArray<VerbRate> Rates(ContentFile file, string field, JsonElement element)
    {
        var rates = ImmutableArray.CreateBuilder<VerbRate>();
        foreach (var property in Object(file, field, element).EnumerateObject())
        {
            string at = Member(field, property.Name);
            string verb = RuleString(file, at, property.Name);
            rates.Add(new VerbRate(verb, InRange(file, at, Int(file, at, property.Value), 0, 1000)));
        }

        return WeaponsTuning.Sorted(rates.ToImmutable());
    }

    private static JsonElement Object(ContentFile file, string field, JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.Object => element,
        JsonValueKind.Undefined => throw new ContentLoadException(file.Name, field, "the field is missing."),
        _ => throw new ContentLoadException(file.Name, field, "the value is a JSON object."),
    };

    private static int Int(ContentFile file, string field, JsonElement value) =>
        value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int n)
            ? n
            : throw new ContentLoadException(file.Name, field, "the value is an integer.");

    private static int InRange(ContentFile file, string field, int value, int min, int max) =>
        value >= min && value <= max
            ? value
            : throw new ContentLoadException(file.Name, field, $"the value is {value}; it is {min} to {max}.");

    private static int AtLeast(ContentFile file, string field, int? value, int min)
    {
        int v = Need(file, field, value);
        return v >= min ? v : throw new ContentLoadException(file.Name, field, $"the value is {v}; it is at least {min}.");
    }

    private sealed class ArmourDto
    {
        [JsonPropertyName("unarmouredBase")] public int? UnarmouredBase { get; set; }
        [JsonPropertyName("valueByCategory")] public JsonElement ValueByCategory { get; set; }
        [JsonPropertyName("dexMode")] public JsonElement DexMode { get; set; }
        [JsonPropertyName("mediumDexCap")] public int? MediumDexCap { get; set; }
        [JsonPropertyName("strengthByClass")] public JsonElement StrengthByClass { get; set; }
        [JsonPropertyName("heavySpeedPenalty")] public int? HeavySpeedPenalty { get; set; }
        [JsonPropertyName("strainedSpeedPenalty")] public int? StrainedSpeedPenalty { get; set; }
        [JsonPropertyName("heavyStealthPenalty")] public int? HeavyStealthPenalty { get; set; }
        [JsonPropertyName("stiffCategories")] public string?[]? StiffCategories { get; set; }
        [JsonPropertyName("shieldAc")] public JsonElement ShieldAc { get; set; }
        [JsonPropertyName("critDowngradeCapPerFight")] public int? CritDowngradeCapPerFight { get; set; }
        [JsonPropertyName("reactionAcBonusesPerAttack")] public int? ReactionAcBonusesPerAttack { get; set; }
        [JsonPropertyName("gearRollModeEffectsPerAttack")] public int? GearRollModeEffectsPerAttack { get; set; }
        [JsonPropertyName("sharedVerbAllowlist")] public string?[]?[]? SharedVerbAllowlist { get; set; }
        [JsonPropertyName("validation")] public ValidationDto? Validation { get; set; }
    }

    private sealed class ValidationDto
    {
        [JsonPropertyName("verbDefencePermille")] public JsonElement VerbDefencePermille { get; set; }
    }
}
