using System;
using System.Collections.Immutable;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;

namespace Dungeon.Core.AbilityModel;

using CoreConditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// A unit's policy override for one of its reactions (AB 7.3: "Policies are set per unit, per reaction, and last for the
/// run"; M1-11 plan call 13). A unit's settings are held sorted by <see cref="AbilityId"/> in ordinal order, each once.
/// </summary>
public sealed record ReactionSetting(string AbilityId, ReactionMode Mode);

/// <summary>
/// The attack a reaction window opens on (M1-17e Task 1; AR 10.4): <paramref name="Attacker"/>, the unit rolling (null
/// when none is known); <paramref name="Melee"/>, whether the roll is a close one, which offers Parry
/// (<see cref="WeaponAttack.IsMeleeRoll"/>; never on a resumed window); <paramref name="ReactionAttack"/>, whether the
/// roll is itself a reaction's (owner answer 11), which shuts every tier after Parry (AB 7.3); and <paramref name="Ac"/>,
/// the attack's AC input (<see cref="AcAttack"/>: Pry). <c>default</c> is an attack with none of these, as on an own save.
/// <paramref name="GearShut"/> (M1-17f-2; owner answer OQ2 (b); AR 8.1 rule 6) is the plan's
/// <see cref="AttackPlan.WindowShut"/>: a gear effect applied and the final mode is Disadvantage, so the AC window offers,
/// prompts and spends nothing in any tier.
/// </summary>
internal readonly record struct WindowAttack(UnitId? Attacker, bool Melee, bool ReactionAttack, AcAttack Ac, bool GearShut = false);

/// <summary>
/// What closed a reaction window (M1-17e Task 1; lead's call 5): <paramref name="Id"/>, the reaction that fired
/// (<c>"verb.parry"</c> or an ability id), and <paramref name="By"/>, its reactor, which the caller's
/// <see cref="ReactionTaken"/> names. <c>default</c> is a window in which nothing fired.
/// </summary>
internal readonly record struct WindowFired(string? Id, UnitId? By)
{
    /// <summary>A reaction fired: its AC or save bonus applies to the roll (Floorer reads it, owner answer 36).</summary>
    public bool Warded => Id is not null;

    /// <summary>The reaction that fired is Parry (Binding Parry reads it).</summary>
    public bool Parried => string.Equals(Id, VerbIds.Parry, StringComparison.Ordinal);
}

/// <summary>
/// One candidate of a reaction window (M1-17e Task 4; lead's call 15): the reaction <paramref name="Id"/>
/// (<c>"verb.parry"</c> or an ability id), its reactor <paramref name="By"/>, the <paramref name="Trigger"/> it is taken
/// at, the <paramref name="Mode"/> it is decided by (an "ask me" read as <c>ifItChangesOutcome</c>; <c>never</c> kept,
/// as a candidate that stands but does not fire) and its <paramref name="Bonus"/> to the target's AC. Parry is
/// <c>("verb.parry", target, AttackRoll, mode, WeaponAttack.ParryBonus)</c>; an Interpose is
/// <c>(abilityId, ally, AllyAttackRoll, mode, spec.Bonus)</c> (<see cref="Reactions.AllyCandidates"/>).
/// </summary>
internal readonly record struct WindowCandidate(string Id, UnitId By, ReactionTrigger Trigger, ReactionMode Mode, int Bonus);

/// <summary>
/// Reactions in M1-11 (plan call 11; AB 7.3, 14.3): bonus wards on an attack roll against the holder or on the holder's
/// own save. Since M1-17e a window walks AR 10.4's tiers (<see cref="Window"/>): tier 1, the target's Parry (an attack
/// roll's, read from the held weapon: a verb, not an ability record, M1-16d-1) and then its pool-free reactions with the
/// window's trigger in ability-id order; then, on an attack roll, tier 2, its adjacent allies' Interpose
/// (<see cref="AllyCandidates"/>; M1-17e Task 4), which Pry skips; then tier 3a, its pool-paid ones in ability-id order.
/// An own save walks tier 1 then tier 3a. An illegal candidate is skipped, a legal one is judged by its policy, and the
/// first that fires closes the window. A ward resolves no pipeline, so reactions cannot nest.
/// </summary>
public static class Reactions
{
    /// <summary>
    /// The policy <paramref name="unit"/>'s reaction <paramref name="abilityId"/> follows: the unit's override if it has
    /// one, else the data default (a record with no policy is treated as <see cref="ReactionMode.Never"/>; content cannot
    /// load one, <c>content.ABL145.ReactionHasPolicy</c>). <paramref name="abilityId"/> may also name a reaction verb
    /// (M1-16d-1 lead's calls 2 and 15: Parry's override is keyed by <c>"verb.parry"</c>), whose default is the verb's
    /// data policy; it is read whether or not the unit holds that verb's weapon now (AB 7.3: a setting lasts for the run).
    /// It may also name a property (M1-16e-4 lead's call 12: Kiter's Step's override is keyed by
    /// <c>"prop.kiters_step"</c>), whose default is its <see cref="PropertyDefinition.Reaction"/> policy, or its automatic
    /// gear <see cref="PropertyDefinition.Policy"/> (M1-17f-2: Hailguard; M1-17g-1: Unbowed; M1-17g-2: Adamant), read the
    /// same way.
    /// Throws <see cref="ArgumentException"/> for an unknown unit, an unknown ability, or an ability or property that is
    /// not a reaction (a property with neither a reaction descriptor nor a policy is not one, whatever its effect kinds).
    /// </summary>
    public static ReactionMode Mode(RulesContext rules, GameState s, UnitId unit, string abilityId)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(abilityId);
        var holder = s.FindUnit(unit) ?? throw new ArgumentException($"Unit {unit.Value} is not in the state.", nameof(unit));
        if (rules.FindVerb(abilityId) is { IsReaction: true } verb)
        {
            return ModeOf(holder, abilityId, verb.Policy!.Kind);
        }

        if (rules.FindProperty(abilityId) is { } property)
        {
            var fallback = property.Reaction?.Policy
                ?? property.Policy?.Kind
                ?? throw new ArgumentException($"Property \"{abilityId}\" is not a reaction.", nameof(abilityId));
            return ModeOf(holder, abilityId, fallback);
        }

        var spec = rules.Ability(abilityId).Reaction
            ?? throw new ArgumentException($"Ability \"{abilityId}\" is not a reaction.", nameof(abilityId));
        return ModeOf(holder, abilityId, spec.Policy ?? ReactionMode.Never);
    }

    /// <summary>
    /// Whether <paramref name="verb"/>'s target filter keeps it from answering <paramref name="other"/> (M1-16d-1 lead's
    /// call 11; owner answer 10): the filter is <see cref="VerbTargetFilter.NonMinion"/> and <paramref name="other"/> is a
    /// <see cref="UnitRank.Minion"/>. Read from the verb record before any ask, so a filtered attack never prompts and
    /// spends nothing. False for a verb with no policy, or a unit not in the state. Draws nothing.
    /// </summary>
    internal static bool Filtered(RulesContext rules, GameState s, VerbDefinition verb, UnitId other)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(verb);
        return Filtered(s, verb.Policy, other);
    }

    /// <summary>
    /// Whether <paramref name="policy"/>'s target filter keeps it from answering <paramref name="other"/>: the filter is
    /// <see cref="VerbTargetFilter.NonMinion"/> and <paramref name="other"/> is a <see cref="UnitRank.Minion"/>. A verb's
    /// policy or a gear property's automatic one (M1-17f-2: Hailguard; lead's call 14). False for a null policy, or a unit
    /// not in the state. Draws nothing.
    /// </summary>
    internal static bool Filtered(GameState s, VerbPolicy? policy, UnitId other)
    {
        ArgumentNullException.ThrowIfNull(s);
        return policy is { Filter: VerbTargetFilter.NonMinion } && s.FindUnit(other)?.Rank == UnitRank.Minion;
    }

    /// <summary>
    /// Whether <paramref name="defender"/> may Parry an attack roll by <paramref name="attacker"/> now (M1-16d-1 lead's
    /// calls 2, 9, 11 and 13; owner answer 10): the attacker is in the state and of another faction, the defender's
    /// reaction is unused this turn, no held effect sets <c>noReaction</c>, it has a Parry weapon it can use
    /// (<see cref="WeaponAttack.GuardVerb"/>), and Parry's filter does not keep it from answering the attacker
    /// (<see cref="Filtered(RulesContext, GameState, VerbDefinition, UnitId)"/>: never a minion). Whether the roll is a
    /// close one is the caller's (<see cref="Window"/>'s <c>melee</c>). Read by the window and, from Task 11, by the
    /// preview. Draws nothing.
    /// </summary>
    internal static bool ParryOffered(RulesContext rules, GameState s, UnitId defender, UnitId attacker)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        var holder = s.FindUnit(defender) ?? throw new ArgumentException($"Unit {defender.Value} is not in the state.", nameof(defender));
        if (s.FindUnit(attacker) is not { } other || other.Faction == holder.Faction
            || holder.Budget.ReactionUsed || CoreConditions.HasFlag(rules, s, defender, CoreConditions.NoReactionFlag))
        {
            return false;
        }

        return WeaponAttack.GuardVerb(rules, s, defender, VerbIds.Parry) is { } parry && !Filtered(rules, s, parry, attacker);
    }

    /// <summary>
    /// Whether <paramref name="holder"/> may Receive <paramref name="mover"/> where they stand now (M1-16d-2 lead's calls
    /// 5 and 7; owner answer 10): the mover is in the state and of another faction, the holder's reaction is unused this
    /// turn, no held effect sets <c>noReaction</c>, the holder has a Receive weapon at their distance
    /// (<see cref="WeaponAttack.ReceiveWeapon"/>), and Receive's filter does not keep it from answering the mover
    /// (<see cref="Filtered(RulesContext, GameState, VerbDefinition, UnitId)"/>: never a minion, so a minion never
    /// prompts and spends nothing). Whether the mover entered the zone from outside, the sight test and the exemptions
    /// are <c>Threat.Receives</c>'s. Reads no policy and draws nothing. Throws <see cref="ArgumentException"/> for a
    /// holder not in the state.
    /// </summary>
    internal static bool ReceiveOffered(RulesContext rules, GameState s, UnitId holder, UnitId mover)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        var self = s.FindUnit(holder) ?? throw new ArgumentException($"Unit {holder.Value} is not in the state.", nameof(holder));
        if (s.FindUnit(mover) is not { } other || other.Faction == self.Faction
            || self.Budget.ReactionUsed || CoreConditions.HasFlag(rules, s, holder, CoreConditions.NoReactionFlag))
        {
            return false;
        }

        return WeaponAttack.ReceiveWeapon(rules, s, holder, GridPos.Distance(self.Pos, other.Pos)) is not null
            && !Filtered(rules, s, rules.FindVerb(VerbIds.Receive)!, mover);
    }

    /// <summary>
    /// Whether <paramref name="ally"/> may Interpose for <paramref name="target"/> against an attack roll by
    /// <paramref name="attacker"/> now (M1-17e Task 4; AR 10.3, AR 10.4 tier 2; lead's call 3): the attacker is in the
    /// state and of another faction from the target; the ally is in the state, is not the target, is of the target's
    /// faction and stands at distance 1 from it on this state; and it holds at least one pool-free
    /// <see cref="ReactionTrigger.AllyAttackRoll"/> reaction that is <see cref="Legal"/> now (its reaction unused, no
    /// <c>noReaction</c>). No sight, shield or Hidden gate. Policy-free (an Interposer on <c>never</c> is offered) and
    /// draws nothing. Throws <see cref="ArgumentException"/> for a target not in the state.
    /// </summary>
    internal static bool InterposeOffered(RulesContext rules, GameState s, UnitId ally, UnitId target, UnitId attacker)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        var defended = s.FindUnit(target) ?? throw new ArgumentException($"Unit {target.Value} is not in the state.", nameof(target));
        if (s.FindUnit(attacker) is not { } other || other.Faction == defended.Faction
            || s.FindUnit(ally) is not { } holder || holder.Id == defended.Id || holder.Faction != defended.Faction
            || GridPos.Distance(holder.Pos, defended.Pos) != 1)
        {
            return false;
        }

        foreach (var id in holder.Abilities)
        {
            if (Interposing(rules, s, holder, id) is not null)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Tier 2 of the window on <paramref name="target"/> against an attack roll by <paramref name="attacker"/>, in walk
    /// order (M1-17e Task 4; lead's calls 2, 3 and 15): the units <see cref="InterposeOffered"/> holds for, by ascending id
    /// (<see cref="GameState.Units"/> is kept sorted by id), then each one's legal pool-free
    /// <see cref="ReactionTrigger.AllyAttackRoll"/> reactions in ability-id order. Each candidate's mode is the unit's
    /// setting or the record default, an "ask me" read as <c>ifItChangesOutcome</c> (owner answer OQ2: no prompt until
    /// M2); <c>never</c> is kept. Empty when the attacker is absent or of the target's faction. The one tier-2 list: the
    /// window and <see cref="WeaponAttack.Plan"/>'s <see cref="AttackPlan.PriedInterpose"/> both read it. Draws nothing.
    /// </summary>
    internal static ImmutableArray<WindowCandidate> AllyCandidates(RulesContext rules, GameState s, UnitId target, UnitId attacker)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        var candidates = ImmutableArray.CreateBuilder<WindowCandidate>();
        foreach (var unit in s.Units)
        {
            if (!InterposeOffered(rules, s, unit.Id, target, attacker))
            {
                continue;
            }

            foreach (var id in unit.Abilities)
            {
                if (Interposing(rules, s, unit, id) is { Reaction: { } spec })
                {
                    var mode = ModeOf(unit, id, spec.Policy ?? ReactionMode.Never);
                    candidates.Add(new WindowCandidate(
                        id, unit.Id, ReactionTrigger.AllyAttackRoll,
                        mode == ReactionMode.AskMe ? ReactionMode.IfItChangesOutcome : mode, spec.Bonus));
                }
            }
        }

        return candidates.ToImmutable();
    }

    // `holder`'s ability `id` when it is a pool-free AllyAttackRoll reaction that is legal now (M1-17e Task 4), else null.
    private static AbilityDefinition? Interposing(RulesContext rules, GameState s, Unit holder, string id) =>
        rules.FindAbility(id) is { Reaction.Trigger: ReactionTrigger.AllyAttackRoll, Pool: null } ability && Legal(rules, s, holder, ability)
            ? ability
            : null;

    /// <summary>
    /// Whether a guard verb on <paramref name="mode"/> fires on <paramref name="roll"/> against <paramref name="setup"/>
    /// with <paramref name="bonus"/> to the target (M1-16d-1 lead's call 14): <see cref="ReactionMode.Always"/> fires;
    /// <see cref="ReactionMode.IfItChangesOutcome"/> fires when the roll hits <paramref name="setup"/> and misses it with
    /// the bonus (a natural 20 hits both, so it never fires); every other mode does not. The same outcome compare as an
    /// ability ward's. Draws nothing.
    /// </summary>
    internal static bool GuardFires(ReactionMode mode, ContestSetup setup, D20Roll roll, int bonus) => mode switch
    {
        ReactionMode.Always => true,
        ReactionMode.IfItChangesOutcome => ChangesOutcome(setup, roll, ReactionTrigger.AttackRoll, bonus),
        _ => false,
    };

    /// <summary>
    /// Whether <paramref name="t"/> is a window whose reaction bonus raises the target's AC (an attack roll's) rather than
    /// a save's bonus. M1-17e lead's call 1.
    /// </summary>
    internal static bool IsAcWindow(ReactionTrigger t) => t is ReactionTrigger.AttackRoll or ReactionTrigger.AllyAttackRoll;

    /// <summary>
    /// The window for <paramref name="trigger"/> on <paramref name="target"/>, opened after the d20 is drawn and before
    /// the outcome is decided (plan calls 10 to 12), walked in AR 10.4's tiers (M1-17e Task 1; lead's call 2).
    /// <para>
    /// Tier 1 first. On an attack roll by <paramref name="attack"/>'s attacker that is <see cref="WindowAttack.Melee"/>
    /// (<see cref="WeaponAttack.IsMeleeRoll"/>: Parry's <c>melee</c> delivery is the incoming roll's, owner answer 14; a
    /// shield bash is one), with no <paramref name="after"/>, Parry is walked when it is offered (<see cref="ParryOffered"/>;
    /// M1-16d-1 lead's call 12). It fires by its policy (<see cref="Mode"/> of <c>"verb.parry"</c>,
    /// <see cref="GuardFires"/> with <see cref="WeaponAttack.ParryBonus"/>). An "ask me" Parry of a party unit stops the
    /// walk and is returned as <c>Ask</c> (<c>"verb.parry"</c>), the state and setup untouched, as an asked ward is; on a
    /// <see cref="WindowAttack.ReactionAttack"/>, or for a non-party unit, it is read as <c>ifItChangesOutcome</c> (lead's
    /// call 22). Firing is the Parry take
    /// (<see cref="Take(RulesContext, GameState, UnitId, string, ReactionTrigger, ContestSetup)"/>) and closes the
    /// window. On a reaction attack (owner answer 11, lead's call 16; AB 7.3) the walk ends there. Then tier 1's ability
    /// wards: the target's reactions with that trigger and no pool, in ability-id order.
    /// </para>
    /// <para>
    /// Tier 2 (M1-17e Task 4; AR 10.3, 10.4): on an attack roll by a known attacker whose attack is not Pry's
    /// (<see cref="WindowAttack.Ac"/>; AR:1120, "Pry ignores Interpose", lead's call 4), the first candidate of
    /// <see cref="AllyCandidates"/> that fires by its mode (<see cref="GuardFires"/> with its bonus) is taken
    /// (<see cref="Take(RulesContext, GameState, UnitId, string, ReactionTrigger, ContestSetup)"/> at
    /// <see cref="ReactionTrigger.AllyAttackRoll"/>, its reactor the ally) and closes the window. An ally never asks.
    /// Then tier 3a: the target's reactions with that trigger that spend a pool, in ability-id order. An own save walks
    /// tier 1's wards then tier 3a.
    /// </para>
    /// <para>
    /// <paramref name="after"/> is the candidate an "ask me" answer declined, and the resume cursor is derived from its
    /// pool (no frame field): after <c>"verb.parry"</c> tier 1's wards are walked from their start, then tier 2; after a
    /// pool-free id tier 1 goes on after it, then tier 2, then tier 3a from its start; after a pool-paid id only tier 3a
    /// goes on, after it. A resumed weapon attack's <paramref name="attack"/> carries its replanned AC input, so Pry's
    /// skip survives a resume (lead's call 18).
    /// </para>
    /// <para>
    /// Each ward is checked for legality first (<see cref="Legal"/>): the reaction unused this turn, no held effect
    /// setting <c>noReaction</c> (M1-13a plan call 5), and its pool, if any, spendable (<see cref="Pools.CheckSpend"/>:
    /// enough left, and the camp rule); an illegal candidate is skipped, not judged and not spent. A legal one on
    /// <c>askMe</c> (a party unit's only; AB 7.3) stops the walk and is returned as <c>Ask</c>, with the state and setup
    /// untouched: the caller suspends the use on it. Otherwise it fires by its policy (<see cref="Mode"/>):
    /// <c>always</c>; <c>never</c> does not; <c>whilePoolAtLeastHalf</c> while the pool's current is at least
    /// <c>ceil(max / 2)</c>; <c>ifItChangesOutcome</c> when the bonus, judged on <paramref name="roll"/> already drawn,
    /// turns a hit into a miss or a failed save into a success. Firing is
    /// <see cref="Take(RulesContext, GameState, UnitId, string, ReactionTrigger, ContestSetup)"/> and closes the window.
    /// </para>
    /// <para>
    /// The gear skip (M1-17f-2; owner answer OQ2 (b); AR 8.1 rule 6, AR 10.4 step 1): on an AC window
    /// (<see cref="IsAcWindow"/>) whose <paramref name="attack"/> is <see cref="WindowAttack.GearShut"/>, the walk returns
    /// before Parry: no candidate of any tier (Parry, the wards, an ally's Interpose, tier 3a) is offered, prompted or
    /// spent. An own save never reads it.
    /// </para>
    /// Returns what fired as a <see cref="WindowFired"/> (<c>default</c> when nothing did), its reactor named. Draws
    /// nothing and raises no event: the caller raises <see cref="ReactionTaken"/> for the fired id, or the decision for
    /// the asked one.
    /// </summary>
    internal static (WindowFired Fired, string? Ask, ContestSetup Setup, GameState Next) Window(
        RulesContext rules, GameState s, UnitId target, ReactionTrigger trigger, ContestSetup setup, D20Roll roll,
        WindowAttack attack, string? after = null)
    {
        var holder = s.FindUnit(target)
            ?? throw new InvalidOperationException($"Unit {target.Value} is not in the state; no window can open on it.");

        // M1-17f-2 (OQ2 (b); AR 8.1 rule 6, AR 10.4 step 1): no candidate of any tier is offered, prompted or spent.
        if (IsAcWindow(trigger) && attack.GearShut) { return (default, null, setup, s); }

        if (trigger == ReactionTrigger.AttackRoll && attack.Melee && after is null && attack.Attacker is { } a
            && ParryOffered(rules, s, target, a))
        {
            var mode = Mode(rules, s, target, VerbIds.Parry);
            if (mode == ReactionMode.AskMe)
            {
                // M1-16d-1 lead's call 22: a party unit is asked, except on a reaction attack (owner answer 11: decided
                // automatically there); otherwise, and for a non-party unit, "ask me" is decided as ifItChangesOutcome.
                if (!attack.ReactionAttack && holder.Faction == Faction.Party)
                {
                    return (default, VerbIds.Parry, setup, s);
                }

                mode = ReactionMode.IfItChangesOutcome;
            }

            if (GuardFires(mode, setup, roll, WeaponAttack.ParryBonus))
            {
                var (warded, next) = Take(rules, s, target, VerbIds.Parry, trigger, setup);
                return (new WindowFired(VerbIds.Parry, target), null, warded, next);
            }
        }

        if (attack.ReactionAttack)
        {
            return (default, null, setup, s);
        }

        // The resume cursor (M1-17e Task 1): the asked candidate's pool decides the tier it was in.
        string? asked = after is not null && !string.Equals(after, VerbIds.Parry, StringComparison.Ordinal) ? after : null;
        bool resumeIn3a = asked is not null && rules.FindAbility(asked)?.Pool is not null;
        if (!resumeIn3a && WardTier(rules, s, holder, trigger, setup, roll, poolPaid: false, asked) is { } tier1)
        {
            return tier1;
        }

        // Tier 2 (M1-17e Task 4): the adjacent allies' Interpose on an attack roll, which Pry skips (lead's call 4).
        if (!resumeIn3a && trigger == ReactionTrigger.AttackRoll && !attack.Ac.Pry && attack.Attacker is { } attacker)
        {
            foreach (var c in AllyCandidates(rules, s, target, attacker))
            {
                if (GuardFires(c.Mode, setup, roll, c.Bonus))
                {
                    var (interposed, next) = Take(rules, s, c.By, c.Id, ReactionTrigger.AllyAttackRoll, setup);
                    return (new WindowFired(c.Id, c.By), null, interposed, next);
                }
            }
        }

        return WardTier(rules, s, holder, trigger, setup, roll, poolPaid: true, resumeIn3a ? asked : null)
            ?? (default, null, setup, s);
    }

    // One tier of the target's own ability wards (M1-17e Task 1): its reactions with the trigger whose pool is or is not
    // set (poolPaid), in ability-id order, starting after `from`. Legal, then the party ask-me return, then Fires, then
    // Take; null when none asks or fires.
    private static (WindowFired Fired, string? Ask, ContestSetup Setup, GameState Next)? WardTier(
        RulesContext rules, GameState s, Unit holder, ReactionTrigger trigger, ContestSetup setup, D20Roll roll, bool poolPaid,
        string? from)
    {
        foreach (var id in holder.Abilities)
        {
            if (from is not null && string.CompareOrdinal(id, from) <= 0)
            {
                continue;
            }

            if (rules.FindAbility(id) is not { Reaction: { } spec } ability || spec.Trigger != trigger
                || (ability.Pool is not null) != poolPaid)
            {
                continue;
            }

            if (!Legal(rules, s, holder, ability))
            {
                continue;
            }

            if (ModeOf(holder, id, spec.Policy ?? ReactionMode.Never) == ReactionMode.AskMe && holder.Faction == Faction.Party)
            {
                return (default, id, setup, s);
            }

            if (!Fires(rules, s, holder, ability, spec, setup, roll))
            {
                continue;
            }

            var (warded, next) = Take(rules, s, holder.Id, id, trigger, setup);
            return (new WindowFired(id, holder.Id), null, warded, next);
        }

        return null;
    }

    /// <summary>
    /// Fires <paramref name="defender"/>'s reaction <paramref name="abilityId"/> at the <paramref name="trigger"/> window
    /// (plan calls 11 and 12): sets <see cref="TurnBudget.ReactionUsed"/>, pays the pool through <see cref="Pools.Spend"/>
    /// (which sets <see cref="TurnBudget.CampSpent"/> for a camp pool) and adds the bonus to <paramref name="setup"/> (the
    /// attack's target, or the save's bonus). Throws <see cref="InvalidOperationException"/> when the defender is gone,
    /// does not hold the ability, the ability is not a reaction with that trigger, or it is not legal now. Draws nothing
    /// and raises no event. <paramref name="abilityId"/> <c>"verb.parry"</c> is the Parry take (M1-16d-1): it sets
    /// <see cref="TurnBudget.ReactionUsed"/> and adds <see cref="WeaponAttack.ParryBonus"/> to the target; it throws
    /// unless the trigger is an attack roll and the defender has a usable Parry weapon, its reaction unused and no
    /// <c>noReaction</c>.
    /// </summary>
    internal static (ContestSetup Setup, GameState Next) Take(
        RulesContext rules, GameState s, UnitId defender, string abilityId, ReactionTrigger trigger, ContestSetup setup)
    {
        ArgumentNullException.ThrowIfNull(abilityId);
        if (string.Equals(abilityId, VerbIds.Parry, StringComparison.Ordinal))
        {
            return (WithBonus(setup, trigger, WeaponAttack.ParryBonus), TakeParry(rules, s, defender, trigger));
        }

        var next = Take(rules, s, defender, abilityId, trigger, out var spec);
        return (WithBonus(setup, trigger, spec.Bonus), next);
    }

    // The Parry take (M1-16d-1 lead's calls 2 and 14): ReactionUsed set; no pool, and no VerbFired (the caller raises
    // ReactionTaken with "verb.parry"). Throws as at M1-16d-1, in the same order and words: a defender not in the state
    // (TakeGuard's), then a trigger that is not an attack roll or no usable Parry weapon, then a used reaction or
    // noReaction (TakeGuard's). The attacker-side checks are ParryOffered's, in the window.
    private static GameState TakeParry(RulesContext rules, GameState s, UnitId defender, ReactionTrigger trigger)
    {
        if (s.FindUnit(defender) is not null
            && (trigger != ReactionTrigger.AttackRoll || WeaponAttack.GuardHand(rules, s, defender, VerbIds.Parry) is null))
        {
            throw new InvalidOperationException($"Unit {defender.Value} cannot Parry on a {trigger} window.");
        }

        return TakeGuard(rules, s, defender, VerbIds.Parry);
    }

    /// <summary>
    /// Takes <paramref name="unit"/>'s guard verb <paramref name="verbId"/> (Parry or Receive; M1-16d-2 lead's call 11):
    /// sets <see cref="TurnBudget.ReactionUsed"/>; pays no pool and raises no event (the caller raises
    /// <see cref="ReactionTaken"/> with the verb id). Throws <see cref="InvalidOperationException"/>, in this order, when the
    /// unit is not in the state, when it has no usable hand for the verb (<see cref="WeaponAttack.GuardHand"/>), and when
    /// its reaction is used or a held effect sets <c>noReaction</c>. The other-side checks (faction, filter, distance) are
    /// the offer's (<see cref="ParryOffered"/>, <see cref="ReceiveOffered"/>). Draws nothing.
    /// </summary>
    internal static GameState TakeGuard(RulesContext rules, GameState s, UnitId unit, string verbId)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(verbId);
        var holder = s.FindUnit(unit)
            ?? throw new InvalidOperationException($"Unit {unit.Value} is not in the state; it cannot react.");
        if (WeaponAttack.GuardHand(rules, s, unit, verbId) is null)
        {
            throw new InvalidOperationException($"Unit {unit.Value} has no usable \"{verbId}\" weapon.");
        }

        if (holder.Budget.ReactionUsed || CoreConditions.HasFlag(rules, s, unit, CoreConditions.NoReactionFlag))
        {
            throw new InvalidOperationException($"Unit {unit.Value} cannot take \"{verbId}\" now: its reaction is used or denied.");
        }

        return s with
        {
            Units = s.Units.SetItem(s.Units.IndexOf(holder), holder with { Budget = holder.Budget with { ReactionUsed = true } }),
        };
    }

    /// <summary>
    /// Takes <paramref name="reactor"/>'s reaction <paramref name="abilityId"/> at <paramref name="trigger"/> with no
    /// setup to add a bonus to (an opportunity attack, M1-14b plan call 5): sets <see cref="TurnBudget.ReactionUsed"/> and
    /// pays the pool, as the other overload does, with the same throws. Draws nothing and raises no event.
    /// </summary>
    internal static GameState Take(RulesContext rules, GameState s, UnitId reactor, string abilityId, ReactionTrigger trigger) =>
        Take(rules, s, reactor, abilityId, trigger, out _);

    private static GameState Take(
        RulesContext rules, GameState s, UnitId defender, string abilityId, ReactionTrigger trigger, out ReactionSpec taken)
    {
        var unit = s.FindUnit(defender)
            ?? throw new InvalidOperationException($"Unit {defender.Value} is not in the state; it cannot react.");
        if (unit.Abilities.IndexOf(abilityId, StringComparer.Ordinal) < 0
            || rules.FindAbility(abilityId) is not { Reaction: { } spec } ability
            || spec.Trigger != trigger)
        {
            throw new InvalidOperationException($"Unit {defender.Value} holds no {trigger} reaction \"{abilityId}\".");
        }

        if (!Legal(rules, s, unit, ability))
        {
            throw new InvalidOperationException($"Unit {defender.Value} cannot take \"{abilityId}\" now: it is used or its pool cannot pay.");
        }

        s = s with
        {
            Units = s.Units.SetItem(s.Units.IndexOf(unit), unit with { Budget = unit.Budget with { ReactionUsed = true } }),
        };
        if (ability.Pool is { } pool)
        {
            var (ok, spent) = Pools.Spend(rules, s, defender, pool.PoolId, pool.Count);
            if (!ok)
            {
                throw new InvalidOperationException($"Unit {defender.Value} cannot pay the pool of \"{abilityId}\"; legality should have skipped it.");
            }

            s = spent;
        }

        taken = spec;
        return s;
    }

    /// <summary>
    /// Whether <paramref name="holder"/> may take <paramref name="ability"/> now (AB 7.3 and armour 10.4; M1-13a plan call
    /// 5): its reaction unused this turn, no held effect setting <c>noReaction</c>, and the ability's pool, if any,
    /// spendable under the camp rule (<see cref="Pools.CheckSpend"/>). Draws nothing.
    /// </summary>
    internal static bool Legal(RulesContext rules, GameState s, Unit holder, AbilityDefinition ability) =>
        !holder.Budget.ReactionUsed
        && !CoreConditions.HasFlag(rules, s, holder.Id, CoreConditions.NoReactionFlag)
        && (ability.Pool is not { } pool || Pools.CheckSpend(rules, s, holder.Id, pool.PoolId, pool.Count) == CommandError.None);

    private static bool Fires(
        RulesContext rules, GameState s, Unit holder, AbilityDefinition ability, ReactionSpec spec, ContestSetup setup, D20Roll roll)
    {
        switch (ModeOf(holder, ability.Id, spec.Policy ?? ReactionMode.Never))
        {
            case ReactionMode.Always:
                return true;

            case ReactionMode.WhilePoolAtLeastHalf:
                return PoolAtLeastHalf(rules, s, holder, ability);

            case ReactionMode.IfItChangesOutcome:
                return ChangesOutcome(setup, roll, spec.Trigger, spec.Bonus);

            // "Ask me" never fires on its own: Window asks a party unit first, and a non-party unit has no prompt.
            case ReactionMode.AskMe:
            case ReactionMode.Never:
            default:
                return false;
        }
    }

    /// <summary>
    /// The <see cref="ReactionMode.WhilePoolAtLeastHalf"/> test (AB 7.3): <paramref name="ability"/> spends a pool and
    /// <paramref name="holder"/>'s current of it is at least <c>ceil(max / 2)</c>. False for an ability with no pool.
    /// </summary>
    internal static bool PoolAtLeastHalf(RulesContext rules, GameState s, Unit holder, AbilityDefinition ability)
    {
        if (ability.Pool is not { } pool)
        {
            return false;
        }

        long max = Pools.Max(rules, s, holder.Id, pool.PoolId);
        return Pools.Current(rules, s, holder.Id, pool.PoolId) >= IntMath.FloorDiv(checked(max + 1), 2);
    }

    /// <summary>
    /// The <see cref="ReactionMode.WhilePoolAtLeastHalf"/> test for a property reaction (M1-16e-4 lead's call 12; Critic
    /// B2): <paramref name="payer"/>'s current <paramref name="propertyId"/> is at least <c>ceil(max / 2)</c>, the
    /// rounding <see cref="PoolAtLeastHalf"/> uses. False when the item declares no such pool (its maximum is null).
    /// </summary>
    internal static bool PropertyPoolAtLeastHalf(RulesContext rules, GameState s, ItemInstance payer, string propertyId)
    {
        if (ItemPools.Max(rules, s, payer, propertyId) is not { } max)
        {
            return false;
        }

        return ItemPools.Current(rules, s, payer, propertyId) >= IntMath.FloorDiv(checked(max + 1), 2);
    }

    // The ifItChangesOutcome test, shared by ability wards (Fires) and guard verbs (GuardFires): the bonus, judged on the
    // roll already drawn, turns a hit into a miss (an attack roll) or a failed save into a success.
    private static bool ChangesOutcome(ContestSetup setup, D20Roll roll, ReactionTrigger trigger, int bonus)
    {
        var with = WithBonus(setup, trigger, bonus);
        return IsAcWindow(trigger)
            ? Contests.ResolveAttack(setup, roll).Hit && !Contests.ResolveAttack(with, roll).Hit
            : !Contests.ResolveCheck(setup, roll).Success && Contests.ResolveCheck(with, roll).Success;
    }

    private static ContestSetup WithBonus(ContestSetup setup, ReactionTrigger trigger, int bonus) =>
        IsAcWindow(trigger)
            ? setup with { Target = checked(setup.Target + bonus) }
            : setup with { Bonus = checked(setup.Bonus + bonus) };

    // The unit's override for the reaction (an ability id or a reaction verb id), else the fallback (the data default).
    private static ReactionMode ModeOf(Unit holder, string abilityId, ReactionMode fallback)
    {
        foreach (var setting in holder.Reactions)
        {
            if (string.Equals(setting.AbilityId, abilityId, StringComparison.Ordinal))
            {
                return setting.Mode;
            }
        }

        return fallback;
    }

    /// <summary>
    /// <paramref name="settings"/> with <paramref name="abilityId"/>'s mode set to <paramref name="mode"/>: an existing
    /// setting replaced, a new one placed in ordinal order.
    /// </summary>
    internal static ImmutableArray<ReactionSetting> With(ImmutableArray<ReactionSetting> settings, string abilityId, ReactionMode mode)
    {
        var builder = ImmutableArray.CreateBuilder<ReactionSetting>(settings.Length + 1);
        bool placed = false;
        foreach (var setting in settings)
        {
            int c = string.CompareOrdinal(setting.AbilityId, abilityId);
            if (c == 0)
            {
                continue;
            }

            if (c > 0 && !placed)
            {
                builder.Add(new ReactionSetting(abilityId, mode));
                placed = true;
            }

            builder.Add(setting);
        }

        if (!placed)
        {
            builder.Add(new ReactionSetting(abilityId, mode));
        }

        return builder.ToImmutable();
    }

    /// <summary>
    /// Whether <paramref name="unit"/> may set <paramref name="abilityId"/>'s policy to <paramref name="mode"/> (plan call
    /// 13): <see cref="CommandError.UnknownUnit"/>, <see cref="CommandError.UnknownAbility"/> (the unit does not hold it,
    /// or the rules have no such ability), <see cref="CommandError.NotAReaction"/>, and
    /// <see cref="CommandError.AskMeIsPartyOnly"/> for <see cref="ReactionMode.AskMe"/> on a non-party unit (AB 7.3:
    /// monsters have no "ask me"), and <see cref="CommandError.PolicyNeedsPool"/> for
    /// <see cref="ReactionMode.WhilePoolAtLeastHalf"/> on a reaction with no pool (it could never fire), and
    /// <see cref="CommandError.PolicyNeedsRoll"/> for <see cref="ReactionMode.IfItChangesOutcome"/> on a
    /// <see cref="ReactionTrigger.LeaveZone"/> reaction (M1-14b plan call 1: the policy needs a roll to judge), in that
    /// order. A snapshot cannot refuse the last two on load, since it does not know an ability's pool or trigger
    /// without the rules. A verb id (M1-16d-1 lead's call 15) is checked after <see cref="CommandError.UnknownUnit"/>:
    /// <see cref="CommandError.NotAReaction"/> unless the verb is a reaction of a built wave, then
    /// <see cref="CommandError.AskMeIsPartyOnly"/>, <see cref="CommandError.PolicyNeedsPool"/> for
    /// <see cref="ReactionMode.WhilePoolAtLeastHalf"/> (no verb spends a pool), and
    /// <see cref="CommandError.PolicyNeedsRoll"/> for <see cref="ReactionMode.IfItChangesOutcome"/> on an
    /// <see cref="VerbTrigger.EnemyEntersZone"/> verb. A reaction verb is accepted whether or not the unit holds its
    /// weapon now (AB 7.3: a setting lasts for the run). A property id (M1-16e-4 lead's call 12) is checked after the
    /// verb branch: <see cref="CommandError.NotAReaction"/> unless the property has a reaction descriptor or an automatic
    /// gear policy (M1-17f-2: Hailguard, whose "ask me" is decided as <see cref="ReactionMode.Always"/>, owner answer OQ3;
    /// M1-17g-1: Unbowed, likewise, owner answer OQ2 (a); M1-17g-2: Adamant, likewise)
    /// and is of a built wave, then <see cref="CommandError.AskMeIsPartyOnly"/>, <see cref="CommandError.PolicyNeedsPool"/> for
    /// <see cref="ReactionMode.WhilePoolAtLeastHalf"/> on a record with no pool, and
    /// <see cref="CommandError.PolicyNeedsRoll"/> for <see cref="ReactionMode.IfItChangesOutcome"/> (a property reaction
    /// has no roll; a gear policy is decided before the roll). Like a verb's, it is accepted whether or not the unit holds the item now.
    /// </summary>
    internal static CommandError CheckSetting(RulesContext rules, GameState s, UnitId unit, string abilityId, ReactionMode mode)
    {
        if (s.FindUnit(unit) is not { } holder)
        {
            return CommandError.UnknownUnit;
        }

        if (abilityId is not null && rules.FindVerb(abilityId) is { } verb)
        {
            return CheckVerbSetting(holder, verb, mode);
        }

        if (abilityId is not null && rules.FindProperty(abilityId) is { } property)
        {
            return CheckPropertySetting(holder, property, mode);
        }

        if (abilityId is null || holder.Abilities.IndexOf(abilityId, StringComparer.Ordinal) < 0 || rules.FindAbility(abilityId) is not { } ability)
        {
            return CommandError.UnknownAbility;
        }

        if (ability.Reaction is null)
        {
            return CommandError.NotAReaction;
        }

        if (mode == ReactionMode.AskMe && holder.Faction != Faction.Party)
        {
            return CommandError.AskMeIsPartyOnly;
        }

        if (mode == ReactionMode.WhilePoolAtLeastHalf && ability.Pool is null)
        {
            return CommandError.PolicyNeedsPool;
        }

        return mode == ReactionMode.IfItChangesOutcome && ability.Reaction.Trigger == ReactionTrigger.LeaveZone
            ? CommandError.PolicyNeedsRoll
            : CommandError.None;
    }

    // CheckSetting's property branch, in the order of M1-16e-4 lead's call 12.
    private static CommandError CheckPropertySetting(Unit holder, PropertyDefinition property, ReactionMode mode)
    {
        if ((property.Reaction is null && property.Policy is null) || Waves.IsInert(property.Wave))
        {
            return CommandError.NotAReaction;
        }

        if (mode == ReactionMode.AskMe && holder.Faction != Faction.Party)
        {
            return CommandError.AskMeIsPartyOnly;
        }

        if (mode == ReactionMode.WhilePoolAtLeastHalf && property.Pool is null)
        {
            return CommandError.PolicyNeedsPool;
        }

        return mode == ReactionMode.IfItChangesOutcome ? CommandError.PolicyNeedsRoll : CommandError.None;
    }

    // CheckSetting's verb branch, in the order of lead's call 15.
    private static CommandError CheckVerbSetting(Unit holder, VerbDefinition verb, ReactionMode mode)
    {
        if (!verb.IsReaction || Waves.IsInert(verb.Wave))
        {
            return CommandError.NotAReaction;
        }

        if (mode == ReactionMode.AskMe && holder.Faction != Faction.Party)
        {
            return CommandError.AskMeIsPartyOnly;
        }

        if (mode == ReactionMode.WhilePoolAtLeastHalf)
        {
            return CommandError.PolicyNeedsPool;
        }

        return mode == ReactionMode.IfItChangesOutcome && verb.Trigger == VerbTrigger.EnemyEntersZone
            ? CommandError.PolicyNeedsRoll
            : CommandError.None;
    }
}
