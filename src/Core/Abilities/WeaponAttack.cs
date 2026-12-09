using System;
using Dungeon.Core.Combat;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;

namespace Dungeon.Core.AbilityModel;

/// <summary>
/// What a weapon attack is made with, at a distance (M1-16b-2 plan call 1): its <see cref="Kind"/>, the
/// <see cref="Input"/> mode it was selected from, the <see cref="Item"/> record and the active set's main-hand
/// <see cref="Instance"/> id (both null for an unarmed strike), the weapon <see cref="Die"/> of part 0 (<c>(0, 0)</c>
/// unarmed), its damage <see cref="Type"/> (bludgeoning for an unarmed strike, an improvised blow and the haft, W 13), the
/// distances it reaches, and whether it is the <see cref="Haft"/> strike or a <see cref="Natural"/> attack.
/// </summary>
internal sealed record AttackSource(
    AttackKind Kind,
    AttackMode Input,
    ItemDefinition? Item,
    int? Instance,
    WeaponDice Die,
    DamageType Type,
    int MinRange,
    int MaxRange,
    bool Haft,
    bool Natural);

/// <summary>
/// The weapon-attack builder (M1-16b-2). Stage A, target-free and draw-free, serves <c>AbilityUse.Targetable</c>:
/// <see cref="Ready"/> (<see cref="CommandError.NoWeapon"/>, then <see cref="CommandError.LoadingSpent"/>) and
/// <see cref="Source"/> (the selection table, then <see cref="CommandError.TooClose"/> or
/// <see cref="CommandError.OutOfRange"/>). It reads the main hand of the user's active set (<see cref="Weapons.Held"/>).
/// </summary>
internal static class WeaponAttack
{
    /// <summary>
    /// The target-free checks (plan call 4; AB 14.3 step 2, cost-like, so before the target shape). First, until
    /// M1-16b-2 Task 18 builds the profile branch, <see cref="CommandError.InvalidOption"/> for a <c>natural.*</c> id or a
    /// record with a declared ability. Then <see cref="CommandError.NoWeapon"/> (plan call 32): a melee, throw or
    /// improvised attack with no weapon in the main hand (empty, or a focus; a shield never sits there), or a throw with
    /// a weapon that has no thrown range or is a launcher. Then <see cref="CommandError.LoadingSpent"/> (WA-38): a
    /// <see cref="LoadingInstance"/> shot when the open Attack action's weapon (an attack cost) or this turn's bonus
    /// weapon (a bonus cost) is that instance.
    /// </summary>
    internal static CommandError Ready(RulesContext rules, GameState s, UnitId user, AbilityDefinition ability, AttackMode mode)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(ability);
        if (ability.Id.StartsWith("natural.", StringComparison.Ordinal) || ability.DeclaredAbility is not null)
        {
            return CommandError.InvalidOption;
        }

        if (mode == AttackMode.Unarmed)
        {
            return CommandError.None;
        }

        var held = Weapons.Held(rules, s, user, Hand.Main);
        if (held is null)
        {
            return CommandError.NoWeapon;
        }

        if (mode == AttackMode.Throw && (held.Weapon!.ThrownRange is null || held.Weapon.Range is not null))
        {
            return CommandError.NoWeapon;
        }

        if (LoadingInstance(rules, s, user, ability, mode) is { } instance)
        {
            var budget = s.FindUnit(user)!.Budget;
            bool spent = ability.Cost.Kind switch
            {
                CostKind.Attack => budget.IsAttackOpen && budget.ActionWeapon == instance,
                CostKind.Bonus => budget.BonusWeapon == instance,
                _ => false,
            };
            if (spent)
            {
                return CommandError.LoadingSpent;
            }
        }

        return CommandError.None;
    }

    /// <summary>
    /// The main-hand instance id of the user's active set when the attack is a <see cref="AttackKind.Launcher"/> shot (a
    /// melee input) with a <c>Loading</c> weapon (W 9.3, plan call 12), otherwise null. An improvised blow with a crossbow
    /// is not Loading-limited.
    /// </summary>
    internal static int? LoadingInstance(RulesContext rules, GameState s, UnitId user, AbilityDefinition ability, AttackMode mode)
    {
        ArgumentNullException.ThrowIfNull(ability);
        if (mode != AttackMode.Melee || Weapons.Held(rules, s, user, Hand.Main) is not { Weapon: { Range: not null, Loading: true } })
        {
            return null;
        }

        return MainInstance(s, user);
    }

    /// <summary>
    /// What the attack is made with at <paramref name="distance"/>: first <see cref="Ready"/>, then the selection table
    /// (plan calls 1 and 2; lead's call 10), then <see cref="CommandError.TooClose"/> or <see cref="CommandError.OutOfRange"/>.
    /// <list type="bullet">
    /// <item>Unarmed: <see cref="AttackKind.Unarmed"/>, die (0, 0), bludgeoning, distance 1.</item>
    /// <item>Melee with a launcher: <see cref="AttackKind.Launcher"/>, its damage die, 1 to its range.</item>
    /// <item>Melee within reach: <see cref="AttackKind.Melee"/> at distance 1, <see cref="AttackKind.Reach"/> at 2 or more;
    /// the damage die (versatile when the off hand is empty), its reach.</item>
    /// <item>Melee inside a <c>minReach</c>: the haft strike (<see cref="AttackKind.Improvised"/>, <see cref="AttackSource.Haft"/>)
    /// when the family has <c>haftStrike</c>, its improvised die, bludgeoning, distance 1; otherwise
    /// <see cref="CommandError.TooClose"/>.</item>
    /// <item>Throw: <see cref="AttackKind.Throw"/>, its thrown die, 1 to its thrown range. The weapon stays held (W 9.3).</item>
    /// <item>Improvised: <see cref="AttackKind.Improvised"/>, the family's improvised die, bludgeoning, distance 1; the haft
    /// iff the family has <c>haftStrike</c>.</item>
    /// </list>
    /// On <see cref="CommandError.None"/> and on <see cref="CommandError.OutOfRange"/> the selected source comes with the
    /// error, so a caller can tell which kind was refused; on a <see cref="Ready"/> refusal and on
    /// <see cref="CommandError.TooClose"/> it is null.
    /// </summary>
    internal static (CommandError Error, AttackSource? Source) Source(
        RulesContext rules, GameState s, UnitId user, AbilityDefinition ability, AttackMode mode, int distance)
    {
        var ready = Ready(rules, s, user, ability, mode);
        if (ready != CommandError.None)
        {
            return (ready, null);
        }

        AttackSource? source = mode switch
        {
            AttackMode.Unarmed => new AttackSource(
                AttackKind.Unarmed, mode, null, null, new WeaponDice(0, 0), DamageType.Bludgeoning, 1, Weapons.Unarmed.Reach, false, false),
            AttackMode.Melee => Melee(rules, s, user, distance),
            AttackMode.Throw => Thrown(rules, s, user),
            AttackMode.Improvised => Improvised(rules, s, user, mode),
            _ => throw new ArgumentOutOfRangeException(nameof(mode)),
        };
        if (source is null || distance < source.MinRange)
        {
            return (CommandError.TooClose, null);
        }

        return (distance > source.MaxRange ? CommandError.OutOfRange : CommandError.None, source);
    }

    // The melee input: a launcher's shot, the weapon at its reach, or inside a minReach the haft strike (null: TooClose).
    private static AttackSource? Melee(RulesContext rules, GameState s, UnitId user, int distance)
    {
        var item = Weapons.Held(rules, s, user, Hand.Main)!;
        var block = item.Weapon!;
        var die = Weapons.DamageDice(rules, s, user, Hand.Main)!.Value[0];
        int instance = MainInstance(s, user);
        if (block.Range is { } range)
        {
            return new AttackSource(AttackKind.Launcher, AttackMode.Melee, item, instance, die, block.DamageType, 1, range, false, false);
        }

        var (min, max) = Weapons.Reach(item)!.Value;
        if (distance < min)
        {
            return Weapons.Improvised(rules, item).HaftStrike ? Improvised(rules, s, user, AttackMode.Melee) : null;
        }

        var kind = distance >= 2 && max >= 2 ? AttackKind.Reach : AttackKind.Melee;
        return new AttackSource(kind, AttackMode.Melee, item, instance, die, block.DamageType, min, max, false, false);
    }

    // The throw input: Ready has checked the thrown range.
    private static AttackSource Thrown(RulesContext rules, GameState s, UnitId user)
    {
        var item = Weapons.Held(rules, s, user, Hand.Main)!;
        var block = item.Weapon!;
        return new AttackSource(
            AttackKind.Throw, AttackMode.Throw, item, MainInstance(s, user), Weapons.ThrownDice(item)!.Value[0], block.DamageType,
            1, block.ThrownRange!.Value, false, false);
    }

    // An improvised blow (W 13): the family's die, bludgeoning, distance 1; the haft iff the family has haftStrike.
    private static AttackSource Improvised(RulesContext rules, GameState s, UnitId user, AttackMode input)
    {
        var item = Weapons.Held(rules, s, user, Hand.Main)!;
        var improvised = Weapons.Improvised(rules, item);
        return new AttackSource(
            AttackKind.Improvised, input, item, MainInstance(s, user), improvised.Dice[0], DamageType.Bludgeoning, 1, 1,
            improvised.HaftStrike, false);
    }

    // The active set's main-hand instance id; Ready or the caller has checked it holds a weapon.
    private static int MainInstance(GameState s, UnitId user) =>
        Inventory.At(s, new WeaponSetSlot(user, Inventory.Active(s, user), Hand.Main))!.Id;
}
