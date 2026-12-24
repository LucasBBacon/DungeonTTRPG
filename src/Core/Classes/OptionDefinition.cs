using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json.Serialization;
using Dungeon.Core.Canonical;
using Dungeon.Core.Content;
using Dungeon.Core.Items;
using Dungeon.Core.Validation;
using static Dungeon.Core.Content.ContentJson;

namespace Dungeon.Core.ClassModel;

/// <summary>Which rank schedule an option follows (VG 9.1).</summary>
public enum RankCategory
{
    /// <summary>A base option, learned at level 1 (VG 6.5).</summary>
    Core,

    /// <summary>An option outside the other categories.</summary>
    Other,

    /// <summary>A subclass's signature option.</summary>
    Signature,

    /// <summary>An Onslaught Art (VG 9.1).</summary>
    Art,
}

/// <summary>What an option is good for (VG 13.1).</summary>
public enum OptionTag
{
    /// <summary>It moves units.</summary>
    Position,

    /// <summary>It limits what an enemy can do.</summary>
    Control,

    /// <summary>It protects.</summary>
    Guard,

    /// <summary>It changes which squares an attack reaches.</summary>
    Geometry,

    /// <summary>It makes an attack more likely to hit.</summary>
    Accuracy,

    /// <summary>It changes what a turn can hold.</summary>
    Tempo,

    /// <summary>It adds damage.</summary>
    Damage,
}

/// <summary>One rank of an option: its number from 1, the class level it starts at and the effect kinds it names.</summary>
public sealed record OptionRank(int Rank, int MinClassLevel, ImmutableArray<string> EffectKinds) : ICanonical
{
    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(3);
        w.Int32(0, Rank);
        w.Int32(1, MinClassLevel);
        w.List(2, EffectKinds, (iw, kind) => iw.String(0, kind));
        w.EndRecord();
    }
}

/// <summary>
/// A class option bought from a pool, with its ranks in rising order (VG 6.5, 9.1, 13.1). <paramref name="Ability"/> is the
/// ability record it is used through, which spends the same pool; <paramref name="Subject"/> is whom it is for and
/// <paramref name="Trigger"/> when it is used (VG 7.13).
/// </summary>
public sealed record OptionDefinition(
    string File,
    string Id,
    string Pool,
    RankCategory RankCategory,
    ImmutableArray<OptionTag> Tags,
    ImmutableArray<OptionRank> Ranks,
    string Ability,
    EffectSubject Subject,
    EffectTrigger Trigger)
    : ContentRecord(File, Id)
{
    /// <summary>The highest rank whose level <paramref name="classLevel"/> has reached; 0 below the first rank.</summary>
    public int RankAt(int classLevel)
    {
        int current = 0;
        foreach (var rank in Ranks)
        {
            if (rank.MinClassLevel <= classLevel)
            {
                current = rank.Rank;
            }
        }

        return current;
    }

    /// <summary>True if a rank of the option names the effect kind <paramref name="kind"/>.</summary>
    public bool Names(string kind)
    {
        foreach (var rank in Ranks)
        {
            if (rank.EffectKinds.Contains(kind, StringComparer.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <inheritdoc />
    public override void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(8);
        w.String(0, Id);
        w.String(1, Pool);
        w.Enum(2, RankCategory);
        w.List(3, Tags, (iw, tag) => iw.Enum(0, tag));
        w.List(4, Ranks, (iw, rank) => iw.Record(0, rank));
        w.String(5, Ability);
        w.Enum(6, Subject);
        w.Enum(7, Trigger);
        w.EndRecord();
    }
}

/// <summary>
/// The class option records, <c>classes/options.json</c>: <c>{"options": [...]}</c>, one <see cref="OptionDefinition"/> per
/// option, ids starting <c>option.</c>. Every key is required: <c>id</c>, <c>pool</c>, <c>ability</c>, <c>subject</c>,
/// <c>trigger</c>, <c>rankCategory</c>, <c>tags</c> (may be empty) and <c>ranks</c>, each <c>{"rank", "minClassLevel",
/// "effectKinds"}</c>. Refused at <c>$.options[i].&lt;key&gt;</c>: no rank; ranks that do not run 1, 2, 3 in order; a rank
/// whose level is not above the rank before; a rank with no effect kind, or one <see cref="ClassEffectKinds"/> does not
/// know; a repeated tag or effect kind; a pool that is not a <see cref="PoolKind.Named"/> pool record; an ability that names
/// no record or spends another pool; the subject <c>mover</c>; the subject <c>perLine</c> without the kind
/// <see cref="ClassEffectKinds.Empower"/>, or the reverse; a trigger that is not the one of the ability's cost; an option
/// without its name string <c>&lt;id&gt;.name</c>; a rank without its line string <c>&lt;id&gt;.rank&lt;n&gt;.text</c>, at
/// <c>ranks[j]</c>.
/// </summary>
public sealed class OptionsKind : ContentKind, INamedRecordSource
{
    /// <summary>The file name.</summary>
    public const string File = "classes/options.json";

    /// <inheritdoc />
    public override string FileName => File;

    /// <inheritdoc />
    public override string ArrayName => "options";

    /// <inheritdoc />
    public override bool IdsAreContentIds => true;

    /// <inheritdoc />
    public override ImmutableArray<ContentRecord> Read(ContentFile file)
    {
        var rows = Need(file, "$.options", ContentJson.Read<OptionsDto>(file).Options);
        var result = ImmutableArray.CreateBuilder<ContentRecord>(rows.Length);
        for (int i = 0; i < rows.Length; i++)
        {
            string at = Item("$.options", i);
            result.Add(ReadOption(file, at, Need(file, at, rows[i])));
        }

        return result.MoveToImmutable();
    }

    /// <inheritdoc />
    public override void Resolve(ContentSet set)
    {
        var rows = set.RecordsIn(FileName);
        for (int i = 0; i < rows.Length; i++)
        {
            string at = Item("$.options", i);
            var option = (OptionDefinition)rows[i];
            if (set.Find<PoolRecord>(option.Pool) is not { Kind: PoolKind.Named })
            {
                throw new ContentLoadException(
                    FileName, Member(at, "pool"), $"\"{option.Pool}\" names no named pool of {PoolsKind.File}.");
            }

            var ability = ClassJson.NeedAbility(set, FileName, Member(at, "ability"), option.Ability, option.Pool);
            ClassJson.NeedTrigger(FileName, Member(at, "trigger"), option.Trigger, ability);
            ClassJson.NeedString(set, FileName, Member(at, "id"), option.Id + ".name", StringField.Name);
            ClassJson.NeedRankTexts(set, FileName, at, option.Id, option.Ranks);
        }
    }

    /// <inheritdoc />
    public ImmutableArray<NamedRecord> NamedRecords(ContentSet set)
    {
        ArgumentNullException.ThrowIfNull(set);
        var rows = set.RecordsIn(FileName);
        var names = ImmutableArray.CreateBuilder<NamedRecord>(rows.Length);
        for (int i = 0; i < rows.Length; i++)
        {
            names.Add(ClassJson.Named(set, FileName, Item("$.options", i), rows[i].Id, "ability"));
        }

        return names.MoveToImmutable();
    }

    private static OptionDefinition ReadOption(ContentFile file, string at, OptionDto o)
    {
        string id = ItemsKind.PrefixedId(file, Member(at, "id"), o.Id, "option.");
        string pool = Id(file, Member(at, "pool"), o.Pool).Value;
        string ability = Id(file, Member(at, "ability"), o.Ability).Value;
        string subjectField = Member(at, "subject");
        var subject = ParseLowerEnum<EffectSubject>(file, subjectField, o.Subject);
        if (subject == EffectSubject.Mover)
        {
            throw new ContentLoadException(file.Name, subjectField, "only a stance's subject is the mover.");
        }

        var trigger = ParseLowerEnum<EffectTrigger>(file, Member(at, "trigger"), o.Trigger);
        var category = ParseLowerEnum<RankCategory>(file, Member(at, "rankCategory"), o.RankCategory);

        var option = new OptionDefinition(
            file.Name,
            id,
            pool,
            category,
            ReadTags(file, Member(at, "tags"), o.Tags),
            ReadRanks(file, Member(at, "ranks"), o.Ranks, conditions: false),
            ability,
            subject,
            trigger);
        return option.Names(ClassEffectKinds.Empower) == (subject == EffectSubject.PerLine)
            ? option
            : throw new ContentLoadException(
                file.Name, subjectField, "an option that names verb.empower, and only one, has the subject perLine.");
    }

    /// <summary>A required list of distinct tags; it may be empty.</summary>
    internal static ImmutableArray<OptionTag> ReadTags(ContentFile file, string field, string?[]? items)
    {
        var rows = Need(file, field, items);
        var tags = ImmutableArray.CreateBuilder<OptionTag>(rows.Length);
        for (int i = 0; i < rows.Length; i++)
        {
            tags.Add(ParseLowerEnum<OptionTag>(file, Item(field, i), rows[i]));
        }

        return ClassJson.Distinct(file, field, tags.MoveToImmutable());
    }

    /// <summary>
    /// A required list of at least one rank, in rising order. A rank may name what a condition does only if
    /// <paramref name="conditions"/> is true.
    /// </summary>
    internal static ImmutableArray<OptionRank> ReadRanks(ContentFile file, string field, RankDto?[]? items, bool conditions)
    {
        var rows = Need(file, field, items);
        if (rows.Length == 0)
        {
            throw new ContentLoadException(file.Name, field, "there is at least one rank.");
        }

        var ranks = ImmutableArray.CreateBuilder<OptionRank>(rows.Length);
        int levelBefore = 0;
        for (int i = 0; i < rows.Length; i++)
        {
            string at = Item(field, i);
            var row = Need(file, at, rows[i]);
            string rankField = Member(at, "rank");
            int rank = Need(file, rankField, row.Rank);
            if (rank != i + 1)
            {
                throw new ContentLoadException(file.Name, rankField, $"the rank is {Text(rank)}; ranks run 1, 2, 3 in order.");
            }

            string levelField = Member(at, "minClassLevel");
            int level = Need(file, levelField, row.MinClassLevel);
            if (level <= levelBefore)
            {
                throw new ContentLoadException(
                    file.Name, levelField, $"the level is {Text(level)}; it is above {Text(levelBefore)}, the rank before.");
            }

            string kindsField = Member(at, "effectKinds");
            var kinds = ClassEffectKinds.Read(file, kindsField, row.EffectKinds, conditions);
            if (kinds.IsEmpty)
            {
                throw new ContentLoadException(file.Name, kindsField, "a rank names what it does.");
            }

            ranks.Add(new OptionRank(rank, level, kinds));
            levelBefore = level;
        }

        return ranks.MoveToImmutable();
    }

    private static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);

    private sealed class OptionsDto
    {
        [JsonPropertyName("options")] public OptionDto?[]? Options { get; set; }
    }

    private sealed class OptionDto
    {
        [JsonPropertyName("id")] public string? Id { get; set; }
        [JsonPropertyName("pool")] public string? Pool { get; set; }
        [JsonPropertyName("ability")] public string? Ability { get; set; }
        [JsonPropertyName("subject")] public string? Subject { get; set; }
        [JsonPropertyName("trigger")] public string? Trigger { get; set; }
        [JsonPropertyName("rankCategory")] public string? RankCategory { get; set; }
        [JsonPropertyName("tags")] public string?[]? Tags { get; set; }
        [JsonPropertyName("ranks")] public RankDto?[]? Ranks { get; set; }
    }

    /// <summary>The JSON object <c>{"rank", "minClassLevel", "effectKinds"}</c>, read by <see cref="ReadRanks"/>.</summary>
    internal sealed class RankDto
    {
        [JsonPropertyName("rank")] public int? Rank { get; set; }
        [JsonPropertyName("minClassLevel")] public int? MinClassLevel { get; set; }
        [JsonPropertyName("effectKinds")] public string?[]? EffectKinds { get; set; }
    }
}
