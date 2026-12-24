using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;

namespace Dungeon.Core;

/// <summary>
/// One weapon set of a <see cref="CreationPreview"/>: the item in each hand by record id, null for an empty one, and the
/// hero's visible AC and speed with this set in hand.
/// </summary>
public sealed record KitSetLine(WeaponSetId Set, string? Main, string? Off, long ArmourClass, long Speed);

/// <summary>One belt stack of a <see cref="CreationPreview"/>: the item's record id and the doses it holds.</summary>
public sealed record KitBeltLine(string Item, int Doses);

/// <summary>
/// What creation shows of a hero before the run starts (SK 4.6; CL 7.4): the hero's numbers, the armour by record id, the
/// weapon sets A then B, the belt in slot order, the coin and the supply. The lists are arrays, which compare by reference,
/// so compare two previews field by field.
/// </summary>
public sealed record CreationPreview(
    long MaxHp, long Recovery, long AbilityDifficulty, string? Armour,
    ImmutableArray<KitSetLine> Sets, ImmutableArray<KitBeltLine> Belt, int Coin, int Supply);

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

    /// <summary>
    /// What a run that <paramref name="hero"/> starts would hold (SK 4.6). It starts one on a map of one square and reads every
    /// value from that state, so the preview cannot differ from the run. Set B is read with set B in hand. Throws as
    /// <see cref="Begin"/> does.
    /// </summary>
    public static CreationPreview Preview(RulesContext rules, HeroInputs hero)
    {
        var (s, _) = Begin(rules, GridMap.Parse("."), new GridPos(0, 0), 0, hero);
        var swapped = InventoryFold.Apply(s, new WeaponSetsSwapped(HeroId));
        return new CreationPreview(
            HitPoints.Max(rules, s, HeroId),
            HitPoints.Recovery(rules, s, HeroId),
            Effects.Effects.Number(rules, s, HeroId, "abilityDifficulty"),
            Inventory.At(s, new ArmourSlot(HeroId))?.Record,
            [ActiveSetLine(rules, s), ActiveSetLine(rules, swapped)],
            [.. Inventory.In(s, HeroId, LocationKind.Belt).Select(i => new KitBeltLine(i.Record, i.Count))],
            s.Coin,
            s.Supply);
    }

    // The AC and the speed are those of the set in hand, so a set is read only while it is the active one.
    private static KitSetLine ActiveSetLine(RulesContext rules, GameState s)
    {
        var set = Inventory.Active(s, HeroId);
        return new KitSetLine(
            set,
            Inventory.At(s, new WeaponSetSlot(HeroId, set, Hand.Main))?.Record,
            Inventory.At(s, new WeaponSetSlot(HeroId, set, Hand.Off))?.Record,
            Armour.VisibleAC(rules, s, HeroId),
            Effects.Effects.Number(rules, s, HeroId, "speed"));
    }

    private static string Text(long value) => value.ToString(CultureInfo.InvariantCulture);
}
