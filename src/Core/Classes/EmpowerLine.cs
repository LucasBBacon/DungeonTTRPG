using System;
using System.Collections.Immutable;
using System.Text.Json.Serialization;
using Dungeon.Core.Canonical;
using Dungeon.Core.Combat;
using Dungeon.Core.Content;
using Dungeon.Core.Items;
using static Dungeon.Core.Content.ContentJson;

namespace Dungeon.Core.ClassModel;

/// <summary>
/// What Empower does on a weapon with the verb <paramref name="VerbId"/> (VG 6.6, 13.1), with its ranks in rising order.
/// <paramref name="Wave"/> is the verb's; <paramref name="Payable"/> says whether a Momentum cash-in
/// (<see cref="AbilityModel.MomentumRules.Frees"/>) or Practised Hand (<see cref="AbilityModel.PractisedHand.Pays"/>)
/// may pay for the line (a Technique always may); <paramref name="Flag"/> is the mark the line leaves (VG 9.2), null if
/// it leaves none. <paramref name="PushSquares"/> holds, for each rank, how far it pushes, 0 for a rank that names no
/// <c>forcedMovement.push</c>; it is empty for a line no rank of which does. No line adds dice or flat damage: a line has
/// no field for either, and its ranks may not name
/// <see cref="ClassEffectKinds.ExtraDice"/>.
/// </summary>
public sealed record EmpowerLine(
    string File,
    string Id,
    string VerbId,
    Wave Wave,
    ImmutableArray<OptionTag> Tags,
    bool Payable,
    ImmutableArray<OptionRank> Ranks,
    ClassFlag? Flag,
    ImmutableArray<int> PushSquares)
    : ContentRecord(File, Id)
{
    /// <summary>The highest rank whose level <paramref name="classLevel"/> has reached; 0 below the first rank.</summary>
    public int RankAt(int classLevel)
    {
        int current = 0;
        foreach (var rank in Ranks)
        {
            current = rank.MinClassLevel <= classLevel ? rank.Rank : current;
        }

        return current;
    }

    /// <summary>The id of the line of the verb <paramref name="verbId"/>: <c>verb.push</c> gives <c>empower.push</c>.</summary>
    public static string IdOf(string verbId)
    {
        ArgumentNullException.ThrowIfNull(verbId);
        return "empower." + verbId.Substring(EmpowerKind.VerbPrefix.Length);
    }

    /// <inheritdoc />
    public override void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(8);
        w.String(0, Id);
        w.String(1, VerbId);
        w.Enum(2, Wave);
        w.List(3, Tags, (iw, tag) => iw.Enum(0, tag));
        w.Bool(4, Payable);
        w.List(5, Ranks, (iw, rank) => iw.Record(0, rank));
        w.OptionalRecord(6, Flag);
        w.List(7, PushSquares, (iw, squares) => iw.Int32(0, squares));
        w.EndRecord();
    }
}

/// <summary>
/// The Empower lines, <c>classes/empower.json</c>: <c>{"lines": [...]}</c>, one <see cref="EmpowerLine"/> per weapon verb,
/// ordinal by verb. Every key but <c>flag</c> and <c>pushSquares</c> is required: <c>verbId</c>, <c>wave</c>, <c>tags</c>, <c>payable</c> and
/// <c>ranks</c>, as an option's. Refused at <c>$.lines[i].&lt;key&gt;</c>: a verb out of order, one that names no record, and
/// <c>verb.aim</c> and <c>verb.graze</c>, which have no line; a wave that is not the verb's; no tag; what
/// <see cref="OptionsKind"/> refuses in tags and ranks, except that a line with a <c>flag</c> may name what a condition does;
/// the kind <c>damage.extraDice</c>; a <c>pushSquares</c> beside no rank that names <c>forcedMovement.push</c>, none where one
/// does, and one that does not hold one figure for each rank, 1 to 3 for a rank that pushes and 0 for any other; a rank
/// without its line string <c>empower.&lt;verb&gt;.rank&lt;n&gt;.text</c>, at
/// <c>ranks[j]</c>. The file is optional: without it, or with an empty list, the content loads with no line, and
/// <c>content.CL122.ForbiddenClassGrant</c>, <c>content.VG132.HewCeiling</c> and <c>content.VG132.FlagNotCondition</c> fail
/// where an option, a feature, a stance, a talent or a subclass's feature names <c>verb.empower</c> or
/// <c>cost.free.empower</c>. Since M1-20e <c>AbilityModel.EmpowerRules</c> acts them.
/// </summary>
public sealed class EmpowerKind : ContentKind
{
    /// <summary>The file name.</summary>
    public const string File = "classes/empower.json";

    /// <summary>What every verb id starts with.</summary>
    internal const string VerbPrefix = "verb.";

    /// <inheritdoc />
    public override string FileName => File;

    /// <inheritdoc />
    public override string ArrayName => "lines";

    /// <inheritdoc />
    public override string IdField => "verbId";

    /// <inheritdoc />
    public override bool IdsAreContentIds => true;

    /// <inheritdoc />
    public override ImmutableArray<ContentRecord> Read(ContentFile file)
    {
        var rows = Need(file, "$.lines", ContentJson.Read<LinesDto>(file).Lines);
        var result = ImmutableArray.CreateBuilder<ContentRecord>(rows.Length);
        string before = "";
        for (int i = 0; i < rows.Length; i++)
        {
            string at = Item("$.lines", i);
            var line = ReadLine(file, at, Need(file, at, rows[i]));

            // A repeated verb is in order here; the loader refuses it.
            if (string.CompareOrdinal(before, line.VerbId) > 0)
            {
                throw new ContentLoadException(file.Name, Member(at, "verbId"), $"\"{line.VerbId}\" is out of ordinal order.");
            }

            before = line.VerbId;
            result.Add(line);
        }

        return result.MoveToImmutable();
    }

    /// <inheritdoc />
    public override void Resolve(ContentSet set)
    {
        var rows = set.RecordsIn(FileName);
        for (int i = 0; i < rows.Length; i++)
        {
            string at = Item("$.lines", i);
            var line = (EmpowerLine)rows[i];
            var verb = set.Find<VerbDefinition>(line.VerbId)
                ?? throw new ContentLoadException(
                    FileName, Member(at, "verbId"), $"\"{line.VerbId}\" names no record of {VerbsKind.File}.");
            if (line.Wave != verb.Wave)
            {
                throw new ContentLoadException(
                    FileName, Member(at, "wave"), $"the wave is {line.Wave}; the verb's is {verb.Wave}.");
            }

            ClassJson.NeedRankTexts(set, FileName, at, line.Id, line.Ranks);
        }
    }

    private static EmpowerLine ReadLine(ContentFile file, string at, LineDto l)
    {
        string verbField = Member(at, "verbId");
        string verbId = ItemsKind.PrefixedId(file, verbField, l.VerbId, VerbPrefix);
        if (verbId is VerbIds.Aim or MonsterWeapons.GrazeVerb)
        {
            throw new ContentLoadException(file.Name, verbField, $"\"{verbId}\" has no Empower line (VG 6.6).");
        }

        var wave = ClassJson.Wave(file, Member(at, "wave"), l.Wave);
        string tagsField = Member(at, "tags");
        var tags = OptionsKind.ReadTags(file, tagsField, l.Tags);
        if (tags.IsEmpty)
        {
            throw new ContentLoadException(file.Name, tagsField, "a line has at least one tag.");
        }

        bool payable = Need(file, Member(at, "payable"), l.Payable);
        var flag = ClassJson.Flag(file, Member(at, "flag"), l.Flag);
        string ranksField = Member(at, "ranks");
        var ranks = OptionsKind.ReadRanks(file, ranksField, l.Ranks, conditions: flag is not null);
        RefuseExtraDice(file, ranksField, ranks);
        var squares = ReadSquares(file, Member(at, "pushSquares"), l.PushSquares, ranks);
        return new EmpowerLine(
            file.Name,
            EmpowerLine.IdOf(verbId),
            verbId,
            wave,
            tags,
            payable,
            ranks,
            flag,
            squares);
    }

    // How far each rank pushes (M1-20e): the figure the line's text states.
    private static ImmutableArray<int> ReadSquares(ContentFile file, string field, int?[]? items, ImmutableArray<OptionRank> ranks)
    {
        bool pushes = false;
        foreach (var rank in ranks)
        {
            pushes |= Pushes(rank);
        }

        if (!pushes)
        {
            return items is null
                ? []
                : throw new ContentLoadException(file.Name, field, "no rank of the line names forcedMovement.push.");
        }

        var rows = Need(file, field, items);
        if (rows.Length != ranks.Length)
        {
            throw new ContentLoadException(file.Name, field, "there is one figure for each rank.");
        }

        var squares = ImmutableArray.CreateBuilder<int>(rows.Length);
        for (int i = 0; i < rows.Length; i++)
        {
            string at = Item(field, i);
            int n = Need(file, at, rows[i]);
            if (Pushes(ranks[i]) ? n is < 1 or > ForcedMovement.MaxSquares : n != 0)
            {
                throw new ContentLoadException(file.Name, at, "a rank that names forcedMovement.push pushes 1 to 3 squares, and any other 0.");
            }

            squares.Add(n);
        }

        return squares.MoveToImmutable();
    }

    private static bool Pushes(OptionRank rank) => rank.EffectKinds.Contains(ClassEffectKinds.Push, StringComparer.Ordinal);

    // VG 6.6: "No line adds dice or flat damage", which keeps the table under HewCeiling. No kind names flat damage.
    private static void RefuseExtraDice(ContentFile file, string field, ImmutableArray<OptionRank> ranks)
    {
        for (int i = 0; i < ranks.Length; i++)
        {
            int at = ranks[i].EffectKinds.IndexOf(ClassEffectKinds.ExtraDice);
            if (at >= 0)
            {
                throw new ContentLoadException(
                    file.Name,
                    Item(Member(Item(field, i), "effectKinds"), at),
                    $"\"{ClassEffectKinds.ExtraDice}\" is Hew's; no Empower line adds dice (VG 6.6).");
            }
        }
    }

    private sealed class LinesDto
    {
        [JsonPropertyName("lines")] public LineDto?[]? Lines { get; set; }
    }

    private sealed class LineDto
    {
        [JsonPropertyName("verbId")] public string? VerbId { get; set; }
        [JsonPropertyName("wave")] public string? Wave { get; set; }
        [JsonPropertyName("tags")] public string?[]? Tags { get; set; }
        [JsonPropertyName("payable")] public bool? Payable { get; set; }
        [JsonPropertyName("ranks")] public OptionsKind.RankDto?[]? Ranks { get; set; }
        [JsonPropertyName("flag")] public FlagDto? Flag { get; set; }
        [JsonPropertyName("pushSquares")] public int?[]? PushSquares { get; set; }
    }
}
