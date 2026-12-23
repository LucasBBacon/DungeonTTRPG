using System;
using System.Collections.Immutable;
using System.Linq;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;

namespace Dungeon.Core.Combat;

/// <summary>
/// What a completed rest would heal one party unit by (<see cref="Rests.Preview"/>): the amount offered, the HP gained, the
/// overheal and the HP after, as <see cref="HealApplied"/> reports them.
/// </summary>
public sealed record RestHeal(UnitId Unit, long Amount, long Healed, long Overheal, int HpAfter);

/// <summary>
/// What a short rest would give (<see cref="Rests.Preview"/>): the supply left after it and each living party unit's heal,
/// in id order. When <see cref="Error"/> is not <see cref="CommandError.None"/>, <see cref="SupplyAfter"/> is the supply as
/// it is and <see cref="Heals"/> is empty. The record compares <see cref="Heals"/> by reference; compare it with
/// <c>SequenceEqual</c>.
/// </summary>
public sealed record RestPreview(CommandError Error, int SupplyAfter, ImmutableArray<RestHeal> Heals);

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

    /// <summary>
    /// What a short rest started on <paramref name="s"/> would give, or why it is refused (<see cref="Check"/>). The numbers
    /// are for the state as it is, before any damage the rest's ticks do (Bleeding's, say). It never simulates the ticks:
    /// that would tell the player what the rest will meet. Pure.
    /// </summary>
    public static RestPreview Preview(RulesContext rules, GameState s)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        var error = Check(s);
        if (error != CommandError.None)
        {
            return new RestPreview(error, s.Supply, []);
        }

        // Read from the completion's own events, so the two cannot drift.
        var (events, next) = Complete(rules, s);
        return new RestPreview(
            CommandError.None,
            next.Supply,
            [.. events.OfType<HealApplied>().Select(h => new RestHeal(h.Unit, h.Amount, h.Healed, h.Overheal, h.HpAfter))]);
    }

    /// <summary>
    /// What a completed rest gives on <paramref name="s"/> (AB 15.2; DH 11.3), whose supply is at least 1: the supply is
    /// spent; each living party unit, in id order, heals its Recovery plus the party's best Medicine bonus; then the
    /// <c>rest</c> pools of those units and of every item refill, silently; <see cref="RestCompleted"/> comes last. It
    /// checks no legality, draws nothing and dispatches no event.
    /// </summary>
    internal static (ImmutableArray<GameEvent> Events, GameState Next) Complete(RulesContext rules, GameState s)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ImmutableArray<UnitId> members = [.. s.Units.Where(u => u.Faction == Faction.Party && u.Hp > 0).Select(u => u.Id)];
        long bonus = MedicineBonus(rules, s, members);

        var events = ImmutableArray.CreateBuilder<GameEvent>();
        var spent = new SupplyChanged(-1, SupplySource.Rest);
        events.Add(spent);
        var next = InventoryFold.Apply(s, spent);

        foreach (var member in members)
        {
            long amount = checked(HitPoints.Recovery(rules, next, member) + bonus);
            (var heal, next) = Healing.Gain(rules, next, member, amount, HealSource.Rest);
            events.AddRange(heal.Events);
        }

        foreach (var member in members)
        {
            next = Pools.Refill(rules, next, member, RefillTag.Rest);
        }

        next = ItemPools.Refilled(rules, next, RefillTag.Rest);
        events.Add(new RestCompleted());
        return (events.ToImmutable(), next);
    }

    // The best Medicine rest bonus among the members trained in Medicine, at least 0 (DH 8): one Medic treats everyone.
    private static long MedicineBonus(RulesContext rules, GameState s, ImmutableArray<UnitId> members)
    {
        long best = 0;
        foreach (var member in members)
        {
            if (s.FindUnit(member)!.Stats.IsTrained(Skill.Medicine))
            {
                best = Math.Max(best, Effects.Effects.Number(rules, s, member, "medicineRestBonus"));
            }
        }

        return best;
    }
}
