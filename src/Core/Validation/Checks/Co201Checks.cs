using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Conditions;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;
using static Dungeon.Core.Content.ContentJson;

namespace Dungeon.Core.Validation.Checks;

/// <summary>
/// The shared shape of the CO 20.1 checks on the condition records (M1-13a plan call 14). They run on the production
/// <c>content/</c> only: the test fixtures, which exercise the M2 duration models and relations on purpose, are loaded
/// through the loader but never through the static checks (CO 18.1). Each reads <c>conditions/conditions.json</c> and
/// reports at the record's path; <c>M1WaveLimits</c> and <c>SaveEndsNotAutoFailed</c> also read the ability duration
/// overrides in <c>abilities/abilities.json</c> and report at the override's path.
/// </summary>
public abstract class ConditionRecordCheck : IStaticCheck
{
    /// <summary>The condition records' file.</summary>
    protected const string File = "conditions/conditions.json";

    /// <summary>The ability records' file, whose <c>effects</c> object form may override a condition's duration.</summary>
    protected const string AbilitiesFile = "abilities/abilities.json";

    /// <summary>The check <paramref name="id"/>, reading the condition records and <paramref name="also"/>.</summary>
    protected ConditionRecordCheck(string id, params string[] also)
    {
        Id = new CheckId(id);
        Reads = [File, .. also];
    }

    /// <inheritdoc />
    public CheckId Id { get; }

    /// <inheritdoc />
    public ImmutableArray<string> Reads { get; }

    /// <inheritdoc />
    public ImmutableArray<CheckFailure> Run(ContentSet content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var failures = ImmutableArray.CreateBuilder<CheckFailure>();
        var records = content.RecordsIn(File);
        var conditions = ImmutableArray.CreateBuilder<ConditionDefinition>(records.Length);
        foreach (var record in records)
        {
            conditions.Add((ConditionDefinition)record);
        }

        Check(content, conditions.MoveToImmutable(), (file, field, problem) => failures.Add(new CheckFailure(Id, file, field, problem)));
        return failures.ToImmutable();
    }

    /// <summary>
    /// Checks <paramref name="records"/> (in file order, so index <c>i</c> is at <c>$.conditions[i]</c>), calling
    /// <paramref name="fail"/> with the file, the field and the problem.
    /// </summary>
    protected abstract void Check(ContentSet content, ImmutableArray<ConditionDefinition> records, Action<string, string, string> fail);

    /// <summary>The path of record <paramref name="i"/>.</summary>
    protected static string At(int i) => Item("$.conditions", i);

    /// <summary>
    /// Every duration term of <paramref name="d"/> with its path: the in-combat list, the out-of-combat list, a
    /// <c>charges</c> fallback, and the duration overrides of its <c>onApply</c> and <c>onEnd</c> relations.
    /// </summary>
    protected static IEnumerable<(DurationTerm Term, string Path)> AllTerms(ConditionDefinition d, string at)
    {
        foreach (var t in Listed(d.Duration, Member(at, "duration")))
        {
            yield return t;
        }

        foreach (var t in Listed(d.OutOfCombat, Member(at, "outOfCombat")))
        {
            yield return t;
        }

        for (int k = 0; k < d.Relations.Length; k++)
        {
            var duration = d.Relations[k] switch
            {
                Relation.OnApply a => a.Duration,
                Relation.OnEnd e => e.Duration,
                _ => null,
            };
            if (duration is { } terms)
            {
                foreach (var t in Listed(terms, Member(Item(Member(at, "relations"), k), "duration")))
                {
                    yield return t;
                }
            }
        }
    }

    /// <summary>
    /// Every application-level duration override in <paramref name="content"/>'s ability records (CO 17.1; final-review
    /// finding C1): each term of an <c>effects</c> object entry's <c>duration</c>, with its path in
    /// <see cref="AbilitiesFile"/> and the condition record it names (null when the id names no condition record or core
    /// state, which the rules context refuses).
    /// </summary>
    protected static IEnumerable<(ConditionDefinition? Record, DurationTerm Term, string Path)> AbilityTerms(
        ContentSet content, ImmutableArray<ConditionDefinition> records)
    {
        var abilities = content.RecordsIn(AbilitiesFile);
        for (int i = 0; i < abilities.Length; i++)
        {
            if (abilities[i] is not AbilityDefinition ability)
            {
                continue;
            }

            for (int j = 0; j < ability.Effects.Length; j++)
            {
                var effect = ability.Effects[j];
                if (effect.Duration is not { } terms)
                {
                    continue;
                }

                var record = Named(records, effect.Id);
                string list = Member(Item(Member(Item("$.abilities", i), "effects"), j), "duration");
                foreach (var (term, path) in Listed(terms, list))
                {
                    yield return (record, term, path);
                }
            }
        }
    }

    /// <summary>The condition record or core state with id <paramref name="id"/>, or null.</summary>
    protected static ConditionDefinition? Named(ImmutableArray<ConditionDefinition> records, string id)
    {
        foreach (var r in records)
        {
            if (string.Equals(r.Id, id, StringComparison.Ordinal))
            {
                return r;
            }
        }

        foreach (var r in Conditions.Conditions.CoreDefinitions)
        {
            if (string.Equals(r.Id, id, StringComparison.Ordinal))
            {
                return r;
            }
        }

        return null;
    }

    private static IEnumerable<(DurationTerm Term, string Path)> Listed(ImmutableArray<DurationTerm> terms, string list)
    {
        for (int k = 0; k < terms.Length; k++)
        {
            string path = Member(Item(list, k), terms[k].Tag);
            yield return (terms[k], path);
            if (terms[k] is DurationTerm.Charges c)
            {
                yield return (c.Fallback, Member(Member(path, "fallback"), c.Fallback.Tag));
            }
        }
    }
}

/// <summary>
/// <c>content.CO201.StagedOnlyCalcifying</c> (CO 20.1, 6.5): "a staged duration appears on any condition but
/// Calcifying". A <c>staged</c> term anywhere on a record (its lists, a fallback or a relation's override) fails unless
/// the record is <c>cond.calcifying</c>.
/// </summary>
public sealed class StagedOnlyCalcifyingCheck : ConditionRecordCheck
{
    /// <summary>The one condition a staged duration may appear on.</summary>
    public const string CalcifyingId = "cond.calcifying";

    /// <summary>The check.</summary>
    public StagedOnlyCalcifyingCheck()
        : base("content.CO201.StagedOnlyCalcifying")
    {
    }

    /// <inheritdoc />
    protected override void Check(ContentSet content, ImmutableArray<ConditionDefinition> records, Action<string, string, string> fail)
    {
        for (int i = 0; i < records.Length; i++)
        {
            if (string.Equals(records[i].Id, CalcifyingId, StringComparison.Ordinal))
            {
                continue;
            }

            foreach (var (term, path) in AllTerms(records[i], At(i)))
            {
                if (term is DurationTerm.Staged)
                {
                    fail(File, path, $"\"{records[i].Id}\" has a staged duration; only {CalcifyingId} may (CO 6.5, 20.1).");
                }
            }
        }
    }
}

/// <summary>
/// <c>content.CO201.SaveEndsNotAutoFailed</c> (CO 20.1): "a save-ends save is one the condition auto-fails". A
/// <c>saveEnds</c> or <c>staged</c> repeat save fails when the record, or a record it <c>implies</c>, sets the flag
/// <c>autoFail.&lt;save&gt;</c> for that save: the save could never succeed. An ability's duration override
/// (<c>abilities/abilities.json</c>, the <c>effects</c> object form) is read the same way, against the condition it names
/// (CO 17.1: an application-level override is validated like the record).
/// </summary>
public sealed class SaveEndsNotAutoFailedCheck : ConditionRecordCheck
{
    /// <summary>The check.</summary>
    public SaveEndsNotAutoFailedCheck()
        : base("content.CO201.SaveEndsNotAutoFailed", AbilitiesFile)
    {
    }

    /// <inheritdoc />
    protected override void Check(ContentSet content, ImmutableArray<ConditionDefinition> records, Action<string, string, string> fail)
    {
        for (int i = 0; i < records.Length; i++)
        {
            foreach (var (term, path) in AllTerms(records[i], At(i)))
            {
                Save? save = term switch
                {
                    DurationTerm.SaveEnds e => e.Save,
                    DurationTerm.Staged g => g.Save,
                    _ => null,
                };
                if (save is { } which && AutoFails(records, records[i], Conditions.Conditions.AutoFailPrefix + StatIds.Number(which)))
                {
                    fail(File, Member(path, "save"), $"\"{records[i].Id}\" repeats a {StatIds.Number(which)} save it automatically fails (CO 20.1).");
                }
            }
        }

        foreach (var (record, term, path) in AbilityTerms(content, records))
        {
            Save? save = term switch
            {
                DurationTerm.SaveEnds e => e.Save,
                DurationTerm.Staged g => g.Save,
                _ => null,
            };
            if (record is not null && save is { } which && AutoFails(records, record, Conditions.Conditions.AutoFailPrefix + StatIds.Number(which)))
            {
                fail(AbilitiesFile, Member(path, "save"), $"An ability's override of \"{record.Id}\" repeats a {StatIds.Number(which)} save the condition automatically fails (CO 17.1, 20.1).");
            }
        }
    }

    // True when `d` or a record it implies (one level, as implies acts) sets the unit flag `flag`.
    private static bool AutoFails(ImmutableArray<ConditionDefinition> records, ConditionDefinition d, string flag)
    {
        if (Sets(d, flag))
        {
            return true;
        }

        foreach (string implied in d.Implies)
        {
            foreach (var r in records)
            {
                if (string.Equals(r.Id, implied, StringComparison.Ordinal) && Sets(r, flag))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool Sets(ConditionDefinition d, string flag)
    {
        foreach (var m in d.Modifiers)
        {
            if (m.Op == ModifierOp.Flag && string.Equals(m.FlagName, flag, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}

/// <summary>
/// <c>content.CO201.InFightEnd</c> (CO 8, 20.1): "a harmful condition longer than 1 turn has no in-fight end besides
/// waiting, outside the two exemptions". A harmful record whose in-combat duration has no term bounding it to one turn
/// (<c>turns</c> of at most 1, or a source window) needs a cure, a <c>trigger</c> term, <c>sourceTied</c> or a repeat
/// save (<c>saveEnds</c> or <c>staged</c>). The exemptions are the <c>morale</c> and <c>lingering</c> tags. An
/// <c>onApply</c> or <c>onEnd</c> duration override is read the same way, against the record it applies. The
/// out-of-combat list is not a fight's duration.
/// </summary>
public sealed class InFightEndCheck : ConditionRecordCheck
{
    /// <summary>The check.</summary>
    public InFightEndCheck()
        : base("content.CO201.InFightEnd")
    {
    }

    /// <inheritdoc />
    protected override void Check(ContentSet content, ImmutableArray<ConditionDefinition> records, Action<string, string, string> fail)
    {
        for (int i = 0; i < records.Length; i++)
        {
            var d = records[i];
            string at = At(i);
            Need(d, d.Duration, Member(at, "duration"), fail);

            // A relation's duration override is the applied condition's duration: it is read against that record.
            for (int k = 0; k < d.Relations.Length; k++)
            {
                var (apply, duration) = d.Relations[k] switch
                {
                    Relation.OnApply a => (a.Apply, a.Duration),
                    Relation.OnEnd e => (e.Apply, e.Duration),
                    _ => (null, null),
                };
                if (apply is not null && duration is { } terms && Find(records, apply) is { } child)
                {
                    Need(child, terms, Member(Item(Member(at, "relations"), k), "duration"), fail);
                }
            }
        }
    }

    // Fails `terms`, an in-combat duration of `d`, when `d` is harmful, not exempt, and the terms neither bound it to
    // 1 turn nor give it an in-fight end.
    private static void Need(ConditionDefinition d, ImmutableArray<DurationTerm> terms, string path, Action<string, string, string> fail)
    {
        if (d.Polarity != ConditionPolarity.Harmful || d.HasTag("morale") || d.HasTag("lingering"))
        {
            return;
        }

        bool bounded = false;
        bool ends = d.Cures.Length > 0 || d.Flags.SourceTied;
        foreach (var term in terms)
        {
            bounded |= term is DurationTerm.Turns { N: <= 1 } or DurationTerm.UntilSourceTurnStart or DurationTerm.UntilSourceTurnEnd;
            ends |= term is DurationTerm.TriggerEnd or DurationTerm.SaveEnds or DurationTerm.Staged;
        }

        if (!bounded && !ends)
        {
            fail(File, path, $"\"{d.Id}\" can last more than 1 turn with no in-fight end besides waiting; give it a cure, a trigger term, sourceTied or a repeat save (CO 8, 20.1).");
        }
    }

    private static ConditionDefinition? Find(ImmutableArray<ConditionDefinition> records, string id)
    {
        foreach (var r in records)
        {
            if (string.Equals(r.Id, id, StringComparison.Ordinal))
            {
                return r;
            }
        }

        return null;
    }
}

/// <summary>
/// <c>content.CO201.ConditionBudget</c> (CO 16, 20.1): "at most 32 distinct conditions in M1 and M2 together, not
/// counting engine states", each <c>family</c> once (a record with no family is its own). The count is the condition
/// records and core Steeled, less the engine states <c>cond.incapacitated</c>, <c>cond.grappling</c>,
/// <c>cond.unyielding</c> and <c>cond.composed</c>; Surprised counts (an M1 condition in CO 18.1). The per-theme and
/// per-enemy budgets wait for M1-22.
/// </summary>
public sealed class ConditionBudgetCheck : ConditionRecordCheck
{
    /// <summary>The most distinct families (CO 16).</summary>
    public const int Limit = 32;

    /// <summary>The engine states the budget does not count, ordinal.</summary>
    public static ImmutableArray<string> EngineStates { get; } =
        [Conditions.Conditions.ComposedId, Conditions.Conditions.GrapplingId, "cond.incapacitated", Conditions.Conditions.UnyieldingId];

    /// <summary>The check.</summary>
    public ConditionBudgetCheck()
        : base("content.CO201.ConditionBudget")
    {
    }

    /// <inheritdoc />
    protected override void Check(ContentSet content, ImmutableArray<ConditionDefinition> records, Action<string, string, string> fail)
    {
        // The distinct families, kept ordinal for lookup.
        var families = new List<string>();
        void Count(ConditionDefinition d)
        {
            if (EngineStates.IndexOf(d.Id, StringComparer.Ordinal) >= 0)
            {
                return;
            }

            string family = d.Family ?? d.Id;
            int at = families.BinarySearch(family, StringComparer.Ordinal);
            if (at < 0)
            {
                families.Insert(~at, family);
            }
        }

        foreach (var d in records)
        {
            Count(d);
        }

        foreach (var d in Conditions.Conditions.CoreDefinitions)
        {
            Count(d);
        }

        if (families.Count > Limit)
        {
            fail(File, "$.conditions", $"The condition budget counts {families.Count} families, more than {Limit} (CO 16, 20.1).");
        }
    }
}

/// <summary>
/// <c>content.CO201.M1WaveLimits</c> (CO 18.1): the M1 content uses "no <c>saveEnds</c>, <c>charges</c>, <c>decay</c>
/// or <c>staged</c> duration" and no cancel, override, transform or suppress relation. A term anywhere on a record (its
/// lists, a fallback or a relation's override), a term of an ability's duration override (<c>abilities/abilities.json</c>,
/// the <c>effects</c> object form) and a relation of those kinds fail. The test fixtures use them and are exempt.
/// </summary>
public sealed class M1WaveLimitsCheck : ConditionRecordCheck
{
    /// <summary>The check.</summary>
    public M1WaveLimitsCheck()
        : base("content.CO201.M1WaveLimits", AbilitiesFile)
    {
    }

    /// <inheritdoc />
    protected override void Check(ContentSet content, ImmutableArray<ConditionDefinition> records, Action<string, string, string> fail)
    {
        for (int i = 0; i < records.Length; i++)
        {
            var d = records[i];
            foreach (var (term, path) in AllTerms(d, At(i)))
            {
                if (term is DurationTerm.SaveEnds or DurationTerm.Charges or DurationTerm.Decay or DurationTerm.Staged)
                {
                    fail(File, path, $"\"{d.Id}\" has a {term.Tag} duration, which the M1 content does not use (CO 18.1).");
                }
            }

            for (int k = 0; k < d.Relations.Length; k++)
            {
                string? kind = d.Relations[k] switch
                {
                    Relation.Cancel => "cancel",
                    Relation.Override => "override",
                    Relation.Transform => "transform",
                    Relation.Suppress => "suppress",
                    _ => null,
                };
                if (kind is not null)
                {
                    fail(File, Member(Item(Member(At(i), "relations"), k), "kind"), $"\"{d.Id}\" has a {kind} relation, which the M1 content does not use (CO 18.1).");
                }
            }
        }

        foreach (var (_, term, path) in AbilityTerms(content, records))
        {
            if (term is DurationTerm.SaveEnds or DurationTerm.Charges or DurationTerm.Decay or DurationTerm.Staged)
            {
                fail(AbilitiesFile, path, $"An ability's duration override has a {term.Tag} duration, which the M1 content does not use (CO 18.1).");
            }
        }
    }
}

/// <summary>
/// <c>content.CO201.ConditionNames</c> (M1-13a plan call 15; owner ruling 3): every condition id, the core states
/// included, has a name string <c>&lt;id&gt;.name</c> with field <c>name</c> in <c>strings/en.json</c>. A content record
/// is named at its id; a core state at the strings file.
/// </summary>
public sealed class ConditionNamesCheck : ConditionRecordCheck
{
    private const string Strings = "strings/en.json";

    /// <summary>The check.</summary>
    public ConditionNamesCheck()
        : base("content.CO201.ConditionNames", Strings, NamingFiles.NameList)
    {
    }

    /// <summary>The status of an approved name in <c>naming/name_list.json</c>.</summary>
    public const string Approved = "approved-final";

    /// <summary>The name string key of condition <paramref name="id"/>.</summary>
    public static string KeyOf(string id) => id + ".name";

    /// <inheritdoc />
    protected override void Check(ContentSet content, ImmutableArray<ConditionDefinition> records, Action<string, string, string> fail)
    {
        var approved = NamedRecords.Sorted(content.All<NameListRecord>()
            .Where(e => string.Equals(e.Status, Approved, StringComparison.Ordinal))
            .Select(e => e.Name));
        for (int i = 0; i < records.Length; i++)
        {
            if (Missing(content, approved, records[i].Id) is { } problem)
            {
                fail(File, Member(At(i), "id"), problem);
            }
        }

        foreach (var d in Conditions.Conditions.CoreDefinitions)
        {
            if (Missing(content, approved, d.Id) is { } problem)
            {
                fail(Strings, "$.strings", problem);
            }
        }
    }

    private static string? Missing(ContentSet content, ImmutableArray<string> approved, string id)
    {
        string key = KeyOf(id);
        var entry = content.Find<StringEntry>(key);
        if (entry is null)
        {
            return $"condition \"{id}\" has no name string \"{key}\" in {Strings}.";
        }

        if (entry.Field != StringField.Name)
        {
            return $"\"{key}\" is a {entry.Field} string, not a name.";
        }

        return NamedRecords.Contains(approved, entry.Text)
            ? null
            : $"\"{key}\" is \"{entry.Text}\", which is not an approved-final name in {NamingFiles.NameList}.";
    }
}
