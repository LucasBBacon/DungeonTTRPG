using System.Collections.Immutable;
using Dungeon.Core.Canonical;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;

namespace Dungeon.Core.ClassModel;

/// <summary>Whether anything may ever train the class in shields (CL 12.1).</summary>
public enum ShieldTraining
{
    /// <summary>The class is never trained in shields.</summary>
    Never,

    /// <summary>The class may be trained in shields.</summary>
    Allowed,
}

/// <summary>How much of a weapon group (simple or martial) the class is trained in (CL 12.1).</summary>
public enum WeaponTrainingScope
{
    /// <summary>No weapon of the group.</summary>
    None,

    /// <summary>Every weapon of the group.</summary>
    All,
}

/// <summary>How hard the class is to play (CL 12.1).</summary>
public enum ClassComplexity
{
    /// <summary>Few decisions a turn.</summary>
    Simple,

    /// <summary>Between the other two.</summary>
    Medium,

    /// <summary>Many decisions a turn.</summary>
    Complex,
}

/// <summary>What the player chooses at a level (CL 7.4).</summary>
public enum LadderChoice
{
    /// <summary>The choices made at creation: level 1, and only there.</summary>
    CreationPicks,

    /// <summary>A talent.</summary>
    Talent,

    /// <summary>A subclass: level 3, and only there.</summary>
    Subclass,
}

/// <summary>A mark on a class feature that a static check reads.</summary>
public enum FeatureTag
{
    /// <summary>The class's defensive tool that refills at a rest (DH 21.2).</summary>
    RestDefensiveTool,

    /// <summary>The feature belongs to the class's chassis; nothing else grants it.</summary>
    ChassisOnly,
}

/// <summary>Whom the effects of a feature, an option, a stance or a talent are for (CL 12.1; VG 7.13).</summary>
public enum EffectSubject
{
    /// <summary>The unit that has it.</summary>
    Self,

    /// <summary>The unit that was hit.</summary>
    HitTarget,

    /// <summary>The unit whose movement set it off. Only a stance has it.</summary>
    Mover,

    /// <summary>It depends on the line of the weapon's verb. Only the option that names <c>verb.empower</c> has it.</summary>
    PerLine,
}

/// <summary>
/// When a feature, an option, a stance or a talent takes effect (CL 12.1; VG 7.13). The first three are the cost of the ability
/// that a feature or an option links (<c>bonus</c>, <c>onHit</c>, <c>none</c>); a talent that modifies one of them has its
/// trigger. A subclass's feature may be <see cref="OnHit"/> without an ability: it adds to the choices of a hit.
/// </summary>
public enum EffectTrigger
{
    /// <summary>It is used as a bonus action.</summary>
    BonusAction,

    /// <summary>It is paid after a hit is known and before damage.</summary>
    OnHit,

    /// <summary>It is used on the unit's own turn, at no cost of action.</summary>
    OwnTurn,

    /// <summary>A hit that a stance is keyed to (<see cref="StanceDefinition.KeyedTriggers"/>).</summary>
    KeyedHit,

    /// <summary>A Technique is paid for on the unit's own turn.</summary>
    TechniquePaid,
}

/// <summary>
/// A feature of a class or of a subclass: the level it arrives at, the pool it spends (null for none), its tags, and either the
/// effect kinds it names, with their <paramref name="Subject"/> and <paramref name="Trigger"/>, or the
/// <paramref name="Options"/> bought from its pool, which have their own.
/// <paramref name="Ability"/> is the ability record the feature is used through, or null; a feature with options has none,
/// since each option links its own (<see cref="ClassLinks"/>).
/// <paramref name="Flag"/> is the state flag its effect kinds leave, or null.
/// </summary>
public sealed record ClassFeature(
    string Id,
    int Level,
    string? Pool,
    ImmutableArray<FeatureTag> Tags,
    ImmutableArray<string> EffectKinds,
    EffectSubject? Subject,
    ImmutableArray<string> Options,
    string? Ability = null,
    EffectTrigger? Trigger = null,
    ClassFlag? Flag = null)
    : ICanonical
{
    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(10);
        w.String(0, Id);
        w.Int32(1, Level);
        w.OptionalString(2, Pool);
        w.List(3, Tags, (iw, tag) => iw.Enum(0, tag));
        w.List(4, EffectKinds, (iw, kind) => iw.String(0, kind));
        w.OptionalString(5, Subject?.ToString());
        w.List(6, Options, (iw, option) => iw.String(0, option));
        w.OptionalString(7, Ability);
        w.OptionalString(8, Trigger?.ToString());
        w.OptionalRecord(9, Flag);
        w.EndRecord();
    }
}

/// <summary>The abilities a class grants on reaching <paramref name="Level"/>, ordinal by id.</summary>
public sealed record ClassGrant(int Level, ImmutableArray<string> Abilities) : ICanonical
{
    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(2);
        w.Int32(0, Level);
        w.List(1, Abilities, (iw, ability) => iw.String(0, ability));
        w.EndRecord();
    }
}

/// <summary>The default creation picks: the trained skills, in skill order, and the stance.</summary>
public sealed record CreationPicks(ImmutableArray<Skill> Skills, string Stance) : ICanonical
{
    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(2);
        w.List(0, Skills, (iw, skill) => iw.Enum(0, skill));
        w.String(1, Stance);
        w.EndRecord();
    }
}

/// <summary>
/// One level of the class's ladder (CL 7.4): what is chosen there, from which options, and the recommended one. The creation
/// row has no options and recommends none.
/// </summary>
public sealed record LadderRow(int Level, LadderChoice Choice, ImmutableArray<string> Options, string? Recommended) : ICanonical
{
    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(4);
        w.Int32(0, Level);
        w.Enum(1, Choice);
        w.List(2, Options, (iw, option) => iw.String(0, option));
        w.OptionalString(3, Recommended);
        w.EndRecord();
    }
}

/// <summary>
/// A class record (CL 12.1; VG 7.1, 7.13, 7.14). <paramref name="ArmourTraining"/> and <paramref name="Shields"/> are what a
/// unit of the class starts with; <paramref name="ArmourTrainingCeiling"/> and <paramref name="ShieldTraining"/> are the most
/// it may ever be trained in. <paramref name="HewUseCap"/> is the most uses of Hew at each class level from 1 (VG 6.4 rule 7);
/// it is empty for a class with no option that adds damage dice. <paramref name="Level1MechanicIds"/> are the mechanics the class
/// has at level 1, which no subclass of it introduces again (CL 7.3).
/// </summary>
public sealed record ClassDefinition(
    string File,
    string Id,
    Wave Wave,
    ClassComplexity Complexity,
    Ability MainAbility,
    Abilities SuggestedArray,
    HpTier HpTier,
    Save TrainedSave,
    ArmourTraining ArmourTrainingCeiling,
    ShieldTraining ShieldTraining,
    ArmourTraining ArmourTraining,
    bool Shields,
    WeaponTrainingScope SimpleWeapons,
    WeaponTrainingScope MartialWeapons,
    ImmutableArray<Skill> SkillList,
    int SkillCount,
    ImmutableArray<string> Pools,
    ImmutableArray<string> Stances,
    CreationPicks CreationPicks,
    ImmutableArray<ClassGrant> Grants,
    ImmutableArray<ClassFeature> Features,
    ImmutableArray<LadderRow> Ladder,
    ImmutableArray<DamageType> FallbackDamageTypes,
    ImmutableArray<int> HewUseCap,
    ImmutableArray<string> Level1MechanicIds)
    : ContentRecord(File, Id)
{
    /// <inheritdoc />
    public override void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(29);
        w.String(0, Id);
        w.Enum(1, Wave);
        w.Enum(2, Complexity);
        w.Enum(3, MainAbility);
        w.Int32(4, SuggestedArray.Strength);
        w.Int32(5, SuggestedArray.Dexterity);
        w.Int32(6, SuggestedArray.Constitution);
        w.Int32(7, SuggestedArray.Intelligence);
        w.Int32(8, SuggestedArray.Wisdom);
        w.Int32(9, SuggestedArray.Presence);
        w.Enum(10, HpTier);
        w.Enum(11, TrainedSave);
        w.Enum(12, ArmourTrainingCeiling);
        w.Enum(13, ShieldTraining);
        w.Enum(14, ArmourTraining);
        w.Bool(15, Shields);
        w.Enum(16, SimpleWeapons);
        w.Enum(17, MartialWeapons);
        w.List(18, SkillList, (iw, skill) => iw.Enum(0, skill));
        w.Int32(19, SkillCount);
        w.List(20, Pools, (iw, pool) => iw.String(0, pool));
        w.List(21, Stances, (iw, stance) => iw.String(0, stance));
        w.Record(22, CreationPicks);
        w.List(23, Grants, (iw, grant) => iw.Record(0, grant));
        w.List(24, Features, (iw, feature) => iw.Record(0, feature));
        w.List(25, Ladder, (iw, row) => iw.Record(0, row));
        w.List(26, FallbackDamageTypes, (iw, type) => iw.Enum(0, type));
        w.List(27, HewUseCap, (iw, cap) => iw.Int32(0, cap));
        w.List(28, Level1MechanicIds, (iw, mechanic) => iw.String(0, mechanic));
        w.EndRecord();
    }
}
