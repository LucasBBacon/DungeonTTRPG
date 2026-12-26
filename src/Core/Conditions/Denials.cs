using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;

namespace Dungeon.Core.Conditions;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// The M1-13a denial readers and incapacitation hooks (plan calls 5 to 7): the flag reads, the Incapacitated sweep on
/// gain, the grapple separation check and Frightened's movement rule. The fixed engine ids name the records the engine
/// keys on; Task 9 supplies those records.
/// </summary>
public static partial class Conditions
{
    /// <summary>Hidden's fixed id (owner ruling 4): ended by the Incapacitated sweep.</summary>
    public const string HiddenId = "cond.hidden";

    /// <summary>
    /// Whether <paramref name="unit"/> holds a Hidden condition instance (<see cref="HiddenId"/>; owner ruling 4: whole-unit,
    /// so it hides the unit from every enemy). <see cref="CommandError.TargetHidden"/> reads it (M1-13a plan call 9).
    /// </summary>
    internal static bool HoldsHidden(GameState s, UnitId unit)
    {
        ArgumentNullException.ThrowIfNull(s);
        foreach (var e in s.Effects)
        {
            if (IsHiddenOf(e, unit))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Ends every Hidden instance <paramref name="unit"/> holds, in seq order, with <see cref="ConditionEndReason.Ended"/>
    /// through <see cref="End(RulesContext, GameState, long, ConditionEndReason)"/> (M1-13a plan call 9: a harmful use,
    /// and the turn-end sight check). Nothing held: no events, the same state. It does not dispatch.
    /// </summary>
    internal static (ImmutableArray<GameEvent> Events, GameState Next) EndHidden(RulesContext rules, GameState s, UnitId unit)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        var due = new List<long>();
        foreach (var e in s.Effects)
        {
            if (IsHiddenOf(e, unit))
            {
                due.Add(e.Seq);
            }
        }

        return EndEach(rules, s, due, ConditionEndReason.Ended);
    }

    /// <summary>
    /// Ends each condition instance of <paramref name="seqs"/> still present, in the given order, for
    /// <paramref name="reason"/> through <see cref="End(RulesContext, GameState, long, ConditionEndReason)"/>; one already
    /// gone (ended by an earlier one's cascade or relations) is skipped. No seqs: no events, the same state.
    /// </summary>
    internal static (ImmutableArray<GameEvent> Events, GameState Next) EndEach(
        RulesContext rules, GameState s, IReadOnlyList<long> seqs, ConditionEndReason reason)
    {
        if (seqs.Count == 0)
        {
            return (ImmutableArray<GameEvent>.Empty, s);
        }

        var events = ImmutableArray.CreateBuilder<GameEvent>();
        foreach (long seq in seqs)
        {
            if (Find(s, seq) is not null)
            {
                var (ended, next) = End(rules, s, seq, reason);
                events.AddRange(ended);
                s = next;
            }
        }

        return (events.ToImmutable(), s);
    }

    // A Hidden condition instance held by `unit`.
    private static bool IsHiddenOf(EffectInstance e, UnitId unit) =>
        e.Holder == unit && e.Condition is not null && string.Equals(e.EffectId, HiddenId, StringComparison.Ordinal);

    /// <summary>Dodging's fixed id (CO 18): ended by the Incapacitated sweep.</summary>
    public const string DodgingId = "cond.dodging";

    /// <summary>Grappled's fixed id (CO 18): ended by separation and by its source's Incapacitated sweep.</summary>
    public const string GrappledId = "cond.grappled";

    /// <summary>Prone's fixed id (CO 18): with Grappled in one ability, the ability is limited (CO 18.4; M1-13a plan call 8).</summary>
    public const string ProneId = "cond.prone";

    /// <summary>
    /// Whether <paramref name="unit"/> holds a Prone condition instance (<see cref="ProneId"/>): Stand is refused
    /// <see cref="CommandError.NotProne"/> without one (M1-13b plan call 4).
    /// </summary>
    internal static bool HoldsProne(GameState s, UnitId unit) => Held(s, ProneId, unit) is not null;

    /// <summary>
    /// Whether <paramref name="unit"/> holds a Grappled condition instance (<see cref="GrappledId"/>): the grapple action
    /// is refused <see cref="CommandError.AlreadyGrappled"/> on such a unit (M1-14a plan call 4; CO 18.4: "binary, one
    /// holder").
    /// </summary>
    internal static bool HoldsGrappled(GameState s, UnitId unit) => Held(s, GrappledId, unit) is not null;

    /// <summary>
    /// Whether <paramref name="unit"/> is the source of a Grappled condition instance (<see cref="GrappledId"/>), on any
    /// holder: one grapple per holder (M1-14a plan calls 4 and 6; owner ruling 5). The grapple action is then refused
    /// <see cref="CommandError.AlreadyGrappling"/>, and any other grab from it resisted
    /// <see cref="ConditionResistReason.AlreadyGrappling"/>.
    /// </summary>
    internal static bool Grapples(GameState s, UnitId unit) => GrappledBy(s, unit) is not null;

    /// <summary>
    /// The first Grappled condition instance (<see cref="GrappledId"/>), in seq order, whose source is
    /// <paramref name="unit"/>, on any holder; null when it grapples no one. Release ends it (M1-14a plan call 7).
    /// </summary>
    internal static EffectInstance? GrappledBy(GameState s, UnitId unit)
    {
        ArgumentNullException.ThrowIfNull(s);
        foreach (var e in s.Effects)
        {
            if (e.Source.Unit == unit && e.Condition is not null && string.Equals(e.EffectId, GrappledId, StringComparison.Ordinal))
            {
                return e;
            }
        }

        return null;
    }

    /// <summary>
    /// The unit that holds <paramref name="unit"/> in its Grappled condition instance (<see cref="GrappledId"/>): the
    /// instance's source unit, which Escape contests (M1-14a plan call 7); null when <paramref name="unit"/> holds no
    /// Grappled, or its source is not a unit in the state.
    /// </summary>
    internal static UnitId? Grappler(GameState s, UnitId unit) =>
        Held(s, GrappledId, unit) is { Source.Unit: { } source } && s.FindUnit(source) is not null ? source : null;

    /// <summary>Grappling's fixed id (CO 18): named only in Grappled's <c>onApply</c> (plan call 7), linked to it.</summary>
    public const string GrapplingId = "cond.grappling";

    /// <summary>The flag a unit's incapacitation reads (CO 18's derived flag; plan call 6).</summary>
    public const string IncapacitatedFlag = "incapacitated";

    /// <summary>The flag that refuses the holder's reactions (plan call 5; <c>Reactions.Legal</c>).</summary>
    public const string NoReactionFlag = "noReaction";

    /// <summary>The flag that refuses the holder's own moves (plan call 5; <see cref="CommandError.MovementDenied"/>).</summary>
    public const string NoOwnMovementFlag = "noOwnMovement";

    /// <summary>
    /// The flag that makes each of the holder's steps a crawl, costing 2 movement (Prone; M1-13b plan call 2;
    /// <see cref="Dungeon.Core.Combat.Turns.StepCost"/>).
    /// </summary>
    public const string CrawlingFlag = "crawling";

    /// <summary>The prefix of the auto-fail flags, <c>autoFail.&lt;save&gt;</c> (plan call 5).</summary>
    public const string AutoFailPrefix = "autoFail.";

    /// <summary>
    /// True when <paramref name="unit"/>'s active effects set the unit flag <paramref name="name"/>
    /// (<see cref="Effects.Flag"/>); false when the rules do not register the flag (a test's own flag table), so the
    /// readers never throw for it.
    /// </summary>
    internal static bool HasFlag(RulesContext rules, GameState s, UnitId unit, string name) =>
        rules.IsFlag("unit", name) && Effects.Flag(rules, s, unit, "unit", name);

    /// <summary>
    /// True when <paramref name="unit"/>'s <paramref name="save"/> fails without a draw (plan call 5): it holds the flag
    /// <c>autoFail.&lt;save&gt;</c>, the save named as its number (<see cref="StatIds.Number(Save)"/>).
    /// </summary>
    public static bool AutoFails(RulesContext rules, GameState s, UnitId unit, Save save)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        return HasFlag(rules, s, unit, AutoFailPrefix + StatIds.Number(save));
    }

    /// <summary>
    /// True when <paramref name="unit"/> is incapacitated (plan call 6): one of its condition instances, not suppressed in
    /// its modifiers, implies a record whose modifiers set the unit flag <see cref="IncapacitatedFlag"/>
    /// (<see cref="Relations.Implied"/>).
    /// </summary>
    internal static bool Incapacitated(RulesContext rules, GameState s, UnitId unit)
    {
        foreach (string id in Relations.Implied(rules, s, unit))
        {
            if (rules.FindCondition(id) is { } implied && SetsFlag(implied, IncapacitatedFlag))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True when one of <paramref name="d"/>'s own modifiers sets the unit flag <paramref name="name"/>.</summary>
    internal static bool SetsFlag(ConditionDefinition d, string name)
    {
        foreach (var m in d.Modifiers)
        {
            if (m.Op == ModifierOp.Flag && string.Equals(m.Target, "unit", StringComparison.Ordinal)
                && string.Equals(m.FlagName, name, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The separation check (plan call 7), run once per move: after a step (and, for a drag, after the held unit's
    /// follow; M1-13b plan call 5), and after a whole forced move, not per square (M1-13b plan call 8). Each
    /// <see cref="GrappledId"/> instance, in seq order, whose holder and source unit are both in the state and more than 1
    /// square apart (Chebyshev) ends with <see cref="ConditionEndReason.Separated"/> through
    /// <see cref="End(RulesContext, GameState, long, ConditionEndReason)"/>; its linked Grappling follows through the
    /// sustained cascade. A gone source is <c>sourceTied</c>'s, not this check's. It does not dispatch.
    /// </summary>
    internal static (ImmutableArray<GameEvent> Events, GameState Next) CheckSeparation(RulesContext rules, GameState s)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        var apart = new List<long>();
        foreach (var e in s.Effects)
        {
            if (e.Condition is null || !string.Equals(e.EffectId, GrappledId, StringComparison.Ordinal)
                || e.Source.Unit is not { } from || s.FindUnit(from) is not { } source || s.FindUnit(e.Holder) is not { } holder)
            {
                continue;
            }

            if (GridPos.Distance(holder.Pos, source.Pos) > 1)
            {
                apart.Add(e.Seq);
            }
        }

        return EndEach(rules, s, apart, ConditionEndReason.Separated);
    }

    /// <summary>
    /// Frightened's movement rule (plan call 5): true when <paramref name="unit"/>'s own step to <paramref name="to"/>
    /// lowers the Chebyshev distance to the source of one of its condition instances whose record is flagged
    /// <see cref="ConditionFlags.FearMovement"/> (not suppressed in its modifiers), while the unit, where it stands, can see
    /// that source (<see cref="Sight.CanSee"/>). A gone or environment source refuses nothing.
    /// </summary>
    internal static bool StepTowardFear(RulesContext rules, GameState s, Unit unit, GridPos to)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(unit);
        foreach (var e in s.Effects)
        {
            if (e.Holder != unit.Id || e.Condition is null || rules.FindCondition(e.EffectId) is not { Flags.FearMovement: true }
                || e.Source.Unit is not { } from || s.FindUnit(from) is not { } source)
            {
                continue;
            }

            if (GridPos.Distance(to, source.Pos) < GridPos.Distance(unit.Pos, source.Pos)
                && Sight.CanSee(s.Map, unit.Pos, source.Pos)
                && !Relations.Suppressed(rules, s, e, SuppressPart.Modifiers))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Frightened's O4 rule (M1-14b plan call 4; owner ruling 4, D-24): true when <paramref name="mover"/> holds a condition
    /// instance whose record is flagged <see cref="ConditionFlags.FearMovement"/> (not suppressed in its modifiers) and
    /// whose source is a present unit the mover, where it stands, can see (<see cref="Sight.CanSee"/>). Its own movement
    /// then provokes no opportunity attack from anyone. As <see cref="StepTowardFear"/>, without the distance test; a gone
    /// or environment source exempts nothing, and an unknown mover is not exempt. Judged from the mover's own square: the
    /// overload with <c>at</c> judges it from another.
    /// </summary>
    internal static bool FearExempt(RulesContext rules, GameState s, UnitId mover)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        return s.FindUnit(mover) is { } unit && FearExempt(rules, s, mover, unit.Pos);
    }

    /// <summary>
    /// As <see cref="FearExempt(RulesContext, GameState, UnitId)"/>, with the sight to the fear source judged from
    /// <paramref name="at"/> rather than the mover's square (M1-16d-2 lead's call 6; owner answer 16): a Receive judges a
    /// Frightened step from the square it began on, wherever the mover now stands. An unknown mover is not exempt.
    /// </summary>
    internal static bool FearExempt(RulesContext rules, GameState s, UnitId mover, GridPos at)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        if (s.FindUnit(mover) is null)
        {
            return false;
        }

        foreach (var e in s.Effects)
        {
            if (e.Holder != mover || e.Condition is null || rules.FindCondition(e.EffectId) is not { Flags.FearMovement: true }
                || e.Source.Unit is not { } from || s.FindUnit(from) is not { } source)
            {
                continue;
            }

            if (Sight.CanSee(s.Map, at, source.Pos) && !Relations.Suppressed(rules, s, e, SuppressPart.Modifiers))
            {
                return true;
            }
        }

        return false;
    }

    // Plan call 6, in step 9's after-insert before onApply: when the application made its target incapacitated (it was
    // not before the insert, `before`, and is now), the target's Hidden and Dodging and every Grappled whose source is the
    // target end, in seq order, with Ended (Grappling follows through the link), then the Momentum it holds (M1-20f; VG 6.7).
    // A refresh is not a gain.
    private static (ImmutableArray<GameEvent> Events, GameState Next) IncapacitationSweep(
        RulesContext rules, GameState before, GameState s, UnitId target)
    {
        if (Incapacitated(rules, before, target) || !Incapacitated(rules, s, target))
        {
            return (ImmutableArray<GameEvent>.Empty, s);
        }

        var due = new List<long>();
        foreach (var e in s.Effects)
        {
            if (e.Condition is null)
            {
                continue;
            }

            bool own = IsHiddenOf(e, target) || (e.Holder == target && string.Equals(e.EffectId, DodgingId, StringComparison.Ordinal));
            bool held = e.Source.Unit == target && string.Equals(e.EffectId, GrappledId, StringComparison.Ordinal);
            if (own || held)
            {
                due.Add(e.Seq);
            }
        }

        var (ended, next) = EndEach(rules, s, due, ConditionEndReason.Ended);
        var events = ended.ToBuilder();
        next = AbilityModel.MomentumRules.Ended(next, target, MomentumEndReason.OwnerIncapacitated, events);
        return (events.ToImmutable(), next);
    }
}
