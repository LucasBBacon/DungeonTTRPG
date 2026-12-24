using System;
using System.Collections.Immutable;
using System.Linq;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Content;

namespace Dungeon.Core.Validation.Checks;

/// <summary>
/// <c>content.ABL145.AreaCapByLevel</c> (AB 14.5, 8.1): "No area covers more than 25 squares at levels 1-6, or more than
/// 49 at levels 7-10." It fails a burst, cone or line record whose geometric size (<see cref="Areas.ShapeSize"/>)
/// exceeds the <see cref="AreaCap"/> of its level; single and self records are not areas.
/// The level of a class ability is the lowest at which a class links it (<see cref="ClassLinks.Of"/>), and 10 for a later
/// one. Every other record counts as level 1 until M1-22 supplies the monsters' levels. It reads
/// <c>abilities/abilities.json</c>, <c>classes/classes.json</c> and <c>classes/options.json</c>.
/// </summary>
public sealed class AreaCapByLevelCheck : IStaticCheck
{
    private const string File = "abilities/abilities.json";

    // The highest level that AreaCap covers, whose cap is the highest. An option's rank may name a later one.
    private const int LastLevel = 10;

    /// <summary>The most squares an area may cover at <paramref name="level"/> (1 to 10): 25 up to level 6, 49 from level 7.</summary>
    public static int AreaCap(int level) => level switch
    {
        >= 1 and <= 6 => 25,
        >= 7 and <= 10 => 49,
        _ => throw new ArgumentOutOfRangeException(nameof(level), level, "A level is 1 to 10."),
    };

    /// <inheritdoc />
    public CheckId Id { get; } = new("content.ABL145.AreaCapByLevel");

    /// <inheritdoc />
    public ImmutableArray<string> Reads => [File, ClassesKind.File, OptionsKind.File];

    /// <inheritdoc />
    public ImmutableArray<CheckFailure> Run(ContentSet content)
    {
        var failures = ImmutableArray.CreateBuilder<CheckFailure>();
        var records = content.RecordsIn(File);
        var links = content.All<ClassDefinition>().SelectMany(c => ClassLinks.Of(content, c)).ToImmutableArray();
        for (int i = 0; i < records.Length; i++)
        {
            if (records[i] is not AbilityDefinition { Target: { } target } ability || target.Shape is TargetShape.Single or TargetShape.Self)
            {
                continue;
            }

            string at = ContentJson.Member(ContentJson.Item("$.abilities", i), "target");
            if (target.Size < 1)
            {
                failures.Add(new CheckFailure(Id, File, at, $"Ability \"{ability.Id}\" has an area of size {target.Size}; a size is at least 1."));
                continue;
            }

            int cap = AreaCap(LevelOf(ability.Id, links));
            string levels = cap == AreaCap(1) ? "1-6" : "7-10";

            // Every shape covers at least as many squares as its radius or length. A size over the highest cap is over any, and
            // is not squared: Areas.ShapeSize counts in an int, which a large area overflows.
            if (target.Size > AreaCap(LastLevel))
            {
                failures.Add(new CheckFailure(
                    Id, File, at, $"Ability \"{ability.Id}\" covers at least {target.Size} squares, over the cap of {cap} at levels {levels} (AB 8.1, 14.5)."));
                continue;
            }

            AreaShape shape = target.Shape switch
            {
                TargetShape.Burst => new Burst(target.Size),
                TargetShape.Cone => new Cone(target.Size),
                _ => new Line(target.Size),
            };
            int size = Areas.ShapeSize(shape);
            if (size > cap)
            {
                failures.Add(new CheckFailure(
                    Id, File, at, $"Ability \"{ability.Id}\" covers {size} squares, over the cap of {cap} at levels {levels} (AB 8.1, 14.5)."));
            }
        }

        return failures.ToImmutable();
    }

    // The lowest level at which one of the links brings the ability, at most LastLevel; 1 for an ability that none links.
    private static int LevelOf(string ability, ImmutableArray<ClassLink> links)
    {
        int? lowest = null;
        foreach (var link in links)
        {
            if (string.Equals(link.Ability, ability, StringComparison.Ordinal))
            {
                lowest = Math.Min(lowest ?? LastLevel, link.Level);
            }
        }

        return lowest ?? 1;
    }
}
