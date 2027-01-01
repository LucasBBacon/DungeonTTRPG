using System;
using System.Collections.Immutable;
using System.Linq;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;

namespace Dungeon.Core.Combat;

/// <summary>Why a fight ended (DH 20.5). The designs name no reason but a win yet.</summary>
public enum CombatEndReason { Win }

/// <summary>The combat-end procedure (M1-10 plan call 12; DH 20.5).</summary>
public static class CombatEnd
{
    /// <summary>
    /// Ends a won fight in the DH 20.5 order. Callers run it once the command's queue has drained, and then
    /// <see cref="Turns.ResumeIfVacated(RulesContext, GameState)"/> (plan call 11), so a fight won on an enemy's turn starts no
    /// further turn. It does nothing, returning <paramref name="s"/> itself with no events, out of combat, on an ended run
    /// ("If the hero reached 0, none of this runs"), or while any <see cref="Faction.Enemy"/> unit remains. Otherwise: 1,
    /// the current unit's turn ends as in <see cref="Turns.EndTurn"/> (<see cref="TurnEnded"/>, then the turn-end step),
    /// skipped when the turn is vacated (its holder is dead and has no turn-end step, CO 5.4, or its turn has already
    /// ended, M1-12a plan call 10) and under the <see cref="CombatState.BeforeRound1"/> marker (no turn has started: "If
    /// the fight is won, no <c>TurnStarted</c> or <c>TurnEnded</c> follows", M1-10 rulings record 5, step 8); 2, <c>combatOnly</c> instances and windows whose
    /// source is gone end (<see cref="Clock.CombatEnd"/>; M1-12a plan call 15: reasons
    /// <see cref="ConditionEndReason.CombatEnd"/> and <see cref="ConditionEndReason.SourceGone"/>, and a Steeled an end
    /// grants ends at once, so nothing <c>combatOnly</c> survives the fight); 3, Downed companions get up; 4, the
    /// banked experience shares are paid to the hero (<see cref="ExperienceBank.Pay"/>; <see cref="ExperienceGained"/>;
    /// M1-21f), then the Forecourt Top-up where the hero stands on the floor-1 Forecourt (<see cref="ForecourtTopUp"/>;
    /// RS 9.4), which no play reaches before M1-35; the level that the experience gives is asked about after this, by the
    /// settle loop (<see cref="ClassModel.LevelUps"/>), since it waits for an answer out of combat; 5, the combat state is
    /// cleared, every unit gets a fresh turn budget (out-of-combat time, AB 6.8), loses any opener mark (M1-11 plan call 7)
    /// and any Momentum (<see cref="MomentumEnded"/>, M1-20f), the clock leaves its turn step
    /// (<see cref="ClockStep.None"/>), and <see cref="CombatEnded"/> (<see cref="CombatEndReason.Win"/>) is emitted. Step 3
    /// is an empty seam.
    /// </summary>
    public static (ImmutableArray<GameEvent> Events, GameState Next) EndIfWon(RulesContext rules, GameState s) =>
        EndIfWon(rules, s, ForecourtTopUp.HeroIsThere(s));

    /// <summary>
    /// <see cref="EndIfWon(RulesContext, GameState)"/>, told by <paramref name="onForecourt"/> whether the hero stands on the
    /// floor-1 Forecourt, which no map has before M1-28: the tests say so themselves.
    /// </summary>
    internal static (ImmutableArray<GameEvent> Events, GameState Next) EndIfWon(RulesContext rules, GameState s, bool onForecourt)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        if (!IsWon(s))
        {
            return (ImmutableArray<GameEvent>.Empty, s);
        }

        var combat = s.Combat!;
        var events = ImmutableArray.CreateBuilder<GameEvent>();
        var next = s;

        // 1. The current unit's turn ends as in Turns.EndTurn: TurnEnded, then the turn-end step (CO 5.4; not dispatched
        //    here: the settle loop dispatches this pass). A vacated turn's holder is dead and has no turn-end step, or its
        //    turn has already ended (Turns.EndTurn); before round 1 no turn has started.
        if (!combat.TurnVacated && !combat.BeforeRound1)
        {
            var (ended, afterEnd) = Turns.EndCurrentTurn(rules, next);
            events.AddRange(ended);
            next = afterEnd;
        }

        // 2. combatOnly instances end, with every window whose source is gone; a Steeled an end grants ends at once
        //    (M1-12a plan call 15; CO 5.5).
        var (ended2, afterOnly) = Clock.CombatEnd(rules, next);
        events.AddRange(ended2);
        next = afterOnly;

        // 3. On a win, Downed companions get up: M2 (no Downed in M1).

        // 4. The banked shares are paid, all by the level the hero has now (M1-21f; ENM 16).
        (var paid, next) = ExperienceBank.Pay(next);
        events.AddRange(paid);

        //    Then the Forecourt Top-up, so that the shares are paid at the level from before it (RS 9.4; D-03 item 3).
        if (onForecourt)
        {
            (var toppedUp, next) = ForecourtTopUp.Apply(next);
            events.AddRange(toppedUp);
        }

        // A Momentum on an ally outlasts the last enemy (M1-20f; VG 6.7), so the fight's end ends it here.
        foreach (var unit in next.Units)
        {
            if (unit.Momentum is { } momentum)
            {
                events.Add(new MomentumEnded(unit.Id, momentum.Target, MomentumEndReason.CombatEnded));
            }
        }

        // 5. combatActive becomes false, and no combat budget, opener mark, round mark, Empower mark, Momentum or turn step survives
        //    into out-of-combat time (AB 6.8; M1-12a plan call 1: out of combat between ticks the clock is in no step, so nothing applied now is
        //    own-turn).
        next = Turns.FreshBudgets(next with
        {
            Combat = null,
            Step = ClockStep.None,
            Units = next.Units.Select(u =>
                u.Opener is null && u.FrightenedBy.Length == 0 && u.Rallied.Length == 0 && u.RoundMarks.Length == 0 && u.EmpowerMarks.Length == 0 && u.Momentum is null
                    ? u
                    : u with { Opener = null, FrightenedBy = [], Rallied = [], RoundMarks = [], EmpowerMarks = [], Momentum = null }).ToImmutableArray(),
        });
        events.Add(new CombatEnded(CombatEndReason.Win));

        return (events.ToImmutable(), next);
    }

    /// <summary>
    /// True when <paramref name="s"/> holds a won fight: in combat, the run not ended, and no <see cref="Faction.Enemy"/>
    /// unit left (M1-12b plan call 21). <see cref="EndIfWon(RulesContext, GameState)"/> ends exactly these; the turn loop
    /// reads it to start no turn in a fight a dispatch has just won.
    /// </summary>
    internal static bool IsWon(GameState s)
    {
        ArgumentNullException.ThrowIfNull(s);
        if (s.Combat is null || s.Ended is not null)
        {
            return false;
        }

        foreach (var unit in s.Units)
        {
            if (unit.Faction == Faction.Enemy)
            {
                return false;
            }
        }

        return true;
    }
}
