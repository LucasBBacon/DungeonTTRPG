using System;
using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;

namespace Dungeon.Core.Items;

/// <summary>
/// An item instance's property pools (M1-16e-3 owner answer 28; lead's calls 1-7): the declaration lives on the property
/// record (<see cref="PropertyDefinition.Pool"/>, with band-scaled maxima in <see cref="PropertyBand.Uses"/>), the spent
/// counts on the instance (<see cref="ItemInstance.Pools"/>), keyed by property id, or by an armour verb's id for a
/// <c>oncePer: fight</c> verb (Ringed, M1-17g-1). Current = maximum − spent, never below zero. Pools are per item (lead's
/// call 26). Resolution, the preview, the swap and the load check read it. Pure; draws nothing. <see cref="ItemChargeSpent"/> is the one writer of a spend; <see cref="Refilled"/> is the silent refill at a fight's start and at a completed rest (<see cref="Rests"/>).
/// </summary>
internal static class ItemPools
{
    /// <summary>
    /// The property record <paramref name="propertyId"/> when <paramref name="item"/>'s record holds it and it declares a
    /// <see cref="PropertyDefinition.Pool"/>; otherwise null.
    /// </summary>
    public static PropertyDefinition? Declared(RulesContext rules, ItemInstance item, string propertyId)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(propertyId);
        if (rules.FindItem(item.Record) is not { } record)
        {
            return null;
        }

        foreach (var property in Properties.Of(rules, record))
        {
            if (string.Equals(property.Id, propertyId, StringComparison.Ordinal))
            {
                return property.Pool is null ? null : property;
            }
        }

        return null;
    }

    /// <summary>
    /// <paramref name="item"/>'s maximum of <paramref name="propertyId"/>'s pool: its flat <see cref="PropertyPool.Uses"/>,
    /// else the band entry's <see cref="PropertyBand.Uses"/> at the holder's level (<see cref="Bands.Of"/>, as
    /// <see cref="Weapons.LauncherRange"/> reads). Null when the item declares no such pool, or when the pool is band-scaled
    /// and no unit holds the item.
    /// </summary>
    public static int? Max(RulesContext rules, GameState s, ItemInstance item, string propertyId)
    {
        ArgumentNullException.ThrowIfNull(s);
        if (Declared(rules, item, propertyId) is not { Pool: { } pool } property)
        {
            return null;
        }

        if (pool.Uses is { } flat)
        {
            return flat;
        }

        if (item.Location.Holder is not { } holder || s.FindUnit(holder) is not { } unit)
        {
            return null;
        }

        return property.Bands!.At(Bands.Of(unit.Stats.Level)).Uses;
    }

    /// <summary>How much of <paramref name="propertyId"/>'s pool <paramref name="item"/> has spent: its stored count, or 0.</summary>
    public static int Spent(ItemInstance item, string propertyId)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(propertyId);
        foreach (var spend in item.Pools)
        {
            if (string.Equals(spend.PoolId, propertyId, StringComparison.Ordinal))
            {
                return spend.Spent;
            }
        }

        return 0;
    }

    /// <summary>
    /// <paramref name="item"/>'s current <paramref name="propertyId"/>: max(0, <see cref="Max"/> − <see cref="Spent"/>), so a
    /// lowered maximum (a band drop on a hand-over) never goes negative; null when <see cref="Max"/> is.
    /// </summary>
    public static int? Current(RulesContext rules, GameState s, ItemInstance item, string propertyId) =>
        Max(rules, s, item, propertyId) is { } max ? Math.Max(0, checked(max - Spent(item, propertyId))) : null;

    /// <summary>
    /// Whether one use of <paramref name="propertyId"/>'s pool on <paramref name="item"/> may be spent (lead's call 6):
    /// <see cref="CommandError.NoUsesLeft"/> when the item declares no such pool or its <see cref="Current"/> is below 1,
    /// else <see cref="CommandError.None"/>. An emitter checks it before <see cref="Spend"/>.
    /// </summary>
    public static CommandError CheckSpend(RulesContext rules, GameState s, ItemInstance item, string propertyId) =>
        Current(rules, s, item, propertyId) is >= 1 ? CommandError.None : CommandError.NoUsesLeft;

    /// <summary>
    /// The item that pays one use of <paramref name="propertyId"/>'s pool for <paramref name="unit"/> from weapon set
    /// <paramref name="set"/> (M1-16e-3 lead's call 7; M1-16e-4 lead's call 5): the item in the set's main hand, then its
    /// off hand, whose <see cref="Current"/> is at least 1. Null for an unknown unit, or when neither hand has a use left.
    /// Quickdraw reads the destination set (<see cref="CombatItems.SwapCost"/>); Kiter's Step and Lunging the active one.
    /// Pure; draws nothing.
    /// </summary>
    internal static int? HeldPayer(RulesContext rules, GameState s, UnitId unit, WeaponSetId set, string propertyId)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(propertyId);
        if (s.FindUnit(unit) is null)
        {
            return null;
        }

        foreach (var hand in new[] { Hand.Main, Hand.Off })
        {
            if (Inventory.At(s, new WeaponSetSlot(unit, set, hand)) is { } item && Current(rules, s, item, propertyId) is >= 1)
            {
                return item.Id;
            }
        }

        return null;
    }

    /// <summary>
    /// The gear grants of <paramref name="unit"/> (M1-17f-1 lead's call 3): first the active set's off-hand item whose
    /// record has a <see cref="ItemDefinition.Shield"/> sub-record, with its <see cref="PropertyTable.ShieldMinor"/> grants;
    /// then the armour-slot item, with its <see cref="PropertyTable.ArmourMinor"/> and <see cref="PropertyTable.ArmourMajor"/>
    /// grants. Each source's grants are in ordinal property-id order, and a grant on any other table (a
    /// <see cref="PropertyTable.WeaponMinor"/> one on a shield) is not listed. Listed whatever the pool holds: the pool
    /// stage is <see cref="AbilityUse.Payable"/>'s. Empty for an unknown unit and for a
    /// <see cref="RulesContext.MonsterArmours"/> seam unit, whose gear has no instance. Pure; draws nothing.
    /// </summary>
    internal static ImmutableArray<GearGrant> GearGrants(RulesContext rules, GameState s, UnitId unit)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        if (s.FindUnit(unit) is not { } holder || rules.MonsterArmourOf(unit) is not null)
        {
            return [];
        }

        var grants = ImmutableArray.CreateBuilder<GearGrant>();
        if (Inventory.At(s, new WeaponSetSlot(unit, holder.ActiveSet, Hand.Off)) is { } off
            && PartyView.Record(rules, off) is { Shield: not null } shield)
        {
            AddGrants(grants, rules, off.Id, shield, static table => table == PropertyTable.ShieldMinor);
        }

        if (Inventory.At(s, new ArmourSlot(unit)) is { } worn)
        {
            AddGrants(
                grants, rules, worn.Id, PartyView.Record(rules, worn),
                static table => table is PropertyTable.ArmourMinor or PropertyTable.ArmourMajor);
        }

        return grants.ToImmutable();
    }

    // The grants of `record`'s properties on a table `on` accepts, as GearGrants of `instance`, in ordinal property-id order.
    private static void AddGrants(
        ImmutableArray<GearGrant>.Builder grants, RulesContext rules, int instance, ItemDefinition record, Func<PropertyTable, bool> on)
    {
        int start = grants.Count;
        foreach (var property in Properties.Of(rules, record))
        {
            if (property.Grants is not { } grant || !on(property.Table))
            {
                continue;
            }

            int at = start;
            while (at < grants.Count && string.CompareOrdinal(grants[at].Property, property.Id) < 0)
            {
                at++;
            }

            grants.Insert(at, new GearGrant(grant.Ability, instance, property.Id));
        }
    }

    /// <summary>
    /// The instance that pays <paramref name="unit"/>'s use of <paramref name="abilityId"/> as a gear grant (M1-17f-1 lead's
    /// call 4): the <see cref="GearGrant.Instance"/> of the first of <see cref="GearGrants"/> whose ability it is, else
    /// null. It ignores the pool, unlike <see cref="HeldPayer"/>, so a spent pool reaches <see cref="AbilityUse.Payable"/>'s
    /// <see cref="CommandError.NoUsesLeft"/> and is never free. A caller consults it only when the unit does not hold the
    /// ability (a held ability wins). Pure; draws nothing.
    /// </summary>
    internal static int? GearGrantor(RulesContext rules, GameState s, UnitId unit, string abilityId)
    {
        ArgumentNullException.ThrowIfNull(abilityId);
        foreach (var grant in GearGrants(rules, s, unit))
        {
            if (string.Equals(grant.Ability, abilityId, StringComparison.Ordinal))
            {
                return grant.Instance;
            }
        }

        return null;
    }

    /// <summary>
    /// <paramref name="unit"/> spends one use of <paramref name="propertyId"/>'s pool on item <paramref name="item"/>: the
    /// <see cref="ItemChargeSpent"/> it emits, folded by <see cref="InventoryFold"/>. It checks no legality (the caller's
    /// <see cref="CheckSpend"/>); the fold throws when the unit does not hold the item.
    /// </summary>
    public static (GameState Next, ItemChargeSpent Event) Spend(GameState s, UnitId unit, int item, string propertyId)
    {
        var spent = new ItemChargeSpent(unit, item, propertyId);
        return (InventoryFold.Apply(s, spent), spent);
    }

    /// <summary>
    /// The abilities the attack's source <paramref name="instance"/> grants on this attack (lead's call 12), ordinal and
    /// distinct: each <see cref="PropertyDefinition.Grants"/> of the instance's property records whose pool has
    /// <see cref="Current"/> at least 1, when every gate holds. The source is that item used as a weapon (kind
    /// <see cref="AttackKind.Melee"/>, <see cref="AttackKind.Reach"/>, <see cref="AttackKind.Throw"/> or
    /// <see cref="AttackKind.Launcher"/>, no monster profile: an improvised blow, the haft included, takes no charge). A
    /// <see cref="PropertyTable.Verb"/> property grants only while the plan's verb is its verb (W 10.2: untrained,
    /// Strained and Improvised turn it off). A <see cref="PropertyGrant.ReactionOnly"/> grant needs a reaction
    /// <paramref name="role"/> (<see cref="WeaponAttack.IsReaction"/>). Nothing on <see cref="AttackRole.Cleave"/> (M1-16d-2
    /// lead's call 26). Empty for no instance, or one not in the state. The party-only rule is the walk's. Pure.
    /// </summary>
    public static ImmutableArray<string> Grants(RulesContext rules, GameState s, int? instance, AttackPlan plan, AttackRole role)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(plan);
        if (role == AttackRole.Cleave || instance is not { } id || Inventory.Find(s, id) is not { } item
            || rules.FindItem(item.Record) is not { } record || plan.Source.Profile is not null
            || plan.Source.Kind is not (AttackKind.Melee or AttackKind.Reach or AttackKind.Throw or AttackKind.Launcher))
        {
            return [];
        }

        var granted = ImmutableArray.CreateBuilder<string>();
        foreach (var property in Properties.Of(rules, record))
        {
            if (property.Grants is not { } grant
                || (property.Table == PropertyTable.Verb && !string.Equals(plan.Verb?.Id, property.Verb, StringComparison.Ordinal))
                || (grant.ReactionOnly && !WeaponAttack.IsReaction(role))
                || Current(rules, s, item, property.Id) is not >= 1)
            {
                continue;
            }

            InsertOrdinal(granted, grant.Ability);
        }

        return granted.ToImmutable();
    }

    /// <summary>
    /// The property of <paramref name="item"/>'s record that grants <paramref name="abilityId"/>: the ordinal-first property
    /// id whose <see cref="PropertyDefinition.Grants"/> names it; null when none does (or the record is unknown). The pool a
    /// granted charge spends (lead's call 2: the pool key is the property id).
    /// </summary>
    public static string? GrantingProperty(RulesContext rules, ItemInstance item, string abilityId)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(abilityId);
        if (rules.FindItem(item.Record) is not { } record)
        {
            return null;
        }

        string? first = null;
        foreach (var property in Properties.Of(rules, record))
        {
            if (property.Grants is { } grant && string.Equals(grant.Ability, abilityId, StringComparison.Ordinal)
                && (first is null || string.CompareOrdinal(property.Id, first) < 0))
            {
                first = property.Id;
            }
        }

        return first;
    }

    /// <summary>
    /// <paramref name="ids"/> with <paramref name="id"/> in ordinal place, once (the walk's distinct ordinal union, lead's
    /// call 8). <paramref name="ids"/> must already be ordinal and distinct.
    /// </summary>
    internal static void InsertOrdinal(ImmutableArray<string>.Builder ids, string id)
    {
        ArgumentNullException.ThrowIfNull(ids);
        int at = 0;
        while (at < ids.Count && string.CompareOrdinal(ids[at], id) < 0)
        {
            at++;
        }

        if (at == ids.Count || !string.Equals(ids[at], id, StringComparison.Ordinal))
        {
            ids.Insert(at, id);
        }
    }

    /// <summary>
    /// <paramref name="s"/> with every item's spent count of each pool <paramref name="tag"/> refills dropped (lead's call
    /// 5): the pool entries whose property record declares that refill, and for <see cref="RefillTag.Camp"/> the
    /// <see cref="RefillTag.Rest"/> ones too, as <see cref="Pools.RefillAll"/> reads a unit's, and at
    /// <see cref="RefillTag.Fight"/> the entries of a <c>oncePer: fight</c> armour verb (M1-17g-1 lead's call 7). Entries
    /// whose property declares no pool, or another refill, are kept. Every instance refills, wherever it is (ground,
    /// carried, pack). The items keep their id order; <paramref name="s"/> itself when nothing refills. Silent: it raises no event.
    /// </summary>
    public static GameState Refilled(RulesContext rules, GameState s, RefillTag tag)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        var items = s.Items;
        for (var i = 0; i < items.Length; i++)
        {
            var item = items[i];
            var kept = ImmutableArray.CreateBuilder<PoolSpend>(item.Pools.Length);
            foreach (var spend in item.Pools)
            {
                var pool = rules.FindProperty(spend.PoolId)?.Pool;
                bool refills = (pool is not null
                        && (pool.Refill == tag || (tag == RefillTag.Camp && pool.Refill == RefillTag.Rest)))
                    || (tag == RefillTag.Fight && rules.FindArmourVerb(spend.PoolId)?.OncePer == ArmourVerbOncePer.Fight);
                if (!refills)
                {
                    kept.Add(spend);
                }
            }

            if (kept.Count != item.Pools.Length)
            {
                items = items.SetItem(i, item with { Pools = kept.ToImmutable() });
            }
        }

        return items == s.Items ? s : s with { Items = items };
    }
}

/// <summary>
/// One gear grant (M1-17f-1 lead's call 3): the self ability <paramref name="Ability"/> that the property
/// <paramref name="Property"/> of the shield or armour instance <paramref name="Instance"/> grants, paid from that
/// property's pool on that instance. Derived (<see cref="ItemPools.GearGrants"/>), never stored.
/// </summary>
internal readonly record struct GearGrant(string Ability, int Instance, string Property);
