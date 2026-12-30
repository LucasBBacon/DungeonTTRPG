using System;
using System.Collections.Immutable;
using System.Linq;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Content;
using static Dungeon.Core.Content.ContentJson;

namespace Dungeon.Core.Validation.Checks;

/// <summary>
/// <c>content.CL122.SubclassCopiesBaseLean</c> (CL 7.3, 12.2): a subclass introduces no mechanic that its class has at level 1:
/// its <see cref="SubclassDefinition.MechanicIds"/> and the class's <see cref="ClassDefinition.Level1MechanicIds"/> share no id.
/// It is compared with each class that offers it; a subclass that no class offers is not compared.
/// </summary>
public sealed class SubclassCopiesBaseLeanCheck : ClassLayerCheck
{
    /// <summary>The check.</summary>
    public SubclassCopiesBaseLeanCheck()
        : base("content.CL122.SubclassCopiesBaseLean", ClassesKind.File, SubclassesKind.File)
    {
    }

    /// <inheritdoc />
    protected override void Check(ContentSet content, Action<string, string, string> fail) =>
        EachClass(content, (_, c) =>
        {
            foreach (var (at, subclass) in Subclasses(content, c))
            {
                for (int k = 0; k < subclass.MechanicIds.Length; k++)
                {
                    if (c.Level1MechanicIds.Contains(subclass.MechanicIds[k], StringComparer.Ordinal))
                    {
                        fail(
                            SubclassesKind.File,
                            Item(Member(at, "mechanicIds"), k),
                            $"\"{subclass.Id}\" introduces \"{subclass.MechanicIds[k]}\", which \"{c.Id}\" has at level 1 (CL 7.3).");
                    }
                }
            }
        });
}

/// <summary>
/// <c>content.CL122.SubclassAddsPool</c> (CL 12.2): a subclass adds no pool and no button. Each of its features is held to each
/// class that offers the subclass; a subclass that no class offers is not compared.
/// <list type="bullet">
/// <item>A <see cref="PoolKind.Named"/> pool that a feature spends is one of the class's. A turn allowance is a frequency limit
/// and no such pool (VG 7.9).</item>
/// <item>No feature links an ability: the loader lets it link only one used as a bonus action or at no cost of action, which is
/// a button. Whether a trigger would do instead is a judgement that no check makes, so the first subclass that needs a button
/// (M2-04) changes this rule.</item>
/// <item>An option of a feature joins the class's own: a feature of the class that spends the same pool, or an option of such a
/// feature, has the option's trigger. Otherwise the option is a new button. So is a feature that spends a pool, a turn allowance
/// included, on the hero's own turn and links no ability yet, by the same rule. Where the class lacks the named pool, the pool
/// is what fails.</item>
/// </list>
/// </summary>
public sealed class SubclassAddsPoolCheck : ClassLayerCheck
{
    /// <summary>The check.</summary>
    public SubclassAddsPoolCheck()
        : base("content.CL122.SubclassAddsPool", ClassesKind.File, SubclassesKind.File, PoolsKind.File, OptionsKind.File)
    {
    }

    /// <inheritdoc />
    protected override void Check(ContentSet content, Action<string, string, string> fail) =>
        EachClass(content, (_, c) =>
        {
            foreach (var (at, subclass) in Subclasses(content, c))
            {
                for (int j = 0; j < subclass.Features.Length; j++)
                {
                    CheckFeature(content, c, Item(Member(at, "features"), j), subclass.Features[j], fail);
                }
            }
        });

    private static void CheckFeature(
        ContentSet content, ClassDefinition c, string at, ClassFeature feature, Action<string, string, string> fail)
    {
        bool lacksPool = feature.Pool is { } pool
            && content.Find<PoolRecord>(pool)!.Kind == PoolKind.Named
            && !c.Pools.Contains(pool, StringComparer.Ordinal);
        if (lacksPool)
        {
            fail(
                SubclassesKind.File,
                Member(at, "pool"),
                $"\"{feature.Id}\" spends \"{feature.Pool}\", which \"{c.Id}\" does not have; a subclass adds no pool (CL 12.2).");
        }

        if (feature.Ability is { } ability)
        {
            fail(
                SubclassesKind.File,
                Member(at, "ability"),
                $"\"{feature.Id}\" adds the button \"{ability}\"; a subclass adds none (CL 12.2).");
        }

        if (feature.Pool is not null && !lacksPool)
        {
            CheckUses(content, c, at, feature, fail);
        }
    }

    // The options of a feature with a pool, and its own use on the hero's own turn where no linked ability stands for it.
    private static void CheckUses(
        ContentSet content, ClassDefinition c, string at, ClassFeature feature, Action<string, string, string> fail)
    {
        // How the class spends the pool. A feature with options has no trigger of its own, which adds a null that no option has.
        var used = c.Features
            .Where(f => string.Equals(f.Pool, feature.Pool, StringComparison.Ordinal))
            .SelectMany(f => f.Options.Select(id => (EffectTrigger?)content.Find<OptionDefinition>(id)!.Trigger).Append(f.Trigger))
            .ToImmutableArray();
        if (feature is { Ability: null, Trigger: EffectTrigger.OwnTurn })
        {
            Hold(Member(at, "trigger"), feature.Id, EffectTrigger.OwnTurn);
        }

        for (int k = 0; k < feature.Options.Length; k++)
        {
            var option = content.Find<OptionDefinition>(feature.Options[k])!;
            Hold(Item(Member(at, "options"), k), option.Id, option.Trigger);
        }

        void Hold(string field, string id, EffectTrigger trigger)
        {
            if (!used.Contains(trigger))
            {
                fail(
                    SubclassesKind.File,
                    field,
                    $"\"{id}\" is used as {ClassJson.Token(trigger)}, as nothing of \"{c.Id}\" that spends \"{feature.Pool}\" is; a subclass adds no button (CL 12.2).");
            }
        }
    }
}

/// <summary>
/// <c>content.VG132.TurnAllowanceNoDamage</c> (VG 7.9, 13.2): nothing that spends a <see cref="PoolKind.TurnAllowance"/> pool
/// adds damage. A class's feature, a subclass's feature or a talent with such a pool names no effect kind that
/// <see cref="AddsDamage"/>, and a feature's linked ability has no damage parts. Every record is read, whether or not a class
/// offers it. An option is not read: the loader refuses one that spends an allowance. No kind is excepted: the ids that
/// VG 7.9 lets pass belong to records that are not built (M2-04, M2-06).
/// </summary>
public sealed class TurnAllowanceNoDamageCheck : ClassLayerCheck
{
    /// <summary>The check.</summary>
    public TurnAllowanceNoDamageCheck()
        : base(
            "content.VG132.TurnAllowanceNoDamage",
            ClassesKind.File,
            PoolsKind.File,
            SubclassesKind.File,
            TalentsKind.File,
            ClassJson.AbilitiesFile)
    {
    }

    /// <summary>
    /// True if <paramref name="kind"/> is an effect kind of damage: it starts with <c>damage.</c> or ends with <c>.damage</c>.
    /// </summary>
    public static bool AddsDamage(string kind)
    {
        ArgumentNullException.ThrowIfNull(kind);
        return kind.StartsWith("damage.", StringComparison.Ordinal) || kind.EndsWith(".damage", StringComparison.Ordinal);
    }

    /// <inheritdoc />
    protected override void Check(ContentSet content, Action<string, string, string> fail)
    {
        EachClass(content, (at, c) => Features(ClassesKind.File, at, c.Features));

        var subclasses = content.RecordsIn(SubclassesKind.File);
        for (int i = 0; i < subclasses.Length; i++)
        {
            Features(SubclassesKind.File, Item("$.subclasses", i), ((SubclassDefinition)subclasses[i]).Features);
        }

        var talents = content.RecordsIn(TalentsKind.File);
        for (int i = 0; i < talents.Length; i++)
        {
            var talent = (TalentDefinition)talents[i];
            Spender(TalentsKind.File, Item("$.talents", i), talent.Id, talent.Pool, talent.EffectKinds, ability: null);
        }

        void Features(string file, string at, ImmutableArray<ClassFeature> features)
        {
            for (int j = 0; j < features.Length; j++)
            {
                var feature = features[j];
                Spender(file, Item(Member(at, "features"), j), feature.Id, feature.Pool, feature.EffectKinds, feature.Ability);
            }
        }

        // The record id at the path at, which spends pool, names kinds and links ability.
        void Spender(string file, string at, string id, string? pool, ImmutableArray<string> kinds, string? ability)
        {
            if (pool is null || content.Find<PoolRecord>(pool)!.Kind != PoolKind.TurnAllowance)
            {
                return;
            }

            for (int k = 0; k < kinds.Length; k++)
            {
                if (AddsDamage(kinds[k]))
                {
                    fail(
                        file,
                        Item(Member(at, "effectKinds"), k),
                        $"\"{id}\" names \"{kinds[k]}\" and spends the turn allowance \"{pool}\" (VG 7.9).");
                }
            }

            if (ability is not null && !content.Find<AbilityDefinition>(ability)!.Damage.IsEmpty)
            {
                fail(
                    file,
                    Member(at, "ability"),
                    $"\"{ability}\" deals damage, and \"{id}\" spends the turn allowance \"{pool}\" (VG 7.9).");
            }
        }
    }
}
