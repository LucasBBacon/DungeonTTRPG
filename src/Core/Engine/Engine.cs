using System;
using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;

namespace Dungeon.Core;

// The condition class shares its name with its namespace.
using CoreConditions = Dungeon.Core.Conditions.Conditions;

public enum CommandError
{
    None,
    UnknownUnit,
    OutOfBounds,
    Blocked,
    Occupied,
    CornerCut,
    DecisionPending,
    NoDecisionPending,
    WrongDecision,
    InvalidOption,

    /// <summary>The run has ended (DH 10.1, D-08); every command is refused.</summary>
    RunEnded,

    /// <summary>In combat, the command names a unit whose turn it is not.</summary>
    NotYourTurn,

    /// <summary>
    /// In combat, movement left is below the next step's cost (a crawl or drag step with 1 left included); out of combat,
    /// the unit's current speed is 0 (plan call 3), and the tick runs as a wait (<see cref="MoveDenied"/>) when the square
    /// is open.
    /// </summary>
    NoMovementLeft,

    /// <summary>
    /// The command is valid only in combat; for an ability, a use out of combat that would draw (M1-11 plan call 5; D-23
    /// ruled 2026-11-28: the refusal stays in M1; the D-23 wave uses <c>h:roll</c> (M1-11 rulings record 2)).
    /// </summary>
    NotInCombat,

    // M1-11 plan call 3: the ability reason codes, named as their greyed-reason ids. AB 14.3's order is user, ability,
    // turn, cost, pools, camp spend, target shape, range, line of sight, then NotInCombat.

    /// <summary>The user does not hold the ability, or the rules have no such ability.</summary>
    UnknownAbility,

    /// <summary>The ability is a reaction, used only at its trigger, never by command.</summary>
    ReactionOnly,

    /// <summary>The ability costs the action, and the action is spent.</summary>
    NoActionLeft,

    /// <summary>The ability costs the bonus action, and it is spent.</summary>
    NoBonusActionLeft,

    /// <summary>The ability costs the free interaction, and it is spent.</summary>
    NoFreeInteraction,

    /// <summary>The ability's pool has fewer uses left than it spends.</summary>
    NoUsesLeft,

    /// <summary>The ability spends a camp pool, and the unit has already spent one this turn (AB 6.4).</summary>
    CampSpendUsed,

    /// <summary>The target does not fit the ability's shape.</summary>
    InvalidTarget,

    /// <summary>A target unit or point is beyond the ability's range.</summary>
    OutOfRange,

    /// <summary>The user cannot see a target unit or point.</summary>
    NoLineOfSight,

    /// <summary>A reaction policy names an ability that is not a reaction (M1-11 plan call 13).</summary>
    NotAReaction,

    /// <summary>"Ask me" is set on a unit that is not a party unit (AB 7.3: monsters have no "ask me").</summary>
    AskMeIsPartyOnly,

    /// <summary>"While the pool is at least half" is set on a reaction that has no pool, so it could never fire.</summary>
    PolicyNeedsPool,

    /// <summary>A held condition denies the action (CO 7.1; M1-12b plan call 22), or denies one of the two parts and the bonus action is spent.</summary>
    ActionDenied,

    /// <summary>A held condition denies the bonus action (CO 7.1; M1-12b plan call 22), or denies one of the two parts and the action is spent.</summary>
    BonusActionDenied,

    /// <summary>A held effect sets <c>noOwnMovement</c>: the unit's own moves are refused, in and out of combat (M1-13a plan call 5).</summary>
    MovementDenied,

    /// <summary>
    /// The step would bring the unit closer to the source of a held condition flagged <c>fearMovement</c> (Frightened)
    /// that it can see (M1-13a plan call 5).
    /// </summary>
    MovingTowardFear,

    /// <summary>
    /// A single-target use names a unit of another faction that holds Hidden (<c>cond.hidden</c>; M1-13a plan call 9,
    /// owner ruling 4): whole-unit for now, so it hides from every enemy. Areas still reach it, and allies may target it.
    /// </summary>
    TargetHidden,

    /// <summary>A Stand names a unit that holds no Prone (M1-13b plan call 4).</summary>
    NotProne,

    /// <summary>
    /// A drag names a unit that is not the source of any <c>cond.grappled</c> whose holder is present, or whose first such
    /// instance in seq order has its holder not exactly 1 square away (the mover itself, or 2 or more apart; M1-13b plan
    /// call 5).
    /// </summary>
    NothingToDrag,

    /// <summary>
    /// A drag's held unit cannot follow into the square the mover leaves (a corner cut; M1-13b plan call 5).
    /// </summary>
    DragBlocked,

    // M1-14a plan call 4: the action refusals, checked in this order after NotInCombat.

    /// <summary>
    /// A skill contest under the size rule names a unit more than one size larger than the user (AB 7.2: "cannot target a
    /// unit more than one size larger than the user").
    /// </summary>
    TargetTooLarge,

    /// <summary>
    /// A trained-only skill contest by a user not trained in its skill (SM 7.2); a shield entering a weapon set of a
    /// unit without shield training (M1-17b, OD-9; AR-33); or armour entering the armour slot of a unit not trained in its
    /// category (M1-18c; AR 16.3).
    /// </summary>
    Untrained,

    /// <summary>
    /// A self use whose effects include <c>cond.prone</c> (dropping prone) by a user that already holds it (M1-14a plan
    /// call 4).
    /// </summary>
    AlreadyProne,

    /// <summary>
    /// The grapple action (a skill contest whose effects include <c>cond.grappled</c>) by a user that is already the source
    /// of a <c>cond.grappled</c> instance (M1-14a plan call 4; owner ruling 5: one grapple per holder). Checked before any
    /// roll. Any other ability that carries a grab is never refused for this: its grab is resisted
    /// <see cref="ConditionResistReason.AlreadyGrappling"/> (plan call 6).
    /// </summary>
    AlreadyGrappling,

    /// <summary>
    /// The grapple action names a unit that already holds <c>cond.grappled</c> (M1-14a plan call 4; CO 18.4: "binary, one
    /// holder").
    /// </summary>
    AlreadyGrappled,

    /// <summary>An Escape names a unit that holds no <c>cond.grappled</c> (M1-14a plan call 7).</summary>
    NotGrappled,

    /// <summary>A Release names a unit that is the source of no <c>cond.grappled</c> (M1-14a plan call 7).</summary>
    NotGrappling,

    /// <summary>
    /// A Hide (a skill contest of scope <see cref="AbilityModel.SkillScope.Hide"/>) while a living unit of another
    /// faction can see the user (<see cref="Sight.CanSee"/>; M1-14a plan call 4, owner ruling 7).
    /// </summary>
    SeenByEnemy,

    /// <summary>A Hide by a user that already holds <c>cond.hidden</c> (M1-14a plan call 4).</summary>
    AlreadyHidden,

    /// <summary>
    /// A Rally (hook <see cref="AbilityModel.ActionHook.Rally"/>) names a unit the user has already Rallied this fight
    /// (<see cref="Unit.Rallied"/>; M1-14a plan call 4, owner ruling 2, D-16: once per unit per fight).
    /// </summary>
    AlreadyRallied,

    /// <summary>
    /// A Rally names a unit that holds no condition instance whose record lists the <c>rally</c> cure (M1-14a plan
    /// call 4).
    /// </summary>
    NothingToCure,

    /// <summary>
    /// <see cref="AbilityModel.ReactionMode.IfItChangesOutcome"/> set on a <see cref="AbilityModel.ReactionTrigger.LeaveZone"/>
    /// reaction (M1-14b plan call 1): the policy needs a roll to judge (AB 7.3), and an opportunity attack wards none.
    /// </summary>
    PolicyNeedsRoll,

    // M1-15a plan call 5: W 11.1's set reasons, which Inventory.CheckSet returns. Greyed rows use doc "items".

    /// <summary>An item cannot be held in that hand of a weapon set (W 11.1).</summary>
    WrongHand,

    /// <summary>The other hand of the weapon set is in the way: a two-hander's off hand, or an off-hand weapon without a light main (W 11.1).</summary>
    HandBlocked,

    // M1-15a plan call 6: the party view's refusals (ITEMS 7.3). Greyed rows use doc "items".

    /// <summary>No item instance has the id the command names.</summary>
    UnknownItem,

    /// <summary>Not allowed during combat (ITEMS 7.1; owner ruling 5). <see cref="NotInCombat"/> is its opposite.</summary>
    InCombat,

    /// <summary>
    /// Armour goes on or comes off only from a completed short rest until the next tick or fight (M1-18c; ITEMS 5.2, 7.1).
    /// </summary>
    RestOnly,

    /// <summary>An item that is not beltable would land on a belt (ITEMS 5.2).</summary>
    NotBeltable,

    /// <summary>The belt slot is beyond the unit's belt capacity (ITEMS 5.4).</summary>
    BeltFull,

    /// <summary>The pack has no room for what would enter it (ITEMS 5.4: the cap is hard).</summary>
    PackFull,

    /// <summary>The receiving pack or belt is over its capacity and takes nothing until it is back under (ITEMS 5.4).</summary>
    OverCapacity,

    /// <summary>The place is taken. Reserved for M2's worn items (ITEMS 7.3); nothing returns it in M1-15a.</summary>
    LocationOccupied,

    // M1-15b plan call 6: pickup's distance, and a reserved requirement reason. Greyed rows use doc "items".

    /// <summary>A pickup names a ground item more than one square from the unit (ITEMS 7.1: "in or next to your square").</summary>
    NotAdjacent,

    /// <summary>
    /// A hard requirement is not met. Reserved (M1-15b owner ruling 7); nothing returns it: requirements gate wearing,
    /// never carrying (ITEMS 12.9).
    /// </summary>
    HardRequirement,

    // M1-16b-2: the weapon attack's refusals (REC WA-13, lead's calls 8 and 10) and the onHit refusal (ruling 4). Greyed rows use doc "ab".

    /// <summary>The target is closer than the weapon allows (a ranged weapon's minimum range, W 6).</summary>
    TooClose,

    /// <summary>The attack names a weapon the unit does not hold (or holds none and has no unarmed fallback).</summary>
    NoWeapon,

    /// <summary>The Loading weapon already shot in this action: the open Attack action, or this turn's bonus action, for a bonus-cost shot (W 9.3).</summary>
    LoadingSpent,

    /// <summary>The action only exists as a follow-up to a hit (ruling 4), and no hit opened it.</summary>
    OnHitOnly,

    // M1-16c-2: the off-hand attack's refusals (W 11.3; lead's call 10; Task 13). Greyed rows use doc "ab".

    /// <summary>
    /// The off-hand attack before its trigger: no Attack-action attack with the main-hand light weapon this turn
    /// (<see cref="TurnBudget.LightAttackAction"/> 0; owner answer 2). The opener never sets it (owner answer 5).
    /// </summary>
    OffHandNotReady,

    /// <summary>The off-hand attack was already made this turn (<see cref="TurnKeys.OffHand"/> at the turn id; W 11.3).</summary>
    OffHandUsed,

    /// <summary>
    /// any policy but <see cref="AbilityModel.OnHitPolicy.Never"/> on a non-party unit (M1-16d-2 lead's call 16; M1-23 lifts it).</summary>
    OnHitPolicyIsPartyOnly,

    // M1-16e-4: the Lunging command's refusal (lead's call 19) and the grant's target lock (lead's call 22). Greyed rows use
    // doc "items".

    /// <summary>The unit's Lunging grant is already live this turn (<see cref="Combat.CombatState.Lunging"/> is set).</summary>
    LungingActive,

    /// <summary>
    /// A weapon attack naming a unit other than the Lunging grant's target, once a granted square is used and while the
    /// target is in the fight (<see cref="Combat.Lunging.LocksAttack"/>; owner answers 31 and 33).
    /// </summary>
    LungingTargetOnly,

    // M1-18a: drinking a potion (Items.Drinking; CN 7.2, lead's call 4, owner answer 1). Greyed rows use doc "items".

    /// <summary>The item is not on the unit's own belt: it is in a pack, a hand, on the ground or on an ally's belt.</summary>
    NotOnBelt,

    /// <summary>
    /// The unit is at its maximum HP already, so a potion, or an ability that heals (M1-20b plan call 9), would heal
    /// nothing. An ability is not refused when a talent on its heal would act (M1-21b). For an
    /// ability it is the last reason of the action-bar stage (<see cref="AbilityUse.CheckUsable"/>).
    /// </summary>
    FullHealth,

    // M1-18b: the short rest's refusals (Combat.Rests; AB 15). Greyed rows use doc "ab".

    /// <summary>
    /// A living unit of another faction can see a living party unit, so the party cannot rest (a stand-in for awareness
    /// until M1-35).
    /// </summary>
    HostileAware,

    /// <summary>The party has no supply to spend on a short rest.</summary>
    NoSupply,
}

/// <summary>
/// The outcome of applying a command. On rejection <see cref="State"/> is the same instance
/// that was passed in, <see cref="Events"/> is empty and <see cref="Error"/> says why.
/// </summary>
public sealed record StepResult(GameState State, ImmutableArray<GameEvent> Events, CommandError Error)
{
    public bool Ok => Error == CommandError.None;
}

/// <summary>The rules: a pure function from a state and a command to the next state and its events.</summary>
public static class Engine
{
    /// <summary>How many boons a shrine offers.</summary>
    internal const int ShrineBoonChoices = 3;

    /// <summary>Boon ids run from 0 to one below this.</summary>
    internal const int BoonCount = 10;

    /// <summary>
    /// Applies <paramref name="command"/> with no effect rules: <see cref="Apply(GameState, Command, RulesContext)"/>
    /// with <see cref="RulesContext.Empty"/> (M1-07 plan call 6), so a state without effects behaves as it always has.
    /// <see cref="RulesContext.Empty"/> holds no effect definitions, so on a state that holds effect instances a
    /// command that raises a rule event (a move raises <c>unitMoved</c>) throws <see cref="ArgumentException"/>. It holds
    /// no pools either, so on a state with pool spent counts a tick or a turn start refills nothing, and the result
    /// differs from the live run's with no error. It holds no class record, ability or class pool either (M1-19b): for a
    /// unit with a class, reading its weapon, armour or shield training throws <see cref="InvalidOperationException"/>,
    /// reading a pool of its class throws <see cref="ArgumentException"/>, and its granted abilities are refused
    /// <see cref="CommandError.UnknownAbility"/>. Out of combat, a hero with a class whose experience gives a level it has not
    /// taken throws <see cref="InvalidOperationException"/> too, since the question reads its class (M1-21f). Such states need
    /// the overload that takes the rules.
    /// </summary>
    public static StepResult Apply(GameState state, Command command) => Apply(state, command, RulesContext.Empty);

    /// <summary>
    /// Applies <paramref name="command"/>, then fires the triggers of the active effects that answer its events
    /// (MAIN 6.4; AB 14.4). <see cref="StepResult.Events"/> lists the events in dispatch phases, each phase followed by
    /// the trigger-produced events it fires, in firing order (M1-11 plan call 8):
    /// <list type="bullet">
    /// <item>an ordinary command: its own events, then each pass of the settle loop (a won fight's end, round 1's start,
    /// a vacated turn's resumption, or, out of combat, the payment of banked experience and the question about the hero's
    /// next level, M1-21f);</item>
    /// <item>a move, a stand, a drink or a use out of combat that is not an opener: a tick (<see cref="ApplyTick"/>), each step dispatched
    /// in turn, then the settle passes;</item>
    /// <item>an opener (a use out of combat that affects another faction): combat start (<see cref="CombatStarted"/> and
    /// the held messages), then the use, then the settle passes;</item>
    /// <item>a short rest (<see cref="ShortRestCommand"/>): up to <see cref="Rests.Ticks"/> ticks with no command, each with
    /// its settle passes, then the completion and its settle passes, or <see cref="RestInterrupted"/>, which also follows a
    /// level-up's question (M1-21f).</item>
    /// </list>
    /// Dispatch stops once the run ends; the settle loop does not run while the run has ended or a decision is pending.
    /// A command that leaves an ability use suspended on an "ask me" decision dispatches nothing (M1-12a plan call 12;
    /// review finding C1): its events that can fire triggers (<see cref="Dispatchable"/>) join the frame's
    /// <see cref="AbilityFrame.Held"/>; a step suspended on an "ask me" opportunity attack holds them the same way in
    /// <see cref="MoveFrame.Held"/> (M1-14b plan call 7; <see cref="HeldOf"/>). The command that completes the use or the
    /// step dispatches the held events, then its own, in
    /// one pass, and reports only its own events and what the pass fires; so a trigger answering a held event (an
    /// on-death trigger, say) shows its events in the answer's result, as an automatic policy would after the use.
    /// All phases share one firing counter, so the bound applies to the whole command; in a short rest each tick and
    /// the completion has a counter of its own. A consumer that needs phase boundaries reads the marker events
    /// (<see cref="CombatStarted"/>, <see cref="AbilityUsed"/>, <see cref="TurnStarted"/>, <see cref="CombatEnded"/>) rather
    /// than positions. A rejected command fires nothing. Throws <see cref="TriggerLoopException"/> if a command, or one
    /// tick or the completion of a short rest, fires more than <see cref="Effects.Effects.MaxTriggerFirings"/>
    /// triggers.
    /// </summary>
    public static StepResult Apply(GameState state, Command command, RulesContext rules)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(rules);

        // After the run ends the core refuses every command (DH 10.1), checked before anything else (M1-10 plan call 3).
        if (state.Ended is not null)
        {
            return Reject(state, CommandError.RunEnded);
        }

        // While a decision is pending, the only valid command is an answer to it.
        if (state.Pending is not null && command is not AnswerDecisionCommand)
        {
            return Reject(state, CommandError.DecisionPending);
        }

        // An opener dispatches in phases of its own (M1-11 plan call 8).
        if (command is UseAbilityCommand opener && AbilityUse.Opens(rules, state, opener.User, opener.AbilityId, opener.Target))
        {
            return ApplyOpener(state, opener, rules);
        }

        // A short rest dispatches each of its ticks and its completion itself (M1-18b), so it returns at once: the common
        // dispatch below would fire every trigger again.
        if (command is ShortRestCommand)
        {
            return Rests.Apply(rules, state);
        }

        // Out of combat, any other move or use, a stand (M1-13b plan call 4) and a drink (M1-18a) is a tick, which
        // dispatches step by step (M1-12a plan call 13).
        if (state.Combat is null && command is MoveCommand or UseAbilityCommand or StandCommand or DrinkCommand)
        {
            return ApplyTick(state, command, rules);
        }

        var result = command switch
        {
            MoveCommand move => ApplyMove(state, move, rules),
            StandCommand stand => ApplyStand(state, stand, rules),
            EscapeCommand escape => ApplyEscape(state, escape, rules),
            ReleaseCommand release => ApplyRelease(state, release, rules),
            EndTurnCommand end => ApplyEndTurn(state, end, rules),
            UseAbilityCommand use => ApplyUseAbility(state, use, rules),
            SetReactionPolicyCommand policy => ApplySetReactionPolicy(state, policy, rules),
            SetOnHitPolicyCommand onHit => ApplySetOnHitPolicy(state, onHit),
            MoveItemCommand moveItem => PartyView.Apply(state, moveItem, rules),
            SwapWeaponSetsCommand swap => CombatItems.Swap(state, swap, rules),
            LungingCommand lunging => Lunging.Apply(state, lunging, rules),
            SwapHandsCommand swapHands => CombatItems.SwapHands(state, swapHands, rules),
            RetrieveCommand retrieve => CombatItems.Retrieve(state, retrieve, rules),
            PickUpCommand pickUp => CombatItems.PickUp(state, pickUp, rules),
            DrinkCommand drink => Drinking.Apply(state, drink, rules),
            AnswerDecisionCommand answer => ApplyAnswer(state, answer, rules),
            _ => throw new NotSupportedException($"Unsupported command type {command.GetType().Name}."),
        };
        if (!result.Ok)
        {
            return result;
        }

        // A use or a step still suspended holds what can fire triggers and dispatches nothing (M1-12a plan call 12; M1-14b
        // plan call 7). The held list is the stored frame's (non-empty only when answering a suspended use or step) plus
        // this command's.
        var held = HeldOf(state);
        if (result.State.Resolution is { } frame)
        {
            var hold = result.State with { Resolution = frame with { Held = held.AddRange(Dispatchable(rules, result.Events)) } };
            return new StepResult(hold, result.Events, CommandError.None);
        }

        if (result.State.Moving is { } moving)
        {
            var hold = result.State with { Moving = moving with { Held = held.AddRange(Dispatchable(rules, result.Events)) } };
            return new StepResult(hold, result.Events, CommandError.None);
        }

        // One firing counter for every dispatch phase of the command (M1-11 plan call 8). A completed use dispatches its
        // held events first, then the command's own; the held events were reported when raised, so they are left out of
        // the result. With nothing held, fired or settled, the result is returned as the handler made it, so M0 behaviour
        // is unchanged.
        int firings = 0;
        var (next, events) = TriggerDispatch.Run(rules, result.State, held.IsEmpty ? result.Events : [.. held, .. result.Events], ref firings);
        if (!held.IsEmpty)
        {
            events = ImmutableArray.Create(events, held.Length, events.Length - held.Length);
        }

        (next, events) = Settle(rules, next, events, ref firings);
        return ReferenceEquals(next, result.State) && events == result.Events
            ? result
            : new StepResult(next, events, CommandError.None);
    }

    /// <summary>
    /// The held events of <paramref name="s"/>'s suspended frame (M1-14b plan call 7): the suspended use's
    /// (<see cref="AbilityFrame.Held"/>) or the suspended step's (<see cref="MoveFrame.Held"/>), whichever is set; empty
    /// when neither is.
    /// </summary>
    internal static ImmutableArray<GameEvent> HeldOf(GameState s) => s.Resolution?.Held ?? s.Moving?.Held ?? [];

    /// <summary>
    /// The events of <paramref name="events"/> that raise at least one rule event under <paramref name="rules"/>
    /// (<see cref="RulesContext.EventsRaisedBy"/>), in order: the only ones that can fire triggers, and so what a suspended
    /// use holds (M1-12a plan call 12).
    /// </summary>
    internal static ImmutableArray<GameEvent> Dispatchable(RulesContext rules, ImmutableArray<GameEvent> events)
    {
        var dispatchable = ImmutableArray.CreateBuilder<GameEvent>();
        foreach (var e in events)
        {
            if (!rules.EventsRaisedBy(e).IsEmpty)
            {
                dispatchable.Add(e);
            }
        }

        return dispatchable.ToImmutable();
    }

    /// <summary>
    /// The settle loop (M1-11 plan call 8), run after an accepted command's events and their triggers, or those of one
    /// tick or the completion of a short rest: while the run has not ended and no decision is pending, end a won fight
    /// (<see cref="CombatEnd.EndIfWon(RulesContext, GameState)"/>); otherwise, with no fight on, pay the banked experience
    /// shares (<see cref="ExperienceBank.Pay"/>; M1-21f), ask about the next level that the experience gives the hero
    /// (<see cref="LevelUps.Request"/>; the one place that asks) and stop; otherwise start round 1 when the fight is held
    /// before it (<see cref="Turns.BeginRound1(RulesContext, GameState)"/>); otherwise start a vacated turn
    /// (<see cref="Turns.ResumeIfVacated(RulesContext, GameState)"/>). All share the caller's firing counter: the
    /// command's, or in a short rest that of the tick or of the completion (M1-18b). A won fight's pass is dispatched
    /// here; a turn start dispatches inside its own step (M1-12a plan call 9; owner ruling 4), so its pass comes back
    /// already dispatched and is not dispatched again, and no trigger answers the payment or the question, so they are not
    /// dispatched at all. In a fight the loop stops at the first pass that emits nothing.
    /// </summary>
    internal static (GameState State, ImmutableArray<GameEvent> Events) Settle(
        RulesContext rules, GameState s, ImmutableArray<GameEvent> events, ref int firings)
    {
        while (s.Ended is null && s.Pending is null)
        {
            var (pass, next) = CombatEnd.EndIfWon(rules, s);
            if (!pass.IsEmpty)
            {
                (s, pass) = TriggerDispatch.Run(rules, next, pass, ref firings);
                events = events.AddRange(pass);
                continue;
            }

            if (s.Combat is null)
            {
                // No trigger answers the payment or the question, so they are not dispatched (M1-21f).
                (pass, s) = ExperienceBank.Pay(s);
                events = events.AddRange(pass);
                if (LevelUps.Request(rules, s) is { } asked)
                {
                    s = asked.Next;
                    events = events.Add(new DecisionRequested(asked.Decision));
                }

                break;
            }

            (pass, next) = s.Combat.BeforeRound1
                ? Turns.BeginRound1(rules, s, ref firings)
                : Turns.ResumeIfVacated(rules, s, ref firings);
            if (pass.IsEmpty)
            {
                break;
            }

            s = next;
            events = events.AddRange(pass);
        }

        return (s, events);
    }

    /// <summary>
    /// An opener (M1-11 plan calls 4 to 8; owner ruling 2; M1-10 rulings record 4.1 and 5): a use out of combat that
    /// affects a unit of another faction. It is validated on the combat-start view (<see cref="Turns.CombatStartView"/>:
    /// the combat-start condition step, then step 4; M1-12a plan call 14), and a refusal returns the state it was given
    /// with no events: no fight, no tick, no draw. Then, in phases, each dispatched on the command's one
    /// firing counter:
    /// <list type="number">
    /// <item><see cref="Turns.BeginCombat"/> (<see cref="CombatStarted"/>, then the held condition messages), dispatched, so
    /// <c>combatStarted</c> triggers see the state before the opener. If the run ended there, the events so far are
    /// returned (<see cref="RunEnded"/> last). If the striker is gone or can no longer pay the cost
    /// (<see cref="AbilityUse.Payable"/>), the opener is dropped: no <see cref="AbilityUsed"/>, no cost, no mark.</item>
    /// <item>Otherwise the opener resolves (<see cref="Resolution.Use"/>): the cost is paid on the step-4 budget, the
    /// striker is marked with it, the targets lock and resolve; then dispatched. A window that asks the party (plan call
    /// 12) suspends it on a reaction decision, and a weapon hit whose striker holds a payable <c>onHit</c> ability
    /// suspends it on an on-hit decision (M1-16b-2 Task 17; owner answer 2: the opener is the striker's own turn): its
    /// events are held in <see cref="AbilityFrame.Held"/> and not dispatched (M1-12a plan call 12), the marker stays set,
    /// the settle loop does nothing, and the answer resolves the rest, dispatches the held events and its own, and then
    /// starts round 1. Combat start's phase is never held.</item>
    /// <item>The settle loop (<see cref="Settle"/>): a won fight ends with no turn event: the experience is paid
    /// (<see cref="ExperienceGained"/>), then <see cref="CombatEnded"/>, and then a level that the experience gives is asked
    /// about, so the command may return with a <see cref="DecisionKind.LevelUp"/> decision in
    /// <see cref="GameState.Pending"/> (M1-21f). Else round 1 starts with slot 0's <see cref="TurnStarted"/>.</item>
    /// </list>
    /// There is no tick and no tick reset (AB 6.8).
    /// </summary>
    private static StepResult ApplyOpener(GameState state, UseAbilityCommand use, RulesContext rules)
    {
        var view = AbilityUse.View(rules, state, use.User, use.AbilityId, use.Target);
        var error = AbilityUse.Targetable(rules, view, use.User, use.AbilityId, use.Target, use.Mode, use.DeclineVerb, use.Cure);
        if (error != CommandError.None)
        {
            return Reject(state, error);
        }

        int firings = 0;
        var ability = rules.Ability(use.AbilityId);
        // No unit is surprised until M1-35; the view above (AbilityUse.View) was given the same set.
        var (begun, started) = Turns.BeginCombat(rules, state, surprised: default);
        var (s, events) = TriggerDispatch.Run(rules, started, begun, ref firings);
        if (s.Ended is not null)
        {
            return new StepResult(s, events, CommandError.None);
        }

        if (s.FindUnit(use.User) is not null && AbilityUse.Payable(rules, s, use.User, ability) == CommandError.None)
        {
            var (used, resolved) = Resolution.Use(
                rules, s, use.User, ability, use.Target, opener: true, mode: use.Mode, declineVerb: use.DeclineVerb, cure: use.Cure);
            if (resolved.Resolution is { } frame)
            {
                // Suspended: the use's events are held, not dispatched (M1-12a plan call 12); combat start's were above.
                s = resolved with { Resolution = frame with { Held = Dispatchable(rules, used) } };
                events = events.AddRange(used);
            }
            else
            {
                var (dispatched, all) = TriggerDispatch.Run(rules, resolved, used, ref firings);
                s = dispatched;
                events = events.AddRange(all);
            }
        }

        (s, events) = Settle(rules, s, events, ref firings);
        return new StepResult(s, events, CommandError.None);
    }

    /// <summary>
    /// An ability use in combat (AB 14.3; M1-11 plan calls 3 to 5 and 10): validated and resolved on the stored state,
    /// with no tick. A refusal returns the state it was given, with no events. Out of combat a use is an opener
    /// (<see cref="ApplyOpener"/>) or a tick (<see cref="ApplyTick"/>).
    /// </summary>
    private static StepResult ApplyUseAbility(GameState state, UseAbilityCommand use, RulesContext rules)
    {
        var error = CheckUse(rules, state, use);
        if (error != CommandError.None)
        {
            return Reject(state, error);
        }

        var (events, next) = Resolution.Use(
            rules, state, use.User, rules.Ability(use.AbilityId), use.Target, mode: use.Mode, declineVerb: use.DeclineVerb,
            cure: use.Cure);
        return new StepResult(next, events, CommandError.None);
    }

    /// <summary>
    /// An out-of-combat tick (AB 6.8; CO 5.5; M1-12a plan call 13): a move, a stand (M1-13b plan call 4: by the movement
    /// route, costing nothing, and never a wait), a drink (M1-18a: spending no budget, and never a wait), or a use that
    /// opens no fight, takes one tick, on one firing counter, in this order:
    /// <list type="number">
    /// <item>the command is validated on the stored state (a use on its tick view, <see cref="AbilityUse.TickView"/>); a
    /// refusal returns the state it was given, with no events: no tick step, no reset, no draw. A move refused only by a
    /// condition denial (<see cref="IsWait"/>) is not refused: the tick runs as a wait (M1-13a final-review ruling F1);</item>
    /// <item><see cref="GameState.Phase"/> + 1 into the shared turn-start step; item 1 is the tick's resets
    /// (<see cref="TickResets"/>: every budget fresh, every turn pool refilled); then every unit's turn-start step in id
    /// order (<see cref="Clock.TurnStart"/>: no <see cref="TurnStarted"/>, no lost-turn check, the tick batch floored at
    /// 1 HP for every unit), each dispatching its own events;</item>
    /// <item><see cref="GameState.Phase"/> + 1 into the step phase, every unit's Act phase (CO 5.2); the command is
    /// validated again on that state, and refused after all (the stored state returned, with no events) if that fails;
    /// then it resolves there. A move refused there only by a condition denial resolves as a wait: the unit stays, and
    /// <see cref="MoveDenied"/> stands in place of <see cref="UnitMoved"/>;</item>
    /// <item>the command's events are dispatched;</item>
    /// <item><see cref="GameState.Phase"/> + 1 into the shared turn-end step; every unit's turn-end step in id order
    /// (<see cref="Clock.TurnEnd"/>), each dispatched, then the windows whose source is gone end
    /// (<see cref="Clock.TickEnd"/>), dispatched;</item>
    /// <item><see cref="GameState.Tick"/> + 1, the clock leaves its step (<see cref="ClockStep.None"/>), and
    /// <see cref="TickAdvanced"/>;</item>
    /// <item>a step onto a shrine raises its <see cref="DecisionRequested"/> (three shrine draws) after
    /// <see cref="TickAdvanced"/>; these last events are dispatched too;</item>
    /// <item>the settle loop.</item>
    /// </list>
    /// Once the run ends, nothing later runs. A command whose dispatch starts a fight skips steps 5 to 7 (none can in
    /// M1).
    /// </summary>
    private static StepResult ApplyTick(GameState state, Command command, RulesContext rules)
    {
        var error = CheckTick(rules, state, command);
        if (error != CommandError.None && !IsWait(state, command, error))
        {
            return Reject(state, error);
        }

        // 2. Every unit's turn-start step, after the tick's resets (item 1).
        int firings = 0;
        var events = ImmutableArray.CreateBuilder<GameEvent>();
        var s = BeginTick(rules, state, events, ref firings);
        if (s.Ended is not null)
        {
            return new StepResult(s, events.ToImmutable(), CommandError.None);
        }

        // 3. The step phase: validated again on the state after the turn-start steps, then resolved there.
        s = s with { Phase = checked(s.Phase + 1), Step = ClockStep.Act };
        error = CheckTick(rules, s, command);
        if (error != CommandError.None && !IsWait(s, command, error))
        {
            return Reject(state, error);
        }

        (UnitId Mover, GridPos Source)? shrine = null;
        ImmutableArray<GameEvent> own;
        if (command is MoveCommand denied && error != CommandError.None)
        {
            // M1-13a final-review ruling F1: a denied unit waits the tick out where it stands.
            own = [new MoveDenied(denied.Unit, error)];
        }
        else if (command is MoveCommand move)
        {
            int index = IndexOfUnit(s, move.Unit);
            var unit = s.Units[index];
            var to = unit.Pos.Step(move.Dir);
            s = s with { Units = s.Units.SetItem(index, unit with { Pos = to }) };
            ImmutableArray<GameEvent> followed = [];
            if (move.Drag)
            {
                // M1-13b plan call 5: the same follow as in combat, spending nothing.
                (followed, s) = Follow(rules, s, unit.Id, unit.Pos);
            }

            // M1-13a plan call 7: a move that separates a grappled pair ends the grapple.
            var (separated, apart) = CoreConditions.CheckSeparation(rules, s);
            own = [new UnitMoved(unit.Id, unit.Pos, to), .. followed, .. separated];
            s = apart;
            shrine = s.Map[to] == Tile.Shrine ? (unit.Id, to) : null;
        }
        else if (command is StandCommand stand)
        {
            // Out of combat a stand costs nothing (M1-13b plan call 4); Prone's trigger term ends it on dispatch.
            own = [new UnitStood(stand.Unit, StandRoute.Movement)];
        }
        else if (command is DrinkCommand drink)
        {
            // Out of combat a drink costs only its tick (M1-18a lead's call 3).
            (own, s) = Drinking.Resolve(rules, s, drink.Unit, drink.Item);
        }
        else
        {
            var use = (UseAbilityCommand)command;
            (own, s) = Resolution.Use(
                rules, s, use.User, rules.Ability(use.AbilityId), use.Target, mode: use.Mode, declineVerb: use.DeclineVerb,
                cure: use.Cure);
            if (s.Resolution is not null)
            {
                // A use out of combat draws nothing (it is refused NotInCombat if it would), so no reaction window opens.
                throw new InvalidOperationException("An out-of-combat use was suspended on a reaction decision.");
            }
        }

        // 4. The command's events.
        var (afterCommand, dispatched) = TriggerDispatch.Run(rules, s, own, ref firings);
        s = afterCommand;
        events.AddRange(dispatched);

        // 5 to 7. Every unit's turn-end step, the tick, and a shrine's decision.
        s = EndTick(rules, s, events, shrine, ref firings);

        // 8. The settle loop.
        var (settled, all) = Settle(rules, s, events.ToImmutable(), ref firings);
        return new StepResult(settled, all, CommandError.None);
    }

    /// <summary>
    /// A tick's begin half, step 2 of <see cref="ApplyTick"/>: <see cref="GameState.Phase"/> + 1 into the shared turn-start
    /// step, the tick's resets, then every unit's turn-start step in id order. The events, already dispatched on
    /// <paramref name="firings"/>, join <paramref name="events"/>. It stops once the run ends, not when a fight starts.
    /// </summary>
    private static GameState BeginTick(
        RulesContext rules, GameState s, ImmutableArray<GameEvent>.Builder events, ref int firings)
    {
        s = TickResets(rules, s with { Phase = checked(s.Phase + 1), Step = ClockStep.TurnStart });
        foreach (var id in UnitIds(s))
        {
            if (s.Ended is null && s.FindUnit(id) is not null)
            {
                var (started, next) = Clock.TurnStart(rules, s, id, ref firings);
                events.AddRange(started);
                s = next;
            }
        }

        return s;
    }

    /// <summary>
    /// A tick's end half, steps 5 to 7 of <see cref="ApplyTick"/>, from the Act phase: every unit's turn-end step and the
    /// windows whose source is gone, the tick's advance, and the decision of <paramref name="shrine"/>, the shrine a move
    /// stepped onto and its mover (null for none). The events, dispatched on <paramref name="firings"/>, join
    /// <paramref name="events"/>. It does nothing when the run has ended or a fight is active, and stops once the run ends;
    /// a fight that starts inside it does not stop it.
    /// </summary>
    private static GameState EndTick(
        RulesContext rules,
        GameState s,
        ImmutableArray<GameEvent>.Builder events,
        (UnitId Mover, GridPos Source)? shrine,
        ref int firings)
    {
        if (s.Ended is not null || s.Combat is not null)
        {
            return s;
        }

        // 5. Every unit's turn-end step, then the windows whose source is gone.
        s = s with { Phase = checked(s.Phase + 1), Step = ClockStep.TurnEnd };
        foreach (var id in UnitIds(s))
        {
            if (s.Ended is null && s.FindUnit(id) is not null)
            {
                var (ended, next) = Clock.TurnEnd(rules, s, id);
                (s, ended) = TriggerDispatch.Run(rules, next, ended, ref firings);
                events.AddRange(ended);
            }
        }

        if (s.Ended is null)
        {
            var (gone, next) = Clock.TickEnd(rules, s);
            (s, gone) = TriggerDispatch.Run(rules, next, gone, ref firings);
            events.AddRange(gone);
        }

        // 6. The tick advances; 7. a shrine's decision follows it.
        if (s.Ended is null)
        {
            // Checked: at the limit the command fails loudly rather than wrap to a state no save can hold.
            long tick = checked(s.Tick + 1);
            s = s with { Tick = tick, Step = ClockStep.None };
            var tail = ImmutableArray.CreateBuilder<GameEvent>();
            tail.Add(new TickAdvanced(tick));
            if (shrine is { } entered && s.FindUnit(entered.Mover) is { } mover)
            {
                var (decision, next) = RequestShrine(s, mover.Id, entered.Source);
                s = next;
                tail.Add(new DecisionRequested(decision));
            }

            var (afterTail, raised) = TriggerDispatch.Run(rules, s, tail.ToImmutable(), ref firings);
            s = afterTail;
            events.AddRange(raised);
        }

        return s;
    }

    /// <summary>
    /// One out-of-combat tick with no command (M1-18b), for a rest: <see cref="ApplyTick"/>'s two halves around an empty Act
    /// phase, then the settle loop. The end half is skipped when the begin half ends the run or starts a fight. The firing
    /// counter is the tick's own, so <see cref="Effects.Effects.MaxTriggerFirings"/> bounds each tick, not the command that
    /// runs several. The events are already dispatched.
    /// </summary>
    internal static (GameState State, ImmutableArray<GameEvent> Events) WaitTick(RulesContext rules, GameState s)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        int firings = 0;
        var events = ImmutableArray.CreateBuilder<GameEvent>();
        s = BeginTick(rules, s, events, ref firings);
        if (s.Ended is null && s.Combat is null)
        {
            s = s with { Phase = checked(s.Phase + 1), Step = ClockStep.Act };
            s = EndTick(rules, s, events, shrine: null, ref firings);
        }

        return Settle(rules, s, events.ToImmutable(), ref firings);
    }

    /// <summary>
    /// Whether an out-of-combat tick refused with <paramref name="error"/> runs as a wait instead (M1-13a final-review
    /// ruling F1): the command is a move refused only by a condition denial (<see cref="CommandError.MovementDenied"/> or
    /// <see cref="CommandError.MovingTowardFear"/>, or <see cref="CommandError.NoMovementLeft"/>, which out of combat can
    /// only mean current speed 0; M1-13b plan call 3), whose square would otherwise be open (<see cref="CheckStep"/>). So a
    /// unit denied movement can still let time pass, and wait out a Stun that is not <c>combatOnly</c>. In combat these
    /// moves stay refused.
    /// </summary>
    private static bool IsWait(GameState s, Command command, CommandError error) =>
        s.Combat is null
        && command is MoveCommand move
        && error is CommandError.MovementDenied or CommandError.MovingTowardFear or CommandError.NoMovementLeft
        && s.FindUnit(move.Unit) is { } unit
        && CheckStep(s, unit, move.Dir) == CommandError.None;

    // A tick's command check (plan call 13): a move's, a stand's or a drink's checks, or a use's on its view (the tick
    // view, or, should the use open a fight, the combat-start view).
    private static CommandError CheckTick(RulesContext rules, GameState s, Command command) => command switch
    {
        MoveCommand move => CheckMove(rules, s, move),
        StandCommand stand => CheckStand(rules, s, stand).Error,
        DrinkCommand drink => Drinking.Check(rules, s, drink.Unit, drink.Item),
        UseAbilityCommand use => CheckUse(rules, s, use),
        _ => throw new NotSupportedException($"Unsupported tick command type {command.GetType().Name}."),
    };

    private static CommandError CheckUse(RulesContext rules, GameState s, UseAbilityCommand use) =>
        AbilityUse.Targetable(
            rules, AbilityUse.View(rules, s, use.User, use.AbilityId, use.Target), use.User, use.AbilityId, use.Target, use.Mode,
            use.DeclineVerb, use.Cure);

    // Every unit's id, in id order (the units are kept sorted by id).
    private static ImmutableArray<UnitId> UnitIds(GameState s)
    {
        var ids = ImmutableArray.CreateBuilder<UnitId>(s.Units.Length);
        foreach (var u in s.Units)
        {
            ids.Add(u.Id);
        }

        return ids.MoveToImmutable();
    }

    /// <summary>
    /// Stores a reaction policy override (M1-11 plan call 13; <see cref="Reactions.CheckSetting"/>): no tick, no budget,
    /// no event, in or out of combat and on any unit's turn.
    /// </summary>
    private static StepResult ApplySetReactionPolicy(GameState state, SetReactionPolicyCommand set, RulesContext rules)
    {
        if (!Enum.IsDefined(set.Mode))
        {
            throw new ArgumentOutOfRangeException(nameof(set), set.Mode, "Unknown reaction mode.");
        }

        var error = Reactions.CheckSetting(rules, state, set.Unit, set.AbilityId, set.Mode);
        if (error != CommandError.None)
        {
            return Reject(state, error);
        }

        int index = IndexOfUnit(state, set.Unit);
        var unit = state.Units[index];
        var next = state with
        {
            Units = state.Units.SetItem(index, unit with { Reactions = Reactions.With(unit.Reactions, set.AbilityId, set.Mode) }),
        };
        return new StepResult(next, ImmutableArray<GameEvent>.Empty, CommandError.None);
    }

    /// <summary>
    /// Stores a unit's off-turn onHit policy (M1-16d-2 lead's calls 16-18): no tick, no budget, no event, in or out of
    /// combat and on any unit's turn. An undefined policy throws first; then an unknown unit, and any policy but "never" on a
    /// non-party unit, are refused.
    /// </summary>
    private static StepResult ApplySetOnHitPolicy(GameState state, SetOnHitPolicyCommand set)
    {
        if (!Enum.IsDefined(set.Policy))
        {
            throw new ArgumentOutOfRangeException(nameof(set), set.Policy, "Unknown onHit policy.");
        }

        if (state.FindUnit(set.Unit) is not { } unit)
        {
            return Reject(state, CommandError.UnknownUnit);
        }

        if (set.Policy != OnHitPolicy.Never && unit.Faction != Faction.Party)
        {
            return Reject(state, CommandError.OnHitPolicyIsPartyOnly);
        }

        int index = IndexOfUnit(state, set.Unit);
        var next = state with { Units = state.Units.SetItem(index, unit with { OffTurnOnHit = set.Policy }) };
        return new StepResult(next, ImmutableArray<GameEvent>.Empty, CommandError.None);
    }

    /// <summary>
    /// A one-square move in combat (plan call 8): the check, then a combat step's five stages (M1-14b plan call 6;
    /// M1-16d-2 lead's call 4; M1-16e-4 lead's call 11; W 8 :1031-1035). First the check (<see cref="CheckMove"/>): only
    /// the current unit may move (no unit while the turn is vacated or the fight is held before round 1, M1-11 plan call 7), and only with movement
    /// left for the step; a refused step provokes and draws nothing. Then the leave walk (<see cref="Provoke"/>): each
    /// unit in <see cref="Queries.Provokers"/>, fixed at the step's start, may make an opportunity attack with the mover
    /// still on its old square; a party provoker on "ask me" suspends the step instead (<see cref="MoveFrame"/>, M1-14b
    /// plan call 7), and the answer takes the walk up again (<see cref="ResolveMoveReaction"/>). When the walk finishes
    /// (<see cref="Walked"/>): if an attack removed the mover, ended the run, displaced the mover from the step's start
    /// square (a Push, W 8 :1034; M1-16d-1 lead's call 8) or left the step illegal (<see cref="CheckMove"/>, a dragged
    /// unit killed, or the mover stopped by Bar the Way: M1-20c plan call 5), the command ends there, accepted, with no
    /// further <see cref="UnitMoved"/>, no movement spent, no
    /// enter walk and no shrine check. Otherwise, on the state after the attacks, the step itself (<see cref="Moved"/>),
    /// then the enter walk (<see cref="ReceiveWalk"/>: each unit in <see cref="Queries.Receivers"/> may Receive the mover
    /// on the square it entered; a party receiver on "ask me" suspends the command after the step, and the answer takes
    /// the walk up again, <see cref="ResolveMoveReceive"/>), then the Kiter walk (<see cref="KiterWalk"/>: each unit in
    /// <see cref="Queries.KiterSteppers"/> may step 1 square away, M1-16e-4 lead's call 11; a party holder on "ask me"
    /// suspends the command after the step, and the answer takes the walk up again, <see cref="ResolveMoveKiter"/>), then
    /// the shrine check
    /// (<see cref="ShrineAfter"/>); a Receive that kills or displaces the mover or ends the run skips both. So on one step
    /// every opportunity attack comes before every Receive, and every Receive before every Kiter's Step.
    /// Triggers dispatch once, after the step (<see cref="Apply(GameState, Command, RulesContext)"/>), attacks included.
    /// Out of combat a move is a tick (<see cref="ApplyTick"/>), which neither provokes nor is Received.
    /// </summary>
    private static StepResult ApplyMove(GameState state, MoveCommand move, RulesContext rules)
    {
        var error = CheckMove(rules, state, move);
        if (error != CommandError.None)
        {
            return Reject(state, error);
        }

        var events = ImmutableArray.CreateBuilder<GameEvent>();
        var start = state.FindUnit(move.Unit)!.Pos;
        var provokers = Queries.Provokers(rules, state, move.Unit, move.Dir, move.Drag);
        var s = Provoke(rules, state, move, start, provokers, 0, null, events);
        return Walked(rules, s, move, start, events);
    }

    // The leave walk (Provoke) has returned, on a fresh move or on the Leave resume (ResolveMoveReaction), so the stages
    // after it run here (M1-14b plan calls 6 and 7; M1-16d-2 lead's call 4; W 8 :1031-1035): still suspended on a move
    // frame, the command ends there with the frame set. The step is taken only while the run goes on, the mover still
    // stands on `start` and the step still passes CheckMove; otherwise (the mover gone, displaced or stopped, a
    // dragged unit killed) the command ends accepted: no further UnitMoved, no movement spent, no own square counted, no drag follow,
    // no enter walk and no shrine check (M1-16d-1 lead's call 8; W 8 :1034). So Moved's throw is never reached from here.
    // The step is the last four of a combat step's five stages: the step itself (Moved), then the enter walk
    // (ReceiveWalk, over Queries.Receivers read on the state after the step), then the Kiter walk (KiterWalk, over
    // Queries.KiterSteppers read on the state after the enter walk; M1-16e-4 lead's call 11), then the shrine check
    // (ShrineAfter) on the square entered. The Kiter walk and the shrine check are skipped when the enter walk ends the
    // segment (the mover killed or displaced, the run ended), and wait behind an Enter frame the enter walk suspends on
    // (an "ask me" Receive): ResolveMoveReceive runs both after the answer. The shrine check likewise waits behind an
    // Enter frame the Kiter walk suspends on (an "ask me" Kiter's Step): ResolveMoveKiter runs it after the answer.
    private static StepResult Walked(
        RulesContext rules, GameState s, MoveCommand move, GridPos start, ImmutableArray<GameEvent>.Builder events)
    {
        if (s.Moving is null && s.Ended is null && StillSteps(rules, s, move, start))
        {
            var (stepped, next) = Moved(rules, s, move);
            events.AddRange(stepped);
            next = ReceiveWalk(rules, next, move, start, Queries.Receivers(rules, next, move.Unit, move.Dir, move.Drag), events);
            next = KiterWalk(rules, next, move, start, Queries.KiterSteppers(rules, next, move.Unit, move.Dir, move.Drag), events);
            s = ShrineAfter(next, move.Unit, start.Step(move.Dir), events);
        }

        return new StepResult(s, events.ToImmutable(), CommandError.None);
    }

    /// <summary>
    /// The enter stage of <paramref name="move"/>'s step (M1-16d-2 lead's calls 3, 4 and 9; W 7.1, W 8 "Receive on
    /// entry"), run after the step itself (<see cref="Moved"/>) and before the shrine check (<see cref="ShrineAfter"/>):
    /// walks <paramref name="receivers"/> (<see cref="Queries.Receivers"/> on the state after the step, in id order).
    /// Before each receiver the walk stops if the run has ended, the mover is gone, or the mover no longer stands on the
    /// square it entered, <c><paramref name="start"/>.Step(dir)</c> (displaced): the step's segment has ended (lead's
    /// call 3), and the remaining receivers do nothing. A receiver no longer in the state, or for which
    /// <see cref="Threat.Receives"/> no longer holds on the current state for the step from <paramref name="start"/> (the
    /// dragged unit recomputed; its reaction spent, its weapon gone, its HP 0), is skipped. Otherwise its policy for
    /// <c>verb.receive</c> (<see cref="Reactions.Mode"/>, lead's call 9, the OA rule): <c>always</c> fires through
    /// <see cref="Resolution.Receive"/>, its events added to <paramref name="events"/>; <c>askMe</c> on a party holder
    /// suspends the step after it, before any d20: a <see cref="DecisionKind.Reaction"/> decision for the holder (options
    /// <c>[0 = decline, 1 = take]</c>, source its square), <see cref="DecisionRequested"/> added to
    /// <paramref name="events"/>, and a <see cref="MovePhase.Enter"/> <see cref="MoveFrame"/> asking about
    /// <c>verb.receive</c> with an empty held list in <see cref="GameState.Moving"/>, and the walk returns at once (the
    /// answer takes it up again, <see cref="ResolveMoveReceive"/>); every other mode (<c>never</c>, <c>askMe</c> on a
    /// non-party holder, a hand-made <c>ifItChangesOutcome</c> or <c>whilePoolAtLeastHalf</c>) is skipped, drawing and
    /// spending nothing. A Receive never leaves a resolution frame: if one is left, this throws
    /// <see cref="InvalidOperationException"/> (lead's call 30). Returns the state after the walk.
    /// </summary>
    internal static GameState ReceiveWalk(
        RulesContext rules, GameState s, MoveCommand move, GridPos start, ImmutableArray<UnitId> receivers,
        ImmutableArray<GameEvent>.Builder events)
    {
        var entered = start.Step(move.Dir);
        foreach (var id in receivers)
        {
            if (s.Ended is not null || !StillOn(s, move.Unit, entered))
            {
                return s;
            }

            var mover = s.FindUnit(move.Unit)!;

            UnitId? dragged = move.Drag ? ForcedMovement.Dragged(s, move.Unit)?.Id : null;
            if (s.FindUnit(id) is not { } holder || !Threat.Receives(rules, s, mover, holder, start, dragged))
            {
                continue;
            }

            var mode = Reactions.Mode(rules, s, holder.Id, VerbIds.Receive);
            if (holder.Faction == Faction.Party && mode == ReactionMode.AskMe)
            {
                return SuspendMove(
                    s, new MoveFrame(move.Unit, move.Dir, move.Drag, holder.Id, VerbIds.Receive, [], MovePhase.Enter), events);
            }

            if (mode != ReactionMode.Always)
            {
                continue;
            }

            s = Received(rules, s, holder.Id, move.Unit, events);
        }

        return s;
    }

    // One Receive of the enter stage (lead's call 30): its events added to `events`; a Receive never leaves a resolution
    // frame, so one left throws.
    private static GameState Received(
        RulesContext rules, GameState s, UnitId holder, UnitId mover, ImmutableArray<GameEvent>.Builder events)
    {
        var (received, next) = Resolution.Receive(rules, s, holder, mover);
        events.AddRange(received);
        if (next.Resolution is not null)
        {
            throw new InvalidOperationException($"Unit {holder.Value}'s Receive left a resolution frame.");
        }

        return next;
    }

    /// <summary>
    /// The Kiter walk of <paramref name="move"/>'s step (M1-16e-4 lead's calls 6, 10, 11 and 12; W 8, W 18.2), run after
    /// the enter walk (<see cref="ReceiveWalk"/>) and before the shrine check (<see cref="ShrineAfter"/>). It returns at
    /// once while a move frame is suspended (<see cref="GameState.Moving"/>: an "ask me" Receive's answer runs it, through
    /// <see cref="ResolveMoveReceive"/>). Walks <paramref name="holders"/> (<see cref="Queries.KiterSteppers"/> on the state
    /// after the enter walk, in id order). Before each holder the walk stops if the run has ended, the mover is gone, or the
    /// mover no longer stands on the square it entered (<see cref="StillOn"/>, M1-16e-3 lead's call 19). A holder no longer
    /// in the state, or for which the whole offer (<see cref="Threat.KiterOffered"/>, square included) no longer holds on
    /// the current state, is skipped: an earlier holder's step can take a later holder's only square. Otherwise its policy
    /// for <c>prop.kiters_step</c> (<see cref="Reactions.Mode"/>): <c>always</c> fires; <c>whilePoolAtLeastHalf</c> fires
    /// while the payer's pool is at least half (<see cref="Reactions.PropertyPoolAtLeastHalf"/>); <c>askMe</c> on a party
    /// holder suspends the step after it (M1-16e-4 lead's call 13): a <see cref="DecisionKind.Reaction"/> decision for the
    /// holder (options <c>[0 = decline, 1 = take]</c>, source its square), <see cref="DecisionRequested"/> added to
    /// <paramref name="events"/>, and a <see cref="MovePhase.Enter"/> <see cref="MoveFrame"/> asking about
    /// <c>prop.kiters_step</c> with an empty held list in <see cref="GameState.Moving"/>, and the walk returns at once (the
    /// answer takes it up again, <see cref="ResolveMoveKiter"/>); every other mode (<c>never</c>, a hand-made
    /// <c>ifItChangesOutcome</c>) is skipped, spending nothing. A firing holder steps (<see cref="KiterStepped"/>). Returns
    /// the state after the walk. It never asks over a pending decision: it returns at once while one is pending.
    /// </summary>
    internal static GameState KiterWalk(
        RulesContext rules, GameState s, MoveCommand move, GridPos start, ImmutableArray<UnitId> holders,
        ImmutableArray<GameEvent>.Builder events)
    {
        if (s.Moving is not null || s.Pending is not null)
        {
            return s;
        }

        var entered = start.Step(move.Dir);
        foreach (var id in holders)
        {
            if (s.Ended is not null || !StillOn(s, move.Unit, entered))
            {
                return s;
            }

            var mover = s.FindUnit(move.Unit)!;
            UnitId? dragged = move.Drag ? ForcedMovement.Dragged(s, move.Unit)?.Id : null;
            if (s.FindUnit(id) is not { } holder || !Threat.KiterOffered(rules, s, mover, holder, start, dragged))
            {
                continue;
            }

            var mode = Reactions.Mode(rules, s, holder.Id, PropertyRules.KitersStepId);
            if (holder.Faction == Faction.Party && mode == ReactionMode.AskMe)
            {
                return SuspendMove(
                    s,
                    new MoveFrame(move.Unit, move.Dir, move.Drag, holder.Id, PropertyRules.KitersStepId, [], MovePhase.Enter),
                    events);
            }

            bool fires = mode switch
            {
                ReactionMode.Always => true,
                ReactionMode.WhilePoolAtLeastHalf => Reactions.PropertyPoolAtLeastHalf(
                    rules, s, KiterPayer(rules, s, holder), PropertyRules.KitersStepId),
                _ => false,
            };

            if (fires)
            {
                s = KiterStepped(rules, s, holder.Id, move.Unit, events);
            }
        }

        return s;
    }

    // Kiter's Step itself (M1-16e-4 lead's call 10; W 18.2 "without provoking", W:1060-1065): `holder` steps 1 square to
    // its Kiter square (Queries.KiterSquare), away from `mover`. Events in order: ReactionTaken, ItemChargeSpent on the
    // payer (ItemPools.HeldPayer over the active set), UnitMoved, then the grapple separation check's. It sets
    // ReactionUsed. No movement spent, no own square counted (W 7.6 :981-985), no OA, Receive or Kiter's Step from anyone
    // (reactions do not nest), no shrine decision and no tick. A null square or payer throws: the walk has just proved
    // both (Threat.KiterOffered).
    private static GameState KiterStepped(
        RulesContext rules, GameState s, UnitId holder, UnitId mover, ImmutableArray<GameEvent>.Builder events)
    {
        var unit = s.FindUnit(holder)
            ?? throw new InvalidOperationException($"The Kiter's Step holder {holder.Value} is not in the state.");
        var to = Queries.KiterSquare(rules, s, holder, mover)
            ?? throw new InvalidOperationException($"Unit {holder.Value} has no Kiter's Step square.");
        int payer = ItemPools.HeldPayer(rules, s, holder, unit.ActiveSet, PropertyRules.KitersStepId)
            ?? throw new InvalidOperationException($"Unit {holder.Value} holds no Kiter's Step use.");

        events.Add(new ReactionTaken(holder, PropertyRules.KitersStepId));
        s = s with
        {
            Units = s.Units.SetItem(s.Units.IndexOf(unit), unit with { Budget = unit.Budget with { ReactionUsed = true } }),
        };
        var (paid, spent) = ItemPools.Spend(s, holder, payer, PropertyRules.KitersStepId);
        events.Add(spent);
        s = paid;

        unit = s.FindUnit(holder)!;
        events.Add(new UnitMoved(holder, unit.Pos, to));
        s = s with { Units = s.Units.SetItem(s.Units.IndexOf(unit), unit with { Pos = to }) };

        var (separated, apart) = CoreConditions.CheckSeparation(rules, s);
        events.AddRange(separated);
        return apart;
    }

    // The item that pays `holder`'s Kiter's Step from its active set (ItemPools.HeldPayer; M1-16e-4 lead's call 5). The
    // walk calls it only after Threat.KiterOffered has proved a payer.
    private static ItemInstance KiterPayer(RulesContext rules, GameState s, Unit holder) =>
        Inventory.Find(s, ItemPools.HeldPayer(rules, s, holder.Id, holder.ActiveSet, PropertyRules.KitersStepId)!.Value)!;

    // Whether the step that began on `start` can still be taken (M1-16d-1 lead's call 8): the mover is in the state, still
    // on `start` (an opportunity attack's Push displaces it, W 8 :1034), and the step passes CheckMove (a dragged unit
    // killed leaves NothingToDrag; a mover that Bar the Way stopped has NoMovementLeft, M1-20c plan call 5). A 0-square
    // blocked push leaves the mover on `start`, so the step goes on.
    private static bool StillSteps(RulesContext rules, GameState s, MoveCommand move, GridPos start) =>
        StillOn(s, move.Unit, start) && CheckMove(rules, s, move) == CommandError.None;

    /// <summary>
    /// Whether <paramref name="mover"/> is in <paramref name="s"/> and stands on <paramref name="square"/> (M1-16e-3 lead's
    /// call 19): the one test of the three step guards, the leave walk's (<see cref="StillSteps"/>), the enter walk's
    /// (<see cref="ReceiveWalk"/>) and the shrine check's (<see cref="ShrineAfter"/>). A reaction that displaces the mover
    /// (a Push, Keep Back) or removes it ends the step's segment there. Pure.
    /// </summary>
    internal static bool StillOn(GameState s, UnitId mover, GridPos square) =>
        s.FindUnit(mover) is { } unit && unit.Pos == square;

    /// <summary>
    /// The provoke stage of <paramref name="move"/>'s step, the leave walk: the first of a combat step's four stages, before
    /// the step itself, the enter walk (<see cref="ReceiveWalk"/>) and the shrine check (M1-14b plan call 6; M1-16d-2
    /// lead's call 4; W 8). Walks <paramref name="provokers"/>
    /// (<see cref="Queries.Provokers"/> at the step's start, in id order) from index <paramref name="from"/>, and for the
    /// provoker at <paramref name="from"/> only, its candidates after <paramref name="after"/> in ordinal order when
    /// <paramref name="after"/> is given (the walk taken up again after a declined "ask me", plan call 7). Before each
    /// provoker the walk stops if the run has ended, the mover is gone, the mover is no longer on <paramref name="start"/>
    /// (displaced by an attack's Push, W 8 :1034), or the step no longer passes <see cref="CheckMove"/> (a dragged unit
    /// killed; the mover stopped by Bar the Way, M1-20c plan call 5): the step's segment has ended (M1-16d-1 lead's call 8).
    /// A provoker no longer in the state, or for which
    /// <see cref="Threat.Provokes"/> no longer holds on the current state for the step from <paramref name="start"/>
    /// (M1-16d-1 lead's call 1: faction, the drag exclusion, HP, the zone, the mover's exemption, a legal record), is
    /// skipped; otherwise its <see cref="ReactionTrigger.LeaveZone"/> candidates are walked over
    /// <see cref="Unit.Abilities"/>, each re-checked on the current state (<see cref="Reactions.Legal"/>) and judged by its
    /// policy (<see cref="Reactions.Mode"/>): <c>always</c> fires; <c>whilePoolAtLeastHalf</c> fires while
    /// <see cref="Reactions.PoolAtLeastHalf"/> holds; <c>askMe</c> on a party provoker suspends the step before any d20
    /// (plan call 7): a <see cref="DecisionKind.Reaction"/> decision for the provoker (options
    /// <c>[0 = decline, 1 = take]</c>, source its square), <see cref="DecisionRequested"/> added to
    /// <paramref name="events"/>, and a <see cref="MoveFrame"/> with an empty held list in <see cref="GameState.Moving"/>,
    /// and the walk returns at once; any other mode (<c>never</c>, <c>askMe</c> on a non-party provoker,
    /// <c>ifItChangesOutcome</c> from a hand-made save) passes to the next candidate, drawing and spending nothing. A
    /// firing candidate resolves through <see cref="Resolution.Opportunity"/>, its events added to
    /// <paramref name="events"/>, and ends that provoker's walk. Returns the state after the walk.
    /// </summary>
    internal static GameState Provoke(
        RulesContext rules, GameState s, MoveCommand move, GridPos start, ImmutableArray<UnitId> provokers, int from,
        string? after, ImmutableArray<GameEvent>.Builder events)
    {
        var mover = move.Unit;
        var to = start.Step(move.Dir);
        for (int i = from; i < provokers.Length; i++)
        {
            // CheckMove never reads Ended, and Harm.Deal throws on an ended run.
            if (s.Ended is not null || !StillSteps(rules, s, move, start))
            {
                return s;
            }

            var moving = s.FindUnit(mover)!;
            UnitId? dragged = move.Drag ? ForcedMovement.Dragged(s, mover)?.Id : null;
            if (s.FindUnit(provokers[i]) is not { } holder || !Threat.Provokes(rules, s, moving, holder, start, to, dragged))
            {
                continue;
            }

            string? skip = i == from ? after : null;
            foreach (var id in holder.Abilities)
            {
                if (skip is not null && string.CompareOrdinal(id, skip) <= 0)
                {
                    continue;
                }

                if (rules.FindAbility(id) is not { Reaction.Trigger: ReactionTrigger.LeaveZone } ability
                    || !Reactions.Legal(rules, s, holder, ability))
                {
                    continue;
                }

                if (holder.Faction == Faction.Party && Reactions.Mode(rules, s, holder.Id, id) == ReactionMode.AskMe)
                {
                    return SuspendMove(s, new MoveFrame(mover, move.Dir, move.Drag, holder.Id, id, []), events);
                }

                if (!OpportunityFires(rules, s, holder, ability))
                {
                    continue;
                }

                var (attacked, next) = Resolution.Opportunity(rules, s, holder.Id, id, mover);
                events.AddRange(attacked);
                s = next;
                break;
            }
        }

        return s;
    }

    // A legal leaveZone candidate's policy (M1-14b plan call 6), the default branch as Reactions.Fires': only always, and
    // whilePoolAtLeastHalf while the pool is at least half, fire. A party provoker's askMe never reaches here: the walk
    // suspends on it first (plan call 7).
    private static bool OpportunityFires(RulesContext rules, GameState s, Unit holder, AbilityDefinition ability)
    {
        switch (Reactions.Mode(rules, s, holder.Id, ability.Id))
        {
            case ReactionMode.Always:
                return true;

            case ReactionMode.WhilePoolAtLeastHalf:
                return Reactions.PoolAtLeastHalf(rules, s, holder, ability);

            default:
                return false;
        }
    }

    // The step held on an "ask me" reaction: an opportunity attack before the step (a Leave frame, M1-14b plan call 7), or
    // a Receive or Kiter's Step after it (an Enter frame, M1-16d-2 lead's call 9; M1-16e-4 lead's call 13): the frame, and
    // a reaction decision for the reactor, asked from its square.
    private static GameState SuspendMove(GameState s, MoveFrame frame, ImmutableArray<GameEvent>.Builder events)
    {
        var reactor = s.FindUnit(frame.Reactor)!;
        var decision = new PendingDecision(
            new DecisionId(s.NextDecisionId), reactor.Id, DecisionKind.Reaction, [Resolution.Decline, Resolution.Take], reactor.Pos);
        events.Add(new DecisionRequested(decision));
        return s with { Pending = decision, Moving = frame, NextDecisionId = checked(s.NextDecisionId + 1) };
    }

    /// <summary>
    /// The step half of a move in combat (plan call 8; M1-14b plan call 6), as the M1-23 planner runs it alone: the step
    /// itself (<see cref="Moved"/>), then the shrine check (<see cref="ShrineAfter"/>) on the square entered: two of a
    /// combat step's four stages. It has no reaction stages: no leave walk (<see cref="Provoke"/>, opportunity attacks)
    /// and no enter walk (<see cref="ReceiveWalk"/>, Receive). The step must pass
    /// <see cref="CheckMove"/> on <paramref name="s"/>; otherwise this throws <see cref="InvalidOperationException"/>.
    /// <see cref="Moved"/> spends a Lunging grant on a granted step (M1-16e-4 lead's call 24); no monster turn carries
    /// one, as the Lunging command refuses any user but a party unit.
    /// </summary>
    internal static (ImmutableArray<GameEvent> Events, GameState Next) Step(RulesContext rules, GameState s, MoveCommand move)
    {
        var (stepped, next) = Moved(rules, s, move);
        var events = ImmutableArray.CreateBuilder<GameEvent>();
        events.AddRange(stepped);
        next = ShrineAfter(next, move.Unit, s.FindUnit(move.Unit)!.Pos.Step(move.Dir), events);
        return (events.ToImmutable(), next);
    }

    /// <summary>
    /// The step itself (plan call 8; M1-14b plan call 6), with no reaction stage and no shrine check. The step must pass
    /// <see cref="CheckMove"/> on <paramref name="s"/>; otherwise this throws <see cref="InvalidOperationException"/>.
    /// After the provoke stage <see cref="Walked"/> checks first and ends a displaced or blocked segment itself, accepted,
    /// with no <see cref="UnitMoved"/> and no movement spent (W 8 :1034; M1-16d-1 lead's call 8), so the throw guards only
    /// the planner's direct call (<see cref="Step"/>). The step spends its cost (<see cref="Turns.StepCost"/>: 2 for a
    /// crawl or a drag, otherwise 1; M1-13b plan call 3) and counts one own square moved (<see cref="Turns.CountOwnStep"/>;
    /// M1-16c-2); a granted step (<see cref="Lunging.GrantedStep"/>, judged before the step; M1-16e-4 lead's call 17)
    /// raises the grant's <see cref="LungingGrant.Used"/> instead of <see cref="TurnBudget.MovementUsed"/>, and still
    /// counts one own square (W 7.6 :983). It does not tick (ticks are out-of-combat time, CO 5.5); a drag's held unit
    /// then follows (<see cref="ForcedMovement.Follow"/>; M1-13b plan call 5), before the one separation check.
    /// </summary>
    private static (ImmutableArray<GameEvent> Events, GameState Next) Moved(RulesContext rules, GameState s, MoveCommand move)
    {
        var error = CheckMove(rules, s, move);
        if (error != CommandError.None)
        {
            throw new InvalidOperationException(
                $"The step re-check failed with {error}. "
                + "Step is the planner's direct step; Walked ends a displaced or blocked segment before reaching it");
        }

        int index = IndexOfUnit(s, move.Unit);
        var unit = s.Units[index];
        var from = unit.Pos;
        var to = from.Step(move.Dir);

        var events = ImmutableArray.CreateBuilder<GameEvent>();
        events.Add(new UnitMoved(unit.Id, from, to));
        int cost = Turns.StepCost(rules, s, unit.Id, to, move.Drag);
        var next = s;
        var moved = unit with { Pos = to };
        if (Lunging.GrantedStep(rules, s, unit.Id, to, move.Drag))
        {
            // M1-16e-4 lead's call 17: judged on the state before the step; the grant's Used rises here only.
            var combat = s.Combat!;
            var grant = combat.Lunging!;
            next = s with { Combat = combat with { Lunging = grant with { Used = checked(grant.Used + cost) } } };
        }
        else
        {
            moved = moved with { Budget = unit.Budget with { MovementUsed = checked(unit.Budget.MovementUsed + cost) } };
        }

        next = Turns.CountOwnStep(next with { Units = next.Units.SetItem(index, moved) }, unit.Id);

        // M1-13b plan call 5: the held unit follows (budget untouched); the one separation check below follows it.
        if (move.Drag)
        {
            var (followed, after) = Follow(rules, next, unit.Id, from);
            events.AddRange(followed);
            next = after;
        }

        // M1-13a plan call 7: a move that separates a grappled pair ends the grapple.
        var (separated, apart) = CoreConditions.CheckSeparation(rules, next);
        events.AddRange(separated);
        return (events.ToImmutable(), apart);
    }

    /// <summary>
    /// A combat step's last stage, the shrine check: <paramref name="mover"/> having entered <paramref name="entered"/>
    /// by its own step, a shrine there raises its decision (<see cref="DecisionRequested"/> added to
    /// <paramref name="events"/>), but only while the run goes on, no decision is pending, no move frame is suspended
    /// (<see cref="GameState.Moving"/>; a pending reaction's decision is never overwritten), and the mover still stands on
    /// <paramref name="entered"/>. Otherwise returns <paramref name="s"/> unchanged.
    /// </summary>
    internal static GameState ShrineAfter(GameState s, UnitId mover, GridPos entered, ImmutableArray<GameEvent>.Builder events)
    {
        if (s.Ended is not null || s.Pending is not null || s.Moving is not null
            || !StillOn(s, mover, entered) || s.Map[entered] != Tile.Shrine)
        {
            return s;
        }

        var (decision, requested) = RequestShrine(s, mover, entered);
        events.Add(new DecisionRequested(decision));
        return requested;
    }

    // A drag's follow (M1-13b plan call 5): the held unit CheckMove found follows the holder into `from`.
    private static (ImmutableArray<GameEvent> Events, GameState Next) Follow(RulesContext rules, GameState s, UnitId holder, GridPos from)
    {
        var held = ForcedMovement.Dragged(s, holder) ?? throw new InvalidOperationException("A checked drag holds no unit.");
        return ForcedMovement.Follow(rules, s, holder, held.Id, from);
    }

    /// <summary>
    /// A move's checks, in order: the direction (an undefined one throws <see cref="ArgumentOutOfRangeException"/>,
    /// before anything else so the outcome does not depend on the rest of the command); the unit
    /// (<see cref="CommandError.UnknownUnit"/>); in combat, the turn (<see cref="CommandError.NotYourTurn"/>); in and out
    /// of combat, a held <c>noOwnMovement</c> flag (<see cref="CommandError.MovementDenied"/>) and Frightened's rule, a
    /// step closer to a seen <c>fearMovement</c> source (<see cref="CommandError.MovingTowardFear"/>; M1-13a plan call
    /// 5; out of combat the tick then runs as a wait, <see cref="IsWait"/>); for a drag, a held unit
    /// (<see cref="ForcedMovement.Dragged"/>, exactly 1 square away; <see cref="CommandError.NothingToDrag"/>; M1-13b plan
    /// call 5); out of combat, current speed 0 (the budget is not read); in combat, the movement left against the step's
    /// cost (<see cref="Turns.StepCost"/>, 2 for a drag; <see cref="CommandError.NoMovementLeft"/>; M1-13b plan call 3),
    /// unless the step is a Lunging granted step (<see cref="Lunging.GrantedStep"/>; M1-16e-4 lead's call 17); then the
    /// square (<see cref="CheckStep"/>); then, for a drag, the held unit's follow step
    /// (<see cref="ForcedMovement.FollowBlocked"/>; <see cref="CommandError.DragBlocked"/>).
    /// </summary>
    private static CommandError CheckMove(RulesContext rules, GameState state, MoveCommand move)
    {
        if (!Enum.IsDefined(move.Dir))
        {
            throw new ArgumentOutOfRangeException(nameof(move), move.Dir, "Unknown direction.");
        }

        int index = IndexOfUnit(state, move.Unit);
        if (index < 0)
        {
            return CommandError.UnknownUnit;
        }

        var unit = state.Units[index];
        if (state.Combat is { } combat)
        {
            // A vacated turn is held by no one until it resumes, and before round 1 no one holds the turn.
            if (!combat.HoldsTurn(unit.Id))
            {
                return CommandError.NotYourTurn;
            }
        }

        // M1-13a plan call 5: the denial readers, in and out of combat.
        if (CoreConditions.HasFlag(rules, state, unit.Id, CoreConditions.NoOwnMovementFlag))
        {
            return CommandError.MovementDenied;
        }

        var to = unit.Pos.Step(move.Dir);
        if (CoreConditions.StepTowardFear(rules, state, unit, to))
        {
            return CommandError.MovingTowardFear;
        }

        // M1-13b plan call 5: a drag needs a held unit, before the movement check. The seq-first one must stand next to
        // the mover (a loaded state, a grapple applied at range, or a self-grapple can break that): otherwise there is
        // no one-square follow, and nothing to drag.
        Unit? held = null;
        if (move.Drag && ((held = ForcedMovement.Dragged(state, unit.Id)) is null || GridPos.Distance(held.Pos, unit.Pos) != 1))
        {
            return CommandError.NothingToDrag;
        }

        if (state.Combat is not null)
        {
            // M1-16e-4 lead's call 17: a Lunging granted step needs no movement left.
            if (Turns.MovementLeft(rules, state, unit.Id) < Turns.StepCost(rules, state, unit.Id, to, move.Drag)
                && !Lunging.GrantedStep(rules, state, unit.Id, to, move.Drag))
            {
                return CommandError.NoMovementLeft;
            }
        }
        else if (Effects.Effects.Number(rules, state, unit.Id, "speed") == 0)
        {
            // Out of combat a move spends nothing, and the budget is not read (the first check runs before the tick resets
            // it); but a unit at speed 0 (Grappled) cannot walk away, and the tick runs as a wait (IsWait).
            return CommandError.NoMovementLeft;
        }

        var square = CheckStep(state, unit, move.Dir);
        if (square != CommandError.None)
        {
            return square;
        }

        // M1-13b plan call 5: the held unit must be able to follow into the square the mover leaves.
        return held is not null && ForcedMovement.FollowBlocked(state, unit.Id, held, unit.Pos)
            ? CommandError.DragBlocked
            : CommandError.None;
    }

    /// <summary>
    /// A stand in combat (M1-13b plan call 4; CO 6.7; D-18): <see cref="CheckStand"/> picks the route; the movement route
    /// adds the stand cost to <see cref="TurnBudget.MovementUsed"/>, the action route spends the action (<see cref="TurnBudget.WithActionSpent"/>, which
    /// closes an open Attack action; M1-16b-2 ruling 5) and leaves movement unchanged. It emits <see cref="UnitStood"/>, which <see cref="Apply(GameState, Command, RulesContext)"/> dispatches:
    /// <c>unitStood</c> fires its triggers, then Prone's <c>trigger</c> term ends it (<see cref="ConditionEndReason.Triggered"/>).
    /// Out of combat a stand is a tick (<see cref="ApplyTick"/>).
    /// </summary>
    private static StepResult ApplyStand(GameState state, StandCommand stand, RulesContext rules)
    {
        var (error, route) = CheckStand(rules, state, stand);
        if (error != CommandError.None)
        {
            return Reject(state, error);
        }

        int index = IndexOfUnit(state, stand.Unit);
        var unit = state.Units[index];
        var budget = route == StandRoute.Action
            ? unit.Budget.WithActionSpent()
            : unit.Budget with { MovementUsed = checked(unit.Budget.MovementUsed + (int)Turns.StandCost(rules, state, unit.Id)) };
        var next = state with { Units = state.Units.SetItem(index, unit with { Budget = budget }) };
        return new StepResult(next, [new UnitStood(unit.Id, route)], CommandError.None);
    }

    /// <summary>
    /// A stand's checks, in order (M1-13b plan call 4): the unit (<see cref="CommandError.UnknownUnit"/>); in combat, the
    /// turn (<see cref="CommandError.NotYourTurn"/>, as <see cref="CheckMove"/> decides it); a held Prone
    /// (<see cref="CommandError.NotProne"/>); a held <c>noOwnMovement</c> flag (<see cref="CommandError.MovementDenied"/>);
    /// then, in combat, the route: <see cref="StandRoute.Movement"/> when the movement left covers the stand cost
    /// (<see cref="Turns.StandCost"/>), otherwise <see cref="StandRoute.Action"/>, refused
    /// <see cref="CommandError.ActionDenied"/> while a held condition denies the action and
    /// <see cref="CommandError.NoActionLeft"/> once it is spent. Out of combat the route is always
    /// <see cref="StandRoute.Movement"/>, at no cost, and the budget is not read.
    /// </summary>
    private static (CommandError Error, StandRoute Route) CheckStand(RulesContext rules, GameState state, StandCommand stand)
    {
        int index = IndexOfUnit(state, stand.Unit);
        if (index < 0)
        {
            return (CommandError.UnknownUnit, default);
        }

        var unit = state.Units[index];
        var combat = state.Combat;
        if (combat is not null && !combat.HoldsTurn(unit.Id))
        {
            return (CommandError.NotYourTurn, default);
        }

        if (!CoreConditions.HoldsProne(state, unit.Id))
        {
            return (CommandError.NotProne, default);
        }

        if (CoreConditions.HasFlag(rules, state, unit.Id, CoreConditions.NoOwnMovementFlag))
        {
            return (CommandError.MovementDenied, default);
        }

        if (combat is null || Turns.MovementLeft(rules, state, unit.Id) >= Turns.StandCost(rules, state, unit.Id))
        {
            return (CommandError.None, StandRoute.Movement);
        }

        // The stand gap (D-18): the action pays, as an action-costing use would.
        if (AbilityUse.Denied(rules, state, unit.Id, CostKind.Action, unit.Budget) is { } denied)
        {
            return (denied, default);
        }

        return unit.Budget.ActionsUsed >= Turns.ActionsPerTurn(rules, state, unit.Id)
            ? (CommandError.NoActionLeft, default)
            : (CommandError.None, StandRoute.Action);
    }

    /// <summary>
    /// An Escape (M1-14a plan call 7; CO 18.4): <see cref="CheckEscape"/>, then the action is paid
    /// (<see cref="TurnBudget.WithActionSpent"/>, which closes an open Attack action; M1-16b-2 ruling 5) and the unit's <see cref="EscapeCommand.Skill"/> is contested against
    /// 10 + the holder's Fortitude through the shared skill contest (<see cref="Contests.SkillVsUnit"/>, which draws on
    /// the combat stream), raising <see cref="SkillContested"/> of scope <see cref="SkillScope.Target"/> against the
    /// holder. On a success it raises <see cref="GrappleEscaped"/>, whose <c>grappleEscaped</c> rule event ends Grappled
    /// through its trigger term (<see cref="ConditionEndReason.Triggered"/>; Grappling follows through its link), then,
    /// if the unit is Prone, <see cref="UnitStood"/> with <see cref="StandRoute.Free"/> (Prone's trigger term ends it).
    /// <see cref="Apply(GameState, Command, RulesContext)"/> dispatches them. The <c>escape</c> cure is never applied,
    /// and movement used is unchanged, so movement left becomes speed + granted − used once the speed returns (RR10 2.1
    /// item 3).
    /// </summary>
    private static StepResult ApplyEscape(GameState state, EscapeCommand escape, RulesContext rules)
    {
        var (error, grappler) = CheckEscape(rules, state, escape);
        if (error != CommandError.None)
        {
            return Reject(state, error);
        }

        int index = IndexOfUnit(state, escape.Unit);
        var unit = state.Units[index];
        var paid = state with
        {
            Units = state.Units.SetItem(index, unit with { Budget = unit.Budget.WithActionSpent() }),
        };
        var (result, next) = Contests.SkillVsUnit(rules, paid, unit.Id, escape.Skill, grappler, Defence.Fortitude);
        var events = ImmutableArray.CreateBuilder<GameEvent>();
        events.Add(new SkillContested(
            unit.Id, grappler, SkillScope.Target, escape.Skill, Defence.Fortitude, result.Roll.Kept, result.Total, result.Target,
            result.Roll.Mode, result.Success));
        if (result.Success)
        {
            events.Add(new GrappleEscaped(unit.Id, grappler));
            if (CoreConditions.HoldsProne(next, unit.Id))
            {
                events.Add(new UnitStood(unit.Id, StandRoute.Free));
            }
        }

        return new StepResult(next, events.ToImmutable(), CommandError.None);
    }

    /// <summary>
    /// An Escape's checks, in order (M1-14a plan call 7): the unit (<see cref="CommandError.UnknownUnit"/>); a fight
    /// (<see cref="CommandError.NotInCombat"/>: Grappled is <c>combatOnly</c>); the turn
    /// (<see cref="CommandError.NotYourTurn"/>); the skill, Athletics or Acrobatics (<see cref="CommandError.InvalidOption"/>);
    /// a held Grappled whose source is a unit in the state, the holder it returns (<see cref="CommandError.NotGrappled"/>);
    /// a held condition that denies the action (<see cref="CommandError.ActionDenied"/>); and the action
    /// (<see cref="CommandError.NoActionLeft"/>).
    /// </summary>
    private static (CommandError Error, UnitId Grappler) CheckEscape(RulesContext rules, GameState state, EscapeCommand escape)
    {
        int index = IndexOfUnit(state, escape.Unit);
        if (index < 0)
        {
            return (CommandError.UnknownUnit, default);
        }

        var unit = state.Units[index];
        if (state.Combat is not { } combat)
        {
            return (CommandError.NotInCombat, default);
        }

        if (!combat.HoldsTurn(unit.Id))
        {
            return (CommandError.NotYourTurn, default);
        }

        if (escape.Skill is not (Skill.Athletics or Skill.Acrobatics))
        {
            return (CommandError.InvalidOption, default);
        }

        if (CoreConditions.Grappler(state, unit.Id) is not { } grappler)
        {
            return (CommandError.NotGrappled, default);
        }

        if (AbilityUse.Denied(rules, state, unit.Id, CostKind.Action, unit.Budget) is { } denied)
        {
            return (denied, default);
        }

        return unit.Budget.ActionsUsed >= Turns.ActionsPerTurn(rules, state, unit.Id)
            ? (CommandError.NoActionLeft, default)
            : (CommandError.None, grappler);
    }

    /// <summary>
    /// A Release (M1-14a plan call 7; CO 18.4: "Release is free."): <see cref="CheckRelease"/>, then the Grappled the
    /// unit holds another in (<see cref="CoreConditions.GrappledBy"/>) ends with <see cref="ConditionEndReason.Ended"/>;
    /// Grappling follows through its link. No budget, tick or draw is spent.
    /// </summary>
    private static StepResult ApplyRelease(GameState state, ReleaseCommand release, RulesContext rules)
    {
        var (error, seq) = CheckRelease(state, release);
        if (error != CommandError.None)
        {
            return Reject(state, error);
        }

        var (events, next) = CoreConditions.End(rules, state, seq, ConditionEndReason.Ended);
        return new StepResult(next, events, CommandError.None);
    }

    /// <summary>
    /// A Release's checks, in order (M1-14a plan call 7): the unit (<see cref="CommandError.UnknownUnit"/>); a fight
    /// (<see cref="CommandError.NotInCombat"/>); the turn (<see cref="CommandError.NotYourTurn"/>); and a Grappled whose
    /// source is the unit and whose holder is in the state, the seq it returns (<see cref="CommandError.NotGrappling"/>).
    /// </summary>
    private static (CommandError Error, long Seq) CheckRelease(GameState state, ReleaseCommand release)
    {
        int index = IndexOfUnit(state, release.Unit);
        if (index < 0)
        {
            return (CommandError.UnknownUnit, default);
        }

        if (state.Combat is not { } combat)
        {
            return (CommandError.NotInCombat, default);
        }

        if (!combat.HoldsTurn(release.Unit))
        {
            return (CommandError.NotYourTurn, default);
        }

        return CoreConditions.GrappledBy(state, release.Unit) is { } held && state.FindUnit(held.Holder) is not null
            ? (CommandError.None, held.Seq)
            : (CommandError.NotGrappling, default);
    }

    // A shrine at `source` offers `unit` its boons: three draws on the shrine stream, and the decision pending.
    private static (PendingDecision Decision, GameState Next) RequestShrine(GameState s, UnitId unit, GridPos source)
    {
        var (options, shrine) = DrawBoons(s.Rng.Shrine);
        var decision = new PendingDecision(new DecisionId(s.NextDecisionId), unit, DecisionKind.ShrineBoon, options, source);
        return (decision, s with
        {
            Rng = s.Rng with { Shrine = shrine },
            Pending = decision,
            NextDecisionId = checked(s.NextDecisionId + 1),
        });
    }

    // AB 6.8, at the start of each tick, as its turn-start item 1 (M1-12a plan call 13): every unit's turn budget becomes
    // fresh (the camp flag included) and every turn pool refills.
    internal static GameState TickResets(RulesContext rules, GameState s) =>
        Pools.RefillAll(rules, Turns.FreshBudgets(s), RefillTag.Turn);

    /// <summary>
    /// Ends the current unit's turn (M1-10 plan call 9): refused out of combat, for an unknown unit, and out of turn
    /// (a vacated turn and a fight held before round 1 included); otherwise <see cref="Turns.EndTurn"/>, whose events
    /// <see cref="Apply(GameState, Command, RulesContext)"/> dispatches before the settle loop starts the next turn
    /// (M1-12a plan call 10).
    /// </summary>
    private static StepResult ApplyEndTurn(GameState state, EndTurnCommand end, RulesContext rules)
    {
        var combat = state.Combat;
        if (combat is null)
        {
            return Reject(state, CommandError.NotInCombat);
        }

        if (IndexOfUnit(state, end.Unit) < 0)
        {
            return Reject(state, CommandError.UnknownUnit);
        }

        if (!combat.HoldsTurn(end.Unit))
        {
            return Reject(state, CommandError.NotYourTurn);
        }

        // The turn ends here; Apply dispatches its events, then the settle loop ends a won fight or starts the next turn
        // (M1-12a plan call 10).
        var (events, next) = Turns.EndTurn(rules, state);
        return new StepResult(next, events, CommandError.None);
    }

    /// <summary>
    /// Whether <paramref name="u"/> may step one square in direction <paramref name="d"/> from
    /// where it stands: <see cref="CommandError.None"/> if so, otherwise the reason it may not.
    /// Shared by <see cref="MoveCommand"/> and the path query so both obey the same rules.
    /// </summary>
    internal static CommandError CheckStep(GameState s, Unit u, Direction d)
    {
        var from = u.Pos;
        var to = from.Step(d);

        if (!s.Map.InBounds(to))
        {
            return CommandError.OutOfBounds;
        }

        if (!s.Map.IsWalkable(to))
        {
            return CommandError.Blocked;
        }

        // No corner cutting: a diagonal step needs both squares it passes between to be open.
        if (d.IsDiagonal()
            && (!s.Map.IsWalkable(new GridPos(to.X, from.Y))
                || !s.Map.IsWalkable(new GridPos(from.X, to.Y))))
        {
            return CommandError.CornerCut;
        }

        if (s.UnitAt(to) is not null)
        {
            return CommandError.Occupied;
        }

        return CommandError.None;
    }

    private static StepResult ApplyAnswer(GameState state, AnswerDecisionCommand answer, RulesContext rules)
    {
        var pending = state.Pending;
        if (pending is null)
        {
            return Reject(state, CommandError.NoDecisionPending);
        }

        if (answer.Decision != pending.Id)
        {
            return Reject(state, CommandError.WrongDecision);
        }

        if (answer.OptionIndex < 0 || answer.OptionIndex >= pending.Options.Length)
        {
            return Reject(state, CommandError.InvalidOption);
        }

        int index = IndexOfUnit(state, pending.Unit);
        if (index < 0)
        {
            return Reject(state, CommandError.UnknownUnit);
        }

        return pending.Kind switch
        {
            DecisionKind.ShrineBoon => ResolveShrineBoon(state, pending, index, answer.OptionIndex),
            DecisionKind.Reaction => ResolveReaction(state, pending, answer.OptionIndex, rules),
            DecisionKind.OnHit => ResolveOnHit(state, pending, answer.OptionIndex, rules),
            DecisionKind.OnHitTalent => ResolveOnHitTalent(state, pending, answer.OptionIndex, rules),
            DecisionKind.LevelUp => ResolveLevelUp(state, pending, answer.OptionIndex, rules),
            _ => throw new NotSupportedException($"Unsupported decision kind {pending.Kind}."),
        };
    }

    /// <summary>
    /// Answers a level-up (M1-21f; <see cref="LevelUps.Resolve"/>). The settle loop then asks about the next level, if the
    /// experience gives one more.
    /// </summary>
    private static StepResult ResolveLevelUp(GameState state, PendingDecision pending, int optionIndex, RulesContext rules)
    {
        var (events, next) = LevelUps.Resolve(rules, state, pending, optionIndex);
        return new StepResult(next, events, CommandError.None);
    }

    /// <summary>
    /// Answers an "ask me" reaction (M1-11 plan call 12): <see cref="DecisionResolved"/> with the chosen option, then the
    /// suspended use continues (<see cref="Resolution.Continue"/>): take fires the reaction, decline walks on to the next
    /// candidate, which may ask again. Nothing is drawn before the window closes and no tick passes; the caller then
    /// dispatches the events and runs the settle loop, which starts round 1 for a suspended opener. A suspended step
    /// (<see cref="GameState.Moving"/>) is taken up by <see cref="ResolveMoveReaction"/> instead (M1-14b plan call 7), in
    /// either phase (M1-16d-2).
    /// </summary>
    private static StepResult ResolveReaction(GameState state, PendingDecision pending, int optionIndex, RulesContext rules)
    {
        int option = pending.Options[optionIndex];
        if (state.Moving is { } frame)
        {
            return ResolveMoveReaction(state, frame, pending, option, rules);
        }

        var (events, next) = Resolution.Continue(rules, state, option == Resolution.Take);
        return new StepResult(
            next,
            [new DecisionResolved(pending.Id, pending.Unit, option), .. events],
            CommandError.None);
    }

    /// <summary>
    /// Answers a weapon attack's step-7 <c>onHit</c> choice (M1-16b-2 Task 17; ruling 4; plan call 18):
    /// <see cref="DecisionResolved"/> with the chosen option, then the suspended attack continues
    /// (<see cref="Resolution.ContinueOnHit"/>): take pays the asked ability and lands its effects with the hit, take free (M1-20f) does so
    /// for the user's Momentum, take with Practised Hand (M1-21e) for that feature's turn allowance, decline
    /// asks about the next one or lands the hit alone. A taken ability whose push a talent changes, or adds a Shove to, may
    /// ask once more before the landing (M1-21c, M1-21d; <see cref="ResolveOnHitTalent"/>). Nothing is drawn before the
    /// landing and no tick passes; the caller then dispatches the held events and this command's, and runs the settle loop,
    /// which starts round 1 for an opener.
    /// </summary>
    private static StepResult ResolveOnHit(GameState state, PendingDecision pending, int optionIndex, RulesContext rules)
    {
        int option = pending.Options[optionIndex];
        var (events, next) = Resolution.ContinueOnHit(rules, state, Resolution.PayerOf(option));
        return new StepResult(
            next,
            [new DecisionResolved(pending.Id, pending.Unit, option), .. events],
            CommandError.None);
    }

    /// <summary>
    /// Answers what a talent does with a taken <c>onHit</c> ability's push (VG 7.6): how it moves the target (Pivot, M1-21c), or
    /// whether the target is Shoved before it (Drive Through, M1-21d). <see cref="DecisionResolved"/> with the chosen option,
    /// then the suspended attack lands with that move or that Shove (<see cref="Resolution.ContinueOnTalent"/>). The
    /// ability is already paid for. The caller goes on as after <see cref="ResolveOnHit"/>.
    /// </summary>
    private static StepResult ResolveOnHitTalent(GameState state, PendingDecision pending, int optionIndex, RulesContext rules)
    {
        int option = pending.Options[optionIndex];
        var (events, next) = Resolution.ContinueOnTalent(rules, state, option);
        return new StepResult(
            next,
            [new DecisionResolved(pending.Id, pending.Unit, option), .. events],
            CommandError.None);
    }

    /// <summary>
    /// Answers an "ask me" reaction on a suspended step (<see cref="GameState.Moving"/>). An <see cref="MovePhase.Enter"/>
    /// frame is dispatched on its candidate (M1-16e-4 lead's call 13; Review Focus 1): Kiter's Step
    /// (<c>prop.kiters_step</c>) is answered by <see cref="ResolveMoveKiter"/>, any other (a Receive after the step,
    /// M1-16d-2) by <see cref="ResolveMoveReceive"/>; neither steps the mover again. This is checked first, before any
    /// throw, so a frame saved and loaded in that phase never reaches the rest. The rest answers a
    /// <see cref="MovePhase.Leave"/> frame, an "ask me" opportunity attack (M1-14b plan call 7):
    /// <see cref="DecisionResolved"/> with the chosen option, the decision and the frame cleared, then the walk of the
    /// suspended step goes on. Take resolves the asked attack
    /// (<see cref="Resolution.Opportunity"/>) and walks on to the provokers after the reactor; decline walks on to the
    /// reactor's candidates after the asked one in ordinal order, then the provokers after it (<see cref="Provoke"/>). The
    /// provokers after the reactor are recomputed (<see cref="Queries.Provokers"/>) on the resumed state and filtered to
    /// ids above the reactor's: re-verified, not stored (M1-16d-1 lead's call 1; W 8 asks for a legal attack at that
    /// moment, and in M1 the set can only shrink: Topple is off on reactions, and no ask-me OA ever pauses a Lunging
    /// granted step, whose target's exemption <see cref="Threat.Provokes"/> judges, since the lunger is party and only
    /// party reactors are asked; M1-16e-4 lead's call 18), and <see cref="Provoke"/> re-checks each again when its turn
    /// comes. The step's start square is the mover's square before the answer, and both the walk and
    /// <see cref="Walked"/> read it: an attack that displaces the mover or leaves the step illegal ends the segment (lead's
    /// call 8). The walk may ask again (a new decision and frame, <see cref="DecisionRequested"/> last); when it finishes,
    /// the step is taken as in <see cref="ApplyMove"/> (<see cref="Walked"/>), its enter walk (which may ask again, an
    /// Enter frame) and shrine check included. The caller then dispatches the held events and this command's, and runs the settle loop.
    /// <para>
    /// The Leave frame's rules-dependent part is checked here, as <see cref="Resolution.Continue"/> checks its own, and a
    /// mismatch throws <see cref="InvalidOperationException"/>: the candidate is a <see cref="ReactionTrigger.LeaveZone"/> reaction;
    /// the mover and the reactor are in the state; on the cleared state the reactor still provokes on the step
    /// (<see cref="Threat.Provokes"/>, M1-16d-1 lead's call 1: faction, the drag exclusion, HP, the zone, the mover's
    /// exemption and a legal record); and the step still passes <see cref="CheckMove"/>.
    /// </para>
    /// </summary>
    private static StepResult ResolveMoveReaction(
        GameState state, MoveFrame frame, PendingDecision pending, int option, RulesContext rules)
    {
        if (frame.Phase == MovePhase.Enter)
        {
            return string.Equals(frame.Candidate, PropertyRules.KitersStepId, StringComparison.Ordinal)
                ? ResolveMoveKiter(state, frame, pending, option, rules)
                : ResolveMoveReceive(state, frame, pending, option, rules);
        }

        if (rules.FindAbility(frame.Candidate) is not { Reaction.Trigger: ReactionTrigger.LeaveZone })
        {
            throw new InvalidOperationException($"The asked candidate \"{frame.Candidate}\" is not a leaveZone reaction.");
        }

        var mover = state.FindUnit(frame.Mover)
            ?? throw new InvalidOperationException($"The suspended step's mover {frame.Mover.Value} is not in the state.");
        var reactor = state.FindUnit(frame.Reactor)
            ?? throw new InvalidOperationException($"The asked reactor {frame.Reactor.Value} is not in the state.");
        var start = mover.Pos;
        var move = new MoveCommand(frame.Mover, frame.Dir, frame.Drag);
        var s = state with { Pending = null, Moving = null };

        UnitId? dragged = frame.Drag ? ForcedMovement.Dragged(s, mover.Id)?.Id : null;
        if (!Threat.Provokes(rules, s, mover, reactor, start, start.Step(frame.Dir), dragged))
        {
            throw new InvalidOperationException(
                $"The suspended step's mover {mover.Id.Value} does not provoke reactor {reactor.Id.Value}.");
        }

        var error = CheckMove(rules, s, move);
        if (error != CommandError.None)
        {
            throw new InvalidOperationException(
                $"The suspended step of mover {mover.Id.Value} can no longer be taken: {error}.");
        }

        var events = ImmutableArray.CreateBuilder<GameEvent>();
        events.Add(new DecisionResolved(pending.Id, pending.Unit, option));

        var later = ImmutableArray.CreateBuilder<UnitId>();
        if (option != Resolution.Take)
        {
            later.Add(reactor.Id);
        }

        foreach (var id in Queries.Provokers(rules, s, move.Unit, move.Dir, move.Drag))
        {
            if (id.Value > reactor.Id.Value)
            {
                later.Add(id);
            }
        }

        if (option == Resolution.Take)
        {
            var (attacked, next) = Resolution.Opportunity(rules, s, reactor.Id, frame.Candidate, mover.Id);
            events.AddRange(attacked);
            s = Provoke(rules, next, move, start, later.ToImmutable(), 0, null, events);
        }
        else
        {
            s = Provoke(rules, s, move, start, later.ToImmutable(), 0, frame.Candidate, events);
        }

        return Walked(rules, s, move, start, events);
    }

    /// <summary>
    /// Answers an "ask me" Receive (M1-16d-2 lead's calls 2, 9 and 28; W 8 "Receive on entry"): the
    /// <see cref="MovePhase.Enter"/> half of <see cref="ResolveMoveReaction"/>. The step has been taken and its movement
    /// spent, so this never steps again: it calls neither <see cref="Moved"/>, <see cref="Step"/> nor
    /// <see cref="CheckMove"/>. <see cref="DecisionResolved"/> with the chosen option, the decision and the frame cleared;
    /// take resolves the asked Receive (<see cref="Resolution.Receive"/>), decline spends nothing. Then the enter walk goes
    /// on (<see cref="ReceiveWalk"/>) over the receivers after the reactor: <see cref="Queries.Receivers"/> recomputed on
    /// the cleared state and filtered to ids above the reactor's (re-verified, not stored, lead's call 2), each re-checked
    /// when its turn comes; the walk may ask again (a new decision and Enter frame, <see cref="DecisionRequested"/> last).
    /// Then the Kiter walk (<see cref="KiterWalk"/>, M1-16e-4 lead's call 11) over <see cref="Queries.KiterSteppers"/> read
    /// on the state after the enter walk, which a frame still pending skips. Last, the shrine check on the square entered
    /// (<see cref="ShrineAfter"/>), which a frame still pending, the mover's death or displacement, or the run's end skips. The caller then dispatches the held events and this command's, and
    /// runs the settle loop.
    /// <para>
    /// The frame is re-checked first, and a mismatch throws <see cref="InvalidOperationException"/>, in this order:
    /// <c>verb.receive</c> is a built reaction verb; the mover and the reactor are in the state; the step's start, rebuilt
    /// as <c>start = mover.Pos.Step(frame.Dir.Opposite())</c>, is on the map and walkable (checked before anything reads
    /// it); with <see cref="MoveFrame.Drag"/>, the mover drags a unit (<see cref="ForcedMovement.Dragged"/>) and it stands
    /// on <c>start</c> (it followed into it); and on the cleared state the reactor still Receives the step from
    /// <c>start</c> (<see cref="Threat.Receives"/>: faction, the drag exclusion, HP, entered from outside the zone, the
    /// mover's exemption judged at <c>start</c>, and the offer).
    /// </para>
    /// </summary>
    private static StepResult ResolveMoveReceive(
        GameState state, MoveFrame frame, PendingDecision pending, int option, RulesContext rules)
    {
        if (rules.FindVerb(VerbIds.Receive) is not { IsReaction: true } verb || Waves.IsInert(verb.Wave))
        {
            throw new InvalidOperationException($"\"{VerbIds.Receive}\" is not a built reaction verb.");
        }

        var mover = state.FindUnit(frame.Mover)
            ?? throw new InvalidOperationException($"The suspended step's mover {frame.Mover.Value} is not in the state.");
        var reactor = state.FindUnit(frame.Reactor)
            ?? throw new InvalidOperationException($"The asked reactor {frame.Reactor.Value} is not in the state.");

        var entered = mover.Pos;
        var s = state with { Pending = null, Moving = null };
        var (start, dragged) = EnteredFrom(s, frame, mover);

        if (!Threat.Receives(rules, s, mover, reactor, start, dragged))
        {
            throw new InvalidOperationException(
                $"Reactor {reactor.Id.Value} does not Receive the suspended step of mover {mover.Id.Value}.");
        }

        var events = ImmutableArray.CreateBuilder<GameEvent>();
        events.Add(new DecisionResolved(pending.Id, pending.Unit, option));

        var later = ImmutableArray.CreateBuilder<UnitId>();
        foreach (var id in Queries.Receivers(rules, s, mover.Id, frame.Dir, frame.Drag))
        {
            if (id.Value > reactor.Id.Value)
            {
                later.Add(id);
            }
        }

        if (option == Resolution.Take)
        {
            s = Received(rules, s, reactor.Id, mover.Id, events);
        }

        var move = new MoveCommand(mover.Id, frame.Dir, frame.Drag);
        s = ReceiveWalk(rules, s, move, start, later.ToImmutable(), events);
        s = KiterWalk(rules, s, move, start, Queries.KiterSteppers(rules, s, mover.Id, frame.Dir, frame.Drag), events);
        s = ShrineAfter(s, mover.Id, entered, events);
        return new StepResult(s, events.ToImmutable(), CommandError.None);
    }

    // The start of a suspended Enter frame's step (M1-16d-2 lead's call 28), rebuilt as the mover's square stepped against
    // the frame's direction, and the unit it drags: the start must be on the map and walkable (checked before anything
    // reads it), and with Drag set the mover must drag a unit (ForcedMovement.Dragged) standing on the start (it followed
    // into it). A mismatch throws InvalidOperationException. Shared by the Receive and Kiter's Step answers.
    private static (GridPos Start, UnitId? Dragged) EnteredFrom(GameState s, MoveFrame frame, Unit mover)
    {
        var start = mover.Pos.Step(frame.Dir.Opposite());
        if (!s.Map.IsWalkable(start))
        {
            throw new InvalidOperationException(
                $"The suspended step's start ({start.X}, {start.Y}) is off the map or not walkable.");
        }

        if (!frame.Drag)
        {
            return (start, null);
        }

        var held = ForcedMovement.Dragged(s, mover.Id);
        if (held is null || held.Pos != start)
        {
            throw new InvalidOperationException(
                $"The suspended drag of mover {mover.Id.Value} holds no unit on its start ({start.X}, {start.Y}).");
        }

        return (start, held.Id);
    }

    /// <summary>
    /// Answers an "ask me" Kiter's Step (M1-16e-4 lead's calls 10-13; W 8, W 18.2): the Kiter half of the
    /// <see cref="MovePhase.Enter"/> answer (<see cref="ResolveMoveReaction"/>). The mover's step has been taken and its
    /// movement spent, so this never steps the mover again. <see cref="DecisionResolved"/> with the chosen option, the
    /// decision and the frame cleared; take steps the reactor away (<see cref="KiterStepped"/>), decline spends nothing.
    /// Then the Kiter walk goes on (<see cref="KiterWalk"/>) over the holders after the reactor:
    /// <see cref="Queries.KiterSteppers"/> read on the cleared state and filtered to ids above the reactor's, each
    /// re-checked when its turn comes; the walk may ask again (a new decision and Enter frame,
    /// <see cref="DecisionRequested"/> last). Last, the shrine check on the square entered (<see cref="ShrineAfter"/>), which
    /// a frame still pending or the run's end skips. The caller then dispatches the held events and this command's, and
    /// runs the settle loop.
    /// <para>
    /// The frame is re-checked first, and a mismatch throws <see cref="InvalidOperationException"/>, in this order (the
    /// load checked only its structure, Critic B1): <c>prop.kiters_step</c> is a property with a reaction descriptor; the
    /// mover and the reactor are in the state; the step's start is rebuilt and the drag checked as for a Receive
    /// (<c>EnteredFrom</c>); and on the cleared state the reactor is still offered Kiter's Step on the step from the start
    /// (<see cref="Threat.KiterOffered"/>: the trigger, the holder gates, a payer in its active set and a square).
    /// </para>
    /// </summary>
    private static StepResult ResolveMoveKiter(
        GameState state, MoveFrame frame, PendingDecision pending, int option, RulesContext rules)
    {
        if (rules.FindProperty(PropertyRules.KitersStepId) is not { Reaction: not null })
        {
            throw new InvalidOperationException($"\"{PropertyRules.KitersStepId}\" is not a property with a reaction descriptor.");
        }

        var mover = state.FindUnit(frame.Mover)
            ?? throw new InvalidOperationException($"The suspended step's mover {frame.Mover.Value} is not in the state.");
        var reactor = state.FindUnit(frame.Reactor)
            ?? throw new InvalidOperationException($"The asked reactor {frame.Reactor.Value} is not in the state.");

        var entered = mover.Pos;
        var s = state with { Pending = null, Moving = null };
        var (start, dragged) = EnteredFrom(s, frame, mover);

        if (!Threat.KiterOffered(rules, s, mover, reactor, start, dragged))
        {
            throw new InvalidOperationException(
                $"Reactor {reactor.Id.Value} is not offered Kiter's Step on the suspended step of mover {mover.Id.Value}.");
        }

        var events = ImmutableArray.CreateBuilder<GameEvent>();
        events.Add(new DecisionResolved(pending.Id, pending.Unit, option));

        var later = ImmutableArray.CreateBuilder<UnitId>();
        foreach (var id in Queries.KiterSteppers(rules, s, mover.Id, frame.Dir, frame.Drag))
        {
            if (id.Value > reactor.Id.Value)
            {
                later.Add(id);
            }
        }

        if (option == Resolution.Take)
        {
            s = KiterStepped(rules, s, reactor.Id, mover.Id, events);
        }

        var move = new MoveCommand(mover.Id, frame.Dir, frame.Drag);
        s = KiterWalk(rules, s, move, start, later.ToImmutable(), events);
        s = ShrineAfter(s, mover.Id, entered, events);
        return new StepResult(s, events.ToImmutable(), CommandError.None);
    }

    /// <summary>The unit takes the chosen boon and the shrine it stood on becomes plain floor.</summary>
    private static StepResult ResolveShrineBoon(GameState state, PendingDecision pending, int index, int optionIndex)
    {
        var unit = state.Units[index];
        int boon = pending.Options[optionIndex];
        var next = state with
        {
            Map = state.Map.With(pending.Source, Tile.Floor),
            Units = state.Units.SetItem(index, unit with { Boons = unit.Boons.Add(boon) }),
            Pending = null,
        };
        return new StepResult(
            next,
            ImmutableArray.Create<GameEvent>(
                new DecisionResolved(pending.Id, unit.Id, boon),
                new TileChanged(pending.Source, Tile.Floor)),
            CommandError.None);
    }

    /// <summary>
    /// Draws <see cref="ShrineBoonChoices"/> distinct boon ids from the shrine stream: a partial
    /// Fisher-Yates shuffle of <c>[0, BoonCount)</c> that makes exactly one draw per option, so the
    /// stream advances by the same count under every seed.
    /// </summary>
    private static (ImmutableArray<int> Options, DrawStream Next) DrawBoons(DrawStream shrine)
    {
        var boons = new int[BoonCount];
        for (int i = 0; i < BoonCount; i++)
        {
            boons[i] = i;
        }

        for (int i = 0; i < ShrineBoonChoices; i++)
        {
            (ulong offset, shrine) = shrine.NextBelow(checked((ulong)(BoonCount - i)));
            int j = checked(i + (int)offset);
            (boons[i], boons[j]) = (boons[j], boons[i]);
        }

        return (ImmutableArray.Create(boons, 0, ShrineBoonChoices), shrine);
    }

    private static int IndexOfUnit(GameState state, UnitId id)
    {
        for (int i = 0; i < state.Units.Length; i++)
        {
            if (state.Units[i].Id == id)
            {
                return i;
            }
        }

        return -1;
    }

    private static StepResult Reject(GameState state, CommandError error) =>
        new(state, ImmutableArray<GameEvent>.Empty, error);
}
