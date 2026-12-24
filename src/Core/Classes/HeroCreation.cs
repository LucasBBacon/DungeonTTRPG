using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;

namespace Dungeon.Core.ClassModel;

/// <summary>
/// The player's choices at creation (VG 7.14): the class, how its array is arranged, the trained skills in any order, and the
/// stance. No save or digest holds it; the replay header will (its forms: M1-27; the header: M1-33).
/// </summary>
public sealed record HeroInputs(string ClassId, Abilities Array, ImmutableArray<Skill> Skills, string StanceId);

/// <summary>Why an input is refused, in the order <see cref="HeroCreation.Problems"/> reports them.</summary>
public enum CreationProblemKind
{
    /// <summary>The class id names no class record.</summary>
    UnknownClass,

    /// <summary>The array is not an arrangement of the class's suggested array.</summary>
    ArrayNotTheSpread,

    /// <summary>A picked value is not a skill.</summary>
    SkillUndefined,

    /// <summary>The number of picks is not the number of skills the class trains.</summary>
    SkillCount,

    /// <summary>A picked skill is not on the class's list.</summary>
    SkillNotOffered,

    /// <summary>A skill is picked more than once.</summary>
    SkillRepeated,

    /// <summary>The stance id names no stance record.</summary>
    UnknownStance,

    /// <summary>The stance is not one of the class's.</summary>
    StanceNotOffered,
}

/// <summary>
/// One reason an input is refused. <paramref name="Field"/> is the input it is about: <c>classId</c>, <c>array</c>,
/// <c>skills</c> or <c>stanceId</c>.
/// </summary>
public sealed record CreationProblem(CreationProblemKind Kind, string Field, string Text);

/// <summary>
/// One level of a class as creation shows it (CL 7.4): the features that arrive, in record order, then the level's choice, its
/// options and the recommended one. At level 1 the options are the class's stances.
/// </summary>
public sealed record LadderLine(
    int Level, ImmutableArray<string> Features, LadderChoice Choice, ImmutableArray<string> Options, string? Recommended);

/// <summary>
/// Hero creation (M1-19b; CL 7.4, VG 7.1, 7.14): a pure builder with no command, event or draw. It gives the unit alone; the
/// kit, the coin and the supply come with the run start (<see cref="RunStart"/>).
/// </summary>
public static class HeroCreation
{
    private const int CreationLevel = 1;

    /// <summary>
    /// The class's recommended inputs: its suggested array and its creation picks. Throws <see cref="ArgumentException"/>
    /// when <paramref name="classId"/> names no class record.
    /// </summary>
    public static HeroInputs Defaults(RulesContext rules, string classId)
    {
        var held = Find(rules, classId);
        return new HeroInputs(held.Id, held.SuggestedArray, held.CreationPicks.Skills, held.CreationPicks.Stance);
    }

    /// <summary>
    /// Every reason <paramref name="inputs"/> are refused, in the order of <see cref="CreationProblemKind"/>; empty when they
    /// are legal. An unknown class is reported alone, since the other checks read its record. A null id or an uninitialised
    /// skill list is the caller's mistake, not the player's, and throws <see cref="ArgumentException"/>.
    /// </summary>
    public static ImmutableArray<CreationProblem> Problems(RulesContext rules, HeroInputs inputs)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(inputs);
        if (inputs.ClassId is null || inputs.StanceId is null || inputs.Skills.IsDefault)
        {
            throw new ArgumentException("The inputs lack a class id, a stance id or a skill list.", nameof(inputs));
        }

        if (rules.FindClass(inputs.ClassId) is not { } held)
        {
            return [new(CreationProblemKind.UnknownClass, "classId", UnknownClassText(inputs.ClassId))];
        }

        var problems = ImmutableArray.CreateBuilder<CreationProblem>();
        AddArrayProblem(problems, held, inputs.Array);
        AddSkillProblems(problems, held, inputs.Skills);
        AddStanceProblem(problems, rules, held, inputs.StanceId);
        return problems.ToImmutable();
    }

    /// <summary>
    /// The level-1 party unit that <paramref name="inputs"/> describe, at <paramref name="at"/> and at full HP, with its
    /// class's chassis and level-1 grants. Throws <see cref="ArgumentException"/> with the text of every one of
    /// <see cref="Problems"/> when there are any.
    /// </summary>
    public static Unit Build(RulesContext rules, HeroInputs inputs, UnitId id, GridPos at)
    {
        var problems = Problems(rules, inputs);
        if (!problems.IsEmpty)
        {
            throw new ArgumentException(
                "The hero cannot be created: " + string.Join(" ", problems.Select(p => p.Text)), nameof(inputs));
        }

        var held = Find(rules, inputs.ClassId);
        var stats = new UnitStats(
            CreationLevel, inputs.Array, held.MainAbility, held.TrainedSave, [.. inputs.Skills.Order()], held.HpTier, TableHp: 0);
        var unit = new Unit(id, new GridPos(0, 0), Faction.Party, [], stats, Hp: 1)
        {
            Abilities = Classes.GrantsThrough(held, CreationLevel),
            Class = new UnitClass(held.Id, [inputs.StanceId]),
        };

        // The maximum HP is a query on a state, so the unit stands alone on a one-square map while it is read.
        var alone = GameState.Create(GridMap.Parse("."), [unit], 0);
        return unit with { Hp = checked((int)HitPoints.Max(rules, alone, id)), Pos = at };
    }

    /// <summary>
    /// What the class gives at each built level, in level order. Throws <see cref="ArgumentException"/> when
    /// <paramref name="classId"/> names no class record.
    /// </summary>
    public static ImmutableArray<LadderLine> Ladder(RulesContext rules, string classId)
    {
        var held = Find(rules, classId);
        return [.. held.Ladder.Select(row => Line(held, row))];
    }

    /// <summary>
    /// Every distinct arrangement of the class's suggested array, ascending by the scores in ability order: 360 for a spread
    /// with one value twice. An input's array is legal exactly when it is one of these.
    /// </summary>
    public static ImmutableArray<Abilities> Arrangements(ClassDefinition held)
    {
        ArgumentNullException.ThrowIfNull(held);
        int[] scores = [.. Scores(held.SuggestedArray).Order()];
        var arrangements = ImmutableArray.CreateBuilder<Abilities>();
        do
        {
            arrangements.Add(new Abilities(scores[0], scores[1], scores[2], scores[3], scores[4], scores[5]));
        }
        while (NextPermutation(scores));

        return arrangements.ToImmutable();
    }

    // Reorders the scores into the next permutation in ascending order, equal scores alike; false after the last one.
    private static bool NextPermutation(int[] scores)
    {
        int pivot = scores.Length - 2;
        while (pivot >= 0 && scores[pivot] >= scores[pivot + 1])
        {
            pivot--;
        }

        if (pivot < 0)
        {
            return false;
        }

        int larger = scores.Length - 1;
        while (scores[larger] <= scores[pivot])
        {
            larger--;
        }

        (scores[pivot], scores[larger]) = (scores[larger], scores[pivot]);
        Array.Reverse(scores, pivot + 1, scores.Length - pivot - 1);
        return true;
    }

    // The creation row lists no options of its own: its choice is the stance, which the class record holds.
    private static LadderLine Line(ClassDefinition held, LadderRow row)
    {
        ImmutableArray<string> features = [.. held.Features.Where(f => f.Level == row.Level).Select(f => f.Id)];
        return row.Choice == LadderChoice.CreationPicks
            ? new(row.Level, features, row.Choice, held.Stances, held.CreationPicks.Stance)
            : new(row.Level, features, row.Choice, row.Options, row.Recommended);
    }

    private static void AddArrayProblem(
        ImmutableArray<CreationProblem>.Builder problems, ClassDefinition held, Abilities array)
    {
        if (!Scores(array).Order().SequenceEqual(Scores(held.SuggestedArray).Order()))
        {
            problems.Add(new(
                CreationProblemKind.ArrayNotTheSpread,
                "array",
                $"The array ({ScoresText(array)}) is not an arrangement of the class's ({ScoresText(held.SuggestedArray)})."));
        }
    }

    private static void AddSkillProblems(
        ImmutableArray<CreationProblem>.Builder problems, ClassDefinition held, ImmutableArray<Skill> skills)
    {
        void Add(CreationProblemKind kind, string text) => problems.Add(new(kind, "skills", text));

        foreach (var skill in skills.Where(s => !Enum.IsDefined(s)))
        {
            Add(CreationProblemKind.SkillUndefined, $"{Text((int)skill)} is not a skill.");
        }

        if (skills.Length != held.SkillCount)
        {
            Add(CreationProblemKind.SkillCount, $"Skills picked: {Text(skills.Length)}; the class trains {Text(held.SkillCount)}.");
        }

        foreach (var skill in skills.Where(s => Enum.IsDefined(s) && !held.SkillList.Contains(s)))
        {
            Add(CreationProblemKind.SkillNotOffered, $"{skill} is not one of the class's skills.");
        }

        // One problem for each pick that an earlier pick already made.
        for (int i = 0; i < skills.Length; i++)
        {
            if (skills.IndexOf(skills[i]) < i)
            {
                Add(CreationProblemKind.SkillRepeated, $"{skills[i]} is picked more than once.");
            }
        }
    }

    private static void AddStanceProblem(
        ImmutableArray<CreationProblem>.Builder problems, RulesContext rules, ClassDefinition held, string stanceId)
    {
        if (rules.FindStance(stanceId) is null)
        {
            problems.Add(new(CreationProblemKind.UnknownStance, "stanceId", $"\"{stanceId}\" names no stance record."));
        }
        else if (!held.Stances.Contains(stanceId, StringComparer.Ordinal))
        {
            problems.Add(new(
                CreationProblemKind.StanceNotOffered, "stanceId", $"\"{stanceId}\" is not one of the class's stances."));
        }
    }

    // The class an argument names. In Classes.Of the id is state, so there an unknown one is an InvalidOperationException.
    private static ClassDefinition Find(RulesContext rules, string classId)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(classId);
        return rules.FindClass(classId) ?? throw new ArgumentException(UnknownClassText(classId), nameof(classId));
    }

    private static string UnknownClassText(string classId) => $"\"{classId}\" names no class record.";

    private static ImmutableArray<int> Scores(Abilities array) => [.. Enum.GetValues<Ability>().Select(a => array[a])];

    // In ability order: "+3, -1, +2, 0, +1, +1".
    internal static string ScoresText(Abilities array) =>
        string.Join(", ", Scores(array).Select(n => n.ToString("+0;-0;0", CultureInfo.InvariantCulture)));

    private static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);
}
