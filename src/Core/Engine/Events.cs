using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;

namespace Dungeon.Core;

/// <summary>Something that happened while applying a command, in the order it happened.</summary>
public abstract record GameEvent;

public sealed record UnitMoved(UnitId Unit, GridPos From, GridPos To) : GameEvent;

/// <summary>
/// Out of combat, <paramref name="Unit"/>'s move was refused by a condition denial (<paramref name="Reason"/>:
/// <see cref="CommandError.MovementDenied"/>, <see cref="CommandError.MovingTowardFear"/> or, at speed 0,
/// <see cref="CommandError.NoMovementLeft"/>), so the tick passed as a wait and the unit stayed where it was (M1-13a
/// final-review ruling F1). Emitted at the tick's step phase, in place of <see cref="UnitMoved"/>. It raises no rule
/// event.
/// </summary>
public sealed record MoveDenied(UnitId Unit, CommandError Reason) : GameEvent;

/// <summary>The game clock advanced to <paramref name="Tick"/>.</summary>
public sealed record TickAdvanced(long Tick) : GameEvent;

/// <summary>The game now waits for an answer to <paramref name="Decision"/>.</summary>
public sealed record DecisionRequested(PendingDecision Decision) : GameEvent;

/// <summary>A pending decision was answered; <paramref name="ChosenOption"/> is the option's value, not its index.</summary>
public sealed record DecisionResolved(DecisionId Decision, UnitId Unit, int ChosenOption) : GameEvent;

/// <summary>The square at <paramref name="Pos"/> became <paramref name="Tile"/>.</summary>
public sealed record TileChanged(GridPos Pos, Tile Tile) : GameEvent;

/// <summary>
/// A trigger's <c>applyEffect</c> gave <paramref name="Holder"/> a new instance <paramref name="Seq"/> of
/// <paramref name="EffectId"/>, from <paramref name="Source"/> (the triggering effect's holder).
/// </summary>
public sealed record EffectApplied(long Seq, string EffectId, UnitId Holder, EffectSource Source) : GameEvent;

/// <summary>A trigger of the instance <paramref name="Seq"/> called the C# hook <paramref name="HookId"/>; the events the hook raises follow.</summary>
public sealed record HookFired(string HookId, long Seq) : GameEvent;

/// <summary>
/// A fight began (M1-10 plan call 6): <paramref name="Order"/> is the initiative rolled for it, in turn order. The record
/// compares <paramref name="Order"/> by reference; compare it with <c>SequenceEqual</c>.
/// </summary>
public sealed record CombatStarted(ImmutableArray<InitiativeEntry> Order) : GameEvent;

/// <summary><paramref name="Unit"/>'s turn began, in round <paramref name="Round"/> (M1-10 plan call 6).</summary>
public sealed record TurnStarted(UnitId Unit, long Round) : GameEvent;

/// <summary><paramref name="Unit"/>'s turn ended (M1-10 plan call 9).</summary>
public sealed record TurnEnded(UnitId Unit) : GameEvent;

/// <summary>
/// The damage event <paramref name="Seq"/> (M1-10 plan calls 1 and 11): <paramref name="Target"/> took
/// <paramref name="Total"/> and is now on <paramref name="HpAfter"/>.
/// </summary>
public sealed record DamageDealt(long Seq, UnitId Target, long Total, int HpAfter) : GameEvent;

/// <summary>A floor stopped the damage event <paramref name="Seq"/> on 1 HP (DH 20.3 step 4; M1-10 plan call 10).</summary>
public sealed record DamageClamped(long Seq, UnitId Target, ClampReason Reason) : GameEvent;

/// <summary>
/// <paramref name="Unit"/> reached 0 and was removed (M1-10 owner ruling 3); <paramref name="At"/> is its last square.
/// </summary>
public sealed record UnitDied(UnitId Unit, GridPos At) : GameEvent;

/// <summary>
/// The run ended (DH 10.1, D-08): <paramref name="KillingEventId"/> is the killing damage event's sequence id, present
/// only for <see cref="RunEndCause.HeroDeath"/>. It is the last event of its command.
/// </summary>
public sealed record RunEnded(RunEndCause Cause, long? KillingEventId) : GameEvent;

/// <summary>
/// The fight ended (DH 20.5 step 5; M1-10 plan call 12): <c>combatActive</c> is now false. It has no rule event (plan
/// call 14): a rule event needs a subject unit, and combat end has none.
/// </summary>
public sealed record CombatEnded(CombatEndReason Reason) : GameEvent;

/// <summary><paramref name="User"/> declared a use of <paramref name="AbilityId"/> and it passed validation (AB 14.3; M1-11 plan call 9).</summary>
public sealed record AbilityUsed(UnitId User, string AbilityId) : GameEvent;

/// <summary>
/// The use's cost was paid (AB 7.1): <paramref name="Charged"/> holds only the cost's own bits (an action, the bonus
/// action, the free interaction or movement), and <paramref name="Pools"/> the pool spend, if any, separate from the cost.
/// The record compares <paramref name="Pools"/> by reference; compare it with <c>SequenceEqual</c>.
/// </summary>
public sealed record AbilityCostPaid(UnitId User, string AbilityId, TurnBudget Charged, ImmutableArray<PoolSpend> Pools) : GameEvent;

/// <summary>
/// The units the use affects, locked in unit order (AB 14.3); an empty list is a legal use that resolves no target.
/// The record compares <paramref name="Targets"/> by reference; compare it with <c>SequenceEqual</c>.
/// </summary>
public sealed record TargetsLocked(UnitId User, ImmutableArray<UnitId> Targets) : GameEvent;

/// <summary><paramref name="Attacker"/>'s attack roll against <paramref name="Target"/> and its outcome.</summary>
public sealed record AttackRolled(UnitId Attacker, UnitId Target, AttackResult Result) : GameEvent;

/// <summary>
/// <paramref name="Source"/> declares a weapon attack on <paramref name="Target"/> (W 7.5 step 3; WA-52; M1-16b-2 plan
/// call 23), before the d20 is drawn: its <paramref name="AttackMode"/> (the attack kind), its folded
/// <paramref name="RollMode"/>, whether it is aimed (<paramref name="Aim"/>, M1-16c-2: W 7.1's Aim qualified), the roll
/// <paramref name="Ability"/>, and the <paramref name="Weapon"/> item record id (null for an unarmed strike and a
/// <c>natural.*</c> attack; a monster profile's item record id otherwise, plan call 23). Raised only on
/// the weapon-attack path, never for an ability with an attack <c>resolve</c>; it fires no trigger.
/// </summary>
public sealed record AttackDeclared(
    UnitId Source, UnitId Target, AttackKind AttackMode, RollMode RollMode, bool Aim, Ability Ability, string? Weapon, AttackRole Role = AttackRole.Primary) : GameEvent;

/// <summary>
/// <paramref name="Source"/>'s weapon hit took Exploit (W 6.3, W 7.5 step 8; WA-52; M1-16b-2 plan call 22):
/// <paramref name="Dice"/> extra dice of <paramref name="DieSides"/> sides (part 0's die), <paramref name="ViaAim"/> set when
/// the attack aimed without net advantage, so Exploit applied only through Aim (M1-16c-2 lead's call 18). Raised after the hit's damage, forced movement and effects, unless the run has ended, even when the
/// target died; it fires no trigger.
/// </summary>
public sealed record ExploitApplied(UnitId Source, int Dice, int DieSides, bool ViaAim) : GameEvent;

/// <summary>The outcome of a weapon verb that fired (W 20.3): 16c-1's two members and 16c-2's two (lead's call 12).</summary>
public enum VerbResult
{
    /// <summary>The verb's effect landed.</summary>
    Applied,

    /// <summary>The verb fired but its effect did not land.</summary>
    Missed,

    /// <summary>The target resisted: a save passed.</summary>
    Resisted,

    /// <summary>Something stopped the verb, such as a wall or a unit in the way.</summary>
    Blocked,
}

/// <summary>
/// <paramref name="Source"/>'s weapon verb <paramref name="Verb"/> fired on <paramref name="Targets"/> with
/// <paramref name="Result"/> (W 7.5 step 15, W 20.3). It fires no trigger and is never held by a suspended use.
/// </summary>
public sealed record VerbFired(string Verb, UnitId Source, ImmutableArray<UnitId> Targets, VerbResult Result) : GameEvent;

/// <summary><paramref name="Target"/>'s save against an ability and its outcome.</summary>
public sealed record SaveRolled(UnitId Target, CheckResult Result) : GameEvent;

/// <summary>
/// <paramref name="Unit"/>'s <paramref name="Save"/> failed without a draw (M1-13a plan call 5): it holds the flag
/// <c>autoFail.&lt;save&gt;</c>. It replaces <see cref="SaveRolled"/> for that save, an ability's or a repeat save, and no
/// own-save reaction window opens.
/// </summary>
public sealed record SaveAutoFailed(UnitId Unit, Save Save) : GameEvent;

/// <summary>
/// <paramref name="User"/>'s skill contest (M1-14a plan call 3): its <paramref name="Skill"/> against
/// <paramref name="Against"/>'s <paramref name="Defence"/> over <paramref name="Scope"/>, the kept
/// <paramref name="Natural"/>, the <paramref name="Total"/> (the natural plus the bonus), the <paramref name="Target"/> it
/// had to meet, the folded <paramref name="Mode"/> and whether it succeeded. <paramref name="Against"/> is null for Hide;
/// Search raises one per unit rolled against, and Escape one against the holder. It is neither an attack roll nor a save,
/// so no reaction window opens on it, and it raises no rule event.
/// </summary>
public sealed record SkillContested(
    UnitId User, UnitId? Against, SkillScope Scope, Skill Skill, Defence Defence, int Natural, long Total, long Target,
    RollMode Mode, bool Success) : GameEvent;

/// <summary>The damage dice rolled against <paramref name="Target"/>, before the ladder and the floors.</summary>
public sealed record DamageRolled(UnitId Target, DamageRoll Roll) : GameEvent;

/// <summary><paramref name="Reactor"/> took the reaction <paramref name="AbilityId"/> (AB 7.3).</summary>
public sealed record ReactionTaken(UnitId Reactor, string AbilityId) : GameEvent;

/// <summary>
/// <paramref name="Reactor"/> makes an opportunity attack with its <c>leaveZone</c> reaction <paramref name="AbilityId"/>
/// on <paramref name="Mover"/>, whose own step leaves its threatened zone (W 8; M1-14b plan call 5). A marker that opens
/// the attack's events (<see cref="ReactionTaken"/>, then <see cref="AttackRolled"/>, which carries the hit); it raises no
/// rule event.
/// </summary>
public sealed record OpportunityAttacked(UnitId Reactor, UnitId Mover, string AbilityId) : GameEvent;

/// <summary>
/// <paramref name="By"/>'s opportunity attack hit <paramref name="Mover"/>, and its stance <paramref name="StanceId"/> stops
/// it for the rest of its turn (Bar the Way, VG 7.4; M1-20c plan call 6). Raised by <see cref="AbilityModel.Resolution"/>
/// after the attack's events, once per stop, and written there: <see cref="Combat.TurnBudget.Stopped"/> with its two
/// baselines, and the squares left of a Lunging grant of the mover go with it. The step that provoked is then not taken. It raises no rule event.
/// </summary>
public sealed record MovementStopped(UnitId Mover, UnitId By, string StanceId) : GameEvent;

/// <summary>
/// <paramref name="Unit"/> took Empower, and the line of the verb <paramref name="VerbId"/> acts on its hit on
/// <paramref name="Target"/> (VG 6.6, a signature event of VG 7.1; M1-20e). What paid is said by
/// <see cref="AbilityCostPaid"/>, <see cref="MomentumCashedIn"/> or, for Practised Hand (M1-21e), <see cref="TurnAllowanceSpent"/>.
/// Raised by <see cref="AbilityModel.Resolution"/> once per such hit, after what the hit does to its target and before a
/// Skewer or a Cleave. It raises no rule event.
/// </summary>
public sealed record EmpowerApplied(UnitId Unit, UnitId Target, string VerbId) : GameEvent;

/// <summary>
/// <paramref name="Unit"/> has Momentum against <paramref name="Target"/>, in place of any it held (VG 6.7; M1-20f): its hit with
/// a Technique paid on Press or Empower has resolved. Raised after what the hit does to its target
/// (<see cref="EmpowerApplied"/>) and before a Skewer or a Cleave. It raises no rule event.
/// </summary>
public sealed record MomentumGained(UnitId Unit, UnitId Target) : GameEvent;

/// <summary>
/// <paramref name="Unit"/> took <paramref name="AbilityId"/>, Press or Empower, free on its hit on <paramref name="Target"/>, and
/// the Momentum it held there is gone (VG 6.7, a signature event of VG 7.1; M1-20f). It stands where a paid charge has its
/// <see cref="AbilityCostPaid"/>, before the hit's damage. It raises no rule event.
/// </summary>
public sealed record MomentumCashedIn(UnitId Unit, UnitId Target, string AbilityId) : GameEvent;

/// <summary>
/// <paramref name="Unit"/> spent its turn allowance <paramref name="PoolId"/> (VG 7.9; M1-21d), which its next turn start gives
/// back; one spent on the strike that opens a fight counts for its first turn, and the turn after gives it back. Raised before
/// what it pays for. It raises no rule event.
/// </summary>
public sealed record TurnAllowanceSpent(UnitId Unit, string PoolId) : GameEvent;

/// <summary>Why a Momentum ended without being cashed in (VG 6.7).</summary>
public enum MomentumEndReason
{
    /// <summary>The holder's next turn ended.</summary>
    Expired,

    /// <summary>The target died. A target that is Downed or flees comes with M2.</summary>
    TargetGone,

    /// <summary>The holder became incapacitated.</summary>
    OwnerIncapacitated,

    /// <summary>The fight ended.</summary>
    CombatEnded,
}

/// <summary>
/// The Momentum <paramref name="Unit"/> held against <paramref name="Target"/> ended for <paramref name="Reason"/>, unused (VG
/// 6.7; M1-20f). It raises no rule event. A holder that dies leaves the state with its Momentum and raises none.
/// </summary>
public sealed record MomentumEnded(UnitId Unit, UnitId Target, MomentumEndReason Reason) : GameEvent;

/// <summary>
/// The use of <paramref name="AbilityId"/> by <paramref name="User"/> has resolved every target (AB 14.3). It raises the
/// rule event <c>abilityResolved</c>, whose subject is the user. A use stopped by a run end has none.
/// </summary>
public sealed record AbilityResolved(UnitId User, string AbilityId) : GameEvent;

/// <summary>
/// A condition instance <paramref name="Seq"/> of <paramref name="ConditionId"/> was placed on <paramref name="Holder"/>
/// from <paramref name="Source"/> with <paramref name="Value"/> (M1-12a plan call 7). <paramref name="New"/> is false when
/// a second grant of a core definition (Steeled, Unyielding) re-stamped the existing instance instead (plan call 5).
/// </summary>
public sealed record ConditionApplied(long Seq, string ConditionId, UnitId Holder, EffectSource Source, int Value, bool New) : GameEvent;

/// <summary>
/// The condition instance <paramref name="Seq"/> of <paramref name="ConditionId"/> on <paramref name="Holder"/> ended for
/// <paramref name="Reason"/> (CO 8: every end on a living holder emits one; M1-12a plan call 7).
/// </summary>
public sealed record ConditionEnded(long Seq, string ConditionId, UnitId Holder, ConditionEndReason Reason) : GameEvent;

/// <summary>
/// <paramref name="Unit"/> lost its turn start to a hard condition (CO 5.7); <paramref name="ThisFight"/> is its count of
/// lost turn starts in this fight, this one included.
/// </summary>
public sealed record TurnStartLost(UnitId Unit, int ThisFight) : GameEvent;

/// <summary>
/// <paramref name="Unit"/> stood up from prone (M1-13a plan call 1), by <paramref name="Route"/> (M1-13b plan call 4). It
/// raises the rule event <c>unitStood</c>, whose subject is the unit that stood; Prone's <c>trigger</c> term then ends it.
/// Raised by <see cref="StandCommand"/>, and, with <see cref="StandRoute.Free"/>, for a Prone unit by a successful
/// <see cref="EscapeCommand"/> and by a talent on a heal (M1-21b; VG 7.6).
/// </summary>
public sealed record UnitStood(UnitId Unit, StandRoute Route) : GameEvent;

/// <summary>How a stand was paid (M1-13b plan call 4; D-18).</summary>
public enum StandRoute
{
    /// <summary>In movement (its stand cost), or out of combat, where a stand costs nothing.</summary>
    Movement,

    /// <summary>By the action, with movement left below the stand cost (the stand gap); movement is unchanged.</summary>
    Action,

    /// <summary>
    /// Free: stood for free by a successful Escape (CO 18.4; <see cref="EscapeCommand"/>), or by a talent on a heal
    /// (M1-21b; VG 7.6); movement is unchanged.
    /// </summary>
    Free,
}

/// <summary>
/// <paramref name="Unit"/> escaped the grapple <paramref name="Grappler"/> held on it (M1-13a plan call 1). It raises the
/// rule event <c>grappleEscaped</c>, whose subject is the unit that escaped; Grappled's trigger term then ends it.
/// Registered in M1-13a; raised by a successful <see cref="EscapeCommand"/> (M1-14a plan call 7).
/// </summary>
public sealed record GrappleEscaped(UnitId Unit, UnitId Grappler) : GameEvent;

/// <summary>
/// The CO 9.2 pipeline stopped an application of <paramref name="ConditionId"/> to <paramref name="Holder"/> from
/// <paramref name="Source"/> for <paramref name="Reason"/> (M1-12b plan call 4). It raises no rule event.
/// </summary>
public sealed record ConditionResisted(string ConditionId, UnitId Holder, EffectSource Source, ConditionResistReason Reason) : GameEvent;

/// <summary>
/// Why the CO 9.2 pipeline stopped an application (M1-12b plan call 4; the charm design's <c>ConditionResisted{reason}</c>).
/// <see cref="WardBlocked"/>, <see cref="Immune"/> and <see cref="TrinketProperty"/> are reserved
/// for later steps and never emitted yet.
/// </summary>
public enum ConditionResistReason
{
    /// <summary>The contest went the target's way (step 3).</summary>
    SavePassed,

    /// <summary>The target holds an instance the application cannot raise or replace (step 9; CO 6.3 to 6.5).</summary>
    AlreadyPresent,

    /// <summary>Steeled resists it (CO 7.2).</summary>
    Steeled,

    /// <summary>The target already holds a hard control (CO 6.6).</summary>
    AlreadyControlled,

    /// <summary>The floor's depth gate refuses hard control on a party unit (CO 7.2).</summary>
    DepthGate,

    /// <summary>The record's duration breaks the party-facing band (CO 5.3) and no override was given.</summary>
    PartyFacing,

    /// <summary>Unyielding resists it (CO 12.3).</summary>
    Unyielding,

    /// <summary>Party composure resists it (CO 7.2).</summary>
    Composure,

    /// <summary>A <c>blocks</c> relation refuses it (CO 9.1).</summary>
    Blocked,

    /// <summary>A <c>cancel</c> relation ended a held condition, and processing ends (CO 9.2 step 8).</summary>
    Cancelled,

    /// <summary>Its terms roll a repeat save with no fight on (D-23).</summary>
    OutOfCombat,

    /// <summary>A <c>sourceTied</c> condition whose source is gone.</summary>
    SourceGone,

    /// <summary>Reserved: a ward blocked it (M2).</summary>
    WardBlocked,

    /// <summary>Reserved: an immunity.</summary>
    Immune,

    /// <summary>An armour verb or a body-armour property stopped it at the gear step (AR 14.1; M1-17g-1).</summary>
    ArmourVerb,

    /// <summary>Reserved: a trinket property (M2).</summary>
    TrinketProperty,

    /// <summary>
    /// A <c>cond.grappled</c> whose source unit is already the source of a <c>cond.grappled</c> instance: one grapple per
    /// holder (M1-14a plan call 6; owner ruling 5). Checked at step 2, before the guards, and at the step-7
    /// re-check.
    /// </summary>
    AlreadyGrappling,
}

/// <summary>
/// <paramref name="Causer"/>'s forced move of <paramref name="Moved"/> (M1-13b plan call 8; CO 10.1): <paramref name="Kind"/>
/// from <paramref name="From"/> to <paramref name="To"/>, <paramref name="Squares"/> squares entered (each its own
/// <see cref="UnitMoved"/>, before this event), ended for <paramref name="Stop"/>, <paramref name="ShortReason"/> naming a
/// <see cref="ForcedStop.StopShort"/>'s reason. For an ability's forced move it is emitted after the separation check;
/// for a drag, before the move's single separation check. It raises no rule event.
/// </summary>
public sealed record ForcedMoved(
    UnitId Causer, UnitId Moved, ForcedKind Kind, GridPos From, GridPos To, int Squares, ForcedStop Stop, StopShortReason? ShortReason)
    : GameEvent;

/// <summary>
/// <paramref name="Causer"/>'s forced move of <paramref name="Moved"/> collided (M1-13b plan call 8; CO 10.1; D-09) while
/// <paramref name="Moved"/> stood on <paramref name="At"/>: with the unit <paramref name="Struck"/> on the blocking square,
/// or with a wall, a corner or the map edge (null). <paramref name="Amount"/> is the collision value
/// (<see cref="CollisionNumbers.Flat"/>); the damage follows as its own damage events, not a hit. Emitted once per
/// collision. It raises no rule event.
/// </summary>
public sealed record Collided(UnitId Causer, UnitId Moved, UnitId? Struck, GridPos At, int Amount) : GameEvent;

/// <summary>
/// <paramref name="Item"/> came into the run (M1-15a plan call 4; ITEMS 18.3). The instance carries its id (the run's
/// <see cref="GameState.NextItemId"/>), its place and its origin, so a kit issue is <c>Item.Origin.Channel</c>. Folded by
/// <see cref="InventoryFold"/>; it raises no rule event.
/// </summary>
public sealed record ItemCreated(ItemInstance Item) : GameEvent;

/// <summary>
/// Item <paramref name="Item"/> moved from <paramref name="From"/> to <paramref name="To"/> (M1-15a plan call 4). Moving
/// never costs ticks (ITEMS 7.2). Folded by <see cref="InventoryFold"/>; it raises no rule event.
/// </summary>
public sealed record ItemMoved(int Item, ItemLocation From, ItemLocation To) : GameEvent;

/// <summary>
/// Armour <paramref name="Item"/> went on, came off, or passed from one unit to another (M1-18c; ITEMS 18.1):
/// <paramref name="From"/>, <paramref name="To"/> or both are an <see cref="ArmourSlot"/>, and any other end is a pack. Its
/// pool spends stay on the item. Folded by <see cref="InventoryFold"/>, out of combat only; it raises no rule event.
/// </summary>
public sealed record ItemEquipped(int Item, ItemLocation From, ItemLocation To) : GameEvent;

/// <summary>
/// <paramref name="Doses"/> doses moved from stack <paramref name="From"/> into stack <paramref name="To"/> (M1-15a plan
/// call 4; ITEMS 12.8); a source left with none is deleted. Folded by <see cref="InventoryFold"/>; it raises no rule
/// event.
/// </summary>
public sealed record ItemMerged(int From, int To, int Doses) : GameEvent;

/// <summary>Where a coin change came from (M1 scope ruling 3.2).</summary>
public enum CoinSource { Found, Salvage, Sell, Scrap, Buy, Barter, Service, TicketLock, Kit }

/// <summary>
/// The party's coin changed by <paramref name="Delta"/>, from <paramref name="Source"/> (M1 scope ruling 3.2). Folded by
/// <see cref="InventoryFold"/>; it raises no rule event.
/// </summary>
public sealed record CoinChanged(int Delta, CoinSource Source) : GameEvent;

/// <summary>Why a unit dropped an item (M1-15b plan call 2). M2 appends <c>Routed</c>, <c>Yield</c> and <c>Disarmed</c>.</summary>
public enum DropReason { Death }

/// <summary>
/// Item <paramref name="Item"/>, held by <paramref name="Unit"/> at <paramref name="From"/>, fell to the ground at
/// <paramref name="To"/> for <paramref name="Reason"/> (M1-15b plan call 2; ITEMS 18.1, ENM 15.6: loot is never
/// destroyed). Folded by <see cref="InventoryFold"/>; it raises no rule event.
/// </summary>
public sealed record ItemDropped(int Item, UnitId Unit, ItemLocation From, GroundSpot To, DropReason Reason) : GameEvent;

/// <summary>
/// Item <paramref name="Item"/> moved from <paramref name="From"/> to <paramref name="To"/>: a mid-fight pickup the unit
/// holds outside every capacity, unusable until the summary resolves it (M1-15b plan call 2; ITEMS 5.4, 7.1). Folded by
/// <see cref="InventoryFold"/>; it raises no rule event.
/// </summary>
public sealed record ItemClaimed(int Item, ItemLocation From, ClaimedBy To) : GameEvent;

/// <summary>
/// <paramref name="Unit"/> swapped its weapon sets: the spare set became active (M1-15a ruling 1; M1-15b plan call 2). It
/// moves no item. Folded by <see cref="InventoryFold"/>, which flips <see cref="Unit.ActiveSet"/>; it raises no rule
/// event.
/// </summary>
public sealed record WeaponSetsSwapped(UnitId Unit) : GameEvent;

/// <summary>
/// <paramref name="Unit"/> spent one use of item <paramref name="Item"/>'s property pool <paramref name="Pool"/>, keyed by
/// property id, or by an armour verb's id for a <c>oncePer: fight</c> verb (Ringed, M1-17g-1; M1-16e-3 lead's call 6):
/// a charge, Quickdraw, Forestroke or a gear prevention. The one writer of
/// <see cref="ItemInstance.Pools"/>: folded by <see cref="InventoryFold"/>, which raises the count by 1. Legality is
/// <c>ItemPools.CheckSpend</c>'s, at emission. It raises no rule event.
/// </summary>
public sealed record ItemChargeSpent(UnitId Unit, int Item, string Pool) : GameEvent;

/// <summary>
/// <paramref name="Unit"/> took its Lunging grant naming <paramref name="Target"/>, paid by item <paramref name="Item"/>
/// (M1-16e-4 lead's call 20). Raised by <c>Lunging.Apply</c> after the <see cref="ItemChargeSpent"/> that pays for it, and
/// folded there: <see cref="Combat.CombatState.Lunging"/> becomes the target with 0 squares used. It raises no rule event.
/// </summary>
public sealed record LungingGranted(UnitId Unit, UnitId Target, int Item) : GameEvent;

/// <summary>
/// Gear stopped an application of <paramref name="ConditionId"/> to <paramref name="Unit"/> at the CO 9.2 gear step (AR 14.1,
/// AR-51; M1-17g-1 lead's call 10). <paramref name="Source"/> is the spent pool key: <c>averb.ringed</c>,
/// <c>prop.double_ring</c> or <c>prop.unbowed</c>. Raised after the <see cref="ItemChargeSpent"/> that pays for it and before
/// the pipeline's <c>ConditionResisted{ArmourVerb}</c>. It raises no rule event.
/// </summary>
public sealed record ArmourVerbFired(UnitId Unit, string Source, string ConditionId) : GameEvent;

/// <summary>
/// What a heal came from: a potion (M1-18a), a completed short rest (M1-18b) or the <c>heal</c> block of a used ability
/// (M1-20b plan call 10), whichever ability it is: the <see cref="AbilityUsed"/> before it in the same command names it.
/// Append-only. A level-up is not a source (DH 7.4).
/// </summary>
public enum HealSource { Potion, Rest, Ability }

/// <summary>
/// <paramref name="Unit"/> was healed by <paramref name="Source"/> (DH 20.4; M1-18a): <paramref name="Amount"/> was offered,
/// <paramref name="Healed"/> was gained and <paramref name="Overheal"/> was lost to the maximum, leaving it at
/// <paramref name="HpAfter"/>. Raised by <see cref="Combat.Healing.Gain"/> for every heal, one that gains nothing included,
/// before the ends of the conditions it cures. It reports HP and is not folded. DH 20.4's <c>blocked</c> field waits for
/// the first healing block (M2). It raises no rule event.
/// </summary>
public sealed record HealApplied(UnitId Unit, HealSource Source, long Amount, long Healed, long Overheal, int HpAfter) : GameEvent;

/// <summary>
/// <paramref name="Unit"/> used one dose of item <paramref name="Item"/> on <paramref name="Target"/> (CN 18.4; M1-18a).
/// Folded by <see cref="InventoryFold"/>, which raises <see cref="ItemInstance.Spent"/> by 1. A use that takes the last
/// dose is followed by an <see cref="ItemDestroyed"/> of the same item. It raises no rule event.
/// </summary>
public sealed record ItemUsed(int Item, UnitId Unit, UnitId Target, ItemUseMode Mode) : GameEvent;

/// <summary>Why an item stopped existing (M1-18a). Append-only.</summary>
public enum DestroyReason
{
    /// <summary>Its last dose was used.</summary>
    UsedUp,
}

/// <summary>
/// Item <paramref name="Item"/> stopped existing at <paramref name="From"/>, for <paramref name="Reason"/> (ITEMS 18.1;
/// M1-18a). Folded by <see cref="InventoryFold"/>, which removes the instance; its id is never given again. It raises no
/// rule event.
/// </summary>
public sealed record ItemDestroyed(int Item, ItemLocation From, DestroyReason Reason) : GameEvent;

/// <summary>Where a supply change came from (M1-18b). Append-only: M1-33 appends its own.</summary>
public enum SupplySource
{
    /// <summary>The supply a run starts with (given by <see cref="RunStart.Begin"/>).</summary>
    Start,

    /// <summary>A completed short rest spent it.</summary>
    Rest,
}

/// <summary>
/// The party's supply changed by <paramref name="Delta"/>, never 0, from <paramref name="Source"/> (M1-18b). Folded by
/// <see cref="InventoryFold"/>; it raises no rule event.
/// </summary>
public sealed record SupplyChanged(int Delta, SupplySource Source) : GameEvent;

/// <summary>
/// The party completed a short rest (M1-18b; AB 15.2). The last of the completion's own events, after the
/// <see cref="SupplyChanged"/> that pays for it and each member's <see cref="HealApplied"/>; the events of triggers and of
/// the settle passes may follow it. The <c>rest</c> pools it refilled are silent. <paramref name="Mark"/> is the
/// <see cref="GameState.Rested"/> the rest set (M1-18c). It is not folded, and it raises no rule event.
/// </summary>
public sealed record RestCompleted(RestMark Mark) : GameEvent;

/// <summary>
/// The party's short rest was interrupted (M1-18b; AB 15.2) after <paramref name="Ticks"/> whole ticks, 0 to
/// <see cref="Rests.Ticks"/>: a fight began, an enemy came into view, or a level-up waits for its answer (M1-21f), whose
/// <see cref="DecisionRequested"/> comes before this. The last of the rest's events. The rest spent no supply and
/// gave nothing. It is not folded, and it raises no rule event.
/// </summary>
public sealed record RestInterrupted(int Ticks) : GameEvent;

/// <summary>
/// One line of <see cref="ExperienceGained"/> (M1-21f; ENM 16): the foe <paramref name="Member"/> was worth
/// <paramref name="Nominal"/> in a room that expects the level <paramref name="ExpectedTenths"/>, in tenths, and paid
/// <paramref name="Paid"/>, which is <paramref name="Percent"/> percent of it, rounded down.
/// </summary>
public readonly record struct PaidShare(UnitId Member, int Nominal, int ExpectedTenths, int Percent, int Paid);

/// <summary>
/// The hero was paid <paramref name="Total"/> experience for the foes of <paramref name="Shares"/>, in order of their ids
/// (M1-21f; ENM 16; <see cref="ExperienceBank"/>): before the <see cref="CombatEnded"/> of the fight, or, out of
/// combat, as soon as no decision is pending. The total is 0 when every share pays 0. It is not folded, and it raises no
/// rule event. The record compares <paramref name="Shares"/> by reference; compare them with <c>SequenceEqual</c>.
/// </summary>
public sealed record ExperienceGained(int Total, ImmutableArray<PaidShare> Shares) : GameEvent;

/// <summary>
/// The Forecourt Top-up, which a player never reads as "catch-up" (M1-21f; RS 9.4; D-03; <see cref="ForecourtTopUp"/>): the
/// hero's experience went from <paramref name="From"/> to <paramref name="To"/>, which is at least
/// <see cref="ExperienceRules.ForecourtTotal"/>, and <paramref name="Overflow"/> is what it has above that. It comes once in a
/// run, after the <see cref="ExperienceGained"/> of the same fight, also for a hero that had enough already; the two totals are
/// then equal. It is not folded, and it raises no rule event.
/// </summary>
public sealed record AntechamberCatchUp(int From, int To, int Overflow) : GameEvent;

/// <summary>
/// <paramref name="Unit"/> has taken the level <paramref name="Level"/> (M1-21f; AB 6.9; CL 7.3, 7.4; <see cref="LevelUps"/>) with
/// the pick <paramref name="Picked"/>, a talent's id or a subclass's as <paramref name="Choice"/> says.
/// <paramref name="Abilities"/> are the ids of the abilities the class grants at the level that the unit did not hold, sorted.
/// The level gave <paramref name="HpGained"/> HP, and the unit has <paramref name="HpAfter"/>: there is no
/// <see cref="HealApplied"/>, because a level-up is not a heal (DH 7.4). It follows the <see cref="DecisionResolved"/> of the
/// question, and the ends of what the HP cured follow it. It is not folded, and it raises no rule event. The record compares
/// <paramref name="Abilities"/> by reference; compare them with <c>SequenceEqual</c>.
/// </summary>
public sealed record LevelGained(
    UnitId Unit, int Level, LadderChoice Choice, string Picked, ImmutableArray<string> Abilities, int HpGained, int HpAfter) : GameEvent;
