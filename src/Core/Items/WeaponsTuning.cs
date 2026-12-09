using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dungeon.Core.Canonical;
using Dungeon.Core.Content;
using static Dungeon.Core.Content.ContentJson;

namespace Dungeon.Core.Items;

/// <summary>
/// The Strength class a weapon family declares (W 10.1): the threshold itself is read from <c>weapons.json</c>
/// (<see cref="WeaponsTuning.Threshold"/>), never written on the family or the item.
/// </summary>
public enum WeaponStrengthClass
{
    /// <summary>No threshold: the weapon is never Strained.</summary>
    None,

    /// <summary>The heavy threshold (<c>strengthByClass.heavy</c>).</summary>
    Heavy,

    /// <summary>The longbow threshold (<c>strengthByClass.longbow</c>).</summary>
    Longbow,
}

/// <summary>One <c>monsterRowDie</c> row: from level <see cref="FromLevel"/> up, the row die has <see cref="Sides"/> sides (W 20.2).</summary>
public sealed record RowDie(int FromLevel, int Sides) : ICanonical
{
    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(2);
        w.Int32(0, FromLevel);
        w.Int32(1, Sides);
        w.EndRecord();
    }
}

/// <summary>One <c>validation.secondTargetRatePermille</c> entry: the verb <see cref="Verb"/>'s second-target rate (W 20.2).</summary>
public sealed record VerbRate(string Verb, int Permille) : ICanonical
{
    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(2);
        w.String(0, Verb);
        w.Int32(1, Permille);
        w.EndRecord();
    }
}

/// <summary>
/// The weapon tuning, <c>items/weapons.json</c> (W 20.2). One record, with id <see cref="RecordId"/>.
/// <see cref="MonsterRowDie"/> is in <see cref="RowDie.FromLevel"/> order, starting at level 0;
/// <see cref="SecondTargetRatePermille"/> is ordinal by verb. Nothing here is stored on a unit or an item.
/// </summary>
public sealed record WeaponsTuning(
    string File,
    ImmutableArray<int> ExploitDiceByBand,
    bool PrecisionEnabled,
    ImmutableArray<int> PrecisionByBand,
    ImmutableArray<RowDie> MonsterRowDie,
    int StrengthHeavy,
    int StrengthLongbow,
    int ForcedMoveCapPerHit,
    int ReachMax,
    int HookShiftSteps,
    int AltDamageTypeFamiliesMax,
    int NotchedRepairDifficulty,
    int ExploitAdvantageRatePermille,
    int ExploitAdvantageRateSelfPermille,
    ImmutableArray<VerbRate> SecondTargetRatePermille) : ContentRecord(File, RecordId)
{
    /// <summary>The one record's id. It is not a manifest id (<see cref="WeaponsKind"/> keeps <c>IdsAreContentIds</c> false).</summary>
    public const string RecordId = "weapons";

    /// <summary>The highest level <see cref="ExploitDiceAt"/> answers for (W 6.3: three bands, 0–4, 5–8 and 9–12).</summary>
    public const int MaxBandLevel = 12;

    /// <summary>The W 20.2 values, used when no <c>items/weapons.json</c> is loaded.</summary>
    public static WeaponsTuning Default { get; } = new(
        WeaponsKind.File,
        ExploitDiceByBand: [1, 2, 3],
        PrecisionEnabled: false,
        PrecisionByBand: [1, 2, 3],
        MonsterRowDie: [new(0, 4), new(2, 6), new(4, 8), new(7, 10), new(10, 12)],
        StrengthHeavy: 1,
        StrengthLongbow: 0,
        ForcedMoveCapPerHit: 3,
        ReachMax: 3,
        HookShiftSteps: 2,
        AltDamageTypeFamiliesMax: 2,
        NotchedRepairDifficulty: 13,
        ExploitAdvantageRatePermille: 250,
        ExploitAdvantageRateSelfPermille: 1000,
        SecondTargetRatePermille: Sorted([new("verb.skewer", 300), new("verb.cleave", 400)]));

    /// <summary>
    /// The number of Exploit dice at <paramref name="level"/> (W 6.3): <see cref="ExploitDiceByBand"/>[0] at levels 0–4,
    /// [1] at 5–8 and [2] at 9–12. Throws <see cref="ArgumentOutOfRangeException"/> outside 0..12.
    /// </summary>
    public int ExploitDiceAt(int level)
    {
        if (level < 0 || level > MaxBandLevel)
        {
            throw new ArgumentOutOfRangeException(nameof(level), level, "The Exploit bands cover levels 0 to 12 (W 6.3).");
        }

        return ExploitDiceByBand[level <= 4 ? 0 : level <= 8 ? 1 : 2];
    }

    /// <summary>
    /// The flat Precision a Dexterity-rolled launcher attack adds to its damage at <paramref name="level"/> (W 6.5; lead's
    /// call 14): 0 while <see cref="PrecisionEnabled"/> is false, else <see cref="PrecisionByBand"/>[0] at levels 0–4, [1]
    /// at 5–8 and [2] at 9–12. The level is checked first: it throws <see cref="ArgumentOutOfRangeException"/> outside
    /// 0..12, as <see cref="ExploitDiceAt"/> does. <c>WeaponAttack.Plan</c> adds it to part 0's flat (M1-16b-2).
    /// </summary>
    public int PrecisionAt(int level)
    {
        if (level < 0 || level > MaxBandLevel)
        {
            throw new ArgumentOutOfRangeException(nameof(level), level, "The Precision bands cover levels 0 to 12 (W 6.5).");
        }

        return PrecisionEnabled ? PrecisionByBand[level <= 4 ? 0 : level <= 8 ? 1 : 2] : 0;
    }

    /// <summary>The Strength threshold of <paramref name="strengthClass"/> (W 10.1), or null for <see cref="WeaponStrengthClass.None"/>.</summary>
    public int? Threshold(WeaponStrengthClass strengthClass) => strengthClass switch
    {
        WeaponStrengthClass.Heavy => StrengthHeavy,
        WeaponStrengthClass.Longbow => StrengthLongbow,
        WeaponStrengthClass.None => null,
        _ => throw new ArgumentOutOfRangeException(nameof(strengthClass), strengthClass, "Not a WeaponStrengthClass."),
    };

    /// <summary>
    /// The sides of the monster row die at <paramref name="level"/>: those of the last <see cref="MonsterRowDie"/> row whose
    /// <see cref="RowDie.FromLevel"/> is at most the level. Throws <see cref="ArgumentOutOfRangeException"/> for a negative level.
    /// </summary>
    public int RowDieSides(int level)
    {
        if (level < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(level), level, "A level is at least 0.");
        }

        int sides = MonsterRowDie[0].Sides;
        foreach (var row in MonsterRowDie)
        {
            if (row.FromLevel <= level)
            {
                sides = row.Sides;
            }
        }

        return sides;
    }

    /// <inheritdoc />
    public override void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(15);
        w.String(0, Id);
        w.List(1, ExploitDiceByBand, (iw, n) => iw.Int32(0, n));
        w.Bool(2, PrecisionEnabled);
        w.List(3, PrecisionByBand, (iw, n) => iw.Int32(0, n));
        w.List(4, MonsterRowDie, (iw, r) => iw.Record(0, r));
        w.Int32(5, StrengthHeavy);
        w.Int32(6, StrengthLongbow);
        w.Int32(7, ForcedMoveCapPerHit);
        w.Int32(8, ReachMax);
        w.Int32(9, HookShiftSteps);
        w.Int32(10, AltDamageTypeFamiliesMax);
        w.Int32(11, NotchedRepairDifficulty);
        w.Int32(12, ExploitAdvantageRatePermille);
        w.Int32(13, ExploitAdvantageRateSelfPermille);
        w.List(14, SecondTargetRatePermille, (iw, r) => iw.Record(0, r));
        w.EndRecord();
    }

    /// <summary><paramref name="rates"/> ordinal by verb.</summary>
    internal static ImmutableArray<VerbRate> Sorted(ImmutableArray<VerbRate> rates) =>
        rates.OrderBy(r => r.Verb, StringComparer.Ordinal).ToImmutableArray();
}

/// <summary>
/// The weapon tuning file, <c>items/weapons.json</c>: one JSON object of the W 20.2 shape (not a record array), read as
/// one <see cref="WeaponsTuning"/>. Every key is required and no other is allowed; errors are named at <c>$.&lt;key&gt;</c>,
/// and an entry of a keyed object at its raw key (<c>$.monsterRowDie.4</c>, <c>$.strengthByClass.none</c>,
/// <c>$.validation.secondTargetRatePermille.verb.cleave</c>). The keyed objects are read in file order, so a
/// <c>"none": null</c> is told apart from a missing <c>none</c>.
/// </summary>
public sealed class WeaponsKind : ContentKind
{
    /// <summary>The file name.</summary>
    public const string File = "items/weapons.json";

    private static readonly ImmutableArray<int> DieSides = [4, 6, 8, 10, 12];

    /// <inheritdoc />
    public override string FileName => File;

    /// <inheritdoc />
    /// <remarks>The file is one object, so this name is never part of an error path: one record cannot repeat an id.</remarks>
    public override string ArrayName => "weapons";

    /// <inheritdoc />
    public override ImmutableArray<ContentRecord> Read(ContentFile file)
    {
        var dto = ContentJson.Read<WeaponsDto>(file);
        var exploit = Bands(file, "$.exploitDiceByBand", dto.ExploitDiceByBand, [20, 20, 20]);

        var precision = Need(file, "$.precisionLaunchers", dto.PrecisionLaunchers);
        bool enabled = Need(file, "$.precisionLaunchers.enabled", precision.Enabled);
        if (enabled)
        {
            throw new ContentLoadException(
                file.Name, "$.precisionLaunchers.enabled", "precisionLaunchers.enabled is false; it changes only through the W 6.5 gate.");
        }

        var precisionBands = Bands(file, "$.precisionLaunchers.byBand", precision.ByBand, [1, 2, 3]);
        var rows = RowDice(file, "$.monsterRowDie", dto.MonsterRowDie);
        var (heavy, longbow) = StrengthByClass(file, "$.strengthByClass", dto.StrengthByClass);
        int forcedMoveCap = AtLeast(file, "$.forcedMoveCapPerHit", dto.ForcedMoveCapPerHit, 1);
        int reachMax = AtLeast(file, "$.reachMax", dto.ReachMax, 1);
        int hookShift = AtLeast(file, "$.hookShiftSteps", dto.HookShiftSteps, 1);
        int altTypeMax = AtLeast(file, "$.altDamageTypeFamiliesMax", dto.AltDamageTypeFamiliesMax, 0);
        int repair = AtLeast(file, "$.notchedRepairDifficulty", dto.NotchedRepairDifficulty, 1);

        var validation = Need(file, "$.validation", dto.Validation);
        int advantage = Permille(file, "$.validation.exploitAdvantageRatePermille", validation.ExploitAdvantageRatePermille);
        int advantageSelf = Permille(file, "$.validation.exploitAdvantageRateSelfPermille", validation.ExploitAdvantageRateSelfPermille);
        var secondTarget = Rates(file, "$.validation.secondTargetRatePermille", validation.SecondTargetRatePermille);

        return
        [
            new WeaponsTuning(
                file.Name,
                exploit,
                enabled,
                precisionBands,
                rows,
                heavy,
                longbow,
                forcedMoveCap,
                reachMax,
                hookShift,
                altTypeMax,
                repair,
                advantage,
                advantageSelf,
                secondTarget),
        ];
    }

    /// <inheritdoc />
    /// <remarks>
    /// Refuses a <c>validation.secondTargetRatePermille</c> key that names no verb record, at its raw key. The check runs
    /// when the set's kinds include <see cref="VerbsKind"/>; a set loaded without the verbs kind has no verb table to
    /// check against.
    /// </remarks>
    public override void Resolve(ContentSet set)
    {
        if (set.Find<WeaponsTuning>(WeaponsTuning.RecordId) is not { } tuning || !set.IsKindFile(VerbsKind.File))
        {
            return;
        }

        foreach (var rate in tuning.SecondTargetRatePermille)
        {
            if (set.Find<VerbDefinition>(rate.Verb) is null)
            {
                throw new ContentLoadException(
                    File, Member("$.validation.secondTargetRatePermille", rate.Verb), $"\"{rate.Verb}\" names no verb in {VerbsKind.File}.");
            }
        }
    }

    // Exactly three bands (W 6.3), each at least 1 and at most its cap (M1-16b WA-53: Exploit 20, the die-count bound;
    // Precision [1, 2, 3], the W 6.5 ceiling).
    private static ImmutableArray<int> Bands(ContentFile file, string field, int[]? values, int[] caps)
    {
        var array = Need(file, field, values);
        if (array.Length != 3)
        {
            throw new ContentLoadException(file.Name, field, $"there are {array.Length} entries; there are exactly 3, one per band (W 6.3).");
        }

        for (int i = 0; i < array.Length; i++)
        {
            int v = array[i];
            if (v < 1)
            {
                throw new ContentLoadException(file.Name, field, $"an entry is {v}; each is at least 1.");
            }

            if (v > caps[i])
            {
                string cap = caps[0] == caps[1] && caps[1] == caps[2]
                    ? caps[0].ToString(CultureInfo.InvariantCulture)
                    : "[" + string.Join(", ", caps.Select(c => c.ToString(CultureInfo.InvariantCulture))) + "]";
                throw new ContentLoadException(
                    file.Name, field, $"entry {i} is {v}; at most {cap}.");
            }
        }

        return [.. array];
    }

    // Level keys, whole numbers strictly ascending from "0"; values d4..d12, strictly ascending.
    private static ImmutableArray<RowDie> RowDice(ContentFile file, string field, JsonElement element)
    {
        var rows = ImmutableArray.CreateBuilder<RowDie>();
        foreach (var property in Object(file, field, element).EnumerateObject())
        {
            string at = Member(field, property.Name);
            int level = Digits(property.Name, maxLength: 4) is int n && (property.Name.Length == 1 || property.Name[0] != '0')
                ? n
                : throw new ContentLoadException(file.Name, at, $"\"{property.Name}\" is not a whole level.");
            if (rows.Count == 0 && level != 0)
            {
                throw new ContentLoadException(file.Name, field, "the first row is level \"0\".");
            }

            if (rows.Count > 0 && level <= rows[rows.Count - 1].FromLevel)
            {
                throw new ContentLoadException(file.Name, at, "the levels are strictly ascending.");
            }

            int sides = Die(property.Value)
                ?? throw new ContentLoadException(file.Name, at, "the die is one of \"d4\", \"d6\", \"d8\", \"d10\" or \"d12\".");
            if (rows.Count > 0 && sides <= rows[rows.Count - 1].Sides)
            {
                throw new ContentLoadException(file.Name, at, "the dice are strictly ascending.");
            }

            rows.Add(new RowDie(level, sides));
        }

        if (rows.Count == 0)
        {
            throw new ContentLoadException(file.Name, field, "the first row is level \"0\".");
        }

        return rows.ToImmutable();
    }

    // The sides of a die written "d4", "d6", "d8", "d10" or "d12", or null.
    private static int? Die(JsonElement value)
    {
        string? die = value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        foreach (int sides in DieSides)
        {
            if (string.Equals(die, "d" + sides.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal))
            {
                return sides;
            }
        }

        return null;
    }

    // Exactly heavy, longbow and none, in any order; heavy and longbow are integers and none is null (W 10.1).
    private static (int Heavy, int Longbow) StrengthByClass(ContentFile file, string field, JsonElement element)
    {
        int? heavy = null;
        int? longbow = null;
        bool none = false;
        foreach (var property in Object(file, field, element).EnumerateObject())
        {
            string at = Member(field, property.Name);
            switch (property.Name)
            {
                case "heavy":
                    heavy = Int(file, at, property.Value);
                    break;
                case "longbow":
                    longbow = Int(file, at, property.Value);
                    break;
                case "none":
                    none = property.Value.ValueKind == JsonValueKind.Null
                        ? true
                        : throw new ContentLoadException(file.Name, at, "strengthByClass.none is null: a none weapon has no threshold.");
                    break;
                default:
                    throw new ContentLoadException(file.Name, at, "the classes are exactly heavy, longbow and none.");
            }
        }

        if (!none)
        {
            throw new ContentLoadException(file.Name, Member(field, "none"), "the field is missing.");
        }

        return (Need(file, Member(field, "heavy"), heavy), Need(file, Member(field, "longbow"), longbow));
    }

    // Verb-id keys, each rate 0..1000, ordinal by verb. That each key names a verb is checked in Resolve.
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

    private static int Permille(ContentFile file, string field, int? value) => InRange(file, field, Need(file, field, value), 0, 1000);

    private static int InRange(ContentFile file, string field, int value, int min, int max) =>
        value >= min && value <= max
            ? value
            : throw new ContentLoadException(file.Name, field, $"the value is {value}; it is {min} to {max}.");

    private static int AtLeast(ContentFile file, string field, int? value, int min)
    {
        int v = Need(file, field, value);
        return v >= min ? v : throw new ContentLoadException(file.Name, field, $"the value is {v}; it is at least {min}.");
    }

    private sealed class WeaponsDto
    {
        [JsonPropertyName("exploitDiceByBand")] public int[]? ExploitDiceByBand { get; set; }
        [JsonPropertyName("precisionLaunchers")] public PrecisionDto? PrecisionLaunchers { get; set; }
        [JsonPropertyName("monsterRowDie")] public JsonElement MonsterRowDie { get; set; }
        [JsonPropertyName("strengthByClass")] public JsonElement StrengthByClass { get; set; }
        [JsonPropertyName("forcedMoveCapPerHit")] public int? ForcedMoveCapPerHit { get; set; }
        [JsonPropertyName("reachMax")] public int? ReachMax { get; set; }
        [JsonPropertyName("hookShiftSteps")] public int? HookShiftSteps { get; set; }
        [JsonPropertyName("altDamageTypeFamiliesMax")] public int? AltDamageTypeFamiliesMax { get; set; }
        [JsonPropertyName("notchedRepairDifficulty")] public int? NotchedRepairDifficulty { get; set; }
        [JsonPropertyName("validation")] public ValidationDto? Validation { get; set; }
    }

    private sealed class PrecisionDto
    {
        [JsonPropertyName("enabled")] public bool? Enabled { get; set; }
        [JsonPropertyName("byBand")] public int[]? ByBand { get; set; }
    }

    private sealed class ValidationDto
    {
        [JsonPropertyName("exploitAdvantageRatePermille")] public int? ExploitAdvantageRatePermille { get; set; }
        [JsonPropertyName("exploitAdvantageRateSelfPermille")] public int? ExploitAdvantageRateSelfPermille { get; set; }
        [JsonPropertyName("secondTargetRatePermille")] public JsonElement SecondTargetRatePermille { get; set; }
    }
}
