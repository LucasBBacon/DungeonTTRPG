using System;
using System.Collections.Immutable;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;

namespace Dungeon.Core.Damage;

/// <summary>
/// One part as rolled: the part, the faces drawn in order (twice its dice on a crit), and its raw amount, the faces'
/// sum plus the part's flat amount once (DH 9; M1-09 plan calls 7 and 8).
/// </summary>
public readonly record struct PartRoll(DamagePart Part, ImmutableArray<int> Faces, long Raw);

/// <summary>A hit's damage as rolled, part by part in list order, and whether it was a crit.</summary>
public sealed record DamageRoll(ImmutableArray<PartRoll> Parts, bool Crit);

/// <summary>
/// One part as resolved: its type, the target's ladder step for it, its raw amount and what it dealt (after a tick
/// batch's cap, M1-13a plan call 10). It is the place of the M2 rider step (SM 9; M1-09 plan call 9): a target weak to a
/// part's type gets that type's rider. An <paramref name="Untyped"/> part (M1-13a plan call 2) has no type: its
/// <paramref name="Type"/> is a placeholder that a type-reading end or rider must not read.
/// </summary>
public readonly record struct PartOutcome(DamageType Type, LadderStep Step, long Raw, long Dealt, bool Untyped = false);

/// <summary>
/// Why a floor stopped a party unit on 1 HP (DH 20.3 step 4's <c>DamageClamped</c> reasons). M1-10 produces only
/// <see cref="OutOfCombat"/> and <see cref="UndetectedTrap"/>; the fall, Stir and lurker floors are M2 or later.
/// </summary>
public enum ClampReason
{
    OutOfCombat,
    UndetectedTrap,
    FallFloor,
    UnwarnedStir,
    LurkerOpener,
}

/// <summary>
/// A hit's damage as resolved against a unit: each part's outcome, the total dealt, the stored HP before, the HP after
/// (never below 0), whether HP reached 0 (DH 20.3 step 7; <c>Combat.Harm.Deal</c> applies the consequences), and the
/// floor that stopped it on 1, or null (step 4; M1-10 plan call 10).
/// </summary>
public sealed record DamageOutcome(
    UnitId Target,
    ImmutableArray<PartOutcome> Parts,
    long Total,
    int HpBefore,
    int HpAfter,
    bool ReachedZero,
    ClampReason? Clamp);

/// <summary>
/// The damage function (SM 9, AB 9.1, DH 20.3), like the M1-08 contests in three steps: <see cref="Roll"/> draws the
/// dice on <c>combat</c> (SV 4.3) and touches nothing else, <see cref="Resolve"/> is pure, and <see cref="Apply"/>
/// writes only the target's HP. It raises no events (M1-09 plan call 11): M1-11 does, when the ability pipeline calls it.
/// </summary>
public static class Damage
{
    /// <summary>
    /// Rolls <paramref name="parts"/> on the combat stream (M1-09 plan call 8): parts in list order, each part's dice in
    /// order, one draw per die; on a <paramref name="crit"/> each part draws twice its dice and adds its flat once (DH 9).
    /// Throws <see cref="ArgumentException"/> naming the index of a part with negative dice, or with dice and fewer than
    /// one side, or of a weapon's type that no weapon has given it (<c>FromWeapon</c>, M1-20a-1).
    /// </summary>
    public static (DamageRoll Roll, GameState Next) Roll(GameState s, ImmutableArray<DamagePart> parts, bool crit)
    {
        Check(parts);

        // The combat stream; out of combat h:roll, added with D-22's halved input as one refactor (lead's call; M1-11
        // rulings record 8 item 12).
        var stream = s.Rng.Combat;
        var rolled = ImmutableArray.CreateBuilder<PartRoll>(parts.Length);
        foreach (var part in parts)
        {
            int count = DiceOf(part, crit);
            var faces = ImmutableArray.CreateBuilder<int>(count);
            long raw = part.Flat;
            for (int d = 0; d < count; d++)
            {
                var (face, next) = Dice.Die(stream, part.Sides);
                faces.Add(face);
                raw = checked(raw + face);
                stream = next;
            }

            rolled.Add(new PartRoll(part, faces.MoveToImmutable(), raw));
        }

        return (new DamageRoll(rolled.MoveToImmutable(), crit), s with { Rng = s.Rng with { Combat = stream } });
    }

    /// <summary>
    /// The least and the most that a hit of <paramref name="parts"/> can deal to <paramref name="target"/> (M1-20d; VG 6.4 rule
    /// 5): every die on 1, and every die on its highest face, each part through the target's ladder step for its type as
    /// <see cref="Resolve"/> sends it. Both are the total of some roll, and no roll's total lies outside them, since a part's
    /// dice are its own and the ladder never turns a higher amount into a lower one. The totals are before HP and the floors.
    /// Pure: it draws nothing. Throws <see cref="ArgumentException"/> as <see cref="Roll"/> does, and for an unknown unit.
    /// </summary>
    public static (long Min, long Max) Bounds(RulesContext rules, GameState s, UnitId target, ImmutableArray<DamagePart> parts, bool crit)
    {
        Check(parts);
        long min = 0;
        long max = 0;
        foreach (var part in parts)
        {
            int count = DiceOf(part, crit);
            var step = StepFor(rules, s, target, part);
            min = checked(min + Ladder.Apply(step, checked((long)part.Flat + count)));
            max = checked(max + Ladder.Apply(step, checked(part.Flat + ((long)count * part.Sides))));
        }

        return (min, max);
    }

    // The dice a part draws: twice its own on a crit (DH 9).
    private static int DiceOf(DamagePart part, bool crit) => crit ? checked(2 * part.Dice) : part.Dice;

    // The parts Roll and Bounds take, or an ArgumentException naming the first bad one.
    private static void Check(ImmutableArray<DamagePart> parts)
    {
        for (int i = 0; i < parts.Length; i++)
        {
            var part = parts[i];
            if (part.Dice < 0)
            {
                throw new ArgumentException($"Damage part at index {i} has {part.Dice} dice; it needs at least 0.", nameof(parts));
            }

            if (part.Dice > 0 && part.Sides < 1)
            {
                throw new ArgumentException($"Damage part at index {i} has {part.Sides} sides; a die needs at least 1.", nameof(parts));
            }

            if (part.FromWeapon)
            {
                throw new ArgumentException($"Damage part at index {i} takes its type from a weapon and has none yet.", nameof(parts));
            }
        }
    }

    /// <summary>
    /// What <paramref name="roll"/> does to <paramref name="target"/>, in the DH 20.3 order, without changing anything.
    /// HP after = max(0, min(HP, maximum) - total), unless a floor binds (step 4): then 1. The floors are the party's,
    /// plus, for a condition's <paramref name="tick"/> while no fight is on, the CO 5.5 tick floor for every unit, a
    /// monster included (<see cref="ClampReason.OutOfCombat"/>; M1-12a plan call 13). A <paramref name="tickCap"/> (the tick
    /// batch's, CO 6.8; M1-13a plan call 10) bounds the total at max(<paramref name="tickCap"/>, the largest post-ladder
    /// part): over it, the parts' dealt amounts are reduced from the last part backwards until the total equals it; the
    /// floors then apply as before. The caller passes a quarter of the unit's maximum HP. Throws
    /// <see cref="ArgumentException"/> for an unknown unit.
    /// </summary>
    public static DamageOutcome Resolve(RulesContext rules, GameState s, UnitId target, DamageRoll roll, bool tick = false, long? tickCap = null)
    {
        var unit = HitPoints.Find(s, target);

        // DH 20.3, in order (M1-09 plan call 1):
        // 1. Downed: discard the damage. M2 (no Downed or companions in M1).
        // 2. Each part through the target's ladder step for its type (SM 8.3, 9; owner ruling 1). Shells and layers,
        //    transforms: M2 or later. Temporary HP: Later (Bolstered, DH 14; test owed by roadmap D-17; order per
        //    DH 15.2 / 20.3). Halving by a save: FloorDiv per part before the ladder (D-22), in the D-22 step.
        var parts = ImmutableArray.CreateBuilder<PartOutcome>(roll.Parts.Length);
        //    An untyped part (M1-13a plan call 2) skips the ladder: its step is Normal.
        foreach (var part in roll.Parts)
        {
            var step = StepFor(rules, s, target, part.Part);
            parts.Add(new PartOutcome(part.Part.Type, step, part.Raw, Ladder.Apply(step, part.Raw), part.Part.Untyped));
        }

        // 2a. The tick batch's cap (CO 6.8; M1-13a plan call 10): never below the largest post-ladder part. It cuts
        //     PartOutcome.Dealt, so per-part ends (damageType ends) and temporary HP must read the amount before the cap.
        if (tickCap is { } quarter)
        {
            Cap(parts, quarter);
        }

        // 3. Sum the parts.
        long total = 0;
        foreach (var part in parts)
        {
            total = checked(total + part.Dealt);
        }

        // 3a. Duck (Shade): M2; never on damage halved by a save or by Tumble Clear (D-22; lead's call).
        // 4. The floors (DH 10.4; M1-10 plan call 10), for a party target. HP above a lowered maximum counts as the
        //    maximum. A floor applies out of combat (OutOfCombat, checked first), or when a part comes from a Hidden or
        //    HunchFloored trap and the other parts alone deal less than that HP (UndetectedTrap: the floor protects
        //    against the trap parts only). A monster keeps only the CO 5.5 tick rule: a condition's tick out of combat
        //    cannot take it below 1 either (OutOfCombat; M1-12a plan call 13). An applying floor binds only on a hit
        //    that would take the unit from 1 or more to below 1, and then HP stops on 1. So a floor never raises HP,
        //    never fires on a hit that leaves 1 or more, and leaves a unit already on 0 on 0, unclamped.
        long from = Math.Min(unit.Hp, HitPoints.Max(rules, s, target));
        ClampReason? clamp = null;
        if (from >= 1 && from - total < 1)
        {
            if (!s.CombatActive && (unit.Faction == Faction.Party || tick))
            {
                clamp = ClampReason.OutOfCombat;
            }
            else if (unit.Faction == Faction.Party && FloorsTrap(roll, parts, from))
            {
                clamp = ClampReason.UndetectedTrap;
            }
        }

        // 5. The save chain (Death-warded, the phial): M2. It runs only on a total that still reaches 0, so a floored
        //    hit never reaches it (DH 21.4).
        // 6. Lower HP, never below 0; a bound floor stops it on 1.
        int hpAfter = clamp is null ? HitPoints.ToHp(Math.Max(0, from - total)) : 1;

        // 7. At 0: report it. Combat.Harm.Deal applies the consequences (death, RunEnded, removing a dead monster).
        // 8. Riders and on-damage triggers: M2. PartOutcome is the rider's place (plan call 9).
        return new DamageOutcome(target, parts.MoveToImmutable(), total, unit.Hp, hpAfter, hpAfter == 0, clamp);
    }

    // The cap is max(quarter, the largest dealt part). Over it, the later parts give way first: each from the last
    // backwards loses what it can (down to 0) until the total equals the cap.
    private static void Cap(ImmutableArray<PartOutcome>.Builder parts, long quarter)
    {
        long limit = quarter;
        long total = 0;
        foreach (var part in parts)
        {
            limit = Math.Max(limit, part.Dealt);
            total = checked(total + part.Dealt);
        }

        long excess = total - limit;
        for (int i = parts.Count - 1; i >= 0 && excess > 0; i--)
        {
            long cut = Math.Min(excess, parts[i].Dealt);
            parts[i] = parts[i] with { Dealt = parts[i].Dealt - cut };
            excess -= cut;
        }
    }

    /// <summary>
    /// What one part of <paramref name="raw"/> deals to <paramref name="target"/>: the target's ladder step for the
    /// part's type applied to the raw amount (DH 20.3 step 2), or <see cref="LadderStep.Normal"/> for an untyped part
    /// (M1-13a plan call 2). <see cref="Resolve"/> sums these; the preview weighs them (M1-11 plan call 14). Throws
    /// <see cref="ArgumentException"/> for an unknown unit.
    /// </summary>
    public static long DealtByPart(RulesContext rules, GameState s, UnitId target, DamagePart part, long raw) =>
        Ladder.Apply(StepFor(rules, s, target, part), raw);

    /// <summary>
    /// The ladder step for <paramref name="part"/>: the target's for its type, or <see cref="LadderStep.Normal"/> for an
    /// untyped part (it ignores the ladder; M1-13a plan call 2). Throws <see cref="ArgumentException"/> for an unknown
    /// unit.
    /// </summary>
    internal static LadderStep StepFor(RulesContext rules, GameState s, UnitId target, DamagePart part)
    {
        if (part.Untyped)
        {
            // The unit must still exist: an unknown one is an ArgumentException, as for a typed part.
            _ = HitPoints.Find(s, target);
            return LadderStep.Normal;
        }

        return Ladder.StepFor(rules, s, target, part.Type);
    }

    // The undetected-trap floor applies (DH 10.4; TL 6.5): some part comes from a Hidden or HunchFloored trap, and the
    // parts that do not deal less than from.
    private static bool FloorsTrap(DamageRoll roll, ImmutableArray<PartOutcome>.Builder parts, long from)
    {
        bool trapped = false;
        long others = 0;
        for (int i = 0; i < roll.Parts.Length; i++)
        {
            if (roll.Parts[i].Part.Trap?.DetectionAtFire is Detection.Hidden or Detection.HunchFloored)
            {
                trapped = true;
            }
            else
            {
                others = checked(others + parts[i].Dealt);
            }
        }

        // D-17: once temporary HP absorbs per part, rule whether `others` counts before or after absorption, whether
        // part order may decide life or death (DH 10.4 vs CO 9.3), and what the log shows (M1-10 rulings record 1.1).
        // The question now covers parts halved by a save too: `others` sums the halved parts (M1-11 rulings record 1.6).
        return trapped && others < from;
    }

    /// <summary>
    /// <see cref="Resolve"/> (a condition's <paramref name="tick"/> and a tick batch's <paramref name="tickCap"/> included),
    /// then writes the target's HP after; nothing else in the state changes.
    /// </summary>
    public static (DamageOutcome Outcome, GameState Next) Apply(
        RulesContext rules, GameState s, UnitId target, DamageRoll roll, bool tick = false, long? tickCap = null)
    {
        var outcome = Resolve(rules, s, target, roll, tick, tickCap);
        return (outcome, HitPoints.WithHp(s, HitPoints.Find(s, target), outcome.HpAfter));
    }

    /// <summary><see cref="Roll"/> then <see cref="Apply"/>: the combat stream advances by the dice drawn.</summary>
    public static (DamageOutcome Outcome, GameState Next) Deal(
        RulesContext rules, GameState s, UnitId target, ImmutableArray<DamagePart> parts, bool crit)
    {
        var (roll, rolled) = Roll(s, parts, crit);
        return Apply(rules, rolled, target, roll);
    }
}
