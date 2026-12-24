using System;
using System.Collections.Immutable;
using Dungeon.Core.Content;

namespace Dungeon.Core.ClassModel;

/// <summary>
/// One ability a class links by id: the class level it arrives at, and the <paramref name="Feature"/> that links it, through
/// its <paramref name="Option"/> or, when that is null, by itself.
/// </summary>
public sealed record ClassLink(string Ability, int Level, string Feature, string? Option);

/// <summary>
/// The abilities that a class's features and options link (M1-20a-1). A link's level is derived here and stored nowhere, so
/// it cannot disagree with the feature's level or the option's ranks.
/// </summary>
public static class ClassLinks
{
    /// <summary>
    /// The links of <paramref name="c"/>, in feature order, then option order. A feature's ability arrives at the feature's
    /// level; an option's at the later of its feature's level and its first rank's <c>minClassLevel</c>. The class's options
    /// are records of <paramref name="set"/>.
    /// </summary>
    public static ImmutableArray<ClassLink> Of(ContentSet set, ClassDefinition c)
    {
        ArgumentNullException.ThrowIfNull(set);
        ArgumentNullException.ThrowIfNull(c);
        var links = ImmutableArray.CreateBuilder<ClassLink>();
        foreach (var feature in c.Features)
        {
            if (feature.Ability is { } ability)
            {
                links.Add(new ClassLink(ability, feature.Level, feature.Id, null));
            }

            foreach (string id in feature.Options)
            {
                var option = set.Find<OptionDefinition>(id)!;
                links.Add(new ClassLink(option.Ability, Math.Max(feature.Level, option.Ranks[0].MinClassLevel), feature.Id, id));
            }
        }

        return links.ToImmutable();
    }
}
