using System.Collections.Immutable;
using Dungeon.Core.Canonical;
using Dungeon.Core.Content;

namespace Dungeon.Core.Items;

/// <summary>An item's category (ITEMS 5.1, 5.2). Written lower-camel in JSON (<c>"weapon"</c>, <c>"consumable"</c>, ...).</summary>
public enum ItemCategory
{
    /// <summary>A weapon.</summary>
    Weapon,

    /// <summary>A spellcasting focus (rod, orb, tome, holy symbol, tipstaff, staff, instrument).</summary>
    Focus,

    /// <summary>A shield.</summary>
    Shield,

    /// <summary>Body armour.</summary>
    Armour,

    /// <summary>A worn trinket.</summary>
    Trinket,

    /// <summary>A consumable; its <see cref="ConsumableKind"/> is required.</summary>
    Consumable,

    /// <summary>A scroll.</summary>
    Scroll,

    /// <summary>A wand.</summary>
    Wand,

    /// <summary>A talisman (failsafe).</summary>
    Talisman,

    /// <summary>A key: size 0.</summary>
    Key,
}

/// <summary>A consumable's kind, which picks its <c>stackMax</c> (ITEMS 5.1). Written lower-camel in JSON.</summary>
public enum ConsumableKind
{
    /// <summary>A potion.</summary>
    Potion,

    /// <summary>A tonic.</summary>
    Tonic,

    /// <summary>A flask.</summary>
    Flask,

    /// <summary>A weapon coating.</summary>
    Coating,

    /// <summary>A remedy: the one consumable that is not beltable.</summary>
    Remedy,
}

/// <summary>An item's rarity. Written lower-camel in JSON (<c>"veryRare"</c>).</summary>
public enum Rarity
{
    /// <summary>Mundane.</summary>
    Mundane,

    /// <summary>Common.</summary>
    Common,

    /// <summary>Uncommon.</summary>
    Uncommon,

    /// <summary>Rare.</summary>
    Rare,

    /// <summary>Very rare.</summary>
    VeryRare,
}

/// <summary>Where an item is equipped (W 11.1; ITEMS 5.2). Written lower-camel in JSON (<c>"mainHand"</c>).</summary>
public enum EquipSlot
{
    /// <summary>The main hand.</summary>
    MainHand,

    /// <summary>The off hand.</summary>
    OffHand,

    /// <summary>Either hand.</summary>
    Either,

    /// <summary>Both hands: sits at main, and off is blocked.</summary>
    TwoHand,

    /// <summary>The armour slot.</summary>
    Armour,

    /// <summary>A trinket slot.</summary>
    Trinket,

    /// <summary>Not equipped.</summary>
    None,
}

/// <summary>
/// An item family, <c>items/families.json</c>: <c>{id, category, tags?, basePrice?, wave?, training?, strengthClass?, verb?,
/// improvised?, focus?, srd?, srdSource?, adapted?, armourCategory?}</c>. Ids start <c>family.</c>. <see cref="BasePrice"/>
/// is null when absent (M1-33 makes it required where Scrap needs it). The trailing fields are the weapon and focus family
/// facts (W 20.1, W-6; M1-16a plan call 3), null or false on any other family: <see cref="Wave"/> (required on a weapon,
/// focus, armour or shield family), <see cref="Training"/> (required on a weapon family), <see cref="StrengthClass"/> (the
/// threshold itself is read from <c>weapons.json</c>), <see cref="Verb"/> (the one weapon verb the family's items carry),
/// <see cref="Improvised"/> (W 13), <see cref="Focus"/> (focus families only) and the SRD flags (W 19, and AR 15 on armour
/// and shield families). <see cref="Armour"/> and <see cref="Shield"/> are the armour and shield family facts (AR 16.1;
/// M1-17a lead's call 6), present exactly on an armour or a shield family: there the JSON keys <c>armourCategory</c>,
/// <c>strengthClass</c> and <c>verb</c> are read into them, and the weapon fields stay null.
/// </summary>
public sealed record FamilyDefinition(
    string File,
    string Id,
    ItemCategory Category,
    ImmutableArray<string> Tags,
    int? BasePrice,
    Wave? Wave = null,
    WeaponTraining? Training = null,
    WeaponStrengthClass? StrengthClass = null,
    string? Verb = null,
    ImprovisedAttack? Improvised = null,
    FocusFacts? Focus = null,
    bool Srd = false,
    string? SrdSource = null,
    bool Adapted = false,
    ArmourFamilyFacts? Armour = null,
    ShieldFamilyFacts? Shield = null) : ContentRecord(File, Id)
{
    /// <inheritdoc />
    public override void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(15);
        w.String(0, Id);
        w.Enum(1, Category);
        w.List(2, Tags, (iw, t) => iw.String(0, t));
        w.OptionalInt32(3, BasePrice);
        w.OptionalString(4, Wave?.ToString());
        w.OptionalString(5, Training?.ToString());
        w.OptionalString(6, StrengthClass?.ToString());
        w.OptionalString(7, Verb);
        w.OptionalRecord(8, Improvised);
        w.OptionalRecord(9, Focus);
        w.Bool(10, Srd);
        w.OptionalString(11, SrdSource);
        w.Bool(12, Adapted);
        w.OptionalRecord(13, Armour);
        w.OptionalRecord(14, Shield);
        w.EndRecord();
    }
}

/// <summary>
/// An item record, <c>items/items.json</c>: <c>{id, family, category, kind?, tags?, rarity, size, equip: {slot},
/// beltable, weapon?, base?, signature?, properties? {fixed, authored?}, armour?, shield?, use?, srd?, srdSource?, adapted?}</c>. Ids start <c>item.</c>. <see cref="Kind"/> is
/// present exactly for a consumable, <see cref="Weapon"/> exactly for a weapon (M1-16a plan call 2), <see cref="Armour"/>
/// exactly for armour and <see cref="Shield"/> exactly for a shield (AR 16.1; M1-17a Task 4); the rules a record must keep are
/// <see cref="ItemRules.Check"/>. <see cref="Properties"/> holds the ids of the item's <c>prop.*</c> records: the fixed
/// ones in listed order, then <see cref="AuthoredProperty"/> when present (M1-16e-1 lead's call 1; M1-17d-1 lead's call 5;
/// empty for none, never default). <see cref="Base"/> names the mundane weapon, armour or shield a notable is built on; a
/// notable's <see cref="Weapon"/>, <see cref="Armour"/> or <see cref="Shield"/> is its base's block, copied by the loader
/// (lead's call 14). <see cref="Signature"/> marks a signature item, whose one authored line sits outside its budget
/// (ITEMS 12.5). <see cref="Use"/> is what using the item does, present exactly on a potion (CN 18.3; M1-18a), and
/// <see cref="Srd"/>, <see cref="SrdSource"/> and <see cref="Adapted"/> are the record's own SRD flags (CN 17; M1-18a).
/// </summary>
public sealed record ItemDefinition(
    string File,
    string Id,
    string Family,
    ItemCategory Category,
    ConsumableKind? Kind,
    ImmutableArray<string> Tags,
    Rarity Rarity,
    int Size,
    EquipSlot Slot,
    bool Beltable,
    WeaponDefinition? Weapon = null,
    ImmutableArray<string> Properties = default,
    string? Base = null,
    ArmourItem? Armour = null,
    ShieldItem? Shield = null,
    bool Signature = false,
    string? AuthoredProperty = null,
    ItemUse? Use = null,
    bool Srd = false,
    string? SrdSource = null,
    bool Adapted = false) : ContentRecord(File, Id)
{
    /// <summary>
    /// The ids of the item's properties: the fixed ones in listed order, then the authored one when present. Every reader
    /// sees every line; only the budget leaves the authored one out (ITEMS 12.5). A default array reads as empty.
    /// </summary>
    public ImmutableArray<string> Properties { get; init; } = Properties.IsDefault ? ImmutableArray<string>.Empty : Properties;

    /// <inheritdoc />
    public override void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(20);
        w.String(0, Id);
        w.String(1, Family);
        w.Enum(2, Category);
        w.OptionalString(3, Kind?.ToString());
        w.List(4, Tags, (iw, t) => iw.String(0, t));
        w.Enum(5, Rarity);
        w.Int32(6, Size);
        w.Enum(7, Slot);
        w.Bool(8, Beltable);
        w.OptionalRecord(9, Weapon);
        w.List(10, Properties, (iw, p) => iw.String(0, p));
        w.OptionalString(11, Base);
        w.OptionalRecord(12, Armour);
        w.OptionalRecord(13, Shield);
        w.Bool(14, Signature);
        w.OptionalString(15, AuthoredProperty);
        w.OptionalRecord(16, Use);
        w.Bool(17, Srd);
        w.OptionalString(18, SrdSource);
        w.Bool(19, Adapted);
        w.EndRecord();
    }
}
