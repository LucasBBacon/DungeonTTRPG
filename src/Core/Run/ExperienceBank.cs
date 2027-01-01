using System;
using System.Collections.Immutable;
using Dungeon.Core.Stats;

namespace Dungeon.Core;

/// <summary>
/// What becomes of a foe's experience share (M1-21f; ENM 16): it is banked as the foe leaves play, and paid to the hero once, when
/// the fight ends, or at once where no fight is on.
/// </summary>
public static class ExperienceBank
{
    /// <summary>
    /// Banks the share of <paramref name="member"/>, which is about to leave the state: in M1 a unit that dies
    /// (<see cref="Combat.Harm.Deal"/>). The other ways of ENM 16 that leave play, fleeing and a Void fall, call this too when
    /// they are built. A unit without a share changes nothing. It raises no event. Throws <see cref="ArgumentException"/> for an
    /// unknown unit.
    /// </summary>
    internal static GameState Bank(GameState s, UnitId member)
    {
        ArgumentNullException.ThrowIfNull(s);
        if (HitPoints.Find(s, member).Share is not { } share)
        {
            return s;
        }

        int at = 0;
        while (at < s.Banked.Length && s.Banked[at].Member.Value < member.Value)
        {
            at++;
        }

        return s with { Banked = s.Banked.Insert(at, new BankedShare(member, share.Nominal, share.ExpectedTenths)) };
    }

    /// <summary>
    /// Pays every banked share to the hero, in order of the units, and empties the bank (ENM 16; D-03 item 3): each is scaled by
    /// the level the hero has now (<see cref="ExperienceRules.Percent"/>), so one level counts for all of them. One
    /// <see cref="ExperienceGained"/> tells of it. With an empty bank nothing happens and <paramref name="s"/> itself comes back.
    /// A state without a hero empties its bank, pays nobody and raises no event.
    /// </summary>
    internal static (ImmutableArray<GameEvent> Events, GameState Next) Pay(GameState s)
    {
        ArgumentNullException.ThrowIfNull(s);
        if (s.Banked.IsEmpty)
        {
            return ([], s);
        }

        if (s.Hero is not { } id || s.FindUnit(id) is not { } hero)
        {
            return ([], s with { Banked = [] });
        }

        int total = 0;
        var paid = ImmutableArray.CreateBuilder<PaidShare>(s.Banked.Length);
        foreach (var share in s.Banked)
        {
            int percent = ExperienceRules.Percent(hero.Stats.Level, share.ExpectedTenths);
            int pays = ExperienceRules.Scaled(share.Nominal, percent);
            paid.Add(new PaidShare(share.Member, share.Nominal, share.ExpectedTenths, percent, pays));
            total = checked(total + pays);
        }

        return (
            [new ExperienceGained(total, paid.MoveToImmutable())],
            s with { Experience = checked(s.Experience + total), Banked = [] });
    }
}
