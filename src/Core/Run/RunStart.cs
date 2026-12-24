using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;

namespace Dungeon.Core;

/// <summary>
/// The start of a run (M1-19c; SK 4.1, 4.2): the created hero with its class's kit, and the starting supply. A setup function,
/// not a command: it draws nothing, and its events are folded as they are made.
/// </summary>
public static class RunStart
{
    /// <summary>The hero's unit id in every run.</summary>
    public static readonly UnitId HeroId = new(1);

    /// <summary>
    /// Builds the hero that <paramref name="hero"/> describes at <paramref name="heroAt"/>, makes the run's state with it and
    /// <paramref name="others"/>, issues the kit of its class (<see cref="Kits.Issue"/>) and banks
    /// <see cref="InventoryTuning.SupplyStart"/>. Returns the state and the events, the kit's and then the supply's; folded over
    /// the state without a kit, the events give the returned state. A starting supply of 0 has no event.
    /// <para>
    /// Throws <see cref="ArgumentException"/> for inputs that <see cref="HeroCreation.Build"/> refuses and for what
    /// <see cref="GameState.Create"/> refuses, such as another unit with <see cref="HeroId"/>, and
    /// <see cref="InvalidOperationException"/> for a class without a kit, for a kit that cannot be issued and for a hero that
    /// would not start at full HP.
    /// </para>
    /// </summary>
    public static (GameState State, ImmutableArray<GameEvent> Events) Begin(
        RulesContext rules, GridMap map, GridPos heroAt, ulong seed, HeroInputs hero,
        RunConfig? config = null, UnlockSnapshot? unlocks = null, IEnumerable<Unit>? others = null)
    {
        var unit = HeroCreation.Build(rules, hero, HeroId, heroAt);
        var kit = rules.FindKitOf(hero.ClassId)
            ?? throw new InvalidOperationException(
                $"\"{hero.ClassId}\" has no kit in {KitsKind.File}, so no run can start with it.");

        var bare = GameState.Create(map, [unit, .. others ?? []], seed, config, unlocks, HeroId);
        var (kitted, kitEvents) = Kits.Issue(rules, bare, HeroId, kit);
        var (started, supplyEvents, _) = Supply.Gain(rules, kitted, rules.Inventory.SupplyStart, SupplySource.Start);

        // Creation set the HP before the kit was held. No event writes HP, so a kit that moved the maximum is refused.
        int hp = started.FindUnit(HeroId)!.Hp;
        long max = HitPoints.Max(rules, started, HeroId);
        if (hp != max)
        {
            throw new InvalidOperationException(
                $"With \"{kit.Id}\" the hero has {Text(hp)} of {Text(max)} HP, so the run would not start at full HP.");
        }

        return (started, [.. kitEvents, .. supplyEvents]);
    }

    private static string Text(long value) => value.ToString(CultureInfo.InvariantCulture);
}
