using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json.Serialization;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Dungeon.Core.Validation;
using static Dungeon.Core.Content.ContentJson;

namespace Dungeon.Core.ClassModel;

/// <summary>
/// The class records, <c>classes/classes.json</c>: <c>{"classes": [...]}</c>, one <see cref="ClassDefinition"/> per class, ids
/// starting <c>class.</c> (CL 12.1). Every key of a class is required but <c>hewUseCap</c>. A feature's
/// <c>pool</c>, <c>tags</c>, <c>effectKinds</c>, <c>subject</c>, <c>trigger</c>, <c>options</c>, <c>ability</c> and
/// <c>flag</c>, and a ladder row's <c>options</c> and <c>recommended</c>, are optional. Refused at <c>$.classes[i].&lt;key&gt;</c>:
/// <list type="bullet">
/// <item>a suggested array that is not the creation spread; the HP tier <c>table</c>; starting training above its ceiling;</item>
/// <item>weapon training other than <c>all</c> or <c>none</c>; an empty or repeating list of skills or damage types; a skill
/// count the list cannot meet; default picks that are not <c>skillCount</c> of the list's skills in skill order, or not one of
/// the class's stances;</item>
/// <item>grants out of level or ordinal order; an ability that an earlier grants row holds; a granted ability that is a gear
/// one; a granted <c>ability.*</c> or <c>onHit</c> one that no feature or option links, or that is granted at another level
/// than its link's (<see cref="ClassLinks"/>);</item>
/// <item>a feature that does not have exactly one of <c>effectKinds</c> (with a <c>subject</c> and a <c>trigger</c>) and
/// <c>options</c> (with a pool); a subject other than <c>self</c> or <c>hitTarget</c>; a feature id that repeats, in the
/// class or in an earlier one; a pool that is not the class's; an option that spends another pool;</item>
/// <item>a feature with options and an <c>ability</c>; a linked ability that spends another pool than its feature, that the
/// class links twice, or that is an <c>onHit</c> one linked by a feature; a trigger that is not the one of the linked ability's
/// cost, or, without a linked ability, not <c>ownTurn</c> or <c>techniquePaid</c>;</item>
/// <item>a feature with options and a <c>flag</c>; an effect kind of <see cref="ClassEffectKinds.Conditions"/> without one;</item>
/// <item>a <c>hewUseCap</c> without an option that names <see cref="ClassEffectKinds.ExtraDice"/>, or such an option without
/// the cap; a cap above that option's pool at a level;</item>
/// <item>an empty <c>level1MechanicIds</c>, a repeated one, or one that is not a content id;</item>
/// <item>a ladder that is not one row for each level 1 to <see cref="ClassLevels.Built"/>, with the creation picks at level 1
/// and the subclass at level 3; a recommended option that is not one of its row's;</item>
/// <item>an id that names no record; a class or feature without its name string <c>&lt;id&gt;.name</c>; a feature without its
/// line string <c>&lt;id&gt;.text</c>.</item>
/// </list>
/// Each ladder option names a record of <see cref="TalentsKind"/> or <see cref="SubclassesKind"/>, which need their own
/// strings. <see cref="ClassFeatures"/> reads the features, a class's and a subclass's.
/// </summary>
public sealed class ClassesKind : ContentKind, INamedRecordSource
{
    /// <summary>The file name.</summary>
    public const string File = "classes/classes.json";

    // The creation spread (SM 5.1).
    private static readonly ImmutableArray<int> Spread = [3, 2, 1, 1, 0, -1];

    /// <inheritdoc />
    public override string FileName => File;

    /// <inheritdoc />
    public override string ArrayName => "classes";

    /// <inheritdoc />
    public override bool IdsAreContentIds => true;

    /// <inheritdoc />
    public override ImmutableArray<ContentRecord> Read(ContentFile file)
    {
        var rows = Need(file, "$.classes", ContentJson.Read<ClassesDto>(file).Classes);
        var result = ImmutableArray.CreateBuilder<ContentRecord>(rows.Length);
        for (int i = 0; i < rows.Length; i++)
        {
            string at = Item("$.classes", i);
            result.Add(ReadClass(file, at, Need(file, at, rows[i])));
        }

        return result.MoveToImmutable();
    }

    /// <inheritdoc />
    public override void Resolve(ContentSet set)
    {
        var rows = set.RecordsIn(FileName);
        for (int i = 0; i < rows.Length; i++)
        {
            string at = Item("$.classes", i);
            var c = (ClassDefinition)rows[i];
            ClassJson.NeedString(set, File, Member(at, "id"), c.Id + ".name", StringField.Name);
            NeedRecords<PoolRecord>(set, Member(at, "pools"), c.Pools, PoolsKind.File);
            NeedRecords<StanceDefinition>(set, Member(at, "stances"), c.Stances, StancesKind.File);
            RefuseSharedFeatures(rows, i);

            // Before the grants, so that a broken link is reported before a grant that relies on it.
            ClassFeatures.Resolve(set, File, Member(at, "features"), c.Features);
            ResolveHewUseCap(set, Member(at, "hewUseCap"), c);
            ResolveGrants(set, Member(at, "grants"), c.Grants, ClassLinks.Of(set, c));
            ResolveLadder(set, Member(at, "ladder"), c.Ladder);
        }
    }

    /// <summary>
    /// Each class, then its features. The ladder's options are left out: they are named records of <see cref="TalentsKind"/>
    /// and <see cref="SubclassesKind"/>.
    /// </summary>
    public ImmutableArray<NamedRecord> NamedRecords(ContentSet set)
    {
        ArgumentNullException.ThrowIfNull(set);
        var rows = set.RecordsIn(FileName);
        var names = ImmutableArray.CreateBuilder<NamedRecord>();
        for (int i = 0; i < rows.Length; i++)
        {
            string at = Item("$.classes", i);
            var c = (ClassDefinition)rows[i];
            names.Add(ClassJson.Named(set, FileName, at, c.Id, "class"));
            for (int j = 0; j < c.Features.Length; j++)
            {
                names.Add(ClassJson.Named(set, FileName, Item(Member(at, "features"), j), c.Features[j].Id, "ability"));
            }
        }

        return names.ToImmutable();
    }

    // A grant needs its link, at the link's level. The loader's rule goes one way: a linked ability that no row grants loads,
    // and content.CL122.UngrantedClassLink fails it (M1-20e). An id that does not start with
    // "ability." loads without a link, unless it is onHit; content.CL122.UnlinkedClassGrant asks for the link of every such
    // id that is no universal action.
    private static void ResolveGrants(
        ContentSet set, string field, ImmutableArray<ClassGrant> grants, ImmutableArray<ClassLink> links)
    {
        for (int i = 0; i < grants.Length; i++)
        {
            string abilitiesField = Member(Item(field, i), "abilities");
            for (int j = 0; j < grants[i].Abilities.Length; j++)
            {
                string at = Item(abilitiesField, j);
                var ability = ClassJson.NeedRecord<AbilityDefinition>(
                    set, File, at, grants[i].Abilities[j], ClassJson.AbilitiesFile);
                if (ability.Id.StartsWith("ability.item.", StringComparison.Ordinal))
                {
                    throw Fail(at, $"\"{ability.Id}\" is a gear ability; a class does not grant one.");
                }

                if (ability.Cost.Kind == CostKind.OnHit || ability.Id.StartsWith("ability.", StringComparison.Ordinal))
                {
                    NeedLink(at, ability.Id, grants[i].Level, links);
                }
            }
        }
    }

    private static void NeedLink(string at, string ability, int level, ImmutableArray<ClassLink> links)
    {
        foreach (var link in links)
        {
            if (string.Equals(link.Ability, ability, StringComparison.Ordinal))
            {
                if (link.Level != level)
                {
                    throw Fail(at, $"\"{ability}\" arrives at level {Text(link.Level)}, with \"{link.Option ?? link.Feature}\".");
                }

                return;
            }
        }

        throw Fail(at, $"\"{ability}\" is linked by no feature or option of the class.");
    }

    // Features are not content records, so the loader does not see an id that two classes use; ClassFeatures.Read refuses one
    // that a class uses twice.
    private static void RefuseSharedFeatures(ImmutableArray<ContentRecord> rows, int index)
    {
        var features = ((ClassDefinition)rows[index]).Features;
        for (int i = 0; i < features.Length; i++)
        {
            for (int j = 0; j < index; j++)
            {
                var before = (ClassDefinition)rows[j];
                foreach (var other in before.Features)
                {
                    if (string.Equals(other.Id, features[i].Id, StringComparison.Ordinal))
                    {
                        throw Fail(
                            Member(Item(Member(Item("$.classes", index), "features"), i), "id"),
                            $"\"{other.Id}\" is already a feature of \"{before.Id}\".");
                    }
                }
            }
        }
    }

    // After the features, whose options and pools are then known to be records.
    private static void ResolveHewUseCap(ContentSet set, string field, ClassDefinition c)
    {
        bool extraDice = false;
        foreach (var feature in c.Features)
        {
            foreach (string id in feature.Options)
            {
                var option = set.Find<OptionDefinition>(id)!;
                if (option.Names(ClassEffectKinds.ExtraDice))
                {
                    extraDice = true;
                    NeedCapWithinPool(Member(field, "byLevel"), c.HewUseCap, set.Find<PoolRecord>(option.Pool)!);
                }
            }
        }

        if (extraDice == c.HewUseCap.IsEmpty)
        {
            throw Fail(field, "a class with an option that names damage.extraDice, and only one, has a hewUseCap.");
        }
    }

    private static void NeedCapWithinPool(string field, ImmutableArray<int> cap, PoolRecord pool)
    {
        for (int i = 0; i < cap.Length; i++)
        {
            int max = pool.MaxAt(i + 1);
            if (cap[i] > max)
            {
                throw Fail(Item(field, i), $"the cap is {Text(cap[i])}; \"{pool.Id}\" holds {Text(max)} at level {Text(i + 1)}.");
            }
        }
    }

    private static void ResolveLadder(ContentSet set, string field, ImmutableArray<LadderRow> ladder)
    {
        for (int i = 0; i < ladder.Length; i++)
        {
            string optionsField = Member(Item(field, i), "options");
            for (int j = 0; j < ladder[i].Options.Length; j++)
            {
                string at = Item(optionsField, j);
                string option = ladder[i].Options[j];
                if (ladder[i].Choice == LadderChoice.Talent)
                {
                    ClassJson.NeedRecord<TalentDefinition>(set, File, at, option, TalentsKind.File);
                }
                else
                {
                    ClassJson.NeedRecord<SubclassDefinition>(set, File, at, option, SubclassesKind.File);
                }
            }
        }
    }

    private static void NeedRecords<T>(ContentSet set, string field, ImmutableArray<string> ids, string file)
        where T : ContentRecord
    {
        for (int i = 0; i < ids.Length; i++)
        {
            ClassJson.NeedRecord<T>(set, File, Item(field, i), ids[i], file);
        }
    }

    private static ClassDefinition ReadClass(ContentFile file, string at, ClassDto c)
    {
        string id = ItemsKind.PrefixedId(file, Member(at, "id"), c.Id, "class.");
        var wave = ClassJson.Wave(file, Member(at, "wave"), c.Wave);
        var complexity = ParseLowerEnum<ClassComplexity>(file, Member(at, "complexity"), c.Complexity);
        var mainAbility = ParseLowerEnum<Ability>(file, Member(at, "mainAbility"), c.MainAbility);
        var array = ReadArray(file, Member(at, "suggestedArray"), c.SuggestedArray);

        string tierField = Member(at, "hpTier");
        var tier = ParseLowerEnum<HpTier>(file, tierField, c.HpTier);
        if (tier == HpTier.Table)
        {
            throw Fail(tierField, "a class has an HP tier; table HP is a monster's.");
        }

        var save = ParseLowerEnum<Save>(file, Member(at, "trainedSave"), c.TrainedSave);
        var ceiling = ParseLowerEnum<ArmourTraining>(file, Member(at, "armourTrainingCeiling"), c.ArmourTrainingCeiling);
        var shieldTraining = ParseLowerEnum<ShieldTraining>(file, Member(at, "shieldTraining"), c.ShieldTraining);

        string armourField = Member(at, "armourTraining");
        var armour = ParseLowerEnum<ArmourTraining>(file, armourField, c.ArmourTraining);
        if (armour > ceiling)
        {
            throw Fail(
                armourField,
                $"the starting training {ClassJson.Token(armour)} is above the ceiling {ClassJson.Token(ceiling)} (AR 17.1 rule 16).");
        }

        string shieldsField = Member(at, "shields");
        bool shields = Need(file, shieldsField, c.Shields);
        if (shields && shieldTraining == ShieldTraining.Never)
        {
            throw Fail(shieldsField, "the class never trains shields (AR 17.1 rule 16).");
        }

        string weaponsField = Member(at, "weaponTraining");
        var weapons = Need(file, weaponsField, c.WeaponTraining);
        var simple = ReadScope(file, Member(weaponsField, "simple"), weapons.Simple);
        var martial = ReadScope(file, Member(weaponsField, "martial"), weapons.Martial);

        var skillList = ReadEnums<Skill>(file, Member(at, "skillList"), c.SkillList);
        string countField = Member(at, "skillCount");
        int skillCount = Need(file, countField, c.SkillCount);
        if (skillCount < 1 || skillCount > skillList.Length)
        {
            throw Fail(countField, $"the count is {Text(skillCount)}; it is 1 to the list's {Text(skillList.Length)}.");
        }

        var pools = ClassJson.Ids(file, Member(at, "pools"), c.Pools, "pool.");
        var stances = ClassJson.Ids(file, Member(at, "stances"), c.Stances, "stance.");
        return new ClassDefinition(
            file.Name,
            id,
            wave,
            complexity,
            mainAbility,
            array,
            tier,
            save,
            ceiling,
            shieldTraining,
            armour,
            shields,
            simple,
            martial,
            skillList,
            skillCount,
            pools,
            stances,
            ReadPicks(file, Member(at, "creationPicks"), c.CreationPicks, skillList, skillCount, stances),
            ReadGrants(file, Member(at, "grants"), c.Grants),
            ClassFeatures.Read(file, Member(at, "features"), c.Features, pools),
            ReadLadder(file, Member(at, "ladder"), c.Ladder),
            ReadEnums<DamageType>(file, Member(at, "fallbackDamageTypes"), c.FallbackDamageTypes),
            c.HewUseCap is null ? [] : ClassLevels.ByLevel(file, Member(at, "hewUseCap"), c.HewUseCap),
            ClassJson.MechanicIds(file, Member(at, "level1MechanicIds"), c.Level1MechanicIds));
    }

    private static Abilities ReadArray(ContentFile file, string field, ArrayDto? dto)
    {
        var a = Need(file, field, dto);
        var array = new Abilities(
            Need(file, Member(field, "strength"), a.Strength),
            Need(file, Member(field, "dexterity"), a.Dexterity),
            Need(file, Member(field, "constitution"), a.Constitution),
            Need(file, Member(field, "intelligence"), a.Intelligence),
            Need(file, Member(field, "wisdom"), a.Wisdom),
            Need(file, Member(field, "presence"), a.Presence));

        // Six scores against six numbers: each score takes its number out, so nothing is left only if they are the same.
        var left = Spread;
        foreach (var ability in Enum.GetValues<Ability>())
        {
            left = left.Remove(array[ability]);
        }

        return left.IsEmpty
            ? array
            : throw Fail(field, "the array is not the creation spread +3, +2, +1, +1, 0, -1 (stat model 5.1).");
    }

    private static WeaponTrainingScope ReadScope(ContentFile file, string field, string? s) =>
        RuleString(file, field, s) switch
        {
            "all" => WeaponTrainingScope.All,
            "none" => WeaponTrainingScope.None,
            var other => throw Fail(
                field, $"\"{other}\" is not \"all\" or \"none\"; filter expressions arrive with the first class that needs one (M2)."),
        };

    // A required list of distinct tokens, not empty.
    private static ImmutableArray<T> ReadEnums<T>(ContentFile file, string field, string?[]? items)
        where T : struct, Enum
    {
        var values = ClassJson.Enums<T>(file, field, Need(file, field, items));
        return values.IsEmpty ? throw Fail(field, "the list is empty.") : ClassJson.Distinct(file, field, values);
    }

    private static CreationPicks ReadPicks(
        ContentFile file,
        string at,
        PicksDto? dto,
        ImmutableArray<Skill> skillList,
        int skillCount,
        ImmutableArray<string> stances)
    {
        var picks = Need(file, at, dto);
        string skillsField = Member(at, "skills");
        var skills = ClassJson.Enums<Skill>(file, skillsField, Need(file, skillsField, picks.Skills));
        if (skills.Length != skillCount)
        {
            throw Fail(skillsField, $"the default picks {Text(skills.Length)} skills; the class picks {Text(skillCount)}.");
        }

        for (int i = 0; i < skills.Length; i++)
        {
            if (!skillList.Contains(skills[i]) || (i > 0 && skills[i] <= skills[i - 1]))
            {
                throw Fail(
                    Item(skillsField, i),
                    $"{ClassJson.Token(skills[i])} is not in the class's skillList, or is out of skill order.");
            }
        }

        string stanceField = Member(at, "stance");
        string stance = Id(file, stanceField, picks.Stance).Value;
        return stances.Contains(stance)
            ? new CreationPicks(skills, stance)
            : throw Fail(stanceField, $"\"{stance}\" is not one of the class's stances.");
    }

    private static ImmutableArray<ClassGrant> ReadGrants(ContentFile file, string field, GrantDto?[]? items)
    {
        var rows = Need(file, field, items);
        var grants = ImmutableArray.CreateBuilder<ClassGrant>(rows.Length);
        for (int i = 0; i < rows.Length; i++)
        {
            string at = Item(field, i);
            var row = Need(file, at, rows[i]);
            string levelField = Member(at, "level");
            int level = ClassJson.Level(file, levelField, row.Level);
            if (i > 0 && level <= grants[i - 1].Level)
            {
                throw Fail(levelField, "the grants are in rising level order, one row per level.");
            }

            string abilitiesField = Member(at, "abilities");
            var abilities = ClassJson.Distinct(file, abilitiesField, ReadIds(file, abilitiesField, row.Abilities));
            for (int j = 1; j < abilities.Length; j++)
            {
                if (string.CompareOrdinal(abilities[j - 1], abilities[j]) > 0)
                {
                    throw Fail(Item(abilitiesField, j), $"\"{abilities[j]}\" is out of ordinal order.");
                }
            }

            // A unit holds every row's abilities as one list of distinct ids (Classes.GrantsThrough).
            for (int j = 0; j < abilities.Length; j++)
            {
                foreach (var before in grants)
                {
                    if (before.Abilities.Contains(abilities[j], StringComparer.Ordinal))
                    {
                        throw Fail(
                            Item(abilitiesField, j), $"\"{abilities[j]}\" is already granted at level {Text(before.Level)}.");
                    }
                }
            }

            grants.Add(new ClassGrant(level, abilities));
        }

        return grants.MoveToImmutable();
    }

    // Ability ids have no common prefix, so ClassJson.Ids does not read them.
    private static ImmutableArray<string> ReadIds(ContentFile file, string field, string?[]? items)
    {
        var rows = Need(file, field, items);
        var ids = ImmutableArray.CreateBuilder<string>(rows.Length);
        for (int i = 0; i < rows.Length; i++)
        {
            ids.Add(Id(file, Item(field, i), rows[i]).Value);
        }

        return ids.MoveToImmutable();
    }

    private static ImmutableArray<LadderRow> ReadLadder(ContentFile file, string field, LadderDto?[]? items)
    {
        var rows = Need(file, field, items);
        if (rows.Length != ClassLevels.Built)
        {
            throw Fail(
                field, $"the ladder has {Text(rows.Length)} rows; it has one for each level 1 to {Text(ClassLevels.Built)}.");
        }

        var ladder = ImmutableArray.CreateBuilder<LadderRow>(rows.Length);
        for (int i = 0; i < rows.Length; i++)
        {
            string at = Item(field, i);
            ladder.Add(ReadLadderRow(file, at, i, Need(file, at, rows[i])));
        }

        return ladder.MoveToImmutable();
    }

    private static LadderRow ReadLadderRow(ContentFile file, string at, int index, LadderDto r)
    {
        string levelField = Member(at, "level");
        int level = Need(file, levelField, r.Level);
        if (level != index + 1)
        {
            throw Fail(levelField, $"the level is {Text(level)}; row {Text(index)} is level {Text(index + 1)}.");
        }

        string choiceField = Member(at, "choice");
        var choice = ParseLowerEnum<LadderChoice>(file, choiceField, r.Choice);
        bool creation = choice == LadderChoice.CreationPicks;
        if (creation != (level == 1))
        {
            throw Fail(choiceField, "level 1, and only level 1, has the creation picks.");
        }

        if ((choice == LadderChoice.Subclass) != (level == ClassFeatures.SubclassLevel))
        {
            throw Fail(choiceField, $"a subclass is chosen at level {Text(ClassFeatures.SubclassLevel)}, and only there.");
        }

        // The creation row lists no option, so the prefix its options would need does not matter.
        string optionsField = Member(at, "options");
        var options = r.Options is null
            ? ImmutableArray<string>.Empty
            : ClassJson.Ids(file, optionsField, r.Options, choice == LadderChoice.Subclass ? "subclass." : "talent.");
        if (options.IsEmpty != creation)
        {
            throw Fail(optionsField, "a talent or subclass row lists its options; the creation row lists none.");
        }

        string recommendedField = Member(at, "recommended");
        string? recommended = r.Recommended is null ? null : Id(file, recommendedField, r.Recommended).Value;
        if (recommended is null ? !creation : !options.Contains(recommended))
        {
            throw Fail(recommendedField, "the recommended option is one of the row's options.");
        }

        return new LadderRow(level, choice, options, recommended);
    }

    private static ContentLoadException Fail(string field, string problem) => new(File, field, problem);

    private static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);

    private sealed class ClassesDto
    {
        [JsonPropertyName("classes")] public ClassDto?[]? Classes { get; set; }
    }

    private sealed class ClassDto
    {
        [JsonPropertyName("id")] public string? Id { get; set; }
        [JsonPropertyName("wave")] public string? Wave { get; set; }
        [JsonPropertyName("complexity")] public string? Complexity { get; set; }
        [JsonPropertyName("mainAbility")] public string? MainAbility { get; set; }
        [JsonPropertyName("suggestedArray")] public ArrayDto? SuggestedArray { get; set; }
        [JsonPropertyName("hpTier")] public string? HpTier { get; set; }
        [JsonPropertyName("trainedSave")] public string? TrainedSave { get; set; }
        [JsonPropertyName("armourTrainingCeiling")] public string? ArmourTrainingCeiling { get; set; }
        [JsonPropertyName("shieldTraining")] public string? ShieldTraining { get; set; }
        [JsonPropertyName("armourTraining")] public string? ArmourTraining { get; set; }
        [JsonPropertyName("shields")] public bool? Shields { get; set; }
        [JsonPropertyName("weaponTraining")] public WeaponTrainingDto? WeaponTraining { get; set; }
        [JsonPropertyName("skillList")] public string?[]? SkillList { get; set; }
        [JsonPropertyName("skillCount")] public int? SkillCount { get; set; }
        [JsonPropertyName("pools")] public string?[]? Pools { get; set; }
        [JsonPropertyName("stances")] public string?[]? Stances { get; set; }
        [JsonPropertyName("creationPicks")] public PicksDto? CreationPicks { get; set; }
        [JsonPropertyName("grants")] public GrantDto?[]? Grants { get; set; }
        [JsonPropertyName("features")] public FeatureDto?[]? Features { get; set; }
        [JsonPropertyName("ladder")] public LadderDto?[]? Ladder { get; set; }
        [JsonPropertyName("fallbackDamageTypes")] public string?[]? FallbackDamageTypes { get; set; }
        [JsonPropertyName("hewUseCap")] public ByLevelDto? HewUseCap { get; set; }
        [JsonPropertyName("level1MechanicIds")] public string?[]? Level1MechanicIds { get; set; }
    }

    private sealed class ArrayDto
    {
        [JsonPropertyName("strength")] public int? Strength { get; set; }
        [JsonPropertyName("dexterity")] public int? Dexterity { get; set; }
        [JsonPropertyName("constitution")] public int? Constitution { get; set; }
        [JsonPropertyName("intelligence")] public int? Intelligence { get; set; }
        [JsonPropertyName("wisdom")] public int? Wisdom { get; set; }
        [JsonPropertyName("presence")] public int? Presence { get; set; }
    }

    private sealed class WeaponTrainingDto
    {
        [JsonPropertyName("simple")] public string? Simple { get; set; }
        [JsonPropertyName("martial")] public string? Martial { get; set; }
    }

    private sealed class PicksDto
    {
        [JsonPropertyName("skills")] public string?[]? Skills { get; set; }
        [JsonPropertyName("stance")] public string? Stance { get; set; }
    }

    private sealed class GrantDto
    {
        [JsonPropertyName("level")] public int? Level { get; set; }
        [JsonPropertyName("abilities")] public string?[]? Abilities { get; set; }
    }

    private sealed class LadderDto
    {
        [JsonPropertyName("level")] public int? Level { get; set; }
        [JsonPropertyName("choice")] public string? Choice { get; set; }
        [JsonPropertyName("options")] public string?[]? Options { get; set; }
        [JsonPropertyName("recommended")] public string? Recommended { get; set; }
    }
}
