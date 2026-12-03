using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Dungeon.Core.Canonical;
using Dungeon.Core.Effects;

namespace Dungeon.Core.Conditions;

/// <summary>The kind of a condition relation (CO 9.1; M1-12b plan call 17), written lower camel. <c>implies</c> is a top-level list.</summary>
public enum RelationKind
{
    /// <summary><c>onApply {apply, to, duration?, value?}</c>: gaining it applies a separate instance of another.</summary>
    OnApply,

    /// <summary><c>onEnd {apply, reasons | except, duration?, value?}</c>: its end, for a listed reason, applies another.</summary>
    OnEnd,

    /// <summary><c>cancel {with}</c>: incoming meets held, both go (declared on both sides).</summary>
    Cancel,

    /// <summary><c>override {target}</c>: incoming removes what the selector matches, then applies.</summary>
    Override,

    /// <summary><c>suppress {target, parts?}</c>: while held, what the selector matches does nothing.</summary>
    Suppress,

    /// <summary><c>blocks {target}</c>: while held, what the selector matches cannot be gained.</summary>
    Blocks,

    /// <summary><c>transform {by: {condition}, into, fallback, consumes?}</c>: incoming on held produces another.</summary>
    Transform,
}

/// <summary>A part of a condition that <c>suppress</c> can stop (CO 8), written lower camel. Cures are M2.</summary>
public enum SuppressPart
{
    /// <summary>Its tick.</summary>
    Tick,

    /// <summary>Its modifiers, implied flags and blocks.</summary>
    Modifiers,

    /// <summary>Its data triggers (not its event-driven ends: suppression never stops a countdown).</summary>
    Triggers,
}

/// <summary>Who an <c>onApply</c> gives its condition to, written lower camel.</summary>
public enum RelationTo
{
    /// <summary>The holder of the new instance (the default).</summary>
    Holder,

    /// <summary>The new instance's source.</summary>
    Source,
}

/// <summary>
/// A relation's target (M1-12b plan call 17): exactly one of a condition id, a tag, or every condition
/// (<paramref name="All"/>, in <c>suppress</c> only). A selector never matches its own record, a core definition or an
/// <c>engineState</c> record (<see cref="Matches"/>).
/// </summary>
public sealed record ConditionSelector(string? Condition, string? Tag, bool All) : ICanonical
{
    /// <summary>
    /// True when this selector, on <paramref name="owner"/>'s record, matches <paramref name="d"/>: never the owner itself,
    /// a core definition or an <c>engineState</c> record; otherwise by id, by tag, or always for <see cref="All"/>.
    /// </summary>
    public bool Matches(ConditionDefinition owner, ConditionDefinition d)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(d);
        if (string.Equals(owner.Id, d.Id, StringComparison.Ordinal) || Conditions.IsCoreId(d.Id) || d.HasTag(Conditions.EngineStateTag))
        {
            return false;
        }

        return All
            || (Condition is { } id && string.Equals(id, d.Id, StringComparison.Ordinal))
            || (Tag is { } tag && d.HasTag(tag));
    }

    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(3);
        w.OptionalString(0, Condition);
        w.OptionalString(1, Tag);
        w.Bool(2, All);
        w.EndRecord();
    }
}

/// <summary>
/// One relation of a condition record (CO 9.1; M1-12b plan call 17), in file order. The nested records are the kinds.
/// Every kind is parsed and validated at load. The query kinds (<c>suppress</c>, <c>blocks</c>) are read by
/// <see cref="Relations"/>; the step kinds act in the pipeline (<c>transform</c> at step 6, <c>cancel</c> and
/// <c>override</c> at step 8, <c>onApply</c> after step 9's insert) and in <c>Conditions.End</c> (<c>onEnd</c>; M1-12b plan
/// call 19). The records compare their array fields by reference.
/// </summary>
public abstract record Relation : ICanonical
{
    /// <summary>A transform's <c>"none"</c> fallback: "no effect" (CO 19).</summary>
    public const string NoFallback = "none";

    // Only the nested records derive from it.
    private Relation()
    {
    }

    /// <summary>The kind.</summary>
    public abstract RelationKind Kind { get; }

    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        // One tagged layout for every kind: the kind, then each field (absent, empty or false where the kind has none).
        // A duration override is never empty, so an absent one is written as an empty list.
        string? apply = null;
        var to = RelationTo.Holder;
        var duration = ImmutableArray<DurationTerm>.Empty;
        int? value = null;
        var reasons = ImmutableArray<ConditionEndReason>.Empty;
        bool except = false;
        ConditionSelector? target = null;
        var parts = ImmutableArray<SuppressPart>.Empty;
        string? by = null;
        string? fallback = null;
        bool consumes = false;
        bool linked = false;
        switch (this)
        {
            case OnApply r:
                (apply, to, duration, value, linked) = (r.Apply, r.To, r.Duration ?? duration, r.Value, r.Linked);
                break;
            case OnEnd r:
                (apply, duration, value, reasons, except) = (r.Apply, r.Duration ?? duration, r.Value, r.Reasons, r.Except);
                break;
            case Cancel r:
                apply = r.With;
                break;
            case Override r:
                target = r.Target;
                break;
            case Suppress r:
                (target, parts) = (r.Target, r.Parts);
                break;
            case Blocks r:
                target = r.Target;
                break;
            case Transform r:
                (apply, by, fallback, consumes) = (r.Into, r.By, r.Fallback, r.Consumes);
                break;
        }

        w.BeginRecord(13);
        w.Enum(0, Kind);
        w.OptionalString(1, apply);
        w.Enum(2, to);
        w.List(3, duration, (iw, t) => iw.Record(0, t));
        w.OptionalInt32(4, value);
        w.List(5, reasons, (iw, r) => iw.Enum(0, r));
        w.Bool(6, except);
        w.OptionalRecord(7, target);
        w.List(8, parts, (iw, p) => iw.Enum(0, p));
        w.OptionalString(9, by);
        w.OptionalString(10, fallback);
        w.Bool(11, consumes);
        w.Bool(12, linked);
        w.EndRecord();
    }

    /// <summary>
    /// <c>onApply</c>: gaining the condition applies <paramref name="Apply"/> to <paramref name="To"/>, with an optional
    /// duration override and value. <paramref name="Linked"/> (M1-13a plan call 4) sustains the applied instance by the
    /// parent's (<see cref="ConditionState.SustainedBy"/>), so it ends with the parent through the sustained cascade; the
    /// applied record is beneficial with no duration terms, and the parent is <c>noRefresh</c>.
    /// </summary>
    public sealed record OnApply(string Apply, RelationTo To, ImmutableArray<DurationTerm>? Duration, int? Value, bool Linked = false) : Relation
    {
        /// <inheritdoc />
        public override RelationKind Kind => RelationKind.OnApply;
    }

    /// <summary>
    /// <c>onEnd</c>: ending for one of <paramref name="Reasons"/> (or, with <paramref name="Except"/>, for any reason but
    /// them) applies <paramref name="Apply"/> to the holder, with an optional duration override and value.
    /// </summary>
    public sealed record OnEnd(string Apply, ImmutableArray<ConditionEndReason> Reasons, bool Except, ImmutableArray<DurationTerm>? Duration, int? Value) : Relation
    {
        /// <inheritdoc />
        public override RelationKind Kind => RelationKind.OnEnd;

        /// <summary>True when an end for <paramref name="reason"/> fires this relation.</summary>
        public bool Admits(ConditionEndReason reason) => Reasons.Contains(reason) != Except;
    }

    /// <summary><c>cancel</c>: meeting <paramref name="With"/>, both are removed (declared on both sides).</summary>
    public sealed record Cancel(string With) : Relation
    {
        /// <inheritdoc />
        public override RelationKind Kind => RelationKind.Cancel;
    }

    /// <summary><c>override</c>: arriving, it removes what <paramref name="Target"/> matches, then applies.</summary>
    public sealed record Override(ConditionSelector Target) : Relation
    {
        /// <inheritdoc />
        public override RelationKind Kind => RelationKind.Override;
    }

    /// <summary><c>suppress</c>: while held, <paramref name="Parts"/> of what <paramref name="Target"/> matches do nothing.</summary>
    public sealed record Suppress(ConditionSelector Target, ImmutableArray<SuppressPart> Parts) : Relation
    {
        /// <inheritdoc />
        public override RelationKind Kind => RelationKind.Suppress;
    }

    /// <summary><c>blocks</c>: while held, what <paramref name="Target"/> matches cannot be gained.</summary>
    public sealed record Blocks(ConditionSelector Target) : Relation
    {
        /// <inheritdoc />
        public override RelationKind Kind => RelationKind.Blocks;
    }

    /// <summary>
    /// <c>transform</c>: an incoming <paramref name="By"/> on the held condition produces <paramref name="Into"/>, or
    /// <paramref name="Fallback"/> (a condition id or <see cref="NoFallback"/>) when <paramref name="Into"/> may not land;
    /// <paramref name="Consumes"/> ends the held condition with reason <c>transformed</c>.
    /// </summary>
    public sealed record Transform(string By, string Into, string Fallback, bool Consumes) : Relation
    {
        /// <inheritdoc />
        public override RelationKind Kind => RelationKind.Transform;
    }
}

/// <summary>
/// The relation queries (CO 8, 9.1, 17.2; M1-12b plan call 18): <c>implies</c> and <c>suppress</c> are never stored,
/// and both, like <c>blocks</c>, are read from the holder's instances in seq order. One level only: a suppressor works
/// whatever its own suppression, and a suppressed instance's <c>implies</c> and <c>blocks</c> stop (they are its
/// modifiers part).
/// </summary>
internal static class Relations
{
    /// <summary>
    /// True when <paramref name="part"/> of the condition instance <paramref name="instance"/> is suppressed: another
    /// condition instance on the same holder has a <c>suppress</c> relation covering <paramref name="part"/> whose selector
    /// matches it. Never for a plain effect, Steeled, Unyielding, composure or an <c>engineState</c> record (the selector
    /// excludes them). The suppressor's own suppression does not matter.
    /// </summary>
    internal static bool Suppressed(RulesContext rules, GameState s, EffectInstance instance, SuppressPart part)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(instance);
        if (instance.Condition is null || rules.FindCondition(instance.EffectId) is not { } d)
        {
            return false;
        }

        foreach (var e in s.Effects)
        {
            if (e.Seq == instance.Seq || e.Holder != instance.Holder || e.Condition is null || rules.FindCondition(e.EffectId) is not { } owner)
            {
                continue;
            }

            foreach (var relation in owner.Relations)
            {
                if (relation is Relation.Suppress sup && sup.Parts.Contains(part) && sup.Target.Matches(owner, d))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// The ids <paramref name="unit"/>'s condition instances imply, in seq order of their parents, each parent's list in
    /// file order, the first occurrence kept. A parent whose modifiers are suppressed implies nothing.
    /// </summary>
    internal static ImmutableArray<string> Implied(RulesContext rules, GameState s, UnitId unit)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        var implied = new List<string>();
        foreach (var e in BySeq(s, unit))
        {
            if (e.Condition is null || rules.FindCondition(e.EffectId) is not { } d || d.Implies.IsEmpty
                || Suppressed(rules, s, e, SuppressPart.Modifiers))
            {
                continue;
            }

            foreach (string id in d.Implies)
            {
                if (!implied.Contains(id, StringComparer.Ordinal))
                {
                    implied.Add(id);
                }
            }
        }

        return [.. implied];
    }

    /// <summary>
    /// True when one of <paramref name="unit"/>'s condition instances, not suppressed in its modifiers, has a
    /// <c>blocks</c> relation whose selector matches <paramref name="incoming"/> (CO 9.2 step 2; plan call 17).
    /// </summary>
    internal static bool Blocked(RulesContext rules, GameState s, UnitId unit, ConditionDefinition incoming)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(incoming);
        foreach (var e in BySeq(s, unit))
        {
            if (e.Condition is null || rules.FindCondition(e.EffectId) is not { } owner)
            {
                continue;
            }

            foreach (var relation in owner.Relations)
            {
                if (relation is Relation.Blocks b && b.Target.Matches(owner, incoming) && !Suppressed(rules, s, e, SuppressPart.Modifiers))
                {
                    return true;
                }
            }
        }

        return false;
    }

    // The unit's instances in seq order (seqs are unique, so the order is total).
    private static IEnumerable<EffectInstance> BySeq(GameState s, UnitId unit) =>
        s.Effects.Where(e => e.Holder == unit).OrderBy(e => e.Seq).ToList();
}

/// <summary>The relation reads (M1-12b plan call 18).</summary>
public static partial class Conditions
{
    /// <summary>
    /// True when <paramref name="unit"/> holds an instance of <paramref name="conditionId"/> or one of its instances
    /// implies it (<see cref="Relations.Implied"/>). Throws <see cref="ArgumentException"/> for a unit not in the state.
    /// </summary>
    public static bool Has(RulesContext rules, GameState s, UnitId unit, string conditionId)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(conditionId);
        if (s.FindUnit(unit) is null)
        {
            throw new ArgumentException($"Unit {unit.Value} is not in the state.", nameof(unit));
        }

        return Held(s, conditionId, unit) is not null || Relations.Implied(rules, s, unit).Contains(conditionId, StringComparer.Ordinal);
    }
}
