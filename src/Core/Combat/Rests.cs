using System;

namespace Dungeon.Core.Combat;

/// <summary>
/// The short rest (M1-18b; AB 15; DH 11.3): <see cref="Ticks"/> ticks of waiting, out of combat and unseen, for 1 supply.
/// </summary>
public static class Rests
{
    /// <summary>How many ticks a short rest lasts.</summary>
    public const int Ticks = 20;

    /// <summary>
    /// Why the party cannot start a short rest on <paramref name="s"/>, the first that applies, or
    /// <see cref="CommandError.None"/>: <see cref="CommandError.RunEnded"/> and <see cref="CommandError.DecisionPending"/>,
    /// as <see cref="Engine.Apply(GameState, Command)"/> refuses every command, then <see cref="CommandError.InCombat"/>,
    /// <see cref="CommandError.HostileAware"/> and <see cref="CommandError.NoSupply"/>. A party with nothing to regain may
    /// rest. Pure.
    /// </summary>
    public static CommandError Check(GameState s)
    {
        ArgumentNullException.ThrowIfNull(s);
        if (s.Ended is not null)
        {
            return CommandError.RunEnded;
        }

        if (s.Pending is not null)
        {
            return CommandError.DecisionPending;
        }

        if (s.Combat is not null)
        {
            return CommandError.InCombat;
        }

        // The place's own bans go here: the Sanctum's (M2), then the room bans (M3).
        if (Awareness.AnyHostileAware(s))
        {
            return CommandError.HostileAware;
        }

        return s.Supply < 1 ? CommandError.NoSupply : CommandError.None;
    }
}
