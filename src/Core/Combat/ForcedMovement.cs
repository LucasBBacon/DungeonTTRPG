using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Dungeon.Core.Canonical;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;

namespace Dungeon.Core.Combat;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;

/// <summary>The kinds of forced movement (CO 10.1). <see cref="Drag"/> is made by the grapple (CO 18.4), never named in data.</summary>
public enum ForcedKind
{
    /// <summary>Away from the source.</summary>
    Push,

    /// <summary>Toward the source.</summary>
    Pull,

    /// <summary>A free choice of square; never collides.</summary>
    Shift,

    /// <summary>The held unit following the grappler; never valid in data.</summary>
    Drag,
}

/// <summary>
/// One part of an ability's forced movement (M1-13b plan call 6): <paramref name="Squares"/> (1 to 3) of
/// <paramref name="Kind"/>, <paramref name="VerbSourced"/> when it comes from a verb rather than the ability's own effect.
/// <paramref name="TechniquePush"/> marks a Technique's push (M1-20a-1; VG 3.3 D1, 8.3, 11): a push of an <c>onHit</c>
/// ability, not verb-sourced. It has the normal size limit (M1-20d; VG 6.5; <c>WeaponAttack.StepTenOf</c>). A part cut to
/// fit the 3 squares keeps the mark, and so does one made a pull or a shift (M1-21c; VG 7.6), so the limit holds for it.
/// </summary>
public sealed record ForcedPart(ForcedKind Kind, int Squares, bool VerbSourced, bool TechniquePush = false) : ICanonical
{
    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(4);
        w.Enum(0, Kind);
        w.Int32(1, Squares);
        w.Bool(2, VerbSourced);
        w.Bool(3, TechniquePush);
        w.EndRecord();
    }
}

/// <summary>Why a forced move ended (M1-13b plan call 7).</summary>
public enum ForcedStop
{
    /// <summary>
    /// It moved every square it had; for a shift, it ended on its ring square (the chosen end, or the default one; W 7.6),
    /// however few steps that took.
    /// </summary>
    Full,

    /// <summary>The next square is a wall. Stopped early.</summary>
    Wall,

    /// <summary>The next step is a diagonal past a wall corner. Stopped early.</summary>
    CornerCut,

    /// <summary>The next square is off the map. Stopped early.</summary>
    Edge,

    /// <summary>A unit stands on the next square (<see cref="ForcedPlan.Struck"/>). Stopped early.</summary>
    Unit,

    /// <summary>It stopped before a stop-short square (<see cref="StopShort"/>). Not stopped early.</summary>
    StopShort,

    /// <summary>Nothing moved it: every part was cancelled, or a shifted unit is not adjacent to the source.</summary>
    NotMoved,

    /// <summary>A pull reached the square next to the source. Not stopped early.</summary>
    PullReached,
}

/// <summary>
/// One hit's forced move of one unit, planned without changing anything (M1-13b plan call 7): <paramref name="Causer"/>'s
/// <paramref name="Contributing"/> parts (after cancelling and the cut to 3) move <paramref name="Moved"/> relative to
/// <paramref name="Source"/> through <paramref name="Path"/> (the squares entered, in order; maybe none), ending for
/// <paramref name="Stop"/>. <paramref name="StoppedEarly"/> for a wall, corner, edge or unit stop (a 0-square block
/// included); <paramref name="Collides"/> when stopped early, not a shift, and some contributing part is not
/// verb-sourced (CO 10.1); <paramref name="Struck"/> is the unit on the blocking square of a <see cref="ForcedStop.Unit"/> stop.
/// <paramref name="VerbDropped"/> when the moved unit was already verb-moved this round and some part was verb-sourced:
/// those parts were dropped before anything else (W 7.2 rule 4; M1-16c-2 lead's call 13).
/// </summary>
public sealed record ForcedPlan(
    UnitId Causer,
    UnitId Moved,
    GridPos Source,
    ForcedKind Kind,
    ImmutableArray<ForcedPart> Contributing,
    ImmutableArray<GridPos> Path,
    ForcedStop Stop,
    StopShortReason? ShortReason,
    bool StoppedEarly,
    bool Collides,
    UnitId? Struck,
    bool VerbDropped);

/// <summary>The collision numbers (CO 10.1; M1-13b plan call 8).</summary>
public static class CollisionNumbers
{
    /// <summary>
    /// A collision's damage in M1: a flat 2 bludgeoning, no roll, to the moved unit and then to the struck unit (D-09,
    /// owner, 2026-12-03). The 2/3/3 band by the pusher's level arrives in M2.
    /// </summary>
    public const int Flat = 2;
}

/// <summary>Forced movement (CO 10.1; M1-13b plan calls 7 and 8).</summary>
internal static class ForcedMovement
{
    /// <summary>The most squares one hit moves a unit (CO 10.1 "at most 3 squares per hit").</summary>
    internal const int MaxSquares = 3;

    /// <summary>
    /// A collision's damage as rolled (D-09): one bludgeoning part of a flat <see cref="CollisionNumbers.Flat"/>, no dice,
    /// no crit. Nothing is drawn.
    /// </summary>
    internal static DamageRoll CollisionRoll() =>
        new([new PartRoll(new DamagePart(DamageType.Bludgeoning, 0, 0, CollisionNumbers.Flat), [], CollisionNumbers.Flat)], Crit: false);

    /// <summary>
    /// Carries out <paramref name="plan"/> (M1-13b plan call 8). Events, in order: <see cref="UnitMoved"/> for each square
    /// of <see cref="ForcedPlan.Path"/>; the grapple separation check once, after the whole move
    /// (<see cref="Conditions.CheckSeparation"/>); <see cref="ForcedMoved"/>, after which, in combat, a contributing
    /// verb-sourced part stamps the moved unit's <see cref="RoundKeys.VerbMoved"/> mark (M1-16c-2); then, when the plan
    /// <see cref="ForcedPlan.Collides"/>, <see cref="Collided"/> and <see cref="Harm.Deal"/> of
    /// <see cref="CollisionRoll"/> on the moved unit, and then, if the run has not ended and the struck unit is still in the
    /// state, on the struck unit. Movement used is never changed, nothing provokes, a shrine raises no boon, and nothing
    /// is drawn. The caller dispatches. Throws <see cref="ArgumentException"/> if the moved unit is not in the state.
    /// </summary>
    internal static (ImmutableArray<GameEvent> Events, GameState Next) Resolve(RulesContext rules, GameState s, ForcedPlan plan)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(plan);
        var unit = s.FindUnit(plan.Moved) ?? throw new ArgumentException($"No unit {plan.Moved.Value}.", nameof(plan));
        var events = ImmutableArray.CreateBuilder<GameEvent>();
        var start = unit.Pos;
        foreach (var to in plan.Path)
        {
            var current = s.FindUnit(plan.Moved)!;
            events.Add(new UnitMoved(current.Id, current.Pos, to));
            s = s with { Units = s.Units.SetItem(s.Units.IndexOf(current), current with { Pos = to }) };
        }

        var (separated, apart) = Conditions.CheckSeparation(rules, s);
        events.AddRange(separated);
        s = apart;

        var end = s.FindUnit(plan.Moved)!.Pos;
        events.Add(new ForcedMoved(plan.Causer, plan.Moved, plan.Kind, start, end, plan.Path.Length, plan.Stop, plan.ShortReason));

        // W 7.2 rule 4 (M1-16c-2 lead's call 13): a contributing verb-sourced part marks the unit verb-moved for the round,
        // a blocked part of 0 squares included. Out of combat nothing is marked.
        if (s.Combat is not null && AnyVerb(plan.Contributing))
        {
            s = GameState.MarkRound(s, plan.Moved, RoundKeys.VerbMoved);
        }
        if (!plan.Collides)
        {
            return (events.ToImmutable(), s);
        }

        events.Add(new Collided(plan.Causer, plan.Moved, plan.Struck, end, CollisionNumbers.Flat));
        var (moved, hit) = Harm.Deal(rules, s, plan.Moved, CollisionRoll());
        events.AddRange(moved.Events);
        s = hit;
        if (s.Ended is null && plan.Struck is { } struck && s.FindUnit(struck) is not null)
        {
            var (other, after) = Harm.Deal(rules, s, struck, CollisionRoll());
            events.AddRange(other.Events);
            s = after;
        }

        return (events.ToImmutable(), s);
    }

    /// <summary>
    /// The unit <paramref name="holder"/> can drag (CO 18.4; M1-13b plan call 5): the holder of the first
    /// <c>cond.grappled</c> instance, in seq order, whose source is <paramref name="holder"/> and whose holder is in the
    /// state; null when there is none (<see cref="CommandError.NothingToDrag"/>).
    /// </summary>
    internal static Unit? Dragged(GameState s, UnitId holder)
    {
        ArgumentNullException.ThrowIfNull(s);
        foreach (var e in s.Effects)
        {
            if (e.Condition is not null && string.Equals(e.EffectId, Conditions.GrappledId, StringComparison.Ordinal)
                && e.Source.Unit == holder && s.FindUnit(e.Holder) is { } held)
            {
                return held;
            }
        }

        return null;
    }

    /// <summary>
    /// Whether <paramref name="held"/>'s follow step into <paramref name="from"/> is refused by the step check
    /// (<see cref="Engine.CheckStep"/>) with the holder treated as gone from <paramref name="from"/>: in practice only a
    /// corner cut, as the pair is adjacent (<see cref="CommandError.DragBlocked"/>; M1-13b plan call 5).
    /// </summary>
    internal static bool FollowBlocked(GameState s, UnitId holder, Unit held, GridPos from)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(held);
        var gone = s with { Units = s.Units.RemoveAll(u => u.Id == holder) };
        return Engine.CheckStep(gone, held, DirectionOf(held.Pos, from)) != CommandError.None;
    }

    /// <summary>
    /// The drag follow (CO 18.4; M1-13b plan call 5), shared by the combat move and the out-of-combat tick:
    /// <paramref name="held"/> follows <paramref name="holder"/> into <paramref name="from"/>, the square the holder left.
    /// If <see cref="StopShort.Before"/> names a reason, the held unit stays and <see cref="ForcedMoved"/> reports 0
    /// squares, <see cref="ForcedStop.StopShort"/>; otherwise <see cref="UnitMoved"/>, then <see cref="ForcedMoved"/>
    /// (<see cref="ForcedKind.Drag"/>, 1 square, <see cref="ForcedStop.Full"/>). The held unit's budget is never changed,
    /// and its entry raises no shrine. The separation check is the caller's. Throws <see cref="ArgumentException"/> if the
    /// held unit is not in the state.
    /// </summary>
    internal static (ImmutableArray<GameEvent> Events, GameState Next) Follow(
        RulesContext rules, GameState s, UnitId holder, UnitId held, GridPos from)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        var unit = s.FindUnit(held) ?? throw new ArgumentException($"No unit {held.Value}.", nameof(held));
        var at = unit.Pos;
        if (StopShort.Before(rules, s, held, from) is { } reason)
        {
            return ([new ForcedMoved(holder, held, ForcedKind.Drag, at, at, 0, ForcedStop.StopShort, reason)], s);
        }

        var next = s with { Units = s.Units.SetItem(s.Units.IndexOf(unit), unit with { Pos = from }) };
        return (
            [
                new UnitMoved(held, at, from),
                new ForcedMoved(holder, held, ForcedKind.Drag, at, from, 1, ForcedStop.Full, null),
            ],
            next);
    }

    /// <summary>
    /// Plans <paramref name="causer"/>'s forced move of <paramref name="moved"/> from <paramref name="source"/> with
    /// <paramref name="parts"/> (M1-13b plan call 7). Pure: it draws nothing and changes no state.
    /// <list type="number">
    /// <item>Parts: when the moved unit is verb-moved this round (<see cref="RoundKeys.VerbMoved"/>), every verb-sourced
    /// part is dropped first (W 7.2 rule 4; <see cref="ForcedPlan.VerbDropped"/>); then push cancels pull square for square (each kind trimmed from its last part); a shift with a push or
    /// pull is dropped; the total is cut to 3 from the last part; a part contributes if it keeps at least 1 square.</item>
    /// <item>Push and pull: each step goes to the neighbour (fixed row-major order) one farther from (push) or nearer to
    /// (pull) the source, the one nearest the line from the source through the moved unit's starting square, ties to the
    /// fixed order. The pick is final: a blocked pick stops the move. A pull next to the source stops
    /// <see cref="ForcedStop.PullReached"/>.</item>
    /// <item>Shift: walks the ring of 8 squares around the source, each step to an 8-adjacent ring square, and ends on
    /// <paramref name="end"/> (M1-21c; W 7.6: "the end square is chosen by the player"), if it is a ring square reachable
    /// within 1 to N steps, and otherwise moves nobody. Without an <paramref name="end"/> it ends on the first reachable
    /// ring square in the fixed order, the starting square excluded: W 7.6's default, "the AI using the fixed square
    /// order". A unit not on the ring is <see cref="ForcedStop.NotMoved"/>. A push or a pull does not read
    /// <paramref name="end"/>.</item>
    /// <item>Each step: <see cref="StopShort.Before"/> first (<see cref="ForcedStop.StopShort"/>, not early), then
    /// <see cref="Engine.CheckStep"/> (edge, wall, corner cut, unit; stopped early), then the square is entered.</item>
    /// </list>
    /// Throws <see cref="ArgumentException"/> if <paramref name="parts"/> is empty or holds a <see cref="ForcedKind.Drag"/>,
    /// or <paramref name="moved"/> is not on the map.
    /// </summary>
    internal static ForcedPlan Plan(
        RulesContext rules, GameState s, UnitId causer, GridPos source, UnitId moved, ImmutableArray<ForcedPart> parts,
        GridPos? end = null)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        if (parts.IsDefaultOrEmpty)
        {
            throw new ArgumentException("A forced move needs at least one part.", nameof(parts));
        }

        var unit = s.FindUnit(moved) ?? throw new ArgumentException($"No unit {moved.Value}.", nameof(moved));
        bool verbMoved = GameState.RoundMarked(s, moved, RoundKeys.VerbMoved);
        var contributing = Contributing(parts, verbMoved);
        var kind = contributing.IsEmpty ? parts[0].Kind : contributing[0].Kind;
        int squares = 0;
        foreach (var p in contributing)
        {
            squares += p.Squares;
        }

        var walk = squares == 0
            ? new Walk(ImmutableArray<GridPos>.Empty, ForcedStop.NotMoved, null, null)
            : kind == ForcedKind.Shift
                ? ShiftWalk(rules, s, unit, source, squares, end)
                : LineWalk(rules, s, unit, source, squares, kind == ForcedKind.Push);

        bool early = walk.Stop is ForcedStop.Wall or ForcedStop.CornerCut or ForcedStop.Edge or ForcedStop.Unit;
        bool collides = early && kind != ForcedKind.Shift && AnyNonVerb(contributing);
        return new ForcedPlan(
            causer, moved, source, kind, contributing, walk.Path, walk.Stop, walk.ShortReason, early, collides, walk.Struck,
            verbMoved && AnyVerb(parts));
    }

    private readonly record struct Walk(ImmutableArray<GridPos> Path, ForcedStop Stop, StopShortReason? ShortReason, UnitId? Struck);

    /// <summary>
    /// Whether <paramref name="parts"/>[<paramref name="index"/>] contributes to <paramref name="plan"/>, the plan
    /// <see cref="Plan"/> made of <paramref name="parts"/> (M1-16c-2 Task 7): it keeps at least 1 square after the
    /// verb-moved drop, the push/pull cancel, the shift drop and the cut to 3. <see cref="ForcedPlan.Contributing"/> holds
    /// the kept parts without their indices, so a caller asking after one part (a weapon's verb part, which is last)
    /// asks here. Pure.
    /// </summary>
    internal static bool Contributes(ForcedPlan plan, ImmutableArray<ForcedPart> parts, int index)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return Kept(parts, plan.VerbDropped)[index] >= 1;
    }

    // The parts keeping >= 1 square (Kept), in order.
    private static ImmutableArray<ForcedPart> Contributing(ImmutableArray<ForcedPart> parts, bool dropVerb)
    {
        var kept = Kept(parts, dropVerb);
        var result = ImmutableArray.CreateBuilder<ForcedPart>();
        for (int i = 0; i < parts.Length; i++)
        {
            if (kept[i] >= 1)
            {
                result.Add(parts[i] with { Squares = kept[i] });
            }
        }

        return result.ToImmutable();
    }

    // Drop the verb-sourced parts of a verb-moved unit (first: W 7.2 rule 4), cancel push against pull, drop a shift mixed
    // with either, cut to 3 from the last part; the squares each part keeps. A plan's VerbDropped is "verb-moved and some
    // part verb-sourced", and with no verb-sourced part the drop changes nothing, so Kept(parts, plan.VerbDropped) gives
    // the plan's own counts.
    private static int[] Kept(ImmutableArray<ForcedPart> parts, bool dropVerb)
    {
        var kept = new int[parts.Length];
        int push = 0, pull = 0;
        bool linear = false;
        for (int i = 0; i < parts.Length; i++)
        {
            var p = parts[i] ?? throw new ArgumentException("A forced part is null.", nameof(parts));
            if (p.Kind == ForcedKind.Drag)
            {
                throw new ArgumentException("A drag is not a planned forced move.", nameof(parts));
            }

            kept[i] = dropVerb && p.VerbSourced ? 0 : Math.Max(0, p.Squares);
            if (p.Kind == ForcedKind.Push)
            {
                push += kept[i];
                linear = true;
            }
            else if (p.Kind == ForcedKind.Pull)
            {
                pull += kept[i];
                linear = true;
            }
        }

        int cancel = Math.Min(push, pull);
        TrimFromLast(parts, kept, cancel, ForcedKind.Push);
        TrimFromLast(parts, kept, cancel, ForcedKind.Pull);
        if (linear)
        {
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i].Kind == ForcedKind.Shift)
                {
                    kept[i] = 0;
                }
            }
        }

        int total = 0;
        foreach (var k in kept)
        {
            total += k;
        }

        TrimFromLast(parts, kept, Math.Max(0, total - MaxSquares), null);
        return kept;
    }

    // Takes `amount` squares off the parts of `kind` (every part when null), from the last part back.
    private static void TrimFromLast(ImmutableArray<ForcedPart> parts, int[] kept, int amount, ForcedKind? kind)
    {
        for (int i = parts.Length - 1; i >= 0 && amount > 0; i--)
        {
            if (kind is { } k && parts[i].Kind != k)
            {
                continue;
            }

            int take = Math.Min(kept[i], amount);
            kept[i] -= take;
            amount -= take;
        }
    }

    private static bool AnyVerb(ImmutableArray<ForcedPart> parts)
    {
        foreach (var p in parts)
        {
            if (p.VerbSourced)
            {
                return true;
            }
        }

        return false;
    }

    private static bool AnyNonVerb(ImmutableArray<ForcedPart> parts)
    {
        foreach (var p in parts)
        {
            if (!p.VerbSourced)
            {
                return true;
            }
        }

        return false;
    }

    // Push (away) or pull (toward), one straight-line pick per step.
    private static Walk LineWalk(RulesContext rules, GameState s, Unit unit, GridPos source, int squares, bool push)
    {
        var t0 = unit.Pos;
        long dx = (long)t0.X - source.X;
        long dy = (long)t0.Y - source.Y;
        var path = ImmutableArray.CreateBuilder<GridPos>(squares);
        var c = t0;
        for (int step = 0; step < squares; step++)
        {
            int dist = GridPos.Distance(c, source);
            if (!push && dist <= 1)
            {
                return new Walk(path.ToImmutable(), ForcedStop.PullReached, null, null);
            }

            int want = push ? dist + 1 : dist - 1;
            GridPos? pick = null;
            long best = long.MaxValue;
            foreach (var n in Neighbours(c))
            {
                if (GridPos.Distance(n, source) != want)
                {
                    continue;
                }

                // The cross product of (dx, dy) and n - S: twice the area, so 0 on the line and growing off it.
                long score = Math.Abs((dx * ((long)n.Y - source.Y)) - (dy * ((long)n.X - source.X)));
                if (score < best)
                {
                    best = score;
                    pick = n;
                }
            }

            var next = pick ?? throw new InvalidOperationException("A forced step found no candidate square.");
            if (Refusal(rules, s, unit, c, next) is { } stop)
            {
                return stop with { Path = path.ToImmutable() };
            }

            path.Add(next);
            c = next;
        }

        return new Walk(path.ToImmutable(), ForcedStop.Full, null, null);
    }

    // Shift: a breadth-first walk of the ring around the source, up to `squares` steps, ending on the `chosen` square if it
    // is reached (M1-21c), or, with none chosen, on the reachable ring square first in the fixed row-major order (W 7.6:
    // "the AI using the fixed square order"); the start is excluded either way.
    private static Walk ShiftWalk(RulesContext rules, GameState s, Unit unit, GridPos source, int squares, GridPos? chosen)
    {
        var t0 = unit.Pos;
        if (GridPos.Distance(t0, source) != 1)
        {
            return new Walk(ImmutableArray<GridPos>.Empty, ForcedStop.NotMoved, null, null);
        }

        var ring = Neighbours(source);
        var parent = new int[ring.Length];
        var reached = new bool[ring.Length];
        int start = ring.IndexOf(t0);
        reached[start] = true;
        parent[start] = -1;
        Walk? firstRefusal = null;
        var frontier = new List<int> { start };
        for (int depth = 0; depth < squares && frontier.Count > 0; depth++)
        {
            var nextFrontier = new List<int>();
            foreach (int from in frontier)
            {
                for (int to = 0; to < ring.Length; to++)
                {
                    if (reached[to] || GridPos.Distance(ring[from], ring[to]) != 1)
                    {
                        continue;
                    }

                    if (Refusal(rules, s, unit, ring[from], ring[to]) is { } refused)
                    {
                        firstRefusal ??= refused;
                        continue;
                    }

                    reached[to] = true;
                    parent[to] = from;
                    nextFrontier.Add(to);
                }
            }

            frontier = nextFrontier;
        }

        int end = -1;
        for (int i = 0; i < ring.Length; i++)
        {
            if (i != start && reached[i] && (chosen is not { } wanted || ring[i] == wanted))
            {
                end = i;
                break;
            }
        }

        if (end < 0)
        {
            // Nothing reachable, or not the chosen square: the first refused step names the stop. A shift never collides, so
            // it names no struck unit.
            return firstRefusal is { } f
                ? f with { Path = ImmutableArray<GridPos>.Empty, Struck = null }
                : new Walk(ImmutableArray<GridPos>.Empty, ForcedStop.NotMoved, null, null);
        }

        var back = new List<GridPos>();
        for (int i = end; i != start; i = parent[i])
        {
            back.Add(ring[i]);
        }

        var path = ImmutableArray.CreateBuilder<GridPos>(back.Count);
        for (int i = back.Count - 1; i >= 0; i--)
        {
            path.Add(back[i]);
        }

        return new Walk(path.MoveToImmutable(), ForcedStop.Full, null, null);
    }

    // Whether the step from -> to is refused: the stop-short check first (not early), then the movement step check with
    // the moved unit standing on `from`.
    private static Walk? Refusal(RulesContext rules, GameState s, Unit unit, GridPos from, GridPos to)
    {
        if (StopShort.Before(rules, s, unit.Id, to) is { } reason)
        {
            return new Walk(default, ForcedStop.StopShort, reason, null);
        }

        return Engine.CheckStep(s, unit with { Pos = from }, DirectionOf(from, to)) switch
        {
            CommandError.None => null,
            CommandError.OutOfBounds => new Walk(default, ForcedStop.Edge, null, null),
            CommandError.Blocked => new Walk(default, ForcedStop.Wall, null, null),
            CommandError.CornerCut => new Walk(default, ForcedStop.CornerCut, null, null),
            CommandError.Occupied => new Walk(default, ForcedStop.Unit, null, s.UnitAt(to)?.Id),
            var e => throw new InvalidOperationException($"Unexpected step check result {e}."),
        };
    }

    // The 8 neighbours of c in the fixed row-major order (Y ascending, then X ascending): Areas.BurstSquares(1, c) less c.
    // Also Kiter's Step's square pick (Queries.KiterSquare; M1-16e-4).
    internal static ImmutableArray<GridPos> Neighbours(GridPos c)
    {
        var box = Areas.BurstSquares(1, c);
        var result = ImmutableArray.CreateBuilder<GridPos>(8);
        foreach (var p in box)
        {
            if (p != c)
            {
                result.Add(p);
            }
        }

        return result.MoveToImmutable();
    }

    /// <summary>
    /// The direction of the one-square step <paramref name="from"/> → <paramref name="to"/> (also Driving's step,
    /// <c>WeaponAttack.DriveSquare</c>; M1-16e-2). Throws <see cref="ArgumentException"/> when they are not adjacent.
    /// </summary>
    internal static Direction DirectionOf(GridPos from, GridPos to)
    {
        var offset = new GridPos(to.X - from.X, to.Y - from.Y);
        foreach (var d in DirectionExt.All)
        {
            if (d.Offset() == offset)
            {
                return d;
            }
        }

        throw new ArgumentException($"{from} and {to} are not adjacent.");
    }
}
