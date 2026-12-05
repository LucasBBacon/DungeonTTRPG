using System;
using System.Collections.Immutable;
using Dungeon.Core.Conditions;
using Dungeon.Core.Content;
using Dungeon.Core.Items;
using static Dungeon.Core.Content.ContentJson;
using CoreConditions = Dungeon.Core.Conditions.Conditions;

namespace Dungeon.Core.Validation.Checks;

/// <summary>
/// The shared shape of the W 21.1 checks on the weapon records (M1-16a plan call 6). Each reads
/// <c>items/families.json</c> and the files it names, and reports at the record's JSON path: a family at
/// <c>$.families[i]</c>, an item at <c>$.items[i]</c>, a verb at <c>$.verbs[i]</c> (file order). The rules each check
/// leaves to the loader are load refusals; the rest load, so a check's failing fixture reaches the check.
/// </summary>
public abstract class WeaponRecordCheck : IStaticCheck
{
    /// <summary>The family records' file.</summary>
    protected const string FamiliesFile = FamiliesKind.File;

    /// <summary>The item records' file.</summary>
    protected const string ItemsFile = ItemsKind.File;

    /// <summary>The verb records' file.</summary>
    protected const string VerbsFile = VerbsKind.File;

    /// <summary>The weapon tuning's file.</summary>
    protected const string WeaponsFile = WeaponsKind.File;

    /// <summary>The condition records' file.</summary>
    protected const string ConditionsFile = "conditions/conditions.json";

    /// <summary>The check <paramref name="id"/>, reading the family records and <paramref name="also"/>.</summary>
    protected WeaponRecordCheck(string id, params string[] also)
    {
        Id = new CheckId(id);
        Reads = [FamiliesFile, .. also];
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
        Check(content, Families(content), (file, field, problem) => failures.Add(new CheckFailure(Id, file, field, problem)));
        return failures.ToImmutable();
    }

    /// <summary>
    /// Checks <paramref name="content"/>, whose family records are <paramref name="families"/> (in file order, so index
    /// <c>i</c> is at <c>$.families[i]</c>), calling <paramref name="fail"/> with the file, the field and the problem.
    /// </summary>
    protected abstract void Check(ContentSet content, ImmutableArray<FamilyDefinition> families, Action<string, string, string> fail);

    /// <summary>The path of family record <paramref name="i"/>.</summary>
    protected static string FamilyAt(int i) => Item("$.families", i);

    /// <summary>The path of item record <paramref name="i"/>.</summary>
    protected static string ItemAt(int i) => Item("$.items", i);

    /// <summary>The path of verb record <paramref name="i"/>.</summary>
    protected static string VerbAt(int i) => Item("$.verbs", i);

    /// <summary>The path of <paramref name="field"/> in the <c>weapon{}</c> block of item record <paramref name="i"/>.</summary>
    protected static string WeaponAt(int i, string field) => Member(Member(ItemAt(i), "weapon"), field);

    /// <summary>
    /// Every weapon item of <paramref name="content"/> with its index in <see cref="ItemsFile"/> and its family (null if
    /// the item names no family record, which the loader refuses).
    /// </summary>
    protected static ImmutableArray<(int Index, ItemDefinition Item, WeaponDefinition Weapon, FamilyDefinition? Family)> WeaponItems(ContentSet content)
    {
        var records = content.RecordsIn(ItemsFile);
        var weapons = ImmutableArray.CreateBuilder<(int, ItemDefinition, WeaponDefinition, FamilyDefinition?)>();
        for (int i = 0; i < records.Length; i++)
        {
            if (records[i] is ItemDefinition { Weapon: { } weapon } item)
            {
                weapons.Add((i, item, weapon, content.Find<FamilyDefinition>(item.Family)));
            }
        }

        return weapons.ToImmutable();
    }

    /// <summary>The loaded weapon tuning, or <see cref="WeaponsTuning.Default"/> when no <see cref="WeaponsFile"/> is loaded.</summary>
    protected static WeaponsTuning Tuning(ContentSet content) =>
        content.Find<WeaponsTuning>(WeaponsTuning.RecordId) ?? WeaponsTuning.Default;

    /// <summary>True if <paramref name="family"/> is a weapon family.</summary>
    protected static bool IsWeapon(FamilyDefinition family) => family.Category == ItemCategory.Weapon;

    /// <summary>True if <paramref name="family"/> bears <paramref name="tag"/>.</summary>
    protected static bool HasTag(FamilyDefinition family, string tag)
    {
        foreach (var t in family.Tags)
        {
            if (string.Equals(t, tag, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static ImmutableArray<FamilyDefinition> Families(ContentSet content)
    {
        var records = content.RecordsIn(FamiliesFile);
        var families = ImmutableArray.CreateBuilder<FamilyDefinition>(records.Length);
        foreach (var record in records)
        {
            families.Add((FamilyDefinition)record);
        }

        return families.MoveToImmutable();
    }
}

/// <summary>
/// W 21.1 rule 1: a weapon family, of any wave (stubs included, owner ruling 9), has exactly one verb, and each of its
/// items carries that verb. Fails a weapon family without <c>verb</c> (at <c>$.families[i].verb</c>) and an item whose
/// <c>weapon.verb</c> differs from its family's (at <c>$.items[i].weapon.verb</c>).
/// </summary>
public sealed class OneVerbCheck : WeaponRecordCheck
{
    /// <summary>The check, reading the family and item records.</summary>
    public OneVerbCheck()
        : base("content.W211.OneVerb", ItemsFile)
    {
    }

    /// <inheritdoc />
    protected override void Check(ContentSet content, ImmutableArray<FamilyDefinition> families, Action<string, string, string> fail)
    {
        for (int i = 0; i < families.Length; i++)
        {
            if (IsWeapon(families[i]) && families[i].Verb is null)
            {
                fail(FamiliesFile, Member(FamilyAt(i), "verb"), $"the weapon family \"{families[i].Id}\" has no verb (W 21.1 rule 1).");
            }
        }

        foreach (var (i, item, weapon, family) in WeaponItems(content))
        {
            if (family?.Verb is { } verb && !string.Equals(weapon.Verb, verb, StringComparison.Ordinal))
            {
                fail(
                    ItemsFile,
                    WeaponAt(i, "verb"),
                    $"item \"{item.Id}\" carries \"{weapon.Verb}\", but its family \"{family.Id}\" has the verb \"{verb}\" (W 21.1 rule 1).");
            }
        }
    }
}

/// <summary>
/// W 21.1 rule 2: a weapon family, stubs included, whose <c>wave</c> is earlier than its verb's (at
/// <c>$.families[i].verb</c>); and a verb of wave ≤ <see cref="Waves.Build"/> whose <c>conditionsUsed</c> names a
/// condition neither in <c>conditions/conditions.json</c> nor among the core definitions (at
/// <c>$.verbs[i].conditionsUsed[k]</c>). Conditions carry no wave, and <c>content/</c> holds only Build-wave conditions
/// (CO 18.1), so "loaded" stands for "of the verb's wave or earlier".
/// </summary>
public sealed class VerbWaveCheck : WeaponRecordCheck
{
    /// <summary>The check, reading the family, verb and condition records.</summary>
    public VerbWaveCheck()
        : base("content.W211.VerbWave", VerbsFile, ConditionsFile)
    {
    }

    /// <inheritdoc />
    protected override void Check(ContentSet content, ImmutableArray<FamilyDefinition> families, Action<string, string, string> fail)
    {
        for (int i = 0; i < families.Length; i++)
        {
            var family = families[i];
            if (IsWeapon(family) && family.Wave is { } wave && family.Verb is { } id
                && content.Find<VerbDefinition>(id) is { } verb && wave < verb.Wave)
            {
                fail(
                    FamiliesFile,
                    Member(FamilyAt(i), "verb"),
                    $"the {wave} family \"{family.Id}\" names the {verb.Wave} verb \"{id}\" (W 21.1 rule 2).");
            }
        }

        var verbs = content.RecordsIn(VerbsFile);
        for (int i = 0; i < verbs.Length; i++)
        {
            var verb = (VerbDefinition)verbs[i];
            if (verb.Wave > Waves.Build)
            {
                continue;
            }

            for (int k = 0; k < verb.ConditionsUsed.Length; k++)
            {
                string condition = verb.ConditionsUsed[k];
                if (content.Find<ConditionDefinition>(condition) is null && !CoreConditions.IsCoreId(condition))
                {
                    fail(
                        VerbsFile,
                        Item(Member(VerbAt(i), "conditionsUsed"), k),
                        $"the {verb.Wave} verb \"{verb.Id}\" names \"{condition}\", which is not a loaded or core condition (W 21.1 rule 2).");
                }
            }
        }
    }
}

/// <summary>
/// W 21.1 rule 3, on each melee weapon item: <c>reach</c> above the tuning's <c>reachMax</c> (at
/// <c>weapon.reach</c>); and, at <c>weapon.minReach</c>, <c>minReach</c> above <c>reach</c>, <c>minReach</c> above 1
/// on a family without <c>improvised</c> (no close attack), or reach 3 with <c>minReach</c> 1. Reach 3 made reachable by
/// a property (Long Haft) is deferred to the property engine (D-28).
/// </summary>
public sealed class ReachCheck : WeaponRecordCheck
{
    /// <summary>The check, reading the family and item records and the weapon tuning.</summary>
    public ReachCheck()
        : base("content.W211.Reach", ItemsFile, WeaponsFile)
    {
    }

    /// <inheritdoc />
    protected override void Check(ContentSet content, ImmutableArray<FamilyDefinition> families, Action<string, string, string> fail)
    {
        int reachMax = Tuning(content).ReachMax;
        foreach (var (i, item, weapon, family) in WeaponItems(content))
        {
            if (weapon.Reach is not { } reach)
            {
                continue;
            }

            int minReach = weapon.MinReach ?? 1;
            if (reach > reachMax)
            {
                fail(ItemsFile, WeaponAt(i, "reach"), $"item \"{item.Id}\" has reach {reach}, above reachMax {reachMax} (W 21.1 rule 3).");
            }

            if (minReach > reach)
            {
                fail(ItemsFile, WeaponAt(i, "minReach"), $"item \"{item.Id}\" has minReach {minReach}, above its reach {reach} (W 21.1 rule 3).");
            }
            else if (minReach > 1 && family is { Improvised: null })
            {
                fail(
                    ItemsFile,
                    WeaponAt(i, "minReach"),
                    $"item \"{item.Id}\" has minReach {minReach}, but its family \"{family.Id}\" has no improvised close attack (W 21.1 rule 3).");
            }
            else if (reach == 3 && minReach == 1)
            {
                fail(ItemsFile, WeaponAt(i, "minReach"), $"item \"{item.Id}\" has reach 3 with minReach 1 (W 21.1 rule 3).");
            }
        }
    }
}

/// <summary>
/// W 21.1 rule 5 (and plan call 6, W 10.2): a weapon item has <c>range</c> exactly when its family bears the
/// <c>launcher</c> tag (at <c>weapon.range</c>), and <c>thrown{}</c> exactly when its family bears the <c>thrown</c> tag
/// (at <c>weapon.thrown</c>). A stored attack ability is refused by the strict item and family DTOs.
/// </summary>
public sealed class LauncherRangeCheck : WeaponRecordCheck
{
    /// <summary>The check, reading the family and item records.</summary>
    public LauncherRangeCheck()
        : base("content.W211.LauncherRange", ItemsFile)
    {
    }

    /// <inheritdoc />
    protected override void Check(ContentSet content, ImmutableArray<FamilyDefinition> families, Action<string, string, string> fail)
    {
        foreach (var (i, item, weapon, family) in WeaponItems(content))
        {
            if (family is null)
            {
                continue;
            }

            bool launcher = HasTag(family, "launcher");
            if ((weapon.Range is not null) != launcher)
            {
                fail(
                    ItemsFile,
                    WeaponAt(i, "range"),
                    launcher
                        ? $"item \"{item.Id}\" has no range, but its family \"{family.Id}\" is a launcher (W 21.1 rule 5)."
                        : $"item \"{item.Id}\" has a range, but its family \"{family.Id}\" has no launcher tag (W 21.1 rule 5).");
            }

            bool thrown = HasTag(family, "thrown");
            if ((weapon.ThrownRange is not null) != thrown)
            {
                fail(
                    ItemsFile,
                    WeaponAt(i, "thrown"),
                    thrown
                        ? $"item \"{item.Id}\" has no thrown range, but its family \"{family.Id}\" has the thrown tag (W 21.1 rule 5)."
                        : $"item \"{item.Id}\" is thrown, but its family \"{family.Id}\" has no thrown tag (W 21.1 rule 5).");
            }
        }
    }
}

/// <summary>
/// W 21.1 rule 8: a built-wave weapon family (<c>wave ≤ Waves.Build</c>; stubs are exempt) without
/// <c>strengthClass</c> (at <c>$.families[i].strengthClass</c>); and, once, a family whose class has a threshold while
/// <c>naming/greyed_reasons.json</c> has no <see cref="StrainedReason"/> row (at that file's <c>$.reasons</c>). A
/// threshold or training written on a record is refused by the strict DTOs.
/// </summary>
public sealed class StrainedNamedCheck : WeaponRecordCheck
{
    /// <summary>The greyed reason that names the Strained penalty (M1-15b ruling 7: a warning, never a refusal).</summary>
    public const string StrainedReason = "StrengthThreshold";

    private const string GreyedReasonsFile = NamingFiles.GreyedReasons;

    /// <summary>The check, reading the family records, the weapon tuning and the greyed reasons.</summary>
    public StrainedNamedCheck()
        : base("content.W211.StrainedNamed", WeaponsFile, GreyedReasonsFile)
    {
    }

    /// <inheritdoc />
    protected override void Check(ContentSet content, ImmutableArray<FamilyDefinition> families, Action<string, string, string> fail)
    {
        var tuning = Tuning(content);
        string? thresholdFamily = null;
        for (int i = 0; i < families.Length; i++)
        {
            var family = families[i];
            if (!IsWeapon(family))
            {
                continue;
            }

            if (family.StrengthClass is { } strengthClass)
            {
                if (thresholdFamily is null && tuning.Threshold(strengthClass) is not null)
                {
                    thresholdFamily = family.Id;
                }
            }
            else if (family.Wave is { } wave && wave <= Waves.Build)
            {
                fail(
                    FamiliesFile,
                    Member(FamilyAt(i), "strengthClass"),
                    $"the {wave} weapon family \"{family.Id}\" has no strengthClass (W 21.1 rule 8).");
            }
        }

        if (thresholdFamily is not null && !HasReason(content, StrainedReason))
        {
            fail(
                GreyedReasonsFile,
                "$.reasons",
                $"the family \"{thresholdFamily}\" has a Strength threshold, but there is no \"{StrainedReason}\" greyed reason naming the Strained penalty (W 21.1 rule 8).");
        }
    }

    private static bool HasReason(ContentSet content, string id)
    {
        foreach (var reason in content.RecordsIn(GreyedReasonsFile))
        {
            if (string.Equals(reason.Id, id, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}

/// <summary>
/// W 21.1 rule 15 (items design 19.1 rule 11): a weapon family, of any wave (stubs included, owner ruling 9), without
/// <c>improvised</c> (at <c>$.families[i].improvised</c>).
/// </summary>
public sealed class ImprovisedCheck : WeaponRecordCheck
{
    /// <summary>The check, reading the family records.</summary>
    public ImprovisedCheck()
        : base("content.W211.Improvised")
    {
    }

    /// <inheritdoc />
    protected override void Check(ContentSet content, ImmutableArray<FamilyDefinition> families, Action<string, string, string> fail)
    {
        for (int i = 0; i < families.Length; i++)
        {
            if (IsWeapon(families[i]) && families[i].Improvised is null)
            {
                fail(FamiliesFile, Member(FamilyAt(i), "improvised"), $"the weapon family \"{families[i].Id}\" has no improvised attack (W 21.1 rule 15).");
            }
        }
    }
}
