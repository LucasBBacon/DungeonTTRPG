using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;

namespace Dungeon.Core.ClassModel;

/// <summary>
/// What the card of a pending level-up shows (M1-21f; AB 10.3; <see cref="LevelUps.Card"/>): the level <paramref name="Level"/>,
/// what is chosen there, the id of the pick the class recommends, and the hero's maximum HP and Recovery before it.
/// <paramref name="Overflow"/> is the experience past the Forecourt Top-up's total once the Top-up has acted, else 0. That is
/// right up to level 3, the last of M1; M2-04 drops it above. <paramref name="Options"/> are in the order of the decision's, so
/// the place of one is the index that answers with it. The record compares them by reference.
/// </summary>
public sealed record LevelUpCard(
    int Level,
    LadderChoice Choice,
    string Recommended,
    long MaxHp,
    long Recovery,
    int Overflow,
    ImmutableArray<LevelUpOption> Options);

/// <summary>
/// One pick of a <see cref="LevelUpCard"/>, a talent's id or a subclass's, and the hero as it would be with it: its maximum HP, HP
/// and Recovery, the abilities it would gain from the class, sorted, and the pools whose maximum would change, ordinal by id. The
/// record compares the two lists by reference.
/// </summary>
public sealed record LevelUpOption(
    string Id, long MaxHp, int Hp, long Recovery, ImmutableArray<string> Abilities, ImmutableArray<PoolChange> Pools);

/// <summary>A pool whose maximum a pick of a level-up changes, from <paramref name="Before"/> to <paramref name="After"/>.</summary>
public sealed record PoolChange(string PoolId, long Before, long After);

/// <summary>
/// The hero's level-ups (M1-21f; AB 6.9; CL 7.3, 7.4; D-03 item 4): out of combat a level that the experience gives is asked about
/// at once, as a <see cref="DecisionKind.LevelUp"/> decision with one option for each pick of the level, and the level rises with
/// the answer. So several levels are taken one after the other, and while one waits nothing else can be done.
/// </summary>
public static class LevelUps
{
    /// <summary>
    /// Whether <paramref name="hero"/>'s experience gives it a level it has not taken yet (<see cref="ExperienceRules.LevelFor"/>).
    /// Never for a unit without a class, which has nothing to choose.
    /// </summary>
    internal static bool Owed(Unit hero, int experience) =>
        hero.Class is not null && hero.Stats.Level < ExperienceRules.LevelFor(experience);

    /// <summary>
    /// The decision for the hero's next level, with the state that waits for it, or null where none is owed
    /// (<see cref="Owed"/>). Its options are the places of the level's picks in the class's ladder, from 0, and its source is the
    /// hero's square. The caller asks it only out of combat, with the run going on and no decision pending.
    /// </summary>
    internal static (PendingDecision Decision, GameState Next)? Request(RulesContext rules, GameState s)
    {
        if (s.Hero is not { } id || s.FindUnit(id) is not { } hero || !Owed(hero, s.Experience))
        {
            return null;
        }

        var (_, row) = NextRow(rules, hero);
        var decision = new PendingDecision(
            new DecisionId(s.NextDecisionId), id, DecisionKind.LevelUp, [.. Enumerable.Range(0, row.Options.Length)], hero.Pos);
        return (decision, s with { Pending = decision, NextDecisionId = checked(s.NextDecisionId + 1) });
    }

    /// <summary>
    /// Takes the next level of the hero, which <paramref name="pending"/> asks about, with the option at
    /// <paramref name="optionIndex"/>: the level and its HP (<see cref="Healing.RaiseLevel"/>), then the pick, then the abilities
    /// the class grants at that level. No pool is refilled and nothing is drawn (AB 6.2). The events are
    /// <see cref="DecisionResolved"/>, <see cref="LevelGained"/> and the ends of what the HP cured. Loading a state does not check
    /// the options against the class, so this does: it throws <see cref="InvalidOperationException"/> when their number is not the
    /// level's.
    /// </summary>
    internal static (ImmutableArray<GameEvent> Events, GameState Next) Resolve(
        RulesContext rules, GameState s, PendingDecision pending, int optionIndex)
    {
        var hero = HitPoints.Find(s, pending.Unit);
        var (record, row) = NextRow(rules, hero);
        if (pending.Options.Length != row.Options.Length)
        {
            throw new InvalidOperationException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The level-up asks about {pending.Options.Length} options; \"{record.Id}\" has {row.Options.Length} at level {row.Level}."));
        }

        int option = pending.Options[optionIndex];
        string picked = row.Options[option];
        ImmutableArray<string> granted =
        [
            .. record.Grants
                .Where(grant => grant.Level == row.Level)
                .SelectMany(grant => grant.Abilities)
                .Except(hero.Abilities, StringComparer.Ordinal)
                .Order(StringComparer.Ordinal),
        ];

        var (gained, cured, next) = Healing.RaiseLevel(rules, s with { Pending = null }, hero.Id, row.Level);
        var raised = HitPoints.Find(next, hero.Id);
        var held = raised.Class!;
        var grown = raised with
        {
            Class = row.Choice == LadderChoice.Subclass
                ? held with { Subclass = picked }
                : held with { Talents = [.. held.Talents.Append(picked).Order(StringComparer.Ordinal)] },
            Abilities = [.. raised.Abilities.Concat(granted).Order(StringComparer.Ordinal)],
        };
        return (
            [
                new DecisionResolved(pending.Id, hero.Id, option),
                new LevelGained(hero.Id, row.Level, row.Choice, picked, granted, gained, grown.Hp),
                .. cured,
            ],
            next with { Units = next.Units.Replace(raised, grown) });
    }

    /// <summary>
    /// What the pending level-up's card shows, or null where no level-up is pending. Each option is read from the state that its
    /// answer would give (<see cref="Resolve"/>), so the card and the answer cannot differ. It changes nothing. Throws
    /// <see cref="InvalidOperationException"/>, as the answer does, when the number of options is not the level's.
    /// </summary>
    public static LevelUpCard? Card(RulesContext rules, GameState s)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        if (s.Pending is not { Kind: DecisionKind.LevelUp } pending)
        {
            return null;
        }

        var (_, row) = NextRow(rules, HitPoints.Find(s, pending.Unit));
        return new LevelUpCard(
            row.Level,
            row.Choice,
            row.Recommended!, // Only the creation row has none.
            HitPoints.Max(rules, s, pending.Unit),
            HitPoints.Recovery(rules, s, pending.Unit),
            s.AntechamberCatchUpApplied ? Math.Max(0, s.Experience - ExperienceRules.ForecourtTotal) : 0,
            [.. Enumerable.Range(0, pending.Options.Length).Select(index => Option(rules, s, pending, index))]);
    }

    private static LevelUpOption Option(RulesContext rules, GameState s, PendingDecision pending, int index)
    {
        var (events, next) = Resolve(rules, s, pending, index);
        var gained = events.OfType<LevelGained>().Single();
        return new LevelUpOption(
            gained.Picked,
            HitPoints.Max(rules, next, pending.Unit),
            gained.HpAfter,
            HitPoints.Recovery(rules, next, pending.Unit),
            gained.Abilities,
            [
                .. rules.Pools
                    .Select(pool => new PoolChange(
                        pool.Id, Pools.Max(rules, s, pending.Unit, pool.Id), Pools.Max(rules, next, pending.Unit, pool.Id)))
                    .Where(change => change.Before != change.After),
            ]);
    }

    // The class of `hero` and the ladder's row for its next level, which exists up to ClassLevels.Built: the loader wants one row
    // for each.
    private static (ClassDefinition Record, LadderRow Row) NextRow(RulesContext rules, Unit hero)
    {
        var record = Classes.Of(rules, hero)!;
        return (record, record.Ladder.First(row => row.Level == hero.Stats.Level + 1));
    }
}
