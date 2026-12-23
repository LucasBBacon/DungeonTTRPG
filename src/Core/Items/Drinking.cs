using System;
using System.Collections.Immutable;
using System.Linq;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;

namespace Dungeon.Core.Items;

/// <summary>
/// What drinking a potion would do (<see cref="Drinking.Preview"/>): the amount offered, the HP gained, the overheal, the
/// HP after, and the ids of the conditions the heal would end, in order. The numbers are 0 and <see cref="Cures"/> is empty
/// when <see cref="Error"/> is not <see cref="CommandError.None"/>. The record compares <see cref="Cures"/> by reference;
/// compare it with <c>SequenceEqual</c>.
/// </summary>
public sealed record DrinkPreview(
    CommandError Error, long Amount, long Healed, long Overheal, int HpAfter, ImmutableArray<string> Cures);

/// <summary>
/// Drinking a potion from the drinker's own belt (M1-18a; CN 7.2): it takes one dose and heals the drinker by a share of
/// its Recovery, without the Medicine bonus, which is a rest's only (DH 8). In M1 a potion's only target is its drinker.
/// </summary>
public static class Drinking
{
    /// <summary>
    /// What <paramref name="unit"/> drinking <paramref name="item"/> would do on <paramref name="s"/>, or why it is refused:
    /// <see cref="CommandError.RunEnded"/> or <see cref="CommandError.DecisionPending"/> first, as
    /// <see cref="Engine.Apply(GameState, Command, RulesContext)"/> refuses every command, then the check's reason. Out of
    /// combat the drink is a tick, whose turn-start steps run before it: the numbers come before the tick's own damage
    /// (Bleeding's, say). Pure.
    /// </summary>
    public static DrinkPreview Preview(RulesContext rules, GameState s, UnitId unit, int item)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        var error = s.Ended is not null ? CommandError.RunEnded
            : s.Pending is not null ? CommandError.DecisionPending
            : Check(rules, s, unit, item);
        if (error != CommandError.None)
        {
            return new DrinkPreview(error, 0, 0, 0, 0, []);
        }

        // Read from the resolution's own events, so the two cannot drift.
        var events = Resolve(rules, s, unit, item).Events;
        var heal = events.OfType<HealApplied>().Single();
        return new DrinkPreview(
            CommandError.None,
            heal.Amount,
            heal.Healed,
            heal.Overheal,
            heal.HpAfter,
            [.. events.OfType<ConditionEnded>().Where(e => e.Reason == ConditionEndReason.Cured).Select(e => e.ConditionId)]);
    }

    /// <summary>
    /// <paramref name="command"/> in combat on <paramref name="s"/>: <see cref="Check"/>, <see cref="Resolve"/>, then the
    /// bonus action, which leaves an open Attack action open (AB 7.1). A refusal returns <paramref name="s"/> itself with
    /// no events. Out of combat a drink is a tick (<c>Engine.ApplyTick</c>) and never comes here.
    /// </summary>
    internal static StepResult Apply(GameState s, DrinkCommand command, RulesContext rules)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(rules);

        var error = Check(rules, s, command.Unit, command.Item);
        if (error != CommandError.None)
        {
            return new StepResult(s, [], error);
        }

        var (events, next) = Resolve(rules, s, command.Unit, command.Item);
        return new StepResult(CombatItems.SpendBonus(next, command.Unit), events, CommandError.None);
    }

    /// <summary>
    /// Why <paramref name="unit"/> may not drink <paramref name="item"/>, first reason wins:
    /// <see cref="CommandError.UnknownItem"/>; <see cref="CommandError.UnknownUnit"/>;
    /// <see cref="CommandError.InvalidTarget"/> (not a party unit, HP below 1, or an item with no use);
    /// <see cref="CommandError.NotOnBelt"/>; in combat the turn and the bonus action (<see cref="CombatItems.CheckBonus"/>),
    /// out of combat a held condition's denial, on the tick's fresh budget (<see cref="AbilityUse.TickView"/>); and
    /// <see cref="CommandError.FullHealth"/>, on the HP <paramref name="s"/> stores (owner answer 1).
    /// </summary>
    internal static CommandError Check(RulesContext rules, GameState s, UnitId unit, int item)
    {
        if (Inventory.Find(s, item) is not { } stack)
        {
            return CommandError.UnknownItem;
        }

        if (s.FindUnit(unit) is not { } drinker)
        {
            return CommandError.UnknownUnit;
        }

        if (drinker.Faction != Faction.Party || drinker.Hp < 1 || rules.FindItem(stack.Record)?.Use is null)
        {
            return CommandError.InvalidTarget;
        }

        if (stack.Location is not BeltSlot belt || belt.Unit != unit)
        {
            return CommandError.NotOnBelt;
        }

        if (s.Combat is { } combat)
        {
            var error = CombatItems.CheckBonus(s, rules, combat, drinker);
            if (error != CommandError.None)
            {
                return error;
            }
        }
        else
        {
            var budget = AbilityUse.TickView(rules, s).FindUnit(unit)!.Budget;
            if (AbilityUse.Denied(rules, s, unit, CostKind.Bonus, budget) is { } denied)
            {
                return denied;
            }
        }

        return drinker.Hp >= HitPoints.Max(rules, s, unit) ? CommandError.FullHealth : CommandError.None;
    }

    /// <summary>
    /// <paramref name="unit"/> drinks one dose of <paramref name="item"/>, which <see cref="Check"/> has allowed:
    /// <see cref="ItemUsed"/>, then <see cref="ItemDestroyed"/> if that was the last dose, then the heal's events
    /// (<see cref="Healing.Gain"/>). It spends no budget and draws nothing.
    /// </summary>
    internal static (ImmutableArray<GameEvent> Events, GameState Next) Resolve(
        RulesContext rules, GameState s, UnitId unit, int item)
    {
        var stack = Inventory.Find(s, item)!;
        var effect = rules.FindItem(stack.Record)!.Use!.Effect;

        // CN 7.2, read before any event is folded: the share of Recovery, rounded down, at least 1.
        long permille = rules.Inventory.Consumable(effect.PermilleKey);
        long share = IntMath.FloorDiv(checked(HitPoints.Recovery(rules, s, unit) * permille), 1000L);
        long amount = Math.Max(1L, share);

        // M2's healing block goes here, after the minimum of 1 (CN 7.2 step 4).
        ImmutableArray<GameEvent> used = [new ItemUsed(item, unit, unit, ItemUseMode.Self)];
        if (stack.Count == 1)
        {
            used = used.Add(new ItemDestroyed(item, stack.Location, DestroyReason.UsedUp));
        }

        var (heal, next) = Healing.Gain(rules, InventoryFold.ApplyAll(s, used), unit, amount, HealSource.Potion);
        return (used.AddRange(heal.Events), next);
    }
}
