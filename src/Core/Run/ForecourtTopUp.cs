using System;
using System.Collections.Immutable;

namespace Dungeon.Core;

/// <summary>
/// The Forecourt Top-up (M1-21f; RS 9.4; D-03), the rule <c>AntechamberCatchUp</c>: a hero that reaches the floor-1 Forecourt with
/// less than <see cref="ExperienceRules.ForecourtTotal"/> experience is given the rest, so that it meets the boss at level 3.
/// </summary>
public static class ForecourtTopUp
{
    /// <summary>
    /// Whether the hero stands on a square of the floor-1 Forecourt, which a fight's end asks (<see cref="Combat.CombatEnd"/>).
    /// Always false for now: no map has rooms before M1-28, and M1-35 reads them here. It also brings the Top-up of a hero that
    /// enters the Forecourt out of combat.
    /// </summary>
    internal static bool HeroIsThere(GameState s)
    {
        ArgumentNullException.ThrowIfNull(s);
        return false;
    }

    /// <summary>
    /// Raises the hero's experience to <see cref="ExperienceRules.ForecourtTotal"/>, if it has less, sets
    /// <see cref="GameState.AntechamberCatchUpApplied"/> and tells <see cref="AntechamberCatchUp"/>, also where the hero has as
    /// much already. Once only: where the flag is set, and in a state without a hero, nothing happens and
    /// <paramref name="s"/> itself comes back. It raises no level and draws nothing.
    /// </summary>
    internal static (ImmutableArray<GameEvent> Events, GameState Next) Apply(GameState s)
    {
        ArgumentNullException.ThrowIfNull(s);
        if (s.AntechamberCatchUpApplied || s.Hero is null)
        {
            return ([], s);
        }

        int to = Math.Max(s.Experience, ExperienceRules.ForecourtTotal);
        return (
            [new AntechamberCatchUp(s.Experience, to, to - ExperienceRules.ForecourtTotal)],
            s with { Experience = to, AntechamberCatchUpApplied = true });
    }
}
