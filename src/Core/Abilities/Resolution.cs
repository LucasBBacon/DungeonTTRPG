using System;
using System.Collections.Immutable;
using System.Linq;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;

namespace Dungeon.Core.AbilityModel;

using ConditionApplication = Dungeon.Core.Conditions.ConditionApplication;
using ConditionEntry = Dungeon.Core.Conditions.ConditionEntry;
using ConditionOutcomeKind = Dungeon.Core.Conditions.ConditionOutcomeKind;
using ConditionPolarity = Dungeon.Core.Conditions.ConditionPolarity;
using Conditions = Dungeon.Core.Conditions.Conditions;
using Damage = Dungeon.Core.Damage.Damage;
using DamageEvent = Dungeon.Core.Conditions.DamageEvent;
using DamagePart = Dungeon.Core.Damage.DamagePart;
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// What an ability's <c>heal</c> did (<see cref="Resolution.Heal"/>; M1-21b): the heal's own result, the id of the condition a
/// talent on it ended, or null, whether a talent stood the user up, and every event in order, the heal's and then the
/// talent's. The record compares <see cref="Events"/> by reference; compare it with <c>SequenceEqual</c>.
/// </summary>
internal sealed record AbilityHeal(HealResult Heal, string? Ended, bool Stood, ImmutableArray<GameEvent> Events);

/// <summary>
/// An ability use after validation (AB 14.3; M1-11 plan call 10): the cost is paid, the targets are locked in unit order,
/// and each target resolves in turn. Triggers run only after the use completes, so nothing between two targets but the
/// resolution itself changes the state. A reaction window that reaches an "ask me" candidate suspends the use on a
/// <see cref="DecisionKind.Reaction"/> decision, holding it in <see cref="GameState.Resolution"/>, and
/// <see cref="Continue"/> takes it up again from there (M1-11 plan call 12). A weapon hit whose party user holds a
/// payable <c>onHit</c> ability, on its own turn or as the opener, suspends the same way on a
/// <see cref="DecisionKind.OnHit"/> decision at W 7.5 step 7, and <see cref="ContinueOnHit"/> takes it up (M1-16b-2
/// Task 17; ruling 4; WA-52); an answered ward ask may lead to that second ask. A hit that takes an ability whose push a
/// talent of the user's changes, or adds a Shove to, may suspend once more, on a
/// <see cref="DecisionKind.OnHitTalent"/> decision, and
/// <see cref="ContinueOnTalent"/> takes it up (M1-21c, M1-21d). A suspension changes nothing about when
/// triggers fire (M1-12a plan call 12; review finding C1): the engine holds the suspending command's events that can fire
/// triggers in <see cref="AbilityFrame.Held"/>, dispatches nothing, and the command that completes the use dispatches the
/// held events, then its own, so "ask me" ends where an automatic policy does.
/// </summary>
internal static class Resolution
{
    /// <summary>The option of a <see cref="DecisionKind.Reaction"/> decision that declines the asked reaction.</summary>
    internal const int Decline = 0;

    /// <summary>The option of a <see cref="DecisionKind.Reaction"/> decision that takes the asked reaction.</summary>
    internal const int Take = 1;

    /// <summary>
    /// The option of a <see cref="DecisionKind.OnHit"/> decision that takes the asked Press or Empower free, for the user's
    /// Momentum (M1-20f; VG 6.7). It is listed only where <see cref="MomentumRules.Frees"/> allows it.
    /// </summary>
    internal const int TakeFree = 2;

    /// <summary>
    /// The option of a <see cref="DecisionKind.OnHit"/> decision that takes the asked Empower with Practised Hand (M1-21e; VG
    /// 8.1). It is listed only where <see cref="PractisedHand.Pays"/> allows it.
    /// </summary>
    internal const int TakeWithHand = 3;

    /// <summary>
    /// What takes the asked ability when a <see cref="DecisionKind.OnHit"/> decision is answered with <paramref name="option"/>
    /// (M1-21e): its own cost for <see cref="Take"/>, the user's Momentum for <see cref="TakeFree"/>,
    /// Practised Hand's turn allowance for <see cref="TakeWithHand"/>, and null for <see cref="Decline"/>. Throws
    /// <see cref="InvalidOperationException"/> for any other number.
    /// </summary>
    internal static ChargePayer? PayerOf(int option) => option switch
    {
        Decline => null,
        Take => ChargePayer.Paid,
        TakeFree => ChargePayer.Momentum,
        TakeWithHand => ChargePayer.PractisedHand,
        _ => throw new InvalidOperationException($"An on-hit decision has no option {option}."),
    };

    /// <summary>
    /// Resolves <paramref name="ability"/> used by <paramref name="user"/> on <paramref name="target"/>, which
    /// <see cref="AbilityUse.CheckTarget"/> has accepted on <paramref name="s"/>. Events: <see cref="AbilityUsed"/>;
    /// <see cref="AbilityCostPaid"/> (the cost's bits on the budget, then the pool spend through
    /// <see cref="Pools.Spend"/>); <see cref="TargetsLocked"/> (<see cref="AbilityUse.Affected"/>, in unit order; a save's
    /// DC is the user's <c>abilityDifficulty</c>, captured here); then per target, skipping units removed earlier in the
    /// same use: an attack (the attack-roll reaction window, then <see cref="AttackRolled"/>, and on a hit the damage, a
    /// crit doubling the dice), a weapon attack (M1-16b-2 Task 13, W 7.5; WA-52: <see cref="WeaponAttack.Plan"/> on the
    /// paid state, <see cref="AttackDeclared"/>, the draw, the attack-roll window, <see cref="AttackRolled"/>, and on a hit
    /// the landing of the plan's parts, then <see cref="ExploitApplied"/> when the hit took Exploit and the run goes on;
    /// see <see cref="LandWeapon"/>), a skill contest (no window, then <see cref="SkillContested"/>, and on a success the
    /// landing a hit has, never a crit; M1-14a plan call 3), a save (the own-save window when the user is of another faction from the saver, then
    /// <see cref="SaveRolled"/>, and on a failure the damage; a target holding <c>autoFail.&lt;save&gt;</c> draws nothing,
    /// opens no window and fails, <see cref="SaveAutoFailed"/> in place of <see cref="SaveRolled"/>: M1-13a plan call 5); a fired reaction raises <see cref="ReactionTaken"/>
    /// before the roll's event (<see cref="Reactions.Window"/>); or with no <c>resolve</c> the user's heal
    /// and what its talents add to it (<see cref="Heal"/>; M1-20b plan call 12; M1-21b) or the damage alone; the damage is
    /// <see cref="DamageRolled"/> then <see cref="Harm.Deal"/>'s events; on a target that still stands the ability's forced
    /// movement follows, from the user's square then (<see cref="ForcedMovement.Resolve"/>: <see cref="UnitMoved"/> per
    /// square, the separation check, <see cref="ForcedMoved"/>, and on a collision <see cref="Collided"/> and its damage;
    /// M1-13b plan call 8; never on a passed save), and the ability's effects follow on a target
    /// that still stands, from the user: a plain effect is applied (<see cref="EffectApplied"/>), and a condition goes
    /// through the CO 9.2 pipeline (<see cref="Conditions.Apply"/>, M1-12b plan call 9) with one damage event per use and
    /// target, recording the save DC for a save and the user's <c>abilityDifficulty</c> otherwise (plan call 8); the
    /// effects stop when the run ends or the target is gone. A passed save sends each condition through the pipeline
    /// with its contest lost (<see cref="ConditionResisted"/>, <c>SavePassed</c> unless the blocks stop it first); a miss
    /// applies and emits nothing. Last, <see cref="AbilityResolved"/>. When the run
    /// ends, resolution stops at once: <see cref="RunEnded"/> is the last event and there is no
    /// <see cref="AbilityResolved"/>. If the user itself is removed, the remaining targets are skipped and
    /// <see cref="AbilityResolved"/> still closes the use.
    /// <para>
    /// When a window reaches an "ask me" candidate (plan call 12), the use suspends with the d20 drawn: the state holds
    /// the <see cref="AbilityFrame"/> and a <see cref="DecisionKind.Reaction"/> decision for the reactor (options
    /// <c>[0 = decline, 1 = take]</c>, source the reactor's square), <see cref="DecisionRequested"/> is the last event, and
    /// the target's roll event and everything after it wait for <see cref="Continue"/>. A weapon hit may suspend at step 7
    /// instead, after <see cref="AttackRolled"/>, on a <see cref="DecisionKind.OnHit"/> decision for the user (options
    /// <c>0 = decline</c>, then those of <c>1 = take</c>, <c>2 = take free</c>, M1-20f, and <c>3 = take with Practised Hand</c>,
    /// M1-21e, that can pay; source the user's square); its damage and everything after it wait for
    /// <see cref="ContinueOnHit"/>, or, when the ability taken there asks about a
    /// talent (<see cref="DecisionKind.OnHitTalent"/>, M1-21c), for <see cref="ContinueOnTalent"/>.
    /// </para>
    /// <para>
    /// For an <paramref name="opener"/> (plan calls 6 and 8; M1-10 rulings record 5, step 8), <paramref name="s"/> is the
    /// fight held before round 1, and once the cost is paid the user is marked (<see cref="Turns.MarkOpener"/>) with what
    /// was paid: <see cref="OpenerCharge.Charged"/> is the cost's own bits, and <see cref="OpenerCharge.TurnPools"/> the
    /// spend if its pool is a <see cref="RefillTag.Turn"/> pool. The mark adds no event. An Attack action the opener
    /// opened is closed first (<see cref="CloseAttack"/>; M1-16b-2 lead's call 15): the opener spends the whole action.
    /// </para>
    /// <para>
    /// <paramref name="declineVerb"/> is the use's verb opt-out (M1-16c-2 lead's call 6), which <see cref="AbilityUse.CheckTarget"/>
    /// has accepted: each target's plan drops an optional verb (<see cref="WeaponAttack.Plan"/>), and a suspended frame
    /// carries it (<see cref="AbilityFrame.DeclineVerb"/>) to the resume.
    /// </para>
    /// <para>
    /// <paramref name="cure"/> is the condition a talent on the user's heal is to end (M1-21b; VG 7.6), which
    /// <see cref="AbilityUse.CheckTarget"/> has accepted (it is <see cref="CommandError.InvalidOption"/> where no talent of
    /// the user ends it on this heal, or the user does not hold it). If the heal itself ends it first, the talent ends
    /// nothing else. Null leaves the choice to the talent's record (<see cref="HealRider.Apply"/>).
    /// </para>
    /// </summary>
    public static (ImmutableArray<GameEvent> Events, GameState Next) Use(
        RulesContext rules, GameState s, UnitId user, AbilityDefinition ability, AbilityTarget target, bool opener = false,
        AttackMode? mode = null, bool declineVerb = false, string? cure = null)
    {
        // M1-16b-2 plan call 3: a null mode on a weapon attack is the melee input, normalised once here.
        if (ability.WeaponAttack)
        {
            mode ??= AttackMode.Melee;
        }

        var before = s;
        var events = ImmutableArray.CreateBuilder<GameEvent>();
        events.Add(new AbilityUsed(user, ability.Id));

        // W 9.3, plan call 12: a Loading weapon's launcher shot records its instance on the budget.
        int? weapon = ability.WeaponAttack ? WeaponAttack.LoadingInstance(rules, s, user, ability, mode!.Value) : null;

        // M1-17f-1 lead's calls 4 and 6: a gear grant the user does not hold is paid from its item's pool, read before Pay.
        int? grantor = s.FindUnit(user)!.Abilities.Contains(ability.Id, StringComparer.Ordinal)
            ? null
            : ItemPools.GearGrantor(rules, s, user, ability.Id);
        var (charged, pools, paid) = Pay(rules, s, user, ability, weapon);
        events.Add(new AbilityCostPaid(user, ability.Id, charged, pools));
        if (grantor is { } instance)
        {
            paid = SpendGearGrant(rules, paid, user, ability.Id, instance, events);
        }

        s = opener ? Turns.MarkOpener(CloseAttack(paid, user), user, new OpenerCharge(charged, TurnPools(rules, pools))) : paid;

        var locked = AbilityUse.Affected(rules, s, user, ability, target).Units;
        long difficulty = Difficulty(rules, s, user, ability);
        events.Add(new TargetsLocked(user, locked));

        s = Targets(
            rules, s,
            new InFlight(user, ability, target, locked, difficulty, Harmful: false, Mode: mode, DeclineVerb: declineVerb, Cure: cure), 0,
            events, before, []);
        return (events.ToImmutable(), s);
    }

    /// <summary>
    /// Answers the pending <see cref="DecisionKind.Reaction"/> decision and takes up the suspended use in
    /// <see cref="GameState.Resolution"/> (plan call 12). The decision and the frame are cleared. Taking fires the asked
    /// candidate (<see cref="Reactions.Take(RulesContext, GameState, UnitId, string, ReactionTrigger, ContestSetup)"/>,
    /// then <see cref="ReactionTaken"/>); declining walks on to the candidates after it in the window's tiers
    /// (<see cref="Reactions.Window"/>: the resume cursor is derived from the asked candidate's pool, M1-17e Task 1),
    /// which may fire one automatically or ask again (a new decision and frame, and <see cref="DecisionRequested"/>
    /// last). Nothing is drawn before the window closes: the roll is the frame's. Then the target's roll event, its
    /// damage and effects, the remaining targets and <see cref="AbilityResolved"/> follow as in <see cref="Use"/>. The
    /// caller raises <see cref="DecisionResolved"/> first.
    /// <para>
    /// Loading checks the frame's structure only. The rules-dependent part is checked here, and a mismatch throws
    /// <see cref="InvalidOperationException"/>: the ability and the candidate are known, the candidate is a reaction with
    /// the frame's trigger, the trigger is the ability's window (an attack's or a save's; a weapon attack's is the attack
    /// roll's), a save difficulty is held exactly for a save, and an attack mode exactly for a weapon attack.
    /// </para>
    /// <para>
    /// An asked Parry (M1-16d-1 lead's calls 2 and 22: the candidate <c>"verb.parry"</c>, not an ability) is accepted only
    /// on a weapon attack's frame (an attack mode held) of an attack roll, while the reactor still has a usable Parry
    /// weapon (<see cref="WeaponAttack.GuardVerb"/>), or <see cref="InvalidOperationException"/> for either answer.
    /// Taking it is the Parry take
    /// (<see cref="Reactions.Take(RulesContext, GameState, UnitId, string, ReactionTrigger, ContestSetup)"/>: +2 to the
    /// target, the reaction spent) and raises <see cref="ReactionTaken"/> with <c>"verb.parry"</c>; declining walks the
    /// reactor's tier-1 ability wards from their start, then the later tiers (Parry is never offered again in the same
    /// window), which may fire one or ask again.
    /// </para>
    /// <para>
    /// A weapon attack (M1-16b-2 Task 15; plan calls 17 and 21) resumes in <c>DecideWeapon</c>: the plan is built again
    /// on the state after the window, pinned to the frame's roll ability, and must use the frame's weapon instance and roll
    /// mode, or <see cref="InvalidOperationException"/>. <see cref="AttackDeclared"/> is not raised again. Its hit may
    /// suspend again at step 7 on a <see cref="DecisionKind.OnHit"/> decision (M1-16b-2 Task 17; Review Focus 3): the
    /// continuation then stops there, with <see cref="DecisionRequested"/> last and the frame's Harmful bit written, and
    /// <see cref="ContinueOnHit"/> goes on.
    /// </para>
    /// <para>
    /// A Cleave's second attack (M1-16c-2 Task 11; lead's call 7) suspended on its own window: the frame names its second
    /// target (<see cref="AbilityFrame.Secondary"/>), which is the reactor, while <c>Locked[Index]</c> stays the primary,
    /// dead or standing. It resumes in <c>DecideCleave</c>: the Cleave plan is built again against the second target and
    /// checked as a weapon attack's is, and the roll lands; on the user's own turn its hit may first ask its own step 7
    /// (M1-20d), and <see cref="ContinueOnHit"/> goes on from there. While the run goes on, the attack's
    /// <see cref="VerbFired"/> and then the primary's <see cref="ExploitApplied"/> (<see cref="AbilityFrame.PrimaryExploit"/>
    /// dice) close step 15 before the remaining targets.
    /// </para>
    /// </summary>
    public static (ImmutableArray<GameEvent> Events, GameState Next) Continue(RulesContext rules, GameState s, bool take)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        var frame = s.Resolution ?? throw new InvalidOperationException("No ability use is suspended.");
        if (s.Pending is not { Kind: DecisionKind.Reaction })
        {
            throw new InvalidOperationException("A suspended ability use needs a pending reaction decision.");
        }

        var ability = rules.FindAbility(frame.AbilityId)
            ?? throw new InvalidOperationException($"The suspended ability \"{frame.AbilityId}\" is not in the rules.");
        var window = ability.Resolve switch
        {
            AttackResolve => ReactionTrigger.AttackRoll,
            SaveResolve => ReactionTrigger.OwnSave,
            _ when ability.WeaponAttack => ReactionTrigger.AttackRoll,
            _ => throw new InvalidOperationException($"The suspended ability \"{ability.Id}\" rolls nothing; it has no reaction window."),
        };
        if (frame.Window != window)
        {
            throw new InvalidOperationException($"The suspended ability \"{ability.Id}\" opens a {window} window, not {frame.Window}.");
        }

        if ((ability.Resolve is SaveResolve) != frame.SaveDifficulty.HasValue)
        {
            throw new InvalidOperationException($"The suspended ability \"{ability.Id}\" holds a save difficulty exactly when it is a save.");
        }

        if (ability.WeaponAttack != frame.Mode.HasValue)
        {
            throw new InvalidOperationException($"The suspended ability \"{ability.Id}\" holds an attack mode exactly when it is a weapon attack.");
        }

        // M1-16c-2 lead's call 7: a Cleave follow-up's reactor is its second target; Locked[Index] stays the primary.
        var reactor = frame.Secondary ?? frame.Locked[frame.Index];
        if (string.Equals(frame.Candidate, VerbIds.Parry, StringComparison.Ordinal))
        {
            // M1-16d-1 lead's call 2 (Review Focus 6): Parry is asked only on a weapon attack's roll, and only while the
            // reactor still has a usable Parry weapon.
            if (frame.Window != ReactionTrigger.AttackRoll || frame.Mode is null || s.FindUnit(reactor) is null
                || WeaponAttack.GuardVerb(rules, s, reactor, VerbIds.Parry) is null)
            {
                throw new InvalidOperationException(
                    $"The asked candidate \"{frame.Candidate}\" needs a weapon attack roll and a usable Parry weapon on unit {reactor.Value}.");
            }
        }
        else if (rules.FindAbility(frame.Candidate) is not { Reaction: { } spec } || spec.Trigger != frame.Window)
        {
            throw new InvalidOperationException($"The asked candidate \"{frame.Candidate}\" is not a {frame.Window} reaction.");
        }

        // The Hidden end (M1-13a plan call 9) judges the use on what is reachable of it: the frame's Harmful bit (harm
        // before the suspension, M1-13b plan call 10), the frame's held events (the dispatchable ones the suspending
        // command(s) raised) and this command's; factions on the state as resumed.
        var before = s;
        var prior = frame.Held.IsDefault ? ImmutableArray<GameEvent>.Empty : frame.Held;
        var events = ImmutableArray.CreateBuilder<GameEvent>();
        var setup = frame.Setup;
        s = s with { Pending = null, Resolution = null };

        var use = new InFlight(
            frame.User, ability, frame.Target, frame.Locked, frame.SaveDifficulty ?? 0, frame.Harmful, frame.Mode, frame.AttackAbility,
            frame.DeclineVerb);

        // M1-16e-2 lead's call 6 and M1-17e lead's call 5 (Review Focus 1): what fired in the window and who fired it,
        // passed to Struck and CleaveStruck. A taken "ask me" candidate is the frame's, its reactor the asked one; the
        // window branch reads what fired. The resumed window never walks Parry again (Melee false), and a reaction attack
        // never suspends (ReactionAttack false). M1-17e lead's call 18 (critic S5; Review Focus 2): on a decline, a weapon
        // attack is planned again before the window (against the primary; Replan plans a Cleave against the frame's
        // second target), so the resumed window reads its Pry and skips tier 2 as the first walk did; a non-weapon frame
        // has no AC input. The take branch does not replan before the take. M1-17f-2 lead's call 13: the resumed window
        // carries the replanned WindowShut; a gear-shut window never asks, so a suspended frame's replan always gives
        // false here (an Advantage -> Normal gear plan keeps its window open, OQ2 (b)), and nothing throws on it.
        WindowFired fired;
        if (take)
        {
            (setup, s) = Reactions.Take(rules, s, reactor, frame.Candidate, frame.Window!.Value, setup);
            events.Add(new ReactionTaken(reactor, frame.Candidate));
            fired = new WindowFired(frame.Candidate, reactor);
        }
        else
        {
            AttackPlan? replanned = ability.WeaponAttack
                ? Replan(
                    rules, s, use, frame.Locked[frame.Index], frame,
                    frame.Secondary is not null ? AttackRole.Cleave : DeclaredRole(use), frame.Setup)
                : null;
            (fired, var ask, var next, var after) = Reactions.Window(
                rules, s, reactor, frame.Window!.Value, setup, frame.Roll,
                new WindowAttack(frame.User, false, false, replanned?.Ac ?? default, replanned?.WindowShut ?? false),
                frame.Candidate);
            if (ask is not null)
            {
                s = Suspend(s, frame with { Candidate = ask }, events, DecisionKind.Reaction, reactor);
                return (events.ToImmutable(), s);
            }

            if (fired is { Id: { } id, By: { } by })
            {
                events.Add(new ReactionTaken(by, id));
            }

            (setup, s) = (next, after);
        }

        s = !ability.WeaponAttack ? Decide(rules, s, use, reactor, setup, frame.Roll, events)
            : frame.Secondary is not null ? DecideCleave(rules, s, use, frame, setup, fired, events)
            : DecideWeapon(rules, s, use, reactor, frame, setup, fired, events);
        if (s.Resolution is { } again && s.Ended is null)
        {
            // M1-16b-2 Task 17 (Review Focus 3): the weapon attack suspended again at step 7. It stops here, as Targets
            // stops, with the frame's Harmful bit written from the use so far; the answer to the new decision goes on.
            return (events.ToImmutable(), s with { Resolution = again with { Harmful = use.Harmful || IsHarmful(rules, before, use.User, [.. prior, .. events]) } });
        }

        if (s.Ended is null)
        {
            s = Targets(rules, s, use, frame.Index + 1, events, before, prior);
        }

        return (events.ToImmutable(), s);
    }

    /// <summary>
    /// Answers the pending <see cref="DecisionKind.OnHit"/> decision (M1-16b-2 Task 17; ruling 4, W 7.5 step 7; WA-33;
    /// plan call 18) and takes up the weapon attack suspended in <see cref="GameState.Resolution"/> after its hit. The
    /// decision and the frame are cleared, and the plan is built again on the state as it stands, as
    /// <see cref="Continue"/> builds it. <paramref name="payer"/> is what takes the candidate, or null to decline it
    /// (<see cref="PayerOf"/>; M1-21e). <see cref="ChargePayer.Paid"/> pays its own cost (<see cref="Pay"/>: no
    /// budget bits, then its pool spend) and raises <see cref="AbilityCostPaid"/> with the default charge and no second
    /// <see cref="AbilityUsed"/>; for an opener before round 1, a <see cref="RefillTag.Turn"/> pool spend is merged into
    /// <see cref="OpenerCharge.TurnPools"/> (sorted by pool id, counts summed); a candidate the frame's weapon grants
    /// (M1-16e-3) is paid by the item too (<see cref="PayCharge"/>, <see cref="ItemChargeSpent"/>).
    /// <see cref="ChargePayer.Momentum"/> (M1-20f) pays with the user's Momentum instead (<see cref="MomentumRules.CashIn"/>; no
    /// <see cref="AbilityCostPaid"/>), and the hit gives none. <see cref="ChargePayer.PractisedHand"/> (M1-21e) pays with the
    /// feature's turn allowance (<see cref="PractisedHand.Spend"/>; no <see cref="AbilityCostPaid"/>): the hit gives no Momentum
    /// and leaves the one that is held. When a talent of the user's changes how the taken
    /// candidate moves the target (M1-21c; <see cref="PushChoice"/>) or Shoves the target before the push (M1-21d;
    /// <see cref="FreeShove"/>), and there is more than the push alone to choose from, the attack suspends again, paid for,
    /// on a <see cref="DecisionKind.OnHitTalent"/> decision, and <see cref="ContinueOnTalent"/> goes on. Else the hit lands
    /// (<see cref="LandWeapon"/>) with the candidate as its charge: its damage joins step 8, paid for before the roll (W 7.5
    /// step 7), its forced parts join step 10, and its save or its
    /// effects come after the weapon's own effects (step 11). Declining asks about
    /// the next offered <c>onHit</c> ability after the candidate in the walk (<see cref="NextOnHit"/>; a new decision and frame,
    /// <see cref="DecisionRequested"/> last), or else lands the hit with nothing more: at most one is taken per hit (plan
    /// call 18). Nothing is drawn before the landing. A frame that names an <see cref="AbilityFrame.Secondary"/> is a Cleave's
    /// hit on that unit (M1-20d): the plan is the Cleave's, the candidate one the user holds, and the Cleave lands
    /// (<see cref="CleaveLanded"/>) and closes step 15 (<see cref="CleaveClosed"/>). Then the remaining targets and
    /// <see cref="AbilityResolved"/> follow as in <see cref="Use"/>. The caller raises <see cref="DecisionResolved"/> first.
    /// <para>
    /// The rules-dependent part of the frame is checked here, and a mismatch throws <see cref="InvalidOperationException"/>:
    /// the ability is a weapon attack with an attack mode, the candidate's cost is <c>onHit</c>, the plan uses the
    /// frame's weapon instance, roll mode and roll ability, and the user holds the candidate or the frame's weapon grants
    /// it on this plan (<see cref="ItemPools.Grants"/>; M1-16e-3 lead's call 20). A frame that names a second target belongs to
    /// a user that has made a Cleave this turn (M1-20d; the key <c>verb.cleave</c>). A take for Momentum is one that
    /// <see cref="MomentumRules.Frees"/> allows (M1-20f), and one with Practised Hand one that
    /// <see cref="PractisedHand.Pays"/> allows (M1-21e).
    /// </para>
    /// </summary>
    internal static (ImmutableArray<GameEvent> Events, GameState Next) ContinueOnHit(
        RulesContext rules, GameState s, ChargePayer? payer)
    {
        var hit = Reopen(rules, s, DecisionKind.OnHit);
        (s, var frame, var target, var plan) = (hit.State, hit.Frame, hit.Target, hit.Plan);
        if (rules.FindAbility(frame.Candidate) is not { Cost.Kind: CostKind.OnHit } onHit)
        {
            throw new InvalidOperationException($"The asked candidate \"{frame.Candidate}\" is not an onHit ability.");
        }

        var user = s.FindUnit(frame.User)!;
        if (!user.Abilities.Contains(frame.Candidate, StringComparer.Ordinal)
            && !ItemPools.Grants(rules, s, frame.Weapon, plan, hit.Role).Contains(frame.Candidate, StringComparer.Ordinal))
        {
            throw new InvalidOperationException(
                $"The asked candidate \"{frame.Candidate}\" is neither held by unit {frame.User.Value} nor granted by its weapon [{frame.Weapon}].");
        }

        var events = ImmutableArray.CreateBuilder<GameEvent>();
        if (payer is not { } pays)
        {
            if (NextOnHit(rules, s, frame.User, target, hit.Attack, plan, hit.Role, frame.Candidate) is { } next)
            {
                s = Suspend(s, frame with { Candidate = next.Id }, events, DecisionKind.OnHit, frame.User, next.Options);
                return (events.ToImmutable(), s);
            }

            return Finish(rules, s, hit, charge: null, payer: null, move: null, shove: null, events);
        }

        if (pays == ChargePayer.Momentum)
        {
            if (!MomentumRules.Frees(rules, s, frame.User, target, plan, onHit))
            {
                throw new InvalidOperationException(
                    $"Unit {frame.User.Value} has no Momentum on unit {target.Value} that takes \"{onHit.Id}\" free.");
            }

            s = MomentumRules.CashIn(s, frame.User, onHit, events);
        }
        else if (pays == ChargePayer.PractisedHand)
        {
            if (!PractisedHand.Pays(rules, s, frame.User, plan, onHit))
            {
                throw new InvalidOperationException(
                    $"Unit {frame.User.Value} has no Practised Hand ready that takes \"{onHit.Id}\" on this hit.");
            }

            s = PractisedHand.Spend(rules, s, frame.User, events);
        }
        else
        {
            (s, var pools) = PayCharge(rules, s, frame.User, onHit, GrantorOf(rules, s, frame.User, onHit.Id, plan, hit.Role), events);
            s = ChargeOpener(rules, s, frame.User, pools);
        }

        // M1-21c, M1-21d (VG 7.6): a talent that changes how the charge moves the target, or Shoves it first, asks which it
        // is, when there is more than the push alone to choose from (TalentAsks). The charge is paid, so the frame says what
        // was taken and what paid for it.
        if (TalentAsks(rules, s, hit, onHit) is (var talent, { Length: > 1 } options))
        {
            var asking = frame with { Candidate = talent.Id, Taken = onHit.Id, Payer = pays };
            s = Suspend(s, asking, events, DecisionKind.OnHitTalent, frame.User, options);
            return (events.ToImmutable(), s);
        }

        return Finish(rules, s, hit, onHit, pays, move: null, shove: null, events);
    }

    /// <summary>
    /// Answers the pending <see cref="DecisionKind.OnHitTalent"/> decision (VG 7.6; Pivot, M1-21c; Drive Through,
    /// M1-21d) with <paramref name="option"/>, one of its options, and takes up the weapon attack that <see cref="ContinueOnHit"/>
    /// suspended once more after its charge (<see cref="AbilityFrame.Taken"/>) was taken. The hit is reopened as there and
    /// lands, a Cleave's too, with that charge and with what the option stands for: a move in the place of the charge's push
    /// (<see cref="PushChoice.MoveOf"/>), or a Shove before it (<see cref="FreeShove.Of"/>).
    /// Nothing is paid for the charge here: <see cref="AbilityFrame.Payer"/> says what paid, and a charge that Momentum
    /// or Practised Hand took gives no Momentum. Practised Hand's allowance was spent at the take (M1-21e). The talent's own
    /// allowance is spent when the Shove is made (<see cref="FreeShove.Make"/>). The caller raises <see cref="DecisionResolved"/> first.
    /// <para>
    /// What a load cannot check without the rules is checked here, and a mismatch throws
    /// <see cref="InvalidOperationException"/>: the taken ability's cost is <c>onHit</c>, it is an Empower where
    /// Practised Hand took it (M1-21e), the frame's candidate is the talent that asks about it (<c>TalentAsks</c>), and the
    /// decision's options are those the hit has now
    /// (<see cref="PushChoice.Options"/> or <see cref="FreeShove.Options"/>), <paramref name="option"/> among
    /// them; and what <c>Reopen</c> checks.
    /// </para>
    /// </summary>
    internal static (ImmutableArray<GameEvent> Events, GameState Next) ContinueOnTalent(RulesContext rules, GameState s, int option)
    {
        var hit = Reopen(rules, s, DecisionKind.OnHitTalent);
        var frame = hit.Frame;
        if (frame.Taken is not { } taken || rules.FindAbility(taken) is not { Cost.Kind: CostKind.OnHit } charge)
        {
            throw new InvalidOperationException($"The taken charge \"{frame.Taken}\" is not an onHit ability.");
        }

        if (frame.Payer == ChargePayer.PractisedHand && !rules.IsEmpower(charge.Id))
        {
            throw new InvalidOperationException($"Practised Hand does not pay for \"{charge.Id}\".");
        }

        var user = hit.State.FindUnit(frame.User)!;
        if (TalentAsks(rules, hit.State, hit, charge) is not var (talent, options)
            || !string.Equals(talent.Id, frame.Candidate, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"The asked talent \"{frame.Candidate}\" of unit {frame.User.Value} asks nothing about \"{charge.Id}\".");
        }

        if (!options.SequenceEqual(s.Pending!.Options) || !options.Contains(option))
        {
            throw new InvalidOperationException(
                $"The hit on unit {hit.Target.Value} has the options [{string.Join(", ", options)}] for \"{talent.Id}\", not [{string.Join(", ", s.Pending!.Options)}] with {option} chosen.");
        }

        bool shoves = FreeShove.Gives(talent);
        return Finish(
            rules, hit.State, hit, charge, frame.Payer,
            move: shoves ? null : PushChoice.MoveOf(user.Pos, option), shove: shoves ? FreeShove.Of(talent, option) : null,
            ImmutableArray.CreateBuilder<GameEvent>());
    }

    // The question a talent of the user's asks about `hit` with the taken `charge` (VG 7.6), and its options on `s`, the state
    // after the payment: how the push moves the target (Pivot, M1-21c), or whether the hit Shoves it too (Drive Through,
    // M1-21d); null with neither talent. One of them is enough in M1, whose ladder gives one talent.
    private static (TalentDefinition Talent, ImmutableArray<int> Options)? TalentAsks(
        RulesContext rules, GameState s, OpenHit hit, AbilityDefinition charge)
    {
        var user = s.FindUnit(hit.Frame.User)!;
        if (PushChoice.TalentOn(rules, user, charge) is { } mover)
        {
            return (mover, PushChoice.Options(rules, s, user.Id, hit.Target, hit.Attack, hit.Plan, charge, mover));
        }

        return FreeShove.TalentOf(rules, user) is { } shover
            ? (shover, FreeShove.Options(rules, s, user.Id, hit.Target, hit.Attack, hit.Plan, charge, shover))
            : null;
    }

    // A weapon attack suspended at its hit, taken up again (Reopen; M1-21c): `Before` is the state as it was suspended and
    // `State` the same with the decision and the frame cleared; `Attack` is the record the hit on `Target` is made with, on a
    // Cleave CleaveRecord's; `Plan` is planned again, and `Result` is the roll's after step 6.
    private sealed record OpenHit(
        GameState Before, GameState State, AbilityFrame Frame, InFlight Use, UnitId Target, bool Cleaving, AttackRole Role,
        AbilityDefinition Attack, AttackPlan Plan, AttackResult Result);

    // The front half of the answer to either question of a hit (ContinueOnHit, ContinueOnTalent; M1-21c): the checks that
    // both share, the decision and the frame cleared, the plan built again (Replan) and step 6 on it. It changes nothing
    // else and draws nothing. Throws InvalidOperationException unless the pending decision is of `kind` and the frame is a
    // weapon attack's that hit.
    private static OpenHit Reopen(RulesContext rules, GameState s, DecisionKind kind)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        var frame = s.Resolution ?? throw new InvalidOperationException("No ability use is suspended.");
        if (s.Pending?.Kind != kind)
        {
            throw new InvalidOperationException($"A weapon attack suspended at its hit needs a pending {kind} decision.");
        }

        var ability = rules.FindAbility(frame.AbilityId)
            ?? throw new InvalidOperationException($"The suspended ability \"{frame.AbilityId}\" is not in the rules.");
        if (!ability.WeaponAttack || frame.Mode is null)
        {
            throw new InvalidOperationException($"The suspended ability \"{ability.Id}\" is not a weapon attack; it has no on-hit choice.");
        }

        var result = Contests.ResolveAttack(frame.Setup, frame.Roll);
        if (!result.Hit)
        {
            throw new InvalidOperationException($"The suspended weapon attack of unit {frame.User.Value} did not hit.");
        }

        var use = new InFlight(
            frame.User, ability, frame.Target, frame.Locked, 0, frame.Harmful, frame.Mode, frame.AttackAbility, frame.DeclineVerb);
        var open = s with { Pending = null, Resolution = null };

        // M1-20d: a Cleave's own step 7 asks about its hit on the second target; the record adds nothing to a Cleave.
        bool cleaving = frame.Secondary is not null;
        if (cleaving && !WeaponAttack.Spent(open, frame.User, TurnKeys.Cleave))
        {
            throw new InvalidOperationException(
                $"The suspended weapon attack of unit {frame.User.Value} names a second target, but it made no Cleave this turn.");
        }

        var primary = frame.Locked[frame.Index];
        var role = cleaving ? AttackRole.Cleave : DeclaredRole(use);
        var plan = Replan(rules, open, use, primary, frame, role, recorded: null);

        // M1-17g-2 lead's call 1: the result above resolved before the Replan, so step 6's crit guard is applied again here
        // on the replanned guard; the charge is spent at the landing, after this last Replan.
        return new OpenHit(
            s, open, frame, use, frame.Secondary ?? primary, cleaving, role, cleaving ? CleaveRecord(ability) : ability, plan,
            WeaponAttack.AtStepSix(plan, result));
    }

    // The back half (M1-21c): `hit` lands on `s`, its state after what the answer paid, with the taken `charge` (or none),
    // `payer` what took it (null without one; M1-21e), `move` in the place of the charge's push, and `shove`
    // made before it (M1-21d). A Cleave's hit lands as one and closes step 15. Then the remaining targets, unless the run
    // ended or the landing's own Cleave suspended the attack again.
    private static (ImmutableArray<GameEvent> Events, GameState Next) Finish(
        RulesContext rules, GameState s, OpenHit hit, AbilityDefinition? charge, ChargePayer? payer, TechniqueMove? move, ShoveTaken? shove,
        ImmutableArray<GameEvent>.Builder events)
    {
        var (frame, use) = (hit.Frame, hit.Use);
        var prior = frame.Held.IsDefault ? ImmutableArray<GameEvent>.Empty : frame.Held;
        s = hit.Cleaving
            ? CleaveClosed(
                CleaveLanded(rules, s, use, hit.Target, hit.Plan, hit.Result, charge, payer, events, move, shove), use.User, hit.Target, hit.Plan,
                hit: true, frame.PrimaryExploit, events)
            : LandWeapon(rules, s, use, hit.Target, hit.Plan, hit.Result, events, charge, payer, move, shove);
        if (s.Resolution is { } again && s.Ended is null)
        {
            // M1-16c-2 Task 11: the landing's Cleave asked, in its target's window or at its own step 7 (M1-20d), so the
            // attack suspended again; it stops here as Continue stops.
            return (events.ToImmutable(), s with { Resolution = again with { Harmful = use.Harmful || IsHarmful(rules, hit.Before, use.User, [.. prior, .. events]) } });
        }

        if (s.Ended is null)
        {
            s = Targets(rules, s, use, frame.Index + 1, events, hit.Before, prior);
        }

        return (events.ToImmutable(), s);
    }

    // M1-16b-2 Task 17 (owner answer 2; plan call 18): an opener's turn-pool spend made after its mark (the step-7 onHit
    // choice, or an allowance spent at the landing: Allowances.Spend, M1-21d) joins the charge, kept sorted by pool id with each
    // pool once, so the striker's round-1 turn keeps it. A spend off the own turn once round 1 has begun joins nothing, though the
    // mark is still there.
    internal static GameState ChargeOpener(RulesContext rules, GameState s, UnitId user, ImmutableArray<PoolSpend> pools)
    {
        var unit = s.FindUnit(user)!;
        var turn = TurnPools(rules, pools);
        if (s.Combat is not { BeforeRound1: true } || unit.Opener is not { } charge || turn.IsEmpty)
        {
            return s;
        }

        var merged = charge.TurnPools.ToBuilder();
        foreach (var spend in turn)
        {
            int at = 0;
            while (at < merged.Count && string.CompareOrdinal(merged[at].PoolId, spend.PoolId) < 0)
            {
                at++;
            }

            if (at < merged.Count && string.Equals(merged[at].PoolId, spend.PoolId, StringComparison.Ordinal))
            {
                merged[at] = merged[at] with { Spent = checked(merged[at].Spent + spend.Spent) };
            }
            else
            {
                merged.Insert(at, spend);
            }
        }

        var opener = charge with { TurnPools = merged.ToImmutable() };
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(unit), unit with { Opener = opener }) };
    }

    /// <summary>
    /// The step-7 gate (M1-16b-2 Task 17; ruling 4; plan calls 18 and 19, the owner's 2026-12-09 answers): the first
    /// ability after <paramref name="after"/> (from the start when null) in the walk (<see cref="Walk"/>: the abilities
    /// <paramref name="user"/> holds and those the attack's source instance grants, M1-16e-3 lead's call 8) whose cost is
    /// <c>onHit</c>, that it can pay (<see cref="AbilityUse.Payable"/>, from the item's pool for a grant:
    /// <see cref="GrantorOf"/>) and that is not predictably void on <paramref name="attack"/>'s hit on
    /// <paramref name="target"/> (<see cref="WeaponAttack.ChargeVoid"/>, lead's call 11), when the user is a party unit
    /// in a fight that has not ended, on its own turn or as the opener before round 1; null otherwise. With it come the
    /// decision's options: decline, take where it can pay, take free where its Momentum allows it
    /// (<see cref="MomentumRules.Frees"/>; M1-20f), and take with Practised Hand where that pays
    /// (<see cref="PractisedHand.Pays"/>; M1-21e). Each of the last two is enough by itself, so an empty pool still asks.
    /// A foe is never asked (until M1-23), and off its own turn <see cref="OffTurnHand"/> (M1-21e) and the policy reader
    /// <see cref="OffTurnCharge"/> (M1-16d-2) take over.
    /// </summary>
    private static (string Id, ImmutableArray<int> Options)? NextOnHit(
        RulesContext rules, GameState s, UnitId user, UnitId target, AbilityDefinition attack, AttackPlan plan, AttackRole role,
        string? after)
    {
        if (s.Ended is not null || s.Combat is null || s.FindUnit(user) is not { Faction: Faction.Party } holder)
        {
            return null;
        }

        if (!Turns.OwnTurn(s, user))
        {
            return null;
        }

        foreach (var id in Walk(rules, s, holder, plan, role))
        {
            if (after is not null && string.CompareOrdinal(id, after) <= 0)
            {
                continue;
            }

            if (rules.FindAbility(id) is not { Cost.Kind: CostKind.OnHit } ability)
            {
                continue;
            }

            bool paid = AbilityUse.Payable(rules, s, user, ability, GrantorOf(rules, s, user, id, plan, role)) == CommandError.None;
            bool free = MomentumRules.Frees(rules, s, user, target, plan, ability);
            bool hand = PractisedHand.Pays(rules, s, user, plan, ability);
            if ((paid || free || hand) && !WeaponAttack.ChargeVoid(rules, s, user, target, attack, plan, ability))
            {
                var options = ImmutableArray.CreateBuilder<int>();
                options.Add(Decline);
                if (paid)
                {
                    options.Add(Take);
                }

                if (free)
                {
                    options.Add(TakeFree);
                }

                if (hand)
                {
                    options.Add(TakeWithHand);
                }

                return (id, options.ToImmutable());
            }
        }

        return null;
    }

    // M1-16e-3 lead's call 8: the step-7 walk, one ordinal, distinct union of the abilities `holder` holds and those the
    // attack's source instance grants (ItemPools.Grants), so the `after` cursor and a saved candidate keep working.
    private static ImmutableArray<string> Walk(RulesContext rules, GameState s, Unit holder, AttackPlan plan, AttackRole role)
    {
        var grants = ItemPools.Grants(rules, s, plan.Source.Instance, plan, role);
        if (grants.IsEmpty)
        {
            return holder.Abilities;
        }

        var walk = holder.Abilities.ToBuilder();
        foreach (var id in grants)
        {
            ItemPools.InsertOrdinal(walk, id);
        }

        return walk.ToImmutable();
    }

    // M1-17f-1 lead's call 6: a gear grant's item spend, after AbilityCostPaid. Payable has passed, so CheckSpend is None;
    // anything else throws. Adds the ItemChargeSpent.
    private static GameState SpendGearGrant(
        RulesContext rules, GameState s, UnitId user, string abilityId, int instance, ImmutableArray<GameEvent>.Builder events)
    {
        var item = Inventory.Find(s, instance)
            ?? throw new InvalidOperationException($"Unit {user.Value}'s gear grant \"{abilityId}\" names item {instance}, which is gone.");
        var property = ItemPools.GrantingProperty(rules, item, abilityId)
            ?? throw new InvalidOperationException($"Item {instance} grants no \"{abilityId}\".");
        if (ItemPools.CheckSpend(rules, s, item, property) is var error && error != CommandError.None)
        {
            throw new InvalidOperationException(
                $"Unit {user.Value}'s gear grant \"{abilityId}\" cannot spend item {instance}'s {property}: {error}.");
        }

        var (next, spent) = ItemPools.Spend(s, user, instance, property);
        events.Add(spent);
        return next;
    }

    // M1-16e-3 lead's calls 7 and 8: the instance that pays the walked charge `id`: none when `user` holds it (the unit pays,
    // from its own pool), else the attack's source instance, whose grant it is.
    private static int? GrantorOf(RulesContext rules, GameState s, UnitId user, string id, AttackPlan plan, AttackRole role)
    {
        if (s.FindUnit(user)!.Abilities.Contains(id, StringComparer.Ordinal))
        {
            return null;
        }

        return ItemPools.Grants(rules, s, plan.Source.Instance, plan, role).Contains(id, StringComparer.Ordinal)
            ? plan.Source.Instance
            : throw new InvalidOperationException($"Unit {user.Value} neither holds \"{id}\" nor is granted it by its weapon.");
    }

    // M1-16e-3 lead's call 6: a taken onHit charge is paid: Pay (no budget bits, then the unit's pool spend), then
    // AbilityCostPaid with the default charge, then, for a grant, the item's spend (ItemPools.Spend, after the emission
    // check ItemPools.CheckSpend) and its ItemChargeSpent. Returns the state and Pay's unit pool spends.
    private static (GameState Next, ImmutableArray<PoolSpend> Pools) PayCharge(
        RulesContext rules, GameState s, UnitId user, AbilityDefinition charge, int? grantor,
        ImmutableArray<GameEvent>.Builder events)
    {
        var (_, pools, paid) = Pay(rules, s, user, charge);
        events.Add(new AbilityCostPaid(user, charge.Id, default, pools));
        if (grantor is not { } instance)
        {
            return (paid, pools);
        }

        var item = Inventory.Find(paid, instance)
            ?? throw new InvalidOperationException($"The granting item [{instance}] of \"{charge.Id}\" is not in the state.");
        var property = ItemPools.GrantingProperty(rules, item, charge.Id)
            ?? throw new InvalidOperationException($"Item [{instance}] ({item.Record}) has no property granting \"{charge.Id}\".");
        if (ItemPools.CheckSpend(rules, paid, item, property) != CommandError.None)
        {
            throw new InvalidOperationException($"Item [{instance}] has no use of '{property}' left to pay \"{charge.Id}\".");
        }

        var (next, spent) = ItemPools.Spend(paid, user, instance, property);
        events.Add(spent);
        return (next, pools);
    }

    /// <summary>
    /// The off-turn <c>onHit</c> charge (M1-16d-2 Task 3; lead's calls 13, 14 and 26; owner answer 13; W 7.5 step 7): when
    /// <paramref name="user"/> is a party unit whose <see cref="Unit.OffTurnOnHit"/> is <see cref="OnHitPolicy.Always"/>, or
    /// <see cref="OnHitPolicy.IfKills"/> and the charge's damage could turn this hit, a <paramref name="crit"/> or not, into a
    /// kill (<see cref="CouldKill"/>; M1-20d),
    /// in a fight that has not ended, off its own turn (<see cref="Turns.OwnTurn"/>), the first ability it holds in ordinal
    /// order whose cost is <c>onHit</c> and that it can pay (<see cref="AbilityUse.Payable"/>); on a reaction attack
    /// (<see cref="WeaponAttack.IsReaction"/>) one that applies a condition (<see cref="AppliesCondition"/>) is skipped
    /// whole (VG 6.4 rule 5). Null otherwise. Pure: it draws nothing. A foe never pays (lead's call 16, until M1-23), and
    /// the own turn is <see cref="NextOnHit"/>'s ask. M1-16e-3 (lead's calls 8 and 11): the walk is <see cref="Walk"/>, the
    /// held and granted abilities in one ordinal union; a grant is paid from the item (the returned grantor,
    /// <see cref="GrantorOf"/>), and a predictably void charge (<see cref="WeaponAttack.ChargeVoid"/>) is skipped.
    /// </summary>
    private static (AbilityDefinition Charge, int? Grantor)? OffTurnCharge(
        RulesContext rules, GameState s, UnitId user, UnitId target, AbilityDefinition attack, AttackPlan plan, AttackRole role,
        bool crit)
    {
        if (s.Ended is not null || s.Combat is null
            || s.FindUnit(user) is not { Faction: Faction.Party, OffTurnOnHit: not OnHitPolicy.Never } holder)
        {
            return null;
        }

        if (Turns.OwnTurn(s, user))
        {
            return null;
        }

        bool reaction = WeaponAttack.IsReaction(role);
        foreach (var id in Walk(rules, s, holder, plan, role))
        {
            if (rules.FindAbility(id) is not { Cost.Kind: CostKind.OnHit } ability)
            {
                continue;
            }

            if (reaction && AppliesCondition(rules, ability))
            {
                continue;
            }

            var grantor = GrantorOf(rules, s, user, id, plan, role);
            if (AbilityUse.Payable(rules, s, user, ability, grantor) == CommandError.None
                && !WeaponAttack.ChargeVoid(rules, s, user, target, attack, plan, ability)
                && (holder.OffTurnOnHit == OnHitPolicy.Always || CouldKill(rules, s, target, plan, ability, crit)))
            {
                return (ability, grantor);
            }
        }

        return null;
    }

    /// <summary>
    /// The charge that Practised Hand takes by itself off the turn (M1-21e; VG 7.12): on a Receive's hit on a target that is
    /// no minion, the first ability <paramref name="user"/> holds that the feature may pay for (<see cref="PractisedHand.Pays"/>)
    /// and that is not predictably void (<see cref="WeaponAttack.ChargeVoid"/>). Null otherwise, and always on an opportunity
    /// attack. The unit's <see cref="Unit.OffTurnOnHit"/> is not read here: <see cref="Struck"/> says which of the two goes first.
    /// Pure: it draws nothing.
    /// </summary>
    private static AbilityDefinition? OffTurnHand(
        RulesContext rules, GameState s, UnitId user, UnitId target, AbilityDefinition attack, AttackPlan plan, AttackRole role)
    {
        if (role != AttackRole.Receive || s.FindUnit(target)!.Rank == UnitRank.Minion)
        {
            return null;
        }

        foreach (var id in s.FindUnit(user)!.Abilities)
        {
            if (rules.FindAbility(id) is { } ability && PractisedHand.Pays(rules, s, user, plan, ability)
                && !WeaponAttack.ChargeVoid(rules, s, user, target, attack, plan, ability))
            {
                return ability;
            }
        }

        return null;
    }

    // OnHitPolicy.IfKills (M1-20d; VG 6.4 rule 5): whether the damage of `charge` could turn this hit into a kill: the hit's
    // least damage alone leaves `target` standing, its greatest with the charge does not, and the charge adds some
    // (Damage.Bounds, the crit known). HP over a lowered maximum counts as the maximum, as Damage.Resolve counts it. What
    // follows the damage (a collision, a Cleave) is not weighed.
    // Limit: only HP and the ladder are read; the step that adds temporary HP (Bolstered) or another HP layer extends this.
    private static bool CouldKill(
        RulesContext rules, GameState s, UnitId target, AttackPlan plan, AbilityDefinition charge, bool crit)
    {
        long hp = Math.Min(s.FindUnit(target)!.Hp, HitPoints.Max(rules, s, target));
        var alone = Damage.Bounds(rules, s, target, plan.Parts, crit);
        var with = Damage.Bounds(rules, s, target, plan.Parts.AddRange(WeaponAttack.ChargeDamage(plan, charge)), crit);
        return alone.Min < hp && hp <= with.Max && with.Max > alone.Max;
    }

    // Lead's call 14: whether any of `a`'s effects is condition-kind (EffectSourceKind.Condition): a CO condition record or a
    // condition-kind effect definition such as Clumsy.
    private static bool AppliesCondition(RulesContext rules, AbilityDefinition a)
    {
        foreach (var e in a.Effects.IsDefault ? [] : a.Effects)
        {
            if (rules.Definition(e.Id).Kind == EffectSourceKind.Condition)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// <paramref name="reactor"/>'s opportunity attack with its <see cref="ReactionTrigger.LeaveZone"/> reaction
    /// <paramref name="abilityId"/> on <paramref name="mover"/> (M1-14b plan call 5; W 8), resolved before the step with
    /// the mover still on its old square. The caller has judged the candidate legal (<see cref="Threat.Provokes"/>) and
    /// its policy as firing. The record is a policy carrier only (M1-16d-1 lead's call 4): it says whether the unit takes
    /// the OA, not what it hits with. Events: <see cref="OpportunityAttacked"/>; <see cref="ReactionTaken"/>
    /// (<see cref="Reactions.Take(RulesContext, GameState, UnitId, string, ReactionTrigger)"/>, no bonus); then, on the
    /// paid state, the weapon <see cref="WeaponAttack.OpportunityWeapon"/> picks at the reactor's distance to the mover,
    /// attacked with through <see cref="ReactionAttack"/> with <see cref="AttackRole.Opportunity"/> (M1-16d-1 Task 4: an
    /// unarmed strike for an empty hand, owner answer 9). The mover may Parry the OA roll (M1-16d-1 Task 10): the one
    /// named exception to AB 7.3's "reactions do not nest" (owner answer 11), decided automatically, an "ask me" Parry as
    /// <c>ifItChangesOutcome</c>; no other reaction answers it (lead's call 16), so the OA never asks. A fired Parry
    /// spends the mover's own reaction and raises <see cref="ReactionTaken"/> (<c>"verb.parry"</c>) between
    /// <see cref="AttackDeclared"/> and <see cref="AttackRolled"/>. A hit by a reactor whose stance stops leaves the mover
    /// stopped (<see cref="Threat.WouldStop"/>; <see cref="MovementStopped"/>; M1-20c plan call 5), so the caller's re-check
    /// of the step ends the segment. Then, unless the run has ended, the reactor's Hidden end
    /// (<see cref="EndHidden"/>), after the attack's <see cref="ExploitApplied"/>. No ability use is paid: no
    /// <see cref="AbilityUsed"/>, <see cref="TargetsLocked"/> or <see cref="AbilityResolved"/> is raised
    /// (<c>abilityResolved</c> means an own action resolved, AB:1235); under the reactor's off-turn policy <c>always</c> a
    /// hit pays one <c>onHit</c> charge inline (<see cref="AbilityCostPaid"/>, <see cref="OffTurnCharge"/>), and a talent may
    /// add a Shove for one square more to its push, with no question (<see cref="TurnAllowanceSpent"/>,
    /// <see cref="SkillContested"/>; <see cref="FreeShove.OffTurn"/>, M1-21d). Practised Hand never pays here
    /// (<see cref="OffTurnHand"/>, M1-21e). When the run ends, <see cref="RunEnded"/> is the last event. Throws
    /// <see cref="InvalidOperationException"/> when the ability is not a <c>leaveZone</c> reaction, when the reactor has no
    /// opportunity weapon at that distance, or when
    /// <see cref="Reactions.Take(RulesContext, GameState, UnitId, string, ReactionTrigger)"/> does.
    /// </summary>
    internal static (ImmutableArray<GameEvent> Events, GameState Next) Opportunity(
        RulesContext rules, GameState s, UnitId reactor, string abilityId, UnitId mover)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        if (rules.FindAbility(abilityId) is not { Reaction.Trigger: ReactionTrigger.LeaveZone })
        {
            throw new InvalidOperationException($"\"{abilityId}\" is not a leaveZone reaction.");
        }

        var before = s;
        var events = ImmutableArray.CreateBuilder<GameEvent>();
        events.Add(new OpportunityAttacked(reactor, mover, abilityId));
        s = Reactions.Take(rules, s, reactor, abilityId, ReactionTrigger.LeaveZone);
        events.Add(new ReactionTaken(reactor, abilityId));

        int distance = GridPos.Distance(s.FindUnit(reactor)!.Pos, s.FindUnit(mover)!.Pos);
        var pick = WeaponAttack.OpportunityWeapon(rules, s, reactor, distance)
            ?? throw new InvalidOperationException(
                $"Unit {reactor.Value} has no opportunity weapon at distance {distance} from unit {mover.Value}.");
        s = ReactionAttack(rules, s, reactor, mover, pick, AttackRole.Opportunity, events);
        s = Stop(rules, s, reactor, mover, events);

        if (s.Ended is null)
        {
            s = EndHidden(rules, s, reactor, carried: false, before, events.ToImmutable(), events);
        }

        return (events.ToImmutable(), s);
    }

    // Bar the Way (VG 7.4; W 8, CL-6; M1-20c plan calls 5 and 6): the opportunity attack in `events` hit the mover, so a
    // reactor whose stance stops stops it for the rest of its turn. The first AttackRolled of the reactor on the mover is that
    // attack; a Cleave's second names another target, and a Graze is a miss. A killed mover is not stopped, nor is anyone once the run ended.
    private static GameState Stop(
        RulesContext rules, GameState s, UnitId reactor, UnitId mover, ImmutableArray<GameEvent>.Builder events)
    {
        if (s.Ended is not null
            || events.OfType<AttackRolled>().FirstOrDefault(a => a.Attacker == reactor && a.Target == mover) is not { Result.Hit: true }
            || s.FindUnit(mover) is not { } unit || Threat.WouldStop(rules, s, reactor, mover) is not { } stance)
        {
            return s;
        }

        events.Add(new MovementStopped(mover, reactor, stance));
        s = s with { Units = s.Units.SetItem(s.Units.IndexOf(unit), unit with { Budget = unit.Budget.WithStop() }) };
        return Lunging.Stop(s, mover);
    }

    /// <summary>
    /// <paramref name="reactor"/>'s Receive on <paramref name="mover"/> (M1-16d-2 lead's calls 7, 10 and 11; W 7.1 :670,
    /// W 8), resolved after the mover's step with the mover on the square it entered. The caller has judged the Receive
    /// (<see cref="Threat.Receives"/>) and its policy as firing. Events: <see cref="ReactionTaken"/> with
    /// <c>"verb.receive"</c> (the take, <see cref="Reactions.TakeGuard"/>: the reaction spent, no pool); then, on the paid
    /// state, the weapon <see cref="WeaponAttack.ReceiveWeapon"/> picks at the reactor's distance to the mover, attacked
    /// with through <see cref="ReactionAttack"/> with <see cref="AttackRole.Receive"/>. The mover may Parry the roll,
    /// automatically (owner answer 11): a fired Parry raises <see cref="ReactionTaken"/> (<c>"verb.parry"</c>) between
    /// <see cref="AttackDeclared"/> and <see cref="AttackRolled"/>. Then, unless the run has ended, the reactor's Hidden end
    /// (<see cref="EndHidden"/>), after the attack's <see cref="ExploitApplied"/>. No marker event and no
    /// <see cref="VerbFired"/> (<c>verb.receive</c> fires nothing on the hit), no <see cref="AbilityUsed"/>,
    /// <see cref="TargetsLocked"/> or <see cref="AbilityResolved"/>; under the reactor's off-turn policy <c>always</c> a
    /// hit pays one <c>onHit</c> charge inline (<see cref="OffTurnCharge"/>), and under any policy Practised Hand may take the
    /// weapon's Empower line instead (<see cref="TurnAllowanceSpent"/>; <see cref="OffTurnHand"/>, M1-21e). Never suspends.
    /// When the run ends, <see cref="RunEnded"/> is the last event. Throws <see cref="InvalidOperationException"/> when
    /// <see cref="Reactions.TakeGuard"/> does, or when the reactor has no Receive weapon at that distance.
    /// </summary>
    internal static (ImmutableArray<GameEvent> Events, GameState Next) Receive(
        RulesContext rules, GameState s, UnitId reactor, UnitId mover)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        var before = s;
        var events = ImmutableArray.CreateBuilder<GameEvent>();
        s = Reactions.TakeGuard(rules, s, reactor, VerbIds.Receive);
        events.Add(new ReactionTaken(reactor, VerbIds.Receive));

        var target = s.FindUnit(mover)
            ?? throw new InvalidOperationException($"Unit {mover.Value} is not in the state; it cannot be Received.");
        int distance = GridPos.Distance(s.FindUnit(reactor)!.Pos, target.Pos);
        var pick = WeaponAttack.ReceiveWeapon(rules, s, reactor, distance)
            ?? throw new InvalidOperationException(
                $"Unit {reactor.Value} has no Receive weapon at distance {distance} from unit {mover.Value}.");
        s = ReactionAttack(rules, s, reactor, mover, pick, AttackRole.Receive, events);

        if (s.Ended is null)
        {
            s = EndHidden(rules, s, reactor, carried: false, before, events.ToImmutable(), events);
        }

        return (events.ToImmutable(), s);
    }

    /// <summary>
    /// <paramref name="reactor"/>'s reaction attack on <paramref name="mover"/> with <paramref name="pick"/> in
    /// <paramref name="role"/> (M1-16d-1 Task 4; lead's calls 3, 4, 7 and 21; W 7.5): a surrogate own-turn weapon attack.
    /// The pick's ability is stripped of its <c>damage</c>, <c>effects</c> and <c>forcedMovement</c>, so the hand, the
    /// source and Cleave's candidate read as for any attack of that ability while a monster at-will's extras are dropped.
    /// Then: the plan with the role (<see cref="WeaponAttack.Plan"/>: Topple, Aim, Lunge and Nick off; Graze, Skewer, Push,
    /// Cleave and Exploit on), <see cref="AttackDeclared"/> with the role, one d20 on <see cref="CombatDraw.D20"/>, and
    /// then the target's attack-roll window (<see cref="Reactions.Window"/> with <c>reactionAttack</c>; M1-16d-1 Task 10):
    /// AB 7.3 says reactions do not nest, and Parry is its one named exception (owner answer 11), so the window walks
    /// Parry only, decided automatically (an "ask me" Parry as <c>ifItChangesOutcome</c>), never asks, and walks no
    /// ability ward (lead's call 16); a fired Parry raises <see cref="ReactionTaken"/> before <see cref="AttackRolled"/>.
    /// Then the outcome as an own-turn attack's (<see cref="Struck"/>), Graze reading the plan's pre-window setup. A
    /// Cleave that follows opens the same Parry-only window on its second target (lead's call 17). The once-per-turn
    /// keys are the global <see cref="GameState.TurnId"/>'s, the mover's turn on an OA. A reaction never suspends: the
    /// step-7 ask is shut off the reactor's own turn, and the off-turn charge is taken inline (<see cref="OffTurnCharge"/>,
    /// M1-16d-2; <see cref="OffTurnHand"/>, a Receive's alone, M1-21e); the attack facts are written only by the unit
    /// holding the turn.
    /// </summary>
    internal static GameState ReactionAttack(
        RulesContext rules, GameState s, UnitId reactor, UnitId mover, ReactionWeapon pick, AttackRole role,
        ImmutableArray<GameEvent>.Builder events)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(events);
        var weapon = Surrogate(pick);
        var use = new InFlight(
            reactor, weapon, new UnitsTarget([mover]), [mover], 0, Harmful: false, Mode: pick.Mode, DeclineVerb: false, Role: role);
        var plan = WeaponAttack.Plan(rules, s, reactor, weapon, pick.Mode, mover, role: role);
        events.Add(new AttackDeclared(
            reactor, mover, plan.Source.Kind, plan.Setup.Mode, plan.Aim, plan.Spec.Ability, plan.Source.Item?.Id, role));

        D20Roll roll;
        (roll, s) = CombatDraw.D20(s, plan.Setup.Mode);

        // M1-16d-1 Task 10 (owner answer 11; lead's call 16): the target's Parry-only window, decided automatically, so
        // it never asks (Window's ask needs !reactionAttack) and nothing suspends. M1-17f-2 (OQ2 (b)): a plan whose gear
        // leaves the roll at Disadvantage (Supple on an OA, Ghost Step on a Receive) shuts even Parry (WindowShut).
        var (fired, _, setup, after) = Reactions.Window(
            rules, s, mover, ReactionTrigger.AttackRoll, plan.Setup, roll,
            new WindowAttack(reactor, WeaponAttack.IsMeleeRoll(plan.Source), true, plan.Ac, plan.WindowShut));
        if (fired is { Id: { } id, By: { } by })
        {
            events.Add(new ReactionTaken(by, id));
        }

        return Struck(rules, after, use, 0, plan, plan.Setup, setup, roll, fired, events);
    }

    /// <summary>
    /// The surrogate a reaction attack with <paramref name="pick"/> is made with (M1-16d-1 lead's call 4): the pick's
    /// ability with its <c>damage</c>, <c>effects</c> and <c>forcedMovement</c> emptied. <see cref="ReactionAttack"/> and
    /// <see cref="AbilityUse.PreviewReaction"/> both read it, so the preview's plan is resolution's.
    /// </summary>
    internal static AbilityDefinition Surrogate(ReactionWeapon pick) =>
        pick.Ability with { Damage = [], Effects = [], ForcedMovement = [] };

    // One use in flight: who, what, aimed where, the locked targets and the save DC captured at the lock (0 for none).
    // Harmful is carried from an earlier suspension of the use (M1-13b plan call 10): false from Use, the frame's bit
    // from Continue. Mode is a weapon attack's input (M1-16b-2), and PinnedAbility the roll ability a resumed weapon
    // attack keeps (the frame's AttackAbility, M1-16b-2 Task 15): Continue's plan for the frame's target reads it, and a
    // later target chooses afresh. DeclineVerb is the use's verb opt-out (M1-16c-2 lead's call 6), rebuilt from the frame
    // on a resume, so every target's plan, first or resumed, drops an optional verb. Role is a reaction attack's role
    // (M1-16d-1 lead's call 3; ReactionAttack), held in memory only: a reaction attack never suspends, so no frame saves
    // it; null for an own-turn use, whose role comes from its ability (DeclaredRole). Cure is the condition a talent on the
    // user's heal is to end (M1-21b), held in memory only too: a use that heals rolls nothing and never suspends, so no frame
    // saves it.
    private sealed record InFlight(
        UnitId User, AbilityDefinition Ability, AbilityTarget Target, ImmutableArray<UnitId> Locked, long Difficulty, bool Harmful,
        AttackMode? Mode = null, Ability? PinnedAbility = null, bool DeclineVerb = false, AttackRole? Role = null,
        string? Cure = null);

    // The locked targets from `from` on, then AbilityResolved and the Hidden end (EndHidden); stops at a suspension or a
    // run end. `before` is the state the use's factions are judged on, `prior` the use's events raised before `events`.
    private static GameState Targets(
        RulesContext rules, GameState s, InFlight use, int from, ImmutableArray<GameEvent>.Builder events,
        GameState before, ImmutableArray<GameEvent> prior)
    {
        for (int i = from; i < use.Locked.Length; i++)
        {
            // The user removed: its remaining targets are skipped (defensive; M1-11 cannot reach it, plan call 10).
            if (s.FindUnit(use.User) is null)
            {
                break;
            }

            if (s.FindUnit(use.Locked[i]) is null)
            {
                continue;
            }

            s = ResolveTarget(rules, s, use, i, events);
            if (s.Resolution is { } frame && s.Ended is null)
            {
                // Suspended (M1-13b plan call 10): the frame remembers whether the use was harmful so far.
                return s with { Resolution = frame with { Harmful = use.Harmful || IsHarmful(rules, before, use.User, [.. prior, .. events]) } };
            }

            if (s.Ended is not null || s.Resolution is not null)
            {
                return s;
            }
        }

        events.Add(new AbilityResolved(use.User, use.Ability.Id));
        return EndHidden(rules, s, use.User, use.Harmful, before, [.. prior, .. events], events);
    }

    /// <summary>
    /// M1-13a plan call 9 (owner ruling 4): after <see cref="AbilityResolved"/>, a harmful use (<paramref name="carried"/>
    /// from a suspension, M1-13b plan call 10, or <see cref="IsHarmful"/> on <paramref name="useEvents"/>, factions
    /// judged on <paramref name="before"/>) ends the user's Hidden
    /// (<c>cond.hidden</c>) with <see cref="Dungeon.Core.Conditions.ConditionEndReason.Ended"/>, in seq order
    /// (<see cref="Conditions.EndHidden"/>). The use's attack has already had Hidden's advantage. Reactions and triggers
    /// dispatched after the use are not part of it.
    /// </summary>
    private static GameState EndHidden(
        RulesContext rules, GameState s, UnitId user, bool carried, GameState before, ImmutableArray<GameEvent> useEvents,
        ImmutableArray<GameEvent>.Builder events)
    {
        if (s.FindUnit(user) is null || !Conditions.HoldsHidden(s, user) || !(carried || IsHarmful(rules, before, user, useEvents)))
        {
            return s;
        }

        var (ended, next) = Conditions.EndHidden(rules, s, user);
        events.AddRange(ended);
        return next;
    }

    // The spends from turn pools, in the paid order (one pool at most, so already sorted by pool id).
    private static ImmutableArray<PoolSpend> TurnPools(RulesContext rules, ImmutableArray<PoolSpend> pools)
    {
        var turn = ImmutableArray.CreateBuilder<PoolSpend>(pools.Length);
        foreach (var spend in pools)
        {
            if (rules.Pool(spend.PoolId).Refill == RefillTag.Turn)
            {
                turn.Add(spend);
            }
        }

        return turn.ToImmutable();
    }

    /// <summary>
    /// The save DC a use carries, captured when its targets lock: the user's <c>abilityDifficulty</c> for a save, 0
    /// otherwise (plan call 10). Resolution and the preview read it on the same paid state.
    /// </summary>
    internal static long Difficulty(RulesContext rules, GameState s, UnitId user, AbilityDefinition ability) =>
        ability.Resolve is SaveResolve ? Effects.Number(rules, s, user, "abilityDifficulty") : 0;

    /// <summary>
    /// The contest <paramref name="target"/> meets:
    /// <see cref="Contests.PrepareAttack(RulesContext, GameState, UnitId, UnitId, AttackSpec)"/> for an attack,
    /// <see cref="Contests.PrepareSave(RulesContext, GameState, UnitId, Save, long)"/> against
    /// <paramref name="difficulty"/> for a save, <see cref="SkillSetup"/> for a skill contest of scope
    /// <see cref="SkillScope.Target"/> against <paramref name="target"/> or of scope <see cref="SkillScope.Hide"/>
    /// against no unit (M1-14a plan calls 3 and 5), null with no <c>resolve</c>. A Search
    /// (<see cref="SkillScope.Search"/>) has no one setup, so it is null too: resolution rolls once per hidden enemy in
    /// sight (<see cref="Searched"/>) and the preview shows no chance. Resolution and the preview (plan call 14) both
    /// build their setups here. A weapon attack is never prepared here (M1-16b-2 plan call 24): <c>WeaponAttack.Plan</c>
    /// prepares it, so a missed call site throws.
    /// </summary>
    internal static ContestSetup? Prepare(
        RulesContext rules, GameState s, UnitId user, AbilityDefinition ability, UnitId target, long difficulty)
    {
        if (ability.WeaponAttack)
        {
            throw new InvalidOperationException($"\"{ability.Id}\" is a weapon attack; WeaponAttack.Plan prepares it.");
        }

        return ability.Resolve switch
        {
            AttackResolve attack => Contests.PrepareAttack(rules, s, user, target, attack.Attack),
            SaveResolve save => Contests.PrepareSave(rules, s, target, save.Save, difficulty),
            SkillResolve { Scope: SkillScope.Search } => null,
            SkillResolve { Scope: SkillScope.Hide } skill => SkillSetup(rules, s, user, null, skill, ability),
            SkillResolve skill => SkillSetup(rules, s, user, target, skill, ability),
            null => null,
            _ => throw new InvalidOperationException($"Ability \"{ability.Id}\" has an unknown resolve."),
        };
    }

    /// <summary>
    /// The setup of <paramref name="user"/>'s skill contest (M1-14a plan call 3), shared by resolution, the preview and
    /// Frighten's repeat rule: the user's skill number (<see cref="StatIds.Number(Skill)"/>, proficiency included when
    /// trained) against, for scope <see cref="SkillScope.Target"/>, 10 + <paramref name="against"/>'s save or its passive
    /// score (<see cref="Contests.DefenceTarget"/>); for scope <see cref="SkillScope.Search"/>, the same number of
    /// <paramref name="against"/>, the hidden unit rolled against (its <c>passiveStealth</c>); for scope
    /// <see cref="SkillScope.Hide"/>, with <paramref name="against"/> null, the highest such number (its
    /// <c>passivePerception</c>) among living units of another faction from the user (order-free), or 0 when there is none
    /// (unreachable in a fight, which ends when a side is gone; no throw). The mode folds the user's <c>skillCheck</c> and the skill's own roll
    /// target once, through the <c>extraDisadvantage</c> overload of
    /// <see cref="Effects.RollModeOf(RulesContext, GameState, System.Collections.Generic.IEnumerable{ValueTuple{UnitId, string, UnitId?}}, bool, bool)"/>.
    /// <paramref name="ability"/> is read for Frighten's repeat rule (CO 18.1): when its effects include
    /// <c>cond.frightened</c> and <paramref name="user"/> is in <paramref name="against"/>'s
    /// <see cref="Unit.FrightenedBy"/>, the flag is set, so the roll has disadvantage unless an advantage cancels it; and
    /// Stiff (AR 7.3; <see cref="Armour.StiffDisadvantage"/>), for an Acrobatics roll by a unit in worn medium or heavy
    /// armour, and Sure-Footed (AR 13.1; <see cref="Armour.ShoveDisadvantage"/>), for a Shove against a wearer whose
    /// Sure-Footed is on, set it too. Throws <see cref="InvalidOperationException"/> for scope
    /// Target or Search with no unit.
    /// </summary>
    internal static ContestSetup SkillSetup(
        RulesContext rules, GameState s, UnitId user, UnitId? against, SkillResolve skill, AbilityDefinition ability)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(skill);
        ArgumentNullException.ThrowIfNull(ability);
        long target = skill.Scope switch
        {
            SkillScope.Hide => HighestEnemy(rules, s, user, skill.Defence),
            _ => Contests.DefenceTarget(
                rules, s, against ?? throw new InvalidOperationException($"Ability \"{ability.Id}\" contests a unit; none was given."), skill.Defence),
        };

        // Frighten's repeat rule (CO 18.1; plan call 3), Stiff (AR 7.3, M1-17c lead's call 10) and Sure-Footed (AR 13.1,
        // M1-17f-1 lead's call 18): a contest applying cond.frightened, by a user already in the target's repeat set, an
        // Acrobatics roll by a Stiff user, or a Shove against a Sure-Footed wearer, has one more disadvantage source,
        // folded once with the rest (D-15).
        bool extraDisadvantage = (against is { } frightenee
            && AbilityUse.Applies(ability, Conditions.FrightenedId)
            && s.FindUnit(frightenee) is { } fearful
            && fearful.FrightenedBy.Contains(user))
            || Armour.StiffDisadvantage(rules, s, user, skill.Skill)
            || (against is { } shoved && Armour.ShoveDisadvantage(rules, s, shoved, ability));
        var mode = Effects.RollModeOf(
            rules, s, [(user, "skillCheck", (UnitId?)null), (user, StatIds.RollTarget(skill.Skill), (UnitId?)null)], extraDisadvantage);
        return new ContestSetup(Effects.Number(rules, s, user, StatIds.Number(skill.Skill)), target, mode);
    }

    // M1-14a plan call 5 (owner ruling 7): Hide's target number, the highest `defence` number among living units of
    // another faction from the user (a maximum, so the walk order does not matter); 0 with none.
    private static long HighestEnemy(RulesContext rules, GameState s, UnitId user, Defence defence)
    {
        var holder = s.FindUnit(user) ?? throw new InvalidOperationException($"Unknown unit {user.Value}.");
        long highest = 0;
        bool any = false;
        foreach (var other in s.Units)
        {
            if (other.Faction != holder.Faction && other.Hp > 0)
            {
                long number = Contests.DefenceTarget(rules, s, other.Id, defence);
                highest = any ? Math.Max(highest, number) : number;
                any = true;
            }
        }

        return highest;
    }

    /// <summary>
    /// <paramref name="s"/> with <paramref name="user"/>'s open Attack action closed (<see cref="TurnBudget.Closed"/>), as
    /// an opener leaves it (M1-16b-2 lead's call 15): resolution before <see cref="Turns.MarkOpener"/>, and the preview of
    /// a use out of combat, so both read the same paid state.
    /// </summary>
    internal static GameState CloseAttack(GameState s, UnitId user)
    {
        var unit = s.FindUnit(user)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(unit), unit with { Budget = unit.Budget.Closed() }) };
    }

    /// <summary>
    /// The cost on the user's budget, then the pool spend, separate from the cost (AB 7.1). Pure: the preview reads the
    /// paid state the targets lock on. By cost (M1-16b-2 ruling 5, WA-38; plan call 11):
    /// <list type="bullet">
    /// <item><c>attack</c> with an Attack action open: one more attack (<see cref="TurnBudget.AttacksUsed"/> + 1), and
    /// the action closes (<see cref="TurnBudget.Closed"/>) when that reaches <see cref="TurnBudget.AttacksAllowed"/>;
    /// nothing is charged.</item>
    /// <item><c>attack</c> with none open: an action is spent and one opens with its first attack made
    /// (<see cref="TurnBudget.AttacksUsed"/> 1 of <c>Turns.AttacksPerAction</c>), closed at once when that is 1; the
    /// action is charged.</item>
    /// <item><c>action</c>: <see cref="TurnBudget.WithActionSpent"/>, which closes any open Attack action.</item>
    /// <item><c>bonus</c>, <c>free</c>, <c>move:N</c>, <c>none</c> and <c>onHit</c> (nothing): their own bits, the Attack counters untouched.</item>
    /// </list>
    /// A non-null <paramref name="weaponInstance"/> (<see cref="WeaponAttack.LoadingInstance"/>: a <c>Loading</c> weapon's
    /// launcher shot; W 9.3, plan call 12) is recorded: <see cref="TurnBudget.ActionWeapon"/> for an attack cost while the
    /// action stays open (the close clears it), <see cref="TurnBudget.BonusWeapon"/> for a bonus cost.
    /// The charged budget holds the cost's own bits only (plan call 11): never the Attack counters or a weapon id.
    /// The off-hand attack (<see cref="WeaponAttack.OffHandAbility"/>; M1-16c-2 Task 13, lead's call 10) writes
    /// <see cref="TurnKeys.OffHand"/> at the turn id. Under Nick (<see cref="WeaponAttack.NickApplies"/>, read before the
    /// pay) it is part of the Attack action: nothing is charged and the budget is unchanged, so neither the Attack counters,
    /// <see cref="TurnBudget.ActionWeapon"/> nor the bonus action move; otherwise its <c>bonus</c> cost. Neither form
    /// closes an open Attack action.
    /// </summary>
    internal static (TurnBudget Charged, ImmutableArray<PoolSpend> Pools, GameState Next) Pay(
        RulesContext rules, GameState s, UnitId user, AbilityDefinition ability, int? weaponInstance = null)
    {
        var cost = ability.Cost;
        var unit = s.FindUnit(user)!;
        var b = unit.Budget;
        bool offHand = WeaponAttack.HandOf(ability) == Hand.Off;
        bool nick = offHand && WeaponAttack.NickApplies(rules, s, user);
        TurnBudget charged;
        TurnBudget budget;
        switch (cost.Kind)
        {
            case CostKind.Bonus when nick:
                charged = default;
                budget = b;
                break;
            case CostKind.Attack when b.IsAttackOpen:
            {
                charged = default;
                int used = checked(b.AttacksUsed + 1);
                budget = used >= b.AttacksAllowed
                    ? b.Closed()
                    : b with { AttacksUsed = used, ActionWeapon = weaponInstance ?? b.ActionWeapon };
                break;
            }

            case CostKind.Attack:
            {
                charged = new TurnBudget(0, 1, false, false, false, false);
                int allowed = Turns.AttacksPerAction(rules, s, user);
                var opened = b with
                {
                    ActionsUsed = checked(b.ActionsUsed + 1), AttacksUsed = 1, AttacksAllowed = allowed, ActionWeapon = weaponInstance,
                };
                budget = allowed == 1 ? opened.Closed() : opened;
                break;
            }

            case CostKind.Action:
                charged = new TurnBudget(0, 1, false, false, false, false);
                budget = b.WithActionSpent();
                break;
            case CostKind.Bonus:
                charged = new TurnBudget(0, 0, true, false, false, false);
                budget = b with { BonusUsed = true, BonusWeapon = weaponInstance ?? b.BonusWeapon };
                break;
            case CostKind.Free:
                charged = new TurnBudget(0, 0, false, false, true, false);
                budget = b with { FreeUsed = true };
                break;
            case CostKind.Move:
                charged = new TurnBudget(cost.Move, 0, false, false, false, false);
                budget = b with { MovementUsed = checked(b.MovementUsed + cost.Move) };
                break;
            case CostKind.None:
            case CostKind.OnHit:
                charged = default;
                budget = b;
                break;
            default:
                throw new InvalidOperationException($"Ability \"{ability.Id}\" has cost {cost.Kind}, which M1 cannot pay (M2-04).");
        }

        s = s with { Units = s.Units.SetItem(s.Units.IndexOf(unit), unit with { Budget = budget }) };
        if (offHand)
        {
            s = MarkUsed(s, user, TurnKeys.OffHand);
        }

        if (ability.Pool is not { } use)
        {
            return (charged, ImmutableArray<PoolSpend>.Empty, s);
        }

        var (ok, spent) = Pools.Spend(rules, s, user, use.PoolId, use.Count);
        if (!ok)
        {
            throw new InvalidOperationException($"Unit {user.Value} cannot pay the pool of \"{ability.Id}\"; validation should have refused it.");
        }

        return (charged, [new PoolSpend(use.PoolId, use.Count)], spent);
    }

    /// <summary>
    /// The <c>heal</c> of an ability <paramref name="user"/> used, on the paid state <paramref name="s"/> (M1-20b; VG 7.2,
    /// DH 11): its share of the user's Recovery (<see cref="Healing.RecoveryShare"/>) through <see cref="Healing.Gain"/>,
    /// from <see cref="HealSource.Ability"/>, then what the user's talents add to a heal of <paramref name="ability"/>, on
    /// the state the heal left (<see cref="HealRider.Apply"/>; M1-21b, VG 7.6). The events are <see cref="HealApplied"/>, the
    /// end of each condition the heal cures, the end of the one a talent ends, and <see cref="UnitStood"/> when a talent
    /// stands the user up. <paramref name="cure"/> is the condition the use names for the talent to end, or null. The
    /// resolution and <see cref="AbilityUse.Preview"/> both read it. It draws nothing.
    /// </summary>
    internal static (AbilityHeal Result, GameState Next) Heal(
        RulesContext rules, GameState s, UnitId user, AbilityDefinition ability, HealSpec heal, string? cure)
    {
        var (gain, healed) = heal.Kind switch
        {
            HealKind.HealRecovery => Healing.Gain(
                rules, s, user, Healing.RecoveryShare(rules, s, user, heal.Permille), HealSource.Ability),
            _ => throw new InvalidOperationException($"Unknown heal kind {heal.Kind}."),
        };
        var (ended, stood, added, next) = HealRider.Of(rules, healed.FindUnit(user)!, ability.Id).Apply(rules, healed, user, cure);
        return (new AbilityHeal(gain, ended, stood, [.. gain.Events, .. added]), next);
    }

    // One target: the roll, if any, then the attack-roll or own-save window, then the outcome, the damage and the
    // effects. A window that asks suspends the use instead (the state then holds the frame).
    private static GameState ResolveTarget(
        RulesContext rules, GameState s, InFlight use, int index, ImmutableArray<GameEvent>.Builder events)
    {
        var ability = use.Ability;
        var target = use.Locked[index];
        if (ability.Resolve is SkillResolve { Scope: SkillScope.Search } search)
        {
            return Searched(rules, s, use, search, events);
        }

        if (ability.WeaponAttack)
        {
            return ResolveWeapon(rules, s, use, index, events);
        }

        if (Prepare(rules, s, use.User, ability, target, use.Difficulty) is not { } setup)
        {
            // M1-20b plan call 12: the heal is the use's first landing, so its cures never end what the use itself applies.
            // An ability that heals has a self target, so the target is the user.
            if (ability.Heal is { } heal)
            {
                (var healed, s) = Heal(rules, s, use.User, ability, heal, use.Cure);
                events.AddRange(healed.Events);
            }

            s = Land(rules, s, use, target, crit: false, events, ability.Damage);
            return s.Ended is null && s.FindUnit(target) is not null ? Hook(rules, s, use, target, events) : s;
        }

        // M1-13a plan call 5: an auto-failed save draws nothing and opens no own-save window; it fails, and lands.
        if (ability.Resolve is SaveResolve auto && Conditions.AutoFails(rules, s, target, auto.Save))
        {
            events.Add(new SaveAutoFailed(target, auto.Save));
            return Land(rules, s, use, target, crit: false, events, ability.Damage);
        }

        // M1-14a plan call 3: the guarded draw; out of combat no contest reaches here (RR11 6.3).
        D20Roll roll;
        (roll, s) = CombatDraw.D20(s, setup.Mode);

        // The attack-roll window (plan call 11): the window's tiers, judged on the roll already drawn. The own-save
        // window opens only against a user of another faction (plan call 10: a hostile ability). A skill contest is
        // neither an attack roll nor a save, so it opens none (M1-14a plan call 3). M1-17f-2 lead's call 12: the roll-mode
        // cap covers weapon attacks only, so a non-weapon attack's window is never gear-shut (GearShut false; M2-05).
        ReactionTrigger? window = ability.Resolve switch
        {
            AttackResolve => ReactionTrigger.AttackRoll,
            SaveResolve when s.FindUnit(use.User)!.Faction != s.FindUnit(target)!.Faction => ReactionTrigger.OwnSave,
            _ => null,
        };
        if (window is { } trigger)
        {
            var (fired, ask, next, after) = Reactions.Window(
                rules, s, target, trigger, setup, roll, new WindowAttack(use.User, false, false, default));
            if (ask is not null)
            {
                long? difficulty = ability.Resolve is SaveResolve ? use.Difficulty : null;
                var frame = new AbilityFrame(use.User, ability.Id, use.Target, use.Locked, index, trigger, setup, roll, ask, difficulty, [], Harmful: false);
                return Suspend(s, frame, events, DecisionKind.Reaction, target);
            }

            if (fired is { Id: { } id, By: { } by })
            {
                events.Add(new ReactionTaken(by, id));
            }

            (setup, s) = (next, after);
        }

        return Decide(rules, s, use, target, setup, roll, events);
    }

    // M1-16b-2 Task 13 (W 7.5; plan calls 20, 22 to 24): one target of a weapon attack. The plan on the paid state
    // (before the draw), AttackDeclared, the d20 on the plan's mode, the attack-roll window on the plan's setup (AR 10.4's
    // tiers, M1-17e: Parry and the pool-free wards, then the target's adjacent allies' Interpose (tier 2, skipped by
    // Pry), then the pool-paid wards), then the outcome on the setup the window leaves (Struck), with what fired. A
    // window that asks suspends the attack (Task 15; plan calls 17 and 21): the frame holds the plan's pre-window setup,
    // the mode, the held weapon instance and the roll ability, and DecideWeapon takes it up again.
    private static GameState ResolveWeapon(
        RulesContext rules, GameState s, InFlight use, int index, ImmutableArray<GameEvent>.Builder events)
    {
        var target = use.Locked[index];
        var plan = WeaponAttack.Plan(
            rules, s, use.User, use.Ability, use.Mode!.Value, target, declineVerb: use.DeclineVerb, role: DeclaredRole(use));
        events.Add(new AttackDeclared(
            use.User, target, plan.Source.Kind, plan.Setup.Mode, plan.Aim, plan.Spec.Ability, plan.Source.Item?.Id, plan.Role));

        D20Roll roll;
        (roll, s) = CombatDraw.D20(s, plan.Setup.Mode);

        // M1-16d-1 Task 8 (lead's calls 12 and 13) and M1-17e Task 1: the window's tiers, the target's Parry walked first
        // when the roll is a close one. M1-17f-2 (OQ2 (b)): the plan's WindowShut shuts every tier.
        var (fired, ask, setup, after) = Reactions.Window(
            rules, s, target, ReactionTrigger.AttackRoll, plan.Setup, roll,
            new WindowAttack(use.User, WeaponAttack.IsMeleeRoll(plan.Source), false, plan.Ac, plan.WindowShut));
        if (ask is not null)
        {
            var frame = new AbilityFrame(
                use.User, use.Ability.Id, use.Target, use.Locked, index, ReactionTrigger.AttackRoll, plan.Setup, roll, ask, null, [],
                Harmful: false, Mode: use.Mode, Weapon: plan.Source.Instance, AttackAbility: plan.Spec.Ability, Aim: plan.Aim,
                DeclineVerb: use.DeclineVerb);
            return Suspend(s, frame, events, DecisionKind.Reaction, target);
        }

        if (fired is { Id: { } id, By: { } by })
        {
            events.Add(new ReactionTaken(by, id));
        }

        return Struck(rules, after, use, index, plan, plan.Setup, setup, roll, fired, events);
    }

    // M1-16b-2 Task 15 (plan calls 17 and 21; Review Focus 1): the window of a suspended weapon attack closed on
    // `setup`. The plan is built again on the state after the window, pinned to the frame's roll ability (no choice is
    // made twice); it must be made with the frame's weapon instance, fold the frame's roll mode (no M1 ward changes a
    // fold input) and meet the frame's recorded target and bonus (M1-17e lead's call 9), or InvalidOperationException.
    // AttackDeclared is not raised again and nothing is drawn: the outcome is the frame's roll against the window's setup
    // (Struck).
    private static GameState DecideWeapon(
        RulesContext rules, GameState s, InFlight use, UnitId target, AbilityFrame frame, ContestSetup setup, WindowFired fired,
        ImmutableArray<GameEvent>.Builder events) =>
        Struck(
            rules, s, use, frame.Index, Replan(rules, s, use, target, frame, DeclaredRole(use), frame.Setup), frame.Setup, setup,
            frame.Roll,
            fired, events);

    // M1-16c-2 Task 11 (W 7.6 :969-972; lead's call 7; Review Focus 2): the window of a suspended Cleave closed on `setup`.
    // The Cleave plan is built again against the frame's second target (Replan), and the attack goes on from its roll
    // (CleaveStruck: AttackRolled, and on a hit its step 7 and the damage). AttackDeclared and the attack facts are not
    // raised or written again, and nothing is drawn. A step 7 that asks suspends the use again (M1-20d), and Finish
    // closes step 15; else CleaveClosed does here. Continue then goes on to the remaining targets.
    private static GameState DecideCleave(
        RulesContext rules, GameState s, InFlight use, AbilityFrame frame, ContestSetup setup, WindowFired fired,
        ImmutableArray<GameEvent>.Builder events)
    {
        var primary = frame.Locked[frame.Index];
        var second = frame.Secondary!.Value;
        var cleave = Replan(rules, s, use, primary, frame, AttackRole.Cleave, frame.Setup);
        (s, var hit) = CleaveStruck(
            rules, s, use, primary, second, cleave, setup, frame.Roll, fired.Parried, frame.PrimaryExploit, events);
        return hit is { } landed ? CleaveClosed(s, use.User, second, cleave, landed, frame.PrimaryExploit, events) : s;
    }

    // Step 15 of an attack whose Cleave finished after a suspension (DecideCleave, and Finish once either question of a
    // Cleave's hit is answered, M1-20d, M1-21c), while the run goes on, as LandWeapon closes it for an unsuspended one: the Cleave's VerbFired, then the
    // primary's ExploitApplied when it took Exploit (a Cleave weapon's primary has the verb, so it never aims: ViaAim false).
    private static GameState CleaveClosed(
        GameState s, UnitId user, UnitId second, AttackPlan cleave, bool hit, int primaryExploit,
        ImmutableArray<GameEvent>.Builder events)
    {
        if (s.Ended is null)
        {
            events.Add(CleaveFired(user, second, hit));
            if (primaryExploit > 0)
            {
                events.Add(new ExploitApplied(user, primaryExploit, cleave.Source.Die.Sides, ViaAim: false));
            }
        }

        return s;
    }

    // The Cleave's VerbFired for step 15: Applied on a hit of `second`, Missed on a miss.
    private static VerbFired CleaveFired(UnitId user, UnitId second, bool hit) =>
        new(TurnKeys.Cleave, user, [second], hit ? VerbResult.Applied : VerbResult.Missed);

    // The role of the attack a weapon use declares on each locked target (M1-16c-2 Task 12; lead's call 10): OffHand for
    // the off-hand attack (WeaponAttack.RoleOf), else Primary. A use that carries a Role (a reaction's Opportunity or
    // Receive) declares that instead; a Cleave follow-up declares AttackRole.Cleave on its own path (DecideCleave).
    private static AttackRole DeclaredRole(InFlight use) => use.Role ?? WeaponAttack.RoleOf(use.Ability);

    // The plan of a suspended weapon attack built again on `s` (Continue and Reopen), pinned to the frame's roll
    // ability; it must use the frame's weapon instance, roll mode and roll ability, aim as the frame does (M1-16c-2
    // Task 9; Lunge is pinned by the roll mode), and meet the frame's recorded target and bonus when `recorded` is given
    // (M1-17e lead's call 9, critic S5: Continue's paths pass the frame's pre-window setup; Reopen passes null, its
    // frame's setup being post-window), or InvalidOperationException. With `role` Cleave (M1-16c-2 Task 11) it
    // is the Cleave's plan against the frame's second target instead of `target`, its ability chosen again (a Cleave is
    // never pinned), and the same checks hold. M1-17f-1 lead's call 15: Raise cannot change during a suspension (every
    // command but the answer is refused `DecisionPending`), so the guard never trips on it in M1. M2's early Raise ends
    // (Disarm, Staggered) and Fortified would trip it by design. M1-17f-2: a gear effect is decided again on `s`, so a
    // gear input that changed (Raise, the first turn) trips the mode check ("rolled ... at"). Its blind spot is a plan of
    // the same mode with a different gear (say Supple swapped for Forewarned): Replan cannot see it without a frame
    // field (a save change), and it is unreachable in M1, every gear input being frozen while a decision is pending.
    // M1-17g-2: the crit guard is derived again on `s` as well. Every input (the pool, the policy, the attacker's rank, the
    // worn armour) is frozen while a decision is pending, so it cannot change between the roll and the landing.
    private static AttackPlan Replan(
        RulesContext rules, GameState s, InFlight use, UnitId target, AbilityFrame frame, AttackRole role,
        ContestSetup? recorded)
    {
        bool cleave = role == AttackRole.Cleave;
        var against = !cleave ? target
            : frame.Secondary ?? throw new InvalidOperationException(
                $"The suspended weapon attack of unit {use.User.Value} names no second target to cleave.");
        var plan = WeaponAttack.Plan(
            rules, s, use.User, use.Ability, use.Mode!.Value, against, pinned: cleave ? null : use.PinnedAbility,
            declineVerb: use.DeclineVerb, role: role);
        if (plan.Source.Instance != frame.Weapon)
        {
            throw new InvalidOperationException(
                $"The suspended weapon attack of unit {use.User.Value} was made with instance [{frame.Weapon}], not [{plan.Source.Instance}].");
        }

        if (plan.Setup.Mode != frame.Roll.Mode || plan.Spec.Ability != frame.AttackAbility)
        {
            throw new InvalidOperationException(
                $"The suspended weapon attack of unit {use.User.Value} rolled {frame.AttackAbility} at {frame.Roll.Mode}; its plan now rolls {plan.Spec.Ability} at {plan.Setup.Mode}.");
        }

        if (plan.Aim != frame.Aim)
        {
            throw new InvalidOperationException(
                $"The suspended weapon attack of unit {use.User.Value} was declared with aim {frame.Aim}; its plan now has aim {plan.Aim}.");
        }

        if (recorded is { } r && (plan.Setup.Target, plan.Setup.Bonus) != (r.Target, r.Bonus))
        {
            throw new InvalidOperationException(
                $"The suspended weapon attack of unit {use.User.Value} met target {r.Target} at bonus {r.Bonus}; its plan now meets {plan.Setup.Target} at {plan.Setup.Bonus}.");
        }

        return plan;
    }

    // A weapon attack's outcome (W 7.5 steps 5 to 7): the roll against the setup the window left, AttackRolled; on a
    // miss the miss branch (M1-16e-2 lead's call 3), in exactly this order: the attack facts (RecordAttackFacts); Graze
    // (step 6, Grazed); Floorer (W 18.4; lead's calls 2, 4 and 5; owner answer 24), step 9's Topple (Toppled, which
    // marks the round and returns its VerbFired without raising it, with a fresh damage event: no damage, no step 7, 10
    // or 12, no Exploit) when the run goes on and WeaponAttack.FloorerQualifies holds on the post-window result with
    // `fired.Warded` (any fired reaction AC bonus denies it, owner answer 36) and the plan's
    // WeaponAttack.ToppleMissByFor; Binding Parry (BindingParried, `fired.Parried`); then exactly one closing event,
    // unless the run ended: the topple's VerbFired, otherwise Aim's, Lunge's or Pry's (Qualified). A Topple weapon never
    // aims, lunges or pries, so the two never compete; the miss is not a hit for any rule. Then the stop.
    // On a hit the step-7 gate (NextOnHit; M1-16b-2 Task 17): a candidate suspends the attack on an OnHit decision for
    // the user, its frame holding no window, the post-window setup and the roll that hit (ContinueOnHit takes it up);
    // else, off the user's own turn and with no suspend, one of two takes a charge that LandWeapon lands: Practised Hand
    // (OffTurnHand; M1-21e), which goes first unless the policy is ifKills and has found a charge; or the policy, paid
    // (OffTurnCharge; M1-16d-2 Task 3), with the Shove that FreeShove.OffTurn adds before its push (M1-21d). Otherwise
    // LandWeapon with no charge. `preWindow` is the setup before the reaction window (the plan's, or the suspended frame's),
    // which Graze's reaction test reads (W 7.6). `fired` is what the window fired (M1-17e lead's call 5).
    private static GameState Struck(
        RulesContext rules, GameState s, InFlight use, int index, AttackPlan plan, ContestSetup preWindow, ContestSetup setup,
        D20Roll roll, WindowFired fired, ImmutableArray<GameEvent>.Builder events)
    {
        var target = use.Locked[index];
        var result = WeaponAttack.AtStepSix(plan, Contests.ResolveAttack(setup, roll));
        events.Add(new AttackRolled(use.User, target, result));
        if (!result.Hit)
        {
            s = RecordAttackFacts(rules, s, use, target, plan, events);
            s = Grazed(rules, s, use.User, target, plan, preWindow, roll, events);
            VerbFired? topple = null;
            if (s.Ended is null
                && WeaponAttack.FloorerQualifies(result, fired.Warded, WeaponAttack.ToppleMissByFor(rules, plan.Source.Item, plan.Verb)))
            {
                (s, _, topple) = Toppled(rules, s, use, target, plan, new DamageEvent(TransformUsed: false), events, reserved: false);
            }

            s = BindingParried(rules, s, target, use.User, fired.Parried, events);

            // M1-16c-2 lead's call 4 and M1-16e-2 lead's call 3: the miss branch's one closing event, unless the run ended:
            // the Floorer topple's VerbFired, otherwise Aim's, Lunge's or Pry's.
            if (s.Ended is null && (topple ?? Qualified(use.User, target, plan)) is { } closing)
            {
                events.Add(closing);
            }

            return s;
        }

        var role = DeclaredRole(use);
        if (NextOnHit(rules, s, use.User, target, use.Ability, plan, role, after: null) is { } candidate)
        {
            var frame = new AbilityFrame(
                use.User, use.Ability.Id, use.Target, use.Locked, index, null, setup, roll, candidate.Id, null, [],
                Harmful: false, Mode: use.Mode, Weapon: plan.Source.Instance, AttackAbility: plan.Spec.Ability, Aim: plan.Aim,
                DeclineVerb: use.DeclineVerb);
            return Suspend(s, frame, events, DecisionKind.OnHit, use.User, candidate.Options);
        }

        var wanted = OffTurnCharge(rules, s, use.User, target, use.Ability, plan, role, result.Crit);
        if (OffTurnHand(rules, s, use.User, target, use.Ability, plan, role) is { } empower
            && (wanted is null || s.FindUnit(use.User)!.OffTurnOnHit != OnHitPolicy.IfKills))
        {
            // M1-21e: no Shove follows, since a Receive meets its target past the Shove's reach (VG 7.6). M1-25, which may let an
            // opportunity attack take the line, must add FreeShove.OffTurn here, as below.
            s = PractisedHand.Spend(rules, s, use.User, events);
            return LandWeapon(rules, s, use, target, plan, result, events, empower, ChargePayer.PractisedHand);
        }

        if (wanted is var (charge, grantor))
        {
            // M1-16d-2 lead's call 13: no Suspend, and the charge joins no opener's charge: a unit that still has the mark is
            // off its own turn only once round 1 has begun (Turns.OwnTurn). A Shove below spends its allowance through
            // Allowances.Spend, whose ChargeOpener then leaves the mark alone (BeforeRound1).
            (s, _) = PayCharge(rules, s, use.User, charge, grantor, events);

            // M1-21d (VG 7.6, 6.4 rule 5): Drive Through's Shove for one square more, never for Prone, with no question.
            var shove = FreeShove.OffTurn(rules, s, use.User, target, use.Ability, plan, charge);
            return LandWeapon(rules, s, use, target, plan, result, events, charge, ChargePayer.Paid, shove: shove);
        }

        return LandWeapon(rules, s, use, target, plan, result, events);
    }

    /// <summary>
    /// A weapon hit (W 7.5 steps 8 to 11; WA-51, WA-52; plan call 22): when the plan took Exploit, the attacker's
    /// <see cref="Unit.LastUsed"/> entry <see cref="TurnKeys.Exploit"/> is set to <see cref="GameState.TurnId"/> (only the
    /// attacker's unit is rebuilt), before the damage is rolled; then <see cref="Land"/> with the plan's parts (the damage,
    /// the record's forced movement and its effects); then <see cref="ExploitApplied"/> when the hit took Exploit and the run
    /// has not ended, even if the target died. <paramref name="charge"/>, when given, is the taken step-7 <c>onHit</c>
    /// ability (M1-16b-2 Task 17; M1-16e-3 Task 7) and joins steps 8 to 11: its damage parts are rolled after the plan's, in
    /// the same hit and doubled by the same crit (<see cref="WeaponAttack.ChargeDamage"/>; M1-20d); a charge with a
    /// <c>resolve</c> reserves the
    /// target's step-9 save slot, so no Topple (lead's call 14, <see cref="WeaponAttack.ToppleSave"/>); its forced parts
    /// join step 10 in W 7.2 order (<see cref="WeaponAttack.StepTenOf"/>; lead's call 13); and at step 11, after the
    /// record's effects and with the same damage event, its effects land, or, when it has a <c>resolve</c>, its save gates
    /// them (<see cref="ChargeSave"/>; lead's call 15). Between
    /// the landing and <see cref="ExploitApplied"/>, Skewer (step 12, <see cref="Skewered"/>) on <paramref name="result"/>,
    /// the roll that hit; it reads the face, never the crit, Skewered; then Cleave (step 12, <see cref="Cleaved"/>), a second
    /// attack with its own roll from the same anchor, whose <see cref="VerbFired"/> fills the step-15 slot. When the
    /// Cleave's window asks (M1-16c-2 Task 11), the use suspends there and nothing of step 15 is raised: the resume
    /// (<c>DecideCleave</c>) raises it. So it does when the Cleave's hit asks its own step 7 (M1-20d) or about a talent (M1-21c):
    /// <c>Finish</c> raises it. On a target that stands after step 8, Topple (step 9, <see cref="Toppled"/>) runs
    /// between the damage and the forced movement, and its damage event goes on to the rest. Then a <paramref name="shove"/>
    /// (M1-21d; VG 7.6, Drive Through) is made on a target that still stands (<see cref="FreeShove.Make"/>).
    /// The forced movement (step 10) is <see cref="WeaponAttack.StepTenOf"/>: the record's parts, the charge's, the square a won
    /// <paramref name="shove"/> adds and Push's verb part, one plan resolved once;
    /// Push's <see cref="VerbFired"/> (Applied when the target moved, Blocked when it did not)
    /// fills the step-15 slot only when its part contributed (<see cref="WeaponAttack.PushContributes"/>). When it
    /// contributed and the target moved, Driving (step 14, M1-16e-2 lead's call 18) steps the user into the vacated square
    /// (<see cref="WeaponAttack.DriveSquare"/> on the state just before step 10, then <see cref="Driven"/>), after the
    /// Cleave block and before step 15. A class's Empower (M1-20e; <see cref="RulesContext.IsEmpower"/>) puts its verb's line in
    /// the plan (<see cref="EmpowerRules.On"/>), which steps 9 to 12 read; <see cref="EmpowerApplied"/> follows step 11, and after it the
    /// Momentum that a Press or Empower gives when <paramref name="payer"/>, what took the charge (null without one; M1-21e), is
    /// <see cref="ChargePayer.Paid"/> (M1-20f; <see cref="MomentumRules.Set"/>). A <paramref name="move"/> (M1-21c; VG 7.6,
    /// Pivot) takes the place of the charge's push at step 10 and declines the weapon's own Push with it, so that verb does
    /// not fire and Driving does not follow.
    /// </summary>
    private static GameState LandWeapon(
        RulesContext rules, GameState s, InFlight use, UnitId target, AttackPlan plan, AttackResult result,
        ImmutableArray<GameEvent>.Builder events, AbilityDefinition? charge = null, ChargePayer? payer = null,
        TechniqueMove? move = null, ShoveTaken? shove = null)
    {
        plan = charge is null ? plan : EmpowerRules.On(rules, s, use.User, target, use.Ability, plan, charge);
        s = RecordAttackFacts(rules, s, use, target, plan, events);
        s = CritGuardSpent(rules, s, target, plan, result.Roll, events);
        if (plan.ExploitDice > 0)
        {
            s = MarkUsed(s, use.User, TurnKeys.Exploit);
        }

        VerbFired? pending = Qualified(use.User, target, plan);
        GridPos? drive = null;
        int mark = events.Count;
        bool alive;
        (s, alive) = LandDamage(
            rules, s, use, target, result.Crit, events,
            charge is null ? plan.Parts : plan.Parts.AddRange(WeaponAttack.ChargeDamage(plan, charge)));
        if (alive)
        {
            DamageEvent damage;
            VerbFired? topple;
            (s, damage, topple) = Toppled(
                rules, s, use, target, plan, new DamageEvent(TransformUsed: false), events, reserved: charge?.Resolve is not null);
            pending ??= topple;
            if (s.Ended is null && s.FindUnit(target) is not null)
            {
                // M1-21d (VG 7.6): the talent's Shove, before the movement.
                bool farther = false;
                if (shove is not null)
                {
                    (s, damage, farther) = FreeShove.Make(rules, s, use.User, target, shove, damage, events);
                }

                // W 7.5 step 10 (M1-16c-2 Task 7; M1-16e-3 lead's call 13): the record's parts, the charge's, the free
                // Shove's square and Push's verb part, planned once from the user's square now. Push fires only
                // when its part (StepTen.PushPart) contributed: Applied when the target moved, else Blocked.
                var stepTen = WeaponAttack.StepTenOf(rules, s, use.User, target, use.Ability, plan, charge, move, farther);
                var parts = stepTen.Parts;
                var before = s;
                ForcedPlan? forced;
                (s, forced) = LandRest(rules, s, use, target, parts, damage, charge, events, move?.End);
                if (WeaponAttack.PushContributes(stepTen, forced))
                {
                    pending ??= new VerbFired(
                        VerbIds.Push, use.User, [target], forced!.Path.Length >= 1 ? VerbResult.Applied : VerbResult.Blocked);

                    // M1-16e-2 lead's call 18: Driving's square, judged on the state just before step 10.
                    if (forced!.Path.Length >= 1)
                    {
                        drive = WeaponAttack.DriveSquare(rules, before, use.User, target, plan, forced.Path[^1]);
                    }
                }
            }
        }

        // What the hit's own charge leaves is written here, before step 12: a Cleave may stop at its own step 7, and
        // ContinueOnHit, or ContinueOnTalent after it (M1-21c), then goes on without coming back to this hit.
        s = EmpowerRules.Applied(s, use.User, target, plan, events);
        s = MomentumRules.Set(rules, s, use.User, target, charge, payer, events);

        (s, var skewer) = Skewered(rules, s, use.User, target, use.Ability, plan, result, events, mark);
        pending ??= skewer;

        (s, var cleave) = Cleaved(rules, s, use, target, plan, events, mark);
        if (s.Resolution is not null)
        {
            // M1-16c-2 Task 11: the Cleave asked, in its target's window or at its own step 7 (M1-20d), so the attack
            // suspended; DecideCleave or Finish, for either question, closes step 15.
            return s;
        }

        if (cleave is not null)
        {
            // One verb per attack (W 21.1 rule 1): a Cleave weapon has no other verb, so nothing else filled the slot.
            if (pending is not null)
            {
                throw new InvalidOperationException(
                    $"The weapon attack of unit {use.User.Value} cleaved, but its step-15 slot already holds {pending.Verb}.");
            }

            pending = cleave;
        }

        // W 7.5 step 14 (M1-16e-2 lead's call 18): Driving's step, before step 15's VerbFired.
        if (drive is { } to)
        {
            s = Driven(rules, s, use.User, to, events);
        }

        // W 7.5 step 15: the attack's one VerbFired (W 21.1 rule 1), then ExploitApplied, unless the run ended.
        if (s.Ended is null)
        {
            if (pending is not null)
            {
                events.Add(pending);
            }

            if (plan.ExploitDice > 0)
            {
                // Lead's call 18 (W 6.3 "qualifies once"): via Aim when Exploit would not have applied without it.
                events.Add(new ExploitApplied(
                    use.User, plan.ExploitDice, plan.Source.Die.Sides, ViaAim: plan.Aim && plan.Setup.Mode != RollMode.Advantage));
            }
        }

        return s;
    }

    // Driving's step (W 7.5 step 14; W 18.4; M1-16e-2 lead's call 18): `user` steps into `to`, the square its push
    // vacated (WeaponAttack.DriveSquare, judged before step 10). Nothing when the run has ended or the user is gone (judged
    // again here), and nothing when `to` is no longer an empty square next to the user (an onHit effect after step 10
    // could have moved a unit; no M1 one does). One UnitMoved; in combat, one own square counted (Turns.CountOwnStep) only
    // while the user holds the turn (never on the opener, RecordAttackFacts' guard), so the opener charge stays loadable;
    // then the grapple separation check. No movement spent, no OA, no Receive, no shrine decision, no tick.
    private static GameState Driven(
        RulesContext rules, GameState s, UnitId user, GridPos to, ImmutableArray<GameEvent>.Builder events)
    {
        if (s.Ended is not null || s.FindUnit(user) is not { } unit || GridPos.Distance(unit.Pos, to) != 1 || s.UnitAt(to) is not null)
        {
            return s;
        }

        events.Add(new UnitMoved(user, unit.Pos, to));
        s = s with { Units = s.Units.SetItem(s.Units.IndexOf(unit), unit with { Pos = to }) };
        if (s.Combat is { } c && c.HoldsTurn(user))
        {
            s = Turns.CountOwnStep(s, user);
        }

        var (separated, apart) = Conditions.CheckSeparation(rules, s);
        events.AddRange(separated);
        return apart;
    }

    // M1-16c-2 Task 9 (lead's call 4): the VerbFired of a plan that aims or lunges, Applied ("qualified"), on the target;
    // M1-17b Task 7 (lead's call 13): else Pry's, when the plan dropped a shield part (AttackPlan.Pried > 0) or, M1-17e
    // owner answer OQ1 (a), denied an adjacent ally's Interpose (AttackPlan.PriedInterpose); null for any other plan. An
    // attack that has Pry from the mark of its Empower line (M1-20e) raises none: step 15 holds one event (W 7.5), its own
    // verb's, since a weapon has one verb (W 21.1 rule 1).
    // Derived from the plan after the last Replan, so a suspension needs no field.
    private static VerbFired? Qualified(UnitId user, UnitId target, AttackPlan plan) =>
        plan.Aim ? new VerbFired(VerbIds.Aim, user, [target], VerbResult.Applied)
        : plan.Lunge ? new VerbFired(VerbIds.Lunge, user, [target], VerbResult.Applied)
        : plan.Verb is { Id: VerbIds.Pry } && (plan.Pried > 0 || plan.PriedInterpose) ? new VerbFired(VerbIds.Pry, user, [target], VerbResult.Applied)
        : null;

    // M1-16c-2 lead's call 8 (W 7.6 :975-992; owner answers 2 and 5): the attack facts of one weapon attack, written once,
    // after the last Replan (Struck's miss branch, before Graze; the top of LandWeapon), and only by the unit holding
    // the turn (so never by the opener, nor by a reaction). AttacksDeclared + 1; the target joins LungeUsed when the user
    // has moved at least WeaponAttack.LungeMinMovedFor(rules, plan.Source.Item, plan.Verb) squares (M1-16e-1 lead's call
    // 20: Quick Lunge's 1 only while the plan's verb is verb.lunge, so a plain rapier and an untrained Courtier's Rapier
    // keep 2); and the off-hand trigger LightAttackAction becomes this action's ordinal when the attack is the primary
    // one of an Attack action, made with the main-hand light weapon, melee, reach or thrown (untrained and Strained
    // attacks count; a monster profile, an improvised or unarmed attack, an action-cost weapon attack and a skill contest
    // do not). The Primary test guards 16d's roles: no M1 Cleave
    // follow-up reaches it with the trigger unset.
    // M1-16e-3 lead's call 21 (owner answer 26; Review Focus 1): first, before that guard, so the opener and every
    // reaction spend too, a plan with Forestroke spends the source item's Forestroke pool (ItemChargeSpent, added to
    // `events`). It runs after the last Replan, so a resumed attack is planned on the unspent pool and keeps its mode;
    // the Cleave plan never has it.
    // M1-17f-2 lead's call 16 (AR 14.5): straight after Forestroke's block, so also before the turn guard (the opener and
    // every reaction spend too), a plan whose gear is Hailguard (AttackPlan.Gear, its Instance the target's shield) spends
    // one charge of that shield's Hailguard pool, on a hit or a miss (ItemChargeSpent, after Forestroke's). The plan only
    // reads the pool; the spend is here, after the last Replan, so a resumed attack keeps its mode. HailguardOf refuses a
    // Cleave second, and a Skewer second unit has no plan of its own, so neither spends.
    // M1-16e-4 lead's call 21 (owner answer 22): after the turn guard, the holder's Lunging grant ends
    // (CombatState.Lunging becomes null), whatever the attack's target or weapon; a skill contest never reaches here. No
    // step can happen while an attack's frame is pending, and a Cleave second finds the grant already gone.
    private static GameState RecordAttackFacts(
        RulesContext rules, GameState s, InFlight use, UnitId target, AttackPlan plan, ImmutableArray<GameEvent>.Builder events)
    {
        if (plan.Forestroke)
        {
            int instance = plan.Source.Instance!.Value;
            if (Inventory.Find(s, instance) is not { } item
                || ItemPools.CheckSpend(rules, s, item, PropertyRules.ForestrokeId) != CommandError.None)
            {
                throw new InvalidOperationException(
                    $"The Forestroke attack of unit {use.User.Value} cannot spend item [{instance}]'s Forestroke pool.");
            }

            ItemChargeSpent spent;
            (s, spent) = ItemPools.Spend(s, use.User, instance, PropertyRules.ForestrokeId);
            events.Add(spent);
        }

        if (plan.Gear is { Instance: { } shield } g && string.Equals(g.Id, PropertyRules.HailguardId, StringComparison.Ordinal))
        {
            if (Inventory.Find(s, shield) is not { } item
                || ItemPools.CheckSpend(rules, s, item, PropertyRules.HailguardId) != CommandError.None)
            {
                throw new InvalidOperationException(
                    $"The Hailguard of unit {target.Value} cannot spend item [{shield}]'s Hailguard pool.");
            }

            ItemChargeSpent guarded;
            (s, guarded) = ItemPools.Spend(s, target, shield, PropertyRules.HailguardId);
            events.Add(guarded);
        }

        if (s.Combat is not { } c || !c.HoldsTurn(use.User))
        {
            return s;
        }

        var user = s.FindUnit(use.User)!;
        var budget = user.Budget with { AttacksDeclared = checked(user.Budget.AttacksDeclared + 1) };
        if (WeaponAttack.UnlocksOffHand(use.Ability, plan))
        {
            budget = budget with { LightAttackAction = budget.ActionsUsed };
        }

        // M1-16e-4 lead's call 21: any own-turn weapon attack ends the holder's Lunging grant; unused squares are lost.
        var combat = c with { Lunging = null };
        if (user.Budget.SquaresMoved >= WeaponAttack.LungeMinMovedFor(rules, plan.Source.Item, plan.Verb))
        {
            combat = combat with { LungeUsed = GameState.SortedInsert(c.LungeUsed, target) };
        }

        return s with { Units = s.Units.SetItem(s.Units.IndexOf(user), user with { Budget = budget }), Combat = combat };
    }

    // W 7.5 step 9 (M1-16c-2 Task 6; W 7.1 :661, W 19 :1943-1945; lead's call 12): Topple on a target that stood after
    // step 8, or, from Struck's miss branch, on a miss that floors (Floorer, M1-16e-2 lead's call 2: step 9's save slot
    // and bounds, never a hit), when WeaponAttack.ToppleSave gives a setup. The attempt is marked first
    // (RoundKeys.Topple, pass or fail) if the verb shares Topple's count (VG 6.4 rule 6; M1-21a). The save is against the
    // user's abilityDifficulty (the recorded difficulty): an autoFail.fortitude target raises SaveAutoFailed and draws
    // nothing; otherwise one d20 on the setup's mode and SaveRolled. Then Prone goes through the CO 9.2 pipeline from the
    // blocks (ConditionEntry.Verb), its contest passed unless the save succeeded, with the damage event `mark`. Returns
    // the damage event after it (for LandRest) and the VerbFired (Applied, or Resisted when the pipeline stopped Prone)
    // for LandWeapon to raise at step 15, or Struck to raise as the miss branch's closing event; with no attempt, `mark`
    // and null. `reserved` is true when a taken charge with a resolve holds the target's save slot (M1-16e-3 lead's call
    // 14): then there is no attempt.
    private static (GameState Next, DamageEvent Mark, VerbFired? Fired) Toppled(
        RulesContext rules, GameState s, InFlight use, UnitId target, AttackPlan plan, DamageEvent mark,
        ImmutableArray<GameEvent>.Builder events, bool reserved)
    {
        if (WeaponAttack.ToppleSave(rules, s, use.User, target, plan, reserved) is not { } setup)
        {
            return (s, mark, null);
        }

        if (plan.Verb!.SharesToppleCount)
        {
            s = GameState.MarkRound(s, target, RoundKeys.Topple);
        }

        long difficulty = Effects.Number(rules, s, use.User, "abilityDifficulty");
        bool saved = false;
        if (Conditions.AutoFails(rules, s, target, Save.Fortitude))
        {
            events.Add(new SaveAutoFailed(target, Save.Fortitude));
        }
        else
        {
            D20Roll roll;
            (roll, s) = CombatDraw.D20(s, setup.Mode);
            var check = Contests.ResolveCheck(setup, roll);
            events.Add(new SaveRolled(target, check));
            saved = check.Success;
        }

        var (applied, next, outcome, _) = Conditions.Run(
            rules,
            s,
            new ConditionApplication(
                Conditions.ProneId, target, new EffectSource(use.User), ConditionEntry.Verb, ContestPassed: !saved,
                RecordedDifficulty: difficulty, DamageEvent: mark));
        events.AddRange(applied);
        var result = outcome.Kind == ConditionOutcomeKind.Resisted ? VerbResult.Resisted : VerbResult.Applied;
        return (next, new DamageEvent(outcome.TransformUsed), new VerbFired(VerbIds.Topple, use.User, [target], result));
    }

    // W 7.5 step 12 (M1-16c-1 Task 6; W 7.6 "Skewer's line"; owner answer 4): Skewer after the primary's landing. The
    // anchor is the target's square after step 10, or, when it fell, the At of its UnitDied among the events from `mark`
    // on; with neither there is no step 12. It runs when the run goes on, the user is present, the plan's verb is
    // verb.skewer (on: W 7.2 rule 5), the key is unspent and the line reaches a unit (WeaponAttack.SecondOf, passing over
    // the allies WeaponAttack.SkewerAllySkips of the plan allows: Long Skewer, M1-16e-2; Empower's line, M1-20e). The key is then
    // spent, hit or miss (lead's call). The second unit is hit when the same roll is a natural 20 or its total meets the
    // unit's AC now (WeaponAttack.SecondAc; no new d20; lead's call: no AttackDeclared, no
    // AttackRolled, no window, no verb, no effects); a hit rolls the weapon dice only, never a crit, through Harm. Returns
    // the VerbFired (Applied or Missed) for LandWeapon to raise at step 15; null when there is no step 12.
    private static (GameState Next, VerbFired? Fired) Skewered(
        RulesContext rules, GameState s, UnitId user, UnitId target, AbilityDefinition ability, AttackPlan plan,
        AttackResult result, ImmutableArray<GameEvent>.Builder events, int mark)
    {
        if (s.Ended is not null || s.FindUnit(user) is null || plan.Verb is not { } verb
            || !string.Equals(verb.Id, TurnKeys.Skewer, StringComparison.Ordinal)
            || AnchorOf(s, target, events, mark) is not { } anchor
            || WeaponAttack.SecondOf(rules, s, user, target, ability, plan, anchor) is not { } second)
        {
            return (s, null);
        }

        s = MarkUsed(s, user, TurnKeys.Skewer);
        bool hit = result.Roll.Kept == 20 || result.Total >= WeaponAttack.SecondAc(rules, s, user, second, plan);
        if (hit)
        {
            var die = plan.Source.Die;
            var (damage, rolled) = Damage.Roll(s, [new DamagePart(plan.Source.Type, die.Count, die.Sides, 0)], crit: false);
            events.Add(new DamageRolled(second, damage));
            var (harm, next) = Harm.Deal(rules, rolled, second, damage);
            events.AddRange(harm.Events);
            s = next;
        }

        return (s, new VerbFired(TurnKeys.Skewer, user, [second], hit ? VerbResult.Applied : VerbResult.Missed));
    }

    // W 7.5 step 12 (M1-16c-2 Task 10; W 7.1 :662, W 7.6 :969-972, W 19 :1946-1948; owner answers 3 and 4; lead's call 7):
    // Cleave after the primary's landing, from the same anchor as Skewer (AnchorOf). It runs when the run goes on, the
    // user is present, the plan's verb is verb.cleave (on, not declined, melee only by its modes), the key is unspent and
    // WeaponAttack.SecondOf gives a unit U (with the plan's item and verb, so Wide Cleave's wielder ring follows
    // the anchor's, M1-16e-2 lead's call 11; Empower's line gives any weapon that ring, M1-20e). The key is then spent
    // (the roll is made), and the second attack
    // re-enters the pipeline at step 2: its plan with AttackRole.Cleave on the state now (the weapon's dice plus
    // min(0, Strength), no Exploit, Aim or Lunge), AttackDeclared with that role, the attack facts, its own d20, U's
    // attack-roll window (AR 10.4's tiers, M1-17e: Parry first, M1-16d-1 Task 8, then U's pool-free wards, U's adjacent
    // allies' Interpose and U's pool-paid wards; a fired reaction raises ReactionTaken and its setup is the one rolled
    // against; an "ask me" window suspends the use on U's decision, Task 11; when the primary is a reaction attack, the
    // Parry-only automatic window, M1-16d-1 Task 10, lead's calls 16 and 17), AttackRolled, and on a hit the damage
    // through Harm, the crit the roll's. On its hit step 7 asks on the user's own turn (M1-20d; CleaveStruck). No record
    // damage, effects or forced movement (CleaveRecord), no Graze, and the Attack action's counters are untouched. Returns
    // the VerbFired (Applied or Missed) for LandWeapon to raise at step 15; null when there is no step 12, or when the use
    // suspended (the state then holds the frame, and DecideCleave or Finish, for either question, raises step 15).
    private static (GameState Next, VerbFired? Fired) Cleaved(
        RulesContext rules, GameState s, InFlight use, UnitId target, AttackPlan plan, ImmutableArray<GameEvent>.Builder events,
        int mark)
    {
        var user = use.User;
        if (s.Ended is not null || s.FindUnit(user) is null || plan.Verb is not { } verb
            || !string.Equals(verb.Id, TurnKeys.Cleave, StringComparison.Ordinal)
            || AnchorOf(s, target, events, mark) is not { } anchor
            || WeaponAttack.SecondOf(rules, s, user, target, use.Ability, plan, anchor) is not { } second)
        {
            return (s, null);
        }

        s = MarkUsed(s, user, TurnKeys.Cleave);
        var cleave = WeaponAttack.Plan(rules, s, user, use.Ability, use.Mode!.Value, second, role: AttackRole.Cleave);
        events.Add(new AttackDeclared(
            user, second, cleave.Source.Kind, cleave.Setup.Mode, cleave.Aim, cleave.Spec.Ability, cleave.Source.Item?.Id,
            AttackRole.Cleave));
        s = RecordAttackFacts(rules, s, use, second, cleave, events);

        D20Roll roll;
        (roll, s) = CombatDraw.D20(s, cleave.Setup.Mode);

        // U's Parry is walked first (M1-16d-1 Task 8; lead's call 12), the Cleave roll a close one when its source is. A
        // Cleave that follows a reaction attack opens the Parry-only window, decided automatically (Task 10; owner answer
        // 11; lead's calls 16 and 17; AB 7.3): no ability ward is walked, so it never asks and never suspends. M1-17f-2
        // (OQ2 (b)): the Cleave plan's own WindowShut (Forewarned on U) shuts U's window.
        var (fired, ask, setup, after) = Reactions.Window(
            rules, s, second, ReactionTrigger.AttackRoll, cleave.Setup, roll,
            new WindowAttack(
                user, WeaponAttack.IsMeleeRoll(cleave.Source), WeaponAttack.IsReaction(DeclaredRole(use)), cleave.Ac,
                cleave.WindowShut));
        if (ask is not null)
        {
            // M1-16c-2 Task 11 (W 7.6 :969-972): an "ask me" window suspends the Cleave. The frame stays on the primary's
            // index (dead or standing), names U as its second target and reactor, holds the Cleave plan's pre-window
            // setup, instance and ability, and carries the primary's Exploit dice for step 15 (DecideCleave).
            var frame = new AbilityFrame(
                user, use.Ability.Id, use.Target, use.Locked, use.Locked.IndexOf(target), ReactionTrigger.AttackRoll, cleave.Setup, roll,
                ask, null, [], Harmful: false, Mode: use.Mode, Weapon: cleave.Source.Instance, AttackAbility: cleave.Spec.Ability,
                Aim: cleave.Aim, DeclineVerb: use.DeclineVerb, Secondary: second, PrimaryExploit: plan.ExploitDice);
            return (Suspend(s, frame, events, DecisionKind.Reaction, second), null);
        }

        if (fired is { Id: { } id, By: { } by })
        {
            events.Add(new ReactionTaken(by, id));
        }

        (s, var hit) = CleaveStruck(
            rules, after, use, target, second, cleave, setup, roll, fired.Parried, plan.ExploitDice, events);
        return (s, hit is { } landed ? CleaveFired(user, second, landed) : null);
    }

    // A Cleave's outcome once its window has closed on `setup` (Cleaved, and DecideCleave after a suspension):
    // AttackRolled on `second`, the crit the roll's after step 6's crit guard (WeaponAttack.AtStepSix; M1-17g-2). On a hit,
    // step 7 (M1-20d; W 7.5: a Cleave re-enters the order; VG 6.4: one Technique per hit, and this is another hit): on
    // the user's own turn the first onHit ability it holds suspends the use (NextOnHit; a weapon's grants never act on a
    // Cleave, ItemPools.Grants). The frame is an OnHit frame that stays on the `primary`'s index, names `second`, holds the
    // setup after the window and carries the primary's Exploit dice, `exploit`; ContinueOnHit goes on. Off the own turn no
    // charge is taken on a Cleave, whatever the policy. Else CleaveLanded. On a miss, Binding Parry only (`parried` from the
    // caller; lead's call 3: a Cleave has no Topple; W 7.5 6b: applied and missed). Returns whether it hit, for step 15, or
    // null when the use suspended.
    private static (GameState Next, bool? Hit) CleaveStruck(
        RulesContext rules, GameState s, InFlight use, UnitId primary, UnitId second, AttackPlan cleave, ContestSetup setup,
        D20Roll roll, bool parried, int exploit, ImmutableArray<GameEvent>.Builder events)
    {
        var result = WeaponAttack.AtStepSix(cleave, Contests.ResolveAttack(setup, roll));
        events.Add(new AttackRolled(use.User, second, result));
        if (!result.Hit)
        {
            return (BindingParried(rules, s, second, use.User, parried, events), false);
        }

        if (NextOnHit(rules, s, use.User, second, CleaveRecord(use.Ability), cleave, AttackRole.Cleave, after: null) is { } candidate)
        {
            var frame = new AbilityFrame(
                use.User, use.Ability.Id, use.Target, use.Locked, use.Locked.IndexOf(primary), null, setup, roll, candidate.Id, null, [],
                Harmful: false, Mode: use.Mode, Weapon: cleave.Source.Instance, AttackAbility: cleave.Spec.Ability,
                Aim: cleave.Aim, DeclineVerb: use.DeclineVerb, Secondary: second, PrimaryExploit: exploit);
            return (Suspend(s, frame, events, DecisionKind.OnHit, use.User, candidate.Options), null);
        }

        return (CleaveLanded(rules, s, use, second, cleave, result, charge: null, payer: null, events), true);
    }

    // A Cleave's hit on `second` lands (CleaveStruck, and Finish once either of its questions is answered; M1-20d, M1-21c):
    // the crit guard's charge, then step 8, the Cleave plan's parts and the taken `charge`'s (WeaponAttack.ChargeDamage),
    // then, for a charge on a target that stands, `shove` when one is given (M1-21d), its forced movement (step 10) and its
    // effects or its save (step 11), as LandWeapon lands them, and the Momentum it gives when `payer`, what
    // took it, is Paid (M1-20f, M1-21e); `move` takes the place of the charge's push (M1-21c). The record adds nothing
    // (CleaveRecord), and a Cleave has no other verb and takes no Exploit.
    private static GameState CleaveLanded(
        RulesContext rules, GameState s, InFlight use, UnitId second, AttackPlan cleave, AttackResult result,
        AbilityDefinition? charge, ChargePayer? payer, ImmutableArray<GameEvent>.Builder events, TechniqueMove? move = null,
        ShoveTaken? shove = null)
    {
        s = CritGuardSpent(rules, s, second, cleave, result.Roll, events);
        var bare = use with { Ability = CleaveRecord(use.Ability) };
        (s, bool alive) = LandDamage(
            rules, s, bare, second, result.Crit, events,
            charge is null ? cleave.Parts : cleave.Parts.AddRange(WeaponAttack.ChargeDamage(cleave, charge)));
        if (alive && charge is not null)
        {
            var (damage, farther) = (new DamageEvent(TransformUsed: false), false);
            if (shove is not null)
            {
                (s, damage, farther) = FreeShove.Make(rules, s, use.User, second, shove, damage, events);
            }

            var parts = WeaponAttack.StepTenOf(rules, s, use.User, second, bare.Ability, cleave, charge, move, farther).Parts;
            (s, _) = LandRest(rules, s, bare, second, parts, damage, charge, events, move?.End);
        }

        return MomentumRules.Set(rules, s, use.User, second, charge, payer, events);
    }

    // The record a Cleave's hit is made with: `ability` without its own damage, effects and forced movement, which are the
    // primary's (M1-16c-2 lead's call 7). M1-22, whose monster attacks are the first records
    // with parts of their own, decides what they add to a Cleave.
    private static AbilityDefinition CleaveRecord(AbilityDefinition ability) =>
        ability with { Damage = [], Effects = [], ForcedMovement = [] };

    // AR 8.1 rule 7 (M1-17g-2 lead's call 1): a natural 20 against a target `plan` guards spends one charge of the guard's
    // pool on its worn armour (ItemChargeSpent), else nothing. Called at the landing (LandWeapon, after RecordAttackFacts;
    // CleaveLanded, before the damage roll), after the last Replan, so an attack resumed from an OnHit, Parry or Cleave ask
    // keeps its guard and spends once; never in RecordAttackFacts, which the miss branch and the Cleave also call. A
    // natural 20 with nothing to double still spends (lead's call 21). The pool key comes off the guard, so this never
    // names a property id.
    private static GameState CritGuardSpent(
        RulesContext rules, GameState s, UnitId target, AttackPlan plan, D20Roll roll, ImmutableArray<GameEvent>.Builder events)
    {
        if (plan.CritGuard is not { } g || roll.Kept != 20)
        {
            return s;
        }

        if (Inventory.Find(s, g.Armour) is not { } item || ItemPools.CheckSpend(rules, s, item, g.Pool) != CommandError.None)
        {
            throw new InvalidOperationException(
                $"The crit guard of unit {target.Value} cannot spend item [{g.Armour}]'s {g.Pool} pool.");
        }

        var (next, spent) = ItemPools.Spend(s, target, g.Armour, g.Pool);
        events.Add(spent);
        return next;
    }

    // Binding Parry (W 18.4; W 7.5 step 6b; M1-16e-2 lead's calls 1, 3, 7, 8 and 9) at the enemy attack's step-6b point:
    // the caller has a miss, and `parried` says a Parry was applied to it. Nothing when the run has ended or the parrier
    // or the attacker is gone (checked before GuardHand, which throws for a unit not in the state: Graze can kill the
    // parrier). The weapon is the one in the parrier's Parry hand now (GuardHand, read on this state, so "off when the
    // verb is off"); WeaponAttack.ParryPushFor gives its squares, nothing at 0. Then a verb-sourced Push of the attacker
    // from the parrier's square (no size limit: lead's call 9), skipped when the verb-moved drop left nothing (LandRest's
    // skip, so no 0-square ForcedMoved), else ForcedMovement.Resolve: a UnitMoved per square, then ForcedMoved with the
    // parrier as causer, and the attacker's verb-moved mark. No VerbFired for Parry.
    private static GameState BindingParried(
        RulesContext rules, GameState s, UnitId parrier, UnitId attacker, bool parried, ImmutableArray<GameEvent>.Builder events)
    {
        if (!parried || s.Ended is not null || s.FindUnit(parrier) is null || s.FindUnit(attacker) is null
            || WeaponAttack.GuardHand(rules, s, parrier, VerbIds.Parry) is not { } hand)
        {
            return s;
        }

        int squares = WeaponAttack.ParryPushFor(rules, Weapons.Held(rules, s, parrier, hand), rules.FindVerb(VerbIds.Parry));
        if (squares == 0
            || ForcedPlanOf(rules, s, parrier, [new ForcedPart(ForcedKind.Push, squares, VerbSourced: true)], attacker) is not { } plan
            || (plan.Contributing.IsEmpty && plan.VerbDropped))
        {
            return s;
        }

        var (moved, next) = ForcedMovement.Resolve(rules, s, plan);
        events.AddRange(moved);
        return next;
    }

    // Skewer's anchor (owner answer 4): the target's square if it still stands, else the square it died on (its UnitDied
    // among the events from `mark` on), else null.
    private static GridPos? AnchorOf(GameState s, UnitId target, ImmutableArray<GameEvent>.Builder events, int mark)
    {
        if (s.FindUnit(target) is { } unit)
        {
            return unit.Pos;
        }

        for (int i = mark; i < events.Count; i++)
        {
            if (events[i] is UnitDied died && died.Unit == target)
            {
                return died.At;
            }
        }

        return null;
    }

    /// <summary>
    /// Graze's flat (W 7.1; W 7.5 step 6; M1-16c-1) when it can fire on a miss of <paramref name="plan"/>'s attack by
    /// <paramref name="user"/> on <paramref name="target"/> on the <paramref name="paid"/> state, else null. It can when
    /// the plan's verb is <see cref="MonsterWeapons.GrazeVerb"/> (on: W 7.2 rule 5), the roll ability is Strength (its
    /// <c>strengthOnly</c>), the user's Strength with its conditions is above 0 (the flat), the target is present and not
    /// a minion, and Graze is not yet used this turn (<see cref="TurnKeys.Graze"/>). The reaction test (W 7.6) is the
    /// caller's: the preview models no window. The preview and resolution both read it.
    /// </summary>
    internal static int? GrazeFlat(RulesContext rules, GameState paid, AttackPlan plan, UnitId user, UnitId target)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(paid);
        ArgumentNullException.ThrowIfNull(plan);
        if (plan.Verb is not { } verb || !string.Equals(verb.Id, MonsterWeapons.GrazeVerb, StringComparison.Ordinal)
            || (verb.StrengthOnly && plan.Spec.Ability != Ability.Strength))
        {
            return null;
        }

        int strength = checked((int)Effects.Number(rules, paid, user, StatIds.Number(Ability.Strength)));
        if (strength <= 0 || paid.FindUnit(target) is not { } unit || unit.Rank == UnitRank.Minion
            || WeaponAttack.Spent(paid, user, TurnKeys.Graze))
        {
            return null;
        }

        return strength;
    }

    // W 7.5 step 6 (M1-16c-1): Graze on a miss. It fires when GrazeFlat allows it and the miss is not denied: the roll
    // would have hit `preWindow`, the setup before the reaction window (W 7.6; a natural 1 never hits, so it never denies).
    // Then: the key, the flat part of the weapon's type rolled (no crit) and dealt through Harm, and VerbFired unless the
    // run ended. The miss stops either way.
    private static GameState Grazed(
        RulesContext rules, GameState s, UnitId user, UnitId target, AttackPlan plan, ContestSetup preWindow, D20Roll roll,
        ImmutableArray<GameEvent>.Builder events)
    {
        if (GrazeFlat(rules, s, plan, user, target) is not { } flat || Contests.ResolveAttack(preWindow, roll).Hit)
        {
            return s;
        }

        s = MarkUsed(s, user, TurnKeys.Graze);
        var (damage, rolled) = Damage.Roll(s, [new DamagePart(plan.Source.Type, 0, 0, flat)], crit: false);
        events.Add(new DamageRolled(target, damage));
        var (harm, next) = Harm.Deal(rules, rolled, target, damage);
        events.AddRange(harm.Events);
        s = next;
        if (s.Ended is null)
        {
            events.Add(new VerbFired(MonsterWeapons.GrazeVerb, user, [target], VerbResult.Applied));
        }

        return s;
    }

    // WA-51: the unit's last-used entry for key set to the current turn id, the entries kept key-sorted, each key once.
    internal static GameState MarkUsed(GameState s, UnitId user, string key)
    {
        var unit = s.FindUnit(user)!;
        var used = new TurnKeyUse(key, s.TurnId);
        var entries = unit.LastUsed;
        int at = 0;
        while (at < entries.Length && string.CompareOrdinal(entries[at].Key, key) < 0)
        {
            at++;
        }

        entries = at < entries.Length && string.Equals(entries[at].Key, key, StringComparison.Ordinal)
            ? entries.SetItem(at, used)
            : entries.Insert(at, used);
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(unit), unit with { LastUsed = entries }) };
    }

    // M1-14a plan call 5 (owner ruling 7): a Search walks s.Units in id order, and for each living unit of another
    // faction that holds cond.hidden and that the user can see (the set fixed before the first roll), makes one roll
    // against its passive Stealth on the guarded draw, with no reaction window; each success ends that unit's Hidden
    // (Conditions.EndHidden, reason Ended) straight after its SkillContested. With none in sight nothing is drawn: the
    // action is spent all the same. A Search lands nothing on the user.
    private static GameState Searched(
        RulesContext rules, GameState s, InFlight use, SkillResolve search, ImmutableArray<GameEvent>.Builder events)
    {
        var user = s.FindUnit(use.User)!;
        var found = ImmutableArray.CreateBuilder<UnitId>();
        foreach (var other in s.Units)
        {
            if (other.Faction != user.Faction && other.Hp > 0 && Conditions.HoldsHidden(s, other.Id)
                && Sight.CanSee(s.Map, user.Pos, other.Pos))
            {
                found.Add(other.Id);
            }
        }

        foreach (var hidden in found)
        {
            if (s.Ended is not null || s.FindUnit(use.User) is null)
            {
                break;
            }

            if (s.FindUnit(hidden) is null)
            {
                continue;
            }

            var setup = SkillSetup(rules, s, use.User, hidden, search, use.Ability);
            D20Roll roll;
            (roll, s) = CombatDraw.D20(s, setup.Mode);
            var result = Contests.ResolveCheck(setup, roll);
            events.Add(new SkillContested(
                use.User, hidden, search.Scope, search.Skill, search.Defence, roll.Kept, result.Total, result.Target, roll.Mode, result.Success));
            if (result.Success)
            {
                var (ended, next) = Conditions.EndHidden(rules, s, hidden);
                events.AddRange(ended);
                s = next;
            }
        }

        return s;
    }

    // The use held (plan call 12): the frame, and a decision of `kind` for `decider`, on its square, options
    // [0 = decline, 1 = take]: a reaction decision for the asked reactor (the frame's locked unit at its index), or an
    // on-hit decision for the user (M1-16b-2 Task 17; WA-52), whose `options` are NextOnHit's
    // (M1-20f: 2 = take free; M1-21e: 3 = take with Practised Hand), or a decision about its talent (M1-21c), whose `options`
    // are TalentAsks's: PushChoice's or FreeShove's (M1-21d).
    private static GameState Suspend(
        GameState s, AbilityFrame frame, ImmutableArray<GameEvent>.Builder events, DecisionKind kind, UnitId decider,
        ImmutableArray<int> options = default)
    {
        var unit = s.FindUnit(decider)!;
        var decision = new PendingDecision(new DecisionId(s.NextDecisionId), unit.Id, kind, options.IsDefault ? [Decline, Take] : options, unit.Pos);
        events.Add(new DecisionRequested(decision));
        return s with { Pending = decision, Resolution = frame, NextDecisionId = checked(s.NextDecisionId + 1) };
    }

    // The window closed: the outcome on the drawn roll, its event, and on a hit or a failed save the damage and effects.
    private static GameState Decide(
        RulesContext rules, GameState s, InFlight use, UnitId target, ContestSetup setup, D20Roll roll,
        ImmutableArray<GameEvent>.Builder events)
    {
        switch (use.Ability.Resolve)
        {
            case AttackResolve:
            {
                var result = Contests.ResolveAttack(setup, roll);
                events.Add(new AttackRolled(use.User, target, result));
                return result.Hit ? Land(rules, s, use, target, result.Crit, events, use.Ability.Damage) : s;
            }

            case SaveResolve:
            {
                // A save never crits (lead's call). With onSuccess: half, a success rolls the same dice on the same
                // stream (lead's call) and deals the halved parts; effects only on a failure unless marked (D-22, M1-11
                // rulings record 1.3, 1.5).
                var result = Contests.ResolveCheck(setup, roll);
                events.Add(new SaveRolled(target, result));
                return result.Success ? Saved(rules, s, use, target, events) : Land(rules, s, use, target, crit: false, events, use.Ability.Damage);
            }

            case SkillResolve skill:
            {
                // M1-14a plan call 3: a success lands as a hit does (damage, forced movement, effects); a failure
                // lands nothing. The face never decides it. A Hide is against no unit (plan call 5), and lands on the
                // user, its one locked target.
                var result = Contests.ResolveCheck(setup, roll);
                UnitId? against = skill.Scope == SkillScope.Hide ? null : target;
                events.Add(new SkillContested(
                    use.User, against, skill.Scope, skill.Skill, skill.Defence, roll.Kept, result.Total, result.Target, roll.Mode, result.Success));
                return result.Success ? Land(rules, s, use, target, crit: false, events, use.Ability.Damage) : s;
            }

            default:
                throw new InvalidOperationException($"Ability \"{use.Ability.Id}\" has an unknown resolve.");
        }
    }

    /// <summary>The cure id Rally applies (D-16; CO 8).</summary>
    internal const string RallyCure = "rally";

    // The hook dispatch (M1-14a plan call 2): a hooked use has no resolve, so it runs here after its landing on a target
    // that still stands.
    private static GameState Hook(
        RulesContext rules, GameState s, InFlight use, UnitId target, ImmutableArray<GameEvent>.Builder events) => use.Ability.Hook switch
    {
        ActionHook.None => s,
        ActionHook.Dash => Dashed(rules, s, use.User),
        ActionHook.Rally => Rallied(rules, s, use.User, target, events),
        ActionHook.Disengage => Disengaged(s, use.User),
        ActionHook.Raise => Raised(s, use.User),
        ActionHook.Onslaught => Onslaught(s, use.User),
        _ => throw new InvalidOperationException($"Ability \"{use.Ability.Id}\" has an unknown hook {use.Ability.Hook}."),
    };

    // The Rally hook (D-16; owner ruling 2; M1-14a plan call 5): the rally cure on the target (Cures.Apply, its ends in
    // seq order with reason Cured; a cured Frightened records its source in the target's repeat set), then the target
    // joins the user's Rallied, so the user may not Rally it again this fight. No roll, no training. Validation refused a
    // target already Rallied or with nothing to cure.
    private static GameState Rallied(
        RulesContext rules, GameState s, UnitId user, UnitId target, ImmutableArray<GameEvent>.Builder events)
    {
        var (cured, next) = Dungeon.Core.Conditions.Cures.Apply(rules, s, target, RallyCure);
        events.AddRange(cured);
        s = next;
        // Unreachable today: a rally cure ends only the target's instances, and no cure end removes a unit (no onEnd
        // relation deals damage), so the user still stands; kept so a later cascade cannot throw here.
        if (s.FindUnit(user) is not { } rallier)
        {
            return s;
        }

        return s with
        {
            Units = s.Units.SetItem(s.Units.IndexOf(rallier), rallier with { Rallied = GameState.SortedInsert(rallier.Rallied, target) }),
        };
    }

    // The Dash hook (D-18, RR10 2.2 and 6.3; M1-14a plan call 5): the user's speed as it stands now, after the cost is
    // paid, is added to MovementGranted. The grant is a fixed number, so a later speed change does not alter it; the
    // speed itself is still read live by Turns.MovementLeft. Speed 0 (Grappled) grants 0. Dash writes nothing else.
    private static GameState Dashed(RulesContext rules, GameState s, UnitId user)
    {
        var unit = s.FindUnit(user)!;
        int speed = checked((int)Effects.Number(rules, s, user, "speed"));
        var budget = unit.Budget with { MovementGranted = checked(unit.Budget.MovementGranted + speed) };
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(unit), unit with { Budget = budget }) };
    }

    // The Disengage hook (AB 7.2; M1-14b plan call 2): sets the user's Disengaged bit, so its own movement provokes no
    // opportunity attack until the budget is next made fresh (its own turn start, fight start or end). Writes nothing else.
    private static GameState Disengaged(GameState s, UnitId user)
    {
        var unit = s.FindUnit(user)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(unit), unit with { Budget = unit.Budget with { Disengaged = true } }) };
    }

    // The Raise hook (AR 14.5, AR 16.3; M1-17f-1): sets the user's Raised bit, so its shield part is Armour.RaiseBonus more
    // until the budget is next made fresh (its own turn start, fight start or end). Writes nothing else; the charge was
    // spent with the cost.
    private static GameState Raised(GameState s, UnitId user)
    {
        var unit = s.FindUnit(user)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(unit), unit with { Budget = unit.Budget with { Raised = true } }) };
    }

    // The Onslaught hook (VG 7.3; M1-20b plan call 3): the user's turn holds one more action (Turns.ActionsPerTurn) until
    // the budget is next made fresh. Set, not added to. Writes nothing else, so an open Attack action stays open; the camp
    // spend was marked with the cost.
    private static GameState Onslaught(GameState s, UnitId user)
    {
        var unit = s.FindUnit(user)!;
        return s with { Units = s.Units.SetItem(s.Units.IndexOf(unit), unit with { Budget = unit.Budget with { ExtraActions = 1 } }) };
    }

    /// <summary>
    /// The forced movement <paramref name="ability"/> applies to <paramref name="target"/> on <paramref name="s"/>: none
    /// when the ability is the Shove (<see cref="Armour.ShoveId"/>) and the target's Low Stance is on
    /// (<see cref="Armour.LowStanceOn"/>; AR 14.4; M1-17f-1 lead's call 19), else the ability's
    /// <see cref="AbilityDefinition.ForcedMovement"/>. The id is tested first, so no other ability reads the target's
    /// armour. Read by the ability overload of <see cref="ForcedPlanOf(RulesContext, GameState, UnitId, AbilityDefinition, UnitId)"/>
    /// and by <see cref="Land"/>. Pure.
    /// </summary>
    internal static ImmutableArray<ForcedPart> ForcedPartsOf(
        RulesContext rules, GameState s, AbilityDefinition ability, UnitId target)
    {
        ArgumentNullException.ThrowIfNull(ability);
        return string.Equals(ability.Id, Armour.ShoveId, StringComparison.Ordinal) && Armour.LowStanceOn(rules, s, target)
            ? []
            : ability.ForcedMovement;
    }

    /// <summary>
    /// The plan of <paramref name="ability"/>'s forced move of <paramref name="target"/> on <paramref name="s"/> (M1-13b
    /// plan calls 7 and 8): <see cref="ForcedPlanOf(RulesContext, GameState, UnitId, ImmutableArray{ForcedPart}, UnitId, Nullable{GridPos})"/>
    /// with the ability's forced movement against the target (<see cref="ForcedPartsOf"/>). Pure. <see cref="Land"/>
    /// resolves it, and the opener rule reads the units it would strike (<see cref="AbilityUse.Opens"/>).
    /// </summary>
    internal static ForcedPlan? ForcedPlanOf(
        RulesContext rules, GameState s, UnitId user, AbilityDefinition ability, UnitId target) =>
        ForcedPlanOf(rules, s, user, ForcedPartsOf(rules, s, ability, target), target);

    /// <summary>
    /// The plan of the forced move <paramref name="parts"/> of <paramref name="target"/> on <paramref name="s"/>: caused
    /// by <paramref name="user"/>, from the user's square as it stands (<see cref="ForcedMovement.Plan"/>), a shift ending on
    /// <paramref name="end"/> when one is given (M1-21c). Null when there are no parts (<see cref="ForcedMovement.Plan"/>
    /// refuses an empty list) or the user is gone. Pure.
    /// </summary>
    internal static ForcedPlan? ForcedPlanOf(
        RulesContext rules, GameState s, UnitId user, ImmutableArray<ForcedPart> parts, UnitId target, GridPos? end = null) =>
        parts.IsDefaultOrEmpty || s.FindUnit(user) is not { } holder
            ? null
            : ForcedMovement.Plan(rules, s, user, holder.Pos, target, parts, end);

    // The damage of parts (the record's own, or a weapon plan's; a crit doubling the dice), then the forced movement
    // (M1-13b plan call 8), then the ability's effects on a target that still stands: LandDamage, then, when the target
    // stands, LandRest with the ability's forced movement against the target (ForcedPartsOf), a fresh damage event and no
    // charge.
    private static GameState Land(
        RulesContext rules, GameState s, InFlight use, UnitId target, bool crit, ImmutableArray<GameEvent>.Builder events,
        ImmutableArray<DamagePart> parts)
    {
        bool alive;
        (s, alive) = LandDamage(rules, s, use, target, crit, events, parts);
        if (alive)
        {
            (s, _) = LandRest(
                rules, s, use, target, ForcedPartsOf(rules, s, use.Ability, target), new DamageEvent(TransformUsed: false),
                charge: null, events);
        }

        return s;
    }

    // W 7.5 step 8: the damage of parts (a crit doubling the dice) through Harm. Alive when there were no parts (a record
    // use with no damage goes on to its forced movement and effects) or the run goes on and the target stands.
    private static (GameState Next, bool Alive) LandDamage(
        RulesContext rules, GameState s, InFlight use, UnitId target, bool crit, ImmutableArray<GameEvent>.Builder events,
        ImmutableArray<DamagePart> parts)
    {
        if (parts.IsDefaultOrEmpty)
        {
            return (s, true);
        }

        var (damage, rolled) = Damage.Roll(s, parts, crit);
        events.Add(new DamageRolled(target, damage));
        var (harm, next) = Harm.Deal(rules, rolled, target, damage);
        events.AddRange(harm.Events);
        return (next, next.Ended is null && next.FindUnit(target) is not null);
    }

    // W 7.5 steps 10 and 11: the forced move of `parts` (M1-13b plan call 8: planned once, from the user's square now,
    // before the effects, a shift ending on `end` when one is given, M1-21c; skipped when ForcedPlanOf gives null, or when the
    // verb-moved drop left nothing, so no ForcedMoved is raised: M1-16c-2 lead's call 13), then, on a target that still stands, the ability's
    // effects and then the charge's (a taken onHit ability, M1-16b-2 Task 17), passing the damage event `mark` from one
    // application to the next. A charge with no resolve lands its effects; one with a resolve lands them only through
    // ChargeSave (M1-16e-3 lead's call 15; Review Focus 3), never also as plain effects, so Dazed is applied once.
    // Returns the forced plan (null when there was none) so a weapon landing can read it.
    private static (GameState Next, ForcedPlan? Plan) LandRest(
        RulesContext rules, GameState s, InFlight use, UnitId target, ImmutableArray<ForcedPart> parts, DamageEvent mark,
        AbilityDefinition? charge, ImmutableArray<GameEvent>.Builder events, GridPos? end = null)
    {
        var plan = ForcedPlanOf(rules, s, use.User, parts, target, end);
        if (plan is not null && !(plan.Contributing.IsEmpty && plan.VerbDropped))
        {
            var (moved, next) = ForcedMovement.Resolve(rules, s, plan);
            events.AddRange(moved);
            s = next;
            if (s.Ended is not null || s.FindUnit(target) is null)
            {
                return (s, plan);
            }
        }

        var source = new EffectSource(use.User);
        (s, mark) = ApplyEffects(rules, s, use, target, use.Ability.Effects, source, mark, events);
        if (charge is not null && s.Ended is null && s.FindUnit(target) is not null)
        {
            s = charge.Resolve is null
                ? ApplyEffects(rules, s, use, target, charge.Effects, source, mark, events).Next
                : ChargeSave(rules, s, use, target, charge, mark, events);
        }

        return (s, plan);
    }

    // W 7.5 step 11 for a taken charge with a resolve (M1-16e-3 lead's call 15; Critic S8; Review Focus 3): one save of
    // the charge's SaveResolve (Thunderous: Fortitude) against the user's abilityDifficulty, as Toppled rolls it: an
    // auto-failing target raises SaveAutoFailed and draws nothing; otherwise one d20 and SaveRolled. Then each of the
    // charge's effects, every one a condition record (the load refuses others, Task 2), goes through the CO 9.2 pipeline
    // on the AbilityUse entry, its contest passed unless the save succeeded, with the damage event `mark` passed from one
    // application to the next. The forced movement has already landed (step 10), so a passed save gates the effects only;
    // Decide and Saved are not reused, as they cancel forced movement on a pass. Stops when the run ends or the target
    // is gone.
    private static GameState ChargeSave(
        RulesContext rules, GameState s, InFlight use, UnitId target, AbilityDefinition charge, DamageEvent mark,
        ImmutableArray<GameEvent>.Builder events)
    {
        var save = charge.Resolve is SaveResolve r
            ? r.Save
            : throw new InvalidOperationException($"The charge \"{charge.Id}\" resolves by {charge.Resolve}, not by a save.");
        long difficulty = Effects.Number(rules, s, use.User, "abilityDifficulty");
        bool saved = false;
        if (Conditions.AutoFails(rules, s, target, save))
        {
            events.Add(new SaveAutoFailed(target, save));
        }
        else
        {
            var setup = Contests.PrepareSave(rules, s, target, save, difficulty);
            D20Roll roll;
            (roll, s) = CombatDraw.D20(s, setup.Mode);
            var check = Contests.ResolveCheck(setup, roll);
            events.Add(new SaveRolled(target, check));
            saved = check.Success;
        }

        var source = new EffectSource(use.User);
        foreach (var effect in charge.Effects.IsDefault ? [] : charge.Effects)
        {
            if (rules.FindCondition(effect.Id) is null)
            {
                throw new InvalidOperationException(
                    $"The charge \"{charge.Id}\" has a save, so its effect \"{effect.Id}\" must be a condition record.");
            }

            var (applied, next, outcome, _) = Conditions.Run(
                rules,
                s,
                new ConditionApplication(
                    effect.Id, target, source, ConditionEntry.AbilityUse, ContestPassed: !saved,
                    Value: effect.Value, Worsen: effect.Worsen, Duration: effect.Duration,
                    RecordedDifficulty: difficulty, DamageEvent: mark));
            events.AddRange(applied);
            s = next;
            mark = new DamageEvent(outcome.TransformUsed);
            if (s.Ended is not null || s.FindUnit(target) is null)
            {
                return s;
            }
        }

        return s;
    }

    // Effects on the target, from `source`: a plain effect is applied (EffectApplied); a condition goes through the CO 9.2
    // pipeline with the damage event `mark`, passed from one application to the next and returned (plan call 9: one
    // damage event per use and target). Stops when the run ends or the target is gone.
    private static (GameState Next, DamageEvent Mark) ApplyEffects(
        RulesContext rules, GameState s, InFlight use, UnitId target, ImmutableArray<AbilityEffect> effects, EffectSource source,
        DamageEvent mark, ImmutableArray<GameEvent>.Builder events)
    {
        foreach (var effect in effects.IsDefault ? [] : effects)
        {
            string effectId = effect.Id;
            if (rules.FindCondition(effectId) is null)
            {
                long seq = s.NextEffectSeq;
                s = Effects.Apply(s, effectId, target, source);
                events.Add(new EffectApplied(seq, effectId, target, source));
                continue;
            }

            // Plan call 9: one damage event per (use, target), its transform mark passed from one application to the next.
            var (applied, next, outcome, _) = Conditions.Run(
                rules,
                s,
                new ConditionApplication(
                    effectId, target, source, ConditionEntry.AbilityUse,
                    Value: effect.Value, Worsen: effect.Worsen, Duration: effect.Duration,
                    RecordedDifficulty: RecordedDifficulty(rules, s, use), DamageEvent: mark));
            events.AddRange(applied);
            s = next;
            mark = new DamageEvent(outcome.TransformUsed);
            if (s.Ended is not null || s.FindUnit(target) is null)
            {
                return (s, mark);
            }
        }

        return (s, mark);
    }

    // A passed save (plan call 9): each condition among the effects enters the pipeline with its contest lost, so it is
    // resisted (SavePassed, unless the rider gate or the blocks stop it first with their own reason). Plain effects are
    // not applied.
    private static GameState Saved(
        RulesContext rules, GameState s, InFlight use, UnitId target, ImmutableArray<GameEvent>.Builder events)
    {
        var source = new EffectSource(use.User);
        foreach (var effect in use.Ability.Effects.IsDefault ? [] : use.Ability.Effects)
        {
            if (rules.FindCondition(effect.Id) is null)
            {
                continue;
            }

            var (resisted, next) = Conditions.Apply(
                rules,
                s,
                new ConditionApplication(
                    effect.Id, target, source, ConditionEntry.AbilityUse, ContestPassed: false,
                    Value: effect.Value, Worsen: effect.Worsen, Duration: effect.Duration,
                    RecordedDifficulty: RecordedDifficulty(rules, s, use)));
            events.AddRange(resisted);
            s = next;
        }

        return s;
    }

    /// <summary>
    /// Whether a use was harmful (M1-13a plan call 8), decided from its own <paramref name="useEvents"/>, not from a state:
    /// an <see cref="AttackRolled"/> by the user, a <see cref="SaveRolled"/>, a <see cref="SaveAutoFailed"/> or a
    /// <see cref="DamageDealt"/> against a unit of another faction from <paramref name="user"/>, a <see cref="ForcedMoved"/>
    /// the user caused against one (M1-13b plan call 8), or a
    /// <see cref="ConditionApplied"/> or <see cref="ConditionResisted"/> (an attempted application) of a harmful record
    /// from the user on one, or the user's <see cref="SkillContested"/> of scope <see cref="SkillScope.Target"/> against
    /// one, success or failure (M1-14a plan call 3; Hide and Search are never harmful). A use with no <c>resolve</c> rolls nothing, so its damage and its attempted conditions
    /// count (lead's ruling, Task 4 review).
    /// Factions are judged on <paramref name="before"/>, the state before the use; a unit absent there counts for
    /// nothing. <see cref="EndHidden"/> consumes it (Task 5); internal for its tests.
    /// </summary>
    internal static bool IsHarmful(RulesContext rules, GameState before, UnitId user, ImmutableArray<GameEvent> useEvents)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(before);
        if (before.FindUnit(user) is not { } holder || useEvents.IsDefault)
        {
            return false;
        }

        foreach (var e in useEvents)
        {
            // Events naming an actor count only when the actor is the user. DamageDealt and the save events name none,
            // so they count by target alone: the caller passes exactly the use's own events.
            UnitId? against = e switch
            {
                AttackRolled a when a.Attacker == user => a.Target,
                SaveRolled r => r.Target,
                SaveAutoFailed f => f.Unit,
                DamageDealt d => d.Target,
                ForcedMoved f when f.Causer == user => f.Moved,
                // M1-14a plan call 3: a contest on a unit, won or lost, as a missed attack; Hide and Search never.
                SkillContested c when c.User == user && c.Scope == SkillScope.Target => c.Against,
                ConditionApplied c when c.Source.Unit == user && IsHarmfulRecord(rules, c.ConditionId) => c.Holder,
                ConditionResisted c when c.Source.Unit == user && IsHarmfulRecord(rules, c.ConditionId) => c.Holder,
                _ => null,
            };
            if (against is { } unit && before.FindUnit(unit) is { } other && other.Faction != holder.Faction)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsHarmfulRecord(RulesContext rules, string conditionId) =>
        rules.FindCondition(conditionId) is { Polarity: ConditionPolarity.Harmful };

    // Plan call 8: a save ability records the use's save DC, captured at the lock; any other the user's abilityDifficulty
    // now.
    private static long RecordedDifficulty(RulesContext rules, GameState s, InFlight use) =>
        use.Ability.Resolve is SaveResolve ? use.Difficulty : Effects.Number(rules, s, use.User, "abilityDifficulty");
}
