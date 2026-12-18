using System;

namespace Dungeon.Core.Items;

/// <summary>
/// How an attack is made (WA-4): the five input modes <c>act.attack</c> takes (W 7.5 step 1): melee, throw, improvised,
/// unarmed and, from M1-17d-2, the shield bash (AR 10.2). Reach and launcher follow from the weapon, never from the mode, so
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

    /// <summary>The shield bash (AR 10.2) with the active set's off-hand shield; ignores the main hand.</summary>
    Bash,
}

/// <summary>
/// What an attack is, once the weapon and the distance are read (M1-16b-2 plan call 1): the kind <c>WeaponAttack.Source</c>
/// selects from an <see cref="AttackMode"/> input. A melee input with a launcher is <see cref="Launcher"/>, a melee input at
/// distance 2 or more is <see cref="Reach"/>, and the haft strike is <see cref="Improvised"/>. Attack roles live in <see cref="AttackRole"/>.
/// </summary>
public enum AttackKind
{
    /// <summary>A melee weapon's attack at distance 1.</summary>
    Melee,

    /// <summary>A melee weapon's attack at distance 2 or more, within its reach.</summary>
    Reach,

    /// <summary>A throw of a weapon with a thrown range.</summary>
    Throw,

    /// <summary>A launcher's shot.</summary>
    Launcher,

    /// <summary>A weapon used as a club (W 13), the haft strike included.</summary>
    Improvised,

    /// <summary>The unarmed strike (W 13).</summary>
    Unarmed,

    /// <summary>
    /// A shield bash (AR 10.2): the active set's off-hand shield, Strength to hit and damage, its own die and type; never an
    /// off-hand attack, never Exploit.
    /// </summary>
    Bash,
}

/// <summary>
/// Which of a unit's attacks a weapon attack is (M1-16c-2 plan call 10): the <see cref="Primary"/> attack, the
/// <see cref="OffHand"/> attack, or <see cref="Cleave"/>'s second blow, an <see cref="Opportunity"/> attack or a <see cref="Receive"/> (M1-16d).
/// </summary>
public enum AttackRole
{
    /// <summary>The attack the unit declared.</summary>
    Primary,

    /// <summary>The off-hand attack (W 11.3).</summary>
    OffHand,

    /// <summary>Cleave's second attack (W 7.2).</summary>
    Cleave,

    /// <summary>An opportunity attack, a reaction made as a unit leaves a threatened square (M1-16d-1).</summary>
    Opportunity,

    /// <summary>A Receive, the reaction of a held Receive posture (M1-16d-2).</summary>
    Receive,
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
        AttackMode.Bash => "bash",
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
            case "bash": mode = AttackMode.Bash; return true;
            default: mode = default; return false;
        }
    }
}
