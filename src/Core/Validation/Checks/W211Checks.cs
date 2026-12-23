using System;
using System.Collections.Immutable;
using System.Linq;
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

    /// <summary>The property records' file.</summary>
    protected const string PropertiesFile = PropertiesKind.File;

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

    /// <summary>
    /// Every item of <paramref name="content"/> that may hold properties (a weapon, armour or shield; M1-17d-1) with its
    /// index in <see cref="ItemsFile"/>.
    /// </summary>
    protected static ImmutableArray<(int Index, ItemDefinition Item)> PropertyItems(ContentSet content)
    {
        var records = content.RecordsIn(ItemsFile);
        var items = ImmutableArray.CreateBuilder<(int, ItemDefinition)>();
        for (int i = 0; i < records.Length; i++)
        {
            if (records[i] is ItemDefinition { Category: ItemCategory.Weapon or ItemCategory.Armour or ItemCategory.Shield } item)
            {
                items.Add((i, item));
            }
        }

        return items.ToImmutable();
    }

    /// <summary>
    /// <see cref="WeaponItems"/> without the notables (the items with a <c>base</c>; M1-16e-1 lead's call 15). A notable
    /// takes its base's <c>weapon{}</c>, so the weapon-block halves (rules 1, 3, 5, 12 and 13) read these and report a base
    /// edit once, at the base; the property halves read every weapon item.
    /// </summary>
    internal static ImmutableArray<(int Index, ItemDefinition Item, WeaponDefinition Weapon, FamilyDefinition? Family)> BaseWeaponItems(ContentSet content) =>
        [.. WeaponItems(content).Where(x => x.Item.Base is null)];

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
/// items carries that verb. Fails a weapon family without <c>verb</c> (at <c>$.families[i].verb</c>) and a base item whose
/// <c>weapon.verb</c> differs from its family's (at <c>$.items[i].weapon.verb</c>). A notable takes its base's block, so
/// the item half reads <see cref="WeaponRecordCheck.BaseWeaponItems"/> and reports a base edit once (lead's call 15).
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

        foreach (var (i, item, weapon, family) in BaseWeaponItems(content))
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
/// W 21.1 rule 3, on each melee weapon item: at <c>weapon.reach</c>, <c>reach</c> above the tuning's <c>reachMax</c>,
/// or else a base reach above <see cref="BaseReachMax"/> (W 8: base reach is 1 or 2; reach 3 comes only from the Long
/// Haft property on a <c>minReach</c> 2 weapon); and, at <c>weapon.minReach</c>, <c>minReach</c> above <c>reach</c>,
/// <c>minReach</c> above 1 on a family without <c>improvised</c> (no close attack), or reach 3 or more with
/// <c>minReach</c> 1. This base half reads <see cref="WeaponRecordCheck.BaseWeaponItems"/>: a notable takes its base's
/// block, so a base edit fails once, at the base (lead's call 15). The property half (M1-16e-1 lead's call 10) reads every
/// weapon item and walks its fixed properties from the base reach with <see cref="Properties.RaiseReach"/>: the first
/// record that raised the reach above <c>reachMax</c>, or to 3 or more with <c>minReach</c> 1, fails once at
/// <c>properties.fixed[k]</c>. A record that leaves the reach as it is never fails, so a base reach that already fails is
/// reported by the base half alone.
/// </summary>
public sealed class ReachCheck : WeaponRecordCheck
{
    /// <summary>The largest base reach an item may carry (W 8): reach 3 is reached only through the Long Haft property.</summary>
    public const int BaseReachMax = 2;

    /// <summary>The check, reading the family, item and property records and the weapon tuning.</summary>
    public ReachCheck()
        : base("content.W211.Reach", ItemsFile, WeaponsFile, PropertiesFile)
    {
    }

    /// <inheritdoc />
    protected override void Check(ContentSet content, ImmutableArray<FamilyDefinition> families, Action<string, string, string> fail)
    {
        int reachMax = Tuning(content).ReachMax;
        foreach (var (i, item, weapon, family) in BaseWeaponItems(content))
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
            else if (reach > BaseReachMax)
            {
                fail(
                    ItemsFile,
                    WeaponAt(i, "reach"),
                    $"item \"{item.Id}\" has base reach {reach}, above {BaseReachMax}; reach 3 comes only from the Long Haft property (W 8).");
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
            else if (reach >= 3 && minReach == 1)
            {
                fail(ItemsFile, WeaponAt(i, "minReach"), $"item \"{item.Id}\" has reach {reach} with minReach 1 (W 21.1 rule 3).");
            }
        }

        foreach (var (i, item, weapon, _) in WeaponItems(content))
        {
            if (weapon.Reach is { } reach)
            {
                CheckProperties(content, i, item, weapon.MinReach ?? 1, reach, reachMax, fail);
            }
        }
    }

    // The property half: the first record that raised the reach past the rule fails, once.
    private static void CheckProperties(
        ContentSet content,
        int i,
        ItemDefinition item,
        int minReach,
        int reach,
        int reachMax,
        Action<string, string, string> fail)
    {
        var properties = Properties.Of(content, item);
        for (int k = 0; k < properties.Length; k++)
        {
            if (properties[k].ReachUp is not { } up)
            {
                continue;
            }

            int next = Properties.RaiseReach(minReach, reach, up);
            if (next > reach && (next > reachMax || (next >= 3 && minReach == 1)))
            {
                string why = next > reachMax ? $"above reachMax {reachMax}" : "with minReach 1";
                fail(
                    ItemsFile,
                    Item(Member(Member(ItemAt(i), "properties"), "fixed"), k),
                    $"item \"{item.Id}\": property \"{properties[k].Id}\" raises its reach to {next}, {why} (W 21.1 rule 3).");
                return;
            }

            reach = next;
        }
    }
}

/// <summary>
/// W 21.1 rule 5 (and plan call 6, W 10.2): a weapon item has <c>range</c> exactly when its family bears the
/// <c>launcher</c> tag (at <c>weapon.range</c>), and <c>thrown{}</c> exactly when its family bears the <c>thrown</c> tag
/// (at <c>weapon.thrown</c>). It reads <see cref="WeaponRecordCheck.BaseWeaponItems"/>: a notable takes its base's block,
/// so a base or family edit fails once, at the base (lead's call 15). A stored attack ability is refused by the strict
/// item and family DTOs.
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
        foreach (var (i, item, weapon, family) in BaseWeaponItems(content))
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

/// <summary>The W 21.1 lists the checks share (W 19 as amended by the M1-16a SRD check).</summary>
public static class W211Checks
{
    /// <summary>The verbs W 19 lists as adapted from the SRD 5.2.1 masteries, ordinal: each carries <c>srd</c> and <c>adapted</c>.</summary>
    public static readonly ImmutableArray<string> SrdAdaptedVerbs =
        ["verb.cleave", "verb.graze", "verb.push", "verb.topple", "verb.vex"];

    /// <summary>
    /// The verbs that may carry <c>srd</c>, ordinal: <see cref="SrdAdaptedVerbs"/> plus Nick, which is taken from the SRD
    /// unadapted. An M1 verb outside this list is original.
    /// </summary>
    public static readonly ImmutableArray<string> SrdVerbs =
        ["verb.cleave", "verb.graze", "verb.nick", "verb.push", "verb.topple", "verb.vex"];
}

/// <summary>
/// W 21.1 rule 9: a focus family, of any wave, without <c>focus{}</c> (its tradition, at <c>$.families[i].focus</c>) or
/// without <c>improvised</c> (its bash, at <c>$.families[i].improvised</c>). The loader requires <c>tradition</c> and
/// <c>hands</c> inside <c>focus{}</c>, so a missing tradition is a missing <c>focus</c>.
/// </summary>
public sealed class FocusShapeCheck : WeaponRecordCheck
{
    /// <summary>The check, reading the family records.</summary>
    public FocusShapeCheck()
        : base("content.W211.FocusShape")
    {
    }

    /// <inheritdoc />
    protected override void Check(ContentSet content, ImmutableArray<FamilyDefinition> families, Action<string, string, string> fail)
    {
        for (int i = 0; i < families.Length; i++)
        {
            var family = families[i];
            if (family.Category != ItemCategory.Focus)
            {
                continue;
            }

            if (family.Focus is null)
            {
                fail(FamiliesFile, Member(FamilyAt(i), "focus"), $"the focus family \"{family.Id}\" has no tradition (W 21.1 rule 9).");
            }

            if (family.Improvised is null)
            {
                fail(FamiliesFile, Member(FamilyAt(i), "improvised"), $"the focus family \"{family.Id}\" has no improvised bash (W 21.1 rule 9).");
            }
        }
    }
}

/// <summary>
/// W 21.1 rule 10, the copy half (M1-16e-1 lead's calls 4-6), extended to armour by AR 8.1 rule 8 and to shields
/// (M1-17d-1 lead's call 8): on each weapon, armour and shield item, each property that is always on (no <c>charge</c> test
/// tag and no window) and declares an effect kind the item's verb declares fails, at <c>$.items[i].properties.fixed[k]</c>,
/// or at <c>properties.authored</c> for a signature's authored line. The verb is <see cref="Armour.DeclaredVerb"/>: an
/// armour item's armour verb (its kinds from <c>items/averbs.json</c>, citing AR 8.1 rule 8), a shield's bash verb or a
/// weapon's verb (from <c>items/verbs.json</c>, citing W 21.1 rule 10). A signature that only tunes its own verb declares
/// no effect kind, so it passes. The bare-number half is a load refusal (the strict property record has no to-hit, damage
/// or AC key); the focus-verb half waits for <c>focusVerb</c> (M2).
/// </summary>
public sealed class PropertyCopyCheck : WeaponRecordCheck
{
    /// <summary>The check, reading the family, item, verb, property and armour verb records.</summary>
    public PropertyCopyCheck()
        : base("content.W211.PropertyCopy", ItemsFile, VerbsFile, PropertiesFile, ArmourVerbsKind.File)
    {
    }

    /// <inheritdoc />
    protected override void Check(ContentSet content, ImmutableArray<FamilyDefinition> families, Action<string, string, string> fail)
    {
        foreach (var (i, item) in PropertyItems(content))
        {
            if (Armour.DeclaredVerb(item) is not { } verbId)
            {
                continue;
            }

            bool armour = item.Category == ItemCategory.Armour;
            var kinds = armour ? content.Find<ArmourVerbDefinition>(verbId)?.EffectKinds : content.Find<VerbDefinition>(verbId)?.EffectKinds;
            if (kinds is not { } verbKinds)
            {
                continue;
            }

            string rule = armour ? "AR 8.1 rule 8" : "W 21.1 rule 10";
            var properties = Properties.Of(content, item);
            for (int k = 0; k < properties.Length; k++)
            {
                if (WeaponPropertyRules.Rule10(PropertyFacts.From(properties[k]), verbId, verbKinds, rule) is { } problem)
                {
                    string field = item.AuthoredProperty is not null && k == item.Properties.Length - 1
                        ? Member(Member(ItemAt(i), "properties"), "authored")
                        : Item(Member(Member(ItemAt(i), "properties"), "fixed"), k);
                    fail(ItemsFile, field, $"item \"{item.Id}\": {problem}");
                }
            }
        }
    }
}

/// <summary>
/// W 21.1 rule 11 (M1-16e-1 lead's call 8): a weapon, armour or shield item holding Quickdraw and a <c>type</c>-tagged
/// property fails, at <c>$.items[i].properties.fixed</c>; shields joined in M1-17d-1 (Quickdraw is shield-eligible, and
/// Spiked Boss is a <c>type</c> property). The loader accepts such an item, so this check is what catches it; the
/// set-level rule at equip time (<c>QuickdrawTypeConflict</c>) is M1-16e-3's.
/// </summary>
public sealed class QuickdrawTypeCheck : WeaponRecordCheck
{
    /// <summary>The check, reading the family, item and property records.</summary>
    public QuickdrawTypeCheck()
        : base("content.W211.QuickdrawType", ItemsFile, PropertiesFile)
    {
    }

    /// <inheritdoc />
    protected override void Check(ContentSet content, ImmutableArray<FamilyDefinition> families, Action<string, string, string> fail)
    {
        foreach (var (i, item) in PropertyItems(content))
        {
            var properties = Properties.Of(content, item);
            var facts = ImmutableArray.CreateBuilder<PropertyFacts>(properties.Length);
            foreach (var property in properties)
            {
                facts.Add(PropertyFacts.From(property));
            }

            if (WeaponPropertyRules.Rule11(facts.MoveToImmutable()) is { } problem)
            {
                fail(ItemsFile, Member(Member(ItemAt(i), "properties"), "fixed"), $"item \"{item.Id}\": {problem}");
            }
        }
    }
}

/// <summary>
/// W 21.1 rule 12: no more than the tuning's <c>altDamageTypeFamiliesMax</c> families have an item with a per-attack
/// type choice: an <c>altDamageType</c>, or a fixed property whose <c>typeChange</c> lists 2 or more damage types
/// (M1-16e-1 lead's call 11; Converted and Edge name one type, so they are not choices). Walking those items by id, the
/// first whose family goes over the cap fails, once, at its <c>weapon.altDamageType</c> when it has one, else at
/// <c>properties.fixed[k]</c> of its first choice property. The <c>altDamageType</c> half reads base items only (a notable
/// takes its base's block, so it would count the same family again and could become the failing item; lead's call 15);
/// the property half reads every weapon item.
/// </summary>
public sealed class AltTypeCapCheck : WeaponRecordCheck
{
    /// <summary>The check, reading the family, item and property records and the weapon tuning.</summary>
    public AltTypeCapCheck()
        : base("content.W211.AltTypeCap", ItemsFile, WeaponsFile, PropertiesFile)
    {
    }

    /// <inheritdoc />
    protected override void Check(ContentSet content, ImmutableArray<FamilyDefinition> families, Action<string, string, string> fail)
    {
        int max = Tuning(content).AltDamageTypeFamiliesMax;
        var counted = ImmutableArray.CreateBuilder<string>();
        var items = WeaponItems(content)
            .Select(x => (x.Index, x.Item, Field: ChoiceField(content, x.Index, x.Item, x.Weapon)))
            .Where(x => x.Field is not null)
            .OrderBy(x => x.Item.Id, StringComparer.Ordinal);
        foreach (var (i, item, field) in items)
        {
            if (counted.Contains(item.Family, StringComparer.Ordinal))
            {
                continue;
            }

            counted.Add(item.Family);
            if (counted.Count > max)
            {
                fail(
                    ItemsFile,
                    field!,
                    $"item \"{item.Id}\" makes \"{item.Family}\" family {counted.Count} with a per-attack type choice, above altDamageTypeFamiliesMax {max} (W 21.1 rule 12).");
                return;
            }
        }
    }

    // Where item i's per-attack type choice is written: a base item's `weapon.altDamageType`, else its first fixed
    // property whose type change lists 2 or more types; null for no choice.
    private static string? ChoiceField(ContentSet content, int i, ItemDefinition item, WeaponDefinition weapon)
    {
        if (item.Base is null && weapon.AltDamageType is not null)
        {
            return WeaponAt(i, "altDamageType");
        }

        var properties = Properties.Of(content, item);
        for (int k = 0; k < properties.Length; k++)
        {
            if (properties[k].TypeChange is { DamageTypes.Length: >= 2 })
            {
                return Item(Member(Member(ItemAt(i), "properties"), "fixed"), k);
            }
        }

        return null;
    }
}

/// <summary>
/// W 21.1 rule 13 (plan call 6a), strict dominance. For two families A ≠ B, each with an item, the first item of each by
/// id is compared: A fails, once, at <c>$.families[i]</c> when its verb, <c>hands</c>, <c>dice</c> and
/// <c>versatileDice</c> equal B's and its chassis features are a strict subset of B's. The features are light, finesse,
/// thrown, reach ≥ 2, point-blank, not loading, <c>minReach</c> 1 and no Strength threshold. Training is ignored ("as
/// seen by a unit trained in both"). It reads <see cref="WeaponRecordCheck.BaseWeaponItems"/>: a notable's block is its
/// base's, so the answer is the same either way (lead's call 15).
/// </summary>
public sealed class StrictDominanceCheck : WeaponRecordCheck
{
    /// <summary>The check, reading the family and item records and the weapon tuning.</summary>
    public StrictDominanceCheck()
        : base("content.W211.StrictDominance", ItemsFile, WeaponsFile)
    {
    }

    /// <inheritdoc />
    protected override void Check(ContentSet content, ImmutableArray<FamilyDefinition> families, Action<string, string, string> fail)
    {
        var tuning = Tuning(content);
        var items = BaseWeaponItems(content);
        var firsts = new WeaponDefinition?[families.Length];
        for (int i = 0; i < families.Length; i++)
        {
            ItemDefinition? first = null;
            foreach (var (_, item, weapon, _) in items)
            {
                if (string.Equals(item.Family, families[i].Id, StringComparison.Ordinal)
                    && (first is null || string.CompareOrdinal(item.Id, first.Id) < 0))
                {
                    first = item;
                    firsts[i] = weapon;
                }
            }
        }

        for (int a = 0; a < families.Length; a++)
        {
            if (firsts[a] is not { } weaponA)
            {
                continue;
            }

            int featuresA = Features(weaponA, families[a], tuning);
            for (int b = 0; b < families.Length; b++)
            {
                if (b == a || firsts[b] is not { } weaponB || !SameShape(weaponA, weaponB))
                {
                    continue;
                }

                int featuresB = Features(weaponB, families[b], tuning);
                if ((featuresA & featuresB) == featuresA && featuresA != featuresB)
                {
                    fail(
                        FamiliesFile,
                        FamilyAt(a),
                        $"the family \"{families[a].Id}\" matches \"{families[b].Id}\" in verb, hands and dice, but lacks a chassis feature it has (W 21.1 rule 13).");
                    break;
                }
            }
        }
    }

    private static bool SameShape(WeaponDefinition a, WeaponDefinition b)
    {
        if (!string.Equals(a.Verb, b.Verb, StringComparison.Ordinal) || a.Hands != b.Hands
            || a.VersatileDice != b.VersatileDice || a.Dice.Length != b.Dice.Length)
        {
            return false;
        }

        for (int k = 0; k < a.Dice.Length; k++)
        {
            if (a.Dice[k] != b.Dice[k])
            {
                return false;
            }
        }

        return true;
    }

    private static int Features(WeaponDefinition weapon, FamilyDefinition family, WeaponsTuning tuning)
    {
        int features = 0;
        features |= weapon.Light ? 1 : 0;
        features |= weapon.Finesse ? 2 : 0;
        features |= weapon.ThrownRange is not null ? 4 : 0;
        features |= weapon.Reach >= 2 ? 8 : 0;
        features |= weapon.PointBlank ? 16 : 0;
        features |= !weapon.Loading ? 32 : 0;
        features |= (weapon.MinReach ?? 1) == 1 ? 64 : 0;
        features |= family.StrengthClass is not { } strengthClass || tuning.Threshold(strengthClass) is null ? 128 : 0;
        return features;
    }
}

/// <summary>
/// W 21.1 rule 14: a top-level group tag (<see cref="FamiliesKind.TopLevelGroupTags"/>; the subtags <c>bow</c> and
/// <c>crossbow</c> are not counted) borne by fewer than 3 weapon or focus families, all waves counted. It fails at
/// <c>$.families[i].tags</c> of the first family, by id, bearing the tag, or at <c>$.families</c> when none does.
/// </summary>
public sealed class GroupTagFamiliesCheck : WeaponRecordCheck
{
    /// <summary>The fewest families a top-level group tag needs (W 21.1 rule 14).</summary>
    public const int MinFamilies = 3;

    /// <summary>The check, reading the family records.</summary>
    public GroupTagFamiliesCheck()
        : base("content.W211.GroupTagFamilies")
    {
    }

    /// <inheritdoc />
    protected override void Check(ContentSet content, ImmutableArray<FamilyDefinition> families, Action<string, string, string> fail)
    {
        foreach (string tag in FamiliesKind.TopLevelGroupTags)
        {
            int count = 0;
            int first = -1;
            for (int i = 0; i < families.Length; i++)
            {
                var family = families[i];
                if ((family.Category is ItemCategory.Weapon or ItemCategory.Focus) && HasTag(family, tag))
                {
                    count++;
                    if (first < 0 || string.CompareOrdinal(family.Id, families[first].Id) < 0)
                    {
                        first = i;
                    }
                }
            }

            if (count < MinFamilies)
            {
                fail(
                    FamiliesFile,
                    first < 0 ? "$.families" : Member(FamilyAt(first), "tags"),
                    $"the group tag \"{tag}\" is borne by {count} weapon or focus families, fewer than {MinFamilies} (W 21.1 rule 14).");
            }
        }
    }
}

/// <summary>
/// W 21.1 rule 16, on the family, verb, property and item records (items: CN 17, M1-18a): <c>srd</c> without <c>srdSource</c> (at <c>.srdSource</c>);
/// <c>adapted</c> without <c>srd</c> (at <c>.adapted</c>); a verb of <see cref="W211Checks.SrdAdaptedVerbs"/> without
/// <c>srd</c> (at <c>.srd</c>) or, carrying it, without <c>adapted</c> (at <c>.adapted</c>); and an M1 verb outside
/// <see cref="W211Checks.SrdVerbs"/> that carries <c>srd</c> (at <c>.srd</c>).
/// </summary>
public sealed class SrdSourceCheck : WeaponRecordCheck
{
    /// <summary>The check, reading the family, verb, property and item records.</summary>
    public SrdSourceCheck()
        : base("content.W211.SrdSource", VerbsFile, PropertiesFile, ItemsFile)
    {
    }

    /// <inheritdoc />
    protected override void Check(ContentSet content, ImmutableArray<FamilyDefinition> families, Action<string, string, string> fail)
    {
        for (int i = 0; i < families.Length; i++)
        {
            var family = families[i];
            Flags(FamiliesFile, FamilyAt(i), "family", family.Id, family.Srd, family.SrdSource, family.Adapted, fail);
        }

        var verbs = content.RecordsIn(VerbsFile);
        for (int i = 0; i < verbs.Length; i++)
        {
            var verb = (VerbDefinition)verbs[i];
            string at = VerbAt(i);
            Flags(VerbsFile, at, "verb", verb.Id, verb.Srd, verb.SrdSource, verb.Adapted, fail);
            if (W211Checks.SrdAdaptedVerbs.Contains(verb.Id, StringComparer.Ordinal))
            {
                if (!verb.Srd)
                {
                    fail(VerbsFile, Member(at, "srd"), $"the verb \"{verb.Id}\" is adapted from the SRD (W 19) but has no srd flag (W 21.1 rule 16).");
                }
                else if (!verb.Adapted)
                {
                    fail(VerbsFile, Member(at, "adapted"), $"the verb \"{verb.Id}\" is adapted from the SRD (W 19) but has no adapted flag (W 21.1 rule 16).");
                }
            }
            else if (verb.Srd && verb.Wave == Wave.M1 && !W211Checks.SrdVerbs.Contains(verb.Id, StringComparer.Ordinal))
            {
                fail(VerbsFile, Member(at, "srd"), $"the M1 verb \"{verb.Id}\" is original (W 19) but carries srd (W 21.1 rule 16).");
            }
        }

        var properties = content.RecordsIn(PropertiesFile);
        for (int i = 0; i < properties.Length; i++)
        {
            var property = (PropertyDefinition)properties[i];
            Flags(PropertiesFile, Item("$.properties", i), "property", property.Id, property.Srd, property.SrdSource, property.Adapted, fail);
        }

        var items = content.RecordsIn(ItemsFile);
        for (int i = 0; i < items.Length; i++)
        {
            var item = (ItemDefinition)items[i];
            Flags(ItemsFile, Item("$.items", i), "item", item.Id, item.Srd, item.SrdSource, item.Adapted, fail);
        }
    }

    private static void Flags(string file, string at, string what, string id, bool srd, string? srdSource, bool adapted, Action<string, string, string> fail)
    {
        if (srd && srdSource is null)
        {
            fail(file, Member(at, "srdSource"), $"the {what} \"{id}\" is flagged srd but has no srdSource (W 21.1 rule 16).");
        }

        if (adapted && !srd)
        {
            fail(file, Member(at, "adapted"), $"the {what} \"{id}\" is flagged adapted but not srd (W 21.1 rule 16).");
        }
    }
}
