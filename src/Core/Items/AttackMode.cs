using System;

namespace Dungeon.Core.Items;

/// <summary>
/// How an attack is made (WA-4): the four input modes. Reach and launcher follow from the weapon, never from the mode, so
/// a melee-mode attack with a launcher is a shot. Combat reads it (the weapon attack's mode, M1-16b-2).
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

/// <summary>The command log's spelling of an <see cref="AttackMode"/>: its lower-camel name, matched exactly.</summary>
internal static class AttackModes
{
    internal static string Name(AttackMode mode) => mode switch
    {
        AttackMode.Melee => "melee",
        AttackMode.Throw => "throw",
        AttackMode.Improvised => "improvised",
        AttackMode.Unarmed => "unarmed",
        _ => throw new ArgumentOutOfRangeException(nameof(mode)),
    };

    /// <summary>Reads a name written by <see cref="Name"/>; any other text, a number included, is refused.</summary>
    internal static bool TryParse(string text, out AttackMode mode)
    {
        switch (text)
        {
            case "melee": mode = AttackMode.Melee; return true;
            case "throw": mode = AttackMode.Throw; return true;
            case "improvised": mode = AttackMode.Improvised; return true;
            case "unarmed": mode = AttackMode.Unarmed; return true;
            default: mode = default; return false;
        }
    }
}
