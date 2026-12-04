namespace Dungeon.Core;

/// <summary>A request to change the game state. Applied by <see cref="Engine.Apply(GameState, Command)"/>.</summary>
public abstract record Command;

/// <summary>
/// Move a unit one square in a direction. <see cref="Dir"/> must be one of the eight named
/// directions; any other value is a programming error and <see cref="Engine.Apply(GameState, Command)"/> throws
/// <see cref="System.ArgumentOutOfRangeException"/> instead of returning a rejection. With <see cref="Drag"/> the unit
/// drags the unit it grapples (CO 18.4; M1-13b plan call 5): the step costs 2, and the held unit follows into the square
/// the mover left.
/// </summary>
public sealed record MoveCommand(UnitId Unit, Direction Dir, bool Drag = false) : Command;

/// <summary>Answer the pending decision by picking one of its options.</summary>
public sealed record AnswerDecisionCommand(DecisionId Decision, int OptionIndex) : Command;

/// <summary>
/// End <see cref="Unit"/>'s turn in combat (M1-10 plan call 9): refused out of combat, out of turn, and while the turn
/// is vacated (no unit holds it).
/// </summary>
public sealed record EndTurnCommand(UnitId Unit) : Command;

/// <summary>
/// <see cref="User"/> uses the ability <see cref="AbilityId"/> on <see cref="Target"/> (AB 14.3; M1-11 plan calls 3 to 5
/// and 10). In combat only the unit holding a live turn may use one; out of combat a use that affects no unit of another
/// faction takes one tick, as a step does (AB 6.8). The first failing check, in AB 14.3's order, is the refusal's
/// <see cref="CommandError"/> (<see cref="AbilityModel.AbilityUse.CheckTarget"/>).
/// </summary>
public sealed record UseAbilityCommand(UnitId User, string AbilityId, AbilityModel.AbilityTarget Target) : Command;

/// <summary>
/// Sets <see cref="Unit"/>'s policy for its reaction <see cref="AbilityId"/> to <see cref="Mode"/> (AB 7.3; M1-11 plan
/// call 13), replacing any earlier setting. It takes no tick and no budget, raises no event, and works in or out of
/// combat. Refused for an unknown unit (<see cref="CommandError.UnknownUnit"/>), an ability the unit does not hold
/// (<see cref="CommandError.UnknownAbility"/>), a non-reaction (<see cref="CommandError.NotAReaction"/>), "ask me" on
/// a non-party unit (<see cref="CommandError.AskMeIsPartyOnly"/>), and "while the pool is at least half" on a reaction
/// with no pool (<see cref="CommandError.PolicyNeedsPool"/>). An undefined <see cref="Mode"/> is a programming error
/// and <see cref="Engine.Apply(GameState, Command)"/> throws <see cref="System.ArgumentOutOfRangeException"/>.
/// </summary>
public sealed record SetReactionPolicyCommand(UnitId Unit, string AbilityId, AbilityModel.ReactionMode Mode) : Command;

/// <summary>
/// <see cref="Unit"/> stands up from prone (M1-13b plan call 4; CO 6.7; D-18). Refused for an unknown unit
/// (<see cref="CommandError.UnknownUnit"/>), in combat out of turn (<see cref="CommandError.NotYourTurn"/>), for a unit
/// holding no Prone (<see cref="CommandError.NotProne"/>) and under a <c>noOwnMovement</c> flag
/// (<see cref="CommandError.MovementDenied"/>). In combat it spends its stand cost (<see cref="Combat.Turns.StandCost"/>)
/// in movement when that much is left, otherwise the action (the stand gap: <see cref="CommandError.ActionDenied"/> while
/// a held condition denies the action, <see cref="CommandError.NoActionLeft"/> once it is spent). Out of combat it is a
/// tick, like a move, and costs nothing. It raises <see cref="UnitStood"/>, and Prone's <c>unitStood</c> trigger term ends it.
/// </summary>
public sealed record StandCommand(UnitId Unit) : Command;
