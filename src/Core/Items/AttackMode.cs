namespace Dungeon.Core.Items;

/// <summary>
/// How an attack is made (WA-4): the four input modes. Reach and launcher follow from the weapon, never from the mode, so
/// a melee-mode attack with a launcher is a shot. No combat code reads this until M1-16b-2.
/// </summary>
public enum AttackMode
{
    /// <summary>The weapon's own attack, at its reach or range.</summary>
    Melee,

    /// <summary>A throw of a weapon that has a thrown range.</summary>
    Throw,

    /// <summary>A weapon used as a club (W 13).</summary>
    Improvised,

    /// <summary>The unarmed strike (W 13); ignores what is held.</summary>
    Unarmed,
}
