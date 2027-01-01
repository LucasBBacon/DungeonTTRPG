using System;
using System.Collections.Immutable;
using System.Linq;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;

namespace Dungeon.Core.Combat;

// These classes share their names with their namespaces, so name them explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// The turn loop (M1-10 plan calls 4, 6, 8, 9): combat start, each turn's start and end, and resuming a turn its holder
/// vacated by dying. Each turn advances <see cref="GameState.Phase"/> by 1 at its turn-start step, its Act phase and its
/// turn-end step (M1-12a plan call 1), and runs the CO 5.4 condition steps (<see cref="Clock"/>). Only the turn-start
/// entry points (<c>StartTurn</c>, <c>BeginRound1</c> and <c>ResumeIfVacated</c>) dispatch, inside the step, on the
/// caller's firing counter (their two-argument overloads on a fresh one), and their events come back already dispatched
/// (M1-12a plan call 9; owner ruling 4). <see cref="EndTurn"/> and <see cref="EndCurrentTurn"/> do not dispatch.
/// </summary>
public static class Turns
{
    /// <summary>
    /// Whether it is <paramref name="unit"/>'s own turn (M1-16c-2): no fight, the unit holds the turn, or the fight is held
    /// before round 1 and the unit carries the opener mark.
    /// </summary>
    internal static bool OwnTurn(GameState s, UnitId unit) =>
        s.Combat is not { } c || c.HoldsTurn(unit) || (c.BeforeRound1 && s.FindUnit(unit)?.Opener is not null);

    /// <summary>
    /// Whether <paramref name="unit"/>'s first own turn of the fight is still to come: AR 16.3 <c>forewarnedOpen</c>
    /// (M1-17f-2), derived from the state, never stored. True with no fight (lead's call 8: only an opener resolves after
    /// <c>BeginCombat</c>, so an opener's preview on the combat-start view and its resolution agree). False while the unit
    /// carries the opener mark (lead's call 9): owner answer 2 makes the opener the striker's own turn, charged to its
    /// round-1 turn (<see cref="OpenerCharge"/>), so the opener closes the window. Otherwise true only in round 1 for a unit
    /// in the order whose slot has not yet held the turn: before round 1, after the current slot, or at a vacated current
    /// slot. A lost first turn ends it too, since <c>StartTurn</c> makes the unit the holder before the lost-turn check.
    /// <see cref="CombatState.Order"/> is written only by <c>BeginCombat</c> and <c>Harm</c>, so the index test holds;
    /// revisit if M2 adds mid-fight joins.
    /// </summary>
    internal static bool FirstTurnPending(GameState s, UnitId unit)
    {
        ArgumentNullException.ThrowIfNull(s);
        if (s.Combat is not { } c)
        {
            return true;
        }

        if (s.FindUnit(unit)?.Opener is not null)
        {
            return false;
        }

        int i = c.Order.IndexOf(unit);
        return i >= 0 && c.Round == 1 && (c.BeforeRound1 || i > c.Current || (c.TurnVacated && i >= c.Current));
    }

    /// <summary>
    /// One own-turn square moved by <paramref name="unit"/> (M1-16c-2; W 7.6 :975-980): its
    /// <see cref="TurnBudget.SquaresMoved"/> + 1, whatever the square cost. <c>Engine.Step</c> calls it once per own step
    /// in combat (a crawl or a drag step counts 1, the dragger only); a follow, a forced move, a stand, a <c>move:N</c>
    /// cost and an out-of-combat step never do. The seam for 16e's Driving and Lunging, which count as moved without a
    /// step (lead's call 9). Driving's step calls it while the unit holds the turn (M1-16e-2 lead's call 18).
    /// </summary>
    internal static GameState CountOwnStep(GameState s, UnitId unit)
    {
        ArgumentNullException.ThrowIfNull(s);
        var u = s.FindUnit(unit) ?? throw new ArgumentException($"Unknown unit {unit.Value}.", nameof(unit));
        var budget = u.Budget with { SquaresMoved = checked(u.Budget.SquaresMoved + 1) };
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(u), u with { Budget = budget }) };
    }

    /// <summary>
    /// The attacks one Attack action makes for <paramref name="unit"/> (M1-16b-2 WA-38): the rules seam, 1 by default.
    /// M2-04 (Extra Attack, level 5) replaces it with a fold over the unit, which is why it takes the state and the unit.
    /// </summary>
    internal static int AttacksPerAction(RulesContext rules, GameState s, UnitId unit)
    {
        _ = s;
        _ = unit;
        return rules.AttacksPerActionSeam;
    }

    /// <summary>
    /// The actions <paramref name="unit"/> has this turn (M1-16b-2 WA-38; M1-20b plan call 3): the rules seam, 1 by
    /// default, plus its <see cref="TurnBudget.ExtraActions"/> (Onslaught, VG 7.3), at most
    /// <see cref="TurnBudget.MaxActionsPerTurn"/>. Throws on an unknown unit.
    /// </summary>
    internal static int ActionsPerTurn(RulesContext rules, GameState s, UnitId unit)
    {
        var u = s.FindUnit(unit) ?? throw new ArgumentException($"Unknown unit {unit.Value}.", nameof(unit));
        return Math.Min(TurnBudget.MaxActionsPerTurn, checked(rules.ActionsPerTurnSeam + u.Budget.ExtraActions));
    }

    /// <summary>
    /// Starts a fight with no opener: <see cref="BeginCombat"/>, then <c>BeginRound1</c> (M1-11 plan call 7), so its
    /// events are <see cref="CombatStarted"/> then the first unit's <see cref="TurnStarted"/>, and it draws one d20 per
    /// unit. Combat start's events are not dispatched; round 1's turn start dispatches its own, on a local counter.
    /// Throws as <see cref="BeginCombat"/> does.
    /// </summary>
    public static (ImmutableArray<GameEvent> Events, GameState Next) StartCombat(RulesContext rules, GameState s)
    {
        var (begun, held) = BeginCombat(rules, s, surprised: default);
        int firings = 0;
        var (round1, next) = BeginRound1(rules, held, ref firings);
        return ([.. begun, .. round1], next);
    }

    /// <summary>
    /// The combat-start step up to recording the fight (M1-11 plan call 7; M1-10 rulings record 5, steps 0 to 7): the
    /// checks; every unit joins, in id order; the combat-start condition step (<see cref="Conditions.CombatStart"/>; step
    /// 2, M1-12a plan call 14) and surprise (<see cref="Conditions.Surprise"/> over <paramref name="surprised"/>, default
    /// none; step 3, M1-13a plan call 12), whose messages are held; every unit gets a fresh turn budget and every
    /// <see cref="RefillTag.Fight"/> pool refills (step 4); initiative
    /// (<see cref="Initiative.Roll"/>, one d20 per unit on <c>Rng.Combat</c>; step 5); the fight is recorded with round 1,
    /// slot 0 and the <see cref="CombatState.BeforeRound1"/> marker, so no unit holds the turn yet, and
    /// <see cref="GameState.FightCount"/> is raised by 1 (M1-15b owner ruling 1; it draws nothing); and
    /// <see cref="CombatStarted"/>, then the held messages, by holder and then by the order the conditions were applied
    /// (<see cref="Conditions.SortHeld(ImmutableArray{Conditions.HeldEntry})"/>). Steps 2 to 4 draw nothing, so the
    /// initiative dice are as before. Callers pass no surprised set until M1-35 decides who is surprised; an opener's
    /// view (<see cref="CombatStartView"/>) must be given the same set. Throws
    /// <see cref="InvalidOperationException"/> when already in combat or the run has ended, or when the set names a unit
    /// and the rules hold no Surprised record, and <see cref="ArgumentException"/> when the state has no units.
    /// </summary>
    public static (ImmutableArray<GameEvent> Events, GameState Next) BeginCombat(
        RulesContext rules, GameState s, ImmutableArray<UnitId> surprised = default)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        if (s.Ended is not null)
        {
            throw new InvalidOperationException("Cannot start combat: the run has ended.");
        }

        if (s.Combat is not null)
        {
            throw new InvalidOperationException("Cannot start combat: a fight is already in progress.");
        }

        if (s.Units.IsEmpty)
        {
            throw new ArgumentException("Cannot start combat with no units.", nameof(s));
        }

        // 1. Who joins a fight is M1-35's; until then every unit in the state does, in id order.
        // 2 to 4. The combat-start condition step, surprise (M1-13a; who is surprised is M1-35's), then fresh budgets
        //    and the per-fight use limits; the messages of steps 2 and 3 are held for step 7. 5. Initiative
        //    (draw-neutral after step 4).
        var (held, next) = BeforeInitiative(rules, s, surprised);
        var (order, rolled) = Initiative.Roll(rules, next, next.Units.Select(u => u.Id));

        // 6. Record the fight with the before-round-1 marker, and raise the fight count, whose new value is this fight's
        //    id (M1-15b owner ruling 1; draws nothing).
        rolled = rolled with
        {
            Combat = new CombatState(order.Select(e => e.Unit).ToImmutableArray(), 0, 1, BeforeRound1: true),
            FightCount = checked(rolled.FightCount + 1),
        };

        // 7. CombatStarted, then the held messages, by unit and then in the order the conditions were applied.
        return ([new CombatStarted(order), .. Conditions.SortHeld(held)], rolled);
    }

    // Combat start's steps 2 to 4 (M1-10 rulings record 5), which draw nothing: the CO 5.5 combat-start condition step
    // (TL-19's clause is M2, D-19(a)); 3, surprise (M1-13a plan call 12), whose keyed messages join the held ones; 4,
    // fresh turn budgets, then the per-fight use limits refill. Nothing after step 3 adds a hard condition: step 4 adds
    // none, and a combatStarted trigger cannot apply one (load refuses it; M1-12a ruling 4).
    private static (ImmutableArray<Conditions.HeldEntry> Held, GameState Next) BeforeInitiative(
        RulesContext rules, GameState s, ImmutableArray<UnitId> surprised)
    {
        var (ended, next) = Conditions.CombatStart(rules, s);
        var (granted, surprisedState) = Conditions.Surprise(rules, next, surprised);
        ImmutableArray<Conditions.HeldEntry> held = [.. ended.Select(e => new Conditions.HeldEntry(e)), .. granted];
        return (held, FightReady(rules, surprisedState));
    }

    /// <summary>
    /// <c>BeginRound1</c> on a fresh firing counter.
    /// </summary>
    public static (ImmutableArray<GameEvent> Events, GameState Next) BeginRound1(RulesContext rules, GameState s)
    {
        int firings = 0;
        return BeginRound1(rules, s, ref firings);
    }

    /// <summary>
    /// Clears the <see cref="CombatState.BeforeRound1"/> marker and every unit's <see cref="Unit.RoundMarks"/> (the
    /// opener's marks do not carry into round 1: M1-16c-2 owner answer 6), then starts slot 0's turn (<c>StartTurn</c>,
    /// which dispatches on <paramref name="firings"/>; M1-10 rulings record 5, step 9). Throws
    /// <see cref="InvalidOperationException"/> out of combat, on an ended run, or when the marker is not set.
    /// </summary>
    internal static (ImmutableArray<GameEvent> Events, GameState Next) BeginRound1(RulesContext rules, GameState s, ref int firings)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        if (s.Ended is not null)
        {
            throw new InvalidOperationException("The run has ended.");
        }

        var combat = s.Combat ?? throw new InvalidOperationException("No fight is in progress.");
        if (!combat.BeforeRound1)
        {
            throw new InvalidOperationException("Round 1 has already started.");
        }

        var units = s.Units.Select(u => u.RoundMarks.IsEmpty ? u : u with { RoundMarks = [] }).ToImmutableArray();
        return StartTurn(rules, s with { Combat = combat with { BeforeRound1 = false }, Units = units }, ref firings);
    }

    /// <summary>
    /// The state an opener is validated, previewed and paid on (M1-12a plan call 14; M1-11 final review S1): combat
    /// start's draw-free steps before initiative, its messages discarded: step 2, the combat-start condition step
    /// (<see cref="Conditions.CombatStart"/>), step 3, surprise over <paramref name="surprised"/>
    /// (<see cref="Conditions.Surprise"/>; M1-13a plan call 12), then step 4 (<see cref="FightReady"/>).
    /// <see cref="BeginCombat"/> runs the same steps, given the same set, so the view and the state the opener resolves
    /// on differ only by initiative and by <c>combatStarted</c> triggers. It draws nothing.
    /// </summary>
    internal static GameState CombatStartView(RulesContext rules, GameState s, ImmutableArray<UnitId> surprised = default) =>
        BeforeInitiative(rules, s, surprised).Next;

    /// <summary>
    /// Combat start's step 4 (M1-10 rulings record 5): every unit's turn budget made fresh, then every
    /// <see cref="RefillTag.Fight"/> pool refilled; <see cref="RefillTag.Turn"/> pools are not refilled (M1-11 owner
    /// ruling 2); then every item <see cref="RefillTag.Fight"/> pool, <see cref="Items.ItemPools.Refilled"/>, on every
    /// instance wherever it is, silently (M1-16e-3 lead's call 5). It also raises <see cref="GameState.TurnId"/> by 1, the declaration's id (M1-16b-2 lead's call 5), so
    /// the opener's view and the fight see one id. <see cref="BeginCombat"/> runs it, after the combat-start condition step; an opener is validated on
    /// <see cref="CombatStartView"/>, which ends with it.
    /// </summary>
    internal static GameState FightReady(RulesContext rules, GameState s) =>
        Items.ItemPools.Refilled(rules, Pools.RefillAll(rules, FreshBudgets(s), RefillTag.Fight), RefillTag.Fight)
            with { TurnId = checked(s.TurnId + 1) };

    /// <summary>
    /// Marks <paramref name="striker"/> as "opener charged, first turn not yet started" (M1-11 plan call 6). It sets only
    /// the mark: the cost itself is paid beforehand. It enforces what loading a state checks of a mark, so a marked state
    /// always loads. Throws <see cref="ArgumentException"/> for an unknown unit or a malformed charge (the load check's
    /// <c>GameState.CheckOpenerCharge</c>: a negative count, the reaction or camp-spend flag, granted movement, the
    /// Disengaged or Raised bit, an extra action, a stop, turn pools uninitialised, unsorted, repeated, with a bad pool id
    /// or a count below 1), and <see cref="InvalidOperationException"/> unless the fight is held before round 1, the run has
    /// not ended, the striker is in the turn order, its budget already includes <see cref="OpenerCharge.Charged"/>, its
    /// spent counts include <see cref="OpenerCharge.TurnPools"/>, and no unit of its faction is marked.
    /// </summary>
    internal static GameState MarkOpener(GameState s, UnitId striker, OpenerCharge charge)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(charge);
        if (s.Ended is not null || s.Combat is not { BeforeRound1: true } combat)
        {
            throw new InvalidOperationException("An opener is marked only while the fight is held before round 1.");
        }

        var unit = s.FindUnit(striker) ?? throw new ArgumentException($"Unknown unit {striker.Value}.", nameof(striker));
        GameState.CheckOpenerCharge(charge, $"Unit {striker.Value} ", nameof(charge));
        if (!combat.Order.Contains(striker))
        {
            throw new InvalidOperationException($"Unit {striker.Value} is not in the turn order.");
        }

        if (!GameState.Includes(unit.Budget, charge.Charged))
        {
            throw new InvalidOperationException($"Unit {striker.Value}'s budget does not include the opener's charge.");
        }

        foreach (var pool in charge.TurnPools)
        {
            if (GameState.SpentCount(unit.Spent, pool.PoolId) < pool.Spent)
            {
                throw new InvalidOperationException(
                    $"Unit {striker.Value} has not spent the {pool.Spent} of pool '{pool.PoolId}' the opener charges.");
            }
        }

        foreach (var other in s.Units)
        {
            if (other.Opener is not null && other.Faction == unit.Faction)
            {
                throw new InvalidOperationException(
                    $"Unit {other.Id.Value} already holds the {unit.Faction} side's opener.");
            }
        }

        return s with { Units = s.Units.SetItem(s.Units.IndexOf(unit), unit with { Opener = charge }) };
    }

    /// <summary><c>StartTurn</c> on a fresh firing counter.</summary>
    public static (ImmutableArray<GameEvent> Events, GameState Next) StartTurn(RulesContext rules, GameState s)
    {
        int firings = 0;
        return StartTurn(rules, s, ref firings);
    }

    /// <summary>
    /// The current unit's turn start (plan call 6; M1-12a plan call 9; CO 5.4), in this order:
    /// <list type="number">
    /// <item><see cref="GameState.Phase"/> + 1, into the turn-start step (<see cref="ClockStep.TurnStart"/>), and
    /// <see cref="GameState.TurnId"/> + 1 (M1-16b-2 lead's call 5; a lost turn raises it too);</item>
    /// <item>item 1: the unit's budget becomes fresh, its <see cref="RefillTag.Turn"/> pools refill, and every unit's
    /// <see cref="TurnBudget.CampSpent"/> clears (AB 6.4). A unit marked with an opener (M1-11 plan call 6; M1-10 rulings
    /// record 5, step 9) instead gets <see cref="OpenerCharge.Charged"/> as its budget and its charged turn-pool counts
    /// written back after the refill, and the mark clears. The fight's own-turn lists start over (M1-16c-2 lead's call
    /// 3): <see cref="CombatState.TurnStartAdjacent"/> is every other unit adjacent to the holder, any faction, Hidden
    /// included, in id order, <see cref="CombatState.LungeUsed"/> is empty and <see cref="CombatState.Lunging"/> is null
    /// (M1-16e-4 lead's call 16: a grant ends at its holder's turn end);</item>
    /// <item>the condition step (<see cref="Clock.TurnStart"/>): <see cref="TurnStarted"/> first, then item 0 (the
    /// unit's <c>untilSourceTurnStart</c> windows end), item 3 (the tick batch), item 4 (a unit the batch killed skips
    /// the rest), item 7 (the events so far, <see cref="TurnStarted"/> included, are dispatched on
    /// <paramref name="firings"/>, so <c>turnStarted</c> triggers fire inside the step) and item 8 (the lost-turn check,
    /// whose events are dispatched too);</item>
    /// <item>if the unit still holds the turn and the run has not ended, <see cref="GameState.Phase"/> + 1, into its Act
    /// phase (<see cref="ClockStep.Act"/>).</item>
    /// </list>
    /// The events come back already dispatched, with what they fired; nothing is dispatched once the run has ended. A
    /// unit killed in its turn-start step has already emitted <see cref="TurnStarted"/> and leaves the turn vacated, for
    /// the settle loop to resume. Throws <see cref="InvalidOperationException"/> out of combat, on an ended run, while the
    /// turn is vacated, or while the fight is held before round 1.
    /// </summary>
    internal static (ImmutableArray<GameEvent> Events, GameState Next) StartTurn(RulesContext rules, GameState s, ref int firings)
    {
        ArgumentNullException.ThrowIfNull(rules);
        var combat = LiveTurn(s);
        var unit = combat.CurrentUnit;
        var opener = s.FindUnit(unit)!.Opener;
        s = s with { Phase = checked(s.Phase + 1), Step = ClockStep.TurnStart, TurnId = checked(s.TurnId + 1) };

        // The striker's first turn keeps what its opener charged; any other turn starts fresh.
        var fresh = opener?.Charged ?? default;
        var units = s.Units.ToBuilder();
        for (int i = 0; i < units.Count; i++)
        {
            var u = units[i];
            if (u.Id == unit)
            {
                if (u.Budget != fresh || opener is not null)
                {
                    units[i] = u with { Budget = fresh, Opener = null };
                }
            }
            else if (u.Budget.CampSpent)
            {
                units[i] = u with { Budget = u.Budget with { CampSpent = false } };
            }
        }

        // M1-16c-2 lead's call 3 (W 20.3 :2126-2129): the holder's own-turn lists start over. Every other unit next to
        // it now, of any faction, Hidden or not, in id order; no Lunge used yet. M1-16e-4 lead's call 16: the last holder's
        // Lunging grant ends with its turn.
        var at = s.FindUnit(unit)!.Pos;
        var adjacent = ImmutableArray.CreateBuilder<UnitId>();
        foreach (var u in units)
        {
            if (u.Id != unit && GridPos.Distance(u.Pos, at) == 1)
            {
                adjacent.Add(u.Id);
            }
        }

        var next = s with
        {
            Units = units.ToImmutable(),
            Combat = combat with { TurnStartAdjacent = adjacent.ToImmutable(), LungeUsed = [], Lunging = null },
        };
        next = opener is null
            ? Pools.Refill(rules, next, unit, RefillTag.Turn)
            : Pools.RefillKeeping(rules, next, unit, RefillTag.Turn, opener.TurnPools);

        var (events, started) = Clock.TurnStart(rules, next, unit, ref firings);
        if (started.Ended is null && started.Combat is { TurnVacated: false } after && after.CurrentUnit == unit)
        {
            started = started with { Phase = checked(started.Phase + 1), Step = ClockStep.Act };
        }

        return (events, started);
    }

    /// <summary>
    /// Ends the current unit's turn and starts the next (plan call 9): <see cref="EndTurn"/>, then <c>ResumeIfVacated</c>
    /// (passing the last slot runs the round end and wraps to slot 0 and round + 1, then the turn starts) on a fresh
    /// firing counter: <see cref="EndTurn"/>'s events are not dispatched, the next turn start's are. The engine
    /// dispatches the two halves separately (M1-12a plan call 10); this is for direct callers. Throws <see cref="InvalidOperationException"/> out of combat, on an ended run, or while the turn is
    /// vacated.
    /// </summary>
    public static (ImmutableArray<GameEvent> Events, GameState Next) Advance(RulesContext rules, GameState s)
    {
        var (ended, afterEnd) = EndTurn(rules, s);
        var (turn, next) = ResumeIfVacated(rules, afterEnd);
        return ([.. ended, .. turn], next);
    }

    /// <summary>
    /// Ends the current unit's turn without starting the next (M1-12a plan call 10): <see cref="EndCurrentTurn"/>
    /// (<see cref="TurnEnded"/>, then the unit's Momentum counted down (M1-20f), then the turn-end step), then
    /// <see cref="CombatState.Current"/> moves to the next slot
    /// with <see cref="CombatState.TurnVacated"/> set. It does not wrap: past the last slot, <see cref="CombatState.Current"/>
    /// equals the order's length, and <see cref="ResumeIfVacated(RulesContext, GameState)"/> wraps to slot 0 and round +
    /// 1. Between the two, no unit holds the turn: <c>turnEnded</c> triggers find the ending unit in
    /// <see cref="TurnEnded.Unit"/>, still in the state, and must not read <see cref="CombatState.CurrentUnit"/>. If the
    /// turn-end step ends the run, ends the fight or vacates the turn itself, the result is left as the step made it.
    /// Throws <see cref="InvalidOperationException"/> out of combat, on an ended run, or while the turn is vacated or
    /// the fight is held before round 1.
    /// </summary>
    public static (ImmutableArray<GameEvent> Events, GameState Next) EndTurn(RulesContext rules, GameState s)
    {
        ArgumentNullException.ThrowIfNull(rules);
        LiveTurn(s);
        var (ended, afterEnd) = EndCurrentTurn(rules, s);
        if (afterEnd.Ended is not null || afterEnd.Combat is not { TurnVacated: false } combat)
        {
            return (ended, afterEnd);
        }

        return (ended, afterEnd with { Combat = combat with { Current = combat.Current + 1, TurnVacated = true } });
    }

    /// <summary>
    /// The current unit's turn end, shared by <see cref="EndTurn"/> and <c>CombatEnd.EndIfWon</c> so both give the same
    /// order: <see cref="TurnEnded"/>, the unit's Momentum counted down (<see cref="AbilityModel.MomentumRules.TurnEnded"/>;
    /// M1-20f), then <see cref="GameState.Phase"/> + 1 into the turn-end step
    /// (<see cref="ClockStep.TurnEnd"/>) and its condition items (<see cref="Clock.TurnEnd"/>: repeat saves, decay,
    /// countdowns and expiry, trigger caps and fallbacks, then the unit's <c>untilSourceTurnEnd</c> windows). It does not
    /// dispatch. The caller has checked that a live, unvacated turn exists.
    /// </summary>
    internal static (ImmutableArray<GameEvent> Events, GameState Next) EndCurrentTurn(RulesContext rules, GameState s)
    {
        ArgumentNullException.ThrowIfNull(rules);
        var unit = s.Combat!.CurrentUnit;
        var events = ImmutableArray.CreateBuilder<GameEvent>();
        events.Add(new TurnEnded(unit));
        s = AbilityModel.MomentumRules.TurnEnded(s, unit, events);
        s = s with { Phase = checked(s.Phase + 1), Step = ClockStep.TurnEnd };
        var (step, next) = Clock.TurnEnd(rules, s, unit);
        events.AddRange(step);
        return (events.ToImmutable(), next);
    }

    /// <summary>Every unit's turn budget made fresh, the camp flag included (combat start, combat end, each tick).</summary>
    internal static GameState FreshBudgets(GameState s) =>
        s with { Units = s.Units.Select(u => u.Budget == default ? u : u with { Budget = default }).ToImmutableArray() };

    /// <summary><c>ResumeIfVacated</c> on a fresh firing counter.</summary>
    public static (ImmutableArray<GameEvent> Events, GameState Next) ResumeIfVacated(RulesContext rules, GameState s)
    {
        int firings = 0;
        return ResumeIfVacated(rules, s, ref firings);
    }

    /// <summary>
    /// Starts the turn a dead unit vacated (plan call 11), or the next turn after <see cref="EndTurn"/> (M1-12a plan
    /// call 10); callers run it after <c>CombatEnd.EndIfWon</c>, once the command's queue has drained. It does nothing,
    /// returning <paramref name="s"/> itself, unless combat is active, the run has not ended,
    /// <see cref="CombatState.TurnVacated"/> is set and the order is non-empty. Otherwise it clears the flag; when
    /// <see cref="CombatState.Current"/> equals the order's length, the round ends (<see cref="RoundEnd"/>, its events
    /// dispatched on <paramref name="firings"/>) and the index wraps to slot 0 in round + 1; then <c>StartTurn</c> on
    /// <paramref name="firings"/>. If the round end's dispatch ends the run, ends the fight or wins it
    /// (<see cref="CombatEnd.IsWon"/>; M1-12b plan call 21), it returns there, the turn left vacated and unwrapped. The
    /// events come back already dispatched.
    /// </summary>
    internal static (ImmutableArray<GameEvent> Events, GameState Next) ResumeIfVacated(RulesContext rules, GameState s, ref int firings)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        var combat = s.Combat;
        if (combat is null || s.Ended is not null || !combat.TurnVacated || combat.Order.IsEmpty)
        {
            return (ImmutableArray<GameEvent>.Empty, s);
        }

        var ended = ImmutableArray<GameEvent>.Empty;
        if (combat.Current == combat.Order.Length)
        {
            // The boss-action seam (M1-24) is before this: between EndTurn and the resumption.
            var (roundEnd, afterRound) = RoundEnd(rules, s);
            (s, ended) = roundEnd.IsEmpty ? (afterRound, roundEnd) : TriggerDispatch.Run(rules, afterRound, roundEnd, ref firings);
            // A fight the round end's dispatch won starts no next turn (M1-12b plan call 21): the turn stays vacated
            // and unwrapped, and the settle loop's next pass ends the fight.
            if (s.Ended is not null || s.Combat is null || CombatEnd.IsWon(s))
            {
                return (ended, s);
            }

            combat = s.Combat with { Current = 0, Round = checked(combat.Round + 1), TurnVacated = false };
        }
        else
        {
            combat = combat with { TurnVacated = false };
        }

        var (started, next) = StartTurn(rules, s with { Combat = combat }, ref firings);
        return ([.. ended, .. started], next);
    }

    /// <summary>
    /// The round end (M1-12a plan call 9; CO 5.4, 5.6), run once per round wrap, after the last slot's turn-end step and
    /// the boss actions that follow it: every window whose source is gone ends (<see cref="Clock.RoundEnd"/>). It does
    /// not dispatch. The M3 round-end environment step joins it.
    /// </summary>
    internal static (ImmutableArray<GameEvent> Events, GameState Next) RoundEnd(RulesContext rules, GameState s) =>
        Clock.RoundEnd(rules, s);

    /// <summary>
    /// <paramref name="unit"/>'s movement left this turn, the one formula (M1-13b plan call 1; D-18, subtract, not
    /// rescale: M1-10 rulings record 2.1): 0 while its folded <c>speed</c> is 0, whatever it was granted (Grappled
    /// refuses movement even with granted movement: M1-10 rulings record 6.3); while it is
    /// <see cref="TurnBudget.Stopped"/>, the movement granted since the stop minus the movement used since, never below 0,
    /// so a later rise of its speed gives none back (VG 7.4; M1-10 rulings record 2.2; M1-20c plan call 3); otherwise its
    /// speed plus its <see cref="TurnBudget.MovementGranted"/> minus its <see cref="TurnBudget.MovementUsed"/>, never
    /// below 0. Throws <see cref="ArgumentException"/> for an unknown unit.
    /// </summary>
    public static long MovementLeft(RulesContext rules, GameState s, UnitId unit)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        var holder = s.FindUnit(unit) ?? throw new ArgumentException($"Unknown unit {unit.Value}.", nameof(unit));
        long speed = Effects.Number(rules, s, unit, "speed");
        if (speed == 0)
        {
            return 0;
        }

        var budget = holder.Budget;
        if (budget.Stopped)
        {
            return Math.Max(0, checked((long)(budget.MovementGranted - budget.StopGranted) - (budget.MovementUsed - budget.StopUsed)));
        }

        return Math.Max(0, checked(speed + budget.MovementGranted - budget.MovementUsed));
    }

    /// <summary>
    /// What <paramref name="unit"/>'s next step costs (M1-13b plan call 1; CO 6.7; M1-10 rulings record 6.3): 2 when it
    /// holds the <c>crawling</c> flag (<see cref="Conditions.CrawlingFlag"/>) or <paramref name="drag"/> is set,
    /// otherwise 1. Crawl and drag costs never multiply, so a step never costs more than 2. <paramref name="to"/> is the
    /// M2 Rough slot and is not read, so an off-map square does not throw. Throws <see cref="ArgumentException"/> for an
    /// unknown unit.
    /// </summary>
    public static int StepCost(RulesContext rules, GameState s, UnitId unit, GridPos to, bool drag = false)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        _ = s.FindUnit(unit) ?? throw new ArgumentException($"Unknown unit {unit.Value}.", nameof(unit));
        _ = to;
        return drag || Conditions.HasFlag(rules, s, unit, Conditions.CrawlingFlag) ? 2 : 1;
    }

    /// <summary>
    /// What standing costs <paramref name="unit"/> (M1-13b plan call 1; CO 6.7; M1-10 rulings record 6.3, "the stand
    /// cost is taken from the current speed"): half its folded <c>speed</c>, rounded down, minimum 1. Whether it is paid
    /// in movement or by the action (D-18's stand gap) is the Stand command's. Throws <see cref="ArgumentException"/>
    /// for an unknown unit.
    /// </summary>
    public static long StandCost(RulesContext rules, GameState s, UnitId unit)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        _ = s.FindUnit(unit) ?? throw new ArgumentException($"Unknown unit {unit.Value}.", nameof(unit));
        return Math.Max(1, IntMath.FloorDiv(Effects.Number(rules, s, unit, "speed"), 2));
    }

    // The combat state of a turn some unit holds: in combat, not ended, not vacated, not held before round 1.
    private static CombatState LiveTurn(GameState s)
    {
        ArgumentNullException.ThrowIfNull(s);
        if (s.Ended is not null)
        {
            throw new InvalidOperationException("The run has ended.");
        }

        var combat = s.Combat ?? throw new InvalidOperationException("No fight is in progress.");
        if (combat.TurnVacated)
        {
            throw new InvalidOperationException("The turn is vacated; resume it with ResumeIfVacated.");
        }

        if (combat.BeforeRound1)
        {
            throw new InvalidOperationException("Round 1 has not started; start it with BeginRound1.");
        }

        return combat;
    }
}
