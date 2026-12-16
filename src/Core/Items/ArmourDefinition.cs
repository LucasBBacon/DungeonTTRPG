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
