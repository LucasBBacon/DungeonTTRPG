using System;
using System.Collections.Immutable;
using System.Linq;
using System.Text.Json.Serialization;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Dungeon.Core.Validation;
using static Dungeon.Core.Content.ContentJson;

namespace Dungeon.Core.MonsterModel;

/// <summary>
/// The monster records, <c>monsters/monsters.json</c> (ENM 5.1, 19.1). <c>speed</c> is 6 and <c>size</c> medium when absent, an
/// absent ability is 0, and <c>armour</c>, <c>loadout</c>, <c>reaction</c> and <c>family</c> may be absent; every other key is
/// required, and no other is allowed. A record is read in the order of its type, but with its gear and its at-wills before its
/// attacks. Each has its name in <c>strings/en.json</c>, at <c>&lt;id&gt;.name</c>.
/// </summary>
public sealed class MonstersKind : ContentKind, INamedRecordSource
{
    /// <summary>The file name.</summary>
    public const string File = "monsters/monsters.json";

    private const string RecordsPath = "$.monsters";
    private const int MaxShift = 2;
    private const int MaxHp = 10_000;
    private const int MaxSkills = 2;
    private const int DefaultSpeed = 6;
    private const int MinSpeed = 3;
    private const int MaxSpeed = 8;

    // The skills a monster may be trained in (ENM 5.1).
    private static readonly ImmutableArray<Skill> MonsterSkills =
        [Skill.Perception, Skill.Stealth, Skill.Athletics, Skill.Acrobatics, Skill.Intimidation];

    // Closed lists until M2-11 has theme records: a misspelt theme or family would load otherwise.
    private static readonly ImmutableArray<string> BuiltThemes = ["theme.kennel_wood"];
    private static readonly ImmutableArray<string> BuiltFamilies = ["hound"];

    /// <inheritdoc />
    public override string FileName => File;

    /// <inheritdoc />
    public override string ArrayName => "monsters";

    /// <inheritdoc />
    public override bool IdsAreContentIds => true;

    /// <inheritdoc />
    /// <remarks>Generation is to place monsters by their cost, which their level and rank decide (ENM 10.1, M1-31).</remarks>
    public override bool ReadByGeneration => true;

    /// <inheritdoc />
    public override ImmutableArray<ContentRecord> Read(ContentFile file)
    {
        var rows = Need(file, RecordsPath, ContentJson.Read<MonstersDto>(file).Monsters);
        var result = ImmutableArray.CreateBuilder<ContentRecord>(rows.Length);
        for (int i = 0; i < rows.Length; i++)
        {
            string at = Item(RecordsPath, i);
            result.Add(Monster(file, at, Need(file, at, rows[i])));
        }

        return result.MoveToImmutable();
    }

    /// <inheritdoc />
    public override void Resolve(ContentSet set)
    {
        var rows = set.RecordsIn(FileName);
        for (int i = 0; i < rows.Length; i++)
        {
            ClassJson.NeedString(set, FileName, Member(Item(RecordsPath, i), "id"), rows[i].Id + ".name", StringField.Name);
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
            names.Add(ClassJson.Named(set, FileName, Item(RecordsPath, i), rows[i].Id, "enemy type"));
        }

        return names.MoveToImmutable();
    }

    // The order of the reads decides which fault of a record is named.
    private static MonsterDefinition Monster(ContentFile file, string at, MonsterDto m)
    {
        string id = ItemsKind.PrefixedId(file, Member(at, "id"), m.Id, "monster.");

        string levelField = Member(at, "nativeLevel");
        int level = Within(file, levelField, Need(file, levelField, m.NativeLevel), "level", UnitStats.MinLevel, UnitStats.MaxLevel);
        var (shiftMin, shiftMax) = Shift(file, Member(at, "levelShift"), m.LevelShift, level);
        var role = ParseLowerEnum<MonsterRole>(file, Member(at, "role"), m.Role);
        var rank = ParseLowerEnum<UnitRank>(file, Member(at, "rank"), m.Rank);

        var abilities = Scores(file, Member(at, "abilities"), m.Abilities);
        var main = ParseLowerEnum<Ability>(file, Member(at, "main"), m.Main);
        string secondaryField = Member(at, "secondary");
        var secondary = ParseLowerEnum<Ability>(file, secondaryField, m.Secondary);
        if (secondary == main)
        {
            throw new ContentLoadException(file.Name, secondaryField, "the main ability and the secondary one are two abilities.");
        }

        var dexSlot = DexSlot(file, Member(at, "dexSlot"), m.DexSlot, main, secondary);

        int hp = Hp(file, Member(at, "hp"), m.Hp, rank);
        var save = ParseLowerEnum<Save>(file, Member(at, "trainedSave"), m.TrainedSave);
        var skills = Skills(file, Member(at, "skills"), m.Skills);
        int speed = Within(file, Member(at, "speed"), m.Speed ?? DefaultSpeed, "speed", MinSpeed, MaxSpeed, " before armour (ENM 5.1)");
        var size = m.Size is null ? UnitSize.Medium : ParseLowerEnum<UnitSize>(file, Member(at, "size"), m.Size);

        var loadout = Loadout(file, Member(at, "loadout"), m.Loadout, armed: Need(file, Member(at, "armed"), m.Armed));
        int? naturalArmour = NaturalArmour(file, Member(at, "armour"), m.Armour, loadout);
        var atWills = ClassJson.Ids(file, Member(at, "atWills"), m.AtWills, prefix: "");
        string? reaction = m.Reaction is null ? null : Id(file, Member(at, "reaction"), m.Reaction).Value;
        var attacks = Attacks(file, Member(at, "attacks"), m.Attacks);

        return new MonsterDefinition(
            file.Name,
            id,
            level,
            shiftMin,
            shiftMax,
            role,
            rank,
            abilities,
            main,
            secondary,
            dexSlot,
            hp,
            save,
            skills,
            speed,
            size,
            naturalArmour,
            attacks,
            atWills,
            reaction,
            loadout,
            ParseLowerEnum<MonsterBehaviour>(file, Member(at, "behaviour"), m.Behaviour),
            ParseLowerEnum<MonsterMorale>(file, Member(at, "morale"), m.Morale),
            Themes(file, Member(at, "themes"), m.Themes),
            m.Family is null ? null : Built(file, Member(at, "family"), m.Family, "family", BuiltFamilies));
    }

    private static (int Min, int Max) Shift(ContentFile file, string field, int?[]? values, int level)
    {
        var array = Need(file, field, values);
        if (array.Length != 2)
        {
            throw new ContentLoadException(file.Name, field, "a shift is its lowest and its highest, as [-1, 1].");
        }

        string at = Item(field, 0);
        int min = Need(file, at, array[0]);
        if (min < -MaxShift || min > 0 || level + min < UnitStats.MinLevel)
        {
            throw new ContentLoadException(
                file.Name,
                at,
                $"the lowest shift is {min}; it is -{MaxShift} to 0, and the level stays at least {UnitStats.MinLevel} (ENM 7.3).");
        }

        at = Item(field, 1);
        int max = Need(file, at, array[1]);
        if (max < 0 || max > MaxShift || level + max > UnitStats.MaxLevel)
        {
            throw new ContentLoadException(
                file.Name,
                at,
                $"the highest shift is {max}; it is 0 to {MaxShift}, and the level stays at most {UnitStats.MaxLevel} (ENM 7.3).");
        }

        return (min, max);
    }

    private static Abilities Scores(ContentFile file, string field, AbilitiesDto? dto)
    {
        var scores = Need(file, field, dto);
        return new Abilities(
            Score(Ability.Strength, scores.Strength),
            Score(Ability.Dexterity, scores.Dexterity),
            Score(Ability.Constitution, scores.Constitution),
            Score(Ability.Intelligence, scores.Intelligence),
            Score(Ability.Wisdom, scores.Wisdom),
            Score(Ability.Presence, scores.Presence));

        int Score(Ability ability, int? value) =>
            Within(file, Member(field, ClassJson.Token(ability)), value ?? 0, "ability", UnitStats.MinAbility, UnitStats.MaxAbility);
    }

    // The record writes the slot out, for its reader; main and secondary decide it.
    private static SpreadSlot DexSlot(ContentFile file, string field, string? text, Ability main, Ability secondary)
    {
        var written = ParseLowerEnum<SpreadSlot>(file, field, text);
        var slot = main == Ability.Dexterity ? SpreadSlot.Main
            : secondary == Ability.Dexterity ? SpreadSlot.Secondary
            : SpreadSlot.Other;
        return written == slot
            ? slot
            : throw new ContentLoadException(
                file.Name,
                field,
                $"main and secondary make Dexterity's slot {ClassJson.Token(slot)}, not {ClassJson.Token(written)} (AR 12.2).");
    }

    private static int Hp(ContentFile file, string field, int? value, UnitRank rank)
    {
        int hp = Need(file, field, value);
        if (rank == UnitRank.Minion && hp != 1)
        {
            throw new ContentLoadException(file.Name, field, $"a minion has 1 HP, not {hp} (ENM 7.1).");
        }

        if (hp < 1)
        {
            throw new ContentLoadException(file.Name, field, $"the HP is {hp}; it is at least 1.");
        }

        return hp <= MaxHp ? hp : throw new ContentLoadException(file.Name, field, $"the HP is {hp}; it is at most {MaxHp}.");
    }

    // In the enum's order, as UnitStats wants them.
    private static ImmutableArray<Skill> Skills(ContentFile file, string field, string?[]? items)
    {
        var skills = ClassJson.Enums<Skill>(file, field, Need(file, field, items));
        for (int i = 0; i < skills.Length; i++)
        {
            if (!MonsterSkills.Contains(skills[i]))
            {
                throw new ContentLoadException(
                    file.Name, Item(field, i), $"a monster is not trained in {ClassJson.Token(skills[i])} (ENM 5.1).");
            }
        }

        skills = ClassJson.Distinct(file, field, skills);
        return skills.Length <= MaxSkills
            ? [.. Enum.GetValues<Skill>().Where(s => skills.Contains(s))]
            : throw new ContentLoadException(
                file.Name, field, $"there are {skills.Length} skills; a monster has at most {MaxSkills} (ENM 5.1).");
    }

    private static MonsterLoadout? Loadout(ContentFile file, string field, LoadoutDto? dto, bool armed)
    {
        if (dto is null && !armed)
        {
            return null;
        }

        var gear = Need(file, field, dto);
        return new MonsterLoadout(
            ItemsKind.PrefixedId(file, Member(field, "mainHand"), gear.MainHand, "item."),
            Optional("offHand", gear.OffHand),
            Optional("spare", gear.Spare),
            Optional("armour", gear.Armour));

        string? Optional(string key, string? id) => id is null ? null : ItemsKind.PrefixedId(file, Member(field, key), id, "item.");
    }

    private static int? NaturalArmour(ContentFile file, string field, ArmourDto? dto, MonsterLoadout? loadout)
    {
        if (dto is null)
        {
            return null;
        }

        string at = Member(field, "natural");
        int offset = Within(
            file, at, Need(file, at, dto.Natural), "offset", Armour.NaturalOffsetMin, Armour.NaturalOffsetMax, " (AR 12.1)");
        return loadout?.Armour is null
            ? offset
            : throw new ContentLoadException(
                file.Name, field, "the loadout has armour; a monster has natural armour or wears some, not both (AR 12.1).");
    }

    private static ImmutableArray<MonsterAttack> Attacks(ContentFile file, string field, AttackDto?[]? dtos)
    {
        var array = Need(file, field, dtos);
        var attacks = ImmutableArray.CreateBuilder<MonsterAttack>(array.Length);
        for (int i = 0; i < array.Length; i++)
        {
            string at = Item(field, i);
            attacks.Add(Attack(file, at, Need(file, at, array[i])));
        }

        return attacks.MoveToImmutable();
    }

    private static MonsterAttack Attack(ContentFile file, string at, AttackDto a)
    {
        string ability = Id(file, Member(at, "ability"), a.Ability).Value;
        int flat = Need(file, Member(at, "flat"), a.Flat);
        if (!ability.StartsWith(MonsterWeapons.NaturalPrefix, StringComparison.Ordinal))
        {
            return new MonsterAttack(ability, flat, ParseLowerEnum<MonsterWeapon>(file, Member(at, "item"), a.Item), Natural: null);
        }

        string field = Member(at, "natural");
        var natural = Need(file, field, a.Natural);
        var type = ParseLowerEnum<DamageType>(file, Member(field, "type"), natural.Type);
        int reach = Need(file, Member(field, "reach"), natural.Reach);
        return new MonsterAttack(ability, flat, Item: null, new NaturalAttack(type, reach));
    }

    private static ImmutableArray<string> Themes(ContentFile file, string field, string?[]? items)
    {
        var themes = ClassJson.Ids(file, field, items, prefix: "theme.");
        if (themes.IsEmpty)
        {
            throw new ContentLoadException(file.Name, field, "the list is empty; a monster has a theme.");
        }

        for (int i = 0; i < themes.Length; i++)
        {
            Built(file, Item(field, i), themes[i], "theme", BuiltThemes);
        }

        return themes;
    }

    // An id of the closed list built.
    private static string Built(ContentFile file, string field, string text, string what, ImmutableArray<string> built)
    {
        string id = Id(file, field, text).Value;
        return built.Contains(id, StringComparer.Ordinal)
            ? id
            : throw new ContentLoadException(
                file.Name, field, $"unknown {what} \"{id}\"; the built ones are {string.Join(", ", built)}.");
    }

    // A number from min to max; note ends the sentence that refuses another.
    private static int Within(ContentFile file, string field, int value, string what, int min, int max, string note = "") =>
        value >= min && value <= max
            ? value
            : throw new ContentLoadException(file.Name, field, $"the {what} is {value}; it is {min} to {max}{note}.");

    private sealed class MonstersDto
    {
        [JsonPropertyName("monsters")] public MonsterDto?[]? Monsters { get; set; }
    }

    private sealed class MonsterDto
    {
        [JsonPropertyName("id")] public string? Id { get; set; }
        [JsonPropertyName("nativeLevel")] public int? NativeLevel { get; set; }
        [JsonPropertyName("levelShift")] public int?[]? LevelShift { get; set; }
        [JsonPropertyName("role")] public string? Role { get; set; }
        [JsonPropertyName("rank")] public string? Rank { get; set; }
        [JsonPropertyName("abilities")] public AbilitiesDto? Abilities { get; set; }
        [JsonPropertyName("main")] public string? Main { get; set; }
        [JsonPropertyName("secondary")] public string? Secondary { get; set; }
        [JsonPropertyName("dexSlot")] public string? DexSlot { get; set; }
        [JsonPropertyName("hp")] public int? Hp { get; set; }
        [JsonPropertyName("trainedSave")] public string? TrainedSave { get; set; }
        [JsonPropertyName("skills")] public string?[]? Skills { get; set; }
        [JsonPropertyName("speed")] public int? Speed { get; set; }
        [JsonPropertyName("size")] public string? Size { get; set; }
        [JsonPropertyName("armour")] public ArmourDto? Armour { get; set; }
        [JsonPropertyName("attacks")] public AttackDto?[]? Attacks { get; set; }
        [JsonPropertyName("atWills")] public string?[]? AtWills { get; set; }
        [JsonPropertyName("reaction")] public string? Reaction { get; set; }
        [JsonPropertyName("armed")] public bool? Armed { get; set; }
        [JsonPropertyName("loadout")] public LoadoutDto? Loadout { get; set; }
        [JsonPropertyName("behaviour")] public string? Behaviour { get; set; }
        [JsonPropertyName("morale")] public string? Morale { get; set; }
        [JsonPropertyName("themes")] public string?[]? Themes { get; set; }
        [JsonPropertyName("family")] public string? Family { get; set; }
    }

    private sealed class AbilitiesDto
    {
        [JsonPropertyName("strength")] public int? Strength { get; set; }
        [JsonPropertyName("dexterity")] public int? Dexterity { get; set; }
        [JsonPropertyName("constitution")] public int? Constitution { get; set; }
        [JsonPropertyName("intelligence")] public int? Intelligence { get; set; }
        [JsonPropertyName("wisdom")] public int? Wisdom { get; set; }
        [JsonPropertyName("presence")] public int? Presence { get; set; }
    }

    private sealed class ArmourDto
    {
        [JsonPropertyName("natural")] public int? Natural { get; set; }
    }

    private sealed class AttackDto
    {
        [JsonPropertyName("ability")] public string? Ability { get; set; }
        [JsonPropertyName("item")] public string? Item { get; set; }
        [JsonPropertyName("natural")] public NaturalDto? Natural { get; set; }
        [JsonPropertyName("flat")] public int? Flat { get; set; }
    }

    private sealed class NaturalDto
    {
        [JsonPropertyName("type")] public string? Type { get; set; }
        [JsonPropertyName("reach")] public int? Reach { get; set; }
    }

    private sealed class LoadoutDto
    {
        [JsonPropertyName("mainHand")] public string? MainHand { get; set; }
        [JsonPropertyName("offHand")] public string? OffHand { get; set; }
        [JsonPropertyName("spare")] public string? Spare { get; set; }
        [JsonPropertyName("armour")] public string? Armour { get; set; }
    }
}
