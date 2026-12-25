using System.Collections.Immutable;

namespace Dungeon.Core.Combat;

/// <summary>
/// A unit's turn budget (AB 14.2), stored as what has been used, never what is left (M1-10 plan call 5; D-18,
/// subtract, not rescale: M1-10 rulings record 2.1): movement left is the folded speed plus
/// <see cref="MovementGranted"/> minus <see cref="MovementUsed"/>, never below 0, and 0 while the speed is 0
/// (<c>Turns.MovementLeft</c>; M1-13b plan call 1), unless the unit is stopped (below). <see cref="CampSpent"/> is the AB 6.4 "camp spend used" flag.
/// <see cref="MovementGranted"/> is movement granted this turn on top of the speed (never negative; M1-13b has no
/// producer, M1-14's Dash writes it). <see cref="Disengaged"/> is set by the Disengage action (M1-14b plan call 2; AB 7.2):
/// the unit's own movement provokes no opportunity attack for the rest of the turn. The default value is a fresh turn.
/// <see cref="AttacksUsed"/> and <see cref="AttacksAllowed"/> count the open Attack action (M1-16b-2 WA-38): closed is
/// (0, 0); open iff <see cref="AttacksAllowed"/> &gt; 0, with 1 &lt;= used &lt; allowed. <see cref="ActionWeapon"/> is the
/// item id the open action's attacks use (null while closed) and <see cref="BonusWeapon"/> the item id of this turn's
/// bonus-action attack (null unless <see cref="BonusUsed"/>). The own-turn facts (M1-16c-2; W 7.6) are the turn's, not
/// an action's, so closing or spending an action keeps them: <see cref="SquaresMoved"/> counts the squares the unit has
/// moved this turn (not bounded by <see cref="MovementUsed"/>: lead's call 9), <see cref="AttacksDeclared"/> its weapon
/// attacks declared this turn, and <see cref="LightAttackAction"/> the 1-based ordinal of the action whose Attack-action
/// attack with the main-hand light weapon unlocks the off-hand attack (0 for none; at most <see cref="ActionsUsed"/>;
/// owner answer 2, lead's call 8). <see cref="Raised"/> is set by Raise: +2 in the shield part until the holder's
/// own next turn starts (AR 16.3 <c>raiseActiveUntilOwnTurnStart</c>; M1-17f-1 lead's call 1). <see cref="ExtraActions"/>
/// is the number of actions this turn holds above the unit's own count, set by Onslaught (VG 7.3; M1-20b plan calls 3 and
/// 4): 0 or 1, 0 outside combat, and gone with the rest of the budget when the holder's next turn starts or the fight
/// ends. <see cref="Stopped"/> is the stopped marker of Bar the Way (VG 7.4; M1-20c plan call 3): the unit's movement
/// left is then <see cref="MovementGranted"/> above <see cref="StopGranted"/> minus <see cref="MovementUsed"/> above
/// <see cref="StopUsed"/>, the two counts at the moment of the stop, and its speed gives it none. Both are 0 while it is
/// not stopped; it is never stopped outside combat, and the marker goes with the budget. All scalar, so budgets compare
/// by value.
/// </summary>
public readonly record struct TurnBudget(
    int MovementUsed, int ActionsUsed, bool BonusUsed, bool ReactionUsed, bool FreeUsed, bool CampSpent,
    int MovementGranted = 0, bool Disengaged = false,
    int AttacksUsed = 0, int AttacksAllowed = 0, int? ActionWeapon = null, int? BonusWeapon = null,
    int SquaresMoved = 0, int AttacksDeclared = 0, int LightAttackAction = 0, bool Raised = false,
    int ExtraActions = 0, bool Stopped = false, int StopGranted = 0, int StopUsed = 0)
{
    /// <summary>Whether an Attack action is open: more attacks are allowed than the first.</summary>
    public bool IsAttackOpen => AttacksAllowed > 0;

    /// <summary>This budget with another action spent and the Attack counters and action weapon cleared.</summary>
    internal TurnBudget WithActionSpent() =>
        this with { ActionsUsed = checked(ActionsUsed + 1), AttacksUsed = 0, AttacksAllowed = 0, ActionWeapon = null };

    /// <summary>This budget with the Attack counters and action weapon cleared, everything else kept.</summary>
    internal TurnBudget Closed() => this with { AttacksUsed = 0, AttacksAllowed = 0, ActionWeapon = null };

    /// <summary>
    /// This budget stopped now (M1-20c plan call 3): the marker set and both baselines at the current counts, so a second
    /// stop in one turn takes what was granted since the first.
    /// </summary>
    internal TurnBudget WithStop() => this with { Stopped = true, StopGranted = MovementGranted, StopUsed = MovementUsed };

    /// <summary>The most attacks one Attack action may make (M1-16b-2 WA-38); bounds <c>RulesContext.WithAttacksPerAction</c>.</summary>
    public const int MaxAttacksPerAction = 4;

    /// <summary>
    /// The most actions a unit may have each turn (M1-16b-2 WA-38); bounds <c>RulesContext.WithActionsPerTurn</c>, caps
    /// <c>Turns.ActionsPerTurn</c> and bounds <see cref="ExtraActions"/> (M1-20b plan calls 3 and 4).
    /// </summary>
    public const int MaxActionsPerTurn = 2;
}

/// <summary>How much of one pool a unit has spent (AB 6.2: the state stores only spent counts).</summary>
public readonly record struct PoolSpend(string PoolId, int Spent);

/// <summary>
/// An opener's charge to its striker's round-1 turn (M1-11 plan call 6; M1-10 rulings record 5, steps 8 and 9), held
/// on <see cref="Unit.Opener"/> from the opener until the striker's first turn starts. <see cref="Charged"/> holds only
/// the opener's own cost bits (action, bonus, free or movement); its <see cref="TurnBudget.ReactionUsed"/> and
/// <see cref="TurnBudget.CampSpent"/> are never set, its <see cref="TurnBudget.MovementGranted"/> is 0 (an opener
/// never grants), and its <see cref="TurnBudget.Disengaged"/> is never set (M1-14b plan call 2) and its
/// <see cref="TurnBudget.Raised"/> bit is never set (M1-17f-1 lead's call 2); its
/// <see cref="TurnBudget.ExtraActions"/> is 0 (M1-20b plan call 4); it is never <see cref="TurnBudget.Stopped"/>
/// (M1-20c plan call 4); its attack counters and weapon ids are
/// never set either (M1-16b-2: counters and weapon ids are never in a charge), and neither are the own-turn facts
/// (M1-16c-2; owner answer 5): the charge never holds
/// <see cref="TurnBudget.SquaresMoved"/>, <see cref="TurnBudget.AttacksDeclared"/> or the off-hand trigger
/// <see cref="TurnBudget.LightAttackAction"/>. <see cref="TurnPools"/>
/// holds the counts the opener spent from <c>turn</c> pools, sorted by pool id in ordinal order, each pool once and each count at least 1. At the striker's
/// first turn start its budget becomes <see cref="Charged"/> and those counts are written back after the turn refill.
/// The record compares <see cref="TurnPools"/> by reference; compare it with <c>SequenceEqual</c>.
/// </summary>
public sealed record OpenerCharge(TurnBudget Charged, ImmutableArray<PoolSpend> TurnPools);
