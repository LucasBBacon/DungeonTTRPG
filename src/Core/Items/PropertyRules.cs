using System;
using System.Collections.Immutable;

namespace Dungeon.Core.Items;

/// <summary>
/// The code tables the property records are read against (M1-16e-1 lead's calls 12 and 16): Quickdraw's id, the ids of
/// the qualitative verb signatures (M1-16e-2 lead's call 13), the properties carried out of M1 and the rarity budgets. The item loader reads them from Task 3.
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
