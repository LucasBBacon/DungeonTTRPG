using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Content;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using static Dungeon.Core.Content.ContentJson;

namespace Dungeon.Core.Validation.Checks;

/// <summary>
/// <c>content.VG132.HewCeiling</c> (VG 6.4 rule 8, 10.1, 13.2): nothing else a class can add to a hit adds more damage than its
/// Hew, the first option that names <see cref="ClassEffectKinds.ExtraDice"/>. It reads each rank of the other options, each
/// feature without options, each stance and, where an option applies them, each rank of the Empower lines, once, at the first
/// level the class has it; one past <see cref="ClassLevels.Built"/> is not read. Two rules: the damage of one use, summed over
/// the units it hurts and weighted by how often it happens, is at most Hew's expected damage; and so is the most that one unit
/// takes, unweighted. Equal damage passes.
/// <para>
/// A use that collides adds <see cref="CollisionNumbers.Flat"/> to each of two units, at the tuning's collision rate. An
/// ability's own damage parts always land, and together never count below 0. The expected damage of a part <c>n</c>d<c>s</c>+<c>f</c>
/// is <c>n·(s+1)/2 · (hit+crit)/hit + f</c>: a critical hit doubles the dice alone. Every amount is held multiplied by
/// <c>2·hit·1000</c>, so nothing is divided before the comparison.
/// </para>
/// <para>
/// An ability with an area fails: its damage would have to be summed over the units it reaches (M2-04). No figure changes with
/// the level while the collision band is flat and Hew has one die, so the tuning's levels need only name a built one. Not read:
/// the number of units a single target may name (one is counted), the weapon's own damage in a weapon attack, what a condition
/// deals later, the damage of a gear charge, the contact term (M2-13) and the Void term (a request).
/// </para>
/// </summary>
public sealed class HewCeilingCheck : ClassLayerCheck
{
    private const int CollidingUnits = 2;
    private const string Collision = "collision.enable";

    /// <summary>The check.</summary>
    public HewCeilingCheck()
        : base(
            "content.VG132.HewCeiling",
            ClassesKind.File,
            OptionsKind.File,
            StancesKind.File,
            EmpowerKind.File,
            ClassTuningKind.File,
            ClassJson.AbilitiesFile)
    {
    }

    /// <inheritdoc />
    protected override void Check(ContentSet content, Action<string, string, string> fail)
    {
        var lines = Lines(content, fail);
        EachClass(content, (at, c) =>
        {
            var hew = c.Features
                .SelectMany(feature => feature.Options)
                .Select(id => content.Find<OptionDefinition>(id)!)
                .FirstOrDefault(option => option.Names(ClassEffectKinds.ExtraDice));
            if (hew is null)
            {
                return;
            }

            if (content.Find<ClassTuning>(ClassTuning.RecordId) is not { } tuning)
            {
                fail(ClassTuningKind.File, "$.validation", $"there is no class tuning, and \"{hew.Id}\" is the limit it sets (VG 6.4 rule 8).");
                return;
            }

            if (!tuning.HewCeilingLevels.Any(level => level <= ClassLevels.Built))
            {
                fail(
                    ClassTuningKind.File,
                    "$.validation.hewCeilingLevels",
                    $"no level of the list is built; the built levels are 1 to {Text(ClassLevels.Built)} (VG 6.4 rule 8).");
            }

            long ceiling = Parts(content.Find<AbilityDefinition>(hew.Ability)!, tuning);
            foreach (var use in Uses(content, at, c, hew, lines).Where(use => use.Level <= ClassLevels.Built))
            {
                CheckUse(use, hew.Id, ceiling, tuning, fail);
            }
        });
    }

    private static void CheckUse(Use use, string hew, long ceiling, ClassTuning tuning, Action<string, string, string> fail)
    {
        if (use.Ability is { Target.Shape: not (TargetShape.Single or TargetShape.Self) })
        {
            fail(use.File, use.Field, $"\"{use.Id}\" has an area, and the ceiling counts one target (VG 6.4 rule 8).");
            return;
        }

        long parts = use.Ability is null ? 0 : Math.Max(0, Parts(use.Ability, tuning));
        long collision = Collides(use) ? checked(2L * CollisionNumbers.Flat * tuning.HitPermille) : 0;
        Hold("adds", checked(parts + (collision * CollidingUnits * tuning.CollisionRatePermille)));
        Hold("can deal one unit", checked(parts + (collision * 1000)));

        void Hold(string does, long damage)
        {
            if (damage > ceiling)
            {
                fail(
                    use.File,
                    use.Field,
                    $"\"{use.Id}\" {does} {Thousandths(damage)} thousandths of a point from level {Text(use.Level)}, over the {Thousandths(ceiling)} of \"{hew}\" (VG 6.4 rule 8).");
            }
        }

        // Rounded down, for the text alone.
        string Thousandths(long damage) => Text(IntMath.FloorDiv(damage, checked(2L * tuning.HitPermille)));
    }

    // Every use of the class but Hew's own ranks, each with the level the class has it from.
    private static IEnumerable<Use> Uses(
        ContentSet content, string at, ClassDefinition c, OptionDefinition hew, ImmutableArray<ContentRecord> lines)
    {
        var options = content.RecordsIn(OptionsKind.File);
        int? linesFrom = null;
        for (int i = 0; i < c.Features.Length; i++)
        {
            var feature = c.Features[i];
            if (feature.Options.IsEmpty)
            {
                var ability = feature.Ability is null ? null : content.Find<AbilityDefinition>(feature.Ability)!;
                yield return new Use(
                    ClassesKind.File, Item(Member(at, "features"), i), feature.Id, feature.Level, feature.EffectKinds, ability);
            }

            foreach (string id in feature.Options)
            {
                var option = content.Find<OptionDefinition>(id)!;
                if (option.Names(ClassEffectKinds.Empower))
                {
                    linesFrom = Math.Min(feature.Level, linesFrom ?? feature.Level);
                }

                if (!string.Equals(id, hew.Id, StringComparison.Ordinal))
                {
                    string field = Item("$.options", options.IndexOf(option));
                    foreach (var use in Ranks(OptionsKind.File, field, id, feature.Level, option.Ranks, content.Find<AbilityDefinition>(option.Ability)!))
                    {
                        yield return use;
                    }
                }
            }
        }

        // A stance is chosen at creation.
        var stances = content.RecordsIn(StancesKind.File);
        foreach (string id in c.Stances)
        {
            var stance = content.Find<StanceDefinition>(id)!;
            yield return new Use(StancesKind.File, Item("$.stances", stances.IndexOf(stance)), id, 1, stance.EffectKinds, null);
        }

        if (linesFrom is { } from)
        {
            for (int i = 0; i < lines.Length; i++)
            {
                var line = (EmpowerLine)lines[i];
                foreach (var use in Ranks(EmpowerKind.File, Item("$.lines", i), line.Id, from, line.Ranks, null))
                {
                    yield return use;
                }
            }
        }
    }

    private static IEnumerable<Use> Ranks(
        string file, string at, string id, int from, ImmutableArray<OptionRank> ranks, AbilityDefinition? ability) =>
        ranks.Select((rank, j) =>
            new Use(file, Item(Member(at, "ranks"), j), id, Math.Max(from, rank.MinClassLevel), rank.EffectKinds, ability));

    // The expected damage of the ability's parts on a hit, times 2·hit·1000. The loader bounds the dice and the flat of a part.
    private static long Parts(AbilityDefinition ability, ClassTuning tuning)
    {
        long sum = 0;
        foreach (var part in ability.Damage)
        {
            checked
            {
                sum += (long)part.Dice * (part.Sides + 1L) * (tuning.HitPermille + tuning.CritPermille) * 1000;
                sum += 2L * part.Flat * tuning.HitPermille * 1000;
            }
        }

        return sum;
    }

    // A push or a pull that no verb makes collides (VG 6.4 rule 6), whether or not the use says so.
    private static bool Collides(Use use) =>
        use.Kinds.Contains(Collision)
        || (use.Ability is not null
            && use.Ability.ForcedMovement.Any(part => !part.VerbSourced && part.Kind is ForcedKind.Push or ForcedKind.Pull));

    // One thing a class can add to a hit: where it is written, the level the class has it from, its kinds and its ability.
    private sealed record Use(
        string File, string Field, string Id, int Level, ImmutableArray<string> Kinds, AbilityDefinition? Ability);
}

/// <summary>
/// <c>content.VG132.TechniquePickerSize</c> (VG 6.4 rule 8, 6.8, 13.2): a unit knows at most <see cref="Most"/> options of one
/// pool, since the picker offers together what one pool pays for. A unit knows every option of its class's features once a rank of it has
/// arrived, so its largest set is the one at <see cref="UnitStats.MaxLevel"/>, and that one alone is counted. Not read: options
/// that exclude each other (<c>offerExcludes</c>), which make sets that differ and which the loader refuses until M2-04, and
/// options that a talent or a subclass adds (M1-21).
/// </summary>
public sealed class TechniquePickerSizeCheck : ClassLayerCheck
{
    /// <summary>The most options of one pool that a unit can know.</summary>
    public const int Most = 6;

    /// <summary>The check.</summary>
    public TechniquePickerSizeCheck()
        : base("content.VG132.TechniquePickerSize", ClassesKind.File, OptionsKind.File)
    {
    }

    /// <inheritdoc />
    protected override void Check(ContentSet content, Action<string, string, string> fail) =>
        EachClass(content, (at, c) =>
        {
            for (int i = 0; i < c.Features.Length; i++)
            {
                // The feature that takes the count over the limit fails, and no later one of the same pool.
                string? pool = c.Features[i].Pool;
                int known = Known(content, c.Features.Take(i + 1), pool);
                if (known > Most && Known(content, c.Features.Take(i), pool) <= Most)
                {
                    fail(
                        ClassesKind.File,
                        Member(Item(Member(at, "features"), i), "options"),
                        $"\"{c.Id}\" can know {Text(known)} options of \"{pool}\"; the picker holds {Text(Most)} (VG 6.8).");
                }
            }
        });

    private static int Known(ContentSet content, IEnumerable<ClassFeature> features, string? pool) =>
        features
            .Where(feature => string.Equals(feature.Pool, pool, StringComparison.Ordinal))
            .SelectMany(feature => feature.Options)
            .Distinct(StringComparer.Ordinal)
            .Count(id => content.Find<OptionDefinition>(id)!.RankAt(UnitStats.MaxLevel) > 0);
}

/// <summary>
/// <c>content.VG132.FlagNotCondition</c> (VG 9.2, VG-11): a class state flag does nothing that a condition does. Each effect
/// kind of a feature, a stance or an Empower line with a <c>flag</c> block is held against the condition equivalence table,
/// then against <see cref="ConditionEquivalence.Core"/>, the conditions defined in code. A record without a flag leaves no
/// state, and is not read. No table at all is a failure where a record has a flag, and no Empower line where an option
/// applies one: the loader keeps both files optional.
/// <para>
/// The rule's other criteria (who holds the flag, no save, tier or cure, how it is shown) are the shape of the block, which
/// the loader holds. A state that a record leaves without declaring a flag is not seen.
/// </para>
/// </summary>
public sealed class FlagNotConditionCheck : ClassLayerCheck
{
    /// <summary>The check.</summary>
    public FlagNotConditionCheck()
        : base(
            "content.VG132.FlagNotCondition",
            ClassesKind.File,
            OptionsKind.File,
            StancesKind.File,
            EmpowerKind.File,
            ConditionEquivalenceKind.File)
    {
    }

    /// <inheritdoc />
    protected override void Check(ContentSet content, Action<string, string, string> fail)
    {
        var flagged = Flagged(content, fail);
        var table = content.All<ConditionEquivalence>();
        if (table.IsEmpty && !flagged.IsEmpty)
        {
            fail(
                ConditionEquivalenceKind.File,
                "$.equiv",
                $"there is no condition equivalence table to hold \"{flagged[0].Id}\" against (VG 9.2).");
        }

        var conditions = table.AddRange(ConditionEquivalence.Core);
        foreach (var record in flagged)
        {
            for (int k = 0; k < record.EffectKinds.Length; k++)
            {
                string kind = record.EffectKinds[k];
                if (conditions.FirstOrDefault(row => row.EffectKinds.Contains(kind)) is { } same)
                {
                    fail(
                        record.File,
                        Item(Member(record.At, "effectKinds"), k),
                        $"the flag of \"{record.Id}\" does \"{kind}\", as \"{same.Id}\" does; it is a condition, not a flag (VG 9.2).");
                }
            }
        }
    }

    // Every record with a flag: the features, the stances, then each rank of the Empower lines.
    private static ImmutableArray<FlaggedRecord> Flagged(ContentSet content, Action<string, string, string> fail)
    {
        var flagged = ImmutableArray.CreateBuilder<FlaggedRecord>();
        EachClass(content, (at, c) =>
        {
            for (int i = 0; i < c.Features.Length; i++)
            {
                if (c.Features[i].Flag is not null)
                {
                    flagged.Add(new FlaggedRecord(ClassesKind.File, Item(Member(at, "features"), i), c.Features[i].Id, c.Features[i].EffectKinds));
                }
            }
        });

        var stances = content.RecordsIn(StancesKind.File);
        for (int i = 0; i < stances.Length; i++)
        {
            var stance = (StanceDefinition)stances[i];
            if (stance.Flag is not null)
            {
                flagged.Add(new FlaggedRecord(StancesKind.File, Item("$.stances", i), stance.Id, stance.EffectKinds));
            }
        }

        var lines = Lines(content, fail);
        for (int i = 0; i < lines.Length; i++)
        {
            var line = (EmpowerLine)lines[i];
            if (line.Flag is null)
            {
                continue;
            }

            for (int j = 0; j < line.Ranks.Length; j++)
            {
                flagged.Add(new FlaggedRecord(
                    EmpowerKind.File, Item(Member(Item("$.lines", i), "ranks"), j), line.Id, line.Ranks[j].EffectKinds));
            }
        }

        return flagged.ToImmutable();
    }

    // One list of effect kinds beside a flag: its file, the path of the object that holds it, and the record's id.
    private sealed record FlaggedRecord(string File, string At, string Id, ImmutableArray<string> EffectKinds);
}

/// <summary>
/// <c>content.VG33.TechniquePush</c> (VG 3.3): a push marked <see cref="ForcedPart.TechniquePush"/> belongs to a Technique. The
/// ability that has one is the ability of an option, and no item property grants it, though an option links it. The loader
/// holds the shape of the marked part (a push of an <c>onHit</c> ability that no verb makes), not whose ability it is.
/// </summary>
public sealed class TechniquePushCheck : ClassLayerCheck
{
    /// <summary>The check.</summary>
    public TechniquePushCheck()
        : base("content.VG33.TechniquePush", ClassJson.AbilitiesFile, OptionsKind.File, PropertiesKind.File)
    {
    }

    /// <inheritdoc />
    protected override void Check(ContentSet content, Action<string, string, string> fail)
    {
        var options = content.All<OptionDefinition>();
        var abilities = content.RecordsIn(ClassJson.AbilitiesFile);
        for (int i = 0; i < abilities.Length; i++)
        {
            var ability = (AbilityDefinition)abilities[i];
            int part = MarkedPart(ability);
            if (part >= 0 && !options.Any(option => string.Equals(option.Ability, ability.Id, StringComparison.Ordinal)))
            {
                fail(
                    ClassJson.AbilitiesFile,
                    Member(Item(Member(Item("$.abilities", i), "forcedMovement"), part), "techniquePush"),
                    $"\"{ability.Id}\" is no class option's ability, so its push is no Technique's (VG 3.3).");
            }
        }

        var properties = content.RecordsIn(PropertiesKind.File);
        for (int i = 0; i < properties.Length; i++)
        {
            var property = (PropertyDefinition)properties[i];
            if (property.Grants is { } grant && MarkedPart(content.Find<AbilityDefinition>(grant.Ability)!) >= 0)
            {
                fail(
                    PropertiesKind.File,
                    Member(Member(Item("$.properties", i), "grants"), "ability"),
                    $"\"{property.Id}\" grants \"{grant.Ability}\", whose push is a Technique's; an item grants none (VG 3.3).");
            }
        }
    }

    // The index of the ability's first marked part, or -1.
    private static int MarkedPart(AbilityDefinition ability)
    {
        for (int j = 0; j < ability.ForcedMovement.Length; j++)
        {
            if (ability.ForcedMovement[j].TechniquePush)
            {
                return j;
            }
        }

        return -1;
    }
}
