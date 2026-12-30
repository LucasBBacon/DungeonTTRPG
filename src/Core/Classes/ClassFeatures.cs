using System;
using System.Collections.Immutable;
using System.Text.Json.Serialization;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Content;
using Dungeon.Core.Items;
using Dungeon.Core.Validation;
using static Dungeon.Core.Content.ContentJson;

namespace Dungeon.Core.ClassModel;

/// <summary>
/// The one reader of <see cref="ClassFeature"/> rows, a class's and a subclass's. The refusals are those that
/// <see cref="ClassesKind"/> lists; a subclass's features differ in four ways: they arrive at <see cref="SubclassLevel"/> or
/// later, have no <c>tags</c>, may spend any pool record, and may be <c>onHit</c> without a linked ability.
/// </summary>
internal static class ClassFeatures
{
    /// <summary>The level at which a subclass is chosen (CL 7.3).</summary>
    public const int SubclassLevel = 3;

    /// <summary>
    /// The features at <paramref name="field"/>. <paramref name="pools"/> is the class's own list, which each feature's pool must
    /// be in; null reads a subclass's features, whose pools <see cref="SubclassesKind"/> resolves.
    /// </summary>
    public static ImmutableArray<ClassFeature> Read(
        ContentFile file, string field, FeatureDto?[]? items, ImmutableArray<string>? pools)
    {
        var rows = Need(file, field, items);
        var features = ImmutableArray.CreateBuilder<ClassFeature>(rows.Length);
        for (int i = 0; i < rows.Length; i++)
        {
            string at = Item(field, i);
            var feature = ReadFeature(file, at, Need(file, at, rows[i]), pools);
            foreach (var before in features)
            {
                if (string.Equals(before.Id, feature.Id, StringComparison.Ordinal))
                {
                    throw Fail(file.Name, Member(at, "id"), $"\"{feature.Id}\" appears twice.");
                }
            }

            features.Add(feature);
        }

        return features.MoveToImmutable();
    }

    private static ClassFeature ReadFeature(ContentFile file, string at, FeatureDto f, ImmutableArray<string>? pools)
    {
        string id = ItemsKind.PrefixedId(file, Member(at, "id"), f.Id, "feature.");
        int level = ClassJson.Level(file, Member(at, "level"), f.Level, from: pools is null ? SubclassLevel : 1);

        string poolField = Member(at, "pool");
        string? pool = f.Pool is null ? null : Id(file, poolField, f.Pool).Value;
        if (pool is not null && pools is { } own && !own.Contains(pool))
        {
            throw Fail(file.Name, poolField, $"\"{pool}\" is not one of the class's pools.");
        }

        string tagsField = Member(at, "tags");
        if (pools is null && f.Tags is not null)
        {
            throw Fail(file.Name, tagsField, "a tag marks a class's own feature; a subclass's has none.");
        }

        var tags = f.Tags is null
            ? ImmutableArray<FeatureTag>.Empty
            : ClassJson.Distinct(file, tagsField, ClassJson.Enums<FeatureTag>(file, tagsField, f.Tags));

        string kindsField = Member(at, "effectKinds");
        var kinds = f.EffectKinds is null
            ? ImmutableArray<string>.Empty
            : ClassEffectKinds.Read(file, kindsField, f.EffectKinds, conditions: f.Flag is not null);
        if (f.EffectKinds is not null && kinds.IsEmpty)
        {
            throw Fail(file.Name, kindsField, "a feature names what it does.");
        }

        // An empty options list counts as none, so a feature that names nothing is refused here.
        var options = f.Options is null
            ? ImmutableArray<string>.Empty
            : ClassJson.Ids(file, Member(at, "options"), f.Options, "option.");
        if (kinds.IsEmpty == options.IsEmpty)
        {
            throw Fail(file.Name, kindsField, "a feature has effectKinds or options, and not both.");
        }

        if (!options.IsEmpty && pool is null)
        {
            throw Fail(file.Name, poolField, "a feature with options names the pool they spend.");
        }

        string abilityField = Member(at, "ability");
        string? ability = f.Ability is null ? null : Id(file, abilityField, f.Ability).Value;
        if (ability is not null && !options.IsEmpty)
        {
            throw Fail(file.Name, abilityField, "a feature with options has no ability of its own; each option links one.");
        }

        string subjectField = Member(at, "subject");
        EffectSubject? subject = f.Subject is null ? null : ParseLowerEnum<EffectSubject>(file, subjectField, f.Subject);
        if (subject is null != kinds.IsEmpty)
        {
            throw Fail(file.Name, subjectField, "a feature with effectKinds, and only one, names its subject.");
        }

        if (subject is EffectSubject.Mover or EffectSubject.PerLine)
        {
            throw Fail(file.Name, subjectField, "a feature's subject is self or hitTarget.");
        }

        string triggerField = Member(at, "trigger");
        EffectTrigger? trigger = f.Trigger is null ? null : ParseLowerEnum<EffectTrigger>(file, triggerField, f.Trigger);
        if (trigger is null != kinds.IsEmpty)
        {
            throw Fail(file.Name, triggerField, "a feature with effectKinds, and only one, names its trigger.");
        }

        // A linked ability's cost decides the trigger, which Resolve checks. A subclass's feature may add to a hit's choices
        // without an ability of its own.
        if (ability is null
            && trigger is not (null or EffectTrigger.OwnTurn or EffectTrigger.TechniquePaid)
            && !(pools is null && trigger == EffectTrigger.OnHit))
        {
            throw Fail(
                file.Name,
                triggerField,
                $"the trigger {ClassJson.Token(trigger)} is an ability's cost, and the feature links no ability.");
        }

        string flagField = Member(at, "flag");
        var flag = ClassJson.Flag(file, flagField, f.Flag);
        if (flag is not null && !options.IsEmpty)
        {
            throw Fail(file.Name, flagField, "a flag is what effectKinds leave; a feature with options has none.");
        }

        return new ClassFeature(id, level, pool, tags, kinds, subject, options, ability, trigger, flag);
    }

    /// <summary>
    /// Refuses, in <paramref name="file"/>, a feature at <paramref name="field"/> without its strings, and one whose ability or
    /// options do not fit it.
    /// </summary>
    public static void Resolve(ContentSet set, string file, string field, ImmutableArray<ClassFeature> features)
    {
        var linked = ImmutableArray.CreateBuilder<string>();
        for (int i = 0; i < features.Length; i++)
        {
            string at = Item(field, i);
            var feature = features[i];
            ClassJson.NeedString(set, file, Member(at, "id"), feature.Id + ".name", StringField.Name);
            ClassJson.NeedString(set, file, Member(at, "id"), feature.Id + ".text", StringField.Line);
            if (feature.Ability is { } id)
            {
                string abilityAt = Member(at, "ability");
                var ability = ClassJson.NeedAbility(set, file, abilityAt, id, feature.Pool);
                if (ability.Cost.Kind == CostKind.OnHit)
                {
                    throw Fail(file, abilityAt, $"\"{id}\" is an onHit ability; an option links one, not a feature.");
                }

                LinkOnce(linked, file, abilityAt, id);
                ClassJson.NeedTrigger(file, Member(at, "trigger"), feature.Trigger, ability);
            }

            for (int j = 0; j < feature.Options.Length; j++)
            {
                string optionAt = Item(Member(at, "options"), j);
                var option = ClassJson.NeedRecord<OptionDefinition>(set, file, optionAt, feature.Options[j], OptionsKind.File);
                if (!string.Equals(option.Pool, feature.Pool, StringComparison.Ordinal))
                {
                    throw Fail(
                        file, optionAt, $"\"{option.Id}\" spends \"{option.Pool}\", not the feature's pool \"{feature.Pool}\".");
                }

                LinkOnce(linked, file, optionAt, option.Ability); // the option's own kind resolves the ability
            }
        }
    }

    private static void LinkOnce(ImmutableArray<string>.Builder linked, string file, string at, string ability)
    {
        if (linked.Contains(ability))
        {
            throw Fail(file, at, $"\"{ability}\" is linked twice.");
        }

        linked.Add(ability);
    }

    private static ContentLoadException Fail(string file, string field, string problem) => new(file, field, problem);
}

/// <summary>A feature as content writes it.</summary>
internal sealed class FeatureDto
{
    [JsonPropertyName("id")] public string? Id { get; set; }
    [JsonPropertyName("level")] public int? Level { get; set; }
    [JsonPropertyName("pool")] public string? Pool { get; set; }
    [JsonPropertyName("tags")] public string?[]? Tags { get; set; }
    [JsonPropertyName("effectKinds")] public string?[]? EffectKinds { get; set; }
    [JsonPropertyName("subject")] public string? Subject { get; set; }
    [JsonPropertyName("trigger")] public string? Trigger { get; set; }
    [JsonPropertyName("options")] public string?[]? Options { get; set; }
    [JsonPropertyName("ability")] public string? Ability { get; set; }
    [JsonPropertyName("flag")] public FlagDto? Flag { get; set; }
}
