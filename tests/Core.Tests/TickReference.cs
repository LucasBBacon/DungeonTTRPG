using System.Collections.Immutable;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// The oracle for an out-of-combat tick (M1-18b lead's call 7): CO 5.5 and AB 6.8 written out from the lower-level steps.
/// It never calls the engine's own tick, or a half of it, so a mistake inside those shows as a difference.
/// </summary>
internal static class TickReference
{
    /// <summary>
    /// One tick on <paramref name="s"/>, on one firing counter: the tick's resets and every unit's turn-start step;
    /// <paramref name="act"/> (a wait when null), which returns the command's own events, undispatched, and the state after
    /// it; every unit's turn-end step and the tick end; then <see cref="TickAdvanced"/>. It has no settle step, so it asserts
    /// that the tick ended no run, started no fight and raised no decision.
    /// </summary>
    public static (GameState State, ImmutableArray<GameEvent> Events) Run(
        RulesContext rules, GameState s, Func<GameState, (ImmutableArray<GameEvent> Own, GameState Next)>? act = null)
    {
        int firings = 0;
        var log = new List<GameEvent>();

        // 1. Every unit's turn-start step, which dispatches its own events.
        s = Engine.TickResets(rules, s with { Phase = s.Phase + 1, Step = ClockStep.TurnStart });
        foreach (var id in Ids(s))
        {
            (var started, s) = Clock.TurnStart(rules, s, id, ref firings);
            log.AddRange(started);
        }

        // 2. The Act phase.
        s = s with { Phase = s.Phase + 1, Step = ClockStep.Act };
        if (act is not null)
        {
            (var own, s) = act(s);
            s = Dispatch(rules, s, own, log, ref firings);
        }

        // 3. Every unit's turn-end step, then the windows whose source is gone.
        s = s with { Phase = s.Phase + 1, Step = ClockStep.TurnEnd };
        foreach (var id in Ids(s))
        {
            (var ended, s) = Clock.TurnEnd(rules, s, id);
            s = Dispatch(rules, s, ended, log, ref firings);
        }

        (var gone, s) = Clock.TickEnd(rules, s);
        s = Dispatch(rules, s, gone, log, ref firings);

        // 4. The tick advances.
        s = s with { Tick = s.Tick + 1, Step = ClockStep.None };
        s = Dispatch(rules, s, [new TickAdvanced(s.Tick)], log, ref firings);

        Assert.Null(s.Ended);
        Assert.Null(s.Combat);
        Assert.Null(s.Pending);
        return (s, [.. log]);
    }

    private static UnitId[] Ids(GameState s) => [.. s.Units.Select(u => u.Id).OrderBy(id => id.Value)];

    private static GameState Dispatch(
        RulesContext rules, GameState s, ImmutableArray<GameEvent> events, List<GameEvent> log, ref int firings)
    {
        var (next, all) = TriggerDispatch.Run(rules, s, events, ref firings);
        log.AddRange(all);
        return next;
    }
}
