using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;

namespace Dungeon.Core.ClassModel;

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

    // The class of `hero` and the ladder's row for its next level, which exists up to ClassLevels.Built: the loader wants one row
    // for each.
    private static (ClassDefinition Record, LadderRow Row) NextRow(RulesContext rules, Unit hero)
    {
        var record = Classes.Of(rules, hero)!;
        return (record, record.Ladder.First(row => row.Level == hero.Stats.Level + 1));
    }
}
