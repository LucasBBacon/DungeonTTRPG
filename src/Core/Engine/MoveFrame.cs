using System.Collections.Immutable;

namespace Dungeon.Core;

/// <summary>
/// A combat step suspended on an "ask me" opportunity attack (M1-14b plan call 7; W 8, AB 7.3), held in
/// <see cref="GameState.Moving"/> while a <see cref="DecisionKind.Reaction"/> decision is pending. <see cref="Mover"/>'s
/// own step <see cref="Dir"/> (a drag when <see cref="Drag"/> is set) has passed its check and not yet been taken: the
/// mover is still on its old square, and no d20 of the asked attack is drawn. <see cref="Reactor"/>, a party provoker,
/// is asked about its <see cref="AbilityModel.ReactionTrigger.LeaveZone"/> reaction <see cref="Candidate"/>. Taking resolves that
/// attack and walks on to the provokers after the reactor; declining walks on to the reactor's candidates after
/// <see cref="Candidate"/> in ordinal order, then the provokers after it. When the walk finishes the step is taken.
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
    ImmutableArray<GameEvent> Held);
