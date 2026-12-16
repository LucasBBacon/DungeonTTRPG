using System.Collections.Immutable;
using Dungeon.Core.Canonical;
using Dungeon.Core.Damage;

namespace Dungeon.Core.Items;

/// <summary>An armour family's category (AR 6.2, AR 16.1). Armour training is compared against it (AR 7.2).</summary>
public enum ArmourCategory
{
    /// <summary>Light armour: <c>valueByCategory.light</c>, full Dexterity.</summary>
    Light,

    /// <summary>Medium armour: <c>valueByCategory.medium</c>, Dexterity capped at <c>mediumDexCap</c>.</summary>
    Medium,

    /// <summary>Heavy armour: <c>valueByCategory.heavy</c>, no Dexterity.</summary>
    Heavy,
}

/// <summary>
/// The Strength class an armour or shield family declares (AR 16.1): the threshold itself is read from <c>armour.json</c>
/// (<see cref="ArmourTuning.Threshold"/>), never written on the family or the item. Its own enum, not
/// <see cref="WeaponStrengthClass"/>, which has no <see cref="HeavyPlus"/> (M1-17a lead's call 6).
/// </summary>
public enum ArmourStrengthClass
{
    /// <summary>No threshold.</summary>
    None,

    /// <summary>The heavy threshold (<c>strengthByClass.heavy</c>).</summary>
    Heavy,

    /// <summary>The heavy-plus threshold (<c>strengthByClass.heavyPlus</c>).</summary>
    HeavyPlus,
}

/// <summary>
/// A shield's kind (AR 10.1). M1 has only <see cref="Shield"/> (M1-17a lead's call 8): the buckler and the reliquary
/// arrive in M2, the tower shield Later.
/// </summary>
public enum ShieldKind
{
    /// <summary>The shield (<c>shieldAc.shield</c>).</summary>
    Shield,
}

/// <summary>
/// An armour family's facts (AR 16.1; M1-17a lead's call 6), on <see cref="FamilyDefinition.Armour"/>:
/// <see cref="Category"/> (required; armour training is compared against it, AR 7.2, so there is no stored
/// <c>training</c>), <see cref="StrengthClass"/> (required; <c>none</c> is explicit) and <see cref="Verb"/>, the one armour
/// verb (<c>averb.*</c>) the family's items carry. <see cref="Verb"/> is optional at load: AR 17.1 rule 1 is a static
/// check, so its failing fixture loads. The armour value, the Dexterity mode, the threshold, Clatter, Weighty and Stiff are
/// derived from <c>armour.json</c> and never written here (AR 16.1).
/// </summary>
public sealed record ArmourFamilyFacts(ArmourCategory Category, ArmourStrengthClass StrengthClass, string? Verb) : ICanonical
{
    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(3);
        w.Enum(0, Category);
        w.Enum(1, StrengthClass);
        w.OptionalString(2, Verb);
        w.EndRecord();
    }
}

/// <summary>
/// A shield family's facts (AR 16.1; M1-17a lead's calls 6 and 7), on <see cref="FamilyDefinition.Shield"/>: its
/// <see cref="StrengthClass"/> only (required; <c>none</c> is explicit). The shield's kind and bash sit on the item.
/// </summary>
public sealed record ShieldFamilyFacts(ArmourStrengthClass StrengthClass) : ICanonical
{
    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(1);
        w.Enum(0, StrengthClass);
        w.EndRecord();
    }
}

/// <summary>
/// An armour item's sub-record (AR 16.1; M1-17a Task 4), on <see cref="ItemDefinition.Armour"/>, present exactly on
/// armour (<see cref="ItemRules"/> rule 10): <c>armour{armourCategory, verb}</c>, both required. Each must equal its
/// family's (<see cref="ArmourFamilyFacts"/>, "must equal", AR 16.1; lead's call 9); <c>ItemsKind.Resolve</c> refuses a
/// difference. No value key is written here: the armour value, the Dexterity mode, the threshold, Clatter, Weighty and
/// Stiff are derived from <c>armour.json</c> (AR 16.1; AR 17.1 rule 3).
/// </summary>
public sealed record ArmourItem(ArmourCategory Category, string Verb) : ICanonical
{
    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(2);
        w.Enum(0, Category);
        w.String(1, Verb);
        w.EndRecord();
    }
}

/// <summary>
/// A shield's bash (AR 10.2; M1-17a Task 4): <c>bash{dice, damageType, riderFlag?, verb}</c>. <see cref="Dice"/> is one
/// die group, read as a weapon's is; <see cref="Verb"/> names a weapon verb (<c>verb.*</c>). <c>riderFlag</c> is refused
/// unless false (W-9), so it is not stored.
/// </summary>
public sealed record ShieldBash(ImmutableArray<WeaponDice> Dice, DamageType DamageType, string Verb) : ICanonical
{
    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(3);
        w.List(0, Dice, (iw, d) => iw.String(0, d.ToString()));
        w.Enum(1, DamageType);
        w.String(2, Verb);
        w.EndRecord();
    }
}

/// <summary>
/// A shield item's sub-record (AR 10.1–10.2; M1-17a lead's calls 7 and 8), on <see cref="ItemDefinition.Shield"/>,
/// present exactly on a shield (<see cref="ItemRules"/> rule 11): <c>shield{kind, bash?}</c>. The kind and the bash sit
/// on the item, the Strength class on the family (<see cref="ShieldFamilyFacts"/>). A <see cref="ShieldKind.Shield"/>
/// has a <see cref="Bash"/> (AR 10.2).
/// </summary>
public sealed record ShieldItem(ShieldKind Kind, ShieldBash? Bash) : ICanonical
{
    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(2);
        w.Enum(0, Kind);
        w.OptionalRecord(1, Bash);
        w.EndRecord();
    }
}
