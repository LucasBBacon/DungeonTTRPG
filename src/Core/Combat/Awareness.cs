namespace Dungeon.Core.Combat;

/// <summary>
/// Whether the party has been noticed. A stand-in until M1-35 replaces it with the group awareness records: plain line of
/// sight, both ways the same, at any distance.
/// </summary>
internal static class Awareness
{
    /// <summary>
    /// True when a living unit of another faction can see a living party unit (<see cref="Sight.CanSee"/>), the hero or
    /// any other. Hidden is ignored, which errs towards refusing a rest; M1-35 brings the Hidden rule.
    /// </summary>
    internal static bool AnyHostileAware(GameState s)
    {
        foreach (var member in s.Units)
        {
            if (member.Faction != Faction.Party || member.Hp <= 0)
            {
                continue;
            }

            foreach (var other in s.Units)
            {
                if (other.Faction != member.Faction && other.Hp > 0 && Sight.CanSee(s.Map, other.Pos, member.Pos))
                {
                    return true;
                }
            }
        }

        return false;
    }
}
