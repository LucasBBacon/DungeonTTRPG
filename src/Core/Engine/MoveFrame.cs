using System.Collections.Immutable;

namespace Dungeon.Core;

/// <summary>
/// Which side of the step a suspended <see cref="MoveFrame"/> sits on (M1-16d-2 lead's call 1).
/// Leave: before the step, the mover on its old square (opportunity attacks). Enter: after the step, the mover on the
/// square it entered, its movement spent (Receive or Kiter's Step, M1-16e-4 lead's call 13).
/// </summary>
public enum MovePhase
{
    /// <summary>Before the step: the mover is on its old square (opportunity attacks).</summary>
    Leave,

    /// <summary>After the step: the mover is on the square it entered, its movement spent (Receive or Kiter's Step).</summary>
    Enter,
}

/// <summary>
/// A combat step suspended on an "ask me" reaction (M1-14b plan call 7; W 8, AB 7.3), held in
/// <see cref="GameState.Moving"/> while a <see cref="DecisionKind.Reaction"/> decision is pending. In the
/// <see cref="MovePhase.Leave"/> <see cref="Phase"/>, <see cref="Mover"/>'s own step <see cref="Dir"/> (a drag when
/// <see cref="Drag"/> is set) has passed its check and not yet been taken: the mover is still on its old square, and no
/// d20 of the asked attack is drawn. <see cref="Reactor"/>, a party provoker, is asked about its
/// <see cref="AbilityModel.ReactionTrigger.LeaveZone"/> reaction <see cref="Candidate"/>. Taking resolves that
/// attack and walks on to the provokers after the reactor; declining walks on to the reactor's candidates after
/// <see cref="Candidate"/> in ordinal order, then the provokers after it. When the walk finishes the step is taken.
/// In the <see cref="MovePhase.Enter"/> phase (M1-16d-2 lead's calls 1, 2 and 28) the step has been taken and the
/// mover's movement spent: the mover stands on the square it entered, and no d20 of the asked Receive is drawn.
/// <see cref="Reactor"/>, a party unit on "ask me", is asked about Receive (<see cref="Candidate"/> is
/// <c>verb.receive</c>) or Kiter's Step (<c>prop.kiters_step</c>, answered by <c>Engine.ResolveMoveKiter</c>; M1-16e-4
/// lead's call 13). The frame stores no start square and no later reactors: the answer rebuilds the start as
/// <c>Mover</c>'s square stepped against <see cref="Dir"/>, re-checks it (on the map, walkable, and for a
/// <see cref="Drag"/> where the dragged unit stands) and that the reactor is still offered the reaction on the step,
/// never steps the mover again, takes or declines it, walks on to the reactors after the reactor (recomputed, ids above
/// the reactor's; a Receive answer then runs the Kiter walk), which may ask again, then runs the shrine check on the
/// square entered.
/// <see cref="Held"/> holds the events of the suspended command(s) that can fire triggers (M1-12a plan call 12), as
/// <see cref="AbilityModel.AbilityFrame.Held"/> does: nothing is dispatched while the move is suspended, and the command
/// that completes it dispatches them first, then its own. The engine creates the frame with an empty list and fills it
/// (<c>Engine.HeldOf</c>). The record compares <see cref="Held"/> by reference; compare frames by their saves.
/// </summary>
public sealed record MoveFrame(
    UnitId Mover,
    Direction Dir,
    bool Drag,
    UnitId Reactor,
    string Candidate,
    ImmutableArray<GameEvent> Held,
    MovePhase Phase = MovePhase.Leave);
