using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Content;
using Dungeon.Core.Items;
using Dungeon.Core.MonsterModel;
using static Dungeon.Core.Content.ContentJson;

namespace Dungeon.Core.Validation.Checks;

/// <summary>
/// The shared shape of the checks on the class layer's records (M1-19a): each reads the files it names and reports at the
/// record's JSON path, a class at <c>$.classes[i]</c> (file order). A broken reference is a load refusal; what these checks
/// fail still loads, so a check's failing fixture reaches the check.
/// </summary>
public abstract class ClassLayerCheck : IStaticCheck
{
    /// <summary>The check <paramref name="id"/>, reading <paramref name="files"/>.</summary>
    protected ClassLayerCheck(string id, params string[] files)
    {
        Id = new CheckId(id);
        Reads = [.. files];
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
        Check(content, (file, field, problem) => failures.Add(new CheckFailure(Id, file, field, problem)));
        return failures.ToImmutable();
    }

    /// <summary>Checks <paramref name="content"/>, calling <paramref name="fail"/> with the file, the field and the problem.</summary>
    protected abstract void Check(ContentSet content, Action<string, string, string> fail);

    /// <summary>Calls <paramref name="visit"/> with the path and the record of each class, in file order.</summary>
    private protected static void EachClass(ContentSet content, Action<string, ClassDefinition> visit)
    {
        var classes = content.RecordsIn(ClassesKind.File);
        for (int i = 0; i < classes.Length; i++)
        {
            visit(Item("$.classes", i), (ClassDefinition)classes[i]);
        }
    }

    /// <summary>
    /// The subclasses that the ladder of <paramref name="c"/> offers, in ladder order, each with its path
    /// <c>$.subclasses[i]</c>. The caller also reads the classes and the subclasses.
    /// </summary>
    private protected static IEnumerable<(string At, SubclassDefinition Subclass)> Subclasses(ContentSet content, ClassDefinition c)
    {
        var records = content.RecordsIn(SubclassesKind.File);
        return c.Ladder
            .Where(row => row.Choice == LadderChoice.Subclass)
            .SelectMany(row => row.Options)
            .Select(id => content.Find<SubclassDefinition>(id)!)
            .Select(subclass => (Item("$.subclasses", records.IndexOf(subclass)), subclass));
    }

    /// <summary>
    /// The Empower lines, in file order. None at all is a failure where an option, a feature, a stance, a talent or a
    /// subclass's feature applies one (<see cref="AppliesLine(ImmutableArray{string})"/>): the loader keeps the file optional,
    /// so a check that reads the lines would otherwise pass with nothing to look at. The caller also reads the classes, the
    /// options, the stances, the subclasses and the talents.
    /// </summary>
    private protected static ImmutableArray<ContentRecord> Lines(ContentSet content, Action<string, string, string> fail)
    {
        var lines = content.RecordsIn(EmpowerKind.File);
        if (lines.IsEmpty && Applies(content) is { } applies)
        {
            fail(EmpowerKind.File, "$.lines", $"there is no Empower line, and \"{applies}\" applies one (VG 6.6).");
        }

        return lines;
    }

    /// <summary>
    /// True if a record with the effect kinds <paramref name="kinds"/> applies an Empower line: with a Technique
    /// (<see cref="ClassEffectKinds.Empower"/>; VG 6.6, 7.13) or without one (<see cref="ClassEffectKinds.EmpowerFree"/>; VG 8.1).
    /// </summary>
    private protected static bool AppliesLine(ImmutableArray<string> kinds) =>
        kinds.Contains(ClassEffectKinds.Empower) || kinds.Contains(ClassEffectKinds.EmpowerFree);

    /// <summary>True if a rank of <paramref name="option"/>, whichever it is, applies an Empower line.</summary>
    private protected static bool AppliesLine(OptionDefinition option) => option.Ranks.Any(rank => AppliesLine(rank.EffectKinds));

    // The id of the first option, feature, stance, talent or subclass's feature that applies an Empower line, or null.
    private static string? Applies(ContentSet content) =>
        content.All<OptionDefinition>().FirstOrDefault(AppliesLine)?.Id
        ?? content.All<ClassDefinition>().SelectMany(c => c.Features).FirstOrDefault(f => AppliesLine(f.EffectKinds))?.Id
        ?? content.All<StanceDefinition>().FirstOrDefault(stance => AppliesLine(stance.EffectKinds))?.Id
        ?? content.All<TalentDefinition>().FirstOrDefault(talent => AppliesLine(talent.EffectKinds))?.Id
        ?? content.All<SubclassDefinition>().SelectMany(s => s.Features).FirstOrDefault(f => AppliesLine(f.EffectKinds))?.Id;

    /// <summary>The first built level from <paramref name="from"/> on at which <paramref name="pool"/> holds 0, or null.</summary>
    private protected static int? EmptyLevel(PoolRecord pool, int from)
    {
        for (int level = from; level <= ClassLevels.Built; level++)
        {
            if (pool.MaxAt(level) == 0)
            {
                return level;
            }
        }

        return null;
    }

    /// <summary>The digits of <paramref name="value"/>, the same in every culture.</summary>
    private protected static string Text(long value) => value.ToString(CultureInfo.InvariantCulture);
}

/// <summary>
/// <c>content.DH21.MissingRestDefensiveTool</c> (DH 12.1, 21.2): a class has exactly one feature tagged
/// <c>restDefensiveTool</c>. The class has it from level 1; it spends a pool that refills at a rest and is never empty at a
/// built level; it names <c>heal.recovery</c> with the subject <c>self</c>, whatever else it does; and the <c>heal</c> of its
/// linked ability is at most <see cref="PatchUpLimit"/> for <see cref="PatchUp"/> and <see cref="Limit"/> for any other
/// feature. DH 21.2's other way to be a rest tool, a kind of the approved defensive list, comes with the first class that uses it.
/// </summary>
public sealed class MissingRestDefensiveToolCheck : ClassLayerCheck
{
    /// <summary>The one feature that may heal up to <see cref="PatchUpLimit"/>, whichever ability it links.</summary>
    public const string PatchUp = "feature.vanguard.patch_up";

    /// <summary>The most permille of Recovery that <see cref="PatchUp"/> heals.</summary>
    public const int PatchUpLimit = 1000;

    /// <summary>The most permille of Recovery that any other rest tool heals.</summary>
    public const int Limit = 500;

    private const string SelfHeal = "heal.recovery";

    /// <summary>The check.</summary>
    public MissingRestDefensiveToolCheck()
        : base("content.DH21.MissingRestDefensiveTool", ClassesKind.File, PoolsKind.File, ClassJson.AbilitiesFile)
    {
    }

    /// <inheritdoc />
    protected override void Check(ContentSet content, Action<string, string, string> fail) =>
        EachClass(content, (at, c) =>
        {
            string featuresField = Member(at, "features");
            int tools = 0;
            for (int i = 0; i < c.Features.Length; i++)
            {
                if (c.Features[i].Tags.Contains(FeatureTag.RestDefensiveTool))
                {
                    tools++;
                    CheckTool(content, Item(featuresField, i), c.Features[i], fail);
                }
            }

            if (tools != 1)
            {
                fail(
                    ClassesKind.File,
                    featuresField,
                    $"\"{c.Id}\" has {Text(tools)} features tagged restDefensiveTool; a class has exactly one (DH 21.2).");
            }
        });

    // Each rule of the tool at the path at, on its own and at its own key.
    private static void CheckTool(ContentSet content, string at, ClassFeature tool, Action<string, string, string> fail)
    {
        void Problem(string key, string problem) =>
            fail(ClassesKind.File, Member(at, key), $"the rest tool \"{tool.Id}\" {problem} (DH 21.2).");

        if (tool.Level != 1)
        {
            Problem("level", $"arrives at level {Text(tool.Level)}; a class has it from level 1");
        }

        if (tool.Pool is null)
        {
            Problem("pool", "spends no pool");
        }
        else
        {
            var pool = content.Find<PoolRecord>(tool.Pool)!;
            if (pool.Refill != RefillTag.Rest)
            {
                Problem("pool", $"spends \"{pool.Id}\", whose refill is \"{ClassJson.Token(pool.Refill)}\" and not \"rest\"");
            }

            if (EmptyLevel(pool, tool.Level) is { } level)
            {
                Problem("pool", $"spends \"{pool.Id}\", which holds 0 at level {Text(level)}");
            }
        }

        if (!tool.EffectKinds.Contains(SelfHeal))
        {
            Problem("effectKinds", $"does not name {SelfHeal}");
        }

        if (tool.Subject != EffectSubject.Self)
        {
            Problem("subject", "is not for the unit that has it");
        }

        if (tool.Ability is null || content.Find<AbilityDefinition>(tool.Ability) is not { Heal: { } heal } ability)
        {
            Problem("ability", "links no ability with a heal block, so nothing says how much it heals");
            return;
        }

        // By the feature's id: by the ability's, any class that links Patch Up's record would have its limit.
        int limit = string.Equals(tool.Id, PatchUp, StringComparison.Ordinal) ? PatchUpLimit : Limit;
        if (heal.Permille > limit)
        {
            fail(
                ClassJson.AbilitiesFile,
                Member(Member(Item("$.abilities", content.RecordsIn(ClassJson.AbilitiesFile).IndexOf(ability)), "heal"), "permille"),
                $"\"{ability.Id}\" heals {Text(heal.Permille)} permille of Recovery; the limit for \"{tool.Id}\" is {Text(limit)} (DH 21.2).");
        }
    }
}

/// <summary>
/// <c>content.ABL145.CapOfEight</c> (AB 14.5): a class has at most <see cref="Cap"/> <see cref="PoolKind.Named"/> pools. A
/// turn allowance is a frequency limit, not a named pool, and does not count (VG 7.8).
/// </summary>
public sealed class CapOfEightCheck : ClassLayerCheck
{
    /// <summary>The most named pools a class may have.</summary>
    public const int Cap = 8;

    /// <summary>The check.</summary>
    public CapOfEightCheck()
        : base("content.ABL145.CapOfEight", ClassesKind.File, PoolsKind.File)
    {
    }

    /// <inheritdoc />
    protected override void Check(ContentSet content, Action<string, string, string> fail) =>
        EachClass(content, (at, c) =>
        {
            int named = c.Pools.Count(id => content.Find<PoolRecord>(id) is { Kind: PoolKind.Named });
            if (named > Cap)
            {
                fail(ClassesKind.File, Member(at, "pools"), $"\"{c.Id}\" has {named} named pools; the cap is {Cap} (AB 14.5).");
            }
        });
}

/// <summary>
/// <c>content.ABL145.ClassPools</c> (AB 6.2, 6.3, 14.5): a class has a pool that refills at a rest and one that refills at a
/// camp. Each pool the class lists is spent by one of its features, and holds at least 1 at every built level from that
/// feature's on; of several such features, the one with the lowest level counts. The feature is the spender, not its ability:
/// a feature may spend a pool before it links an ability. An ability that a feature or an option links costs at most what its
/// pool holds, at every built level from the link's on (<see cref="ClassLinks.Of"/>); at a level where the pool holds 0, the
/// pool is what fails.
/// </summary>
public sealed class ClassPoolsCheck : ClassLayerCheck
{
    /// <summary>The check.</summary>
    public ClassPoolsCheck()
        : base("content.ABL145.ClassPools", ClassesKind.File, PoolsKind.File, OptionsKind.File, ClassJson.AbilitiesFile)
    {
    }

    /// <inheritdoc />
    protected override void Check(ContentSet content, Action<string, string, string> fail) =>
        EachClass(content, (at, c) =>
        {
            foreach (var refill in new[] { RefillTag.Rest, RefillTag.Camp })
            {
                if (!c.Pools.Any(id => content.Find<PoolRecord>(id) is { } pool && pool.Refill == refill))
                {
                    fail(
                        ClassesKind.File,
                        Member(at, "pools"),
                        $"\"{c.Id}\" has no pool with the refill \"{ClassJson.Token(refill)}\" (AB 14.5).");
                }
            }

            for (int j = 0; j < c.Pools.Length; j++)
            {
                string id = c.Pools[j];
                string poolAt = Item(Member(at, "pools"), j);
                var spender = c.Features
                    .Where(f => string.Equals(f.Pool, id, StringComparison.Ordinal))
                    .MinBy(f => f.Level);
                if (spender is null)
                {
                    fail(ClassesKind.File, poolAt, $"no feature of \"{c.Id}\" spends \"{id}\" (AB 6.2).");
                }
                else if (EmptyLevel(content.Find<PoolRecord>(id)!, spender.Level) is { } level)
                {
                    fail(
                        ClassesKind.File,
                        poolAt,
                        $"\"{id}\" holds 0 at level {Text(level)}, where \"{spender.Id}\" spends it (AB 6.2).");
                }
            }

            foreach (var link in ClassLinks.Of(content, c))
            {
                CheckCost(content, link, fail);
            }
        });

    // One failure an ability for each class that links it, at the first level where its pool holds something and too little.
    private static void CheckCost(ContentSet content, ClassLink link, Action<string, string, string> fail)
    {
        var ability = content.Find<AbilityDefinition>(link.Ability)!;
        if (ability.Pool is not { } use)
        {
            return;
        }

        var pool = content.Find<PoolRecord>(use.PoolId)!;
        for (int level = link.Level; level <= ClassLevels.Built; level++)
        {
            int max = pool.MaxAt(level);
            if (max > 0 && use.Count > max)
            {
                int index = content.RecordsIn(ClassJson.AbilitiesFile).IndexOf(ability);
                fail(
                    ClassJson.AbilitiesFile,
                    Member(Member(Item("$.abilities", index), "pool"), "count"),
                    $"\"{ability.Id}\" costs {Text(use.Count)} of \"{pool.Id}\", which holds {Text(max)} at level {Text(level)} (AB 6.2).");
                return;
            }
        }
    }
}

/// <summary>
/// <c>content.ABL145.ClassAtWills</c> (AB 6.1, 14.5): the abilities a class grants at level 1 hold at least
/// <see cref="Least"/> at-wills, and one of them deals damage: it is a weapon attack or has damage parts. A reaction is no
/// at-will, and neither is an ability that spends a pool, whatever its kind says: an at-will is limited by its action cost
/// alone. AB 14.5 asks it of every unit; M1-22 decides the monsters' half, with their records.
/// </summary>
public sealed class ClassAtWillsCheck : ClassLayerCheck
{
    /// <summary>The fewest at-will abilities a class has at level 1.</summary>
    public const int Least = 2;

    /// <summary>The check.</summary>
    public ClassAtWillsCheck()
        : base("content.ABL145.ClassAtWills", ClassesKind.File, ClassJson.AbilitiesFile)
    {
    }

    /// <inheritdoc />
    protected override void Check(ContentSet content, Action<string, string, string> fail) =>
        EachClass(content, (at, c) =>
        {
            var atWills = c.Grants
                .Where(grant => grant.Level == 1)
                .SelectMany(grant => grant.Abilities)
                .Select(id => content.Find<AbilityDefinition>(id)!)
                // The loader ties no kind to a pool. An onHit ability always has one, since only an option links it.
                .Where(ability => ability.Kind == AbilityKind.AtWill && ability.Pool is null)
                .ToImmutableArray();
            string grantsField = Member(at, "grants");
            if (atWills.Length < Least)
            {
                fail(
                    ClassesKind.File,
                    grantsField,
                    $"\"{c.Id}\" has {Text(atWills.Length)} at-will abilities at level 1; a unit has at least {Text(Least)} (AB 6.1, 14.5).");
            }

            if (!atWills.Any(ability => ability.WeaponAttack || !ability.Damage.IsEmpty))
            {
                fail(
                    ClassesKind.File,
                    grantsField,
                    $"\"{c.Id}\" has no at-will ability at level 1 that deals damage (AB 6.1, 14.5).");
            }
        });
}

/// <summary>
/// <c>content.CL122.ForbiddenClassGrant</c> (CL 6.3, 12.2): no feature of a class or a subclass, option rank, stance, talent or
/// rank of an Empower line names an effect kind of <see cref="ClassEffectKinds.Forbidden"/>. Every option, stance, line,
/// subclass and talent is read, whether or not a class lists or offers it. No talent ends one of
/// <see cref="ConditionBudgetCheck.EngineStates"/>, which the condition budget leaves out. No line names
/// <see cref="ClassEffectKinds.Empower"/>, the option that applies it (VG 6.6); and no line at all is a failure where an
/// option, a feature, a stance, a talent or a subclass's feature applies one.
/// </summary>
public sealed class ForbiddenClassGrantCheck : ClassLayerCheck
{
    /// <summary>The check.</summary>
    public ForbiddenClassGrantCheck()
        : base(
            "content.CL122.ForbiddenClassGrant",
            ClassesKind.File,
            OptionsKind.File,
            StancesKind.File,
            EmpowerKind.File,
            SubclassesKind.File,
            TalentsKind.File)
    {
    }

    /// <inheritdoc />
    protected override void Check(ContentSet content, Action<string, string, string> fail)
    {
        EachClass(content, (at, c) => CheckFeatures(ClassesKind.File, at, c.Features, fail));

        var subclasses = content.RecordsIn(SubclassesKind.File);
        for (int i = 0; i < subclasses.Length; i++)
        {
            CheckFeatures(SubclassesKind.File, Item("$.subclasses", i), ((SubclassDefinition)subclasses[i]).Features, fail);
        }

        var talents = content.RecordsIn(TalentsKind.File);
        for (int i = 0; i < talents.Length; i++)
        {
            var talent = (TalentDefinition)talents[i];
            string at = Item("$.talents", i);
            CheckKinds(TalentsKind.File, at, talent.Id, talent.EffectKinds, fail);
            for (int k = 0; k < talent.Ends.Length; k++)
            {
                if (ConditionBudgetCheck.EngineStates.Contains(talent.Ends[k], StringComparer.Ordinal))
                {
                    fail(
                        TalentsKind.File,
                        Item(Member(at, "ends"), k),
                        $"\"{talent.Id}\" ends \"{talent.Ends[k]}\", an engine state outside the condition budget (CL 6.3).");
                }
            }
        }

        var options = content.RecordsIn(OptionsKind.File);
        for (int i = 0; i < options.Length; i++)
        {
            var option = (OptionDefinition)options[i];
            string ranksField = Member(Item("$.options", i), "ranks");
            for (int j = 0; j < option.Ranks.Length; j++)
            {
                CheckKinds(OptionsKind.File, Item(ranksField, j), option.Id, option.Ranks[j].EffectKinds, fail);
            }
        }

        var stances = content.RecordsIn(StancesKind.File);
        for (int i = 0; i < stances.Length; i++)
        {
            var stance = (StanceDefinition)stances[i];
            CheckKinds(StancesKind.File, Item("$.stances", i), stance.Id, stance.EffectKinds, fail);
        }

        var lines = Lines(content, fail);
        for (int i = 0; i < lines.Length; i++)
        {
            var line = (EmpowerLine)lines[i];
            string ranksField = Member(Item("$.lines", i), "ranks");
            for (int j = 0; j < line.Ranks.Length; j++)
            {
                string at = Item(ranksField, j);
                CheckKinds(EmpowerKind.File, at, line.Id, line.Ranks[j].EffectKinds, fail);
                int empower = line.Ranks[j].EffectKinds.IndexOf(ClassEffectKinds.Empower);
                if (empower >= 0)
                {
                    fail(
                        EmpowerKind.File,
                        Item(Member(at, "effectKinds"), empower),
                        $"\"{line.Id}\" names \"{ClassEffectKinds.Empower}\", the option that applies it; a line says what it does (VG 6.6).");
                }
            }
        }
    }

    // Fails each forbidden kind of the features of the class or the subclass at the path at.
    private static void CheckFeatures(
        string file, string at, ImmutableArray<ClassFeature> features, Action<string, string, string> fail)
    {
        for (int i = 0; i < features.Length; i++)
        {
            CheckKinds(file, Item(Member(at, "features"), i), features[i].Id, features[i].EffectKinds, fail);
        }
    }

    // Fails each forbidden kind of the effectKinds list at the path at, which belongs to the record id.
    private static void CheckKinds(
        string file, string at, string id, ImmutableArray<string> kinds, Action<string, string, string> fail)
    {
        for (int k = 0; k < kinds.Length; k++)
        {
            if (ClassEffectKinds.IsForbidden(kinds[k]))
            {
                fail(file, Item(Member(at, "effectKinds"), k), $"\"{id}\" grants \"{kinds[k]}\", which no class may grant (CL 6.3).");
            }
        }
    }
}

/// <summary>
/// <c>content.CL122.UnlinkedClassGrant</c> (CL 12.1): each ability a class grants is one of <see cref="UniversalActions"/>, or
/// a feature or an option of the class links it at the grant's level. The loader refuses this for an <c>onHit</c> ability and
/// for an id that starts with <c>ability.</c>; any other id loads.
/// </summary>
public sealed class UnlinkedClassGrantCheck : ClassLayerCheck
{
    /// <summary>The check.</summary>
    public UnlinkedClassGrantCheck()
        : base("content.CL122.UnlinkedClassGrant", ClassesKind.File, OptionsKind.File)
    {
    }

    /// <inheritdoc />
    protected override void Check(ContentSet content, Action<string, string, string> fail) =>
        EachClass(content, (at, c) =>
        {
            var links = ClassLinks.Of(content, c);
            for (int i = 0; i < c.Grants.Length; i++)
            {
                var grant = c.Grants[i];
                string abilitiesField = Member(Item(Member(at, "grants"), i), "abilities");
                for (int j = 0; j < grant.Abilities.Length; j++)
                {
                    string id = grant.Abilities[j];
                    if (!UniversalActions.Contains(id)
                        && !links.Any(link => link.Level == grant.Level && string.Equals(link.Ability, id, StringComparison.Ordinal)))
                    {
                        fail(
                            ClassesKind.File,
                            Item(abilitiesField, j),
                            $"\"{id}\" is no universal action, and no feature or option of \"{c.Id}\" links it at level {Text(grant.Level)} (CL 12.1).");
                    }
                }
            }
        });
}

/// <summary>
/// <c>content.CL122.UngrantedClassLink</c> (CL 12.1; M1-20e), the converse of <see cref="UnlinkedClassGrantCheck"/>: each
/// ability that a feature or an option of a class links is in the class's grants, or it would be on the class's card and in no
/// hero's hand. The link fails. At which level it is granted is the loader's and the other check's. A link that arrives above
/// <see cref="ClassLevels.Built"/> is not read, as the sister checks leave it: no unit reaches it, and the loader refuses a
/// grants row there.
/// </summary>
public sealed class UngrantedClassLinkCheck : ClassLayerCheck
{
    /// <summary>The check.</summary>
    public UngrantedClassLinkCheck()
        : base("content.CL122.UngrantedClassLink", ClassesKind.File, OptionsKind.File)
    {
    }

    /// <inheritdoc />
    protected override void Check(ContentSet content, Action<string, string, string> fail) =>
        EachClass(content, (at, c) =>
        {
            foreach (var link in ClassLinks.Of(content, c))
            {
                if (link.Level > ClassLevels.Built
                    || c.Grants.Any(g => g.Abilities.Contains(link.Ability, StringComparer.Ordinal)))
                {
                    continue;
                }

                int feature = 0;
                while (!string.Equals(c.Features[feature].Id, link.Feature, StringComparison.Ordinal))
                {
                    feature++;
                }

                string field = Item(Member(at, "features"), feature);
                fail(
                    ClassesKind.File,
                    link.Option is { } option
                        ? Item(Member(field, "options"), c.Features[feature].Options.IndexOf(option))
                        : Member(field, "ability"),
                    $"\"{link.Ability}\" of \"{link.Option ?? link.Feature}\" is granted by no row of \"{c.Id}\" (CL 12.1).");
            }
        });
}

/// <summary>
/// <c>content.CL122.ClassGatedContent</c> (CL 12.2): no dungeon, encounter or reward names a class. Today that is an item's
/// <c>tags</c> and a monster's <c>atWills</c>: none is the id of a loaded class, subclass, feature of either, option, pool,
/// stance, talent or Empower line, or of an ability that a feature or an option links. A later record
/// kind with a requirement or gate field is added here, with its file in <see cref="ClassLayerCheck.Reads"/>.
/// </summary>
public sealed class ClassGatedContentCheck : ClassLayerCheck
{
    /// <summary>The check.</summary>
    public ClassGatedContentCheck()
        : base(
            "content.CL122.ClassGatedContent",
            ClassesKind.File,
            OptionsKind.File,
            PoolsKind.File,
            StancesKind.File,
            EmpowerKind.File,
            SubclassesKind.File,
            TalentsKind.File,
            ItemsKind.File,
            MonstersKind.File)
    {
    }

    /// <inheritdoc />
    protected override void Check(ContentSet content, Action<string, string, string> fail)
    {
        var classIds = NamedRecords.Sorted(ClassLayerIds(content));
        var items = content.RecordsIn(ItemsKind.File);
        for (int i = 0; i < items.Length; i++)
        {
            var item = (ItemDefinition)items[i];
            Names(ItemsKind.File, item.Id, Member(Item("$.items", i), "tags"), item.Tags);
        }

        // A monster's attacks need no look: each is one of its at-wills (MonstersKind). Nor does its reaction: no feature and no
        // option can link a reaction (ClassJson.NeedTrigger).
        var monsters = content.RecordsIn(MonstersKind.File);
        for (int i = 0; i < monsters.Length; i++)
        {
            var monster = (MonsterDefinition)monsters[i];
            Names(MonstersKind.File, monster.Id, Member(Item("$.monsters", i), "atWills"), monster.AtWills);
        }

        void Names(string file, string record, string field, ImmutableArray<string> ids)
        {
            for (int j = 0; j < ids.Length; j++)
            {
                if (NamedRecords.Contains(classIds, ids[j]))
                {
                    fail(file, Item(field, j), $"\"{record}\" names \"{ids[j]}\" of the class layer; no content is gated by class (CL 12.2).");
                }
            }
        }
    }

    private static IEnumerable<string> ClassLayerIds(ContentSet content)
    {
        var classes = content.All<ClassDefinition>();
        var subclasses = content.All<SubclassDefinition>();
        var features = classes.SelectMany(c => c.Features).Concat(subclasses.SelectMany(s => s.Features)).ToImmutableArray();
        var options = content.All<OptionDefinition>();
        return classes.Select(c => c.Id)
            .Concat(subclasses.Select(s => s.Id))
            .Concat(features.Select(f => f.Id))
            .Concat(features.Select(f => f.Ability).OfType<string>())
            .Concat(content.All<TalentDefinition>().Select(t => t.Id))
            .Concat(options.Select(o => o.Id))
            .Concat(options.Select(o => o.Ability))
            .Concat(content.All<PoolRecord>().Select(p => p.Id))
            .Concat(content.All<StanceDefinition>().Select(s => s.Id))
            .Concat(content.All<EmpowerLine>().Select(line => line.Id));
    }
}

/// <summary>
/// <c>content.CL10.ClassNames</c> (CL 10, 12.2 <c>NameCollision</c>): no name of the class layer equals any other name of
/// <c>strings/en.json</c> or another name of the class layer. The class layer's names are those of every kind of the folder
/// <c>classes/</c> that is an <see cref="INamedRecordSource"/>, whether or not a class offers the record. Every other string of
/// field <c>name</c> belongs to another layer, whatever its key, so a new kind of record is compared without a change here.
/// Case, and the spaces around and between words, do not count. A name fails once for a clash outside the class layer, and
/// once for one with an earlier name inside it, by file name and then in file order.
/// </summary>
public sealed class ClassNamesCheck : ClassLayerCheck
{
    private static readonly ImmutableArray<ContentKind> Sources =
        [.. ContentKinds.All.Where(kind => kind is INamedRecordSource && kind.FileName.StartsWith("classes/", StringComparison.Ordinal))];

    /// <summary>The check.</summary>
    public ClassNamesCheck()
        : base("content.CL10.ClassNames", [.. Sources.Select(kind => kind.FileName), NamingFiles.Strings])
    {
    }

    /// <inheritdoc />
    protected override void Check(ContentSet content, Action<string, string, string> fail)
    {
        var names = NamedRecords.Collect(content, Sources);
        var classKeys = NamedRecords.Sorted(names.Select(n => n.DisplayKey).OfType<string>());
        var others = content.All<StringEntry>()
            .Where(entry => entry.Field == StringField.Name && !NamedRecords.Contains(classKeys, entry.Key))
            .ToImmutableArray();
        for (int i = 0; i < names.Length; i++)
        {
            var name = names[i];
            Report(others.FirstOrDefault(o => SameText(o.Text, name.DisplayName))?.Key);
            Report(names.Take(i).FirstOrDefault(n => SameText(n.DisplayName, name.DisplayName))?.DisplayKey);

            void Report(string? clash)
            {
                if (clash is not null)
                {
                    fail(name.File, name.Field, $"the name \"{name.DisplayName}\" is also the string \"{clash}\" (CL 10).");
                }
            }
        }
    }

    private static bool SameText(string a, string b) =>
        string.Equals(OneSpaced(a), OneSpaced(b), StringComparison.OrdinalIgnoreCase);

    // The words of a name with one space between them and none around them.
    private static string OneSpaced(string text) =>
        string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
