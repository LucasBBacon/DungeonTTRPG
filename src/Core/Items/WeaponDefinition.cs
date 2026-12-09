using System.Collections.Immutable;
using System.Globalization;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Canonical;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;

namespace Dungeon.Core.Items;

/// <summary>
/// A weapon die group, <c>NdS</c> (W 20.1): <see cref="Count"/> dice of <see cref="Sides"/> sides. Sides are one of 4, 6,
/// 8, 10 or 12 (<see cref="IsWeaponSides"/>); the loader refuses any other. <see cref="ToString"/> gives <c>"1d8"</c>, the
/// form written in data and in the canonical bytes.
/// </summary>
public readonly record struct WeaponDice(int Count, int Sides)
{
    /// <summary>
    /// The most dice one weapon die group may roll: the M1-11 damage-part bound, <see cref="AbilityUse.MaxPartDice"/>, so an
    /// attack's weapon part always passes the preview's part check (M1-16b WA-53).
    /// </summary>
    public const int MaxDiceCount = AbilityUse.MaxPartDice;

    /// <summary>True if <paramref name="sides"/> is a weapon die size: 4, 6, 8, 10 or 12.</summary>
    public static bool IsWeaponSides(int sides) => sides is 4 or 6 or 8 or 10 or 12;

    /// <summary>The die group as written in data: <c>"1d8"</c>.</summary>
    public override string ToString() =>
        Count.ToString(CultureInfo.InvariantCulture) + "d" + Sides.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// A required weapon die group at <paramref name="field"/>: read by <see cref="ContentJson.Dice"/> (the one dice parser),
    /// then refused at the same path unless its sides are a weapon die size and its count is at most <see cref="MaxDiceCount"/>.
    /// </summary>
    internal static WeaponDice Read(ContentFile file, string field, string? text)
    {
        var (count, sides) = ContentJson.Dice(file, field, text);
        if (!IsWeaponSides(sides))
        {
            throw new ContentLoadException(file.Name, field, $"a weapon die has 4, 6, 8, 10 or 12 sides, not {sides}.");
        }

        return count <= MaxDiceCount
            ? new WeaponDice(count, sides)
            : throw new ContentLoadException(file.Name, field, $"a weapon die group has at most {MaxDiceCount} dice, not {count}.");
    }
}

/// <summary>How many hands a weapon takes (W 20.1): written lower-camel in JSON (<c>"versatile"</c>).</summary>
public enum WeaponHands
{
    /// <summary>One hand.</summary>
    OneHanded,

    /// <summary>One hand, or two for <see cref="WeaponDefinition.VersatileDice"/>.</summary>
    Versatile,

    /// <summary>Both hands; the item's slot is <see cref="EquipSlot.TwoHand"/> (<see cref="ItemRules"/> rule 8).</summary>
    TwoHanded,
}

/// <summary>
/// An item's <c>weapon{}</c> block (W 20.1; M1-16a plan call 2): its dice, the versatile dice (exactly when
/// <see cref="Hands"/> is <see cref="WeaponHands.Versatile"/>), its damage type and an optional other type, the rider flag,
/// its hands, the chassis facts <see cref="Light"/> and <see cref="Finesse"/> (W 10.2: fields, never tags), exactly one of
/// <see cref="Reach"/> (melee, with <see cref="MinReach"/>, 1 unless written) and <see cref="Range"/> (a launcher), a
/// thrown range (melee only), <see cref="Loading"/> and <see cref="PointBlank"/> (launchers only), and the one verb it
/// carries. Training, the Strength threshold and the attack ability are never stored on an item (W 20.1, W 10.1).
/// </summary>
public sealed record WeaponDefinition(
    ImmutableArray<WeaponDice> Dice,
    WeaponDice? VersatileDice,
    DamageType DamageType,
    DamageType? AltDamageType,
    bool RiderFlag,
    WeaponHands Hands,
    bool Light,
    bool Finesse,
    int? Reach,
    int? MinReach,
    int? Range,
    int? ThrownRange,
    bool Loading,
    bool PointBlank,
    string Verb) : ICanonical
{
    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(15);
        w.List(0, Dice, (iw, d) => iw.String(0, d.ToString()));
        w.OptionalString(1, VersatileDice?.ToString());
        w.Enum(2, DamageType);
        w.OptionalString(3, AltDamageType?.ToString());
        w.Bool(4, RiderFlag);
        w.Enum(5, Hands);
        w.Bool(6, Light);
        w.Bool(7, Finesse);
        w.OptionalInt32(8, Reach);
        w.OptionalInt32(9, MinReach);
        w.OptionalInt32(10, Range);
        w.OptionalInt32(11, ThrownRange);
        w.Bool(12, Loading);
        w.Bool(13, PointBlank);
        w.String(14, Verb);
        w.EndRecord();
    }
}

/// <summary>A weapon family's training (W 20.1): written lower-camel in JSON (<c>"martial"</c>).</summary>
public enum WeaponTraining
{
    /// <summary>Simple weapons.</summary>
    Simple,

    /// <summary>Martial weapons.</summary>
    Martial,

    /// <summary>Exotic weapons.</summary>
    Exotic,
}

/// <summary>
/// A family's improvised attack (W 13): its dice, and whether it is the haft strike. It is always bludgeoning, reach 1 and
/// Strength, so those are not stored.
/// </summary>
public sealed record ImprovisedAttack(ImmutableArray<WeaponDice> Dice, bool HaftStrike) : ICanonical
{
    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(2);
        w.List(0, Dice, (iw, d) => iw.String(0, d.ToString()));
        w.Bool(1, HaftStrike);
        w.EndRecord();
    }
}

/// <summary>A focus family's tradition (W-6): written lower-camel in JSON (<c>"arcane"</c>).</summary>
public enum FocusTradition
{
    /// <summary>Arcane.</summary>
    Arcane,

    /// <summary>Divine.</summary>
    Divine,

    /// <summary>Presence.</summary>
    Presence,

    /// <summary>Any tradition.</summary>
    Any,
}

/// <summary>The hands a focus takes (W-6: off, main, two): written lower-camel in JSON (<c>"off"</c>).</summary>
public enum FocusHands
{
    /// <summary>The off hand.</summary>
    Off,

    /// <summary>The main hand.</summary>
    Main,

    /// <summary>Both hands.</summary>
    Two,
}

/// <summary>A focus family's facts (W-6): its tradition and its hands. <c>focusVerb</c> and the focus weapon are M2.</summary>
public sealed record FocusFacts(FocusTradition Tradition, FocusHands Hands) : ICanonical
{
    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(2);
        w.Enum(0, Tradition);
        w.Enum(1, Hands);
        w.EndRecord();
    }
}
