using Dungeon.Core.Items;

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
/// <see cref="CommandError"/> (<see cref="AbilityModel.AbilityUse.CheckTarget"/>). <see cref="Mode"/> is the attack's mode
/// (WA-4) and is read only by a weapon attack: any other ability refuses a mode with <see cref="CommandError.InvalidOption"/>,
/// and an undefined value throws <see cref="System.ArgumentOutOfRangeException"/>. It is null for every other use, and
/// the log writes it (<c>attackMode</c>) only when set. <see cref="DeclineVerb"/> is the verb opt-out (M1-16c-2 lead's
/// call 6; W 7.1): the weapon attack drops its optional verb (Push, Topple, Cleave). It is refused with
/// <see cref="CommandError.InvalidOption"/> on any other ability, and on a weapon attack whose weapon, or for a bash
/// whose shield, has no optional verb (unarmed and improvised included); on an optional verb that is off for this
/// attack it changes nothing. The log writes it (<c>declineVerb</c>) only when true. <see cref="Cure"/> is the id of the
/// condition that a talent on the ability's heal is to end (M1-21b; VG 7.6); null leaves the choice to the talent's record,
/// the first of its list that the user still holds after the heal. It is refused with
/// <see cref="CommandError.InvalidOption"/> unless a talent of the user ends that condition on this heal and the user holds
/// it before the heal. If the heal itself ends it first, the talent ends nothing else. The log writes it (<c>cure</c>) only
/// when set.
/// </summary>
public sealed record UseAbilityCommand(
    UnitId User, string AbilityId, AbilityModel.AbilityTarget Target, AttackMode? Mode = null, bool DeclineVerb = false,
    string? Cure = null) : Command;

/// <summary>
/// Sets <see cref="Unit"/>'s policy for its reaction <see cref="AbilityId"/> to <see cref="Mode"/> (AB 7.3; M1-11 plan
/// call 13), replacing any earlier setting. It takes no tick and no budget, raises no event, and works in or out of
/// combat. Refused for an unknown unit (<see cref="CommandError.UnknownUnit"/>), an ability the unit does not hold
/// (<see cref="CommandError.UnknownAbility"/>), a non-reaction (<see cref="CommandError.NotAReaction"/>), "ask me" on
/// a non-party unit (<see cref="CommandError.AskMeIsPartyOnly"/>), "while the pool is at least half" on a reaction
/// with no pool (<see cref="CommandError.PolicyNeedsPool"/>), and "if it changes the outcome" on a <c>leaveZone</c>
/// reaction (<see cref="CommandError.PolicyNeedsRoll"/>; M1-14b). An undefined <see cref="Mode"/> is a programming error
/// and <see cref="Engine.Apply(GameState, Command)"/> throws <see cref="System.ArgumentOutOfRangeException"/>.
/// </summary>
public sealed record SetReactionPolicyCommand(UnitId Unit, string AbilityId, AbilityModel.ReactionMode Mode) : Command;

/// <summary>
/// Sets <see cref="Unit"/>'s off-turn <c>onHit</c> policy to <see cref="Policy"/> (M1-16d-2 owner answer 13; lead's calls 16
/// and 17): whether a charge ability is spent automatically when the unit's opportunity attack or Receive hits
/// (<see cref="Unit.OffTurnOnHit"/>). Practised Hand's free Empower line on a Receive does not follow it (M1-21e; VG 7.12).
/// It replaces any earlier setting, takes no tick and no budget, raises no event, and
/// works in or out of combat and on any unit's turn; it lasts for the run. Refused for an unknown unit
/// (<see cref="CommandError.UnknownUnit"/>) and for any policy but <see cref="AbilityModel.OnHitPolicy.Never"/> on a non-party unit
/// (<see cref="CommandError.OnHitPolicyIsPartyOnly"/>; M1-23 lifts it). An undefined <see cref="Policy"/> is a programming
/// error and <see cref="Engine.Apply(GameState, Command)"/> throws <see cref="System.ArgumentOutOfRangeException"/>.
/// </summary>
public sealed record SetOnHitPolicyCommand(UnitId Unit, AbilityModel.OnHitPolicy Policy) : Command;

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

/// <summary>
/// <see cref="Unit"/> tries to escape the grapple it is held in (M1-14a plan call 7; CO 18.4: "Escape (action,
/// Athletics or Acrobatics against 10 + the holder's Fortitude); a success also stands it up for free"). Refused, in
/// order, for an unknown unit (<see cref="CommandError.UnknownUnit"/>), out of combat
/// (<see cref="CommandError.NotInCombat"/>), out of turn (<see cref="CommandError.NotYourTurn"/>), a
/// <see cref="Skill"/> other than Athletics or Acrobatics (<see cref="CommandError.InvalidOption"/>), a unit holding no
/// Grappled (<see cref="CommandError.NotGrappled"/>), a held condition that denies the action
/// (<see cref="CommandError.ActionDenied"/>) and a spent action (<see cref="CommandError.NoActionLeft"/>). It spends the
/// action and raises <see cref="SkillContested"/> against the holder; a success raises <see cref="GrappleEscaped"/>, whose
/// <c>grappleEscaped</c> trigger term ends Grappled (Grappling follows through its link), then, for a Prone unit,
/// <see cref="UnitStood"/> with <see cref="StandRoute.Free"/>. Movement used is unchanged.
/// </summary>
public sealed record EscapeCommand(UnitId Unit, Stats.Skill Skill) : Command;

/// <summary>
/// <see cref="Unit"/> lets go of the unit it grapples (M1-14a plan call 7; CO 18.4: "Release is free."). Refused, in
/// order, for an unknown unit (<see cref="CommandError.UnknownUnit"/>), out of combat
/// (<see cref="CommandError.NotInCombat"/>), out of turn (<see cref="CommandError.NotYourTurn"/>) and for a unit that
/// grapples no one (<see cref="CommandError.NotGrappling"/>). It costs nothing and ends the held unit's Grappled with
/// <see cref="Conditions.ConditionEndReason.Ended"/>; Grappling follows through its link.
/// </summary>
public sealed record ReleaseCommand(UnitId Unit) : Command;

/// <summary>The kind of place a <see cref="MoveItemCommand"/> sends an item to (M1-15a plan call 6).</summary>
public enum PlaceKind { WeaponSet, Armour, Belt, Pack }

/// <summary>
/// Where a <see cref="MoveItemCommand"/> sends an item: a place of kind <see cref="Kind"/> held by <see cref="Owner"/>.
/// <see cref="Set"/> and <see cref="Hand"/> are read only for <see cref="PlaceKind.WeaponSet"/>, and <see cref="Index"/>
/// (the belt slot) only for <see cref="PlaceKind.Belt"/>; a pack place takes the next pack index itself. A non-default
/// value in a field the kind does not read is refused <see cref="CommandError.InvalidTarget"/>.
/// </summary>
public readonly record struct ItemPlace(PlaceKind Kind, UnitId Owner, WeaponSetId Set = WeaponSetId.A, Hand Hand = Hand.Main, int Index = 0);

/// <summary>
/// The out-of-combat party view moves item <see cref="Item"/> to <see cref="To"/> (M1-15a plan call 6; ITEMS 7.1, 18.1
/// row 19): any party unit's item to any party unit's place. It has no actor and takes no tick: <c>Tick</c>,
/// <c>Phase</c>, <c>Step</c> and <c>NextEventSeq</c> are unchanged and no stream is drawn. Into a pack, a stack first
/// fills matching stacks there and any remainder takes the next pack index if it fits; into a one-slot place it moves,
/// merges into a matching belt stack with room, or exchanges with the occupant. Armour goes on, comes off or changes
/// bodies (<see cref="ItemEquipped"/>) only while <see cref="Items.Inventory.ArmourChangeAllowed"/> (M1-18c). Refused, in order, with
/// <see cref="CommandError.UnknownItem"/>, <see cref="CommandError.UnknownUnit"/>, <see cref="CommandError.InCombat"/>,
/// <see cref="CommandError.InvalidTarget"/> (which covers anything but armour from a pack or a body entering an armour
/// slot), <see cref="CommandError.Untrained"/> (armour entering the armour slot of a unit not trained in its category, the
/// displaced piece of an exchange included), <see cref="CommandError.RestOnly"/>, then the legality reasons
/// (<see cref="CommandError.NotBeltable"/>, then, per weapon set the command changes, <see cref="CommandError.Untrained"/>
/// (a shield entering the set of a unit without shield training), <see cref="CommandError.WrongHand"/>,
/// <see cref="CommandError.HandBlocked"/>) and the room reasons (<see cref="CommandError.OverCapacity"/>, <see cref="CommandError.BeltFull"/>,
/// <see cref="CommandError.PackFull"/>). An undefined <see cref="PlaceKind"/>, set or hand is a programming error and
/// <see cref="Engine.Apply(GameState, Command)"/> throws <see cref="System.ArgumentOutOfRangeException"/>.
/// </summary>
public sealed record MoveItemCommand(int Item, ItemPlace To) : Command;

/// <summary>
/// <see cref="Unit"/> swaps its active weapon set, A to B or B to A (M1-15b plan call 4; ITEMS 7.1; M1-15a owner ruling 1).
/// It moves no item and raises <see cref="WeaponSetsSwapped"/>, whose fold flips <see cref="Unit.ActiveSet"/>.
/// Swapping to an empty set is allowed. Out of combat it is free; in combat it spends the bonus action. Neither takes a
/// tick: <c>Tick</c>, <c>Phase</c>, <c>NextEventSeq</c> and the stream counters are unchanged. Refused, in order, for an
/// unknown unit (<see cref="CommandError.UnknownUnit"/>), a unit not of the party (<see cref="CommandError.InvalidTarget"/>)
/// and, in combat only, out of turn (<see cref="CommandError.NotYourTurn"/>), while a held condition denies the bonus
/// action (<see cref="CommandError.BonusActionDenied"/>) and once it is spent (<see cref="CommandError.NoBonusActionLeft"/>).
/// </summary>
public sealed record SwapWeaponSetsCommand(UnitId Unit) : Command;

/// <summary>
/// <see cref="Unit"/> takes its Lunging grant naming <see cref="Target"/> (M1-16e-4 lead's calls 15, 19 and 20; owner
/// answers 22 and 31; W 18.2). A free command: it costs no action, bonus action, free interaction or movement, and takes no
/// tick. It spends one use of the <c>prop.lunging</c> pool of the item the unit holds in its active set (the main hand
/// first), raising <see cref="ItemChargeSpent"/> then <see cref="LungingGranted"/>, and sets
/// <see cref="Combat.CombatState.Lunging"/> to the target with 0 squares used. Refused, in order, for an unknown unit
/// (<see cref="CommandError.UnknownUnit"/>), a unit not of the party (<see cref="CommandError.InvalidTarget"/>), out of
/// combat (<see cref="CommandError.NotInCombat"/>), out of turn (<see cref="CommandError.NotYourTurn"/>), while a grant is
/// live (<see cref="CommandError.LungingActive"/>), with no use left in the active set (<see cref="CommandError.NoUsesLeft"/>),
/// under <c>noOwnMovement</c> (<see cref="CommandError.MovementDenied"/>), at speed 0
/// (<see cref="CommandError.NoMovementLeft"/>), then for the target: unknown (<see cref="CommandError.UnknownUnit"/>), the
/// unit itself, of its faction or at 0 HP (<see cref="CommandError.InvalidTarget"/>), or Hidden
/// (<see cref="CommandError.TargetHidden"/>). There is no range or sight check.
/// </summary>
public sealed record LungingCommand(UnitId Unit, UnitId Target) : Command;

/// <summary>
/// <see cref="Unit"/> exchanges the main-hand and off-hand items of its active weapon set (M1-16c-2 lead's call 11;
/// W 11.3 :1256-1259; ITEMS 7.1, 18.1). It raises two <see cref="ItemMoved"/>, the off-hand item to the main hand
/// first, then the main-hand item to the off hand. Out of combat it is free; in combat it spends the bonus action and
/// does not close an open Attack action. Neither takes a tick: <c>Tick</c>, <c>Phase</c>, <c>NextEventSeq</c> and the
/// stream counters are unchanged. Refused, in order, for an unknown unit (<see cref="CommandError.UnknownUnit"/>), a unit
/// not of the party or an active set with an empty hand (<see cref="CommandError.InvalidTarget"/>), in combat only out of
/// turn (<see cref="CommandError.NotYourTurn"/>), while a held condition denies the bonus action
/// (<see cref="CommandError.BonusActionDenied"/>) and once it is spent (<see cref="CommandError.NoBonusActionLeft"/>),
/// then by <see cref="Inventory.CheckSet"/> on the exchanged set (<see cref="CommandError.WrongHand"/>,
/// <see cref="CommandError.HandBlocked"/>).
/// </summary>
public sealed record SwapHandsCommand(UnitId Unit) : Command;

/// <summary>
/// <see cref="ItemPlace.Owner"/> retrieves item <see cref="Item"/> from its own pack to its belt or to its empty spare
/// weapon set (M1-15b plan call 5; ITEMS 7.1, 7.2): <see cref="To"/> names a belt slot (<see cref="ItemPlace.Index"/>) or
/// the spare set and a hand, read as <see cref="MoveItemCommand"/>'s place is. Onto a belt slot holding a matching stack
/// with room it merges as many doses as fit and leaves the rest in the pack; otherwise the item moves whole. Retrieve
/// never exchanges. In combat it spends the action (<c>packInCombat: action</c>); out of combat it is free. Neither takes
/// a tick. Refused, in order: <see cref="CommandError.UnknownItem"/>; <see cref="CommandError.UnknownUnit"/> (the owner);
/// <see cref="CommandError.InvalidTarget"/> (the owner is not of the party, the item is not in its pack, the place is
/// not a belt or weapon set, a field the kind does not read is set, the belt index is negative, the set is not the spare
/// or the spare is not empty); <see cref="CommandError.InCombat"/> for a failsafe (a talisman) in combat; in combat only,
/// <see cref="CommandError.NotYourTurn"/>, <see cref="CommandError.ActionDenied"/> and
/// <see cref="CommandError.NoActionLeft"/>; <see cref="CommandError.NotBeltable"/>; <see cref="CommandError.Untrained"/>
/// (a shield entering the spare set of a unit without shield training), <see cref="CommandError.WrongHand"/> and
/// <see cref="CommandError.HandBlocked"/>; then, for a belt, <see cref="CommandError.OverCapacity"/> and
/// <see cref="CommandError.BeltFull"/> (an index past capacity, or a slot no dose can enter). An undefined
/// <see cref="PlaceKind"/>, set or hand is a programming error and <see cref="Engine.Apply(GameState, Command)"/> throws
/// <see cref="System.ArgumentOutOfRangeException"/>.
/// </summary>
public sealed record RetrieveCommand(int Item, ItemPlace To) : Command;

/// <summary>
/// <see cref="Unit"/> picks up item <see cref="Item"/> from the ground in or next to its square (M1-15b plan call 6;
/// ITEMS 7.1: the free interaction in combat, and "it always succeeds"). The destination is automatic: a beltable item
/// first fills the unit's matching belt stacks, lowest index first, then takes the lowest free belt slot unless the belt
/// is over capacity; a weapon goes to the empty spare set's main hand; anything else, and any remainder, is claimed for
/// the fight. It spends the free interaction and takes no tick. Refused, in order: <see cref="CommandError.UnknownItem"/>;
/// <see cref="CommandError.UnknownUnit"/>; <see cref="CommandError.NotInCombat"/>; <see cref="CommandError.NotYourTurn"/>;
/// <see cref="CommandError.InvalidTarget"/> (the unit is not of the party, the item is not on the ground, or it is a key);
/// <see cref="CommandError.NotAdjacent"/> (more than one square away); <see cref="CommandError.NoFreeInteraction"/>.
/// </summary>
public sealed record PickUpCommand(UnitId Unit, int Item) : Command;

/// <summary>
/// <see cref="Unit"/> drinks one dose of potion <see cref="Item"/> from its own belt and heals its Recovery (M1-18a;
/// CN 7.2). The drinker is the only target. In combat it spends the bonus action and does not close an open Attack action
/// (AB 7.1). Out of combat it takes one tick, whose turn-start steps run first (Bleeding ticks before the heal), and
/// spends nothing. It raises <see cref="ItemUsed"/>, then <see cref="ItemDestroyed"/> for the last dose, then
/// <see cref="HealApplied"/> and the end of each condition the heal cures. Refused, in order:
/// <see cref="CommandError.UnknownItem"/>; <see cref="CommandError.UnknownUnit"/>; <see cref="CommandError.InvalidTarget"/>
/// (the unit is not of the party or is below 1 HP, or the item has no use); <see cref="CommandError.NotOnBelt"/>; in
/// combat, <see cref="CommandError.NotYourTurn"/>, <see cref="CommandError.BonusActionDenied"/> and
/// <see cref="CommandError.NoBonusActionLeft"/>; out of combat, <see cref="CommandError.BonusActionDenied"/>; then
/// <see cref="CommandError.FullHealth"/>.
/// </summary>
public sealed record DrinkCommand(UnitId Unit, int Item) : Command;

/// <summary>
/// The party takes a short rest (M1-18b; AB 15; DH 11.3): <see cref="Combat.Rests.Ticks"/> ticks of waiting, out of
/// combat, then 1 supply is spent, each living party unit heals its Recovery plus the party's best Medicine bonus, and
/// the <c>rest</c> pools refill (<see cref="RestCompleted"/>). When a fight begins, an enemy comes into view or a
/// level-up is asked about (M1-21f) after any tick, the last included, the rest stops there with
/// <see cref="RestInterrupted"/>: the ticks passed and what they did stay, and nothing is spent, healed or refilled.
/// Refused as <see cref="Combat.Rests.Check"/> says, in order: <see cref="CommandError.InCombat"/>;
/// <see cref="CommandError.HostileAware"/>; <see cref="CommandError.NoSupply"/>.
/// </summary>
public sealed record ShortRestCommand : Command;
