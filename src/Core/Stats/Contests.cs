using System;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;

namespace Dungeon.Core.Stats;

using Effects = Dungeon.Core.Effects.Effects;

/// <summary>An attack ability and whether the attacker is trained in the weapon (SM 6).</summary>
public readonly record struct AttackSpec(Ability Ability, bool Trained);

/// <summary>What a skill contest against a unit meets: a save (10 + the save) or a passive number.</summary>
public enum Defence { Fortitude, Reflex, Will, PassivePerception, PassiveStealth }

/// <summary>The bonus added to the die, the number it must meet, and the roll mode folded before the draw.</summary>
public readonly record struct ContestSetup(long Bonus, long Target, RollMode Mode);

/// <summary>An attack outcome. <see cref="Crit"/> is kept apart from <see cref="Hit"/> so a downgrade can clear it (AR 8.1).</summary>
public readonly record struct AttackResult(D20Roll Roll, long Total, long Target, bool Hit, bool Crit);

/// <summary>A save or skill check outcome. A total that meets the target succeeds.</summary>
public readonly record struct CheckResult(D20Roll Roll, long Total, long Target, bool Success);

/// <summary>
/// Attack, save and skill contests (SM 6, W 7.5). Preparation and resolution are pure; the drawing methods join them
/// with one d20 from <c>Rng.Combat</c> (<see cref="CombatDraw"/>, only in a fight) and touch nothing else in the state.
/// </summary>
public static class Contests
{
    private const string Proficiency = "proficiency";

    // --- Preparation ---

    /// <summary>Bonus: the ability, proficiency if trained, and the flat <c>attack</c> adds. Target: the defender AC.</summary>
    public static ContestSetup PrepareAttack(RulesContext rules, GameState s, UnitId attacker, UnitId defender, AttackSpec spec) =>
        PrepareAttack(rules, s, attacker, defender, spec, extraDisadvantage: false);

    /// <summary>
    /// <see cref="PrepareAttack(RulesContext, GameState, UnitId, UnitId, AttackSpec)"/> with one more disadvantage source
    /// when <paramref name="extraDisadvantage"/> is set (M1-16b-2: a Strained weapon, W 10.1, or a ranged attack made in
    /// melee, W 9.2), and one more advantage source when <paramref name="extraAdvantage"/> is set (M1-16c-2: Lunge, W 7.1,
    /// W 7.5 step 2; only <c>WeaponAttack</c>'s plan passes it). Both join the <c>attackRoll</c> and <c>attacksAgainst</c>
    /// pairs before the one D-15 fold. <paramref name="ac"/> picks the defender's AC (<see cref="Armour.AC"/>; Pry drops the
    /// shield part; M1-17b lead's call 11); the public overload and <see cref="Attack"/> pass
    /// <see cref="AcAttack.Plain"/>.
    /// </summary>
    internal static ContestSetup PrepareAttack(
        RulesContext rules, GameState s, UnitId attacker, UnitId defender, AttackSpec spec, bool extraDisadvantage,
        bool extraAdvantage = false, AcAttack ac = default)
    {
        var bonus = Effects.Number(rules, s, attacker, StatIds.Number(spec.Ability))
            + (spec.Trained ? Effects.Number(rules, s, attacker, Proficiency) : 0)
            + Effects.Number(rules, s, attacker, "attack");
        var target = Armour.AC(rules, s, defender, ac);
        return new ContestSetup(bonus, target, AttackRollMode(rules, s, attacker, defender, extraDisadvantage, extraAdvantage));
    }

    /// <summary>
    /// The one owner of a weapon attack's fold pairs (M1-17f-2 lead's call 4): <c>(attacker, attackRoll, defender)</c> and
    /// <c>(defender, attacksAgainst, attacker)</c>, with the two extra sources, folded once (D-15).
    /// <see cref="PrepareAttack(RulesContext, GameState, UnitId, UnitId, AttackSpec, bool, bool, AcAttack)"/> reads its
    /// mode here.
    /// </summary>
    internal static RollMode AttackRollMode(
        RulesContext rules, GameState s, UnitId attacker, UnitId defender, bool extraDisadvantage, bool extraAdvantage) =>
        // Each pair carries its other party, for the condition gates (M1-13a plan call 3).
        Effects.RollModeOf(
            rules, s, [(attacker, "attackRoll", (UnitId?)defender), (defender, "attacksAgainst", (UnitId?)attacker)], extraDisadvantage,
            extraAdvantage);

    /// <summary>Bonus: the save number. The mode folds <c>saveRoll</c> with the save own target.</summary>
    public static ContestSetup PrepareSave(RulesContext rules, GameState s, UnitId defender, Save save, long difficulty) =>
        PrepareSave(rules, s, defender, save, difficulty, extraAdvantage: false);

    /// <summary>
    /// <see cref="PrepareSave(RulesContext, GameState, UnitId, Save, long)"/> with one more advantage source when
    /// <paramref name="extraAdvantage"/> is set and one more disadvantage source when <paramref name="extraDisadvantage"/> is,
    /// folded once with the rest (D-15), so one of each cancel: Sure-Footed's advantage on Topple's save against falling
    /// Prone (M1-17f-1 lead's call 20; <see cref="Armour.SaveAdvantageAgainst"/>), and Empower's line on that save (M1-20e;
    /// VG 6.6).
    /// </summary>
    internal static ContestSetup PrepareSave(
        RulesContext rules, GameState s, UnitId defender, Save save, long difficulty, bool extraAdvantage,
        bool extraDisadvantage = false) =>
        new(
            Effects.Number(rules, s, defender, StatIds.Number(save)),
            difficulty,
            Effects.RollModeOf(
                rules, s, [(defender, "saveRoll", (UnitId?)null), (defender, StatIds.RollTarget(save), (UnitId?)null)],
                extraDisadvantage, extraAdvantage));

    /// <summary>
    /// Bonus: the skill number. The mode folds <c>skillCheck</c> with the skill own target. Stiff (M1-17c) is one more
    /// disadvantage source (<see cref="Armour.StiffDisadvantage"/>), folded once with the rest (D-15).
    /// </summary>
    public static ContestSetup PrepareSkill(RulesContext rules, GameState s, UnitId user, Skill skill, long difficulty) =>
        new(
            Effects.Number(rules, s, user, StatIds.Number(skill)),
            difficulty,
            Effects.RollModeOf(
                rules,
                s,
                [(user, "skillCheck", (UnitId?)null), (user, StatIds.RollTarget(skill), (UnitId?)null)],
                Armour.StiffDisadvantage(rules, s, user, skill)));

    /// <summary>A skill check against another unit: 10 + its save for a save defence, its passive number itself otherwise.</summary>
    public static ContestSetup PrepareSkillVsUnit(
        RulesContext rules, GameState s, UnitId user, Skill skill, UnitId target, Defence defence) =>
        PrepareSkill(rules, s, user, skill, DefenceTarget(rules, s, target, defence));

    /// <summary>
    /// The number a skill contest against <paramref name="target"/>'s <paramref name="defence"/> must meet: 10 + the save
    /// for a save defence, the passive number itself otherwise. The ability skill contest reads it too (M1-14a plan call 3).
    /// </summary>
    internal static long DefenceTarget(RulesContext rules, GameState s, UnitId target, Defence defence) => defence switch
    {
        Defence.Fortitude => 10 + Effects.Number(rules, s, target, StatIds.Number(Save.Fortitude)),
        Defence.Reflex => 10 + Effects.Number(rules, s, target, StatIds.Number(Save.Reflex)),
        Defence.Will => 10 + Effects.Number(rules, s, target, StatIds.Number(Save.Will)),
        Defence.PassivePerception => Effects.Number(rules, s, target, "passivePerception"),
        Defence.PassiveStealth => Effects.Number(rules, s, target, "passiveStealth"),
        _ => throw new ArgumentOutOfRangeException(nameof(defence)),
    };

    // --- Resolution ---

    /// <summary>Natural 20 hits and crits; natural 1 misses; otherwise the total meeting the target hits.</summary>
    public static AttackResult ResolveAttack(ContestSetup setup, D20Roll roll)
    {
        var total = roll.Kept + setup.Bonus;
        return roll.Kept switch
        {
            20 => new AttackResult(roll, total, setup.Target, true, true),
            1 => new AttackResult(roll, total, setup.Target, false, false),
            _ => new AttackResult(roll, total, setup.Target, total >= setup.Target, false),
        };
    }

    /// <summary>A total that meets the target succeeds; the face of the die never decides it.</summary>
    public static CheckResult ResolveCheck(ContestSetup setup, D20Roll roll)
    {
        var total = roll.Kept + setup.Bonus;
        return new CheckResult(roll, total, setup.Target, total >= setup.Target);
    }

    // --- Drawing ---

    /// <summary>
    /// Prepares, draws one roll from the combat stream, resolves. Throws <see cref="InvalidOperationException"/> with no
    /// fight on (<see cref="CombatDraw"/>; M1-14a plan call 3), as every drawing method here does.
    /// </summary>
    public static (AttackResult Result, GameState Next) Attack(
        RulesContext rules, GameState s, UnitId attacker, UnitId defender, AttackSpec spec)
    {
        var setup = PrepareAttack(rules, s, attacker, defender, spec);
        var (roll, next) = CombatDraw.D20(s, setup.Mode);
        return (ResolveAttack(setup, roll), next);
    }

    /// <summary>A save against a difficulty.</summary>
    public static (CheckResult Result, GameState Next) SaveRoll(
        RulesContext rules, GameState s, UnitId defender, Save save, long difficulty) =>
        Draw(s, PrepareSave(rules, s, defender, save, difficulty));

    /// <summary>A skill check against a difficulty.</summary>
    public static (CheckResult Result, GameState Next) SkillCheck(
        RulesContext rules, GameState s, UnitId user, Skill skill, long difficulty) =>
        Draw(s, PrepareSkill(rules, s, user, skill, difficulty));

    /// <summary>A skill check against another unit save or passive.</summary>
    public static (CheckResult Result, GameState Next) SkillVsUnit(
        RulesContext rules, GameState s, UnitId user, Skill skill, UnitId target, Defence defence) =>
        Draw(s, PrepareSkillVsUnit(rules, s, user, skill, target, defence));

    private static (CheckResult Result, GameState Next) Draw(GameState s, ContestSetup setup)
    {
        var (roll, next) = CombatDraw.D20(s, setup.Mode);
        return (ResolveCheck(setup, roll), next);
    }
}
