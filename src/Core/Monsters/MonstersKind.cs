using System;
using System.Collections.Immutable;
using System.Linq;
using System.Text.Json;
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
/// absent ability is 0, and <c>armour</c>, <c>reaction</c> and <c>family</c> may be absent. An armed monster has a
/// <c>loadout</c> and an unarmed one has none. Every other key is required, and no other is allowed. A record is read in the order of its type, but with its gear and its at-wills before its
/// attacks. Each has its name in <c>strings/en.json</c>, at <c>&lt;id&gt;.name</c>. A field or a value of the design that no code
/// reads yet is refused by name, with the step it arrives with.
/// </summary>
public sealed class MonstersKind : ContentKind, INamedRecordSource
{
    /// <summary>The file name.</summary>
    public const string File = "monsters/monsters.json";

    private const string RecordsPath = "$.monsters";
    private const int MaxShift = 2;
    private const int MaxHp = 10_000;
    private const int MaxFlat = 1000;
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

    // The values of the design that a later step brings, each under the key that is to hold it.
    private static readonly ImmutableArray<(string Key, string Value, string Step)> LaterValues =
        [
            ("rank", "boss", "M1-24"),
            ("rank", "elite", "M2-10"),
            ("role", "skirmisher", "M2-10"),
            ("role", "leader", "M2-10"),
            ("role", "hinderer", "M2-10"),
            ("role", "lurker", "M2-10"),
            ("item", "offHand", "M2-10"),
            ("behaviour", "boss", "M1-24"),
            ("behaviour", "automaton", "M2-10"),
            ("behaviour", "raider", "M2-10"),
            ("behaviour", "protector", "M2-10"),
            ("behaviour", "disruptor", "M2-10"),
            ("behaviour", "commander", "M2-10"),
            ("behaviour", "stalker", "M2-10"),
            ("behaviour", "ambusher", "M2-10"),
            ("behaviour", "opportunist", "M2-10"),
            ("behaviour", "sentinel", "M2-10"),
            ("morale", "fearless", "M1-24"),
            ("morale", "steady", "M2-10"),
        ];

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
        LaterFields(file, at, m);

        string levelField = Member(at, "nativeLevel");
        int level = Within(file, levelField, Need(file, levelField, m.NativeLevel), "level", UnitStats.MinLevel, UnitStats.MaxLevel);
        var (shiftMin, shiftMax) = Shift(file, Member(at, "levelShift"), m.LevelShift, level);
        var role = BuiltValue<MonsterRole>(file, at, "role", m.Role);
        var rank = BuiltValue<UnitRank>(file, at, "rank", m.Rank);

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
        var attacks = Attacks(file, Member(at, "attacks"), m.Attacks, atWills, loadout);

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
            BuiltValue<MonsterBehaviour>(file, at, "behaviour", m.Behaviour),
            BuiltValue<MonsterMorale>(file, at, "morale", m.Morale),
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
        if (!armed)
        {
            return dto is null
                ? null
                : throw new ContentLoadException(file.Name, field, "an unarmed monster has no gear (ENM 15.2).");
        }

        var gear = Need(file, field, dto);
        Later(file, field, "carried", gear.Carried, "M1-33");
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

        Later(file, field, "metal", dto.Metal, "the rust rule");
        string at = Member(field, "natural");
        int offset = Within(
            file, at, Need(file, at, dto.Natural), "offset", Armour.NaturalOffsetMin, Armour.NaturalOffsetMax, " (AR 12.1)");
        return loadout?.Armour is null
            ? offset
            : throw new ContentLoadException(
                file.Name, field, "the loadout has armour; a monster has natural armour or wears some, not both (AR 12.1).");
    }

    private static ImmutableArray<MonsterAttack> Attacks(
        ContentFile file, string field, AttackDto?[]? dtos, ImmutableArray<string> atWills, MonsterLoadout? loadout)
    {
        var array = Need(file, field, dtos);
        if (array.Length == 0)
        {
            throw new ContentLoadException(file.Name, field, "the list is empty; a monster has an attack.");
        }

        var attacks = ImmutableArray.CreateBuilder<MonsterAttack>(array.Length);
        for (int i = 0; i < array.Length; i++)
        {
            string at = Item(field, i);
            var attack = Attack(file, at, Need(file, at, array[i]), atWills, loadout);
            if (attacks.Any(a => string.Equals(a.Ability, attack.Ability, StringComparison.Ordinal)))
            {
                throw new ContentLoadException(file.Name, Member(at, "ability"), $"\"{attack.Ability}\" appears twice.");
            }

            attacks.Add(attack);
        }

        return attacks.MoveToImmutable();
    }

    private static MonsterAttack Attack(
        ContentFile file, string at, AttackDto a, ImmutableArray<string> atWills, MonsterLoadout? loadout)
    {
        string abilityField = Member(at, "ability");
        string ability = Id(file, abilityField, a.Ability).Value;
        if (!atWills.Contains(ability, StringComparer.Ordinal))
        {
            throw new ContentLoadException(file.Name, abilityField, $"\"{ability}\" is not one of the monster's at-wills.");
        }

        int flat = Flat(file, Member(at, "flat"), a.Flat);
        bool natural = ability.StartsWith(MonsterWeapons.NaturalPrefix, StringComparison.Ordinal);
        if (natural ? a.Item is not null : a.Natural is not null)
        {
            throw new ContentLoadException(
                file.Name,
                Member(at, natural ? "item" : "natural"),
                $"an attack has a natural block exactly when its ability's id starts with \"{MonsterWeapons.NaturalPrefix}\", and a weapon otherwise (W 17.10).");
        }

        return natural
            ? new MonsterAttack(ability, flat, Item: null, Natural(file, Member(at, "natural"), a.Natural))
            : new MonsterAttack(ability, flat, Weapon(file, at, a.Item, loadout), Natural: null);
    }

    private static int Flat(ContentFile file, string field, int? value)
    {
        int flat = Need(file, field, value);
        if (!MonsterWeapons.FlatOk(flat))
        {
            throw new ContentLoadException(
                file.Name, field, $"the flat is {flat}; a monster's flat is at least 0 (W 21.1 rule 6).");
        }

        return flat <= MaxFlat
            ? flat
            : throw new ContentLoadException(file.Name, field, $"the flat is {flat}; a monster's flat is at most {MaxFlat}.");
    }

    private static NaturalAttack Natural(ContentFile file, string field, NaturalDto? dto)
    {
        var natural = Need(file, field, dto);
        var type = ParseLowerEnum<DamageType>(file, Member(field, "type"), natural.Type);
        string at = Member(field, "reach");
        return new NaturalAttack(type, Within(file, at, Need(file, at, natural.Reach), "reach", 1, WeaponsTuning.Default.ReachMax));
    }

    // The weapon of the loadout that an attack is made with.
    private static MonsterWeapon Weapon(ContentFile file, string at, string? text, MonsterLoadout? loadout)
    {
        var weapon = BuiltValue<MonsterWeapon>(file, at, "item", text);
        return loadout?[weapon] is null
            ? throw new ContentLoadException(
                file.Name, Member(at, "item"), $"the monster has no {ClassJson.Token(weapon)} weapon in its loadout.")
            : weapon;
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

    private static void LaterFields(ContentFile file, string at, MonsterDto m)
    {
        Later(file, at, "limited", m.Limited, "M1-23");
        Later(file, at, "bonus", m.Bonus, "M1-23");
        Later(file, at, "signature", m.Signature, "M1-24");
        Later(file, at, "notableSlot", m.NotableSlot, "M1-33");
        Later(file, at, "concentrates", m.Concentrates, "M2-10");
        Later(file, at, "mindless", m.Mindless, "M2-10");
        Later(file, at, "traits", m.Traits, "M2-10");
        Later(file, at, "senses", m.Senses, "M2-10");
        Later(file, at, "promotable", m.Promotable, "M2-10");
        Later(file, at, "allowedAwareness", m.AllowedAwareness, "M2-17");
        Later(file, at, "improvised", m.Improvised, "the Disarmed step");
    }

    // A field that a later step brings is refused whatever it holds, null too.
    private static void Later(ContentFile file, string at, string key, JsonElement value, string step)
    {
        if (value.ValueKind != JsonValueKind.Undefined)
        {
            throw NotYet(file, Member(at, key), key, step);
        }
    }

    // A required enum value of the key, where one that a later step brings is refused by name.
    private static T BuiltValue<T>(ContentFile file, string at, string key, string? text)
        where T : struct, Enum
    {
        string field = Member(at, key);
        foreach (var later in LaterValues)
        {
            if (string.Equals(later.Key, key, StringComparison.Ordinal) && string.Equals(later.Value, text, StringComparison.Ordinal))
            {
                throw NotYet(file, field, later.Value, later.Step);
            }
        }

        return ParseLowerEnum<T>(file, field, text);
    }

    private static ContentLoadException NotYet(ContentFile file, string field, string what, string step) =>
        new(file.Name, field, $"\"{what}\" arrives with {step}; nothing reads it yet.");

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

        // Later steps bring these: see Later.
        [JsonPropertyName("limited")] public JsonElement Limited { get; set; }
        [JsonPropertyName("bonus")] public JsonElement Bonus { get; set; }
        [JsonPropertyName("signature")] public JsonElement Signature { get; set; }
        [JsonPropertyName("notableSlot")] public JsonElement NotableSlot { get; set; }
        [JsonPropertyName("concentrates")] public JsonElement Concentrates { get; set; }
        [JsonPropertyName("mindless")] public JsonElement Mindless { get; set; }
        [JsonPropertyName("traits")] public JsonElement Traits { get; set; }
        [JsonPropertyName("senses")] public JsonElement Senses { get; set; }
        [JsonPropertyName("promotable")] public JsonElement Promotable { get; set; }
        [JsonPropertyName("allowedAwareness")] public JsonElement AllowedAwareness { get; set; }
        [JsonPropertyName("improvised")] public JsonElement Improvised { get; set; }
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
        [JsonPropertyName("metal")] public JsonElement Metal { get; set; }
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
        [JsonPropertyName("carried")] public JsonElement Carried { get; set; }
    }
}
