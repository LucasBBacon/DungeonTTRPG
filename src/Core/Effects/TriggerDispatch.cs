using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Dungeon.Core.Conditions;
using Dungeon.Core.Determinism;

namespace Dungeon.Core.Effects;

/// <summary>
/// Fires the triggers that answer a command's events (MAIN 6.4; AB 14.4; M1-07 plan calls 3, 4 and 7). The command's
/// events are queued in order; each queued event with a registered rule-event id fires the triggers listening for it,
/// in order of priority (lower first), then source unit order (environment last), then creation order. Events the
/// actions raise join the end of the queue, which is also the command's event list. A command, or one tick or the
/// completion of a short rest (M1-18b), fires at most <see cref="Effects.MaxTriggerFirings"/> triggers, across all its
/// dispatch phases (M1-11 plan call 8). Nothing fires once the run has ended.
/// <para>
/// Stale firings (M1-12a plan call 11): the due list is computed once per queued event and rule event, so an instance a
/// firing creates does not answer the event being processed; it answers later events in the queue, its own
/// <see cref="EffectApplied"/> included. Before each firing its instance is looked up by seq in the current state: a
/// removed instance is skipped (no count, no event), and a live one fires as it is now. An <c>applyEffect</c> whose
/// recipient is no longer in the state is skipped. Each action of a firing reads its instance as the earlier actions left
/// it (M1-12b plan call 23). An <c>applyEffect</c> naming a condition goes through the CO 9.2 pipeline as a trigger
/// action, from the trigger's holder, recording the holder's <c>abilityDifficulty</c> (M1-12b plan calls 8 and 9).
/// </para>
/// <para>
/// Event-driven ends (M1-12b plan call 11): per queued event and rule event, the subject's condition instances with a
/// <c>charges</c> or <c>trigger</c> term on that event (a <c>charges</c> fallback included) are taken before the
/// firings; after them, each still alive, in seq order, ends with <see cref="Conditions.ConditionEndReason.Triggered"/>
/// (a trigger term) or spends a charge, ending with <see cref="Conditions.ConditionEndReason.Consumed"/> at 0. The birth
/// rule (the final-review fix F6): an instance's birth is the first <see cref="ConditionApplied"/> in the queue with its
/// seq, whatever its <c>New</c> (a CO 6.3 replacement's fresh seq included), and it answers only events queued after
/// it; nor does it ever answer a <see cref="ConditionApplied"/> of its own seq (a raise keeps the seq). An instance with
/// no <see cref="ConditionApplied"/> in the queue answers every event. The ends' events join the queue; ends are not
/// firings and do not count against the bound.
/// </para>
/// <para>
/// Suppression (M1-12b plan call 18) is read when the due list is built and again before each firing (F7): a firing
/// whose condition instance an earlier firing suppressed is skipped, uncounted.
/// </para>
/// </summary>
internal static class TriggerDispatch
{
    /// <summary>
    /// The state and events after every trigger answering <paramref name="events"/> has fired, starting from
    /// <paramref name="state"/>. The result's events are <paramref name="events"/> followed by the trigger-produced
    /// events in firing order. Throws <see cref="TriggerLoopException"/> past the firing bound.
    /// </summary>
    public static (GameState State, ImmutableArray<GameEvent> Events) Run(
        RulesContext rules, GameState state, ImmutableArray<GameEvent> events)
    {
        int firings = 0;
        return Run(rules, state, events, ref firings);
    }

    /// <summary>
    /// <see cref="Run(RulesContext, GameState, ImmutableArray{GameEvent})"/> with a firing counter shared by every
    /// dispatch phase of a command, or of one tick or the completion of a short rest (M1-11 plan call 8; M1-18b), so
    /// <see cref="Effects.MaxTriggerFirings"/> bounds each of those. Once <see cref="GameState.Ended"/> is set,
    /// dispatch stops: before the next queued event, before the next firing, and before the next action of the firing
    /// in progress (DH 20.3 step 7: nothing later is processed).
    /// </summary>
    internal static (GameState State, ImmutableArray<GameEvent> Events) Run(
        RulesContext rules, GameState state, ImmutableArray<GameEvent> events, ref int firings)
    {
        var queue = new List<GameEvent>(events);
        void Emit(GameEvent e) => queue.Add(e ?? throw new ArgumentNullException(nameof(e), "A hook emitted a null event."));

        for (int i = 0; i < queue.Count && state.Ended is null; i++)
        {
            var e = queue[i];
            foreach (var ruleEvent in rules.EventsRaisedBy(e))
            {
                UnitId subject = ruleEvent.Subject(e);

                // M1-12b plan call 11: the instances this event ends or spends a charge of, taken before the firings.
                var ending = EventEnds(state, queue, i, ruleEvent.Id, subject);
                foreach (var firing in Due(rules, state, ruleEvent.Id, subject))
                {
                    if (state.Ended is not null)
                    {
                        break;
                    }

                    // An earlier firing may have removed or changed the instance (M1-12a plan call 11): a removed one is
                    // skipped, uncounted; a live one fires as it is now.
                    if (Current(state, firing.Seq) is not { } instance)
                    {
                        continue;
                    }

                    // F7: an earlier firing may have suppressed it (plan call 18); skipped, uncounted.
                    if (instance.Condition is not null && Relations.Suppressed(rules, state, instance, SuppressPart.Triggers))
                    {
                        continue;
                    }

                    if (firings == Effects.MaxTriggerFirings)
                    {
                        throw new TriggerLoopException(i, firings);
                    }

                    firings++;
                    state = Fire(rules, state, e, subject, instance, firing.Trigger, Emit);
                }

                state = EndOnEvent(rules, state, ending, ruleEvent.Id, Emit);
            }
        }

        // Only firings and ends add to the queue; an unchanged list is returned as it came.
        return queue.Count == events.Length ? (state, events) : (state, queue.ToImmutableArray());
    }

    // The seqs, in seq order, of the subject's condition instances with a charges or trigger term on eventId (a charges
    // fallback included) that answer the queued event at index `at` (the birth rule, Unborn). A suppressed instance's
    // terms count too: suppression never stops countdowns (CO 8).
    private static List<long> EventEnds(GameState state, List<GameEvent> queue, int at, string eventId, UnitId subject)
    {
        var ending = new List<long>();
        foreach (var instance in state.Effects)
        {
            if (instance.Holder == subject && instance.Condition is { } c
                && EndOn(c.Terms, eventId) is not null && !Unborn(queue, at, instance.Seq))
            {
                ending.Add(instance.Seq);
            }
        }

        return ending;
    }

    // How an event ends an instance on these terms (each followed by its charges fallback): Triggered when some term is
    // a trigger term on eventId, else Consumed when one is a charges term on it (a charge is spent), else null.
    private static ConditionEndReason? EndOn(ImmutableArray<DurationTerm> terms, string eventId)
    {
        ConditionEndReason? reason = null;
        foreach (var term in terms)
        {
            var fallback = term is DurationTerm.Charges charges ? charges.Fallback : null;
            if (IsTrigger(term, eventId) || (fallback is not null && IsTrigger(fallback, eventId)))
            {
                return ConditionEndReason.Triggered;
            }

            if (term is DurationTerm.Charges { On: var on } && string.Equals(on, eventId, StringComparison.Ordinal))
            {
                reason = ConditionEndReason.Consumed;
            }
        }

        return reason;
    }

    private static bool IsTrigger(DurationTerm term, string eventId) =>
        term is DurationTerm.TriggerEnd trigger && string.Equals(trigger.Event, eventId, StringComparison.Ordinal);

    // The birth rule (final-review fix F6): true when the instance `seq` does not answer the queued event at index `at`:
    // its birth, the first ConditionApplied in the queue with its seq whatever its New (a CO 6.3 replacement's fresh seq
    // emits New: false), sits at `at` or later; or the event is a ConditionApplied of its own seq (a raise keeps the
    // seq). With no ConditionApplied of its seq in the queue it answers every event.
    private static bool Unborn(List<GameEvent> queue, int at, long seq)
    {
        if (queue[at] is ConditionApplied own && own.Seq == seq)
        {
            return true;
        }

        for (int j = 0; j < queue.Count; j++)
        {
            if (queue[j] is ConditionApplied applied && applied.Seq == seq)
            {
                return j >= at;
            }
        }

        return false;
    }

    // Each snapshotted instance still alive, in seq order, unless the run has ended: a trigger term on the event ends it
    // (Triggered); otherwise one charge is spent, and at 0 it ends (Consumed). Ends are not firings: they do not count
    // against the bound.
    private static GameState EndOnEvent(RulesContext rules, GameState state, List<long> ending, string eventId, Action<GameEvent> emit)
    {
        foreach (long seq in ending)
        {
            if (state.Ended is not null)
            {
                break;
            }

            if (Current(state, seq) is not { Condition: { } c } || EndOn(c.Terms, eventId) is not { } reason)
            {
                continue;
            }

            if (reason == ConditionEndReason.Consumed)
            {
                int left = checked((c.Charges ?? throw new InvalidOperationException($"Instance {seq} has a charges term but no charges.")) - 1);
                if (left > 0)
                {
                    state = SetCharges(state, seq, left);
                    continue;
                }
            }

            var (ended, next) = Conditions.Conditions.End(rules, state, seq, reason);
            foreach (var e in ended)
            {
                emit(e);
            }

            state = next;
        }

        return state;
    }

    private static GameState SetCharges(GameState state, long seq, int charges)
    {
        for (int i = 0; i < state.Effects.Length; i++)
        {
            if (state.Effects[i].Seq == seq)
            {
                var e = state.Effects[i];
                return state with { Effects = state.Effects.SetItem(i, e with { Condition = e.Condition! with { Charges = charges } }) };
            }
        }

        throw new InvalidOperationException($"No active effect has seq {seq}.");
    }

    // The triggers listening for eventId whose scope admits subject, in firing order.
    private static List<Firing> Due(RulesContext rules, GameState state, string eventId, UnitId subject)
    {
        var due = new List<Firing>();
        foreach (var instance in state.Effects)
        {
            // M1-12b plan call 18: a suppressed condition's triggers do not fire (its event-driven ends still count).
            if (instance.Condition is not null && Relations.Suppressed(rules, state, instance, SuppressPart.Triggers))
            {
                continue;
            }

            var triggers = rules.Definition(instance.EffectId).Triggers;
            for (int t = 0; t < triggers.Length; t++)
            {
                var trigger = triggers[t];
                if (string.Equals(trigger.On, eventId, StringComparison.Ordinal)
                    && (trigger.Scope == TriggerScope.Any || instance.Holder == subject))
                {
                    due.Add(new Firing(trigger.Priority, SourceRank(state, instance), instance.Seq, t, trigger));
                }
            }
        }

        due.Sort(FiringOrder.Instance);
        return due;
    }

    // The source unit's position in the unit list (sorted by id); the environment after every unit. A condition instance
    // whose source unit is gone ranks with the environment (M1-12a plan call 8); any other effect's source must be present.
    private static int SourceRank(GameState state, EffectInstance instance)
    {
        if (instance.Source.Unit is not { } unit)
        {
            return state.Units.Length;
        }

        for (int i = 0; i < state.Units.Length; i++)
        {
            if (state.Units[i].Id == unit)
            {
                return i;
            }
        }

        return instance.Condition is not null
            ? state.Units.Length
            : throw new InvalidOperationException($"An effect's source unit {unit.Value} is not in the state.");
    }

    // The instance with this seq in the state, or null when it is gone. A linear walk: it assumes nothing of the order.
    private static EffectInstance? Current(GameState state, long seq)
    {
        foreach (var instance in state.Effects)
        {
            if (instance.Seq == seq)
            {
                return instance;
            }
        }

        return null;
    }

    // Runs the trigger's actions in order, for the instance as it is in the state when the firing starts.
    private static GameState Fire(
        RulesContext rules, GameState state, GameEvent e, UnitId subject, EffectInstance instance, Trigger trigger,
        Action<GameEvent> emit)
    {
        foreach (var action in trigger.Do)
        {
            // A run end stops the firing between its actions.
            if (state.Ended is not null)
            {
                break;
            }

            // M1-12b plan call 23: each action reads the instance as the earlier actions left it; one they removed keeps
            // its last reading.
            instance = Current(state, instance.Seq) ?? instance;

            if (action.ApplyEffect is { } effectId)
            {
                // A recipient or source an earlier action removed gets nothing (plan call 11): the action is skipped.
                var holder = action.To == TriggerTarget.Holder ? instance.Holder : subject;
                if (state.FindUnit(holder) is null || state.FindUnit(instance.Holder) is null)
                {
                    continue;
                }

                var source = new EffectSource(instance.Holder);
                if (rules.FindCondition(effectId) is not null)
                {
                    // M1-12b plan calls 8 and 9: a condition enters the pipeline as a trigger action, sourced from the
                    // trigger's holder (owner ruling 4) and recording its abilityDifficulty at the firing.
                    var (applied, next) = Conditions.Conditions.Apply(
                        rules,
                        state,
                        new ConditionApplication(
                            effectId, holder, source, ConditionEntry.TriggerAction,
                            RecordedDifficulty: Effects.Number(rules, state, instance.Holder, "abilityDifficulty")));
                    foreach (var applyEvent in applied)
                    {
                        emit(applyEvent);
                    }

                    state = next;
                    continue;
                }

                long seq = state.NextEffectSeq;
                state = Effects.Apply(state, effectId, holder, source);
                emit(new EffectApplied(seq, effectId, holder, source));
            }
            else
            {
                string hookId = action.Hook!;
                emit(new HookFired(hookId, instance.Seq));
                state = rules.Hooks.Get(hookId)(new HookContext(rules, state, e, instance, action.Args, emit))
                    ?? throw new InvalidOperationException($"Hook \"{hookId}\" returned no state.");
            }
        }

        return state;
    }

    // One trigger due to fire. Trigger is the trigger's index in its definition, so two triggers of one instance on
    // one event still have a total order.
    private sealed record Firing(int Priority, int SourceRank, long Seq, int TriggerIndex, Trigger Trigger);

    // Priority, then source rank, then seq, then trigger index: a total order, since seqs are unique.
    [TotalComparer]
    private sealed class FiringOrder : IComparer<Firing>
    {
        public static readonly FiringOrder Instance = new();

        public int Compare(Firing? x, Firing? y)
        {
            ArgumentNullException.ThrowIfNull(x);
            ArgumentNullException.ThrowIfNull(y);
            int c = x.Priority.CompareTo(y.Priority);
            if (c == 0)
            {
                c = x.SourceRank.CompareTo(y.SourceRank);
            }

            if (c == 0)
            {
                c = x.Seq.CompareTo(y.Seq);
            }

            return c != 0 ? c : x.TriggerIndex.CompareTo(y.TriggerIndex);
        }
    }
}
