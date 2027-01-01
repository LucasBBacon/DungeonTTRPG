using Dungeon.Core.ClassModel;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;
using static Dungeon.Core.Tests.ClassRecordKit;

namespace Dungeon.Core.Tests;

/// <summary>
/// Units with a class (M1-19b). The shared fixtures (<see cref="Fixtures.U"/>, <c>WeaponFixtures.Hero</c>) stay classless on
/// purpose: a classless unit keeps the defaults the older tests were written on.
/// </summary>
internal static class ClassFixtures
{
    public const string VanguardId = "class.vanguard";
    public const string BarTheWay = "stance.bar_the_way";

    /// <summary>The second class of <see cref="OtherClass"/>.</summary>
    public const string OtherId = "class.other";

    /// <summary>The repository's rules.</summary>
    public static readonly RulesContext Rules = RulesContext.Create(ItemFixtures.Repository());

    /// <summary>The open 7 by 3 map and the seed of the created hero's scenes. The tests that roll a contest or an attack there
    /// depend on this seed.</summary>
    public static readonly GridMap Field = GridMap.Parse(".......", ".......", ".......");
    public const ulong FieldSeed = 7;

    /// <summary>
    /// A party unit on <see cref="Fixtures.Stats"/> at <paramref name="level"/> with the Vanguard's class and stance and
    /// nothing else of it: no grants, no chassis, <see cref="Fixtures.FullHp"/>.
    /// </summary>
    public static Unit Vanguard(int id, int x, int y, int level = 1) =>
        Fixtures.U(id, x, y) with { Stats = Fixtures.Stats with { Level = level }, Class = new UnitClass(VanguardId, [BarTheWay]) };

    /// <summary>
    /// The default Vanguard as creation builds it (<see cref="HeroCreation.Defaults"/>): the whole hero, where
    /// <see cref="Vanguard"/> is a fixture unit with the class alone.
    /// </summary>
    public static Unit Created(int id, int x, int y) =>
        HeroCreation.Build(Rules, HeroCreation.Defaults(Rules, VanguardId), new UnitId(id), new GridPos(x, y));

    /// <summary>
    /// <see cref="Created"/> raised to <paramref name="level"/> with these picks, at full HP (21, 31 and 41): the hero that the
    /// level-ups of a run give (M1-21f; <see cref="LevelUpDecisionTests"/> compares the two), without the level-ups.
    /// </summary>
    public static Unit Levelled(int id, int x, int y, int level, string? talent = null, string? subclass = null)
    {
        var made = Created(id, x, y);
        var raised = HitPoints.RaiseLevel(Rules, GameState.Create(Field, [made], FieldSeed), made.Id, level).FindUnit(made.Id)!;
        return raised with { Class = raised.Class! with { Talents = talent is null ? [] : [talent], Subclass = subclass } };
    }

    /// <summary>
    /// The default Vanguard as a run starts it (<see cref="RunStart.Begin"/>), kit, coin and supply included, at (1, 1) of
    /// <see cref="Field"/>. <see cref="Created"/> stays the hero without a kit.
    /// </summary>
    public static GameState Started(HeroInputs? hero = null, params Unit[] others) =>
        RunStart.Begin(
            Rules, Field, new GridPos(1, 1), FieldSeed, hero ?? HeroCreation.Defaults(Rules, VanguardId), others: others).State;

    /// <summary>
    /// Content edits adding <see cref="OtherId"/>: light armour under a medium ceiling, no shields though its ceiling
    /// allows them, simple weapons only, the pools <c>pool.techniques</c> and <c>pool.surge</c> (not <c>pool.second_wind</c>), no features, and
    /// <c>act.dash</c> and <c>act.dodge</c> at level 1.
    /// </summary>
    public static (string File, Func<string, string> Edit)[] OtherClass() =>
    [
        Append(ClassesKind.File, """
              {"id": "class.other", "wave": "M1", "complexity": "medium",
               "mainAbility": "dexterity",
               "suggestedArray": {"strength": -1, "dexterity": 3, "constitution": 1, "intelligence": 0, "wisdom": 2, "presence": 1},
               "hpTier": "sound", "trainedSave": "reflex",
               "armourTrainingCeiling": "medium", "shieldTraining": "allowed",
               "armourTraining": "light", "shields": false,
               "weaponTraining": {"simple": "all", "martial": "none"},
               "skillList": ["stealth", "perception", "lore"], "skillCount": 2,
               "pools": ["pool.techniques", "pool.surge"],
               "stances": ["stance.bar_the_way"],
               "creationPicks": {"skills": ["stealth", "perception"], "stance": "stance.bar_the_way"},
               "grants": [{"level": 1, "abilities": ["act.dash", "act.dodge"]}],
               "features": [],
               "ladder": [
                 {"level": 1, "choice": "creationPicks"},
                 {"level": 2, "choice": "talent", "options": ["talent.vanguard.pivot"], "recommended": "talent.vanguard.pivot"},
                 {"level": 3, "choice": "subclass", "options": ["subclass.vanguard.weaponmaster"], "recommended": "subclass.vanguard.weaponmaster"}],
               "fallbackDamageTypes": ["piercing"],
               "level1MechanicIds": ["other"]}
            """),
        Append("strings/en.json", "{\"key\": \"class.other.name\", \"text\": \"Other\", \"field\": \"name\"}"),
    ];
}
