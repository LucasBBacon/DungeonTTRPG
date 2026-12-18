using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Dungeon.Core.Effects;

namespace Dungeon.Core.Conditions;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>Where a condition application comes from (CO 9.2's entry table; M1-12b plan call 2).</summary>
public enum ConditionEntry
{
    /// <summary>An ability use: enters at the rider gate.</summary>
    AbilityUse,

    /// <summary>A skill action: enters at the blocks; the caller supplies the contest.</summary>
    SkillAction,

    /// <summary>An aura pulse: enters at the blocks.</summary>
    AuraPulse,

    /// <summary>A terrain square or trap: enters at the blocks; the contest as its data says.</summary>
    Terrain,

    /// <summary>Burning's spread: enters at the blocks.</summary>
    BurningSpread,

    /// <summary>A trigger action: enters at the blocks and skips the contest.</summary>
    TriggerAction,

    /// <summary>An <c>onApply</c> or <c>onEnd</c> relation: enters at the blocks; skips the contest, gear and ward.</summary>
    Relation,

    /// <summary>A staged condition's last stage (<c>then</c>): as <see cref="Relation"/>.</summary>
    StagedLastStage,

    /// <summary>An engine grant (Steeled, Unyielding, composure): enters at stacking.</summary>
    EngineGrant,

    /// <summary>A talisman: applied at once, every step skipped.</summary>
    Talisman,

    /// <summary>A weapon verb (Topple): enters at the blocks. Not persisted.</summary>
    Verb,
}

/// <summary>The CO 9.2 pipeline steps, in order (M1-12b plan call 2).</summary>
public enum PipelineStep
{
    /// <summary>Step 1: the rider gate (a seam until M2).</summary>
    RiderGate,

    /// <summary>Step 2: the blocks ("No roll is made").</summary>
    Blocks,

    /// <summary>Step 3: the contest (the ability's own roll, supplied by the caller).</summary>
    Contest,

    /// <summary>The gear step (AR-51; M1-17g-1): <c>Armour.GearPreventionOf</c>.</summary>
    Gear,

    /// <summary>Step 4: the ward (a seam until M2).</summary>
    Ward,

    /// <summary>Step 5: boss resolve (a seam until M1-24), then the Unyielding downgrade.</summary>
    Resolve,

    /// <summary>Step 6: transform.</summary>
    Transform,

    /// <summary>Step 7: the re-check, run only when step 5 or 6 changed the condition.</summary>
    Recheck,

    /// <summary>Step 8: cancel, then override.</summary>
    CancelOverride,

    /// <summary>Step 9: stacking (CO 6.3 to 6.5), then the instance is applied.</summary>
    Stacking,
}

/// <summary>The kind of a pipeline outcome (M1-12b plan call 1).</summary>
public enum ConditionOutcomeKind
{
    /// <summary>A fresh instance was inserted.</summary>
    Applied,

    /// <summary>
    /// The held instance was refreshed: replaced under CO 6.3 (a new seq), or, for a core definition, re-stamped in place.
    /// </summary>
    Replaced,

    /// <summary>The held instance's value was raised in place, keeping its seq (CO 6.4 worsen, CO 6.5 accumulating).</summary>
    Raised,

    /// <summary>A step stopped the pipeline (<see cref="ConditionOutcome.Reason"/>).</summary>
    Resisted,
}

/// <summary>
/// The damage event an application belongs to (M1-12b plan call 3; CO 9.1: "At most one transform per damage event"):
/// <paramref name="TransformUsed"/> is set once a transform has happened in it.
/// </summary>
public readonly record struct DamageEvent(bool TransformUsed);

/// <summary>
/// One condition application entering the CO 9.2 pipeline (M1-12b plan call 3). <paramref name="ContestPassed"/> is
/// false when the caller's contest went the target's way; <paramref name="Value"/> is the value (null: 1);
/// <paramref name="Worsen"/> the CO 6.4 raise; <paramref name="Duration"/> a duration override;
/// <paramref name="RecordedDifficulty"/> the difficulty recorded at application (required whenever the terms roll a
/// repeat save); <paramref name="SustainedBy"/> the sustaining instance's seq; <paramref name="SourceFaction"/> the
/// source's faction, used only when the source unit is gone; <paramref name="DamageEvent"/> the damage event it belongs
/// to (null: none, and its transform step may run); <paramref name="MarkedHard"/> whether the instance is marked hard
/// (M1-12b plan call 14; step 9 also sets it when the application completes a composite lockout);
/// <paramref name="PendingSteeled"/> whether a Steeled grant to the target is pending (an <c>onEnd</c> of a hard-like
/// end, which CO 5.4 runs before the Steeled: the final-review fix F3), so guard 1 treats the target as Steeled.
/// </summary>
public sealed record ConditionApplication(
    string ConditionId,
    UnitId Target,
    EffectSource Source,
    ConditionEntry Entry,
    bool ContestPassed = true,
    int? Value = null,
    int Worsen = 0,
    ImmutableArray<DurationTerm>? Duration = null,
    long? RecordedDifficulty = null,
    long? SustainedBy = null,
    Faction? SourceFaction = null,
    DamageEvent? DamageEvent = null,
    bool MarkedHard = false,
    bool PendingSteeled = false);

/// <summary>
/// What the pipeline does with an application (M1-12b plan call 1). For <see cref="ConditionOutcomeKind.Resisted"/>,
/// <paramref name="Reason"/> says why, and <paramref name="Value"/> and <paramref name="Terms"/> are what the application
/// asked for (the resolved terms, in canonical order); otherwise they are the instance's after the commit.
/// <paramref name="TransformUsed"/> is whether the application's damage event has used its transform. The record
/// compares <paramref name="Terms"/> by reference; compare terms with <c>SequenceEqual</c>.
/// </summary>
public sealed record ConditionOutcome(
    ConditionOutcomeKind Kind,
    string ConditionId,
    ConditionResistReason? Reason,
    int Value,
    ImmutableArray<DurationTerm> Terms,
    bool TransformUsed);

/// <summary>The CO 9.2 entry table as data (M1-12b plan call 2).</summary>
public static class EntryTable
{
    private static readonly ImmutableArray<PipelineStep> None = ImmutableArray<PipelineStep>.Empty;

    private static readonly ImmutableArray<PipelineStep> Contest = [PipelineStep.Contest];

    private static readonly ImmutableArray<PipelineStep> ContestGearWard = [PipelineStep.Contest, PipelineStep.Gear, PipelineStep.Ward];

    private static readonly ImmutableArray<PipelineStep> BeforeStacking =
    [
        PipelineStep.RiderGate, PipelineStep.Blocks, PipelineStep.Contest, PipelineStep.Gear, PipelineStep.Ward,
        PipelineStep.Resolve, PipelineStep.Transform, PipelineStep.Recheck, PipelineStep.CancelOverride,
    ];

    private static readonly ImmutableArray<PipelineStep> Every = BeforeStacking.Add(PipelineStep.Stacking);

    /// <summary>
    /// Where <paramref name="entry"/> enters the pipeline and the steps it skips. A talisman enters at stacking and skips
    /// every step: the stacking primitive still holds one instance per condition, but no step is recorded.
    /// </summary>
    public static (PipelineStep EntersAt, ImmutableArray<PipelineStep> Skips) Of(ConditionEntry entry) => entry switch
    {
        ConditionEntry.AbilityUse => (PipelineStep.RiderGate, None),
        ConditionEntry.SkillAction or ConditionEntry.AuraPulse or ConditionEntry.Terrain or ConditionEntry.BurningSpread or ConditionEntry.Verb => (PipelineStep.Blocks, None),
        ConditionEntry.TriggerAction => (PipelineStep.Blocks, Contest),
        ConditionEntry.Relation or ConditionEntry.StagedLastStage => (PipelineStep.Blocks, ContestGearWard),
        ConditionEntry.EngineGrant => (PipelineStep.Stacking, BeforeStacking),
        ConditionEntry.Talisman => (PipelineStep.Stacking, Every),
        _ => throw new ArgumentOutOfRangeException(nameof(entry), entry, "Unknown condition entry."),
    };
}

/// <summary>The CO 9.2 pipeline driver (M1-12b plan calls 1 to 7).</summary>
public static partial class Conditions
{
    /// <summary>
    /// Runs <paramref name="application"/> through the CO 9.2 pipeline and commits it (plan call 1): the events and the
    /// next state of <see cref="Run"/>. It draws nothing.
    /// </summary>
    internal static (ImmutableArray<GameEvent> Events, GameState Next) Apply(RulesContext rules, GameState s, ConditionApplication application)
    {
        var (events, next, _, _) = Run(rules, s, application);
        return (events, next);
    }

    /// <summary>
    /// What <see cref="Apply"/> would do with <paramref name="application"/> (plan call 1): pure and draw-free, the
    /// outcome of the same <see cref="Run"/>, so the two cannot drift.
    /// </summary>
    internal static ConditionOutcome Would(RulesContext rules, GameState s, ConditionApplication application) =>
        Run(rules, s, application).Outcome;

    /// <summary>
    /// The pipeline driver (plan call 1). From the entry's step (<see cref="EntryTable"/>), each step not skipped runs in
    /// CO 9.2 order and is recorded in <c>Ran</c>; the re-check only when step 5 or 6 changed the condition. Each step
    /// hands back a <see cref="StepResult"/>: a stop, a replacement application (which marks the condition changed), and
    /// the events and state of what it did; the driver threads them into the steps after it. The rider gate, ward and
    /// boss resolve are seams. Step 2 runs plan call 13's guards in order (<see cref="Guards.Check"/>): Steeled,
    /// exclusivity, the depth gate, the party-facing band, the lockout under Unyielding, Unyielding's one turn-part major
    /// at a time, composure, relation blocks (plan call 17: a held, unsuppressed <c>blocks</c> selector matching the
    /// condition, <see cref="ConditionResistReason.Blocked"/>), then no repeat save out of combat (D-23) and a gone
    /// <c>sourceTied</c> source. Step 3 resists a failed contest (<see cref="ConditionResistReason.SavePassed"/>). The gear
    /// step (AR-51; M1-17g-1) stops an application that gear prevents (<c>Armour.GearPreventionOf</c>), spending the use
    /// first, so the spend survives the stop (<see cref="ConditionResistReason.ArmourVerb"/>). Step 5
    /// turns a hard application on an Unyielding holder into its <c>boss.downgrade</c>, or resists a <c>"none"</c> one
    /// (plan call 16). Step 6 transforms a condition that meets a held transform source into its <c>into</c>, or its
    /// fallback when a dry run of guards 1 to 4 refuses <c>into</c> (plan call 19); step 7 re-checks a changed condition
    /// (the whole guard list, then the gear step unless the entry skips it, then step 5 once more, a second change taking
    /// the transform's fallback); step 8 cancels
    /// (ending the partner and stopping <see cref="ConditionResistReason.Cancelled"/>), then overrides. Step 9 is
    /// stacking (plan calls 5 and 6), then the insert, marked hard when the application completes a composite lockout
    /// (plan call 14); then a consumed transform source ends, then each <c>onApply</c> runs. A step that stops the
    /// pipeline emits one
    /// <see cref="ConditionResisted"/>, naming the application as it then stands, after the events of the steps before
    /// it, and changes nothing else. Throws <see cref="ArgumentException"/> for an unknown
    /// condition or target, a bad value, a negative worsen, a bad override, or terms that need a recorded difficulty
    /// (a repeat save, or an out-of-combat list whose in-combat duration rolls one: plan call 7) with none given: caller
    /// bugs.
    /// </summary>
    internal static (ImmutableArray<GameEvent> Events, GameState Next, ConditionOutcome Outcome, ImmutableArray<PipelineStep> Ran) Run(
        RulesContext rules, GameState s, ConditionApplication application)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(application);
        var p = Prepare(rules, s, application);
        var (entersAt, skips) = EntryTable.Of(application.Entry);
        var ran = ImmutableArray.CreateBuilder<PipelineStep>();

        // Set when step 5 or 6 replaces the condition; the re-check runs only then.
        bool changed = false;

        // Set when step 8 changed the world; the guards then run again before stacking (final-review fix F1).
        bool reworld = false;
        var events = ImmutableArray<GameEvent>.Empty;
        for (var step = entersAt; step < PipelineStep.Stacking; step++)
        {
            if (skips.Contains(step) || (step == PipelineStep.Recheck && !changed))
            {
                continue;
            }

            ran.Add(step);
            var result = step switch
            {
                PipelineStep.Blocks => StepResult.Stopped(Blocks(p)),
                PipelineStep.Contest => StepResult.Stopped(application.ContestPassed ? null : ConditionResistReason.SavePassed),
                PipelineStep.Gear => Gear(p),
                PipelineStep.Resolve => Resolve(p),
                PipelineStep.Transform => Transform(p),
                PipelineStep.Recheck => Recheck(p),
                PipelineStep.CancelOverride => CancelOverride(p),

                // The rider gate (M2) and the ward (M2) are seams.
                _ => StepResult.Continue,
            };
            if (!result.Events.IsDefaultOrEmpty)
            {
                events = events.AddRange(result.Events);
            }

            if (result.Replacement is { } replacement)
            {
                p = replacement;
                changed = true;
            }

            if (result.State is { } state)
            {
                // Step 8's ends change the world: the application is prepared again against it, keeping the transform
                // in play. No end changes what Prepare reads (the holder, the fight, the record), but re-preparing keeps
                // that an invariant rather than an argument. A transform an end's onEnd made uses the application's
                // damage event (F2), so the outcome reports it and its onApply carries a used one.
                var app = result.TransformUsed && p.App.DamageEvent is not null ? p.App with { DamageEvent = new DamageEvent(true) } : p.App;
                p = Prepare(p.Rules, state, app) with { Transform = p.Transform };
                reworld = true;
            }

            if (result.Stop is { } reason)
            {
                return Resisted(p, reason, ran.ToImmutable(), events);
            }
        }

        // Final-review fix F1: step 8's ends (an onEnd, a Steeled grant, a removed lockout part) can change what the
        // guards read, so the guard list runs again on the re-prepared application, hard-like recomputed, before
        // stacking; a refusal resists with its reason, keeping step 8's events and state. Composure is not re-run: an
        // override still sidesteps the composure its own end grants (the M1-12b note flagged for the CO owner, C19).
        if (reworld && Guards.Check(p.Rules, p.S, p.App, p.Definition, p.Terms, excluded: Pending(p), skip: Guard.Composure) is { } late)
        {
            return Resisted(p, late, ran.ToImmutable(), events);
        }

        if (!skips.Contains(PipelineStep.Stacking))
        {
            ran.Add(PipelineStep.Stacking);
        }

        var committed = Stacking(p, ran.ToImmutable(), events);

        // A talisman is applied at once, every step skipped (CO 9.2's entry table): nothing runs after its insert.
        return committed.Outcome.Kind == ConditionOutcomeKind.Resisted || application.Entry == ConditionEntry.Talisman
            ? committed
            : AfterInsert(p, committed);
    }

    /// <summary>
    /// The CO 6.3 replacement (plan call 6): a refresh, not an end. The held instance <paramref name="held"/> is removed
    /// with no <see cref="ConditionEnded"/>, no Steeled and no <c>onEnd</c>; <paramref name="application"/> is inserted
    /// fresh through <see cref="Insert"/> (a new seq, the applied phase now, its source and difficulty, own-turn
    /// recomputed, the held instance's marked-hard mark kept: a lockout is marked for its lifetime, CO 6.6); every instance sustained by the old seq is re-pointed to the new one; and one
    /// <see cref="ConditionApplied"/> with <c>New: false</c> is emitted.
    /// </summary>
    internal static (ImmutableArray<GameEvent> Events, GameState Next) Replace(
        RulesContext rules, GameState s, EffectInstance held, ConditionApplication application)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(held);
        ArgumentNullException.ThrowIfNull(application);
        long old = held.Seq;
        long fresh = s.NextEffectSeq;
        // A lockout is marked hard for its lifetime (CO 6.6): a refresh keeps the mark.
        var options = Options(application) with { MarkedHard = application.MarkedHard || held.Condition is { MarkedHard: true } };
        var (_, inserted) = Insert(rules, Effects.Remove(s, old), application.ConditionId, application.Target, application.Source, options);
        var effects = inserted.Effects;
        for (int i = 0; i < effects.Length; i++)
        {
            if (effects[i].Condition is { } c && c.SustainedBy == old)
            {
                effects = effects.SetItem(i, effects[i] with { Condition = c with { SustainedBy = fresh } });
            }
        }

        var instance = Find(inserted, fresh)!;
        return (
            [new ConditionApplied(fresh, application.ConditionId, application.Target, application.Source, instance.Condition!.Value, false)],
            inserted with { Effects = effects });
    }

    // What one of steps 2 to 8 hands the driver (the Task 2 review): Stop, the reason the pipeline stops (null: go on);
    // Replacement, the application the condition became (steps 5 and 6: the driver marks it changed and runs the
    // re-check); and Events and State, what the step did to the world before the insert (step 8's cancel and override),
    // threaded into every later step (the application re-prepared against the new state) and into the commit or the
    // resist; TransformUsed, whether those ends' onEnd applications used the damage event's transform (F2).
    private readonly record struct StepResult(
        ConditionResistReason? Stop = null,
        Pass? Replacement = null,
        ImmutableArray<GameEvent> Events = default,
        GameState? State = null,
        bool TransformUsed = false)
    {
        public static StepResult Continue => default;

        public static StepResult Stopped(ConditionResistReason? reason) => new(Stop: reason);

        public static StepResult Became(Pass replacement) => new(Replacement: replacement);
    }

    // The application with what every step reads: its definition, holder, value and resolved terms; and Transform, the
    // transform in play once step 6 has met one (plan call 19).
    private sealed record Pass(
        RulesContext Rules,
        GameState S,
        ConditionApplication App,
        ConditionDefinition Definition,
        Unit Holder,
        int Value,
        ImmutableArray<DurationTerm> Terms,
        TransformInPlay? Transform = null);

    // A transform met at step 6: its source instance's seq and the relation.
    private sealed record TransformInPlay(long Source, Relation.Transform Relation)
    {
        // The source is consumed only when the condition applied is the transform's into (CO 9.1: "when R is applied").
        public bool Consumes(ConditionApplication app) =>
            Relation.Consumes && string.Equals(app.ConditionId, Relation.Into, StringComparison.Ordinal);
    }

    // The pending transform source: the seq step 9 will consume, or null. It is not in the lockout set (F5): it does not
    // last to the wearer's next turn end.
    private static long? Pending(Pass p) => p.Transform is { } inPlay && inPlay.Consumes(p.App) ? inPlay.Source : null;

    // Validates the application (caller bugs throw) and resolves its terms as Insert will (plan call 7).
    private static Pass Prepare(RulesContext rules, GameState s, ConditionApplication app)
    {
        ArgumentNullException.ThrowIfNull(app.ConditionId);
        var definition = rules.Condition(app.ConditionId);
        var holder = s.FindUnit(app.Target)
            ?? throw new ArgumentException($"Target unit {app.Target.Value} is not in the state.", nameof(app));
        int value = Value(definition, app.Value);
        if (app.Worsen < 0)
        {
            throw new ArgumentException($"Worsen is at least 0; {app.Worsen} was given.", nameof(app));
        }

        ImmutableArray<DurationTerm> terms;
        bool onOutOfCombat = false;
        if (app.Duration is { } given)
        {
            // Checked enemy-facing here: a party-facing band breach is step 2's PartyFacing resist (guard 4), not a
            // throw, so a relation's override (data, checked enemy-facing at load) is resisted on a party holder.
            CheckOverride(rules, definition, given, partyFacing: false);
            terms = given;
        }
        else
        {
            onOutOfCombat = s.Combat is null && !definition.OutOfCombat.IsEmpty;
            terms = onOutOfCombat ? definition.OutOfCombat : definition.Duration;
        }

        terms = Sorted(terms);

        // Plan call 7: every caller records a difficulty for a repeat save (call 8), so a missing one is a caller bug.
        if (app.RecordedDifficulty is null
            && (DurationTerm.HasRepeatSave(terms) || (onOutOfCombat && DurationTerm.HasRepeatSave(definition.Duration))))
        {
            throw new ArgumentException(
                $"{definition.Id}'s terms (or the in-combat duration its out-of-combat list switches to) roll a repeat save, "
                + "which needs a recorded difficulty.",
                nameof(app));
        }

        return new Pass(rules, s, app, definition, holder, value, terms);
    }

    // Step 2, the blocks: first one grapple per holder (M1-14a plan call 6; owner ruling 5), then plan call 13's guards,
    // in order (Guards.Check). The step-7 re-check runs this too, so a condition changed into cond.grappled meets it.
    private static ConditionResistReason? Blocks(Pass p) =>
        OneGrapple(p) ?? Guards.Check(p.Rules, p.S, p.App, p.Definition, p.Terms, excluded: Pending(p));

    // M1-14a plan call 6: a cond.grappled whose source unit is already the source of a cond.grappled instance is resisted
    // AlreadyGrappling. Multi-grabs are Later.
    private static ConditionResistReason? OneGrapple(Pass p) =>
        string.Equals(p.App.ConditionId, GrappledId, StringComparison.Ordinal)
            && p.App.Source.Unit is { } source
            && Grapples(p.S, source)
            ? ConditionResistReason.AlreadyGrappling
            : null;

    // The gear step (AR 14.1, AR-51; M1-17g-1 lead's call 1): the first gear prevention that fires on the application
    // (Armour.GearPreventionOf, which names no gear id here) stops it with ArmourVerb, after spending its use: the spend's
    // events and state go to the driver, which re-prepares on the state, so the spend survives the stop. A miss continues
    // with no state, so the guards are not re-run.
    private static StepResult Gear(Pass p)
    {
        if (Items.Armour.GearPreventionOf(p.Rules, p.S, p.App) is not { } g)
        {
            return StepResult.Continue;
        }

        var (next, events) = Items.Armour.SpendGearPrevention(p.Rules, p.S, p.App.Target, p.App.ConditionId, g);
        return new StepResult(Stop: ConditionResistReason.ArmourVerb, Events: events, State: next);
    }

    // Step 5: boss resolve (a seam, M1-24), then the Unyielding downgrade (plan call 16; CO 12.3). On an Unyielding
    // holder a hard application becomes its boss.downgrade, or is resisted Unyielding when that is "none". The new
    // application keeps the source, entry, difficulty and every other field, but not the value, worsen or duration
    // override, which were the hard condition's: the downgrade lands on its own record's.
    private static StepResult Resolve(Pass p)
    {
        if (!p.Definition.IsHard || Held(p.S, UnyieldingId, p.App.Target) is null)
        {
            return StepResult.Continue;
        }

        // Validation sets a downgrade on every hard record but an engineState one; such a one, should it reach here, is
        // resisted.
        if (p.Definition.Downgrade is not { } downgrade || string.Equals(downgrade, NoDowngrade, StringComparison.Ordinal))
        {
            return StepResult.Stopped(ConditionResistReason.Unyielding);
        }

        var app = p.App with { ConditionId = downgrade, Value = null, Worsen = 0, Duration = null };
        return StepResult.Became(Prepare(p.Rules, p.S, app));
    }

    // Step 6, transform (plan call 19; CO 9.1, 9.2; owner ruling 2: condition-incoming only). It runs unless the
    // application's damage event has used its transform (a transform result's onApply carries a used one). The first
    // instance on the target, in seq order, with a transform by the incoming condition wins: the application becomes its
    // into, on into's own record (the value, worsen, duration override and mark were the incoming condition's). If into
    // is a tier the source may not apply here, by a dry run of guards 1 to 4 (Steeled, exclusivity, the depth gate, the
    // party-facing band), the fallback is used instead, or a "none" fallback is resisted with the refusing guard's
    // reason, naming the incoming condition. Every other guard acts at the re-check. From here the transform is in play
    // and the damage event's transform is used; nothing is consumed until step 9.
    private static StepResult Transform(Pass p)
    {
        if (p.App.DamageEvent is { TransformUsed: true })
        {
            return StepResult.Continue;
        }

        foreach (var e in p.S.Effects)
        {
            if (e.Holder != p.App.Target || e.Condition is null || p.Rules.FindCondition(e.EffectId) is not { } owner)
            {
                continue;
            }

            foreach (var relation in owner.Relations)
            {
                if (relation is not Relation.Transform transform
                    || !string.Equals(transform.By, p.App.ConditionId, StringComparison.Ordinal))
                {
                    continue;
                }

                var inPlay = new TransformInPlay(e.Seq, transform);
                var into = Becomes(p, transform.Into, inPlay);
                if (DryRun(into) is not { } refused)
                {
                    return StepResult.Became(into);
                }

                // The stop carries the incoming application with the transform in play, so the outcome reports it used.
                return string.Equals(transform.Fallback, Relation.NoFallback, StringComparison.Ordinal)
                    ? new StepResult(Stop: refused, Replacement: p with { Transform = inPlay })
                    : StepResult.Became(Becomes(p, transform.Fallback, inPlay));
            }
        }

        return StepResult.Continue;
    }

    // The application as the condition `id` (a transform's into or fallback), on that record's own value and duration.
    private static Pass Becomes(Pass p, string id, TransformInPlay inPlay) =>
        Prepare(p.Rules, p.S, p.App with { ConditionId = id, Value = null, Worsen = 0, Duration = null, MarkedHard = false })
            with { Transform = inPlay };

    // Step 6's dry run (plan call 19): "a tier the source may not apply to this target" is guards 1 to 4 only.
    private static ConditionResistReason? DryRun(Pass p) =>
        Guards.Check(p.Rules, p.S, p.App, p.Definition, p.Terms, Guard.PartyFacing, Pending(p));

    // Step 7, the re-check of a changed condition (plan calls 13, 16 and 19; CO 9.2): "steps 2, the gear step, 4 and 5
    // run once more against the new condition". The whole guard list, hard-like recomputed, then the gear step (M1-17g-1
    // lead's call 2) unless the application's entry skips it (CO 9.2's entry table: an onApply/onEnd relation and a staged
    // last stage skip the gear step here too; a relation's spend would otherwise also reach Conditions.SortHeld on the
    // combat-start path, which throws on any other event type), then step 5 once more (the ward is a seam). A change
    // there (a downgrade, or a "none" one) is the second change, which is not re-checked: the transform's fallback is
    // used when one is in play and differs from the condition as it stands; otherwise it is resisted with the reason
    // that refused it (step 5's: Unyielding). The fallback still meets step 6's dry run, so that no hard-control
    // invariant (Steeled, one hard control, the depth gate, the party-facing band) is skipped; a refusal there resists
    // with its reason.
    private static StepResult Recheck(Pass p)
    {
        if (Blocks(p) is { } guard)
        {
            return StepResult.Stopped(guard);
        }

        if (!EntryTable.Of(p.App.Entry).Skips.Contains(PipelineStep.Gear))
        {
            var gear = Gear(p);
            if (gear.Stop is not null)
            {
                return gear;
            }
        }

        var again = Resolve(p);
        if (again.Stop is null && again.Replacement is null)
        {
            return StepResult.Continue;
        }

        if (p.Transform is { } inPlay
            && !string.Equals(inPlay.Relation.Fallback, Relation.NoFallback, StringComparison.Ordinal)
            && !string.Equals(inPlay.Relation.Fallback, p.App.ConditionId, StringComparison.Ordinal))
        {
            var fallback = Becomes(p, inPlay.Relation.Fallback, inPlay);
            return DryRun(fallback) is { } refused ? StepResult.Stopped(refused) : StepResult.Became(fallback);
        }

        return StepResult.Stopped(again.Stop ?? ConditionResistReason.Unyielding);
    }

    // Step 8, cancel then override (plan call 19; CO 9.1, 9.2). Cancel: the first instance on the target, in seq order,
    // that the incoming record cancels ends Cancelled through End (so its sustained cascade, its onEnd, a Steeled and
    // composure follow), and the pipeline stops Cancelled: "A cancel ends processing" (Review Focus 5). Override: every
    // instance the incoming record's override selectors match ends Overridden, in seq order, through End, except a
    // pending transform source (one step 9 will consume); then step 9 runs. Each end carries the application's damage
    // event to its onEnd applications (F2): a used one when a transform is in play or the event came in used, else the
    // application's own; a transform one of them makes uses it for the ends after it and is reported back.
    private static StepResult CancelOverride(Pass p)
    {
        var s = p.S;
        DamageEvent? damageEvent = TransformUsed(p) ? new DamageEvent(TransformUsed: true) : p.App.DamageEvent;
        foreach (var e in s.Effects)
        {
            if (e.Holder != p.App.Target || e.Condition is null)
            {
                continue;
            }

            foreach (var relation in p.Definition.Relations)
            {
                if (relation is Relation.Cancel cancel && string.Equals(cancel.With, e.EffectId, StringComparison.Ordinal))
                {
                    var (cancelled, next, used) = End(p.Rules, s, e.Seq, ConditionEndReason.Cancelled, damageEvent);
                    return new StepResult(Stop: ConditionResistReason.Cancelled, Events: cancelled, State: next, TransformUsed: used);
                }
            }
        }

        long? pending = Pending(p);
        var due = new List<long>();
        foreach (var e in s.Effects)
        {
            if (e.Holder != p.App.Target || e.Condition is null || e.Seq == pending || p.Rules.FindCondition(e.EffectId) is not { } d)
            {
                continue;
            }

            foreach (var relation in p.Definition.Relations)
            {
                if (relation is Relation.Override o && o.Target.Matches(p.Definition, d))
                {
                    due.Add(e.Seq);
                    break;
                }
            }
        }

        if (due.Count == 0)
        {
            return StepResult.Continue;
        }

        var events = ImmutableArray.CreateBuilder<GameEvent>();
        bool transformUsed = false;
        foreach (long seq in due)
        {
            // Each may already be gone, ended by an earlier one's cascade or onEnd.
            if (Find(s, seq) is not null)
            {
                var (overridden, next, used) = End(p.Rules, s, seq, ConditionEndReason.Overridden, damageEvent);
                events.AddRange(overridden);
                s = next;
                if (used)
                {
                    transformUsed = true;
                    damageEvent = new DamageEvent(TransformUsed: true);
                }
            }
        }

        return new StepResult(Events: events.ToImmutable(), State: s, TransformUsed: transformUsed);
    }

    // Step 9: stacking (plan calls 5 and 6), then the instance is applied, marked hard when it completes a lockout.
    // `prior` holds the events of the steps before it.
    private static (ImmutableArray<GameEvent> Events, GameState Next, ConditionOutcome Outcome, ImmutableArray<PipelineStep> Ran) Stacking(
        Pass p, ImmutableArray<PipelineStep> ran, ImmutableArray<GameEvent> prior)
    {
        // Plan call 14: an application that completes a composite lockout is inserted marked hard for its lifetime. The
        // lockout set is the guards' (F5: without a pending transform source).
        var app = Guards.CompletesLockout(p.Rules, p.S, p.App.Target, p.Definition, Pending(p)) ? p.App with { MarkedHard = true } : p.App;
        if (Held(p.S, app.ConditionId, app.Target) is not { } existing)
        {
            // With no instance, Worsen is ignored and the base value lands (CO 6.4).
            long fresh = p.S.NextEffectSeq;
            var (inserted, next) = Insert(p.Rules, p.S, app.ConditionId, app.Target, app.Source, Options(app));
            return Committed(p, ConditionOutcomeKind.Applied, fresh, prior.AddRange(inserted), next, ran);
        }

        if (IsCoreId(app.ConditionId))
        {
            // M1-12a's re-stamp, in place: the seq is kept.
            var (restamped, next) = Insert(p.Rules, p.S, app.ConditionId, app.Target, app.Source, Options(app));
            return Committed(p, ConditionOutcomeKind.Replaced, existing.Seq, prior.AddRange(restamped), next, ran);
        }

        var (_, held) = Read(p.Rules, existing);
        var intensity = p.Definition.Intensity;
        if (intensity.NoRefresh || intensity.Kind == IntensityKind.Staged)
        {
            return Resisted(p, ConditionResistReason.AlreadyPresent, ran, prior);
        }

        if (intensity.Kind == IntensityKind.Accumulating)
        {
            int cap = intensity.LevelCap ?? 1;
            return held.Value >= cap
                ? Resisted(p, ConditionResistReason.AlreadyPresent, ran, prior)
                : Raise(p, existing, held, held.Value + 1, ran, prior);
        }

        if (app.Worsen > 0)
        {
            int cap = intensity.ValueCap ?? 1;
            return held.Value >= cap
                ? Resisted(p, ConditionResistReason.AlreadyPresent, ran, prior)
                : Raise(p, existing, held, (int)Math.Min((long)held.Value + app.Worsen, cap), ran, prior);
        }

        if (!Replaces(p.S, app.Target, p.Value, p.Terms, held))
        {
            return Resisted(p, ConditionResistReason.AlreadyPresent, ran, prior);
        }

        long replacement = p.S.NextEffectSeq;
        var (replaced, after) = Replace(p.Rules, p.S, existing, app);
        return Committed(p, ConditionOutcomeKind.Replaced, replacement, prior.AddRange(replaced), after, ran);
    }

    // CO 6.3: a higher value replaces the held instance; an equal one only with a later effective end.
    private static bool Replaces(GameState s, UnitId target, int value, ImmutableArray<DurationTerm> terms, ConditionState held)
    {
        var incoming = new ConditionState(value, s.Phase, 0, terms, ChargesOf(terms), null, null, null, false, false);
        return value > held.Value
            || (value == held.Value && Later(EffectiveEnd(s, target, incoming), EffectiveEnd(s, target, held)));
    }

    /// <summary>
    /// The final-review fix F4 (S1): the seq of the marked-hard instance of <paramref name="app"/>'s condition on its
    /// target that step 9 would replace under CO 6.3 (a non-core, refreshable, non-staged, non-accumulating definition,
    /// no worsen, and a higher value or a later effective end), or null. Such a refresh makes a fresh hard-like instance,
    /// so the guards treat it as hard-like (<see cref="Guards.Check"/>). <paramref name="d"/> and
    /// <paramref name="terms"/> are the application's definition and resolved terms.
    /// </summary>
    internal static long? RefreshesMarked(GameState s, ConditionApplication app, ConditionDefinition d, ImmutableArray<DurationTerm> terms)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(app);
        ArgumentNullException.ThrowIfNull(d);
        if (IsCoreId(app.ConditionId) || Held(s, app.ConditionId, app.Target) is not { Condition: { MarkedHard: true } held } existing)
        {
            return null;
        }

        var intensity = d.Intensity;
        if (intensity.NoRefresh || intensity.Kind is IntensityKind.Staged or IntensityKind.Accumulating || app.Worsen > 0)
        {
            return null;
        }

        return Replaces(s, app.Target, Value(d, app.Value), terms, held) ? existing.Seq : null;
    }

    // Step 9 after the insert (plan call 19; CO 9.2: "then the instance is applied (a consumed transform source ends
    // now), then onApply runs, then engine grants"), its events after the commit's ConditionApplied:
    // 1. a consumed transform source ends Transformed, through End (no onEnd; Steeled if it was hard-like), only when the
    //    condition applied is the transform's into: a fallback, a downgrade or a re-check change leaves it in place;
    //    then the Incapacitated sweep (M1-13a plan call 6; IncapacitationSweep);
    // 2. on a new instance (applied fresh, or replaced under CO 6.3; not one raised in place), each onApply in data
    //    order: entry Relation, the applied instance's source, its recorded difficulty and source faction (plan call 8),
    //    the relation's duration and value, to its holder or to its source unit (skipped when that is the environment or
    //    gone); a linked one (M1-13a plan call 4) is sustained by the parent instance, so it ends with it. A transform
    //    result's onApply carries a used damage event; any other shares the application's, and a
    //    transform it makes is reported in the outcome, so Land threads it to the next condition. A pending Steeled
    //    (F3) is carried to an onApply on the target only: the Steeled has still not been granted, and it is the
    //    target's (M1-13a plan call 7: one to the source does not inherit it);
    // 3. engine grants: none is made at the insert (Steeled and composure come from End; Surprised is granted at
    //    combat-start step 3, in Turns.BeforeInitiative, M1-13a plan call 12).
    // The outcome's kind, value and terms stay the commit's.
    private static (ImmutableArray<GameEvent> Events, GameState Next, ConditionOutcome Outcome, ImmutableArray<PipelineStep> Ran) AfterInsert(
        Pass p, (ImmutableArray<GameEvent> Events, GameState Next, ConditionOutcome Outcome, ImmutableArray<PipelineStep> Ran) committed)
    {
        var (events, s, outcome, ran) = committed;
        var parentInstance = Held(s, p.App.ConditionId, p.App.Target)!;
        var parent = parentInstance.Condition!;
        if (p.Transform is { } inPlay && inPlay.Consumes(p.App) && Find(s, inPlay.Source) is not null)
        {
            var (consumed, next) = End(p.Rules, s, inPlay.Source, ConditionEndReason.Transformed);
            events = events.AddRange(consumed);
            s = next;
        }

        // M1-13a plan call 6: an application that made the target incapacitated ends its Hidden and Dodging and the
        // grapples it holds, before onApply. The state before is the one stacking ran on: a refresh is not a gain.
        var (swept, afterSweep) = IncapacitationSweep(p.Rules, p.S, s, p.App.Target);
        events = events.AddRange(swept);
        s = afterSweep;

        if (outcome.Kind is not (ConditionOutcomeKind.Applied or ConditionOutcomeKind.Replaced))
        {
            return (events, s, outcome, ran);
        }

        bool used = outcome.TransformUsed;
        foreach (var relation in p.Definition.Relations)
        {
            if (relation is not Relation.OnApply onApply)
            {
                continue;
            }

            var to = onApply.To == RelationTo.Holder ? p.App.Target : p.App.Source.Unit;
            if (to is not { } recipient || s.FindUnit(recipient) is null)
            {
                continue;
            }

            DamageEvent? damageEvent = p.Transform is not null
                ? new DamageEvent(TransformUsed: true)
                : p.App.DamageEvent is not null ? new DamageEvent(used) : null;
            var (applied, after, child, _) = Run(
                p.Rules,
                s,
                new ConditionApplication(
                    onApply.Apply,
                    recipient,
                    p.App.Source,
                    ConditionEntry.Relation,
                    Value: onApply.Value,
                    Duration: onApply.Duration,
                    RecordedDifficulty: parent.RecordedDifficulty,
                    SustainedBy: onApply.Linked ? parentInstance.Seq : null,
                    SourceFaction: parent.SourceFaction,
                    DamageEvent: damageEvent,
                    PendingSteeled: p.App.PendingSteeled && recipient == p.App.Target));
            events = events.AddRange(applied);
            s = after;
            used |= damageEvent is not null && child.TransformUsed;
        }

        return (events, s, outcome with { TransformUsed = used }, ran);
    }

    // CO 6.4 / 6.5: the value rises in place, keeping the seq, source, terms, count and applied phase.
    private static (ImmutableArray<GameEvent> Events, GameState Next, ConditionOutcome Outcome, ImmutableArray<PipelineStep> Ran) Raise(
        Pass p, EffectInstance existing, ConditionState held, int value, ImmutableArray<PipelineStep> ran, ImmutableArray<GameEvent> prior)
    {
        var raised = existing with { Condition = held with { Value = value } };
        var next = p.S with { Effects = p.S.Effects.SetItem(p.S.Effects.IndexOf(existing), raised) };
        var events = prior.Add(new ConditionApplied(existing.Seq, existing.EffectId, existing.Holder, existing.Source, value, false));
        return Committed(p, ConditionOutcomeKind.Raised, existing.Seq, events, next, ran);
    }

    // The outcome of a commit, read from the instance the stacking branch committed (seq `seq`).
    private static (ImmutableArray<GameEvent> Events, GameState Next, ConditionOutcome Outcome, ImmutableArray<PipelineStep> Ran) Committed(
        Pass p, ConditionOutcomeKind kind, long seq, ImmutableArray<GameEvent> events, GameState next, ImmutableArray<PipelineStep> ran)
    {
        var state = Find(next, seq)!.Condition!;
        return (events, next, new ConditionOutcome(kind, p.App.ConditionId, null, state.Value, state.Terms, TransformUsed(p)), ran);
    }

    // A stop: the events of the steps before it, then one ConditionResisted naming the application as it now stands.
    private static (ImmutableArray<GameEvent> Events, GameState Next, ConditionOutcome Outcome, ImmutableArray<PipelineStep> Ran) Resisted(
        Pass p, ConditionResistReason reason, ImmutableArray<PipelineStep> ran, ImmutableArray<GameEvent> prior) =>
        (
            prior.Add(new ConditionResisted(p.App.ConditionId, p.App.Target, p.App.Source, reason)),
            p.S,
            new ConditionOutcome(ConditionOutcomeKind.Resisted, p.App.ConditionId, reason, p.Value, p.Terms, TransformUsed(p)),
            ran);

    // The damage event has used its transform: it came in used, or step 6 met a transform (plan call 19).
    private static bool TransformUsed(Pass p) => p.Transform is not null || p.App.DamageEvent is { TransformUsed: true };

    private static ConditionInsert Options(ConditionApplication app) =>
        new(app.Value, app.RecordedDifficulty, app.Duration, app.SustainedBy, app.SourceFaction, app.MarkedHard);

    /// <summary>
    /// Plan call 6: which future wearer turn end the instance <paramref name="c"/> on <paramref name="holder"/> ends at
    /// (0: the next unprocessed one), or null for never. Left − 1, plus 1 when the holder's next unprocessed turn end is
    /// the current turn's and the instance was applied at or after that turn's Act phase, so the counting test will not
    /// count it there. The lockout set (<see cref="Guards.CompletesLockout"/>) reads it too.
    /// </summary>
    internal static long? EffectiveEnd(GameState s, UnitId holder, ConditionState c)
    {
        if (Left(c.Terms, c) is not { } left)
        {
            return null;
        }

        long end = left - 1;
        if (CurrentAct(s, holder) is { } act && !Clock.Counts(c, act))
        {
            end++;
        }

        return end;
    }

    // A later effective end: never beats any turn, and two nevers tie.
    private static bool Later(long? incoming, long? held) =>
        incoming is { } a ? held is { } b && a > b : held is not null;

    // The Act phase of the holder's current turn when its next unprocessed turn end is that turn's: in its turn-start
    // step or Act phase in combat (it holds the turn), or in a tick's turn-start step or Act phase out of combat.
    private static long? CurrentAct(GameState s, UnitId holder)
    {
        if (s.Step is not (ClockStep.TurnStart or ClockStep.Act))
        {
            return null;
        }

        if (s.Combat is { } combat
            && (combat.TurnVacated || combat.BeforeRound1 || combat.Current >= combat.Order.Length || combat.CurrentUnit != holder))
        {
            return null;
        }

        return s.Step == ClockStep.Act ? s.Phase : s.Phase + 1;
    }
}
