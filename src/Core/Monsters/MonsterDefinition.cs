using System;
using System.Collections.Immutable;
using System.Linq;
using Dungeon.Core.Canonical;
using Dungeon.Core.Content;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;

namespace Dungeon.Core.MonsterModel;

/// <summary>Where an ability stands in a monster's spread: its main one, its secondary one, or one of the other four (ENM 5.3).</summary>
public enum SpreadSlot
{
    /// <summary>The main ability.</summary>
    Main,

    /// <summary>The secondary ability.</summary>
    Secondary,

    /// <summary>Any other ability.</summary>
    Other,
}

/// <summary>Which weapon of its loadout an attack is made with.</summary>
public enum MonsterWeapon
{
    /// <summary><see cref="MonsterLoadout.MainHand"/>.</summary>
    MainHand,

    /// <summary><see cref="MonsterLoadout.Spare"/>.</summary>
    Spare,
}

/// <summary>How a monster is to act in a fight: the M1 profiles, one for each M1 role. Nothing reads it before M1-23.</summary>
public enum MonsterBehaviour
{
    /// <summary>The brute's.</summary>
    Charger,

    /// <summary>The soldier's.</summary>
    Holder,

    /// <summary>The marksman's.</summary>
    Kiter,

    /// <summary>The swarmer's.</summary>
    Mob,
}

/// <summary>How easily a monster loses heart. Nothing reads it before M2-10.</summary>
public enum MonsterMorale
{
    /// <summary>More easily than most.</summary>
    Skittish,

    /// <summary>As most do.</summary>
    Normal,
}

/// <summary>
/// One attack of a monster: the ability record <see cref="Ability"/>, the <see cref="Flat"/> that its damage adds to the die at
/// the record's native level, and what it is made with. That is the weapon <see cref="Item"/> of the loadout, or a
/// <see cref="Natural"/> attack where the ability's id starts with <see cref="MonsterWeapons.NaturalPrefix"/>.
/// </summary>
public sealed record MonsterAttack(string Ability, int Flat, MonsterWeapon? Item, NaturalAttack? Natural) : ICanonical
{
    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        // Five fields: NaturalAttack is not ICanonical, so its two are written here.
        w.BeginRecord(5);
        w.String(0, Ability);
        w.Int32(1, Flat);
        w.OptionalString(2, Item?.ToString());
        w.OptionalString(3, Natural?.Type.ToString());
        w.OptionalInt32(4, Natural?.Reach);
        w.EndRecord();
    }
}

/// <summary>The item ids of an armed monster's gear: a weapon in hand and, where it has them, an off-hand item, a spare weapon and armour.</summary>
public sealed record MonsterLoadout(string MainHand, string? OffHand, string? Spare, string? Armour) : ICanonical
{
    /// <summary>The item id of <paramref name="weapon"/>, or null if the loadout has none there.</summary>
    public string? this[MonsterWeapon weapon] => weapon switch
    {
        MonsterWeapon.MainHand => MainHand,
        MonsterWeapon.Spare => Spare,
        _ => throw new ArgumentOutOfRangeException(nameof(weapon), weapon, "Not a weapon of a loadout."),
    };

    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(4);
        w.String(0, MainHand);
        w.OptionalString(1, OffHand);
        w.OptionalString(2, Spare);
        w.OptionalString(3, Armour);
        w.EndRecord();
    }
}

/// <summary>
/// One monster of <c>monsters/monsters.json</c> (ENM 5.1, 19.1), with its numbers at <see cref="NativeLevel"/>. It may be met
/// from <see cref="ShiftMin"/> to <see cref="ShiftMax"/> levels away from that (ENM 7.3), with the numbers that
/// <see cref="Monsters.At"/> gives. <see cref="Main"/> and <see cref="Secondary"/> name the two abilities that follow the spread
/// as the level shifts, and <see cref="DexSlot"/> is where they put Dexterity (AR 12.2). The loader does not ask that they are
/// its best, or near the spread of ENM 5.3: M1-22b's spread check does. <see cref="Skills"/> are in the enum's order.
/// <see cref="NaturalArmour"/> is the offset of its natural armour (AR 12.1), or null for a monster that wears armour or has
/// none; <see cref="Loadout"/> is null for an unarmed monster. <see cref="Reaction"/> is an ability's id. <see cref="Family"/>
/// is the monster's kin, such as <c>hound</c>, or null.
/// </summary>
public sealed record MonsterDefinition(
    string File,
    string Id,
    int NativeLevel,
    int ShiftMin,
    int ShiftMax,
    MonsterRole Role,
    UnitRank Rank,
    Abilities Abilities,
    Ability Main,
    Ability Secondary,
    SpreadSlot DexSlot,
    int Hp,
    Save TrainedSave,
    ImmutableArray<Skill> Skills,
    int Speed,
    UnitSize Size,
    int? NaturalArmour,
    ImmutableArray<MonsterAttack> Attacks,
    ImmutableArray<string> AtWills,
    string? Reaction,
    MonsterLoadout? Loadout,
    MonsterBehaviour Behaviour,
    MonsterMorale Morale,
    ImmutableArray<string> Themes,
    string? Family) : ContentRecord(File, Id)
{
    /// <inheritdoc />
    public override void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(24);
        w.String(0, Id);
        w.Int32(1, NativeLevel);
        w.Int32(2, ShiftMin);
        w.Int32(3, ShiftMax);
        w.Enum(4, Role);
        w.Enum(5, Rank);
        w.List(6, Enum.GetValues<Ability>().Select(a => Abilities[a]).ToImmutableArray(), (iw, score) => iw.Int32(0, score));
        w.Enum(7, Main);
        w.Enum(8, Secondary);
        w.Enum(9, DexSlot);
        w.Int32(10, Hp);
        w.Enum(11, TrainedSave);
        w.List(12, Skills, (iw, skill) => iw.Enum(0, skill));
        w.Int32(13, Speed);
        w.Enum(14, Size);
        w.OptionalInt32(15, NaturalArmour);
        w.List(16, Attacks, (iw, attack) => iw.Record(0, attack));
        w.List(17, AtWills, (iw, id) => iw.String(0, id));
        w.OptionalString(18, Reaction);
        w.OptionalRecord(19, Loadout);
        w.Enum(20, Behaviour);
        w.Enum(21, Morale);
        w.List(22, Themes, (iw, id) => iw.String(0, id));
        w.OptionalString(23, Family);
        w.EndRecord();
    }
}
