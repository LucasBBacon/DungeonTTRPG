using System;
using System.Collections.Immutable;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;

namespace Dungeon.Core.Conditions;

/// <summary>
/// The CO 9.2 step-2 guards, in M1-12b plan call 13's order. <see cref="Guards.Check"/> runs them up to a given one:
/// the whole list at step 2 and at the step-7 re-check (Task 6), the first four at the step-6 dry run (Task 8).
/// </summary>
internal enum Guard
{
    /// <summary>1: a hard-like application on a Steeled holder (CO 7.2).</summary>
    Steeled,

    /// <summary>2: a hard-like application on a holder already under hard control (CO 6.6).</summary>
    Exclusivity,

    /// <summary>3: a hostile hard-like application on a party holder, gated by floor and source rank (CO 7.2).</summary>
    DepthGate,

    /// <summary>
    /// 4: a party holder and terms that break the party-facing band (plan call 7; CO 5.3): the duration override when one
    /// is given (a relation's, M1-12b Task 8), else the record's in-combat duration.
    /// </summary>
    PartyFacing,

    /// <summary>5: a lockout completer on an Unyielding holder (CO 12.3).</summary>
    LockoutUnyielding,

    /// <summary>6: Unyielding's one turn-part major at a time (CO 12.3).</summary>
    OneAtATime,

    /// <summary>7: a turn-part major on a composed holder (CO 7.2, 12.3).</summary>
    Composure,

    /// <summary>8: relation <c>blocks</c> (plan call 17): a holder's instance, not suppressed, whose selector matches.</summary>
    Blocks,

    /// <summary>9a: terms that roll a repeat save with no fight on (D-23; plan call 7).</summary>
    OutOfCombat,

    /// <summary>9b: a <c>sourceTied</c> condition whose source unit is gone (plan call 7).</summary>
    SourceGone,
}

/// <summary>
/// The CO 6.6 / 7.2 / 12.3 guards (M1-12b plan calls 13 and 14; owner ruling 4): the one reading of "hard" that every
/// reader shares, the composite lockout, hard control, the depth gate and the step-2 guard list.
/// </summary>
internal static class Guards
{
    /// <summary>
    /// True when <paramref name="c"/>, an instance of <paramref name="d"/>, counts as hard control: its definition is
    /// hard, or the instance is marked hard for its lifetime (a composite lockout; CO 6.6). The Steeled grant, the
    /// lost-turn check, owner ruling 2's end at Unyielding and the own-turn stamp all read this.
    /// </summary>
    internal static bool IsHardLike(ConditionDefinition d, ConditionState c) => d.IsHard || c.MarkedHard;

    /// <summary>
    /// The step-2 guards of plan call 13, in order, up to and including <paramref name="last"/>: the first that applies
    /// gives the reason the pipeline stops, or null when none does. <paramref name="d"/> is the application's definition
    /// (after any change by steps 5 and 6) and <paramref name="terms"/> its resolved terms. "Hard-like" is recomputed
    /// on every call: <c>d.IsHard || CompletesLockout(...)</c>. Hostility, the depth gate and the lockout key on the
    /// application's source (owner ruling 4): a present source unit gives its faction and rank; a gone one the
    /// application's <see cref="ConditionApplication.SourceFaction"/> (none: hostile) and rank
    /// <see cref="UnitRank.Standard"/>; no source unit is the environment, hostile to everyone and of no rank.
    /// <para>
    /// The final-review fixes: <paramref name="excluded"/> is a pending transform source, left out of the lockout set
    /// (F5); a refresh that would replace a marked-hard instance of the same condition is hard-like too, and that
    /// instance is not counted as the holder's other hard control (F4, <see cref="Conditions.RefreshesMarked"/>); an
    /// application with <see cref="ConditionApplication.PendingSteeled"/> meets guard 1 as on a Steeled holder (F3);
    /// <paramref name="skip"/> names one guard not to run (the post-step-8 run skips composure: F1).
    /// </para>
    /// </summary>
    internal static ConditionResistReason? Check(
        RulesContext rules,
        GameState s,
        ConditionApplication app,
        ConditionDefinition d,
        ImmutableArray<DurationTerm> terms,
        Guard last = Guard.SourceGone,
        long? excluded = null,
        Guard? skip = null)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(app);
        ArgumentNullException.ThrowIfNull(d);
        var holder = s.FindUnit(app.Target)
            ?? throw new ArgumentException($"Target unit {app.Target.Value} is not in the state.", nameof(app));
        bool completes = CompletesLockout(rules, s, app.Target, d, excluded);
        long? refreshed = Conditions.RefreshesMarked(s, app, d, terms);
        bool hardLike = d.IsHard || completes || refreshed is not null;
        bool party = holder.Faction == Faction.Party;
        bool unyielding = Holds(s, app.Target, Conditions.UnyieldingId);

        Faction? faction = null;
        UnitRank? rank = null;
        if (app.Source.Unit is { } from)
        {
            var source = s.FindUnit(from);
            faction = source?.Faction ?? app.SourceFaction;
            rank = source?.Rank ?? UnitRank.Standard;
        }

        bool hostile = app.Source.Unit is null || faction is not { } f || f != holder.Faction;

        for (var guard = Guard.Steeled; guard <= last; guard++)
        {
            if (guard == skip)
            {
                continue;
            }

            ConditionResistReason? stop = guard switch
            {
                Guard.Steeled when hardLike && (app.PendingSteeled || Holds(s, app.Target, Conditions.SteeledId)) => ConditionResistReason.Steeled,
                Guard.Exclusivity when hardLike && HoldsControl(rules, s, app.Target, refreshed) => ConditionResistReason.AlreadyControlled,
                Guard.DepthGate when party && hardLike && hostile && DepthGateBlocks(s.Floor, rank) => ConditionResistReason.DepthGate,
                // The terms in force: a duration override (a relation's, Task 8), else the record's in-combat duration.
                Guard.PartyFacing when party
                    && ConditionRules.CheckBand(d, app.Duration ?? d.Duration, "duration", "condition", partyFacing: true) is not null =>
                    ConditionResistReason.PartyFacing,
                Guard.LockoutUnyielding when completes && unyielding => ConditionResistReason.Unyielding,
                Guard.OneAtATime when unyielding && d.Flags.TurnPartGroup && HoldsOtherTurnPartMajor(rules, s, app.Target, d.Id) =>
                    ConditionResistReason.Unyielding,
                Guard.Composure when d.Flags.TurnPartGroup
                    && Holds(s, app.Target, Conditions.ComposedId)
                    && (unyielding || (party && hostile)) =>
                    ConditionResistReason.Composure,

                Guard.Blocks when Relations.Blocked(rules, s, app.Target, d) => ConditionResistReason.Blocked,
                Guard.OutOfCombat when s.Combat is null && DurationTerm.HasRepeatSave(terms) => ConditionResistReason.OutOfCombat,
                Guard.SourceGone when d.Flags.SourceTied && app.Source.Unit is { } tied && s.FindUnit(tied) is null =>
                    ConditionResistReason.SourceGone,
                _ => null,
            };
            if (stop is not null)
            {
                return stop;
            }
        }

        return null;
    }

    /// <summary>
    /// True when an application of <paramref name="incoming"/> on <paramref name="holder"/> completes a composite lockout
    /// (M1-12b plan call 14; owner ruling 4). The lockout set is the incoming instance plus each live instance on the
    /// holder whose effective end (plan call 6) is at or after the holder's next turn end; in combat a window
    /// (<c>untilSourceTurnStart</c>, <c>untilSourceTurnEnd</c>, or a <c>charges</c> fallback of one) is checked exactly
    /// against the turns to come in <see cref="CombatState.Order"/> from <see cref="CombatState.Current"/>; out of combat
    /// every live instance counts. It completes when the set denies both the action and the bonus action
    /// (<see cref="Denies.Action"/>, <see cref="Denies.Bonus"/>; <see cref="Denies.OneOf"/> never counts) and the set
    /// without the incoming instance does not. A hard <paramref name="incoming"/> never completes one: it is hard already.
    /// <paramref name="excluded"/>, a pending transform source that step 9 consumes, is not in the set (final-review fix
    /// F5).
    /// </summary>
    internal static bool CompletesLockout(RulesContext rules, GameState s, UnitId holder, ConditionDefinition incoming, long? excluded = null)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(incoming);
        if (incoming.IsHard || (!incoming.Denies.Action && !incoming.Denies.Bonus))
        {
            return false;
        }

        bool action = false;
        bool bonus = false;
        foreach (var e in s.Effects)
        {
            if (e.Holder != holder || e.Condition is null || e.Seq == excluded)
            {
                continue;
            }

            var (d, _) = Conditions.Read(rules, e);
            if ((d.Denies.Action || d.Denies.Bonus) && LastsToNextTurnEnd(s, e))
            {
                action |= d.Denies.Action;
                bonus |= d.Denies.Bonus;
            }
        }

        return !(action && bonus) && (action || incoming.Denies.Action) && (bonus || incoming.Denies.Bonus);
    }

    /// <summary>
    /// True when <paramref name="unit"/> holds hard control (CO 6.6): a hard or marked-hard instance
    /// (<see cref="IsHardLike"/>), or an <see cref="Conditions.EngineStateTag"/> one such as Surprised. The instance
    /// <paramref name="except"/> (one a refresh would replace: final-review fix F4) is not counted.
    /// </summary>
    internal static bool HoldsControl(RulesContext rules, GameState s, UnitId unit, long? except = null)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        foreach (var e in s.Effects)
        {
            if (e.Holder == unit && e.Condition is not null && e.Seq != except)
            {
                var (d, c) = Conditions.Read(rules, e);
                if (IsHardLike(d, c) || d.HasTag(Conditions.EngineStateTag))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// The CO 7.2 depth gate for a hostile hard-like application on a party unit: on floor 1 it blocks; on floor 2 it
    /// blocks unless <paramref name="sourceRank"/> is <see cref="UnitRank.Elite"/> or <see cref="UnitRank.Boss"/> (a null
    /// rank, the environment, is blocked: set pieces are M2); from floor 3 it is open.
    /// </summary>
    internal static bool DepthGateBlocks(int floor, UnitRank? sourceRank) =>
        floor <= 1 || (floor == 2 && sourceRank is not (UnitRank.Elite or UnitRank.Boss));

    // A live instance of `id` on `unit`.
    private static bool Holds(GameState s, UnitId unit, string id)
    {
        foreach (var e in s.Effects)
        {
            if (e.Holder == unit && e.Condition is not null && string.Equals(e.EffectId, id, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    // A turn-part major on `unit` other than an instance of `id` (CO 12.3's one at a time).
    private static bool HoldsOtherTurnPartMajor(RulesContext rules, GameState s, UnitId unit, string id)
    {
        foreach (var e in s.Effects)
        {
            if (e.Holder == unit && e.Condition is not null && !string.Equals(e.EffectId, id, StringComparison.Ordinal)
                && Conditions.Read(rules, e).Definition.Flags.TurnPartGroup)
            {
                return true;
            }
        }

        return false;
    }

    // Plan call 14's lockout set membership: whether the live instance `e` lasts to its holder's next turn end. Out of
    // combat, always. In combat, its non-window terms' effective end (plan call 6) is at or after that turn end, and no
    // window term ends before it.
    private static bool LastsToNextTurnEnd(GameState s, EffectInstance e)
    {
        if (s.Combat is not { } combat)
        {
            return true;
        }

        var c = e.Condition!;
        var rest = ImmutableArray.CreateBuilder<DurationTerm>();
        foreach (var term in c.Terms)
        {
            if (WindowOf(term) is { } start)
            {
                if (WindowEndsFirst(s, combat, e.Holder, e.Source.Unit, start, c.AppliedPhase))
                {
                    return false;
                }
            }
            else
            {
                rest.Add(term);
            }
        }

        return Conditions.EffectiveEnd(s, e.Holder, c with { Terms = rest.ToImmutable() }) is not { } end || end >= 0;
    }

    // A window term (a charges fallback included): true for untilSourceTurnStart, false for untilSourceTurnEnd, null
    // for any other term.
    private static bool? WindowOf(DurationTerm term) => term switch
    {
        DurationTerm.UntilSourceTurnStart => true,
        DurationTerm.UntilSourceTurnEnd => false,
        DurationTerm.Charges charges => WindowOf(charges.Fallback),
        _ => null,
    };

    // Whether a window on `holder` from `source` (start: untilSourceTurnStart; else untilSourceTurnEnd), opened at the
    // phase `applied`, ends before the holder's next turn end. The turns to come are walked from the current one in the
    // initiative order (CO 5.6): a window ends at its source's next turn start or turn end (a turn-end window opened in
    // the current turn waits for the following one), or, when its source is gone (the environment, or not in the
    // order), at the next round end. One that ends at the holder's own turn end lasts to it. A holder not in the order
    // has no turn end to come, so its windows count, as out of combat.
    private static bool WindowEndsFirst(GameState s, CombatState combat, UnitId holder, UnitId? source, bool start, long applied)
    {
        var order = combat.Order;
        int n = order.Length;
        if (!order.Contains(holder))
        {
            return false;
        }

        bool gone = source is not { } from || !order.Contains(from);
        int i;
        if (!combat.TurnVacated && !combat.BeforeRound1 && combat.Current < n)
        {
            var current = order[combat.Current];
            if (s.Step == ClockStep.TurnEnd)
            {
                // Inside the current turn's end step: its turn-end windows opened before the turn end with the step.
                if (!start && !gone && source == current && applied < s.Phase - 2)
                {
                    return true;
                }
            }
            else
            {
                // The current turn's start has passed and its end is next; a turn-end window opened in it waits.
                long turnStart = s.Step == ClockStep.TurnStart ? s.Phase : s.Phase - 1;
                if (!start && !gone && source == current && applied < turnStart)
                {
                    return current != holder;
                }

                if (current == holder)
                {
                    return false;
                }
            }

            i = combat.Current + 1;
        }
        else
        {
            i = combat.BeforeRound1 ? 0 : combat.Current;
        }

        // The holder's turn end comes within a round end and one full pass of the order.
        for (int walked = 0; walked <= 2 * n; walked++)
        {
            if (i >= n)
            {
                // The round end.
                if (gone)
                {
                    return true;
                }

                i = 0;
            }

            var unit = order[i];
            if (!gone && source == unit)
            {
                // Its turn start ends a start window; its turn end an end window, which lasts if it is the holder's.
                return start || unit != holder;
            }

            if (unit == holder)
            {
                return false;
            }

            i++;
        }

        return false;
    }
}
