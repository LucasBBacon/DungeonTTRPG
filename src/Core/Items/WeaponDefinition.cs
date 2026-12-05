using System.Collections.Immutable;
using System.Globalization;
using Dungeon.Core.Canonical;
using Dungeon.Core.Content;

namespace Dungeon.Core.Items;

/// <summary>
/// A weapon die group, <c>NdS</c> (W 20.1): <see cref="Count"/> dice of <see cref="Sides"/> sides. Sides are one of 4, 6,
/// 8, 10 or 12 (<see cref="IsWeaponSides"/>); the loader refuses any other. <see cref="ToString"/> gives <c>"1d8"</c>, the
/// form written in data and in the canonical bytes.
/// </summary>
public readonly record struct WeaponDice(int Count, int Sides)
{
    /// <summary>True if <paramref name="sides"/> is a weapon die size: 4, 6, 8, 10 or 12.</summary>
    public static bool IsWeaponSides(int sides) => sides is 4 or 6 or 8 or 10 or 12;

    /// <summary>The die group as written in data: <c>"1d8"</c>.</summary>
    public override string ToString() =>
        Count.ToString(CultureInfo.InvariantCulture) + "d" + Sides.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// A required weapon die group at <paramref name="field"/>: read by <see cref="ContentJson.Dice"/> (the one dice parser),
    /// then refused at the same path unless its sides are a weapon die size.
    /// </summary>
    internal static WeaponDice Read(ContentFile file, string field, string? text)
    {
        var (count, sides) = ContentJson.Dice(file, field, text);
        return IsWeaponSides(sides)
            ? new WeaponDice(count, sides)
            : throw new ContentLoadException(file.Name, field, $"a weapon die has 4, 6, 8, 10 or 12 sides, not {sides}.");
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
