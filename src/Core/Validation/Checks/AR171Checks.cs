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
/// The shared shape of the AR 17.1 checks on the armour records (M1-17a lead's call 18), as
/// <see cref="WeaponRecordCheck"/> is for W 21.1. Each reads <c>items/families.json</c> and the files it names, and reports
/// at the record's JSON path: a family at <c>$.families[i]</c>, an armour verb at <c>$.averbs[i]</c> (file order). The
/// rules each check leaves to the loader are load refusals; the rest load, so a check's failing fixture reaches the check.
/// </summary>
public abstract class ArmourRecordCheck : IStaticCheck
{
    /// <summary>The family records' file.</summary>
    protected const string FamiliesFile = FamiliesKind.File;

    /// <summary>The armour verb records' file.</summary>
    protected const string ArmourVerbsFile = ArmourVerbsKind.File;

    /// <summary>The armour tuning's file.</summary>
    protected const string ArmourFile = ArmourKind.File;

    /// <summary>The condition records' file.</summary>
    protected const string ConditionsFile = "conditions/conditions.json";

    /// <summary>The display strings' file.</summary>
    protected const string StringsFile = "strings/en.json";

    /// <summary>The check <paramref name="id"/>, reading the family records and <paramref name="also"/>.</summary>
    protected ArmourRecordCheck(string id, params string[] also)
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

    /// <summary>The path of armour verb record <paramref name="i"/>.</summary>
    protected static string ArmourVerbAt(int i) => Item("$.averbs", i);

    /// <summary>The armour verb records of <paramref name="content"/>, in file order (index <c>i</c> is at <c>$.averbs[i]</c>).</summary>
    protected static ImmutableArray<ArmourVerbDefinition> ArmourVerbs(ContentSet content)
    {
        var records = content.RecordsIn(ArmourVerbsFile);
        var verbs = ImmutableArray.CreateBuilder<ArmourVerbDefinition>(records.Length);
        foreach (var record in records)
        {
            verbs.Add((ArmourVerbDefinition)record);
        }

        return verbs.MoveToImmutable();
    }

    /// <summary>The loaded armour tuning, or <see cref="ArmourTuning.Default"/> when no <see cref="ArmourFile"/> is loaded.</summary>
    protected static ArmourTuning Tuning(ContentSet content) =>
        content.Find<ArmourTuning>(ArmourTuning.RecordId) ?? ArmourTuning.Default;

    /// <summary>True if <paramref name="family"/> is an armour family.</summary>
    protected static bool IsArmour(FamilyDefinition family) => family.Category == ItemCategory.Armour;

    /// <summary>True if <paramref name="family"/> is an armour or a shield family.</summary>
    protected static bool IsArmourOrShield(FamilyDefinition family) =>
        family.Category is ItemCategory.Armour or ItemCategory.Shield;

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

/// <summary>The AR 17.1 lists the checks share (AR 15.1, the M1-17a SRD check).</summary>
public static class AR171Checks
{
    /// <summary>The armour and shield families AR 15.1 takes from the SRD 5.2.1 Armor table, ordinal: each carries <c>srd</c>.</summary>
    public static readonly ImmutableArray<string> SrdArmourFamilies =
        ["family.chain_mail", "family.chain_shirt", "family.hide", "family.leather", "family.shield"];

    /// <summary>
    /// The families of <see cref="SrdArmourFamilies"/> that AR 15.1 adapts (AC banded by level, and so on), ordinal: each
    /// carries <c>adapted</c>. The shield matches the SRD and is not adapted.
    /// </summary>
    public static readonly ImmutableArray<string> AdaptedArmourFamilies =
        ["family.chain_mail", "family.chain_shirt", "family.hide", "family.leather"];
}

/// <summary>
/// AR 17.1 rule 1: an armour family without <c>verb</c> (at <c>$.families[i].verb</c>); and a later armour family, by file
/// order, whose verb an earlier armour family shares, unless the two family ids (in either order) and the verb are an
/// entry of the tuning's <c>sharedVerbAllowlist</c> (at the later family's <c>.verb</c>, once). Unarmoured and natural
/// armour are not records. The item half (an item's <c>armour.verb</c> equals its family's) is a load refusal.
/// </summary>
public sealed class ArmourOneVerbCheck : ArmourRecordCheck
{
    /// <summary>The check, reading the family records and the armour tuning.</summary>
    public ArmourOneVerbCheck()
        : base("content.AR171.OneVerb", ArmourFile)
    {
    }

    /// <inheritdoc />
    protected override void Check(ContentSet content, ImmutableArray<FamilyDefinition> families, Action<string, string, string> fail)
    {
        var allowlist = Tuning(content).SharedVerbAllowlist;
        for (int j = 0; j < families.Length; j++)
        {
            var later = families[j];
            if (!IsArmour(later))
            {
                continue;
            }

            if (later.Armour?.Verb is not { } verb)
            {
                fail(FamiliesFile, Member(FamilyAt(j), "verb"), $"the armour family \"{later.Id}\" has no verb (AR 17.1 rule 1).");
                continue;
            }

            for (int i = 0; i < j; i++)
            {
                var earlier = families[i];
                if (IsArmour(earlier) && string.Equals(earlier.Armour?.Verb, verb, StringComparison.Ordinal)
                    && !Allowed(allowlist, earlier.Id, later.Id, verb))
                {
                    fail(
                        FamiliesFile,
                        Member(FamilyAt(j), "verb"),
                        $"the armour family \"{later.Id}\" shares the verb \"{verb}\" with \"{earlier.Id}\", and no sharedVerbAllowlist entry in {ArmourFile} names the pair (AR 17.1 rule 1).");
                    break;
                }
            }
        }
    }

    private static bool Allowed(ImmutableArray<SharedVerbPair> allowlist, string a, string b, string verb)
    {
        foreach (var pair in allowlist)
        {
            if (string.Equals(pair.Verb, verb, StringComparison.Ordinal)
                && ((string.Equals(pair.FamilyA, a, StringComparison.Ordinal) && string.Equals(pair.FamilyB, b, StringComparison.Ordinal))
                    || (string.Equals(pair.FamilyA, b, StringComparison.Ordinal) && string.Equals(pair.FamilyB, a, StringComparison.Ordinal))))
            {
                return true;
            }
        }

        return false;
    }
}

/// <summary>
/// AR 17.1 rule 2: an armour verb of wave ≤ <see cref="Waves.Build"/> whose <c>conditionsUsed</c> names a condition
/// neither in <c>conditions/conditions.json</c> nor among the core definitions (at <c>$.averbs[i].conditionsUsed[k]</c>).
/// This mirrors <see cref="VerbWaveCheck"/>'s condition half: conditions carry no wave, and <c>content/</c> holds only
/// Build-wave conditions, so "loaded" stands for "of the verb's wave or earlier".
/// </summary>
public sealed class ArmourVerbWaveCheck : ArmourRecordCheck
{
    /// <summary>The check, reading the family, armour verb and condition records.</summary>
    public ArmourVerbWaveCheck()
        : base("content.AR171.VerbWave", ArmourVerbsFile, ConditionsFile)
    {
    }

    /// <inheritdoc />
    protected override void Check(ContentSet content, ImmutableArray<FamilyDefinition> families, Action<string, string, string> fail)
    {
        var verbs = ArmourVerbs(content);
        for (int i = 0; i < verbs.Length; i++)
        {
            var verb = verbs[i];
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
                        ArmourVerbsFile,
                        Item(Member(ArmourVerbAt(i), "conditionsUsed"), k),
                        $"the {verb.Wave} armour verb \"{verb.Id}\" names \"{condition}\", which is not a loaded or core condition (AR 17.1 rule 2).");
                }
            }
        }
    }
}

/// <summary>
/// AR 17.1 rule 12: an armour verb with no <c>validation.verbDefencePermille</c> price in the armour tuning (at
/// <c>$.averbs[i]</c>). The loader refuses a price that names no armour verb.
/// </summary>
public sealed class ArmourVerbPriceCheck : ArmourRecordCheck
{
    /// <summary>The check, reading the family and armour verb records and the armour tuning.</summary>
    public ArmourVerbPriceCheck()
        : base("content.AR171.VerbPrice", ArmourVerbsFile, ArmourFile)
    {
    }

    /// <inheritdoc />
    protected override void Check(ContentSet content, ImmutableArray<FamilyDefinition> families, Action<string, string, string> fail)
    {
        var prices = Tuning(content).VerbDefencePermille;
        var verbs = ArmourVerbs(content);
        for (int i = 0; i < verbs.Length; i++)
        {
            string id = verbs[i].Id;
            if (!prices.Any(r => string.Equals(r.Verb, id, StringComparison.Ordinal)))
            {
                fail(
                    ArmourVerbsFile,
                    ArmourVerbAt(i),
                    $"the armour verb \"{id}\" has no price in {ArmourFile} validation.verbDefencePermille (AR 17.1 rule 12).");
            }
        }
    }
}

/// <summary>
/// AR 17.1 rule 13, for its M1 sources: an armour verb whose display name (<c>&lt;id&gt;.name</c>) equals, ignoring case,
/// the display name of a condition (<c>cond.*</c>), a universal action (<c>ability.*</c>), a weapon verb (<c>verb.*</c>) or
/// a property (<c>prop.*</c>) (at <c>$.averbs[i]</c>). Affixes, behaviour profiles and awareness states are named
/// deferrals (M1-22, M1-23, M1-35); the armour and shield <c>prop.*</c> names join with their records in M1-17d.
/// </summary>
public sealed class ArmourVerbNameCheck : ArmourRecordCheck
{
    /// <summary>The check, reading the family and armour verb records and the display strings.</summary>
    public ArmourVerbNameCheck()
        : base("content.AR171.VerbName", ArmourVerbsFile, StringsFile)
    {
    }

    /// <summary>The key prefixes of the names rule 13 compares in M1: conditions, universal actions, weapon verbs and properties.</summary>
    private static readonly ImmutableArray<string> Sources = ["ability.", "cond.", "prop.", "verb."];

    /// <inheritdoc />
    protected override void Check(ContentSet content, ImmutableArray<FamilyDefinition> families, Action<string, string, string> fail)
    {
        var others = content.All<StringEntry>()
            .Where(e => e.Field == StringField.Name && e.Key.EndsWith(".name", StringComparison.Ordinal) && Sources.Any(p => e.Key.StartsWith(p, StringComparison.Ordinal)))
            .ToImmutableArray();
        var verbs = ArmourVerbs(content);
        for (int i = 0; i < verbs.Length; i++)
        {
            string id = verbs[i].Id;
            if (content.Find<StringEntry>(id + ".name") is not { } name)
            {
                continue;
            }

            foreach (var other in others)
            {
                if (string.Equals(other.Text, name.Text, StringComparison.OrdinalIgnoreCase))
                {
                    fail(
                        ArmourVerbsFile,
                        ArmourVerbAt(i),
                        $"the armour verb \"{id}\" is named \"{name.Text}\", as \"{other.Key}\" is (AR 17.1 rule 13).");
                    break;
                }
            }
        }
    }
}

/// <summary>
/// AR 17.1 rule 18, its second half (an adapted record lacks <c>adapted</c>), on the armour and shield families against
/// the AR 15.1 lists: a family of <see cref="AR171Checks.SrdArmourFamilies"/> without <c>srd</c> (at <c>.srd</c>); one of
/// <see cref="AR171Checks.AdaptedArmourFamilies"/> without <c>adapted</c> (at <c>.adapted</c>); an armour or shield family
/// outside that list with <c>adapted</c> (at <c>.adapted</c>); and one outside <see cref="AR171Checks.SrdArmourFamilies"/>
/// with <c>srd</c> (at <c>.srd</c>). <c>content.W211.SrdSource</c> already fails srd without srdSource and adapted without
/// srd on every family.
/// </summary>
public sealed class ArmourSrdCheck : ArmourRecordCheck
{
    /// <summary>The check, reading the family records.</summary>
    public ArmourSrdCheck()
        : base("content.AR171.SrdAdapted")
    {
    }

    /// <inheritdoc />
    protected override void Check(ContentSet content, ImmutableArray<FamilyDefinition> families, Action<string, string, string> fail)
    {
        for (int i = 0; i < families.Length; i++)
        {
            var family = families[i];
            if (!IsArmourOrShield(family))
            {
                continue;
            }

            bool srdListed = AR171Checks.SrdArmourFamilies.Contains(family.Id, StringComparer.Ordinal);
            bool adaptedListed = AR171Checks.AdaptedArmourFamilies.Contains(family.Id, StringComparer.Ordinal);
            if (adaptedListed && !family.Adapted)
            {
                fail(FamiliesFile, Member(FamilyAt(i), "adapted"), $"the family \"{family.Id}\" is adapted from the SRD (AR 15.1) but has no adapted flag (AR 17.1 rule 18).");
            }
            else if (!adaptedListed && family.Adapted)
            {
                fail(FamiliesFile, Member(FamilyAt(i), "adapted"), $"the family \"{family.Id}\" is not adapted from the SRD (AR 15.1) but carries adapted (AR 17.1 rule 18).");
            }

            if (srdListed && !family.Srd)
            {
                fail(FamiliesFile, Member(FamilyAt(i), "srd"), $"the family \"{family.Id}\" is taken from the SRD (AR 15.1) but has no srd flag (AR 17.1 rule 18).");
            }
            else if (!srdListed && family.Srd)
            {
                fail(FamiliesFile, Member(FamilyAt(i), "srd"), $"the family \"{family.Id}\" is not in the AR 15.1 SRD list but carries srd (AR 17.1 rule 18).");
            }
        }
    }
}
