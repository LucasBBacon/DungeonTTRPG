using System;
using System.Collections.Immutable;

namespace Dungeon.Core.Items;

/// <summary>
/// The code tables the property records are read against (M1-16e-1 lead's calls 12 and 16): Quickdraw's id, the ids of
/// the qualitative verb signatures (M1-16e-2 lead's call 13), the properties carried out of M1 and the rarity budgets. The item loader reads them from Task 3.
/// M1-17d-1 adds the table-to-category matrix (<see cref="Carries"/>, <see cref="Categories"/>; lead's call 1) and the
/// ids of Fitted and Muffled.
/// </summary>
public static class PropertyRules
{
    /// <summary>Quickdraw (W 18.2), which never sits on an item with a <c>type</c> property (W 21.1 rule 11).</summary>
    public const string QuickdrawId = "prop.quickdraw";

    /// <summary>Forestroke (W 18.2), read by id: the first attack made with the item each fight has advantage (M1-16e-3).</summary>
    public const string ForestrokeId = "prop.forestroke";

    /// <summary>Wide Cleave (W 18.4), read by id: a Cleave b1 may take its second target next to the wielder too.</summary>
    public const string WideCleaveId = "prop.wide_cleave";

    /// <summary>Paired Throw (W 18.4), read by id: an off-hand Nick throw drops the ranged-in-melee disadvantage.</summary>
    public const string PairedThrowId = "prop.paired_throw";

    /// <summary>Short Grip (W 18.4), read by id: a Receive weapon may thrust at an adjacent unit, with disadvantage.</summary>
    public const string ShortGripId = "prop.short_grip";

    /// <summary>Driving (W 18.4), read by id: after a push, the wielder steps into the vacated square.</summary>
    public const string DrivingId = "prop.driving";

    /// <summary>
    /// Kiter's Step (W 18.2; M1-16e-4 owner answer 30), read by id: a party reaction that, after a hostile's own step
    /// makes it adjacent, steps the holder 1 square without provoking. The policy key, frame candidate and pool key.
    /// </summary>
    public const string KitersStepId = "prop.kiters_step";

    /// <summary>
    /// Lunging (W 18.2; owner answers 22 and 31), read by id: a free command spends a charge and grants a turn-scoped
    /// free move of <see cref="LungingSquares"/> squares at a named target.
    /// </summary>
    public const string LungingId = "prop.lunging";

    /// <summary>The squares a Lunging grant gives (W 18.2): the most <c>LungingGrant.Used</c> can reach.</summary>
    public const int LungingSquares = 2;

    /// <summary>Fitted (AR 14.2), read by id: heavy armour with no Strength threshold (AR 7.1).</summary>
    public const string FittedId = "prop.fitted";

    /// <summary>Muffled (AR 14.3), read by id: heavy armour with no Clatter (AR 7.3); never on the same item as Fitted.</summary>
    public const string MuffledId = "prop.muffled";

    /// <summary>
    /// Low Stance (AR 14.4), read only through <c>Armour.SignatureOn</c> (M1-17f-1 lead's call 16): a Shove never pushes
    /// the wearer.
    /// </summary>
    public const string LowStanceId = "prop.low_stance";

    /// <summary>
    /// Ghost Step (AR 14.4), read only through <c>Armour.GhostStepOn</c> and <c>Armour.SignatureOn</c> (M1-17f-2 lead's
    /// call 6): Supple widened to Receive attacks.
    /// </summary>
    public const string GhostStepId = "prop.ghost_step";

    /// <summary>
    /// Double Ring (AR 14.4), read only on <c>Armour.GearPreventionOf</c>'s key line through <c>Armour.SignatureOn</c>
    /// (M1-17g-1 lead's call 7): Ringed twice per fight (three times at band 3), its own <c>fight</c> pool.
    /// </summary>
    public const string DoubleRingId = "prop.double_ring";

    /// <summary>
    /// Forewarned (AR 14.2), read by id with its <c>fightStart</c> window (M1-17f-2): attack rolls against the wearer have
    /// disadvantage until its first own turn, inside the roll-mode cap (<c>Armour.GearRollMode</c>).
    /// </summary>
    public const string ForewarnedId = "prop.forewarned";

    /// <summary>
    /// Hailguard (AR 14.5), read by id (M1-17f-2 lead's calls 15-17): a ranged weapon attack roll by a non-minion against
    /// the holder of the shield in its active off hand has disadvantage, inside the roll-mode cap's charges tier
    /// (<c>Armour.HailguardOf</c>), spending one charge of this pool when it applies. Also the policy key of its automatic
    /// gear policy (<see cref="PropertyDefinition.Policy"/>).
    /// </summary>
    public const string HailguardId = "prop.hailguard";

    /// <summary>
    /// Unbowed (AR 14.2), read by id at the gear step (<c>Armour.GearPreventionOf</c>; M1-17g-1): Prone that would land on
    /// the wearer does not, spending one charge. Also the policy key of its automatic gear policy (<c>always</c>,
    /// <c>nonMinion</c>; owner answers OQ2 (a), OQ3 (b)).
    /// </summary>
    public const string UnbowedId = "prop.unbowed";

    /// <summary>
    /// Adamant (AR 14.2), read by id in <c>Armour.CritDowngraders</c> (M1-17g-2): at W 7.5 step 6 a critical hit against
    /// the wearer becomes a normal hit, spending one charge (AR 8.1 rule 7, step 3). Also the policy key of its automatic
    /// gear policy (<c>always</c>, <c>nonMinion</c>; owner answers OQ2 (a), OQ3 (b) of M1-17g-1).
    /// </summary>
    public const string AdamantId = "prop.adamant";

    /// <summary>
    /// The properties carried out of M1 (owner answer 18; lead's call 12), ordinal: the six Edge records, Parrying,
    /// Ricochet, Fan Throw, Lunge Guard, Deflect and Driving Graze (M2), and Reaping (M3). Each has a record; an M1 item
    /// holding one is refused. A code list, never a record field.
    /// </summary>
    public static ImmutableArray<string> NotInM1 { get; } =
    [
        "prop.deflect",
        "prop.driving_graze",
        "prop.edge_acid",
        "prop.edge_cold",
        "prop.edge_fire",
        "prop.edge_lightning",
        "prop.edge_necrotic",
        "prop.edge_radiant",
        "prop.fan_throw",
        "prop.lunge_guard",
        "prop.parrying",
        "prop.reaping",
        "prop.ricochet",
    ];

    /// <summary>
    /// Why an item of <paramref name="category"/> may not hold <paramref name="property"/> by its table (M1-17d-1 lead's
    /// calls 1 and 9; AR 14.1-14.5, AR-50), or null when it may. <paramref name="carrierVerb"/> is the item's
    /// <c>weapon.verb</c>, <c>armour.verb</c> or <c>shield.bash.verb</c> (null for a shield with no bash). A weapon takes
    /// <c>weaponMinor</c>, <c>weaponMajor</c> and its verb's signatures; armour takes <c>armourMinor</c>,
    /// <c>armourMajor</c> and its armour verb's signatures; a shield takes <c>shieldMinor</c>, its bash verb's signatures
    /// and a weapon-table property with <c>eligible.shields</c>. The reason has no leading id and no final period.
    /// </summary>
    internal static string? Carries(ItemCategory category, PropertyDefinition property, string? carrierVerb)
    {
        ArgumentNullException.ThrowIfNull(property);
        var table = property.Table;
        string tableName = Lower(table);
        bool weaponTable = table is PropertyTable.WeaponMinor or PropertyTable.WeaponMajor;
        switch (category)
        {
            case ItemCategory.Weapon:
                return weaponTable ? null
                    : table == PropertyTable.Verb ? Signature(property, carrierVerb, "this weapon's verb")
                    : $"is a property of the {tableName} table; a weapon takes weaponMinor, weaponMajor or verb";
            case ItemCategory.Armour:
                return table is PropertyTable.ArmourMinor or PropertyTable.ArmourMajor ? null
                    : table == PropertyTable.Averb ? Signature(property, carrierVerb, "this armour's verb")
                    : $"is a property of the {tableName} table; armour takes armourMinor, armourMajor or averb";
            case ItemCategory.Shield:
                if (table == PropertyTable.ShieldMinor)
                {
                    return null;
                }

                if (table == PropertyTable.Verb)
                {
                    return carrierVerb is null
                        ? $"is a signature of {property.Verb}; this shield has no bash"
                        : Signature(property, carrierVerb, "this shield's bash verb");
                }

                if (weaponTable)
                {
                    return property.Eligible?.Shields == true ? null : $"is a property of the {tableName} table not eligible on a shield";
                }

                return $"is a property of the {tableName} table; a shield takes shieldMinor, its bash verb's signatures or a shield-eligible weapon property";
            default:
                return "sits only on a weapon, armour or shield";
        }
    }

    /// <summary>
    /// The item categories <see cref="Carries"/> can accept <paramref name="property"/> on, ordinal by enum value: a
    /// weapon table gives weapon, and shield too with <c>eligible.shields</c>; <c>verb</c> gives weapon and shield; the
    /// armour tables and <c>averb</c> give armour; <c>shieldMinor</c> gives shield.
    /// </summary>
    internal static ImmutableArray<ItemCategory> Categories(PropertyDefinition property)
    {
        ArgumentNullException.ThrowIfNull(property);
        return property.Table switch
        {
            PropertyTable.WeaponMinor or PropertyTable.WeaponMajor => property.Eligible?.Shields == true
                ? [ItemCategory.Weapon, ItemCategory.Shield]
                : [ItemCategory.Weapon],
            PropertyTable.Verb => [ItemCategory.Weapon, ItemCategory.Shield],
            PropertyTable.ArmourMinor or PropertyTable.ArmourMajor or PropertyTable.Averb => [ItemCategory.Armour],
            PropertyTable.ShieldMinor => [ItemCategory.Shield],
            _ => throw new ArgumentOutOfRangeException(nameof(property), property.Table, "Unknown property table."),
        };
    }

    // A verb-table record's reason: null when its verb is the carrier's.
    private static string? Signature(PropertyDefinition property, string? carrierVerb, string carrier) =>
        string.Equals(property.Verb, carrierVerb, StringComparison.Ordinal)
            ? null
            : $"is a signature of {property.Verb}; {carrier} is {carrierVerb}";

    private static string Lower(PropertyTable table)
    {
        string name = table.ToString();
        return char.ToLowerInvariant(name[0]) + name.Substring(1);
    }

    /// <summary>
    /// The property budget of <paramref name="rarity"/> (ITEMS 12.5): Mundane 0, Common 1, Uncommon 2, Rare 3, Very rare
    /// 4. A code table until the rarity tuning moves it into <c>inventory.json</c> (M1-33 or M2).
    /// </summary>
    public static int Budget(Rarity rarity) => rarity switch
    {
        Rarity.Mundane => 0,
        Rarity.Common => 1,
        Rarity.Uncommon => 2,
        Rarity.Rare => 3,
        Rarity.VeryRare => 4,
        _ => throw new ArgumentOutOfRangeException(nameof(rarity), rarity, "Unknown rarity."),
    };
}
