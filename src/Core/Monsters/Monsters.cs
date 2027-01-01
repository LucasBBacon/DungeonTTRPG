using System;
using System.Collections.Immutable;
using System.Linq;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;

namespace Dungeon.Core.MonsterModel;

/// <summary>Which way a monster's level is shifted from its record's native level (ENM 7.3). A player sees it as a tint.</summary>
public enum LevelTint
{
    /// <summary>Below the native level.</summary>
    Weaker,

    /// <summary>At the native level.</summary>
    None,

    /// <summary>Above the native level.</summary>
    Stronger,
}

/// <summary>
/// What a monster rolls for the damage of the attack <see cref="Ability"/> at a level: one die of <see cref="DieSides"/> sides
/// and <see cref="Flat"/>.
/// </summary>
public readonly record struct MonsterAttackNumbers(string Ability, int DieSides, int Flat);

/// <summary>
/// A monster at one level: its stat block, whose HP is the table's, its attacks in the record's order, its guile (ENM 13.3)
/// and its tint.
/// </summary>
public sealed record MonsterNumbers(UnitStats Stats, ImmutableArray<MonsterAttackNumbers> Attacks, int Guile, LevelTint Tint);

/// <summary>What a monster record gives at each level of its shift (ENM 7.3).</summary>
public static class Monsters
{
    private const int GuileBase = 10;

    // ENM 13.3: a minion's adjustment, in place of its role's.
    private const int MinionGuile = -2;

    /// <summary>
    /// The numbers of <paramref name="monster"/> at <paramref name="level"/>. The HP and each flat scale by the target table's
    /// HP and damage per hit, rounded down, but a minion's HP stays 1. The main and the secondary ability move as the table's do,
    /// and no other ability moves. Each die is the one that the attack's weapon, or a natural attack, rolls at the new level
    /// (<see cref="MonsterWeapons"/>). Throws <see cref="ArgumentOutOfRangeException"/> for a level that is outside the record's
    /// shift or is no level, and <see cref="InvalidOperationException"/> if <paramref name="rules"/> has no monster tuning. Every
    /// record that <paramref name="rules"/> was loaded with has its numbers; one built in code throws
    /// <see cref="ArgumentException"/> where its native level is no level, or it has no attacks, or <paramref name="rules"/> has
    /// no weapon where an attack wants one. Those are not all: a role that is none, or a tuning built in code without its rows,
    /// still fails unnamed, and M1-22d, the first caller, is where that would matter.
    /// </summary>
    public static MonsterNumbers At(RulesContext rules, MonsterDefinition monster, int level)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(monster);
        var tuning = rules.MonsterTuning
            ?? throw new InvalidOperationException($"The rules have no {MonsterTuningKind.File}, and a monster's numbers come from it.");
        if (monster.NativeLevel is < UnitStats.MinLevel or > UnitStats.MaxLevel)
        {
            throw Unusable(monster, $"the native level {monster.NativeLevel} is not {UnitStats.MinLevel} to {UnitStats.MaxLevel}");
        }

        if (monster.Attacks.IsDefault)
        {
            throw Unusable(monster, "it has no attacks");
        }

        int lowest = Math.Max(monster.NativeLevel + monster.ShiftMin, UnitStats.MinLevel);
        int highest = Math.Min(monster.NativeLevel + monster.ShiftMax, UnitStats.MaxLevel);
        if (level < lowest || level > highest)
        {
            throw new ArgumentOutOfRangeException(nameof(level), level, $"\"{monster.Id}\" is met at levels {lowest} to {highest}.");
        }

        var (abilities, hp) = Shifted(tuning, monster, level);
        var stats = new UnitStats(
            level, abilities, monster.Main, monster.TrainedSave, monster.Skills, HpTier.Table, hp);
        int damage = tuning.Rows[level].DamageTenths;
        int nativeDamage = tuning.Rows[monster.NativeLevel].DamageTenths;
        var attacks = monster.Attacks
            .Select(a => new MonsterAttackNumbers(
                a.Ability, DieSides(rules, monster, a, level), Scaled(a.Flat, damage, nativeDamage)))
            .ToImmutableArray();

        int adjustment = monster.Rank == UnitRank.Minion ? MinionGuile : tuning.Roles[(int)monster.Role].Guile;
        int guile = GuileBase + abilities.Wisdom + StatNumbers.ProficiencyOf(level) + adjustment;
        var tint = level < monster.NativeLevel ? LevelTint.Weaker
            : level > monster.NativeLevel ? LevelTint.Stronger
            : LevelTint.None;
        return new MonsterNumbers(stats, attacks, guile, tint);
    }

    /// <summary>The string key of the tooltip of <paramref name="tint"/>, or null for <see cref="LevelTint.None"/>, which has none.</summary>
    public static string? TooltipKey(LevelTint tint) => tint switch
    {
        LevelTint.Weaker => "monsters.tint.weaker",
        LevelTint.None => null,
        LevelTint.Stronger => "monsters.tint.stronger",
        _ => throw new ArgumentOutOfRangeException(nameof(tint), tint, "Not a tint."),
    };

    /// <summary>
    /// The abilities and the HP of <paramref name="monster"/> at <paramref name="level"/>, a level of its shift. It does not look
    /// at whether they can exist: the loader does, with this, for every record (<see cref="MonstersKind"/>).
    /// </summary>
    internal static (Abilities Abilities, int Hp) Shifted(MonsterTuning tuning, MonsterDefinition monster, int level)
    {
        var row = tuning.Rows[level];
        var native = tuning.Rows[monster.NativeLevel];
        var abilities = new Abilities(
            Score(Ability.Strength),
            Score(Ability.Dexterity),
            Score(Ability.Constitution),
            Score(Ability.Intelligence),
            Score(Ability.Wisdom),
            Score(Ability.Presence));
        return (abilities, monster.Rank == UnitRank.Minion ? 1 : Scaled(monster.Hp, row.Hp, native.Hp));

        int Score(Ability ability) => monster.Abilities[ability]
            + (ability == monster.Main ? row.Main - native.Main
                : ability == monster.Secondary ? row.Secondary - native.Secondary
                : 0);
    }

    // ENM 7.3: a number of the record, in the proportion of a column's value at the new level to its value at the native one.
    private static int Scaled(int value, int atLevel, int atNative) => IntMath.FloorDiv(checked(value * atLevel), atNative);

    private static int DieSides(RulesContext rules, MonsterDefinition monster, MonsterAttack attack, int level)
    {
        bool minion = monster.Rank == UnitRank.Minion;
        if (attack.Item is not { } place)
        {
            return MonsterWeapons.NaturalDie(rules.Weapons, level, minion);
        }

        return monster.Loadout is { } loadout && loadout[place] is { } id && rules.FindItem(id)?.Weapon is { } weapon
            ? MonsterWeapons.Die(rules.Weapons, weapon, level, minion, offHandEmpty: loadout.OffHand is null)
            : throw Unusable(monster, $"the rules have no {ClassJson.Token(place)} weapon for \"{attack.Ability}\"");
    }

    // The loader refuses each of these, so only a record built in code has one.
    private static ArgumentException Unusable(MonsterDefinition monster, string why) =>
        new($"\"{monster.Id}\" has no numbers: {why}.", nameof(monster));
}
