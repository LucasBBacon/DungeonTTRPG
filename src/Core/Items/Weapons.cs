using System;
using System.Collections.Immutable;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;

namespace Dungeon.Core.Items;

/// <summary>
/// The weapon queries (M1-16a plan call 7; W 20.1, W 20.3), which 16b–16d read. All are pure and derived: the attack
/// ability, the versatile dice, the Strained warning and verb availability are never stored on an item instance (W 20.3).
/// Training and the Strength threshold are read from the family, never the item (W 20.1, W 10.1). The weapon-attack
/// builder reads them from M1-16b-2 (<c>WeaponAttack</c>: the source, the ability choice, Strained).
/// </summary>
public static class Weapons
{
    /// <summary>
    /// The greyed-reason id of the Strained warning (W 10.1, AR 16.3). It is a warning, never a refusal: it has a greyed
    /// row in <c>naming/greyed_reasons.json</c> and no <see cref="CommandError"/> member (M1-15b ruling 7).
    /// </summary>
    public const string StrainedReason = "StrengthThreshold";

    /// <summary>
    /// The greyed-reason id of the untrained-weapon warning (WA-13). Like <see cref="StrainedReason"/> it is a warning,
    /// never a refusal: it has a greyed row and no <see cref="CommandError"/> member.
    /// </summary>
    public const string UntrainedReason = "UntrainedWeapon";

    /// <summary>
    /// The greyed-reason id of the Quickdraw type-conflict warning (W 18.1 :1833-1835; M1-16e-3 lead's call 23): a set that
    /// holds Quickdraw and a <c>type</c> property is legal, but Quickdraw is suppressed while it does. Like
    /// <see cref="StrainedReason"/> it is a warning, never a refusal: it has a greyed row and no <see cref="CommandError"/>
    /// member.
    /// </summary>
    public const string QuickdrawConflictReason = "QuickdrawTypeConflict";

    /// <summary>The unarmed strike (W 13): <see cref="Base"/> + Strength, of <see cref="Type"/>, at <see cref="Reach"/>.</summary>
    public sealed record UnarmedStrike(int Base, DamageType Type, int Reach);

    /// <summary>The unarmed strike (W 13): 1 + Strength, bludgeoning, reach 1. A code constant; nothing about it is stored.</summary>
    public static readonly UnarmedStrike Unarmed = new(1, DamageType.Bludgeoning, 1);

    /// <summary>
    /// The weapon record in <paramref name="hand"/> of <paramref name="unit"/>'s active set, or null if that hand is empty or
    /// holds something other than a weapon (a shield, a focus). Throws <see cref="ArgumentException"/> for a unit not in the
    /// state, or for an instance whose record is not in the rules.
    /// </summary>
    public static ItemDefinition? Held(RulesContext rules, GameState s, UnitId unit, Hand hand)
    {
        ArgumentNullException.ThrowIfNull(rules);
        var instance = Inventory.At(s, new WeaponSetSlot(unit, Inventory.Active(s, unit), hand));
        if (instance is null)
        {
            return null;
        }

        var record = rules.FindItem(instance.Record)
            ?? throw new ArgumentException($"Item {instance.Id} has the unknown record \"{instance.Record}\".", nameof(s));
        return record.Category == ItemCategory.Weapon ? record : null;
    }

    /// <summary>
    /// The family of <paramref name="weapon"/>. Throws <see cref="ArgumentException"/> if the item is not a weapon or its
    /// family is not in the rules.
    /// </summary>
    public static FamilyDefinition FamilyOf(RulesContext rules, ItemDefinition weapon)
    {
        ArgumentNullException.ThrowIfNull(rules);
        _ = WeaponOf(weapon);
        return rules.FindFamily(weapon.Family)
            ?? throw new ArgumentException($"The weapon \"{weapon.Id}\" names the unknown family \"{weapon.Family}\".", nameof(weapon));
    }

    /// <summary>
    /// The abilities an attack of <paramref name="mode"/> may roll with (W 20.1, W 6.2). <see cref="AttackMode.Unarmed"/> is
    /// Strength whatever is held and needs no weapon. <see cref="AttackMode.Improvised"/> is Strength. <see cref="AttackMode.Throw"/>
    /// needs a thrown range and is Strength or Dexterity for a light weapon, else Strength. <see cref="AttackMode.Melee"/> is
    /// Dexterity for a launcher (<c>range</c> set; W 21.1 rule 5 ties it to the <c>launcher</c> tag), Strength or Dexterity for
    /// a light or finesse weapon, else Strength. Throws <see cref="ArgumentException"/> for any other mode with no weapon, a
    /// non-weapon, or a throw with no thrown range. <c>WeaponAttack.Plan</c> reads it for the ability choice (M1-16b-2; an
    /// improvised blow or the haft strike asks with <see cref="AttackMode.Improvised"/>).
    /// </summary>
    public static ImmutableArray<Ability> AttackAbilities(ItemDefinition? weapon, AttackMode mode)
    {
        if (mode == AttackMode.Unarmed)
        {
            return [Ability.Strength];
        }

        if (weapon is null)
        {
            throw new ArgumentException($"A {mode} attack needs a weapon.", nameof(weapon));
        }

        var block = WeaponOf(weapon);
        switch (mode)
        {
            case AttackMode.Improvised:
                return [Ability.Strength];
            case AttackMode.Throw:
                if (block.ThrownRange is null)
                {
                    throw new ArgumentException($"The weapon \"{weapon.Id}\" has no thrown range.", nameof(weapon));
                }

                return block.Light ? [Ability.Strength, Ability.Dexterity] : [Ability.Strength];
            case AttackMode.Melee:
                if (block.Range is not null)
                {
                    return [Ability.Dexterity];
                }

                return block.Light || block.Finesse ? [Ability.Strength, Ability.Dexterity] : [Ability.Strength];
            default:
                throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown attack mode.");
        }
    }

    /// <summary>
    /// The damage dice of the weapon in <paramref name="hand"/> of the unit's active set, or null if <see cref="Held"/> is
    /// null. A versatile weapon in the main hand rolls its <c>versatileDice</c> when the active set's off hand is empty
    /// (W 21.2 test 13); otherwise every weapon rolls its <c>dice</c>.
    /// </summary>
    public static ImmutableArray<WeaponDice>? DamageDice(RulesContext rules, GameState s, UnitId unit, Hand hand)
    {
        var held = Held(rules, s, unit, hand);
        if (held is null)
        {
            return null;
        }

        var block = WeaponOf(held);
        if (hand == Hand.Main
            && block is { Hands: WeaponHands.Versatile, VersatileDice: { } versatile }
            && Inventory.At(s, new WeaponSetSlot(unit, Inventory.Active(s, unit), Hand.Off)) is null)
        {
            return [versatile];
        }

        return block.Dice;
    }

    /// <summary>The dice of a thrown attack with <paramref name="weapon"/>: its one-handed <c>dice</c> if it has a thrown range, else null.</summary>
    public static ImmutableArray<WeaponDice>? ThrownDice(ItemDefinition weapon)
    {
        var block = WeaponOf(weapon);
        return block.ThrownRange is not null ? block.Dice : null;
    }

    /// <summary>
    /// A melee weapon's effective reach as (minimum, maximum), or null for a launcher (M1-16e-1 lead's call 17): its
    /// base reach raised by its property records (<see cref="Properties.Reach"/>; Long Haft, W 18.2). The one reach every
    /// rule reads: the zone, the opportunity and Receive picks, the ring, targeting, the preview and resolution.
    /// </summary>
    public static (int Min, int Max)? Reach(RulesContext rules, ItemDefinition weapon) =>
        Properties.Reach(WeaponOf(weapon), Properties.Of(rules, weapon));

    /// <summary>
    /// A launcher's effective range for a wielder of <paramref name="level"/> (M1-16e-1 lead's call 18; Far-flight, W 18.2),
    /// or null for a weapon with no <c>range</c>: the base range raised, for each <see cref="PropertyDefinition.RangeUp"/>
    /// record in listed order, by its band's <c>range</c> bonus, at most its cap. The cap never cuts a base range. The one
    /// launcher range every rule reads: targeting, the preview and resolution.
    /// </summary>
    public static int? LauncherRange(RulesContext rules, ItemDefinition weapon, int level)
    {
        if (WeaponOf(weapon).Range is not { } total)
        {
            return null;
        }

        foreach (var property in Properties.Of(rules, weapon))
        {
            if (property.RangeUp is { } up)
            {
                int bonus = property.Bands!.At(Bands.Of(level)).Range ?? 0;
                total = Math.Max(total, Math.Min(checked(total + bonus), up.Cap));
            }
        }

        return total;
    }

    /// <summary>
    /// A weapon's effective thrown range for a wielder of <paramref name="level"/> (M1-16e-1 lead's call 18; Far-flight,
    /// W 18.2), or null for a weapon with no <c>thrown</c> range: the base thrown range plus, for each
    /// <see cref="PropertyDefinition.RangeUp"/> record in listed order, its band's <c>thrown</c> bonus, with no cap. The one
    /// thrown range every rule reads: targeting, the preview and resolution.
    /// </summary>
    public static int? ThrownRange(RulesContext rules, ItemDefinition weapon, int level)
    {
        if (WeaponOf(weapon).ThrownRange is not { } total)
        {
            return null;
        }

        foreach (var property in Properties.Of(rules, weapon))
        {
            if (property.RangeUp is not null)
            {
                total = checked(total + (property.Bands!.At(Bands.Of(level)).Thrown ?? 0));
            }
        }

        return total;
    }

    /// <summary>
    /// The damage type of <paramref name="weapon"/>'s own damage (M1-16e-1 lead's calls 11 and 19; Converted, W 18.2):
    /// the one <see cref="PropertyDefinition.TypeChange"/> record of mode <see cref="TypeChangeMode.Whole"/> gives its
    /// first named type (the loader refuses a second; a code-built fixture item bypasses that refusal and reads the first); else the weapon block's <c>damageType</c>. A <see cref="TypeChangeMode.LargestDie"/> change
    /// (Edge) throws <see cref="InvalidOperationException"/>: the loader refuses it on M1 items. The one weapon damage type
    /// every rule reads: the weapon sources, so the parts, Exploit, the verbs, the preview and resolution. An improvised
    /// blow or a haft strike is not the weapon's damage and stays bludgeoning (W 13).
    /// </summary>
    public static DamageType DamageTypeOf(RulesContext rules, ItemDefinition weapon)
    {
        var block = WeaponOf(weapon);
        foreach (var property in Properties.Of(rules, weapon))
        {
            switch (property.TypeChange)
            {
                case { Mode: TypeChangeMode.Whole } change:
                    return change.DamageTypes[0];
                case { Mode: TypeChangeMode.LargestDie }:
                    throw new InvalidOperationException("Edge is carried to M2; it is refused on M1 items.");
            }
        }

        return block.DamageType;
    }

    /// <summary>
    /// A melee weapon's base reach as (minimum, maximum) from its weapon block alone, or null for a launcher. No rule
    /// reads it: every reach rule reads <see cref="Reach"/>, which adds the property records.
    /// </summary>
    public static (int Min, int Max)? BaseReach(ItemDefinition weapon)
    {
        var block = WeaponOf(weapon);
        return block.Reach is { } reach ? (block.MinReach ?? 1, reach) : null;
    }

    /// <summary>
    /// The Strength threshold of <paramref name="weapon"/> (W 10.1): read from <c>weapons.json</c> by its family's
    /// <c>strengthClass</c> (none if absent), or null for <see cref="WeaponStrengthClass.None"/>.
    /// </summary>
    public static int? Threshold(RulesContext rules, ItemDefinition weapon) =>
        rules.Weapons.Threshold(FamilyOf(rules, weapon).StrengthClass ?? WeaponStrengthClass.None);

    /// <summary>
    /// Whether <paramref name="unit"/> is Strained with <paramref name="weapon"/> (W 10.1): its Strength excluding conditions
    /// is below the weapon's threshold. Gear counts, as for pack capacity (open questions ruling 1). Never
    /// Strained without a threshold.
    /// </summary>
    public static bool IsStrained(RulesContext rules, GameState s, UnitId unit, ItemDefinition weapon)
    {
        if (Threshold(rules, weapon) is not { } threshold)
        {
            return false;
        }

        long strength = Effects.Effects.NumberExcludingConditions(rules, s, unit, StatIds.Number(Ability.Strength));
        return strength < threshold;
    }

    /// <summary><see cref="StrainedReason"/> if <see cref="IsStrained"/>, else null: a warning, never a refusal.</summary>
    public static string? StrengthWarning(RulesContext rules, GameState s, UnitId unit, ItemDefinition weapon) =>
        IsStrained(rules, s, unit, weapon) ? StrainedReason : null;

    /// <summary>
    /// The improvised attack of <paramref name="weapon"/> (W 13): its family's <c>improvised</c>, always bludgeoning, reach 1
    /// and Strength. Throws <see cref="ArgumentException"/> if the family has none (W 21.1 rule 15 forbids that in content).
    /// </summary>
    public static ImprovisedAttack Improvised(RulesContext rules, ItemDefinition weapon)
    {
        var family = FamilyOf(rules, weapon);
        return family.Improvised
            ?? throw new ArgumentException($"The family \"{family.Id}\" of \"{weapon.Id}\" has no improvised attack.", nameof(weapon));
    }

    /// <summary>
    /// Whether <paramref name="verb"/> is inert on a minion (W 21.1 rule 7, the half 16a builds): a guard verb, or one that
    /// uses a condition. M1-22 counts these under ENM 9.1–9.2.
    /// </summary>
    public static bool InertOnMinion(VerbDefinition verb)
    {
        ArgumentNullException.ThrowIfNull(verb);
        return verb.Kind == VerbKind.Guard || !verb.ConditionsUsed.IsEmpty;
    }

    // The weapon{} block of a weapon record; throws if the item is not a weapon.
    private static WeaponDefinition WeaponOf(ItemDefinition weapon)
    {
        ArgumentNullException.ThrowIfNull(weapon);
        return weapon is { Category: ItemCategory.Weapon, Weapon: { } block }
            ? block
            : throw new ArgumentException($"The item \"{weapon.Id}\" is not a weapon.", nameof(weapon));
    }
}
