using System;
using Dungeon.Core.Damage;

namespace Dungeon.Core.Items;

/// <summary>
/// A natural attack's own numbers (W 17.10; M1-16b-2 ruling 1): its damage <see cref="Type"/> and its <see cref="Reach"/>,
/// 1 to <see cref="WeaponsTuning.ReachMax"/> (checked by <see cref="MonsterAttackProfile"/>).
/// </summary>
public sealed record NaturalAttack(DamageType Type, int Reach);

/// <summary>
/// What one monster attack is made with (M1-16b-2 ruling 1, WA-14, lead's call 13; plan call 25): the attack
/// <see cref="AbilityId"/> of <see cref="Unit"/>, its <see cref="Flat"/> (no ability term), and either an
/// <see cref="Item"/> (a weapon record, whose one die is <see cref="MonsterWeapons.Die"/> with
/// <see cref="OffHandEmpty"/>) or a <see cref="Natural"/> attack (<see cref="MonsterWeapons.NaturalDie"/>), never both.
/// Enemies hold no items: a monster's attacks come from its profiles, keyed on (unit, ability), never on faction. A test
/// seam until M1-22 fills it from monster data (<see cref="Effects.RulesContext.WithMonsterProfiles"/>); never saved.
/// The constructor throws <see cref="ArgumentException"/> unless exactly one of <see cref="Item"/> and
/// <see cref="Natural"/> is set, <see cref="Natural"/> is set exactly when the id starts with
/// <see cref="MonsterWeapons.NaturalPrefix"/>, <see cref="MonsterWeapons.FlatOk"/> holds, the item is a weapon, and the
/// natural reach is 1 to <see cref="WeaponsTuning.ReachMax"/> of <see cref="WeaponsTuning.Default"/>.
/// </summary>
public sealed record MonsterAttackProfile
{
    /// <summary>A checked profile: see the type summary for what throws.</summary>
    public MonsterAttackProfile(UnitId unit, string abilityId, int flat, ItemDefinition? item, bool offHandEmpty, NaturalAttack? natural)
    {
        ArgumentNullException.ThrowIfNull(abilityId);
        if ((item is null) == (natural is null))
        {
            throw new ArgumentException($"The profile of {abilityId} has exactly one of an item and a natural attack.", nameof(item));
        }

        if (natural is not null != abilityId.StartsWith(MonsterWeapons.NaturalPrefix, StringComparison.Ordinal))
        {
            throw new ArgumentException(
                $"The profile of {abilityId} has a natural attack exactly when its id starts with \"{MonsterWeapons.NaturalPrefix}\".",
                nameof(natural));
        }

        if (!MonsterWeapons.FlatOk(flat))
        {
            throw new ArgumentException($"The profile of {abilityId} has the flat {flat}; a monster's flat is at least 0.", nameof(flat));
        }

        if (item is not null && (item.Category != ItemCategory.Weapon || item.Weapon is null))
        {
            throw new ArgumentException($"The profile of {abilityId} names {item.Id}, which is not a weapon.", nameof(item));
        }

        if (natural is not null
            && (!Enum.IsDefined(natural.Type) || natural.Reach < 1 || natural.Reach > WeaponsTuning.Default.ReachMax))
        {
            throw new ArgumentException(
                $"The natural attack of {abilityId} has a defined damage type and a reach of 1 to {WeaponsTuning.Default.ReachMax}.",
                nameof(natural));
        }

        Unit = unit;
        AbilityId = abilityId;
        Flat = flat;
        Item = item;
        OffHandEmpty = offHandEmpty;
        Natural = natural;
    }

    /// <summary>The unit that makes the attack.</summary>
    public UnitId Unit { get; }

    /// <summary>The attack's ability id: a <c>weaponAttack</c> record.</summary>
    public string AbilityId { get; }

    /// <summary>Part 0's flat, at least 0 (W 21.1 rule 6); no ability term is added.</summary>
    public int Flat { get; }

    /// <summary>The weapon record the attack is made with, or null for a natural attack.</summary>
    public ItemDefinition? Item { get; }

    /// <summary>Whether the off hand is empty, so a versatile weapon rolls its versatile die (W 17.1).</summary>
    public bool OffHandEmpty { get; }

    /// <summary>The natural attack, or null for an item attack.</summary>
    public NaturalAttack? Natural { get; }
}
