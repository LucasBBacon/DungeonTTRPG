using System;

namespace Dungeon.Core.Items;

/// <summary>
/// W-17 and the band value (M1-16a plan call 8; W 15.1, W 17), which M1-22 reads when it checks monster records (W 21.1
/// rule 6). All pure and in integer permille. The band bounds are the ENM 6.2 row band, an input: the row's damage per hit is
/// in <c>MonsterTuning</c> (<c>monsters/tuning.json</c>), and M1-22b adds the bands there. The Precision term (W 6.5) is built
/// (lead's call 14): it is 0 while the tuning disables it.
/// </summary>
public static class MonsterWeapons
{
    /// <summary>The Graze verb, whose term <see cref="BandEvPermille"/> adds for a Strength-rolled attack.</summary>
    public const string GrazeVerb = "verb.graze";

    /// <summary>
    /// The id prefix of a natural attack record (W 17.10; ruling 1): such a record needs a <see cref="MonsterAttackProfile"/>
    /// with a <see cref="NaturalAttack"/>, is trained, and never takes Exploit (owner answer 4).
    /// </summary>
    public const string NaturalPrefix = "natural.";

    /// <summary>The W-17 waiver's band value: a level 0 minion's d4 with flat 0 and no other term (W:1302-1305).</summary>
    public const long WaiverEvPermille = 2500;

    /// <summary>
    /// One die size smaller (W 17: minions): 12 → 10 → 8 → 6 → 4, and 4 stays 4. Throws
    /// <see cref="ArgumentOutOfRangeException"/> for any other value.
    /// </summary>
    public static int SmallerDie(int sides) => sides switch
    {
        12 => 10,
        10 => 8,
        8 => 6,
        6 or 4 => 4,
        _ => throw new ArgumentOutOfRangeException(nameof(sides), sides, "A weapon die has 4, 6, 8, 10 or 12 sides."),
    };

    /// <summary>
    /// The one die a monster rolls with <paramref name="weapon"/> at <paramref name="level"/> (W 17): the smaller of the
    /// largest die the grip uses and the row die, then one size smaller for a minion. The grip uses
    /// <see cref="WeaponDefinition.VersatileDice"/> when the weapon is versatile and the off hand is empty (any off-hand
    /// item blocks it, as <see cref="Weapons.DamageDice"/> reads it), else <see cref="WeaponDefinition.Dice"/> (W 17.1).
    /// </summary>
    public static int Die(WeaponsTuning tuning, WeaponDefinition weapon, int level, bool minion, bool offHandEmpty)
    {
        ArgumentNullException.ThrowIfNull(tuning);
        ArgumentNullException.ThrowIfNull(weapon);

        int largest;
        if (weapon.Hands == WeaponHands.Versatile && offHandEmpty && weapon.VersatileDice is { } versatile)
        {
            largest = versatile.Sides;
        }
        else
        {
            largest = 0;
            foreach (var die in weapon.Dice)
            {
                largest = Math.Max(largest, die.Sides);
            }
        }

        int sides = Math.Min(largest, tuning.RowDieSides(level));
        return minion ? SmallerDie(sides) : sides;
    }

    /// <summary>
    /// The die a natural attack rolls at <paramref name="level"/> (W 17.10): the row die, one size smaller for a minion.
    /// <c>WeaponAttack.Source</c> reads it for a <see cref="MonsterAttackProfile"/> with a <see cref="NaturalAttack"/>
    /// (M1-16b-2, ruling 1): one die, the profile's flat and no ability term. Natural attacks count as trained without
    /// asking <see cref="Training.IsTrained"/>, and never take Exploit, even when the record declares Dexterity: the
    /// Exploit gate tests the <see cref="NaturalPrefix"/> id (owner answer 4).
    /// </summary>
    public static int NaturalDie(WeaponsTuning tuning, int level, bool minion)
    {
        ArgumentNullException.ThrowIfNull(tuning);
        int sides = tuning.RowDieSides(level);
        return minion ? SmallerDie(sides) : sides;
    }

    /// <summary>
    /// The band value of one attack, in permille, at <paramref name="level"/> (W 15.1; plan call 8): the die average
    /// <c>(sides + 1) × 500</c>; the flat <c>flat × 1000</c>; Exploit when Dexterity-rolled,
    /// <c>ExploitDiceAt(level) × FloorDiv(rate × (sides + 1), 2)</c> at the self-advantage rate if
    /// <paramref name="selfAdvantage"/>, else the ordinary rate; a second target <c>FloorDiv(rate × (sides + 1), 2)</c> when
    /// <paramref name="verb"/> has a <see cref="WeaponsTuning.SecondTargetRatePermille"/> entry; Precision, when the attack
    /// is Dexterity-rolled and <paramref name="launcher"/>, <c>PrecisionAt(level) × 1000</c>, flat and not doubled (lead's
    /// call 14); and Graze, when the verb is
    /// <see cref="GrazeVerb"/>, the attack is Strength-rolled and <paramref name="strength"/> is positive,
    /// <c>FloorDiv(strength × (1000 − hit) × 1000, hit)</c>. Only Graze reads <paramref name="hitPermille"/>; it throws
    /// <see cref="ArgumentOutOfRangeException"/> outside 1..1000.
    /// </summary>
    public static long BandEvPermille(
        WeaponsTuning tuning,
        int level,
        int dieSides,
        int flat,
        string? verb,
        bool dexterityRolled,
        bool launcher,
        bool selfAdvantage,
        int strength,
        int hitPermille)
    {
        ArgumentNullException.ThrowIfNull(tuning);
        if (hitPermille < 1 || hitPermille > 1000)
        {
            throw new ArgumentOutOfRangeException(nameof(hitPermille), hitPermille, "A hit chance is 1 to 1000 permille.");
        }

        checked
        {
            long sidesPlusOne = dieSides + 1L;
            long ev = (sidesPlusOne * 500) + (flat * 1000L);

            if (dexterityRolled)
            {
                long rate = selfAdvantage ? tuning.ExploitAdvantageRateSelfPermille : tuning.ExploitAdvantageRatePermille;
                ev += tuning.ExploitDiceAt(level) * IntMath.FloorDiv(rate * sidesPlusOne, 2L);
            }

            if (dexterityRolled && launcher)
            {
                ev += checked(tuning.PrecisionAt(level) * 1000L);
            }

            foreach (var entry in tuning.SecondTargetRatePermille)
            {
                if (string.Equals(entry.Verb, verb, StringComparison.Ordinal))
                {
                    ev += IntMath.FloorDiv(entry.Permille * sidesPlusOne, 2L);
                }
            }

            if (string.Equals(verb, GrazeVerb, StringComparison.Ordinal) && !dexterityRolled && strength > 0)
            {
                ev += IntMath.FloorDiv((long)strength * (1000 - hitPermille) * 1000, hitPermille);
            }

            return ev;
        }
    }

    /// <summary>W 21.1 rule 6's first half: a monster weapon's flat is at least 0.</summary>
    public static bool FlatOk(int flat) => flat >= 0;

    /// <summary>
    /// W 21.1 rule 6's second half: <paramref name="evPermille"/> lies inside the row band, inclusive, or the attack is the
    /// W-17 waiver, exactly a level 0 minion rolling d4 with flat 0 and band value <see cref="WaiverEvPermille"/>
    /// (W:1302-1305). A Dexterity-rolled one carries Exploit (3125) and is not waived (W:1360-1364).
    /// </summary>
    public static bool InBand(long evPermille, long lowPermille, long highPermille, int level, bool minion, int dieSides, int flat) =>
        (evPermille >= lowPermille && evPermille <= highPermille)
        || (level == 0 && minion && dieSides == 4 && flat == 0 && evPermille == WaiverEvPermille);
}
