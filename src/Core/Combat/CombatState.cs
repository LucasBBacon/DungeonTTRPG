using System.Collections.Immutable;

namespace Dungeon.Core.Combat;

/// <summary>
/// A fight in progress (M1-10 plan call 4): the initiative order fixed at combat start, the index of the slot whose turn
/// it is, and the round (from 1). <see cref="TurnVacated"/> is set when no unit holds the turn: its holder died, or its
/// turn ended and the next has not started (<c>Turns.EndTurn</c>; M1-12a plan call 10, which widens the M1-10 meaning).
/// Then <see cref="Current"/> is the index the next turn takes (in the shrunk order, after a death), and
/// <see cref="Current"/> equal to the order's length (an empty order included) means the next turn wraps to slot 0 in a
/// new round.
/// <see cref="BeforeRound1"/> is the "before round 1" marker (M1-11 plan call 7; M1-10 rulings record 5, step 6): the
/// fight is recorded but round 1 has not started, so no unit holds the turn; it is valid only with round 1, current 0,
/// the turn not vacated and a non-empty order.
/// <see cref="TurnStartAdjacent"/> and <see cref="LungeUsed"/> are the turn holder's own-turn lists (M1-16c-2 lead's
/// call 3; W 7.6): the units adjacent to it when its turn started, and the units its Lunge has already been used against
/// this turn. Each is id-sorted with no duplicates, empty before round 1, never names the unit holding the turn, and need
/// not name units still in the state. An uninitialised list is held as an empty one. The record compares
/// <see cref="Order"/> and both lists by reference; compare them with <c>SequenceEqual</c>.
/// <see cref="Lunging"/> is the turn holder's Lunging grant (M1-16e-4): null before round 1; <c>Used</c> 0 to 2; it may
/// survive a vacated turn until the next turn start.
/// </summary>
public sealed record CombatState(
    ImmutableArray<UnitId> Order, int Current, long Round, bool TurnVacated = false, bool BeforeRound1 = false,
    ImmutableArray<UnitId> TurnStartAdjacent = default, ImmutableArray<UnitId> LungeUsed = default, LungingGrant? Lunging = null)
{
    private readonly ImmutableArray<UnitId> _turnStartAdjacent = TurnStartAdjacent.IsDefault ? [] : TurnStartAdjacent;
    private readonly ImmutableArray<UnitId> _lungeUsed = LungeUsed.IsDefault ? [] : LungeUsed;

    /// <summary>The units adjacent to the holder at its turn start: id-sorted; never an uninitialised array.</summary>
    public ImmutableArray<UnitId> TurnStartAdjacent
    {
        get => _turnStartAdjacent;
        init => _turnStartAdjacent = value.IsDefault ? [] : value;
    }

    /// <summary>The units the holder's Lunge has been used against this turn: id-sorted; never an uninitialised array.</summary>
    public ImmutableArray<UnitId> LungeUsed
    {
        get => _lungeUsed;
        init => _lungeUsed = value.IsDefault ? [] : value;
    }

    /// <summary>
    /// The unit in the current slot: the unit whose turn it is, unless <see cref="TurnVacated"/> or
    /// <see cref="BeforeRound1"/> is set (then no unit holds the turn).
    /// </summary>
    public UnitId CurrentUnit => Order[Current];

    /// <summary>
    /// Whether <paramref name="unit"/> holds the turn: neither <see cref="TurnVacated"/> nor <see cref="BeforeRound1"/>
    /// is set, and it is the <see cref="CurrentUnit"/>. A command by any other unit is
    /// <see cref="CommandError.NotYourTurn"/>.
    /// </summary>
    internal bool HoldsTurn(UnitId unit) => !TurnVacated && !BeforeRound1 && CurrentUnit == unit;
}

/// <summary>
/// A Lunging grant (M1-16e-4 lead's call 16; owner answers 22 and 31): the unit the holder named when it took the grant,
/// and the granted squares used so far ("used, never left", as <see cref="TurnBudget"/> counts movement), 0 to
/// <c>PropertyRules.LungingSquares</c> inclusive. A grant whose squares are all used stays live until the holder's next
/// weapon attack or its turn end.
/// </summary>
public sealed record LungingGrant(UnitId Target, int Used);

/// <summary>Why a run ended (DH 10.1, D-08). Only <see cref="HeroDeath"/> is produced in M1-10.</summary>
public enum RunEndCause { HeroDeath, Victory, Unravelled }

/// <summary>
/// The end of a run (DH 10.1, D-08): its cause and, for <see cref="RunEndCause.HeroDeath"/> only, the sequence id of
/// the damage event that killed the hero. After it the core refuses every command.
/// </summary>
public sealed record RunEnd(RunEndCause Cause, long? KillingEventId);
